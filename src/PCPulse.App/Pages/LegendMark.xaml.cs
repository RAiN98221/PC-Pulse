using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>An entry of a graph's legend. With no text it takes no room.</summary>
public sealed partial class LegendMark : UserControl
{
    public static readonly DependencyProperty FillProperty =
        DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(LegendMark), new PropertyMetadata(null, static (d, e) => ((LegendMark)d).Square.Fill = (Brush?)e.NewValue));

    public LegendMark()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the colour of the square.</summary>
    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public string Text
    {
        get => Words.Text;
        set
        {
            Words.Text = value;
            Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Sets the room between the square and its text; 8 unless set.</summary>
    public double Gap
    {
        set => ((StackPanel)Content).Spacing = value;
    }
}
