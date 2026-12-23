using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>A name, its value, and a bar under them.</summary>
public sealed partial class MeterRow : UserControl
{
    public MeterRow()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the colour of the bar; green unless set.</summary>
    public Brush? BarBrush
    {
        get => Fill.Background;
        set => Fill.Background = value;
    }

    public void Show(BarRow row)
    {
        RowName.Text = row.Name;
        RowValue.Text = row.Text;
        var bar = double.IsFinite(row.Bar) ? Math.Clamp(row.Bar, 0, 1) : 0;
        FilledPart.Width = new GridLength(bar, GridUnitType.Star);
        EmptyPart.Width = new GridLength(1 - bar, GridUnitType.Star);
        AutomationProperties.SetName(this, row.Name + " " + row.Text);
    }
}
