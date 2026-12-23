using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Pages;

/// <summary>A large figure with its label above it.</summary>
public sealed partial class Figure : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty NoteProperty =
        DependencyProperty.Register(nameof(Note), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty, static (d, e) =>
            ((Figure)d).NoteText.Visibility = string.IsNullOrEmpty((string)e.NewValue) ? Visibility.Collapsed : Visibility.Visible));

    public Figure()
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

    /// <summary>Gets or sets a line under the value, such as <c>35% of 63.73 GB</c>.</summary>
    public string Note
    {
        get => (string)GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    /// <summary>Sets whether the lines end at the right edge, for a figure at the right of the page.</summary>
    public bool IsRightAligned
    {
        set => LabelText.HorizontalAlignment = ValueText.HorizontalAlignment = NoteText.HorizontalAlignment =
            value ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }
}
