using System.Net.NetworkInformation;
using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Pages;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class RateChartTests
{
    [TestMethod]
    public void APagesAxisRisesInAboutFourStepsPastThePeak()
    {
        Assert.AreEqual(new ChartAxis(500, 100), ChartScale.ForPage(440));
        Assert.AreEqual(new ChartAxis(200, 50), ChartScale.ForPage(187));
        Assert.AreEqual(new ChartAxis(40, 10), ChartScale.ForPage(37));
        Assert.AreEqual(new ChartAxis(100, 25), ChartScale.ForPage(100));
        Assert.AreEqual(new ChartAxis(1, 0.25), ChartScale.ForPage(0));
        Assert.AreEqual(new ChartAxis(1, 0.25), ChartScale.ForPage(double.NaN));
        Assert.HasCount(5, ChartScale.ForPage(100).Ticks());
    }

    [TestMethod]
    public void BothLinesShareTheUnitOfThePeak()
    {
        // Bytes per second shown as bits: 26,500 B/s is 212 Kbps.
        var chart = RateChart.From([10_000f, 26_500f], [7_425f, 0f], SpeedUnit.BitsPerSecond);

        Assert.AreEqual("Kbps", chart.Unit);
        Assert.AreEqual(212f, chart.Series[0][1], 0.01f);
        Assert.AreEqual(59.4f, chart.Series[1][0], 0.01f);
        Assert.AreEqual(new ChartAxis(250, 50), chart.Axis);
        Assert.AreEqual("250", chart.MaxLabel);
    }

    [TestMethod]
    public void ABusyLinkMovesToALargerUnit()
    {
        var chart = RateChart.From([40_000_000f], [100f], SpeedUnit.BitsPerSecond);

        Assert.AreEqual("Mbps", chart.Unit);
        Assert.AreEqual(320f, chart.Series[0][0], 0.01f);
        Assert.AreEqual("400", chart.MaxLabel);
    }

    [TestMethod]
    public void AnIdleChartStillHasAnAxis()
    {
        var chart = RateChart.From([], [0f, float.NaN], SpeedUnit.BytesPerSecond);

        Assert.AreEqual("KB/s", chart.Unit);
        Assert.AreEqual(1, chart.Axis.Max);
        Assert.AreEqual("1", chart.MaxLabel);
        Assert.IsEmpty(chart.Series[0]);
    }
}

[TestClass]
public class DiskPageContentTests
{
    private const ulong Gigabyte = 1024UL * 1024 * 1024;

    [TestMethod]
    public void ThePageShowsTheMockupsFigures()
    {
        var page = DiskPageContent.From(
            "Disk 1 (C:)",
            1.2,
            0.0002,
            8_100,
            187_000,
            [30_000f, 8_100f],
            [150_000f, 187_000f],
            "SSD (NVMe)",
            [new VolumeInfo("RAiNSysTem (C:)", (ulong)(25.7 * Gigabyte), 476 * Gigabyte, 94.6)],
            2,
            null);

        Assert.AreEqual("Disk 1 (C:)", page.Name);
        Assert.AreEqual("1%", page.ActiveTime);
        Assert.AreEqual("0.2 ms", page.ResponseTime);
        Assert.AreEqual("8.1 KB/s", page.Read);
        Assert.AreEqual("187 KB/s", page.Write);
        Assert.AreEqual("KB/s", page.Chart.Unit);
        Assert.AreEqual("200", page.Chart.MaxLabel);
        Assert.AreEqual("SSD (NVMe)", page.Type);
        Assert.IsTrue(page.HasOtherDisks);
        Assert.AreEqual("Disk 1 (C:), active time 1 percent, reading 8.1 KB/s, writing 187 KB/s", page.Description);

        var volume = page.Volumes.Single();
        Assert.AreEqual("RAiNSysTem (C:)", volume.Name);
        Assert.AreEqual(0.946, volume.Bar, 1e-9);
        Assert.AreEqual(CapacityLevel.Warning, volume.Level);
        Assert.AreEqual("25.7 GB free of 476 GB", volume.Text);
    }

    [TestMethod]
    public void ASingleDiskHasNothingToStepThrough()
    {
        var page = DiskPageContent.From("Disk 0 (C:)", 0, 0, 0, 0, [], [], null, [], 1, null);

        Assert.IsFalse(page.HasOtherDisks);
        Assert.AreEqual(string.Empty, page.Type);
        Assert.IsEmpty(page.Volumes);
        Assert.AreEqual("0.0 ms", page.ResponseTime);
        Assert.AreEqual("No disk found", DiskPageContent.None.Name);
    }

    [TestMethod]
    public void ABusyDiskIsSaidToBeHigh()
    {
        var page = DiskPageContent.From("Disk 0 (C:)", 99, 0.25, 0, 0, [], [], null, [], 1, null);

        Assert.AreEqual("250.0 ms", page.ResponseTime);
        Assert.Contains("active time 99 percent, high", page.Description);
    }
}

[TestClass]
public class NetworkPageContentTests
{
    private static readonly NetworkConnectionDetails Ethernet =
        new(NetworkInterfaceType.Ethernet, "192.0.2.10", "2001:db8::10") { ConnectionName = "Ethernet" };

    [TestMethod]
    public void AnAdapterIsKnownByItsConnectionWithItsModelBeside()
    {
        var page = NetworkPageContent.From("Realtek PCIe GbE Family Controller", 26_500, 7_425, [26_500f], [7_425f], 1_000_000_000, 0.02, Ethernet, isAllAdapters: false, networkCount: 3, isDefault: false);

        Assert.AreEqual("Ethernet", page.Title);
        Assert.AreEqual("Realtek PCIe GbE Family Controller", page.Adapter);
        Assert.AreEqual("Ethernet", page.Type);
        Assert.AreEqual("212 Kbps", page.Receive);
        Assert.AreEqual("59.4 Kbps", page.Send);
        Assert.AreEqual("Kbps", page.Chart.Unit);
        Assert.AreEqual("1 Gbps", page.LinkSpeed);
        Assert.AreEqual("0%", page.Utilization);
        Assert.AreEqual("192.0.2.10", page.IPv4);
        Assert.AreEqual("2001:db8::10", page.IPv6);
        Assert.IsTrue(page.HasOtherNetworks);
        Assert.IsFalse(page.IsDefault);
        Assert.AreEqual("Ethernet, receiving 212 Kbps, sending 59.4 Kbps", page.Description);
    }

    [TestMethod]
    public void AllAdaptersTogetherKeepTheirNameAndShowTheActiveConnectionsAddresses()
    {
        var page = NetworkPageContent.From("All network adapters", 0, 0, [], [], 1_866_700_000, 0, Ethernet, isAllAdapters: true, networkCount: 3, isDefault: true);

        Assert.AreEqual("All network adapters", page.Title);
        Assert.AreEqual(string.Empty, page.Adapter);
        Assert.AreEqual(string.Empty, page.Type);
        Assert.AreEqual("1.9 Gbps", page.LinkSpeed);
        Assert.AreEqual("192.0.2.10", page.IPv4);
        Assert.IsTrue(page.IsDefault);
    }

    [TestMethod]
    public void BeforeTheDetailsAreReadTheAdapterNameStands()
    {
        var page = NetworkPageContent.From("Intel(R) Wi-Fi 6 AX200", 0, 0, [], [], 0, 0, null, isAllAdapters: false, networkCount: 1, isDefault: false);

        Assert.AreEqual("Intel(R) Wi-Fi 6 AX200", page.Title);
        Assert.AreEqual(string.Empty, page.Adapter);
        Assert.AreEqual(string.Empty, page.Type);
        Assert.AreEqual("—", page.LinkSpeed);
        Assert.AreEqual("—", page.IPv4);
        Assert.AreEqual("—", page.IPv6);
        Assert.IsFalse(page.HasOtherNetworks);
    }

    [TestMethod]
    public void LinkSpeedsReadAsTaskManagerShowsThem()
    {
        Assert.AreEqual("1 Gbps", PageText.LinkSpeed(1_000_000_000));
        Assert.AreEqual("866.7 Mbps", PageText.LinkSpeed(866_700_000));
        Assert.AreEqual("100 Mbps", PageText.LinkSpeed(100_000_000));
        Assert.AreEqual("2.5 Gbps", PageText.LinkSpeed(2_500_000_000));
        Assert.AreEqual("—", PageText.LinkSpeed(0));
    }
}

[TestClass]
public class TemperaturePageContentTests
{
    [TestMethod]
    public void EverySensorIsListedAndTheReadableOnesAreCharted()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        CollectionAssert.AreEqual(
            new[] { "CPU", "GPU", "Memory", "Disk 1 (C:)", "Disk 0 (D: E: F:)" },
            page.Sensors.Select(static row => row.Reading.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "GPU", "Disk 1 (C:)" }, page.Charted.Select(static row => row.Reading.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { SeriesColor.Cpu, SeriesColor.Gpu, SeriesColor.Memory, SeriesColor.Disk, SeriesColor.LightBlue },
            page.Sensors.Select(static row => row.Color).ToArray());
    }

    [TestMethod]
    public void ASensorsNoteGivesItsPeakAndLimitsOrWhyItCannotBeRead()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        Assert.AreEqual("Needs “All temperature sensors” in the settings", page.Sensors[0].Note);
        Assert.AreEqual("Peak 44 °C · warning 83 · critical 93 °C", page.Sensors[1].Note);
        Assert.AreEqual("Peak 37 °C · warning 83 · critical 85 °C", page.Sensors[3].Note);
        Assert.IsEmpty(page.Sensors[0].History);
        Assert.HasCount(3, page.Sensors[1].History);
    }

    [TestMethod]
    public void WithAllSensorsOnAProcessorWithoutTheDriverSaysWhatIsMissing()
    {
        // As the administrator part leaves the sensors when PawnIO isn't installed.
        TemperatureSensor[] sensors =
        [
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsDriver),
            Sensor(TemperatureSensorKind.Gpu, 0, "GPU", 42, TemperatureLimits.Gpu(93)),
            new(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.NotSupported),
            Sensor(TemperatureSensorKind.Disk, 0, "Disk 0 (D: E: F:)", 35, TemperatureLimits.HardDisk),
        ];

        var page = TemperaturePageContent.From(sensors, windowsDisk: 1, lightTheme: false);

        Assert.AreEqual("Needs the PawnIO driver, which isn't installed", page.Sensors[0].Note);
        Assert.AreEqual("No sensor PC Pulse can read", page.Sensors[2].Note);
        Assert.AreEqual("The CPU's temperature needs the PawnIO driver, which isn't installed on this PC. It is a separate download from pawnio.eu.", page.Notice);
        CollectionAssert.AreEqual(new[] { "GPU", "Disk 0 (D: E: F:)" }, page.Charted.Select(static row => row.Reading.Name).ToArray());

        var card = PCPulse.Dashboard.TemperatureReading.From(sensors[0], lightTheme: false);
        Assert.AreEqual("Needs PawnIO driver", card.Note);
        Assert.AreEqual("CPU temperature needs the PawnIO driver", card.Description);
        Assert.IsFalse(card.IsAvailable);

        // With the driver and every sensor read, there is nothing to say.
        sensors[0] = Sensor(TemperatureSensorKind.Cpu, 0, "CPU", 54, TemperatureLimits.Processor(100));
        Assert.AreEqual(string.Empty, TemperaturePageContent.From(sensors, windowsDisk: 1, lightTheme: false).Notice);
    }

    [TestMethod]
    public void TheChartReachesJustPastTheWarmestReading()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        Assert.AreEqual(new ChartAxis(50, 10), page.Axis);
        Assert.AreEqual("50", page.MaxLabel);
    }

    [TestMethod]
    public void SensorsThatNeedAnAdministratorAreNamed()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        Assert.AreEqual("CPU, Memory and Disk 0 (D: E: F:) can only be read by an administrator. Turn on “All temperature sensors” in the settings and answer Yes to Windows' prompt.", page.Notice);

        var gpuOnly = TemperaturePageContent.From([ThisPc()[1]], -1, lightTheme: false);
        Assert.AreEqual(string.Empty, gpuOnly.Notice);

        var one = TemperaturePageContent.From([ThisPc()[0]], -1, lightTheme: false);
        Assert.StartsWith("CPU can only be read", one.Notice);
        Assert.IsEmpty(one.Charted);
        Assert.AreEqual(1, one.Axis.Max);
    }

    [TestMethod]
    public void ASensorNothingCanReadSaysSo()
    {
        TemperatureSensor[] sensors = [new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported)];

        var page = TemperaturePageContent.From(sensors, -1, lightTheme: false);

        Assert.AreEqual("No sensor PC Pulse can read", page.Sensors[0].Note);
        Assert.AreEqual(string.Empty, page.Notice);
    }

    [TestMethod]
    public void MoreGpusAndDisksGetColoursOfTheirOwn()
    {
        TemperatureSensor[] sensors =
        [
            Sensor(TemperatureSensorKind.Gpu, 0, "GPU 0", 40),
            Sensor(TemperatureSensorKind.Gpu, 1, "GPU 1", 41),
            Sensor(TemperatureSensorKind.Disk, 0, "Disk 0", 30),
            Sensor(TemperatureSensorKind.Disk, 1, "Disk 1", 31),
            Sensor(TemperatureSensorKind.Disk, 2, "Disk 2", 32),
        ];

        var page = TemperaturePageContent.From(sensors, windowsDisk: 2, lightTheme: false);

        CollectionAssert.AreEqual(
            new[] { "GPU 0", "GPU 1", "Disk 2", "Disk 0", "Disk 1" },
            page.Sensors.Select(static row => row.Reading.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { SeriesColor.Gpu, SeriesColor.Receive, SeriesColor.Disk, SeriesColor.LightBlue, SeriesColor.Send },
            page.Sensors.Select(static row => row.Color).ToArray());
    }

    private static TemperatureSensor[] ThisPc()
    {
        var gpu = Sensor(TemperatureSensorKind.Gpu, 0, "GPU", 42, TemperatureLimits.Gpu(93));
        gpu.History.Add(41);
        gpu.History.Add(44.2f);
        gpu.History.Add(42);
        var nvme = Sensor(TemperatureSensorKind.Disk, 1, "Disk 1 (C:)", 37, new TemperatureLimits(50, 83, 85));
        nvme.History.Add(37);
        return
        [
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
            gpu,
            new(TemperatureSensorKind.Memory, 0, "Memory", TemperatureLimits.Memory, TemperatureAvailability.NeedsAdministrator),
            new(TemperatureSensorKind.Disk, 0, "Disk 0 (D: E: F:)", TemperatureLimits.HardDisk, TemperatureAvailability.NeedsAdministrator),
            nvme,
        ];
    }

    private static TemperatureSensor Sensor(TemperatureSensorKind kind, int index, string name, float celsius, TemperatureLimits? limits = null) =>
        new(kind, index, name, limits ?? TemperatureLimits.SolidStateDisk, TemperatureAvailability.Available, celsius);
}

[TestClass]
public class SettingsStoreTests
{
    private string _folder = null!;

    [TestInitialize]
    public void CreateFolder() => _folder = Directory.CreateTempSubdirectory("pcpulse-settings-").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void WithoutAFileTheDefaultsApply()
    {
        var store = new SettingsStore(Path.Combine(_folder, "none", "settings.json"));

        Assert.AreEqual(new AppSettings(), store.Load());
        Assert.IsNull(store.Load().NetworkAdapterId);
    }

    [TestMethod]
    public void WhatIsSavedIsLoadedAgain()
    {
        var store = new SettingsStore(Path.Combine(_folder, "new folder", "settings.json"));

        Assert.IsTrue(store.Save(new AppSettings { NetworkAdapterId = "physical-network-adapter:1234" }));

        Assert.AreEqual("physical-network-adapter:1234", new SettingsStore(store.Path).Load().NetworkAdapterId);
        StringAssert.Contains(File.ReadAllText(store.Path), "\"networkAdapterId\"");
        Assert.IsFalse(File.Exists(store.Path + ".tmp"));
    }

    [TestMethod]
    public void SavingAgainReplacesTheFile()
    {
        var store = new SettingsStore(Path.Combine(_folder, "settings.json"));
        store.Save(new AppSettings { NetworkAdapterId = "a" });

        store.Save(new AppSettings());

        Assert.IsNull(store.Load().NetworkAdapterId);
    }

    [TestMethod]
    public void ADamagedFileMeansTheDefaults()
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, "{ \"networkAdapterId\": ");

        Assert.AreEqual(new AppSettings(), new SettingsStore(path).Load());

        File.WriteAllText(path, "null");
        Assert.AreEqual(new AppSettings(), new SettingsStore(path).Load());
    }

    [TestMethod]
    public void SettingsFromANewerVersionAreReadAsFarAsTheyAreKnown()
    {
        var path = Path.Combine(_folder, "settings.json");
        File.WriteAllText(path, "{ \"somethingNew\": 5, \"networkAdapterId\": \"x\" }");

        Assert.AreEqual("x", new SettingsStore(path).Load().NetworkAdapterId);
    }

    [TestMethod]
    public void AFileThatCannotBeWrittenIsReported()
    {
        // A folder where the file should be.
        var path = Path.Combine(_folder, "settings.json");
        Directory.CreateDirectory(path);

        Assert.IsFalse(new SettingsStore(path).Save(new AppSettings()));
    }
}

[TestClass]
public class SettingsArgumentsTests
{
    [TestMethod]
    public void TheSettingsFileCanBeNamedOnTheCommandLine()
    {
        Assert.AreEqual(@"C:\somewhere\test.json", SettingsStore.FromArguments(["--windowed", "--settings", @"C:\somewhere\test.json"]).Path);
        Assert.AreEqual(@"C:\x.json", SettingsStore.FromArguments(["--SETTINGS", @"C:\x.json", "--page", "cpu"]).Path);
    }

    [TestMethod]
    public void OtherwiseItIsTheUsersOwn()
    {
        Assert.AreEqual(SettingsStore.DefaultPath, SettingsStore.FromArguments([]).Path);
        Assert.AreEqual(SettingsStore.DefaultPath, SettingsStore.FromArguments(["--settings"]).Path);
        Assert.AreEqual(SettingsStore.DefaultPath, SettingsStore.FromArguments(["--settings", ""]).Path);
        StringAssert.EndsWith(SettingsStore.DefaultPath, @"PCPulse\settings.json");
    }
}

[TestClass]
public class BackgroundCacheTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [TestMethod]
    public void TheFirstReadingArrivesInTheBackground()
    {
        using var release = new ManualResetEventSlim();
        using var arrived = new ManualResetEventSlim();
        var cache = new BackgroundCache<string, string>(
            key =>
            {
                release.Wait(Patience);
                return key + " read";
            },
            TimeSpan.FromMinutes(1),
            arrived.Set);

        Assert.IsFalse(cache.TryGet("a", out _));
        Assert.IsFalse(cache.TryGet("a", out _), "nothing is known while the first reading is under way");
        release.Set();
        Assert.IsTrue(arrived.Wait(Patience));

        Assert.IsTrue(cache.TryGet("a", out var value));
        Assert.AreEqual("a read", value);
    }

    [TestMethod]
    public void AFreshReadingIsNotReadAgain()
    {
        var reads = 0;
        using var arrived = new ManualResetEventSlim();
        var cache = new BackgroundCache<int, int>(key => Interlocked.Increment(ref reads) + key, TimeSpan.FromMinutes(1), arrived.Set);

        cache.TryGet(10, out _);
        Assert.IsTrue(arrived.Wait(Patience));
        for (var i = 0; i < 5; i++)
        {
            Assert.IsTrue(cache.TryGet(10, out var value));
            Assert.AreEqual(11, value);
        }

        Assert.AreEqual(1, Volatile.Read(ref reads));
    }

    [TestMethod]
    public void AnOldReadingStaysInUseUntilTheNewOneIsIn()
    {
        var reads = 0;
        using var arrived = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        var arrivals = 0;
        var cache = new BackgroundCache<string, int>(
            _ =>
            {
                release.Wait(Patience);
                return Interlocked.Increment(ref reads);
            },
            TimeSpan.Zero,
            () =>
            {
                Interlocked.Increment(ref arrivals);
                arrived.Set();
            });

        cache.TryGet("a", out _);
        Assert.IsTrue(arrived.Wait(Patience));

        // Every look now starts another reading, and gives the last one meanwhile.
        release.Reset();
        Assert.IsTrue(cache.TryGet("a", out var old));
        Assert.AreEqual(1, old);
        release.Set();
        Assert.IsTrue(SpinWait.SpinUntil(() => cache.TryGet("a", out var value) && value >= 2, Patience));
        Assert.AreEqual(1, Volatile.Read(ref arrivals), "only a first reading is announced");
    }

    [TestMethod]
    public void EachKeyHasItsOwnReading()
    {
        using var both = new CountdownEvent(2);
        var cache = new BackgroundCache<string, string>(static key => key.ToUpperInvariant(), TimeSpan.FromMinutes(1), () => both.Signal());

        cache.TryGet("a", out _);
        cache.TryGet("b", out _);
        Assert.IsTrue(both.Wait(Patience));

        Assert.IsTrue(cache.TryGet("a", out var a));
        Assert.IsTrue(cache.TryGet("b", out var b));
        Assert.AreEqual("A", a);
        Assert.AreEqual("B", b);
    }

    [TestMethod]
    public void AReadingThatFailsIsTriedAgain()
    {
        var reads = 0;
        using var arrived = new ManualResetEventSlim();
        var cache = new BackgroundCache<string, int>(
            _ => Interlocked.Increment(ref reads) == 1 ? throw new IOException("not ready") : 7,
            TimeSpan.FromMinutes(1),
            arrived.Set);

        cache.TryGet("a", out _);
        Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref reads) == 1, Patience));
        Assert.IsTrue(SpinWait.SpinUntil(() => cache.TryGet("a", out _) || arrived.IsSet, Patience));

        Assert.IsTrue(arrived.Wait(Patience));
        Assert.IsTrue(cache.TryGet("a", out var value));
        Assert.AreEqual(7, value);
    }
}
