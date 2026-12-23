namespace PCPulse.Clock.Tests;

[TestClass]
public class AlarmWatcherTests
{
    private static readonly ProgressClock Utc = new(TimeZoneInfo.Utc);
    private static readonly string[] Alarms = ["10:30", "15:00"];

    // 17 June 2026.
    private static long At(int hour, int minute = 0, int second = 0, int day = 17) =>
        new DateTimeOffset(2026, 6, day, hour, minute, second, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [TestMethod]
    public void AnAlarmRingsWhenItsTimeComes()
    {
        var watcher = new AlarmWatcher();

        Assert.IsNull(watcher.Check(Utc, Alarms, At(14, 59, 58)));
        Assert.IsNull(watcher.Check(Utc, Alarms, At(14, 59, 59)));
        Assert.AreEqual(At(15), watcher.Check(Utc, Alarms, At(15) + 10));
        Assert.IsNull(watcher.Check(Utc, Alarms, At(15, 0, 1) + 10), "it rings once");
    }

    [TestMethod]
    public void AnAlarmRingsOnTheExactSecond()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, Alarms, At(14, 59, 59));

        Assert.AreEqual(At(15), watcher.Check(Utc, Alarms, At(15)));
        Assert.IsNull(watcher.Check(Utc, Alarms, At(15) + 1));
    }

    [TestMethod]
    public void NothingRingsForATimeThatPassedBeforeTheFirstCheck()
    {
        var watcher = new AlarmWatcher();

        Assert.IsNull(watcher.Check(Utc, Alarms, At(15)), "the first check only notes the time");
        Assert.IsNull(watcher.Check(Utc, Alarms, At(15, 0, 1)));
    }

    [TestMethod]
    public void AnAlarmFoundAFewMinutesLateStillRings()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, Alarms, At(14, 50));

        // As after a short sleep: found five minutes late, to the millisecond.
        Assert.AreEqual(At(15), watcher.Check(Utc, Alarms, At(15, 5)));
    }

    [TestMethod]
    public void AnAlarmFoundMoreThanFiveMinutesLateIsPassedOver()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, Alarms, At(14, 50));

        Assert.IsNull(watcher.Check(Utc, Alarms, At(15, 5) + 1));
        Assert.IsNull(watcher.Check(Utc, Alarms, At(15, 6)));
    }

    [TestMethod]
    public void OfSeveralAlarmsThatCameDueTheLatestRings()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, ["15:00", "15:02", "15:03"], At(14, 59));

        Assert.AreEqual(At(15, 3), watcher.Check(Utc, ["15:00", "15:02", "15:03"], At(15, 4)));
    }

    [TestMethod]
    public void AClockSetBackDoesNotRingAndThenCarriesOn()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, Alarms, At(15, 30));

        Assert.IsNull(watcher.Check(Utc, Alarms, At(14, 59)), "the clock was set back");
        Assert.AreEqual(At(15), watcher.Check(Utc, Alarms, At(15)), "and the alarm's time comes again");
    }

    [TestMethod]
    public void AnAlarmRingsEveryDay()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, Alarms, At(10, 29, 59));
        Assert.AreEqual(At(10, 30), watcher.Check(Utc, Alarms, At(10, 30)));

        watcher.Check(Utc, Alarms, At(10, 29, 59, day: 18));
        Assert.AreEqual(At(10, 30, day: 18), watcher.Check(Utc, Alarms, At(10, 30, day: 18)));
    }

    [TestMethod]
    public void NoAlarmsAndTimesThatAreNotTimesRingNothing()
    {
        var watcher = new AlarmWatcher();
        watcher.Check(Utc, null, At(14, 59));

        Assert.IsNull(watcher.Check(Utc, null, At(15)));
        Assert.IsNull(watcher.Check(Utc, [], At(15, 1)));
        Assert.IsNull(watcher.Check(Utc, ["25:00", "soon", ""], At(15, 2)));
    }

    [TestMethod]
    public void TimeWorkedLeavesOutTheBreak()
    {
        var pause = new TimeRange(At(12), At(13));

        Assert.AreEqual(0, ProgressClock.WorkedBy(At(8), At(9), At(17), pause));
        Assert.AreEqual(2 * 3_600_000, ProgressClock.WorkedBy(At(11), At(9), At(17), pause));
        Assert.AreEqual(3 * 3_600_000, ProgressClock.WorkedBy(At(12, 30), At(9), At(17), pause));
        Assert.AreEqual(7 * 3_600_000, ProgressClock.WorkedBy(At(19), At(9), At(17), pause));
        Assert.AreEqual(8 * 3_600_000, ProgressClock.WorkedBy(At(17), At(9), At(17), null));
    }
}

[TestClass]
public class SummaryTests
{
    private static readonly ProgressClock Utc = new(TimeZoneInfo.Utc);
    private static readonly WorkSchedule Office = new([1, 2, 3, 4, 5], "09:00", "17:00", "12:00", "13:00");

    // 17 June 2026 is a Wednesday.
    private static long At(int hour, int minute = 0, int day = 17) =>
        new DateTimeOffset(2026, 6, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [TestMethod]
    public void TheDayIsSummedUpToMidnight()
    {
        Assert.AreEqual("60% of today · 9h 36m until midnight", Utc.Summary(At(14, 24), ClockMode.Day, Office, hour12: true));
        Assert.AreEqual("75% of today · 6h until midnight", Utc.Summary(At(18), ClockMode.Day, null, hour12: false));
    }

    [TestMethod]
    public void TheShiftIsSummedUpToItsEnd()
    {
        Assert.AreEqual("71% of shift · 2h until 5:00 PM", Utc.Summary(At(15), ClockMode.Workday, Office, hour12: true));
        Assert.AreEqual("71% of shift · 2h until 17:00", Utc.Summary(At(15), ClockMode.Workday, Office, hour12: false));
        Assert.AreEqual("43% of shift · On break, back in 40m · ends 5:00 PM", Utc.Summary(At(12, 20), ClockMode.Workday, Office, hour12: true));
    }

    [TestMethod]
    public void OutsideTheShiftItSaysWhenTheNextOneIs()
    {
        Assert.AreEqual("Starts at 9:00 AM · in 1h 50m", Utc.Summary(At(7, 10), ClockMode.Workday, Office, hour12: true));
        Assert.AreEqual("Shift complete · Next shift Thu 9:00 AM", Utc.Summary(At(18), ClockMode.Workday, Office, hour12: true));
        Assert.AreEqual("Next shift Mon 9:00 AM", Utc.Summary(At(10, day: 20), ClockMode.Workday, Office, hour12: true));
        Assert.AreEqual("Set your work hours in Settings", Utc.Summary(At(10), ClockMode.Workday, null, hour12: true));
    }

    [TestMethod]
    public void WithTheDayShownAfterWorkItSaysWhy()
    {
        Assert.AreEqual("Shift done · 75% of today · 6h until midnight", Utc.Summary(At(18), ClockMode.Workday, Office, hour12: true, autoDay: true));
        Assert.AreEqual("Day off · 50% of today · 12h until midnight", Utc.Summary(At(12, day: 20), ClockMode.Workday, Office, hour12: true, autoDay: true));
        Assert.AreEqual("71% of shift · 2h until 5:00 PM", Utc.Summary(At(15), ClockMode.Workday, Office, hour12: true, autoDay: true));
    }
}
