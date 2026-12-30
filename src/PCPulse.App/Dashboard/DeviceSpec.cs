using System.Globalization;
using System.Text.RegularExpressions;
using PCPulse.Monitoring;
using PCPulse.Pages;

namespace PCPulse.Dashboard;

/// <summary>
/// What a card's device is, in the two lines beside its reading: its model, such as
/// <c>Intel Core i7-11700</c>, and a detail, such as <c>8 cores · 16 threads</c>. Either can be
/// empty where Windows doesn't say.
/// </summary>
public readonly partial record struct DeviceSpec(string Name, string Detail)
{
    private const double Gigabyte = 1024d * 1024 * 1024;

    // A graphics adapter with less dedicated memory than this works from shared memory.
    private const ulong SmallestDedicatedMemory = 512UL * 1024 * 1024;

    public static readonly DeviceSpec None = new(string.Empty, string.Empty);

    /// <summary>A processor: its model without the trimmings, and its cores and threads.</summary>
    /// <param name="cores">The number of cores; 0 if unknown.</param>
    public static DeviceSpec Cpu(string processorName, int cores, int threads) =>
        new(ProcessorModel(processorName), Join(Count(cores, "core"), Count(threads, "thread")));

    /// <summary>Memory: how much is installed and of which kind, then its speed and slots.</summary>
    /// <param name="installedBytes">The memory installed; 0 if unknown.</param>
    /// <param name="totalBytes">The memory Windows can use, shown where the installed amount is unknown.</param>
    public static DeviceSpec Memory(ulong installedBytes, ulong totalBytes, MemoryModules? modules)
    {
        var bytes = installedBytes > 0 ? installedBytes : totalBytes;
        var type = modules is { } described ? MemoryHardware.GetMemoryTypeName(described.MemoryType) : null;
        return new(
            bytes > 0 ? JoinWords(Size(bytes), type) : type ?? string.Empty,
            Join(
                modules is { SpeedMegaTransfers: > 0 } timed ? timed.SpeedMegaTransfers.ToString(CultureInfo.InvariantCulture) + " MHz" : null,
                modules is { SlotCount: > 0 } slots ? $"{slots.SlotsUsed} of {slots.SlotCount} slots" : null));
    }

    /// <summary>A graphics adapter: its name, and the memory it has of its own or else shares.</summary>
    public static DeviceSpec Gpu(string name, GpuMemoryInfo memory) =>
        new(
            name,
            HasDedicatedMemory(memory) ? Size(memory.DedicatedTotal) + " dedicated memory"
            : memory.SharedTotal > 0 ? Size(memory.SharedTotal) + " shared memory"
            : string.Empty);

    /// <summary>The memory a graphics adapter has in use, for the top of its card: <c>2.1 / 12.0 GB</c>; empty if unknown.</summary>
    public static string GpuMemoryInUse(GpuMemoryInfo memory) =>
        HasDedicatedMemory(memory) ? CardText.MemoryInUse(memory.DedicatedUsed, memory.DedicatedTotal)
        : memory.SharedTotal > 0 ? CardText.MemoryInUse(memory.SharedUsed, memory.SharedTotal)
        : string.Empty;

    /// <summary>A disk: its model, then its kind, such as <c>NVMe SSD</c>, and its size.</summary>
    public static DeviceSpec Disk(DiskDeviceInfo device)
    {
        var kind = device.IsSolidState switch { true => "SSD", false => "HDD", null => null };
        return new(device.Model ?? string.Empty, Join(JoinWords(device.BusName, kind), device.SizeBytes > 0 ? Size(device.SizeBytes) : null));
    }

    /// <summary>
    /// A disk on a card for two, where each has half the width: its volumes, such as <c>D: E:</c>,
    /// then its kind and size without the bus, such as <c>HDD 1.82 TB</c>.
    /// </summary>
    /// <param name="volumes">The disk's drive letters, or its name where it has none.</param>
    /// <param name="device">The device, or null until Windows has said what it is.</param>
    public static DeviceSpec Drive(string volumes, DiskDeviceInfo? device)
    {
        var kind = device?.IsSolidState switch { true => "SSD", false => "HDD", null => null };
        return new(volumes, JoinWords(kind, device is { SizeBytes: > 0 } sized ? Size(sized.SizeBytes) : null));
    }

    /// <summary>A disk in one line, for where its kind is said beside it: its model and its size, such as <c>WDC WD20EZAZ · 1.82 TB</c>.</summary>
    public static string DiskModel(DiskDeviceInfo device) =>
        Join(device.Model, device.SizeBytes > 0 ? Size(device.SizeBytes) : null);

    /// <summary>A network adapter: its name without the trimmings, then its kind and link speed.</summary>
    /// <param name="typeName">The kind of connection, such as <c>Ethernet</c>; null if unknown.</param>
    /// <param name="linkSpeed">The link speed in bits per second; 0 if unknown or not connected.</param>
    public static DeviceSpec Network(string adapterName, string? typeName, double linkSpeed) =>
        new(AdapterModel(adapterName), Join(typeName, linkSpeed > 0 ? PageText.LinkSpeed(linkSpeed) : null));

    /// <summary>
    /// A processor's name as people say it: <c>11th Gen Intel(R) Core(TM) i7-11700 @ 2.50GHz</c>
    /// is <c>Intel Core i7-11700</c>, and <c>AMD Ryzen 7 5800X 8-Core Processor</c> is <c>AMD Ryzen 7 5800X</c>.
    /// </summary>
    public static string ProcessorModel(string name)
    {
        name = Marks().Replace(name, string.Empty);
        name = SpeedSuffix().Replace(name, string.Empty);
        name = Generation().Replace(name, string.Empty);
        name = GraphicsSuffix().Replace(name, string.Empty);
        name = ProcessorSuffix().Replace(name, string.Empty);
        return Tidy(name);
    }

    /// <summary>
    /// A network adapter's name without the words every adapter has:
    /// <c>Realtek PCIe GbE Family Controller</c> is <c>Realtek PCIe GbE</c>.
    /// </summary>
    public static string AdapterModel(string name) =>
        Tidy(AdapterSuffix().Replace(Marks().Replace(name, string.Empty), string.Empty));

    /// <summary>A size in whole gigabytes, as memory and disks are sold: <c>64 GB</c>, <c>477 GB</c>; from 1,000 of them in terabytes: <c>1.82 TB</c>.</summary>
    public static string Size(ulong bytes)
    {
        var gigabytes = bytes / Gigabyte;
        return gigabytes >= 999.5 ? (gigabytes / 1024).ToString("0.00", CultureInfo.InvariantCulture) + " TB"
            : gigabytes >= 0.95 ? Math.Round(gigabytes, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " GB"
            : Math.Round(gigabytes * 1024, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " MB";
    }

    private static bool HasDedicatedMemory(GpuMemoryInfo memory) => memory.DedicatedTotal >= SmallestDedicatedMemory;

    private static string? Count(int count, string what) =>
        count <= 0 ? null : count.ToString(CultureInfo.InvariantCulture) + " " + what + (count == 1 ? string.Empty : "s");

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(static part => !string.IsNullOrEmpty(part)));

    private static string JoinWords(params string?[] parts) => string.Join(' ', parts.Where(static part => !string.IsNullOrEmpty(part)));

    private static string Tidy(string name) => string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    // (R), (TM) and (C).
    [GeneratedRegex(@"\((R|TM|C)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Marks();

    // "@ 2.50GHz" at the end.
    [GeneratedRegex(@"\s*@.*$", RegexOptions.CultureInvariant)]
    private static partial Regex SpeedSuffix();

    // "11th Gen" in front.
    [GeneratedRegex(@"^\s*\d+(st|nd|rd|th) Gen\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Generation();

    // "with Radeon Graphics" at the end.
    [GeneratedRegex(@"\s+w(ith)?/?\s+.*Graphics.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GraphicsSuffix();

    // "8-Core Processor", "Processor" or "CPU" at the end.
    [GeneratedRegex(@"(\s+\d+-Core)?(\s+(Processor|CPU))?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProcessorSuffix();

    // "Family Controller", "Controller", "Network Connection" or "Adapter" at the end, or before the "#2" of a second one.
    [GeneratedRegex(@"\s+(Family Controller|Controller|Network Connection|Network Adapter|Adapter)(?=(\s+#\d+)?\s*$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AdapterSuffix();
}
