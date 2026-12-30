using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using PCPulse.Clock;
using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.ProgressiveDay;
using PCPulse.Settings;

namespace PCPulse;

/// <summary>
/// The Progressive Day clock: redrawn once a second, just after the second begins. The same beat
/// watches for alarms, also while the dashboard is hidden.
/// </summary>
public sealed partial class MainWindow
{
    private readonly AlarmWatcher _alarms = new();
    private DispatcherQueueTimer? _clockTimer;
    private ProgressClock _progressClock = new(TimeZoneInfo.Local);
    private long _clockOffset;

    // Whether Workday was pressed to look at the shift while the day shows outside work hours.
    private bool _peekWorkday;

    // Whether the overview's timeline last showed the day, and when that was.
    private (bool IsDay, long At)? _shownScale;

    // When the alarm that is ringing was set for; it rings until it is dismissed or another takes its place.
    private long? _ringing;

    /// <summary>Raised when an alarm rings.</summary>
    public event EventHandler<AlarmNotice>? AlarmRang;

    /// <summary>Raised when the ringing alarm is dismissed, here or in its own window.</summary>
    public event EventHandler? AlarmStopped;

    /// <summary>The time the clock shows, in milliseconds since 1970 UTC: the real time unless one was given to start from.</summary>
    /// <summary>Gets the moment the clock shows, in milliseconds since 1970 UTC: now, unless <c>--clock-time</c> moved it.</summary>
    internal long ClockNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + _clockOffset;

    /// <summary>Gets this PC's time zone, as the clock last read it.</summary>
    internal TimeZoneInfo ClockZone => _progressClock.Zone;

    private void StartClock()
    {
        var realNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long? simulated = _simulation.ClockTime is { } time ? _progressClock.ToInstant(time) : null;
        _clockOffset = SimulationOptions.ClockOffset(simulated, realNow);

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.IsRepeating = false;
        _clockTimer.OnTick(() =>
        {
            CheckAlarms();

            // Nothing is drawn while the dashboard is hidden.
            if (AppWindow.IsVisible)
            {
                ShowClock();
            }

            WaitForNextSecond();
        });

        ProgressDay.ModeRequested += (_, mode) => ChooseClockMode(mode);
        ProgressDay.DetailsRequested += (_, _) => Open(DashboardView.Clock);
        ProgressDay.WorldClockMoved += (_, move) => MoveWorldClock(move);
        ProgressDay.AlarmDismissed += (_, _) => DismissAlarm();
        ProgressDay.SettingsRequested += (_, _) => Open(DashboardView.Settings);
        ProgressDay.FullScreenRequested += (_, on) => SetFullScreen(on);
        ProgressDay.IsFullScreen = FullScreen;
        FullScreenChanged += (_, _) => ProgressDay.IsFullScreen = FullScreen;
        SystemEvents.TimeChanged += OnTimeChanged;
        CheckAlarms();
        ShowClock();
        WaitForNextSecond();
    }

    private void StopClock()
    {
        _clockTimer?.Stop();
        SystemEvents.TimeChanged -= OnTimeChanged;
    }

    // A little after the second begins, so that a tick that comes early still shows the new second.
    private void WaitForNextSecond()
    {
        if (_clockTimer is { } timer && !_quitting)
        {
            timer.Interval = TimeSpan.FromMilliseconds(1010 - (ClockNow % 1000));
            timer.Start();
        }
    }

    private void CheckAlarms()
    {
        if (_alarms.Check(_progressClock, _settings.Clock.AlarmTimes, ClockNow) is not { } time)
        {
            return;
        }

        _ringing = time;
        if (!_simulation.Mute)
        {
            AlarmPlayer.Play(AlarmSounds.Find(_settings.Clock.AlarmSound));
        }

        // The banner and its Dismiss are on the overview, so a page gives way to it.
        if (_view != DashboardView.Overview)
        {
            Open(DashboardView.Overview);
        }
        else
        {
            ShowClock();
        }

        // Enter or Space dismisses it, as in the extension.
        DispatcherQueue.Post(ProgressDay.FocusDismiss);

        var clock = _settings.Clock;
        AlarmRang?.Invoke(this, new AlarmNotice(
            AlarmContent.From(_progressClock, time, clock.Hour12),
            _progressClock.Summary(ClockNow, clock.Mode, clock.EffectiveSchedule, clock.Hour12, clock.AutoDay, beforeWork: true)));
    }

    /// <summary>Stops the ringing alarm's banner. Its sound has played by then.</summary>
    public void DismissAlarm()
    {
        if (_ringing is null)
        {
            return;
        }

        _ringing = null;
        ShowClock();
        ProgressDay.TakeFocus();
        AlarmStopped?.Invoke(this, EventArgs.Empty);
    }

    private void ShowClock(bool zoom = false)
    {
        var now = ClockNow;
        var settings = _settings.Clock;
        if (_view == DashboardView.Clock)
        {
            _clockPage?.Show(ClockPageContent.From(_progressClock, now, settings, _ringing), now);
            return;
        }

        if (_view != DashboardView.Overview)
        {
            return;
        }

        // Looking at the shift ends when a shift begins and the day no longer takes over.
        if (_peekWorkday && _progressClock.AutoDayReason(now, settings.Mode, settings.EffectiveSchedule, settings.AutoDay, beforeWork: true) is null)
        {
            _peekWorkday = false;
        }

        // When the timeline changes between the day and the shift by itself, as work begins or
        // ends, it moves over as it does for a press of Day or Workday. Only from one second
        // to the next: not after the dashboard was hidden or another view was open.
        var content = PanelContent.From(_progressClock, now, settings, _peekWorkday);
        var turned = _shownScale is { } shown && shown.IsDay != content.IsDay && Math.Abs(now - shown.At) < 3000;
        _shownScale = (content.IsDay, now);

        var alarm = _ringing is { } rang ? AlarmContent.From(_progressClock, rang, settings.Hour12) : null;
        ProgressDay.Show(content, now, zoom || turned, alarm);
    }

    /// <summary>Keeps the world clocks in the order one of them was dragged into, and shows them so.</summary>
    private void MoveWorldClock(WorldClockMove move) => UpdateSettings(settings => settings with
    {
        Clock = settings.Clock with { WorldClocks = WorldClockList.Move(settings.Clock.WorldClocks, move.From, move.To) },
    });

    private void ChooseClockMode(ClockMode mode)
    {
        var (settings, peek) = PanelContent.Choose(_progressClock, ClockNow, _settings.Clock, mode);
        _peekWorkday = peek;
        UpdateSettings(all => all with { Clock = settings });

        ShowClock(zoom: true);
    }

    // The clock was set or the time zone changed; raised on another thread.
    private void OnTimeChanged(object? sender, EventArgs e) =>
        DispatcherQueue.Post(() =>
        {
            TimeZoneInfo.ClearCachedData();
            _progressClock = new(TimeZoneInfo.Local);
            ShowClock();
        });
}
