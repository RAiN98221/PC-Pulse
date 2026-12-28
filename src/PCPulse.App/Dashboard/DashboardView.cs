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
    Settings,
}

/// <summary>How the dashboard gets from one view to the next.</summary>
public enum ViewMove
{
    /// <summary>At once: nothing changes, or one page takes another's place.</summary>
    None,

    /// <summary>From the overview into a page.</summary>
    Open,

    /// <summary>From a page back to the overview.</summary>
    Back,
}

public static class DashboardViews
{
    /// <summary>Returns the move from one view to another: only the overview and a page have one between them.</summary>
    public static ViewMove Move(DashboardView from, DashboardView to) =>
        from == to ? ViewMove.None
        : from == DashboardView.Overview ? ViewMove.Open
        : to == DashboardView.Overview ? ViewMove.Back
        : ViewMove.None;

    /// <summary>
    /// Returns where a move starts from: a point of the dashboard as parts of its width and
    /// height, kept inside it. The middle of the dashboard if the point or the size is no use.
    /// </summary>
    public static (double X, double Y) MoveOrigin(double x, double y, double width, double height)
    {
        if (!(width > 0) || !(height > 0) || !double.IsFinite(x) || !double.IsFinite(y))
        {
            return (0.5, 0.5);
        }

        return (Math.Clamp(x / width, 0, 1), Math.Clamp(y / height, 0, 1));
    }

    /// <summary>Reads a view's name as the command line gives it, in any case; null if it names none.</summary>
    public static DashboardView? Parse(string? name) =>
        Enum.TryParse<DashboardView>(name, ignoreCase: true, out var view) && Enum.IsDefined(view) && !int.TryParse(name, out _)
            ? view
            : null;
}
