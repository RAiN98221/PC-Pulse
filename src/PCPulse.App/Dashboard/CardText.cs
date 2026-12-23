using System.Globalization;

namespace PCPulse.Dashboard;

/// <summary>The wording of the dashboard cards.</summary>
public static class CardText
{
    /// <summary>A whole percentage, such as <c>27%</c>.</summary>
    public static string Percent(double percent) =>
        Whole(percent).ToString(CultureInfo.InvariantCulture) + "%";

    /// <summary>A processor speed given in MHz, as Task Manager shows it: <c>4.41 GHz</c>.</summary>
    public static string Speed(double megahertz) =>
        megahertz > 0
            ? (megahertz / 1000).ToString("0.00", CultureInfo.InvariantCulture) + " GHz"
            : string.Empty;

    /// <summary>The minute's average and peak of a percentage, such as <c>Avg 24% · Peak 54%</c>.</summary>
    public static string PercentStats(IReadOnlyList<float> samples)
    {
        if (samples.Count == 0)
        {
            return string.Empty;
        }

        double sum = 0, peak = 0;
        foreach (var sample in samples)
        {
            sum += sample;
            peak = Math.Max(peak, sample);
        }

        return $"Avg {Percent(sum / samples.Count)} · Peak {Percent(peak)}";
    }

    /// <summary>What a screen reader says for a percentage card, such as <c>CPU 96 percent, high</c>.</summary>
    public static string PercentDescription(string name, double percent, UsageLevel level) =>
        $"{name} {Whole(percent).ToString(CultureInfo.InvariantCulture)} percent" + (level == UsageLevel.Normal ? string.Empty : ", high");

    private static int Whole(double percent) =>
        double.IsFinite(percent) ? (int)Math.Round(Math.Clamp(percent, 0, 100), MidpointRounding.AwayFromZero) : 0;
}
