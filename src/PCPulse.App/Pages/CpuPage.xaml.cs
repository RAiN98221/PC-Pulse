using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>The CPU's detail page.</summary>
public sealed partial class CpuPage : UserControl, IDetailPage
{
    // The graph gives up a line's height when the temperature or the fan needs a line to say
    // why it can't be read, so that the page keeps its bottom margin.
    private const double GraphHeight = 420, NoteHeight = 32;

    public CpuPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(CpuPageContent content)
    {
        Page.Subtitle = content.Processor;
        Utilization.Value = content.Utilization;
        Speed.Value = content.Speed;
        Temperature.Show(content.Temperature);
        Fan.Show(content.Temperature?.Fan, content.Temperature?.FanColor ?? default);
        Graph.GraphHeight = GraphHeight - (Temperature.HasNote || Fan.HasNote ? NoteHeight : 0);
        Graph.Show(new[] { content.History }, ChartScale.Percent, content.Stats);
        Cores.Show(content.Cores);
        AutomationProperties.SetName(Cores, $"Utilization of each of {content.Cores.Count} logical processors");
        Processes.Value = content.Processes;
        Threads.Value = content.Threads;
        Handles.Value = content.Handles;
        UpTime.Value = content.UpTime;
        BaseSpeed.Value = content.BaseSpeed;
        LogicalProcessors.Value = content.LogicalProcessors;
        BarRowView.ShowAll(TopProcesses, content.TopProcesses);
        AutomationProperties.SetName(this, content.Description);
    }
}
