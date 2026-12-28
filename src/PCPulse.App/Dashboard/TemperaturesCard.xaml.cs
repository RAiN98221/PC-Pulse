using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Dashboard;

/// <summary>The dashboard card that lists the PC's temperature sensors.</summary>
public sealed partial class TemperaturesCard : UserControl
{
    // The card has room for five full-size rows; more of them are drawn smaller.
    private const int FullSizeRows = 5;

    // Fewer rows than that share the room left over, up to this much between two of them.
    private const double MostSpacing = 22;

    private readonly SolidColorBrush _normal = new();
    private readonly SolidColorBrush _warning = new();
    private readonly SolidColorBrush _critical = new();

    public TemperaturesCard()
    {
        InitializeComponent();
        NormalDot.Fill = _normal;
        WarningDot.Fill = _warning;
        CriticalDot.Fill = _critical;
        ActualThemeChanged += (_, _) => ColorLegend();
        Loaded += (_, _) => ColorLegend();
        ColorLegend();
    }

    /// <summary>Raised when the card is chosen, to open its page.</summary>
    public event RoutedEventHandler? Click
    {
        add => Card.Click += value;
        remove => Card.Click -= value;
    }

    // The legend's dots are the colours the rows use, in the theme the card is shown in.
    private void ColorLegend()
    {
        var light = ActualTheme == ElementTheme.Light;
        _normal.Color = TemperatureColor.For(UsageLevel.Normal, light).ToColor();
        _warning.Color = TemperatureColor.For(UsageLevel.Warning, light).ToColor();
        _critical.Color = TemperatureColor.For(UsageLevel.Attention, light).ToColor();
    }

    /// <summary>Moves the keyboard to the card.</summary>
    public void TakeFocus() => Card.TakeFocus();

    /// <summary>Shows a new sample.</summary>
    public void Show(TemperatureList list)
    {
        Summary.Text = ReadoutText.Caps(list.Summary);
        LegendEnd.Text = list.More > 0 ? $"WARNING LEVEL · {list.More} MORE NOT SHOWN" : "WARNING LEVEL";

        // The card itself never blinks for a temperature: the hot device's own row does.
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
        Rows.Spacing = list.Rows.Count is > 1 and < FullSizeRows
            ? Math.Min(MostSpacing, (FullSizeRows - list.Rows.Count) * TemperatureRow.FullHeight / (list.Rows.Count - 1))
            : 0;
        for (var i = 0; i < list.Rows.Count; i++)
        {
            ((TemperatureRow)Rows.Children[i]).Show(list.Rows[i], size);
        }
    }
}
