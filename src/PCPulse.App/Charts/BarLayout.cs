namespace PCPulse.Charts;

/// <summary>One bar of a bar chart, in the chart's own coordinates.</summary>
public readonly record struct BarRect(double X, double Y, double Width, double Height);

/// <summary>
/// Where a bar chart draws: one slot per value across <paramref name="Width"/>, values from 0
/// at <paramref name="Bottom"/> to <paramref name="Max"/> at <paramref name="Top"/>. Drawn like
/// PowerToys' vertical bar chart: a bar fills 62% of its slot, at most 80 wide.
/// </summary>
public readonly record struct BarLayout(double Width, double Top, double Bottom, double Max)
{
    /// <summary>The part of its slot a bar fills.</summary>
    public const double BarShare = 0.62;
    public const double MaximumBarWidth = 80;

    /// <summary>The least distance between two labels under the bars.</summary>
    public const double MinimumLabelSpacing = 112;

    /// <summary>The layout of a chart <paramref name="height"/> high: 12 of headroom and 2 below the bars.</summary>
    public static BarLayout Create(double width, double height, double max = 100) => new(width, 12, height - 2, max);

    public double MapY(double value) =>
        Max > 0 && double.IsFinite(value) ? Bottom - (Math.Clamp(value, 0, Max) / Max * (Bottom - Top)) : Bottom;

    public double SlotWidth(int count) => count > 0 ? Width / count : Width;

    public BarRect[] Bars(IReadOnlyList<float> values)
    {
        var slot = SlotWidth(values.Count);
        var width = Math.Min(MaximumBarWidth, slot * BarShare);
        var bars = new BarRect[values.Count];
        for (var i = 0; i < bars.Length; i++)
        {
            var y = MapY(values[i]);
            bars[i] = new BarRect((i * slot) + ((slot - width) / 2), y, width, Bottom - y);
        }

        return bars;
    }

    /// <summary>Returns which bars get a label: every one, or every second, third, ... so labels keep their distance.</summary>
    public int LabelEvery(int count) =>
        count > 0 && Width > 0 ? Math.Max(1, (int)Math.Ceiling(MinimumLabelSpacing / SlotWidth(count))) : 1;
}
