namespace PCPulse;

/// <summary>
/// Keeps one copy of PC Pulse per Windows session. The first copy holds a named
/// mutex and waits on a named event; a later copy sets the event and exits.
/// </summary>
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

    /// <summary>Returns the instance if this is the first copy, otherwise null.</summary>
    public static SingleInstance? Acquire()
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return null;
        }

        var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var instance = new SingleInstance(mutex, showEvent);
        instance._wait = ThreadPool.RegisterWaitForSingleObject(
            showEvent,
            static (state, _) => ((SingleInstance)state!).ShowRequested?.Invoke(),
            instance,
            Timeout.Infinite,
            executeOnlyOnce: false);
        return instance;
    }

    public static void SignalRunningInstance()
    {
        if (EventWaitHandle.TryOpenExisting(ShowEventName, out var showEvent))
        {
            using (showEvent)
            {
                showEvent.Set();
            }
        }
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _showEvent.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
