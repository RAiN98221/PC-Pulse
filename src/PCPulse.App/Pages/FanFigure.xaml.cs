using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>The speed of the fan that cools the device a detail page is about.</summary>
public sealed partial class FanFigure : UserControl
{
    private readonly SolidColorBrush _brush = new();

    public FanFigure()
    {
        InitializeComponent();
        Reading.Ink = _brush;
    }

    /// <summary>Gets or sets what the fan is called; <c>Fan</c> unless set. Its share of full speed follows, where known.</summary>
    public string Label { get; set; } = "Fan";

    /// <summary>Gets whether the reading has a line under it saying why it can't be taken, which takes room from the page.</summary>
    public bool HasNote => Visibility == Visibility.Visible && Reading.HasNote;

    /// <summary>Shows a fan; with none, the figure is hidden.</summary>
    /// <param name="color">The colour of its speed: its device's temperature's.</param>
    public void Show(FanView? fan, Rgb color)
    {
        Visibility = fan is null ? Visibility.Collapsed : Visibility.Visible;
        if (fan is null)
        {
            return;
        }

        _brush.Color = color.ToColor();
        Reading.Label = Label + fan.Share;
        if (fan.IsAvailable)
        {
            Reading.Places = FanView.Places;
            Reading.Value = fan.Text;
        }
        else
        {
            Reading.Value = CardContent.NoReading;
            Reading.ShowUnlit(FanView.Places, FanView.Unit);
        }

        Reading.Note = fan.Note;
    }
}
