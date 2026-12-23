using PCPulse.Clock;

namespace PCPulse.Dashboard;

/// <summary>An opaque colour.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb FromHex(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// The colour of a temperature: one of three status colours. Blue while the device is normal
/// and red from the device's limit, the start and the end of the Progressive Day palette that
/// the timeline runs through; yellow from the device's warning level. A reading and its whole
/// bar have that one colour.
/// </summary>
public static class TemperatureColor
{
    // Yellow on the dark card; a darker amber on the light one, where yellow would not show.
    private static readonly Rgb WarningOnDark = new(252, 225, 0);
    private static readonly Rgb WarningOnLight = new(191, 135, 0);

    public static Rgb For(UsageLevel level, bool lightTheme)
    {
        if (level == UsageLevel.Warning)
        {
            return lightTheme ? WarningOnLight : WarningOnDark;
        }

        var color = ProgressClock.ProgressColor(level == UsageLevel.Attention ? 1 : 0, dark: !lightTheme);
        return new(color.R, color.G, color.B);
    }
}
