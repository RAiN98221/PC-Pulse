using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>One part of a whole, such as standby memory: its name, size and the text for its legend.</summary>
public sealed record CompositionPart(string Name, ulong Bytes, string Text);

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
    IReadOnlyList<CompositionPart> Composition,
    string CompositionDescription,
    string Committed,
    string CommittedNote,
    string Cached,
    string PagedPool,
    string NonPagedPool,
    string Speed,
    string SlotsUsed,
    string FormFactor,
    string HardwareReserved,
    string Description)
{
    /// <param name="usagePercent">Memory in use, 0 to 100.</param>
    /// <param name="modules">The installed memory modules, where the firmware describes them.</param>
    /// <param name="installed">The memory installed, in bytes; Windows can use a little less.</param>
    public static MemoryPageContent From(
        MemoryReadings memory,
        double usagePercent,
        IReadOnlyList<float> history,
        MemoryModules? modules,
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
        return new(
            PageText.Bytes(memory.Used),
            $"{CardText.Percent(usagePercent)} of {PageText.Bytes(memory.Total)}",
            PageText.Bytes(available),
            temperature,
            history,
            composition,
            string.Join(", ", composition.Select(static (part, i) => i == 0 ? part.Text : char.ToLowerInvariant(part.Text[0]) + part.Text[1..])),
            PageText.Bytes(memory.Committed),
            "of " + PageText.Bytes(memory.CommitLimit),
            PageText.Bytes(memory.Standby + memory.Modified),
            PageText.Bytes(memory.PagedPool),
            PageText.Bytes(memory.NonPagedPool),
            modules is { SpeedMegaTransfers: > 0 } timed ? PageText.Count(timed.SpeedMegaTransfers).Replace(",", string.Empty, StringComparison.Ordinal) + " MT/s" : CardContent.NoReading,
            modules is { SlotCount: > 0 } slots ? $"{slots.SlotsUsed} of {slots.SlotCount}" : CardContent.NoReading,
            string.IsNullOrEmpty(formFactor) ? CardContent.NoReading : formFactor,
            installed > memory.Total && memory.Total > 0 ? PageText.Bytes(installed - memory.Total) : CardContent.NoReading,
            $"Memory, {PageText.Bytes(memory.Used)} in use of {PageText.Bytes(memory.Total)}, {CardText.PercentDescription("usage", usagePercent, UsageLevels.ForPercent(usagePercent))}");
    }

    private static CompositionPart Part(string name, ulong bytes) => new(name, bytes, name + " " + PageText.Bytes(bytes));
}
