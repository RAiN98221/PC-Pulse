using System.Globalization;
using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>The colours a chart's lines can have, by what they are used for elsewhere.</summary>
public enum SeriesColor
{
    Cpu,
    Memory,
    Gpu,
    Disk,
    LightBlue,
    Send,
    Receive,
    Neutral,
}

/// <summary>One sensor on the Temperatures page.</summary>
/// <param name="Reading">Its name, reading and colour.</param>
/// <param name="Note">Its peak and limits, or why it can't be read.</param>
/// <param name="Color">The colour of its line on the chart.</param>
/// <param name="History">Its last minute in °C; empty if it can't be read.</param>
public sealed record SensorRow(TemperatureReading Reading, string Note, SeriesColor Color, IReadOnlyList<float> History);

/// <summary>Everything the Temperatures page shows for one sample.</summary>
/// <param name="Sensors">Every sensor, in the order of the dashboard's card.</param>
/// <param name="Charted">The sensors that can be read: the chart's lines and its legend.</param>
/// <param name="Notice">What to tell about sensors that need administrator rights; empty if none do.</param>
public sealed record TemperaturePageContent(
    IReadOnlyList<SensorRow> Sensors,
    IReadOnlyList<SensorRow> Charted,
    ChartAxis Axis,
    string MaxLabel,
    string Notice,
    string Description)
{
    // Disks after the first take these in turn.
    private static readonly SeriesColor[] SpareColors = [SeriesColor.LightBlue, SeriesColor.Send, SeriesColor.Receive, SeriesColor.Neutral];

    /// <param name="sensors">Every sensor, as <see cref="TemperatureStats.Sensors"/> lists them.</param>
    /// <param name="windowsDisk">The number of the disk Windows is on, which is listed before the other disks; -1 if unknown.</param>
    public static TemperaturePageContent From(IReadOnlyList<TemperatureSensor> sensors, int windowsDisk, bool lightTheme)
    {
        var ordered = sensors.OrderBy(sensor => sensor.Kind == TemperatureSensorKind.Disk && sensor.Index != windowsDisk).ToArray();
        var rows = new SensorRow[ordered.Length];
        var disks = 0;
        var gpus = 0;
        for (var i = 0; i < rows.Length; i++)
        {
            var sensor = ordered[i];
            var color = sensor.Kind switch
            {
                TemperatureSensorKind.Cpu => SeriesColor.Cpu,
                TemperatureSensorKind.Memory => SeriesColor.Memory,
                TemperatureSensorKind.Gpu => gpus++ == 0 ? SeriesColor.Gpu : SeriesColor.Receive,
                _ => disks++ == 0 ? SeriesColor.Disk : SpareColors[(disks - 2) % SpareColors.Length],
            };
            var reading = TemperatureReading.From(sensor, lightTheme);
            IReadOnlyList<float> history = reading.IsAvailable ? sensor.History.Snapshot() : Array.Empty<float>();
            rows[i] = new(reading, Note(sensor, reading, history), color, history);
        }

        var charted = rows.Where(static row => row.Reading.IsAvailable).ToArray();
        var peak = charted.Length > 0 ? charted.Max(static row => row.History.Count > 0 ? row.History.Max() : 0) : 0;
        var axis = ChartScale.ForPage(peak);
        var needAdministrator = ordered.Where(static sensor => sensor.Availability == TemperatureAvailability.NeedsAdministrator).Select(static sensor => sensor.Name).ToArray();
        return new(
            rows,
            charted,
            axis,
            ChartScale.CompactNumber(axis.Max),
            NoticeFor(needAdministrator, ordered.Any(static sensor => sensor.Availability == TemperatureAvailability.NeedsDriver)),
            TemperatureList.From(sensors, windowsDisk, lightTheme).Description);
    }

    private static string Note(TemperatureSensor sensor, TemperatureReading reading, IReadOnlyList<float> history)
    {
        if (!reading.IsAvailable)
        {
            return sensor.Availability switch
            {
                TemperatureAvailability.NeedsAdministrator => "Needs “All temperature sensors” in the settings",
                TemperatureAvailability.NeedsDriver => "Needs the PawnIO driver, which isn't installed",
                _ => "No sensor PC Pulse can read",
            };
        }

        var peak = history.Count > 0 ? Math.Max(history.Max(), sensor.Celsius) : sensor.Celsius;
        return string.Create(CultureInfo.InvariantCulture, $"Peak {Whole(peak)} °C · warning {Whole(sensor.Limits.Warning)} · critical {Whole(sensor.Limits.Critical)} °C");
    }

    // What the page says under its sensors about the ones it can't show.
    private static string NoticeFor(string[] needAdministrator, bool needsDriver) =>
        needAdministrator.Length > 0
            ? $"{List(needAdministrator)} can only be read by an administrator. Turn on “All temperature sensors” in the settings and answer Yes to Windows' prompt."
            : needsDriver
                ? "The CPU's temperature needs the PawnIO driver, which isn't installed on this PC. It is a separate download from pawnio.eu."
                : string.Empty;

    private static int Whole(float celsius) => (int)Math.Round(celsius, MidpointRounding.AwayFromZero);

    /// <summary>Names as a sentence lists them: <c>CPU, Memory and Disk 0</c>.</summary>
    private static string List(string[] names) =>
        names.Length == 1 ? names[0] : string.Join(", ", names[..^1]) + " and " + names[^1];
}
