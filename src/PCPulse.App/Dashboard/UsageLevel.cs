using PCPulse.Monitoring;

namespace PCPulse.Dashboard;

/// <summary>
/// How close a reading is to its limit. A card blinks while its level isn't <see cref="Normal"/>.
/// A card's level is that of its last few seconds together, see <see cref="UsageLevels.ForLastSeconds"/>.
/// </summary>
public enum UsageLevel
{
    Normal,

    /// <summary>High: 85% or more.</summary>
    Warning,

    /// <summary>Nearly full: 95% or more.</summary>
    Attention,
}

public static class UsageLevels
{
    // The levels PowerToys uses for volumes that are filling up.
    public const double WarningPercent = 85;
    public const double AttentionPercent = 95;

    /// <summary>
    /// How many seconds a card's level looks back over. A CPU or a disk is at 100% for half a
    /// second all the time, and a card that flashed on every such sample would cry wolf.
    /// </summary>
    public const int HeldSeconds = 5;

    /// <summary>The number of samples in <see cref="HeldSeconds"/>.</summary>
    public const int HeldSamples = HeldSeconds * SampleHistory.PerSecond;

    public static UsageLevel ForPercent(double percent) =>
        percent >= AttentionPercent ? UsageLevel.Attention
        : percent >= WarningPercent ? UsageLevel.Warning
        : UsageLevel.Normal;

    /// <summary>
    /// The level of a reading over time: that of the average of its last <see cref="HeldSeconds"/>
    /// seconds, so that a short spike changes nothing and a load that stays high blinks steadily.
    /// Normal until that many seconds have been measured.
    /// </summary>
    /// <param name="percents">The samples, oldest first, the latest one last.</param>
    public static UsageLevel ForLastSeconds(IReadOnlyList<float> percents)
    {
        if (percents.Count < HeldSamples)
        {
            return UsageLevel.Normal;
        }

        double sum = 0;
        for (var i = percents.Count - HeldSamples; i < percents.Count; i++)
        {
            sum += percents[i];
        }

        return ForPercent(sum / HeldSamples);
    }
}
