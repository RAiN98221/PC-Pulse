using Windows.UI;

namespace PCPulse.Dashboard;

internal static class RgbExtensions
{
    public static Color ToColor(this Rgb color) => Color.FromArgb(255, color.R, color.G, color.B);
}
