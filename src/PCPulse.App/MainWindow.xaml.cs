using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Win32;
using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Pages;
using VirtualKey = Windows.System.VirtualKey;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace PCPulse;

/// <summary>
/// The dashboard. It fills the display named in the options, with no border or title bar, and
/// follows that display: it hides while the display is unplugged and returns when it is back.
/// Asked to open while the display is away, it shows in an ordinary window instead.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const int WindowedWidth = 1280;
    private const int WindowedHeight = 720;

    /// <summary>What the dashboard's cards show.</summary>
    private static readonly Metric[] CardMetrics = [Metric.Cpu, Metric.Memory, Metric.Gpu, Metric.Disk, Metric.Network, Metric.Temperature];

    private readonly KioskOptions _options;
    private readonly SystemMonitor _monitor;
    private readonly SimulationOptions _simulation;
    private readonly List<IDisposable> _sampling = [];
    private DashboardView _view = DashboardView.Overview;
    private IDisposable? _pageSampling;
    private CpuPage? _cpuPage;
    private readonly DispatcherQueueTimer _displaysSettled;
    private bool _wanted = true;
    private bool _windowPlaced;
    private bool _quitting;

    public MainWindow(KioskOptions options, SystemMonitor monitor, SimulationOptions simulation)
    {
        _simulation = simulation;
        _options = options;
        _monitor = monitor;
        InitializeComponent();
        if (Content is FrameworkElement root)
        {
            root.RequestedTheme = options.Theme switch
            {
                AppTheme.Light => ElementTheme.Light,
                AppTheme.Dark => ElementTheme.Dark,
                _ => ElementTheme.Default,
            };

            // Temperature colours are worked out for the theme, so they are redone when it changes.
            root.ActualThemeChanged += (_, _) => UpdateView();

            // Escape, a keyboard's or a mouse's Back button: from a page back to the overview.
            root.KeyDown += (_, e) => e.Handled = e.Key is VirtualKey.Escape or VirtualKey.GoBack && GoBack();
            root.PointerPressed += (_, e) => e.Handled = e.GetCurrentPoint(root).Properties.IsXButton1Pressed && GoBack();
        }

        CpuCard.Click += (_, _) => Open(DashboardView.Cpu);
        Open(options.StartView);

        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "PCPulse.ico"));

        // Closing hides the window; PC Pulse keeps running in the tray until Quit.
        AppWindow.Closing += (sender, args) =>
        {
            if (!_quitting)
            {
                args.Cancel = true;
                _wanted = false;
                sender.Hide();
            }
        };

        // The cards are sampled and redrawn only while the dashboard is showing.
        _monitor.Sampled += OnSampled;
        AppWindow.Changed += (sender, args) =>
        {
            if (args.DidVisibilityChange)
            {
                SetSampling(sender.IsVisible && !_quitting);
            }
        };

        // Plugging a display in or out reports several changes in a row; act once they stop.
        _displaysSettled = DispatcherQueue.CreateTimer();
        _displaysSettled.Interval = TimeSpan.FromMilliseconds(500);
        _displaysSettled.IsRepeating = false;
        _displaysSettled.Tick += (_, _) => OnDisplaysChanged();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private bool IsFullScreen => AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    /// <summary>Shows the dashboard on its display, or stays hidden until that display is attached.</summary>
    public void ShowAtStartup() => Place(orInAWindow: false, activate: true);

    /// <summary>Shows the dashboard because the user asked for it, in a window if its display is away.</summary>
    public void ShowAndActivate()
    {
        _wanted = true;
        Place(orInAWindow: true, activate: true);
    }

    /// <summary>
    /// Saves a picture of the dashboard as it is drawn now, 1920×1080, as a PNG file. The dashboard
    /// draws it itself, so it also works while the PC is locked or the display is off.
    /// </summary>
    public async Task SaveSnapshotAsync(string path)
    {
        const int Width = 1920, Height = 1080;
        var picture = new RenderTargetBitmap();
        // RenderAsync takes sizes in layout units and multiplies them by the display's scale.
        var scale = Content.XamlRoot.RasterizationScale;
        await picture.RenderAsync(Content, (int)Math.Round(Width / scale), (int)Math.Round(Height / scale));
        var pixels = (await picture.GetPixelsAsync()).ToArray();

        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)picture.PixelWidth, (uint)picture.PixelHeight, 96, 96, pixels);
        await encoder.FlushAsync();

        var bytes = new byte[stream.Size];
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllBytesAsync(full, bytes);
    }

    public void CloseForQuit()
    {
        _quitting = true;
        _monitor.Sampled -= OnSampled;
        SetSampling(false);
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _displaysSettled.Stop();
        Close();
    }

    /// <summary>Shows the overview or a card's page. A card that has no page yet leaves the overview showing.</summary>
    private void Open(DashboardView view)
    {
        UserControl? page = view switch
        {
            DashboardView.Cpu => _cpuPage ??= Created(new CpuPage()),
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
        else if (from == DashboardView.Cpu)
        {
            DispatcherQueue.TryEnqueue(CpuCard.TakeFocus);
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

        var lightTheme = Content is FrameworkElement { ActualTheme: ElementTheme.Light };
        var sensors = _simulation.Apply(_monitor.Temperature?.Sensors ?? []);
        TemperatureReading? Temperature(TemperatureSensorKind kind, int index) =>
            sensors.FirstOrDefault(sensor => sensor.Kind == kind && sensor.Index == index) is { } sensor
                ? TemperatureReading.From(sensor, lightTheme)
                : null;

        if (_view == DashboardView.Cpu)
        {
            if (_monitor.Cpu is { } processor)
            {
                _cpuPage?.Show(CpuPageContent.From(
                    CpuStats.ProcessorName,
                    processor.Usage * 100,
                    processor.Speed,
                    processor.BaseSpeed,
                    processor.ProcessCount,
                    processor.ThreadCount,
                    processor.HandleCount,
                    CpuStats.Uptime,
                    CpuStats.LogicalProcessorCount,
                    processor.History.Snapshot(),
                    processor.CoreUsage,
                    processor.TopProcesses,
                    Temperature(TemperatureSensorKind.Cpu, 0)));
            }

            return;
        }

        if (_monitor.Cpu is { } cpu)
        {
            CpuCard.Show(CardContent.Percent("CPU", cpu.Usage * 100, CardText.Speed(cpu.Speed), cpu.History.Snapshot())
                with { Temperature = Temperature(TemperatureSensorKind.Cpu, 0) });
        }

        if (_monitor.Memory is { } memory)
        {
            MemoryCard.Show(CardContent.Percent("Memory", memory.Usage * 100, CardText.MemoryInUse(memory.Used, memory.Total), memory.History.Snapshot())
                with { Temperature = Temperature(TemperatureSensorKind.Memory, 0) });
        }

        if (_monitor.Gpu is { } gpu)
        {
            // The first adapter; PCs with several get a choice on the GPU page.
            GpuCard.Show(gpu.Count > 0
                ? CardContent.Percent("GPU", gpu.GetUsage(0) * 100, gpu.GetDisplayInfo(0).ShortName, gpu.GetHistory(0))
                    with { Temperature = Temperature(TemperatureSensorKind.Gpu, 0) }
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
                    with { Temperature = Temperature(TemperatureSensorKind.Disk, windowsDisk) });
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
            TemperaturesCard.Show(TemperatureList.From(sensors, windowsDisk, lightTheme));
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            _displaysSettled.Stop();
            _displaysSettled.Start();
        });

    private void OnDisplaysChanged()
    {
        if (_wanted && !_quitting)
        {
            // A window the user is looking at stays open; the full-screen dashboard waits for its display.
            Place(orInAWindow: AppWindow.IsVisible && !IsFullScreen, activate: false);
        }
    }

    private void Place(bool orInAWindow, bool activate)
    {
        var display = _options.Windowed ? null : DisplayInfo.Find(Displays.GetAll(), _options.DisplayId);
        if (display is not null)
        {
            MoveTo(display);
        }
        else if (orInAWindow || _options.Windowed)
        {
            UseWindow();
        }
        else
        {
            AppWindow.Hide();
            return;
        }

        if (activate)
        {
            Activate();
        }
        else
        {
            AppWindow.Show(activateWindow: false);
        }

        // Full screen only takes effect on a window that is showing.
        if (display is not null && !IsFullScreen)
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
    }

    /// <summary>Puts the window over the display, without a frame, ready to go full screen there.</summary>
    private void MoveTo(DisplayInfo display)
    {
        var bounds = new RectInt32(display.X, display.Y, display.Width, display.Height);
        if (IsFullScreen && AppWindow.Position == new PointInt32(bounds.X, bounds.Y)
            && AppWindow.Size == new SizeInt32(bounds.Width, bounds.Height))
        {
            return;
        }

        // A full-screen window fills the display it is on, so it has to be moved there as a plain
        // window. Without its frame, so no title bar shows for a moment before it goes full screen.
        AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
        ((OverlappedPresenter)AppWindow.Presenter).SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        AppWindow.MoveAndResize(bounds);
        _windowPlaced = false;
    }

    private void UseWindow()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } minimized)
        {
            minimized.Restore();
        }

        if (_windowPlaced && !IsFullScreen)
        {
            return;
        }

        // Centred on the primary display. AppWindow sizes are in physical pixels.
        AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
        ((OverlappedPresenter)AppWindow.Presenter).SetBorderAndTitleBar(hasBorder: true, hasTitleBar: true);
        var area = DisplayArea.Primary.WorkArea;
        AppWindow.Move(new PointInt32(area.X, area.Y));
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.ResizeClient(new SizeInt32((int)(WindowedWidth * scale), (int)(WindowedHeight * scale)));
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(
            area.X + Math.Max(0, (area.Width - size.Width) / 2),
            area.Y + Math.Max(0, (area.Height - size.Height) / 2)));
        _windowPlaced = true;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
