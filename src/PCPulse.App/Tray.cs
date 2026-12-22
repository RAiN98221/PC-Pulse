using H.NotifyIcon;
using H.NotifyIcon.Core;
using Microsoft.UI.Xaml.Controls;

namespace PCPulse;

/// <summary>The notification-area icon and its menu: Open and Quit for now.</summary>
public sealed class Tray : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly System.Drawing.Icon _image;

    public Tray(Action open, Action quit)
    {
        var openCommand = new RelayCommand(open);
        var menu = new MenuFlyout();
        menu.Items.Add(new MenuFlyoutItem { Text = "Open PC Pulse", Command = openCommand });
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

    public void Dispose()
    {
        _icon.Dispose();
        _image.Dispose();
    }
}
