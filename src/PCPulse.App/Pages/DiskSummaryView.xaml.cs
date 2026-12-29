using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>A disk beside the Disk page's graph: what it is, and its volumes.</summary>
public sealed partial class DiskSummaryView : UserControl
{
    public DiskSummaryView()
    {
        InitializeComponent();
    }

    /// <param name="isOther">Whether this is a disk under the page's own: it has a line above it.</param>
    public void Show(DiskSummary disk, bool isOther)
    {
        Rule.Visibility = isOther ? Visibility.Visible : Visibility.Collapsed;
        DiskName.Text = disk.Name;
        DiskType.Text = disk.Type;
        Model.Text = disk.Model;
        Model.Visibility = disk.Model.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        // "Active 3% · Read … · Write …": the active time, with its dot, and the two rates.
        var cut = disk.Activity.IndexOf(DiskSummary.Separator, StringComparison.Ordinal);
        Active.Text = cut < 0 ? disk.Activity : disk.Activity[..(cut + DiskSummary.Separator.Length)].TrimEnd();
        Rates.Text = cut < 0 ? string.Empty : disk.Activity[(cut + DiskSummary.Separator.Length)..];
        Activity.Visibility = disk.Activity.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        VolumeRowView.ShowAll(Volumes, disk.Volumes);
        AutomationProperties.SetName(this, disk.Description);
    }

    /// <summary>Shows the page's disk and the others under it in <paramref name="panel"/>, reusing what is already there.</summary>
    public static void ShowAll(Panel panel, DiskSummary own, IReadOnlyList<DiskSummary> others)
    {
        var count = 1 + others.Count;
        while (panel.Children.Count > count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        while (panel.Children.Count < count)
        {
            panel.Children.Add(new DiskSummaryView());
        }

        ((DiskSummaryView)panel.Children[0]).Show(own, isOther: false);
        for (var i = 0; i < others.Count; i++)
        {
            ((DiskSummaryView)panel.Children[i + 1]).Show(others[i], isOther: true);
        }
    }
}
