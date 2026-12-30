using System.Globalization;
using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using PCPulse.Clock;
using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Pages;
using PCPulse.ProgressiveDay;

namespace PCPulse.Settings;

/// <summary>
/// The settings, opened from the dashboard's gear or the notification area, as pages of the
/// dashboard: the work schedule, the daily alarms, the world clocks, the theme and time format,
/// where the dashboard runs and what its Disk and Network cards show, and the temperature
/// range of each kind of device. The schedule is saved with its button; everything else is
/// saved as it is changed.
/// </summary>
public sealed partial class SettingsPage : UserControl, IDetailPage
{
    private readonly MainWindow _dashboard;
    private readonly SystemMonitor _monitor;
    private readonly StartupRegistration _startup;
    private bool _folderChecked;
    private readonly bool _mute;
    private readonly DispatcherQueueTimer _toastTimer;
    private readonly DispatcherQueueTimer _listsTimer;
    private readonly (SettingsSection Section, RadioButton Link, FrameworkElement Content)[] _sections;

    // Set while the controls are being filled in, which is not the user changing them.
    private bool _showing;
    private bool _toastHeld;
    private WorkSchedule? _savedSchedule;
    private bool _scheduleShown;

    // The saved world clocks are dragged by their handles into another order.
    private readonly ReorderDrag _worldDrag;

    /// <param name="mute">Whether Test sound stays silent, as alarms do with <c>--mute</c>.</param>
    public SettingsPage(MainWindow dashboard, SystemMonitor monitor, StartupRegistration startup, bool mute)
    {
        _dashboard = dashboard;
        _monitor = monitor;
        _startup = startup;
        _mute = mute;
        InitializeComponent();
        _sections =
        [
            (SettingsSection.Schedule, NavSchedule, ScheduleSection),
            (SettingsSection.Alarms, NavAlarms, AlarmsSection),
            (SettingsSection.Clocks, NavClocks, ClocksSection),
            (SettingsSection.Appearance, NavAppearance, AppearanceSection),
            (SettingsSection.Dashboard, NavDashboard, DashboardSection),
            (SettingsSection.Temperatures, NavTemperatures, TemperaturesSection),
        ];
        NavSchedule.IsChecked = true;

        // The dashed frame stands where the row's own box does: 14 past its ends, inside its line and padding.
        // Sideways the row follows the pointer only as far as the card has room for it.
        _worldDrag = new(WorldRows, WorldSlot, horizontal: false, spacing: 0, slotReach: new Thickness(14, -10, 14, -8), acrossLimit: 16);
        _worldDrag.Moved += (from, to) => MoveWorldClock(from, to, byKeyboard: false);

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version is null ? "PC Pulse" : $"PC Pulse · version {version.ToString(3)}";

        AlarmSoundBox.ItemsSource = AlarmSounds.All.Select(static sound => sound.Name).ToArray();
        WorldZoneBox.ItemsSource = TimeZoneInfo.GetSystemTimeZones().Select(static zone => new SettingChoice(zone.Id, zone.DisplayName)).ToArray();
        ActualThemeChanged += (_, _) =>
        {
            DrawPreview();
            ShowTemperatures();
        };
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);

        _toastTimer = DispatcherQueue.CreateTimer();
        _toastTimer.Interval = TimeSpan.FromSeconds(4);
        _toastTimer.IsRepeating = false;
        _toastTimer.OnTick(HideToast);

        // The disks and networks are listed once they have been sampled, and displays come and go.
        // The temperatures beside their ranges are the ones of that moment.
        _listsTimer = DispatcherQueue.CreateTimer();
        _listsTimer.Interval = TimeSpan.FromSeconds(1);
        _listsTimer.OnTick(() =>
        {
            ShowLists();
            ShowTemperatures();
        });

        // The page is kept between visits; it follows the settings only while it shows.
        Loaded += (_, _) =>
        {
            _dashboard.SettingsChanged += OnSettingsChanged;
            _listsTimer.Start();

            // A schedule that was being edited and not saved is given up on the way out.
            _scheduleShown = false;
            ShowSettings();
        };
        Unloaded += (_, _) =>
        {
            _dashboard.SettingsChanged -= OnSettingsChanged;
            _listsTimer.Stop();
            _toastTimer.Stop();
            Toast.Visibility = Visibility.Collapsed;
        };
    }

    public event EventHandler? BackRequested;

    private ClockSettings Clock => _dashboard.Settings.Clock;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows one of the sections.</summary>
    public void Show(SettingsSection section)
    {
        foreach (var entry in _sections)
        {
            if (entry.Section == section)
            {
                entry.Link.IsChecked = true;
            }
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => ShowSettings();

    /// <summary>Fills the page in from the settings. What is being edited of the schedule is kept.</summary>
    private void ShowSettings()
    {
        _showing = true;
        if (!_scheduleShown || !Equals(_savedSchedule, Clock.Schedule))
        {
            _scheduleShown = true;
            _savedSchedule = Clock.Schedule;
            var schedule = Clock.EffectiveSchedule;
            foreach (var day in Days.Children.OfType<ToggleButton>())
            {
                day.IsChecked = schedule.Days.Contains(DayOf(day));
            }

            StartTime.Value = schedule.Start;
            EndTime.Value = schedule.End;
            var hasBreak = !string.IsNullOrEmpty(schedule.BreakStart);
            BreakSwitch.IsChecked = hasBreak;
            BreakStartTime.Value = hasBreak ? schedule.BreakStart : "12:00";
            BreakEndTime.Value = hasBreak ? schedule.BreakEnd : "13:00";
            ShowError(ScheduleError, string.Empty);
        }

        BreakTimes.Visibility = BreakSwitch.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AutoDaySwitch.IsChecked = Clock.AutoDay;
        DrawPreview();

        ShowAlarms();
        AlarmSoundBox.SelectedIndex = Math.Max(0, AlarmSounds.All.ToList().IndexOf(AlarmSounds.Find(Clock.AlarmSound)));
        AlarmWindowSwitch.IsChecked = Clock.AlarmWindow;
        ShowWorldClocks();

        (_dashboard.Theme switch
        {
            AppTheme.Light => ThemeLight,
            AppTheme.Dark => ThemeDark,
            _ => ThemeSystem,
        }).IsChecked = true;
        TimeFormatBox.SelectedIndex = Clock.Hour12 ? 0 : 1;

        StartupSwitch.IsChecked = _startup.IsEnabled;
        SensorsSwitch.IsChecked = _dashboard.Settings.AllTemperatureSensors;
        CheckFolder();
        _showing = false;
        ShowLists();
        ShowTemperatures();
    }

    // ----- The list of sections -----

    private void OnNav(object sender, RoutedEventArgs e)
    {
        // Raised for the first section while the page is still being built.
        if (_sections is null)
        {
            return;
        }

        foreach (var (_, link, content) in _sections)
        {
            content.Visibility = ReferenceEquals(link, sender) ? Visibility.Visible : Visibility.Collapsed;
        }

        Scroller.ChangeView(null, 0, null, disableAnimation: true);
        ShowTemperatures();
    }

    // ----- Schedule -----

    private static int DayOf(ToggleButton day) => int.Parse((string)day.Tag, CultureInfo.InvariantCulture);

    /// <summary>The schedule as it is being edited.</summary>
    private WorkSchedule Draft()
    {
        var days = Days.Children.OfType<ToggleButton>().Where(static day => day.IsChecked == true).Select(DayOf).Order().ToArray();
        var hasBreak = BreakSwitch.IsChecked == true;
        return new(days, StartTime.Value, EndTime.Value, hasBreak ? BreakStartTime.Value : string.Empty, hasBreak ? BreakEndTime.Value : string.Empty);
    }

    private void DrawPreview()
    {
        var preview = SchedulePreview.Create(Draft(), Clock.Hour12);
        PreviewSummary.Text = preview.Summary;

        // The time worked, or in its place what is wrong with the schedule.
        PreviewTotal.Text = preview.IsValid ? preview.Total : string.Empty;
        PreviewProblem.Text = preview.IsValid ? string.Empty : preview.Total;
        PreviewTotal.Visibility = preview.IsValid ? Visibility.Visible : Visibility.Collapsed;
        PreviewProblem.Visibility = preview.IsValid ? Visibility.Collapsed : Visibility.Visible;

        Preview.Show(preview);

        var palette = PanelPalette.For(ActualTheme == ElementTheme.Light);
        KeyWork.Fill = palette.ProgressGradient();
        KeyOff.Fill = palette.BlockOff;
        var stripes = palette.Stripes(BlockKind.BreakPassed);
        KeyBreakBox.Background = stripes.Gap;
        KeyBreakLines.Stroke = stripes.Stripe;
        KeyBreakLines.StrokeThickness = 4;
        KeyBreakLines.Data ??= StripeShapes.Diagonal(KeyBreakBox.Width, KeyBreakBox.Height, 4);
        KeyBreak.Visibility = preview.HasBreak ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnScheduleEdited(object sender, RoutedEventArgs e)
    {
        if (!_showing)
        {
            ShowError(ScheduleError, string.Empty);
            DrawPreview();
        }
    }

    private void OnBreakSwitched(object sender, RoutedEventArgs e)
    {
        BreakTimes.Visibility = BreakSwitch.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        OnScheduleEdited(sender, e);
    }

    private void OnAutoDaySwitched(object sender, RoutedEventArgs e)
    {
        var on = AutoDaySwitch.IsChecked == true;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AutoDay = on } });
        ShowToast(on ? "Day outside work hours turned on" : "Day outside work hours turned off");
    }

    private void OnSaveSchedule(object sender, RoutedEventArgs e)
    {
        var draft = Draft();
        var error = draft.Error();
        ShowError(ScheduleError, error);
        if (error.Length > 0)
        {
            return;
        }

        // What is on screen is what was saved, so it isn't filled in again.
        _savedSchedule = draft;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { Schedule = draft } });
        ShowToast("Schedule saved");
    }

    // ----- Alarms -----

    private void ShowAlarms()
    {
        AlarmRows.Children.Clear();
        foreach (var time in Clock.AlarmTimes)
        {
            var row = new SavedRow();
            row.ShowAlarm(SchedulePreview.TimeLabel(time, Clock.Hour12));
            row.RemoveRequested += (_, _) =>
            {
                _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AlarmTimes = AlarmList.Remove(settings.Clock.AlarmTimes, time) } });
                ShowToast("Alarm removed");
                AddAlarm.Focus(FocusState.Programmatic);
            };
            AlarmRows.Children.Add(row);
        }
    }

    private void OnAddAlarm(object sender, RoutedEventArgs e)
    {
        var (times, error) = AlarmList.Add(Clock.AlarmTimes, AlarmTime.Value);
        ShowError(AlarmError, error);
        if (error.Length > 0)
        {
            return;
        }

        AlarmTime.Value = string.Empty;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AlarmTimes = times } });
        ShowToast("Alarm added");
    }

    private void OnAlarmSoundChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_showing || AlarmSoundBox.SelectedIndex < 0)
        {
            return;
        }

        var id = AlarmSounds.All[AlarmSoundBox.SelectedIndex].Id;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AlarmSound = id } });
        ShowToast("Alarm sound saved");
    }

    private void OnAlarmWindowSwitched(object sender, RoutedEventArgs e)
    {
        var on = AlarmWindowSwitch.IsChecked == true;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AlarmWindow = on } });
        ShowToast(on ? "Alarm window turned on" : "Alarm window turned off");
    }

    private void OnTestSound(object sender, RoutedEventArgs e)
    {
        if (!_mute)
        {
            AlarmPlayer.Play(AlarmSounds.Find(Clock.AlarmSound));
        }

        ShowToast("Test sound playing");
    }

    // ----- World clocks -----

    private void ShowWorldClocks()
    {
        // The rows are made again, so one that was held is let go of where it was.
        _worldDrag.Cancel();
        WorldRows.Children.Clear();
        for (var index = 0; index < Clock.WorldClocks.Count; index++)
        {
            var clock = Clock.WorldClocks[index];
            var row = new SavedRow();
            row.ShowClock(clock.Name, WorldClockList.Describe(clock, _dashboard.ClockZone, _dashboard.ClockNow), canMove: Clock.WorldClocks.Count > 1);
            var at = index;
            _worldDrag.Attach(row.Grip, row);
            row.MoveRequested += (_, by) => MoveWorldClock(at, at + by, byKeyboard: true);
            row.RemoveRequested += (_, _) =>
            {
                ShowError(WorldError, string.Empty);
                _dashboard.UpdateSettings(settings => settings with
                {
                    Clock = settings.Clock with { WorldClocks = WorldClockList.Remove(settings.Clock.WorldClocks, at) },
                });
                ShowToast("Clock removed");
                AddWorldClock.Focus(FocusState.Programmatic);
            };
            WorldRows.Children.Add(row);
        }
    }

    /// <summary>Puts the clock in one place into another, which the dashboard shows at once.</summary>
    /// <param name="byKeyboard">Whether the handle was used with the keyboard, which then stays on it.</param>
    private void MoveWorldClock(int from, int to, bool byKeyboard)
    {
        var count = Clock.WorldClocks.Count;
        if (from == to || from < 0 || to < 0 || from >= count || to >= count)
        {
            return;
        }

        ShowError(WorldError, string.Empty);
        var name = Clock.WorldClocks[from].Name;
        _dashboard.UpdateSettings(settings => settings with
        {
            Clock = settings.Clock with { WorldClocks = WorldClockList.Move(settings.Clock.WorldClocks, from, to) },
        });
        ShowToast(string.Create(CultureInfo.InvariantCulture, $"{name} moved to place {to + 1} of {count}"));

        // The rows were made again for the new order.
        if (byKeyboard && to < WorldRows.Children.Count)
        {
            ((SavedRow)WorldRows.Children[to]).FocusHandle();
        }
    }

    /// <summary>Drags the saved world clock in one place to another, as a hand would (<c>--drag-clock</c>).</summary>
    public void RehearseClockDrag(int from, int to)
    {
        Show(SettingsSection.Clocks);
        _worldDrag.Rehearse(from, to, new Windows.Foundation.Point(16, -18));
    }

    private void OnAddWorldClock(object sender, RoutedEventArgs e)
    {
        var zone = (WorldZoneBox.SelectedItem as SettingChoice)?.Value;
        var (clocks, error) = WorldClockList.Add(Clock.WorldClocks, WorldName.Text, zone);
        ShowError(WorldError, error);
        if (error.Length > 0)
        {
            return;
        }

        WorldName.Text = string.Empty;
        WorldZoneBox.SelectedIndex = -1;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { WorldClocks = clocks } });
        ShowToast("Clock added");
    }

    /// <summary>Enter in the name box adds the clock, as the button does.</summary>
    private void OnWorldNameKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            OnAddWorldClock(sender, e);
        }
    }

    // ----- Appearance -----

    private void OnThemeChosen(object sender, RoutedEventArgs e)
    {
        if (_showing)
        {
            return;
        }

        _dashboard.SetTheme(ReferenceEquals(sender, ThemeLight) ? AppTheme.Light : ReferenceEquals(sender, ThemeDark) ? AppTheme.Dark : AppTheme.System);
        ShowToast("Appearance saved");
    }

    private void OnTimeFormatChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_showing || TimeFormatBox.SelectedIndex < 0)
        {
            return;
        }

        var hour12 = TimeFormatBox.SelectedIndex == 0;
        _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { Hour12 = hour12 } });
        ShowToast("Appearance saved");
    }

    // ----- Dashboard -----

    /// <summary>Lists the displays, disks and networks there are now, with the ones in use chosen.</summary>
    private void ShowLists()
    {
        var (displays, display) = DisplayChoices.From(Displays.GetAll(), DisplayNames.GetAll(), _dashboard.DisplayId);
        Fill(ScreenBox, displays, display);

        if (_monitor.Disk is { Count: > 0 } disks)
        {
            var choices = new List<SettingChoice>();
            var windows = Math.Max(0, disks.GetDiskIndex(Path.GetPathRoot(Environment.SystemDirectory) ?? string.Empty));
            var chosen = -1;
            for (var index = 0; index < disks.Count; index++)
            {
                var instance = disks.GetInstanceName(index);
                if (!DiskVolumes.TryGetDiskNumber(instance, out var number))
                {
                    continue;
                }

                // The disk Windows is on, unless another was chosen and is still there.
                if (number == _dashboard.Settings.DiskNumber || (chosen < 0 && index == windows))
                {
                    chosen = choices.Count;
                }

                choices.Add(new(number.ToString(CultureInfo.InvariantCulture), DiskVolumes.GetDisplayName(instance)));
            }

            Fill(DiskBox, choices, chosen);
        }

        if (_monitor.Network is { Count: > 0 } networks)
        {
            var choices = new List<SettingChoice>();
            for (var index = 0; index < networks.Count; index++)
            {
                choices.Add(new(networks.GetNetworkId(index), networks.GetNetworkName(index)));
            }

            var chosen = _dashboard.Settings.NetworkAdapterId is { } id ? Math.Max(0, networks.GetNetworkIndex(id)) : 0;
            Fill(NetworkBox, choices, chosen);
        }
    }

    /// <summary>Puts choices in a list, leaving it alone while it is open or already shows them.</summary>
    private void Fill(ComboBox list, IReadOnlyList<SettingChoice> choices, int chosen)
    {
        if (list.IsDropDownOpen)
        {
            return;
        }

        _showing = true;
        if (list.ItemsSource is not IReadOnlyList<SettingChoice> shown || !shown.SequenceEqual(choices))
        {
            list.ItemsSource = choices;
        }

        if (list.SelectedIndex != chosen)
        {
            list.SelectedIndex = chosen;
        }

        _showing = false;
    }

    private void OnScreenChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && ScreenBox.SelectedItem is SettingChoice choice)
        {
            // The dashboard, and these settings with it, go to that display.
            _dashboard.SetDisplay(choice.Value);
            ShowToast("Dashboard screen saved");
        }
    }

    private void OnStartupSwitched(object sender, RoutedEventArgs e)
    {
        var on = StartupSwitch.IsChecked == true;
        if (_startup.Set(on))
        {
            ShowToast(on ? "PC Pulse will start with Windows" : "PC Pulse won’t start with Windows");
        }
        else
        {
            StartupSwitch.IsChecked = _startup.IsEnabled;
            CrashLog.Note("Start with Windows couldn't be changed.", null);
        }
    }

    // A copy in a folder that others than administrators can change asks Windows for nothing, so
    // its CPU and hard drive temperatures stay hidden whatever the switch says. The page says so.
    // The folder is looked at once, away from the window's thread: every file in it is examined.
    private void CheckFolder()
    {
        if (_folderChecked)
        {
            return;
        }

        _folderChecked = true;
        _ = Task.Run(() =>
        {
            var safe = ProgramFolder.FirstUnsafePath(AppContext.BaseDirectory) is null;
            DispatcherQueue.Post(() => FolderWarning.Visibility = safe ? Visibility.Collapsed : Visibility.Visible);
        });
    }

    // The app starts or stops the reader when the setting changes; starting it is Windows' prompt.
    private void OnSensorsSwitched(object sender, RoutedEventArgs e)
    {
        var on = SensorsSwitch.IsChecked == true;
        _dashboard.UpdateSettings(settings => settings with { AllTemperatureSensors = on });
        if (!on)
        {
            ShowToast("Only the sensors any program can read are shown");
            return;
        }

        // The app asks for nothing from a folder others than administrators can change; say which it is.
        _ = Task.Run(() =>
        {
            var safe = ProgramFolder.FirstUnsafePath(AppContext.BaseDirectory) is null;
            DispatcherQueue.Post(() => ShowToast(safe
                ? "Windows will ask for administrator approval"
                : "This works from the installed copy in Program Files"));
        });
    }

    private void OnDiskChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && DiskBox.SelectedItem is SettingChoice choice)
        {
            var number = int.Parse(choice.Value, CultureInfo.InvariantCulture);
            _dashboard.UpdateSettings(settings => settings with { DiskNumber = number });
            ShowToast("Disk tile saved");
        }
    }

    private void OnNetworkChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_showing && NetworkBox.SelectedItem is SettingChoice choice)
        {
            // All adapters together is the tile's own choice, kept as nothing chosen.
            var id = NetworkBox.SelectedIndex == 0 ? null : choice.Value;
            _dashboard.UpdateSettings(settings => settings with { NetworkAdapterId = id });
            ShowToast("Network tile saved");
        }
    }

    // ----- Temperatures -----

    /// <summary>
    /// Shows each kind of device this PC has a sensor for: its reading now and the range it is
    /// shown on. Only the section that shows is kept up with the readings.
    /// </summary>
    private void ShowTemperatures()
    {
        if (TemperaturesSection.Visibility != Visibility.Visible)
        {
            return;
        }

        var ranges = _dashboard.Settings.Temperatures;
        var views = TemperatureRangeView.All(_dashboard.ShownSensors, ranges, ActualTheme == ElementTheme.Light);
        while (TemperatureRows.Children.Count > views.Count)
        {
            TemperatureRows.Children.RemoveAt(TemperatureRows.Children.Count - 1);
        }

        while (TemperatureRows.Children.Count < views.Count)
        {
            var row = new TemperatureRangeRow();
            row.Chosen += OnTemperatureChosen;
            TemperatureRows.Children.Add(row);
        }

        for (var i = 0; i < views.Count; i++)
        {
            ((TemperatureRangeRow)TemperatureRows.Children[i]).Show(views[i]);
        }

        var set = ranges.Count;
        ResetTemperatures.IsEnabled = set > 0;
        var note = set == 0 ? "Nothing is set by hand."
            : string.Create(CultureInfo.InvariantCulture, $"{set} of {views.Count * 3} values set by hand.");
        if (TemperaturesNote.Text != note)
        {
            TemperaturesNote.Text = note;
        }
    }

    private void OnTemperatureChosen(TemperatureRangeView view, int list, int index)
    {
        var device = view.Device;
        var before = _dashboard.Settings.Temperatures.For(device);
        var after = view.Choose(before, list, index);
        if (after == before)
        {
            return;
        }

        _dashboard.UpdateSettings(settings => settings with { Temperatures = settings.Temperatures.With(device, after) });
        ShowToast(view.Name + (list switch
        {
            0 => ": start saved",
            1 => ": warning level saved",
            _ => ": critical level saved",
        }));
    }

    private void OnResetTemperatures(object sender, RoutedEventArgs e)
    {
        _dashboard.UpdateSettings(static settings => settings with { Temperatures = new() });
        ShowToast("Temperature ranges reset");
    }

    // ----- Messages -----

    private static void ShowError(TextBlock where, string error)
    {
        where.Text = error;
        where.Visibility = error.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (error.Length > 0)
        {
            FrameworkElementAutomationPeer.FromElement(where)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private void ShowToast(string text)
    {
        ToastText.Text = text;
        Toast.Visibility = Visibility.Visible;
        FrameworkElementAutomationPeer.FromElement(ToastText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // It stays while the pointer or the keyboard is on it.
    private void HideToast()
    {
        if (_toastHeld)
        {
            _toastTimer.Start();
        }
        else
        {
            Toast.Visibility = Visibility.Collapsed;
        }
    }

    private void OnToastHeld(object sender, RoutedEventArgs e) => _toastHeld = true;

    private void OnToastReleased(object sender, RoutedEventArgs e) => _toastHeld = false;

    private void OnToastClosed(object sender, RoutedEventArgs e)
    {
        _toastHeld = false;
        _toastTimer.Stop();
        Toast.Visibility = Visibility.Collapsed;
    }
}
