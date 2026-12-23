using System.Globalization;

namespace PCPulse.Pages;

/// <summary>The wording of the detail pages.</summary>
public static class PageText
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>A count with thousands separated, such as <c>6,761</c>.</summary>
    public static string Count(long count) => count.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>A size in binary units with two decimals, as Task Manager shows memory: <c>22.77 GB</c>, <c>703.91 MB</c>.</summary>
    public static string Bytes(ulong bytes)
    {
        var unit = UnitFor(bytes);
        return (bytes / Math.Pow(1024, unit)).ToString("0.00", CultureInfo.InvariantCulture) + " " + Units[unit];
    }

    /// <summary>An amount out of a total, in the total's unit: <c>1.96 / 11.8 GB</c>.</summary>
    public static string BytesOf(ulong used, ulong total)
    {
        var unit = UnitFor(total);
        var divisor = Math.Pow(1024, unit);
        return string.Format(CultureInfo.InvariantCulture, "{0:0.00} / {1:0.##} {2}", used / divisor, total / divisor, Units[unit]);
    }

    /// <summary>A time given in seconds, in milliseconds with one decimal: <c>0.2 ms</c>.</summary>
    public static string Milliseconds(double seconds) =>
        (double.IsFinite(seconds) ? Math.Max(0, seconds * 1000) : 0).ToString("0.0", CultureInfo.InvariantCulture) + " ms";

    /// <summary>A link speed given in bits per second, as Task Manager shows it: <c>1 Gbps</c>, <c>866.7 Mbps</c>.</summary>
    public static string LinkSpeed(double bitsPerSecond)
    {
        if (!(bitsPerSecond > 0) || double.IsInfinity(bitsPerSecond))
        {
            return "—";
        }

        string[] units = ["bps", "Kbps", "Mbps", "Gbps"];
        var unit = 0;
        while (bitsPerSecond >= 1000 && unit < units.Length - 1)
        {
            bitsPerSecond /= 1000;
            unit++;
        }

        return bitsPerSecond.ToString("0.#", CultureInfo.InvariantCulture) + " " + units[unit];
    }

    /// <summary>A share with one decimal, such as <c>3.1%</c>.</summary>
    public static string Share(double percent) =>
        (double.IsFinite(percent) ? Math.Clamp(percent, 0, 100) : 0).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    private static int UnitFor(ulong bytes)
    {
        var unit = 0;
        for (double value = bytes; value >= 1024 && unit < Units.Length - 1; value /= 1024)
        {
            unit++;
        }

        return unit;
    }
}
