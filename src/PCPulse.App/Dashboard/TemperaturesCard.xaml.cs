using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Dashboard;

/// <summary>The dashboard card that lists the PC's temperature sensors.</summary>
public sealed partial class TemperaturesCard : UserControl
{
    // The card has room for five full-size rows; more of them are drawn smaller.
    private const int FullSizeRows = 5;

    public TemperaturesCard()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the card is chosen, to open its page.</summary>
    public event RoutedEventHandler? Click
    {
        add => Card.Click += value;
        remove => Card.Click -= value;
    }

    /// <summary>Moves the keyboard to the card.</summary>
    public void TakeFocus() => Card.TakeFocus();

    /// <summary>Shows a new sample.</summary>
    public void Show(TemperatureList list)
    {
        Summary.Text = list.Summary;
        LegendEnd.Text = list.More > 0 ? $"warning · {list.More} more not shown" : "warning";
        Card.Level = list.Level;
        Card.Description = list.Description;

        while (Rows.Children.Count > list.Rows.Count)
        {
            Rows.Children.RemoveAt(Rows.Children.Count - 1);
        }

        while (Rows.Children.Count < list.Rows.Count)
        {
            Rows.Children.Add(new TemperatureRow());
        }

        var size = Math.Min(1, (double)FullSizeRows / Math.Max(1, list.Rows.Count));
        for (var i = 0; i < list.Rows.Count; i++)
        {
            ((TemperatureRow)Rows.Children[i]).Show(list.Rows[i], size);
        }
    }
}
