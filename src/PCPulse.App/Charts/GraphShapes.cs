using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace PCPulse.Charts;

/// <summary>Turns a graph's rectangles into what XAML draws.</summary>
internal static class GraphShapes
{
    // What each shape shows now. A graph is asked to draw twice a second and most of it is as
    // it was, so a shape is only handed to XAML when it has changed.
    private static readonly ConditionalWeakTable<Path, StrongBox<GraphRect[]>> Drawn = [];
    private static readonly ConditionalWeakTable<Rectangle, StrongBox<GraphRect?>> Placed = [];

    /// <summary>
    /// Draws all of <paramref name="rects"/> in <paramref name="path"/>. Pieces of a trace
    /// overlap where they join, so the path fills whatever any of them covers.
    /// </summary>
    public static void Draw(Path path, IReadOnlyList<GraphRect> rects)
    {
        var drawn = Drawn.GetValue(path, static _ => new StrongBox<GraphRect[]>([]));
        if (Same(drawn.Value!, rects))
        {
            return;
        }

        drawn.Value = [.. rects];
        path.Data = Geometry(PathText.Of(rects));
    }

    private static bool Same(GraphRect[] drawn, IReadOnlyList<GraphRect> rects)
    {
        if (drawn.Length != rects.Count)
        {
            return false;
        }

        for (var i = 0; i < drawn.Length; i++)
        {
            if (drawn[i] != rects[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the geometry that path data describes, or none for no data. One geometry read
    /// from text takes one call into XAML, where figures and points take one for each of them.
    /// </summary>
    public static Geometry? Geometry(string data) =>
        data.Length == 0 ? null : (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), data);

    /// <summary>Puts a rectangle shape where <paramref name="rect"/> is on its canvas, or hides it.</summary>
    public static void Place(Rectangle shape, GraphRect? rect)
    {
        var placed = Placed.GetValue(shape, static _ => new StrongBox<GraphRect?>(new GraphRect(double.NaN, 0, 0, 0)));
        if (placed.Value == rect)
        {
            return;
        }

        placed.Value = rect;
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
