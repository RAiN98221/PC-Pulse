using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.Dashboard;
using Windows.Foundation;
using Windows.UI.Text;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// The graph of the cards and pages: the last minute as a square-cornered trace that is flat
/// for each second, with dim scan lines under it, a dotted row at each quarter of the scale and
/// a blinking square on the newest value, see <see cref="StepGraphLayout"/>. A second series is
/// a second trace on the same scale. The scale's labels stand at the left. One level of the
/// scale can be marked with a dashed line, such as a device's warning level.
/// </summary>
public sealed class StepGraph : UserControl
{
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);
    public static readonly DependencyProperty DotBrushProperty = Register<Brush?>(nameof(DotBrush), null);
    public static readonly DependencyProperty LabelBrushProperty = Register<Brush?>(nameof(LabelBrush), null);
    public static readonly DependencyProperty GutterWidthProperty = Register(nameof(GutterWidth), 0.0);
    public static readonly DependencyProperty GutterGapProperty = Register(nameof(GutterGap), 8.0);
    public static readonly DependencyProperty LabelFontSizeProperty = Register(nameof(LabelFontSize), 16.0);
    public static readonly DependencyProperty LabelCountProperty = Register(nameof(LabelCount), 3);
    public static readonly DependencyProperty DotEveryProperty = Register(nameof(DotEvery), 1);
    public static readonly DependencyProperty MarkProperty = Register(nameof(Mark), double.NaN);
    public static readonly DependencyProperty MarkBrushProperty = Register<Brush?>(nameof(MarkBrush), null);

    // Where a label's letters stand in a line as high as its size, as a part of that size.
    private const double LabelBaseline = 0.785;

    private static readonly FontFamily Narrow = new("Bahnschrift");

    private readonly Canvas _labels = new();
    private readonly Canvas _plot = new();
    private readonly Path _dots = new();
    private readonly Canvas _traces = new();
    private readonly Path _mark = new();
    private readonly Canvas _squares = new();
    private readonly List<SeriesMarks> _marks = [];
    private readonly List<TextBlock> _labelTexts = [];
    private IReadOnlyList<Brush?>? _strokes;
    private IReadOnlyList<IReadOnlyList<float>> _series = Array.Empty<IReadOnlyList<float>>();
    private double _max = 100;
    private Func<double, string> _formatLabel = ChartScale.CompactNumber;
    private (double Width, double Height, int Every) _dotted;
    private (double Height, double FontSize, double Gutter, Brush? Brush, string Texts) _labelsShown;

    public StepGraph()
    {
        IsTabStop = false;
        // The marked level lies over the traces, and the squares over everything.
        _plot.Children.Add(_dots);
        _plot.Children.Add(_traces);
        _plot.Children.Add(_mark);
        _plot.Children.Add(_squares);

        var root = new Grid();
        root.Children.Add(_labels);
        root.Children.Add(_plot);
        Content = root;
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>
    /// Gets or sets how many samples of the newest second have been taken, see
    /// <see cref="StepSeconds.NewestSamples"/>. The window sets it at each sample, for every
    /// graph: they all show histories that get their new value at the same moment.
    /// </summary>
    public static int NewestSamples { get; set; } = Monitoring.SampleHistory.PerSecond;

    /// <summary>Gets or sets the colour of the first series.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the colour of the second series, if there is one.</summary>
    public Brush? SecondStroke
    {
        get => (Brush?)GetValue(SecondStrokeProperty);
        set => SetValue(SecondStrokeProperty, value);
    }

    /// <summary>Gets or sets the colour of the dotted rows.</summary>
    public Brush? DotBrush
    {
        get => (Brush?)GetValue(DotBrushProperty);
        set => SetValue(DotBrushProperty, value);
    }

    public Brush? LabelBrush
    {
        get => (Brush?)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Gets or sets the room at the left for the scale's labels. With 0 the graph has none.</summary>
    public double GutterWidth
    {
        get => (double)GetValue(GutterWidthProperty);
        set => SetValue(GutterWidthProperty, value);
    }

    public double GutterGap
    {
        get => (double)GetValue(GutterGapProperty);
        set => SetValue(GutterGapProperty, value);
    }

    public double LabelFontSize
    {
        get => (double)GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>Gets or sets how many labels the scale has, spread evenly from its top to 0: 3, or 5 for one at each dotted row.</summary>
    public int LabelCount
    {
        get => (int)GetValue(LabelCountProperty);
        set => SetValue(LabelCountProperty, value);
    }

    /// <summary>Gets or sets which seconds get a dot in the dotted rows: every one, or on a small graph every few.</summary>
    public int DotEvery
    {
        get => (int)GetValue(DotEveryProperty);
        set => SetValue(DotEveryProperty, value);
    }

    /// <summary>Gets or sets a level to draw a dashed line at, as a part of the scale from 0 to 1. Not a number for none.</summary>
    public double Mark
    {
        get => (double)GetValue(MarkProperty);
        set => SetValue(MarkProperty, value);
    }

    public Brush? MarkBrush
    {
        get => (Brush?)GetValue(MarkBrushProperty);
        set => SetValue(MarkBrushProperty, value);
    }

    /// <summary>
    /// Shows new samples. Each series is one trace, oldest sample first, as a history gives
    /// them; <paramref name="axis"/> is the scale they are drawn against. Without
    /// <paramref name="strokes"/> the first trace is drawn in <see cref="Stroke"/> and the
    /// second in <see cref="SecondStroke"/>; with them, each takes its own colour.
    /// </summary>
    public void Show(IReadOnlyList<IReadOnlyList<float>> series, ChartAxis axis, Func<double, string>? formatLabel = null, IReadOnlyList<Brush?>? strokes = null)
    {
        _series = series;
        _strokes = strokes;
        _max = axis.Max;
        _formatLabel = formatLabel ?? ChartScale.CompactNumber;
        Redraw();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(StepGraph), new PropertyMetadata(defaultValue, static (d, _) => ((StepGraph)d).Redraw()));

    private void Redraw()
    {
        var hasScale = GutterWidth > 0;
        var left = hasScale ? GutterWidth + GutterGap : 0;
        var width = Math.Floor(ActualWidth - left);
        var height = Math.Floor(ActualHeight);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _plot.Margin = new Thickness(left, 0, 0, 0);
        DrawLabels(height, hasScale);

        var every = Math.Max(1, DotEvery);
        if (_dotted != (width, height, every))
        {
            _dotted = (width, height, every);
            GraphShapes.Draw(_dots, StepGraphLayout.DottedRows(width, height, every));
        }

        _dots.Fill = DotBrush;
        GraphShapes.Draw(_mark, StepGraphLayout.LevelLine(Mark, width, height));
        _mark.Fill = MarkBrush;

        var strokes = _strokes ?? new[] { Stroke, SecondStroke };
        while (_marks.Count < _series.Count)
        {
            var marks = new SeriesMarks(this);
            marks.AddTo(_traces, _squares);
            _marks.Add(marks);
        }

        // Marks left from a time with more series are hidden by drawing nothing in them.
        for (var i = 0; i < _marks.Count; i++)
        {
            var stroke = i < strokes.Count ? strokes[i] : null;
            var trace = i < _series.Count && stroke is not null
                ? StepGraphLayout.TraceOf(StepSeconds.From(_series[i], NewestSamples), _max, width, height, scan: i == 0)
                : StepTrace.None;
            _marks[i].Draw(trace, stroke);
        }
    }

    private void DrawLabels(double height, bool hasScale)
    {
        var count = hasScale ? Math.Max(2, LabelCount) : 0;
        while (_labelTexts.Count > count)
        {
            _labels.Children.Remove(_labelTexts[^1]);
            _labelTexts.RemoveAt(_labelTexts.Count - 1);
        }

        while (_labelTexts.Count < count)
        {
            var label = new TextBlock
            {
                FontFamily = Narrow,
                FontStretch = FontStretch.SemiCondensed,
                FontWeight = FontWeights.Bold,
                TextLineBounds = TextLineBounds.Tight,
                TextAlignment = TextAlignment.Right,
                TextWrapping = TextWrapping.NoWrap,
            };
            _labelTexts.Add(label);
            _labels.Children.Add(label);
        }

        // The scale is asked for with every sample and seldom changes.
        var texts = new string[count];
        for (var i = 0; i < count; i++)
        {
            texts[i] = _formatLabel(_max * (1 - ((double)i / (count - 1))));
        }

        var shown = (height, LabelFontSize, GutterWidth, LabelBrush, string.Join('\n', texts));
        if (shown == _labelsShown)
        {
            return;
        }

        _labelsShown = shown;
        for (var i = 0; i < count; i++)
        {
            var label = _labelTexts[i];
            label.Text = texts[i];
            label.FontSize = LabelFontSize;
            label.Foreground = LabelBrush;
            label.Width = GutterWidth;

            // A label has a line as high as its size, centred on its level and kept inside the
            // graph at the top and the bottom; its letters stand where a browser puts them in
            // that line. The text block is as tall as its capitals, so its bottom is that place.
            var size = LabelFontSize;
            label.Measure(new Size(GutterWidth, double.PositiveInfinity));
            var line = Math.Clamp((i * height / (count - 1)) - (size / 2), 0, Math.Max(0, height - size));
            Canvas.SetTop(label, Math.Round(line + (size * LabelBaseline)) - label.DesiredSize.Height);
        }
    }

    /// <summary>
    /// What is drawn for one series: the scan lines, the trace, and the square on its newest
    /// value. The newest second has shapes of its own, so that a sample within a second leaves
    /// the minute before it as it is drawn.
    /// </summary>
    private sealed class SeriesMarks
    {
        private readonly Path _scan = new() { Opacity = StepGraphLayout.ScanOpacity };
        private readonly Path _newestScan = new() { Opacity = StepGraphLayout.ScanOpacity };
        private readonly Path _line = new();
        private readonly Path _newestLine = new();
        private readonly Rectangle _now = new() { RadiusX = StepGraphLayout.SquareRadius, RadiusY = StepGraphLayout.SquareRadius };
        private readonly Blinker _blink;

        public SeriesMarks(FrameworkElement owner)
        {
            _blink = new Blinker(owner, _now, BlinkBeat.NewestLow);
        }

        public void AddTo(Canvas traces, Canvas squares)
        {
            traces.Children.Add(_scan);
            traces.Children.Add(_newestScan);
            traces.Children.Add(_line);
            traces.Children.Add(_newestLine);
            squares.Children.Add(_now);
        }

        public void Draw(StepTrace trace, Brush? stroke)
        {
            GraphShapes.Draw(_scan, trace.OlderScan);
            GraphShapes.Draw(_newestScan, trace.NewestScan);
            GraphShapes.Draw(_line, trace.OlderLine);
            GraphShapes.Draw(_newestLine, trace.NewestLine);
            _scan.Fill = _newestScan.Fill = _line.Fill = _newestLine.Fill = _now.Fill = stroke;
            GraphShapes.Place(_now, trace.Now);
            _blink.On = trace.Now is not null;
        }
    }
}
