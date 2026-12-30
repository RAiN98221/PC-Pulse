using System.Text.Json.Serialization;
using PCPulse.Clock;

namespace PCPulse.Settings;

/// <summary>What the Progressive Day clock remembers, as the extension's settings do.</summary>
public sealed record ClockSettings
{
    /// <summary>Gets whether the clock measures the day or the working shift.</summary>
    public ClockMode Mode { get; init; } = ClockMode.Day;

    /// <summary>Gets whether times are shown on a 12-hour clock with AM and PM.</summary>
    public bool Hour12 { get; init; } = true;

    /// <summary>Gets the work hours that were set; none until they are.</summary>
    public WorkSchedule? Schedule { get; init; }

    /// <summary>Gets the daily alarms, as <c>HH:MM</c> times.</summary>
    public IReadOnlyList<string> AlarmTimes { get; init; } = Array.Empty<string>();

    /// <summary>Gets which sound an alarm rings with: <c>classic</c>, <c>chime</c>, <c>double</c> or <c>ping</c>.</summary>
    public string AlarmSound { get; init; } = "classic";

    /// <summary>
    /// Gets whether an alarm also opens in a small window on the main screen, to be seen when
    /// nobody is looking at the dashboard.
    /// </summary>
    public bool AlarmWindow { get; init; } = true;

    /// <summary>
    /// Gets whether Workday mode shows the whole day whenever it is not work hours: before the
    /// shift, once it is over, and on days off. The shift takes over by itself when it begins.
    /// On until it is switched off.
    /// </summary>
    public bool AutoDay { get; init; } = true;

    /// <summary>Gets the clocks for other time zones, shown beside the local time; at most four.</summary>
    public IReadOnlyList<WorldClock> WorldClocks { get; init; } = Array.Empty<WorldClock>();

    /// <summary>
    /// Gets the work hours the clock goes by: the ones set, or until they are, Monday to
    /// Friday from 9 to 5.
    /// </summary>
    [JsonIgnore]
    public WorkSchedule EffectiveSchedule => Schedule ?? WorkSchedule.Suggested;

    /// <summary>Returns these settings with anything a hand-edited file left out filled in.</summary>
    public ClockSettings Normalized()
    {
        var worldClocks = WorldClockList.Normalized(WorldClocks);

        // A schedule written by hand may lack its days or a time; the pages expect them to be there.
        var schedule = Schedule is { } set && (set.Days is null || set.Start is null || set.End is null || set.BreakStart is null || set.BreakEnd is null)
            ? set with
            {
                Days = set.Days ?? Array.Empty<int>(),
                Start = set.Start ?? string.Empty,
                End = set.End ?? string.Empty,
                BreakStart = set.BreakStart ?? string.Empty,
                BreakEnd = set.BreakEnd ?? string.Empty,
            }
            : Schedule;
        return AlarmTimes is null || AlarmSound is null || !ReferenceEquals(worldClocks, WorldClocks) || !ReferenceEquals(schedule, Schedule)
            ? this with { AlarmTimes = AlarmTimes ?? Array.Empty<string>(), AlarmSound = AlarmSound ?? "classic", WorldClocks = worldClocks, Schedule = schedule }
            : this;
    }

    public bool Equals(ClockSettings? other) =>
        other is not null
        && Mode == other.Mode && Hour12 == other.Hour12 && AutoDay == other.AutoDay && AlarmWindow == other.AlarmWindow
        && Equals(Schedule, other.Schedule) && AlarmSound == other.AlarmSound
        && (AlarmTimes ?? Array.Empty<string>()).SequenceEqual(other.AlarmTimes ?? Array.Empty<string>())
        && (WorldClocks ?? Array.Empty<WorldClock>()).SequenceEqual(other.WorldClocks ?? Array.Empty<WorldClock>());

    public override int GetHashCode() => HashCode.Combine(Mode, Hour12, AutoDay, AlarmWindow, Schedule, AlarmSound, AlarmTimes?.Count ?? 0);
}
