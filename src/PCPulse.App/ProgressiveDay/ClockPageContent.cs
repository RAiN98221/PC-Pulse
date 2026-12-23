using System.Globalization;
using PCPulse.Clock;
using PCPulse.Settings;

namespace PCPulse.ProgressiveDay;

/// <summary>One of the figures along the bottom of the Progressive Day page, such as the next alarm.</summary>
/// <param name="Label">What the figure is, such as <c>Worked</c>.</param>
/// <param name="Value">The figure, such as <c>4:38 / 7:00</c>.</param>
/// <param name="Detail">A line under it, such as <c>2:22 left</c>.</param>
/// <param name="IsAlarm">Whether it is an alarm that is ringing, which shows in the alarm's colour.</param>
public sealed record ClockStat(string Label, string Value, string Detail, bool IsAlarm = false);

/// <summary>
/// What the Progressive Day page shows at one moment: the workday and the day side by side,
/// whichever of them the dashboard's panel is set to, and the figures for today.
/// </summary>
/// <param name="DateText">Today's date, such as <c>Tuesday, December 22</c>.</param>
/// <param name="WorkHeading">The heading over the workday, such as <c>Workday · 9:00 AM – 5:00 PM</c>.</param>
/// <param name="DayHeading">The heading over the day: <c>Day · 24 hours</c>.</param>
/// <param name="Work">The workday's reading, clock and timeline.</param>
/// <param name="Day">The day's.</param>
/// <param name="Stats">The figures for today.</param>
/// <param name="IsRinging">Whether an alarm is ringing.</param>
/// <param name="Description">What a screen reader says for the page.</param>
public sealed record ClockPageContent(
    string DateText,
    string WorkHeading,
    string DayHeading,
    PanelContent Work,
    PanelContent Day,
    IReadOnlyList<ClockStat> Stats,
    bool IsRinging,
    string Description)
{
    private const double MillisecondsPerMinute = 60_000;

    /// <param name="now">The moment, in milliseconds since 1970 UTC.</param>
    /// <param name="ringing">When the alarm that is ringing was set for; none if none is.</param>
    public static ClockPageContent From(ProgressClock clock, long now, ClockSettings settings, long? ringing = null)
    {
        var schedule = settings.EffectiveSchedule;
        var progress = clock.WorkdayProgress(now, schedule);
        var day = clock.DayProgress(now);

        // Today's shift: the one being worked, or the one that starts or ended today.
        var today = progress.State is WorkdayState.Before or WorkdayState.Working or WorkdayState.Break or WorkdayState.Finished
            ? progress.Shift
            : null;
        var next = clock.ScheduledShifts(now, schedule).FirstOrDefault(shift => shift.Start >= day.End);

        string Time(long time) => clock.FormatTime(time, settings.Hour12);
        string Range(long start, long end) => Time(start) + " – " + Time(end);
        int DaysUntil(long time) => (clock.ToLocal(time).Date - clock.ToLocal(now).Date).Days;

        var workRange = today is not null ? Range(today.Start, today.End)
            : progress.State == WorkdayState.Setup ? "No work hours yet"
            : next is null ? "Day off"
            : "Day off · next shift " + (DaysUntil(next.Start) == 1 ? "tomorrow" : Invariant($"in {DaysUntil(next.Start)} days"));

        var stats = new List<ClockStat>(5);
        if (today is not null)
        {
            // Whole minutes, and what is left is the rest, so the two always add up to the shift.
            var total = (long)Math.Round(ProgressClock.WorkedBy(today.End, today.Start, today.End, today.Pause) / MillisecondsPerMinute);
            var done = Math.Min(total, (long)Math.Floor(ProgressClock.WorkedBy(now, today.Start, today.End, today.Pause) / MillisecondsPerMinute));
            stats.Add(new(
                "Worked",
                HoursAndMinutes(done) + " / " + HoursAndMinutes(total),
                now >= today.End ? "Shift complete" : HoursAndMinutes(total - done) + " left"));
            stats.Add(new(
                "Shift",
                Range(today.Start, today.End),
                now < today.Start ? "Starts in " + Words(today.Start - now)
                : now < today.End ? "Ends in " + Words(today.End - now)
                : "Finished"));
            stats.Add(today.Pause is { } pause
                ? new(
                    "Break",
                    Range(pause.Start, pause.End),
                    now < pause.Start ? "In " + Words(pause.Start - now)
                    : now < pause.End ? "On break, back in " + Words(pause.End - now)
                    : "Done")
                : new("Break", "None", "No break set"));
        }
        else
        {
            stats.Add(progress.State == WorkdayState.Setup
                ? new("Today", "No work hours", "Set them in Settings")
                : new("Today", "Day off", "No shift today"));
        }

        if (ringing is { } rang)
        {
            stats.Add(new("Alarm", Time(rang), "Ringing now", IsAlarm: true));
        }
        else
        {
            long? nextAlarm = null;
            foreach (var time in settings.AlarmTimes)
            {
                if (clock.NextAlarmTime(time, now) is { } at && (nextAlarm is null || at < nextAlarm))
                {
                    nextAlarm = at;
                }
            }

            stats.Add(nextAlarm is { } alarm
                ? new("Next alarm", Time(alarm), alarm < day.End ? "In " + Words(alarm - now) : "Tomorrow")
                : new("Next alarm", "None", "No alarms set"));
        }

        if (next is not null)
        {
            var days = DaysUntil(next.Start);
            stats.Add(new("Next shift", Range(next.Start, next.End), days == 1 ? "Tomorrow" : Invariant($"In {days} days")));
        }

        var dateText = clock.ToLocal(now).ToString("dddd, MMMM d", CultureInfo.InvariantCulture);
        var hours = (long)Math.Round((day.End - day.Start) / (60 * MillisecondsPerMinute));
        var work = PanelContent.From(clock, now, settings with { Mode = ClockMode.Workday, AutoDay = false });
        return new(
            dateText,
            "Workday · " + workRange,
            Invariant($"Day · {hours} hours"),
            work,
            PanelContent.From(clock, now, settings with { Mode = ClockMode.Day }),
            stats.ToArray(),
            ringing is not null,
            "Progressive Day, " + dateText);
    }

    /// <summary>A length of time as on a timesheet: <c>4:38</c> for 4 hours 38 minutes.</summary>
    internal static string HoursAndMinutes(long minutes)
    {
        minutes = Math.Max(0, minutes);
        return Invariant($"{minutes / 60}:{minutes % 60:00}");
    }

    /// <summary>
    /// The time until something, such as <c>22 min</c> or <c>2 h 05 min</c>. Part of a minute counts
    /// as a whole one, so it reads <c>1 min</c> until the moment comes.
    /// </summary>
    internal static string Words(double milliseconds)
    {
        var minutes = (long)Math.Max(0, Math.Ceiling(milliseconds / MillisecondsPerMinute));
        return minutes < 60 ? Invariant($"{minutes} min") : Invariant($"{minutes / 60} h {minutes % 60:00} min");
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
