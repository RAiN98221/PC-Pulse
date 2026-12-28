using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Clock;

namespace PCPulse.Settings;

/// <summary>A time of day on the 24-hour clock, chosen from a list of hours and a list of minutes.</summary>
public sealed partial class TimeField : UserControl
{
    private static readonly string[] Hours = Enumerable.Range(0, 24).Select(static hour => hour.ToString("00", CultureInfo.InvariantCulture)).ToArray();
    private static readonly string[] Minutes = Enumerable.Range(0, 60).Select(static minute => minute.ToString("00", CultureInfo.InvariantCulture)).ToArray();

    private bool _setting;
    private string _label = string.Empty;

    public TimeField()
    {
        InitializeComponent();
        _setting = true;
        Hour.ItemsSource = Hours;
        Minute.ItemsSource = Minutes;
        _setting = false;
        Label = "Time";
        ShowUnlit();
    }

    /// <summary>Raised when the user picks an hour or a minute.</summary>
    public event RoutedEventHandler? Changed;

    /// <summary>Gets or sets what the time is, for the names a screen reader gives the two lists.</summary>
    public string Label
    {
        get => _label;
        set
        {
            _label = value;
            AutomationProperties.SetName(Hour, value + " hour");
            AutomationProperties.SetName(Minute, value + " minute");
        }
    }

    /// <summary>Gets or sets the time as <c>HH:MM</c>; empty while an hour or a minute isn't chosen.</summary>
    public string Value
    {
        get => Hour.SelectedIndex >= 0 && Minute.SelectedIndex >= 0 ? $"{Hours[Hour.SelectedIndex]}:{Minutes[Minute.SelectedIndex]}" : string.Empty;
        set
        {
            _setting = true;
            var valid = ClockTime.IsValid(value);
            Hour.SelectedIndex = valid ? ClockTime.Minutes(value) / 60 : -1;
            Minute.SelectedIndex = valid ? ClockTime.Minutes(value) % 60 : -1;
            _setting = false;
            ShowUnlit();
        }
    }

    // The digits of a list in which nothing is chosen: all unlit.
    private void ShowUnlit()
    {
        NoHour.Visibility = Hour.SelectedIndex < 0 ? Visibility.Visible : Visibility.Collapsed;
        NoMinute.Visibility = Minute.SelectedIndex < 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        ShowUnlit();
        if (!_setting)
        {
            Changed?.Invoke(this, new RoutedEventArgs());
        }
    }
}
