using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI.ViewManagement;

namespace PCPulse.Dashboard;

/// <summary>
/// The beat of everything on the dashboard that blinks: 1.2 seconds, counted from one clock,
/// so that a card, the rows in it and the squares of its graphs blink together whenever each
/// started.
/// </summary>
internal static class BlinkBeat
{
    public const double Milliseconds = 1200;

    /// <summary>How far the square on a graph's newest value fades, as the clock's current block does.</summary>
    public const double NewestLow = 0.35;

    /// <summary>How far a hot device's bar and reading fade.</summary>
    public const double HotLow = 0.25;

    /// <summary>Starts a blink of <see cref="Milliseconds"/> at the point the beat is at now.</summary>
    public static void Begin(Storyboard blink)
    {
        blink.Begin();
        blink.Seek(TimeSpan.FromMilliseconds(Environment.TickCount64 % Milliseconds));
    }

    /// <summary>A blink of <paramref name="target"/>: down to <paramref name="low"/> and back, easing both ways, for ever.</summary>
    public static Storyboard Create(DependencyObject target, double low)
    {
        var frames = new DoubleAnimationUsingKeyFrames();
        frames.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = 1 });
        foreach (var (milliseconds, value) in new[] { (Milliseconds / 2, low), (Milliseconds, 1.0) })
        {
            frames.KeyFrames.Add(new EasingDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromMilliseconds(milliseconds),
                Value = value,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            });
        }

        Storyboard.SetTarget(frames, target);
        Storyboard.SetTargetProperty(frames, "Opacity");
        var blink = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        blink.Children.Add(frames);
        return blink;
    }
}

/// <summary>
/// Blinks one part of a control while <see cref="On"/> is set and the control is on screen.
/// With animations turned off in Windows the part stays lit.
/// </summary>
internal sealed class Blinker
{
    private static readonly UISettings UserSettings = new();
    private readonly Storyboard _blink;
    private bool _on;
    private bool _loaded;

    public Blinker(FrameworkElement owner, UIElement target, double low)
    {
        _blink = BlinkBeat.Create(target, low);
        _loaded = owner.IsLoaded;
        owner.Loaded += (_, _) =>
        {
            _loaded = true;
            Apply();
        };
        owner.Unloaded += (_, _) =>
        {
            _loaded = false;
            _blink.Stop();
        };
    }

    public bool On
    {
        get => _on;
        set
        {
            if (_on != value)
            {
                _on = value;
                Apply();
            }
        }
    }

    private void Apply()
    {
        _blink.Stop();
        if (_on && _loaded && UserSettings.AnimationsEnabled)
        {
            BlinkBeat.Begin(_blink);
        }
    }
}
