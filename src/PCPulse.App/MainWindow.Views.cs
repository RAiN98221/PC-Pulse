using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Pages;
using PCPulse.Settings;

namespace PCPulse;

/// <summary>What the dashboard shows: the overview with its cards, or one card's page, and keeping it up to date.</summary>
public sealed partial class MainWindow
{
    /// <summary>What the dashboard's cards show.</summary>
    private static readonly Metric[] CardMetrics = [Metric.Cpu, Metric.Memory, Metric.Gpu, Metric.Disk, Metric.Network, Metric.Temperature];

    private readonly List<IDisposable> _sampling = [];
    private DashboardView _view = DashboardView.Overview;
    private readonly ViewTransition _transition = new();
    private IDisposable? _pageSampling;
    /// <summary>How long a disk's volumes and an adapter's addresses are shown before they are read again.</summary>
    private static readonly TimeSpan DetailsAge = TimeSpan.FromSeconds(10);

    private readonly SettingsStore _settingsStore;
    private readonly BackgroundCache<string, DiskDetails> _diskDetails;
    private readonly BackgroundCache<string, NetworkConnectionDetails?> _networkDetails;
    private readonly BackgroundCache<int, DiskDeviceInfo> _diskDevices;
    private AppSettings _settings;
    private CpuPage? _cpuPage;
    private MemoryPage? _memoryPage;
    private GpuPage? _gpuPage;
    private DiskPage? _diskPage;
    private NetworkPage? _networkPage;
    private TemperaturesPage? _temperaturesPage;
    private ClockPage? _clockPage;
    private SettingsPage? _settingsPage;

    // Which disk and network their pages show: the disk by its number and the network by its
    // adapter's id, so that plugging a device in or out can't put another one on the page.
    // Null stands for the one the card shows, which is what a page opens on.
    private int? _diskShown;
    private string? _networkShown;

    private bool LightTheme => Content is FrameworkElement { ActualTheme: ElementTheme.Light };

    /// <summary>Shows the overview or a card's page. A card that has no page yet leaves the overview showing.</summary>
    /// <param name="moving">False to change at once, as when the window is first filled.</param>
    private void Open(DashboardView view, bool moving = true)
    {
        UserControl? page = view switch
        {
            DashboardView.Cpu => _cpuPage ??= Created(new CpuPage()),
            DashboardView.Memory => _memoryPage ??= Created(new MemoryPage()),
            DashboardView.Gpu => _gpuPage ??= Created(new GpuPage()),
            DashboardView.Disk => _diskPage ??= CreateDiskPage(),
            DashboardView.Network => _networkPage ??= CreateNetworkPage(),
            DashboardView.Temperatures => _temperaturesPage ??= Created(new TemperaturesPage()),
            DashboardView.Clock => _clockPage ??= CreateClockPage(),
            DashboardView.Settings => _settingsPage ??= Created(new SettingsPage(this, _monitor, _startup, _simulation.Mute)),
            _ => null,
        };
        var from = _view;
        _view = page is null ? DashboardView.Overview : view;
        _diskShown = null;
        _networkShown = null;

        // A move that is still running ends here, so the page host holds no page that was leaving.
        _transition.Complete();
        var move = moving && ViewTransition.Wanted ? DashboardViews.Move(from, _view) : ViewMove.None;
        if (page is not null)
        {
            PageHost.Children.Clear();
            PageHost.Children.Add(page);
        }

        if (move == ViewMove.None)
        {
            ShowLayers();
        }
        else
        {
            // Both are drawn while the page grows out of its card or shrinks back into it.
            PageHost.Visibility = Visibility.Visible;
            Overview.Visibility = Visibility.Visible;
            _transition.Run(PageHost, Overview, MoveOrigin(move == ViewMove.Open ? _view : from), move, ShowLayers);
        }

        // The cards stay sampled under a page, so their minute of history is whole on the way back.
        _pageSampling?.Dispose();
        _pageSampling = _sampling.Count > 0 ? SubscribeFor(_view) : null;
        UpdateView();
        ShowClock();

        // The keyboard goes to the page's back button, and back to the card it was opened from.
        if (page is IDetailPage opened)
        {
            DispatcherQueue.Post(opened.FocusBack);
        }
        else
        {
            DispatcherQueue.Post(() => FocusCard(from));
        }
    }

    /// <summary>Leaves only the layer of the view that is showing, and no page in the page host under the overview.</summary>
    private void ShowLayers()
    {
        var overview = _view == DashboardView.Overview;
        if (overview)
        {
            PageHost.Children.Clear();
        }

        PageHost.Visibility = overview ? Visibility.Collapsed : Visibility.Visible;
        Overview.Visibility = overview ? Visibility.Visible : Visibility.Collapsed;
        ViewTransition.Rest(PageHost);
        ViewTransition.Rest(Overview);
    }

    /// <summary>The middle of the card a page belongs to, as parts of the dashboard's width and height.</summary>
    private Windows.Foundation.Point MoveOrigin(DashboardView view)
    {
        FrameworkElement? card = view switch
        {
            DashboardView.Cpu => CpuCard,
            DashboardView.Memory => MemoryCard,
            DashboardView.Gpu => GpuCard,
            DashboardView.Disk => DiskCard,
            DashboardView.Network => NetworkCard,
            DashboardView.Temperatures => TemperaturesCard,
            DashboardView.Clock => ProgressDay,
            DashboardView.Settings => ProgressDay.SettingsAnchor,
            _ => null,
        };

        // The overview may have been put away until now, so its cards are laid out first.
        Overview.UpdateLayout();
        var (x, y) = (double.NaN, double.NaN);
        if (card is { ActualWidth: > 0, ActualHeight: > 0 })
        {
            var middle = card.TransformToVisual(Overview).TransformPoint(new(card.ActualWidth / 2, card.ActualHeight / 2));
            (x, y) = (middle.X, middle.Y);
        }

        var origin = DashboardViews.MoveOrigin(x, y, Overview.ActualWidth, Overview.ActualHeight);
        return new(origin.X, origin.Y);
    }

    private T Created<T>(T page)
        where T : IDetailPage
    {
        page.BackRequested += (_, _) => GoBack();
        return page;
    }

    private ClockPage CreateClockPage()
    {
        var page = Created(new ClockPage());
        page.WorldClockMoved += (_, move) => MoveWorldClock(move);
        return page;
    }

    private DiskPage CreateDiskPage()
    {
        var page = Created(new DiskPage());
        page.PreviousRequested += (_, _) => StepDisk(static (disks, index) => disks.GetPrevDiskIndex(index));
        page.NextRequested += (_, _) => StepDisk(static (disks, index) => disks.GetNextDiskIndex(index));
        return page;
    }

    private void StepDisk(Func<DiskStats, int, int> step)
    {
        if (_monitor.Disk is { } disks)
        {
            var index = step(disks, ShownDiskIndex(disks));
            _diskShown = DiskVolumes.TryGetDiskNumber(disks.GetInstanceName(index), out var number) ? number : null;
            UpdateView();
        }
    }

    private NetworkPage CreateNetworkPage()
    {
        var page = Created(new NetworkPage());
        page.PreviousRequested += (_, _) => StepNetwork(static (networks, index) => networks.GetPrevNetworkIndex(index));
        page.NextRequested += (_, _) => StepNetwork(static (networks, index) => networks.GetNextNetworkIndex(index));
        page.SetDefaultRequested += (_, _) =>
        {
            if (_monitor.Network is { } networks)
            {
                var id = networks.GetNetworkId(ShownNetworkIndex(networks));
                UpdateSettings(settings => settings with { NetworkAdapterId = id });
            }
        };
        return page;
    }

    private void StepNetwork(Func<NetworkStats, int, int> step)
    {
        if (_monitor.Network is { } networks)
        {
            _networkShown = networks.GetNetworkId(step(networks, ShownNetworkIndex(networks)));
            UpdateView();
        }
    }

    /// <summary>The network the Network card shows: the one set as default, or else all adapters together.</summary>
    private int CardNetworkIndex(NetworkStats networks) =>
        _settings.NetworkAdapterId is { } id ? Math.Max(0, networks.GetNetworkIndex(id)) : 0;

    // A disk or an adapter can be unplugged while its page is showing: the page then goes back to the card's.
    private int ShownDiskIndex(DiskStats disks)
    {
        if (_diskShown is { } wanted)
        {
            for (var index = 0; index < disks.Count; index++)
            {
                if (DiskVolumes.TryGetDiskNumber(disks.GetInstanceName(index), out var number) && number == wanted)
                {
                    return index;
                }
            }

            _diskShown = null;
        }

        return CardDiskIndex(disks);
    }

    private int ShownNetworkIndex(NetworkStats networks)
    {
        if (_networkShown is { } id)
        {
            var index = networks.GetNetworkIndex(id);
            if (index >= 0)
            {
                return index;
            }

            _networkShown = null;
        }

        return CardNetworkIndex(networks);
    }

    // These two run on a background thread: they ask Windows about the device and its volumes.
    private static DiskDetails ReadDiskDetails(string instanceName) => new(
        DiskVolumes.TryGetDiskNumber(instanceName, out var number) ? DiskVolumes.GetTypeText(DiskDevices.Get(number)) : null,
        DiskVolumes.GetVolumes(instanceName));

    private static NetworkConnectionDetails? ReadNetworkDetails(string adapterId) =>
        adapterId == NetworkStats.AllPhysicalAdaptersId ? NetworkConnectionDetails.Read(null)
        : NetworkStats.TryGetInterfaceId(adapterId) is { } id ? NetworkConnectionDetails.Read(id)
        : null;

    // Called on a background thread when a page's details have been read for the first time.
    private void RedrawSoon() => DispatcherQueue.Post(UpdateView);

    private bool GoBack()
    {
        if (_view == DashboardView.Overview)
        {
            return false;
        }

        Open(DashboardView.Overview);
        return true;
    }

    private void FocusCard(DashboardView view)
    {
        switch (view)
        {
            case DashboardView.Cpu:
                CpuCard.TakeFocus();
                break;
            case DashboardView.Memory:
                MemoryCard.TakeFocus();
                break;
            case DashboardView.Gpu:
                GpuCard.TakeFocus();
                break;
            case DashboardView.Disk:
                DiskCard.TakeFocus();
                break;
            case DashboardView.Network:
                NetworkCard.TakeFocus();
                break;
            case DashboardView.Temperatures:
                TemperaturesCard.TakeFocus();
                break;
            case DashboardView.Clock:
                ProgressDay.TakeFocus();
                break;
            case DashboardView.Settings:
                ProgressDay.FocusSettings();
                break;
        }
    }

    /// <summary>Starts sampling what a page shows beyond the cards' metrics.</summary>
    private IDisposable? SubscribeFor(DashboardView view) => view switch
    {
        DashboardView.Cpu => _monitor.SubscribeCpuDetails(),
        _ => null,
    };

    private void SetSampling(bool on)
    {
        // Nothing fades in a window that doesn't show.
        PulseClock.Paused = !on;
        if (on && _sampling.Count == 0)
        {
            foreach (var metric in CardMetrics)
            {
                _sampling.Add(_monitor.Subscribe(metric));
            }

            _pageSampling = SubscribeFor(_view);
            UpdateView();
        }
        else if (!on)
        {
            _sampling.ForEach(static subscription => subscription.Dispose());
            _sampling.Clear();
            _pageSampling?.Dispose();
            _pageSampling = null;
        }
    }

    // Raised on the sampling thread.
    private void OnSampled(object? sender, EventArgs e) => DispatcherQueue.Post(UpdateView);

    private void UpdateView()
    {
        if (_sampling.Count == 0)
        {
            return;
        }

        // Every graph draws its histories by the second, and they all got their newest sample together.
        StepGraph.NewestSamples = StepSeconds.NewestSamples(_monitor.SampleCount);

        var sensors = _simulation.Apply(_monitor.Temperature?.Sensors ?? Array.Empty<TemperatureSensor>());
        switch (_view)
        {
            case DashboardView.Cpu:
                UpdateCpuPage(sensors);
                break;
            case DashboardView.Memory:
                UpdateMemoryPage(sensors);
                break;
            case DashboardView.Gpu:
                UpdateGpuPage(sensors);
                break;
            case DashboardView.Disk:
                UpdateDiskPage(sensors);
                break;
            case DashboardView.Network:
                UpdateNetworkPage();
                break;
            case DashboardView.Temperatures:
                _temperaturesPage?.Show(TemperaturePageContent.From(sensors, WindowsDiskNumber(), LightTheme, _settings.Temperatures));
                break;
            case DashboardView.Clock:
            case DashboardView.Settings:
                // The clock keeps its own time and the settings show no readings; the cards
                // under them are drawn again on the way back.
                break;
            default:
                UpdateOverview(sensors);
                break;
        }
    }

    /// <summary>Gets the temperature sensors as the dashboard shows them now, for the settings' Temperatures section.</summary>
    public IReadOnlyList<TemperatureSensor> ShownSensors =>
        _simulation.Apply(_monitor.Temperature?.Sensors ?? Array.Empty<TemperatureSensor>());

    private TemperatureReading? Read(TemperatureSensor? sensor) =>
        sensor is null ? null : TemperatureReading.From(sensor, LightTheme, _settings.Temperatures);

    private void UpdateCpuPage(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Cpu is { } cpu)
        {
            _cpuPage?.Show(CpuPageContent.From(
                CpuStats.ProcessorName,
                cpu.Usage * 100,
                cpu.Speed,
                cpu.BaseSpeed,
                cpu.ProcessCount,
                cpu.ThreadCount,
                cpu.HandleCount,
                CpuStats.Uptime,
                CpuStats.LogicalProcessorCount,
                cpu.History.Snapshot(),
                cpu.CoreUsage,
                cpu.TopProcesses,
                Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Cpu, 0))));
        }
    }

    private void UpdateMemoryPage(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Memory is { } memory)
        {
            _memoryPage?.Show(MemoryPageContent.From(
                new MemoryReadings(memory.Total, memory.Used, memory.InUse, memory.Modified, memory.Standby, memory.Free, memory.Committed, memory.CommitLimit, memory.PagedPool, memory.NonPagedPool),
                memory.Usage * 100,
                memory.History.Snapshot(),
                MemoryHardware.Modules,
                MemoryHardware.Devices,
                MemoryHardware.InstalledBytes,
                Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Memory, 0))));
        }
    }

    private void UpdateGpuPage(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Gpu is not { } gpu)
        {
            return;
        }

        if (gpu.Count == 0)
        {
            _gpuPage?.Show(GpuPageContent.None);
            return;
        }

        // The first adapter, as on the card.
        var name = gpu.GetDisplayInfo(0).Name;
        var engineHistories = new float[GpuPageContent.EngineNames.Count][];
        for (var type = 0; type < engineHistories.Length; type++)
        {
            engineHistories[type] = gpu.GetEngineHistory(0, type);
        }

        _gpuPage?.Show(GpuPageContent.From(
            name,
            gpu.GetUsage(0) * 100,
            gpu.GetHistory(0),
            gpu.GetMemory(0),
            gpu.GetEngines(0),
            engineHistories,
            Read(TemperatureSensors.ForGpu(sensors, name))));
    }

    private void UpdateDiskPage(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Disk is not { } disks)
        {
            return;
        }

        if (disks.Count == 0)
        {
            _diskPage?.Show(DiskPageContent.None);
            return;
        }

        var index = ShownDiskIndex(disks);
        var instance = disks.GetInstanceName(index);
        var usage = disks.GetUsage(index);
        var history = disks.GetHistory(index);
        _diskDetails.TryGet(instance, out var details);

        // The other disks, described under the page's own: they are in use too.
        var others = new List<DiskSummary>();
        for (var other = 0; other < disks.Count && others.Count < DiskSummary.MostOthers; other++)
        {
            if (other == index)
            {
                continue;
            }

            var otherInstance = disks.GetInstanceName(other);
            var otherUsage = disks.GetUsage(other);
            _diskDetails.TryGet(otherInstance, out var otherDetails);
            others.Add(DiskSummary.Other(
                DiskVolumes.GetDisplayName(otherInstance),
                otherDetails?.Type,
                DiskModel(otherInstance),
                otherUsage.ActiveTime * 100,
                otherUsage.Read,
                otherUsage.Written,
                otherDetails?.Volumes ?? Array.Empty<VolumeInfo>()));
        }

        _diskPage?.Show(DiskPageContent.From(
            DiskVolumes.GetDisplayName(instance),
            usage.ActiveTime * 100,
            usage.ResponseTime,
            usage.Read,
            usage.Written,
            history.Read.Snapshot(),
            history.Write.Snapshot(),
            details?.Type,
            details?.Volumes ?? Array.Empty<VolumeInfo>(),
            disks.Count,
            DiskVolumes.TryGetDiskNumber(instance, out var number) ? Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Disk, number)) : null,
            DiskModel(instance),
            others));
    }

    // A disk's model and size, once its device has been asked on a background thread.
    private string DiskModel(string instance) =>
        DiskVolumes.TryGetDiskNumber(instance, out var number) && _diskDevices.TryGet(number, out var device) ? DeviceSpec.DiskModel(device) : string.Empty;

    private void UpdateNetworkPage()
    {
        if (_monitor.Network is not { } networks || networks.Count == 0)
        {
            return;
        }

        var index = ShownNetworkIndex(networks);
        var id = networks.GetNetworkId(index);
        var usage = networks.GetNetworkUsage(index);
        var history = networks.GetHistory(index);
        _networkDetails.TryGet(id, out var details);
        _networkPage?.Show(NetworkPageContent.From(
            networks.GetNetworkName(index),
            _simulation.Faster(usage.Received),
            usage.Sent,
            _simulation.Faster(history.Received.Snapshot()),
            history.Sent.Snapshot(),
            networks.GetLinkSpeed(index),
            details,
            isAllAdapters: index == 0,
            networks.Count,
            isDefault: index == CardNetworkIndex(networks),
            newestSamples: StepGraph.NewestSamples));
    }

    /// <summary>The number of the Disk card's disk, which comes first among the disks' temperatures; -1 if unknown.</summary>
    private int WindowsDiskNumber() =>
        _monitor.Disk is { Count: > 0 } disks && DiskVolumes.TryGetDiskNumber(disks.GetInstanceName(CardDiskIndex(disks)), out var number) ? number : -1;

    // A disk in a few letters: its first drive letter, or without one its name.
    private static string ShortDiskName(string instance) =>
        DiskVolumes.GetDriveLetters(instance) is { Count: > 0 } letters ? letters[0] : DiskVolumes.GetDisplayName(instance);

    // A disk on the card for two: its drive letters, or its name where it has none, and its kind
    // and size once Windows has said what it is.
    private DeviceSpec DriveSpec(string instance) => DeviceSpec.Drive(
        DiskVolumes.GetDriveLetters(instance) is { Count: > 0 } letters ? string.Join(' ', letters) : DiskVolumes.GetDisplayName(instance),
        DiskVolumes.TryGetDiskNumber(instance, out var number) && _diskDevices.TryGet(number, out var device) ? device : null);

    // The card's other disk by its kind and letters, such as "HDD (D: E:)", so that it reads apart
    // from the card's own; by its name until its kind is known, or if it has no letters.
    private string OtherDiskName(string instance)
    {
        var letters = DiskVolumes.GetDriveLetters(instance);
        return letters.Count > 0
            && DiskVolumes.TryGetDiskNumber(instance, out var number)
            && _diskDevices.TryGet(number, out var device)
            && device.IsSolidState is { } solid
                ? $"{(solid ? "SSD" : "HDD")} ({string.Join(' ', letters)})"
                : DiskVolumes.GetDisplayName(instance);
    }

    private void UpdateOverview(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Cpu is { } cpu)
        {
            CpuCard.Show(CardContent.Percent("CPU", cpu.Usage * 100, CardText.Speed(cpu.Speed), cpu.History.Snapshot())
                with { Spec = DeviceSpec.Cpu(CpuStats.ProcessorName, CpuStats.CoreCount, CpuStats.LogicalProcessorCount) });
        }

        if (_monitor.Memory is { } memory)
        {
            MemoryCard.Show(CardContent.Percent("Memory", memory.Usage * 100, CardText.MemoryInUse(memory.Used, memory.Total), memory.History.Snapshot())
                with { Spec = DeviceSpec.Memory(MemoryHardware.InstalledBytes, memory.Total, MemoryHardware.Modules) });
        }

        if (_monitor.Gpu is { } gpu)
        {
            // The first adapter; PCs with several get a choice on the GPU page. Its name is
            // beside the reading, so the top of the card has room for the memory it has in use.
            if (gpu.Count > 0)
            {
                var info = gpu.GetDisplayInfo(0);
                var gpuMemory = gpu.GetMemory(0);
                var inUse = DeviceSpec.GpuMemoryInUse(gpuMemory);
                GpuCard.Show(CardContent.Percent("GPU", gpu.GetUsage(0) * 100, inUse.Length > 0 ? inUse : info.ShortName, gpu.GetHistory(0))
                    with { Spec = DeviceSpec.Gpu(info.Name, gpuMemory), DetailIsName = inUse.Length == 0 });
            }
            else
            {
                GpuCard.Show(CardContent.Unavailable("GPU", "No GPU found"));
            }
        }

        var windowsDisk = -1;
        if (_monitor.Disk is { } disks)
        {
            if (disks.Count > 0)
            {
                var disk = CardDiskIndex(disks);
                var instance = disks.GetInstanceName(disk);
                var name = DiskVolumes.GetDisplayName(instance);
                if (DiskVolumes.TryGetDiskNumber(instance, out var number))
                {
                    windowsDisk = number;
                }

                // What kind of disk it is comes from the device, which is asked on a background thread.
                var spec = windowsDisk >= 0 && _diskDevices.TryGet(windowsDisk, out var device) ? DeviceSpec.Disk(device) : DeviceSpec.None;
                // A PC with another disk shows that one's activity too, on the same level as the
                // card's own: the two readings side by side, each with its disk's volumes and kind
                // beside it. The card is about both then, so its title names neither.
                var other = disks.Count > 1 ? (disk == 0 ? 1 : 0) : -1;
                DiskCard.Title = other < 0 ? name : "Disks";
                if (other >= 0)
                {
                    spec = DriveSpec(instance);
                }

                var active = disks.GetUsage(disk).ActiveTime * 100;
                var history = disks.GetHistory(disk).ActiveTime.Snapshot();
                var content = other < 0
                    ? CardContent.Percent(name + " active time", active, "Active time", history)
                    : CardContent.Percents(
                        name + " active time", ShortDiskName(instance), active, history,
                        OtherDiskName(disks.GetInstanceName(other)), ShortDiskName(disks.GetInstanceName(other)),
                        disks.GetUsage(other).ActiveTime * 100, disks.GetHistory(other).ActiveTime.Snapshot());
                DiskCard.Show(content with { Spec = spec, SecondSpec = other >= 0 ? DriveSpec(disks.GetInstanceName(other)) : DeviceSpec.None });
            }
            else
            {
                DiskCard.Show(CardContent.Unavailable("Disk", "No disk found"));
            }
        }

        if (_monitor.Network is { } network)
        {
            // All adapters together, unless one was set as the default on the Network page.
            var index = CardNetworkIndex(network);
            var usage = network.GetNetworkUsage(index);
            var history = network.GetHistory(index);
            var name = "Network";

            // The adapter beside the reading: the card's own, or with all adapters together
            // the first that is connected.
            var adapter = index > 0 ? index : ConnectedAdapterIndex(network);
            var type = (string?)null;
            if (adapter > 0 && _networkDetails.TryGet(network.GetNetworkId(adapter), out var details) && details is not null)
            {
                type = details.TypeName;
                if (index > 0 && details.ConnectionName.Length > 0)
                {
                    name = details.ConnectionName;
                }
            }

            NetworkCard.Title = name;
            NetworkCard.Show(CardContent.Rates(name, _simulation.Faster(usage.Received), usage.Sent, _simulation.Faster(history.Received.Snapshot()), history.Sent.Snapshot(), network.GetLinkSpeed(index), newestSamples: StepGraph.NewestSamples)
                with { Spec = adapter > 0 ? DeviceSpec.Network(network.GetNetworkName(adapter), type, network.GetLinkSpeed(adapter)) : DeviceSpec.None });
        }

        if (_monitor.Temperature is not null)
        {
            // The Disk card's disk comes before the other disks.
            TemperaturesCard.Show(TemperatureList.From(sensors, windowsDisk, LightTheme, _settings.Temperatures));
        }
    }

    /// <summary>The first adapter with a link, or else the first adapter; 0 if there is none. Entry 0 is all of them together.</summary>
    private static int ConnectedAdapterIndex(NetworkStats networks)
    {
        for (var i = 1; i < networks.Count; i++)
        {
            if (networks.GetLinkSpeed(i) > 0)
            {
                return i;
            }
        }

        return networks.Count > 1 ? 1 : 0;
    }

    /// <summary>What the Disk page shows of a disk beyond its counters.</summary>
    private sealed record DiskDetails(string? Type, IReadOnlyList<VolumeInfo> Volumes);
}
