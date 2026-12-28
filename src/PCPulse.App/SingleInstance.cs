namespace PCPulse;

/// <summary>
/// Keeps one copy of PC Pulse per Windows session. The first copy holds a named
/// mutex and waits on a named event; a later copy sets the event and exits.
/// </summary>
/// <remarks>
/// <c>--instance &lt;name&gt;</c> on the command line gives a copy a mutex and an event of its
/// own, so that a copy under test can run beside the one in use, as <c>--settings</c> and
/// <c>--startup-key</c> give it a settings file and a registry key of its own.
/// </remarks>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\PCPulse.SingleInstance";
    private const string ShowEventName = @"Local\PCPulse.ShowWindow";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private RegisteredWaitHandle? _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle showEvent)
    {
        _mutex = mutex;
        _showEvent = showEvent;
    }

    /// <summary>Raised on a thread-pool thread when another launch asks this copy to show itself.</summary>
    public event Action? ShowRequested;

    /// <summary>The name <c>--instance</c> gives on the command line, with only its letters and figures kept; empty without one.</summary>
    public static string NameFromArguments(string[] args)
    {
        var at = Array.FindIndex(args, static arg => arg.Equals("--instance", StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 1 < args.Length ? new string(args[at + 1].Where(char.IsAsciiLetterOrDigit).Take(32).ToArray()) : string.Empty;
    }

    /// <summary>Returns the instance if this is the first copy, otherwise null.</summary>
    /// <param name="name">Empty for PC Pulse itself; a copy under test has a name of its own, see <see cref="NameFromArguments"/>.</param>
    public static SingleInstance? Acquire(string name = "")
    {
        var mutex = new Mutex(initiallyOwned: true, Named(MutexName, name), out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Named(ShowEventName, name));
        var instance = new SingleInstance(mutex, showEvent);
        instance._wait = ThreadPool.RegisterWaitForSingleObject(
            showEvent,
            static (state, _) => ((SingleInstance)state!).ShowRequested?.Invoke(),
            instance,
            Timeout.Infinite,
            executeOnlyOnce: false);
        return instance;
    }

    public static void SignalRunningInstance(string name = "")
    {
        if (EventWaitHandle.TryOpenExisting(Named(ShowEventName, name), out var showEvent))
        {
            using (showEvent)
            {
                showEvent.Set();
            }
        }
    }

    private static string Named(string baseName, string name) => name.Length > 0 ? baseName + "." + name : baseName;

    public void Dispose()
    {
        _wait?.Unregister(null);
        _showEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
