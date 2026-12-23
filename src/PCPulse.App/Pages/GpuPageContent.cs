using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>One of a GPU's engines: its name, its load now and over the last minute.</summary>
public sealed record EngineView(string Name, string Text, IReadOnlyList<float> History, ChartAxis Axis);

/// <summary>Everything the GPU page shows for one sample.</summary>
public sealed record GpuPageContent(
    string Name,
    string Utilization,
    TemperatureReading? Temperature,
    string DedicatedMemory,
    IReadOnlyList<float> History,
    IReadOnlyList<EngineView> Engines,
    BarRow Dedicated,
    BarRow Shared,
    string Description)
{
    /// <summary>The engines the page shows, in the order of <see cref="GpuStats.EngineTypes"/>.</summary>
    public static readonly IReadOnlyList<string> EngineNames = new[] { "3D", "Copy", "Video decode", "Video encode" };

    /// <summary>A PC without a graphics adapter Windows reports on.</summary>
    public static readonly GpuPageContent None = From("No GPU found", 0, Array.Empty<float>(), default, Array.Empty<GpuEngineUsage>(), Array.Empty<IReadOnlyList<float>>(), null);

    /// <param name="usagePercent">The adapter's utilization, 0 to 100.</param>
    /// <param name="engines">Each engine's load now, by its place in <see cref="EngineNames"/>.</param>
    /// <param name="engineHistories">Each engine's last minute, in the same order.</param>
    public static GpuPageContent From(
        string name,
        double usagePercent,
        IReadOnlyList<float> history,
        GpuMemoryInfo memory,
        IReadOnlyList<GpuEngineUsage> engines,
        IReadOnlyList<IReadOnlyList<float>> engineHistories,
        TemperatureReading? temperature)
    {
        var views = new EngineView[EngineNames.Count];
        for (var type = 0; type < views.Length; type++)
        {
            var now = engines.FirstOrDefault(engine => engine.Type == type).Percent;
            var minute = type < engineHistories.Count ? engineHistories[type] : Array.Empty<float>();
            var top = MetricFormat.GetSparklineMax(minute.Count > 0 ? minute.Max() : 0);
            views[type] = new(EngineNames[type], CardText.Percent(now), minute, new ChartAxis(top, top));
        }

        var dedicated = Memory("Dedicated GPU memory", memory.DedicatedUsed, memory.DedicatedTotal);
        return new(
            name,
            CardText.Percent(usagePercent),
            temperature,
            dedicated.Text,
            history,
            views,
            dedicated,
            Memory("Shared GPU memory", memory.SharedUsed, memory.SharedTotal),
            $"{name}, {CardText.PercentDescription("utilization", usagePercent, UsageLevels.ForPercent(usagePercent))}");
    }

    private static BarRow Memory(string name, ulong used, ulong total) =>
        total > 0
            ? new(name, Math.Clamp((double)used / total, 0, 1), PageText.BytesOf(used, total))
            : new(name, 0, CardContent.NoReading);
}
