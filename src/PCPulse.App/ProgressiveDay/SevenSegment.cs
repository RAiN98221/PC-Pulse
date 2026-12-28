namespace PCPulse.ProgressiveDay;

/// <summary>A point of a seven-segment display's drawing.</summary>
public readonly record struct SegmentPoint(double X, double Y);

/// <summary>One segment of one digit: which digit, which of the segments a to g, and its six corners.</summary>
public sealed record SegmentShape(int Digit, char Name, IReadOnlyList<SegmentPoint> Points);

/// <summary>One of a colon's two dots, or a decimal point: a rounded square.</summary>
public readonly record struct ColonDot(double X, double Y, double Size, double Radius);

/// <summary>
/// The drawing of a seven-segment display, as the Progressive Day extension draws its clock
/// and percent: every segment of every digit, lit or not, and the dots of the colons. The
/// display leans 6 degrees; <see cref="Lean"/> and <see cref="Shift"/> say how to slant the
/// drawing so that it starts at the left edge.
/// </summary>
/// <param name="Width">The room the display takes.</param>
/// <param name="Height">The height of a digit.</param>
/// <param name="Shift">How far to move the drawing right before slanting it.</param>
/// <param name="DigitCount">How many digits there are; colons don't count.</param>
public sealed record SevenSegmentLayout(
    double Width,
    double Height,
    double Shift,
    int DigitCount,
    IReadOnlyList<SegmentShape> Segments,
    IReadOnlyList<ColonDot> Dots)
{
    /// <summary>The slant, in degrees; negative leans the top to the right.</summary>
    public const double Lean = -6;

    // The segments lit for 0 to 9, named clockwise from the top (a) with g in the middle.
    private static readonly string[] Digits = ["abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg"];

    /// <summary>The segments that show <paramref name="character"/>: a digit, or anything else for a blank.</summary>
    public static string LitSegments(char character) =>
        char.IsAsciiDigit(character) ? Digits[character - '0'] : string.Empty;

    /// <summary>
    /// Lays out a display. <paramref name="slots"/> has one character per place: <c>:</c> for a
    /// colon, <c>.</c> for a decimal point, <c>,</c> for the gap between thousands, and anything
    /// else for a digit, such as <c>88:88</c> or <c>8,888.8</c>.
    /// </summary>
    public static SevenSegmentLayout Create(string slots, double height)
    {
        double width = height * 0.52, thick = height * 0.13, gap = thick * 0.18;
        double space = height * 0.16, colon = height * 0.22, half = thick / 2;
        double left = half + gap, right = width - half - gap;

        // A segment is a bar with pointed ends, lying across or standing.
        SegmentPoint[] Across(double x1, double x2, double y) =>
            [new(x1, y), new(x1 + half, y - half), new(x2 - half, y - half), new(x2, y), new(x2 - half, y + half), new(x1 + half, y + half)];
        SegmentPoint[] Down(double x, double y1, double y2) =>
            [new(x, y1), new(x + half, y1 + half), new(x + half, y2 - half), new(x, y2), new(x - half, y2 - half), new(x - half, y1 + half)];

        (char Name, SegmentPoint[] Points)[] shapes =
        [
            ('a', Across(left, right, half)),
            ('g', Across(left, right, height / 2)),
            ('d', Across(left, right, height - half)),
            ('f', Down(half, half + gap, (height / 2) - gap)),
            ('b', Down(width - half, half + gap, (height / 2) - gap)),
            ('e', Down(half, (height / 2) + gap, height - half - gap)),
            ('c', Down(width - half, (height / 2) + gap, height - half - gap)),
        ];

        var segments = new List<SegmentShape>();
        var dots = new List<ColonDot>();
        double x = 0;
        var digit = 0;
        foreach (var slot in slots)
        {
            if (slot == ':')
            {
                var dot = thick * 1.05;
                var dotX = x + (colon / 2) - (dot / 2);
                dots.Add(new(dotX, (height * 0.3) - (dot / 2), dot, dot / 4));
                dots.Add(new(dotX, (height * 0.7) - (dot / 2), dot, dot / 4));
                x += colon + (space * 0.4);
                continue;
            }

            if (slot == '.')
            {
                // A point sits on the baseline, tucked into the space after the digit before it.
                var dot = thick * 1.1;
                var dotX = x - (space * 0.72);
                dots.Add(new(dotX, height - dot, dot, dot / 4));
                x = dotX + dot + (space * 0.5);
                continue;
            }

            if (slot == ',')
            {
                x += space * 0.9;
                continue;
            }

            foreach (var (name, points) in shapes)
            {
                var at = x;
                segments.Add(new(digit, name, points.Select(point => new SegmentPoint(point.X + at, point.Y)).ToArray()));
            }

            digit++;
            x += width + space;
        }

        return new(x - space + (height * 0.12), height, height * 0.1, digit, segments, dots);
    }
}
