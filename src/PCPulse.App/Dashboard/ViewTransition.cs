using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace PCPulse.Dashboard;

/// <summary>
/// The move between the overview and a page. A page grows out of the card it was opened
/// from while the overview fades away past it, and on the way back the page shrinks into
/// that card while the overview settles into place. Both layers are drawn while it runs;
/// when it ends, or when the next move cuts it short, the layer that left is put away.
/// </summary>
internal sealed class ViewTransition
{
    /// <summary>How small a page is where it starts and ends, and how large the overview where it does.</summary>
    private const double PageScale = 0.9, OverviewScale = 1.08;

    /// <summary>
    /// How long a move takes, how long the layer that leaves takes to fade, and how long the
    /// one that arrives waits before it shows, so the two are not read through each other.
    /// </summary>
    private static readonly TimeSpan Length = TimeSpan.FromMilliseconds(240), FadeOut = TimeSpan.FromMilliseconds(120), FadeInAfter = TimeSpan.FromMilliseconds(60);

    private static readonly UISettings UserSettings = new();

    private Storyboard? _running;
    private Action? _finish;

    /// <summary>False with animations turned off in Windows: views then change at once.</summary>
    public static bool Wanted => UserSettings.AnimationsEnabled;

    /// <summary>Ends the move that is running, if one is, as if its time were up.</summary>
    public void Complete()
    {
        if (_running is not { } board)
        {
            return;
        }

        var finish = _finish;
        _running = null;
        _finish = null;
        finish?.Invoke();
        board.Stop();
    }

    /// <summary>Starts a move. Both layers must be showing.</summary>
    /// <param name="page">The layer with the page.</param>
    /// <param name="overview">The layer with the cards.</param>
    /// <param name="origin">The middle of the card the page belongs to, as parts of the layers' width and height.</param>
    /// <param name="move">Which way: <see cref="ViewMove.Open"/> or <see cref="ViewMove.Back"/>.</param>
    /// <param name="finished">Puts away the layer that left.</param>
    public void Run(FrameworkElement page, FrameworkElement overview, Point origin, ViewMove move, Action finished)
    {
        Complete();

        var opening = move == ViewMove.Open;
        var (arriving, leaving) = opening ? (page, overview) : (overview, page);
        var board = new Storyboard();
        Fade(board, arriving, 0, 1, Length - FadeInAfter, FadeInAfter);
        Fade(board, leaving, 1, 0, FadeOut, TimeSpan.Zero);
        Scale(board, page, origin, opening ? PageScale : 1, opening ? 1 : PageScale);
        Scale(board, overview, origin, opening ? 1 : OverviewScale, opening ? OverviewScale : 1);

        // What arrives is not drawn before its first step, and what leaves can no longer be pressed.
        arriving.Opacity = 0;
        leaving.IsHitTestVisible = false;
        _finish = () =>
        {
            finished();
            Rest(page);
            Rest(overview);
        };
        _running = board;
        board.Completed += (_, _) =>
        {
            if (ReferenceEquals(_running, board))
            {
                Complete();
            }
        };
        board.Begin();
    }

    /// <summary>Puts a layer back as it is drawn between moves.</summary>
    public static void Rest(FrameworkElement layer)
    {
        layer.Opacity = 1;
        layer.IsHitTestVisible = true;
        if (layer.RenderTransform is ScaleTransform scale)
        {
            scale.ScaleX = 1;
            scale.ScaleY = 1;
        }
    }

    private static void Fade(Storyboard board, FrameworkElement layer, double from, double to, TimeSpan length, TimeSpan after) =>
        Add(board, layer, "Opacity", from, to, length).BeginTime = after;

    private static void Scale(Storyboard board, FrameworkElement layer, Point origin, double from, double to)
    {
        if (layer.RenderTransform is not ScaleTransform scale)
        {
            layer.RenderTransform = scale = new ScaleTransform();
        }

        layer.RenderTransformOrigin = origin;
        Add(board, scale, "ScaleX", from, to, Length);
        Add(board, scale, "ScaleY", from, to, Length);
    }

    private static DoubleAnimation Add(Storyboard board, DependencyObject target, string property, double from, double to, TimeSpan length)
    {
        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = length,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        board.Children.Add(animation);
        return animation;
    }
}
