using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;
using VirtualKey = Windows.System.VirtualKey;

namespace PCPulse.Settings;

/// <summary>
/// A saved alarm or world clock on its Settings page, with the button that removes it. A world
/// clock also has a handle, which moves it to another place among the clocks: by dragging, or
/// with Alt+Up and Alt+Down.
/// </summary>
public sealed partial class SavedRow : UserControl, IReorderItem
{
    public SavedRow()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the row's Remove button is used.</summary>
    public event EventHandler? RemoveRequested;

    /// <summary>Raised when the handle is asked with the keyboard to move the row: -1 for up, 1 for down.</summary>
    public event EventHandler<int>? MoveRequested;

    /// <summary>Gets the handle the row is dragged by.</summary>
    public UIElement Grip => Handle;

    FrameworkElement IReorderItem.Lifted => Box;

    /// <summary>Shows an alarm.</summary>
    /// <param name="time">Its time as the clock shows times, such as <c>10:30 AM</c>.</param>
    public void ShowAlarm(string time)
    {
        AlarmIcon.Visibility = Visibility.Visible;
        TimeBox.Visibility = Visibility.Visible;
        Time.Text = time;
        AutomationProperties.SetName(this, time);
        AutomationProperties.SetName(Remove, $"Remove the {time} alarm");
    }

    /// <summary>Shows a world clock.</summary>
    /// <param name="detail">Its time zone and how far it is from here.</param>
    /// <param name="canMove">Whether there are other clocks to move it among.</param>
    public void ShowClock(string name, string detail, bool canMove)
    {
        ClockIcon.Visibility = Visibility.Visible;
        NameText.Visibility = Visibility.Visible;
        DetailText.Visibility = Visibility.Visible;
        HandleBox.Visibility = Visibility.Visible;
        Handle.IsEnabled = canMove;
        NameText.Text = name;
        DetailText.Text = detail;
        AutomationProperties.SetName(Handle, $"Move the {name} clock");
        AutomationProperties.SetName(Remove, $"Remove the {name} clock");
    }

    /// <summary>Moves the keyboard to the handle; for a row that was just moved with it.</summary>
    public void FocusHandle() => Handle.Focus(FocusState.Keyboard);

    /// <summary>Shows the row as picked up, with a shadow under it, or as put down again.</summary>
    public void ShowLifted(bool on)
    {
        Frame.Shadow = on ? new ThemeShadow() : null;
        Frame.Translation = on ? new Vector3(0, 0, 32) : Vector3.Zero;
        VisualStateManager.GoToState(this, on ? "Lifted" : "AtRest", useTransitions: false);
    }

    private void OnRemove(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke(this, EventArgs.Empty);

    private void OnHandleKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.KeyStatus.IsMenuKeyDown && e.Key is VirtualKey.Up or VirtualKey.Down)
        {
            e.Handled = true;
            MoveRequested?.Invoke(this, e.Key == VirtualKey.Up ? -1 : 1);
        }
    }
}

/// <summary>The handle a row is dragged by: a button that shows the pointer for moving.</summary>
public sealed class GripButton : Button
{
    public GripButton()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeAll);
    }
}
