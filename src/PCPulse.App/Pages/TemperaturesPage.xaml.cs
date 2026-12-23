using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>The detail page for every temperature sensor.</summary>
public sealed partial class TemperaturesPage : UserControl, IDetailPage
{
    // As many figures as fit across the page; the Sensors box lists every sensor.
    private const int MaxFigures = 6;

    public TemperaturesPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(TemperaturePageContent content)
    {
        var figures = Math.Min(content.Sensors.Count, MaxFigures);
        while (Figures.Children.Count > figures)
        {
            Figures.Children.RemoveAt(Figures.Children.Count - 1);
        }

        while (Figures.Children.Count < figures)
        {
            Figures.Children.Add(new TemperatureFigure { IsLeftAligned = true });
        }

        for (var i = 0; i < figures; i++)
        {
            var figure = (TemperatureFigure)Figures.Children[i];
            figure.Label = content.Sensors[i].Reading.Name;
            figure.Show(content.Sensors[i].Reading);
        }

        var names = new string[content.Charted.Count];
        var brushes = new Brush?[names.Length];
        var series = new IReadOnlyList<float>[names.Length];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = content.Charted[i].Reading.Name;
            brushes[i] = BrushFor(content.Charted[i].Color);
            series[i] = content.Charted[i].History;
        }

        ChartMax.Text = content.MaxLabel;
        Chart.Show(series, content.Axis, strokes: brushes);
        Legend.Show(names, brushes);

        SensorRowView.ShowAll(Sensors, content.Sensors);
        Notice.Text = content.Notice;
        NoticeCard.Visibility = content.Notice.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, content.Description);
    }

    /// <summary>The theme's brush for a line colour; read each time so it follows the theme.</summary>
    private Brush? BrushFor(SeriesColor color) => (color switch
    {
        SeriesColor.Cpu => CpuColor,
        SeriesColor.Memory => MemoryColor,
        SeriesColor.Gpu => GpuColor,
        SeriesColor.Disk => DiskColor,
        SeriesColor.LightBlue => LightBlueColor,
        SeriesColor.Send => SendColor,
        SeriesColor.Receive => ReceiveColor,
        _ => NeutralColor,
    }).Background;
}
