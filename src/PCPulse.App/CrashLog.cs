namespace PCPulse;

/// <summary>
/// Appends unhandled exceptions to %LOCALAPPDATA%\PCPulse\crash.log. WinUI reports
/// them only as a stowed exception (0xc000027b) in the event log, which hides the cause.
/// Problems the app survives, such as a performance counter that can't be read, go to app.log.
/// </summary>
public static class CrashLog
{
    private static readonly Lock FileLock = new();

    public static string FilePath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCPulse", "crash.log");

    public static string AppLogPath { get; } = Path.Combine(Path.GetDirectoryName(FilePath)!, "app.log");

    public static void Write(Exception exception) => Append(FilePath, exception.ToString());

    /// <summary>Records a problem the app survives. May be called from any thread.</summary>
    public static void Note(string message, Exception? exception) =>
        Append(AppLogPath, exception is null ? message : $"{message} {exception}");

    private static void Append(string path, string text)
    {
        try
        {
            lock (FileLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] {text}{Environment.NewLine}{Environment.NewLine}");
            }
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
