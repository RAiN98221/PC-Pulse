using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// A reading of the Progressive Day clock: how far through the day or the shift it is, the
/// clock, and the timeline, as the Progressive Day browser extension shows them.
/// </summary>
public sealed partial class ClockReading : UserControl
{
    private const double ZoomMilliseconds = 420;

    // The backlight: how far it reaches past the clock, how soft its edge is, and how strong it is.
    private const double BacklightReachX = 20;
    private const double BacklightReachY = 10;
    private const double BacklightSoftness = 18;
    private const double BacklightCorner = 22;
    private const int BacklightLayers = 9;
    private const byte BacklightLayerAlpha = 8;

    private static readonly UISettings UserSettings = new();

    private readonly Stopwatch _zoomClock = new();
    private PanelContent? _content;
    private long _now;
    private (double From, double To)? _shown;
    private (double From, double To)? _zoomFrom;
    private bool _zooming;
    private bool _showsClock = true;
    private bool _alarming;
    private bool? _backlightLight;
    private Storyboard? _breathing;

    public ClockReading()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => Redraw();
        ClockGroup.SizeChanged += (_, _) => LayOutBacklight();
        Unloaded += (_, _) =>
        {
            StopZoom();
            Breathe(false);
        };
        Loaded += (_, _) => Breathe(_alarming);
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

    /// <summary>Gets whether there is a timeline to show; without work hours, Workday mode has none.</summary>
    public bool HasTimeline => _content?.Range is not null;

    private bool IsLight => ActualTheme == ElementTheme.Light;

    /// <summary>Shows the reading as it is at one moment.</summary>
    /// <param name="now">That moment, in milliseconds since 1970 UTC; it sets the beat of the blink.</param>
    /// <param name="zoom">Whether the timeline moves over to its new range; for a change of mode.</param>
    /// <param name="alarming">Whether an alarm is ringing, which lights the clock from behind.</param>
    public void Show(PanelContent content, long now, bool zoom = false, bool alarming = false)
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

        Timeline.Visibility = content.Range is null ? Visibility.Collapsed : Visibility.Visible;
        if (content.Range is null)
        {
            StopZoom();
            _shown = null;
        }

        DrawTimeline();
        SetAlarming(alarming && _showsClock);
    }

    /// <summary>Shows a clock for each time zone chosen in the settings, between the reading and the local clock.</summary>
    private void ShowWorldClocks(IReadOnlyList<WorldClockContent> clocks)
    {
        WorldGroup.Visibility = clocks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        while (WorldList.Children.Count > clocks.Count)
        {
            WorldList.Children.RemoveAt(WorldList.Children.Count - 1);
        }

        while (WorldList.Children.Count < clocks.Count)
        {
            WorldList.Children.Add(new WorldClockView());
        }

        for (var i = 0; i < clocks.Count; i++)
        {
            ((WorldClockView)WorldList.Children[i]).Show(clocks[i]);
        }
    }

    private void Redraw()
    {
        if (_content is not null)
        {
            DrawTimeline();
        }

        if (_alarming)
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

    private void SetAlarming(bool alarming)
    {
        if (alarming == _alarming)
        {
            return;
        }

        _alarming = alarming;
        Backlight.Visibility = alarming ? Visibility.Visible : Visibility.Collapsed;
        if (alarming)
        {
            LayOutBacklight();
        }

        Breathe(alarming);
    }

    /// <summary>
    /// Draws the glow as rounded boxes one inside the other, each faint, so that together they
    /// fade out towards the edge as a blurred box does.
    /// </summary>
    private void LayOutBacklight()
    {
        if (!_alarming || ClockGroup.ActualWidth <= 0)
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

    /// <summary>The backlight breathes: down to dim and back every 2.4 seconds, unless animations are off.</summary>
    private void Breathe(bool on)
    {
        _breathing?.Stop();
        _breathing = null;
        Backlight.Opacity = 1;
        if (!on || !IsLoaded || !UserSettings.AnimationsEnabled)
        {
            return;
        }

        // Slow, fast, slow, each way. A key frame needs an ease of its own.
        static KeySpline Soft() => new() { ControlPoint1 = new Point(0.42, 0), ControlPoint2 = new Point(0.58, 1) };
        var animation = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = 1 });
        animation.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1200)), Value = 0.15, KeySpline = Soft() });
        animation.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2400)), Value = 1, KeySpline = Soft() });
        Storyboard.SetTarget(animation, Backlight);
        Storyboard.SetTargetProperty(animation, "Opacity");
        _breathing = new Storyboard();
        _breathing.Children.Add(animation);
        _breathing.Begin();
    }

    // Slow, fast, slow: the extension's ease for the zoom.
    private static double Ease(double t) => t < 0.5 ? 4 * t * t * t : 1 - (Math.Pow((-2 * t) + 2, 3) / 2);
}
