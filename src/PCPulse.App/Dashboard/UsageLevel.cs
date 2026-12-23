namespace PCPulse.Dashboard;

/// <summary>How close a reading is to its limit. A card blinks while its level isn't <see cref="Normal"/>.</summary>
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

    public static UsageLevel ForPercent(double percent) =>
        percent >= AttentionPercent ? UsageLevel.Attention
        : percent >= WarningPercent ? UsageLevel.Warning
        : UsageLevel.Normal;
}
