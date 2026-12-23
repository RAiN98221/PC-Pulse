using System.Globalization;

namespace PCPulse.Monitoring;

/// <summary>One temperature read by the part of PC Pulse that runs as administrator.</summary>
/// <param name="Kind">The CPU or a disk.</param>
/// <param name="Index">The disk number; 0 for the CPU.</param>
/// <param name="Celsius">The reading in whole °C.</param>
/// <param name="Critical">The device's limit in °C where the reader knows it, otherwise 0.</param>
public readonly record struct ElevatedReading(TemperatureSensorKind Kind, int Index, float Celsius, float Critical);

/// <summary>The readings of the administrator part, as the dashboard sees them.</summary>
public interface IElevatedReadings
{
    /// <summary>Gets whether the administrator part is running and connected.</summary>
    bool IsConnected { get; }

    /// <summary>Gets a device's reading, if one arrived recently.</summary>
    bool TryGet(TemperatureSensorKind kind, int index, out ElevatedReading reading);
}

/// <summary>
/// How readings travel from the administrator part to the dashboard: one line of text each,
/// such as <c>cpu 0 54 100</c> or <c>disk 0 35 0</c>. The dashboard treats what arrives as
/// untrusted and takes nothing but lines of exactly this shape.
/// </summary>
public static class SensorWire
{
    /// <summary>The longest line that is read; anything longer is dropped.</summary>
    public const int MaxLineLength = 32;

    public static string Format(ElevatedReading reading) => string.Create(
        CultureInfo.InvariantCulture,
        $"{(reading.Kind == TemperatureSensorKind.Cpu ? "cpu" : "disk")} {reading.Index} {Whole(reading.Celsius)} {Whole(reading.Critical)}");

    public static bool TryParse(ReadOnlySpan<char> line, out ElevatedReading reading)
    {
        reading = default;
        if (line.Length > MaxLineLength)
        {
            return false;
        }

        Span<Range> parts = stackalloc Range[5];
        if (line.Split(parts, ' ') != 4)
        {
            return false;
        }

        TemperatureSensorKind kind;
        if (line[parts[0]] is "cpu")
        {
            kind = TemperatureSensorKind.Cpu;
        }
        else if (line[parts[0]] is "disk")
        {
            kind = TemperatureSensorKind.Disk;
        }
        else
        {
            return false;
        }

        if (!Number(line[parts[1]], 0, kind == TemperatureSensorKind.Cpu ? 0 : 63, out var index)
            || !Number(line[parts[2]], 1, 149, out var celsius)
            || !Number(line[parts[3]], 0, 149, out var critical))
        {
            return false;
        }

        reading = new(kind, index, celsius, critical);
        return true;
    }

    // Digits only, and few of them: number parsing itself lets a trailing zero character through.
    private static bool Number(ReadOnlySpan<char> text, int least, int most, out int value)
    {
        value = 0;
        return text.Length is >= 1 and <= 3
            && text.IndexOfAnyExceptInRange('0', '9') < 0
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= least
            && value <= most;
    }

    private static int Whole(float value) =>
        float.IsFinite(value) ? (int)Math.Round(value, MidpointRounding.AwayFromZero) : 0;
}

/// <summary>The latest reading of each device, forgotten once it is too old to show.</summary>
public sealed class ElevatedReadingTable(Func<TimeSpan> clock)
{
    /// <summary>
    /// How long a reading is shown. A hard drive is read once a minute, and not at all while
    /// it is spun down, so a reading that stops arriving has to go away.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);

    private readonly Lock _lock = new();
    private readonly Dictionary<(TemperatureSensorKind Kind, int Index), (ElevatedReading Reading, TimeSpan At)> _readings = [];

    /// <summary>Takes one line; returns whether it was a reading.</summary>
    public bool Accept(ReadOnlySpan<char> line)
    {
        if (!SensorWire.TryParse(line, out var reading))
        {
            return false;
        }

        lock (_lock)
        {
            _readings[(reading.Kind, reading.Index)] = (reading, clock());
        }

        return true;
    }

    public bool TryGet(TemperatureSensorKind kind, int index, out ElevatedReading reading)
    {
        lock (_lock)
        {
            if (_readings.TryGetValue((kind, index), out var entry) && clock() - entry.At <= Lifetime)
            {
                reading = entry.Reading;
                return true;
            }
        }

        reading = default;
        return false;
    }

    public void Clear()
    {
        lock (_lock)
        {
            _readings.Clear();
        }
    }
}
