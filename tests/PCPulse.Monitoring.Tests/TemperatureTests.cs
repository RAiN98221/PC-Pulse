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
    public void TheSmartCommandAsksForTheAttributes()
    {
        var command = new byte[DiskTemperatures.SmartCommandSize];
        Array.Fill(command, (byte)0xEE);

        DiskTemperatures.WriteSmartCommand(command, diskNumber: 2);

        // The 512 byte answer, SMART READ DATA with its C24F signature, and the drive.
        CollectionAssert.AreEqual(new byte[] { 0, 2, 0, 0, 0xD0, 1, 1, 0x4F, 0xC2, 0xA0, 0xB0, 0, 2 }, command[..13]);
        Assert.IsTrue(command[13..].All(static value => value == 0));
    }

    [TestMethod]
    public void TheSmartAttributesAreAlsoAskedForThroughAnAtaPassThrough()
    {
        var request = new byte[DiskTemperatures.SmartPassThroughSize];
        Array.Fill(request, (byte)0xEE);

        DiskTemperatures.WriteSmartPassThrough(request);

        // The structure's size, "drive must be ready" and "data comes back", 512 bytes, a three
        // second timeout, the data right after the structure, and SMART READ DATA with its signature.
        Assert.AreEqual(48 + 512, request.Length);
        CollectionAssert.AreEqual(new byte[] { 48, 0, 3, 0 }, request[..4]);
        CollectionAssert.AreEqual(new byte[] { 0, 2, 0, 0, 3, 0, 0, 0 }, request[8..16]);
        CollectionAssert.AreEqual(new byte[] { 48, 0, 0, 0, 0, 0, 0, 0 }, request[24..32]);
        CollectionAssert.AreEqual(new byte[] { 0xD0, 1, 1, 0x4F, 0xC2, 0xA0, 0xB0, 0 }, request[40..48]);
        Assert.AreEqual(12, request.Count(static value => value != 0));
    }

    [TestMethod]
    public void ThePassThroughAnswerHoldsTheAttributesAfterItsRegisters()
    {
        // As this PC's Seagate drive answered: status 50h (ready, no error), then the attributes.
        var answer = new byte[DiskTemperatures.SmartPassThroughSize];
        answer[46] = 0x50;
        Smart((190, [0x24, 0, 0x18, 0x26, 0, 0]), (194, [0x24, 0, 0, 0, 0x10, 0])).CopyTo(answer.AsSpan(48));

        Assert.AreEqual(36f, DiskTemperatures.ParseSmartPassThrough(answer));

        // The drive refused the command (the error bit of its status), or the answer is cut short.
        answer[46] = 0x51;
        Assert.IsNull(DiskTemperatures.ParseSmartPassThrough(answer));
        answer[46] = 0x50;
        Assert.IsNull(DiskTemperatures.ParseSmartPassThrough(answer.AsSpan(0, 48 + 100)));
        Assert.IsNull(DiskTemperatures.ParseSmartPassThrough(new byte[DiskTemperatures.SmartPassThroughSize]));
    }

    [TestMethod]
    public void AHardDrivesTemperatureIsItsSmartAttribute194()
    {
        // As a Seagate drive answers: 194 with the lowest and highest ever in the bytes above.
        var data = Smart((1, [0x10, 0x20, 0x30, 0, 0, 0]), (9, [0xA0, 0x5F, 0, 0, 0, 0]), (190, [36, 0, 30, 41, 0, 0]), (194, [35, 0, 0, 0, 17, 0]));

        Assert.AreEqual(35f, DiskTemperatures.ParseSmart(data));
    }

    [TestMethod]
    public void WithoutAttribute194TheAirflowTemperatureIsUsed()
    {
        Assert.AreEqual(41f, DiskTemperatures.ParseSmart(Smart((5, [0, 0, 0, 0, 0, 0]), (190, [41, 0, 0, 0, 0, 0]))));

        // 194 wins wherever it stands in the table.
        Assert.AreEqual(38f, DiskTemperatures.ParseSmart(Smart((194, [38, 0, 0, 0, 0, 0]), (190, [41, 0, 0, 0, 0, 0]))));
    }

    [TestMethod]
    public void SmartDataWithoutAPlausibleTemperatureGivesNothing()
    {
        Assert.IsNull(DiskTemperatures.ParseSmart(Smart((1, [50, 0, 0, 0, 0, 0]), (9, [45, 0, 0, 0, 0, 0]))));
        Assert.IsNull(DiskTemperatures.ParseSmart(Smart((194, [0, 0, 0, 0, 0, 0]))));
        Assert.IsNull(DiskTemperatures.ParseSmart(Smart((194, [200, 0, 0, 0, 0, 0]))));
        Assert.IsNull(DiskTemperatures.ParseSmart(new byte[DiskTemperatures.SmartDataSize]));
        Assert.IsNull(DiskTemperatures.ParseSmart([]));

        // An answer cut off inside the attribute is read as far as it goes.
        Assert.IsNull(DiskTemperatures.ParseSmart(Smart((194, [35, 0, 0, 0, 0, 0]))[..10]));
    }

    private static byte[] Smart(params (byte Id, byte[] Raw)[] attributes)
    {
        var data = new byte[DiskTemperatures.SmartDataSize];
        data[0] = 0x10;
        for (var i = 0; i < attributes.Length; i++)
        {
            var offset = 2 + (i * 12);
            data[offset] = attributes[i].Id;
            data[offset + 3] = 100;
            data[offset + 4] = 100;
            attributes[i].Raw.CopyTo(data, offset + 5);
        }

        return data;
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
            new[] { "CPU", "GPU", "Disk 0 (D: E: F:)", "Disk 1 (C:)" },
            stats.Sensors.Select(static s => s.Name).ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                TemperatureAvailability.NeedsAdministrator, TemperatureAvailability.Available,
                TemperatureAvailability.NeedsAdministrator, TemperatureAvailability.Available,
            },
            stats.Sensors.Select(static s => s.Availability).ToArray());

        var gpu = stats.Sensors[1];
        Assert.AreEqual(42, gpu.Celsius);
        Assert.AreEqual(new TemperatureLimits(60, 83, 93), gpu.Limits);

        var nvme = stats.Sensors[3];
        Assert.AreEqual(TemperatureSensorKind.Disk, nvme.Kind);
        Assert.AreEqual(1, nvme.Index);
        Assert.AreEqual(42, nvme.Celsius);
        Assert.AreEqual(new TemperatureLimits(50, 83, 85), nvme.Limits);

        // A hard disk that can't be read still shows a hard disk's limits.
        Assert.AreEqual(TemperatureLimits.HardDisk, stats.Sensors[2].Limits);
    }

    [TestMethod]
    public void TheAdministratorPartSuppliesWhatOnlyItCanRead()
    {
        var disks = new FakeDisks { [1] = Available(42, 83, 85) };
        using var stats = new TemperatureStats(new FakeGpus(42), disks, ["1 C:", "0 D: E: F:"], static number => number != 0, null, static () => true);
        var elevated = new FakeElevated { Connected = true };
        elevated.Readings[(TemperatureSensorKind.Cpu, 0)] = new(TemperatureSensorKind.Cpu, 0, 54, 100);
        elevated.Readings[(TemperatureSensorKind.Disk, 0)] = new(TemperatureSensorKind.Disk, 0, 35, 0);

        // A reading for a drive the dashboard reads itself is not used.
        elevated.Readings[(TemperatureSensorKind.Disk, 1)] = new(TemperatureSensorKind.Disk, 1, 99, 0);
        stats.Elevated = elevated;

        stats.GetData();

        var cpu = stats.Sensors[0];
        Assert.AreEqual(TemperatureAvailability.Available, cpu.Availability);
        Assert.AreEqual(54, cpu.Celsius);
        Assert.AreEqual(new TemperatureLimits(60, 85, 100), cpu.Limits);

        var hardDisk = stats.Sensors[2];
        Assert.AreEqual(TemperatureAvailability.Available, hardDisk.Availability);
        Assert.AreEqual(35, hardDisk.Celsius);
        Assert.AreEqual(TemperatureLimits.HardDisk, hardDisk.Limits);

        Assert.AreEqual(42, stats.Sensors[3].Celsius);

        // Which disk is a hard drive, and whose limits are the device's own: the settings offer
        // a range for each kind and say where its levels come from.
        Assert.IsTrue(hardDisk.IsHardDisk);
        Assert.IsFalse(stats.Sensors[3].IsHardDisk);
        Assert.IsTrue(cpu.ReportsLimits);
        Assert.IsTrue(stats.Sensors[1].ReportsLimits);
        Assert.IsTrue(stats.Sensors[3].ReportsLimits);
        Assert.IsFalse(hardDisk.ReportsLimits, "a hard drive read by the administrator part gives a temperature only");

        // Readable sensors keep a history.
        Assert.AreEqual(1, cpu.History.Snapshot().Length);
        Assert.AreEqual(1, hardDisk.History.Snapshot().Length);
    }

    [TestMethod]
    public void AProcessorsLimitsFollowTheLimitItReports()
    {
        Assert.AreEqual(new TemperatureLimits(60, 90, 105), TemperatureLimits.Processor(105));
        Assert.AreEqual(TemperatureLimits.Cpu, TemperatureLimits.Processor(0));
        Assert.AreEqual(TemperatureLimits.Cpu, TemperatureLimits.Processor(300));
    }

    [TestMethod]
    public void WithoutTheDriverTheProcessorSaysSo()
    {
        var installed = false;
        using var stats = new TemperatureStats(new FakeGpus(42), new FakeDisks(), ["0 D:"], static _ => false, null, () => installed);
        var elevated = new FakeElevated { Connected = true };
        stats.Elevated = elevated;

        stats.GetData();
        Assert.AreEqual(TemperatureAvailability.NeedsDriver, stats.Sensors[0].Availability);

        // The driver is there, but gives nothing for this processor.
        installed = true;
        stats.GetData();
        Assert.AreEqual(TemperatureAvailability.NotSupported, stats.Sensors[0].Availability);

        // A drive whose reading hasn't come, or that is spun down, has none to show.
        Assert.AreEqual(TemperatureAvailability.NotSupported, stats.Sensors[2].Availability);
    }

    [TestMethod]
    public void WhenTheAdministratorPartGoesItsSensorsNeedItAgain()
    {
        using var stats = new TemperatureStats(new FakeGpus(42), new FakeDisks(), ["0 D:"], static _ => false, null, static () => true);
        var elevated = new FakeElevated { Connected = true };
        elevated.Readings[(TemperatureSensorKind.Cpu, 0)] = new(TemperatureSensorKind.Cpu, 0, 54, 100);
        elevated.Readings[(TemperatureSensorKind.Disk, 0)] = new(TemperatureSensorKind.Disk, 0, 35, 0);
        stats.Elevated = elevated;
        stats.GetData();
        Assert.IsTrue(stats.Sensors[0].IsAvailable);
        Assert.IsTrue(stats.Sensors[2].IsAvailable);

        // The drive's reading comes the moment the part connects, not a minute later.
        elevated.Connected = false;
        stats.GetData();
        Assert.AreEqual(TemperatureAvailability.NeedsAdministrator, stats.Sensors[0].Availability);
        Assert.AreEqual(TemperatureAvailability.NeedsAdministrator, stats.Sensors[2].Availability);

        stats.Elevated = null;
        stats.GetData();
        Assert.AreEqual(TemperatureAvailability.NeedsAdministrator, stats.Sensors[0].Availability);
    }

    [TestMethod]
    public void TheCpusFanComesFromTheAdministratorPart()
    {
        using var stats = new TemperatureStats(new FakeGpus(42), new FakeDisks(), [], static _ => false, null, static () => true, static () => true);
        var elevated = new FakeElevated { Connected = true };
        elevated.Fans[0] = 1120;
        stats.Elevated = elevated;

        stats.GetData();
        Assert.AreEqual(FanReading.Of(1120), stats.Sensors[0].Fan);

        // Connected, and no speed arrives: there is no fan to show.
        elevated.Fans.Clear();
        stats.GetData();
        Assert.AreEqual(FanReading.None, stats.Sensors[0].Fan);

        // Without the part, the PC's way to the fan is one only an administrator may use.
        elevated.Connected = false;
        stats.GetData();
        Assert.AreEqual(FanReading.NeedsAdministrator, stats.Sensors[0].Fan);

        stats.Elevated = null;
        stats.GetData();
        Assert.AreEqual(FanReading.NeedsAdministrator, stats.Sensors[0].Fan);
    }

    [TestMethod]
    public void APcWithoutAWayToItsCpuFanShowsNone()
    {
        var asked = 0;
        using var stats = new TemperatureStats(new FakeGpus(42), new FakeDisks(), [], static _ => false, null, static () => true, () =>
        {
            asked++;
            return false;
        });

        stats.GetData();
        stats.GetData();

        Assert.AreEqual(FanReading.None, stats.Sensors[0].Fan);
        Assert.AreEqual(1, asked, "asked once, not every second");
    }

    [TestMethod]
    public void AGpusFanIsReadWithItsTemperature()
    {
        var gpus = new FakeGpus(42, 50);
        gpus.Fans[0] = new GpuFan(1853, 54);
        using var stats = new TemperatureStats(gpus, new FakeDisks(), ["0 C:"], static _ => true, null, static () => true, static () => false);

        stats.GetData();

        Assert.AreEqual(FanReading.Of(1853, 54), stats.Sensors[1].Fan);
        Assert.AreEqual(FanReading.None, stats.Sensors[2].Fan, "a card without fans that can be read");
        Assert.AreEqual(FanReading.None, stats.Sensors[3].Fan, "a disk has none");

        // The fan stops while the card is cool: that is a reading too.
        gpus.Fans[0] = new GpuFan(0, 0);
        stats.GetData();
        Assert.AreEqual(FanReading.Of(0, 0), stats.Sensors[1].Fan);
    }

    private sealed class FakeElevated : IElevatedReadings
    {
        public Dictionary<(TemperatureSensorKind Kind, int Index), ElevatedReading> Readings { get; } = [];

        public bool Connected { get; set; }

        public bool IsConnected => Connected;

        public Dictionary<int, int> Fans { get; } = [];

        public bool TryGet(TemperatureSensorKind kind, int index, out ElevatedReading reading) => Readings.TryGetValue((kind, index), out reading);

        public bool TryGetFan(int index, out int rpm) => Fans.TryGetValue(index, out rpm);
    }

    [TestMethod]
    public void APcWithoutAReadableGpuStillListsOne()
    {
        using var stats = Create(new FakeGpus(), new FakeDisks(), []);

        stats.GetData();

        CollectionAssert.AreEqual(new[] { "CPU", "GPU" }, stats.Sensors.Select(static s => s.Name).ToArray());
        Assert.AreEqual(TemperatureAvailability.NotSupported, stats.Sensors[1].Availability);
    }

    [TestMethod]
    public void SeveralGpusAreNumbered()
    {
        using var stats = Create(new FakeGpus(50, 61), new FakeDisks(), []);

        stats.GetData();

        CollectionAssert.AreEqual(new[] { "CPU", "GPU 0", "GPU 1" }, stats.Sensors.Select(static s => s.Name).ToArray());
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
        Assert.IsEmpty(stats.Sensors[2].History.Snapshot());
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
        Assert.HasCount(SampleHistory.Length, stats.Sensors[2].History.Snapshot());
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

        public Dictionary<int, GpuFan> Fans { get; } = [];

        public GpuFan? ReadFan(int index) => Fans.TryGetValue(index, out var fan) ? fan : null;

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
