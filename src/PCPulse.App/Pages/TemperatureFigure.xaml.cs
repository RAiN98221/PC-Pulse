using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>The temperature of the device a detail page is about.</summary>
public sealed partial class TemperatureFigure : UserControl
{
    private readonly SolidColorBrush _brush = new();

    public TemperatureFigure()
    {
        InitializeComponent();
        Reading.Ink = _brush;
    }

    /// <summary>Gets or sets what the reading is of; <c>Temperature</c> unless set.</summary>
    public string Label
    {
        get => Reading.Label;
        set => Reading.Label = value;
    }

    /// <summary>Sets whether the lines start at the left edge, for a reading at the left of the page.</summary>
    public bool IsLeftAligned
    {
        set => Reading.IsRightAligned = !value;
    }

    /// <summary>Gets whether the reading has a line under it saying why it can't be taken, which takes room from the page.</summary>
    public bool HasNote => Visibility == Visibility.Visible && Reading.HasNote;

    /// <summary>Shows a reading; with none, the figure is hidden.</summary>
    public void Show(TemperatureReading? reading)
    {
        Visibility = reading is null ? Visibility.Collapsed : Visibility.Visible;
        if (reading is null)
        {
            return;
        }

        if (reading.Color is { } color)
        {
            _brush.Color = color.ToColor();
            Reading.Places = 3;
            Reading.Value = reading.Text;
        }
        else
        {
            Reading.Value = reading.Text;
            Reading.ShowUnlit(3, " °C");
        }

        Reading.Note = reading.Note;
    }
}
