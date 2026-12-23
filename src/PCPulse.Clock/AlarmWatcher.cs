namespace PCPulse.Clock;

/// <summary>
/// Notices when a daily alarm comes due. Asked every second or so, it answers with the alarm
/// that came due since it was last asked. An alarm that is found late, as after the PC slept
/// through it, still rings within <see cref="LatestMilliseconds"/> and is passed over after
/// that, as the Progressive Day extension does.
/// </summary>
public sealed class AlarmWatcher
{
    /// <summary>How late an alarm can still ring: five minutes.</summary>
    public const long LatestMilliseconds = 5 * 60 * 1000;

    private long? _checked;

    /// <summary>
    /// Returns when the alarm that has just come due was set for, or nothing. The first call only
    /// notes the time, so an alarm doesn't ring for a time that passed before the app started;
    /// so does a call after the clock was set back.
    /// </summary>
    /// <param name="alarmTimes">The daily alarms, as <c>HH:MM</c> times.</param>
    /// <param name="now">The moment, in milliseconds since 1970 UTC.</param>
    public long? Check(ProgressClock clock, IEnumerable<string>? alarmTimes, long now)
    {
        var last = _checked;
        _checked = now;
        if (last is not { } from || now <= from)
        {
            return null;
        }

        // After the last check, up to now; of several, the latest is the one that rings.
        var due = clock.AlarmsBetween(alarmTimes, Math.Max(from + 1, now - LatestMilliseconds), now);
        return due.Count > 0 ? due[^1] : null;
    }
}
