using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Charts;

namespace PCPulse.Dashboard;

/// <summary>A dashboard card for one metric. It blinks while its reading is high.</summary>
public sealed partial class MetricCard : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), string.Empty);
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), string.Empty);
    public static readonly DependencyProperty SpanProperty = Register(nameof(Span), "Last 60 s");
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);

    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);

    // The percent sign of the reading is in the plain font, as on the clock.
    private static readonly FontFamily Plain = new("Segoe UI");

    private bool _twoGraphs;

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

    /// <summary>Gets or sets the colour of the graph, which the reading takes too.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>
    /// Gets or sets the colour of the graph's second series, on cards that have one. The detail
    /// at the top right is then that series' reading, and takes its colour.
    /// </summary>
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
        // A percentage keeps three places; where there is nothing to read they stay unlit.
        var (readingArrow, reading) = Arrow(content.Reading);
        Reading.IsUnlit = !content.HasReading;
        Reading.Places = !content.HasReading || reading.EndsWith('%') ? 3 : 0;
        Reading.UnitFontFamily = Reading.Places > 0 ? Plain : null;
        Reading.UnitSize = Reading.Places > 0 ? 34 : 30;
        Reading.Text = content.HasReading ? reading : "%";
        ReadingArrow.Visibility = readingArrow && content.HasReading ? Visibility.Visible : Visibility.Collapsed;

        // The detail is a reading too, unless it is the device's name. With two series it is
        // the second one's reading, and has that series' colour. Where the two readings stand
        // side by side, it is what they share, in words.
        var pair = content.HasTwoReadings;
        Details.Visibility = pair ? Visibility.Collapsed : Visibility.Visible;
        SharedDetail.Visibility = pair ? Visibility.Visible : Visibility.Collapsed;
        SharedDetail.Text = !pair ? string.Empty : content.DetailIsName ? content.Detail : ReadoutText.Caps(content.Detail);
        var (detailArrow, detail) = Arrow(pair ? string.Empty : content.Detail);
        var second = content.Series.Count > 1 && SecondStroke is not null;
        var shown = second ? SecondDetail : Detail;
        shown.ShowDigits = shown.AllCaps = !content.DetailIsName;
        shown.Text = detail;
        Detail.Visibility = second ? Visibility.Collapsed : Visibility.Visible;
        SecondDetail.Visibility = second ? Visibility.Visible : Visibility.Collapsed;
        DetailArrow.Visibility = detailArrow ? Visibility.Visible : Visibility.Collapsed;

        Span = content.Span;
        Stats.Text = content.Stats;
        ShowGraphs(content);
        Card.Level = content.Level;

        // Two readings that count alike stand side by side in place of the one with its device.
        ReadingRow.Visibility = pair ? Visibility.Collapsed : Visibility.Visible;
        PairRow.Visibility = pair ? Visibility.Visible : Visibility.Collapsed;
        if (pair)
        {
            ShowPaired(FirstReading, FirstArrow, FirstName, FirstDetail, content.Reading, content.Spec);
            ShowPaired(SecondReading, SecondArrow, SecondName, SecondSpecDetail, content.SecondReading, content.SecondSpec);
            Card.Description = content.Description;
            return;
        }

        SpecName.Text = content.Spec.Name;
        SpecDetail.Text = ReadoutText.Caps(content.Spec.Detail);
        Card.Description = content.Spec.Name.Length > 0 ? content.Description + ", " + content.Spec.Name : content.Description;
    }

    // One of two readings on a level: a percentage in three places with its device beside it,
    // or a rate behind the arrow of its direction.
    private static void ShowPaired(Readout reading, UIElement arrow, TextBlock name, TextBlock detail, string text, DeviceSpec spec)
    {
        var (hasArrow, value) = Arrow(text);
        var percent = value.EndsWith('%');
        reading.Places = percent ? 3 : 0;
        reading.UnitFontFamily = percent ? Plain : null;
        reading.UnitSize = percent ? 34 : 30;
        reading.Text = value;
        arrow.Visibility = hasArrow ? Visibility.Visible : Visibility.Collapsed;
        name.Text = ReadoutText.Caps(spec.Name);
        detail.Text = ReadoutText.Caps(spec.Detail);
    }

    // A second series with a scale of its own is drawn in the lower half, the first in the upper.
    private void ShowGraphs(CardContent content)
    {
        var secondAxis = content.Series.Count > 1 ? content.SecondAxis : null;
        var twoGraphs = secondAxis is not null;
        if (twoGraphs != _twoGraphs)
        {
            _twoGraphs = twoGraphs;
            Chart.Visibility = twoGraphs ? Visibility.Collapsed : Visibility.Visible;
            Halves.Visibility = twoGraphs ? Visibility.Visible : Visibility.Collapsed;
        }

        if (secondAxis is { } axis)
        {
            UpperChart.Show(new[] { content.Series[0] }, content.Axis, value => ChartScale.RateLabel(value, content.AxisUnit));
            LowerChart.Show(new[] { content.Series[1] }, axis, value => ChartScale.RateLabel(value, content.SecondAxisUnit));
        }
        else
        {
            Chart.Show(content.Series, content.Axis);
        }
    }

    // A rate comes with the arrow of its direction in front, which the card draws.
    private static (bool HasArrow, string Text) Arrow(string text) =>
        text.Length > 0 && text[0] is '\u2193' or '\u2191' ? (true, text[1..].TrimStart()) : (false, text);

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(MetricCard), new PropertyMetadata(defaultValue));
}
