using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>The detail page for memory.</summary>
public sealed partial class MemoryPage : UserControl, IDetailPage
{
    private static readonly ChartAxis PercentAxis = new(100, 25);

    public MemoryPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(MemoryPageContent content)
    {
        InUse.Value = content.InUse;
        InUse.Note = content.InUseNote;
        Available.Value = content.Available;
        Temperature.Show(content.Temperature);
        Chart.Show(new[] { content.History }, PercentAxis);

        ColumnDefinition[] parts = [InUsePart, ModifiedPart, StandbyPart, FreePart];
        TextBlock[] legends = [InUseLegend, ModifiedLegend, StandbyLegend, FreeLegend];
        for (var i = 0; i < parts.Length && i < content.Composition.Count; i++)
        {
            parts[i].Width = new GridLength(content.Composition[i].Bytes, GridUnitType.Star);
            legends[i].Text = content.Composition[i].Text;
        }

        AutomationProperties.SetName(Composition, content.CompositionDescription);
        Committed.Value = content.Committed;
        Committed.Note = content.CommittedNote;
        Cached.Value = content.Cached;
        PagedPool.Value = content.PagedPool;
        NonPagedPool.Value = content.NonPagedPool;
        ModulesSummary.Text = content.ModulesSummary;
        ModuleRowView.ShowAll(Modules, content.Modules, content.ModulesAreCompact);
        ModulesNote.Text = content.ModulesNote;
        ModulesNote.Visibility = content.ModulesNote.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        HardwareReserved.Text = content.HardwareReserved;
        AutomationProperties.SetName(this, content.Description);
    }
}
