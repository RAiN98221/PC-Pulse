using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>The detail page for one disk, with buttons to step through the others.</summary>
public sealed partial class DiskPage : UserControl, IDetailPage
{
    public DiskPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        Previous.Click += (_, _) => PreviousRequested?.Invoke(this, EventArgs.Empty);
        Next.Click += (_, _) => NextRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    /// <summary>Raised when the disk before this one is asked for.</summary>
    public event EventHandler? PreviousRequested;

    /// <summary>Raised when the disk after this one is asked for.</summary>
    public event EventHandler? NextRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(DiskPageContent content)
    {
        Page.Title = content.Name;
        Steps.Visibility = content.HasOtherDisks ? Visibility.Visible : Visibility.Collapsed;
        ActiveTime.Value = content.ActiveTime;
        ResponseTime.Value = content.ResponseTime;
        ReadRate.Value = content.Read;
        WriteRate.Value = content.Write;
        Temperature.Show(content.Temperature);

        ChartTitle.Text = $"Transfer rate ({content.Chart.Unit})";
        ChartMax.Text = content.Chart.MaxLabel;
        Chart.Show(content.Chart.Series, content.Chart.Axis);
        Legend.Show(new[] { "Read", "Write" }, new Brush?[] { Chart.Stroke, Chart.SecondStroke });

        DiskName.Text = content.Name;
        DiskType.Text = content.Type;
        VolumeRowView.ShowAll(Volumes, content.Volumes);
        AutomationProperties.SetName(this, content.Description);
    }
}
