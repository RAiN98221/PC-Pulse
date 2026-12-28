using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.Dashboard;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// A level bar shared between several amounts of one total, each in its own colour, see
/// <see cref="StepGraphLayout.PartsBar"/>: what memory is made up of. The first amount ends in
/// a blinking square; what is left of the total is unlit.
/// </summary>
public sealed class PartsBar : UserControl
{
    public static readonly DependencyProperty UnlitBrushProperty =
        DependencyProperty.Register(nameof(UnlitBrush), typeof(Brush), typeof(PartsBar), new PropertyMetadata(null, static (d, _) => ((PartsBar)d).Redraw()));

    private readonly Canvas _canvas = new();
    private readonly Path _unlit = new();
    private readonly List<(Path Dim, Rectangle Line)> _parts = [];
    private readonly Rectangle _now = new() { RadiusX = StepGraphLayout.SquareRadius, RadiusY = StepGraphLayout.SquareRadius };
    private readonly Blinker _blink;
    private IReadOnlyList<double> _amounts = Array.Empty<double>();
    private IReadOnlyList<Brush?> _brushes = Array.Empty<Brush?>();
    private double _total;

    public PartsBar()
    {
        IsTabStop = false;
        Height = StepGraphLayout.LevelHeight;
        _canvas.Children.Add(_unlit);
        _canvas.Children.Add(_now);
        Content = _canvas;
        _blink = new Blinker(this, _now, BlinkBeat.NewestLow);
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>Gets or sets the colour of the part of the total no amount takes.</summary>
    public Brush? UnlitBrush
    {
        get => (Brush?)GetValue(UnlitBrushProperty);
        set => SetValue(UnlitBrushProperty, value);
    }

    /// <summary>Shows amounts of <paramref name="total"/>, each in its own colour.</summary>
    public void Show(IReadOnlyList<double> amounts, double total, IReadOnlyList<Brush?> brushes)
    {
        _amounts = amounts;
        _total = total;
        _brushes = brushes;
        Redraw();
    }

    private void Redraw()
    {
        var width = Math.Floor(ActualWidth);
        if (width <= 0)
        {
            return;
        }

        var shapes = StepGraphLayout.PartsBar(width, _amounts, _total);
        _unlit.Data = GraphShapes.Of(shapes.Unlit);
        _unlit.Fill = UnlitBrush;

        while (_parts.Count < shapes.Parts.Count)
        {
            var part = (new Path { Opacity = StepGraphLayout.ScanOpacity }, new Rectangle());

            // Under the square, which stays the last child.
            _canvas.Children.Insert(_canvas.Children.Count - 1, part.Item1);
            _canvas.Children.Insert(_canvas.Children.Count - 1, part.Item2);
            _parts.Add(part);
        }

        for (var i = 0; i < _parts.Count; i++)
        {
            var part = i < shapes.Parts.Count ? shapes.Parts[i] : BarPart.None;
            var brush = i < _brushes.Count ? _brushes[i] : null;
            _parts[i].Dim.Data = GraphShapes.Of(part.Dim);
            _parts[i].Dim.Fill = _parts[i].Line.Fill = brush;
            GraphShapes.Place(_parts[i].Line, part.Line);
        }

        _now.Fill = _brushes.Count > 0 ? _brushes[0] : null;
        GraphShapes.Place(_now, shapes.Now);
        _blink.On = shapes.Now is not null;
    }
}
