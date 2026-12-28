using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Charts;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>The detail page for memory.</summary>
public sealed partial class MemoryPage : UserControl, IDetailPage
{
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
        Graph.Show(new[] { content.History }, ChartScale.Percent, content.Stats);

        // In use, modified and standby share the bar; what is free is the part left unlit.
        Readout[] amounts = [InUseAmount, ModifiedAmount, StandbyAmount, FreeAmount];
        for (var i = 0; i < amounts.Length && i < content.Composition.Count; i++)
        {
            amounts[i].Text = content.Composition[i].Amount;
        }

        Composition.Show(
            content.Composition.Take(3).Select(static part => (double)part.Bytes).ToArray(),
            content.Total,
            new Brush?[] { InUseMark.Fill, ModifiedMark.Fill, StandbyMark.Fill });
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
