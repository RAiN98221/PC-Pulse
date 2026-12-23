using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.ProgressiveDay;

/// <summary>One world clock in the Progressive Day panel.</summary>
public sealed partial class WorldClockView : UserControl
{
    private WorldClockContent? _content;

    public WorldClockView()
    {
        InitializeComponent();
    }

    /// <summary>Shows the clock as it is at one moment.</summary>
    public void Show(WorldClockContent content)
    {
        if (content == _content)
        {
            return;
        }

        _content = content;
        NameText.Text = content.Name.ToUpperInvariant();
        TagText.Text = content.DayTag.ToUpperInvariant();
        TagText.Visibility = content.DayTag.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Digits.Text = content.Digits;
        Digits.Description = content.Text;
        Meridiem.Visibility = content.Hour12 ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, content.IsAfternoon ? "Afternoon" : "Morning", useTransitions: false);
    }
}
