namespace PCPulse.Clock.Tests;

/// <summary>The clock's behaviour in plain cases, worked out by hand. ParityTests covers the breadth.</summary>
[TestClass]
public class ProgressClockTests
{
    private const long Minute = 60_000;
    private const long Hour = 60 * Minute;

    private static readonly ProgressClock NewYork = new(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"));
    private static readonly ProgressClock Utc = new(TimeZoneInfo.Utc);

    // Monday to Friday, 9 to 5:30 with lunch from 12 to 1: eight and a half hours, seven and a half of them worked.
    private static readonly WorkSchedule Office = new([1, 2, 3, 4, 5], "09:00", "17:30", "12:00", "13:00");

    // Thursday and Friday nights, 10 pm to 6 am.
    private static readonly WorkSchedule Nights = new([4, 5], "22:00", "06:00");

    [TestMethod]
    public void TheDayRunsFromMidnightToMidnight()
    {
        var progress = NewYork.DayProgress(At(2026, 6, 17, 6, 0));

        Assert.AreEqual(25.0, progress.Percent);
        Assert.AreEqual(At(2026, 6, 17, 0, 0), progress.Start);
        Assert.AreEqual(At(2026, 6, 18, 0, 0), progress.End);
        Assert.AreEqual(0.0, NewYork.DayProgress(progress.Start).Percent);
    }

    [TestMethod]
    public void TheDayTheClocksGoForwardIsAnHourShort()
    {
        // 8 March 2026 in New York has 23 hours. Noon is 11 hours in.
        var progress = NewYork.DayProgress(At(2026, 3, 8, 12, 0));

        Assert.AreEqual(23 * Hour, progress.End - progress.Start);
        Assert.AreEqual(100.0 * 11 / 23, progress.Percent, 1e-12);
    }

    [TestMethod]
    public void TheDayTheClocksGoBackIsAnHourLong()
    {
        var progress = NewYork.DayProgress(At(2026, 11, 1, 12, 0));

        Assert.AreEqual(25 * Hour, progress.End - progress.Start);
        Assert.AreEqual(100.0 * 13 / 25, progress.Percent, 1e-12);
    }

    [TestMethod]
    public void BeforeWorkTheShiftIsStillToCome()
    {
        var progress = NewYork.WorkdayProgress(At(2026, 6, 17, 7, 30), Office);

        Assert.AreEqual(WorkdayState.Before, progress.State);
        Assert.AreEqual(0.0, progress.Percent);
        Assert.AreEqual(At(2026, 6, 17, 9, 0), progress.Next);
        Assert.AreEqual(new Shift(At(2026, 6, 17, 9, 0), At(2026, 6, 17, 17, 30), new TimeRange(At(2026, 6, 17, 12, 0), At(2026, 6, 17, 13, 0))), progress.Shift);
    }

    [TestMethod]
    public void WorkCountsTowardThePercentAndTheBreakDoesNot()
    {
        // A third of the 7.5 working hours by 11:30.
        var morning = NewYork.WorkdayProgress(At(2026, 6, 17, 11, 30), Office);
        Assert.AreEqual(WorkdayState.Working, morning.State);
        Assert.AreEqual(100.0 * 2.5 / 7.5, morning.Percent!.Value, 1e-12);
        Assert.AreEqual(At(2026, 6, 17, 17, 30), morning.End);
        Assert.AreEqual(At(2026, 6, 17, 13, 0), morning.Resume);

        // Through lunch it stays at 3 of 7.5 hours.
        var lunch = NewYork.WorkdayProgress(At(2026, 6, 17, 12, 40), Office);
        Assert.AreEqual(WorkdayState.Break, lunch.State);
        Assert.AreEqual(40.0, lunch.Percent!.Value, 1e-12);

        var afternoon = NewYork.WorkdayProgress(At(2026, 6, 17, 13, 0), Office);
        Assert.AreEqual(WorkdayState.Working, afternoon.State);
        Assert.AreEqual(40.0, afternoon.Percent!.Value, 1e-12);

        Assert.AreEqual(100.0 * 6.5 / 7.5, NewYork.WorkdayProgress(At(2026, 6, 17, 16, 30), Office).Percent!.Value, 1e-12);
    }

    [TestMethod]
    public void TheShiftStartsOnTheDotAndEndsJustBeforeItsEnd()
    {
        Assert.AreEqual(WorkdayState.Before, NewYork.WorkdayProgress(At(2026, 6, 17, 9, 0) - 1, Office).State);
        Assert.AreEqual(WorkdayState.Working, NewYork.WorkdayProgress(At(2026, 6, 17, 9, 0), Office).State);
        Assert.AreEqual(WorkdayState.Working, NewYork.WorkdayProgress(At(2026, 6, 17, 17, 30) - 1, Office).State);
        Assert.AreEqual(WorkdayState.Finished, NewYork.WorkdayProgress(At(2026, 6, 17, 17, 30), Office).State);
    }

    [TestMethod]
    public void AfterWorkTheFinishedShiftStaysOnShowUntilMidnight()
    {
        var evening = NewYork.WorkdayProgress(At(2026, 6, 17, 21, 0), Office);

        Assert.AreEqual(WorkdayState.Finished, evening.State);
        Assert.AreEqual(100.0, evening.Percent);
        Assert.AreEqual(At(2026, 6, 17, 9, 0), evening.Shift!.Start);
        Assert.AreEqual(At(2026, 6, 18, 9, 0), evening.Next);
    }

    [TestMethod]
    public void ADayOffShowsTheNextShift()
    {
        // Saturday 13 June; back on Monday the 15th.
        var saturday = NewYork.WorkdayProgress(At(2026, 6, 13, 10, 0), Office);

        Assert.AreEqual(WorkdayState.Off, saturday.State);
        Assert.AreEqual(0.0, saturday.Percent);
        Assert.AreEqual(At(2026, 6, 15, 9, 0), saturday.Next);
        Assert.AreEqual(At(2026, 6, 15, 9, 0), saturday.Shift!.Start);
    }

    [TestMethod]
    public void ANightShiftBelongsToTheDayItStartsOn()
    {
        // Friday's shift runs into Saturday morning, though Saturday isn't a working day.
        var small = NewYork.WorkdayProgress(At(2026, 6, 13, 2, 0), Nights);
        Assert.AreEqual(WorkdayState.Working, small.State);
        Assert.AreEqual(50.0, small.Percent);
        Assert.AreEqual(At(2026, 6, 12, 22, 0), small.Shift!.Start);
        Assert.AreEqual(At(2026, 6, 13, 6, 0), small.End);

        // After it, Saturday is finished, with nothing until Thursday night.
        var later = NewYork.WorkdayProgress(At(2026, 6, 13, 9, 0), Nights);
        Assert.AreEqual(WorkdayState.Finished, later.State);
        Assert.AreEqual(At(2026, 6, 18, 22, 0), later.Next);

        // Thursday evening before ten: today's shift is still to come.
        Assert.AreEqual(WorkdayState.Before, NewYork.WorkdayProgress(At(2026, 6, 18, 20, 0), Nights).State);
    }

    [TestMethod]
    public void WithoutAValidScheduleThereIsNothingToMeasure()
    {
        var now = At(2026, 6, 17, 10, 0);

        Assert.AreEqual(new WorkdayProgress(WorkdayState.Setup), NewYork.WorkdayProgress(now, null));
        Assert.AreEqual(WorkdayState.Setup, NewYork.WorkdayProgress(now, Office with { End = "09:00" }).State);
        Assert.IsEmpty(NewYork.ScheduledShifts(now, null));
        Assert.AreEqual(0, NewYork.ProgressPercent(now, ClockMode.Workday, null));
    }

    [TestMethod]
    public void ShiftsAreListedFromYesterdayThroughNextWeek()
    {
        // From Wednesday 17 June: Tuesday the 16th to Thursday the 25th, without the weekend.
        var shifts = NewYork.ScheduledShifts(At(2026, 6, 17, 10, 0), Office);

        Assert.HasCount(8, shifts);
        Assert.AreEqual(At(2026, 6, 16, 9, 0), shifts[0].Start);
        Assert.AreEqual(At(2026, 6, 25, 9, 0), shifts[^1].Start);
        Assert.IsTrue(shifts.Zip(shifts.Skip(1)).All(static pair => pair.First.Start < pair.Second.Start));
    }

    [TestMethod]
    public void AShiftOverTheSkippedHourIsAnHourShorter()
    {
        // Sunday 8 March 2026: 1:30 to 4:15 on the clock is 1 hour 45 minutes, not 2:45.
        var weekend = new WorkSchedule([0], "01:30", "04:15");

        var shift = NewYork.ScheduledShifts(At(2026, 3, 8, 12, 0), weekend).Single(shift => shift.Start == At(2026, 3, 8, 1, 30));

        Assert.AreEqual(105 * Minute, shift.End - shift.Start);
    }

    [TestMethod]
    public void AClockTimeThatIsSkippedLandsLaterAndOneThatRepeatsIsTheFirst()
    {
        // 2:30 doesn't exist on 8 March in New York; it lands at 3:30 daylight time (07:30 UTC).
        Assert.AreEqual(Utc.ToInstant(new(2026, 3, 8, 7, 30, 0)), NewYork.ToInstant(new(2026, 3, 8, 2, 30, 0)));
        Assert.AreEqual(new DateTime(2026, 3, 8, 3, 30, 0), NewYork.ToLocal(NewYork.ToInstant(new(2026, 3, 8, 2, 30, 0))));

        // 1:30 comes twice on 1 November; the first is daylight time (05:30 UTC).
        Assert.AreEqual(Utc.ToInstant(new(2026, 11, 1, 5, 30, 0)), NewYork.ToInstant(new(2026, 11, 1, 1, 30, 0)));
    }

    [TestMethod]
    public void TheTimelineHasFortyEightBlocksLitUpToNow()
    {
        var day = NewYork.DayProgress(At(2026, 6, 17, 6, 15));

        var blocks = ProgressClock.TimelineBlocksFor(At(2026, 6, 17, 6, 15), day.Start, day.End);

        // Half-hour blocks: twelve are past, the thirteenth is half lit.
        Assert.HasCount(ProgressClock.TimelineBlockCount, blocks);
        Assert.IsTrue(blocks.Take(12).All(static block => block is { Lit: 1, Current: false, Paused: false }));
        Assert.AreEqual(new TimelineBlock(day.Start + (6 * Hour), day.Start + (6 * Hour) + (30 * Minute), 0.5, true, false, 12.5 / 48), blocks[12]);
        Assert.IsTrue(blocks.Skip(13).All(static block => block is { Lit: 0, Current: false }));
        Assert.AreEqual(47.5 / 48, blocks[^1].Color, 1e-12);
    }

    [TestMethod]
    public void BlocksInTheBreakArePausedAndColourFollowsTimeWorked()
    {
        var shift = NewYork.WorkdayProgress(At(2026, 6, 17, 10, 0), Office).Shift!;

        var blocks = ProgressClock.TimelineBlocksFor(At(2026, 6, 17, 10, 0), shift.Start, shift.End, shift.Pause);

        // 8.5 hours in 48 blocks; lunch (hours 3 to 4) covers the blocks whose middle is in it.
        var paused = blocks.Select(static (block, index) => (block, index)).Where(static pair => pair.block.Paused).Select(static pair => pair.index).ToArray();
        CollectionAssert.AreEqual(new[] { 17, 18, 19, 20, 21, 22 }, paused);

        // Colour stands still over lunch and reaches the end of the palette by the end.
        Assert.AreEqual(blocks[18].Color, blocks[21].Color);
        Assert.AreEqual(0.4, blocks[20].Color, 1e-12);
        Assert.IsGreaterThan(0.98, blocks[^1].Color);
    }

    [TestMethod]
    public void TheScaleMarksClockTimesNotEvenSpacing()
    {
        var day = NewYork.DayProgress(At(2026, 3, 8, 12, 0));

        var hours = NewYork.ScaleMarks(day.Start, day.End, 60);

        // No 2 o'clock on the day the clocks go forward; midnight at both ends.
        CollectionAssert.AreEqual(
            new[] { 0, 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 0 },
            hours.Select(static mark => mark.Hour).ToArray());
        Assert.AreEqual(day.Start, hours[0].Time);
        Assert.AreEqual(day.End, hours[^1].Time);

        var shift = NewYork.ScaleMarks(At(2026, 6, 17, 9, 0), At(2026, 6, 17, 10, 0), 30);
        CollectionAssert.AreEqual(new[] { (9, 0), (9, 30), (10, 0) }, shift.Select(static mark => (mark.Hour, mark.Minute)).ToArray());

        // A range that starts between marks begins at the next one.
        var late = NewYork.ScaleMarks(At(2026, 6, 17, 9, 7) + 1, At(2026, 6, 17, 9, 45), 10);
        CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, late.Select(static mark => mark.Minute).ToArray());
    }

    [TestMethod]
    public void AlarmsAreFoundInARangeEarliestFirst()
    {
        var day = NewYork.DayProgress(At(2026, 6, 17, 12, 0));

        var alarms = NewYork.AlarmsBetween(["18:45", "07:30", "not a time", "00:00"], day.Start, day.End);

        // Midnight is in the range at both ends.
        CollectionAssert.AreEqual(
            new[] { At(2026, 6, 17, 0, 0), At(2026, 6, 17, 7, 30), At(2026, 6, 17, 18, 45), At(2026, 6, 18, 0, 0) },
            alarms.ToArray());
        Assert.IsEmpty(NewYork.AlarmsBetween(null, day.Start, day.End));
        Assert.IsEmpty(NewYork.AlarmsBetween(["07:30"], At(2026, 6, 17, 8, 0), At(2026, 6, 17, 9, 0)));
    }

    [TestMethod]
    public void AnAlarmRingsNextTodayOrTomorrow()
    {
        Assert.AreEqual(At(2026, 6, 17, 7, 30), NewYork.NextAlarmTime("07:30", At(2026, 6, 17, 7, 29)));
        Assert.AreEqual(At(2026, 6, 18, 7, 30), NewYork.NextAlarmTime("07:30", At(2026, 6, 17, 7, 30)));
        Assert.AreEqual(At(2026, 6, 18, 7, 30), NewYork.NextAlarmTime("07:30", At(2026, 6, 17, 23, 0)));
        Assert.IsNull(NewYork.NextAlarmTime("7:30", At(2026, 6, 17, 7, 0)));
    }

    [TestMethod]
    public void ShowTheDayAfterWorkAppliesOnceTheShiftIsOverAndOnDaysOff()
    {
        var working = At(2026, 6, 17, 10, 0);
        var evening = At(2026, 6, 17, 21, 0);
        var saturday = At(2026, 6, 13, 10, 0);

        Assert.IsNull(NewYork.AutoDayReason(working, ClockMode.Workday, Office, autoDay: true));
        Assert.AreEqual(WorkdayState.Finished, NewYork.AutoDayReason(evening, ClockMode.Workday, Office, autoDay: true));
        Assert.AreEqual(WorkdayState.Off, NewYork.AutoDayReason(saturday, ClockMode.Workday, Office, autoDay: true));
        Assert.IsNull(NewYork.AutoDayReason(evening, ClockMode.Workday, Office, autoDay: false));
        Assert.IsNull(NewYork.AutoDayReason(evening, ClockMode.Day, Office, autoDay: true));
        Assert.AreEqual("Shift done", ProgressClock.AutoDayTag(WorkdayState.Finished));
        Assert.AreEqual("Day off", ProgressClock.AutoDayTag(WorkdayState.Off));

        // Before the shift the extension keeps the shift; PC Pulse's dashboard asks for the day then too.
        var early = At(2026, 6, 17, 7, 0);
        Assert.IsNull(NewYork.AutoDayReason(early, ClockMode.Workday, Office, autoDay: true));
        Assert.AreEqual(WorkdayState.Before, NewYork.AutoDayReason(early, ClockMode.Workday, Office, autoDay: true, beforeWork: true));
        Assert.IsNull(NewYork.AutoDayReason(early, ClockMode.Workday, Office, autoDay: false, beforeWork: true));
        Assert.IsNull(NewYork.AutoDayReason(working, ClockMode.Workday, Office, autoDay: true, beforeWork: true));
        Assert.AreEqual("Before work", ProgressClock.AutoDayTag(WorkdayState.Before));
        Assert.AreEqual(29, NewYork.ProgressPercent(early, ClockMode.Workday, Office, autoDay: true, beforeWork: true));

        // The percent is the shift's, or the day's while the day is showing: 21:00 is 87.5% of the day.
        Assert.AreEqual(100, NewYork.ProgressPercent(evening, ClockMode.Workday, Office));
        Assert.AreEqual(88, NewYork.ProgressPercent(evening, ClockMode.Workday, Office, autoDay: true));
        Assert.AreEqual(88, NewYork.ProgressPercent(evening, ClockMode.Day, Office));
        Assert.AreEqual(13, NewYork.ProgressPercent(working, ClockMode.Workday, Office));
    }

    [TestMethod]
    public void TimeLeftCountsPartOfAMinuteAsAMinute()
    {
        Assert.AreEqual("0m", ProgressClock.Duration(0));
        Assert.AreEqual("0m", ProgressClock.Duration(-5000));
        Assert.AreEqual("1m", ProgressClock.Duration(1));
        Assert.AreEqual("1h", ProgressClock.Duration(Hour));
        Assert.AreEqual("1h 1m", ProgressClock.Duration(Hour + 1));
        Assert.AreEqual("2d 1h 5m", ProgressClock.Duration((49 * Hour) + (5 * Minute)));
        Assert.AreEqual("7d", ProgressClock.Duration(7 * 24 * Hour));
    }

    [TestMethod]
    public void ThePaletteRunsFromBlueThroughPurpleToRed()
    {
        Assert.AreEqual("rgb(66, 133, 255)", ProgressClock.ProgressColor(0, dark: true).ToString());
        Assert.AreEqual("rgb(161, 95, 235)", ProgressClock.ProgressColor(0.5, dark: true).ToString());
        Assert.AreEqual("rgb(255, 69, 79)", ProgressClock.ProgressColor(1, dark: true).ToString());
        Assert.AreEqual(new ClockColor(29, 93, 191), ProgressClock.ProgressColor(-3, dark: false));
        Assert.AreEqual(new ClockColor(197, 32, 52), ProgressClock.ProgressColor(7, dark: false));
        Assert.AreEqual(new ClockColor(73, 76, 191), ProgressClock.ProgressColor(0.25, dark: false));
    }

    [TestMethod]
    public void TimesAreWrittenOnATwelveOrTwentyFourHourClock()
    {
        var morning = At(2026, 6, 17, 9, 5);
        var night = At(2026, 6, 17, 0, 7) + 42_000;

        Assert.AreEqual("9:05 AM", NewYork.FormatTime(morning, hour12: true));
        Assert.AreEqual("09:05", NewYork.FormatTime(morning, hour12: false));
        Assert.AreEqual("12:07:42 AM", NewYork.FormatTime(night, hour12: true, seconds: true));
        Assert.AreEqual("00:07:42", NewYork.FormatTime(night, hour12: false, seconds: true));
        Assert.AreEqual("13:05", Utc.FormatTime(morning, hour12: false));
    }

    [TestMethod]
    public void TimesOfDayAreFiveCharactersOnATwentyFourHourClock()
    {
        foreach (var time in new[] { "00:00", "09:30", "19:59", "23:59" })
        {
            Assert.IsTrue(ClockTime.IsValid(time), time);
        }

        foreach (var time in new[] { null, "", "9:30", "24:00", "23:60", "09-30", "09:3", "09:300", " 9:30", "०९:३०", "09:30\n" })
        {
            Assert.IsFalse(ClockTime.IsValid(time), time ?? "null");
        }

        Assert.AreEqual(570, ClockTime.Minutes("09:30"));
        Assert.AreEqual(480, ClockTime.Offset("17:00", "09:00"));
        Assert.AreEqual(480, ClockTime.Offset("06:00", "22:00"));
        Assert.AreEqual(0, ClockTime.Offset("09:00", "09:00"));
    }

    [TestMethod]
    public void AScheduleSaysWhatIsWrongWithIt()
    {
        Assert.AreEqual(string.Empty, WorkSchedule.Suggested.Error());
        Assert.IsTrue(Office.IsValid);
        Assert.IsTrue(Nights.IsValid);
        Assert.AreEqual("Select at least one workday.", (Office with { Days = [] }).Error());
        Assert.AreEqual("Select at least one workday.", (Office with { Days = [1, 7] }).Error());
        Assert.AreEqual("Enter different start and end times.", (Office with { End = "09:00" }).Error());
        Assert.AreEqual("Enter both break times.", (Office with { BreakEnd = "" }).Error());
        Assert.AreEqual("Schedule the break within the shift and leave some working time.", (Office with { BreakStart = "17:00", BreakEnd = "18:00" }).Error());
        Assert.AreEqual("Schedule the break within the shift and leave some working time.", (Office with { BreakStart = "09:00", BreakEnd = "17:30" }).Error());

        // A night shift's break can be after midnight.
        Assert.IsTrue((Nights with { BreakStart = "02:00", BreakEnd = "02:30" }).IsValid);
    }

    private static long At(int year, int month, int day, int hour, int minute) =>
        NewYork.ToInstant(new DateTime(year, month, day, hour, minute, 0));
}
