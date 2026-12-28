using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace PCPulse.Settings;

/// <summary>A setting on a Settings page: its icon, name and optional sentence, and its control.</summary>
[ContentProperty(Name = nameof(Control))]
public sealed partial class SettingRow : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), string.Empty);
    public static readonly DependencyProperty LabelProperty = Register(nameof(Label), string.Empty);
    public static readonly DependencyProperty HintProperty =
        DependencyProperty.Register(nameof(Hint), typeof(string), typeof(SettingRow), new PropertyMetadata(string.Empty, static (d, _) => ((SettingRow)d).ShowHint()));
    public static readonly DependencyProperty ControlProperty = Register<UIElement?>(nameof(Control), null);

    public SettingRow()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the setting's icon, a Segoe Fluent Icons glyph.</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the sentence under the name; none if empty.</summary>
    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>Gets or sets the control at the right.</summary>
    public UIElement? Control
    {
        get => (UIElement?)GetValue(ControlProperty);
        set => SetValue(ControlProperty, value);
    }

    /// <summary>Sets whether the row has the line over it and the room of a row of its own; without, it is half of a row of two.</summary>
    public bool Stands
    {
        set
        {
            Row.BorderThickness = new Thickness(0, value ? 2 : 0, 0, 0);
            Row.Padding = new Thickness(0, value ? 8 : 0, 0, value ? 8 : 0);
        }
    }

    /// <summary>Sets whether the name keeps its letters, as a place's name does, where otherwise it is in capitals.</summary>
    public bool IsName
    {
        set
        {
            NameText.Caps = !value;
            NameText.FontSize = value ? 28 : 26;
            NameText.CharacterSpacing = value ? 40 : 60;
        }
    }

    /// <summary>Sets the icon's colour where it isn't the quiet one: an alarm's bell.</summary>
    public Microsoft.UI.Xaml.Media.Brush IconInk
    {
        set => Icon.Foreground = value;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(SettingRow), new PropertyMetadata(defaultValue));

    private void ShowHint() => HintText.Visibility = string.IsNullOrEmpty(Hint) ? Visibility.Collapsed : Visibility.Visible;
}
