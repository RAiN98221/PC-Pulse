using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>One volume on the Disk page. Its bar turns to the warning colours as the volume fills.</summary>
public sealed partial class VolumeRowView : UserControl
{
    public VolumeRowView()
    {
        InitializeComponent();
    }

    public void Show(VolumeRow row)
    {
        VolumeName.Text = row.Name;
        Free.Text = row.Text;
        var bar = double.IsFinite(row.Bar) ? Math.Clamp(row.Bar, 0, 1) : 0;
        FilledPart.Width = new GridLength(bar, GridUnitType.Star);
        EmptyPart.Width = new GridLength(1 - bar, GridUnitType.Star);
        Normal.Visibility = Shown(row.Level == CapacityLevel.Normal);
        Warning.Visibility = Shown(row.Level == CapacityLevel.Warning);
        Attention.Visibility = Shown(row.Level == CapacityLevel.Attention);
        AutomationProperties.SetName(this, row.Name + ", " + row.Text);
    }

    /// <summary>Shows <paramref name="rows"/> in <paramref name="panel"/>, reusing the rows already there.</summary>
    public static void ShowAll(Panel panel, IReadOnlyList<VolumeRow> rows)
    {
        while (panel.Children.Count > rows.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        while (panel.Children.Count < rows.Count)
        {
            panel.Children.Add(new VolumeRowView());
        }

        for (var i = 0; i < rows.Count; i++)
        {
            ((VolumeRowView)panel.Children[i]).Show(rows[i]);
        }
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
