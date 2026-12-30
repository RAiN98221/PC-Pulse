using System.Globalization;

namespace PCPulse.Settings;

/// <summary>A clock for another time zone, shown beside the local time on the dashboard.</summary>
/// <param name="Name">The short name shown above the time, such as <c>Tokyo</c>.</param>
/// <param name="TimeZoneId">The time zone as Windows names it, such as <c>Tokyo Standard Time</c>.</param>
public sealed record WorldClock(string Name, string TimeZoneId);

/// <summary>The list of world clocks as the settings edit it.</summary>
public static class WorldClockList
{
    /// <summary>How many world clocks the dashboard has room for.</summary>
    public const int Limit = 4;

    /// <summary>How long a clock's name may be; longer ones don't fit above the time.</summary>
    public const int NameLength = 14;

    /// <summary>
    /// Adds a clock to the end of the list. Returns the new list, or the reason it can't be added.
    /// </summary>
    /// <param name="zoneId">The id of the chosen time zone; null or empty when none was chosen.</param>
    public static (IReadOnlyList<WorldClock> Clocks, string Error) Add(IReadOnlyList<WorldClock> clocks, string? name, string? zoneId)
    {
        name = Tidy(name);
        if (name.Length == 0)
        {
            return (clocks, "Enter a name for the clock.");
        }

        if (string.IsNullOrWhiteSpace(zoneId) || FindZone(zoneId) is null)
        {
            return (clocks, "Choose a time zone.");
        }

        if (clocks.Count >= Limit)
        {
            return (clocks, string.Create(CultureInfo.InvariantCulture, $"You can add up to {Limit} clocks. Remove one first."));
        }

        if (clocks.Any(clock => string.Equals(clock.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            return (clocks, $"A clock named {name} already exists.");
        }

        return (clocks.Append(new WorldClock(name, zoneId)).ToArray(), string.Empty);
    }

    /// <summary>The list without the clock at <paramref name="index"/>.</summary>
    public static IReadOnlyList<WorldClock> Remove(IReadOnlyList<WorldClock> clocks, int index) =>
        clocks.Where((_, at) => at != index).ToArray();

    /// <summary>
    /// The list with the clock at <paramref name="from"/> in the place <paramref name="to"/>, and
    /// the clocks between them one place over. A place there isn't leaves the list as it is.
    /// </summary>
    public static IReadOnlyList<WorldClock> Move(IReadOnlyList<WorldClock> clocks, int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= clocks.Count || to >= clocks.Count)
        {
            return clocks;
        }

        var moved = clocks.ToList();
        moved.RemoveAt(from);
        moved.Insert(to, clocks[from]);
        return moved.ToArray();
    }

    /// <summary>
    /// The list as it may be kept: no more than <see cref="Limit"/> clocks, each with a name of
    /// no more than <see cref="NameLength"/> characters and a time zone. A hand-edited file can
    /// hold anything.
    /// </summary>
    public static IReadOnlyList<WorldClock> Normalized(IReadOnlyList<WorldClock>? clocks)
    {
        if (clocks is null || clocks.Count == 0)
        {
            return Array.Empty<WorldClock>();
        }

        var kept = clocks
            .Where(static clock => clock is not null && Tidy(clock.Name).Length > 0 && !string.IsNullOrWhiteSpace(clock.TimeZoneId))
            .Select(static clock => new WorldClock(Tidy(clock.Name), clock.TimeZoneId.Trim()))
            .Take(Limit)
            .ToArray();
        return kept.SequenceEqual(clocks) ? clocks : kept;
    }

    /// <summary>The time zone with an id, or null if Windows doesn't know it.</summary>
    public static TimeZoneInfo? FindZone(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;

    /// <summary>
    /// How far a time zone is from this PC's at one moment, in words: <c>14 hours ahead</c>,
    /// <c>3 hours behind</c>, <c>5 hours 30 minutes ahead</c> or <c>Same time as here</c>.
    /// Daylight saving time on either side changes it through the year.
    /// </summary>
    /// <param name="now">The moment, in milliseconds since 1970 UTC.</param>
    public static string Difference(TimeZoneInfo zone, TimeZoneInfo local, long now)
    {
        var moment = DateTimeOffset.FromUnixTimeMilliseconds(now);
        var minutes = (int)Math.Round((zone.GetUtcOffset(moment) - local.GetUtcOffset(moment)).TotalMinutes);
        if (minutes == 0)
        {
            return "Same time as here";
        }

        var hours = Math.Abs(minutes) / 60;
        var rest = Math.Abs(minutes) % 60;
        var parts = new List<string>(3);
        if (hours > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{hours} {(hours == 1 ? "hour" : "hours")}"));
        }

        if (rest > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{rest} minutes"));
        }

        parts.Add(minutes > 0 ? "ahead" : "behind");
        return string.Join(' ', parts);
    }

    /// <summary>The line under a saved clock's name: its time zone and how far it is from here.</summary>
    public static string Describe(WorldClock clock, TimeZoneInfo local, long now) =>
        FindZone(clock.TimeZoneId) is { } zone
            ? $"{zone.DisplayName} · {Difference(zone, local, now)}"
            : $"Unknown time zone ({clock.TimeZoneId}) · not shown on the dashboard";

    private static string Tidy(string? name)
    {
        name = (name ?? string.Empty).Trim();
        return name.Length > NameLength ? name[..NameLength].TrimEnd() : name;
    }
}
