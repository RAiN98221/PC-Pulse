using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Win32;
using PCPulse.Kiosk;
using Windows.Graphics;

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
    private readonly DispatcherQueueTimer _displaysSettled;
    private bool _wanted = true;
    private bool _windowPlaced;
    private bool _quitting;

    public MainWindow(KioskOptions options)
    {
        _options = options;
        InitializeComponent();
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

    public void CloseForQuit()
    {
        _quitting = true;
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
