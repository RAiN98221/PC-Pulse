using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// A column for each value on a scale from 0 to 100, see <see cref="StepGraphLayout.Columns"/>,
/// and under the columns their numbers, counted from 0: the logical processors.
/// </summary>
public sealed class ColumnBars : UserControl
{
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty UnlitBrushProperty = Register<Brush?>(nameof(UnlitBrush), null);
    public static readonly DependencyProperty LabelBrushProperty = Register<Brush?>(nameof(LabelBrush), null);
    public static readonly DependencyProperty PlotHeightProperty = Register(nameof(PlotHeight), 150.0);

    // The labels' line under the columns: 22 on a 32 line, with the letters where a browser stands them.
    private const double LabelGap = 8, LabelLine = 32, LabelSize = 22, LabelBaseline = 22;

    private static readonly FontFamily Narrow = new("Bahnschrift");

    private readonly Canvas _canvas = new();
    private readonly Path _unlit = new();
    private readonly Path _dim = new() { Opacity = StepGraphLayout.ScanOpacity };
    private readonly Path _line = new();
    private readonly List<TextBlock> _labels = [];
    private IReadOnlyList<float> _values = Array.Empty<float>();

    public ColumnBars()
    {
        IsTabStop = false;
        _canvas.Children.Add(_unlit);
        _canvas.Children.Add(_dim);
        _canvas.Children.Add(_line);
        Content = _canvas;
        SizeChanged += (_, _) => Redraw();
        Redraw();
    }

    /// <summary>Gets or sets the colour of the traces and the lines under them.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the colour of the lines above the traces.</summary>
    public Brush? UnlitBrush
    {
        get => (Brush?)GetValue(UnlitBrushProperty);
        set => SetValue(UnlitBrushProperty, value);
    }

    public Brush? LabelBrush
    {
        get => (Brush?)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Gets or sets the height of the columns; the labels come under it.</summary>
    public double PlotHeight
    {
        get => (double)GetValue(PlotHeightProperty);
        set => SetValue(PlotHeightProperty, value);
    }

    /// <summary>Shows new values, each from 0 to 100.</summary>
    public void Show(IReadOnlyList<float> values)
    {
        _values = values;
        Redraw();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(ColumnBars), new PropertyMetadata(defaultValue, static (d, _) => ((ColumnBars)d).Redraw()));

    private void Redraw()
    {
        Height = PlotHeight + LabelGap + LabelLine;
        var width = Math.Floor(ActualWidth);
        if (width <= 0)
        {
            return;
        }

        var shapes = StepGraphLayout.Columns(_values, width, PlotHeight);
        _unlit.Data = GraphShapes.Of(shapes.Unlit);
        _unlit.Fill = UnlitBrush;
        _dim.Data = GraphShapes.Of(shapes.Dim);
        _line.Data = GraphShapes.Of(shapes.Line);
        _dim.Fill = _line.Fill = Fill;
        DrawLabels(width);
    }

    private void DrawLabels(double width)
    {
        while (_labels.Count > _values.Count)
        {
            _canvas.Children.Remove(_labels[^1]);
            _labels.RemoveAt(_labels.Count - 1);
        }

        while (_labels.Count < _values.Count)
        {
            var label = new TextBlock
            {
                FontFamily = Narrow,
                FontStretch = FontStretch.SemiCondensed,
                FontWeight = FontWeights.Bold,
                FontSize = LabelSize,
                CharacterSpacing = 60,
                TextLineBounds = TextLineBounds.Tight,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
            };
            _labels.Add(label);
            _canvas.Children.Add(label);
        }

        var slot = width / Math.Max(1, _values.Count);
        var every = StepGraphLayout.ColumnLabelEvery(_values.Count, width);
        for (var i = 0; i < _labels.Count; i++)
        {
            var label = _labels[i];
            label.Text = i % every == 0 ? i.ToString(CultureInfo.InvariantCulture) : string.Empty;
            label.Foreground = LabelBrush;

            // A label may be wider than its slot when only every few columns have one.
            label.Width = slot * every;
            label.Measure(new Windows.Foundation.Size(label.Width, double.PositiveInfinity));
            Canvas.SetLeft(label, Math.Round((i * slot) + (slot / 2) - (label.Width / 2)));
            Canvas.SetTop(label, PlotHeight + LabelGap + LabelBaseline - label.DesiredSize.Height);
        }
    }
}
