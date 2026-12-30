using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>The detail page for every temperature sensor.</summary>
public sealed partial class TemperaturesPage : UserControl, IDetailPage
{
    // As many readings as fit across the page; the Sensors box lists every sensor. Fans take
    // room at the right of them: two of them the room of one temperature and its name.
    private const int MaxFigures = 6, MaxFans = 3;

    // The room under the readings, and what the graphs' captions and a reading's note take of it.
    private const double BodyHeight = 808, NoteHeight = 32, CaptionsHeight = 80, StripSpacing = 16;

    // A sensor's graph is this high where four or fewer share the page, and lower where more do.
    private const double StripHeight = 156, LeastStripHeight = 48;

    // With more sensors than this, each one's row in the Sensors box keeps to one line.
    private const int FullRows = 6;

    private readonly SolidColorBrush _normal = new();
    private readonly SolidColorBrush _warning = new();
    private readonly SolidColorBrush _critical = new();
    private string _notice = string.Empty;

    public TemperaturesPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        NormalMark.Fill = _normal;
        WarningMark.Fill = _warning;
        CriticalMark.Fill = _critical;
        ActualThemeChanged += (_, _) => ColorLegend();
        Loaded += (_, _) => ColorLegend();
        ColorLegend();
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(TemperaturePageContent content)
    {
        var fans = content.Fans;
        var fanCount = Math.Min(fans.Count, MaxFans);
        while (Fans.Children.Count > fanCount)
        {
            Fans.Children.RemoveAt(Fans.Children.Count - 1);
        }

        while (Fans.Children.Count < fanCount)
        {
            Fans.Children.Add(new FanFigure());
        }

        var anyNote = false;
        for (var i = 0; i < fanCount; i++)
        {
            var figure = (FanFigure)Fans.Children[i];
            figure.Label = fans[i].Label;
            figure.Show(fans[i].Fan, fans[i].Color);
            anyNote |= figure.HasNote;
        }

        var figures = Math.Min(content.Sensors.Count, MaxFigures - ((fanCount + 1) / 2));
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
            anyNote |= figure.HasNote;
        }

        // Every sensor has a graph of its own, each on its own scale; they share the height there is.
        var count = content.Sensors.Count;
        while (Strips.Children.Count > count)
        {
            Strips.Children.RemoveAt(Strips.Children.Count - 1);
        }

        while (Strips.Children.Count < count)
        {
            Strips.Children.Add(new TemperatureStrip());
        }

        var room = BodyHeight - (anyNote ? NoteHeight : 0) - CaptionsHeight;
        var height = count > 0
            ? Math.Clamp(Math.Floor((room - (StripSpacing * (count - 1))) / count), LeastStripHeight, StripHeight)
            : StripHeight;
        for (var i = 0; i < count; i++)
        {
            var strip = (TemperatureStrip)Strips.Children[i];
            strip.Height = height;
            strip.Show(content.Sensors[i]);
        }

        SensorCount.Text = content.Summary;
        SensorRowView.ShowAll(Sensors, content.Sensors, compact: count > FullRows);
        ShowNotice(content.Notice);
        AutomationProperties.SetName(this, content.Description);
    }

    // The name of the setting is lettered more heavily than the sentence around it.
    private void ShowNotice(string notice)
    {
        NoticeCard.Visibility = notice.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (notice == _notice)
        {
            return;
        }

        _notice = notice;
        Notice.Inlines.Clear();
        var at = notice.IndexOf(TemperaturePageContent.SettingName, StringComparison.Ordinal);
        if (at < 0)
        {
            Notice.Inlines.Add(new Run { Text = notice });
            return;
        }

        Notice.Inlines.Add(new Run { Text = notice[..at] });
        Notice.Inlines.Add(new Run { Text = TemperaturePageContent.SettingName, FontWeight = FontWeights.Bold });
        Notice.Inlines.Add(new Run { Text = notice[(at + TemperaturePageContent.SettingName.Length)..] });
    }

    // The legend's squares are the colours the readings use, in the theme the page is shown in.
    private void ColorLegend()
    {
        var light = ActualTheme == ElementTheme.Light;
        _normal.Color = TemperatureColor.For(UsageLevel.Normal, light).ToColor();
        _warning.Color = TemperatureColor.For(UsageLevel.Warning, light).ToColor();
        _critical.Color = TemperatureColor.For(UsageLevel.Attention, light).ToColor();
    }
}
