using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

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
        Chart.Show(new[] { engine.History }, engine.Axis);
        AutomationProperties.SetName(this, $"{engine.Name} engine {engine.Text}");
    }
}
