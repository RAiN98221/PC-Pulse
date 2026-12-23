using System.Text.Json.Serialization;

namespace PCPulse.Clock;

/// <summary>
/// The hours of a working day, as Progressive Day's settings keep them.
/// </summary>
/// <param name="Days">The days worked, 0 for Sunday to 6 for Saturday. A shift belongs to the day it starts on.</param>
/// <param name="Start">When the shift starts, as <c>HH:MM</c> on a 24-hour clock.</param>
/// <param name="End">When it ends. An end at or before the start is on the next day.</param>
/// <param name="BreakStart">When the break starts, or empty for no break.</param>
/// <param name="BreakEnd">When the break ends, or empty for no break.</param>
public sealed record WorkSchedule(IReadOnlyList<int> Days, string Start, string End, string BreakStart = "", string BreakEnd = "")
{
    /// <summary>The schedule offered to someone who hasn't set one: Monday to Friday, 9 to 5, no break.</summary>
    public static WorkSchedule Suggested { get; } = new([1, 2, 3, 4, 5], "09:00", "17:00");

    /// <summary>Two schedules with the same days and times are equal.</summary>
    public bool Equals(WorkSchedule? other) =>
        other is not null
        && Start == other.Start && End == other.End && BreakStart == other.BreakStart && BreakEnd == other.BreakEnd
        && (Days ?? []).SequenceEqual(other.Days ?? []);

    public override int GetHashCode() => HashCode.Combine(Start, End, BreakStart, BreakEnd, Days?.Count ?? 0);

    /// <summary>Gets whether <see cref="Error"/> finds nothing wrong.</summary>
    [JsonIgnore]
    public bool IsValid => Error().Length == 0;

    /// <summary>Says what is wrong with the schedule, in words for the person setting it, or returns an empty string.</summary>
    public string Error()
    {
        if (Days is null || Days.Count == 0 || Days.Any(static day => day is < 0 or > 6))
        {
            return "Select at least one workday.";
        }

        if (!ClockTime.IsValid(Start) || !ClockTime.IsValid(End) || Start == End)
        {
            return "Enter different start and end times.";
        }

        if (!string.IsNullOrEmpty(BreakStart) || !string.IsNullOrEmpty(BreakEnd))
        {
            if (!ClockTime.IsValid(BreakStart) || !ClockTime.IsValid(BreakEnd))
            {
                return "Enter both break times.";
            }

            // Minutes into the shift, so a break after midnight on a night shift counts as later.
            var from = ClockTime.Offset(BreakStart, Start);
            var to = ClockTime.Offset(BreakEnd, Start);
            var length = ClockTime.Offset(End, Start);
            if (!(from < to && to <= length) || (from == 0 && to == length))
            {
                return "Schedule the break within the shift and leave some working time.";
            }
        }

        return string.Empty;
    }
}
