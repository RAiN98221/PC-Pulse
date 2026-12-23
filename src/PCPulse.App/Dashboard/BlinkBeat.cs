using Microsoft.UI.Xaml.Media.Animation;

namespace PCPulse.Dashboard;

/// <summary>
/// The beat of everything on the dashboard that blinks for a high reading: 1.2 seconds, counted
/// from one clock, so that a card and the rows in it blink together whenever each started.
/// </summary>
internal static class BlinkBeat
{
    public const double Milliseconds = 1200;

    /// <summary>Starts a blink of <see cref="Milliseconds"/> at the point the beat is at now.</summary>
    public static void Begin(Storyboard blink)
    {
        blink.Begin();
        blink.Seek(TimeSpan.FromMilliseconds(Environment.TickCount64 % Milliseconds));
    }
}
