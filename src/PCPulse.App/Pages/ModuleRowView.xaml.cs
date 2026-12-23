using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>One memory slot on the Memory page.</summary>
public sealed partial class ModuleRowView : UserControl
{
    public ModuleRowView()
    {
        InitializeComponent();
    }

    /// <param name="compact">Leave out the maker's line, where many slots have to fit.</param>
    public void Show(ModuleRow row, bool compact)
    {
        Slot.Text = row.Slot;
        Size.Text = row.Size;
        Maker.Text = row.Maker;
        Size.Visibility = Shown(row.IsInstalled);
        Empty.Visibility = Shown(!row.IsInstalled);

        // The line stays where a module names no maker, so that every row is as high as the others.
        Maker.Visibility = Shown(!compact);
        AutomationProperties.SetName(this, row.Description);
    }

    /// <summary>Shows <paramref name="rows"/> in <paramref name="panel"/>, reusing the rows already there.</summary>
    public static void ShowAll(Panel panel, IReadOnlyList<ModuleRow> rows, bool compact)
    {
        while (panel.Children.Count > rows.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        while (panel.Children.Count < rows.Count)
        {
            panel.Children.Add(new ModuleRowView());
        }

        for (var i = 0; i < rows.Count; i++)
        {
            ((ModuleRowView)panel.Children[i]).Show(rows[i], compact);
        }
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
