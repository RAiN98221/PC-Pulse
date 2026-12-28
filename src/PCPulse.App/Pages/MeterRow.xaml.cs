using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>A name, its value, and a level bar under them.</summary>
public sealed partial class MeterRow : UserControl
{
    public MeterRow()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the colour of the bar; the GPU's unless set.</summary>
    public Brush? BarBrush
    {
        get => Bar.Fill;
        set => Bar.Fill = value;
    }

    public void Show(BarRow row)
    {
        RowName.Text = row.Name;
        RowValue.Text = row.Text;

        // Where there is nothing to read, the bar is unlit.
        Bar.Show(row.Text == CardContent.NoReading || !double.IsFinite(row.Bar) ? null : Math.Clamp(row.Bar, 0, 1));
        AutomationProperties.SetName(this, row.Name + " " + row.Text);
    }
}
