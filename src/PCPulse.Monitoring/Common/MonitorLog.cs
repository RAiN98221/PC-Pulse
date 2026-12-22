namespace PCPulse.Monitoring;

/// <summary>
/// Where the collectors report failures. The library has no logger of its own: the app sets
/// <see cref="Sink"/>, and failures are dropped until it does.
/// </summary>
public static class MonitorLog
{
    /// <summary>Gets or sets the receiver of failure messages. It may be called from any thread.</summary>
    public static Action<string, Exception?>? Sink { get; set; }

    internal static void Error(string message, Exception? exception = null)
    {
        try
        {
            Sink?.Invoke(message, exception);
        }
        catch
        {
            // Logging must never take a collector down.
        }
    }
}
