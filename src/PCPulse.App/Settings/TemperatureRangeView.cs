using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Settings;

/// <summary>One of the three lists of a device's range: what can be chosen, and what is.</summary>
/// <param name="Labels">The choices as shown, such as <c>Auto 85 °C</c> or <c>80 °C</c>.</param>
/// <param name="Values">What each choice saves: its °C, or null for the device's own level.</param>
/// <param name="Selected">The place of the choice in use.</param>
/// <param name="IsOwn">Whether the choice in use was set by hand, which the list shows in the accent colour.</param>
public sealed record TemperatureChoices(IReadOnlyList<string> Labels, IReadOnlyList<int?> Values, int Selected, bool IsOwn);

/// <summary>What the Temperatures section of the settings shows for one kind of device.</summary>
/// <param name="Device">The kind.</param>
/// <param name="Name">Its name: <c>CPU</c>, <c>GPU</c>, <c>SSDs</c> or <c>Hard drives</c>.</param>
/// <param name="Hint">Where its own levels come from.</param>
/// <param name="Reading">The reading now of the device shown for the kind, on the range in use.</param>
/// <param name="Start">Where its bar and graph start.</param>
/// <param name="Warning">From where it is shown as warm.</param>
/// <param name="Critical">From where it is shown as at its limit.</param>
public sealed record TemperatureRangeView(
    TemperatureDevice Device,
    string Name,
    string Hint,
    TemperatureReading Reading,
    TemperatureChoices Start,
    TemperatureChoices Warning,
    TemperatureChoices Critical)
{
    private static readonly TemperatureDevice[] Devices = [TemperatureDevice.Cpu, TemperatureDevice.Gpu, TemperatureDevice.Ssd, TemperatureDevice.HardDrive];

    /// <summary>The kinds of device this PC has a sensor for, in the order shown.</summary>
    public static IReadOnlyList<TemperatureRangeView> All(IReadOnlyList<TemperatureSensor> sensors, TemperatureSettings settings, bool lightTheme)
    {
        var views = new List<TemperatureRangeView>();
        foreach (var device in Devices)
        {
            if (From(device, sensors, settings, lightTheme) is { } view)
            {
                views.Add(view);
            }
        }

        return views;
    }

    /// <summary>
    /// What is shown for one kind; null if the PC has no such device. Of several, the one that
    /// can be read and is hottest stands for the kind: its levels are what the lists offer.
    /// </summary>
    public static TemperatureRangeView? From(TemperatureDevice device, IReadOnlyList<TemperatureSensor> sensors, TemperatureSettings settings, bool lightTheme)
    {
        var ofKind = sensors.Where(sensor => TemperatureRanges.DeviceOf(sensor) == device).ToArray();
        if (ofKind.Length == 0)
        {
            return null;
        }

        var shown = ofKind.OrderByDescending(static sensor => sensor.IsAvailable).ThenByDescending(static sensor => sensor.IsAvailable ? sensor.Celsius : 0).First();
        var own = shown.Limits;
        var set = settings.For(device);
        var scale = TemperatureRanges.Resolve(own, set, device);

        var starts = TemperatureRanges.StartChoices(own, set, device);
        var warnings = TemperatureRanges.WarningChoices(own, set, device);
        var criticals = TemperatureRanges.CriticalChoices(own, set, device);
        var warning = TemperatureRanges.Whole(scale.Warning);
        var critical = TemperatureRanges.Whole(scale.Critical);
        return new(
            device,
            NameOf(device),
            HintFor(device, shown, ofKind.Length),
            TemperatureReading.From(shown, lightTheme, settings),
            new(
                starts.Select(TemperatureRanges.Degrees).ToArray(),
                starts.Select(static start => (int?)start).ToArray(),
                Math.Max(0, IndexOf(starts, scale.Start)),
                scale.OwnStart),
            Levels(warnings, TemperatureRanges.AutomaticWarning(own, set, device), scale.OwnWarning ? warning : null),
            Levels(criticals, TemperatureRanges.Whole(own.Critical), scale.OwnCritical ? critical : null));
    }

    public static string NameOf(TemperatureDevice device) => device switch
    {
        TemperatureDevice.Cpu => "CPU",
        TemperatureDevice.Gpu => "GPU",
        TemperatureDevice.Ssd => "SSDs",
        _ => "Hard drives",
    };

    /// <summary>The range of a kind after a choice in one of its lists.</summary>
    /// <param name="list">0 for the start, 1 for the warning level, 2 for the critical level.</param>
    public TemperatureRange Choose(TemperatureRange set, int list, int index) => list switch
    {
        0 when index >= 0 && index < Start.Values.Count =>
            set with { Start = Start.Values[index] == TemperatureRanges.DefaultStart ? null : Start.Values[index] },
        1 when index >= 0 && index < Warning.Values.Count => set with { Warning = Warning.Values[index] },
        2 when index >= 0 && index < Critical.Values.Count => set with { Critical = Critical.Values[index] },
        _ => set,
    };

    // A level's list: the device's own first, then the degrees that can be chosen, highest first.
    private static TemperatureChoices Levels(IReadOnlyList<int> choices, int automatic, int? chosen)
    {
        var labels = new List<string> { "Auto " + TemperatureRanges.Degrees(automatic) };
        var values = new List<int?> { null };
        foreach (var choice in choices)
        {
            labels.Add(TemperatureRanges.Degrees(choice));
            values.Add(choice);
        }

        var selected = chosen is null ? 0 : values.IndexOf(chosen);
        return new(labels, values, Math.Max(0, selected), chosen is not null && selected > 0);
    }

    private static string HintFor(TemperatureDevice device, TemperatureSensor shown, int count)
    {
        var own = shown.Limits;
        var critical = TemperatureRanges.Degrees(TemperatureRanges.Whole(own.Critical));
        if (device is TemperatureDevice.Cpu or TemperatureDevice.Gpu)
        {
            var below = TemperatureRanges.Degrees(TemperatureRanges.Whole(own.Critical - own.Warning));
            return shown.ReportsLimits
                ? $"Reports its limit: {critical}. Auto warns {below} below critical."
                : $"Reports no limit here. Auto uses {critical} and warns {below} below critical.";
        }

        var hint = shown.ReportsLimits
            ? $"{shown.Name} reports its levels: {TemperatureRanges.Whole(own.Warning)} and {critical}."
            : $"{shown.Name} reports none. Auto uses the usual levels.";
        return count > 1 ? hint + $" The hottest of {count} is shown." : hint;
    }

    private static int IndexOf(IReadOnlyList<int> values, int value)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == value)
            {
                return i;
            }
        }

        return -1;
    }
}
