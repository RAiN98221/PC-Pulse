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

    /// <summary>Gets a fan's revolutions per minute, if they arrived a moment ago. Fan 0 is the CPU's.</summary>
    bool TryGetFan(int index, out int rpm);
}

/// <summary>
/// How readings travel from the administrator part to the dashboard: one line of text each,
/// such as <c>cpu 0 54 100</c> or <c>disk 0 35 0</c> for a temperature and <c>fan 0 1120</c>
/// for a fan's speed. The dashboard treats what arrives as untrusted and takes nothing but
/// lines of exactly these shapes.
/// </summary>
public static class SensorWire
{
    /// <summary>The longest line that is read; anything longer is dropped.</summary>
    public const int MaxLineLength = 32;

    /// <summary>How many fans there are numbers for.</summary>
    public const int MostFans = 8;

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

    /// <summary>A fan's line: its number, 0 for the CPU's, and its revolutions per minute.</summary>
    public static string FormatFan(int index, int rpm) => string.Create(CultureInfo.InvariantCulture, $"fan {index} {rpm}");

    public static bool TryParseFan(ReadOnlySpan<char> line, out int index, out int rpm)
    {
        index = 0;
        rpm = 0;
        if (line.Length > MaxLineLength)
        {
            return false;
        }

        Span<Range> parts = stackalloc Range[4];
        return line.Split(parts, ' ') == 3
            && line[parts[0]] is "fan"
            && Number(line[parts[1]], 0, MostFans - 1, out index, digits: 1)
            && Number(line[parts[2]], 0, FanReading.MaximumRpm, out rpm, digits: 5);
    }

    // Digits only, and few of them: number parsing itself lets a trailing zero character through.
    private static bool Number(ReadOnlySpan<char> text, int least, int most, out int value, int digits = 3)
    {
        value = 0;
        return text.Length >= 1 && text.Length <= digits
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

    /// <summary>How long a fan's speed is shown. It arrives every other second and changes fast.</summary>
    public static readonly TimeSpan FanLifetime = TimeSpan.FromSeconds(10);

    private readonly Lock _lock = new();
    private readonly Dictionary<(TemperatureSensorKind Kind, int Index), (ElevatedReading Reading, TimeSpan At)> _readings = [];
    private readonly Dictionary<int, (int Rpm, TimeSpan At)> _fans = [];

    /// <summary>Takes one line; returns whether it was a reading.</summary>
    public bool Accept(ReadOnlySpan<char> line)
    {
        if (SensorWire.TryParseFan(line, out var fan, out var rpm))
        {
            lock (_lock)
            {
                _fans[fan] = (rpm, clock());
            }

            return true;
        }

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

    public bool TryGetFan(int index, out int rpm)
    {
        lock (_lock)
        {
            if (_fans.TryGetValue(index, out var entry) && clock() - entry.At <= FanLifetime)
            {
                rpm = entry.Rpm;
                return true;
            }
        }

        rpm = 0;
        return false;
    }

    public void Clear()
    {
        lock (_lock)
        {
            _readings.Clear();
            _fans.Clear();
        }
    }
}
