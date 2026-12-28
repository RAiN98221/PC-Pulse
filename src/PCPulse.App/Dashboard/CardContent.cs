using System.Globalization;
using PCPulse.Charts;
using PCPulse.Monitoring;

namespace PCPulse.Dashboard;

/// <summary>Everything a dashboard card shows for one sample.</summary>
/// <param name="Reading">The large value, such as <c>27%</c>.</param>
/// <param name="Detail">The detail at the top right, such as <c>4.41 GHz</c>.</param>
/// <param name="Series">The chart's lines, oldest sample first, in the unit of <paramref name="Axis"/>.</param>
/// <param name="Axis">The chart's scale.</param>
/// <param name="Span">What the chart covers, such as <c>Last 60 s</c>.</param>
/// <param name="Stats">The minute's statistics, such as <c>Avg 24% · Peak 54%</c>.</param>
/// <param name="Level">Whether the reading has been high for the last few seconds; the card blinks while it has.</param>
/// <param name="Description">What a screen reader says for the card.</param>
public sealed record CardContent(
    string Reading,
    string Detail,
    IReadOnlyList<IReadOnlyList<float>> Series,
    ChartAxis Axis,
    string Span,
    string Stats,
    UsageLevel Level,
    string Description)
{
    /// <summary>Gets what the card's device is, shown beside the reading.</summary>
    public DeviceSpec Spec { get; init; } = DeviceSpec.None;

    /// <summary>
    /// Gets whether <see cref="Detail"/> is a name, such as a graphics adapter's, and not a
    /// reading: a name is shown as it is written, figures included.
    /// </summary>
    public bool DetailIsName { get; init; }

    /// <summary>Gets whether there is a reading; without one the card's digits stay unlit.</summary>
    public bool HasReading => Reading != NoReading;

    public const string LastMinute = "Last 60 s";

    /// <summary>Shown where there is nothing to read, such as a PC without a GPU.</summary>
    public const string NoReading = "—";

    /// <summary>A card for a percentage: the reading, and the last minute with its average and peak.</summary>
    public static CardContent Percent(string name, double percent, string detail, IReadOnlyList<float> history)
    {
        var level = UsageLevels.ForLastSeconds(history);
        return new CardContent(
            CardText.Percent(percent),
            detail,
            new[] { history },
            ChartScale.ForCard(Peak(history), percent: true),
            LastMinute,
            CardText.PercentStats(history),
            level,
            CardText.PercentDescription(name, percent, level));
    }

    /// <summary>
    /// A card for a pair of transfer rates in bytes per second, such as a network adapter's:
    /// receiving is the reading and the first line, sending the detail and the second line.
    /// The chart uses one unit for both, picked from the minute's peak.
    /// </summary>
    /// <param name="linkBitsPerSecond">The link's speed, for the blink: the card blinks while the last few seconds used most of it. Zero if unknown.</param>
    public static CardContent Rates(
        string name,
        double receivedPerSecond,
        double sentPerSecond,
        IReadOnlyList<float> received,
        IReadOnlyList<float> sent,
        double linkBitsPerSecond,
        SpeedUnit unit = SpeedUnit.BitsPerSecond)
    {
        var (divisor, unitName) = MetricFormat.GetRateScale(unit, Math.Max(Peak(received), Peak(sent)));
        var receivedInUnit = Scale(received, divisor);
        var sentInUnit = Scale(sent, divisor);
        var receivedText = MetricFormat.FormatRate((float)receivedPerSecond, unit);
        var sentText = MetricFormat.FormatRate((float)sentPerSecond, unit);
        var level = linkBitsPerSecond > 0 ? UsageLevels.ForLastSeconds(LinkUse(received, sent, linkBitsPerSecond)) : UsageLevel.Normal;
        return new CardContent(
            "↓ " + receivedText,
            "↑ " + sentText,
            new[] { receivedInUnit, sentInUnit },
            ChartScale.ForCard(Math.Max(Peak(receivedInUnit), Peak(sentInUnit)), percent: false),
            LastMinute + " · " + unitName,
            $"Peak ↓ {Short(Peak(receivedInUnit))} · ↑ {Short(Peak(sentInUnit))}",
            level,
            $"{name}, receiving {receivedText}, sending {sentText}" + (level == UsageLevel.Normal ? string.Empty : ", high"));
    }

    /// <summary>A card with nothing to measure: no reading, an empty chart.</summary>
    public static CardContent Unavailable(string name, string detail) =>
        new(NoReading, detail, Array.Empty<IReadOnlyList<float>>(), ChartScale.ForCard(0, percent: true), LastMinute, string.Empty, UsageLevel.Normal, name + ", " + detail);

    // How much of the link each sample used, in percent, both directions together.
    private static float[] LinkUse(IReadOnlyList<float> received, IReadOnlyList<float> sent, double linkBitsPerSecond)
    {
        var use = new float[Math.Min(received.Count, sent.Count)];
        for (int i = 0, r = received.Count - use.Length, s = sent.Count - use.Length; i < use.Length; i++)
        {
            use[i] = (float)Math.Min(100, 800.0 * (received[r + i] + sent[s + i]) / linkBitsPerSecond);
        }

        return use;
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

    /// <summary>A rate without its unit: one decimal below 10, whole from there.</summary>
    public static string Short(double value) =>
        value.ToString(value < 9.95 ? "0.#" : "0", CultureInfo.InvariantCulture);
}
