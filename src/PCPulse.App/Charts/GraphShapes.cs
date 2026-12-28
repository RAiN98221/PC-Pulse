using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace PCPulse.Charts;

/// <summary>Turns a graph's rectangles into what XAML draws.</summary>
internal static class GraphShapes
{
    /// <summary>
    /// One geometry of all of <paramref name="rects"/>. Pieces of a trace overlap where they
    /// join, so the geometry fills whatever any of them covers.
    /// </summary>
    public static Geometry? Of(IReadOnlyList<GraphRect> rects)
    {
        if (rects.Count == 0)
        {
            return null;
        }

        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var rect in rects)
        {
            group.Children.Add(new RectangleGeometry { Rect = new Rect(rect.X, rect.Y, rect.Width, rect.Height) });
        }

        return group;
    }

    /// <summary>Puts a rectangle shape where <paramref name="rect"/> is on its canvas, or hides it.</summary>
    public static void Place(Rectangle shape, GraphRect? rect)
    {
        if (rect is not { } at)
        {
            shape.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            return;
        }

        shape.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        shape.Width = at.Width;
        shape.Height = at.Height;
        Canvas.SetLeft(shape, at.X);
        Canvas.SetTop(shape, at.Y);
    }
}
