using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace PCPulse.Charts;

/// <summary>Lays its children out in a row, starting a new row when one is full.</summary>
public sealed class WrapRow : Panel
{
    public double ColumnSpacing { get; set; }

    public double RowSpacing { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return Place(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size Place(double width, bool arrange)
    {
        double x = 0, y = 0, rowHeight = 0, widest = 0;
        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (size.Width == 0 && size.Height == 0)
            {
                continue;
            }

            if (x > 0 && x + size.Width > width)
            {
                x = 0;
                y += rowHeight + RowSpacing;
                rowHeight = 0;
            }

            if (arrange)
            {
                child.Arrange(new Rect(x, y, size.Width, size.Height));
            }

            widest = Math.Max(widest, x + size.Width);
            x += size.Width + ColumnSpacing;
            rowHeight = Math.Max(rowHeight, size.Height);
        }

        return new Size(double.IsFinite(width) ? Math.Min(widest, width) : widest, y + rowHeight);
    }
}
