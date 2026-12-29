using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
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

    private static readonly UISettings UserSettings = new();

    /// <summary>Gets whether things may fade at all: not with animations turned off in Windows.</summary>
    public static bool Allowed => UserSettings.AnimationsEnabled;

    /// <summary>A blink down to <paramref name="low"/> and back.</summary>
    public static PulseCurve Down(double low) => new(Milliseconds, 1, low);
}

/// <summary>
/// One part of the window that fades in and out for as long as it runs.
/// </summary>
/// <remarks>
/// The fade moves in steps, all of them from one timer (<see cref="PulseClock"/>). An animation
/// that never ends would have the whole window drawn again for every frame of the display.
/// </remarks>
internal sealed class Pulse(PulseCurve curve)
{
    private UIElement? _target;
    private long _start;
    private double _shown = double.NaN;

    /// <summary>Starts fading <paramref name="target"/> on the beat every blink shares.</summary>
    public void Start(UIElement target) => Start(target, Environment.TickCount64 % (long)curve.Milliseconds);

    /// <summary>Starts fading <paramref name="target"/> from <paramref name="phase"/> milliseconds into the fade.</summary>
    public void Start(UIElement target, double phase)
    {
        _target = target;
        _start = Environment.TickCount64 - (long)phase;
        _shown = double.NaN;
        Step(Environment.TickCount64);
        PulseClock.Add(this);
    }

    /// <summary>Stops, and leaves the part at <paramref name="opacity"/>.</summary>
    public void Stop(double opacity = 1)
    {
        PulseClock.Remove(this);
        if (_target is { } target)
        {
            target.Opacity = opacity;
            _target = null;
        }
    }

    internal void Step(long now)
    {
        var opacity = curve.At(now - _start);
        if (_target is { } target && opacity != _shown)
        {
            _shown = opacity;
            target.Opacity = opacity;
        }
    }
}

/// <summary>The one timer behind every <see cref="Pulse"/>. It runs only while something fades and the window shows.</summary>
internal static class PulseClock
{
    private static readonly List<Pulse> Running = [];
    private static DispatcherQueueTimer? _timer;
    private static bool _paused;

    /// <summary>Sets whether the fades wait, as they do while the window is hidden.</summary>
    public static bool Paused
    {
        set
        {
            _paused = value;
            Apply();
        }
    }

    public static void Add(Pulse pulse)
    {
        if (!Running.Contains(pulse))
        {
            Running.Add(pulse);
        }

        Apply();
    }

    public static void Remove(Pulse pulse)
    {
        Running.Remove(pulse);
        Apply();
    }

    private static void Apply()
    {
        var run = Running.Count > 0 && !_paused;
        if (run && _timer is null)
        {
            if (DispatcherQueue.GetForCurrentThread() is not { } queue)
            {
                return;
            }

            _timer = queue.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / PulseCurve.StepsPerSecond);
            _timer.Tick += (_, _) => Step();
        }

        if (run && _timer is { IsRunning: false })
        {
            Step();
            _timer.Start();
        }
        else if (!run)
        {
            _timer?.Stop();
        }
    }

    private static void Step()
    {
        var now = Environment.TickCount64;
        for (var i = Running.Count - 1; i >= 0; i--)
        {
            Running[i].Step(now);
        }
    }
}

/// <summary>
/// Blinks one part of a control while <see cref="On"/> is set and the control is on screen.
/// With animations turned off in Windows the part stays lit.
/// </summary>
internal sealed class Blinker
{
    private readonly UIElement _target;
    private readonly Pulse _blink;
    private bool _on;
    private bool _loaded;

    public Blinker(FrameworkElement owner, UIElement target, double low)
    {
        _target = target;
        _blink = new Pulse(BlinkBeat.Down(low));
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
        if (_on && _loaded && BlinkBeat.Allowed)
        {
            _blink.Start(_target);
        }
    }
}
