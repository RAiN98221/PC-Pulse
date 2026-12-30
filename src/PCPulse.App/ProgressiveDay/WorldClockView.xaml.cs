using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.ProgressiveDay;

/// <summary>One world clock in the Progressive Day panel.</summary>
public sealed partial class WorldClockView : UserControl, IReorderItem
{
    private WorldClockContent? _content;
    private bool _canMove;
    private bool _mouseOn;
    private bool _lifted;

    public WorldClockView()
    {
        InitializeComponent();
        PointerEntered += (_, _) => SetMouseOn(true);
        PointerExited += (_, _) => SetMouseOn(false);
        PointerCanceled += (_, _) => SetMouseOn(false);
    }

    /// <summary>Gets the clock's name, as it was typed.</summary>
    public string ClockName => _content?.Name ?? string.Empty;

    /// <summary>
    /// Gets or sets whether the clock can be dragged to another place: with other clocks beside
    /// it. Only then does it answer to the mouse.
    /// </summary>
    public bool CanMove
    {
        get => _canMove;
        set
        {
            if (value != _canMove)
            {
                _canMove = value;
                ProtectedCursor = value ? InputSystemCursor.Create(InputSystemCursorShape.SizeAll) : null;
                ShowState();
            }
        }
    }

    FrameworkElement IReorderItem.Lifted => Box;

    /// <summary>Shows the clock as it is at one moment.</summary>
    public void Show(WorldClockContent content)
    {
        if (content == _content)
        {
            return;
        }

        _content = content;
        NameText.Text = content.Name.ToUpperInvariant();
        TagText.Text = content.DayTag.ToUpperInvariant();
        TagText.Visibility = content.DayTag.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Digits.Text = content.Digits;
        Digits.Description = content.Text;
        Meridiem.Visibility = content.Hour12 ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, content.IsAfternoon ? "Afternoon" : "Morning", useTransitions: false);
    }

    /// <summary>Shows the clock as with the mouse on it; for a picture.</summary>
    public void ShowMouseOn() => SetMouseOn(true);

    /// <summary>Shows the clock as picked up, with a shadow under it, or as put down again.</summary>
    public void ShowLifted(bool on)
    {
        _lifted = on;
        Frame.Shadow = on ? new ThemeShadow() : null;
        Frame.Translation = on ? new Vector3(0, 0, 32) : Vector3.Zero;
        ShowState();
    }

    private void SetMouseOn(bool on)
    {
        _mouseOn = on;
        ShowState();
    }

    private void ShowState() => VisualStateManager.GoToState(
        this,
        _lifted ? "Lifted" : _mouseOn && _canMove ? "PointerOver" : "AtRest",
        useTransitions: false);
}
