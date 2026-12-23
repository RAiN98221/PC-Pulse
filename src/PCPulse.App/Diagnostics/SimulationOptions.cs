using System.Globalization;
using PCPulse.Monitoring;

namespace PCPulse.Diagnostics;

/// <summary>
/// Readings changed on purpose, to see how the dashboard shows what is hard to arrange:
/// <c>--add-degrees &lt;n&gt;</c> adds n °C to every temperature that is read, for a hot PC
/// without heating one, and <c>--clock-time &lt;yyyy-MM-ddTHH:mm:ss&gt;</c> starts the Progressive
/// Day clock at that local time, for any part of a day or a shift.
/// </summary>
/// <param name="AddDegrees">The degrees added to every temperature.</param>
/// <param name="ClockTime">The local time the clock starts at, from where it runs on; none for the real time.</param>
public sealed record SimulationOptions(float AddDegrees, DateTime? ClockTime = null)
{
    public const float MaximumDegrees = 150;

    public static readonly SimulationOptions None = new(0);

    private static readonly string[] ClockTimeFormats = ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm"];

    public static SimulationOptions Parse(IReadOnlyList<string> args)
    {
        float? addDegrees = null;
        DateTime? clockTime = null;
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
        }

        return addDegrees is null && clockTime is null ? None : new(addDegrees ?? 0, clockTime);
    }

    /// <summary>
    /// How far the simulated clock is from the real one, in milliseconds: what to add to the real
    /// time. <paramref name="simulated"/> is <see cref="ClockTime"/> as an instant.
    /// </summary>
    public static long ClockOffset(long? simulated, long realNow) => simulated is { } time ? time - realNow : 0;

    /// <summary>Returns the sensors as the dashboard is to show them.</summary>
    public IReadOnlyList<TemperatureSensor> Apply(IReadOnlyList<TemperatureSensor> sensors) =>
        AddDegrees == 0
            ? sensors
            : sensors.Select(sensor => new TemperatureSensor(sensor.Kind, sensor.Index, sensor.Name, sensor.Limits, sensor.Availability, sensor.Celsius + AddDegrees) { Device = sensor.Device }).ToArray();
}
