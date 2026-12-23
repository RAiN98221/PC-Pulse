using System.Diagnostics;

namespace PCPulse.Monitoring;

/// <summary>
/// The temperature sensors of this PC: the CPU, each GPU, memory and each disk. Without
/// administrator rights only NVIDIA GPUs and NVMe drives can be read; the others are listed
/// as unavailable, with the reason.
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

    public TemperatureStats()
        : this(new NvidiaTemperatures(), new DiskTemperatures(), ReadDiskInstanceNames(), static number => DiskDevices.Get(number).IsSolidState, null)
    {
    }

    internal TemperatureStats(
        IGpuTemperatureSource gpuSource,
        IDiskTemperatureSource diskSource,
        IReadOnlyList<string> diskInstanceNames,
        Func<int, bool?> isSolidState,
        Func<TimeSpan>? clock)
    {
        _gpuSource = gpuSource;
        _diskSource = diskSource;
        var started = Stopwatch.GetTimestamp();
        _clock = clock ?? (() => Stopwatch.GetElapsedTime(started));

        var sensors = new List<TemperatureSensor>
        {
            // Reading the CPU's and the memory modules' sensors needs a kernel driver.
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
        };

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

        sensors.Add(new(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.NeedsAdministrator));

        foreach (var instanceName in diskInstanceNames.Order(Comparer<string>.Create(DiskStats.CompareInstanceNames)))
        {
            if (!DiskVolumes.TryGetDiskNumber(instanceName, out var number))
            {
                continue;
            }

            var fallback = isSolidState(number) == false ? TemperatureLimits.HardDisk : TemperatureLimits.SolidStateDisk;
            var disk = new TemperatureSensor(TemperatureSensorKind.Disk, number, DiskVolumes.GetDisplayName(instanceName), fallback, TemperatureAvailability.NotSupported);
            _disks.Add((disk, fallback));
            sensors.Add(disk);
        }

        Sensors = sensors;
    }

    /// <summary>Gets every sensor, readable or not: the CPU, the GPUs, memory, then the disks by number.</summary>
    public IReadOnlyList<TemperatureSensor> Sensors { get; }

    public void GetData()
    {
        for (var i = 0; i < _gpus.Count; i++)
        {
            var sensor = _gpus[i];
            if (_gpuSource.Read(i) is { } reading)
            {
                sensor.Limits = TemperatureLimits.Gpu(reading.Critical);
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
            if (_nextDiskRead.TryGetValue(sensor, out var due) && now < due)
            {
                continue;
            }

            var result = _diskSource.Read(sensor.Index);
            sensor.Availability = result.Availability;
            if (result.Availability == TemperatureAvailability.Available)
            {
                sensor.Celsius = result.Temperature.Celsius;
                sensor.Limits = TemperatureLimits.Disk(result.Temperature.Warning, result.Temperature.Critical, fallback);
            }

            _nextDiskRead[sensor] = now + (sensor.IsAvailable ? DiskInterval : DiskRetryInterval);
        }

        foreach (var sensor in Sensors)
        {
            if (sensor.IsAvailable)
            {
                sensor.History.Add(sensor.Celsius);
            }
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
