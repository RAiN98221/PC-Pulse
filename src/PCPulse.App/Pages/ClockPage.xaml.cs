using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.ProgressiveDay;

namespace PCPulse.Pages;

/// <summary>
/// The Progressive Day page: the workday and the day at once, whichever the dashboard's panel
/// is set to, and today's figures: time worked, the shift, the break, the next alarm and the next shift.
/// </summary>
public sealed partial class ClockPage : UserControl, IDetailPage
{
    public ClockPage()
    {
        InitializeComponent();
    }

    public event EventHandler? BackRequested;

    public void FocusBack() => Back.Focus(FocusState.Programmatic);

    /// <summary>Shows the page as it is at one moment.</summary>
    /// <param name="now">That moment, in milliseconds since 1970 UTC; it sets the beat of the timelines' blink.</param>
    public void Show(ClockPageContent content, long now)
    {
        Date.Text = content.DateText.ToUpperInvariant();
        AutomationProperties.SetName(Date, content.DateText);
        WorkHeading.Text = content.WorkHeading.ToUpperInvariant();
        AutomationProperties.SetName(WorkHeading, content.WorkHeading);
        DayHeading.Text = content.DayHeading.ToUpperInvariant();
        AutomationProperties.SetName(DayHeading, content.DayHeading);

        Work.Show(content.Work, now, alarming: content.IsRinging);
        Day.Show(content.Day, now);
        ShowStats(content.Stats);
        AutomationProperties.SetName(this, content.Description);
    }

    private void ShowStats(IReadOnlyList<ClockStat> stats)
    {
        // The boxes share the page's width equally.
        while (Stats.Children.Count > stats.Count)
        {
            Stats.Children.RemoveAt(Stats.Children.Count - 1);
            Stats.ColumnDefinitions.RemoveAt(Stats.ColumnDefinitions.Count - 1);
        }

        while (Stats.Children.Count < stats.Count)
        {
            var box = new Border { Style = (Style)Resources["SectionStyle"] };
            var lines = new StackPanel();
            lines.Children.Add(new TextBlock { Style = (Style)Resources["StatLabelStyle"] });
            lines.Children.Add(new TextBlock { Style = (Style)Resources["StatValueStyle"] });
            lines.Children.Add(new TextBlock { Style = (Style)Resources["StatDetailStyle"] });
            box.Child = lines;
            Grid.SetColumn(box, Stats.Children.Count);
            Stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Stats.Children.Add(box);
        }

        for (var i = 0; i < stats.Count; i++)
        {
            var lines = (StackPanel)((Border)Stats.Children[i]).Child;
            var label = (TextBlock)lines.Children[0];
            var value = (TextBlock)lines.Children[1];
            label.Text = stats[i].Label.ToUpperInvariant();
            AutomationProperties.SetName(label, stats[i].Label);
            value.Text = stats[i].Value;
            if (stats[i].IsAlarm)
            {
                value.Foreground = AlarmBrush();
            }
            else
            {
                value.ClearValue(TextBlock.ForegroundProperty);
            }

            ((TextBlock)lines.Children[2]).Text = stats[i].Detail;
        }
    }

    /// <summary>The alarm's colour in the theme showing; read each time so it follows the theme.</summary>
    private Brush AlarmBrush() => PanelPalette.For(ActualTheme == ElementTheme.Light).Scale(ScaleColor.Alarm);

    private void OnBack(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
