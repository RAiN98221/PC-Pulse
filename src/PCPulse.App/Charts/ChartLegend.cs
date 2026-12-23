using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace PCPulse.Charts;

/// <summary>What each line of a chart is: a dot in the line's colour and its name.</summary>
public sealed class ChartLegend : UserControl
{
    public static readonly DependencyProperty LabelBrushProperty =
        DependencyProperty.Register(nameof(LabelBrush), typeof(Brush), typeof(ChartLegend), new PropertyMetadata(null, static (d, _) => ((ChartLegend)d).Redraw()));

    private const double DotSize = 16;
    private const double FontSizeOnPage = 24;
    private const double LineHeightOnPage = 32;

    private readonly WrapRow _row = new() { ColumnSpacing = 32, RowSpacing = 8 };
    private IReadOnlyList<string> _names = Array.Empty<string>();
    private IReadOnlyList<Brush?> _brushes = Array.Empty<Brush?>();

    public ChartLegend()
    {
        IsTabStop = false;
        Content = _row;
    }

    /// <summary>Gets or sets the colour of the names.</summary>
    public Brush? LabelBrush
    {
        get => (Brush?)GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    /// <summary>Shows one entry per line, in the lines' order.</summary>
    public void Show(IReadOnlyList<string> names, IReadOnlyList<Brush?> brushes)
    {
        // Rebuilt only when the lines change, not on every sample.
        if (names.SequenceEqual(_names) && brushes.SequenceEqual(_brushes))
        {
            return;
        }

        _names = names.ToArray();
        _brushes = brushes.ToArray();
        Redraw();
    }

    private void Redraw()
    {
        _row.Children.Clear();
        for (var i = 0; i < _names.Count; i++)
        {
            var entry = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            entry.Children.Add(new Ellipse
            {
                Width = DotSize,
                Height = DotSize,
                Fill = i < _brushes.Count ? _brushes[i] : null,
                VerticalAlignment = VerticalAlignment.Center,
            });
            entry.Children.Add(new TextBlock
            {
                Text = _names[i],
                FontSize = FontSizeOnPage,
                LineHeight = LineHeightOnPage,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                Foreground = LabelBrush,
                TextWrapping = TextWrapping.NoWrap,
            });
            _row.Children.Add(entry);
        }
    }
}
