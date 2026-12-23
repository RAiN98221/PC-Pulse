using PCPulse.Clock;

namespace PCPulse.ProgressiveDay;

/// <summary>What the panel's banner shows while an alarm rings: the time the alarm was set for.</summary>
/// <param name="Digits">The time on four digits; a 12-hour clock leaves the first dark before 10.</param>
/// <param name="Hour12">Whether AM and PM show.</param>
/// <param name="IsAfternoon">Whether PM is the one lit.</param>
/// <param name="Text">The time in words, such as <c>3:00 PM</c>.</param>
public sealed record AlarmContent(string Digits, bool Hour12, bool IsAfternoon, string Text)
{
    /// <summary>What a screen reader announces when the alarm rings.</summary>
    public string Announcement => "Alarm · " + Text;

    /// <param name="time">When the alarm was set for, in milliseconds since 1970 UTC.</param>
    public static AlarmContent From(ProgressClock clock, long time, bool hour12)
    {
        var local = clock.ToLocal(time);
        return new(PanelContent.TimeDigits(local, hour12), hour12, local.Hour >= 12, clock.FormatTime(time, hour12));
    }
}
