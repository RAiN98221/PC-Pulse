using System.Diagnostics;

namespace PCPulse.Monitoring;

/// <summary>The kinds of data <see cref="SystemMonitor"/> collects.</summary>
public enum Metric
{
    Cpu,
    Memory,
    Disk,
    Network,
    Gpu,
    Battery,
    Temperature,
}

/// <summary>
/// Samples the collectors on a background thread, <see cref="SampleHistory.PerSecond"/> times a
/// second, but only the metrics something has subscribed to, so a hidden view costs nothing.
/// Every view shares the same samples.
/// </summary>
/// <remarks>
/// A collector is created on the sampling thread the first time its metric is subscribed, since
/// creating performance counters can take a while; until then its property is null. After each
/// sample, <see cref="Sampled"/> is raised on the sampling thread: views read the collectors
/// there or dispatch to their own thread.
/// </remarks>
public sealed class SystemMonitor : IDisposable
{
    private static readonly int MetricCount = Enum.GetValues<Metric>().Length;

    // A history holds a minute of samples in a row. One that was left alone for longer than this, as
    // while the dashboard was closed, would show old samples joined to new ones, so it starts again.
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(5);

    // How often the list of disks is compared with the one the collectors were made from.
    private static readonly TimeSpan DiskListInterval = TimeSpan.FromSeconds(10);

    private readonly TimeSpan _interval;
    private readonly Lock _gate = new();
    private readonly Lock _sampleLock = new();
    private readonly int[] _subscribers = new int[MetricCount];
    private readonly bool[] _creationFailed = new bool[MetricCount];
    private readonly long[] _lastSampled = new long[MetricCount];
    private string[]? _diskNames;
    private long _diskListRead;
    private readonly Timer _timer;
    private int _cpuDetailRequests;
    private bool _running;
    private bool _disposed;
    private long _sampleCount;

    private CpuStats? _cpu;
    private MemoryStats? _memory;
    private DiskStats? _disk;
    private NetworkStats? _network;
    private GpuStats? _gpu;
    private BatteryStats? _battery;
    private TemperatureStats? _temperature;
    private IElevatedReadings? _elevatedReadings;

    public SystemMonitor()
        : this(SampleHistory.Interval)
    {
    }

    public SystemMonitor(TimeSpan interval)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.FromMilliseconds(100));
        _interval = interval;
        _timer = new Timer(static state => ((SystemMonitor)state!).Tick(), this, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Raised on the sampling thread after each sample.</summary>
    public event EventHandler? Sampled;

    /// <summary>
    /// Gets how many samples have been taken since the monitor was made. Every history gets its
    /// new value at the same sample, so this says which samples belong to the same second.
    /// </summary>
    public long SampleCount => Interlocked.Read(ref _sampleCount);

    public CpuStats? Cpu => Volatile.Read(ref _cpu);

    public MemoryStats? Memory => Volatile.Read(ref _memory);

    public DiskStats? Disk => Volatile.Read(ref _disk);

    public NetworkStats? Network => Volatile.Read(ref _network);

    public GpuStats? Gpu => Volatile.Read(ref _gpu);

    public BatteryStats? Battery => Volatile.Read(ref _battery);

    public TemperatureStats? Temperature => Volatile.Read(ref _temperature);

    /// <summary>
    /// Gets or sets the readings of the part of PC Pulse that runs as administrator, which the
    /// temperatures use for the sensors only that part can read. Null without it.
    /// </summary>
    public IElevatedReadings? ElevatedReadings
    {
        get => Volatile.Read(ref _elevatedReadings);
        set => Volatile.Write(ref _elevatedReadings, value);
    }

    /// <summary>Starts sampling <paramref name="metric"/> until the returned subscription is disposed.</summary>
    public IDisposable Subscribe(Metric metric)
    {
        var index = (int)metric;
        if ((uint)index >= (uint)MetricCount)
        {
            throw new ArgumentOutOfRangeException(nameof(metric));
        }

        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _subscribers[index]++;
            if (!_running)
            {
                // Sample at once, so a view that opens shows values without waiting for the next beat.
                _running = true;
                _timer.Change(0, Timeout.Infinite);
            }
        }

        return new Subscription(() =>
        {
            lock (_gate)
            {
                _subscribers[index]--;
            }
        });
    }

    /// <summary>
    /// Samples CPU, plus each processor's utilization and the busiest processes, until the
    /// returned subscription is disposed. Only detail views need them.
    /// </summary>
    public IDisposable SubscribeCpuDetails()
    {
        var cpu = Subscribe(Metric.Cpu);
        Interlocked.Increment(ref _cpuDetailRequests);
        return new Subscription(() =>
        {
            Interlocked.Decrement(ref _cpuDetailRequests);
            cpu.Dispose();
        });
    }

    /// <summary>Returns whether anything has subscribed to <paramref name="metric"/>.</summary>
    public bool IsSubscribed(Metric metric)
    {
        lock (_gate)
        {
            return _subscribers[(int)metric] > 0;
        }
    }

    private void Tick()
    {
        var started = Stopwatch.GetTimestamp();
        var wanted = new bool[MetricCount];
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            for (var i = 0; i < MetricCount; i++)
            {
                wanted[i] = _subscribers[i] > 0;
            }
        }

        var sampled = false;
        lock (_sampleLock)
        {
            for (var i = 0; i < MetricCount; i++)
            {
                if (wanted[i])
                {
                    sampled |= Sample((Metric)i);
                }
            }
        }

        if (sampled)
        {
            Interlocked.Increment(ref _sampleCount);
            try
            {
                Sampled?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MonitorLog.Error("A Sampled handler failed.", ex);
            }
        }

        lock (_gate)
        {
            var anySubscribed = false;
            foreach (var count in _subscribers)
            {
                anySubscribed |= count > 0;
            }

            if (_disposed || !anySubscribed)
            {
                _running = false;
                return;
            }

            // Keep a steady rhythm: subtract the time this sample took.
            var delay = _interval - Stopwatch.GetElapsedTime(started);
            _timer.Change(delay > TimeSpan.Zero ? delay : TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Creates the collector if needed and samples it. Returns false if it can't be created.</summary>
    private bool Sample(Metric metric)
    {
        try
        {
            var last = _lastSampled[(int)metric];
            _lastSampled[(int)metric] = Stopwatch.GetTimestamp();
            if (last != 0 && Stopwatch.GetElapsedTime(last) > Longest(LongestPause, _interval * 4))
            {
                ClearHistory(metric);
            }

            if (metric is Metric.Disk or Metric.Temperature)
            {
                RefreshDisks();
            }

            switch (metric)
            {
                case Metric.Cpu:
                    if (Ensure(ref _cpu, metric, static () => new CpuStats()) is { } cpu)
                    {
                        cpu.DetailsRequested = Volatile.Read(ref _cpuDetailRequests) > 0;
                        cpu.GetData();
                        return true;
                    }

                    return false;
                case Metric.Memory:
                    return SampleWith(Ensure(ref _memory, metric, static () => new MemoryStats()), static m => m.GetData());
                case Metric.Disk:
                    return SampleWith(Ensure(ref _disk, metric, static () => new DiskStats()), static d => d.GetData());
                case Metric.Network:
                    // NetworkStats reads its first snapshot when created, so the first rate is one interval later.
                    return SampleWith(Ensure(ref _network, metric, static () => new NetworkStats()), static n => n.GetData());
                case Metric.Gpu:
                    return SampleWith(Ensure(ref _gpu, metric, static () => new GpuStats()), static g => g.GetData());
                case Metric.Battery:
                    return SampleWith(Ensure(ref _battery, metric, static () => new BatteryStats()), static b => b.GetData());
                case Metric.Temperature:
                    return SampleWith(Ensure(ref _temperature, metric, static () => new TemperatureStats()), t =>
                    {
                        t.Elevated = ElevatedReadings;
                        t.GetData();
                    });
                default:
                    return false;
            }
        }
        catch (Exception ex)
        {
            // The collectors catch their own read failures; this is a last line of defense.
            MonitorLog.Error($"Unexpected failure while sampling {metric}.", ex);
            return false;
        }
    }

    private static TimeSpan Longest(TimeSpan one, TimeSpan other) => one > other ? one : other;

    private void ClearHistory(Metric metric)
    {
        switch (metric)
        {
            case Metric.Cpu:
                _cpu?.ClearHistory();
                break;
            case Metric.Memory:
                _memory?.ClearHistory();
                break;
            case Metric.Disk:
                _disk?.ClearHistory();
                break;
            case Metric.Network:
                _network?.ClearHistory();
                break;
            case Metric.Gpu:
                _gpu?.ClearHistory();
                break;
            case Metric.Temperature:
                _temperature?.ClearHistory();
                break;
        }
    }

    /// <summary>
    /// The disk collectors list the disks when they are made. Plugging a drive in or out changes
    /// that list, and a disk number can pass to another drive, so when the list has changed the
    /// collectors are dropped here and made again from the new one by the sample that follows.
    /// </summary>
    private void RefreshDisks()
    {
        if (_diskListRead != 0 && Stopwatch.GetElapsedTime(_diskListRead) < DiskListInterval)
        {
            return;
        }

        _diskListRead = Stopwatch.GetTimestamp();
        if (DiskStats.ReadInstanceNames() is not { } names)
        {
            return;
        }

        var changed = _diskNames is not null && !names.SequenceEqual(_diskNames, StringComparer.OrdinalIgnoreCase);
        _diskNames = names;
        if (!changed)
        {
            return;
        }

        DiskDevices.Forget();
        var disk = _disk;
        var temperature = _temperature;
        Volatile.Write(ref _disk, null);
        Volatile.Write(ref _temperature, null);
        disk?.Dispose();
        temperature?.Dispose();
        _creationFailed[(int)Metric.Disk] = false;
        _creationFailed[(int)Metric.Temperature] = false;
    }

    private static bool SampleWith<T>(T? collector, Action<T> sample)
        where T : class
    {
        if (collector is null)
        {
            return false;
        }

        sample(collector);
        return true;
    }

    private T? Ensure<T>(ref T? field, Metric metric, Func<T> create)
        where T : class
    {
        if (field is not null || _creationFailed[(int)metric])
        {
            return field;
        }

        try
        {
            Volatile.Write(ref field, create());
        }
        catch (Exception ex)
        {
            _creationFailed[(int)metric] = true;
            MonitorLog.Error($"Failed to create the {metric} collector; it stays unavailable.", ex);
        }

        return field;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _timer.Dispose();

        // Wait for a sample in progress before disposing the collectors it uses.
        lock (_sampleLock)
        {
            _cpu?.Dispose();
            _memory?.Dispose();
            _disk?.Dispose();
            _gpu?.Dispose();
            _temperature?.Dispose();
        }
    }

    private sealed class Subscription(Action release) : IDisposable
    {
        private Action? _release = release;

        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
