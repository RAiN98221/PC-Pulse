using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Clock;

namespace PCPulse.Settings;

/// <summary>A time of day on the 24-hour clock, chosen from a list of hours and a list of minutes.</summary>
public sealed class TimeField : UserControl
{
    private static readonly string[] Hours = Enumerable.Range(0, 24).Select(static hour => hour.ToString("00", CultureInfo.InvariantCulture)).ToArray();
    private static readonly string[] Minutes = Enumerable.Range(0, 60).Select(static minute => minute.ToString("00", CultureInfo.InvariantCulture)).ToArray();

    private readonly ComboBox _hour = NewList(Hours, "Hour");
    private readonly ComboBox _minute = NewList(Minutes, "Minute");
    private bool _setting;
    private string _label = string.Empty;

    public TimeField()
    {
        IsTabStop = false;
        VerticalAlignment = VerticalAlignment.Center;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(_hour);
        row.Children.Add(_minute);
        Content = row;
        _hour.SelectionChanged += OnChosen;
        _minute.SelectionChanged += OnChosen;
        Label = "Time";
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
            AutomationProperties.SetName(_hour, value + " hour");
            AutomationProperties.SetName(_minute, value + " minute");
        }
    }

    /// <summary>Gets or sets whether the time starts out not chosen, as for an alarm still to be added.</summary>
    public bool Optional { get; set; }

    /// <summary>Gets or sets the time as <c>HH:MM</c>; empty while an hour or a minute isn't chosen.</summary>
    public string Value
    {
        get => _hour.SelectedIndex >= 0 && _minute.SelectedIndex >= 0 ? $"{Hours[_hour.SelectedIndex]}:{Minutes[_minute.SelectedIndex]}" : string.Empty;
        set
        {
            _setting = true;
            var valid = ClockTime.IsValid(value);
            _hour.SelectedIndex = valid ? ClockTime.Minutes(value) / 60 : -1;
            _minute.SelectedIndex = valid ? ClockTime.Minutes(value) % 60 : -1;
            _setting = false;
        }
    }

    private static ComboBox NewList(string[] items, string placeholder) => new()
    {
        ItemsSource = items,
        PlaceholderText = placeholder,
        Style = (Style)Application.Current.Resources["SettingsListStyle"],
    };

    private void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_setting)
        {
            Changed?.Invoke(this, new RoutedEventArgs());
        }
    }
}
