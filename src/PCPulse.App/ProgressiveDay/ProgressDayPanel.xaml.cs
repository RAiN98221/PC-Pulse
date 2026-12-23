using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PCPulse.Clock;
using Windows.UI.ViewManagement;
using VirtualKey = Windows.System.VirtualKey;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// The Progressive Day panel at the top of the dashboard: how far through the day or the shift
/// it is, the clock, and the timeline, as the Progressive Day browser extension shows them.
/// </summary>
public sealed partial class ProgressDayPanel : UserControl
{
    private const double ZoomMilliseconds = 420;

    private static readonly UISettings UserSettings = new();

    private readonly Stopwatch _zoomClock = new();
    private PanelContent? _content;
    private long _now;
    private (double From, double To)? _shown;
    private (double From, double To)? _zoomFrom;
    private bool _zooming;
    private bool _showing;

    public ProgressDayPanel()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Canvas.SetLeft(Key, e.NewSize.Width - 2 - 24 - Key.Width);
        ActualThemeChanged += (_, _) => Redraw();
        Unloaded += (_, _) => StopZoom();
        KeyDown += OnKeyDown;
    }

    /// <summary>Raised when Day or Workday is pressed.</summary>
    public event EventHandler<ClockMode>? ModeRequested;

    private bool IsLight => ActualTheme == ElementTheme.Light;

    /// <summary>Shows the panel as it is at one moment.</summary>
    /// <param name="now">That moment, in milliseconds since 1970 UTC; it sets the beat of the blink.</param>
    /// <param name="zoom">Whether the timeline moves over to its new range; for a change of mode.</param>
    public void Show(PanelContent content, long now, bool zoom = false)
    {
        _content = content;
        _now = now;

        // Not a press of Day or Workday: the switch is being set to what is showing.
        _showing = true;
        DayMode.IsChecked = content.IsDay;
        WorkdayMode.IsChecked = !content.IsDay;
        _showing = false;

        PercentGroup.Visibility = content.ShowPercent ? Visibility.Visible : Visibility.Collapsed;
        PercentDigits.Text = content.PercentDigits;
        PercentDigits.Description = $"{content.Percent}% {content.Unit}";
        Unit.Text = content.Unit.ToUpperInvariant().Replace(' ', '\n');
        TagChip.Visibility = content.Tag.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        // Shown in capitals; a screen reader gets the words as written.
        TagText.Text = content.Tag.ToUpperInvariant();
        AutomationProperties.SetName(TagText, content.Tag);
        StateText.Visibility = content.ShowPercent ? Visibility.Collapsed : Visibility.Visible;
        StateText.Text = content.State.ToUpperInvariant();
        AutomationProperties.SetName(StateText, content.State);

        ClockDigits.Text = content.ClockDigits;
        ClockDigits.Description = content.ClockText;
        SecondDigits.Text = content.SecondDigits;
        Meridiem.Visibility = content.Hour12 ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, content.IsAfternoon ? "Afternoon" : "Morning", useTransitions: false);

        // The timeline zooms only from a range that overlaps the new one, as the extension does.
        if (zoom && _shown is { } from && content.Range is { } to && from.From < to.End && to.Start < from.To && UserSettings.AnimationsEnabled)
        {
            _zoomFrom = from;
            _zoomClock.Restart();
            if (!_zooming)
            {
                _zooming = true;
                CompositionTarget.Rendering += OnFrame;
            }
        }

        var hasTimeline = content.Range is not null;
        Timeline.Visibility = hasTimeline ? Visibility.Visible : Visibility.Collapsed;
        KeyButton.Visibility = hasTimeline ? Visibility.Visible : Visibility.Collapsed;
        if (!hasTimeline)
        {
            StopZoom();
            _shown = null;
            ShowKey(false);
        }

        DrawTimeline();
        DrawKey();
    }

    private void Redraw()
    {
        if (_content is not null)
        {
            DrawTimeline();
            DrawKey();
        }
    }

    private void DrawTimeline()
    {
        if (_content is not { Range: { } target } content)
        {
            return;
        }

        (double From, double To) range = (target.Start, target.End);
        if (_zoomFrom is { } from)
        {
            var progress = _zoomClock.Elapsed.TotalMilliseconds / ZoomMilliseconds;
            if (progress < 1)
            {
                var eased = Ease(Math.Max(0, progress));
                range = (from.From + ((range.From - from.From) * eased), from.To + ((range.To - from.To) * eased));
            }
            else
            {
                StopZoom();
            }
        }

        _shown = range;
        Timeline.Show(content.Timeline(range.From, range.To, dark: !IsLight), PanelPalette.For(IsLight), content.MeterLabel, content.Percent, _now);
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

    private void OnFrame(object? sender, object e) => DrawTimeline();

    private void StopZoom()
    {
        _zoomFrom = null;
        if (_zooming)
        {
            _zooming = false;
            CompositionTarget.Rendering -= OnFrame;
        }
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

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && Key.Visibility == Visibility.Visible)
        {
            ShowKey(false);
            KeyButton.Focus(FocusState.Programmatic);
            e.Handled = true;
        }
    }

    // Slow, fast, slow: the extension's ease for the zoom.
    private static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - (Math.Pow((-2 * t) + 2, 3) / 2);
}
