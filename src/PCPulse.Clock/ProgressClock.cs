using System.Globalization;

namespace PCPulse.Clock;

/// <summary>
/// The Progressive Day clock: how far through the day or the working shift it is, and what
/// the timeline bar and its scale show. A port of <c>clock.mjs</c> from the Progressive Day
/// browser extension that gives the same answers, daylight saving changes included.
/// </summary>
/// <param name="zone">The time zone whose clock this is; <see cref="TimeZoneInfo.Local"/> for the PC's.</param>
public sealed class ProgressClock(TimeZoneInfo zone)
{
    /// <summary>How many blocks the timeline bar has.</summary>
    public const int TimelineBlockCount = 48;

    private const long MillisecondsPerMinute = 60_000;

    private static readonly ClockColor[] DarkPalette = [new(66, 133, 255), new(161, 95, 235), new(255, 69, 79)];
    private static readonly ClockColor[] LightPalette = [new(29, 93, 191), new(116, 58, 191), new(197, 32, 52)];

    public TimeZoneInfo Zone { get; } = zone;

    /// <summary>How far from midnight to midnight <paramref name="now"/> is.</summary>
    public DayProgress DayProgress(long now)
    {
        var start = At(now, 0);
        var end = At(now, 1);
        return new(100.0 * (now - start) / (end - start), start, end);
    }

    /// <summary>
    /// The scheduled shifts from yesterday through next week, in start order. None with no
    /// schedule or one that <see cref="WorkSchedule.Error"/> faults.
    /// </summary>
    public IReadOnlyList<Shift> ScheduledShifts(long now, WorkSchedule? schedule)
    {
        if (schedule is null || !schedule.IsValid)
        {
            return [];
        }

        var shifts = new List<Shift>();
        for (var day = -1; day <= 8; day++)
        {
            // Noon is on the same calendar day whatever the clocks do that day.
            var weekday = (int)ToLocal(At(now, day, 720)).DayOfWeek;
            if (schedule.Days.Contains(weekday))
            {
                var shift = ShiftOn(now, day, schedule);
                if (shift.End > shift.Start)
                {
                    shifts.Add(shift);
                }
            }
        }

        return shifts;
    }

    /// <summary>How far through the working shift <paramref name="now"/> is.</summary>
    public WorkdayProgress WorkdayProgress(long now, WorkSchedule? schedule)
    {
        if (schedule is null || !schedule.IsValid)
        {
            return new(WorkdayState.Setup);
        }

        var shifts = ScheduledShifts(now, schedule);
        var today = At(now, 0);
        var tomorrow = At(now, 1);
        var active = shifts.FirstOrDefault(shift => shift.Start <= now && now < shift.End);
        if (active is not null)
        {
            var pause = active.Pause;
            var breakLength = pause?.Length ?? 0;
            var breakElapsed = pause is { } range ? Math.Max(0, Math.Min(breakLength, now - range.Start)) : 0;
            var onBreak = pause is { } taken && taken.Start <= now && now < taken.End;
            return new(
                onBreak ? WorkdayState.Break : WorkdayState.Working,
                100.0 * (now - active.Start - breakElapsed) / (active.End - active.Start - breakLength),
                End: active.End,
                Resume: pause?.End,
                Shift: active);
        }

        var next = shifts.FirstOrDefault(shift => shift.Start > now);
        if (next is not null && next.Start < tomorrow)
        {
            return new(WorkdayState.Before, 0, Next: next.Start, Shift: next);
        }

        var finished = shifts.LastOrDefault(shift => shift.End >= today && shift.End <= now);
        return new(
            finished is null ? WorkdayState.Off : WorkdayState.Finished,
            finished is null ? 0 : 100,
            Next: next?.Start,
            Shift: finished ?? next);
    }

    /// <summary>
    /// The blocks of the timeline bar over <paramref name="from"/> to <paramref name="to"/>.
    /// With a <paramref name="pause"/>, the blocks in it are marked and the colours follow time worked.
    /// </summary>
    /// <param name="count">How many blocks the bar has.</param>
    public static IReadOnlyList<TimelineBlock> TimelineBlocksFor(long now, double from, double to, TimeRange? pause = null, int count = TimelineBlockCount)
    {
        var span = to - from;
        var total = WorkedBy(to, from, to, pause);
        var blocks = new TimelineBlock[Math.Max(1, count)];
        for (var index = 0; index < blocks.Length; index++)
        {
            var start = from + (span * index / blocks.Length);
            var end = from + (span * (index + 1) / blocks.Length);
            var middle = (start + end) / 2;
            blocks[index] = new(
                start,
                end,
                Math.Max(0, Math.Min(1, (now - start) / (end - start))),
                start <= now && now < end,
                pause is { } range && range.Start <= middle && middle < range.End,
                total > 0 ? WorkedBy(middle, from, to, pause) / total : 0);
        }

        return blocks;
    }

    /// <summary>
    /// The clock times from <paramref name="from"/> to <paramref name="to"/> whose minutes are a
    /// multiple of <paramref name="step"/>: every hour (60), half hour (30) and so on. Stepping
    /// by time that really passes keeps an hour that daylight saving repeats or skips visible.
    /// </summary>
    public IReadOnlyList<ScaleMark> ScaleMarks(double from, double to, int step)
    {
        // The minute `from` is in, then the first multiple of the step at or after `from`.
        var minute = ToLocal((long)Math.Truncate(from));
        var first = ToInstant(minute.AddTicks(-(minute.Ticks % TimeSpan.TicksPerMinute)));
        var remainder = ToLocal(first).Minute % step;
        var time = first + (remainder != 0 ? (step - remainder) * MillisecondsPerMinute : 0);
        if (time < from)
        {
            time += step * MillisecondsPerMinute;
        }

        var marks = new List<ScaleMark>();
        for (; time <= to; time += step * MillisecondsPerMinute)
        {
            var local = ToLocal(time);
            if (local.Minute % step == 0)
            {
                marks.Add(new(time, local.Hour, local.Minute));
            }
        }

        return marks;
    }

    /// <summary>
    /// When the daily alarms set for the <c>HH:MM</c> times in <paramref name="alarmTimes"/> fall
    /// from <paramref name="from"/> to <paramref name="to"/>, earliest first.
    /// </summary>
    public IReadOnlyList<long> AlarmsBetween(IEnumerable<string>? alarmTimes, double from, double to)
    {
        var found = new List<long>();
        var first = (long)Math.Truncate(from);
        foreach (var value in alarmTimes ?? [])
        {
            if (!ClockTime.IsValid(value))
            {
                continue;
            }

            for (var day = 0; At(first, day) <= to; day++)
            {
                var time = At(first, day, ClockTime.Minutes(value));
                if (time >= from && time <= to)
                {
                    found.Add(time);
                }
            }
        }

        found.Sort();
        return found;
    }

    /// <summary>
    /// When the daily alarm set for <paramref name="time"/> (<c>HH:MM</c>) next rings after
    /// <paramref name="now"/>; nothing for a time that isn't one.
    /// </summary>
    public long? NextAlarmTime(string time, long now)
    {
        if (!ClockTime.IsValid(time))
        {
            return null;
        }

        var minutes = ClockTime.Minutes(time);
        var next = ToInstant(ToLocal(now).Date.AddMinutes(minutes));
        return next > now ? next : ToInstant(ToLocal(next).Date.AddDays(1).AddMinutes(minutes));
    }

    /// <summary>
    /// With "Show the day after work" on, Workday mode shows the whole day once today's shift
    /// is over and on days off; the saved mode stays Workday, so the shift is back the next
    /// working day. Returns <see cref="WorkdayState.Finished"/> or <see cref="WorkdayState.Off"/>
    /// while that applies, and otherwise nothing.
    /// </summary>
    /// <param name="beforeWork">
    /// Whether the day also shows before today's shift begins, so that it shows whenever it is
    /// not work hours; <see cref="WorkdayState.Before"/> is returned then. The extension leaves
    /// this out; PC Pulse's dashboard asks for it.
    /// </param>
    public WorkdayState? AutoDayReason(long now, ClockMode mode, WorkSchedule? schedule, bool autoDay, bool beforeWork = false)
    {
        if (mode != ClockMode.Workday || !autoDay)
        {
            return null;
        }

        var state = WorkdayProgress(now, schedule).State;
        return state is WorkdayState.Finished or WorkdayState.Off || (beforeWork && state == WorkdayState.Before) ? state : null;
    }

    /// <summary>The words shown beside the percent while <see cref="AutoDayReason"/> applies.</summary>
    public static string AutoDayTag(WorkdayState reason) => reason switch
    {
        WorkdayState.Finished => "Shift done",
        WorkdayState.Off => "Day off",
        WorkdayState.Before => "Before work",
        _ => string.Empty,
    };

    /// <summary>
    /// The whole percent shown for the saved mode, or for the day while <see cref="AutoDayReason"/>
    /// applies; every place that shows the percent rounds it this way, so they agree.
    /// </summary>
    public int ProgressPercent(long now, ClockMode mode, WorkSchedule? schedule, bool autoDay = false, bool beforeWork = false)
    {
        var workday = mode == ClockMode.Workday && AutoDayReason(now, mode, schedule, autoDay, beforeWork) is null;
        var percent = workday ? WorkdayProgress(now, schedule).Percent ?? 0 : DayProgress(now).Percent;
        return (int)RoundHalfUp(Math.Max(0, Math.Min(100, percent)));
    }

    /// <summary>
    /// One line on where the day or the shift stands, for an alarm's notification: such as
    /// <c>60% of today · 9h 36m until midnight</c>, or after the shift with "show the day after
    /// work" on, <c>Shift done · 75% of today · 6h until midnight</c>. The wording is the extension's.
    /// </summary>
    public string Summary(long now, ClockMode mode, WorkSchedule? schedule, bool hour12, bool autoDay = false, bool beforeWork = false)
    {
        static string Whole(double percent) => RoundHalfUp(percent).ToString(CultureInfo.InvariantCulture);

        var auto = AutoDayReason(now, mode, schedule, autoDay, beforeWork);
        if (mode != ClockMode.Workday || auto is not null)
        {
            var day = DayProgress(now);
            return $"{(auto is { } reason ? AutoDayTag(reason) + " · " : string.Empty)}{Whole(day.Percent)}% of today · {Duration(day.End - now)} until midnight";
        }

        var progress = WorkdayProgress(now, schedule);
        var percent = $"{Whole(progress.Percent ?? 0)}% of shift";
        switch (progress.State)
        {
            case WorkdayState.Working:
                return $"{percent} · {Duration(progress.End!.Value - now)} until {FormatTime(progress.End.Value, hour12)}";
            case WorkdayState.Break:
                return $"{percent} · On break, back in {Duration(progress.Resume!.Value - now)} · ends {FormatTime(progress.End!.Value, hour12)}";
            case WorkdayState.Setup:
                return "Set your work hours in Settings";
        }

        var finished = progress.State == WorkdayState.Finished ? "Shift complete · " : string.Empty;
        if (progress.Next is not { } next)
        {
            return finished + "No shift scheduled";
        }

        if (progress.State == WorkdayState.Before)
        {
            return $"Starts at {FormatTime(next, hour12)} · in {Duration(next - now)}";
        }

        // The day is named unless the shift is today.
        var weekday = ToLocal(next).Date == ToLocal(now).Date ? string.Empty : ToLocal(next).ToString("ddd ", CultureInfo.InvariantCulture);
        return $"{finished}Next shift {weekday}{FormatTime(next, hour12)}";
    }

    /// <summary>
    /// The time left, such as <c>1d 2h 5m</c>, from a number of milliseconds. Part of a minute
    /// counts as a whole one, and parts that are zero are left out.
    /// </summary>
    public static string Duration(double milliseconds)
    {
        var total = (long)Math.Max(0, Math.Ceiling(milliseconds / MillisecondsPerMinute));
        var days = total / ClockTime.MinutesPerDay;
        var hours = total / 60 % 24;
        var minutes = total % 60;
        var parts = new List<string>(3);
        if (days != 0)
        {
            parts.Add(days.ToString(CultureInfo.InvariantCulture) + "d");
        }

        if (hours != 0)
        {
            parts.Add(hours.ToString(CultureInfo.InvariantCulture) + "h");
        }

        if (minutes != 0 || total == 0)
        {
            parts.Add(minutes.ToString(CultureInfo.InvariantCulture) + "m");
        }

        return string.Join(' ', parts);
    }

    /// <summary>The clock time of <paramref name="time"/> in words, such as <c>9:05 AM</c> or <c>09:05</c>.</summary>
    public string FormatTime(long time, bool hour12, bool seconds = false)
    {
        var local = ToLocal(time);
        var format = (hour12 ? "h:mm" : "HH:mm") + (seconds ? ":ss" : string.Empty) + (hour12 ? " tt" : string.Empty);
        return local.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>The blue to purple to red palette at <paramref name="position"/>, 0 to 1.</summary>
    public static ClockColor ProgressColor(double position, bool dark)
    {
        var palette = dark ? DarkPalette : LightPalette;
        var clamped = Math.Max(0, Math.Min(1, position));
        var segment = clamped < 0.5 ? 0 : 1;
        var mix = (clamped * 2) - segment;
        var from = palette[segment];
        var to = palette[segment + 1];
        return new(Channel(from.R, to.R, mix), Channel(from.G, to.G, mix), Channel(from.B, to.B, mix));

        static byte Channel(byte from, byte to, double mix) => (byte)RoundHalfUp(from + ((to - from) * mix));
    }

    /// <summary>The local date and time of a moment.</summary>
    public DateTime ToLocal(long time) =>
        TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(time), Zone).DateTime;

    /// <summary>
    /// The moment a local date and time names. One that the clocks skip when they go forward
    /// counts as if they hadn't yet, which lands it as much later; one that comes twice when
    /// they go back is the first of the two. JavaScript's Date does the same.
    /// </summary>
    public long ToInstant(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var offset = Zone.IsInvalidTime(local) ? Zone.GetUtcOffset(local.AddDays(-1))
            : Zone.IsAmbiguousTime(local) ? Zone.GetAmbiguousTimeOffsets(local).Max()
            : Zone.GetUtcOffset(local);
        return (local.Ticks - offset.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
    }

    /// <summary>Rounds to the nearest whole number, a half going up, as JavaScript's Math.round does.</summary>
    internal static double RoundHalfUp(double value)
    {
        var floor = Math.Floor(value);
        return value - floor >= 0.5 ? floor + 1 : floor;
    }

    /// <summary>
    /// Work time passed by <paramref name="time"/> in a shift from <paramref name="from"/> to
    /// <paramref name="to"/>, in milliseconds, leaving out the pause.
    /// </summary>
    public static double WorkedBy(double time, double from, double to, TimeRange? pause)
    {
        var clamped = Math.Min(to, Math.Max(from, time));
        var paused = pause is { } range ? Math.Max(0, Math.Min(clamped, range.End) - range.Start) : 0;
        return clamped - from - paused;
    }

    /// <summary>
    /// Midnight on the local day of <paramref name="time"/>, moved by whole days and then by
    /// minutes on the clock face (not minutes that pass, which differ when the clocks change).
    /// </summary>
    private long At(long time, int dayOffset, int minute = 0) =>
        ToInstant(ToLocal(time).Date.AddDays(dayOffset).AddMinutes(minute));

    private Shift ShiftOn(long now, int day, WorkSchedule schedule)
    {
        var startMinute = ClockTime.Minutes(schedule.Start);
        var start = At(now, day, startMinute);
        var end = At(now, day, startMinute + ClockTime.Offset(schedule.End, schedule.Start));
        if (string.IsNullOrEmpty(schedule.BreakStart))
        {
            return new(start, end, null);
        }

        // A break time that the clocks skip lands later. Keep the break inside the shift, and
        // drop one that is left empty or that fills the shift.
        var from = Math.Min(end, Math.Max(start, At(now, day, startMinute + ClockTime.Offset(schedule.BreakStart, schedule.Start))));
        var to = Math.Min(end, Math.Max(start, At(now, day, startMinute + ClockTime.Offset(schedule.BreakEnd, schedule.Start))));
        return new(start, end, from < to && to - from < end - start ? new TimeRange(from, to) : null);
    }
}
