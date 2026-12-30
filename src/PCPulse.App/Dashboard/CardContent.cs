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
    /// Gets the second series' reading where the card has two that count alike, such as the
    /// active time of two disks or what a connection receives and sends: both are then shown
    /// large, side by side on one level, each with what its device is beside it where it has
    /// one of its own, <see cref="Spec"/> and <see cref="SecondSpec"/>. <see cref="Detail"/>
    /// is then what the two share, such as the network adapter's name, or empty. Empty on a card
    /// with one reading.
    /// </summary>
    public string SecondReading { get; init; } = string.Empty;

    /// <summary>Gets what the second reading's device is, see <see cref="SecondReading"/>.</summary>
    public DeviceSpec SecondSpec { get; init; } = DeviceSpec.None;

    /// <summary>Gets whether the card has two readings on one level, see <see cref="SecondReading"/>.</summary>
    public bool HasTwoReadings => SecondReading.Length > 0;

    /// <summary>
    /// Gets whether <see cref="Detail"/> is a name, such as a graphics adapter's, and not a
    /// reading: a name is shown as it is written, figures included.
    /// </summary>
    public bool DetailIsName { get; init; }

    /// <summary>
    /// Gets the scale of the second series where it has a graph of its own under the first
    /// one's, such as sending under receiving; without one, both are drawn against
    /// <see cref="Axis"/>.
    /// </summary>
    public ChartAxis? SecondAxis { get; init; }

    /// <summary>
    /// Gets the unit <see cref="Axis"/> counts in where its labels must say so, such as
    /// <c>Mbps</c>: a rate's unit changes with the traffic. Empty where the labels need none.
    /// </summary>
    public string AxisUnit { get; init; } = string.Empty;

    /// <summary>Gets the unit <see cref="SecondAxis"/> counts in, see <see cref="AxisUnit"/>.</summary>
    public string SecondAxisUnit { get; init; } = string.Empty;

    /// <summary>Gets whether there is a reading; without one the card's digits stay unlit.</summary>
    public bool HasReading => Reading != NoReading;

    public const string LastMinute = "Last 60 s";

    /// <summary>
    /// How many of the newest seconds a rate card's scale is taken from. Fewer than the graph
    /// shows, so that the scale comes down soon after a burst; a burst older than this that is
    /// still in view is taller than the scale then, and is drawn cut off at the top.
    /// </summary>
    public const int ScaleSeconds = 20;

    /// <summary>
    /// The most the connection carries, in bits per second: 100 Mbps. An adapter gives the speed
    /// of its link to the router, often 1 Gbps, which says nothing of the line behind the router;
    /// measured against that, a line of 100 Mbps would never be called full.
    /// </summary>
    public const double ConnectionBitsPerSecond = 100e6;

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
    /// A card for two percentages of the same kind, such as the active time of two disks: both
    /// are readings on one level, the first with the upper graph and the second with the lower,
    /// both from 0 to 100. The card blinks while either has been high for the last few seconds.
    /// </summary>
    /// <param name="shortName">A few letters for the first in the statistics, such as <c>C:</c>.</param>
    /// <param name="secondName">What the second is, for a screen reader, such as <c>Disk 0 (D: E:)</c>.</param>
    /// <param name="secondShortName">A few letters for the second in the statistics, such as <c>D:</c>.</param>
    public static CardContent Percents(
        string name,
        string shortName,
        double percent,
        IReadOnlyList<float> history,
        string secondName,
        string secondShortName,
        double secondPercent,
        IReadOnlyList<float> secondHistory)
    {
        var level = (UsageLevel)Math.Max((int)UsageLevels.ForLastSeconds(history), (int)UsageLevels.ForLastSeconds(secondHistory));
        return new CardContent(
            CardText.Percent(percent),
            string.Empty,
            new[] { history, secondHistory },
            ChartScale.Percent,
            LastMinute,
            $"Avg {shortName} {CardText.Percent(Average(history))} · {secondShortName} {CardText.Percent(Average(secondHistory))}",
            level,
            CardText.PercentDescription(name, percent, UsageLevel.Normal) + ", " + CardText.PercentDescription(secondName, secondPercent, level))
        {
            SecondReading = CardText.Percent(secondPercent),
            SecondAxis = ChartScale.Percent,
        };
    }

    /// <summary>
    /// A card for a pair of transfer rates in bytes per second, such as a network adapter's:
    /// receiving and sending are readings on one level, receiving with the first graph and
    /// sending with a second graph under it. Each direction has its own unit and scale, so that a small rate is not flattened
    /// by a large one in the other direction. The card blinks while the two together have used
    /// most of what the connection carries, see <see cref="ConnectionBitsPerSecond"/>, or of the
    /// adapter's link where that is slower. The scale is taken from the newest
    /// <see cref="ScaleSeconds"/> of the seconds that are drawn, see <see cref="StepSeconds.From"/>,
    /// and keeps close to the highest of them, see <see cref="ChartScale.Close"/>; the peaks in
    /// the statistics are the highest second of the whole minute.
    /// </summary>
    /// <param name="linkBitsPerSecond">The link's speed, for the blink where it is slower than the connection. Zero if unknown.</param>
    /// <param name="newestSamples">How many of the samples belong to the newest second, see <see cref="StepSeconds.NewestSamples"/>.</param>
    public static CardContent Rates(
        string name,
        double receivedPerSecond,
        double sentPerSecond,
        IReadOnlyList<float> received,
        IReadOnlyList<float> sent,
        double linkBitsPerSecond,
        SpeedUnit unit = SpeedUnit.BitsPerSecond,
        int newestSamples = SampleHistory.PerSecond)
    {
        var down = CloseRate(received, unit, newestSamples);
        var up = CloseRate(sent, unit, newestSamples);
        var receivedText = MetricFormat.FormatRate((float)receivedPerSecond, unit);
        var sentText = MetricFormat.FormatRate((float)sentPerSecond, unit);
        var level = UsageLevels.ForLastSeconds(LinkUse(received, sent, ConnectionLimit(linkBitsPerSecond)));
        return new CardContent(
            "↓ " + receivedText,
            string.Empty,
            new[] { down.InUnit, up.InUnit },
            down.Axis,
            LastMinute,
            $"Peak ↓ {MetricFormat.FormatRate(down.Peak, unit)} · ↑ {MetricFormat.FormatRate(up.Peak, unit)}",
            level,
            $"{name}, receiving {receivedText}, sending {sentText}" + (level == UsageLevel.Normal ? string.Empty : ", high"))
        {
            SecondReading = "↑ " + sentText,
            AxisUnit = down.Unit,
            SecondAxis = up.Axis,
            SecondAxisUnit = up.Unit,
        };
    }

    /// <summary>
    /// One direction of a pair of rates, for a graph of its own: its samples in the unit of its
    /// scale, the scale, which keeps close to the highest of the newest <see cref="ScaleSeconds"/>,
    /// the unit, and the minute's highest second in bytes per second.
    /// </summary>
    public static (float[] InUnit, ChartAxis Axis, string Unit, float Peak) CloseRate(IReadOnlyList<float> samples, SpeedUnit unit, int newestSamples)
    {
        var seconds = StepSeconds.From(samples, newestSamples);
        var recent = Peak(new ArraySegment<float>(seconds, Math.Max(0, seconds.Length - ScaleSeconds), Math.Min(seconds.Length, ScaleSeconds)));
        var (divisor, unitName) = MetricFormat.GetRateScale(unit, recent);
        var axis = ChartScale.Close(recent / divisor);

        // A top that is a whole one of the next unit is written in it: 1 Mbps, not 1000 Kbps.
        var (topDivisor, topUnit) = MetricFormat.GetRateScale(unit, (float)(axis.Max * divisor));
        if (topDivisor > divisor)
        {
            (divisor, unitName) = (topDivisor, topUnit);
            axis = ChartScale.Close(recent / divisor);
        }

        return (Scale(samples, divisor), axis, unitName, Peak(seconds));
    }

    /// <summary>A card with nothing to measure: no reading, an empty chart.</summary>
    public static CardContent Unavailable(string name, string detail) =>
        new(NoReading, detail, Array.Empty<IReadOnlyList<float>>(), ChartScale.ForCard(0, percent: true), LastMinute, string.Empty, UsageLevel.Normal, name + ", " + detail);

    /// <summary>
    /// What a connection is measured against, in bits per second: what it carries, see
    /// <see cref="ConnectionBitsPerSecond"/>, or the adapter's link where that is slower.
    /// </summary>
    /// <param name="linkBitsPerSecond">The link's speed; zero if unknown.</param>
    public static double ConnectionLimit(double linkBitsPerSecond) =>
        linkBitsPerSecond > 0 ? Math.Min(linkBitsPerSecond, ConnectionBitsPerSecond) : ConnectionBitsPerSecond;

    /// <summary>How much of <see cref="ConnectionLimit"/> two rates in bytes per second use together, 0 to 100.</summary>
    public static double ConnectionUse(double receivedPerSecond, double sentPerSecond, double linkBitsPerSecond)
    {
        var use = 800.0 * (receivedPerSecond + sentPerSecond) / ConnectionLimit(linkBitsPerSecond);
        return double.IsFinite(use) ? Math.Clamp(use, 0, 100) : 0;
    }

    // How much of the limit each sample used, in percent, both directions together.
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

    private static double Average(IReadOnlyList<float> samples)
    {
        double sum = 0;
        var count = 0;
        foreach (var sample in samples)
        {
            if (float.IsFinite(sample))
            {
                sum += sample;
                count++;
            }
        }

        return count > 0 ? sum / count : 0;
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
