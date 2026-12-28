using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse.Dashboard;

/// <summary>
/// One line of narrow bold text, <see cref="Line"/> high. Its size, weight, colour and letter
/// spacing are the control's own font properties; the letters stand where a browser stands
/// text of that size in a line of that height, which is how the design was drawn.
/// </summary>
public sealed partial class TextLine : UserControl
{
    public static readonly DependencyProperty TextProperty = Register(nameof(Text), string.Empty);
    public static readonly DependencyProperty LineProperty = Register(nameof(Line), 32.0);
    public static readonly DependencyProperty CapsProperty = Register(nameof(Caps), true);
    public static readonly DependencyProperty LowerProperty = Register(nameof(Lower), 0.0);
    public static readonly DependencyProperty WrapsProperty = Register(nameof(Wraps), false);

    /// <summary>
    /// How far under the middle of its line text stands, as a part of its size: measured from
    /// the design's renders, where 22 px text in a 32 px line stands 22 px from the line's top.
    /// </summary>
    public const double BaselineDrop = 0.285;

    // About how tall a text block makes the first of its lines when it is cut to its letters,
    // as a part of the text's size. Only used to count the lines, so it need not be exact.
    private const double FirstLineHeight = 0.75;

    public TextLine()
    {
        InitializeComponent();
        RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => Show());
        RegisterPropertyChangedCallback(CharacterSpacingProperty, (_, _) => Show());
        Words.SizeChanged += (_, _) => FitLines();
        Show();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the height of the line.</summary>
    public double Line
    {
        get => (double)GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    /// <summary>Gets or sets whether the words are put in capitals; units keep their letters.</summary>
    public bool Caps
    {
        get => (bool)GetValue(CapsProperty);
        set => SetValue(CapsProperty, value);
    }

    /// <summary>
    /// Gets or sets how far the letters stand under their usual place in the line, where the
    /// text shares a line with digits that stand lower.
    /// </summary>
    public double Lower
    {
        get => (double)GetValue(LowerProperty);
        set => SetValue(LowerProperty, value);
    }

    /// <summary>
    /// Gets or sets whether words that don't fit go on to further lines, each
    /// <see cref="Line"/> high, where otherwise the line is cut short with an ellipsis.
    /// </summary>
    public bool Wraps
    {
        get => (bool)GetValue(WrapsProperty);
        set => SetValue(WrapsProperty, value);
    }

    /// <summary>Where text of <paramref name="size"/> stands in a line <paramref name="line"/> high, from the line's bottom.</summary>
    public static double BaselineFromBottom(double size, double line) => (line / 2) - (size * BaselineDrop);

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(TextLine), new PropertyMetadata(defaultValue, static (d, _) => ((TextLine)d).Show()));

    private void Show()
    {
        var text = Text ?? string.Empty;
        Words.Text = Caps ? ReadoutText.Caps(text) : text;

        // The room between letters is the one font property a text block doesn't take from its control.
        Words.CharacterSpacing = CharacterSpacing;
        var below = Math.Max(0, BaselineFromBottom(FontSize, Line) - Lower);
        if (Wraps)
        {
            // The box is a whole number of lines high and the last line stands in it as a
            // single line would; the lines over it are a line apart, foot to foot.
            Box.Height = double.NaN;
            Words.TextWrapping = TextWrapping.Wrap;
            Words.TextTrimming = TextTrimming.None;
            Words.LineStackingStrategy = LineStackingStrategy.BaselineToBaseline;
            Words.LineHeight = Line;
            Words.Margin = new Thickness(0, 0, 0, below);
            FitLines();
        }
        else
        {
            Box.Height = Line;
            Box.MinHeight = 0;
            Words.TextWrapping = TextWrapping.NoWrap;
            Words.TextTrimming = TextTrimming.CharacterEllipsis;
            Words.LineStackingStrategy = LineStackingStrategy.MaxHeight;
            Words.LineHeight = 0;
            Words.Margin = new Thickness(0, 0, 0, below);
        }
    }

    // Makes the box as high as the lines the words take. The text block reaches from the top
    // of the first line's letters to the last line's foot, so what it has over one line's
    // letters is its further lines.
    private void FitLines()
    {
        if (!Wraps)
        {
            return;
        }

        var further = Math.Max(0, Words.ActualHeight - (FontSize * FirstLineHeight)) / Line;
        Box.MinHeight = ((int)Math.Round(further) + 1) * Line;
    }
}
