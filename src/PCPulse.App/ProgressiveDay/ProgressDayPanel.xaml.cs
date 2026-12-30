using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using PCPulse.Clock;
using VirtualKey = Windows.System.VirtualKey;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// The Progressive Day panel at the top of the dashboard: how far through the day or the shift
/// it is, the clock, and the timeline, as the Progressive Day browser extension shows them.
/// While an alarm rings, its banner takes the header's place until it is dismissed.
/// </summary>
public sealed partial class ProgressDayPanel : UserControl
{
    private PanelContent? _content;
    private AlarmContent? _alarm;
    private bool _showing;

    public ProgressDayPanel()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Canvas.SetLeft(Key, e.NewSize.Width - 2 - 24 - Key.Width);
        ActualThemeChanged += (_, _) => DrawKey();
        KeyDown += OnKeyDown;

        // The reading has no face of its own to light, so the panel shows when the mouse is on it.
        DetailsButton.RegisterPropertyChangedCallback(ButtonBase.IsPointerOverProperty, (_, _) => LightPanel());
        DetailsButton.RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, (_, _) => LightPanel());

        // A world clock takes its own presses, to be dragged. One that isn't dragged opens the page, as the reading does.
        Reading.WorldClockPressed += (_, _) => OnDetails(this, new RoutedEventArgs());
        Reading.WorldClockMoved += (_, move) => WorldClockMoved?.Invoke(this, move);
    }

    /// <summary>Raised when a world clock was dragged to another place among the clocks.</summary>
    public event EventHandler<WorldClockMove>? WorldClockMoved;

    /// <summary>Shows the world clock with that name as with the mouse on it, and the panel with it; for a picture.</summary>
    public bool ShowMouseOnClock(string name)
    {
        if (!Reading.ShowMouseOnClock(name))
        {
            return false;
        }

        VisualStateManager.GoToState(this, "PanelLit", useTransitions: false);
        return true;
    }

    /// <summary>Drags the world clock in one place to another, as a hand would (<c>--drag-clock</c>).</summary>
    public void RehearseClockDrag(int from, int to) => Reading.RehearseClockDrag(from, to);

    /// <summary>Shows the panel as with the mouse on the reading, if that is the button given; for a picture.</summary>
    public void ShowMouseOn(Control button)
    {
        if (ReferenceEquals(button, DetailsButton))
        {
            VisualStateManager.GoToState(this, "PanelLit", useTransitions: false);
        }
    }

    private void LightPanel() => VisualStateManager.GoToState(
        this,
        DetailsButton.IsPressed ? "PanelPressed" : DetailsButton.IsPointerOver ? "PanelLit" : "PanelAtRest",
        useTransitions: true);

    /// <summary>Raised when Day or Workday is pressed.</summary>
    public event EventHandler<ClockMode>? ModeRequested;

    /// <summary>Raised when the reading or the timeline is pressed, to open the Progressive Day page.</summary>
    public event EventHandler? DetailsRequested;

    /// <summary>Raised when the gear is pressed, to open the settings.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>Raised when the full-screen button is pressed, with what is asked for: full screen, or a window.</summary>
    public event EventHandler<bool>? FullScreenRequested;

    /// <summary>Sets what the full-screen button shows: whether the dashboard fills its display now.</summary>
    public bool IsFullScreen
    {
        set
        {
            ScreenButton.IsChecked = value;
            ToolTipService.SetToolTip(ScreenButton, value ? "Exit full screen (F11)" : "Full screen (F11)");
        }
    }

    /// <summary>Raised when the ringing alarm's Dismiss is pressed.</summary>
    public event EventHandler? AlarmDismissed;

    private bool IsLight => ActualTheme == ElementTheme.Light;

    /// <summary>Shows the panel as it is at one moment.</summary>
    /// <param name="now">That moment, in milliseconds since 1970 UTC; it sets the beat of the blink.</param>
    /// <param name="zoom">Whether the timeline moves over to its new range; for a change of mode.</param>
    /// <param name="alarm">The alarm that is ringing, if one is.</param>
    public void Show(PanelContent content, long now, bool zoom = false, AlarmContent? alarm = null)
    {
        _content = content;

        // Not a press of Day or Workday: the switch is being set to what is showing.
        _showing = true;
        DayMode.IsChecked = content.IsDay;
        WorkdayMode.IsChecked = !content.IsDay;
        _showing = false;

        Reading.Show(content, now, zoom);
        KeyButton.Visibility = Reading.HasTimeline ? Visibility.Visible : Visibility.Collapsed;
        if (!Reading.HasTimeline)
        {
            ShowKey(false);
        }

        ShowAlarm(alarm);
        DrawKey();
    }

    /// <summary>Moves the keyboard to the reading, which opens the Progressive Day page; for the way back from it.</summary>
    public void TakeFocus() => DetailsButton.Focus(FocusState.Programmatic);

    /// <summary>Moves the keyboard to the settings button, on the way back from the settings.</summary>
    public void FocusSettings() => SettingsButton.Focus(FocusState.Programmatic);

    /// <summary>The gear, which the settings open out of.</summary>
    public FrameworkElement SettingsAnchor => SettingsButton;

    /// <summary>Moves the keyboard to the ringing alarm's Dismiss.</summary>
    public void FocusDismiss()
    {
        if (_alarm is not null)
        {
            DismissButton.Focus(FocusState.Programmatic);
        }
    }

    private void ShowAlarm(AlarmContent? alarm)
    {
        if (alarm == _alarm)
        {
            return;
        }

        _alarm = alarm;
        Header.Visibility = alarm is null ? Visibility.Visible : Visibility.Collapsed;
        AlarmBanner.Visibility = alarm is null ? Visibility.Collapsed : Visibility.Visible;
        if (alarm is null)
        {
            return;
        }

        // The header's key can't be reached while the banner is in its place.
        ShowKey(false);
        AlarmDigits.Text = alarm.Digits;
        AlarmMeridiem.Visibility = alarm.Hour12 ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, alarm.IsAfternoon ? "AlarmAfternoon" : "AlarmMorning", useTransitions: false);
        AutomationProperties.SetName(AlarmTitle, alarm.Announcement);
        FrameworkElementAutomationPeer.FromElement(AlarmTitle)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void DrawKey()
    {
        if (_content is not { } content)
        {
            return;
        }

        var palette = PanelPalette.For(IsLight);
        KeyNow.Fill = palette.Progress(0.5);
        KeyNowDim.Fill = palette.Progress(0.5);
        KeyFill.Fill = palette.ProgressGradient();
        var stripes = palette.KeyStripes;
        KeyStripes.Background = stripes.Gap;
        KeyStripeLines.Stroke = stripes.Stripe;
        KeyStripeLines.StrokeThickness = stripes.Width;
        KeyStripeLines.Data ??= StripeShapes.Diagonal(KeyStripes.Width, KeyStripes.Height, stripes.Width);
        KeyDotted.Fill = palette.Shift;
        KeyDotted.Data ??= StripeShapes.Dotted(50);
        KeyFillText.Text = content.IsDay ? "Time passed" : "Time worked";

        var day = content.IsDay ? Visibility.Visible : Visibility.Collapsed;
        var workday = content.IsDay ? Visibility.Collapsed : Visibility.Visible;
        KeyDayShift.Visibility = day;
        KeyDayBreak.Visibility = day;
        KeyWorkBreak.Visibility = workday;
        KeyShiftEnds.Visibility = workday;
    }

    private void ShowKey(bool open)
    {
        KeyButton.IsChecked = open;
        Key.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
    }

    // Checked, not Click, so that a screen reader's "select" works as a press does.
    private void OnDayChecked(object sender, RoutedEventArgs e) => Request(ClockMode.Day);

    private void OnWorkdayChecked(object sender, RoutedEventArgs e) => Request(ClockMode.Workday);

    private void Request(ClockMode mode)
    {
        if (!_showing)
        {
            ModeRequested?.Invoke(this, mode);
        }
    }

    private void OnKeyToggled(object sender, RoutedEventArgs e) => ShowKey(KeyButton.IsChecked == true);

    private void OnDetails(object sender, RoutedEventArgs e)
    {
        ShowKey(false);
        DetailsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        ShowKey(false);
        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnScreen(object sender, RoutedEventArgs e)
    {
        ShowKey(false);
        FullScreenRequested?.Invoke(this, ScreenButton.IsChecked == true);
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => AlarmDismissed?.Invoke(this, EventArgs.Empty);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && Key.Visibility == Visibility.Visible)
        {
            ShowKey(false);
            KeyButton.Focus(FocusState.Programmatic);
            e.Handled = true;
        }
    }
}
