using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Windows.UI.ViewManagement;

namespace PCPulse.Dashboard;

/// <summary>A dashboard card's frame. It blinks while <see cref="Level"/> isn't normal.</summary>
[ContentProperty(Name = nameof(Body))]
public sealed partial class CardFrame : UserControl
{
    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(nameof(Body), typeof(UIElement), typeof(CardFrame), new PropertyMetadata(null));

    private static readonly UISettings UserSettings = new();
    private UsageLevel _level;

    public CardFrame()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyLevel();
        Unloaded += (_, _) => Blink.Stop();
    }

    /// <summary>Raised when the card is tapped, clicked or chosen with the keyboard. A card nothing listens to can't be chosen.</summary>
    public event RoutedEventHandler? Click
    {
        add
        {
            Opener.Click += value;
            Opener.Visibility = Visibility.Visible;

            // The pointing hand over a card that opens a page.
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
        }

        remove => Opener.Click -= value;
    }

    /// <summary>Sets what a screen reader says for the card.</summary>
    public string Description
    {
        set
        {
            AutomationProperties.SetName(this, value);
            AutomationProperties.SetName(Opener, value + ". Open details");
        }
    }

    /// <summary>Gets or sets what the card shows.</summary>
    public UIElement? Body
    {
        get => (UIElement?)GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>Gets or sets how high the card's reading is.</summary>
    public UsageLevel Level
    {
        get => _level;
        set
        {
            if (_level != value)
            {
                _level = value;
                ApplyLevel();
            }
        }
    }

    /// <summary>Moves the keyboard to the card.</summary>
    public void TakeFocus() => Opener.Focus(FocusState.Programmatic);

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
            BlinkBeat.Begin(Blink);
        }
        else
        {
            // With animations turned off in Windows: a steady edge and glow, no tint.
            AlertFill.Visibility = Visibility.Collapsed;
            Alert.Opacity = 1;
        }
    }
}
