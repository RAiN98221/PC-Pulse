namespace PCPulse.Charts;

/// <summary>A rectangle of a graph's drawing, in the graph's own pixels.</summary>
public readonly record struct GraphRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

/// <summary>
/// One series of a step graph: the trace, the scan lines under it, and the square on its newest
/// value. The newest second is kept apart from the seconds before it: it follows every sample,
/// while those change once a second, so a graph that draws the two apart has little to redraw
/// in between.
/// </summary>
/// <param name="OlderLine">The trace of the seconds that are over.</param>
/// <param name="NewestLine">The trace of the newest second, with the upright piece that joins it to the one before.</param>
/// <param name="OlderScan">The scan lines under the seconds that are over.</param>
/// <param name="NewestScan">The scan lines under the newest second.</param>
/// <param name="Now">The square on the newest value.</param>
public sealed record StepTrace(
    IReadOnlyList<GraphRect> OlderLine,
    IReadOnlyList<GraphRect> NewestLine,
    IReadOnlyList<GraphRect> OlderScan,
    IReadOnlyList<GraphRect> NewestScan,
    GraphRect? Now)
{
    public static readonly StepTrace None = new([], [], [], [], null);

    /// <summary>Gets the whole trace.</summary>
    public IReadOnlyList<GraphRect> Line => OlderLine.Concat(NewestLine).ToArray();

    /// <summary>Gets all the scan lines.</summary>
    public IReadOnlyList<GraphRect> Scan => OlderScan.Concat(NewestScan).ToArray();
}

/// <summary>A level bar's drawing.</summary>
/// <param name="Unlit">The lines of the part of the scale the reading has not reached.</param>
/// <param name="Dim">The faint lines beside the trace.</param>
/// <param name="Line">The trace, from the start of the scale to the square.</param>
/// <param name="Now">The square at the reading.</param>
/// <param name="Mark">The tick at a level of the scale, such as a device's warning level.</param>
public sealed record LevelBarShapes(IReadOnlyList<GraphRect> Unlit, IReadOnlyList<GraphRect> Dim, GraphRect? Line, GraphRect? Now, GraphRect? Mark);

/// <summary>One amount of a parts bar: its trace and the faint lines beside it.</summary>
public sealed record BarPart(IReadOnlyList<GraphRect> Dim, GraphRect? Line)
{
    public static readonly BarPart None = new([], null);
}

/// <summary>A parts bar's drawing.</summary>
/// <param name="Parts">One entry for each amount, in their order; an amount of nothing draws nothing.</param>
/// <param name="Now">The square at the end of the first amount.</param>
/// <param name="Unlit">The lines of what is left of the total.</param>
public sealed record PartsBarShapes(IReadOnlyList<BarPart> Parts, GraphRect? Now, IReadOnlyList<GraphRect> Unlit);

/// <summary>The drawing of a row of columns.</summary>
/// <param name="Line">Each column's trace, at its value.</param>
/// <param name="Dim">The faint lines under the traces.</param>
/// <param name="Unlit">The same lines above the traces, unlit.</param>
public sealed record ColumnShapes(IReadOnlyList<GraphRect> Line, IReadOnlyList<GraphRect> Dim, IReadOnlyList<GraphRect> Unlit);

/// <summary>
/// The drawing of the dashboard's graphs, in the style of the Progressive Day display: a value
/// over time is a square-cornered trace that is flat for each second, with dim scan lines under
/// it, a dotted row at each quarter of the scale and a square at the newest value. A level is
/// the same trace lying on its side. Everything is made of rectangles on whole pixels.
/// </summary>
public static class StepGraphLayout
{
    /// <summary>The thickness of a trace.</summary>
    public const double Trace = 4;

    /// <summary>The side of the square at the newest value, and the radius of its corners.</summary>
    public const double Square = 12;
    public const double SquareRadius = 2;

    /// <summary>Scan lines are this thick, one every <see cref="ScanPitch"/> pixels.</summary>
    public const double ScanLine = 2;
    public const double ScanPitch = 6;

    /// <summary>How solid the scan lines are, as a part of the trace's colour.</summary>
    public const double ScanOpacity = 0.3;

    /// <summary>The height of a level bar.</summary>
    public const double LevelHeight = 24;

    // A level bar's thin lines, from its top; its trace runs between the second and the third.
    private static readonly double[] LevelRows = [0, 5, 17, 22];
    private const double LevelTraceTop = 10;
    private const double MarkWidth = 3;

    // The room between two amounts of a parts bar, and the least an amount is drawn with.
    private const double PartGap = 4;
    private const double PartLeast = 2;

    // A column fills two thirds of its slot, at most this much.
    private const double ColumnShare = 0.66;
    private const double ColumnMost = 48;

    // The least distance between two labels under a row of columns: room for a number of
    // two digits and a gap, so 16 or 24 columns across a page each get their number.
    private const double ColumnLabelSpacing = 40;

    // A dash of a level line.
    private const double DashWidth = 6;

    // Everything is drawn on whole pixels; a half goes up, so that equal steps stay equal.
    private static double Whole(double value) => Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>Returns where <paramref name="value"/> is on a scale from 0 to <paramref name="max"/>: the middle of its trace.</summary>
    public static double MapY(double value, double max, double height)
    {
        var share = max > 0 && double.IsFinite(value) ? Math.Clamp(value / max, 0, 1) : 0;
        return Math.Clamp(Whole(height - (share * height)), Trace / 2, height - (Trace / 2));
    }

    /// <summary>
    /// The dotted rows of a graph: at every quarter of the scale, a dot for each second, or for
    /// every <paramref name="every"/>th one on a small graph.
    /// </summary>
    public static IReadOnlyList<GraphRect> DottedRows(double width, double height, int every = 1)
    {
        var dots = new List<GraphRect>();
        var slot = width / StepSeconds.Count;
        for (var quarter = 0; quarter <= 4; quarter++)
        {
            var y = Math.Clamp(Whole(quarter * height / 4) - 1, 0, height - 2);
            for (var i = 0; i < StepSeconds.Count; i += Math.Max(1, every))
            {
                dots.Add(new(Whole((i * slot) + (slot / 2) - 1.5), y, 3, 2));
            }
        }

        return dots;
    }

    /// <summary>
    /// One series. Each second is a flat piece of trace, joined to the next by an upright piece;
    /// fewer than a minute of seconds sit at the right, so the newest is always at the right edge.
    /// </summary>
    /// <param name="seconds">One value for each second, oldest first, see <see cref="StepSeconds.From"/>.</param>
    /// <param name="scan">Whether to draw scan lines under the trace; a second series on the same graph has none.</param>
    public static StepTrace TraceOf(IReadOnlyList<float> seconds, double max, double width, double height, bool scan)
    {
        var count = Math.Min(seconds.Count, StepSeconds.Count);
        if (count == 0 || width <= 0 || height <= 0)
        {
            return StepTrace.None;
        }

        var first = seconds.Count - count;
        var slot = width / StepSeconds.Count;
        double Edge(int index) => Whole((StepSeconds.Count - count + index) * slot);

        var ys = new double[count];
        for (var i = 0; i < count; i++)
        {
            ys[i] = MapY(seconds[first + i], max, height);
        }

        // Everything that depends on the newest second's value is its own: its flat piece, the
        // upright piece into it, and the scan lines under it.
        var newest = count - 1;
        var olderLine = new List<GraphRect>();
        var newestLine = new List<GraphRect>();
        for (var i = 0; i < count; i++)
        {
            var line = i < newest ? olderLine : newestLine;

            // The newest second ends in the square.
            var right = i < newest ? Edge(i + 1) : width - Square;
            if (right > Edge(i))
            {
                line.Add(new(Edge(i), ys[i] - (Trace / 2), right - Edge(i), Trace));
            }

            if (i > 0 && Math.Abs(ys[i] - ys[i - 1]) > 0.5)
            {
                var top = Math.Min(ys[i - 1], ys[i]);
                line.Add(new(Edge(i) - (Trace / 2), top - (Trace / 2), Trace, Math.Abs(ys[i] - ys[i - 1]) + Trace));
            }
        }

        var olderScan = new List<GraphRect>();
        var newestScan = new List<GraphRect>();
        if (scan)
        {
            for (var y = height - 3; y > 0; y -= ScanPitch)
            {
                // A line is drawn where it clears the trace by its own thickness.
                bool Under(int second) => ys[second] + (Trace / 2) + ScanLine <= y;

                // Under the seconds that are over, a line runs on for as long as it is under the trace.
                var start = -1;
                for (var i = 0; i <= newest; i++)
                {
                    var under = i < newest && Under(i);
                    if (under && start < 0)
                    {
                        start = i;
                    }
                    else if (!under && start >= 0)
                    {
                        olderScan.Add(new(Edge(start), y, Edge(i) - Edge(start), ScanLine));
                        start = -1;
                    }
                }

                if (Under(newest))
                {
                    newestScan.Add(new(Edge(newest), y, Edge(count) - Edge(newest), ScanLine));
                }
            }
        }

        var now = new GraphRect(width - Square, Math.Clamp(ys[^1] - (Square / 2), 0, Math.Max(0, height - Square)), Square, Square);
        return new(olderLine, newestLine, olderScan, newestScan, now);
    }

    /// <summary>
    /// A level bar, <see cref="LevelHeight"/> high: a trace from the start of the scale to the
    /// reading, with a square at its end and faint lines beside it, and the same lines unlit
    /// for the rest of the scale.
    /// </summary>
    /// <param name="share">The reading as a part of the scale, 0 to 1; null if it can't be read, which leaves the whole bar unlit.</param>
    /// <param name="mark">A level to put a tick at, as a part of the scale; null for none.</param>
    public static LevelBarShapes LevelBar(double width, double? share, double? mark)
    {
        var unlit = new List<GraphRect>();
        var dim = new List<GraphRect>();
        GraphRect? line = null, now = null;
        if (width <= 0)
        {
            return new(unlit, dim, null, null, null);
        }

        // A reading always shows its square, however low it is.
        var end = share is { } part && double.IsFinite(part)
            ? Math.Min(width, Math.Max(Square, Whole(Math.Clamp(part, 0, 1) * width)))
            : 0;
        if (end < width)
        {
            foreach (var y in LevelRows)
            {
                unlit.Add(new(end, y, width - end, ScanLine));
            }

            unlit.Add(new(end, LevelTraceTop, width - end, Trace));
        }

        if (end > 0)
        {
            foreach (var y in LevelRows)
            {
                dim.Add(new(0, y, end, ScanLine));
            }

            if (end > Square)
            {
                line = new(0, LevelTraceTop, end - Square, Trace);
            }

            now = new(end - Square, LevelTraceTop + (Trace / 2) - (Square / 2), Square, Square);
        }

        GraphRect? tick = mark is { } at && double.IsFinite(at)
            ? new(Math.Clamp(Whole((Math.Clamp(at, 0, 1) * width) - (MarkWidth / 2)), 0, Math.Max(0, width - MarkWidth)), 0, MarkWidth, LevelHeight)
            : null;
        return new(unlit, dim, line, now, tick);
    }

    /// <summary>
    /// A level bar shared between several amounts of one total, such as memory in use,
    /// modified and on standby: each has its own trace and lines, with a gap before the next,
    /// the first ends in the square, and what is left of the total stays unlit.
    /// </summary>
    public static PartsBarShapes PartsBar(double width, IReadOnlyList<double> amounts, double total)
    {
        var parts = new BarPart[amounts.Count];
        Array.Fill(parts, BarPart.None);
        var unlit = new List<GraphRect>();
        GraphRect? now = null;
        if (width <= 0)
        {
            return new(parts, null, unlit);
        }

        double sum = 0, x = 0;
        for (var i = 0; i < parts.Length && total > 0 && x < width; i++)
        {
            var amount = double.IsFinite(amounts[i]) ? Math.Max(0, amounts[i]) : 0;
            if (amount <= 0 && i > 0)
            {
                continue;
            }

            sum += amount;
            var next = Whole(Math.Clamp(sum / total, 0, 1) * width);

            // The first amount always shows its square, and any other at least a sliver.
            var end = Math.Min(width, Math.Max(x + (i == 0 ? Square : PartLeast), next - PartGap));
            var dim = new List<GraphRect>();
            foreach (var y in LevelRows)
            {
                dim.Add(new(x, y, end - x, ScanLine));
            }

            var trace = end - x - (i == 0 ? Square : 0);
            parts[i] = new(dim, trace > 0 ? new GraphRect(x, LevelTraceTop, trace, Trace) : null);
            if (i == 0)
            {
                now = new(end - Square, LevelTraceTop + (Trace / 2) - (Square / 2), Square, Square);
            }

            x = Math.Max(next, end + PartGap);
        }

        if (x < width)
        {
            foreach (var y in LevelRows)
            {
                unlit.Add(new(x, y, width - x, ScanLine));
            }

            unlit.Add(new(x, LevelTraceTop, width - x, Trace));
        }

        return new(parts, now, unlit);
    }

    /// <summary>
    /// A column for each value on a scale from 0 to <paramref name="max"/>, drawn as a step
    /// graph without time: a flat trace at the value, faint lines under it and the same lines
    /// unlit above it. The logical processors.
    /// </summary>
    public static ColumnShapes Columns(IReadOnlyList<float> values, double width, double height, double max = 100)
    {
        var line = new List<GraphRect>();
        var dim = new List<GraphRect>();
        var unlit = new List<GraphRect>();
        if (values.Count == 0 || width <= 0 || height <= 0)
        {
            return new(line, dim, unlit);
        }

        var slot = width / values.Count;
        var wide = Math.Max(1, Whole(Math.Min(ColumnMost, slot * ColumnShare)));
        for (var i = 0; i < values.Count; i++)
        {
            var x = Whole((i * slot) + ((slot - wide) / 2));
            var y = MapY(values[i], max, height);
            line.Add(new(x, y - (Trace / 2), wide, Trace));
            for (var row = height - 3; row > 0; row -= ScanPitch)
            {
                // A line is drawn where it clears the trace by its own thickness.
                if (y + (Trace / 2) + ScanLine <= row)
                {
                    dim.Add(new(x, row, wide, ScanLine));
                }
                else if (row + ScanLine <= y - (Trace / 2) - ScanLine)
                {
                    unlit.Add(new(x, row, wide, ScanLine));
                }
            }
        }

        return new(line, dim, unlit);
    }

    /// <summary>Returns which columns get a label under them: every one, or every second, third, ... so labels keep their distance.</summary>
    public static int ColumnLabelEvery(int count, double width) =>
        count > 0 && width > 0 ? Math.Max(1, (int)Math.Ceiling(ColumnLabelSpacing / (width / count))) : 1;

    /// <summary>
    /// A dashed line across a graph at one level of its scale, such as a device's warning
    /// level: a dash in the middle of each second.
    /// </summary>
    /// <param name="share">The level as a part of the scale, 0 to 1.</param>
    public static IReadOnlyList<GraphRect> LevelLine(double share, double width, double height)
    {
        var dashes = new List<GraphRect>();
        if (!double.IsFinite(share) || width <= 0 || height <= 0)
        {
            return dashes;
        }

        var slot = width / StepSeconds.Count;
        var y = Math.Clamp(Whole(height - (Math.Clamp(share, 0, 1) * height)) - 1, 0, Math.Max(0, height - ScanLine));
        for (var i = 0; i < StepSeconds.Count; i++)
        {
            dashes.Add(new(Whole((i * slot) + (slot / 2) - (DashWidth / 2)), y, DashWidth, ScanLine));
        }

        return dashes;
    }
}
