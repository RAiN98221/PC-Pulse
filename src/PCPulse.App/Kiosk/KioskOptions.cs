using PCPulse.Dashboard;

namespace PCPulse.Kiosk;

/// <summary>The colours the dashboard uses.</summary>
public enum AppTheme
{
    /// <summary>Follow Windows.</summary>
    System,
    Light,
    Dark,
}

/// <summary>
/// Where the dashboard goes and how it looks, from the command line: <c>--display &lt;id&gt;</c> names
/// the display to fill (a monitor hardware id, or "primary"), <c>--windowed</c> keeps it in an
/// ordinary window, <c>--theme light|dark</c> picks its colours, and <c>--page cpu</c> (or
/// another card's name) opens it on that card's page.
/// </summary>
public sealed record KioskOptions(string DisplayId, bool Windowed, AppTheme Theme = AppTheme.System, DashboardView StartView = DashboardView.Overview)
{
    /// <summary>The 7-inch HJ070NA panel. The settings window will replace this default.</summary>
    public const string DefaultDisplayId = "HJP7000";

    public static KioskOptions Parse(IReadOnlyList<string> args)
    {
        var displayId = DefaultDisplayId;
        var windowed = false;
        var theme = AppTheme.System;
        var view = DashboardView.Overview;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].Equals("--windowed", StringComparison.OrdinalIgnoreCase))
            {
                windowed = true;
            }
            else if (args[i].Equals("--display", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                displayId = args[++i];
            }
            else if (args[i].Equals("--theme", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && Enum.TryParse<AppTheme>(args[i + 1], ignoreCase: true, out var named) && Enum.IsDefined(named))
            {
                theme = named;
                i++;
            }
            else if (args[i].Equals("--page", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && DashboardViews.Parse(args[i + 1]) is { } page)
            {
                view = page;
                i++;
            }
        }

        return new KioskOptions(displayId, windowed, theme, view);
    }
}
