using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace PCPulse.Pages;

/// <summary>The frame of a detail page: its header with the back button, and the page's own content.</summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class PageFrame : UserControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), string.Empty);
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), string.Empty);
    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(PageFrame), new PropertyMetadata(string.Empty, static (d, _) => ((PageFrame)d).PlaceTitle()));
    public static readonly DependencyProperty BodyProperty = Register<UIElement?>(nameof(Body), null);
    public static readonly DependencyProperty ActionsProperty = Register<UIElement?>(nameof(Actions), null);

    // How far above the header's bottom the name stands. With a detail after it the line is
    // two pixels higher: that is where the design's browser put the two sizes together.
    private const double TitleRise = 19.6, TitleRiseWithSubtitle = 21.6, SubtitleGap = 26;

    public PageFrame()
    {
        InitializeComponent();
        PlaceTitle();
    }

    /// <summary>Raised when the back button is used.</summary>
    public event EventHandler? BackRequested;

    /// <summary>Gets or sets the page's icon, a Segoe Fluent Icons glyph.</summary>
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

    /// <summary>Gets or sets the detail after the title, such as the device's model.</summary>
    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>Gets or sets the page's content.</summary>
    public UIElement? Body
    {
        get => (UIElement?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>Gets or sets buttons at the right of the header, on pages that have any.</summary>
    public UIElement? Actions
    {
        get => (UIElement?)GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    /// <summary>Moves the keyboard to the back button, so Enter or Space goes back.</summary>
    public void FocusBack() => Back.Focus(FocusState.Programmatic);

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(PageFrame), new PropertyMetadata(defaultValue));

    private void PlaceTitle()
    {
        var rise = string.IsNullOrEmpty(Subtitle) ? TitleRise : TitleRiseWithSubtitle;
        TitleText.Margin = new Thickness(0, 0, 0, rise);
        SubtitleText.Margin = new Thickness(SubtitleGap, 0, 0, rise);
    }

    private void OnBack(object sender, RoutedEventArgs e) => BackRequested?.Invoke(this, EventArgs.Empty);
}
