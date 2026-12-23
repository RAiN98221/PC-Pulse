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
/// ordinary window, and <c>--theme light|dark</c> picks its colours.
/// </summary>
public sealed record KioskOptions(string DisplayId, bool Windowed, AppTheme Theme = AppTheme.System)
{
    /// <summary>The 7-inch HJ070NA panel. The settings window will replace this default.</summary>
    public const string DefaultDisplayId = "HJP7000";

    public static KioskOptions Parse(IReadOnlyList<string> args)
    {
        var displayId = DefaultDisplayId;
        var windowed = false;
        var theme = AppTheme.System;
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
        }

        return new KioskOptions(displayId, windowed, theme);
    }
}
