namespace PCPulse.Charts;

/// <summary>
/// Where a chart draws its lines: the area inside <paramref name="Width"/> × <paramref name="Height"/>
/// from <paramref name="Top"/> down to <paramref name="Bottom"/>, leaving <paramref name="RightInset"/>
/// free for the dot that marks the newest sample.
/// </summary>
public readonly record struct ChartPlot(double Width, double Height, double Top, double Bottom, double RightInset)
{
    /// <summary>The number of samples a chart is wide: one minute.</summary>
    public const int Slots = PCPulse.Monitoring.SampleHistory.Length;

    /// <summary>
    /// The plot of a chart drawn at <paramref name="scale"/> times PowerToys' size: 6 units of
    /// headroom, 1 below, and 4 (compact charts) or 8 at the right.
    /// </summary>
    public static ChartPlot Create(double width, double height, double scale, bool compact = true) =>
        new(width, height, 6 * scale, height - scale, (compact ? 4 : 8) * scale);

    /// <summary>Returns the vertical position of <paramref name="value"/> on an axis from 0 to <paramref name="max"/>.</summary>
    public double MapY(double value, double max)
    {
        if (!(max > 0) || !double.IsFinite(value))
        {
            return Bottom;
        }

        return Bottom - (Math.Clamp(value, 0, max) / max * (Bottom - Top));
    }

    /// <summary>
    /// Places samples left to right, one slot each. Fewer than a minute of samples sit at
    /// the right, so the newest is always at the right edge.
    /// </summary>
    public ChartPoint[] MapPoints(IReadOnlyList<float> values, double max)
    {
        var count = Math.Min(values.Count, Slots);
        var first = values.Count - count;
        var slot = (Width - RightInset) / (Slots - 1);
        var points = new ChartPoint[count];
        for (var i = 0; i < count; i++)
        {
            points[i] = new ChartPoint((Slots - count + i) * slot, MapY(values[first + i], max));
        }

        return points;
    }
}
