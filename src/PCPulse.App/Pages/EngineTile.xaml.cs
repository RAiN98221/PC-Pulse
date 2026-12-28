using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>A box for one GPU engine.</summary>
public sealed partial class EngineTile : UserControl
{
    public EngineTile()
    {
        InitializeComponent();
    }

    public void Show(EngineView engine)
    {
        EngineName.Text = engine.Name;
        EngineValue.Text = engine.Text;

        // On the scale of every percentage graph, so the engines compare at a glance.
        Chart.Show(new[] { engine.History }, ChartScale.Percent);
        AutomationProperties.SetName(this, $"{engine.Name} engine {engine.Text}");
    }
}
