using PCPulse.Diagnostics;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class SimulationOptionsTests
{
    [TestMethod]
    public void TheMouseIsShownOnTheButtonThatIsNamed()
    {
        Assert.AreEqual("Open settings", SimulationOptions.Parse(["--mouse-on", "Open settings"]).MouseOn);
        Assert.AreEqual("Back to dashboard", SimulationOptions.Parse(["--page", "cpu", "--MOUSE-ON", " Back to dashboard ", "--mute"]).MouseOn);
        Assert.IsNull(SimulationOptions.Parse(["--mute"]).MouseOn);

        // Without a name there is nothing to show.
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--mouse-on"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--mouse-on", " "]));
    }

    [TestMethod]
    public void AWorldClockIsDraggedFromOnePlaceToAnother()
    {
        // The places are given as they are counted on screen, from 1.
        Assert.AreEqual((2, 0), SimulationOptions.Parse(["--drag-clock", "3-1"]).DragClock);
        Assert.AreEqual((0, 3), SimulationOptions.Parse(["--mute", "--DRAG-CLOCK", "1-4"]).DragClock);
        Assert.IsNull(SimulationOptions.Parse(["--mute"]).DragClock);

        // The same place twice is a press that goes nowhere.
        Assert.AreEqual((1, 1), SimulationOptions.Parse(["--drag-clock", "2-2"]).DragClock);

        // Nothing is dragged to a place there can't be, or without two places.
        foreach (var places in new[] { "0-1", "1-5", "3", "a-b", "1-2-3", "-1-2", " " })
        {
            Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--drag-clock", places]), places);
        }

        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--drag-clock"]));
    }

    [TestMethod]
    public void TheKeyboardIsMovedToTheButtonThatIsNamed()
    {
        Assert.AreEqual("Move the Tokyo clock", SimulationOptions.Parse(["--focus-on", " Move the Tokyo clock "]).FocusOn);
        Assert.AreEqual("Add clock", SimulationOptions.Parse(["--mute", "--FOCUS-ON", "Add clock", "--drag-clock", "2-1"]).FocusOn);
        Assert.IsNull(SimulationOptions.Parse(["--mute"]).FocusOn);
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--focus-on", " "]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--focus-on"]));
    }

    [TestMethod]
    public void TheClockCanStartAtAGivenLocalTime()
    {
        Assert.AreEqual(new DateTime(2026, 6, 17, 14, 37, 5), SimulationOptions.Parse(["--clock-time", "2026-06-17T14:37:05"]).ClockTime);
        Assert.AreEqual(new DateTime(2026, 6, 17, 7, 5, 0), SimulationOptions.Parse(["--CLOCK-TIME", "2026-06-17T07:05"]).ClockTime);
        Assert.AreEqual(DateTimeKind.Unspecified, SimulationOptions.Parse(["--clock-time", "2026-06-17T07:05"]).ClockTime!.Value.Kind);

        // With degrees as well, in either order.
        var both = SimulationOptions.Parse(["--clock-time", "2026-06-17T07:05", "--add-degrees", "20"]);
        Assert.AreEqual(20, both.AddDegrees);
        Assert.AreEqual(new DateTime(2026, 6, 17, 7, 5, 0), both.ClockTime);
        Assert.AreEqual(both, SimulationOptions.Parse(["--add-degrees", "20", "--clock-time", "2026-06-17T07:05"]));

        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--clock-time", "tomorrow"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--clock-time", "2026-06-17 07:05"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--clock-time"]));
        Assert.IsNull(SimulationOptions.Parse(["--add-degrees", "20"]).ClockTime);
    }

    [TestMethod]
    public void TheSimulatedClockRunsOnFromItsStart()
    {
        // Started at 1,000 when the real time was 400: 600 is added to the real time from then on.
        Assert.AreEqual(600, SimulationOptions.ClockOffset(1_000, 400));
        Assert.AreEqual(-600, SimulationOptions.ClockOffset(400, 1_000));
        Assert.AreEqual(0, SimulationOptions.ClockOffset(null, 400));
    }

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
    public void MegabitsAreAddedToWhatTheNetworkReceives()
    {
        var options = SimulationOptions.Parse(["--windowed", "--ADD-MBPS", "90"]);

        // 90 Mbps is 11,250,000 bytes per second.
        Assert.AreEqual(90, options.AddMbps);
        Assert.AreEqual(11_250_100f, options.Faster(100f));
        float[] history = [0f, 125_000f];
        CollectionAssert.AreEqual(new[] { 11_250_000f, 11_375_000f }, options.Faster(history));
        CollectionAssert.AreEqual(new[] { 0f, 125_000f }, history, "The readings themselves are left alone.");

        // Without the switch nothing is copied or changed.
        Assert.AreSame(history, SimulationOptions.None.Faster(history));
        Assert.AreEqual(100f, SimulationOptions.Parse(["--add-degrees", "5"]).Faster(100f));

        // Nothing, less than nothing or no number is no simulation.
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--add-mbps", "0"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--add-mbps", "-5"]));
        Assert.AreEqual(SimulationOptions.None, SimulationOptions.Parse(["--add-mbps", "fast"]));
        Assert.AreEqual(SimulationOptions.MaximumMbps, SimulationOptions.Parse(["--add-mbps", "1e9"]).AddMbps);
    }

    [TestMethod]
    public void TheNumberIsKeptWithinReason()
    {
        Assert.AreEqual(150, SimulationOptions.Parse(["--add-degrees", "9000"]).AddDegrees);
        Assert.AreEqual(-150, SimulationOptions.Parse(["--add-degrees", "-9000"]).AddDegrees);
    }
}
