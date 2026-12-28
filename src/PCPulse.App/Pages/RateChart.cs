using PCPulse.Charts;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>
/// A page's graph of two transfer rates: both traces in one unit picked from the minute's
/// peak, on the scale a card's graph of them has, see <see cref="ChartScale.ForCard"/>.
/// </summary>
/// <param name="Series">The two traces in <paramref name="Unit"/>, oldest sample first.</param>
/// <param name="Axis">The scale both traces are drawn on.</param>
/// <param name="Unit">The unit, such as <c>Kbps</c> or <c>MB/s</c>.</param>
/// <param name="FirstPeak">The first trace's highest value of the minute, without its unit, such as <c>212</c>.</param>
/// <param name="SecondPeak">The second trace's.</param>
public sealed record RateChart(IReadOnlyList<IReadOnlyList<float>> Series, ChartAxis Axis, string Unit, string FirstPeak, string SecondPeak)
{
    /// <param name="first">The first line in bytes per second.</param>
    /// <param name="second">The second line in bytes per second.</param>
    public static RateChart From(IReadOnlyList<float> first, IReadOnlyList<float> second, SpeedUnit unit)
    {
        var (divisor, unitName) = MetricFormat.GetRateScale(unit, Math.Max(Peak(first), Peak(second)));
        var firstInUnit = Scale(first, divisor);
        var secondInUnit = Scale(second, divisor);
        var firstPeak = Peak(firstInUnit);
        var secondPeak = Peak(secondInUnit);
        var axis = ChartScale.ForCard(Math.Max(firstPeak, secondPeak), percent: false);
        return new(new[] { firstInUnit, secondInUnit }, axis, unitName, Dashboard.CardContent.Short(firstPeak), Dashboard.CardContent.Short(secondPeak));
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
