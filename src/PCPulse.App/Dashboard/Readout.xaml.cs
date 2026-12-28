using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.ProgressiveDay;

namespace PCPulse.Dashboard;

/// <summary>
/// A reading in the Progressive Day type, see <see cref="ReadoutText"/>: <c>22.8 / 63.7 GB</c>
/// with its two numbers as seven-segment digits. Set <see cref="Places"/> for a reading that
/// keeps its width, such as a percentage.
/// </summary>
public sealed partial class Readout : UserControl
{
    public static readonly DependencyProperty TextProperty = Register(nameof(Text), string.Empty);
    public static readonly DependencyProperty PlacesProperty = Register(nameof(Places), 0);
    public static readonly DependencyProperty ShowDigitsProperty = Register(nameof(ShowDigits), true);
    public static readonly DependencyProperty IsUnlitProperty = Register(nameof(IsUnlit), false);
    public static readonly DependencyProperty AllCapsProperty = Register(nameof(AllCaps), false);
    public static readonly DependencyProperty DigitHeightProperty = Register(nameof(DigitHeight), 22.0);
    public static readonly DependencyProperty UnitSizeProperty = Register(nameof(UnitSize), 22.0);
    public static readonly DependencyProperty TextSizeProperty = Register(nameof(TextSize), 26.0);
    public static readonly DependencyProperty SpacingProperty = Register(nameof(Spacing), 20);
    public static readonly DependencyProperty InkProperty = Register<Brush?>(nameof(Ink), null);
    public static readonly DependencyProperty UnitInkProperty = Register<Brush?>(nameof(UnitInk), null);
    public static readonly DependencyProperty UnlitInkProperty = Register<Brush?>(nameof(UnlitInk), null);
    public static readonly DependencyProperty UnitFontFamilyProperty = Register<FontFamily?>(nameof(UnitFontFamily), null);

    // The room a space takes between digits and the text beside them, in ems of that text.
    private const double SpaceEm = 0.24;

    private static readonly FontFamily Narrow = new("Bahnschrift");

    public Readout()
    {
        InitializeComponent();
        Show();
    }

    /// <summary>Gets or sets the reading, such as <c>27%</c> or <c>22.8 / 63.7 GB</c>.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>
    /// Gets or sets how many places the first number has before its point. A shorter number
    /// leaves the first of them unlit, so the reading keeps its width. 0 for as many as the number has.
    /// </summary>
    public int Places
    {
        get => (int)GetValue(PlacesProperty);
        set => SetValue(PlacesProperty, value);
    }

    /// <summary>Gets or sets whether numbers are shown as digits. Without, the whole reading is text, as a name is.</summary>
    public bool ShowDigits
    {
        get => (bool)GetValue(ShowDigitsProperty);
        set => SetValue(ShowDigitsProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the reading can't be taken: its <see cref="Places"/> are all unlit,
    /// and the text beside them is as faint as they are.
    /// </summary>
    public bool IsUnlit
    {
        get => (bool)GetValue(IsUnlitProperty);
        set => SetValue(IsUnlitProperty, value);
    }

    /// <summary>Gets or sets whether the words of the reading are put in capitals; units keep their letters.</summary>
    public bool AllCaps
    {
        get => (bool)GetValue(AllCapsProperty);
        set => SetValue(AllCapsProperty, value);
    }

    /// <summary>Gets or sets the height of the digits.</summary>
    public double DigitHeight
    {
        get => (double)GetValue(DigitHeightProperty);
        set => SetValue(DigitHeightProperty, value);
    }

    /// <summary>Gets or sets the size of the text beside digits.</summary>
    public double UnitSize
    {
        get => (double)GetValue(UnitSizeProperty);
        set => SetValue(UnitSizeProperty, value);
    }

    /// <summary>Gets or sets the size of a reading that is all text.</summary>
    public double TextSize
    {
        get => (double)GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    /// <summary>Gets or sets the room between the text's letters, in thousandths of its size.</summary>
    public int Spacing
    {
        get => (int)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>Gets or sets the colour of the lit digits and the text; not set, the theme's text colour.</summary>
    public Brush? Ink
    {
        get => (Brush?)GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    /// <summary>Gets or sets the colour of the text beside digits that show nothing; not set, the text keeps its colour.</summary>
    public Brush? UnitInk
    {
        get => (Brush?)GetValue(UnitInkProperty);
        set => SetValue(UnitInkProperty, value);
    }

    /// <summary>Gets or sets the colour of the segments that aren't lit; not set, the dashboard's. The clock's panel has its own.</summary>
    public Brush? UnlitInk
    {
        get => (Brush?)GetValue(UnlitInkProperty);
        set => SetValue(UnlitInkProperty, value);
    }

    /// <summary>Gets or sets the font of the text after the digits, where it isn't the narrow one: the percent sign of a card's reading.</summary>
    public FontFamily? UnitFontFamily
    {
        get => (FontFamily?)GetValue(UnitFontFamilyProperty);
        set => SetValue(UnitFontFamilyProperty, value);
    }

    protected override AutomationPeer? OnCreateAutomationPeer() => new Peer(this);

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(Readout), new PropertyMetadata(defaultValue, static (d, _) => ((Readout)d).Show()));

    private void Show()
    {
        var text = Text ?? string.Empty;
        var parts = ShowDigits ? ReadoutText.Split(text) : ReadoutText.AllText(text);

        // A reading that can't be taken has no number to split at: its places stand in front of its text.
        if (IsUnlit && Places > 0)
        {
            parts = new(string.Empty, string.Empty, parts.HasFirst ? parts.Between : parts.Before, string.Empty, string.Empty);
        }

        var hasFirst = parts.HasFirst || (IsUnlit && Places > 0);
        var size = hasFirst ? UnitSize : TextSize;
        Write(Before, parts.Before, size, Narrow);
        Write(Between, parts.Between, size, UnitFontFamily ?? Narrow);
        Write(After, parts.After, size, UnitFontFamily ?? Narrow);
        Light(FirstDigits, hasFirst, IsUnlit && Places > 0 ? ReadoutText.NoDigits(Places) : ReadoutText.Digits(parts.First, Places));
        Light(SecondDigits, parts.HasSecond, ReadoutText.Digits(parts.Second));

        var textInk = IsUnlit && UnitInk is { } faint ? faint : Ink;
        foreach (var block in new[] { Before, Between, After })
        {
            if (textInk is null)
            {
                // Back to the theme's text colour.
                block.ClearValue(TextBlock.ForegroundProperty);
            }
            else
            {
                block.Foreground = textInk;
            }
        }

        if (Ink is { } ink)
        {
            FirstDigits.LitBrush = SecondDigits.LitBrush = ink;
        }

        if (UnlitInk is { } unlit)
        {
            FirstDigits.UnlitBrush = SecondDigits.UnlitBrush = unlit;
        }
    }

    private void Write(TextBlock block, string part, double size, FontFamily font)
    {
        var words = part.Trim();
        block.Visibility = words.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (words.Length == 0)
        {
            return;
        }

        block.Text = AllCaps ? ReadoutText.Caps(words) : words;
        block.FontSize = size;
        block.FontFamily = font;
        block.CharacterSpacing = ReferenceEquals(font, Narrow) ? Spacing : 0;

        // A space at either end becomes room beside the digits.
        block.Margin = new Thickness(
            char.IsWhiteSpace(part[0]) ? size * SpaceEm : 0,
            0,
            char.IsWhiteSpace(part[^1]) ? size * SpaceEm : 0,
            0);
    }

    private void Light(SegmentDisplay display, bool shown, (string Slots, string Lit) digits)
    {
        display.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown)
        {
            display.DigitHeight = DigitHeight;
            display.Slots = digits.Slots;
            display.Text = digits.Lit;
        }
    }

    /// <summary>Reads the reading out as text.</summary>
    private sealed partial class Peer(Readout owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(Readout);

        protected override string GetNameCore() =>
            Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(owner) is { Length: > 0 } name ? name : owner.Text ?? string.Empty;
    }
}
