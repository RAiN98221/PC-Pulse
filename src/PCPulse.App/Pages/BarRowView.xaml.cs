using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>A name, a level bar and a value in one row.</summary>
public sealed partial class BarRowView : UserControl
{
    public BarRowView()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the colour of the bar; the CPU's unless set.</summary>
    public Brush? BarBrush
    {
        get => Bar.Fill;
        set => Bar.Fill = value;
    }

    public void Show(BarRow row)
    {
        RowName.Text = row.Name;
        RowValue.Text = row.Text;
        Bar.Show(double.IsFinite(row.Bar) ? Math.Clamp(row.Bar, 0, 1) : 0);
        AutomationProperties.SetName(this, row.Name + " " + row.Text);
    }

    /// <summary>Shows <paramref name="rows"/> in <paramref name="panel"/>, reusing the rows already there.</summary>
    public static void ShowAll(Panel panel, IReadOnlyList<BarRow> rows)
    {
        while (panel.Children.Count > rows.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        while (panel.Children.Count < rows.Count)
        {
            panel.Children.Add(new BarRowView());
        }

        for (var i = 0; i < rows.Count; i++)
        {
            ((BarRowView)panel.Children[i]).Show(rows[i]);
        }
    }
}
