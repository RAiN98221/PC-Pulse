using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using PCPulse.Diagnostics;
using PCPulse.Monitoring;

namespace PCPulse.Settings;

/// <summary>How starting the sensor reader went.</summary>
public enum ElevatedStart
{
    Started,

    /// <summary>The user answered No to Windows' prompt.</summary>
    Declined,

    /// <summary>PC Pulse is in a folder that others than administrators can change, so nothing was asked for.</summary>
    UnsafeFolder,

    /// <summary>The reader was started but never reached the dashboard, as when another account approved the prompt.</summary>
    NoConnection,

    Failed,
}

/// <summary>
/// Starts and stops the sensor reader, for "All temperature sensors". The reader is a small
/// program of its own beside the dashboard (<see cref="SensorHelper"/>), the only part that runs
/// as administrator, and it is started through Windows' own prompt every time: nothing is set
/// up that could start it without being asked. The dashboard itself never has administrator rights.
/// </summary>
internal sealed class ElevatedSensors(SystemMonitor monitor) : IDisposable
{
    private const int ErrorCancelled = 1223;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
    private ElevatedSensorFeed? _feed;

    /// <summary>Raised, on another thread, when a running reader goes away by itself.</summary>
    public event EventHandler? Ended;

    /// <summary>
    /// Asks Windows to start the reader. Waits for the prompt to be answered and for the reader
    /// to connect, so not for the window's thread.
    /// </summary>
    /// <param name="window">
    /// The dashboard's window, if it has one. Windows opens its prompt in front only for the
    /// program the user is in; for any other the prompt waits as a blinking taskbar button, as it
    /// would when PC Pulse starts with Windows. So the dashboard comes to the front first, as far
    /// as Windows lets it, and the request is made in its name.
    /// </param>
    public ElevatedStart Start(nint window = 0)
    {
        Stop();
        var folder = AppContext.BaseDirectory;
        var program = Path.Combine(folder, SensorHelper.ReaderFileName);
        if (!File.Exists(program))
        {
            CrashLog.Note($"The sensor reader is missing: {program}", null);
            return ElevatedStart.Failed;
        }

        // Administrator rights are only asked for a reader that no other program could have replaced.
        if (ProgramFolder.FirstUnsafePath(folder) is { } unsafePath)
        {
            CrashLog.Note($"The sensor reader was not started: others than administrators can change {unsafePath}", null);
            return ElevatedStart.UnsafeFolder;
        }

        var feed = new ElevatedSensorFeed();
        var arguments = SensorHelper.Arguments(feed.PipeName, Environment.ProcessId);
        if (arguments is null)
        {
            feed.Dispose();
            return ElevatedStart.Failed;
        }

        try
        {
            var start = new ProcessStartInfo(program)
            {
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = folder,
            };
            if (window != 0 && IsWindowVisible(window))
            {
                SetForegroundWindow(window);

                // The window a request is made for is only passed on together with this.
                start.ErrorDialog = true;
                start.ErrorDialogParentHandle = window;
            }

            using var process = Process.Start(start);
        }
        catch (Win32Exception ex)
        {
            feed.Dispose();
            return ex.NativeErrorCode == ErrorCancelled ? ElevatedStart.Declined : ElevatedStart.Failed;
        }
        catch (InvalidOperationException)
        {
            feed.Dispose();
            return ElevatedStart.Failed;
        }

        // The pipe is for this user only. A reader approved with another account's password can't
        // open it and ends; without this wait the dashboard would never learn that nothing is coming.
        if (!feed.WaitForConnection(ConnectTimeout))
        {
            feed.Dispose();
            return ElevatedStart.NoConnection;
        }

        feed.Ended += (_, _) => Ended?.Invoke(this, EventArgs.Empty);
        _feed = feed;
        monitor.ElevatedReadings = feed;
        return ElevatedStart.Started;
    }

    /// <summary>Closes the pipe, which ends the reader.</summary>
    public void Stop()
    {
        monitor.ElevatedReadings = null;
        _feed?.Dispose();
        _feed = null;
    }

    public void Dispose() => Stop();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);
}
