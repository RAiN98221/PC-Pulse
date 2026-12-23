namespace PCPulse.Clock;

/// <summary>Times of day written as <c>HH:MM</c> on a 24-hour clock, such as <c>09:00</c>.</summary>
public static class ClockTime
{
    public const int MinutesPerDay = 1440;

    /// <summary>Gets whether <paramref name="time"/> is a time of day from <c>00:00</c> to <c>23:59</c>.</summary>
    public static bool IsValid(string? time) =>
        time is { Length: 5 }
        && time[2] == ':'
        && char.IsAsciiDigit(time[0]) && char.IsAsciiDigit(time[1]) && char.IsAsciiDigit(time[3]) && char.IsAsciiDigit(time[4])
        && ((time[0] - '0') * 10) + (time[1] - '0') <= 23
        && time[3] <= '5';

    /// <summary>The minutes from midnight to a valid <paramref name="time"/>.</summary>
    public static int Minutes(string time) =>
        ((((time[0] - '0') * 10) + (time[1] - '0')) * 60) + ((time[3] - '0') * 10) + (time[4] - '0');

    /// <summary>The minutes from <paramref name="start"/> forward to <paramref name="time"/>, into the next day if need be.</summary>
    public static int Offset(string time, string start) =>
        (Minutes(time) - Minutes(start) + MinutesPerDay) % MinutesPerDay;
}
