using Microsoft.UI.Dispatching;
using Microsoft.Win32;
using PCPulse.Clock;
using PCPulse.Dashboard;
using PCPulse.Diagnostics;
using PCPulse.ProgressiveDay;

namespace PCPulse;

/// <summary>The Progressive Day clock: redrawn once a second, just after the second begins.</summary>
public sealed partial class MainWindow
{
    private DispatcherQueueTimer? _clockTimer;
    private ProgressClock _progressClock = new(TimeZoneInfo.Local);
    private long _clockOffset;

    // Whether Workday was pressed to look at the finished shift while the day shows after work.
    private bool _peekWorkday;

    /// <summary>The time the clock shows, in milliseconds since 1970 UTC: the real time unless one was given to start from.</summary>
    private long ClockNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + _clockOffset;

    private void StartClock()
    {
        var realNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long? simulated = _simulation.ClockTime is { } time ? _progressClock.ToInstant(time) : null;
        _clockOffset = SimulationOptions.ClockOffset(simulated, realNow);

        _clockTimer = DispatcherQueue.CreateTimer();
        _clockTimer.IsRepeating = false;
        _clockTimer.Tick += (_, _) =>
        {
            ShowClock();
            WaitForNextSecond();
        };

        ProgressDay.ModeRequested += (_, mode) => ChooseClockMode(mode);
        SystemEvents.TimeChanged += OnTimeChanged;
        ShowClock();
    }

    private void RunClock(bool run)
    {
        _clockTimer?.Stop();
        if (run)
        {
            ShowClock();
            WaitForNextSecond();
        }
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

    private void ShowClock(bool zoom = false)
    {
        if (_view != DashboardView.Overview)
        {
            return;
        }

        var now = ClockNow;
        var settings = _settings.Clock;

        // Looking at the finished shift ends when the next shift begins and the day no longer takes over.
        if (_peekWorkday && _progressClock.AutoDayReason(now, settings.Mode, settings.EffectiveSchedule, settings.AutoDay) is null)
        {
            _peekWorkday = false;
        }

        ProgressDay.Show(PanelContent.From(_progressClock, now, settings, _peekWorkday), now, zoom);
    }

    private void ChooseClockMode(ClockMode mode)
    {
        var (settings, peek) = PanelContent.Choose(_progressClock, ClockNow, _settings.Clock, mode);
        _peekWorkday = peek;
        if (settings != _settings.Clock)
        {
            _settings = _settings with { Clock = settings };
            _settingsStore.Save(_settings);
        }

        ShowClock(zoom: true);
    }

    // The clock was set or the time zone changed; raised on another thread.
    private void OnTimeChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            TimeZoneInfo.ClearCachedData();
            _progressClock = new(TimeZoneInfo.Local);
            ShowClock();
        });
}
