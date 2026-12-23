using PCPulse.Monitoring;

namespace PCPulse.SensorReader;

/// <summary>
/// The reader that runs as administrator. It does one thing, with one command line, and takes no
/// other input: see <see cref="SensorHelper"/>. Any other command line is refused.
/// </summary>
public static class Program
{
    private static int Main(string[] args) =>
        SensorHelper.TryParse(args, out var pipe, out var dashboard)
            ? SensorHelper.Run(pipe, dashboard, AppContext.BaseDirectory)
            : 1;
}
