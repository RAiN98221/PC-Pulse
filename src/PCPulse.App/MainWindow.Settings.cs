using Microsoft.UI.Xaml;
using PCPulse.Dashboard;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Settings;

namespace PCPulse;

/// <summary>The dashboard's settings: read by the settings' pages, and applied as soon as they change.</summary>
public sealed partial class MainWindow
{
    // The display and theme in use. The command line's win over the saved ones until the user picks another.
    private string _displayId = KioskOptions.DefaultDisplayId;
    private AppTheme _theme;

    /// <summary>Raised when a setting has changed, on the settings' pages or on the dashboard itself.</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>Gets what PC Pulse remembers between runs.</summary>
    public AppSettings Settings => _settings;

    /// <summary>Gets the theme in use.</summary>
    public AppTheme Theme => _theme;

    /// <summary>Gets the hardware id of the display the dashboard fills, or <c>primary</c>.</summary>
    public string DisplayId => _displayId;

    /// <summary>Gets the theme in use as XAML names it.</summary>
    public ElementTheme ElementTheme => _theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    /// <summary>Brings the dashboard forward with its settings open, on the section they were left on or on a given one.</summary>
    public void ShowSettings(SettingsSection? section = null)
    {
        ShowAndActivate();
        if (_view != DashboardView.Settings)
        {
            Open(DashboardView.Settings);
        }

        if (section is { } wanted)
        {
            _settingsPage?.Show(wanted);
        }
    }

    /// <summary>Changes the settings, saves them and redraws the dashboard to match.</summary>
    public void UpdateSettings(Func<AppSettings, AppSettings> change)
    {
        var changed = change(_settings).Normalized();
        if (changed == _settings)
        {
            return;
        }

        // Kept for this run even if the file can't be written.
        _settings = changed;
        _settingsStore.Save(changed);
        UpdateView();
        ShowClock();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Changes the theme: Windows' own, light or dark.</summary>
    public void SetTheme(AppTheme theme)
    {
        _theme = theme;
        ApplyTheme();
        UpdateSettings(settings => settings with { Theme = theme });
    }

    /// <summary>Moves the dashboard to another display, where it waits if that display isn't attached.</summary>
    public void SetDisplay(string displayId)
    {
        var moved = !string.Equals(displayId, _displayId, StringComparison.OrdinalIgnoreCase);
        _displayId = displayId;
        // A display chosen by name is no longer the one the dashboard was made full screen on by hand.
        UpdateSettings(settings => settings with { DisplayId = displayId, DisplayAt = moved ? null : settings.DisplayAt });
        if (moved && _wanted && !_quitting)
        {
            if (_fullScreen)
            {
                Place(orInAWindow: false, activate: false);
            }
            else if (DisplayInfo.Find(Displays.GetAll(), displayId) is { } display)
            {
                // Out of full screen the choice moves the window there, and full screen then fills that display.
                MoveWindowTo(display);
            }
        }
    }

    private void ApplyTheme()
    {
        if (Content is FrameworkElement root)
        {
            root.RequestedTheme = ElementTheme;
        }
    }

    /// <summary>
    /// The disk the Disk card shows: the one chosen in the settings, or the disk Windows is on
    /// if none was chosen or the chosen one is gone.
    /// </summary>
    private int CardDiskIndex(DiskStats disks)
    {
        if (_settings.DiskNumber is { } wanted)
        {
            for (var index = 0; index < disks.Count; index++)
            {
                if (DiskVolumes.TryGetDiskNumber(disks.GetInstanceName(index), out var number) && number == wanted)
                {
                    return index;
                }
            }
        }

        return Math.Max(0, disks.GetDiskIndex(Path.GetPathRoot(Environment.SystemDirectory) ?? string.Empty));
    }
}
