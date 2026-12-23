namespace PCPulse.Diagnostics;

/// <summary>
/// A picture of the dashboard, asked for on the command line with <c>--snapshot &lt;file.png&gt;</c>:
/// PC Pulse saves it a few seconds after it starts and keeps running. <c>--snapshot-after
/// &lt;seconds&gt;</c> changes the wait, and <c>--snapshot-frames &lt;n&gt;</c> saves several pictures a
/// quarter of a second apart (file-1.png, file-2.png, ...), which shows a blinking card.
/// </summary>
/// <remarks>
/// The dashboard draws the picture itself, so it works on a locked PC and for a display that
/// is switched off, where a screen capture would be black.
/// </remarks>
public sealed record SnapshotOptions(string Path, TimeSpan After, int Frames)
{
    public const int DefaultSeconds = 5;
    public const int MaximumSeconds = 3600;
    public const int MaximumFrames = 20;

    /// <summary>The time between two frames.</summary>
    public static readonly TimeSpan FrameGap = TimeSpan.FromMilliseconds(250);

    /// <summary>Returns the snapshot the arguments ask for, or null if they ask for none.</summary>
    public static SnapshotOptions? Parse(IReadOnlyList<string> args)
    {
        string? path = null;
        var seconds = DefaultSeconds;
        var frames = 1;
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (Is(args[i], "--snapshot") && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                path = args[++i];
            }
            else if (Is(args[i], "--snapshot-after") && int.TryParse(args[i + 1], out var after))
            {
                seconds = Math.Clamp(after, 0, MaximumSeconds);
                i++;
            }
            else if (Is(args[i], "--snapshot-frames") && int.TryParse(args[i + 1], out var count))
            {
                frames = Math.Clamp(count, 1, MaximumFrames);
                i++;
            }
        }

        return path is null ? null : new SnapshotOptions(path, TimeSpan.FromSeconds(seconds), frames);
    }

    /// <summary>Returns the file for a frame, counted from 0: the path itself, or numbered when there are several.</summary>
    public string FramePath(int frame)
    {
        if (Frames <= 1)
        {
            return Path;
        }

        var extension = System.IO.Path.GetExtension(Path);
        return string.Concat(Path.AsSpan(0, Path.Length - extension.Length), "-", (frame + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), extension);
    }

    /// <summary>The file for a second picture taken with one: the same name with something added, such as <c>-page</c>.</summary>
    public static string Beside(string path, string suffix)
    {
        var extension = System.IO.Path.GetExtension(path);
        return string.Concat(path.AsSpan(0, path.Length - extension.Length), suffix, extension);
    }

    private static bool Is(string arg, string name) => arg.Equals(name, StringComparison.OrdinalIgnoreCase);
}
