using System.Globalization;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Charts;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>One sensor's last minute on the Temperatures page.</summary>
public sealed partial class TemperatureStrip : UserControl
{
    private readonly SolidColorBrush _brush = new();

    public TemperatureStrip()
    {
        InitializeComponent();
        Graph.Stroke = _brush;
    }

    public void Show(SensorRow row)
    {
        var reading = row.Reading;
        SensorName.Text = reading.Name;
        Note.Text = row.GraphNote;
        ScaleTop.Text = reading.BarLimit.ToString(CultureInfo.InvariantCulture);
        ScaleBottom.Text = TemperatureReading.BarFloor.ToString(CultureInfo.InvariantCulture);
        if (reading.Color is { } color)
        {
            _brush.Color = color.ToColor();
        }

        // The whole trace has the colour of the reading now, as the sensor's level bar has.
        Graph.Mark = reading.WarningMark;
        Graph.Show(reading.IsAvailable ? new[] { row.Levels } : Array.Empty<IReadOnlyList<float>>(), ChartScale.Percent);
        AutomationProperties.SetName(Graph, reading.IsAvailable
            ? $"{reading.Name} over the last 60 seconds, {TemperatureReading.BarFloor} to {reading.BarLimit} degrees"
            : reading.Description);
    }
}
