using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class TemperatureColorTests
{
    private static readonly TemperatureLimits Gpu = new(60, 83, 93);

    [TestMethod]
    public void TheColourIsExactAtEachStop()
    {
        Assert.AreEqual("#3DD6C6", TemperatureColor.For(30, Gpu, lightTheme: false).ToString());
        Assert.AreEqual("#6CCB5F", TemperatureColor.For(60, Gpu, lightTheme: false).ToString());
        Assert.AreEqual("#FCE100", TemperatureColor.For(83, Gpu, lightTheme: false).ToString());
        Assert.AreEqual("#FF99A4", TemperatureColor.For(93, Gpu, lightTheme: false).ToString());
    }

    [TestMethod]
    public void TheLightThemeHasItsOwnColours()
    {
        Assert.AreEqual("#038387", TemperatureColor.For(30, Gpu, lightTheme: true).ToString());
        Assert.AreEqual("#0F7B0F", TemperatureColor.For(60, Gpu, lightTheme: true).ToString());
        Assert.AreEqual("#9D5D00", TemperatureColor.For(83, Gpu, lightTheme: true).ToString());
        Assert.AreEqual("#C42B1C", TemperatureColor.For(93, Gpu, lightTheme: true).ToString());
    }

    [TestMethod]
    public void BelowRoomTemperatureIsColdAndPastTheLimitIsAttention()
    {
        Assert.AreEqual("#3DD6C6", TemperatureColor.For(12, Gpu, lightTheme: false).ToString());
        Assert.AreEqual("#3DD6C6", TemperatureColor.For(float.NaN, Gpu, lightTheme: false).ToString());
        Assert.AreEqual("#FF99A4", TemperatureColor.For(120, Gpu, lightTheme: false).ToString());
    }

    [TestMethod]
    public void BetweenStopsTheColoursAreMixed()
    {
        // Halfway from cold (30) to good (60).
        Assert.AreEqual(Rgb.FromHex(0x3DD6C6).Mix(Rgb.FromHex(0x6CCB5F), 0.5), TemperatureColor.For(45, Gpu, lightTheme: false));
        Assert.AreEqual("#55D193", TemperatureColor.For(45, Gpu, lightTheme: false).ToString());

        // The mockup's GPU at 42 °C: 40% of the way.
        Assert.AreEqual("#50D29D", TemperatureColor.For(42, Gpu, lightTheme: false).ToString());
    }

    [TestMethod]
    public void TheSameTemperatureIsWarmerOnADeviceWithLowerLimits()
    {
        var hardDisk = TemperatureLimits.HardDisk;

        Assert.AreEqual("#FCE100", TemperatureColor.For(50, hardDisk, lightTheme: false).ToString());
        Assert.AreNotEqual(TemperatureColor.For(50, Gpu, lightTheme: false), TemperatureColor.For(50, hardDisk, lightTheme: false));
    }

    [TestMethod]
    public void LimitsThatCoincideDoNotDivideByZero()
    {
        var odd = new TemperatureLimits(30, 30, 30);

        Assert.AreEqual("#3DD6C6", TemperatureColor.For(30, odd, lightTheme: false).ToString());
        Assert.AreEqual("#FF99A4", TemperatureColor.For(31, odd, lightTheme: false).ToString());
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
        Assert.AreEqual("#50D29D", reading.Color.ToString());
        Assert.AreEqual(UsageLevel.Normal, reading.Level);
        Assert.AreEqual(42 / 93d, reading.Bar, 1e-6);
        Assert.AreEqual(83 / 93d, reading.WarningMark, 1e-6);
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
        Assert.AreEqual(0.85, cpu.WarningMark, 1e-6);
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
    public void TheCardTakesTheLevelOfItsHottestSensor()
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
    public void ACardShowsItsDevicesTemperatureOnlyWhenGivenOne()
    {
        var card = CardContent.Percent("GPU", 12, "RTX 3060", [10f, 12f]);

        Assert.IsNull(card.Temperature);

        var withTemperature = card with { Temperature = TemperatureReading.From(ThisPc()[1], lightTheme: true) };
        Assert.AreEqual("42 °C", withTemperature.Temperature!.Text);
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
