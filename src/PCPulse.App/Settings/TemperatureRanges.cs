using System.Globalization;
using System.Text.Json.Serialization;
using PCPulse.Monitoring;

namespace PCPulse.Settings;

/// <summary>The kinds of device whose temperature range can be set.</summary>
public enum TemperatureDevice
{
    Cpu,
    Gpu,
    Ssd,
    HardDrive,
}

/// <summary>
/// The temperature range of one kind of device as it was set by hand, in whole °C. What is
/// not set is null: the start is then 20 °C and a level is the device's own.
/// </summary>
public sealed record TemperatureRange
{
    /// <summary>Gets where the device's bar and graph start.</summary>
    public int? Start { get; init; }

    /// <summary>Gets the temperature from which the device is shown as warm.</summary>
    public int? Warning { get; init; }

    /// <summary>Gets the temperature from which the device is shown as at its limit, where its bar ends.</summary>
    public int? Critical { get; init; }

    /// <summary>Gets how many of the three were set by hand.</summary>
    [JsonIgnore]
    public int Count => (Start is null ? 0 : 1) + (Warning is null ? 0 : 1) + (Critical is null ? 0 : 1);

    /// <summary>Returns the range without what a hand-edited file can't mean.</summary>
    public TemperatureRange Normalized() => new()
    {
        Start = Start is { } start && start != TemperatureRanges.DefaultStart ? Math.Clamp(start, 0, TemperatureRanges.MaxStart) : null,
        Warning = Warning is > 0 and <= TemperatureRanges.Highest ? Warning : null,
        Critical = Critical is > 0 and <= TemperatureRanges.Highest ? Critical : null,
    };
}

/// <summary>The temperature ranges set by hand, one for each kind of device.</summary>
public sealed record TemperatureSettings
{
    public TemperatureRange Cpu { get; init; } = new();

    public TemperatureRange Gpu { get; init; } = new();

    public TemperatureRange Ssd { get; init; } = new();

    public TemperatureRange HardDrive { get; init; } = new();

    /// <summary>Gets how many values were set by hand, of the twelve there are.</summary>
    [JsonIgnore]
    public int Count => Cpu.Count + Gpu.Count + Ssd.Count + HardDrive.Count;

    public TemperatureRange For(TemperatureDevice device) => device switch
    {
        TemperatureDevice.Cpu => Cpu,
        TemperatureDevice.Gpu => Gpu,
        TemperatureDevice.Ssd => Ssd,
        _ => HardDrive,
    };

    public TemperatureSettings With(TemperatureDevice device, TemperatureRange range) => device switch
    {
        TemperatureDevice.Cpu => this with { Cpu = range },
        TemperatureDevice.Gpu => this with { Gpu = range },
        TemperatureDevice.Ssd => this with { Ssd = range },
        _ => this with { HardDrive = range },
    };

    public TemperatureSettings Normalized() => new()
    {
        Cpu = (Cpu ?? new()).Normalized(),
        Gpu = (Gpu ?? new()).Normalized(),
        Ssd = (Ssd ?? new()).Normalized(),
        HardDrive = (HardDrive ?? new()).Normalized(),
    };
}

/// <summary>The range a device is shown on: where its bar starts, where it warns and where it ends.</summary>
/// <param name="Start">Where the bar and graph start, in °C.</param>
/// <param name="Warning">From where the device is shown as warm.</param>
/// <param name="Critical">From where it is shown as at its limit; the end of its bar.</param>
/// <param name="OwnStart">Whether the start was set by hand.</param>
/// <param name="OwnWarning">Whether the warning level was.</param>
/// <param name="OwnCritical">Whether the critical level was.</param>
public readonly record struct TemperatureScale(int Start, float Warning, float Critical, bool OwnStart, bool OwnWarning, bool OwnCritical)
{
    /// <summary>Gets whether anything of the range was set by hand.</summary>
    public bool IsCustom => OwnStart || OwnWarning || OwnCritical;
}

/// <summary>
/// Works out the range a device is shown on from the device's own levels and what was set by
/// hand, and what can be chosen for it. A level can be set lower than the device's own limit,
/// not higher: at that limit the device slows down or switches off whatever PC Pulse shows.
/// Hard drives report no limit, so theirs can be raised to <see cref="HardDriveCeiling"/>.
/// </summary>
public static class TemperatureRanges
{
    /// <summary>
    /// Where a bar starts unless it is changed, in °C. A PC is never colder than its room, so a
    /// bar from zero would spend a fifth of its length on temperatures that don't happen.
    /// </summary>
    public const int DefaultStart = 20;

    /// <summary>The highest start that can be chosen; starts go in steps of <see cref="StartStep"/>.</summary>
    public const int MaxStart = 40;

    public const int StartStep = 5;

    /// <summary>How far a warning level is above the start at least, so the bar has room below its mark.</summary>
    public const int Room = 5;

    /// <summary>The highest critical level a hard drive can be given: the limit of the drives that allow most.</summary>
    public const int HardDriveCeiling = 70;

    /// <summary>The highest temperature a settings file can hold.</summary>
    public const int Highest = 150;

    /// <summary>The kind a sensor's range is set for; none for memory, which has no sensor PC Pulse reads.</summary>
    public static TemperatureDevice? DeviceOf(TemperatureSensor sensor) => sensor.Kind switch
    {
        TemperatureSensorKind.Cpu => TemperatureDevice.Cpu,
        TemperatureSensorKind.Gpu => TemperatureDevice.Gpu,
        TemperatureSensorKind.Disk => sensor.IsHardDisk ? TemperatureDevice.HardDrive : TemperatureDevice.Ssd,
        _ => null,
    };

    /// <summary>The range a sensor is shown on with these settings.</summary>
    public static TemperatureScale For(TemperatureSensor sensor, TemperatureSettings? settings) =>
        settings is not null && DeviceOf(sensor) is { } device
            ? Resolve(sensor.Limits, settings.For(device), device)
            : new(DefaultStart, sensor.Limits.Warning, sensor.Limits.Critical, false, false, false);

    /// <summary>The highest critical level that can be set for a device with these levels of its own.</summary>
    public static int Ceiling(TemperatureLimits own, TemperatureDevice device) =>
        device == TemperatureDevice.HardDrive ? Math.Max(HardDriveCeiling, Whole(own.Critical)) : Whole(own.Critical);

    /// <summary>
    /// The range of a device with levels of its <paramref name="own"/> and what was
    /// <paramref name="set"/> by hand for its kind. Nothing set gives the device's own levels as
    /// they are, from 20 °C. A warning level that isn't set keeps its distance below the critical
    /// level in use, so it follows a critical level that was lowered.
    /// </summary>
    public static TemperatureScale Resolve(TemperatureLimits own, TemperatureRange set, TemperatureDevice device)
    {
        if (set.Count == 0)
        {
            return new(DefaultStart, own.Warning, own.Critical, false, false, false);
        }

        var critical = set.Critical is { } chosen ? Math.Min(chosen, Ceiling(own, device)) : own.Critical;

        // The levels come before the start: a start too near them gives way.
        var start = Math.Clamp(set.Start ?? DefaultStart, 0, Math.Clamp((int)Math.Floor(critical) - Room - 1, 0, MaxStart));
        var warning = set.Warning ?? (critical == own.Critical ? own.Warning : critical - (own.Critical - own.Warning));
        warning = Math.Min(Math.Max(warning, start + Room), critical - 1);
        return new(start, warning, critical, start != DefaultStart, set.Warning is not null, critical != own.Critical);
    }

    /// <summary>The warning level a device gets by itself, given the rest of what was set for it.</summary>
    public static int AutomaticWarning(TemperatureLimits own, TemperatureRange set, TemperatureDevice device) =>
        Whole(Resolve(own, set with { Warning = null }, device).Warning);

    /// <summary>The starts that can be chosen, lowest first: steps of five that leave the levels their room.</summary>
    public static IReadOnlyList<int> StartChoices(TemperatureLimits own, TemperatureRange set, TemperatureDevice device)
    {
        var scale = Resolve(own, set, device);
        var highest = Math.Min((set.Warning ?? int.MaxValue) - Room, (int)Math.Floor(scale.Critical) - Room - 1);
        var choices = new List<int>();
        for (var start = 0; start <= MaxStart; start += StartStep)
        {
            if (start <= highest || start == scale.Start)
            {
                choices.Add(start);
            }
        }

        if (!choices.Contains(scale.Start))
        {
            choices.Add(scale.Start);
            choices.Sort();
        }

        return choices;
    }

    /// <summary>The warning levels that can be chosen, highest first: below the critical level, with room above the start.</summary>
    public static IReadOnlyList<int> WarningChoices(TemperatureLimits own, TemperatureRange set, TemperatureDevice device)
    {
        var scale = Resolve(own, set, device);
        return Down((int)Math.Ceiling(scale.Critical) - 1, scale.Start + Room, null);
    }

    /// <summary>
    /// The critical levels that can be chosen, highest first: up to the device's own limit, which
    /// is left out as it is what the level is when it isn't set, and above the warning level.
    /// </summary>
    public static IReadOnlyList<int> CriticalChoices(TemperatureLimits own, TemperatureRange set, TemperatureDevice device)
    {
        var scale = Resolve(own, set, device);
        var lowest = Math.Max(scale.Start + Room, set.Warning is null ? 0 : (int)Math.Floor(scale.Warning)) + 1;
        return Down(Ceiling(own, device), lowest, Whole(own.Critical));
    }

    /// <summary>A temperature as the settings and the pages say it: <c>85 °C</c>.</summary>
    public static string Degrees(int celsius) => celsius.ToString(CultureInfo.InvariantCulture) + " °C";

    public static int Whole(float celsius) => (int)Math.Round(celsius, MidpointRounding.AwayFromZero);

    private static int[] Down(int from, int to, int? without)
    {
        var values = new List<int>();
        for (var value = from; value >= to; value--)
        {
            if (value != without)
            {
                values.Add(value);
            }
        }

        return [.. values];
    }
}
