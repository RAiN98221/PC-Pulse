using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Dashboard;

/// <summary>A dashboard card for one metric. It blinks while its reading is high.</summary>
public sealed partial class MetricCard : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), string.Empty);
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), string.Empty);
    public static readonly DependencyProperty SpanProperty = Register(nameof(Span), "Last 60 s");
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);

    // The second line's reading is the detail at the top right, which takes the line's colour.
    public static readonly DependencyProperty SecondStrokeProperty =
        DependencyProperty.Register(nameof(SecondStroke), typeof(Brush), typeof(MetricCard), new PropertyMetadata(null, static (card, e) =>
        {
            if (e.NewValue is Brush brush)
            {
                ((MetricCard)card).Detail.Foreground = brush;
            }
        }));

    public static readonly DependencyProperty ReadingGapProperty =
        DependencyProperty.Register(nameof(ReadingGap), typeof(double), typeof(MetricCard), new PropertyMetadata(20.8, static (card, e) => ((MetricCard)card).ReadingRow.ColumnSpacing = (double)e.NewValue));

    public MetricCard()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the card is chosen, to open its page.</summary>
    public event RoutedEventHandler? Click
    {
        add => Card.Click += value;
        remove => Card.Click -= value;
    }

    /// <summary>Gets or sets the card's icon, a Segoe Fluent Icons glyph.</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets the label under the chart that says what it covers.</summary>
    public string Span
    {
        get => (string)GetValue(SpanProperty);
        set => SetValue(SpanProperty, value);
    }

    /// <summary>Gets or sets the colour of the chart's line, which the reading takes too.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>
    /// Gets or sets the colour of the chart's second line, on cards that have one. The detail at
    /// the top right is then that line's reading, and takes its colour.
    /// </summary>
    public Brush? SecondStroke
    {
        get => (Brush?)GetValue(SecondStrokeProperty);
        set => SetValue(SecondStrokeProperty, value);
    }

    /// <summary>Gets or sets the room between the reading and what the device is; less on a card with a long reading.</summary>
    public double ReadingGap
    {
        get => (double)GetValue(ReadingGapProperty);
        set => SetValue(ReadingGapProperty, value);
    }

    /// <summary>Moves the keyboard to the card.</summary>
    public void TakeFocus() => Card.TakeFocus();

    /// <summary>Shows a new sample.</summary>
    public void Show(CardContent content)
    {
        Reading.Text = content.Reading;
        Detail.Text = content.Detail;
        Span = content.Span;
        Stats.Text = content.Stats;
        Chart.Show(content.Series, content.Axis);
        Card.Level = content.Level;
        SpecName.Text = content.Spec.Name;
        SpecDetail.Text = content.Spec.Detail;
        Card.Description = content.Spec.Name.Length > 0 ? content.Description + ", " + content.Spec.Name : content.Description;
        Reading.Visibility = content.HasReading ? Visibility.Visible : Visibility.Collapsed;
        NoReading.Visibility = content.HasReading ? Visibility.Collapsed : Visibility.Visible;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(MetricCard), new PropertyMetadata(defaultValue));
}
