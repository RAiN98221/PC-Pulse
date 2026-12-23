using PCPulse.Clock;

namespace PCPulse.Dashboard;

/// <summary>An opaque colour.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb FromHex(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}

/// <summary>
/// The colour of a temperature: one of three status colours, picked from the Progressive Day
/// palette that the timeline runs through. Its blue start while the device is normal, its
/// purple middle from the device's warning level, its red end from the device's limit. A
/// reading and its whole bar have that one colour.
/// </summary>
public static class TemperatureColor
{
    public static Rgb For(UsageLevel level, bool lightTheme)
    {
        var position = level switch
        {
            UsageLevel.Attention => 1,
            UsageLevel.Warning => 0.5,
            _ => 0,
        };
        var color = ProgressClock.ProgressColor(position, dark: !lightTheme);
        return new(color.R, color.G, color.B);
    }
}
