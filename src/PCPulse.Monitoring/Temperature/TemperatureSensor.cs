namespace PCPulse.Monitoring;

/// <summary>What a temperature sensor measures.</summary>
public enum TemperatureSensorKind
{
    Cpu,
    Gpu,
    Memory,
    Disk,
}

/// <summary>Whether a sensor can be read, and if not, why.</summary>
public enum TemperatureAvailability
{
    Available,

    /// <summary>Reading it needs PC Pulse to run as administrator.</summary>
    NeedsAdministrator,

    /// <summary>The device has no sensor PC Pulse can read.</summary>
    NotSupported,

    /// <summary>Reading it needs the PawnIO driver, which isn't installed on this PC.</summary>
    NeedsDriver,
}

/// <summary>
/// The temperatures, in °C, that matter for a device: where it usually runs, where it warns,
/// and its limit. They come from the device where it reports them, otherwise from typical
/// values for its kind.
/// </summary>
public readonly record struct TemperatureLimits(float Usual, float Warning, float Critical)
{
    public static readonly TemperatureLimits Cpu = new(60, 85, 100);
    public static readonly TemperatureLimits Memory = new(50, 70, 85);
    public static readonly TemperatureLimits SolidStateDisk = new(50, 70, 85);
    public static readonly TemperatureLimits HardDisk = new(40, 50, 60);

    /// <summary>A processor warns fifteen degrees below the temperature it throttles at; without one reported, <see cref="Cpu"/>.</summary>
    public static TemperatureLimits Processor(float limit) =>
        limit is >= 50 and <= 130 ? new TemperatureLimits(60, limit - 15, limit) : Cpu;

    /// <summary>A GPU warns ten degrees below its limit; without a reported limit, 93 °C is assumed.</summary>
    public static TemperatureLimits Gpu(float? critical = null)
    {
        var limit = critical is > 50 and < 150 ? critical.Value : 93;
        return new TemperatureLimits(60, limit - 10, limit);
    }

    /// <summary>
    /// Limits for a disk from what it reports, where that is plausible; otherwise
    /// <paramref name="fallback"/>.
    /// </summary>
    public static TemperatureLimits Disk(float reportedWarning, float reportedCritical, TemperatureLimits fallback)
    {
        var hasWarning = reportedWarning is > 30 and < 150;
        var hasCritical = reportedCritical is > 30 and < 150;
        if (!hasWarning && !hasCritical)
        {
            return fallback;
        }

        var critical = hasCritical ? reportedCritical : hasWarning ? reportedWarning + (fallback.Critical - fallback.Warning) : fallback.Critical;
        var warning = hasWarning && reportedWarning < critical ? reportedWarning : critical - Math.Min(5, fallback.Critical - fallback.Warning);
        return new TemperatureLimits(Math.Min(fallback.Usual, warning - 10), warning, critical);
    }
}

/// <summary>One temperature sensor and its last reading.</summary>
public sealed class TemperatureSensor
{
    public TemperatureSensor(TemperatureSensorKind kind, int index, string name, TemperatureLimits limits, TemperatureAvailability availability, float celsius = 0)
    {
        Celsius = celsius;
        Kind = kind;
        Index = index;
        Name = name;
        Limits = limits;
        Availability = availability;
    }

    public TemperatureSensorKind Kind { get; }

    /// <summary>Gets which GPU it is (as in <see cref="GpuStats"/>' adapters) or the disk number; 0 for the CPU and memory.</summary>
    public int Index { get; }

    /// <summary>Gets the name to show, such as <c>GPU</c> or <c>Disk 1 (C:)</c>.</summary>
    public string Name { get; }

    /// <summary>Gets the device's model where the sensor's source knows it, such as <c>NVIDIA GeForce RTX 3060</c>; otherwise empty.</summary>
    public string Device { get; init; } = string.Empty;

    public TemperatureAvailability Availability { get; internal set; }

    public bool IsAvailable => Availability == TemperatureAvailability.Available;

    /// <summary>Gets the last reading in °C; meaningless unless <see cref="IsAvailable"/>.</summary>
    public float Celsius { get; internal set; }

    public TemperatureLimits Limits { get; internal set; }

    /// <summary>Gets the readings of the last minute in °C, one per sample.</summary>
    public SampleHistory History { get; } = new();
}
