using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Dashboard;

/// <summary>One sensor on the Temperatures card.</summary>
public sealed partial class TemperatureRow : UserControl
{
    private const double FullHeight = 44, NameSize = 24, ValueSize = 31.2;

    private readonly SolidColorBrush _brush = new();

    public TemperatureRow()
    {
        InitializeComponent();
        Fill.Background = _brush;
        Value.Foreground = _brush;
    }

    /// <summary>Shows a reading.</summary>
    /// <param name="size">1 for the full-size row; less where more rows have to fit.</param>
    public void Show(TemperatureReading reading, double size)
    {
        Height = FullHeight * size;
        SensorName.FontSize = NameSize * size;
        Value.FontSize = NoValue.FontSize = ValueSize * size;

        SensorName.Text = reading.Name;
        FilledPart.Width = new GridLength(reading.Bar, GridUnitType.Star);
        EmptyPart.Width = new GridLength(1 - reading.Bar, GridUnitType.Star);
        BelowWarning.Width = new GridLength(reading.WarningMark, GridUnitType.Star);
        AboveWarning.Width = new GridLength(1 - reading.WarningMark, GridUnitType.Star);

        if (reading.Color is { } color)
        {
            Value.Text = reading.Text;
            _brush.Color = color.ToColor();
        }

        Fill.Visibility = Value.Visibility = reading.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
        NoValue.Visibility = reading.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
    }
}
