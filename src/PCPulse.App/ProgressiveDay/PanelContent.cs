using System.Globalization;
using PCPulse.Clock;
using PCPulse.Settings;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// What the Progressive Day panel shows at one moment, worked out as the extension's popup
/// does: the percent or the state of the shift, the clock, and what the timeline covers.
/// </summary>
/// <param name="IsDay">Whether the day is showing: Day mode, or Workday mode outside work hours with "show the day outside work hours" on.</param>
/// <param name="ShowPercent">Whether there is a percent to show; otherwise <paramref name="State"/> says why not.</param>
/// <param name="Percent">The whole percent of the day or the shift.</param>
/// <param name="PercentDigits">The percent on three digits, with spaces for the ones that stay dark.</param>
/// <param name="Unit">What the percent is of: <c>of today</c> or <c>of shift</c>.</param>
/// <param name="Tag">A note beside the percent, such as <c>On break</c>; empty for none.</param>
/// <param name="State">Where the shift stands when there is no percent, such as <c>Before work</c>.</param>
/// <param name="NeedsSetup">Whether work hours have to be set before Workday mode has anything to show.</param>
/// <param name="ClockDigits">The time on four digits; a 12-hour clock leaves the first dark before 10.</param>
/// <param name="SecondDigits">The seconds on two digits.</param>
/// <param name="Hour12">Whether the clock shows AM and PM.</param>
/// <param name="IsAfternoon">Whether PM is the one lit.</param>
/// <param name="ClockText">The time in words, such as <c>2:37 PM</c>.</param>
/// <param name="Range">What the timeline covers: the day or the shift. None when there is no shift to show.</param>
/// <param name="Description">What a screen reader says for the panel.</param>
public sealed record PanelContent(
    bool IsDay,
    bool ShowPercent,
    int Percent,
    string PercentDigits,
    string Unit,
    string Tag,
    string State,
    bool NeedsSetup,
    string ClockDigits,
    string SecondDigits,
    bool Hour12,
    bool IsAfternoon,
    string ClockText,
    TimeRange? Range,
    string Description)
{
    private long _now;
    private TimeRange? _pause;
    private IReadOnlyList<Shift> _shifts = Array.Empty<Shift>();
    private IReadOnlyList<string> _alarmTimes = Array.Empty<string>();
    private ProgressClock _clock = new(TimeZoneInfo.Utc);

    /// <summary>Gets the clocks for other time zones, in the order they were added.</summary>
    public IReadOnlyList<WorldClockContent> WorldClocks { get; init; } = Array.Empty<WorldClockContent>();

    /// <summary>What the bar's label says for a screen reader.</summary>
    public string MeterLabel => IsDay ? "Day progress" : "Workday progress";

    /// <param name="now">The moment, in milliseconds since 1970 UTC.</param>
    /// <param name="peekWorkday">
    /// Whether Workday was pressed while the day is showing after work; the finished shift then
    /// shows for now, and the saved mode stays as it is.
    /// </param>
    public static PanelContent From(ProgressClock clock, long now, ClockSettings settings, bool peekWorkday = false)
    {
        var schedule = settings.EffectiveSchedule;
        var autoDay = peekWorkday ? null : clock.AutoDayReason(now, settings.Mode, schedule, settings.AutoDay, beforeWork: true);
        var day = settings.Mode != ClockMode.Workday || autoDay is not null;
        var today = clock.DayProgress(now);
        var work = day ? null : clock.WorkdayProgress(now, schedule);

        var showPercent = day || work!.State is WorkdayState.Working or WorkdayState.Break;
        var percent = (int)Math.Floor((day ? today.Percent : work!.Percent ?? 0) + 0.5);
        var tag = autoDay is { } reason ? ProgressClock.AutoDayTag(reason)
            : work?.State == WorkdayState.Break ? "On break"
            : string.Empty;
        var state = work?.State switch
        {
            WorkdayState.Setup => "No work hours yet",
            WorkdayState.Before => "Before work",
            WorkdayState.Finished => "Shift complete",
            WorkdayState.Off => "Day off",
            _ => string.Empty,
        };

        var local = clock.ToLocal(now);
        var clockText = clock.FormatTime(now, settings.Hour12);
        TimeRange? range = day ? new(today.Start, today.End)
            : work!.Shift is { } shift ? new TimeRange(shift.Start, shift.End)
            : null;
        var unit = day ? "of today" : "of shift";
        var reading = showPercent
            ? string.Create(CultureInfo.InvariantCulture, $"{percent}% {unit}") + (tag.Length > 0 ? ", " + tag.ToLowerInvariant() : string.Empty)
            : state;

        return new(
            day,
            showPercent,
            percent,
            percent.ToString(CultureInfo.InvariantCulture).PadLeft(3),
            unit,
            tag,
            state,
            work?.State == WorkdayState.Setup,
            TimeDigits(local, settings.Hour12),
            Two(local.Second),
            settings.Hour12,
            local.Hour >= 12,
            clockText,
            range,
            $"Progressive Day. {reading}. {clockText}")
        {
            _now = now,
            _clock = clock,
            _pause = work?.Shift?.Pause,
            _shifts = day ? clock.ScheduledShifts(now, schedule) : Array.Empty<Shift>(),
            _alarmTimes = settings.AlarmTimes,
            WorldClocks = WorldClockContent.From(settings.WorldClocks, now, clock.Zone, settings.Hour12),
        };
    }

    /// <summary>
    /// What pressing Day or Workday leads to. Ordinarily the mode is set. While the day is
    /// showing outside work hours, the mode stays Workday: Workday looks at the shift for now,
    /// and Day goes back to the day.
    /// </summary>
    /// <returns>The settings to keep, and whether the finished shift is being looked at.</returns>
    public static (ClockSettings Settings, bool PeekWorkday) Choose(ProgressClock clock, long now, ClockSettings settings, ClockMode mode) =>
        clock.AutoDayReason(now, settings.Mode, settings.EffectiveSchedule, settings.AutoDay, beforeWork: true) is not null
            ? (settings, mode == ClockMode.Workday)
            : (settings.Mode == mode ? settings : settings with { Mode = mode }, false);

    /// <summary>
    /// The timeline over a range: <see cref="Range"/>, or while the timeline zooms from one mode's
    /// range to the other's, a range part-way between them.
    /// </summary>
    public TimelineContent Timeline(double from, double to, bool dark) =>
        TimelineContent.Create(_clock, _now, from, to, IsDay, _pause, _shifts, _alarmTimes, dark);

    /// <summary>A time on four digits. A 12-hour clock leaves the first dark before 10, as a space.</summary>
    internal static string TimeDigits(DateTime local, bool hour12) =>
        (hour12 ? (local.Hour % 12 == 0 ? 12 : local.Hour % 12).ToString(CultureInfo.InvariantCulture).PadLeft(2) : Two(local.Hour)) + Two(local.Minute);

    private static string Two(int value) => value.ToString("00", CultureInfo.InvariantCulture);
}
