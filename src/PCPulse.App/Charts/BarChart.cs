using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// A bar for each value on a scale from 0 to 100 with a grid line every 25, and under the
/// bars their numbers, counted from 0. Drawn like PowerToys' vertical bar chart.
/// </summary>
public sealed class BarChart : UserControl
{
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty GridBrushProperty = Register<Brush?>(nameof(GridBrush), null);
    public static readonly DependencyProperty LabelBrushProperty = Register<Brush?>(nameof(LabelBrush), null);
    public static readonly DependencyProperty PlotHeightProperty = Register(nameof(PlotHeight), 150.0);
    public static readonly DependencyProperty LabelFontSizeProperty = Register(nameof(LabelFontSize), 24.0);

    private const double LabelGap = 8, LabelHeight = 32, GridStep = 25, GridThickness = 2;

    private readonly Canvas _canvas = new();
    private readonly Path _grid = new() { StrokeThickness = GridThickness };
    private readonly Path _bars = new();
    private readonly List<TextBlock> _labels = [];
    private IReadOnlyList<float> _values = Array.Empty<float>();

    public BarChart()
    {
        IsTabStop = false;
        _canvas.Children.Add(_grid);
        _canvas.Children.Add(_bars);
        Content = _canvas;
        SizeChanged += (_, _) => Redraw();
        Redraw();
    }

    /// <summary>Gets or sets the colour of the bars.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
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

    /// <summary>Gets or sets the height of the bars' area; the labels come under it.</summary>
    public double PlotHeight
    {
        get => (double)GetValue(PlotHeightProperty);
        set => SetValue(PlotHeightProperty, value);
    }

    public double LabelFontSize
    {
        get => (double)GetValue(LabelFontSizeProperty);
        set => SetValue(LabelFontSizeProperty, value);
    }

    /// <summary>Shows new values, each from 0 to 100.</summary>
    public void Show(IReadOnlyList<float> values)
    {
        _values = values;
        Redraw();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(BarChart), new PropertyMetadata(defaultValue, static (d, _) => ((BarChart)d).Redraw()));

    private void Redraw()
    {
        Height = PlotHeight + LabelGap + LabelHeight;
        var width = ActualWidth;
        if (width <= 0)
        {
            return;
        }

        var layout = BarLayout.Create(width, PlotHeight);

        var lines = new GeometryGroup();
        for (var value = 0.0; value <= layout.Max; value += GridStep)
        {
            var y = Math.Round(layout.MapY(value));
            lines.Children.Add(new LineGeometry { StartPoint = new Point(0, y), EndPoint = new Point(width, y) });
        }

        _grid.Data = lines;
        _grid.Stroke = GridBrush;

        var bars = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var bar in layout.Bars(_values))
        {
            bars.Children.Add(new RectangleGeometry { Rect = new Rect(bar.X, bar.Y, bar.Width, bar.Height) });
        }

        _bars.Data = bars;
        _bars.Fill = Fill;

        DrawLabels(layout);
    }

    private void DrawLabels(BarLayout layout)
    {
        while (_labels.Count > _values.Count)
        {
            _canvas.Children.Remove(_labels[^1]);
            _labels.RemoveAt(_labels.Count - 1);
        }

        while (_labels.Count < _values.Count)
        {
            var label = new TextBlock { TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap };
            _labels.Add(label);
            _canvas.Children.Add(label);
        }

        var slot = layout.SlotWidth(_values.Count);
        var every = layout.LabelEvery(_values.Count);
        for (var i = 0; i < _labels.Count; i++)
        {
            var label = _labels[i];
            label.Text = i % every == 0 ? i.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            label.FontSize = LabelFontSize;
            label.Foreground = LabelBrush;

            // A label may be wider than its slot when only every few bars have one.
            label.Width = slot * every;
            Canvas.SetLeft(label, (i * slot) + (slot / 2) - (label.Width / 2));
            Canvas.SetTop(label, PlotHeight + LabelGap);
        }
    }
}
