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
