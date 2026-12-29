using Microsoft.UI.Dispatching;

namespace PCPulse;

/// <summary>
/// Work for the window's thread whose errors are written to the crash log, see
/// <see cref="CrashLog.Run"/>. Everything the app queues or runs from a timer goes through here.
/// </summary>
internal static class LoggedWork
{
    /// <summary>Queues <paramref name="work"/> for the queue's thread.</summary>
    public static bool Post(this DispatcherQueue queue, Action work) => queue.TryEnqueue(() => CrashLog.Run(work));

    /// <summary>Runs <paramref name="work"/> at each tick of the timer.</summary>
    public static void OnTick(this DispatcherQueueTimer timer, Action work) => timer.Tick += (_, _) => CrashLog.Run(work);
}
