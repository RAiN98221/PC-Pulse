using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Settings;

namespace PCPulse;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Started as the reader that runs as administrator: no window, no settings, no tray,
        // and nothing else of the program runs. Any other command line with its switch is refused.
        if (args.Length > 0 && string.Equals(args[0], SensorHelper.Switch, StringComparison.OrdinalIgnoreCase))
        {
            Environment.ExitCode = SensorHelper.TryParse(args, out var pipe, out var dashboard)
                ? SensorHelper.Run(pipe, dashboard, AppContext.BaseDirectory)
                : 1;
            return;
        }

        // A second launch asks the running copy to show its window, then exits,
        // so there is only ever one tray icon.
        using var instance = SingleInstance.Acquire();
        if (instance is null)
        {
            SingleInstance.SignalRunningInstance();
            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(callbackParams =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App(instance, KioskOptions.Parse(args), SnapshotOptions.Parse(args), SimulationOptions.Parse(args), SettingsStore.FromArguments(args), StartupRegistration.FromArguments(args));
        });
    }
}
