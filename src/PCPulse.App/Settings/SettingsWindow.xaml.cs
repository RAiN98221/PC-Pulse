using System.Globalization;
using System.Reflection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using PCPulse.Clock;
using PCPulse.Diagnostics;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.ProgressiveDay;
using Windows.Foundation;

namespace PCPulse.Settings;

/// <summary>
/// The settings window, opened from the notification area or the dashboard's gear: the work
/// schedule, the daily alarms, the theme and time format, and where the dashboard runs and what
/// its Disk and Network cards show. It follows the Progressive Day extension's settings page.
/// The schedule is saved with its button; everything else is saved as it is changed.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private readonly MainWindow _dashboard;
    private readonly SystemMonitor _monitor;
    private readonly StartupRegistration _startup;
    private readonly bool _mute;
    private readonly List<IDisposable> _sampling = [];
    private readonly DispatcherQueueTimer _toastTimer;
    private readonly DispatcherQueueTimer _listsTimer;
    private readonly (RadioButton Link, FrameworkElement Section)[] _sections;

    // Set while the controls are being filled in, which is not the user changing them.
    private bool _showing;

    // A section's link was pressed: it stays lit until the page is scrolled by hand.
    private bool _linkChosen;
    private bool _toastHeld;

    // Set while the list of sections is following the page, which is not a link being chosen.
    private bool _following;
    private WorkSchedule? _savedSchedule;
    private bool _scheduleShown;

    /// <param name="mute">Whether Test sound stays silent, as alarms do with <c>--mute</c>.</param>
    public SettingsWindow(MainWindow dashboard, SystemMonitor monitor, StartupRegistration startup, bool mute)
    {
        _dashboard = dashboard;
        _monitor = monitor;
        _startup = startup;
        _mute = mute;
        InitializeComponent();
        _sections =
        [
            (NavSchedule, ScheduleSection),
            (NavAlarms, AlarmsSection),
            (NavWorld, WorldSection),
            (NavAppearance, AppearanceSection),
            (NavDashboard, DashboardSection),
        ];
        _following = true;
        NavSchedule.IsChecked = true;
        _following = false;

        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        AppWindow.SetIcon(Path.Combine(assets, "PCPulse.ico"));

        // Like the dashboard, no taskbar button; the tray icon's Settings brings this window forward.
        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.IsMinimizable = false;
        }
        Logo.Source = new BitmapImage(new Uri(Path.Combine(assets, "PCPulse.png")));
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version is null ? string.Empty : $"Version {version.ToString(3)}";
        WindowPlacement.Centre(this, 1280, 900);

        AlarmSoundBox.ItemsSource = AlarmSounds.All.Select(static sound => sound.Name).ToArray();
        WorldZoneBox.ItemsSource = TimeZoneInfo.GetSystemTimeZones().Select(static zone => new SettingChoice(zone.Id, zone.DisplayName)).ToArray();
        Root.ActualThemeChanged += (_, _) => DrawPreview();

        // Scrolling by hand lets the list of sections follow the page again.
        Scroller.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, _) => _linkChosen = false), handledEventsToo: true);
        Scroller.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, _) => _linkChosen = false), handledEventsToo: true);

        _toastTimer = DispatcherQueue.CreateTimer();
        _toastTimer.Interval = TimeSpan.FromSeconds(4);
        _toastTimer.IsRepeating = false;
        _toastTimer.Tick += (_, _) => HideToast();

        // The disks and networks are listed once they have been sampled, and displays come and go.
        _sampling.Add(monitor.Subscribe(Metric.Disk));
        _sampling.Add(monitor.Subscribe(Metric.Network));
        _listsTimer = DispatcherQueue.CreateTimer();
        _listsTimer.Interval = TimeSpan.FromSeconds(1);
        _listsTimer.Tick += (_, _) => ShowLists();
        _listsTimer.Start();

        _dashboard.SettingsChanged += OnSettingsChanged;
        Closed += (_, _) =>
        {
            _dashboard.SettingsChanged -= OnSettingsChanged;
            _listsTimer.Stop();
            _toastTimer.Stop();
            _sampling.ForEach(static subscription => subscription.Dispose());
            _sampling.Clear();
        };

        ShowSettings();
    }

    private ClockSettings Clock => _dashboard.Settings.Clock;

    /// <summary>Saves a picture of the window as it shows, and one of the whole page beside it (<c>-page</c>).</summary>
    public async Task SaveSnapshotAsync(string path)
    {
        await Picture.SaveAsync(Page, SnapshotOptions.Beside(path, "-page"));
        await Picture.SaveAsync(Root, path);
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => ShowSettings();

    /// <summary>Fills the window in from the settings. What is being edited of the schedule is kept.</summary>
    private void ShowSettings()
    {
        _showing = true;
        Root.RequestedTheme = _dashboard.ElementTheme;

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
        _showing = false;
        ShowLists();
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

        var palette = PanelPalette.For(Root.ActualTheme == ElementTheme.Light);
        KeyWork.Fill = palette.ProgressGradient();
        KeyOff.Fill = palette.BlockOff;
        var stripes = palette.Stripes(BlockKind.BreakPassed);
        KeyBreakBox.Background = stripes.Gap;
        KeyBreakLines.Stroke = stripes.Stripe;
        KeyBreakLines.StrokeThickness = 2;
        KeyBreakLines.Data ??= StripeShapes.Diagonal(KeyBreakBox.Width, KeyBreakBox.Height, 2);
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
        ShowToast(on ? "Day after work turned on" : "Day after work turned off");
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
            var label = SchedulePreview.TimeLabel(time, Clock.Hour12);
            var row = new Grid { Style = (Style)Root.Resources["RowStyle"] };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = "\uEA8F", Style = (Style)Root.Resources["AlarmIconStyle"] });

            var text = new TextBlock { Text = label, Style = (Style)Root.Resources["AlarmTimeStyle"] };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            words.Children.Add(new TextBlock { Text = "\uE74D", FontSize = 14, Style = (Style)Root.Resources["IconStyle"] });
            words.Children.Add(new TextBlock { Text = "Remove", VerticalAlignment = VerticalAlignment.Center });
            var remove = new Button { Content = words, Style = (Style)Root.Resources["RemoveButtonStyle"], VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(remove, $"Remove the {label} alarm");
            remove.Click += (_, _) =>
            {
                _dashboard.UpdateSettings(settings => settings with { Clock = settings.Clock with { AlarmTimes = AlarmList.Remove(settings.Clock.AlarmTimes, time) } });
                ShowToast("Alarm removed");
                AddAlarm.Focus(FocusState.Programmatic);
            };
            Grid.SetColumn(remove, 2);
            row.Children.Add(remove);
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
        WorldRows.Children.Clear();
        for (var index = 0; index < Clock.WorldClocks.Count; index++)
        {
            var clock = Clock.WorldClocks[index];
            var row = new Grid { Style = (Style)Root.Resources["RowStyle"] };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = "\uE774", Style = (Style)Root.Resources["RowIconStyle"] });

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
            text.Children.Add(new TextBlock { Text = clock.Name, FontSize = 16, Style = (Style)Root.Resources["AlarmTimeStyle"] });
            text.Children.Add(new TextBlock
            {
                Text = WorldClockList.Describe(clock, _dashboard.ClockZone, _dashboard.ClockNow),
                Style = (Style)Root.Resources["HintStyle"],
            });
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            words.Children.Add(new TextBlock { Text = "\uE74D", FontSize = 14, Style = (Style)Root.Resources["IconStyle"] });
            words.Children.Add(new TextBlock { Text = "Remove", VerticalAlignment = VerticalAlignment.Center });
            var remove = new Button { Content = words, Style = (Style)Root.Resources["RemoveButtonStyle"], VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(remove, $"Remove the {clock.Name} clock");
            var at = index;
            remove.Click += (_, _) =>
            {
                ShowError(WorldError, string.Empty);
                _dashboard.UpdateSettings(settings => settings with
                {
                    Clock = settings.Clock with { WorldClocks = WorldClockList.Remove(settings.Clock.WorldClocks, at) },
                });
                ShowToast("Clock removed");
                AddWorldClock.Focus(FocusState.Programmatic);
            };
            Grid.SetColumn(remove, 2);
            row.Children.Add(remove);
            WorldRows.Children.Add(row);
        }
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
        Root.RequestedTheme = _dashboard.ElementTheme;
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
            _dashboard.SetDisplay(choice.Value);
            ShowToast("Dashboard screen saved");

            // The dashboard may have come to this display; the settings stay in front of it.
            Activate();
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
            DispatcherQueue.TryEnqueue(() => ShowToast(safe
                ? "Windows will ask for administrator rights"
                : "Move PC Pulse to a folder only administrators can change first"));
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

    // ----- The list of sections -----

    // Click for a press, and Checked for a screen reader's "select", which is not a click.
    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (_following)
        {
            return;
        }

        foreach (var (link, section) in _sections)
        {
            if (ReferenceEquals(link, sender))
            {
                _linkChosen = true;
                var top = section.TransformToVisual(Page).TransformPoint(new Point(0, 0)).Y;
                Scroller.ChangeView(null, Math.Max(0, top - 24), null);
            }
        }
    }

    // The section in view: the last whose top is in the upper 40% of the page, or the last of all at the end.
    private void OnScrolled(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_linkChosen)
        {
            return;
        }

        var current = _sections[0].Link;
        if (Scroller.ScrollableHeight > 0 && Scroller.VerticalOffset >= Scroller.ScrollableHeight - 1)
        {
            current = _sections[^1].Link;
        }
        else
        {
            foreach (var (link, section) in _sections)
            {
                if (section.TransformToVisual(Scroller).TransformPoint(new Point(0, 0)).Y <= Scroller.ViewportHeight * 0.4)
                {
                    current = link;
                }
            }
        }

        _following = true;
        current.IsChecked = true;
        _following = false;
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
