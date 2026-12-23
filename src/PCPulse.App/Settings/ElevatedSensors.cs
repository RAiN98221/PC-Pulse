using System.ComponentModel;
using System.Diagnostics;
using PCPulse.Monitoring;

namespace PCPulse.Settings;

/// <summary>How starting the administrator part went.</summary>
public enum ElevatedStart
{
    Started,

    /// <summary>The user answered No to Windows' prompt.</summary>
    Declined,

    Failed,
}

/// <summary>
/// Starts and stops the part of PC Pulse that runs as administrator, for "All temperature
/// sensors". It is this program started again as a reader (<see cref="SensorHelper"/>), through
/// Windows' own prompt, every time: nothing is set up that could start it without being asked.
/// The dashboard itself never has administrator rights.
/// </summary>
internal sealed class ElevatedSensors(SystemMonitor monitor) : IDisposable
{
    private const int ErrorCancelled = 1223;
    private ElevatedSensorFeed? _feed;

    /// <summary>Asks Windows to start the reader. Waits for the prompt to be answered, so not for the window's thread.</summary>
    public ElevatedStart Start()
    {
        Stop();
        var program = Environment.ProcessPath;
        var feed = new ElevatedSensorFeed();
        var arguments = SensorHelper.Arguments(feed.PipeName, Environment.ProcessId);
        if (program is null || arguments is null)
        {
            feed.Dispose();
            return ElevatedStart.Failed;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(program)
            {
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
            });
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
}
