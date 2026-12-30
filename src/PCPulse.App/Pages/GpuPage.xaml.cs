using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>The detail page for the graphics adapter.</summary>
public sealed partial class GpuPage : UserControl, IDetailPage
{
    // The graph gives up a line's height when the temperature or the fan needs a line to say why it can't be read.
    private const double GraphHeight = 720, NoteHeight = 32;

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
        Fan.Show(content.Temperature?.Fan, content.Temperature?.FanColor ?? default);
        DedicatedMemory.Value = content.DedicatedMemory;
        Graph.GraphHeight = GraphHeight - (Temperature.HasNote || Fan.HasNote ? NoteHeight : 0);
        Graph.Show(new[] { content.History }, ChartScale.Percent, content.Stats);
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
