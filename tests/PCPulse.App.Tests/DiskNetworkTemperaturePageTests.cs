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
    public void BothLinesShareTheUnitOfThePeak()
    {
        // Bytes per second shown as bits: 26,500 B/s is 212 Kbps.
        var chart = RateChart.From([10_000f, 26_500f], [7_425f, 0f], SpeedUnit.BitsPerSecond);

        Assert.AreEqual("Kbps", chart.Unit);
        Assert.AreEqual(212f, chart.Series[0][1], 0.01f);
        Assert.AreEqual(59.4f, chart.Series[1][0], 0.01f);

        // The scale a card gives the same minute: a quarter of the peak free above the trace.
        Assert.AreEqual(new ChartAxis(300, 100), chart.Axis);
        Assert.AreEqual("212", chart.FirstPeak);
        Assert.AreEqual("59", chart.SecondPeak);
    }

    [TestMethod]
    public void ABusyLinkMovesToALargerUnit()
    {
        var chart = RateChart.From([40_000_000f], [100f], SpeedUnit.BitsPerSecond);

        Assert.AreEqual("Mbps", chart.Unit);
        Assert.AreEqual(320f, chart.Series[0][0], 0.01f);
        Assert.AreEqual(new ChartAxis(400, 200), chart.Axis);
        Assert.AreEqual("320", chart.FirstPeak);
        Assert.AreEqual("0", chart.SecondPeak);
    }

    [TestMethod]
    public void AnIdleChartStillHasAnAxis()
    {
        var chart = RateChart.From([], [0f, float.NaN], SpeedUnit.BytesPerSecond);

        Assert.AreEqual("KB/s", chart.Unit);
        Assert.AreEqual(1, chart.Axis.Max);
        Assert.AreEqual("0", chart.FirstPeak);
        Assert.AreEqual("0", chart.SecondPeak);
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
        Assert.AreEqual(300, page.Chart.Axis.Max);
        Assert.AreEqual("Peak read 30 · write 187", page.Stats);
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
    public void TheOtherDisksAreDescribedUnderThePagesOwn()
    {
        var hdd = DiskSummary.Other(
            "Disk 0 (D: E:)",
            "HDD (SATA)",
            DeviceSpec.DiskModel(new DiskDeviceInfo(false, "SATA") { Model = "WDC WD20EZAZ-00GGJB0", SizeBytes = 2000398934016 }),
            3.4,
            0,
            12_300,
            [new VolumeInfo("Data (D:)", 800 * Gigabyte, 931 * Gigabyte, 14.1)]);
        var page = DiskPageContent.From("Disk 1 (C:)", 1.2, 0.0002, 0, 0, [], [], "SSD (NVMe)", [], 2, null, "Samsung SSD 980 · 477 GB", [hdd]);

        Assert.AreEqual("Samsung SSD 980 · 477 GB", page.Model);
        var other = page.OtherDisks.Single();
        Assert.AreEqual("Disk 0 (D: E:)", other.Name);
        Assert.AreEqual("HDD (SATA)", other.Type);
        Assert.AreEqual("WDC WD20EZAZ-00GGJB0 · 1.82 TB", other.Model);
        Assert.AreEqual("Active 3% · Read 0.0 KB/s · Write 12.3 KB/s", other.Activity);
        Assert.AreEqual("800 GB free of 931 GB", other.Volumes.Single().Text);
        Assert.AreEqual("Disk 0 (D: E:), HDD (SATA), WDC WD20EZAZ-00GGJB0 · 1.82 TB, Active 3% · Read 0.0 KB/s · Write 12.3 KB/s", other.Description);
    }

    [TestMethod]
    public void AnotherDiskIsNamedBeforeItsDeviceHasBeenAsked()
    {
        var other = DiskSummary.Other("Disk 0 (D:)", null, null, 0, 0, 0, []);

        Assert.AreEqual(string.Empty, other.Type);
        Assert.AreEqual(string.Empty, other.Model);
        Assert.IsEmpty(other.Volumes);
        Assert.AreEqual(string.Empty, DeviceSpec.DiskModel(new DiskDeviceInfo(null, null)));
    }

    [TestMethod]
    public void ThePageHasRoomForTwoOtherDisks()
    {
        var others = Enumerable.Range(2, 4).Select(static number => DiskSummary.Other($"Disk {number}", null, null, 0, 0, 0, [])).ToArray();
        var page = DiskPageContent.From("Disk 1 (C:)", 0, 0, 0, 0, [], [], null, [], 5, null, null, others);

        CollectionAssert.AreEqual(new[] { "Disk 2", "Disk 3" }, page.OtherDisks.Select(static disk => disk.Name).ToArray());
        Assert.IsEmpty(DiskPageContent.None.OtherDisks);
        Assert.AreEqual(string.Empty, DiskPageContent.None.Model);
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
        var page = NetworkPageContent.From("Realtek PCIe GbE Family Controller", 26_500, 7_425, [26_500f], [7_425f], 1_000_000_000, Ethernet, isAllAdapters: false, networkCount: 3, isDefault: false);

        Assert.AreEqual("Ethernet", page.Title);
        Assert.AreEqual("Realtek PCIe GbE Family Controller", page.Adapter);
        Assert.AreEqual("Ethernet", page.Type);
        Assert.AreEqual("212 Kbps", page.Receive);
        Assert.AreEqual("59.4 Kbps", page.Send);
        Assert.AreEqual("Kbps", page.Down.Unit);
        Assert.AreEqual("Peak ↓ 212 Kbps · ↑ 59.4 Kbps", page.Stats);
        Assert.AreEqual("1 Gbps", page.LinkSpeed);
        Assert.AreEqual("0%", page.Utilization);
        Assert.AreEqual("Of 100 Mbps", page.UtilizationNote);
        Assert.AreEqual("192.0.2.10", page.IPv4);
        Assert.AreEqual("2001:db8::10", page.IPv6);
        Assert.IsTrue(page.HasOtherNetworks);
        Assert.IsFalse(page.IsDefault);
        Assert.AreEqual("Ethernet, receiving 212 Kbps, sending 59.4 Kbps", page.Description);
    }

    [TestMethod]
    public void AllAdaptersTogetherKeepTheirNameAndShowTheActiveConnectionsAddresses()
    {
        var page = NetworkPageContent.From("All network adapters", 0, 0, [], [], 1_866_700_000, Ethernet, isAllAdapters: true, networkCount: 3, isDefault: true);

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
        var page = NetworkPageContent.From("Intel(R) Wi-Fi 6 AX200", 0, 0, [], [], 0, null, isAllAdapters: false, networkCount: 1, isDefault: false);

        Assert.AreEqual("Intel(R) Wi-Fi 6 AX200", page.Title);
        Assert.AreEqual(string.Empty, page.Adapter);
        Assert.AreEqual(string.Empty, page.Type);
        Assert.AreEqual("—", page.LinkSpeed);
        Assert.AreEqual("—", page.IPv4);
        Assert.AreEqual("—", page.IPv6);
        Assert.IsFalse(page.HasOtherNetworks);
    }

    [TestMethod]
    public void EachDirectionHasAHalfWithItsOwnUnitAndScale()
    {
        // Receiving 40 Mbps beside sending 80 Kbps: on one scale the second would be a flat line.
        var page = NetworkPageContent.From("Ethernet", 5_000_000, 10_000, [5_000_000f], [10_000f], 1e9, Ethernet, isAllAdapters: false, networkCount: 1, isDefault: true, newestSamples: 1);

        Assert.AreEqual("Mbps", page.Down.Unit);
        Assert.AreEqual(new ChartAxis(40, 20), page.Down.Axis);
        Assert.AreEqual(40f, page.Down.Series[0], 0.01f);
        Assert.AreEqual("Kbps", page.Up.Unit);
        Assert.AreEqual(new ChartAxis(80, 40), page.Up.Axis);
        Assert.AreEqual(80f, page.Up.Series[0], 0.01f);
        Assert.AreEqual("Peak ↓ 40.0 Mbps · ↑ 80.0 Kbps", page.Stats);
    }

    [TestMethod]
    public void TheScaleComesFromTheNewestTwentySecondsAsOnTheCard()
    {
        // A burst of 80 Mbps half a minute ago, 800 Kbps since: the scale has come down.
        var received = new float[SampleHistory.Length];
        Array.Fill(received, 100_000f);
        for (var i = 0; i < 10 * SampleHistory.PerSecond; i++)
        {
            received[i] = 10_000_000f;
        }

        var page = NetworkPageContent.From("Ethernet", 100_000, 0, received, new float[SampleHistory.Length], 1e9, Ethernet, isAllAdapters: false, networkCount: 1, isDefault: true);
        var card = CardContent.Rates("Network", 100_000, 0, received, new float[SampleHistory.Length], 1e9);

        Assert.AreEqual("Kbps", page.Down.Unit);
        Assert.AreEqual(new ChartAxis(800, 400), page.Down.Axis);
        Assert.AreEqual(card.Axis, page.Down.Axis);
        Assert.AreEqual(card.SecondAxis, page.Up.Axis);

        // The peak is still the minute's.
        Assert.AreEqual("Peak ↓ 80.0 Mbps · ↑ 0.0 Kbps", page.Stats);
    }

    [TestMethod]
    public void UtilizationIsOfWhatTheConnectionCarriesNotOfTheAdaptersLink()
    {
        // 45 Mbps down and 5 Mbps up on a link of 1 Gbps: half of the 100 Mbps the connection carries.
        var page = NetworkPageContent.From("Ethernet", 5_625_000, 625_000, [], [], 1e9, Ethernet, isAllAdapters: false, networkCount: 1, isDefault: true);
        Assert.AreEqual("50%", page.Utilization);
        Assert.AreEqual("Of 100 Mbps", page.UtilizationNote);

        // A link slower than that is the measure itself.
        var slow = NetworkPageContent.From("Ethernet", 625_000, 0, [], [], 10e6, Ethernet, isAllAdapters: false, networkCount: 1, isDefault: true);
        Assert.AreEqual("50%", slow.Utilization);
        Assert.AreEqual("Of 10 Mbps", slow.UtilizationNote);

        // More than the connection is said to carry is still all of it.
        Assert.AreEqual("100%", NetworkPageContent.From("Ethernet", 20_000_000, 0, [], [], 1e9, Ethernet, isAllAdapters: false, networkCount: 1, isDefault: true).Utilization);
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
    public void EverySensorIsListedAndTheReadableOnesHaveAGraph()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        CollectionAssert.AreEqual(
            new[] { "CPU", "GPU", "Memory", "Disk 1 (C:)", "Disk 0 (D: E: F:)" },
            page.Sensors.Select(static row => row.Reading.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "GPU", "Disk 1 (C:)" }, Graphed(page));
        Assert.AreEqual("2 of 5 sensors", page.Summary);
    }

    [TestMethod]
    public void ASensorsLinesGiveItsPeakAndLimitsOrWhyItCannotBeRead()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        var cpu = page.Sensors[0];
        Assert.AreEqual(string.Empty, cpu.Peak);
        Assert.AreEqual("Needs PC Pulse to run as administrator", cpu.Limits);
        Assert.AreEqual("Needs administrator", cpu.GraphNote);
        Assert.IsEmpty(cpu.History);
        Assert.IsEmpty(cpu.Levels);

        var gpu = page.Sensors[1];
        Assert.AreEqual("Peak 44 °C", gpu.Peak);
        Assert.AreEqual("· warning 83 · critical 93 °C", gpu.Limits);
        Assert.AreEqual("Warning 83 °C", gpu.GraphNote);
        Assert.HasCount(3, gpu.History);

        var nvme = page.Sensors[3];
        Assert.AreEqual("Peak 37 °C", nvme.Peak);
        Assert.AreEqual("· warning 83 · critical 85 °C", nvme.Limits);
    }

    [TestMethod]
    public void ASensorsGraphRunsFromTwentyDegreesToItsCriticalLevel()
    {
        // 20 °C is the foot of the graph, the critical level its top.
        var cold = Sensor(TemperatureSensorKind.Gpu, 0, "GPU", 56.5f, TemperatureLimits.Gpu(93));
        foreach (var celsius in new[] { 20f, 56.5f, 93f, 12f, 120f })
        {
            cold.History.Add(celsius);
        }

        var levels = TemperaturePageContent.From([cold], -1, lightTheme: false).Sensors[0].Levels;

        Assert.HasCount(5, levels);
        Assert.AreEqual(0f, levels[0], 1e-4f);
        Assert.AreEqual(50f, levels[1], 1e-4f);
        Assert.AreEqual(100f, levels[2], 1e-4f);
        Assert.AreEqual(0f, levels[3], 1e-4f);
        Assert.AreEqual(100f, levels[4], 1e-4f);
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

        Assert.AreEqual("Needs the PawnIO driver, which isn't installed", page.Sensors[0].Limits);
        Assert.AreEqual("Needs PawnIO driver", page.Sensors[0].GraphNote);
        Assert.AreEqual("No sensor PC Pulse can read", page.Sensors[2].Limits);
        Assert.AreEqual("The CPU's temperature needs the PawnIO driver, which isn't installed on this PC. It is a separate download from pawnio.eu.", page.Notice);
        CollectionAssert.AreEqual(new[] { "GPU", "Disk 0 (D: E: F:)" }, Graphed(page));

        var card = PCPulse.Dashboard.TemperatureReading.From(sensors[0], lightTheme: false);
        Assert.AreEqual("Needs PawnIO driver", card.Note);
        Assert.AreEqual("CPU temperature needs the PawnIO driver", card.Description);
        Assert.IsFalse(card.IsAvailable);

        // With the driver and every sensor read, there is nothing to say.
        sensors[0] = Sensor(TemperatureSensorKind.Cpu, 0, "CPU", 54, TemperatureLimits.Processor(100));
        Assert.AreEqual(string.Empty, TemperaturePageContent.From(sensors, windowsDisk: 1, lightTheme: false).Notice);
    }

    [TestMethod]
    public void SensorsThatNeedAnAdministratorAreNamed()
    {
        var page = TemperaturePageContent.From(ThisPc(), windowsDisk: 1, lightTheme: false);

        Assert.AreEqual("CPU, Memory and Disk 0 (D: E: F:) need PC Pulse to run as administrator. Turn on All temperature sensors in Settings.", page.Notice);
        Assert.Contains(TemperaturePageContent.SettingName, page.Notice);

        var gpuOnly = TemperaturePageContent.From([ThisPc()[1]], -1, lightTheme: false);
        Assert.AreEqual(string.Empty, gpuOnly.Notice);

        var one = TemperaturePageContent.From([ThisPc()[0]], -1, lightTheme: false);
        Assert.StartsWith("CPU needs PC Pulse to run as administrator.", one.Notice);
        Assert.IsEmpty(Graphed(one));
    }

    [TestMethod]
    public void ASensorNothingCanReadSaysSo()
    {
        TemperatureSensor[] sensors = [new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported)];

        var page = TemperaturePageContent.From(sensors, -1, lightTheme: false);

        Assert.AreEqual("No sensor PC Pulse can read", page.Sensors[0].Limits);
        Assert.AreEqual(string.Empty, page.Notice);
    }

    [TestMethod]
    public void TheDiskWindowsIsOnComesBeforeTheOtherDisks()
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
    }

    // The sensors whose graph has a trace.
    private static string[] Graphed(TemperaturePageContent page) =>
        page.Sensors.Where(static row => row.Reading.IsAvailable).Select(static row => row.Reading.Name).ToArray();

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
