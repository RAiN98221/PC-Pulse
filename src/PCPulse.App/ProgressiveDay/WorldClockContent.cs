using System.Globalization;
using PCPulse.Settings;

namespace PCPulse.ProgressiveDay;

/// <summary>What one world clock shows at one moment.</summary>
/// <param name="Name">The clock's name, as it was typed.</param>
/// <param name="Digits">The time on four digits; a 12-hour clock leaves the first dark before 10.</param>
/// <param name="Hour12">Whether the clock shows AM and PM.</param>
/// <param name="IsAfternoon">Whether PM is the one lit.</param>
/// <param name="DayTag">
/// <c>Tomorrow</c> or <c>Yesterday</c> when the date there isn't the date here; empty when it is.
/// </param>
/// <param name="Text">What a screen reader says for the clock, such as <c>Tokyo: 4:37 AM, tomorrow</c>.</param>
/// <param name="Index">
/// The clock's place in the settings' list, which is not its place among the clocks that show
/// when one before it is left out.
/// </param>
public sealed record WorldClockContent(string Name, string Digits, bool Hour12, bool IsAfternoon, string DayTag, string Text, int Index = 0)
{
    /// <summary>
    /// The world clocks as they show at one moment. A clock whose time zone Windows doesn't
    /// know is left out. Each zone's own daylight saving time is followed.
    /// </summary>
    /// <param name="now">The moment, in milliseconds since 1970 UTC.</param>
    /// <param name="local">This PC's time zone, which decides whether a clock is on another date.</param>
    public static IReadOnlyList<WorldClockContent> From(IReadOnlyList<WorldClock>? clocks, long now, TimeZoneInfo local, bool hour12)
    {
        if (clocks is null || clocks.Count == 0)
        {
            return Array.Empty<WorldClockContent>();
        }

        var moment = DateTimeOffset.FromUnixTimeMilliseconds(now);
        var here = TimeZoneInfo.ConvertTime(moment, local).Date;
        var shown = new List<WorldClockContent>(clocks.Count);
        for (var index = 0; index < clocks.Count && index < WorldClockList.Limit; index++)
        {
            var clock = clocks[index];
            if (clock is null || string.IsNullOrWhiteSpace(clock.TimeZoneId) || WorldClockList.FindZone(clock.TimeZoneId) is not { } zone)
            {
                continue;
            }

            var there = TimeZoneInfo.ConvertTime(moment, zone).DateTime;
            var tag = DayTagFor((there.Date - here).Days);
            var time = there.ToString(hour12 ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture);
            shown.Add(new(
                clock.Name,
                PanelContent.TimeDigits(there, hour12),
                hour12,
                there.Hour >= 12,
                tag,
                $"{clock.Name}: {time}" + (tag.Length > 0 ? ", " + tag.ToLowerInvariant() : string.Empty),
                index));
        }

        return shown.ToArray();
    }

    /// <summary>
    /// The tag for a date that many days from the date here. Two zones at the far ends of the
    /// world can be two dates apart for a couple of hours a day.
    /// </summary>
    internal static string DayTagFor(int days) => days switch
    {
        0 => string.Empty,
        1 => "Tomorrow",
        -1 => "Yesterday",
        > 1 => string.Create(CultureInfo.InvariantCulture, $"+{days} days"),
        _ => string.Create(CultureInfo.InvariantCulture, $"−{-days} days"),
    };
}

/// <summary>A world clock dragged to another place: both as places in the settings' list.</summary>
public readonly record struct WorldClockMove(int From, int To);
