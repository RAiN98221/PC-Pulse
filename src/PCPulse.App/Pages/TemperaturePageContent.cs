using System.Globalization;
using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Settings;

namespace PCPulse.Pages;

/// <summary>One sensor on the Temperatures page.</summary>
/// <param name="Reading">Its name, reading and status colour.</param>
/// <param name="Peak">The minute's highest reading, such as <c>Peak 52 °C</c>; empty if it can't be read.</param>
/// <param name="Limits">Its warning and critical levels, which follow the peak; or why it can't be read.</param>
/// <param name="GraphNote">The line under its name beside its graph: its warning level, or in short why it can't be read.</param>
/// <param name="History">Its last minute in °C, oldest sample first; empty if it can't be read.</param>
/// <param name="Levels">
/// The same minute on the scale of its graph, which runs from the device's start
/// (<see cref="TemperatureReading.BarStart"/>) to its critical level: 0 to 100.
/// </param>
public sealed record SensorRow(
    TemperatureReading Reading,
    string Peak,
    string Limits,
    string GraphNote,
    IReadOnlyList<float> History,
    IReadOnlyList<float> Levels)
{
    /// <summary>
    /// Gets whether the page marks the sensor's range as set by hand, so that a level chosen in
    /// the settings never passes for the device's own.
    /// </summary>
    public bool IsCustom => Reading.IsAvailable && Reading.IsCustom;
}

/// <summary>A fan among the readings of the Temperatures page.</summary>
/// <param name="Label">Whose it is, such as <c>CPU fan</c>.</param>
/// <param name="Color">The colour of its speed, which is its device's temperature's.</param>
public sealed record FanFigureContent(string Label, FanView Fan, Rgb Color);

/// <summary>Everything the Temperatures page shows for one sample.</summary>
/// <param name="Sensors">Every sensor, in the order of the dashboard's card.</param>
/// <param name="Summary">How many there are, such as <c>4 sensors</c> or <c>2 of 4 sensors</c>.</param>
/// <param name="Notice">What to tell about sensors that need administrator rights; empty if none do.</param>
public sealed record TemperaturePageContent(
    IReadOnlyList<SensorRow> Sensors,
    string Summary,
    string Notice,
    string Description)
{
    /// <summary>The name of the setting the notice points to, which the page letters more heavily.</summary>
    public const string SettingName = "All temperature sensors";

    /// <summary>Gets the fans of the devices that have one, in the order of their sensors.</summary>
    public IReadOnlyList<FanFigureContent> Fans =>
        Sensors.Where(static row => row.Reading.Fan is not null).Select(static row => new FanFigureContent(row.Reading.Name + " fan", row.Reading.Fan!, row.Reading.FanColor)).ToArray();

    /// <param name="sensors">Every sensor, as <see cref="TemperatureStats.Sensors"/> lists them.</param>
    /// <param name="windowsDisk">The number of the disk Windows is on, which is listed before the other disks; -1 if unknown.</param>
    /// <param name="ranges">The ranges set by hand; none for every device's own.</param>
    public static TemperaturePageContent From(IReadOnlyList<TemperatureSensor> sensors, int windowsDisk, bool lightTheme, TemperatureSettings? ranges = null)
    {
        var ordered = sensors.OrderBy(sensor => sensor.Kind == TemperatureSensorKind.Disk && sensor.Index != windowsDisk).ToArray();
        var rows = new SensorRow[ordered.Length];
        for (var i = 0; i < rows.Length; i++)
        {
            var sensor = ordered[i];
            var reading = TemperatureReading.From(sensor, lightTheme, ranges);
            rows[i] = reading.IsAvailable ? Readable(sensor, reading) : Unreadable(sensor, reading);
        }

        var needAdministrator = ordered.Where(static sensor => sensor.Availability == TemperatureAvailability.NeedsAdministrator).Select(static sensor => sensor.Name).ToArray();
        var list = TemperatureList.From(sensors, windowsDisk, lightTheme, ranges);
        return new(
            rows,
            list.Summary,
            NoticeFor(needAdministrator, ordered.Any(static sensor => sensor.Availability == TemperatureAvailability.NeedsDriver)),
            list.Description);
    }

    private static SensorRow Readable(TemperatureSensor sensor, TemperatureReading reading)
    {
        var history = sensor.History.Snapshot();
        var limits = reading.Scale;
        var range = limits.Critical - limits.Start;
        var levels = new float[history.Length];
        for (var i = 0; i < levels.Length; i++)
        {
            levels[i] = range > 0 ? Math.Clamp((history[i] - limits.Start) / range, 0, 1) * 100 : 0;
        }

        var peak = history.Length > 0 ? Math.Max(history.Max(), sensor.Celsius) : sensor.Celsius;
        return new(
            reading,
            string.Create(CultureInfo.InvariantCulture, $"Peak {Whole(peak)} °C"),
            string.Create(CultureInfo.InvariantCulture, $"· warning {Whole(limits.Warning)} · critical {Whole(limits.Critical)} °C"),
            string.Create(CultureInfo.InvariantCulture, $"Warning {Whole(limits.Warning)} °C"),
            history,
            levels);
    }

    private static SensorRow Unreadable(TemperatureSensor sensor, TemperatureReading reading) => new(
        reading,
        string.Empty,
        sensor.Availability switch
        {
            TemperatureAvailability.NeedsAdministrator => "Needs PC Pulse to run as administrator",
            TemperatureAvailability.NeedsDriver => "Needs the PawnIO driver, which isn't installed",
            _ => "No sensor PC Pulse can read",
        },
        reading.Note,
        Array.Empty<float>(),
        Array.Empty<float>());

    // What the page says under its sensors about the ones it can't show.
    private static string NoticeFor(string[] needAdministrator, bool needsDriver) =>
        needAdministrator.Length > 0
            ? $"{List(needAdministrator)} {(needAdministrator.Length == 1 ? "needs" : "need")} PC Pulse to run as administrator. Turn on {SettingName} in Settings."
            : needsDriver
                ? "The CPU's temperature needs the PawnIO driver, which isn't installed on this PC. It is a separate download from pawnio.eu."
                : string.Empty;

    private static int Whole(float celsius) => (int)Math.Round(celsius, MidpointRounding.AwayFromZero);

    /// <summary>Names as a sentence lists them: <c>CPU, Memory and Disk 0</c>.</summary>
    private static string List(string[] names) =>
        names.Length == 1 ? names[0] : string.Join(", ", names[..^1]) + " and " + names[^1];
}
