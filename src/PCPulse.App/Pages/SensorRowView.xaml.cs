using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>One sensor on the Temperatures page.</summary>
public sealed partial class SensorRowView : UserControl
{
    // How strong the red behind a device at its limit is: a fifth.
    private const byte TintAlpha = 51;

    // How far the levels are lowered to stand on the line of the peak's digits, and how far
    // the reason a sensor can't be read is raised: it stands alone, lettered more closely.
    private const double LimitsDrop = 1.7, ReasonRise = 1;
    private const int LimitsSpacing = 60, ReasonSpacing = 20;

    private readonly SolidColorBrush _brush = new();
    private readonly SolidColorBrush _tint = new();
    private readonly Blinker _barBlink;
    private readonly Blinker _valueBlink;

    public SensorRowView()
    {
        InitializeComponent();
        Bar.Fill = _brush;
        Value.Ink = _brush;
        Tint.Background = _tint;

        // A hot device's bar and reading blink, as on the dashboard's card.
        _barBlink = new Blinker(this, Bar.LitPart, BlinkBeat.HotLow);
        _valueBlink = new Blinker(this, Value, BlinkBeat.HotLow);
    }

    /// <param name="compact">Leave out the second line, where many sensors have to fit.</param>
    public void Show(SensorRow row, bool compact)
    {
        var reading = row.Reading;
        SensorName.Text = reading.Name;
        BarFrom.Text = reading.BarStart.ToString(CultureInfo.InvariantCulture);
        BarTo.Text = reading.BarLimit.ToString(CultureInfo.InvariantCulture);
        Bar.Show(reading.IsAvailable ? reading.Bar : null, reading.WarningMark);

        // A sensor that can't be read keeps its three places, unlit.
        Value.IsUnlit = !reading.IsAvailable;
        Value.Text = reading.IsAvailable ? reading.Text : " °C";
        if (reading.Color is { } color)
        {
            _brush.Color = color.ToColor();
            _tint.Color = Windows.UI.Color.FromArgb(TintAlpha, color.R, color.G, color.B);
        }

        Tint.Visibility = reading.IsAvailable && reading.Level == UsageLevel.Attention ? Visibility.Visible : Visibility.Collapsed;
        _barBlink.On = _valueBlink.On = reading.IsHot;

        SecondLine.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Peak.Text = row.Peak;
        Peak.Visibility = row.Peak.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Limits.Text = row.Limits;
        Limits.Lower = row.Peak.Length > 0 ? LimitsDrop : -ReasonRise;
        Limits.CharacterSpacing = row.Peak.Length > 0 ? LimitsSpacing : ReasonSpacing;
        Custom.Visibility = row.IsCustom ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, $"{reading.Description}. {row.Peak} {row.Limits}".TrimEnd() + (row.IsCustom ? ", set by hand" : string.Empty));
    }

    /// <summary>Shows <paramref name="rows"/> in <paramref name="panel"/>, reusing the rows already there.</summary>
    public static void ShowAll(Panel panel, IReadOnlyList<SensorRow> rows, bool compact)
    {
        while (panel.Children.Count > rows.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        while (panel.Children.Count < rows.Count)
        {
            panel.Children.Add(new SensorRowView());
        }

        for (var i = 0; i < rows.Count; i++)
        {
            ((SensorRowView)panel.Children[i]).Show(rows[i], compact);
        }
    }
}
