using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Settings;

namespace PCPulse;

public partial class App : Application
{
    private readonly SingleInstance _instance;
    private readonly KioskOptions _options;
    private readonly SnapshotOptions? _snapshot;
    private readonly SimulationOptions _simulation;
    private readonly SettingsStore _settings;
    private readonly SystemMonitor _monitor = new();
    private readonly List<IDisposable> _subscriptions = [];
    private DispatcherQueue? _dispatcher;
    private MainWindow? _window;
    private Tray? _tray;

    public App(SingleInstance instance, KioskOptions options, SnapshotOptions? snapshot, SimulationOptions simulation, SettingsStore settings)
    {
        _settings = settings;
        _instance = instance;
        _options = options;
        _snapshot = snapshot;
        _simulation = simulation;
        InitializeComponent();
        UnhandledException += (_, e) => CrashLog.Write(e.Exception);
        MonitorLog.Sink = CrashLog.Note;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        _window = new MainWindow(_options, _monitor, _simulation, _settings);
        _tray = new Tray(ShowMainWindow, Quit);
        _instance.ShowRequested += () => _dispatcher.TryEnqueue(ShowMainWindow);

        // With the dashboard closed to the notification area, an alarm shows as a notification instead.
        _window.AlarmRang += (_, time) =>
        {
            if (!_window.IsShowing)
            {
                _tray?.Notify("Alarm", time);
            }
        };

        // The tray tooltip always shows CPU and memory, so those two are always sampled.
        _monitor.Sampled += (_, _) => _dispatcher.TryEnqueue(UpdateTrayToolTip);
        _subscriptions.Add(_monitor.Subscribe(Metric.Cpu));
        _subscriptions.Add(_monitor.Subscribe(Metric.Memory));

        _window.ShowAtStartup();
        if (_snapshot is not null)
        {
            _ = SaveSnapshotsAsync(_window, _snapshot);
        }
    }

    private static async Task SaveSnapshotsAsync(MainWindow window, SnapshotOptions snapshot)
    {
        try
        {
            await Task.Delay(snapshot.After);
            for (var frame = 0; frame < snapshot.Frames; frame++)
            {
                if (frame > 0)
                {
                    await Task.Delay(SnapshotOptions.FrameGap);
                }

                await window.SaveSnapshotAsync(snapshot.FramePath(frame));
            }
        }
        catch (Exception ex)
        {
            CrashLog.Note("Saving the snapshot failed.", ex);
        }
    }

    private void ShowMainWindow() => _window?.ShowAndActivate();

    private void UpdateTrayToolTip()
    {
        if (_tray is null || _monitor.Cpu is not { } cpu || _monitor.Memory is not { } memory)
        {
            return;
        }

        _tray.SetToolTip(string.Format(
            CultureInfo.CurrentCulture,
            "PC Pulse\nCPU {0:0}%  ·  Memory {1:0}%",
            cpu.Usage * 100,
            memory.Usage * 100));
    }

    private void Quit()
    {
        // Remove the tray icon first, so it doesn't linger until the mouse passes over it.
        _tray?.Dispose();
        _tray = null;
        _subscriptions.ForEach(static s => s.Dispose());
        _monitor.Dispose();
        _window?.CloseForQuit();
        Exit();
    }
}
