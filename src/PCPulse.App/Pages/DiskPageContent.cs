using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>A volume on a disk: its name, how full it is (0 to 1) and at what level, and its free space as text.</summary>
public sealed record VolumeRow(string Name, double Bar, CapacityLevel Level, string Text);

/// <summary>Everything the Disk page shows for one sample.</summary>
public sealed record DiskPageContent(
    string Name,
    string ActiveTime,
    string ResponseTime,
    string Read,
    string Write,
    TemperatureReading? Temperature,
    RateChart Chart,
    string Stats,
    string Type,
    IReadOnlyList<VolumeRow> Volumes,
    bool HasOtherDisks,
    string Description)
{
    /// <summary>A PC without a disk Windows reports on.</summary>
    public static readonly DiskPageContent None = From("No disk found", 0, 0, 0, 0, Array.Empty<float>(), Array.Empty<float>(), null, Array.Empty<VolumeInfo>(), 1, null);

    /// <param name="name">The disk as the dashboard names it, such as <c>Disk 1 (C:)</c>.</param>
    /// <param name="activePercent">The share of time the disk was busy, 0 to 100.</param>
    /// <param name="responseSeconds">The average time a transfer took, in seconds.</param>
    /// <param name="read">The read rate in bytes per second.</param>
    /// <param name="written">The write rate in bytes per second.</param>
    /// <param name="type">What kind of disk it is, such as <c>SSD (NVMe)</c>, if known.</param>
    /// <param name="diskCount">How many disks the PC has; with one, there is nothing to step through.</param>
    public static DiskPageContent From(
        string name,
        double activePercent,
        double responseSeconds,
        float read,
        float written,
        IReadOnlyList<float> readHistory,
        IReadOnlyList<float> writeHistory,
        string? type,
        IReadOnlyList<VolumeInfo> volumes,
        int diskCount,
        TemperatureReading? temperature)
    {
        var readText = MetricFormat.FormatRate(read, SpeedUnit.BytesPerSecond);
        var writeText = MetricFormat.FormatRate(written, SpeedUnit.BytesPerSecond);
        var chart = RateChart.From(readHistory, writeHistory, SpeedUnit.BytesPerSecond);
        return new(
            name,
            CardText.Percent(activePercent),
            PageText.Milliseconds(responseSeconds),
            readText,
            writeText,
            temperature,
            chart,
            $"Peak read {chart.FirstPeak} · write {chart.SecondPeak}",
            type ?? string.Empty,
            volumes.Select(static volume => new VolumeRow(
                volume.Name,
                Math.Clamp(volume.UsedPercent / 100, 0, 1),
                volume.Level,
                $"{MetricFormat.FormatBytes(volume.FreeBytes)} free of {MetricFormat.FormatBytes(volume.TotalBytes)}")).ToArray(),
            diskCount > 1,
            $"{name}, {CardText.PercentDescription("active time", activePercent, UsageLevels.ForPercent(activePercent))}, reading {readText}, writing {writeText}");
    }
}
