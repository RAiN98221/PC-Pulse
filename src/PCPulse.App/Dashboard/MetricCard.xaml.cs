using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace PCPulse.Dashboard;

/// <summary>A dashboard card for one metric. It blinks while its reading is high.</summary>
public sealed partial class MetricCard : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), string.Empty);
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), string.Empty);
    public static readonly DependencyProperty SpanProperty = Register(nameof(Span), "Last 60 s");
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);

    private static readonly UISettings UserSettings = new();
    private UsageLevel _level;

    public MetricCard()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyLevel();
        Unloaded += (_, _) => Blink.Stop();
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

    /// <summary>Shows a new sample.</summary>
    public void Show(CardContent content)
    {
        Reading.Text = content.Reading;
        Detail.Text = content.Detail;
        Span = content.Span;
        Stats.Text = content.Stats;
        Chart.Show(content.Series, content.Axis);
        AutomationProperties.SetName(this, content.Description);
        if (content.Level != _level)
        {
            _level = content.Level;
            ApplyLevel();
        }
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(MetricCard), new PropertyMetadata(defaultValue));

    private void ApplyLevel()
    {
        VisualStateManager.GoToState(this, _level.ToString(), useTransitions: false);
        Blink.Stop();
        if (_level == UsageLevel.Normal)
        {
            Alert.Opacity = 0;
        }
        else if (UserSettings.AnimationsEnabled)
        {
            AlertFill.Visibility = Visibility.Visible;
            Blink.Begin();
        }
        else
        {
            // With animations turned off in Windows: a steady edge and glow, no tint.
            AlertFill.Visibility = Visibility.Collapsed;
            Alert.Opacity = 1;
        }
    }
}
