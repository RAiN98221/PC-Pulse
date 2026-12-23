using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>A box with one fact and its label.</summary>
public sealed partial class StatTile : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatTile), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(StatTile), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty NoteProperty =
        DependencyProperty.Register(nameof(Note), typeof(string), typeof(StatTile), new PropertyMetadata(string.Empty, static (d, e) =>
            ((StatTile)d).NoteText.Visibility = string.IsNullOrEmpty((string)e.NewValue) ? Visibility.Collapsed : Visibility.Visible));

    public StatTile()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets a line under the value, such as <c>of 77.72 GB</c>.</summary>
    public string Note
    {
        get => (string)GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    /// <summary>Sets whether the value is drawn smaller, for facts that are words more than figures.</summary>
    public bool IsSmall
    {
        set
        {
            ValueText.FontSize = value ? 32 : 40;
            ValueText.LineHeight = value ? 42 : 52;
        }
    }
}
