using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse;

/// <summary>The notification-area icon and its menu: Open, Settings and Quit.</summary>
public sealed class Tray : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly System.Drawing.Icon _image;

    public Tray(Action open, Action settings, Action quit)
    {
        var openCommand = new RelayCommand(open);
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuFlyoutItem { Text = "Open PC Pulse", Command = openCommand });
        menu.Items.Add(new MenuFlyoutItem { Text = "Settings", Command = new RelayCommand(settings) });
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(new MenuFlyoutItem { Text = "Quit PC Pulse", Command = new RelayCommand(quit) });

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

    /// <summary>Sets the text shown when the pointer rests on the icon. Call it on the UI thread.</summary>
    public void SetToolTip(string text)
    {
        // The notification area cuts tooltips off at 127 characters.
        _icon.ToolTipText = text.Length > 127 ? text[..127] : text;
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
