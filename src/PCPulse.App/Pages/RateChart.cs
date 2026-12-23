using PCPulse.Charts;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>
/// A page's chart of two transfer rates: both lines in one unit picked from the minute's
/// peak, on an axis from 0 to just past that peak.
/// </summary>
/// <param name="Series">The two lines in <paramref name="Unit"/>, oldest sample first.</param>
/// <param name="Unit">The unit, such as <c>Kbps</c> or <c>MB/s</c>.</param>
/// <param name="MaxLabel">The top of the axis, such as <c>500</c>.</param>
public sealed record RateChart(IReadOnlyList<IReadOnlyList<float>> Series, ChartAxis Axis, string Unit, string MaxLabel)
{
    /// <param name="first">The first line in bytes per second.</param>
    /// <param name="second">The second line in bytes per second.</param>
    public static RateChart From(IReadOnlyList<float> first, IReadOnlyList<float> second, SpeedUnit unit)
    {
        var (divisor, unitName) = MetricFormat.GetRateScale(unit, Math.Max(Peak(first), Peak(second)));
        var firstInUnit = Scale(first, divisor);
        var secondInUnit = Scale(second, divisor);
        var axis = ChartScale.ForPage(Math.Max(Peak(firstInUnit), Peak(secondInUnit)));
        return new(new[] { firstInUnit, secondInUnit }, axis, unitName, ChartScale.CompactNumber(axis.Max));
    }

    private static float Peak(IReadOnlyList<float> samples)
    {
        var peak = 0f;
        foreach (var sample in samples)
        {
            if (float.IsFinite(sample))
            {
                peak = Math.Max(peak, sample);
            }
        }

        return peak;
    }

    private static float[] Scale(IReadOnlyList<float> samples, float divisor)
    {
        var scaled = new float[samples.Count];
        for (var i = 0; i < scaled.Length; i++)
        {
            scaled[i] = samples[i] / divisor;
        }

        return scaled;
    }
}
