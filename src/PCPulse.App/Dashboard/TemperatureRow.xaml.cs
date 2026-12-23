using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace PCPulse.Dashboard;

/// <summary>One sensor on the Temperatures card.</summary>
public sealed partial class TemperatureRow : UserControl
{
    /// <summary>The height of a full-size row.</summary>
    public const double FullHeight = 44;

    // How strong the red behind a device at its limit is: a fifth.
    private const byte TintAlpha = 51;

    private const double NameSize = 24, ValueSize = 31.2, EndSize = 16, FromWidth = 22, ToWidth = 30;

    private static readonly UISettings UserSettings = new();
    private readonly SolidColorBrush _brush = new();
    private readonly SolidColorBrush _tint = new();
    private bool _hot;

    public TemperatureRow()
    {
        InitializeComponent();
        Fill.Background = _brush;
        Value.Foreground = _brush;
        Tint.Background = _tint;
        Loaded += (_, _) => ApplyBlink();
        Unloaded += (_, _) => Blink.Stop();
    }

    /// <summary>Shows a reading.</summary>
    /// <param name="size">1 for the full-size row; less where more rows have to fit.</param>
    public void Show(TemperatureReading reading, double size)
    {
        Height = FullHeight * size;
        SensorName.FontSize = NameSize * size;
        Value.FontSize = NoValue.FontSize = ValueSize * size;
        BarFrom.FontSize = BarTo.FontSize = EndSize * size;
        FromColumn.Width = new GridLength(FromWidth * size);
        ToColumn.Width = new GridLength(ToWidth * size);

        SensorName.Text = reading.Name;
        BarFrom.Text = TemperatureReading.BarFloor.ToString(System.Globalization.CultureInfo.InvariantCulture);
        BarTo.Text = reading.BarLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        FilledPart.Width = new GridLength(reading.Bar, GridUnitType.Star);
        EmptyPart.Width = new GridLength(1 - reading.Bar, GridUnitType.Star);
        BelowWarning.Width = new GridLength(reading.WarningMark, GridUnitType.Star);
        AboveWarning.Width = new GridLength(1 - reading.WarningMark, GridUnitType.Star);

        if (reading.Color is { } color)
        {
            Value.Text = reading.Text;
            _brush.Color = color.ToColor();
            _tint.Color = Windows.UI.Color.FromArgb(TintAlpha, color.R, color.G, color.B);
        }

        Tint.Visibility = reading.IsAvailable && reading.Level == UsageLevel.Attention ? Visibility.Visible : Visibility.Collapsed;

        Fill.Visibility = Value.Visibility = reading.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
        NoValue.Visibility = reading.IsAvailable ? Visibility.Collapsed : Visibility.Visible;

        if (_hot != reading.IsHot)
        {
            _hot = reading.IsHot;
            ApplyBlink();
        }
    }

    // A hot device's bar and reading blink. With animations turned off in Windows they stay
    // lit: their colour already says how hot it is.
    private void ApplyBlink()
    {
        Blink.Stop();
        if (_hot && UserSettings.AnimationsEnabled)
        {
            BlinkBeat.Begin(Blink);
        }
    }
}
