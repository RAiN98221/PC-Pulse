namespace PCPulse.Dashboard;

/// <summary>What the dashboard is showing: the overview with its cards, or the page of one of them.</summary>
public enum DashboardView
{
    Overview,
    Cpu,
    Memory,
    Gpu,
    Disk,
    Network,
    Temperatures,
    Clock,
}

public static class DashboardViews
{
    /// <summary>Reads a view's name as the command line gives it, in any case; null if it names none.</summary>
    public static DashboardView? Parse(string? name) =>
        Enum.TryParse<DashboardView>(name, ignoreCase: true, out var view) && Enum.IsDefined(view) && !int.TryParse(name, out _)
            ? view
            : null;
}
