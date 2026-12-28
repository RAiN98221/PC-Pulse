using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Settings;

/// <summary>A saved alarm or world clock on its Settings page, with the button that removes it.</summary>
public sealed partial class SavedRow : UserControl
{
    public SavedRow()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the row's Remove button is used.</summary>
    public event EventHandler? RemoveRequested;

    /// <summary>Shows an alarm.</summary>
    /// <param name="time">Its time as the clock shows times, such as <c>10:30 AM</c>.</param>
    public void ShowAlarm(string time)
    {
        AlarmIcon.Visibility = Visibility.Visible;
        TimeBox.Visibility = Visibility.Visible;
        Time.Text = time;
        AutomationProperties.SetName(this, time);
        AutomationProperties.SetName(Remove, $"Remove the {time} alarm");
    }

    /// <summary>Shows a world clock.</summary>
    /// <param name="detail">Its time zone and how far it is from here.</param>
    public void ShowClock(string name, string detail)
    {
        ClockIcon.Visibility = Visibility.Visible;
        NameText.Visibility = Visibility.Visible;
        DetailText.Visibility = Visibility.Visible;
        NameText.Text = name;
        DetailText.Text = detail;
        AutomationProperties.SetName(Remove, $"Remove the {name} clock");
    }

    private void OnRemove(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke(this, EventArgs.Empty);
}
