namespace PCPulse.Monitoring.Tests;

/// <summary>
/// Runs the collectors against this machine. Values vary, so these check ranges and that every
/// collector produces data, and write what they read to the test output.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LiveMonitorTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task MonitorSamplesOnlyWhatIsSubscribed()
    {
        using var monitor = new SystemMonitor(TimeSpan.FromMilliseconds(250));
        var errors = new List<string>();
        MonitorLog.Sink = (message, ex) => { lock (errors) { errors.Add($"{message} {ex?.Message}"); } };
        var samples = 0;
        monitor.Sampled += (_, _) => Interlocked.Increment(ref samples);

        using (monitor.Subscribe(Metric.Cpu))
        using (monitor.Subscribe(Metric.Memory))
        {
            await WaitUntil(() => Volatile.Read(ref samples) >= 4);

            Assert.IsNotNull(monitor.Cpu);
            Assert.IsNotNull(monitor.Memory);
            Assert.IsNull(monitor.Gpu, "GPU was never subscribed, so it must not be created.");
            Assert.IsNull(monitor.Disk);
            Assert.IsTrue(monitor.IsSubscribed(Metric.Cpu));
        }

        Assert.IsFalse(monitor.IsSubscribed(Metric.Cpu));

        // Sampling stops once nothing is subscribed.
        await Task.Delay(400, TestContext.CancellationToken);
        var stopped = Volatile.Read(ref samples);
        await Task.Delay(800, TestContext.CancellationToken);
        Assert.AreEqual(stopped, Volatile.Read(ref samples));
        MonitorLog.Sink = null;
        TestContext.WriteLine($"Logged: {string.Join(" | ", errors)}");
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task EveryCollectorReadsThisMachine()
    {
        using var monitor = new SystemMonitor(TimeSpan.FromMilliseconds(500));
        var samples = 0;
        monitor.Sampled += (_, _) => Interlocked.Increment(ref samples);
        var subscriptions = Enum.GetValues<Metric>().Select(monitor.Subscribe).ToList();
        subscriptions.Add(monitor.SubscribeCpuDetails());
        try
        {
            await WaitUntil(() => Volatile.Read(ref samples) >= 8);
        }
        finally
        {
            subscriptions.ForEach(static s => s.Dispose());
        }

        var cpu = monitor.Cpu!;
        TestContext.WriteLine($"CPU {CpuStats.ProcessorName} ({CpuStats.CoreCount} cores, {CpuStats.LogicalProcessorCount} threads): {cpu.Usage:P0}, {cpu.Speed:0} MHz (base {cpu.BaseSpeed:0}), " +
            $"{cpu.ProcessCount} processes, {cpu.ThreadCount} threads, {cpu.CoreUsage.Length} cores, " +
            $"top: {string.Join(", ", cpu.TopProcesses.Select(static p => $"{p.Name} {p.Percent:0.#}%"))}");
        Assert.IsInRange(0f, 1f, cpu.Usage);
        Assert.IsGreaterThan(0u, cpu.ProcessCount);
        Assert.IsInRange(1, Environment.ProcessorCount, CpuStats.CoreCount, "A core has one thread or more.");
        Assert.AreEqual(Environment.ProcessorCount, cpu.CoreUsage.Length, "Details were requested, so every processor has a value.");
        Assert.IsGreaterThan(4, cpu.History.Snapshot().Length);

        var memory = monitor.Memory!;
        TestContext.WriteLine($"Memory: {MetricFormat.FormatBytes(memory.Used)} of {MetricFormat.FormatBytes(memory.Total)} ({memory.Usage:P0}), " +
            $"in use {MetricFormat.FormatBytes(memory.InUse)}, cached {MetricFormat.FormatBytes(memory.Cached)}, " +
            $"committed {MetricFormat.FormatBytes(memory.Committed)} / {MetricFormat.FormatBytes(memory.CommitLimit)}, " +
            $"modules {MemoryHardware.Modules}, type {MemoryHardware.GetMemoryTypeName(MemoryHardware.Modules?.MemoryType ?? 0)}");
        Assert.IsGreaterThan(0UL, memory.Total);
        Assert.IsInRange(0f, 1f, memory.Usage);
        Assert.IsGreaterThan(0UL, memory.Committed);

        var disk = monitor.Disk!;
        for (var i = 0; i < disk.Count; i++)
        {
            var name = disk.GetInstanceName(i);
            DiskVolumes.TryGetDiskNumber(name, out var number);
            var usage = disk.GetUsage(i);
            var device = DiskDevices.Get(number);
            TestContext.WriteLine($"{DiskVolumes.GetDisplayName(name)} [{DiskVolumes.GetTypeText(device)}, model '{device.Model}', {MetricFormat.FormatBytes(device.SizeBytes)}]: " +
                $"active {usage.ActiveTime:P0}, read {MetricFormat.FormatRate(usage.Read, SpeedUnit.BytesPerSecond)}, " +
                $"write {MetricFormat.FormatRate(usage.Written, SpeedUnit.BytesPerSecond)}, " +
                $"volumes: {string.Join(", ", DiskVolumes.GetVolumes(name).Select(static v => $"{v.Name} {v.UsedPercent}%"))}");
            Assert.IsInRange(0f, 1f, usage.ActiveTime);
        }

        Assert.IsGreaterThan(0, disk.Count, "Every machine has a physical disk.");

        var network = monitor.Network!;
        for (var i = 0; i < network.Count; i++)
        {
            var usage = network.GetNetworkUsage(i);
            TestContext.WriteLine($"Network {network.GetNetworkName(i)}: send {MetricFormat.FormatRate(usage.Sent, SpeedUnit.BitsPerSecond)}, " +
                $"receive {MetricFormat.FormatRate(usage.Received, SpeedUnit.BitsPerSecond)}, link {network.GetLinkSpeed(i) / 1e6:0} Mbps");
            Assert.IsInRange(0f, 1f, usage.Usage);
        }

        TestContext.WriteLine($"Default connection: {NetworkConnectionDetails.Read(null)}");

        var gpu = monitor.Gpu!;
        for (var i = 0; i < gpu.Count; i++)
        {
            var info = gpu.GetDisplayInfo(i);
            var gpuMemory = gpu.GetMemory(i);
            TestContext.WriteLine($"GPU {info.ShortName} ({info.Name}): {gpu.GetUsage(i):P0}, " +
                $"dedicated {MetricFormat.FormatBytes(gpuMemory.DedicatedUsed)} / {MetricFormat.FormatBytes(gpuMemory.DedicatedTotal)}, " +
                $"engines: {string.Join(", ", gpu.GetEngines(i).Select(static e => $"{GpuStats.EngineNames[e.Type]} {e.Percent:0}%"))}");
            Assert.IsInRange(0f, 1f, gpu.GetUsage(i));
        }

        var temperature = monitor.Temperature!;
        TestContext.WriteLine("Temperatures: " + string.Join(", ", temperature.Sensors.Select(static s =>
            $"{s.Name} {(s.IsAvailable ? s.Celsius + " °C" : s.Availability.ToString())}")));
        Assert.IsGreaterThanOrEqualTo(3, temperature.Sensors.Count, "The CPU, a GPU and memory are always listed.");

        var battery = monitor.Battery!;
        TestContext.WriteLine($"Battery: present {battery.HasBattery}, charge {battery.ChargePercent:P0}, AC {battery.IsOnAcPower}");
    }

    private async Task WaitUntil(Func<bool> condition)
    {
        while (!condition())
        {
            await Task.Delay(50, TestContext.CancellationToken);
        }
    }
}
