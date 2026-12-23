using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>A button in a page's header, with an icon and words.</summary>
public sealed partial class HeaderButton : UserControl
{
    public HeaderButton()
    {
        InitializeComponent();
    }

    public event EventHandler? Click;

    /// <summary>Gets or sets the icon, a Segoe Fluent Icons character.</summary>
    public string Glyph
    {
        get => Icon.Glyph;
        set => Icon.Glyph = value;
    }

    /// <summary>Gets or sets what the button does, such as <c>Next disk</c>.</summary>
    public string Text
    {
        get => Words.Text;
        set
        {
            Words.Text = value;
            AutomationProperties.SetName(Face, value);
        }
    }

    /// <summary>Gets or sets whether the button can be pressed; one that can't is dimmed.</summary>
    public bool IsAvailable
    {
        get => Face.IsEnabled;
        set => Face.IsEnabled = value;
    }

    private void OnClick(object sender, RoutedEventArgs e) => Click?.Invoke(this, EventArgs.Empty);
}
