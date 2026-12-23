using PCPulse.Diagnostics;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class SimulationOptionsTests
{
    [TestMethod]
    public void NothingIsChangedUnlessAskedFor()
    {
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse([]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--windowed", "--add-degrees"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--add-degrees", "hot"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--add-degrees", "NaN"]));

        TemperatureSensor[] sensors = [new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.Available, 40)];
        Assert.AreSame(sensors, SimulationOptions.None.Apply(sensors));
    }

    [TestMethod]
    public void DegreesAreAddedToEveryReading()
    {
        var options = SimulationOptions.Parse(["--ADD-DEGREES", "52.5"]);
        TemperatureSensor[] sensors =
        [
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
            new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.Available, 40),
        ];

        var shown = options.Apply(sensors);

        Assert.AreEqual(52.5f, options.AddDegrees);
        Assert.AreEqual(92.5f, shown[1].Celsius);
        Assert.AreEqual("GPU", shown[1].Name);
        Assert.AreEqual(TemperatureLimits.Gpu(), shown[1].Limits);
        Assert.IsFalse(shown[0].IsAvailable);
        Assert.AreEqual(40, sensors[1].Celsius, "The readings themselves are left alone.");
    }

    [TestMethod]
    public void TheNumberIsKeptWithinReason()
    {
        Assert.AreEqual(150, SimulationOptions.Parse(["--add-degrees", "9000"]).AddDegrees);
        Assert.AreEqual(-150, SimulationOptions.Parse(["--add-degrees", "-9000"]).AddDegrees);
    }
}
