using PCPulse.Dashboard;

using PCPulse.Settings;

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
    /// <summary>The 7-inch HJ070NA panel, which the dashboard fills until the settings name another display.</summary>
    public const string DefaultDisplayId = "HJP7000";

    /// <summary>Gets whether the command line named the display; it then wins over the settings for this run.</summary>
    public bool DisplayGiven { get; init; }

    /// <summary>Gets whether the command line named the theme; it then wins over the settings for this run.</summary>
    public bool ThemeGiven { get; init; }

    /// <summary>Gets whether the settings open at the start (<c>--open-settings</c>); for trying them out.</summary>
    public bool OpenSettings { get; init; }

    /// <summary>
    /// Gets the section the settings open on (<c>--settings-section alarms</c>, or <c>clocks</c>,
    /// <c>appearance</c>, <c>dashboard</c>); the schedule if none is named.
    /// </summary>
    public SettingsSection SettingsSection { get; init; }

    /// <summary>The display to fill: the command line's, or else the one in the settings, or else the default.</summary>
    public string DisplayFor(string? saved) => DisplayGiven || string.IsNullOrWhiteSpace(saved) ? DisplayId : saved;

    /// <summary>The theme to use: the command line's, or else the one in the settings.</summary>
    public AppTheme ThemeFor(AppTheme saved) => ThemeGiven ? Theme : saved;

    public static KioskOptions Parse(IReadOnlyList<string> args)
    {
        var displayId = DefaultDisplayId;
        var windowed = false;
        var theme = AppTheme.System;
        var view = DashboardView.Overview;
        var displayGiven = false;
        var themeGiven = false;
        var section = SettingsSection.Schedule;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i].Equals("--windowed", StringComparison.OrdinalIgnoreCase))
            {
                windowed = true;
            }
            else if (args[i].Equals("--display", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                displayId = args[++i];
                displayGiven = true;
            }
            else if (args[i].Equals("--theme", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && Enum.TryParse<AppTheme>(args[i + 1], ignoreCase: true, out var named) && Enum.IsDefined(named))
            {
                theme = named;
                themeGiven = true;
                i++;
            }
            else if (args[i].Equals("--page", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && DashboardViews.Parse(args[i + 1]) is { } page)
            {
                view = page;
                i++;
            }
            else if (args[i].Equals("--settings-section", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count
                && SettingsSections.Parse(args[i + 1]) is { } chosen)
            {
                section = chosen;
                i++;
            }
        }

        return new KioskOptions(displayId, windowed, theme, view)
        {
            DisplayGiven = displayGiven,
            ThemeGiven = themeGiven,
            OpenSettings = args.Contains("--open-settings", StringComparer.OrdinalIgnoreCase),
            SettingsSection = section,
        };
    }
}
