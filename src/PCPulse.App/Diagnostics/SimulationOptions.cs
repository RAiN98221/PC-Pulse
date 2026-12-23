using System.Globalization;
using PCPulse.Monitoring;

namespace PCPulse.Diagnostics;

/// <summary>
/// Readings changed on purpose, to see how the dashboard shows a hot PC without heating one:
/// <c>--add-degrees &lt;n&gt;</c> adds n °C to every temperature that is read.
/// </summary>
public sealed record SimulationOptions(float AddDegrees)
{
    public const float MaximumDegrees = 150;

    public static readonly SimulationOptions None = new(0);

    public static SimulationOptions Parse(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (args[i].Equals("--add-degrees", StringComparison.OrdinalIgnoreCase)
                && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees)
                && float.IsFinite(degrees))
            {
                return new(Math.Clamp(degrees, -MaximumDegrees, MaximumDegrees));
            }
        }

        return None;
    }

    /// <summary>Returns the sensors as the dashboard is to show them.</summary>
    public IReadOnlyList<TemperatureSensor> Apply(IReadOnlyList<TemperatureSensor> sensors) =>
        AddDegrees == 0
            ? sensors
            : sensors.Select(sensor => new TemperatureSensor(sensor.Kind, sensor.Index, sensor.Name, sensor.Limits, sensor.Availability, sensor.Celsius + AddDegrees) { Device = sensor.Device }).ToArray();
}
