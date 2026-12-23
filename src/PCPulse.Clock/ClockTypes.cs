using System.Globalization;

namespace PCPulse.Clock;

// Moments are counted as JavaScript counts them: milliseconds since the start of 1970, UTC
// (DateTimeOffset.ToUnixTimeMilliseconds). The timeline zooms between two ranges by drawing
// ranges part-way between them, so ranges and block edges can fall between milliseconds and
// are doubles.

/// <summary>What the clock measures the day against.</summary>
public enum ClockMode
{
    /// <summary>The whole day, midnight to midnight.</summary>
    Day,

    /// <summary>The working shift.</summary>
    Workday,
}

/// <summary>Where the present is in relation to the working shift.</summary>
public enum WorkdayState
{
    /// <summary>No valid work hours have been set.</summary>
    Setup,

    /// <summary>A shift starts later today.</summary>
    Before,

    /// <summary>In a shift, working.</summary>
    Working,

    /// <summary>In a shift, on its break.</summary>
    Break,

    /// <summary>Today's shift is over.</summary>
    Finished,

    /// <summary>No shift today.</summary>
    Off,
}

/// <summary>A stretch of time, from <paramref name="Start"/> up to <paramref name="End"/>.</summary>
public readonly record struct TimeRange(long Start, long End)
{
    public long Length => End - Start;
}

/// <summary>One working shift. <paramref name="Pause"/> is its break, if it has one.</summary>
public sealed record Shift(long Start, long End, TimeRange? Pause);

/// <summary>How far through the day it is: <paramref name="Percent"/> of the way from midnight to midnight.</summary>
public readonly record struct DayProgress(double Percent, long Start, long End);

/// <summary>How far through the working shift it is.</summary>
/// <param name="State">Where the present is in relation to the shift.</param>
/// <param name="Percent">The share of the shift's working time done; none without a schedule.</param>
/// <param name="End">While in a shift, when it ends.</param>
/// <param name="Resume">While in a shift that has a break, when the break ends.</param>
/// <param name="Next">Outside a shift, when the next one starts, if one is scheduled in the coming week.</param>
/// <param name="Shift">
/// The shift the timeline shows: the current one, today's upcoming or finished one, or on a day off the next one.
/// </param>
public sealed record WorkdayProgress(
    WorkdayState State,
    double? Percent = null,
    long? End = null,
    long? Resume = null,
    long? Next = null,
    Shift? Shift = null);

/// <summary>One of the timeline bar's blocks.</summary>
/// <param name="Start">When the block's stretch of time starts.</param>
/// <param name="End">When it ends.</param>
/// <param name="Lit">How much of it has passed, 0 to 1; the current block is partly lit.</param>
/// <param name="Current">Whether the present is in it.</param>
/// <param name="Paused">Whether its middle is in the shift's break.</param>
/// <param name="Color">Where its colour is on the palette, 0 to 1; with a break, that follows time worked.</param>
public readonly record struct TimelineBlock(double Start, double End, double Lit, bool Current, bool Paused, double Color);

/// <summary>A mark on the timeline's scale: a clock time whose minutes are a multiple of the scale's step.</summary>
public readonly record struct ScaleMark(long Time, int Hour, int Minute);

/// <summary>A colour of the progress palette. Written out it reads as CSS does, such as <c>rgb(66, 133, 255)</c>.</summary>
public readonly record struct ClockColor(byte R, byte G, byte B)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"rgb({R}, {G}, {B})");
}
