using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// The chart every page uses: smooth lines, each over a shaded area and with a dot on its newest
/// sample, and optionally a labelled scale with a grid line at each label. It is drawn like
/// PowerToys' line chart, at <see cref="SizeFactor"/> times its size.
/// </summary>
public sealed class LineChart : UserControl
{
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);
    public static readonly DependencyProperty GridBrushProperty = Register<Brush?>(nameof(GridBrush), null);
    public static readonly DependencyProperty LabelBrushProperty = Register<Brush?>(nameof(LabelBrush), null);
    public static readonly DependencyProperty AreaOpacityProperty = Register(nameof(AreaOpacity), 0.36);
    public static readonly DependencyProperty SizeFactorProperty = Register(nameof(SizeFactor), 2.6);
    public static readonly DependencyProperty GutterWidthProperty = Register(nameof(GutterWidth), 0.0);
    public static readonly DependencyProperty GutterGapProperty = Register(nameof(GutterGap), 8.0);
    public static readonly DependencyProperty LabelFontSizeProperty = Register(nameof(LabelFontSize), 16.0);
    public static readonly DependencyProperty GridThicknessProperty = Register(nameof(GridThickness), 2.0);
    public static readonly DependencyProperty CompactProperty = Register(nameof(Compact), true);
    public static readonly DependencyProperty ShowGridProperty = Register(nameof(ShowGrid), false);
    public static readonly DependencyProperty MarkerFactorProperty = Register(nameof(MarkerFactor), double.NaN);

    // Segoe UI's line is 1.33 times its size; labels are centred on their grid line.
    private const double LineHeightRatio = 1.33;

    private readonly Canvas _labels = new();
    private readonly Canvas _plot = new();
    private readonly Path _grid = new();
    private readonly List<SeriesMarks> _marks = [];
    private IReadOnlyList<Brush?>? _strokes;
    private IReadOnlyList<IReadOnlyList<float>> _series = Array.Empty<IReadOnlyList<float>>();
    private ChartAxis _axis = new(100, 50);
    private Func<double, string> _formatLabel = ChartScale.CompactNumber;

    public LineChart()
    {
        IsTabStop = false;
        _plot.Children.Add(_grid);

        var root = new Grid();
        root.Children.Add(_labels);
        root.Children.Add(_plot);
        Content = root;
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>Gets or sets the colour of the first line.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the colour of the second line, if there is one.</summary>
    public Brush? SecondStroke
    {
        get => (Brush?)GetValue(SecondStrokeProperty);
        set => SetValue(SecondStrokeProperty, value);
    }

    public Brush? GridBrush
    {
        get => (Brush?)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public Brush? LabelBrush
    {
        get => (Brush?)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Gets or sets how solid the shading under a line is at its top; it fades to nothing at the bottom.</summary>
    public double AreaOpacity
    {
        get => (double)GetValue(AreaOpacityProperty);
        set => SetValue(AreaOpacityProperty, value);
    }

    /// <summary>Gets or sets how many times PowerToys' size the chart is drawn at.</summary>
    public double SizeFactor
    {
        get => (double)GetValue(SizeFactorProperty);
        set => SetValue(SizeFactorProperty, value);
    }

    /// <summary>Gets or sets the room at the left for scale labels. With 0 the chart has no labels or grid lines.</summary>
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

    public double GridThickness
    {
        get => (double)GetValue(GridThicknessProperty);
        set => SetValue(GridThicknessProperty, value);
    }

    /// <summary>Gets or sets whether this is a card's small chart (the default) or a page's large one, which leaves more room at the right.</summary>
    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    /// <summary>Gets or sets whether grid lines are drawn even without scale labels beside them.</summary>
    public bool ShowGrid
    {
        get => (bool)GetValue(ShowGridProperty);
        set => SetValue(ShowGridProperty, value);
    }

    /// <summary>
    /// Gets or sets how many times PowerToys' size the dot on the newest sample is drawn at.
    /// Not set, it is three quarters of <see cref="SizeFactor"/>.
    /// </summary>
    public double MarkerFactor
    {
        get => (double)GetValue(MarkerFactorProperty);
        set => SetValue(MarkerFactorProperty, value);
    }

    /// <summary>
    /// Shows new samples. Each series is one line, oldest sample first, one sample per second;
    /// <paramref name="axis"/> is the scale they are drawn against. Without <paramref name="strokes"/>
    /// the first line is drawn in <see cref="Stroke"/> and the second in <see cref="SecondStroke"/>;
    /// with them, each line takes its own colour.
    /// </summary>
    public void Show(IReadOnlyList<IReadOnlyList<float>> series, ChartAxis axis, Func<double, string>? formatLabel = null, IReadOnlyList<Brush?>? strokes = null)
    {
        _series = series;
        _strokes = strokes;
        _axis = axis;
        _formatLabel = formatLabel ?? ChartScale.CompactNumber;
        Redraw();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(LineChart), new PropertyMetadata(defaultValue, static (d, _) => ((LineChart)d).Redraw()));

    private void Redraw()
    {
        var hasScale = GutterWidth > 0;
        var left = hasScale ? GutterWidth + GutterGap : 0;
        var width = ActualWidth - left;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _plot.Margin = new Thickness(left, 0, 0, 0);
        var plot = ChartPlot.Create(width, height, SizeFactor, Compact);
        DrawScale(plot, hasScale);
        var marker = double.IsNaN(MarkerFactor) ? SizeFactor * 0.75 : MarkerFactor;

        var strokes = _strokes ?? new[] { Stroke, SecondStroke };
        while (_marks.Count < _series.Count)
        {
            var marks = new SeriesMarks();
            marks.AddTo(_plot);
            _marks.Add(marks);
        }

        // Marks left from a time with more lines are hidden by drawing nothing in them.
        for (var i = 0; i < _marks.Count; i++)
        {
            var values = i < _series.Count ? _series[i] : Array.Empty<float>();
            _marks[i].Draw(plot.MapPoints(values, _axis.Max), plot, i < strokes.Count ? strokes[i] : null, AreaOpacity, SizeFactor, marker);
        }
    }

    private void DrawScale(ChartPlot plot, bool hasScale)
    {
        _labels.Children.Clear();
        if (!hasScale && !ShowGrid)
        {
            _grid.Data = null;
            return;
        }

        var lines = new GeometryGroup();
        foreach (var tick in _axis.Ticks())
        {
            var y = Math.Round(plot.MapY(tick, _axis.Max));
            lines.Children.Add(new LineGeometry { StartPoint = new Point(0, y), EndPoint = new Point(plot.Width, y) });
            if (!hasScale)
            {
                continue;
            }

            var label = new TextBlock
            {
                Text = _formatLabel(tick),
                FontSize = LabelFontSize,
                Foreground = LabelBrush,
                Width = GutterWidth,
                TextAlignment = TextAlignment.Right,
                TextWrapping = TextWrapping.NoWrap,
            };
            Canvas.SetTop(label, plot.MapY(tick, _axis.Max) - (LabelFontSize * LineHeightRatio / 2));
            _labels.Children.Add(label);
        }

        _grid.Data = lines;
        _grid.Stroke = GridBrush;
        _grid.StrokeThickness = GridThickness;
    }

    /// <summary>What is drawn for one series: the shaded area, the line, and the dot with its halo.</summary>
    private sealed class SeriesMarks
    {
        // PowerToys' marker: a 7-unit dot in a 15-unit halo.
        private const double DotSize = 7;
        private const double HaloSize = 15;
        private const double HaloOpacity = 0.28;
        private const double LineThickness = 2;

        private readonly Path _area = new();
        private readonly Path _line = new() { StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        private readonly Ellipse _halo = new() { Opacity = HaloOpacity };
        private readonly Ellipse _dot = new();

        public void AddTo(Canvas canvas)
        {
            canvas.Children.Add(_area);
            canvas.Children.Add(_line);
            canvas.Children.Add(_halo);
            canvas.Children.Add(_dot);
        }

        public void Draw(ChartPoint[] points, ChartPlot plot, Brush? stroke, double areaOpacity, double scale, double markerScale)
        {
            var visible = points.Length > 0 && stroke is not null ? Visibility.Visible : Visibility.Collapsed;
            _area.Visibility = _line.Visibility = _halo.Visibility = _dot.Visibility = visible;
            if (visible == Visibility.Collapsed)
            {
                return;
            }

            var curve = ChartCurve.Monotone(points);
            _line.Data = Figure(points[0], curve, closedAt: null);
            _line.Stroke = stroke;
            _line.StrokeThickness = LineThickness * scale;

            _area.Data = Figure(points[0], curve, closedAt: plot.Bottom);
            _area.Fill = Shade(stroke, areaOpacity, plot);

            var last = points[^1];
            Place(_halo, last, HaloSize * markerScale, stroke);
            Place(_dot, last, DotSize * markerScale, stroke);
        }

        private static PathGeometry Figure(ChartPoint start, CurveSegment[] curve, double? closedAt)
        {
            var figure = new PathFigure { IsFilled = closedAt is not null, IsClosed = closedAt is not null };
            if (closedAt is { } bottom)
            {
                figure.StartPoint = new Point(start.X, bottom);
                figure.Segments.Add(new LineSegment { Point = ToPoint(start) });
            }
            else
            {
                figure.StartPoint = ToPoint(start);
            }

            foreach (var piece in curve)
            {
                figure.Segments.Add(new BezierSegment { Point1 = ToPoint(piece.Control1), Point2 = ToPoint(piece.Control2), Point3 = ToPoint(piece.End) });
            }

            if (closedAt is { } floor)
            {
                var end = curve.Length > 0 ? curve[^1].End : start;
                figure.Segments.Add(new LineSegment { Point = new Point(end.X, floor) });
            }

            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        /// <summary>The line's colour, fading from the top of the plot to nothing at the bottom.</summary>
        private static Brush? Shade(Brush? stroke, double opacity, ChartPlot plot)
        {
            if (stroke is not SolidColorBrush { Color: var color })
            {
                return null;
            }

            var brush = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, plot.Top),
                EndPoint = new Point(0, plot.Bottom),
            };
            brush.GradientStops.Add(new GradientStop { Offset = 0, Color = Color.FromArgb((byte)Math.Round(Math.Clamp(opacity, 0, 1) * color.A), color.R, color.G, color.B) });
            brush.GradientStops.Add(new GradientStop { Offset = 1, Color = Color.FromArgb(0, color.R, color.G, color.B) });
            return brush;
        }

        private static void Place(Ellipse ellipse, ChartPoint centre, double size, Brush? fill)
        {
            ellipse.Width = ellipse.Height = size;
            ellipse.Fill = fill;
            Canvas.SetLeft(ellipse, centre.X - (size / 2));
            Canvas.SetTop(ellipse, centre.Y - (size / 2));
        }

        private static Point ToPoint(ChartPoint point) => new(point.X, point.Y);
    }
}
