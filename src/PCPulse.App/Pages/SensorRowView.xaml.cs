using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>One sensor on the Temperatures page.</summary>
public sealed partial class SensorRowView : UserControl
{
    private readonly SolidColorBrush _brush = new();

    public SensorRowView()
    {
        InitializeComponent();
        Fill.Background = _brush;
        Value.Foreground = _brush;
    }

    public void Show(SensorRow row)
    {
        var reading = row.Reading;
        SensorName.Text = reading.Name;
        FilledPart.Width = new GridLength(reading.Bar, GridUnitType.Star);
        EmptyPart.Width = new GridLength(1 - reading.Bar, GridUnitType.Star);
        if (reading.Color is { } color)
        {
            Value.Text = reading.Text;
            _brush.Color = color.ToColor();
        }

        Fill.Visibility = Value.Visibility = reading.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
        NoValue.Visibility = reading.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
        Note.Text = row.Note;
        AutomationProperties.SetName(this, reading.Description + ". " + row.Note);
    }

    /// <summary>Shows <paramref name="rows"/> in <paramref name="panel"/>, reusing the rows already there.</summary>
    public static void ShowAll(Panel panel, IReadOnlyList<SensorRow> rows)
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
            ((SensorRowView)panel.Children[i]).Show(rows[i]);
        }
    }
}
