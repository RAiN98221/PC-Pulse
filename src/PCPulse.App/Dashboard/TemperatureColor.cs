using PCPulse.Monitoring;

namespace PCPulse.Dashboard;

/// <summary>An opaque colour.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb FromHex(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    /// <summary>The colour <paramref name="amount"/> (0 to 1) of the way from this one to <paramref name="other"/>.</summary>
    public Rgb Mix(Rgb other, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return new(Channel(R, other.R, amount), Channel(G, other.G, amount), Channel(B, other.B, amount));
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    private static byte Channel(byte from, byte to, double amount) =>
        (byte)Math.Round(from + ((to - from) * amount), MidpointRounding.AwayFromZero);
}

/// <summary>
/// The colour of a temperature. It moves through four stops: cold at room temperature, good
/// at the device's usual working temperature, warning at its warning level and attention at
/// its limit.
/// </summary>
public static class TemperatureColor
{
    /// <summary>Where the cold colour is used in full, in °C.</summary>
    public const float RoomTemperature = 30;

    private static readonly Rgb[] Dark = [Rgb.FromHex(0x3DD6C6), Rgb.FromHex(0x6CCB5F), Rgb.FromHex(0xFCE100), Rgb.FromHex(0xFF99A4)];
    private static readonly Rgb[] Light = [Rgb.FromHex(0x038387), Rgb.FromHex(0x0F7B0F), Rgb.FromHex(0x9D5D00), Rgb.FromHex(0xC42B1C)];

    public static Rgb For(float celsius, TemperatureLimits limits, bool lightTheme)
    {
        var colors = lightTheme ? Light : Dark;
        ReadOnlySpan<float> stops = [RoomTemperature, limits.Usual, limits.Warning, limits.Critical];
        if (!(celsius > stops[0]))
        {
            return colors[0];
        }

        for (var i = 1; i < stops.Length; i++)
        {
            if (celsius <= stops[i])
            {
                var span = stops[i] - stops[i - 1];
                return span > 0 ? colors[i - 1].Mix(colors[i], (celsius - stops[i - 1]) / span) : colors[i];
            }
        }

        return colors[^1];
    }
}
