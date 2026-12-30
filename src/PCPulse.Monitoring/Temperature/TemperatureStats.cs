using System.Diagnostics;

namespace PCPulse.Monitoring;

/// <summary>
/// The temperature sensors of this PC: the CPU, each GPU and each disk, and with the CPU and
/// the GPUs the speed of the fan that cools them. Memory modules are
/// not listed: PC Pulse has no way to read them, and many have no sensor. Without
/// administrator rights only NVIDIA GPUs and NVMe drives can be read; the others are listed
/// as unavailable, with the reason, until the part of PC Pulse that runs as administrator
/// supplies them through <see cref="Elevated"/>.
/// </summary>
public sealed class TemperatureStats : IDisposable
{
    // Disk temperatures change slowly, and a disk that refused once will refuse again.
    private static readonly TimeSpan DiskInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DiskRetryInterval = TimeSpan.FromMinutes(1);

    private readonly IGpuTemperatureSource _gpuSource;
    private readonly IDiskTemperatureSource _diskSource;
    private readonly Func<TimeSpan> _clock;
    private readonly List<TemperatureSensor> _gpus = [];
    private readonly List<(TemperatureSensor Sensor, TemperatureLimits Fallback)> _disks = [];
    private readonly Dictionary<TemperatureSensor, TimeSpan> _nextDiskRead = [];
    private readonly Dictionary<TemperatureSensor, DiskTemperatureResult> _diskResults = [];
    private readonly Func<bool> _driverInstalled;
    private readonly Lazy<bool> _cpuFanNeedsAdministrator;
    private readonly TemperatureSensor _cpu;
    private IElevatedReadings? _elevated;

    public TemperatureStats()
        : this(new NvidiaTemperatures(), new DiskTemperatures(), ReadDiskInstanceNames(), static number => DiskDevices.Get(number).IsSolidState, null)
    {
    }

    internal TemperatureStats(
        IGpuTemperatureSource gpuSource,
        IDiskTemperatureSource diskSource,
        IReadOnlyList<string> diskInstanceNames,
        Func<int, bool?> isSolidState,
        Func<TimeSpan>? clock,
        Func<bool>? driverInstalled = null,
        Func<bool>? cpuFanNeedsAdministrator = null)
    {
        _driverInstalled = driverInstalled ?? (static () => PawnIoDevice.InstalledVersion is not null);

        // Asked once: whether this PC has a way to its CPU fan that only an administrator may use.
        _cpuFanNeedsAdministrator = new(cpuFanNeedsAdministrator ?? (static () => LenovoFans.IsPresent));
        _gpuSource = gpuSource;
        _diskSource = diskSource;
        var started = Stopwatch.GetTimestamp();
        _clock = clock ?? (() => Stopwatch.GetElapsedTime(started));

        // Reading the CPU's sensor needs a kernel driver and administrator rights.
        _cpu = new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator);
        var sensors = new List<TemperatureSensor> { _cpu };

        if (gpuSource.Count == 0)
        {
            sensors.Add(new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported));
        }

        for (var i = 0; i < gpuSource.Count; i++)
        {
            var gpu = new TemperatureSensor(TemperatureSensorKind.Gpu, i, gpuSource.Count == 1 ? "GPU" : $"GPU {i}", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported)
            {
                Device = gpuSource.GetName(i),
            };
            _gpus.Add(gpu);
            sensors.Add(gpu);
        }

        foreach (var instanceName in diskInstanceNames.Order(Comparer<string>.Create(DiskStats.CompareInstanceNames)))
        {
            if (!DiskVolumes.TryGetDiskNumber(instanceName, out var number))
            {
                continue;
            }

            var hardDisk = isSolidState(number) == false;
            var fallback = hardDisk ? TemperatureLimits.HardDisk : TemperatureLimits.SolidStateDisk;
            var disk = new TemperatureSensor(TemperatureSensorKind.Disk, number, DiskVolumes.GetDisplayName(instanceName), fallback, TemperatureAvailability.NotSupported)
            {
                IsHardDisk = hardDisk,
            };
            _disks.Add((disk, fallback));
            sensors.Add(disk);
        }

        Sensors = sensors;
    }

    /// <summary>Gets every sensor, readable or not: the CPU, the GPUs, then the disks by number.</summary>
    public IReadOnlyList<TemperatureSensor> Sensors { get; }

    /// <summary>
    /// Gets or sets the readings of the part of PC Pulse that runs as administrator; null while
    /// "All temperature sensors" is off.
    /// </summary>
    public IElevatedReadings? Elevated
    {
        get => Volatile.Read(ref _elevated);
        set => Volatile.Write(ref _elevated, value);
    }

    public void GetData()
    {
        var elevated = Elevated is { IsConnected: true } connected ? connected : null;
        if (elevated is not null && elevated.TryGet(TemperatureSensorKind.Cpu, 0, out var processor))
        {
            _cpu.Celsius = processor.Celsius;
            _cpu.Limits = TemperatureLimits.Processor(processor.Critical);
            _cpu.ReportsLimits = TemperatureLimits.IsProcessorLimit(processor.Critical);
            _cpu.Availability = TemperatureAvailability.Available;
        }
        else
        {
            // With the administrator part running, what is missing is the driver or a processor it knows.
            _cpu.Availability = elevated is null ? TemperatureAvailability.NeedsAdministrator
                : _driverInstalled() ? TemperatureAvailability.NotSupported
                : TemperatureAvailability.NeedsDriver;
        }

        // The CPU's fan comes from the administrator part, where the PC has a way to it at all.
        _cpu.Fan = elevated is not null
            ? elevated.TryGetFan(0, out var rpm) ? FanReading.Of(rpm) : FanReading.None
            : _cpuFanNeedsAdministrator.Value ? FanReading.NeedsAdministrator : FanReading.None;

        for (var i = 0; i < _gpus.Count; i++)
        {
            var sensor = _gpus[i];
            sensor.Fan = _gpuSource.ReadFan(i) is { } fan ? FanReading.Of(fan.Rpm, fan.Percent) : FanReading.None;
            if (_gpuSource.Read(i) is { } reading)
            {
                sensor.Limits = TemperatureLimits.Gpu(reading.Critical);
                sensor.ReportsLimits = TemperatureLimits.IsGpuLimit(reading.Critical);
                sensor.Celsius = reading.Celsius;
                sensor.Availability = TemperatureAvailability.Available;
            }
            else
            {
                sensor.Availability = TemperatureAvailability.NotSupported;
            }
        }

        var now = _clock();
        foreach (var (sensor, fallback) in _disks)
        {
            if (!_nextDiskRead.TryGetValue(sensor, out var due) || now >= due)
            {
                var read = _diskSource.Read(sensor.Index);
                _diskResults[sensor] = read;
                _nextDiskRead[sensor] = now + (read.Availability == TemperatureAvailability.Available ? DiskInterval : DiskRetryInterval);
            }

            var result = _diskResults[sensor];
            if (result.Availability == TemperatureAvailability.Available)
            {
                sensor.Celsius = result.Temperature.Celsius;
                sensor.Limits = TemperatureLimits.Disk(result.Temperature.Warning, result.Temperature.Critical, fallback);
                sensor.ReportsLimits = TemperatureLimits.IsDiskLevel(result.Temperature.Warning) || TemperatureLimits.IsDiskLevel(result.Temperature.Critical);
                sensor.Availability = TemperatureAvailability.Available;
            }
            else if (result.Availability == TemperatureAvailability.NeedsAdministrator && elevated is not null)
            {
                // A drive only an administrator can read: its reading comes from that part, once a
                // minute, and not at all while the drive is spun down.
                if (elevated.TryGet(TemperatureSensorKind.Disk, sensor.Index, out var disk))
                {
                    sensor.Celsius = disk.Celsius;
                    sensor.Limits = fallback;
                    sensor.ReportsLimits = false;
                    sensor.Availability = TemperatureAvailability.Available;
                }
                else
                {
                    sensor.Availability = TemperatureAvailability.NotSupported;
                }
            }
            else
            {
                sensor.Availability = result.Availability;
            }
        }

        foreach (var sensor in Sensors)
        {
            if (sensor.IsAvailable)
            {
                sensor.History.Add(sensor.Celsius);
            }
        }
    }

    /// <summary>Forgets the samples so far, for when sampling starts again after a pause.</summary>
    public void ClearHistory()
    {
        foreach (var sensor in Sensors)
        {
            sensor.History.Clear();
        }
    }

    public void Dispose() => _gpuSource.Dispose();

    private static string[] ReadDiskInstanceNames()
    {
        try
        {
            return PerformanceCounterCategory.Exists("PhysicalDisk")
                ? [.. new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames().Where(static name => !string.Equals(name, "_Total", StringComparison.OrdinalIgnoreCase))]
                : [];
        }
        catch (Exception ex)
        {
            MonitorLog.Error("Failed to list the physical disks for their temperatures.", ex);
            return [];
        }
    }
}
