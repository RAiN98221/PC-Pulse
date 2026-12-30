using Microsoft.Win32;
using PCPulse.Clock;
using PCPulse.Kiosk;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class SchedulePreviewTests
{
    private static readonly WorkSchedule Office = new([1, 2, 3, 4, 5], "09:00", "17:00", "12:00", "13:00");

    [TestMethod]
    public void AnOfficeDayShowsItsHoursBreakAndTotals()
    {
        var preview = SchedulePreview.Create(Office, hour12: true);

        Assert.IsTrue(preview.IsValid);
        Assert.IsTrue(preview.HasBreak);
        Assert.AreEqual("Mon–Fri · 9:00 AM – 5:00 PM", preview.Summary);
        Assert.AreEqual("7 h of work · 60 min break", preview.Total);

        // 48 half-hour blocks: off until 9, work, the break from 12 to 13, work until 17, off.
        Assert.AreEqual(48, preview.Blocks.Count);
        Assert.AreEqual(PreviewBlockKind.Off, preview.Blocks[17].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, preview.Blocks[18].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, preview.Blocks[23].Kind);
        Assert.AreEqual(PreviewBlockKind.Break, preview.Blocks[24].Kind);
        Assert.AreEqual(PreviewBlockKind.Break, preview.Blocks[25].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, preview.Blocks[26].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, preview.Blocks[33].Kind);
        Assert.AreEqual(PreviewBlockKind.Off, preview.Blocks[34].Kind);

        // The colours run from the start of the palette to its end over the time worked.
        Assert.AreEqual(15 / 420.0, preview.Blocks[18].Color, 1e-9);
        Assert.AreEqual(405 / 420.0, preview.Blocks[33].Color, 1e-9);
        Assert.IsTrue(preview.Blocks[26].Color > preview.Blocks[23].Color);
    }

    [TestMethod]
    public void TheScaleMarksEveryQuarterHourAndNumbersEveryHour()
    {
        var preview = SchedulePreview.Create(Office, hour12: true);

        Assert.AreEqual(97, preview.Ticks.Count);
        Assert.AreEqual(new PreviewTick(0, 10, false), preview.Ticks[0]);
        Assert.AreEqual(3, preview.Ticks[1].Height);
        Assert.AreEqual(6, preview.Ticks[2].Height);
        Assert.AreEqual(new PreviewTick(9 / 24.0, 10, true), preview.Ticks[36]);
        Assert.IsTrue(preview.Ticks[68].InShift, "17:00 itself is still the shift's");
        Assert.IsFalse(preview.Ticks[69].InShift);

        Assert.AreEqual(25, preview.Labels.Count);
        Assert.AreEqual(new PreviewLabel(0, "0", false), preview.Labels[0]);
        Assert.AreEqual(new PreviewLabel(0.5, "12", true), preview.Labels[12]);
        Assert.AreEqual("24", preview.Labels[24].Text);
    }

    [TestMethod]
    public void FlagsMarkTheStartAndTheEnd()
    {
        var preview = SchedulePreview.Create(Office, hour12: true);

        CollectionAssert.AreEqual(
            new[] { new PreviewFlag(9 / 24.0, "9:00 AM", FlagAlign.Centre), new PreviewFlag(17 / 24.0, "5:00 PM", FlagAlign.Centre) },
            preview.Flags.ToArray());

        var military = SchedulePreview.Create(Office, hour12: false);
        Assert.AreEqual("09:00", military.Flags[0].Text);
        Assert.AreEqual("Mon–Fri · 09:00 – 17:00", military.Summary);
    }

    [TestMethod]
    public void FlagsNearAnEndKeepTheirTextInside()
    {
        var early = SchedulePreview.Create(new WorkSchedule([1], "01:00", "23:00"), hour12: false);
        Assert.AreEqual(FlagAlign.Left, early.Flags[0].Align);
        Assert.AreEqual(FlagAlign.Right, early.Flags[1].Align);

        // A shift that ends at midnight ends at the right edge.
        var toMidnight = SchedulePreview.Create(new WorkSchedule([1], "16:00", "00:00"), hour12: false);
        Assert.AreEqual(1.0, toMidnight.Flags[1].Position);
        Assert.AreEqual(FlagAlign.Right, toMidnight.Flags[1].Align);
        Assert.AreEqual("Mon · 16:00 – 00:00 next day", toMidnight.Summary);
        Assert.AreEqual("8 h of work", toMidnight.Total);
    }

    [TestMethod]
    public void ANightShiftWrapsRoundMidnight()
    {
        var nights = SchedulePreview.Create(new WorkSchedule([4, 5], "22:00", "06:00", "02:00", "02:30"), hour12: true);

        Assert.IsTrue(nights.IsValid);
        Assert.AreEqual("Thu, Fri · 10:00 PM – 6:00 AM next day", nights.Summary);
        Assert.AreEqual("7:30 h of work · 30 min break", nights.Total);
        Assert.AreEqual(PreviewBlockKind.Work, nights.Blocks[0].Kind);
        Assert.AreEqual(PreviewBlockKind.Break, nights.Blocks[4].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, nights.Blocks[11].Kind);
        Assert.AreEqual(PreviewBlockKind.Off, nights.Blocks[12].Kind);
        Assert.AreEqual(PreviewBlockKind.Off, nights.Blocks[43].Kind);
        Assert.AreEqual(PreviewBlockKind.Work, nights.Blocks[44].Kind);
        Assert.IsTrue(nights.Blocks[0].Color > nights.Blocks[47].Color, "after midnight is later in the shift");
    }

    [TestMethod]
    public void AScheduleThatCannotBeSavedSaysWhy()
    {
        var noDays = SchedulePreview.Create(Office with { Days = [] }, hour12: true);
        Assert.IsFalse(noDays.IsValid);
        Assert.AreEqual("No workdays · 9:00 AM – 5:00 PM", noDays.Summary);
        Assert.AreEqual("Select at least one workday.", noDays.Total);
        Assert.AreEqual(PreviewBlockKind.Work, noDays.Blocks[20].Kind, "the hours still show");
        Assert.IsFalse(noDays.HasBreak, "a break only shows for a schedule that can be saved");

        var sameTimes = SchedulePreview.Create(Office with { End = "09:00" }, hour12: true);
        Assert.AreEqual("Set start and end times", sameTimes.Summary);
        Assert.AreEqual("Enter different start and end times.", sameTimes.Total);
        Assert.AreEqual(0, sameTimes.Flags.Count);
        Assert.IsTrue(sameTimes.Blocks.All(static block => block.Kind == PreviewBlockKind.Off));

        var badBreak = SchedulePreview.Create(Office with { BreakStart = "18:00", BreakEnd = "19:00" }, hour12: true);
        Assert.AreEqual("Schedule the break within the shift and leave some working time.", badBreak.Total);
    }

    [TestMethod]
    public void WorkdaysAreNamedWithRunsJoined()
    {
        Assert.AreEqual("Mon–Fri", SchedulePreview.DaysText([1, 2, 3, 4, 5]));
        Assert.AreEqual("Mon–Sun", SchedulePreview.DaysText([0, 1, 2, 3, 4, 5, 6]));
        Assert.AreEqual("Mon, Wed, Sat, Sun", SchedulePreview.DaysText([1, 3, 6, 0]));
        Assert.AreEqual("Mon, Tue, Thu–Sat", SchedulePreview.DaysText([1, 2, 4, 5, 6]));
        Assert.AreEqual("Fri–Sun", SchedulePreview.DaysText([5, 6, 0]));
        Assert.AreEqual("Sun", SchedulePreview.DaysText([0]));
        Assert.AreEqual(string.Empty, SchedulePreview.DaysText([]));
        Assert.AreEqual(string.Empty, SchedulePreview.DaysText(null));
    }

    [TestMethod]
    public void TimesAreShownOnTheChosenClock()
    {
        Assert.AreEqual("12:00 AM", SchedulePreview.TimeLabel("00:00", hour12: true));
        Assert.AreEqual("12:05 PM", SchedulePreview.TimeLabel("12:05", hour12: true));
        Assert.AreEqual("3:00 PM", SchedulePreview.TimeLabel("15:00", hour12: true));
        Assert.AreEqual("15:00", SchedulePreview.TimeLabel("15:00", hour12: false));
        Assert.AreEqual("soon", SchedulePreview.TimeLabel("soon", hour12: true));
    }
}

[TestClass]
public class AlarmListTests
{
    [TestMethod]
    public void AnAlarmIsAddedInOrder()
    {
        var (times, error) = AlarmList.Add(["10:30", "15:00"], "07:45");

        Assert.AreEqual(string.Empty, error);
        CollectionAssert.AreEqual(new[] { "07:45", "10:30", "15:00" }, times.ToArray());
    }

    [TestMethod]
    public void TheSameTimeTwiceIsRefused()
    {
        var (times, error) = AlarmList.Add(["10:30"], "10:30");

        Assert.AreEqual("An alarm already exists at that time.", error);
        CollectionAssert.AreEqual(new[] { "10:30" }, times.ToArray());
    }

    [TestMethod]
    public void ATimeThatIsNotOneIsRefused()
    {
        Assert.AreEqual("Choose an hour and a minute.", AlarmList.Add([], "").Error);
        Assert.AreEqual("Choose an hour and a minute.", AlarmList.Add([], "24:00").Error);
        Assert.AreEqual("Choose an hour and a minute.", AlarmList.Add([], "9:5").Error);
    }

    [TestMethod]
    public void AnAlarmIsRemoved()
    {
        CollectionAssert.AreEqual(new[] { "15:00" }, AlarmList.Remove(["10:30", "15:00"], "10:30").ToArray());
        CollectionAssert.AreEqual(new[] { "10:30" }, AlarmList.Remove(["10:30"], "11:00").ToArray());
    }
}

[TestClass]
public class AppSettingsTests
{
    [TestMethod]
    public void TheWindowsSettingsAreKeptInTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Theme = AppTheme.Light,
                DisplayId = "RTK2277",
                DiskNumber = 0,
                NetworkAdapterId = "x",
                Clock = new ClockSettings { AlarmWindow = false, AlarmTimes = ["07:00"], AlarmSound = "ping" },
            };

            var store = new SettingsStore(path);
            Assert.IsTrue(store.Save(settings));
            Assert.AreEqual(settings, store.Load());
            var text = File.ReadAllText(path);
            StringAssert.Contains(text, "\"theme\": \"Light\"");
            StringAssert.Contains(text, "\"alarmWindow\": false");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AFileThatCannotBeReadIsKeptBeforeTheDefaultsReplaceIt()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            // No file, or one that reads: nothing to keep.
            var store = new SettingsStore(path);
            Assert.AreEqual(new AppSettings(), store.Load());
            Assert.IsNull(store.UnreadableCopy);
            Assert.IsTrue(store.Save(new AppSettings { Theme = AppTheme.Dark }));
            store = new SettingsStore(path);
            Assert.AreEqual(AppTheme.Dark, store.Load().Theme);
            Assert.IsNull(store.UnreadableCopy);

            // A slip in an edit by hand: the defaults are used, and what the file held is kept beside it.
            const string Damaged = """{ "theme": "Light", "clock": { "alarmTimes": ["07:00" } }""";
            File.WriteAllText(path, Damaged);
            store = new SettingsStore(path);
            Assert.AreEqual(new AppSettings(), store.Load());
            Assert.AreEqual(path + ".unreadable", store.UnreadableCopy);
            Assert.IsTrue(store.Save(new AppSettings()));
            Assert.AreEqual(Damaged, File.ReadAllText(path + ".unreadable"), "the next save doesn't touch the copy");
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".unreadable");
        }
    }

    [TestMethod]
    public void AScheduleWrittenByHandWithoutItsDaysStillLoads()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{ "clock": { "schedule": { "start": "09:00", "end": "17:00" } } }""");
            var schedule = new SettingsStore(path).Load().Clock.Schedule;
            Assert.IsNotNull(schedule);
            Assert.IsNotNull(schedule.Days);
            Assert.IsEmpty(schedule.Days);
            Assert.AreEqual(string.Empty, schedule.BreakStart);
            Assert.AreEqual("Select at least one workday.", schedule.Error());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AnOlderFileLoadsWithTheDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{ "networkAdapterId": "x", "displayId": "  ", "theme": "sepia?" }""");
            Assert.AreEqual(new AppSettings(), new SettingsStore(path).Load(), "a file that can't be read is the defaults");

            // Reading the sensors that need an administrator is off until asked for, and is remembered.
            Assert.IsFalse(new AppSettings().AllTemperatureSensors);
            var store = new SettingsStore(path);
            Assert.IsTrue(store.Save(new AppSettings { AllTemperatureSensors = true }));
            Assert.IsTrue(store.Load().AllTemperatureSensors);
            StringAssert.Contains(File.ReadAllText(store.Path), "\"allTemperatureSensors\": true");

            // Full screen unless turned off; the window's place and the display's corner are remembered.
            Assert.IsTrue(new AppSettings().FullScreen);
            Assert.IsNull(new AppSettings().Window);
            var windowed = new AppSettings { FullScreen = false, Window = new(-1800, 100, 1200, 700), DisplayId = "RTK2277", DisplayAt = new(-709, 2520) };
            Assert.IsTrue(store.Save(windowed));
            Assert.AreEqual(windowed, store.Load());
            StringAssert.Contains(File.ReadAllText(store.Path), "\"fullScreen\": false");
            Assert.IsFalse(File.ReadAllText(store.Path).Contains("centre", StringComparison.OrdinalIgnoreCase), "only the window's corner and size are saved");
            Assert.IsFalse(File.ReadAllText(store.Path).Contains("isUsable", StringComparison.OrdinalIgnoreCase));

            // A window too small to be one is forgotten, and a file without the setting is full screen.
            File.WriteAllText(path, """{ "window": { "x": 0, "y": 0, "width": 10, "height": 10 } }""");
            Assert.IsNull(new SettingsStore(path).Load().Window);
            Assert.IsTrue(new SettingsStore(path).Load().FullScreen);

            File.WriteAllText(path, """{ "networkAdapterId": "x", "displayId": "  " }""");
            var loaded = new SettingsStore(path).Load();
            Assert.AreEqual(AppTheme.System, loaded.Theme);
            Assert.IsNull(loaded.DisplayId);
            Assert.IsNull(loaded.DiskNumber);
            Assert.IsTrue(loaded.Clock.AlarmWindow);
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".unreadable");
        }
    }

    [TestMethod]
    public void TheCommandLineWinsOverTheSettingsForOneRun()
    {
        var plain = KioskOptions.Parse([]);
        Assert.AreEqual(KioskOptions.DefaultDisplayId, plain.DisplayFor(null));
        Assert.AreEqual(KioskOptions.DefaultDisplayId, plain.DisplayFor("  "));
        Assert.AreEqual("RTK2277", plain.DisplayFor("RTK2277"));
        Assert.AreEqual(AppTheme.Dark, plain.ThemeFor(AppTheme.Dark));

        var given = KioskOptions.Parse(["--display", "primary", "--theme", "light"]);
        Assert.AreEqual("primary", given.DisplayFor("RTK2277"));
        Assert.AreEqual(AppTheme.Light, given.ThemeFor(AppTheme.Dark));

        // Naming the default display on the command line still counts as naming it.
        Assert.AreEqual(KioskOptions.DefaultDisplayId, KioskOptions.Parse(["--display", KioskOptions.DefaultDisplayId]).DisplayFor("RTK2277"));
    }
}

[TestClass]
public class DisplayChoicesTests
{
    private static readonly DisplayInfo Wide = new(1, "MTKFFFF", 1920, 0, 3440, 1440, false);
    private static readonly DisplayInfo Main = new(2, "RTK2277", 0, 0, 1920, 1080, true);
    private static readonly DisplayInfo Twin = new(3, "RTK2277", 0, -1080, 1920, 1080, false);
    private static readonly DisplayInfo Small = new(4, "HJP7000", -1920, 0, 1920, 1080, false);

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MTKFFFF"] = "SA34",
        ["RTK2277"] = "HDMI",
        ["HJP7000"] = "HJ070NA",
    };

    [TestMethod]
    public void EachDisplayIsListedWithItsNameAndSize()
    {
        var (choices, selected) = DisplayChoices.From([Wide, Twin, Main, Small], Names, "HJP7000");
        Assert.AreSame(Main, DisplayInfo.Find([Wide, Twin, Main, Small], "rtk2277"), "of twins, the main display");
        Assert.AreSame(Twin, DisplayInfo.Find([Twin, Main with { IsPrimary = false }], "RTK2277"), "or else the first");

        CollectionAssert.AreEqual(
            new[]
            {
                new SettingChoice("MTKFFFF", "SA34 (MTKFFFF) · 3440 × 1440"),
                new SettingChoice("RTK2277", "HDMI (RTK2277) · 1920 × 1080 · main display"),
                new SettingChoice("HJP7000", "HJ070NA (HJP7000) · 1920 × 1080"),
            },
            choices.ToArray(),
            "two monitors of one model are one choice");
        Assert.AreEqual(2, selected);
    }

    [TestMethod]
    public void WithoutANameTheHardwareIdStandsAlone()
    {
        var none = new Dictionary<string, string>();
        Assert.AreEqual("HJP7000 · 1920 × 1080", DisplayChoices.Label(Small, null));
        Assert.AreEqual("HJP7000 · 1920 × 1080", DisplayChoices.Label(Small, "hjp7000"));
        Assert.AreEqual("RTK2277 · 1920 × 1080 · main display", DisplayChoices.From([Main], none, "primary").Choices[0].Label);
    }

    [TestMethod]
    public void TheMainDisplayCanBeNamedAsSuch()
    {
        var (choices, selected) = DisplayChoices.From([Wide, Main, Small], Names, "primary");
        Assert.AreEqual("RTK2277", choices[selected].Value);
    }

    [TestMethod]
    public void ADisplayThatIsUnpluggedIsStillListed()
    {
        var (choices, selected) = DisplayChoices.From([Wide, Main], Names, "HJP7000");

        Assert.AreEqual(3, choices.Count);
        Assert.AreEqual(new SettingChoice("HJP7000", "HJP7000 · not connected"), choices[selected]);
    }

    [TestMethod]
    public void DisplaysWindowsCannotNameAreLeftOut()
    {
        var unknown = new DisplayInfo(9, string.Empty, 0, 0, 800, 600, false);
        var (choices, selected) = DisplayChoices.From([unknown, Small], Names, "hjp7000");

        Assert.AreEqual(1, choices.Count);
        Assert.AreEqual(0, selected);
    }

    [TestMethod]
    public void TheSettingsAtTheStartAreAskedForByName()
    {
        Assert.IsTrue(KioskOptions.Parse(["--open-settings"]).OpenSettings);
        Assert.IsFalse(KioskOptions.Parse(["--windowed"]).OpenSettings);
    }

    [TestMethod]
    public void TheSettingsOpenOnTheSectionAskedFor()
    {
        Assert.AreEqual(SettingsSection.Schedule, KioskOptions.Parse(["--open-settings"]).SettingsSection);
        Assert.AreEqual(SettingsSection.Alarms, KioskOptions.Parse(["--open-settings", "--settings-section", "alarms"]).SettingsSection);
        Assert.AreEqual(SettingsSection.Dashboard, KioskOptions.Parse(["--settings-section", "DASHBOARD", "--open-settings"]).SettingsSection);
    }

    [TestMethod]
    public void ASectionThatIsNotOneLeavesTheFirst()
    {
        Assert.AreEqual(SettingsSection.Schedule, KioskOptions.Parse(["--settings-section", "sounds"]).SettingsSection);
        Assert.AreEqual(SettingsSection.Schedule, KioskOptions.Parse(["--settings-section", "3"]).SettingsSection);
        Assert.AreEqual(SettingsSection.Schedule, KioskOptions.Parse(["--settings-section"]).SettingsSection);
    }

    [TestMethod]
    public void EverySectionIsReadFromItsName()
    {
        foreach (var section in Enum.GetValues<SettingsSection>())
        {
            Assert.AreEqual(section, SettingsSections.Parse(section.ToString().ToLowerInvariant()));
        }

        Assert.IsNull(SettingsSections.Parse("fans"));
        Assert.IsNull(SettingsSections.Parse("1"));
        Assert.IsNull(SettingsSections.Parse(""));
        Assert.IsNull(SettingsSections.Parse(null));
    }

    [TestMethod]
    public void TheStartupSwitchCanBeTriedOnAKeyOfItsOwn()
    {
        var root = $@"Software\PCPulse.Tests\{Guid.NewGuid():N}";
        try
        {
            var startup = StartupRegistration.FromArguments(["--windowed", "--startup-key", root]);
            Assert.IsFalse(startup.IsEnabled);
            Assert.IsTrue(startup.Set(true));
            using (var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(root + @"\Run"))
            {
                Assert.AreEqual(startup.Command, run!.GetValue("PCPulse"));
            }

            Assert.IsTrue(StartupRegistration.FromArguments(["--startup-key", root]).IsEnabled);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(root, throwOnMissingSubKey: false);
            using var parent = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\PCPulse.Tests");
            if (parent is { SubKeyCount: 0, ValueCount: 0 })
            {
                try
                {
                    Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(@"Software\PCPulse.Tests", throwOnMissingSubKey: false);
                }
                catch (InvalidOperationException)
                {
                    // Another test made its key in here in the meantime; that one tidies up.
                }
            }
        }
    }
}

[TestClass]
public class StartupRegistrationTests
{
    // A key of the test's own, never Windows' real Run key.
    private readonly string _root = $@"Software\PCPulse.Tests\{Guid.NewGuid():N}";

    private string RunPath => _root + @"\Run";

    private string ApprovedPath => _root + @"\StartupApproved";

    private StartupRegistration For(string exe) => new(RunPath, ApprovedPath, "PCPulse", exe);

    [TestCleanup]
    public void RemoveTheTestKey()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        using var parent = Registry.CurrentUser.OpenSubKey(@"Software\PCPulse.Tests");
        if (parent is { SubKeyCount: 0, ValueCount: 0 })
        {
            try
            {
                Registry.CurrentUser.DeleteSubKey(@"Software\PCPulse.Tests", throwOnMissingSubKey: false);
            }
            catch (Exception e) when (e is InvalidOperationException or UnauthorizedAccessException)
            {
                // Another test made its key in here in the meantime; that one tidies up. Windows
                // refuses the delete with "access denied" if the key came between the check and it.
            }
        }
    }

    [TestMethod]
    public void ItIsOffUntilTurnedOn()
    {
        var startup = For(@"C:\Program Files\PC Pulse\PCPulse.exe");
        Assert.IsFalse(startup.IsEnabled);

        Assert.IsTrue(startup.Set(true));
        Assert.IsTrue(startup.IsEnabled);
        using (var run = Registry.CurrentUser.OpenSubKey(RunPath))
        {
            Assert.AreEqual("\"C:\\Program Files\\PC Pulse\\PCPulse.exe\"", run!.GetValue("PCPulse"));
        }

        Assert.IsTrue(startup.Set(false));
        Assert.IsFalse(startup.IsEnabled);
        using (var run = Registry.CurrentUser.OpenSubKey(RunPath))
        {
            Assert.IsNull(run!.GetValue("PCPulse"));
        }
    }

    [TestMethod]
    public void TurningItOffWhenItIsOffIsFine()
    {
        Assert.IsTrue(For(@"C:\Apps\PCPulse.exe").Set(false));
        Assert.IsFalse(For(@"C:\Apps\PCPulse.exe").IsEnabled);
    }

    [TestMethod]
    public void ARegistrationOfAnotherCopyCountsAsOffAndIsRepaired()
    {
        Assert.IsTrue(For(@"C:\Old\PCPulse.exe").Set(true));

        var moved = For(@"C:\New\PCPulse.exe");
        Assert.IsFalse(moved.IsEnabled);
        Assert.IsTrue(moved.Set(true));
        Assert.IsTrue(moved.IsEnabled);
        Assert.IsFalse(For(@"C:\Old\PCPulse.exe").IsEnabled);
        Assert.IsTrue(For(@"c:\new\pcpulse.EXE").IsEnabled, "paths are compared as Windows compares them");
    }

    [TestMethod]
    public void AnEntryTurnedOffInTaskManagerCountsAsOffAndCanBeTurnedOnAgain()
    {
        var startup = For(@"C:\Apps\PCPulse.exe");
        startup.Set(true);
        using (var approved = Registry.CurrentUser.CreateSubKey(ApprovedPath))
        {
            // As Windows writes it for an entry the user disabled.
            approved.SetValue("PCPulse", new byte[] { 3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 }, RegistryValueKind.Binary);
        }

        Assert.IsFalse(startup.IsEnabled);

        Assert.IsTrue(startup.Set(true));
        Assert.IsTrue(startup.IsEnabled);
        using (var approved = Registry.CurrentUser.OpenSubKey(ApprovedPath))
        {
            Assert.IsNull(approved!.GetValue("PCPulse"));
        }

        using (var approved = Registry.CurrentUser.CreateSubKey(ApprovedPath))
        {
            approved.SetValue("PCPulse", new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
        }

        Assert.IsTrue(startup.IsEnabled, "an even first byte is Windows' mark for enabled");
    }

    [TestMethod]
    public void WithoutAProgramPathItCannotBeTurnedOn()
    {
        Assert.IsFalse(For(string.Empty).Set(true));
        Assert.IsFalse(For(string.Empty).IsEnabled);
    }

    [TestMethod]
    public void TheRealRegistrationUsesWindowsRunKey()
    {
        string run = StartupRegistration.RunKeyPath, approved = StartupRegistration.ApprovedKeyPath;
        StringAssert.EndsWith(run, @"\Windows\CurrentVersion\Run");
        StringAssert.EndsWith(approved, @"\Explorer\StartupApproved\Run");
        StringAssert.StartsWith(StartupRegistration.ForThisApp().Command, "\"");
    }
}
