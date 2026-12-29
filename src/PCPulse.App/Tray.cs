using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse;

/// <summary>The notification-area icon and its menu: Open, into or out of full screen, Settings and Quit.</summary>
public sealed class Tray : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly System.Drawing.Icon _image;
    private readonly RelayCommand _open;
    private readonly RelayCommand _settings;
    private readonly RelayCommand _toggleFullScreen;
    private readonly RelayCommand _quit;
    private string? _toolTip;

    public Tray(Action open, Action settings, Action toggleFullScreen, Action quit, bool fullScreen)
    {
        _open = new RelayCommand(open);
        _settings = new RelayCommand(settings);
        _toggleFullScreen = new RelayCommand(toggleFullScreen);
        _quit = new RelayCommand(quit);
        var openCommand = _open;
        var menu = Menu(fullScreen);

        // Loaded from the app folder rather than ms-appx:, which unpackaged apps can't always resolve.
        _image = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "Assets", "PCPulse.ico"));
        _icon = new TaskbarIcon
        {
            Icon = _image,
            ToolTipText = "PC Pulse",
            ContextMenuMode = ContextMenuMode.PopupMenu,
            ContextFlyout = menu,
            LeftClickCommand = openCommand,
            NoLeftClickDelay = true,
        };
        // Not in any visual tree, so create it explicitly. false: don't put the
        // process in Windows efficiency mode, which would slow monitoring later.
        _icon.ForceCreate(false);
    }

    /// <summary>Sets what the menu offers: out of full screen while the dashboard fills its display, into it otherwise.</summary>
    public void SetFullScreen(bool fullScreen) => _icon.ContextFlyout = Menu(fullScreen);

    // A new menu each time: the icon's native menu is made from the flyout it is given.
    private MenuFlyout Menu(bool fullScreen)
    {
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuFlyoutItem { Text = "Open PC Pulse", Command = _open });
        menu.Items.Add(new MenuFlyoutItem { Text = fullScreen ? "Exit full screen" : "Enter full screen", Command = _toggleFullScreen });
        menu.Items.Add(new MenuFlyoutItem { Text = "Settings", Command = _settings });
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(new MenuFlyoutItem { Text = "Quit PC Pulse", Command = _quit });
        return menu;
    }

    /// <summary>Sets the text shown when the pointer rests on the icon. Call it on the UI thread.</summary>
    public void SetToolTip(string text)
    {
        // The notification area cuts tooltips off at 127 characters.
        var shown = text.Length > 127 ? text[..127] : text;
        if (shown == _toolTip)
        {
            return;
        }

        try
        {
            _icon.ToolTipText = shown;
            _toolTip = shown;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        {
            // There is no notification area while Windows Explorer restarts. The icon comes
            // back with it, and the next reading sets the text again.
            _toolTip = null;
        }
    }

    /// <summary>Shows a notification from the icon; for an alarm that rings.</summary>
    public void Notify(string title, string message)
    {
        try
        {
            // PC Pulse plays the alarm's own sound.
            _icon.ShowNotification(title, message, NotificationIcon.Info, sound: false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            CrashLog.Note("The alarm's notification couldn't be shown.", ex);
        }
    }

    public void Dispose()
    {
        _icon.Dispose();
        _image.Dispose();
    }
}
