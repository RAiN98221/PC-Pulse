using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>The detail page for one disk, with buttons to step through the others.</summary>
public sealed partial class DiskPage : UserControl, IDetailPage
{
    // The graph gives up a line's height when the temperature needs a line to say why it can't be read.
    private const double GraphHeight = 720, NoteHeight = 32;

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

        Graph.Caption = $"Transfer rate ({content.Chart.Unit})";
        Graph.GraphHeight = GraphHeight - (Temperature.HasNote ? NoteHeight : 0);
        Graph.Show(content.Chart.Series, content.Chart.Axis, content.Stats);

        DiskSummaryView.ShowAll(Disks, new DiskSummary(content.Name, content.Type, content.Model, string.Empty, content.Volumes), content.OtherDisks);
        AutomationProperties.SetName(this, content.Description);
    }
}
