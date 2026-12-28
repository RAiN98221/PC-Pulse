using System.Globalization;
using PCPulse.Monitoring;

namespace PCPulse.Diagnostics;

/// <summary>
/// Readings changed on purpose, to see how the dashboard shows what is hard to arrange:
/// <c>--add-degrees &lt;n&gt;</c> adds n °C to every temperature that is read, for a hot PC
/// without heating one, <c>--clock-time &lt;yyyy-MM-ddTHH:mm:ss&gt;</c> starts the Progressive
/// Day clock at that local time, for any part of a day or a shift, <c>--mute</c> lets alarms
/// ring without their sound, and <c>--mouse-on &lt;name&gt;</c> shows the button with that name
/// as it looks with the mouse on it, for a picture of it.
/// </summary>
/// <param name="AddDegrees">The degrees added to every temperature.</param>
/// <param name="ClockTime">The local time the clock starts at, from where it runs on; none for the real time.</param>
/// <param name="Mute">Whether alarms ring without their sound.</param>
/// <param name="MouseOn">The name of the button shown as with the mouse on it; none for none.</param>
public sealed record SimulationOptions(float AddDegrees, DateTime? ClockTime = null, bool Mute = false, string? MouseOn = null)
{
    public const float MaximumDegrees = 150;

    public static readonly SimulationOptions None = new(0);

    private static readonly string[] ClockTimeFormats = ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm"];

    public static SimulationOptions Parse(IReadOnlyList<string> args)
    {
        float? addDegrees = null;
        DateTime? clockTime = null;
        string? mouseOn = null;
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (addDegrees is null
                && args[i].Equals("--add-degrees", StringComparison.OrdinalIgnoreCase)
                && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees)
                && float.IsFinite(degrees))
            {
                addDegrees = Math.Clamp(degrees, -MaximumDegrees, MaximumDegrees);
            }
            else if (clockTime is null
                && args[i].Equals("--clock-time", StringComparison.OrdinalIgnoreCase)
                && DateTime.TryParseExact(args[i + 1], ClockTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                clockTime = time;
            }
            else if (mouseOn is null
                && args[i].Equals("--mouse-on", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                mouseOn = args[i + 1].Trim();
            }
        }

        var mute = args.Any(static arg => arg.Equals("--mute", StringComparison.OrdinalIgnoreCase));
        return addDegrees is null && clockTime is null && !mute && mouseOn is null ? None : new(addDegrees ?? 0, clockTime, mute, mouseOn);
    }

    /// <summary>
    /// How far the simulated clock is from the real one, in milliseconds: what to add to the real
    /// time. <paramref name="simulated"/> is <see cref="ClockTime"/> as an instant.
    /// </summary>
    public static long ClockOffset(long? simulated, long realNow) => simulated is { } time ? time - realNow : 0;

    /// <summary>Returns the sensors as the dashboard is to show them.</summary>
    public IReadOnlyList<TemperatureSensor> Apply(IReadOnlyList<TemperatureSensor> sensors) =>
        AddDegrees == 0 ? sensors : sensors.Select(Warmer).ToArray();

    private TemperatureSensor Warmer(TemperatureSensor sensor)
    {
        var warmer = new TemperatureSensor(sensor.Kind, sensor.Index, sensor.Name, sensor.Limits, sensor.Availability, sensor.Celsius + AddDegrees) { Device = sensor.Device };
        foreach (var celsius in sensor.History.Snapshot())
        {
            warmer.History.Add(celsius + AddDegrees);
        }

        return warmer;
    }
}
