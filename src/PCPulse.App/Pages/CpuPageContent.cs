using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>A row of a list with a bar: a name, how full the bar is (0 to 1) and the value as text.</summary>
public sealed record BarRow(string Name, double Bar, string Text);

/// <summary>Everything the CPU page shows for one sample.</summary>
public sealed record CpuPageContent(
    string Processor,
    string Utilization,
    string Speed,
    TemperatureReading? Temperature,
    IReadOnlyList<float> History,
    string Stats,
    IReadOnlyList<float> Cores,
    string Processes,
    string Threads,
    string Handles,
    string UpTime,
    string BaseSpeed,
    string LogicalProcessors,
    IReadOnlyList<BarRow> TopProcesses,
    string Description)
{
    /// <summary>How many of the busiest processes the page lists.</summary>
    public const int ProcessRows = 5;

    /// <param name="usagePercent">Utilization of all processors, 0 to 100.</param>
    /// <param name="speed">The current speed in MHz.</param>
    /// <param name="baseSpeed">The rated speed in MHz.</param>
    /// <param name="cores">Each logical processor's utilization in percent.</param>
    public static CpuPageContent From(
        string processor,
        double usagePercent,
        double speed,
        double baseSpeed,
        uint processes,
        uint threads,
        uint handles,
        TimeSpan upTime,
        int logicalProcessors,
        IReadOnlyList<float> history,
        IReadOnlyList<float> cores,
        IReadOnlyList<ProcessUsage> topProcesses,
        TemperatureReading? temperature)
    {
        var utilization = CardText.Percent(usagePercent);
        var speedText = CardText.Speed(speed);
        return new(
            processor,
            utilization,
            Or(speedText),
            temperature,
            history,
            CardText.PercentStats(history),
            cores,
            PageText.Count(processes),
            PageText.Count(threads),
            PageText.Count(handles),
            MetricFormat.FormatUptime(upTime),
            Or(CardText.Speed(baseSpeed)),
            PageText.Count(logicalProcessors),
            topProcesses.Take(ProcessRows).Select(static process => new BarRow(process.Name, Math.Clamp(process.Percent / 100, 0, 1), PageText.Share(process.Percent))).ToArray(),
            $"CPU, {CardText.PercentDescription("utilization", usagePercent, UsageLevels.ForPercent(usagePercent))}"
                + (speedText.Length > 0 ? ", " + speedText : string.Empty));
    }

    private static string Or(string text) => text.Length > 0 ? text : CardContent.NoReading;
}
