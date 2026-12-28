using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Charts;

namespace PCPulse.Pages;

/// <summary>A detail page's main graph with its captions.</summary>
public sealed partial class PageGraph : UserControl
{
    public static readonly DependencyProperty CaptionProperty = Register(nameof(Caption), string.Empty);
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty SecondStrokeProperty = Register<Brush?>(nameof(SecondStroke), null);

    public PageGraph()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets what the graph plots, such as <c>% Utilization</c>.</summary>
    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    /// <summary>Gets or sets the colour of the first trace.</summary>
    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the colour of the second trace, if there is one.</summary>
    public Brush? SecondStroke
    {
        get => (Brush?)GetValue(SecondStrokeProperty);
        set => SetValue(SecondStrokeProperty, value);
    }

    /// <summary>Gets or sets the height of the graph itself, without its captions.</summary>
    public double GraphHeight
    {
        get => Graph.Height;
        set => Graph.Height = value;
    }

    /// <summary>Gets or sets how many labels the scale has: 5 for a percentage, 3 for a rate.</summary>
    public int LabelCount
    {
        get => Graph.LabelCount;
        set => Graph.LabelCount = value;
    }

    /// <summary>Gets or sets what the first trace is, for the legend of a graph with two.</summary>
    public string FirstName
    {
        get => FirstMark.Text;
        set => FirstMark.Text = value;
    }

    public string SecondName
    {
        get => SecondMark.Text;
        set => SecondMark.Text = value;
    }

    /// <summary>Gets or sets what a screen reader says for the graph.</summary>
    public string Description
    {
        get => AutomationProperties.GetName(Graph);
        set => AutomationProperties.SetName(Graph, value);
    }

    /// <summary>Shows new samples and the minute's figures, such as <c>Avg 24% · Peak 54%</c>.</summary>
    public void Show(IReadOnlyList<IReadOnlyList<float>> series, ChartAxis axis, string stats)
    {
        Graph.Show(series, axis);
        StatsText.Text = stats;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(PageGraph), new PropertyMetadata(defaultValue));
}
