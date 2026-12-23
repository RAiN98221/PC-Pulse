using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using PCPulse.Kiosk;
using Windows.UI.ViewManagement;

namespace PCPulse.ProgressiveDay;

/// <summary>
/// A ringing alarm in a small window at the top right of the main display, kept above other
/// windows, for when nobody is looking at the dashboard. It doesn't take the keyboard from
/// whatever is being worked in, and its background blinks in the alarm's red to be noticed. Dismissing it, or
/// closing it, also stops the dashboard's banner.
/// </summary>
public sealed partial class AlarmWindow : Window
{
    private const double Ghost = 0.25;

    private static readonly UISettings UserSettings = new();

    public AlarmWindow()
    {
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "PCPulse.ico"));
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
        }

        WindowPlacement.TopRight(this, 400, 216, margin: 16);
        Closed += (_, _) => Blink.Stop();
    }

    /// <summary>Raised when Dismiss is pressed.</summary>
    public event EventHandler? Dismissed;

    /// <summary>Shows an alarm, in place of the one that was showing if there was one.</summary>
    public void Show(AlarmNotice alarm, ElementTheme theme)
    {
        Root.RequestedTheme = theme;
        var content = alarm.Content;
        Digits.Text = content.Digits;
        Meridiem.Visibility = content.Hour12 ? Visibility.Visible : Visibility.Collapsed;

        // The one of AM and PM that isn't lit is a ghost of the other.
        Am.Opacity = content.IsAfternoon ? Ghost : 1;
        Pm.Opacity = content.IsAfternoon ? 1 : Ghost;
        Summary.Text = alarm.Summary;
        AutomationProperties.SetName(Heading, content.Announcement);
        StartBlinking();
        AppWindow.Show(activateWindow: false);
        FrameworkElementAutomationPeer.FromElement(Heading)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>Saves a picture of the window as a PNG file.</summary>
    public Task SaveSnapshotAsync(string path) => PCPulse.Diagnostics.Picture.SaveAsync(Root, path);

    /// <summary>
    /// The window blinks from the start for each alarm. With animations turned off in Windows
    /// the tint stays on, steady.
    /// </summary>
    private void StartBlinking()
    {
        Blink.Stop();
        if (UserSettings.AnimationsEnabled)
        {
            Blink.Begin();
        }
        else
        {
            Alert.Opacity = 1;
        }
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => Dismissed?.Invoke(this, EventArgs.Empty);
}
