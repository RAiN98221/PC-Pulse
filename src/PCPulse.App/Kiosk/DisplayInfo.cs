namespace PCPulse.Kiosk;

/// <summary>
/// A display attached to the PC. <paramref name="HardwareId"/> is the monitor's model id from its
/// EDID, such as HJP7000; unlike \\.\DISPLAYn it stays the same when displays are plugged in or out.
/// Bounds are in physical pixels of the virtual desktop.
/// </summary>
public sealed record DisplayInfo(nint Handle, string HardwareId, int X, int Y, int Width, int Height, bool IsPrimary)
{
    /// <summary>The word that stands for the primary display in place of a hardware id.</summary>
    public const string Primary = "primary";

    /// <summary>
    /// Reads the hardware id out of a monitor device id: the part after DISPLAY or MONITOR in
    /// \\?\DISPLAY#HJP7000#…, MONITOR\HJP7000\… or DISPLAY\HJP7000\…. Empty if there is none.
    /// </summary>
    public static string ParseHardwareId(string deviceId)
    {
        var parts = deviceId.Split(['#', '\\'], StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i].Equals("DISPLAY", StringComparison.OrdinalIgnoreCase)
                || parts[i].Equals("MONITOR", StringComparison.OrdinalIgnoreCase))
            {
                return parts[i + 1].ToUpperInvariant();
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// The display PC Pulse should fill, or null while that display isn't attached. Of two monitors
    /// of one model, which share an id, it is the main display if one of them is that, or else the first.
    /// </summary>
    public static DisplayInfo? Find(IReadOnlyList<DisplayInfo> displays, string wantedId)
    {
        if (wantedId.Equals(Primary, StringComparison.OrdinalIgnoreCase))
        {
            return displays.FirstOrDefault(static d => d.IsPrimary);
        }

        return wantedId.Length == 0
            ? null
            : displays.Where(d => d.HardwareId.Equals(wantedId, StringComparison.OrdinalIgnoreCase)).OrderByDescending(static d => d.IsPrimary).FirstOrDefault();
    }
}
