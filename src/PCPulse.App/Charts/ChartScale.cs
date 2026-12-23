using System.Globalization;

namespace PCPulse.Charts;

/// <summary>A chart's vertical axis: from 0 to <see cref="Max"/>, with a labelled grid line every <see cref="Step"/>.</summary>
public readonly record struct ChartAxis(double Max, double Step)
{
    /// <summary>Returns the value of each grid line, from 0 up to <see cref="Max"/>.</summary>
    public IReadOnlyList<double> Ticks()
    {
        var ticks = new List<double>();
        if (Step <= 0 || Max <= 0)
        {
            return ticks;
        }

        // Counted, not accumulated, so steps such as 2.5 don't drift.
        var count = (int)Math.Floor((Max / Step) + 1e-9);
        for (var i = 0; i <= count; i++)
        {
            ticks.Add(i * Step);
        }

        return ticks;
    }
}

/// <summary>Picks chart axes that read naturally, the way PowerToys' charts do (its <c>ChartScale</c>).</summary>
public static class ChartScale
{
    /// <summary>The lowest top of a percentage axis, so idle noise stays flat.</summary>
    public const double MinimumPercentPeak = 10;

    /// <summary>
    /// Rounds <paramref name="value"/> to 1, 2, 2.5, 5 or 10 times a power of ten: the nearest of
    /// them when <paramref name="round"/> is set, otherwise the next one up.
    /// </summary>
    public static double NiceNumber(double value, bool round)
    {
        if (!(value > 0) || double.IsInfinity(value))
        {
            return 1;
        }

        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
        var fraction = value / magnitude;
        var nice = round
            ? (fraction < 1.5 ? 1 : fraction < 2.25 ? 2 : fraction < 3.5 ? 2.5 : fraction < 7.5 ? 5 : 10)
            : (fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 2.5 ? 2.5 : fraction <= 5 ? 5 : 10);
        return nice * magnitude;
    }

    /// <summary>
    /// The axis of a dashboard card's minute chart: from 0 to just past the minute's peak in two
    /// or three steps. A percentage axis reaches at least 10 and at most 100.
    /// </summary>
    public static ChartAxis ForCard(double peak, bool percent)
    {
        if (!double.IsFinite(peak))
        {
            peak = 0;
        }

        peak = Math.Max(peak, percent ? MinimumPercentPeak : 1);
        var step = NiceNumber(peak / 2, round: true);
        var max = Math.Ceiling((peak / step) - 1e-9) * step;
        return percent && max > 100 ? new ChartAxis(100, 50) : new ChartAxis(max, step);
    }

    /// <summary>
    /// The axis of a page's large chart where the values have no fixed top, such as transfer
    /// rates: from 0 to just past <paramref name="peak"/> in about four steps.
    /// </summary>
    public static ChartAxis ForPage(double peak)
    {
        if (!double.IsFinite(peak) || peak <= 0)
        {
            peak = 1;
        }

        var step = NiceNumber(peak / 4, round: true);
        return new ChartAxis(Math.Ceiling((peak / step) - 1e-9) * step, step);
    }

    /// <summary>Formats an axis value in little room: at most two decimals, and thousands as K.</summary>
    public static string CompactNumber(double value) =>
        value >= 1000 ? Trim(value / 1000) + "K" : Trim(value);

    private static string Trim(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
}
