using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.Dashboard;
using Windows.Foundation;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// A reading of the Progressive Day clock: how far through the day or the shift it is, the
/// clock, and the timeline, as the Progressive Day browser extension shows them.
/// </summary>
public sealed partial class ClockReading : UserControl
{
    private const double ZoomMilliseconds = 420;

    // The backlight, a glow behind the clock that breathes for as long as the clock shows: how far
    // it reaches past the clock, how soft its edge is, and how strong it is.
    private const double BacklightReachX = 20;
    private const double BacklightReachY = 10;
    private const double BacklightSoftness = 18;
    private const double BacklightCorner = 22;
    private const int BacklightLayers = 9;
    private const byte BacklightLayerAlpha = 8;


    private readonly Stopwatch _zoomClock = new();
    private PanelContent? _content;
    private long _now;
    private (double From, double To)? _shown;
    private (double From, double To)? _zoomFrom;
    private bool _zooming;
    private bool _showsClock = true;
    private bool _lit;
    private bool? _backlightLight;

    // The backlight breathes: down to dim and back every 2.4 seconds, slow, fast, slow each way.
    private readonly Pulse _breathing = new(new PulseCurve(2400, 1, 0.15));

    // The world clocks are dragged sideways into another order.
    private readonly ReorderDrag _worldDrag;
    private IReadOnlyList<WorldClockContent> _worldClocks = Array.Empty<WorldClockContent>();

    public ClockReading()
    {
        InitializeComponent();
        _worldDrag = new(WorldList, WorldSlot, horizontal: true, spacing: WorldList.Spacing, slotReach: new Thickness(12, 8, 12, 8), acrossLimit: 18);
        _worldDrag.Pressed += () => WorldClockPressed?.Invoke(this, EventArgs.Empty);
        _worldDrag.Moved += (from, to) =>
        {
            if (from < _worldClocks.Count && to < _worldClocks.Count)
            {
                WorldClockMoved?.Invoke(this, new(_worldClocks[from].Index, _worldClocks[to].Index));
            }
        };
        ActualThemeChanged += (_, _) => Redraw();
        ClockGroup.SizeChanged += (_, _) => LayOutBacklight();
        Unloaded += (_, _) =>
        {
            StopZoom();
            Breathe(false);
        };
        Loaded += (_, _) => Breathe(_lit);
    }

    /// <summary>Gets or sets whether the clock, and the world clocks with it, show beside the percent.</summary>
    public bool ShowsClock
    {
        get => _showsClock;
        set
        {
            _showsClock = value;
            var visibility = value ? Visibility.Visible : Visibility.Collapsed;
            Divider.Visibility = visibility;
            ClockGroup.Visibility = visibility;
            if (!value)
            {
                WorldGroup.Visibility = Visibility.Collapsed;
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the timeline is slim, as on the dashboard's panel: lower blocks, and a
    /// row for the shift line only while the day shows.
    /// </summary>
    public bool Slim
    {
        get => Timeline.Slim;
        set => Timeline.Slim = value;
    }

    /// <summary>
    /// Raised when a world clock was dragged to another place. The clocks show in the new order
    /// once the settings hold it.
    /// </summary>
    public event EventHandler<WorldClockMove>? WorldClockMoved;

    /// <summary>
    /// Raised when a world clock was pressed and not dragged. The clock takes the press, so
    /// whatever the reading stands on has to be told of it.
    /// </summary>
    public event EventHandler? WorldClockPressed;

    /// <summary>Shows the world clock with that name as with the mouse on it; for a picture.</summary>
    public bool ShowMouseOnClock(string name)
    {
        var clock = WorldList.Children.OfType<WorldClockView>().FirstOrDefault(view => view.ClockName == name);
        clock?.ShowMouseOn();
        return clock is not null;
    }

    /// <summary>Drags the world clock in one place to another, as a hand would (<c>--drag-clock</c>).</summary>
    public void RehearseClockDrag(int from, int to) => _worldDrag.Rehearse(from, to, new Point(14, -14));

    /// <summary>Gets whether there is a timeline to show; without work hours, Workday mode has none.</summary>
    public bool HasTimeline => _content?.Range is not null;

    private bool IsLight => ActualTheme == ElementTheme.Light;

    /// <summary>Shows the reading as it is at one moment.</summary>
    /// <param name="now">That moment, in milliseconds since 1970 UTC; it sets the beat of the blink.</param>
    /// <param name="zoom">Whether the timeline moves over to its new range; for a change of mode.</param>
    public void Show(PanelContent content, long now, bool zoom = false)
    {
        _content = content;
        _now = now;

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

        if (_showsClock)
        {
            ClockDigits.Text = content.ClockDigits;
            ClockDigits.Description = content.ClockText;
            SecondDigits.Text = content.SecondDigits;
            Meridiem.Visibility = content.Hour12 ? Visibility.Visible : Visibility.Collapsed;
            VisualStateManager.GoToState(this, content.IsAfternoon ? "Afternoon" : "Morning", useTransitions: false);
            ShowWorldClocks(content.WorldClocks);
        }

        // The timeline zooms only from a range that overlaps the new one, as the extension does.
        if (zoom && _shown is { } from && content.Range is { } to && from.From < to.End && to.Start < from.To && BlinkBeat.Allowed)
        {
            _zoomFrom = from;
            _zoomClock.Restart();
            if (!_zooming)
            {
                _zooming = true;
                CompositionTarget.Rendering += OnFrame;
            }
        }

        Timeline.Visibility = content.Range is null ? Visibility.Collapsed : Visibility.Visible;
        if (content.Range is null)
        {
            StopZoom();
            _shown = null;
        }

        DrawTimeline();
        SetBacklight(_showsClock);
    }

    /// <summary>Shows a clock for each time zone chosen in the settings, between the reading and the local clock.</summary>
    private void ShowWorldClocks(IReadOnlyList<WorldClockContent> clocks)
    {
        WorldGroup.Visibility = clocks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (WorldList.Children.Count != clocks.Count)
        {
            // A clock was added or removed while one was held: there is no telling where it would land.
            _worldDrag.Cancel();
        }

        while (WorldList.Children.Count > clocks.Count)
        {
            WorldList.Children.RemoveAt(WorldList.Children.Count - 1);
        }

        while (WorldList.Children.Count < clocks.Count)
        {
            var view = new WorldClockView();
            _worldDrag.Attach(view, view);
            WorldList.Children.Add(view);
        }

        _worldClocks = clocks;
        for (var i = 0; i < clocks.Count; i++)
        {
            var view = (WorldClockView)WorldList.Children[i];
            view.CanMove = clocks.Count > 1;
            view.Show(clocks[i]);
        }
    }

    private void Redraw()
    {
        if (_content is not null)
        {
            DrawTimeline();
        }

        if (_lit)
        {
            LayOutBacklight();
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
        Timeline.HasShiftLine = !Timeline.Slim || content.IsDay;
        Timeline.Show(content.Timeline(range.From, range.To, dark: !IsLight), PanelPalette.For(IsLight), content.MeterLabel, content.Percent, _now);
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

    /// <summary>Lights the clock from behind, or stops; the light is on whenever the clock shows.</summary>
    private void SetBacklight(bool lit)
    {
        if (lit == _lit)
        {
            return;
        }

        _lit = lit;
        Backlight.Visibility = lit ? Visibility.Visible : Visibility.Collapsed;
        if (lit)
        {
            LayOutBacklight();
        }

        Breathe(lit);
    }

    /// <summary>
    /// Draws the glow as rounded boxes one inside the other, each faint, so that together they
    /// fade out towards the edge as a blurred box does.
    /// </summary>
    private void LayOutBacklight()
    {
        if (!_lit || ClockGroup.ActualWidth <= 0)
        {
            return;
        }

        if (Backlight.Children.Count != BacklightLayers || _backlightLight != IsLight)
        {
            _backlightLight = IsLight;
            var brush = PanelPalette.For(IsLight).ProgressGradient(BacklightLayerAlpha);
            Backlight.Children.Clear();
            for (var i = 0; i < BacklightLayers; i++)
            {
                Backlight.Children.Add(new Rectangle { Fill = brush });
            }
        }

        var width = ClockGroup.ActualWidth;
        var height = ClockGroup.ActualHeight;
        for (var i = 0; i < BacklightLayers; i++)
        {
            // From the softness outside the glow's edge to the same way inside it.
            var outside = BacklightSoftness - (i * 2 * BacklightSoftness / (BacklightLayers - 1));
            var layer = (Rectangle)Backlight.Children[i];
            var size = new Size(
                Math.Max(0, width + (2 * (BacklightReachX + outside))),
                Math.Max(0, height + (2 * (BacklightReachY + outside))));
            layer.Width = size.Width;
            layer.Height = size.Height;
            layer.RadiusX = layer.RadiusY = Math.Max(2, Math.Min(BacklightCorner + outside, Math.Min(size.Width, size.Height) / 2));
            Canvas.SetLeft(layer, -(BacklightReachX + outside));
            Canvas.SetTop(layer, -(BacklightReachY + outside));
        }
    }

    /// <summary>Starts or stops the backlight's breathing. With animations off in Windows it stays lit.</summary>
    private void Breathe(bool on)
    {
        _breathing.Stop();
        Backlight.Opacity = 1;
        if (on && IsLoaded && BlinkBeat.Allowed)
        {
            _breathing.Start(Backlight, 0);
        }
    }

    // Slow, fast, slow: the extension's ease for the zoom.
    private static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - (Math.Pow((-2 * t) + 2, 3) / 2);
}
