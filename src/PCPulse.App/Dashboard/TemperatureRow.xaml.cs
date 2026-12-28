using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Dashboard;

/// <summary>One sensor on the Temperatures card.</summary>
public sealed partial class TemperatureRow : UserControl
{
    /// <summary>The height of a full-size row.</summary>
    public const double FullHeight = 44;

    // How strong the red behind a device at its limit is: a fifth.
    private const byte TintAlpha = 51;

    private const double NameSize = 22, DigitHeight = 30, UnitSize = 22, EndSize = 16, FromWidth = 22, ToWidth = 30;

    private readonly SolidColorBrush _brush = new();
    private readonly SolidColorBrush _tint = new();
    private readonly Blinker _barBlink;
    private readonly Blinker _valueBlink;

    public TemperatureRow()
    {
        InitializeComponent();
        Bar.Fill = _brush;
        Value.Ink = _brush;
        Tint.Background = _tint;

        // A hot device's bar and reading blink. With animations turned off in Windows they stay
        // lit: their colour already says how hot it is.
        _barBlink = new Blinker(this, Bar.LitPart, BlinkBeat.HotLow);
        _valueBlink = new Blinker(this, Value, BlinkBeat.HotLow);
    }

    /// <summary>Shows a reading.</summary>
    /// <param name="size">1 for the full-size row; less where more rows have to fit.</param>
    public void Show(TemperatureReading reading, double size)
    {
        Height = FullHeight * size;
        SensorName.FontSize = NameSize * size;
        Value.DigitHeight = DigitHeight * size;
        Value.UnitSize = UnitSize * size;
        BarFrom.FontSize = BarTo.FontSize = EndSize * size;
        FromColumn.Width = new GridLength(FromWidth * size);
        ToColumn.Width = new GridLength(ToWidth * size);

        SensorName.Text = ReadoutText.Caps(reading.Name);
        BarFrom.Text = TemperatureReading.BarFloor.ToString(CultureInfo.InvariantCulture);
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
    }
}
