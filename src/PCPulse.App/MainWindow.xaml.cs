using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.Win32;
using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Settings;
using VirtualKey = Windows.System.VirtualKey;
using Windows.Graphics;

namespace PCPulse;

/// <summary>
/// The dashboard. Full screen, it fills its display with no border or title bar and follows
/// that display: it hides while the display is unplugged and returns when it is back; asked to
/// open while the display is away, it shows in an ordinary window instead. Out of full screen
/// it is an ordinary window that can be moved to any display and sized, and is remembered
/// where it was left. It has no button on the taskbar; the notification-area icon opens it.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const int WindowedWidth = 1280;
    private const int WindowedHeight = 720;

    private readonly SystemMonitor _monitor;
    private readonly SimulationOptions _simulation;
    private readonly StartupRegistration _startup;
    private readonly DispatcherQueueTimer _displaysSettled;
    private readonly DispatcherQueueTimer _windowSettled;

    // Whether the dashboard fills its display. The command line's --windowed wins over the saved
    // choice until the user picks another.
    private bool _fullScreen;

    // What FullScreenChanged last told the button and the tray menu.
    private bool _shownFullScreen;
    private bool _wanted = true;
    private bool _windowPlaced;
    private bool _quitting;

    public MainWindow(KioskOptions options, SystemMonitor monitor, SimulationOptions simulation, SettingsStore settingsStore, StartupRegistration startup)
    {
        _simulation = simulation;
        _startup = startup;
        _settingsStore = settingsStore;
        _settings = settingsStore.Load();
        _diskDetails = new(ReadDiskDetails, DetailsAge, RedrawSoon);
        _networkDetails = new(ReadNetworkDetails, DetailsAge, RedrawSoon);

        // A disk's model and size don't change, so they are asked for once.
        _diskDevices = new(DiskDevices.Get, TimeSpan.FromDays(3650), RedrawSoon);
        _monitor = monitor;
        _displayId = options.DisplayFor(_settings.DisplayId);
        _fullScreen = !options.Windowed && _settings.FullScreen;
        _shownFullScreen = _fullScreen;
        _theme = options.ThemeFor(_settings.Theme);
        InitializeComponent();
        ApplyTheme();
        if (Content is FrameworkElement root)
        {
            // Temperature colours are worked out for the theme, so they are redone when it changes.
            root.ActualThemeChanged += (_, _) => UpdateView();

            // Escape, a keyboard's or a mouse's Back button: from a page back to the overview.
            // F11: into and out of full screen.
            root.KeyDown += (_, e) =>
            {
                if (e.Key == VirtualKey.F11)
                {
                    SetFullScreen(!FullScreen);
                    e.Handled = true;
                }
                else
                {
                    e.Handled = e.Key is VirtualKey.Escape or VirtualKey.GoBack && GoBack();
                }
            };
            root.PointerPressed += (_, e) => e.Handled = e.GetCurrentPoint(root).Properties.IsXButton1Pressed && GoBack();
        }

        CpuCard.Click += (_, _) => Open(DashboardView.Cpu);
        MemoryCard.Click += (_, _) => Open(DashboardView.Memory);
        GpuCard.Click += (_, _) => Open(DashboardView.Gpu);
        DiskCard.Click += (_, _) => Open(DashboardView.Disk);
        NetworkCard.Click += (_, _) => Open(DashboardView.Network);
        TemperaturesCard.Click += (_, _) => Open(DashboardView.Temperatures);
        StartClock();
        Open(options.StartView, moving: false);
        if (_simulation.MouseOn is { } name)
        {
            // Once the first view has been drawn, so its buttons are there to be found.
            _mouseOnWait = DispatcherQueue.CreateTimer();
            _mouseOnWait.Interval = TimeSpan.FromSeconds(1.5);
            _mouseOnWait.IsRepeating = false;
            _mouseOnWait.OnTick(() => ShowMouseOn(name));
            _mouseOnWait.Start();
        }

        if (_simulation.FocusOn is { } focused)
        {
            _focusWait = DispatcherQueue.CreateTimer();
            _focusWait.Interval = TimeSpan.FromSeconds(1.5);
            _focusWait.IsRepeating = false;
            _focusWait.OnTick(() => FindControl(focused)?.Focus(FocusState.Keyboard));
            _focusWait.Start();
        }

        if (_simulation.DragClock is { } drag)
        {
            // Once the clocks have been drawn and measured.
            _dragWait = DispatcherQueue.CreateTimer();
            _dragWait.Interval = TimeSpan.FromSeconds(1.5);
            _dragWait.IsRepeating = false;
            _dragWait.OnTick(() => RehearseClockDrag(drag.From, drag.To));
            _dragWait.Start();
        }

        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "PCPulse.ico"));

        // No button on the taskbar: the icon in the notification area opens the dashboard.
        AppWindow.IsShownInSwitchers = false;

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

        _windowSettled = DispatcherQueue.CreateTimer();
        _windowSettled.Interval = TimeSpan.FromMilliseconds(500);
        _windowSettled.IsRepeating = false;
        _windowSettled.OnTick(RememberWindow);

        // The cards are sampled and redrawn only while the dashboard is showing.
        _monitor.Sampled += OnSampled;
        AppWindow.Changed += (sender, args) =>
        {
            if (args.DidVisibilityChange)
            {
                SetSampling(sender.IsVisible && !_quitting);
                ShowClock();
            }

            if (args.DidVisibilityChange || args.DidPresenterChange)
            {
                ReportFullScreen();
            }

            // The ordinary window is remembered where the user leaves it, once it has stopped moving.
            if ((args.DidPositionChange || args.DidSizeChange) && IsOrdinaryWindow)
            {
                _windowSettled.Stop();
                _windowSettled.Start();
            }
        };

        // Plugging a display in or out reports several changes in a row; act once they stop.
        _displaysSettled = DispatcherQueue.CreateTimer();
        _displaysSettled.Interval = TimeSpan.FromMilliseconds(500);
        _displaysSettled.IsRepeating = false;
        _displaysSettled.OnTick(OnDisplaysChanged);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <summary>Gets whether the dashboard is on screen, not closed to the notification area.</summary>
    public bool IsShowing => AppWindow.IsVisible;

    /// <summary>
    /// Gets whether the dashboard fills a display: as it shows now, or while it is hidden, as it is
    /// set to. The two differ when it was opened in a window because its display is away.
    /// </summary>
    public bool FullScreen => AppWindow.IsVisible && !_quitting ? IsFullScreen : _fullScreen;

    /// <summary>Raised when the dashboard has gone into or out of full screen.</summary>
    public event EventHandler? FullScreenChanged;

    private bool IsFullScreen => AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;

    // Showing as a window with a title bar that is neither minimized nor maximized.
    private bool IsOrdinaryWindow => _windowPlaced && !_quitting && AppWindow.IsVisible
        && AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored };

    /// <summary>
    /// Makes the dashboard fill the display it is on, or turns it back into an ordinary window
    /// that can be moved to another display and sized. The choice is remembered.
    /// </summary>
    public void SetFullScreen(bool on)
    {
        // Asked to fill the display while set to but showing in a window, it still has to act.
        if (on == _fullScreen && on == FullScreen)
        {
            return;
        }

        _fullScreen = on;
        if (on)
        {
            // The display the window is on becomes the dashboard's display. If that is the one
            // chosen already, the choice stays as it was made, "primary" included.
            var window = IsOrdinaryWindow ? CurrentBounds() : null;
            var displays = Displays.GetAll();
            var display = AppWindow.IsVisible ? DisplayInfo.At(displays, CurrentBounds().Centre) : null;
            var other = display is { SavedId.Length: > 0 } && display != DisplayInfo.Find(displays, _displayId, _settings.DisplayAt)
                ? display
                : null;
            if (other is not null)
            {
                _displayId = other.SavedId;
            }

            UpdateSettings(settings => settings with
            {
                FullScreen = true,
                DisplayId = other is null ? settings.DisplayId : other.SavedId,
                DisplayAt = other is null ? settings.DisplayAt : new ScreenPoint(other.X, other.Y),
                Window = window ?? settings.Window,
            });
        }
        else
        {
            UpdateSettings(settings => settings with { FullScreen = false });
        }

        _wanted = true;
        if (!_quitting)
        {
            Place(orInAWindow: false, activate: true);
        }

        ReportFullScreen();
    }

    private void ReportFullScreen()
    {
        if (FullScreen != _shownFullScreen)
        {
            _shownFullScreen = FullScreen;
            FullScreenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Moves the ordinary window to a display chosen in the settings, to the middle of it.</summary>
    private void MoveWindowTo(DisplayInfo display)
    {
        if (IsOrdinaryWindow && DisplayInfo.At(Displays.GetAll(), CurrentBounds().Centre) != display)
        {
            CentreOn(display);
        }
    }

    private WindowBounds CurrentBounds() => new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);

    private void RememberWindow()
    {
        if (IsOrdinaryWindow)
        {
            var bounds = CurrentBounds();
            UpdateSettings(settings => settings with { Window = bounds });
        }
    }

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
    public Task SaveSnapshotAsync(string path) => Picture.SaveAsync(Content, path, 1920, 1080);

    // Kept, so the timers live until they have run.
    private DispatcherQueueTimer? _mouseOnWait;
    private DispatcherQueueTimer? _dragWait;
    private DispatcherQueueTimer? _focusWait;

    /// <summary>Drags a world clock to another place on whatever is showing that has them (<c>--drag-clock</c>).</summary>
    private void RehearseClockDrag(int from, int to)
    {
        switch (_view)
        {
            case DashboardView.Overview:
                ProgressDay.RehearseClockDrag(from, to);
                break;
            case DashboardView.Clock:
                _clockPage?.RehearseClockDrag(from, to);
                break;
            case DashboardView.Settings:
                _settingsPage?.RehearseClockDrag(from, to);
                break;
        }
    }

    /// <summary>Shows the button with that name as it looks with the mouse on it (<c>--mouse-on</c>).</summary>
    private void ShowMouseOn(string name)
    {
        // A world clock is no button; it is asked for as "<its name> clock".
        const string Clock = " clock";
        if (name.EndsWith(Clock, StringComparison.Ordinal))
        {
            var clock = name[..^Clock.Length];
            if (_view == DashboardView.Overview ? ProgressDay.ShowMouseOnClock(clock) : _view == DashboardView.Clock && _clockPage?.ShowMouseOnClock(clock) == true)
            {
                return;
            }
        }

        if (FindControl(name) is { } control)
        {
            // A switch that is on has a look of its own; Day / Workday and the like keep theirs apart.
            var on = control is ToggleButton { IsChecked: true } and not RadioButton ? "CheckedPointerOver" : "PointerOver";
            VisualStateManager.GoToState(control, on, useTransitions: false);
            ProgressDay.ShowMouseOn(control);
        }
    }

    /// <summary>The button, list or text box that shows under a name: the one a screen reader says, or the words on it.</summary>
    private Control? FindControl(string name)
    {
        var waiting = new Queue<DependencyObject>();
        waiting.Enqueue(Content);
        while (waiting.TryDequeue(out var element))
        {
            if (element is Control control and (ButtonBase or ComboBox or TextBox)
                && (AutomationProperties.GetName(control) == name || control is ContentControl { Content: string words } && words == name)
                && control.Visibility == Visibility.Visible)
            {
                return control;
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                waiting.Enqueue(VisualTreeHelper.GetChild(element, i));
            }
        }

        return null;
    }

    public void CloseForQuit()
    {
        _quitting = true;
        _monitor.Sampled -= OnSampled;
        SetSampling(false);
        StopClock();
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _displaysSettled.Stop();
        _windowSettled.Stop();
        Close();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.Post(() =>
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
        var display = _fullScreen ? DisplayInfo.Find(Displays.GetAll(), _displayId, _settings.DisplayAt) : null;
        if (display is not null)
        {
            MoveTo(display);
        }
        else if (orInAWindow || !_fullScreen)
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

        ReportFullScreen();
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

        // Leaving full screen, the window stays on the display it filled. AppWindow sizes are in physical pixels.
        var displays = Displays.GetAll();
        var here = AppWindow.IsVisible ? DisplayInfo.At(displays, CurrentBounds().Centre) : null;
        AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: true);

        // With no taskbar button a minimised window would have nowhere to go: closing hides it instead.
        presenter.IsMinimizable = false;
        if (_settings.Window is { } saved && saved.IsReachableOn(displays)
            && (here is null || DisplayInfo.At(displays, saved.Centre) == here))
        {
            // Where it was left. On the way to a display with another scaling Windows resizes the
            // window to match; asked again once it is there, the window takes the size as given.
            var bounds = new RectInt32(saved.X, saved.Y, saved.Width, saved.Height);
            AppWindow.MoveAndResize(bounds);
            if (AppWindow.Size != new SizeInt32(bounds.Width, bounds.Height) || AppWindow.Position != new PointInt32(bounds.X, bounds.Y))
            {
                AppWindow.MoveAndResize(bounds);
            }
        }
        else
        {
            CentreOn(here);
        }

        _windowPlaced = true;
    }

    /// <summary>Centres the window on a display, or on the main one, no larger than nine tenths of the room there.</summary>
    private void CentreOn(DisplayInfo? display)
    {
        var area = display is null
            ? DisplayArea.Primary.WorkArea
            : DisplayArea.GetFromPoint(new PointInt32(display.X + (display.Width / 2), display.Y + (display.Height / 2)), DisplayAreaFallback.Primary).WorkArea;
        AppWindow.Move(new PointInt32(area.X, area.Y));
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var fit = Math.Min(1.0, Math.Min(area.Width * 0.9 / (WindowedWidth * scale), area.Height * 0.9 / (WindowedHeight * scale)));
        AppWindow.ResizeClient(new SizeInt32((int)(WindowedWidth * scale * fit), (int)(WindowedHeight * scale * fit)));
        var size = AppWindow.Size;
        AppWindow.Move(new PointInt32(
            area.X + Math.Max(0, (area.Width - size.Width) / 2),
            area.Y + Math.Max(0, (area.Height - size.Height) / 2)));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
