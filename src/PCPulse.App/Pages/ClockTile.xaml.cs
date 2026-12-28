using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;
using PCPulse.ProgressiveDay;

namespace PCPulse.Pages;

/// <summary>One of today's figures on the Progressive Day page, see <see cref="ClockStat"/>.</summary>
public sealed partial class ClockTile : UserControl
{
    public ClockTile()
    {
        InitializeComponent();
    }

    /// <param name="alarm">The colour of an alarm that is ringing, in the theme showing.</param>
    public void Show(ClockStat stat, Brush alarm)
    {
        LabelText.Text = stat.Label.ToUpperInvariant();
        AutomationProperties.SetName(LabelText, stat.Label);

        var ink = stat.IsAlarm ? alarm : InkSample.Background;
        ValueDigits.Ink = ink;
        ValueWords.Foreground = ink;
        Write(ValueDigits, ValueWords, stat.Value);
        Write(DetailDigits, DetailWords, stat.Detail);

        // A screen reader gets the three lines as one figure.
        AutomationProperties.SetName(this, string.Join(", ", new[] { stat.Label, stat.Value, stat.Detail }.Where(static line => line.Length > 0)));
    }

    // A line with a number shows it as digits; a line without one is words, which stand a little higher.
    private static void Write(Readout digits, TextLine words, string text)
    {
        var hasNumber = ReadoutText.Split(text).HasFirst;
        digits.Visibility = hasNumber ? Visibility.Visible : Visibility.Collapsed;
        words.Visibility = hasNumber ? Visibility.Collapsed : Visibility.Visible;
        if (hasNumber)
        {
            digits.Text = text;
        }
        else
        {
            words.Text = text;
        }
    }
}
