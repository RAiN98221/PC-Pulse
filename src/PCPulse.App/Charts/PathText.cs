using System.Globalization;
using System.Text;

namespace PCPulse.Charts;

/// <summary>Writes shapes as path data, the text XAML reads a whole geometry from at once.</summary>
internal static class PathText
{
    /// <summary>Returns the rectangles as path data that fills whatever any of them covers; nothing for none.</summary>
    public static string Of(IReadOnlyList<GraphRect> rects)
    {
        if (rects.Count == 0)
        {
            return string.Empty;
        }

        // F1: a place two rectangles both cover is filled, as one that a single one covers is.
        var text = new StringBuilder("F1", 2 + (rects.Count * 32));
        foreach (var rect in rects)
        {
            Number(text.Append('M'), rect.X);
            Number(text.Append(','), rect.Y);
            Number(text.Append('h'), rect.Width);
            Number(text.Append('v'), rect.Height);
            Number(text.Append('h'), -rect.Width);
            text.Append('z');
        }

        return text.ToString();
    }

    /// <summary>Writes a length to a thousandth of a pixel. Most are whole pixels.</summary>
    public static StringBuilder Number(StringBuilder text, double value)
    {
        var thousandths = (long)Math.Round(value * 1000);
        var whole = Math.DivRem(Math.Abs(thousandths), 1000, out var rest);
        if (thousandths < 0)
        {
            text.Append('-');
        }

        text.Append(whole);
        return rest == 0 ? text : text.Append('.').Append(rest.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0'));
    }
}
