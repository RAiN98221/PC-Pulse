using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Pages;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class TemperatureRangesTests
{
    private static readonly TemperatureLimits Cpu = TemperatureLimits.Processor(100);
    private static readonly TemperatureLimits HardDisk = TemperatureLimits.HardDisk;

    [TestMethod]
    public void NothingSetIsTheDevicesOwnLevelsFromTwenty()
    {
        // Also levels that aren't whole, as a disk can report them: nothing is rounded or moved.
        var own = new TemperatureLimits(50, 81.5f, 84.5f);

        var scale = TemperatureRanges.Resolve(own, new(), TemperatureDevice.Ssd);

        Assert.AreEqual(new TemperatureScale(20, 81.5f, 84.5f, false, false, false), scale);
        Assert.IsFalse(scale.IsCustom);
    }

    [TestMethod]
    public void WhatIsSetIsUsedAndMarkedAsSetByHand()
    {
        var scale = TemperatureRanges.Resolve(Cpu, new() { Start = 40, Warning = 80 }, TemperatureDevice.Cpu);

        Assert.AreEqual(new TemperatureScale(40, 80, 100, OwnStart: true, OwnWarning: true, OwnCritical: false), scale);
        Assert.IsTrue(scale.IsCustom);
    }

    [TestMethod]
    public void ACriticalLevelCanBeLoweredButNotRaisedPastTheDevicesOwn()
    {
        var lowered = TemperatureRanges.Resolve(Cpu, new() { Critical = 90 }, TemperatureDevice.Cpu);
        Assert.AreEqual(90, lowered.Critical);
        Assert.IsTrue(lowered.OwnCritical);

        // From a file edited by hand: the processor throttles at 100 °C whatever the file says.
        var raised = TemperatureRanges.Resolve(Cpu, new() { Critical = 120 }, TemperatureDevice.Cpu);
        Assert.AreEqual(new TemperatureScale(20, 85, 100, false, false, false), raised);
        Assert.IsFalse(raised.IsCustom, "a level that changes nothing isn't shown as set by hand");
    }

    [TestMethod]
    public void AHardDrivesCriticalLevelCanBeRaisedToSeventy()
    {
        Assert.AreEqual(70, TemperatureRanges.Ceiling(HardDisk, TemperatureDevice.HardDrive));
        Assert.AreEqual(85, TemperatureRanges.Ceiling(TemperatureLimits.SolidStateDisk, TemperatureDevice.Ssd));
        Assert.AreEqual(100, TemperatureRanges.Ceiling(Cpu, TemperatureDevice.Cpu));

        Assert.AreEqual(70, TemperatureRanges.Resolve(HardDisk, new() { Critical = 70 }, TemperatureDevice.HardDrive).Critical);
        Assert.AreEqual(70, TemperatureRanges.Resolve(HardDisk, new() { Critical = 90 }, TemperatureDevice.HardDrive).Critical);
    }

    [TestMethod]
    public void AWarningLevelThatIsNotSetFollowsTheCriticalLevel()
    {
        // A processor warns 15 °C below its limit, a hard drive 10 °C.
        Assert.AreEqual(75, TemperatureRanges.Resolve(Cpu, new() { Critical = 90 }, TemperatureDevice.Cpu).Warning);
        Assert.AreEqual(60, TemperatureRanges.Resolve(HardDisk, new() { Critical = 70 }, TemperatureDevice.HardDrive).Warning);
        Assert.AreEqual(75, TemperatureRanges.AutomaticWarning(Cpu, new() { Critical = 90, Warning = 60 }, TemperatureDevice.Cpu));

        // One that is set stays where it is.
        var set = TemperatureRanges.Resolve(Cpu, new() { Critical = 90, Warning = 60 }, TemperatureDevice.Cpu);
        Assert.AreEqual(60, set.Warning);
        Assert.IsTrue(set.OwnWarning);
    }

    [TestMethod]
    public void AWarningLevelKeepsRoomAboveTheStartAndStaysBelowCritical()
    {
        Assert.AreEqual(45, TemperatureRanges.Resolve(Cpu, new() { Start = 40, Warning = 30 }, TemperatureDevice.Cpu).Warning);
        Assert.AreEqual(99, TemperatureRanges.Resolve(Cpu, new() { Warning = 140 }, TemperatureDevice.Cpu).Warning);
    }

    [TestMethod]
    public void AStartTooNearTheLevelsGivesWay()
    {
        var scale = TemperatureRanges.Resolve(HardDisk, new() { Start = 40, Critical = 40 }, TemperatureDevice.HardDrive);

        Assert.AreEqual(new TemperatureScale(34, 39, 40, true, false, true), scale);
    }

    [TestMethod]
    public void StartsAreStepsOfFiveThatLeaveTheWarningLevelItsRoom()
    {
        CollectionAssert.AreEqual(
            new[] { 0, 5, 10, 15, 20, 25, 30, 35, 40 },
            TemperatureRanges.StartChoices(Cpu, new(), TemperatureDevice.Cpu).ToArray());
        CollectionAssert.AreEqual(
            new[] { 0, 5, 10, 15, 20, 25 },
            TemperatureRanges.StartChoices(HardDisk, new() { Warning = 30 }, TemperatureDevice.HardDrive).ToArray());

        // The start in use is always in its list, also one a file gave that isn't a step.
        CollectionAssert.Contains(
            TemperatureRanges.StartChoices(HardDisk, new() { Start = 40, Critical = 40 }, TemperatureDevice.HardDrive).ToArray(),
            34);
    }

    [TestMethod]
    public void WarningLevelsRunFromBelowCriticalDownToTheStartsRoom()
    {
        var all = TemperatureRanges.WarningChoices(Cpu, new(), TemperatureDevice.Cpu);
        Assert.AreEqual(99, all[0]);
        Assert.AreEqual(25, all[^1]);
        Assert.HasCount(75, all);

        var narrowed = TemperatureRanges.WarningChoices(Cpu, new() { Start = 40, Critical = 90 }, TemperatureDevice.Cpu);
        Assert.AreEqual(89, narrowed[0]);
        Assert.AreEqual(45, narrowed[^1]);
    }

    [TestMethod]
    public void CriticalLevelsRunFromTheDevicesOwnDownToAboveTheWarningLevel()
    {
        var cpu = TemperatureRanges.CriticalChoices(Cpu, new() { Warning = 80 }, TemperatureDevice.Cpu);
        Assert.AreEqual(99, cpu[0], "the device's own 100 is what Auto gives, so it isn't listed again");
        Assert.AreEqual(81, cpu[^1]);

        var hardDrive = TemperatureRanges.CriticalChoices(HardDisk, new(), TemperatureDevice.HardDrive);
        Assert.AreEqual(70, hardDrive[0]);
        Assert.AreEqual(26, hardDrive[^1]);
        CollectionAssert.DoesNotContain(hardDrive.ToArray(), 60);
    }

    [TestMethod]
    public void EveryChoiceAListOffersIsOneTheRangeThenUses()
    {
        // Whatever is picked from a list is what the device is then shown on: no list offers a
        // value that the levels' rules would move.
        var set = new TemperatureRange { Start = 30, Warning = 45, Critical = 55 };
        foreach (var start in TemperatureRanges.StartChoices(HardDisk, set, TemperatureDevice.HardDrive))
        {
            Assert.AreEqual(start, TemperatureRanges.Resolve(HardDisk, set with { Start = start }, TemperatureDevice.HardDrive).Start);
        }

        foreach (var warning in TemperatureRanges.WarningChoices(HardDisk, set, TemperatureDevice.HardDrive))
        {
            Assert.AreEqual(warning, TemperatureRanges.Resolve(HardDisk, set with { Warning = warning }, TemperatureDevice.HardDrive).Warning);
        }

        foreach (var critical in TemperatureRanges.CriticalChoices(HardDisk, set, TemperatureDevice.HardDrive))
        {
            var scale = TemperatureRanges.Resolve(HardDisk, set with { Critical = critical }, TemperatureDevice.HardDrive);
            Assert.AreEqual(critical, scale.Critical);
            Assert.AreEqual(45, scale.Warning, "and the warning level that was set stays");
        }
    }

    [TestMethod]
    public void ASensorsKindDecidesWhichRangeItGets()
    {
        var hardDrive = new TemperatureSensor(TemperatureSensorKind.Disk, 0, "Disk 0", HardDisk, TemperatureAvailability.Available, 35) { IsHardDisk = true };
        var ssd = new TemperatureSensor(TemperatureSensorKind.Disk, 1, "Disk 1", TemperatureLimits.SolidStateDisk, TemperatureAvailability.Available, 40);
        var memory = new TemperatureSensor(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.Available, 40);
        var settings = new TemperatureSettings { HardDrive = new() { Start = 30 }, Ssd = new() { Start = 10 }, Cpu = new() { Start = 40 } };

        Assert.AreEqual(TemperatureDevice.HardDrive, TemperatureRanges.DeviceOf(hardDrive));
        Assert.AreEqual(TemperatureDevice.Ssd, TemperatureRanges.DeviceOf(ssd));
        Assert.IsNull(TemperatureRanges.DeviceOf(memory));

        Assert.AreEqual(30, TemperatureRanges.For(hardDrive, settings).Start);
        Assert.AreEqual(10, TemperatureRanges.For(ssd, settings).Start);
        Assert.AreEqual(20, TemperatureRanges.For(memory, settings).Start);
        Assert.AreEqual(20, TemperatureRanges.For(hardDrive, null).Start);
    }

    [TestMethod]
    public void AFileEditedByHandIsBroughtBackToWhatCanBeMeant()
    {
        Assert.AreEqual(new TemperatureRange(), new TemperatureRange { Start = 20 }.Normalized(), "20 is the start that isn't set");
        Assert.AreEqual(40, new TemperatureRange { Start = 55 }.Normalized().Start);
        Assert.AreEqual(0, new TemperatureRange { Start = -5 }.Normalized().Start);
        Assert.AreEqual(new TemperatureRange(), new TemperatureRange { Warning = 0, Critical = 200 }.Normalized());
        Assert.AreEqual(new TemperatureRange { Warning = 1, Critical = 150 }, new TemperatureRange { Warning = 1, Critical = 150 }.Normalized());

        var settings = new TemperatureSettings { Cpu = null!, Gpu = new() { Start = 20, Warning = 70 } }.Normalized();
        Assert.AreEqual(new TemperatureSettings { Gpu = new() { Warning = 70 } }, settings);
        Assert.AreEqual(1, settings.Count);
    }

    [TestMethod]
    public void TheRangesAreKeptInTheSettingsFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Temperatures = new()
                {
                    Cpu = new() { Start = 40, Warning = 80 },
                    HardDrive = new() { Start = 30, Warning = 45, Critical = 55 },
                },
            };

            var store = new SettingsStore(path);
            Assert.IsTrue(store.Save(settings));
            Assert.AreEqual(settings, store.Load());
            Assert.AreEqual(5, store.Load().Temperatures.Count);

            // Only what was set is written: no counts, and nothing for what is left to the device.
            var text = File.ReadAllText(path);
            StringAssert.Contains(text, "\"start\": 40");
            StringAssert.Contains(text, "\"hardDrive\"");
            Assert.IsFalse(text.Contains("count", StringComparison.OrdinalIgnoreCase), text);
            Assert.IsFalse(text.Contains("null", StringComparison.Ordinal), text);

            // A file from before the ranges, or with a part of them missing, is the defaults.
            File.WriteAllText(path, """{ "theme": "Dark" }""");
            Assert.AreEqual(new TemperatureSettings(), new SettingsStore(path).Load().Temperatures);
            File.WriteAllText(path, """{ "temperatures": { "gpu": { "start": 35 }, "ssd": null } }""");
            Assert.AreEqual(new TemperatureSettings { Gpu = new() { Start = 35 } }, new SettingsStore(path).Load().Temperatures);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

[TestClass]
public class TemperatureRangeViewTests
{
    [TestMethod]
    public void OnlyTheKindsThisPcHasGetARow()
    {
        var all = TemperatureRangeView.All(ThisPc(), new(), lightTheme: false);
        CollectionAssert.AreEqual(new[] { "CPU", "GPU", "SSDs", "Hard drives" }, all.Select(static view => view.Name).ToArray());

        var one = TemperatureRangeView.All([Gpu(45)], new(), lightTheme: false);
        CollectionAssert.AreEqual(new[] { TemperatureDevice.Gpu }, one.Select(static view => view.Device).ToArray());
    }

    [TestMethod]
    public void TheHintSaysWhereADevicesOwnLevelsComeFrom()
    {
        var all = TemperatureRangeView.All(ThisPc(), new(), lightTheme: false);

        Assert.AreEqual("Reports no limit here. Auto uses 100 °C and warns 15 °C below critical.", all[0].Hint);
        Assert.AreEqual("Reports its limit: 93 °C. Auto warns 10 °C below critical.", all[1].Hint);
        Assert.AreEqual("Disk 1 (C:) reports its levels: 83 and 85 °C.", all[2].Hint);
        Assert.AreEqual("Disk 0 (D: E: F:) reports none. Auto uses the usual levels.", all[3].Hint);
    }

    [TestMethod]
    public void OfSeveralDrivesTheHottestReadableOneStandsForTheKind()
    {
        var cool = Ssd(1, "Disk 1 (C:)", 37);
        var hot = Ssd(2, "Disk 2 (G:)", 51);
        var unread = new TemperatureSensor(TemperatureSensorKind.Disk, 3, "Disk 3 (H:)", TemperatureLimits.SolidStateDisk, TemperatureAvailability.NeedsAdministrator, 90);

        var view = TemperatureRangeView.From(TemperatureDevice.Ssd, [cool, unread, hot], new(), lightTheme: false)!;

        Assert.AreEqual("Disk 2 (G:)", view.Reading.Name);
        Assert.AreEqual("51 °C", view.Reading.Text);
        StringAssert.EndsWith(view.Hint, " The hottest of 3 is shown.");
    }

    [TestMethod]
    public void WithNothingSetTheListsShowTwentyAndAuto()
    {
        var view = TemperatureRangeView.From(TemperatureDevice.Gpu, ThisPc(), new(), lightTheme: false)!;

        CollectionAssert.AreEqual(
            new[] { "0 °C", "5 °C", "10 °C", "15 °C", "20 °C", "25 °C", "30 °C", "35 °C", "40 °C" },
            view.Start.Labels.ToArray());
        Assert.AreEqual("20 °C", view.Start.Labels[view.Start.Selected]);
        Assert.IsFalse(view.Start.IsOwn);

        Assert.AreEqual("Auto 83 °C", view.Warning.Labels[0]);
        Assert.AreEqual("92 °C", view.Warning.Labels[1]);
        Assert.AreEqual(0, view.Warning.Selected);
        Assert.IsFalse(view.Warning.IsOwn);

        Assert.AreEqual("Auto 93 °C", view.Critical.Labels[0]);
        Assert.AreEqual("92 °C", view.Critical.Labels[1]);
        Assert.AreEqual(0, view.Critical.Selected);
        Assert.IsFalse(view.Critical.IsOwn);
        Assert.IsFalse(view.Reading.IsCustom);
    }

    [TestMethod]
    public void WhatIsSetIsWhatTheListsShowAsChosen()
    {
        var settings = new TemperatureSettings { Gpu = new() { Start = 30, Warning = 70, Critical = 85 } };

        var view = TemperatureRangeView.From(TemperatureDevice.Gpu, ThisPc(), settings, lightTheme: false)!;

        Assert.AreEqual("30 °C", view.Start.Labels[view.Start.Selected]);
        Assert.AreEqual("70 °C", view.Warning.Labels[view.Warning.Selected]);
        Assert.AreEqual("85 °C", view.Critical.Labels[view.Critical.Selected]);
        Assert.IsTrue(view.Start.IsOwn && view.Warning.IsOwn && view.Critical.IsOwn);

        Assert.AreEqual("Auto 75 °C", view.Warning.Labels[0], "the warning level Auto would give follows the critical level that was set");
        Assert.AreEqual("Auto 93 °C", view.Critical.Labels[0]);
        Assert.AreEqual("71 °C", view.Critical.Labels[^1], "a critical level stays above the warning level");
        Assert.AreEqual(30, view.Reading.BarStart);
        Assert.AreEqual(85, view.Reading.BarLimit);
    }

    [TestMethod]
    public void AChoiceChangesOneValueOfTheRange()
    {
        var set = new TemperatureRange { Start = 30, Warning = 70 };
        var view = TemperatureRangeView.From(TemperatureDevice.Gpu, ThisPc(), new() { Gpu = set }, lightTheme: false)!;

        Assert.AreEqual(set with { Start = 35 }, view.Choose(set, 0, view.Start.Labels.ToList().IndexOf("35 °C")));
        Assert.AreEqual(set with { Start = null }, view.Choose(set, 0, view.Start.Labels.ToList().IndexOf("20 °C")), "20 °C is the start that isn't set");
        Assert.AreEqual(set with { Warning = 60 }, view.Choose(set, 1, view.Warning.Labels.ToList().IndexOf("60 °C")));
        Assert.AreEqual(set with { Warning = null }, view.Choose(set, 1, 0), "the first of a level's list is Auto");
        Assert.AreEqual(set with { Critical = 90 }, view.Choose(set, 2, view.Critical.Labels.ToList().IndexOf("90 °C")));

        // Nothing chosen, as while a list is filled.
        Assert.AreEqual(set, view.Choose(set, 0, -1));
        Assert.AreEqual(set, view.Choose(set, 2, 999));
        Assert.AreEqual(set, view.Choose(set, 3, 0));
    }

    [TestMethod]
    public void AKindThatCannotBeReadStillHasItsLists()
    {
        var view = TemperatureRangeView.From(TemperatureDevice.Cpu, ThisPc(), new() { Cpu = new() { Start = 40, Warning = 80 } }, lightTheme: false)!;

        Assert.IsFalse(view.Reading.IsAvailable);
        Assert.AreEqual("40 °C", view.Start.Labels[view.Start.Selected]);
        Assert.AreEqual("80 °C", view.Warning.Labels[view.Warning.Selected]);
        Assert.AreEqual("Auto 100 °C", view.Critical.Labels[view.Critical.Selected]);
    }

    [TestMethod]
    public void AReadingIsShownOnTheRangeSetForItsKind()
    {
        var settings = new TemperatureSettings { Gpu = new() { Start = 40, Warning = 45 } };

        var own = TemperatureReading.From(Gpu(50), lightTheme: false);
        var set = TemperatureReading.From(Gpu(50), lightTheme: false, settings);

        Assert.AreEqual(20, own.BarStart);
        Assert.AreEqual(UsageLevel.Normal, own.Level);
        Assert.IsFalse(own.IsCustom);

        Assert.AreEqual(40, set.BarStart);
        Assert.AreEqual(93, set.BarLimit);
        Assert.AreEqual(10 / 53.0, set.Bar, 1e-6, "50 °C on a bar from 40 to 93");
        Assert.AreEqual(5 / 53.0, set.WarningMark, 1e-6);
        Assert.AreEqual(UsageLevel.Warning, set.Level, "the warning level set by hand is the one that counts");
        Assert.IsTrue(set.IsCustom);
        Assert.IsTrue(set.IsHot);
    }

    [TestMethod]
    public void TheCardIsHotOnTheRangesSetByHand()
    {
        var sensors = new[] { Gpu(50), Ssd(1, "Disk 1 (C:)", 37) };

        var own = TemperatureList.From(sensors, 1, lightTheme: false);
        var set = TemperatureList.From(sensors, 1, lightTheme: false, new() { Gpu = new() { Critical = 50 } });

        Assert.AreEqual(UsageLevel.Normal, own.Level);
        Assert.AreEqual(UsageLevel.Attention, set.Level, "the card blinks for a level set by hand as for a device's own");
        StringAssert.Contains(set.Description, "GPU 50 degrees, hot");
    }

    [TestMethod]
    public void TheTemperaturesPageSaysTheLevelsInUseAndMarksThemAsSetByHand()
    {
        var settings = new TemperatureSettings { Gpu = new() { Critical = 80 }, Cpu = new() { Start = 40 } };

        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false, settings);

        var gpu = page.Sensors.Single(static row => row.Reading.Name == "GPU");
        Assert.AreEqual("· warning 70 · critical 80 °C", gpu.Limits);
        Assert.AreEqual("Warning 70 °C", gpu.GraphNote);
        Assert.IsTrue(gpu.IsCustom);
        Assert.AreEqual((45 - 20) / 60f * 100, gpu.Levels[^1], 1e-3f, "the graph runs from the start to the critical level in use");

        var ssd = page.Sensors.Single(static row => row.Reading.Name == "Disk 1 (C:)");
        Assert.AreEqual("· warning 83 · critical 85 °C", ssd.Limits);
        Assert.IsFalse(ssd.IsCustom);

        var cpu = page.Sensors.Single(static row => row.Reading.Name == "CPU");
        Assert.IsFalse(cpu.IsCustom, "a sensor that can't be read has no range to mark");
    }

    private static TemperatureSensor[] ThisPc() =>
    [
        new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
        Gpu(45),
        new(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.NeedsAdministrator),
        new(TemperatureSensorKind.Disk, 0, "Disk 0 (D: E: F:)", TemperatureLimits.HardDisk, TemperatureAvailability.NeedsAdministrator) { IsHardDisk = true },
        Ssd(1, "Disk 1 (C:)", 37),
    ];

    private static TemperatureSensor Gpu(float celsius)
    {
        var gpu = new TemperatureSensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), TemperatureAvailability.Available, celsius) { ReportsLimits = true };
        gpu.History.Add(celsius);
        return gpu;
    }

    private static TemperatureSensor Ssd(int index, string name, float celsius) =>
        new(TemperatureSensorKind.Disk, index, name, new TemperatureLimits(50, 83, 85), TemperatureAvailability.Available, celsius) { ReportsLimits = true };
}
