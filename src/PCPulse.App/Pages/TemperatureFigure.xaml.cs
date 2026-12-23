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
        Value.Foreground = _brush;
    }

    /// <summary>Gets or sets what the figure is of; <c>Temperature</c> unless set.</summary>
    public string Label
    {
        get => LabelText.Text;
        set => LabelText.Text = value;
    }

    /// <summary>Sets whether the lines start at the left edge, for a figure at the left of the page.</summary>
    public bool IsLeftAligned
    {
        set => Lines.HorizontalAlignment = LabelText.HorizontalAlignment = Values.HorizontalAlignment = Note.HorizontalAlignment =
            value ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }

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
            Value.Text = reading.Text;
            _brush.Color = color.ToColor();
        }

        Value.Visibility = reading.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
        NoValue.Visibility = reading.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
        Note.Text = reading.Note;
        Note.Visibility = reading.Note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
