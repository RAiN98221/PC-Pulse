using System.Globalization;

namespace PCPulse.Pages;

/// <summary>The wording of the detail pages.</summary>
public static class PageText
{
    /// <summary>A count with thousands separated, such as <c>6,761</c>.</summary>
    public static string Count(long count) => count.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>A share with one decimal, such as <c>3.1%</c>.</summary>
    public static string Share(double percent) =>
        (double.IsFinite(percent) ? Math.Clamp(percent, 0, 100) : 0).ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
