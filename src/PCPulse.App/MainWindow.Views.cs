using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Pages;

namespace PCPulse;

/// <summary>What the dashboard shows: the overview with its cards, or one card's page, and keeping it up to date.</summary>
public sealed partial class MainWindow
{
    /// <summary>What the dashboard's cards show.</summary>
    private static readonly Metric[] CardMetrics = [Metric.Cpu, Metric.Memory, Metric.Gpu, Metric.Disk, Metric.Network, Metric.Temperature];

    private readonly List<IDisposable> _sampling = [];
    private DashboardView _view = DashboardView.Overview;
    private IDisposable? _pageSampling;
    private CpuPage? _cpuPage;
    private MemoryPage? _memoryPage;
    private GpuPage? _gpuPage;

    private bool LightTheme => Content is FrameworkElement { ActualTheme: ElementTheme.Light };

    /// <summary>Shows the overview or a card's page. A card that has no page yet leaves the overview showing.</summary>
    private void Open(DashboardView view)
    {
        UserControl? page = view switch
        {
            DashboardView.Cpu => _cpuPage ??= Created(new CpuPage()),
            DashboardView.Memory => _memoryPage ??= Created(new MemoryPage()),
            DashboardView.Gpu => _gpuPage ??= Created(new GpuPage()),
            _ => null,
        };
        var from = _view;
        _view = page is null ? DashboardView.Overview : view;

        PageHost.Children.Clear();
        if (page is not null)
        {
            PageHost.Children.Add(page);
        }

        PageHost.Visibility = page is null ? Visibility.Collapsed : Visibility.Visible;
        Overview.Visibility = page is null ? Visibility.Visible : Visibility.Collapsed;

        // The cards stay sampled under a page, so their minute of history is whole on the way back.
        _pageSampling?.Dispose();
        _pageSampling = _sampling.Count > 0 ? SubscribeFor(_view) : null;
        UpdateView();

        // The keyboard goes to the page's back button, and back to the card it was opened from.
        if (page is IDetailPage opened)
        {
            DispatcherQueue.TryEnqueue(opened.FocusBack);
        }
        else
        {
            DispatcherQueue.TryEnqueue(() => FocusCard(from));
        }
    }

    private T Created<T>(T page)
        where T : IDetailPage
    {
        page.BackRequested += (_, _) => GoBack();
        return page;
    }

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
    private void OnSampled(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(UpdateView);

    private void UpdateView()
    {
        if (_sampling.Count == 0)
        {
            return;
        }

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
            default:
                UpdateOverview(sensors);
                break;
        }
    }

    private TemperatureReading? Read(TemperatureSensor? sensor) =>
        sensor is null ? null : TemperatureReading.From(sensor, LightTheme);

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

    private void UpdateOverview(IReadOnlyList<TemperatureSensor> sensors)
    {
        if (_monitor.Cpu is { } cpu)
        {
            CpuCard.Show(CardContent.Percent("CPU", cpu.Usage * 100, CardText.Speed(cpu.Speed), cpu.History.Snapshot())
                with { Temperature = Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Cpu, 0)) });
        }

        if (_monitor.Memory is { } memory)
        {
            MemoryCard.Show(CardContent.Percent("Memory", memory.Usage * 100, CardText.MemoryInUse(memory.Used, memory.Total), memory.History.Snapshot())
                with { Temperature = Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Memory, 0)) });
        }

        if (_monitor.Gpu is { } gpu)
        {
            // The first adapter; PCs with several get a choice on the GPU page.
            GpuCard.Show(gpu.Count > 0
                ? CardContent.Percent("GPU", gpu.GetUsage(0) * 100, gpu.GetDisplayInfo(0).ShortName, gpu.GetHistory(0))
                    with { Temperature = Read(TemperatureSensors.ForGpu(sensors, gpu.GetDisplayInfo(0).Name)) }
                : CardContent.Unavailable("GPU", "No GPU found"));
        }

        var windowsDisk = -1;
        if (_monitor.Disk is { } disks)
        {
            if (disks.Count > 0)
            {
                // The disk Windows is on, until the settings window offers a choice.
                var disk = Math.Max(0, disks.GetDiskIndex(Path.GetPathRoot(Environment.SystemDirectory) ?? string.Empty));
                var instance = disks.GetInstanceName(disk);
                var name = DiskVolumes.GetDisplayName(instance);
                if (DiskVolumes.TryGetDiskNumber(instance, out var number))
                {
                    windowsDisk = number;
                }

                DiskCard.Title = name;
                DiskCard.Show(CardContent.Percent(name + " active time", disks.GetUsage(disk).ActiveTime * 100, "Active time", disks.GetHistory(disk).ActiveTime.Snapshot())
                    with { Temperature = Read(TemperatureSensors.Find(sensors, TemperatureSensorKind.Disk, windowsDisk)) });
            }
            else
            {
                DiskCard.Show(CardContent.Unavailable("Disk", "No disk found"));
            }
        }

        if (_monitor.Network is { } network)
        {
            // All adapters together, until the settings window offers a choice.
            var usage = network.GetNetworkUsage(0);
            var history = network.GetHistory(0);
            NetworkCard.Show(CardContent.Rates("Network", usage.Received, usage.Sent, history.Received.Snapshot(), history.Sent.Snapshot(), usage.Usage * 100));
        }

        if (_monitor.Temperature is not null)
        {
            // The disk Windows is on comes before the other disks, as on the Disk card.
            TemperaturesCard.Show(TemperatureList.From(sensors, windowsDisk, LightTheme));
        }
    }
}
