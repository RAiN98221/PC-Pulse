using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.Monitoring;
using PCPulse.Pages;

namespace PCPulse.App.Tests;

[TestClass]
public class FanTests
{
    [TestMethod]
    public void AFanIsItsRevolutionsPerMinute()
    {
        var fan = FanView.From(Gpu(FanReading.Of(1853)))!;

        Assert.IsTrue(fan.IsAvailable);
        Assert.AreEqual("1853", fan.Rpm);
        Assert.AreEqual("1853 RPM", fan.Text);
        Assert.AreEqual(string.Empty, fan.Share);
        Assert.AreEqual(string.Empty, fan.Note);
        Assert.AreEqual("fan 1853 RPM", fan.Description);
    }

    [TestMethod]
    public void ItsLabelAddsTheShareOfFullSpeedWhereThatIsKnown()
    {
        var fan = FanView.From(Gpu(FanReading.Of(1853, 54)))!;

        Assert.AreEqual(" · 54%", fan.Share);
        Assert.AreEqual("fan 1853 RPM, 54 percent of full speed", fan.Description);
    }

    [TestMethod]
    public void AFanThatStandsStillReadsZero()
    {
        var fan = FanView.From(Gpu(FanReading.Of(0, 0)))!;

        Assert.IsTrue(fan.IsAvailable);
        Assert.AreEqual("0 RPM", fan.Text);
        Assert.AreEqual(" · 0%", fan.Share);
    }

    [TestMethod]
    public void AFanOnlyAnAdministratorCanReadSaysSo()
    {
        var fan = FanView.From(Gpu(FanReading.NeedsAdministrator))!;

        Assert.IsFalse(fan.IsAvailable);
        Assert.AreEqual(string.Empty, fan.Rpm);
        Assert.AreEqual("Needs administrator", fan.Note);
    }

    [TestMethod]
    public void ADeviceWithoutAFanHasNone()
    {
        Assert.IsNull(FanView.From(Gpu(FanReading.None)));
        Assert.IsNull(TemperatureReading.From(Gpu(FanReading.None), lightTheme: false).Fan);
    }

    [TestMethod]
    public void ATemperatureCarriesItsDevicesFan()
    {
        var reading = TemperatureReading.From(Gpu(FanReading.Of(1853, 54)), lightTheme: false);

        Assert.AreEqual("1853", reading.Fan!.Rpm);
        Assert.AreEqual("GPU 42 degrees, fan 1853 RPM, 54 percent of full speed", reading.Description);
    }

    [TestMethod]
    public void AFanIsShownEvenWhereTheTemperatureCantBeRead()
    {
        var cpu = new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NotSupported)
        {
            Fan = FanReading.Of(1120),
        };

        var reading = TemperatureReading.From(cpu, lightTheme: false);

        Assert.IsFalse(reading.IsAvailable);
        Assert.AreEqual("1120 RPM", reading.Fan!.Text);
    }

    [TestMethod]
    public void AFansSpeedHasTheColourOfItsDevicesTemperature()
    {
        TemperatureReading At(float celsius) => TemperatureReading.From(
            new TemperatureSensor(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), TemperatureAvailability.Available, celsius) { Fan = FanReading.Of(1853) },
            lightTheme: false);

        Assert.AreEqual(TemperatureColor.For(UsageLevel.Normal, lightTheme: false), At(42).FanColor);
        Assert.AreEqual(TemperatureColor.For(UsageLevel.Warning, lightTheme: false), At(85).FanColor);
        Assert.AreEqual(TemperatureColor.For(UsageLevel.Attention, lightTheme: false), At(93).FanColor);
        Assert.AreEqual(At(85).Color, At(85).FanColor);

        // Where the temperature can't be read, the fan that can has the colour of a normal one.
        var cpu = new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NotSupported) { Fan = FanReading.Of(1120) };
        Assert.AreEqual(TemperatureColor.For(UsageLevel.Normal, lightTheme: true), TemperatureReading.From(cpu, lightTheme: true).FanColor);
        Assert.AreEqual(
            TemperatureColor.For(UsageLevel.Normal, lightTheme: false),
            TemperaturePageContent.From([cpu], -1, lightTheme: false).Fans[0].Color);
    }

    [TestMethod]
    public void TheCardsDescriptionSaysTheFans()
    {
        var list = TemperatureList.From([Gpu(FanReading.Of(1853))], -1, lightTheme: false);

        Assert.AreEqual("Temperatures: GPU 42 degrees, fan 1853 RPM", list.Description);
    }

    [TestMethod]
    public void TheTemperaturesPageNamesEachFanByItsDevice()
    {
        var cpu = new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator)
        {
            Fan = FanReading.NeedsAdministrator,
        };
        var disk = new TemperatureSensor(TemperatureSensorKind.Disk, 1, "Disk 1 (C:)", TemperatureLimits.SolidStateDisk, TemperatureAvailability.Available, 40);

        var fans = TemperaturePageContent.From([cpu, Gpu(FanReading.Of(1853, 54)), disk], 1, lightTheme: false).Fans;

        CollectionAssert.AreEqual(new[] { "CPU fan", "GPU fan" }, fans.Select(static fan => fan.Label).ToArray());
        Assert.IsFalse(fans[0].Fan.IsAvailable);
        Assert.AreEqual(" · 54%", fans[1].Fan.Share);
    }

    [TestMethod]
    public void AFanCanBeSetByHandForAPicture()
    {
        var options = SimulationOptions.Parse(["--cpu-fan", "1120", "--gpu-fan", "2950,92"]);

        Assert.AreEqual(FanReading.Of(1120), options.CpuFan);
        Assert.AreEqual(FanReading.Of(2950, 92), options.GpuFan);

        var cpu = new TemperatureSensor(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator)
        {
            Fan = FanReading.NeedsAdministrator,
        };
        var disk = new TemperatureSensor(TemperatureSensorKind.Disk, 1, "Disk 1 (C:)", TemperatureLimits.SolidStateDisk, TemperatureAvailability.Available, 40);
        var shown = options.Apply([cpu, Gpu(FanReading.Of(1853, 54)), disk]);

        Assert.AreEqual(FanReading.Of(1120), shown[0].Fan);
        Assert.AreEqual(FanReading.Of(2950, 92), shown[1].Fan);
        Assert.AreEqual(42, shown[1].Celsius, "the temperature is left as it is");
        Assert.AreEqual(FanReading.None, shown[2].Fan);
    }

    [TestMethod]
    public void WarmerSensorsKeepTheirFans()
    {
        var shown = SimulationOptions.Parse(["--add-degrees", "10"]).Apply([Gpu(FanReading.Of(1853, 54))]);

        Assert.AreEqual(52, shown[0].Celsius);
        Assert.AreEqual(FanReading.Of(1853, 54), shown[0].Fan);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("fast")]
    [DataRow("-5")]
    [DataRow("1120.5")]
    [DataRow("100000")]
    [DataRow("1120,")]
    [DataRow("1120,101")]
    [DataRow("1120,54,3")]
    public void ASpeedThatIsNotOneSetsNoFan(string speed)
    {
        Assert.IsNull(SimulationOptions.Parse(["--cpu-fan", speed]).CpuFan, speed);
        Assert.AreSame(SimulationOptions.None, SimulationOptions.Parse(["--gpu-fan", speed]), speed);
    }

    private static TemperatureSensor Gpu(FanReading fan) =>
        new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(93), TemperatureAvailability.Available, 42) { Fan = fan };
}
