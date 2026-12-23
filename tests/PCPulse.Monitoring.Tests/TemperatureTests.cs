namespace PCPulse.Monitoring.Tests;

[TestClass]
public class TemperatureTests
{
    [TestMethod]
    public void ADiskDescriptorGivesItsTemperatureAndThresholds()
    {
        // Critical 85, warning 83, one sensor at 42 °C: what an NVMe drive answers.
        var descriptor = Descriptor(critical: 85, warning: 83, 42);

        Assert.AreEqual(new DiskTemperature(42, 83, 85), DiskTemperatures.Parse(descriptor));
    }

    [TestMethod]
    public void TheFirstPlausibleSensorIsUsed()
    {
        Assert.AreEqual(new DiskTemperature(47, 0, 0), DiskTemperatures.Parse(Descriptor(critical: 0, warning: 0, 0, 47, 51)));
        Assert.AreEqual(new DiskTemperature(38, 70, 0), DiskTemperatures.Parse(Descriptor(critical: -1, warning: 70, -273, 38)));
    }

    [TestMethod]
    public void ADescriptorWithoutAReadingGivesNothing()
    {
        Assert.IsNull(DiskTemperatures.Parse(Descriptor(critical: 85, warning: 83)));
        Assert.IsNull(DiskTemperatures.Parse(Descriptor(critical: 85, warning: 83, 0)));
        Assert.IsNull(DiskTemperatures.Parse(Descriptor(critical: 85, warning: 83, 400)));
        Assert.IsNull(DiskTemperatures.Parse([1, 2, 3]));
        Assert.IsNull(DiskTemperatures.Parse([]));
    }

    [TestMethod]
    public void ATruncatedDescriptorIsReadAsFarAsItGoes()
    {
        // Says two sensors, holds one.
        var descriptor = Descriptor(critical: 85, warning: 83, 0, 44).AsSpan(0, 24 + 16);

        Assert.IsNull(DiskTemperatures.Parse(descriptor));
    }

    [TestMethod]
    public void ARefusalMeansAnAdministratorCouldReadIt()
    {
        Assert.AreEqual(TemperatureAvailability.NeedsAdministrator, DiskTemperatures.GetAvailabilityForError(1117));
        Assert.AreEqual(TemperatureAvailability.NeedsAdministrator, DiskTemperatures.GetAvailabilityForError(5));
        Assert.AreEqual(TemperatureAvailability.NotSupported, DiskTemperatures.GetAvailabilityForError(1));
        Assert.AreEqual(TemperatureAvailability.NotSupported, DiskTemperatures.GetAvailabilityForError(50));
    }

    [TestMethod]
    public void AGpuWarnsTenDegreesBelowItsLimit()
    {
        Assert.AreEqual(new TemperatureLimits(60, 83, 93), TemperatureLimits.Gpu(93));
        Assert.AreEqual(new TemperatureLimits(60, 83, 93), TemperatureLimits.Gpu());
        Assert.AreEqual(new TemperatureLimits(60, 83, 93), TemperatureLimits.Gpu(0));
        Assert.AreEqual(new TemperatureLimits(60, 78, 88), TemperatureLimits.Gpu(88));
    }

    [TestMethod]
    public void ADiskUsesTheThresholdsItReports()
    {
        Assert.AreEqual(new TemperatureLimits(50, 83, 85), TemperatureLimits.Disk(83, 85, TemperatureLimits.SolidStateDisk));
    }

    [TestMethod]
    public void MissingOrImplausibleDiskThresholdsFallBack()
    {
        var ssd = TemperatureLimits.SolidStateDisk;

        Assert.AreEqual(ssd, TemperatureLimits.Disk(0, 0, ssd));
        Assert.AreEqual(TemperatureLimits.HardDisk, TemperatureLimits.Disk(0, 0, TemperatureLimits.HardDisk));

        // Only a warning: the limit keeps the usual distance above it.
        Assert.AreEqual(new TemperatureLimits(50, 75, 90), TemperatureLimits.Disk(75, 0, ssd));

        // Only a limit, or a warning that isn't below it: warn five degrees early.
        Assert.AreEqual(new TemperatureLimits(50, 75, 80), TemperatureLimits.Disk(0, 80, ssd));
        Assert.AreEqual(new TemperatureLimits(50, 75, 80), TemperatureLimits.Disk(90, 80, ssd));
    }

    [TestMethod]
    public void EverySensorIsListedReadableOrNot()
    {
        using var stats = Create(new FakeGpus(42), new FakeDisks { [1] = Available(42, 83, 85) }, ["1 C:", "0 D: E: F:"]);

        stats.GetData();

        CollectionAssert.AreEqual(
            new[] { "CPU", "GPU", "Memory", "Disk 0 (D: E: F:)", "Disk 1 (C:)" },
            stats.Sensors.Select(static s => s.Name).ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                TemperatureAvailability.NeedsAdministrator, TemperatureAvailability.Available, TemperatureAvailability.NeedsAdministrator,
                TemperatureAvailability.NeedsAdministrator, TemperatureAvailability.Available,
            },
            stats.Sensors.Select(static s => s.Availability).ToArray());

        var gpu = stats.Sensors[1];
        Assert.AreEqual(42, gpu.Celsius);
        Assert.AreEqual(new TemperatureLimits(60, 83, 93), gpu.Limits);

        var nvme = stats.Sensors[4];
        Assert.AreEqual(TemperatureSensorKind.Disk, nvme.Kind);
        Assert.AreEqual(1, nvme.Index);
        Assert.AreEqual(42, nvme.Celsius);
        Assert.AreEqual(new TemperatureLimits(50, 83, 85), nvme.Limits);

        // A hard disk that can't be read still shows a hard disk's limits.
        Assert.AreEqual(TemperatureLimits.HardDisk, stats.Sensors[3].Limits);
    }

    [TestMethod]
    public void APcWithoutAReadableGpuStillListsOne()
    {
        using var stats = Create(new FakeGpus(), new FakeDisks(), []);

        stats.GetData();

        CollectionAssert.AreEqual(new[] { "CPU", "GPU", "Memory" }, stats.Sensors.Select(static s => s.Name).ToArray());
        Assert.AreEqual(TemperatureAvailability.NotSupported, stats.Sensors[1].Availability);
    }

    [TestMethod]
    public void SeveralGpusAreNumbered()
    {
        using var stats = Create(new FakeGpus(50, 61), new FakeDisks(), []);

        stats.GetData();

        CollectionAssert.AreEqual(new[] { "CPU", "GPU 0", "GPU 1", "Memory" }, stats.Sensors.Select(static s => s.Name).ToArray());
        Assert.AreEqual(61, stats.Sensors[2].Celsius);
        Assert.AreEqual("NVIDIA Test GPU 1", stats.Sensors[2].Device);
        Assert.AreEqual(string.Empty, stats.Sensors[0].Device);
    }

    [TestMethod]
    public void AGpuThatStopsAnsweringBecomesUnavailable()
    {
        var gpus = new FakeGpus(42);
        using var stats = Create(gpus, new FakeDisks(), []);
        stats.GetData();
        Assert.IsTrue(stats.Sensors[1].IsAvailable);

        gpus.Temperatures[0] = null;
        stats.GetData();

        Assert.IsFalse(stats.Sensors[1].IsAvailable);
    }

    [TestMethod]
    public void OnlyReadableSensorsKeepAHistory()
    {
        using var stats = Create(new FakeGpus(42), new FakeDisks(), ["0 C:"]);

        stats.GetData();
        stats.GetData();

        Assert.HasCount(2, stats.Sensors[1].History.Snapshot());
        Assert.IsEmpty(stats.Sensors[0].History.Snapshot());
        Assert.IsEmpty(stats.Sensors[3].History.Snapshot());
    }

    [TestMethod]
    public void DisksAreReadEveryFiveSecondsAndRefusalsRetriedEveryMinute()
    {
        var disks = new FakeDisks { [0] = Available(40, 0, 0) };
        var now = TimeSpan.Zero;
        using var stats = new TemperatureStats(new FakeGpus(), disks, ["0 C:", "1 D:"], static _ => true, () => now);

        // A minute at the monitor's own pace, both ends included.
        for (var sample = 0; sample <= SampleHistory.Length; sample++)
        {
            now = sample * SampleHistory.Interval;
            stats.GetData();
        }

        // Disk 0 answers: at 0, 5, ..., 60 seconds. Disk 1 refuses: at 0 and 60 seconds.
        Assert.AreEqual(13, disks.Reads[0]);
        Assert.AreEqual(2, disks.Reads[1]);

        // The reading is still recorded with every sample.
        Assert.HasCount(SampleHistory.Length, stats.Sensors[3].History.Snapshot());
    }

    [TestMethod]
    public void ThisMachinesSensorsAreListed()
    {
        using var stats = new TemperatureStats();

        stats.GetData();

        foreach (var sensor in stats.Sensors)
        {
            TestContext.WriteLine($"{sensor.Name} [{sensor.Device}]: {(sensor.IsAvailable ? sensor.Celsius + " °C" : sensor.Availability.ToString())}, " +
                $"usual {sensor.Limits.Usual}, warning {sensor.Limits.Warning}, critical {sensor.Limits.Critical}");
            if (sensor.IsAvailable)
            {
                Assert.IsInRange(1f, 149f, sensor.Celsius);
                Assert.IsLessThan(sensor.Limits.Critical, sensor.Limits.Warning);
            }
        }

        Assert.AreEqual("CPU", stats.Sensors[0].Name);
    }

    public TestContext TestContext { get; set; } = null!;

    private static TemperatureStats Create(FakeGpus gpus, FakeDisks disks, string[] diskNames) =>
        new(gpus, disks, diskNames, static number => number != 0, null);

    private static DiskTemperatureResult Available(float celsius, float warning, float critical) =>
        new(TemperatureAvailability.Available, new DiskTemperature(celsius, warning, critical));

    /// <summary>Builds a STORAGE_TEMPERATURE_DATA_DESCRIPTOR with one STORAGE_TEMPERATURE_INFO per temperature.</summary>
    private static byte[] Descriptor(short critical, short warning, params short[] temperatures)
    {
        var bytes = new byte[24 + (16 * temperatures.Length)];
        BitConverter.TryWriteBytes(bytes.AsSpan(0), (uint)24);
        BitConverter.TryWriteBytes(bytes.AsSpan(4), (uint)bytes.Length);
        BitConverter.TryWriteBytes(bytes.AsSpan(8), critical);
        BitConverter.TryWriteBytes(bytes.AsSpan(10), warning);
        BitConverter.TryWriteBytes(bytes.AsSpan(12), (ushort)temperatures.Length);
        for (var i = 0; i < temperatures.Length; i++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(24 + (16 * i)), (ushort)i);
            BitConverter.TryWriteBytes(bytes.AsSpan(24 + (16 * i) + 2), temperatures[i]);
        }

        return bytes;
    }

    private sealed class FakeGpus(params float?[] temperatures) : IGpuTemperatureSource
    {
        public float?[] Temperatures { get; } = temperatures;

        public int Count => Temperatures.Length;

        public GpuTemperature? Read(int index) => Temperatures[index] is { } celsius ? new GpuTemperature(celsius, 93) : null;

        public string GetName(int index) => $"NVIDIA Test GPU {index}";

        public void Dispose()
        {
        }
    }

    /// <summary>Disks answer with what was set for their number; the others refuse, as SATA drives do.</summary>
    private sealed class FakeDisks : IDiskTemperatureSource
    {
        private readonly Dictionary<int, DiskTemperatureResult> _results = [];

        public Dictionary<int, int> Reads { get; } = [];

        public DiskTemperatureResult this[int diskNumber]
        {
            set => _results[diskNumber] = value;
        }

        public DiskTemperatureResult Read(int diskNumber)
        {
            Reads[diskNumber] = Reads.GetValueOrDefault(diskNumber) + 1;
            return _results.TryGetValue(diskNumber, out var result) ? result : new(TemperatureAvailability.NeedsAdministrator, default);
        }
    }
}
