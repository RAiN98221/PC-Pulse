using PCPulse.Clock;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class TemperatureColorTests
{
    [TestMethod]
    public void EachStatusHasOneColour()
    {
        // Blue and red are the start and the end of the timeline's palette; the warning is yellow.
        Assert.AreEqual(new Rgb(66, 133, 255), TemperatureColor.For(UsageLevel.Normal, lightTheme: false));
        Assert.AreEqual(new Rgb(252, 225, 0), TemperatureColor.For(UsageLevel.Warning, lightTheme: false));
        Assert.AreEqual(new Rgb(255, 69, 79), TemperatureColor.For(UsageLevel.Attention, lightTheme: false));
    }

    [TestMethod]
    public void TheLightThemeHasItsOwnColours()
    {
        Assert.AreEqual(new Rgb(29, 93, 191), TemperatureColor.For(UsageLevel.Normal, lightTheme: true));
        Assert.AreEqual(new Rgb(191, 135, 0), TemperatureColor.For(UsageLevel.Warning, lightTheme: true), "a darker amber: yellow does not show on white");
        Assert.AreEqual(new Rgb(197, 32, 52), TemperatureColor.For(UsageLevel.Attention, lightTheme: true));
    }

    [TestMethod]
    public void TheColoursAreTheOnesTheTimelineUses()
    {
        foreach (var dark in new[] { true, false })
        {
            var start = ProgressClock.ProgressColor(0, dark);
            var end = ProgressClock.ProgressColor(1, dark);

            Assert.AreEqual(new Rgb(start.R, start.G, start.B), TemperatureColor.For(UsageLevel.Normal, lightTheme: !dark));
            Assert.AreEqual(new Rgb(end.R, end.G, end.B), TemperatureColor.For(UsageLevel.Attention, lightTheme: !dark));
        }
    }

    [TestMethod]
    public void AReadingChangesColourAtItsDevicesLevelsAndNowhereElse()
    {
        // The GPU warns at 83 and is at its limit at 93.
        static string At(float celsius) =>
            TemperatureReading.From(new TemperatureSensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), TemperatureAvailability.Available, celsius), lightTheme: false).Color.ToString()!;

        Assert.AreEqual("#4285FF", At(25));
        Assert.AreEqual("#4285FF", At(60));
        Assert.AreEqual("#4285FF", At(82));
        Assert.AreEqual("#FCE100", At(83));
        Assert.AreEqual("#FCE100", At(92));
        Assert.AreEqual("#FF454F", At(93));
        Assert.AreEqual("#FF454F", At(120));
    }

    [TestMethod]
    public void TheSameTemperatureIsAnotherStatusOnADeviceWithLowerLimits()
    {
        // A hard disk warns at 50 °C, where a GPU is still normal.
        var disk = TemperatureReading.From(new TemperatureSensor(TemperatureSensorKind.Disk, 0, "Disk 0", TemperatureLimits.HardDisk, TemperatureAvailability.Available, 50), lightTheme: false);
        var gpu = TemperatureReading.From(new TemperatureSensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), TemperatureAvailability.Available, 50), lightTheme: false);

        Assert.AreEqual(TemperatureColor.For(UsageLevel.Warning, lightTheme: false), disk.Color);
        Assert.AreEqual(TemperatureColor.For(UsageLevel.Normal, lightTheme: false), gpu.Color);
    }
}

[TestClass]
public class TemperatureReadingTests
{
    [TestMethod]
    public void AReadableSensorShowsItsTemperature()
    {
        var reading = TemperatureReading.From(Sensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), 41.6f), lightTheme: false);

        Assert.AreEqual("GPU", reading.Name);
        Assert.AreEqual("42 °C", reading.Text);
        Assert.AreEqual("#4285FF", reading.Color.ToString());
        Assert.AreEqual(UsageLevel.Normal, reading.Level);
        // The bar runs from 20 °C to the GPU's limit of 93.
        Assert.AreEqual(22 / 73d, reading.Bar, 1e-6);
        Assert.AreEqual(63 / 73d, reading.WarningMark, 1e-6);
        Assert.AreEqual(93, reading.BarLimit);
        Assert.IsFalse(reading.IsHot);
        Assert.AreEqual("GPU 42 degrees", reading.Description);
        Assert.IsTrue(reading.IsAvailable);
        Assert.AreEqual(string.Empty, reading.Note);
    }

    [TestMethod]
    public void ASensorPastItsWarningLevelIsHot()
    {
        var limits = new TemperatureLimits(50, 83, 85);

        Assert.AreEqual(UsageLevel.Normal, From(82, limits).Level);
        Assert.AreEqual(UsageLevel.Warning, From(83, limits).Level);
        Assert.AreEqual(UsageLevel.Warning, From(84.4f, limits).Level);
        Assert.AreEqual(UsageLevel.Attention, From(84.5f, limits).Level);
        Assert.AreEqual(UsageLevel.Attention, From(101, limits).Level);
        Assert.AreEqual(1, From(101, limits).Bar);
        Assert.AreEqual(0, From(12, limits).Bar, "Colder than the bar's start.");
        Assert.IsFalse(From(82, limits).IsHot);
        Assert.IsTrue(From(83, limits).IsHot);
        Assert.IsTrue(From(101, limits).IsHot);
        Assert.AreEqual("Disk 91 degrees, hot", From(91, limits).Description);

        static TemperatureReading From(float celsius, TemperatureLimits limits) =>
            TemperatureReading.From(Sensor(TemperatureSensorKind.Disk, 1, "Disk", limits, celsius), lightTheme: false);
    }

    [TestMethod]
    public void ASensorThatCannotBeReadShowsADash()
    {
        var cpu = TemperatureReading.From(new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator), lightTheme: false);
        var gpu = TemperatureReading.From(new TemperatureSensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported, 99), lightTheme: false);

        Assert.AreEqual("—", cpu.Text);
        Assert.IsNull(cpu.Color);
        Assert.IsFalse(cpu.IsAvailable);
        Assert.AreEqual(0, cpu.Bar);
        Assert.AreEqual(65 / 80d, cpu.WarningMark, 1e-6);
        Assert.AreEqual(100, cpu.BarLimit);
        Assert.IsFalse(cpu.IsHot);
        Assert.AreEqual("CPU temperature needs administrator", cpu.Description);
        Assert.AreEqual("Needs administrator", cpu.Note);
        Assert.AreEqual("No sensor", gpu.Note);

        Assert.AreEqual("GPU temperature not available", gpu.Description);
        Assert.AreEqual(UsageLevel.Normal, gpu.Level);
    }

    [TestMethod]
    public void TheWindowsDiskIsListedBeforeTheOtherDisks()
    {
        var list = TemperatureList.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        CollectionAssert.AreEqual(
            new[] { "CPU", "GPU", "Memory", "Disk 1 (C:)", "Disk 0 (D: E: F:)" },
            list.Rows.Select(static row => row.Name).ToArray());
        Assert.AreEqual("2 of 5 sensors", list.Summary);
        Assert.AreEqual(0, list.More);
        Assert.AreEqual(UsageLevel.Normal, list.Level);
        Assert.AreEqual("Temperatures: GPU 42 degrees, Disk 1 (C:) 37 degrees, 3 not available", list.Description);
    }

    [TestMethod]
    public void WithoutAKnownWindowsDiskTheDisksStayInOrder()
    {
        var list = TemperatureList.From(ThisPc(), windowsDisk: -1, lightTheme: false);

        Assert.AreEqual("Disk 0 (D: E: F:)", list.Rows[3].Name);
        Assert.AreEqual("Disk 1 (C:)", list.Rows[4].Name);
    }

    [TestMethod]
    public void TheSummaryCountsTheSensors()
    {
        var gpu = Sensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), 40);
        var cpu = Sensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, 50);

        Assert.AreEqual("2 sensors", TemperatureList.From([cpu, gpu], -1, lightTheme: false).Summary);
        Assert.AreEqual("1 sensor", TemperatureList.From([gpu], -1, lightTheme: false).Summary);
        Assert.AreEqual("No sensors", TemperatureList.From([], -1, lightTheme: false).Summary);

        var none = TemperatureList.From([new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator)], -1, lightTheme: false);
        Assert.AreEqual("0 of 1 sensor", none.Summary);
        Assert.AreEqual("Temperatures, no sensor can be read", none.Description);
    }

    [TestMethod]
    public void TheListHasTheLevelOfItsHottestSensor()
    {
        var cool = Sensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, 50);
        var warm = Sensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), 85);
        var atLimit = Sensor(TemperatureSensorKind.Disk, 0, "Disk 0", TemperatureLimits.HardDisk, 61);

        Assert.AreEqual(UsageLevel.Normal, TemperatureList.From([cool], -1, lightTheme: false).Level);
        Assert.AreEqual(UsageLevel.Warning, TemperatureList.From([cool, warm], -1, lightTheme: false).Level);
        Assert.AreEqual(UsageLevel.Attention, TemperatureList.From([cool, warm, atLimit], -1, lightTheme: false).Level);
    }

    [TestMethod]
    public void MoreSensorsThanFitAreCounted()
    {
        var sensors = Enumerable.Range(0, 11)
            .Select(static i => Sensor(TemperatureSensorKind.Disk, i, $"Disk {i}", TemperatureLimits.SolidStateDisk, 40))
            .ToArray();

        var list = TemperatureList.From(sensors, windowsDisk: 9, lightTheme: false);

        Assert.HasCount(TemperatureList.MaxRows, list.Rows);
        Assert.AreEqual(3, list.More);
        Assert.AreEqual("11 sensors", list.Summary);
        Assert.AreEqual("Disk 9", list.Rows[0].Name);
        Assert.AreEqual("Disk 0", list.Rows[1].Name);
    }

    [TestMethod]
    public void ALimitThatMakesNoBarLeavesItEmpty()
    {
        // A limit at or under the bar's start: nothing to draw a share of.
        var reading = TemperatureReading.From(Sensor(TemperatureSensorKind.Disk, 0, "Disk", new TemperatureLimits(10, 15, 20), 18), lightTheme: false);

        Assert.AreEqual(0, reading.Bar);
        Assert.AreEqual(1, reading.WarningMark);
        Assert.AreEqual(20, reading.BarLimit);
    }

    private static TemperatureSensor[] ThisPc() =>
    [
        new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
        Sensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), 42),
        new(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.NeedsAdministrator),
        new(TemperatureSensorKind.Disk, 0, "Disk 0 (D: E: F:)", TemperatureLimits.HardDisk, TemperatureAvailability.NeedsAdministrator),
        Sensor(TemperatureSensorKind.Disk, 1, "Disk 1 (C:)", new TemperatureLimits(50, 83, 85), 37),
    ];

    private static TemperatureSensor Sensor(TemperatureSensorKind kind, int index, string name, TemperatureLimits limits, float celsius) =>
        new(kind, index, name, limits, TemperatureAvailability.Available, celsius);
}
