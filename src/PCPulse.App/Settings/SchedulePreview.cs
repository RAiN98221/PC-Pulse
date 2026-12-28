using System.Globalization;
using PCPulse.Clock;

namespace PCPulse.Settings;

/// <summary>What a block of the schedule preview stands for.</summary>
public enum PreviewBlockKind
{
    /// <summary>Outside the shift.</summary>
    Off,

    /// <summary>Working time.</summary>
    Work,

    /// <summary>The shift's break.</summary>
    Break,
}

/// <summary>One of the preview's 48 half-hour blocks.</summary>
/// <param name="Color">For working time, where its colour is on the progress palette, 0 to 1.</param>
public readonly record struct PreviewBlock(PreviewBlockKind Kind, double Color);

/// <summary>A tick on the preview's scale, every quarter of an hour.</summary>
/// <param name="Position">Where it is along the day, 0 to 1.</param>
/// <param name="Height">10 for an hour, 6 for a half hour, 3 for a quarter.</param>
/// <param name="InShift">Whether its time is in the shift; the others are dimmed.</param>
public readonly record struct PreviewTick(double Position, int Height, bool InShift);

/// <summary>An hour's number on the preview's scale.</summary>
public readonly record struct PreviewLabel(double Position, string Text, bool InShift);

/// <summary>Where the text of a flag goes in relation to its mark.</summary>
public enum FlagAlign
{
    Centre,

    /// <summary>Near the left end: the text starts at the mark.</summary>
    Left,

    /// <summary>Near the right end: the text ends at the mark.</summary>
    Right,
}

/// <summary>A flag under the preview: the shift's start or end, with its time.</summary>
public readonly record struct PreviewFlag(double Position, string Text, FlagAlign Align);

/// <summary>
/// The settings' picture of a working day, redrawn as the schedule is edited: a 24-hour
/// scale, 48 half-hour blocks coloured by how far through the shift they are, the break striped,
/// and flags at the start and end. A shift that runs past midnight wraps round. It follows the
/// preview on the Progressive Day extension's settings page.
/// </summary>
/// <param name="Summary">The days and hours in words, such as <c>Mon–Fri · 9:00 AM – 5:00 PM</c>.</param>
/// <param name="Total">The time worked, such as <c>7 h of work · 60 min break</c>; or what is wrong with the schedule.</param>
/// <param name="IsValid">Whether the schedule can be saved.</param>
/// <param name="HasBreak">Whether a break shows, for the key under the bar.</param>
public sealed record SchedulePreview(
    IReadOnlyList<PreviewTick> Ticks,
    IReadOnlyList<PreviewLabel> Labels,
    IReadOnlyList<PreviewBlock> Blocks,
    IReadOnlyList<PreviewFlag> Flags,
    string Summary,
    string Total,
    bool IsValid,
    bool HasBreak)
{
    private const int MinutesPerDay = 1440;

    // The days in the order the settings show them, Monday first.
    private static readonly (int Day, string Name)[] Week = [(1, "Mon"), (2, "Tue"), (3, "Wed"), (4, "Thu"), (5, "Fri"), (6, "Sat"), (0, "Sun")];

    public static SchedulePreview Create(WorkSchedule schedule, bool hour12)
    {
        var error = schedule.Error();
        var valid = error.Length == 0;
        var shiftKnown = valid || (ClockTime.IsValid(schedule.Start) && ClockTime.IsValid(schedule.End) && schedule.Start != schedule.End);
        var start = shiftKnown ? ClockTime.Minutes(schedule.Start) : 0;
        var length = shiftKnown ? ClockTime.Offset(schedule.End, schedule.Start) : 0;
        var hasBreak = valid && !string.IsNullOrEmpty(schedule.BreakStart);
        var breakFrom = hasBreak ? ClockTime.Offset(schedule.BreakStart, schedule.Start) : 0;
        var breakTo = hasBreak ? ClockTime.Offset(schedule.BreakEnd, schedule.Start) : 0;
        var work = length - (breakTo - breakFrom);

        // How far a time on the clock is into the shift, and whether it is in the shift.
        int Offset(int minute) => (minute - start + (2 * MinutesPerDay)) % MinutesPerDay;
        bool InShift(int minute) => shiftKnown && (Offset(minute) < length || minute % MinutesPerDay == (start + length) % MinutesPerDay);
        double Worked(int at) => Math.Max(0, at - Math.Max(0, Math.Min(at, breakTo) - breakFrom));

        var ticks = new List<PreviewTick>(97);
        for (var minute = 0; minute <= MinutesPerDay; minute += 15)
        {
            ticks.Add(new(minute / (double)MinutesPerDay, minute % 60 == 0 ? 10 : minute % 30 == 0 ? 6 : 3, InShift(minute)));
        }

        var labels = new List<PreviewLabel>(25);
        for (var hour = 0; hour <= 24; hour++)
        {
            labels.Add(new(hour / 24.0, hour.ToString(CultureInfo.InvariantCulture), InShift(hour * 60)));
        }

        var blocks = new PreviewBlock[48];
        for (var index = 0; index < blocks.Length; index++)
        {
            var at = Offset((index * 30) + 15);
            blocks[index] = !shiftKnown || at >= length ? new(PreviewBlockKind.Off, 0)
                : hasBreak && at >= breakFrom && at < breakTo ? new(PreviewBlockKind.Break, 0)
                : new(PreviewBlockKind.Work, work > 0 ? Worked(at) / work : 0);
        }

        var flags = new List<PreviewFlag>(2);
        if (shiftKnown)
        {
            foreach (var (value, isEnd) in new[] { (schedule.Start, false), (schedule.End, true) })
            {
                // A shift that ends at midnight ends at the right edge, not at 0.
                var minute = isEnd && ClockTime.Minutes(value) == 0 ? MinutesPerDay : ClockTime.Minutes(value);
                flags.Add(new(
                    minute / (double)MinutesPerDay,
                    TimeLabel(value, hour12),
                    minute < 90 ? FlagAlign.Left : minute > 1350 ? FlagAlign.Right : FlagAlign.Centre));
            }
        }

        var overnight = shiftKnown && ClockTime.Minutes(schedule.End) <= start ? " next day" : string.Empty;
        var days = DaysText(schedule.Days);
        var summary = shiftKnown
            ? $"{(days.Length > 0 ? days : "No workdays")} · {TimeLabel(schedule.Start, hour12)} – {TimeLabel(schedule.End, hour12)}{overnight}"
            : "Set start and end times";
        var total = valid
            ? string.Create(CultureInfo.InvariantCulture, $"{Hours(work)} h of work{(hasBreak ? $" · {breakTo - breakFrom} min break" : string.Empty)}")
            : error;
        return new(ticks, labels, blocks, flags, summary, total, valid, hasBreak);
    }

    // A length of time in hours: 7, or 7:30. One number, so that it shows as one run of digits.
    private static string Hours(int minutes) =>
        minutes % 60 == 0
            ? (minutes / 60).ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60}:{minutes % 60:00}");

    /// <summary>The workdays in words, runs of three or more joined: <c>Mon–Fri</c>, <c>Mon, Wed, Sat–Sun</c>.</summary>
    public static string DaysText(IReadOnlyList<int>? days)
    {
        var parts = new List<string>();
        for (var index = 0; index < Week.Length; index++)
        {
            if (days is null || !days.Contains(Week[index].Day))
            {
                continue;
            }

            var end = index;
            while (end + 1 < Week.Length && days.Contains(Week[end + 1].Day))
            {
                end++;
            }

            parts.Add(end - index >= 2
                ? $"{Week[index].Name}–{Week[end].Name}"
                : string.Join(", ", Week[index..(end + 1)].Select(static day => day.Name)));
            index = end;
        }

        return string.Join(", ", parts);
    }

    /// <summary>An <c>HH:MM</c> time as the chosen clock shows it: <c>3:00 PM</c> or <c>15:00</c>. Not a time: returned as it is.</summary>
    public static string TimeLabel(string time, bool hour12)
    {
        if (!ClockTime.IsValid(time))
        {
            return time ?? string.Empty;
        }

        var minutes = ClockTime.Minutes(time);
        return new DateTime(2000, 1, 1, minutes / 60, minutes % 60, 0).ToString(hour12 ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture);
    }
}

/// <summary>Adding and removing daily alarms, as the settings do.</summary>
public static class AlarmList
{
    public const string DuplicateError = "An alarm already exists at that time.";

    /// <summary>
    /// Adds an alarm at an <c>HH:MM</c> time and keeps the list in order. Returns the new list,
    /// or the reason it can't be added.
    /// </summary>
    public static (IReadOnlyList<string> Times, string Error) Add(IReadOnlyList<string> times, string time)
    {
        if (!ClockTime.IsValid(time))
        {
            return (times, "Choose an hour and a minute.");
        }

        if (times.Contains(time))
        {
            return (times, DuplicateError);
        }

        return (times.Append(time).Order(StringComparer.Ordinal).ToArray(), string.Empty);
    }

    public static IReadOnlyList<string> Remove(IReadOnlyList<string> times, string time) =>
        times.Where(value => value != time).ToArray();
}
