using System.Text;
using System.Text.RegularExpressions;

namespace PCPulse.Dashboard;

/// <summary>
/// A reading split for a display that shows its numbers as seven-segment digits and the words
/// and units around them as text: <c>22.8 / 63.7 GB</c> is the digits 22.8, the text
/// <c> / </c>, the digits 63.7 and the text <c> GB</c>. A reading has at most two numbers;
/// what follows the second stays text.
/// </summary>
/// <param name="Before">The text before the first number; the whole reading if it has no number.</param>
/// <param name="First">The first number, such as <c>22.8</c>, <c>7,318</c> or <c>0:02:25</c>; empty if there is none.</param>
/// <param name="Between">The text after the first number.</param>
/// <param name="Second">The second number; empty if there is none.</param>
/// <param name="After">The text after the second number.</param>
public sealed partial record ReadoutText(string Before, string First, string Between, string Second, string After)
{
    public static readonly ReadoutText Empty = new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

    // Units and names that keep their letters where everything around them is in capitals.
    private static readonly HashSet<string> KeptWords = new(StringComparer.Ordinal)
    {
        "MHz", "GHz", "kHz", "Hz", "bps", "Kbps", "Mbps", "Gbps", "B/s", "KB/s", "MB/s", "GB/s", "ms", "NVMe", "GbE", "Wi-Fi", "IPv4", "IPv6",
    };

    public bool HasFirst => First.Length > 0;

    public bool HasSecond => Second.Length > 0;

    /// <summary>Splits a reading. A number starts with a figure and runs on through figures, points, commas and colons.</summary>
    public static ReadoutText Split(string text)
    {
        var match = Numbers().Match(text);
        if (!match.Success)
        {
            return AllText(text);
        }

        // A point, comma or colon that ends a number belongs to the text after it.
        static (string Number, string Tail) Trimmed(string number)
        {
            var kept = number.TrimEnd('.', ',', ':');
            return (kept, number[kept.Length..]);
        }

        var (first, firstRest) = Trimmed(match.Groups[2].Value);
        var (second, secondRest) = Trimmed(match.Groups[4].Value);
        return new(match.Groups[1].Value, first, firstRest + match.Groups[3].Value, second, secondRest + match.Groups[5].Value);
    }

    /// <summary>A reading that is shown as text even if it has figures in it.</summary>
    public static ReadoutText AllText(string text) => new(text, string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>
    /// The places of a display for <paramref name="number"/> and what they show, as
    /// <see cref="ProgressiveDay.SevenSegmentLayout.Create"/> and the display's text take them:
    /// <c>7,318.5</c> is <c>8,888.8</c> showing <c>73185</c>.
    /// </summary>
    /// <param name="places">
    /// With more than 0, the number of places before the point: a shorter number leaves the
    /// first ones unlit, as a clock without a leading zero does, so the reading keeps its width.
    /// </param>
    public static (string Slots, string Lit) Digits(string number, int places = 0)
    {
        var slots = new StringBuilder();
        var lit = new StringBuilder();
        var whole = number.TakeWhile(static character => character != '.').Count(char.IsAsciiDigit);
        for (var i = whole; i < places; i++)
        {
            slots.Append('8');
            lit.Append(' ');
        }

        foreach (var character in number)
        {
            if (char.IsAsciiDigit(character))
            {
                slots.Append('8');
                lit.Append(character);
            }
            else if (character is '.' or ',' or ':')
            {
                slots.Append(character);
            }
        }

        return (slots.ToString(), lit.ToString());
    }

    /// <summary>The places of a display that shows nothing: every one unlit.</summary>
    public static (string Slots, string Lit) NoDigits(int places) => (new string('8', places), new string(' ', places));

    /// <summary>
    /// A label in capitals, as the dashboard letters them: <c>8 cores · 16 threads</c> is
    /// <c>8 CORES · 16 THREADS</c>. Units keep their letters: <c>2667 MHz</c>, <c>100 Mbps</c>.
    /// </summary>
    public static string Caps(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var words = text.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            // A unit keeps its letters inside brackets and before a comma too: (Kbps)
            if (!KeptWords.Contains(words[i].Trim('(', ')', ',', '.', ':', ';')))
            {
                words[i] = words[i].ToUpperInvariant();
            }
        }

        return string.Join(' ', words);
    }

    [GeneratedRegex(@"^(.*?)(\d[\d.,:]*)(.*?)(?:(\d[\d.,:]*)(.*))?$", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Numbers();
}
