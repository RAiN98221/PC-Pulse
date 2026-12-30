using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace PCPulse.Monitoring;

/// <summary>
/// What the sensor reader does. The reader is a program of its own, the only part of PC Pulse
/// that runs as administrator. It reads the processor's temperature through PawnIO, the hard
/// drives' from their SMART data and, on a Lenovo desktop, the CPU fan's speed from the PC's
/// firmware; it writes them to the dashboard's pipe once a second, and ends
/// when the dashboard does or the pipe closes. It takes no input: nothing is read from the pipe,
/// from a file other than the PawnIO module, or from a window.
/// </summary>
public static class SensorHelper
{
    /// <summary>The reader's file, beside the dashboard's.</summary>
    public const string ReaderFileName = "PCPulseSensorReader.exe";

    /// <summary>The reader's whole command line: <c>--sensor-helper &lt;pipe&gt; &lt;dashboard's process id&gt;</c>.</summary>
    public const string Switch = "--sensor-helper";

    /// <summary>Where the PawnIO module is, beside the program.</summary>
    public const string ModulePath = @"PawnIO\IntelMSR.bin";

    private const int MostDisks = 16;
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(60);

    // A fan is asked from the firmware, which is better not asked every second.
    private static readonly TimeSpan FanInterval = TimeSpan.FromSeconds(2);

    /// <summary>The arguments to start the reader with, or null if <paramref name="pipeName"/> isn't one of the dashboard's.</summary>
    public static string? Arguments(string pipeName, int dashboardProcessId) =>
        IsPipeName(pipeName) && dashboardProcessId > 0 ? $"{Switch} {pipeName} {dashboardProcessId}" : null;

    /// <summary>Whether a command line asks for the reader, and with what.</summary>
    public static bool TryParse(IReadOnlyList<string> args, out string pipeName, out int dashboardProcessId)
    {
        pipeName = string.Empty;
        dashboardProcessId = 0;
        if (args.Count != 3 || !string.Equals(args[0], Switch, StringComparison.Ordinal) || !IsPipeName(args[1]))
        {
            return false;
        }

        pipeName = args[1];
        return int.TryParse(args[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out dashboardProcessId) && dashboardProcessId > 0;
    }

    /// <summary>A pipe name as <see cref="ElevatedSensorFeed"/> makes them: a fixed prefix and 32 hexadecimal digits.</summary>
    public static bool IsPipeName(string name)
    {
        const string Prefix = "PCPulse.Sensors.";
        return name.Length == Prefix.Length + 32
            && name.StartsWith(Prefix, StringComparison.Ordinal)
            && name.AsSpan(Prefix.Length).IndexOfAnyExcept("0123456789abcdef") < 0;
    }

    /// <summary>Runs the reader until the dashboard ends or the pipe closes. Returns the process's exit code.</summary>
    public static int Run(string pipeName, int dashboardProcessId, string programFolder)
    {
        Process dashboard;
        try
        {
            dashboard = Process.GetProcessById(dashboardProcessId);
        }
        catch (ArgumentException)
        {
            return 2;
        }

        using (dashboard)
        using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Anonymous))
        {
            try
            {
                pipe.Connect(5000);
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
            {
                return 3;
            }

            using var cpu = IntelCpuTemperature.Open(Path.Combine(programFolder, ModulePath));
            using var fans = LenovoFans.Open();
            var nextFanRead = TimeSpan.Zero;
            var disks = new DiskTemperatures();
            var diskReadings = new List<ElevatedReading>();
            var nextDiskRead = TimeSpan.Zero;
            var started = Stopwatch.GetTimestamp();
            var text = new StringBuilder();
            try
            {
                while (!dashboard.HasExited)
                {
                    text.Clear();
                    if (cpu?.Read() is { } processor)
                    {
                        text.Append(SensorWire.Format(new(TemperatureSensorKind.Cpu, 0, processor.Celsius, processor.Limit))).Append('\n');
                    }

                    var now = Stopwatch.GetElapsedTime(started);
                    if (fans is not null && now >= nextFanRead)
                    {
                        nextFanRead = now + FanInterval;
                        if (fans.ReadCpuFan() is { } rpm)
                        {
                            text.Append(SensorWire.FormatFan(0, rpm)).Append('\n');
                        }
                    }

                    // Hard drives change slowly and are better left alone: once a minute.
                    if (now >= nextDiskRead)
                    {
                        nextDiskRead = now + DiskInterval;
                        diskReadings.Clear();
                        for (var disk = 0; disk < MostDisks; disk++)
                        {
                            // Drives any user can read are sent too; the dashboard only uses what it can't read itself.
                            if (disks.Read(disk) is { Availability: TemperatureAvailability.Available } result)
                            {
                                diskReadings.Add(new(TemperatureSensorKind.Disk, disk, result.Temperature.Celsius, 0));
                            }
                        }

                        foreach (var reading in diskReadings)
                        {
                            text.Append(SensorWire.Format(reading)).Append('\n');
                        }
                    }

                    // With nothing to report, an empty line: writing is how the reader learns that the
                    // dashboard has closed the pipe, and it must not outlive the setting that started it.
                    if (text.Length == 0)
                    {
                        text.Append('\n');
                    }

                    pipe.Write(Encoding.ASCII.GetBytes(text.ToString()));
                    pipe.Flush();

                    dashboard.WaitForExit(1000);
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // The dashboard closed the pipe.
            }
        }

        return 0;
    }
}
