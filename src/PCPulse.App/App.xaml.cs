using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace PCPulse;

public partial class App : Application
{
    private readonly SingleInstance _instance;
    private DispatcherQueue? _dispatcher;
    private MainWindow? _window;
    private Tray? _tray;

    public App(SingleInstance instance)
    {
        _instance = instance;
        InitializeComponent();
        UnhandledException += (_, e) => CrashLog.Write(e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        _window = new MainWindow();
        _tray = new Tray(ShowMainWindow, Quit);
        _instance.ShowRequested += () => _dispatcher.TryEnqueue(ShowMainWindow);
        ShowMainWindow();
    }

    private void ShowMainWindow() => _window?.ShowAndActivate();

    private void Quit()
    {
        // Remove the tray icon first, so it doesn't linger until the mouse passes over it.
        _tray?.Dispose();
        _tray = null;
        _window?.CloseForQuit();
        Exit();
    }
}
