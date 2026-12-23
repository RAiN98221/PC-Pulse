using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>A small label saying what kind of device this is. With no text it takes no room.</summary>
public sealed partial class Chip : UserControl
{
    public Chip()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the icon, a Segoe Fluent Icons character.</summary>
    public string Glyph
    {
        get => Icon.Glyph;
        set => Icon.Glyph = value;
    }

    public string Text
    {
        get => Words.Text;
        set
        {
            Words.Text = value;
            Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
