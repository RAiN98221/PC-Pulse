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
        // A second launch asks the running copy to show its window, then exits,
        // so there is only ever one tray icon.
        var name = SingleInstance.NameFromArguments(args);
        using var instance = SingleInstance.Acquire(name);
        if (instance is null)
        {
            SingleInstance.SignalRunningInstance(name);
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
