using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>The detail page for the graphics adapter.</summary>
public sealed partial class GpuPage : UserControl, IDetailPage
{
    private static readonly ChartAxis PercentAxis = new(100, 25);

    public GpuPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(GpuPageContent content)
    {
        Utilization.Value = content.Utilization;
        Temperature.Show(content.Temperature);
        DedicatedMemory.Value = content.DedicatedMemory;
        Chart.Show(new[] { content.History }, PercentAxis);
        AdapterName.Text = content.Name;

        EngineTile[] tiles = [Engine0, Engine1, Engine2, Engine3];
        for (var i = 0; i < tiles.Length && i < content.Engines.Count; i++)
        {
            tiles[i].Show(content.Engines[i]);
        }

        Dedicated.Show(content.Dedicated);
        Shared.Show(content.Shared);
        AutomationProperties.SetName(this, content.Description);
    }
}
