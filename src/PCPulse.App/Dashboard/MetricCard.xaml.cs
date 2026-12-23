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
    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);

    private readonly SolidColorBrush _temperatureBrush = new();

    public MetricCard()
    {
        InitializeComponent();
        Temperature.Foreground = _temperatureBrush;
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

    /// <summary>Gets or sets the colour of the chart's line.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the colour of the chart's second line, on cards that have one.</summary>
    public Brush? SecondStroke
    {
        get => (Brush?)GetValue(SecondStrokeProperty);
        set => SetValue(SecondStrokeProperty, value);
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

        var description = content.Description;
        if (content.Temperature is { } temperature)
        {
            description += ", " + (temperature.IsAvailable ? temperature.Text : "temperature not available");
            if (temperature.Color is { } color)
            {
                Temperature.Text = temperature.Text;
                _temperatureBrush.Color = color.ToColor();
            }

            Temperature.Visibility = temperature.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
            NoTemperature.Visibility = temperature.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
        }
        else
        {
            Temperature.Visibility = Visibility.Collapsed;
            NoTemperature.Visibility = Visibility.Collapsed;
        }

        Card.Description = description;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(MetricCard), new PropertyMetadata(defaultValue));
}
