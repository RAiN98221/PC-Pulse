using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.ProgressiveDay;
using PCPulse.Settings;

namespace PCPulse;

public partial class App : Application
{
    private readonly SingleInstance _instance;
    private readonly KioskOptions _options;
    private readonly SnapshotOptions? _snapshot;
    private readonly SimulationOptions _simulation;
    private readonly SettingsStore _settings;
    private readonly StartupRegistration _startup;
    private readonly SystemMonitor _monitor = new();
    private readonly List<IDisposable> _subscriptions = [];
    private readonly ElevatedSensors _sensors;
    private bool _sensorsOn;
    private DispatcherQueue? _dispatcher;
    private MainWindow? _window;
    private Tray? _tray;
    private AlarmWindow? _alarmWindow;

    public App(SingleInstance instance, KioskOptions options, SnapshotOptions? snapshot, SimulationOptions simulation, SettingsStore settings, StartupRegistration startup)
    {
        _settings = settings;
        _startup = startup;
        _instance = instance;
        _options = options;
        _snapshot = snapshot;
        _simulation = simulation;
        _sensors = new(_monitor);
        InitializeComponent();
        UnhandledException += (_, e) => CrashLog.Write(e.Exception);

        // An error on a thread of the app's own, or in a message from Windows, ends the program too.
        AppDomain.CurrentDomain.UnhandledException += static (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                CrashLog.Write(exception);
            }
        };
        TaskScheduler.UnobservedTaskException += static (_, e) => CrashLog.Note("A task failed and nothing looked at its error.", e.Exception);
        MonitorLog.Sink = CrashLog.Note;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        _window = new MainWindow(_options, _monitor, _simulation, _settings, _startup);
        _tray = new Tray(ShowMainWindow, ShowSettings, () => _window.SetFullScreen(!_window.FullScreen), Quit, _window.FullScreen);
        _window.FullScreenChanged += (_, _) => _tray?.SetFullScreen(_window.FullScreen);
        if (_settings.UnreadableCopy is { } copy)
        {
            CrashLog.Note($"The settings file could not be read; the defaults are used. It was kept as {copy}", null);
            _tray.Notify("Settings", $"The settings file could not be read, so PC Pulse started with its defaults. What it held was kept as {Path.GetFileName(copy)}.");
        }
        _instance.ShowRequested += () => _dispatcher.Post(ShowMainWindow);

        // Besides the dashboard's banner, an alarm shows a notification and, unless turned off, a small window.
        _window.AlarmRang += (_, alarm) =>
        {
            _tray?.Notify(alarm.Content.Announcement, alarm.Summary);
            if (_window.Settings.Clock.AlarmWindow)
            {
                ShowAlarmWindow(alarm);
            }
        };
        _window.AlarmStopped += (_, _) => _alarmWindow?.Close();

        // The tray tooltip always shows CPU and memory, so those two are always sampled.
        _monitor.Sampled += (_, _) => _dispatcher.Post(UpdateTrayToolTip);
        _subscriptions.Add(_monitor.Subscribe(Metric.Cpu));
        _subscriptions.Add(_monitor.Subscribe(Metric.Memory));

        _window.ShowAtStartup();

        _sensors.Ended += (_, _) => _dispatcher.Post(OnSensorReaderEnded);

        // "All temperature sensors": asked for now, and again whenever the setting is turned on.
        _window.SettingsChanged += (_, _) => ApplySensorsSetting();
        ApplySensorsSetting();
        if (_options.OpenSettings)
        {
            _window.ShowSettings(_options.SettingsSection);
        }

        if (_snapshot is not null)
        {
            // An alarm's window gets a picture of its own (-alarm).
            Func<string, Task> save = _window.SaveSnapshotAsync;
            _ = SaveSnapshotsAsync(
                async path =>
                {
                    if (_alarmWindow is { } alarm)
                    {
                        await alarm.SaveSnapshotAsync(SnapshotOptions.Beside(path, "-alarm"));
                    }

                    await save(path);
                },
                _snapshot);
        }
    }

    private static async Task SaveSnapshotsAsync(Func<string, Task> save, SnapshotOptions snapshot)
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

                await save(snapshot.FramePath(frame));
            }
        }
        catch (Exception ex)
        {
            CrashLog.Note("Saving the snapshot failed.", ex);
        }
    }

    private void ApplySensorsSetting()
    {
        var wanted = _window?.Settings.AllTemperatureSensors == true;
        if (wanted == _sensorsOn)
        {
            return;
        }

        _sensorsOn = wanted;
        if (!wanted)
        {
            _sensors.Stop();
            return;
        }

        // Windows' prompt is waited for away from the window's thread, so the dashboard keeps running.
        // It is asked for in the dashboard's name, so that it opens in front and not as a button
        // blinking in the taskbar.
        var dashboard = _window is { } window ? WinRT.Interop.WindowNative.GetWindowHandle(window) : 0;
        _ = Task.Run(() =>
        {
            var outcome = _sensors.Start(dashboard);
            _dispatcher?.Post(() =>
            {
                if (!_sensorsOn)
                {
                    // Turned off again while the prompt was open.
                    _sensors.Stop();
                }
                else if (outcome != ElevatedStart.Started)
                {
                    _tray?.Notify("Temperature sensors", SensorsMessage(outcome));
                }
            });
        });
    }

    private static string SensorsMessage(ElevatedStart outcome) => outcome switch
    {
        ElevatedStart.Declined =>
            "Windows' prompt was declined, so the CPU and hard drive temperatures stay hidden. PC Pulse asks again when it next starts.",
        ElevatedStart.UnsafeFolder =>
            "PC Pulse has to be in a folder only administrators can change, such as Program Files, before it asks for administrator rights. The CPU and hard drive temperatures stay hidden.",
        ElevatedStart.NoConnection =>
            "The sensor reader started but could not reach the dashboard, so the CPU and hard drive temperatures stay hidden. The prompt has to be approved from your own account.",
        _ => "The reader for the CPU and hard drive temperatures couldn't be started.",
    };

    // The reader went away while the setting is on: say so, since the readings stop without a sign.
    private void OnSensorReaderEnded()
    {
        if (_sensorsOn)
        {
            _sensors.Stop();
            _tray?.Notify(
                "Temperature sensors",
                "The sensor reader has stopped, so the CPU and hard drive temperatures are hidden. Turn All temperature sensors off and on again to restart it.");
        }
    }

    private void ShowMainWindow() => _window?.ShowAndActivate();

    // The settings are pages of the dashboard, so asking for them brings the dashboard forward.
    private void ShowSettings() => _window?.ShowSettings();

    // One window, which a newer alarm takes over.
    private void ShowAlarmWindow(AlarmNotice alarm)
    {
        if (_window is null)
        {
            return;
        }

        if (_alarmWindow is null)
        {
            _alarmWindow = new AlarmWindow();
            _alarmWindow.Dismissed += (_, _) => _window.DismissAlarm();
            _alarmWindow.Closed += (_, _) =>
            {
                _alarmWindow = null;
                _window.DismissAlarm();
            };
        }

        _alarmWindow.Show(alarm, _window.ElementTheme);
    }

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
        _alarmWindow?.Close();
        _sensors.Dispose();
        _monitor.Dispose();
        _window?.CloseForQuit();
        Exit();
    }
}
