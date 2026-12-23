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
using PCPulse.Settings;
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

    private readonly KioskOptions _options;
    private readonly SystemMonitor _monitor;
    private readonly SimulationOptions _simulation;
    private readonly DispatcherQueueTimer _displaysSettled;
    private bool _wanted = true;
    private bool _windowPlaced;
    private bool _quitting;

    public MainWindow(KioskOptions options, SystemMonitor monitor, SimulationOptions simulation, SettingsStore settingsStore)
    {
        _simulation = simulation;
        _settingsStore = settingsStore;
        _settings = settingsStore.Load();
        _diskDetails = new(ReadDiskDetails, DetailsAge, RedrawSoon);
        _networkDetails = new(ReadNetworkDetails, DetailsAge, RedrawSoon);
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
        MemoryCard.Click += (_, _) => Open(DashboardView.Memory);
        GpuCard.Click += (_, _) => Open(DashboardView.Gpu);
        DiskCard.Click += (_, _) => Open(DashboardView.Disk);
        NetworkCard.Click += (_, _) => Open(DashboardView.Network);
        TemperaturesCard.Click += (_, _) => Open(DashboardView.Temperatures);
        StartClock();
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
                ShowClock();
            }
        };

        // Plugging a display in or out reports several changes in a row; act once they stop.
        _displaysSettled = DispatcherQueue.CreateTimer();
        _displaysSettled.Interval = TimeSpan.FromMilliseconds(500);
        _displaysSettled.IsRepeating = false;
        _displaysSettled.Tick += (_, _) => OnDisplaysChanged();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <summary>Gets whether the dashboard is on screen, not closed to the notification area.</summary>
    public bool IsShowing => AppWindow.IsVisible;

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
        StopClock();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _displaysSettled.Stop();
        Close();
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
