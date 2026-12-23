using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// The Progressive Day timeline: a scale of ticks and hours, the bar of 48 or 96 blocks with the one
/// the present is in blinking, and under the day's bar a line for each shift.
/// </summary>
public sealed class TimelineView : UserControl
{
    private const double ScaleHeight = 44;
    private const double LabelLineHeight = 26;

    // Bahnschrift sits a little higher in its line here than in a browser.
    private const double LabelNudge = 1.5;
    private const double MeterHeight = 52;
    private const double ShiftLineHeight = 20;
    private const int MostBlocks = TimelineContent.FineBlockCount;
    private const double BlinkMilliseconds = 1200;

    private static readonly UISettings UserSettings = new();
    private static readonly FontFamily Narrow = new("Bahnschrift");

    private readonly Canvas _scale = new() { Height = ScaleHeight };
    private readonly Canvas _meter = new() { Height = MeterHeight };
    private readonly Canvas _line = new() { Height = ShiftLineHeight };
    private readonly List<Rectangle> _ticks = [];
    private readonly List<TextBlock> _labels = [];
    private readonly List<Rectangle> _segments = [];
    private readonly List<Path> _dotted = [];
    private readonly List<Rectangle> _caps = [];
    private readonly Border[] _blocks = new Border[MostBlocks];
    private readonly Border[] _fills = new Border[MostBlocks];
    private readonly Path?[] _stripes = new Path?[MostBlocks];
    private readonly double[] _stripeWidths = new double[MostBlocks];
    private readonly Dictionary<(string Text, double Size, bool Bold), Size> _labelSizes = [];
    private readonly Storyboard _blink = new() { RepeatBehavior = RepeatBehavior.Forever };
    private readonly DoubleAnimationUsingKeyFrames _blinkFrames = new();

    private TimelineContent? _content;
    private PanelPalette? _palette;
    private double _width;
    private int _blinking = -1;
    private int _laidOut;

    public TimelineView()
    {
        IsTabStop = false;
        var rows = new Grid { RowSpacing = 4 };
        foreach (var (row, index) in new[] { _scale, _meter, _line }.Select((row, index) => (row, index)))
        {
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(row, index);
            rows.Children.Add(row);
        }

        for (var i = 0; i < _blocks.Length; i++)
        {
            // The block clips what is in it to its rounded corners: the fill, and a break's stripes.
            _fills[i] = new Border { Opacity = 0 };
            var layers = new Grid();
            layers.Children.Add(_fills[i]);
            _blocks[i] = new Border { Height = MeterHeight, Child = layers, Visibility = Visibility.Collapsed };
            _meter.Children.Add(_blocks[i]);
        }

        // The blink: down to 35% and back in 1.2 seconds, easing in and out both ways.
        _blinkFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = 1 });
        foreach (var (milliseconds, value) in new[] { (BlinkMilliseconds / 2, 0.35), (BlinkMilliseconds, 1.0) })
        {
            _blinkFrames.KeyFrames.Add(new SplineDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromMilliseconds(milliseconds),
                Value = value,
                KeySpline = new KeySpline { ControlPoint1 = new Point(0.42, 0), ControlPoint2 = new Point(0.58, 1) },
            });
        }

        Storyboard.SetTargetProperty(_blinkFrames, "Opacity");
        _blink.Children.Add(_blinkFrames);

        Content = rows;
        SizeChanged += (_, e) =>
        {
            _width = e.NewSize.Width;
            Draw(everything: true);
        };
    }

    /// <summary>Gets what the bar measures, for a screen reader: <c>Day progress</c> or <c>Workday progress</c>.</summary>
    public string Label { get; private set; } = string.Empty;

    /// <summary>Gets how far along the bar is, 0 to 100.</summary>
    public int Percent { get; private set; }

    /// <summary>Shows a timeline.</summary>
    /// <param name="blinkPhase">Where in its 1.2 seconds the blink is, from the clock, so that it keeps its beat from block to block.</param>
    internal void Show(TimelineContent content, PanelPalette palette, string label, int percent, double blinkPhase)
    {
        var everything = !ReferenceEquals(palette, _palette);
        var before = _content;
        _content = content;
        _palette = palette;
        Label = label;
        Percent = percent;
        Draw(everything, before);
        Blink(Array.FindIndex(content.Blocks.ToArray(), block => block.Current), blinkPhase);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void Draw(bool everything, TimelineContent? before = null)
    {
        if (_content is not { } content || _palette is not { } palette || _width <= 0)
        {
            return;
        }

        // Each second most of the timeline is as it was, so only the parts that changed are redrawn.
        if (everything || before is null || !content.Ticks.SequenceEqual(before.Ticks))
        {
            DrawTicks(content, palette);
        }

        if (everything || before is null || !content.Labels.SequenceEqual(before.Labels))
        {
            DrawLabels(content, palette);
        }

        if (everything || before is null || !content.Blocks.SequenceEqual(before.Blocks))
        {
            DrawBlocks(content, palette, everything);
        }

        if (everything || before is null || !content.Segments.SequenceEqual(before.Segments) || !content.Caps.SequenceEqual(before.Caps))
        {
            DrawShifts(content, palette);
        }
    }

    private void DrawTicks(TimelineContent content, PanelPalette palette)
    {
        Resize(_ticks, content.Ticks.Count, _scale, static () => new Rectangle());
        for (var i = 0; i < content.Ticks.Count; i++)
        {
            var tick = content.Ticks[i];
            var shape = _ticks[i];
            shape.Width = tick.Width;
            shape.Height = tick.Height;
            shape.Fill = palette.Scale(tick.Color);
            Canvas.SetLeft(shape, (tick.Position * _width) - (tick.Width / 2));
            Canvas.SetTop(shape, ScaleHeight - tick.Height);
        }
    }

    private void DrawLabels(TimelineContent content, PanelPalette palette)
    {
        Resize(_labels, content.Labels.Count, _scale, static () =>
        {
            // The scale is for the eye; a screen reader gets the bar's percent.
            var label = new TextBlock { FontFamily = Narrow, FontStretch = FontStretch.SemiCondensed };
            AutomationProperties.SetAccessibilityView(label, AccessibilityView.Raw);
            return label;
        });
        for (var i = 0; i < content.Labels.Count; i++)
        {
            var label = content.Labels[i];
            var text = _labels[i];
            text.Text = label.Text;
            text.FontSize = label.FontSize;
            text.FontWeight = label.Bold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.SemiBold;
            text.Foreground = palette.Scale(label.Color);

            // Centred on its tick, in a line 26 px high at the top of the scale.
            var key = (label.Text, label.FontSize, label.Bold);
            if (!_labelSizes.TryGetValue(key, out var size))
            {
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                size = text.DesiredSize;
                _labelSizes[key] = size;
            }

            Canvas.SetLeft(text, (label.Position * _width) - (size.Width / 2));
            Canvas.SetTop(text, ((LabelLineHeight - size.Height) / 2) + LabelNudge);
        }
    }

    private void DrawBlocks(TimelineContent content, PanelPalette palette, bool everything)
    {
        // Twice the blocks are each half as wide, so they sit closer and are rounded less.
        var count = Math.Min(_blocks.Length, content.Blocks.Count);
        var fine = count > Clock.ProgressClock.TimelineBlockCount;
        var margin = fine ? 2 : 3;
        var each = count > 0 ? _width / count : 0;
        var width = Math.Max(0, each - (2 * margin));
        if (everything || count != _laidOut)
        {
            _laidOut = count;
            var corners = new CornerRadius(fine ? 4 : 5);
            for (var i = 0; i < _blocks.Length; i++)
            {
                _blocks[i].Visibility = i < count ? Visibility.Visible : Visibility.Collapsed;
                _blocks[i].Width = width;
                _blocks[i].CornerRadius = corners;
                Canvas.SetLeft(_blocks[i], (i * each) + margin);
            }
        }

        for (var i = 0; i < count; i++)
        {
            var block = content.Blocks[i];

            if (block.Kind == BlockKind.Fill)
            {
                _blocks[i].Background = palette.BlockOff;
                _fills[i].Background = palette.Progress(block.Fill);
                _fills[i].Opacity = block.FillOpacity;
                if (_stripes[i] is { } unused)
                {
                    unused.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                var style = palette.Stripes(block.Kind);
                _blocks[i].Background = style.Gap;
                _fills[i].Opacity = 0;
                ShowStripes(i, width, style);
            }
        }
    }

    // A break's stripes over block `index`; the lines are made again only when their size changes.
    private void ShowStripes(int index, double width, StripeStyle style)
    {
        if (_stripes[index] is not { } lines)
        {
            // In a canvas, so that lines that run past the block don't make it any bigger.
            lines = new Path();
            var holder = new Canvas();
            holder.Children.Add(lines);
            ((Grid)_blocks[index].Child).Children.Add(holder);
            _stripes[index] = lines;
        }

        var size = (width * 1000) + style.Width;
        if (_stripeWidths[index] != size)
        {
            _stripeWidths[index] = size;
            lines.Data = StripeShapes.Diagonal(width, MeterHeight, style.Width);
        }

        lines.Stroke = style.Stripe;
        lines.StrokeThickness = style.Width;
        lines.Visibility = Visibility.Visible;
    }

    private void DrawShifts(TimelineContent content, PanelPalette palette)
    {
        // The shift is a solid line, and dotted through its break.
        var solid = content.Segments.Where(static segment => !segment.Break).ToArray();
        Resize(_segments, solid.Length, _line, static () => new Rectangle { Height = 6, RadiusX = 3, RadiusY = 3 });
        for (var i = 0; i < solid.Length; i++)
        {
            _segments[i].Width = Math.Max(0, solid[i].Width * _width);
            _segments[i].Fill = palette.Shift;
            Canvas.SetLeft(_segments[i], solid[i].Position * _width);
            Canvas.SetTop(_segments[i], 6);
        }

        var breaks = content.Segments.Where(static segment => segment.Break).ToArray();
        Resize(_dotted, breaks.Length, _line, static () => new Path());
        for (var i = 0; i < breaks.Length; i++)
        {
            _dotted[i].Data = StripeShapes.Dotted(Math.Max(0, breaks[i].Width * _width));
            _dotted[i].Fill = palette.Shift;
            Canvas.SetLeft(_dotted[i], breaks[i].Position * _width);
            Canvas.SetTop(_dotted[i], 6);
        }

        Resize(_caps, content.Caps.Count, _line, static () => new Rectangle { Width = 4, Height = 18, RadiusX = 2, RadiusY = 2 });
        for (var i = 0; i < content.Caps.Count; i++)
        {
            _caps[i].Fill = palette.Shift;
            Canvas.SetLeft(_caps[i], (content.Caps[i] * _width) - 2);
        }
    }

    private void Blink(int index, double phase)
    {
        if (index == _blinking)
        {
            return;
        }

        _blink.Stop();
        if (_blinking >= 0)
        {
            _blocks[_blinking].Opacity = 1;
        }

        _blinking = index;

        // With animations turned off in Windows the block stays lit.
        if (index >= 0 && UserSettings.AnimationsEnabled)
        {
            Storyboard.SetTarget(_blinkFrames, _blocks[index]);
            _blink.Begin();
            _blink.Seek(TimeSpan.FromMilliseconds(((phase % BlinkMilliseconds) + BlinkMilliseconds) % BlinkMilliseconds));
        }
    }

    // Makes the canvas hold `count` of the shapes in `shapes`, adding or removing at the end.
    private static void Resize<T>(List<T> shapes, int count, Canvas canvas, Func<T> create)
        where T : UIElement
    {
        while (shapes.Count > count)
        {
            canvas.Children.Remove(shapes[^1]);
            shapes.RemoveAt(shapes.Count - 1);
        }

        while (shapes.Count < count)
        {
            var shape = create();
            shapes.Add(shape);
            canvas.Children.Add(shape);
        }
    }

    /// <summary>Reads the bar out as a progress bar.</summary>
    private sealed partial class Peer(TimelineView owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider
    {
        public bool IsReadOnly => true;

        public double LargeChange => 0;

        public double Maximum => 100;

        public double Minimum => 0;

        public double SmallChange => 0;

        public double Value => owner.Percent;

        public void SetValue(double value)
        {
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ProgressBar;

        protected override string GetClassNameCore() => nameof(TimelineView);

        protected override string GetNameCore() => owner.Label;

        protected override bool IsContentElementCore() => true;

        protected override bool IsControlElementCore() => true;

        protected override object? GetPatternCore(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.RangeValue ? this : base.GetPatternCore(patternInterface);
    }
}
