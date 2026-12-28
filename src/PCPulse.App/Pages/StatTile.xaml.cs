using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PCPulse.Dashboard;

namespace PCPulse.Pages;

/// <summary>A box with one figure or fact and its label.</summary>
public sealed partial class StatTile : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(StatTile), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(StatTile), new PropertyMetadata(string.Empty, static (d, _) => ((StatTile)d).Show()));

    public static readonly DependencyProperty PlacesProperty =
        DependencyProperty.Register(nameof(Places), typeof(int), typeof(StatTile), new PropertyMetadata(0, static (d, _) => ((StatTile)d).Show()));

    public static readonly DependencyProperty IsFactProperty =
        DependencyProperty.Register(nameof(IsFact), typeof(bool), typeof(StatTile), new PropertyMetadata(false, static (d, _) => ((StatTile)d).Show()));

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

    /// <summary>Gets or sets how many places the value keeps before its point, see <see cref="Readout.Places"/>: 3 for a percentage.</summary>
    public int Places
    {
        get => (int)GetValue(PlacesProperty);
        set => SetValue(PlacesProperty, value);
    }

    /// <summary>Gets or sets whether the value is a fixed fact, such as a rated speed or an address: it is shown as text, not digits.</summary>
    public bool IsFact
    {
        get => (bool)GetValue(IsFactProperty);
        set => SetValue(IsFactProperty, value);
    }

    /// <summary>Gets or sets a line under the value, such as <c>of 77.72 GB</c>.</summary>
    public string Note
    {
        get => (string)GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    /// <summary>Sets whether a fact is lettered a little smaller, for long ones such as an address.</summary>
    public bool IsSmall
    {
        set => FactText.FontSize = value ? 32 : 34;
    }

    private void Show()
    {
        FactText.Visibility = IsFact ? Visibility.Visible : Visibility.Collapsed;
        ValueText.Visibility = IsFact ? Visibility.Collapsed : Visibility.Visible;
        FactText.Text = Value;

        // A figure that can't be read keeps its places, unlit, where it has a set number of them.
        var none = Value == CardContent.NoReading && Places > 0;
        ValueText.Places = Places;
        ValueText.IsUnlit = none;
        ValueText.Text = none ? string.Empty : Value;
    }
}
