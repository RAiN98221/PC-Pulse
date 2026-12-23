using PCPulse.Clock;
using PCPulse.Diagnostics;
using PCPulse.ProgressiveDay;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class ClockPageContentTests
{
    private static readonly ProgressClock Clock = new(TimeZoneInfo.Utc);
    private static readonly WorkSchedule WithBreak = new([1, 2, 3, 4, 5], "09:00", "17:00", "12:00", "13:00");
    private static readonly ClockSettings Settings = new() { Schedule = WithBreak, AlarmTimes = ["10:30", "15:00"] };

    // 17 June 2026 is a Wednesday.
    private static long At(int hour, int minute = 0, int second = 0, int day = 17) => PanelContentTests.At(hour, minute, second, day);

    private static string Line(ClockStat stat) => $"{stat.Label} | {stat.Value} | {stat.Detail}";

    [TestMethod]
    public void WhileWorkingItShowsTheShiftTheBreakTheNextAlarmAndTheNextShift()
    {
        var page = ClockPageContent.From(Clock, At(14, 37, 52), Settings);

        Assert.AreEqual("Wednesday, June 17", page.DateText);
        Assert.AreEqual("Workday · 9:00 AM – 5:00 PM", page.WorkHeading);
        Assert.AreEqual("Day · 24 hours", page.DayHeading);
        Assert.IsFalse(page.IsRinging);
        CollectionAssert.AreEqual(
            new[]
            {
                "Worked | 4:37 / 7:00 | 2:23 left",
                "Shift | 9:00 AM – 5:00 PM | Ends in 2 h 23 min",
                "Break | 12:00 PM – 1:00 PM | Done",
                "Next alarm | 3:00 PM | In 23 min",
                "Next shift | 9:00 AM – 5:00 PM | Tomorrow",
            },
            page.Stats.Select(Line).ToArray());
        Assert.IsFalse(page.Stats.Any(static stat => stat.IsAlarm));
    }

    [TestMethod]
    public void ItShowsTheWorkdayAndTheDayWhateverThePanelIsSetTo()
    {
        foreach (var settings in new[] { Settings, Settings with { Mode = ClockMode.Workday, AutoDay = true } })
        {
            var page = ClockPageContent.From(Clock, At(18, 5), settings);

            Assert.IsFalse(page.Work.IsDay);
            Assert.AreEqual("Shift complete", page.Work.State);
            Assert.AreEqual(new TimeRange(At(9), At(17)), page.Work.Range);
            Assert.IsTrue(page.Day.IsDay);
            Assert.AreEqual(75, page.Day.Percent);
            Assert.AreEqual(string.Empty, page.Day.Tag, "the day here is not standing in for the shift");
        }
    }

    [TestMethod]
    public void BeforeWorkItCountsDownToTheShiftAndTheBreak()
    {
        var page = ClockPageContent.From(Clock, At(7, 10), Settings);

        CollectionAssert.AreEqual(
            new[]
            {
                "Worked | 0:00 / 7:00 | 7:00 left",
                "Shift | 9:00 AM – 5:00 PM | Starts in 1 h 50 min",
                "Break | 12:00 PM – 1:00 PM | In 4 h 50 min",
                "Next alarm | 10:30 AM | In 3 h 20 min",
                "Next shift | 9:00 AM – 5:00 PM | Tomorrow",
            },
            page.Stats.Select(Line).ToArray());
    }

    [TestMethod]
    public void OnBreakItSaysWhenWorkIsBackOn()
    {
        var page = ClockPageContent.From(Clock, At(12, 20), Settings);

        Assert.AreEqual("Worked | 3:00 / 7:00 | 4:00 left", Line(page.Stats[0]));
        Assert.AreEqual("Break | 12:00 PM – 1:00 PM | On break, back in 40 min", Line(page.Stats[2]));
    }

    [TestMethod]
    public void AfterWorkTheShiftIsCompleteAndTheAlarmsAreTomorrows()
    {
        var page = ClockPageContent.From(Clock, At(18, 5), Settings);

        CollectionAssert.AreEqual(
            new[]
            {
                "Worked | 7:00 / 7:00 | Shift complete",
                "Shift | 9:00 AM – 5:00 PM | Finished",
                "Break | 12:00 PM – 1:00 PM | Done",
                "Next alarm | 10:30 AM | Tomorrow",
                "Next shift | 9:00 AM – 5:00 PM | Tomorrow",
            },
            page.Stats.Select(Line).ToArray());
    }

    [TestMethod]
    public void ADayOffNamesTheNextShift()
    {
        // Saturday 20 June; work is back on Monday.
        var page = ClockPageContent.From(Clock, At(14, 37, day: 20), Settings);

        Assert.AreEqual("Workday · Day off · next shift in 2 days", page.WorkHeading);
        CollectionAssert.AreEqual(
            new[]
            {
                "Today | Day off | No shift today",
                "Next alarm | 3:00 PM | In 23 min",
                "Next shift | 9:00 AM – 5:00 PM | In 2 days",
            },
            page.Stats.Select(Line).ToArray());

        var sunday = ClockPageContent.From(Clock, At(14, 37, day: 21), Settings);
        Assert.AreEqual("Workday · Day off · next shift tomorrow", sunday.WorkHeading);
        Assert.AreEqual("Next shift | 9:00 AM – 5:00 PM | Tomorrow", Line(sunday.Stats[^1]));
    }

    [TestMethod]
    public void AShiftWithoutABreakAndNoAlarmsSaySo()
    {
        var page = ClockPageContent.From(Clock, At(10), new ClockSettings { Hour12 = false });

        // Until work hours are set, the clock goes by 9 to 5 on weekdays.
        Assert.AreEqual("Workday · 09:00 – 17:00", page.WorkHeading);
        CollectionAssert.AreEqual(
            new[]
            {
                "Worked | 1:00 / 8:00 | 7:00 left",
                "Shift | 09:00 – 17:00 | Ends in 7 h 00 min",
                "Break | None | No break set",
                "Next alarm | None | No alarms set",
                "Next shift | 09:00 – 17:00 | Tomorrow",
            },
            page.Stats.Select(Line).ToArray());
    }

    [TestMethod]
    public void WorkHoursThatMakeNoSenseAskForNewOnes()
    {
        var broken = new ClockSettings { Schedule = new WorkSchedule([], "09:00", "17:00") };
        var page = ClockPageContent.From(Clock, At(10), broken);

        Assert.AreEqual("Workday · No work hours yet", page.WorkHeading);
        Assert.AreEqual("Today | No work hours | Set them in Settings", Line(page.Stats[0]));
        Assert.AreEqual(2, page.Stats.Count, "today and the next alarm; there is no next shift");
        Assert.IsTrue(page.Work.NeedsSetup);
    }

    [TestMethod]
    public void ARingingAlarmTakesTheNextAlarmsPlace()
    {
        var page = ClockPageContent.From(Clock, At(15, 0, 20), Settings, ringing: At(15));

        Assert.IsTrue(page.IsRinging);
        var alarm = page.Stats.Single(static stat => stat.IsAlarm);
        Assert.AreEqual("Alarm | 3:00 PM | Ringing now", Line(alarm));
        Assert.IsFalse(page.Stats.Any(static stat => stat.Label == "Next alarm"));
    }

    [TestMethod]
    public void TimeLeftCountsPartOfAMinuteAsAWholeOne()
    {
        Assert.AreEqual("1 min", ClockPageContent.Words(1));
        Assert.AreEqual("1 min", ClockPageContent.Words(60_000));
        Assert.AreEqual("2 min", ClockPageContent.Words(60_001));
        Assert.AreEqual("59 min", ClockPageContent.Words(59 * 60_000));
        Assert.AreEqual("1 h 00 min", ClockPageContent.Words(60 * 60_000));
        Assert.AreEqual("2 h 05 min", ClockPageContent.Words(125 * 60_000));
        Assert.AreEqual("0 min", ClockPageContent.Words(-5));
        Assert.AreEqual("0:05", ClockPageContent.HoursAndMinutes(5));
        Assert.AreEqual("12:00", ClockPageContent.HoursAndMinutes(720));
    }

    [TestMethod]
    public void ANightShiftIsTodaysWhileItIsBeingWorked()
    {
        // Thursday and Friday nights, 22:00 to 06:00. At 02:00 on Friday the 19th, Thursday's shift is on.
        var nights = new ClockSettings { Schedule = new WorkSchedule([4, 5], "22:00", "06:00"), Hour12 = false };
        var page = ClockPageContent.From(Clock, At(2, day: 19), nights);

        Assert.AreEqual("Workday · 22:00 – 06:00", page.WorkHeading);
        Assert.AreEqual("Worked | 4:00 / 8:00 | 4:00 left", Line(page.Stats[0]));
        Assert.AreEqual("Shift | 22:00 – 06:00 | Ends in 4 h 00 min", Line(page.Stats[1]));
        Assert.AreEqual("Next shift", page.Stats[^1].Label);
    }
}

[TestClass]
public class AlarmContentTests
{
    private static readonly ProgressClock Clock = new(TimeZoneInfo.Utc);

    [TestMethod]
    public void TheBannerShowsWhenTheAlarmWasSetFor()
    {
        var afternoon = AlarmContent.From(Clock, PanelContentTests.At(15), hour12: true);
        Assert.AreEqual(" 300", afternoon.Digits);
        Assert.IsTrue(afternoon.Hour12);
        Assert.IsTrue(afternoon.IsAfternoon);
        Assert.AreEqual("3:00 PM", afternoon.Text);
        Assert.AreEqual("Alarm · 3:00 PM", afternoon.Announcement);

        var morning = AlarmContent.From(Clock, PanelContentTests.At(10, 30), hour12: true);
        Assert.AreEqual("1030", morning.Digits);
        Assert.IsFalse(morning.IsAfternoon);

        var military = AlarmContent.From(Clock, PanelContentTests.At(6, 5), hour12: false);
        Assert.AreEqual("0605", military.Digits);
        Assert.IsFalse(military.Hour12);
        Assert.AreEqual("06:05", military.Text);
    }
}

[TestClass]
public class AlarmSoundTests
{
    [TestMethod]
    public void TheSoundsAreTheExtensionsFour()
    {
        CollectionAssert.AreEqual(
            new[] { "classic:Classic Beep:alarm-beep.wav", "chime:Soft Chime:alarm-chime.wav", "double:Double Beep:alarm-double.wav", "ping:Bright Ping:alarm-ping.wav" },
            AlarmSounds.All.Select(static sound => $"{sound.Id}:{sound.Name}:{sound.File}").ToArray());
        Assert.AreEqual(AlarmSounds.DefaultId, new ClockSettings().AlarmSound);
    }

    [TestMethod]
    public void ANameThatIsNoSoundGetsTheDefault()
    {
        Assert.AreEqual("chime", AlarmSounds.Find("chime").Id);
        Assert.AreEqual("ping", AlarmSounds.Find(" PING ").Id);
        Assert.AreEqual("classic", AlarmSounds.Find("gong").Id);
        Assert.AreEqual("classic", AlarmSounds.Find(null).Id);
        Assert.AreEqual(Path.Combine("C:\\app", "Assets", "Sounds", "alarm-double.wav"), AlarmSounds.PathOf(AlarmSounds.Find("double"), "C:\\app"));
    }

    [TestMethod]
    public void EverySoundIsAWaveFileThatShipsWithTheApp()
    {
        // The test runs from tests\PCPulse.App.Tests\bin\...; the sounds are in the app's project.
        var folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "PCPulse.slnx")))
        {
            folder = Path.GetDirectoryName(folder);
        }

        Assert.IsNotNull(folder, "the solution folder");
        foreach (var sound in AlarmSounds.All)
        {
            var bytes = File.ReadAllBytes(AlarmSounds.PathOf(sound, Path.Combine(folder, "src", "PCPulse.App")));
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4), sound.File);
            Assert.AreEqual("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4), sound.File);
            // Plain PCM, which Windows plays without a codec.
            Assert.AreEqual(1, BitConverter.ToInt16(bytes, 20), sound.File);
        }
    }

    [TestMethod]
    public void TheSoundIsKeptInTheSettingsFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            Assert.IsTrue(store.Save(new AppSettings { Clock = new ClockSettings { AlarmSound = "chime" } }));
            StringAssert.Contains(File.ReadAllText(path), "\"alarmSound\": \"chime\"");
            Assert.AreEqual("chime", store.Load().Clock.AlarmSound);

            File.WriteAllText(path, """{ "clock": { "alarmSound": null } }""");
            Assert.AreEqual("classic", store.Load().Clock.AlarmSound);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.AreNotEqual(new ClockSettings(), new ClockSettings { AlarmSound = "ping" });
    }

    [TestMethod]
    public void AlarmsCanBeMutedForATest()
    {
        Assert.IsFalse(SimulationOptions.Parse(["--clock-time", "2026-06-17T07:05"]).Mute);
        Assert.IsTrue(SimulationOptions.Parse(["--mute"]).Mute);
        Assert.IsTrue(SimulationOptions.Parse(["--windowed", "--MUTE", "--add-degrees", "5"]).Mute);
        Assert.AreEqual(5, SimulationOptions.Parse(["--mute", "--add-degrees", "5"]).AddDegrees);
    }
}
