using PCPulse.Clock;

namespace PCPulse.ProgressiveDay;

/// <summary>The colours of the scale's marks; the panel has each in a dark and a light version.</summary>
public enum ScaleColor
{
    Label,
    LabelPast,
    Tick,
    TickPast,
    Shift,
    ShiftPast,
    Alarm,
}

/// <summary>A tick on the scale. <paramref name="Position"/> is how far along the bar it is, 0 to 1.</summary>
public readonly record struct ScaleTick(double Position, double Width, double Height, ScaleColor Color);

/// <summary>A number on the scale, or <c>:30</c> between two of them.</summary>
public readonly record struct ScaleLabel(double Position, string Text, double FontSize, bool Bold, ScaleColor Color);

/// <summary>How one of the bar's blocks is drawn.</summary>
public enum BlockKind
{
    /// <summary>Time to work or time of day: unlit, or filled with the progress colour.</summary>
    Fill,

    /// <summary>A break still to come: faint stripes.</summary>
    Break,

    /// <summary>A break that has started or passed: stronger stripes.</summary>
    BreakPassed,

    /// <summary>The break block the present is in: fine bright stripes.</summary>
    BreakNow,
}

/// <summary>One of the bar's blocks.</summary>
/// <param name="Current">Whether the present is in it; that block blinks.</param>
/// <param name="Fill">The progress colour over a <see cref="BlockKind.Fill"/> block.</param>
/// <param name="FillOpacity">How solid that colour is: 0 for time still to come.</param>
public readonly record struct BlockView(BlockKind Kind, bool Current, ClockColor Fill, double FillOpacity);

/// <summary>A piece of the line under the day's bar that shows a shift; a break in it is dotted.</summary>
public readonly record struct ShiftSegment(double Position, double Width, bool Break);

/// <summary>
/// The timeline: the scale with its ticks and numbers, the bar's blocks, and in Day mode a
/// line under the bar for each shift. A shift with room for five-minute ticks has 96 blocks;
/// every other bar has 48. Positions run from 0 at the left end to 1 at the right.
/// </summary>
public sealed record TimelineContent(
    IReadOnlyList<ScaleTick> Ticks,
    IReadOnlyList<ScaleLabel> Labels,
    IReadOnlyList<BlockView> Blocks,
    IReadOnlyList<ShiftSegment> Segments,
    IReadOnlyList<double> Caps)
{
    /// <summary>The width the bar is drawn at, which decides how fine a scale fits.</summary>
    public const double BarWidth = 1808;

    /// <summary>The blocks of a bar whose scale has five-minute ticks: twice the usual.</summary>
    public const int FineBlockCount = 2 * ProgressClock.TimelineBlockCount;

    // With at least this much bar per hour, a shift's scale gets ten-minute ticks and :30 labels,
    private const double FineScale = 72;

    // and with this much, five-minute ticks and twice the blocks.
    private const double FinestScale = 120;
    private const double MillisecondsPerHour = 3_600_000;

    /// <summary>The timeline over <paramref name="from"/> to <paramref name="to"/> at <paramref name="now"/>.</summary>
    /// <param name="day">Whether it shows the day (shift lines under the bar) or a shift (its ends marked on the scale).</param>
    /// <param name="pause">The shift's break, for a shift's bar.</param>
    /// <param name="shifts">The shifts to draw under the day's bar.</param>
    public static TimelineContent Create(
        ProgressClock clock,
        long now,
        double from,
        double to,
        bool day,
        TimeRange? pause,
        IReadOnlyList<Shift> shifts,
        IReadOnlyList<string> alarmTimes,
        bool dark)
    {
        double Position(double time) => (time - from) / (to - from);
        var perHour = BarWidth * MillisecondsPerHour / (to - from);
        var fine = !day && perHour >= FineScale;
        var step = !fine ? 30 : perHour >= FinestScale ? 5 : 10;
        bool Edge(long time) => !day && (time == from || time == to);
        var alarms = clock.AlarmsBetween(alarmTimes, from, to);

        var ticks = new List<ScaleTick>();
        var labels = new List<ScaleLabel>();
        foreach (var mark in clock.ScaleMarks(from, to, step))
        {
            var past = mark.Time <= now;
            if (Edge(mark.Time))
            {
                ticks.Add(new(Position(mark.Time), 4, 18, past ? ScaleColor.ShiftPast : ScaleColor.Shift));
            }
            else
            {
                ticks.Add(new(Position(mark.Time), 2, mark.Minute switch { 0 => 12, 30 => 8, _ => mark.Minute % 10 == 0 ? 5 : 3 }, past ? ScaleColor.TickPast : ScaleColor.Tick));
            }

            if (mark.Minute == 30 && fine)
            {
                labels.Add(new(Position(mark.Time), ":30", 19, false, ScaleColor.LabelPast));
            }
        }

        foreach (var mark in clock.ScaleMarks(from, to, 60))
        {
            var past = mark.Time <= now;
            var edge = Edge(mark.Time);
            var color = alarms.Contains(mark.Time) ? ScaleColor.Alarm
                : edge ? (past ? ScaleColor.ShiftPast : ScaleColor.Shift)
                : past ? ScaleColor.LabelPast : ScaleColor.Label;

            // The midnight that closes the range reads 24, like the end of a ruler.
            var text = mark.Time == to && mark.Hour == 0 ? "24" : mark.Hour.ToString(System.Globalization.CultureInfo.InvariantCulture);
            labels.Add(new(Position(mark.Time), text, 24, edge, color));
        }

        foreach (var alarm in alarms)
        {
            ticks.Add(new(Position(alarm), 4, 18, ScaleColor.Alarm));
        }

        var blocks = ProgressClock.TimelineBlocksFor(now, from, to, day ? null : pause, step == 5 ? FineBlockCount : ProgressClock.TimelineBlockCount)
            .Select(block => block.Paused
                ? new BlockView(block.Current ? BlockKind.BreakNow : block.Lit > 0 ? BlockKind.BreakPassed : BlockKind.Break, block.Current, default, 0)
                : new BlockView(
                    BlockKind.Fill,
                    block.Current,
                    ProgressClock.ProgressColor(block.Color, dark),
                    block.Current ? 0.3 + (0.7 * block.Lit) : block.Lit >= 1 ? 1 : 0))
            .ToArray();

        var segments = new List<ShiftSegment>();
        var caps = new List<double>();
        if (day)
        {
            foreach (var shift in shifts)
            {
                if (shift.End <= from || shift.Start >= to)
                {
                    continue;
                }

                (long From, long To, bool Break)[] pieces = shift.Pause is { } taken
                    ? [(shift.Start, taken.Start, false), (taken.Start, taken.End, true), (taken.End, shift.End, false)]
                    : [(shift.Start, shift.End, false)];
                foreach (var piece in pieces)
                {
                    var left = Math.Max(from, piece.From);
                    var right = Math.Min(to, piece.To);
                    if (right > left)
                    {
                        segments.Add(new(Position(left), Position(right) - Position(left), piece.Break));
                    }
                }

                foreach (var end in new[] { shift.Start, shift.End })
                {
                    if (end >= from && end <= to)
                    {
                        caps.Add(Position(end));
                    }
                }
            }
        }

        return new(ticks, labels, blocks, segments, caps);
    }
}
