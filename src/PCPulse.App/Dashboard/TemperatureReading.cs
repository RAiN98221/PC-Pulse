using System.Globalization;
using PCPulse.Monitoring;
using PCPulse.Settings;

namespace PCPulse.Dashboard;

/// <summary>
/// The fan that cools a device, as the dashboard shows it beside the device's temperature.
/// </summary>
/// <param name="Rpm">Its revolutions per minute as a number, such as <c>1853</c>; empty where it can't be read.</param>
/// <param name="Share">What its label adds: its share of full speed, such as <c> · 54%</c>; empty where that isn't known.</param>
/// <param name="Note">Why it can't be read, such as <c>Needs administrator</c>; empty when it can.</param>
/// <param name="Description">What a screen reader says, such as <c>fan 1853 RPM</c>.</param>
public sealed record FanView(string Rpm, string Share, string Note, string Description)
{
    /// <summary>The unit, as it stands after the digits.</summary>
    public const string Unit = " RPM";

    /// <summary>How many digit places a fan's reading keeps on a page.</summary>
    public const int Places = 4;

    public bool IsAvailable => Rpm.Length > 0;

    /// <summary>Gets the reading with its unit, such as <c>1853 RPM</c>.</summary>
    public string Text => Rpm + Unit;

    /// <summary>The fan of a sensor's device; none for a device without a fan PC Pulse can read.</summary>
    public static FanView? From(TemperatureSensor sensor)
    {
        var fan = sensor.Fan;
        switch (fan.Availability)
        {
            case FanAvailability.Available:
                var rpm = fan.Rpm.ToString(CultureInfo.InvariantCulture);
                var percent = fan.Percent?.ToString(CultureInfo.InvariantCulture);
                return new(
                    rpm,
                    percent is null ? string.Empty : $" · {percent}%",
                    string.Empty,
                    $"fan {rpm} RPM" + (percent is null ? string.Empty : $", {percent} percent of full speed"));
            case FanAvailability.NeedsAdministrator:
                return new(string.Empty, string.Empty, "Needs administrator", "fan speed needs administrator");
            default:
                return null;
        }
    }
}

/// <summary>One temperature as the dashboard shows it.</summary>
/// <param name="Name">The device, such as <c>GPU</c>.</param>
/// <param name="Text">The reading, such as <c>42 °C</c>, or a dash where it can't be read.</param>
/// <param name="Color">The colour of the reading and its bar, which is its <paramref name="Level"/>'s; none where it can't be read.</param>
/// <param name="Level">Whether the device is past its warning level or at its limit.</param>
/// <param name="Bar">How far the reading is from <see cref="BarStart"/> to <see cref="BarLimit"/>, 0 to 1.</param>
/// <param name="WarningMark">Where the warning level is on that bar, 0 to 1.</param>
/// <param name="Description">What a screen reader says, such as <c>GPU 42 degrees</c>.</param>
public sealed record TemperatureReading(
    string Name,
    string Text,
    Rgb? Color,
    UsageLevel Level,
    double Bar,
    double WarningMark,
    string Description)
{
    public bool IsAvailable => Color is not null;

    /// <summary>
    /// Gets the range the device is shown on: its own levels from 20 °C, or what was set for
    /// its kind in the settings.
    /// </summary>
    public TemperatureScale Scale { get; init; }

    /// <summary>Gets where the bar starts, in whole °C.</summary>
    public int BarStart => Scale.Start;

    /// <summary>Gets where the bar ends: the device's critical level in whole °C.</summary>
    public int BarLimit { get; init; }

    /// <summary>Gets whether any of the range was set by hand, which the Temperatures page says.</summary>
    public bool IsCustom => Scale.IsCustom;

    /// <summary>Gets whether the device is past its warning level; its bar and reading blink while it is.</summary>
    public bool IsHot => IsAvailable && Level != UsageLevel.Normal;

    /// <summary>Gets why there is no reading, such as <c>Needs administrator</c>; empty when there is one.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Gets the fan that cools the device; none for a device without one PC Pulse can read, as every disk.</summary>
    public FanView? Fan { get; init; }

    /// <summary>
    /// Gets the colour of the fan's speed: the temperature's, so that the two read as one
    /// device's; the colour of a normal temperature where the temperature can't be read.
    /// </summary>
    public Rgb FanColor { get; init; }

    /// <param name="ranges">The ranges set by hand; none for every device's own.</param>
    public static TemperatureReading From(TemperatureSensor sensor, bool lightTheme, TemperatureSettings? ranges = null)
    {
        var limits = TemperatureRanges.For(sensor, ranges);
        var range = limits.Critical - limits.Start;
        double Share(double celsius) => range > 0 ? Math.Clamp((celsius - limits.Start) / range, 0, 1) : 0;
        var mark = range > 0 ? Share(limits.Warning) : 1;
        var limit = (int)Math.Round(limits.Critical, MidpointRounding.AwayFromZero);
        var fan = FanView.From(sensor);
        var fanWords = fan is { IsAvailable: true } ? ", " + fan.Description : string.Empty;
        if (!sensor.IsAvailable || !float.IsFinite(sensor.Celsius))
        {
            var reason = sensor.Availability switch
            {
                TemperatureAvailability.NeedsAdministrator => "needs administrator",
                TemperatureAvailability.NeedsDriver => "needs the PawnIO driver",
                _ => "not available",
            };
            return new(sensor.Name, CardContent.NoReading, null, UsageLevel.Normal, 0, mark, $"{sensor.Name} temperature {reason}")
            {
                Note = sensor.Availability switch
                {
                    TemperatureAvailability.NeedsAdministrator => "Needs administrator",
                    TemperatureAvailability.NeedsDriver => "Needs PawnIO driver",
                    _ => "No sensor",
                },
                BarLimit = limit,
                Scale = limits,
                Fan = fan,
                FanColor = TemperatureColor.For(UsageLevel.Normal, lightTheme),
            };
        }

        var degrees = (int)Math.Round(sensor.Celsius, MidpointRounding.AwayFromZero);
        var level = degrees >= limits.Critical ? UsageLevel.Attention
            : degrees >= limits.Warning ? UsageLevel.Warning
            : UsageLevel.Normal;
        var number = degrees.ToString(CultureInfo.InvariantCulture);
        return new(
            sensor.Name,
            number + " °C",
            TemperatureColor.For(level, lightTheme),
            level,
            Share(degrees),
            mark,
            $"{sensor.Name} {number} degrees" + (level == UsageLevel.Normal ? string.Empty : ", hot") + fanWords)
        {
            BarLimit = limit,
            Scale = limits,
            Fan = fan,
            FanColor = TemperatureColor.For(level, lightTheme),
        };
    }
}

/// <summary>What the Temperatures card shows.</summary>
/// <param name="Rows">The sensors, in the order shown.</param>
/// <param name="Summary">How many there are, such as <c>5 sensors</c> or <c>2 of 5 sensors</c>.</param>
/// <param name="More">How many sensors don't fit on the card.</param>
/// <param name="Level">The hottest sensor's level; the card blinks while it isn't normal.</param>
/// <param name="Description">What a screen reader says for the card.</param>
public sealed record TemperatureList(
    IReadOnlyList<TemperatureReading> Rows,
    string Summary,
    int More,
    UsageLevel Level,
    string Description)
{
    /// <summary>The most rows the card has room for.</summary>
    public const int MaxRows = 8;

    public static readonly TemperatureList Empty = new(Array.Empty<TemperatureReading>(), string.Empty, 0, UsageLevel.Normal, "Temperatures");

    /// <param name="sensors">Every sensor, as <see cref="TemperatureStats.Sensors"/> lists them.</param>
    /// <param name="windowsDisk">The number of the disk Windows is on, which is listed before the other disks; -1 if unknown.</param>
    /// <param name="ranges">The ranges set by hand; none for every device's own.</param>
    public static TemperatureList From(IReadOnlyList<TemperatureSensor> sensors, int windowsDisk, bool lightTheme, TemperatureSettings? ranges = null)
    {
        var all = sensors
            .OrderBy(sensor => sensor.Kind == TemperatureSensorKind.Disk && sensor.Index != windowsDisk)
            .Select(sensor => TemperatureReading.From(sensor, lightTheme, ranges))
            .ToArray();
        var readable = all.Where(static reading => reading.IsAvailable).ToArray();
        var hot = readable.Where(static reading => reading.Level != UsageLevel.Normal).ToArray();

        var summary = all.Length == 0 ? "No sensors"
            : readable.Length == all.Length ? Count(all.Length)
            : $"{readable.Length} of {Count(all.Length)}";
        var description = readable.Length == 0
            ? "Temperatures, no sensor can be read"
            : "Temperatures: " + string.Join(", ", readable.Select(static reading => reading.Description));
        if (readable.Length > 0 && readable.Length < all.Length)
        {
            description += $", {all.Length - readable.Length} not available";
        }

        return new(
            all.Length > MaxRows ? all[..MaxRows] : all,
            summary,
            Math.Max(0, all.Length - MaxRows),
            hot.Length == 0 ? UsageLevel.Normal : hot.Max(static reading => reading.Level),
            description);
    }

    private static string Count(int sensors) =>
        sensors == 1 ? "1 sensor" : sensors.ToString(CultureInfo.InvariantCulture) + " sensors";
}

/// <summary>Finds the sensor that belongs to a device.</summary>
public static class TemperatureSensors
{
    /// <summary>The sensor of a kind with a number: the CPU's, memory's, or a disk's by its disk number.</summary>
    public static TemperatureSensor? Find(IReadOnlyList<TemperatureSensor> sensors, TemperatureSensorKind kind, int index) =>
        sensors.FirstOrDefault(sensor => sensor.Kind == kind && sensor.Index == index);

    /// <summary>
    /// The sensor of the graphics adapter called <paramref name="adapterName"/>. GPU sensors and
    /// adapters are numbered by different parts of Windows, so they are matched by model. An
    /// adapter no sensor belongs to gets one that says so, when there are GPU sensors at all.
    /// </summary>
    public static TemperatureSensor? ForGpu(IReadOnlyList<TemperatureSensor> sensors, string adapterName)
    {
        var gpus = sensors.Where(static sensor => sensor.Kind == TemperatureSensorKind.Gpu).ToArray();
        var named = gpus.Where(static sensor => sensor.Device.Length > 0).ToArray();
        if (named.Length == 0)
        {
            // No source that knows its devices: the one sensor listed stands for the one GPU.
            return gpus.Length == 1 ? gpus[0] : null;
        }

        var model = Model(adapterName);
        return named.FirstOrDefault(sensor => model.Length > 0 && Model(sensor.Device) is var device && (device.Contains(model, StringComparison.OrdinalIgnoreCase) || model.Contains(device, StringComparison.OrdinalIgnoreCase)))
            ?? new TemperatureSensor(TemperatureSensorKind.Gpu, -1, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported);
    }

    /// <summary>A model name without the maker's name in front, which not every source includes.</summary>
    private static string Model(string name)
    {
        name = name.Trim();
        return name.StartsWith("NVIDIA ", StringComparison.OrdinalIgnoreCase) ? name[7..].TrimStart() : name;
    }
}
