namespace PCPulse.Kiosk;

/// <summary>
/// Where the dashboard goes, from the command line: <c>--display &lt;id&gt;</c> names the display to
/// fill (a monitor hardware id, or "primary"), and <c>--windowed</c> keeps it in an ordinary window.
/// </summary>
public sealed record KioskOptions(string DisplayId, bool Windowed)
{
    /// <summary>The 7-inch HJ070NA panel. The settings window will replace this default.</summary>
    public const string DefaultDisplayId = "HJP7000";

    public static KioskOptions Parse(IReadOnlyList<string> args)
    {
        var displayId = DefaultDisplayId;
        var windowed = false;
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
        }

        return new KioskOptions(displayId, windowed);
    }
}
