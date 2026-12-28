using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>A large reading with its label above it.</summary>
public sealed partial class Figure : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty, static (d, _) => ((Figure)d).Describe()));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty, static (d, _) => ((Figure)d).Show()));

    public static readonly DependencyProperty PlacesProperty =
        DependencyProperty.Register(nameof(Places), typeof(int), typeof(Figure), new PropertyMetadata(0, static (d, _) => ((Figure)d).Show()));

    public static readonly DependencyProperty NoteProperty =
        DependencyProperty.Register(nameof(Note), typeof(string), typeof(Figure), new PropertyMetadata(string.Empty, static (d, _) => ((Figure)d).ShowNote()));

    public static readonly DependencyProperty NoteHasDigitsProperty =
        DependencyProperty.Register(nameof(NoteHasDigits), typeof(bool), typeof(Figure), new PropertyMetadata(false, static (d, _) => ((Figure)d).ShowNote()));

    public static readonly DependencyProperty InkProperty =
        DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(Figure), new PropertyMetadata(null, static (d, e) => ((Figure)d).ValueText.Ink = (Brush?)e.NewValue));

    public Figure()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Gets or sets the reading, such as <c>4.41 GHz</c>. A dash stands for one that can't be taken.</summary>
    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Gets or sets how many places the reading keeps before its point, see <see cref="Readout.Places"/>: 3 for a percentage.</summary>
    public int Places
    {
        get => (int)GetValue(PlacesProperty);
        set => SetValue(PlacesProperty, value);
    }

    /// <summary>Gets or sets a line under the value, such as <c>35% of 63.73 GB</c>.</summary>
    public string Note
    {
        get => (string)GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    /// <summary>Gets or sets whether the note is a reading, with its numbers as digits.</summary>
    public bool NoteHasDigits
    {
        get => (bool)GetValue(NoteHasDigitsProperty);
        set => SetValue(NoteHasDigitsProperty, value);
    }

    /// <summary>Gets or sets the colour of the reading: the graph's, where the page plots it. Not set, the text colour.</summary>
    public Brush? Ink
    {
        get => (Brush?)GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    /// <summary>Gets whether there is a line under the value, which takes room from the page.</summary>
    public bool HasNote => !string.IsNullOrEmpty(Note);

    /// <summary>Sets whether the lines end at the right edge, for a reading at the right of the page.</summary>
    public bool IsRightAligned
    {
        set => Lines.HorizontalAlignment = LabelText.HorizontalAlignment = ValueText.HorizontalAlignment =
            NoteText.HorizontalAlignment = NoteReading.HorizontalAlignment = value ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    /// <summary>Shows a reading that has no text of its own: its places unlit, with <paramref name="unit"/> beside them.</summary>
    public void ShowUnlit(int places, string unit)
    {
        ValueText.Places = places;
        ValueText.IsUnlit = true;
        ValueText.Text = unit;
    }

    private void Show()
    {
        // A reading that can't be taken keeps its places, unlit, where it has a set number of them.
        var none = Value == CardContent.NoReading;
        ValueText.Places = Places;
        ValueText.IsUnlit = none && Places > 0;
        ValueText.Text = none && Places > 0 ? string.Empty : Value;
        Describe();
    }

    private void ShowNote()
    {
        NoteText.Text = NoteReading.Text = Note;
        NoteText.Visibility = HasNote && !NoteHasDigits ? Visibility.Visible : Visibility.Collapsed;
        NoteRow.Visibility = HasNote && NoteHasDigits ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Describe() => AutomationProperties.SetName(ValueText, Label + " " + Value);
}
