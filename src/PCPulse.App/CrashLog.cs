namespace PCPulse;

/// <summary>
/// Appends unhandled exceptions to %LOCALAPPDATA%\PCPulse\crash.log. WinUI reports
/// them only as a stowed exception (0xc000027b) in the event log, which hides the cause.
/// </summary>
public static class CrashLog
{
    public static string FilePath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCPulse", "crash.log");

    public static void Write(Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:O}] {exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Nothing more can be done while crashing.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
