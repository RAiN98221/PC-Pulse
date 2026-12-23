using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using PCPulse.Clock;
using Windows.Foundation;
using Windows.UI;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// The colours of the timeline in one theme, for the parts that are drawn in code. They are
/// read from the app's palette (Themes/Palette.xaml), so each colour is written down once.
/// </summary>
internal sealed class PanelPalette
{
    private static PanelPalette? _dark;
    private static PanelPalette? _light;

    private readonly Dictionary<ScaleColor, Brush> _scale;
    private readonly Dictionary<BlockKind, StripeStyle> _stripes;
    private readonly Dictionary<ClockColor, Brush> _progress = [];

    private PanelPalette(bool light)
    {
        Light = light;
        Color Named(string key) => Find(key, light);

        BlockOff = new SolidColorBrush(Named("PulsePanelBlockBrush"));
        var shift = Named("PulsePanelShiftBrush");
        Shift = new SolidColorBrush(shift);
        _scale = new()
        {
            [ScaleColor.Label] = new SolidColorBrush(Named("PulsePanelLabelBrush")),
            [ScaleColor.LabelPast] = new SolidColorBrush(Named("PulsePanelLabelPastBrush")),
            [ScaleColor.Tick] = new SolidColorBrush(Named("PulsePanelTickBrush")),
            [ScaleColor.TickPast] = new SolidColorBrush(Named("PulsePanelTickPastBrush")),
            [ScaleColor.Shift] = Shift,
            [ScaleColor.ShiftPast] = new SolidColorBrush(Named("PulsePanelShiftPastBrush")),
            [ScaleColor.Alarm] = new SolidColorBrush(Named("PulsePanelAlarmBrush")),
        };

        var lit = new SolidColorBrush(Named("PulsePanelStripeLitBrush"));
        var litGap = new SolidColorBrush(Named("PulsePanelStripeLitGapBrush"));
        _stripes = new()
        {
            [BlockKind.Break] = new(new SolidColorBrush(Named("PulsePanelStripeBrush")), new SolidColorBrush(Named("PulsePanelStripeGapBrush")), 6),
            [BlockKind.BreakPassed] = new(lit, litGap, 6),
            [BlockKind.BreakNow] = new(new SolidColorBrush(Named("PulsePanelTextBrush")), litGap, 4),
        };
        KeyStripes = new(lit, litGap, 4);
    }

    public bool Light { get; }

    /// <summary>A block of the bar that is not lit.</summary>
    public Brush BlockOff { get; }

    /// <summary>The line under the day's bar that shows a shift.</summary>
    public Brush Shift { get; }

    /// <summary>The key's sample of a break.</summary>
    public StripeStyle KeyStripes { get; }

    public static PanelPalette For(bool light) => light ? _light ??= new(true) : _dark ??= new(false);

    public Brush Scale(ScaleColor color) => _scale[color];

    /// <summary>The stripes of a break's block.</summary>
    public StripeStyle Stripes(BlockKind kind) => _stripes[kind];

    /// <summary>The brush for a progress colour; the bar has at most 48 of them at a time.</summary>
    public Brush Progress(ClockColor color)
    {
        if (!_progress.TryGetValue(color, out var brush))
        {
            if (_progress.Count > 512)
            {
                _progress.Clear();
            }

            brush = new SolidColorBrush(Color.FromArgb(255, color.R, color.G, color.B));
            _progress[color] = brush;
        }

        return brush;
    }

    /// <summary>The progress colour at a point of the bar, 0 to 1.</summary>
    public Brush Progress(double position) => Progress(ProgressClock.ProgressColor(position, !Light));

    /// <summary>The bar's colours from start to end: solid for the key, faint for the clock's backlight.</summary>
    public Brush ProgressGradient(byte alpha = 255)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        foreach (var stop in new[] { 0, 0.5, 1 })
        {
            var color = ProgressClock.ProgressColor(stop, !Light);
            brush.GradientStops.Add(new GradientStop { Offset = stop, Color = Color.FromArgb(alpha, color.R, color.G, color.B) });
        }

        return brush;
    }

    private static Color Find(string key, bool light)
    {
        var theme = light ? "Light" : "Default";
        foreach (var dictionary in Application.Current.Resources.MergedDictionaries)
        {
            if (dictionary.ThemeDictionaries.TryGetValue(theme, out var themed)
                && themed is ResourceDictionary colors
                && colors.TryGetValue(key, out var value)
                && value is SolidColorBrush brush)
            {
                return brush.Color;
            }
        }

        throw new KeyNotFoundException($"The palette has no {key} for the {theme} theme.");
    }
}

/// <summary>A break's stripes: their colour, the colour between them, and how wide each is.</summary>
internal sealed record StripeStyle(Brush Stripe, Brush Gap, double Width);

/// <summary>
/// The shapes of a break: diagonal stripes over a block and dots along the shift's line. They
/// are drawn as plain shapes. A repeating gradient brush would be less to draw, but with one on
/// the dashboard a picture of it (<c>--snapshot</c>) comes out with parts at half brightness.
/// </summary>
internal static class StripeShapes
{
    /// <summary>
    /// Lines for stripes that rise to the right over a box, each <paramref name="stripe"/> wide
    /// with as much between them, starting at the top left corner. Stroke them
    /// <paramref name="stripe"/> thick and clip them to the box.
    /// </summary>
    public static Geometry Diagonal(double width, double height, double stripe)
    {
        var lines = new GeometryGroup();
        var step = Math.Sqrt(2) * 2 * stripe;
        for (var across = step / 4; across < width + height + stripe; across += step)
        {
            // The line through (across, 0) and (0, across), run past the box at both ends.
            lines.Children.Add(new LineGeometry
            {
                StartPoint = new Point(across + stripe, -stripe),
                EndPoint = new Point(-stripe, across + stripe),
            });
        }

        return lines;
    }

    /// <summary>Dots for a line <paramref name="width"/> long and 6 px high: 4 px on, 6 px off.</summary>
    public static Geometry Dotted(double width)
    {
        const double On = 4, Period = 10, Height = 6;
        var dots = new GeometryGroup();
        for (double x = 0; x < width; x += Period)
        {
            dots.Children.Add(new RectangleGeometry { Rect = new Rect(x, 0, Math.Min(On, width - x), Height) });
        }

        return dots;
    }
}
