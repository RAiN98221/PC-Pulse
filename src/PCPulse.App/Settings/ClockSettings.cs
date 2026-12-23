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

    /// <summary>Gets whether Workday mode shows the whole day once the shift is over and on days off.</summary>
    public bool AutoDay { get; init; }

    /// <summary>
    /// Gets the work hours the clock goes by: the ones set, or until the settings window can
    /// set them, Monday to Friday from 9 to 5.
    /// </summary>
    [JsonIgnore]
    public WorkSchedule EffectiveSchedule => Schedule ?? WorkSchedule.Suggested;

    /// <summary>Returns these settings with anything a hand-edited file left out filled in.</summary>
    public ClockSettings Normalized() => AlarmTimes is null ? this with { AlarmTimes = Array.Empty<string>() } : this;

    public bool Equals(ClockSettings? other) =>
        other is not null
        && Mode == other.Mode && Hour12 == other.Hour12 && AutoDay == other.AutoDay
        && Equals(Schedule, other.Schedule)
        && (AlarmTimes ?? Array.Empty<string>()).SequenceEqual(other.AlarmTimes ?? Array.Empty<string>());

    public override int GetHashCode() => HashCode.Combine(Mode, Hour12, AutoDay, Schedule, AlarmTimes?.Count ?? 0);
}
