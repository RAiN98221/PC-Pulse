using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.Charts;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// A seven-segment display like the Progressive Day extension's: every segment is drawn, the
/// ones that make up the digits in <see cref="LitBrush"/> and the rest in <see cref="UnlitBrush"/>.
/// </summary>
public sealed class SegmentDisplay : UserControl
{
    public static readonly DependencyProperty SlotsProperty =
        DependencyProperty.Register(nameof(Slots), typeof(string), typeof(SegmentDisplay), new PropertyMetadata("88", static (d, _) => ((SegmentDisplay)d).LayOut()));

    public static readonly DependencyProperty DigitHeightProperty =
        DependencyProperty.Register(nameof(DigitHeight), typeof(double), typeof(SegmentDisplay), new PropertyMetadata(56d, static (d, _) => ((SegmentDisplay)d).LayOut()));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(SegmentDisplay), new PropertyMetadata(string.Empty, static (d, _) => ((SegmentDisplay)d).Light()));

    public static readonly DependencyProperty LitBrushProperty =
        DependencyProperty.Register(nameof(LitBrush), typeof(Brush), typeof(SegmentDisplay), new PropertyMetadata(null, static (d, _) => ((SegmentDisplay)d).Colour()));

    public static readonly DependencyProperty UnlitBrushProperty =
        DependencyProperty.Register(nameof(UnlitBrush), typeof(Brush), typeof(SegmentDisplay), new PropertyMetadata(null, static (d, _) => ((SegmentDisplay)d).Colour()));

    private readonly Canvas _canvas = new();
    private readonly Path _unlit = new();
    private readonly Path _lit = new();
    private readonly List<Rectangle> _dots = [];
    private SevenSegmentLayout? _layout;
    private string[] _outlines = [];
    private string? _litShown;
    private string? _unlitShown;

    public SegmentDisplay()
    {
        IsTabStop = false;
        Content = _canvas;
        LayOut();
    }

    /// <summary>Gets or sets the places of the display: <c>:</c> for a colon and anything else for a digit, such as <c>88:88</c>.</summary>
    public string Slots
    {
        get => (string)GetValue(SlotsProperty);
        set => SetValue(SlotsProperty, value);
    }

    /// <summary>Gets or sets the height of a digit.</summary>
    public double DigitHeight
    {
        get => (double)GetValue(DigitHeightProperty);
        set => SetValue(DigitHeightProperty, value);
    }

    /// <summary>Gets or sets what the digits show, one character each; a space leaves a digit dark.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Brush? LitBrush
    {
        get => (Brush?)GetValue(LitBrushProperty);
        set => SetValue(LitBrushProperty, value);
    }

    public Brush? UnlitBrush
    {
        get => (Brush?)GetValue(UnlitBrushProperty);
        set => SetValue(UnlitBrushProperty, value);
    }

    /// <summary>Gets or sets what a screen reader says for the display, such as <c>2:37 PM</c>; nothing leaves it unannounced.</summary>
    public string Description { get; set; } = string.Empty;

    protected override AutomationPeer? OnCreateAutomationPeer() => new Peer(this);

    private void LayOut()
    {
        _layout = SevenSegmentLayout.Create(Slots ?? string.Empty, DigitHeight);
        _outlines = [.. _layout.Segments.Select(static segment => Outline(segment.Points))];
        _litShown = _unlitShown = null;
        Width = _layout.Width;
        Height = _layout.Height;

        // The drawing is slanted from its top edge, then moved right so the bottom starts at the left edge.
        _canvas.RenderTransform = new TransformGroup
        {
            Children =
            {
                new SkewTransform { AngleX = SevenSegmentLayout.Lean },
                new TranslateTransform { X = _layout.Shift },
            },
        };

        _canvas.Children.Clear();
        _canvas.Children.Add(_unlit);
        _canvas.Children.Add(_lit);
        _dots.Clear();
        foreach (var dot in _layout.Dots)
        {
            var shape = new Rectangle { Width = dot.Size, Height = dot.Size, RadiusX = dot.Radius, RadiusY = dot.Radius };
            Canvas.SetLeft(shape, dot.X);
            Canvas.SetTop(shape, dot.Y);
            _dots.Add(shape);
            _canvas.Children.Add(shape);
        }

        Colour();
        Light();
    }

    private void Light()
    {
        if (_layout is null)
        {
            return;
        }

        // Each segment's outline is kept as path data, and the lit and the unlit ones are each
        // handed over as one geometry, when they have changed.
        var text = Text ?? string.Empty;
        var lit = new StringBuilder();
        var unlit = new StringBuilder();
        for (var i = 0; i < _layout.Segments.Count; i++)
        {
            var segment = _layout.Segments[i];
            var on = segment.Digit < text.Length && SevenSegmentLayout.LitSegments(text[segment.Digit]).Contains(segment.Name);
            (on ? lit : unlit).Append(_outlines[i]);
        }

        if (lit.ToString() is var litData && litData != _litShown)
        {
            _litShown = litData;
            _lit.Data = GraphShapes.Geometry(litData);
        }

        if (unlit.ToString() is var unlitData && unlitData != _unlitShown)
        {
            _unlitShown = unlitData;
            _unlit.Data = GraphShapes.Geometry(unlitData);
        }
    }

    // A segment's outline as path data: from its first corner round the others and back.
    private static string Outline(IReadOnlyList<SegmentPoint> points)
    {
        var text = new StringBuilder();
        for (var i = 0; i < points.Count; i++)
        {
            PathText.Number(text.Append(i == 0 ? 'M' : i == 1 ? 'L' : ' '), points[i].X);
            PathText.Number(text.Append(','), points[i].Y);
        }

        return text.Append('z').ToString();
    }

    private void Colour()
    {
        _lit.Fill = LitBrush;
        _unlit.Fill = UnlitBrush;
        foreach (var dot in _dots)
        {
            dot.Fill = LitBrush;
        }
    }

    /// <summary>Reads the display out as text.</summary>
    private sealed partial class Peer(SegmentDisplay owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(SegmentDisplay);

        protected override string GetNameCore() => owner.Description;

        protected override bool IsContentElementCore() => owner.Description.Length > 0;

        protected override bool IsControlElementCore() => owner.Description.Length > 0;
    }
}
