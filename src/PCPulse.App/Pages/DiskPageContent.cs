using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>A volume on a disk: its name, how full it is (0 to 1) and at what level, and its free space as text.</summary>
public sealed record VolumeRow(string Name, double Bar, CapacityLevel Level, string Text)
{
    public static VolumeRow From(VolumeInfo volume) => new(
        volume.Name,
        Math.Clamp(volume.UsedPercent / 100, 0, 1),
        volume.Level,
        $"{MetricFormat.FormatBytes(volume.FreeBytes)} free of {MetricFormat.FormatBytes(volume.TotalBytes)}");

    public static IReadOnlyList<VolumeRow> FromAll(IReadOnlyList<VolumeInfo> volumes) => volumes.Select(static volume => From(volume)).ToArray();
}

/// <summary>
/// A disk as the Disk page describes it beside the graph: the page's own, and under it the
/// PC's other disks, which are in use too.
/// </summary>
/// <param name="Name">The disk as the dashboard names it, such as <c>Disk 0 (D: E:)</c>.</param>
/// <param name="Type">What kind of disk it is, such as <c>HDD (SATA)</c>; empty until known.</param>
/// <param name="Model">Its model and size, such as <c>WDC WD20EZAZ · 1.82 TB</c>; empty until known.</param>
/// <param name="Activity">What it is doing now, for a disk that is not the page's own; empty for the page's own, whose figures head the page.</param>
public sealed record DiskSummary(string Name, string Type, string Model, string Activity, IReadOnlyList<VolumeRow> Volumes)
{
    /// <summary>The most other disks the page has room for under its own.</summary>
    public const int MostOthers = 2;

    /// <summary>What stands between the parts of <see cref="Activity"/>.</summary>
    public const string Separator = " · ";

    /// <summary>A disk that is not the page's own, with what it is doing now.</summary>
    /// <param name="activePercent">The share of time the disk was busy, 0 to 100.</param>
    /// <param name="read">The read rate in bytes per second.</param>
    /// <param name="written">The write rate in bytes per second.</param>
    public static DiskSummary Other(string name, string? type, string? model, double activePercent, float read, float written, IReadOnlyList<VolumeInfo> volumes) => new(
        name,
        type ?? string.Empty,
        model ?? string.Empty,
        $"Active {CardText.Percent(activePercent)}{Separator}Read {MetricFormat.FormatRate(read, SpeedUnit.BytesPerSecond)}{Separator}Write {MetricFormat.FormatRate(written, SpeedUnit.BytesPerSecond)}",
        VolumeRow.FromAll(volumes));

    /// <summary>What a screen reader says for the disk.</summary>
    public string Description => string.Join(", ", new[] { Name, Type, Model, Activity }.Where(static part => part.Length > 0));
}

/// <summary>Everything the Disk page shows for one sample.</summary>
/// <param name="Model">The disk's model and size; empty until known.</param>
/// <param name="OtherDisks">The PC's other disks, described under this one.</param>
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
    string Description,
    string Model,
    IReadOnlyList<DiskSummary> OtherDisks)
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
    /// <param name="model">The disk's model and size, see <see cref="DeviceSpec.DiskModel"/>, if known.</param>
    /// <param name="otherDisks">The PC's other disks, described under this one; the first <see cref="DiskSummary.MostOthers"/> are shown.</param>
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
        TemperatureReading? temperature,
        string? model = null,
        IReadOnlyList<DiskSummary>? otherDisks = null)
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
            VolumeRow.FromAll(volumes),
            diskCount > 1,
            $"{name}, {CardText.PercentDescription("active time", activePercent, UsageLevels.ForPercent(activePercent))}, reading {readText}, writing {writeText}",
            model ?? string.Empty,
            (otherDisks ?? Array.Empty<DiskSummary>()).Take(DiskSummary.MostOthers).ToArray());
    }
}
