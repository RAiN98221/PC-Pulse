using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class DeviceSpecTests
{
    private const ulong Gigabyte = 1024UL * 1024 * 1024;

    [TestMethod]
    [DataRow("11th Gen Intel(R) Core(TM) i7-11700 @ 2.50GHz", "Intel Core i7-11700")]
    [DataRow("Intel(R) Core(TM) i7-8700K CPU @ 3.70GHz", "Intel Core i7-8700K")]
    [DataRow("13th Gen Intel(R) Core(TM) i9-13900K", "Intel Core i9-13900K")]
    [DataRow("Intel(R) Core(TM) Ultra 7 155H", "Intel Core Ultra 7 155H")]
    [DataRow("AMD Ryzen 7 5800X 8-Core Processor", "AMD Ryzen 7 5800X")]
    [DataRow("AMD Ryzen 5 5600G with Radeon Graphics", "AMD Ryzen 5 5600G")]
    [DataRow("AMD Ryzen 7 7840U w/ Radeon 780M Graphics", "AMD Ryzen 7 7840U")]
    [DataRow("AMD Ryzen 9 7950X3D 16-Core Processor", "AMD Ryzen 9 7950X3D")]
    [DataRow("Intel(R) Xeon(R) CPU E5-2680 v4 @ 2.40GHz", "Intel Xeon CPU E5-2680 v4")]
    [DataRow("", "")]
    public void AProcessorIsNamedTheWayPeopleSayIt(string name, string expected)
    {
        Assert.AreEqual(expected, DeviceSpec.ProcessorModel(name));
    }

    [TestMethod]
    public void AProcessorShowsItsCoresAndThreads()
    {
        Assert.AreEqual(
            new DeviceSpec("Intel Core i7-11700", "8 cores · 16 threads"),
            DeviceSpec.Cpu("11th Gen Intel(R) Core(TM) i7-11700 @ 2.50GHz", 8, 16));
        Assert.AreEqual("16 threads", DeviceSpec.Cpu("x", 0, 16).Detail, "Windows didn't say how many cores.");
        Assert.AreEqual("1 core · 1 thread", DeviceSpec.Cpu("x", 1, 1).Detail);
    }

    [TestMethod]
    public void MemoryShowsWhatIsInstalled()
    {
        var modules = new MemoryModules(4, 4, 2667, 9) { MemoryType = 0x1A };

        // Windows can use a little less than is installed; the card shows what was bought.
        Assert.AreEqual(
            new DeviceSpec("64 GB DDR4", "2667 MHz · 4 of 4 slots"),
            DeviceSpec.Memory(64 * Gigabyte, (ulong)(63.7 * Gigabyte), modules));

        // Firmware that doesn't describe the modules: what Windows has, and nothing under it.
        Assert.AreEqual(new DeviceSpec("16 GB", string.Empty), DeviceSpec.Memory(0, (ulong)(15.8 * Gigabyte), null));
        Assert.AreEqual(
            new DeviceSpec("32 GB", "2 of 4 slots"),
            DeviceSpec.Memory(32 * Gigabyte, 32 * Gigabyte, new MemoryModules(2, 4, 0, 9)));
    }

    [TestMethod]
    public void AGraphicsAdapterShowsItsOwnMemoryOrWhatItShares()
    {
        var card = new GpuMemoryInfo((ulong)(3.3 * Gigabyte), (ulong)(11.8 * Gigabyte), Gigabyte, 32 * Gigabyte);
        Assert.AreEqual(new DeviceSpec("NVIDIA GeForce RTX 3060", "12 GB dedicated memory"), DeviceSpec.Gpu("NVIDIA GeForce RTX 3060", card));
        Assert.AreEqual("3.3 / 11.8 GB", DeviceSpec.GpuMemoryInUse(card));

        // Graphics built into the processor have a token amount of their own.
        var builtIn = new GpuMemoryInfo(0, 128 * 1024 * 1024, 2 * Gigabyte, 8 * Gigabyte);
        Assert.AreEqual("8 GB shared memory", DeviceSpec.Gpu("Intel UHD Graphics 750", builtIn).Detail);
        Assert.AreEqual("2.0 / 8.0 GB", DeviceSpec.GpuMemoryInUse(builtIn));

        Assert.AreEqual(string.Empty, DeviceSpec.Gpu("GPU", default).Detail);
        Assert.AreEqual(string.Empty, DeviceSpec.GpuMemoryInUse(default));
    }

    [TestMethod]
    public void ADiskShowsItsModelKindAndSize()
    {
        Assert.AreEqual(
            new DeviceSpec("NVME 512GB", "NVMe SSD · 477 GB"),
            DeviceSpec.Disk(new DiskDeviceInfo(true, "NVMe") { Model = "NVME 512GB", SizeBytes = 512_110_190_592 }));
        Assert.AreEqual(
            new DeviceSpec("ST2000DM001-1ER164", "SATA HDD · 1.82 TB"),
            DeviceSpec.Disk(new DiskDeviceInfo(false, "SATA") { Model = "ST2000DM001-1ER164", SizeBytes = 2_000_398_934_016 }));
        Assert.AreEqual(new DeviceSpec(string.Empty, "USB"), DeviceSpec.Disk(new DiskDeviceInfo(null, "USB")));
        Assert.AreEqual(DeviceSpec.None, DeviceSpec.Disk(default));
    }

    [TestMethod]
    public void ADiskOnACardForTwoShowsItsVolumesKindAndSize()
    {
        Assert.AreEqual(
            new DeviceSpec("C:", "SSD 477 GB"),
            DeviceSpec.Drive("C:", new DiskDeviceInfo(true, "NVMe") { Model = "NVME 512GB", SizeBytes = 512_110_190_592 }));
        Assert.AreEqual(
            new DeviceSpec("D: E: F:", "HDD 1.82 TB"),
            DeviceSpec.Drive("D: E: F:", new DiskDeviceInfo(false, "SATA") { Model = "ST2000DM001-1ER164", SizeBytes = 2_000_398_934_016 }));

        // Until Windows has said what the disk is, and for one whose kind it doesn't know.
        Assert.AreEqual(new DeviceSpec("Disk 2", string.Empty), DeviceSpec.Drive("Disk 2", null));
        Assert.AreEqual(new DeviceSpec("G:", "932 GB"), DeviceSpec.Drive("G:", new DiskDeviceInfo(null, "USB") { SizeBytes = 1_000_204_886_016 }));
    }

    [TestMethod]
    [DataRow("Realtek PCIe GbE Family Controller", "Realtek PCIe GbE")]
    [DataRow("Realtek PCIe GbE Family Controller #2", "Realtek PCIe GbE #2")]
    [DataRow("Intel(R) Wi-Fi 6 AX201 160MHz", "Intel Wi-Fi 6 AX201 160MHz")]
    [DataRow("Intel(R) Ethernet Controller I226-V", "Intel Ethernet Controller I226-V")]
    [DataRow("Intel(R) Ethernet Connection (7) I219-V", "Intel Ethernet Connection (7) I219-V")]
    [DataRow("Killer E2600 Gigabit Ethernet Controller", "Killer E2600 Gigabit Ethernet")]
    [DataRow("TP-Link Wireless USB Adapter", "TP-Link Wireless USB")]
    public void ANetworkAdapterLosesTheWordsEveryAdapterHas(string name, string expected)
    {
        Assert.AreEqual(expected, DeviceSpec.AdapterModel(name));
    }

    [TestMethod]
    public void ANetworkAdapterShowsItsKindAndLinkSpeed()
    {
        Assert.AreEqual(
            new DeviceSpec("Realtek PCIe GbE", "Ethernet · 100 Mbps"),
            DeviceSpec.Network("Realtek PCIe GbE Family Controller", "Ethernet", 100_000_000));
        Assert.AreEqual("Wi-Fi · 866.7 Mbps", DeviceSpec.Network("x", "Wi-Fi", 866_700_000).Detail);
        Assert.AreEqual("Ethernet", DeviceSpec.Network("x", "Ethernet", 0).Detail, "Not connected.");
        Assert.AreEqual("1 Gbps", DeviceSpec.Network("x", null, 1_000_000_000).Detail, "The kind hasn't been read yet.");
    }

    [TestMethod]
    [DataRow(64.0, "64 GB")]
    [DataRow(476.94, "477 GB")]
    [DataRow(0.5, "512 MB")]
    [DataRow(931.5, "932 GB")]
    [DataRow(1863.0, "1.82 TB")]
    public void SizesAreWholeGigabytes(double gigabytes, string expected)
    {
        Assert.AreEqual(expected, DeviceSpec.Size((ulong)(gigabytes * Gigabyte)));
    }

    [TestMethod]
    public void ACardCarriesWhatItsDeviceIs()
    {
        var card = CardContent.Percent("GPU", 12, "3.3 / 11.8 GB", [10f, 12f]);

        Assert.AreEqual(DeviceSpec.None, card.Spec);
        Assert.IsTrue(card.HasReading);
        Assert.IsFalse(CardContent.Unavailable("GPU", "No GPU found").HasReading);
    }
}
