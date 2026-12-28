using System.Globalization;
using System.Text.RegularExpressions;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>One part of a whole, such as standby memory: its name, its size in bytes and as text, and both together for a screen reader.</summary>
public sealed record CompositionPart(string Name, ulong Bytes, string Amount, string Text);

/// <summary>One memory slot in the page's Modules list.</summary>
/// <param name="Slot">The slot, such as <c>Channel A · DIMM 0</c>.</param>
/// <param name="Size">The module's size and speed, such as <c>16 GB · 2667 MT/s</c>, or <c>Empty</c>.</param>
/// <param name="Maker">Who made the module and its part number; empty where the firmware names neither.</param>
/// <param name="IsInstalled">Whether there is a module in the slot.</param>
public sealed record ModuleRow(string Slot, string Size, string Maker, bool IsInstalled)
{
    /// <summary>What a screen reader says for the row.</summary>
    public string Description => string.Join(", ", new[] { Slot, Size, Maker }.Where(static part => part.Length > 0));
}

/// <summary>The figures PC Pulse reads from Windows for the memory page.</summary>
public readonly record struct MemoryReadings(
    ulong Total,
    ulong Used,
    ulong InUse,
    ulong Modified,
    ulong Standby,
    ulong Free,
    ulong Committed,
    ulong CommitLimit,
    ulong PagedPool,
    ulong NonPagedPool);

/// <summary>Everything the Memory page shows for one sample.</summary>
public sealed record MemoryPageContent(
    string InUse,
    string InUseNote,
    string Available,
    TemperatureReading? Temperature,
    IReadOnlyList<float> History,
    string Stats,
    ulong Total,
    IReadOnlyList<CompositionPart> Composition,
    string CompositionDescription,
    string Committed,
    string CommittedNote,
    string Cached,
    string PagedPool,
    string NonPagedPool,
    string ModulesSummary,
    IReadOnlyList<ModuleRow> Modules,
    string ModulesNote,
    string HardwareReserved,
    string Description)
{
    /// <summary>How many slots the Modules list has room for with both lines of each.</summary>
    public const int FullRows = 4;

    /// <summary>How many slots it lists at most, on one line each.</summary>
    public const int MostRows = 8;

    // What firmware writes where it has nothing to say.
    private static readonly string[] Placeholders =
        ["unknown", "undefined", "not specified", "none", "n/a", "no dimm", "empty", "default string", "to be filled by o.e.m."];

    /// <summary>Gets whether there are more slots than fit with two lines each; they are then listed on one.</summary>
    public bool ModulesAreCompact => Modules.Count > FullRows;

    /// <param name="usagePercent">Memory in use, 0 to 100.</param>
    /// <param name="modules">The installed memory modules, where the firmware describes them.</param>
    /// <param name="devices">Every memory slot, as <see cref="MemoryHardware.Devices"/> lists them.</param>
    /// <param name="installed">The memory installed, in bytes; Windows can use a little less.</param>
    public static MemoryPageContent From(
        MemoryReadings memory,
        double usagePercent,
        IReadOnlyList<float> history,
        MemoryModules? modules,
        IReadOnlyList<MemoryModule> devices,
        ulong installed,
        TemperatureReading? temperature)
    {
        CompositionPart[] composition =
        [
            Part("In use", memory.InUse),
            Part("Modified", memory.Modified),
            Part("Standby", memory.Standby),
            Part("Free", memory.Free),
        ];
        var available = memory.Total > memory.Used ? memory.Total - memory.Used : 0;
        var formFactor = modules is { } described ? MemoryHardware.GetFormFactorName(described.FormFactor) : null;
        var kind = modules is { } typed ? MemoryHardware.GetMemoryTypeName(typed.MemoryType) : null;

        // Every slot where they fit; on a board with more, only the ones with a module in them.
        var listed = devices.Count <= FullRows ? devices : devices.Where(static device => device.IsInstalled).ToArray();
        var rows = listed.Take(MostRows).Select(device => Row(device, devices)).ToArray();
        string?[] summary =
        [
            modules is { SlotCount: > 0 } slots ? $"{slots.SlotsUsed} of {slots.SlotCount} slots" : null,
            string.Join(" ", new[] { kind, formFactor }.Where(static part => !string.IsNullOrEmpty(part))),
            listed.Count > MostRows ? $"{listed.Count - MostRows} more not shown" : null,
        ];
        return new(
            PageText.Bytes(memory.Used),
            $"{CardText.Percent(usagePercent)} of {PageText.Bytes(memory.Total)}",
            PageText.Bytes(available),
            temperature,
            history,
            CardText.PercentStats(history),
            memory.Total,
            composition,
            string.Join(", ", composition.Select(static (part, i) => i == 0 ? part.Text : char.ToLowerInvariant(part.Text[0]) + part.Text[1..])),
            PageText.Bytes(memory.Committed),
            "of " + PageText.Bytes(memory.CommitLimit),
            PageText.Bytes(memory.Standby + memory.Modified),
            PageText.Bytes(memory.PagedPool),
            PageText.Bytes(memory.NonPagedPool),
            string.Join(" · ", summary.Where(static part => !string.IsNullOrEmpty(part))),
            rows,
            rows.Length == 0 ? "This PC's firmware does not describe its memory modules." : string.Empty,
            installed > memory.Total && memory.Total > 0 ? PageText.Bytes(installed - memory.Total) : CardContent.NoReading,
            $"Memory, {PageText.Bytes(memory.Used)} in use of {PageText.Bytes(memory.Total)}, {CardText.PercentDescription("usage", usagePercent, UsageLevels.ForPercent(usagePercent))}");
    }

    private static CompositionPart Part(string name, ulong bytes) => new(name, bytes, PageText.Bytes(bytes), name + " " + PageText.Bytes(bytes));

    private static ModuleRow Row(MemoryModule device, IReadOnlyList<MemoryModule> all)
    {
        var slot = SlotName(device.Locator);
        if (slot.Length == 0)
        {
            slot = "Slot " + (IndexOf(all, device) + 1).ToString(CultureInfo.InvariantCulture);
        }

        if (!device.IsInstalled)
        {
            return new(slot, "Empty", string.Empty, false);
        }

        var size = ModuleSize(device.SizeBytes);
        if (device.SpeedMegaTransfers > 0)
        {
            size += " · " + device.SpeedMegaTransfers.ToString(CultureInfo.InvariantCulture) + " MT/s";
        }

        var maker = string.Join(" · ", new[] { Named(device.Manufacturer), Named(device.PartNumber) }.Where(static part => part.Length > 0));
        return new(slot, size, maker, true);
    }

    private static int IndexOf(IReadOnlyList<MemoryModule> all, MemoryModule device)
    {
        for (var i = 0; i < all.Count; i++)
        {
            if (ReferenceEquals(all[i], device))
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>
    /// A slot's name made readable: <c>Controller0-ChannelA-DIMM0</c> is <c>Channel A · DIMM 0</c>
    /// and <c>DIMM_A1</c> is <c>DIMM A1</c>. Empty where the firmware gives no name.
    /// </summary>
    public static string SlotName(string locator)
    {
        var name = Regex.Replace(locator.Trim(), @"^Controller\d+[-_ ]+", string.Empty, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var parts = name.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static part =>
            {
                part = part.Replace('_', ' ');
                part = Regex.Replace(part, @"(?<=[a-z])(?=[A-Z])", " ", RegexOptions.CultureInvariant);       // ChannelA
                return Regex.Replace(part, @"(?<=[A-Za-z]{2})(?=\d)", " ", RegexOptions.CultureInvariant);     // DIMM0, not A1
            });
        return string.Join(" · ", parts);
    }

    /// <summary>A module's size as it is sold: <c>16 GB</c>, <c>512 MB</c>, <c>1.5 GB</c>.</summary>
    public static string ModuleSize(ulong bytes)
    {
        const double Gigabyte = 1024d * 1024 * 1024;
        return bytes >= Gigabyte
            ? (bytes / Gigabyte).ToString("0.#", CultureInfo.InvariantCulture) + " GB"
            : (bytes / (1024d * 1024)).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
    }

    // What the firmware says, unless it is only a placeholder.
    private static string Named(string value)
    {
        var text = value.Trim();
        return text.Length == 0 || text.All(static c => c is '0' or ' ') || Placeholders.Contains(text, StringComparer.OrdinalIgnoreCase)
            ? string.Empty
            : text;
    }
}
