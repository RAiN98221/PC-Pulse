using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Settings;

/// <summary>
/// A list that opens, on the Settings pages: Windows' own, at the pages' size. Its arrow is
/// part of Windows' template at a fixed size, and its words for "nothing chosen" leave out the
/// room between letters, so both are set here once the template is there.
/// </summary>
public sealed partial class SettingList : ComboBox
{
    // The arrow's size, and how far it is from the list's right edge inside its line.
    private const double ArrowSize = 24, ArrowInset = 16;

    public SettingList()
    {
        Style = (Style)Application.Current.Resources["SettingsListStyle"];
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("DropDownGlyph") is FrameworkElement arrow)
        {
            arrow.Width = ArrowSize;
            arrow.Height = ArrowSize;
            arrow.MinHeight = 0;
            arrow.Margin = new Thickness(0, 0, ArrowInset, 0);
        }

        if (GetTemplateChild("PlaceholderTextBlock") is TextBlock placeholder)
        {
            placeholder.CharacterSpacing = CharacterSpacing;
        }
    }
}
