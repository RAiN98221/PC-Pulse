namespace PCPulse;

/// <summary>
/// Appends unhandled exceptions to %LOCALAPPDATA%\PCPulse\crash.log. WinUI reports
/// them only as a stowed exception (0xc000027b) in the event log, which hides the cause.
/// Problems the app survives, such as a performance counter that can't be read, go to app.log.
/// </summary>
public static class CrashLog
{
    private static readonly Lock FileLock = new();

    // The error written last, so that one that is seen twice on its way out is written once.
    private static Exception? _written;

    public static string FilePath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCPulse", "crash.log");

    public static string AppLogPath { get; } = Path.Combine(Path.GetDirectoryName(FilePath)!, "app.log");

    public static void Write(Exception exception)
    {
        if (!ReferenceEquals(Interlocked.Exchange(ref _written, exception), exception))
        {
            Append(FilePath, exception.ToString());
        }
    }

    /// <summary>
    /// Runs work that the window's thread takes from its queue or from a timer. An error there
    /// never reaches the app's own handler: Windows ends the program with a stowed exception and
    /// nothing says why. So the error is written here first, and then goes on its way.
    /// </summary>
    public static void Run(Action work)
    {
        try
        {
            work();
        }
        catch (Exception ex)
        {
            Write(ex);
            throw;
        }
    }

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
