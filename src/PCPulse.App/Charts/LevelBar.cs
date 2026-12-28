using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.Dashboard;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>
/// A level on a scale, drawn as a step graph lying on its side: a trace from the start of the
/// scale to the reading with a blinking square at its end, and the rest of the scale unlit, see
/// <see cref="StepGraphLayout.LevelBar"/>. A temperature, the room a volume has left, memory in use.
/// </summary>
public sealed class LevelBar : UserControl
{
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill));
    public static readonly DependencyProperty UnlitBrushProperty = Register<Brush?>(nameof(UnlitBrush));
    public static readonly DependencyProperty MarkBrushProperty = Register<Brush?>(nameof(MarkBrush));

    private readonly Path _unlit = new();
    private readonly Canvas _lit = new();
    private readonly Path _dim = new() { Opacity = StepGraphLayout.ScanOpacity };
    private readonly Rectangle _line = new();
    private readonly Rectangle _now = new() { RadiusX = StepGraphLayout.SquareRadius, RadiusY = StepGraphLayout.SquareRadius };
    private readonly Rectangle _mark = new();
    private readonly Blinker _blink;
    private double? _share;
    private double? _markAt;

    public LevelBar()
    {
        IsTabStop = false;
        Height = StepGraphLayout.LevelHeight;
        _lit.Children.Add(_dim);
        _lit.Children.Add(_line);
        _lit.Children.Add(_now);

        var canvas = new Canvas();
        canvas.Children.Add(_unlit);
        canvas.Children.Add(_lit);
        canvas.Children.Add(_mark);
        Content = canvas;
        _blink = new Blinker(this, _now, BlinkBeat.NewestLow);
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>Gets or sets the colour of the trace, its square and the lines beside it.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Gets or sets the colour of the part of the scale the reading has not reached.</summary>
    public Brush? UnlitBrush
    {
        get => (Brush?)GetValue(UnlitBrushProperty);
        set => SetValue(UnlitBrushProperty, value);
    }

    /// <summary>Gets or sets the colour of the tick at the marked level.</summary>
    public Brush? MarkBrush
    {
        get => (Brush?)GetValue(MarkBrushProperty);
        set => SetValue(MarkBrushProperty, value);
    }

    /// <summary>Gets the lit part of the bar, for a row that blinks it while its device is hot.</summary>
    public UIElement LitPart => _lit;

    /// <summary>Shows a level.</summary>
    /// <param name="share">The reading as a part of the scale, 0 to 1; null if it can't be read.</param>
    /// <param name="mark">A level to put a tick at, as a part of the scale; null for none.</param>
    public void Show(double? share, double? mark = null)
    {
        _share = share;
        _markAt = mark;
        Redraw();
    }

    private static DependencyProperty Register<T>(string name) =>
        DependencyProperty.Register(name, typeof(T), typeof(LevelBar), new PropertyMetadata(default(T), static (d, _) => ((LevelBar)d).Redraw()));

    private void Redraw()
    {
        var width = Math.Floor(ActualWidth);
        if (width <= 0)
        {
            return;
        }

        var shapes = StepGraphLayout.LevelBar(width, _share, _markAt);
        _unlit.Data = GraphShapes.Of(shapes.Unlit);
        _unlit.Fill = UnlitBrush;
        _dim.Data = GraphShapes.Of(shapes.Dim);
        _dim.Fill = _line.Fill = _now.Fill = Fill;
        GraphShapes.Place(_line, shapes.Line);
        GraphShapes.Place(_now, shapes.Now);
        GraphShapes.Place(_mark, shapes.Mark);
        _mark.Fill = MarkBrush;
        _blink.On = shapes.Now is not null;
    }
}
