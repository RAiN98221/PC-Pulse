using PCPulse.Dashboard;
using PCPulse.Monitoring;
using PCPulse.Pages;

namespace PCPulse.App.Tests;

[TestClass]
public class PageTextTests
{
    private const ulong Megabyte = 1024 * 1024, Gigabyte = 1024 * Megabyte;

    [TestMethod]
    public void SizesHaveTwoDecimalsInTheLargestUnitThatFits()
    {
        Assert.AreEqual("0.00 B", PageText.Bytes(0));
        Assert.AreEqual("512.00 B", PageText.Bytes(512));
        Assert.AreEqual("1.00 KB", PageText.Bytes(1024));
        Assert.AreEqual("703.91 MB", PageText.Bytes((ulong)(703.91 * Megabyte)));
        Assert.AreEqual("1.00 GB", PageText.Bytes(Gigabyte));
        Assert.AreEqual("22.77 GB", PageText.Bytes((ulong)(22.77 * Gigabyte)));
        Assert.AreEqual("2.50 TB", PageText.Bytes((ulong)(2.5 * 1024 * Gigabyte)));
        Assert.AreEqual("16777216.00 TB", PageText.Bytes(ulong.MaxValue));
    }

    [TestMethod]
    public void AnAmountOutOfATotalUsesTheTotalsUnit()
    {
        Assert.AreEqual("1.96 / 11.8 GB", PageText.BytesOf((ulong)(1.96 * Gigabyte), (ulong)(11.8 * Gigabyte)));
        Assert.AreEqual("0.20 / 31.86 GB", PageText.BytesOf((ulong)(0.2 * Gigabyte), (ulong)(31.86 * Gigabyte)));
        Assert.AreEqual("0.00 / 12 GB", PageText.BytesOf(0, 12 * Gigabyte));
        Assert.AreEqual("100.00 / 512 MB", PageText.BytesOf(100 * Megabyte, 512 * Megabyte));
    }
}

[TestClass]
public class MemoryPageContentTests
{
    private const double Gigabyte = 1024d * 1024 * 1024;

    // The mockup's figures.
    private static readonly MemoryReadings Memory = new(
        Total: Bytes(63.73),
        Used: Bytes(22.77),
        InUse: Bytes(21.77),
        Modified: Bytes(1),
        Standby: Bytes(28.01),
        Free: Bytes(12.95),
        Committed: Bytes(27.12),
        CommitLimit: Bytes(77.72),
        PagedPool: Bytes(1.04),
        NonPagedPool: Bytes(703.91 / 1024));

    [TestMethod]
    public void ThePageShowsTheMockupsFigures()
    {
        var page = MemoryPageContent.From(Memory, 35.4, [34f, 35f], new MemoryModules(4, 4, 2667, 9) { MemoryType = 0x1A }, ThisPcsModules, Bytes(64), null);

        Assert.AreEqual("22.77 GB", page.InUse);
        Assert.AreEqual("35% of 63.73 GB", page.InUseNote);
        Assert.AreEqual("40.96 GB", page.Available);
        Assert.AreEqual("27.12 GB", page.Committed);
        Assert.AreEqual("of 77.72 GB", page.CommittedNote);
        Assert.AreEqual("29.01 GB", page.Cached);
        Assert.AreEqual("1.04 GB", page.PagedPool);
        Assert.AreEqual("703.91 MB", page.NonPagedPool);
        Assert.AreEqual("4 of 4 slots · DDR4 DIMM", page.ModulesSummary);
        Assert.AreEqual(string.Empty, page.ModulesNote);
        Assert.IsFalse(page.ModulesAreCompact);
        CollectionAssert.AreEqual(
            new ModuleRow[]
            {
                new("Channel A · DIMM 0", "16 GB · 2667 MT/s", "ASint Technology · ASLD4266616G8b193", true),
                new("Channel A · DIMM 1", "16 GB · 2667 MT/s", "Vasekey", true),
                new("Channel B · DIMM 0", "16 GB · 2667 MT/s", "ASint Technology · ASLD4266616G8b193", true),
                new("Channel B · DIMM 1", "16 GB · 2667 MT/s", "Vasekey", true),
            },
            page.Modules.ToArray());
        Assert.AreEqual("Channel A · DIMM 0, 16 GB · 2667 MT/s, ASint Technology · ASLD4266616G8b193", page.Modules[0].Description);
        Assert.AreEqual("276.48 MB", page.HardwareReserved);
        Assert.AreEqual("Memory, 22.77 GB in use of 63.73 GB, usage 35 percent", page.Description);
    }

    [TestMethod]
    public void TheCompositionListsItsFourParts()
    {
        var page = MemoryPageContent.From(Memory, 35, [], null, [], 0, null);

        CollectionAssert.AreEqual(
            new[] { "In use 21.77 GB", "Modified 1.00 GB", "Standby 28.01 GB", "Free 12.95 GB" },
            page.Composition.Select(static part => part.Text).ToArray());
        Assert.AreEqual(Memory.Standby, page.Composition[2].Bytes);
        Assert.AreEqual("In use 21.77 GB, modified 1.00 GB, standby 28.01 GB, free 12.95 GB", page.CompositionDescription);
    }

    [TestMethod]
    public void WhatTheFirmwareDoesNotDescribeShowsADash()
    {
        var page = MemoryPageContent.From(Memory, 35, [], null, [], 0, null);

        Assert.AreEqual(string.Empty, page.ModulesSummary);
        Assert.AreEqual(0, page.Modules.Count);
        Assert.AreEqual("This PC's firmware does not describe its memory modules.", page.ModulesNote);
        Assert.AreEqual("—", page.HardwareReserved);

        var partly = MemoryPageContent.From(Memory, 35, [], new MemoryModules(2, 0, 0, 255), [], Memory.Total, null);
        Assert.AreEqual(string.Empty, partly.ModulesSummary);
        Assert.AreEqual("—", partly.HardwareReserved);
    }

    [TestMethod]
    public void AnEmptySlotAndAModuleWithoutANameAreListedToo()
    {
        MemoryModule[] devices =
        [
            new("DIMM_A1", Bytes(8), 3200, "Unknown", "  "),
            new("DIMM_A2", 0, 0, string.Empty, string.Empty),
            new(string.Empty, Bytes(0.5), 0, "0000", "To Be Filled By O.E.M."),
        ];

        var page = MemoryPageContent.From(Memory, 35, [], new MemoryModules(2, 3, 3200, 0x0D) { MemoryType = 0x22 }, devices, 0, null);

        Assert.AreEqual("2 of 3 slots · DDR5 SODIMM", page.ModulesSummary);
        CollectionAssert.AreEqual(
            new ModuleRow[]
            {
                new("DIMM A1", "8 GB · 3200 MT/s", string.Empty, true),
                new("DIMM A2", "Empty", string.Empty, false),
                new("Slot 3", "512 MB", string.Empty, true),
            },
            page.Modules.ToArray());
        Assert.AreEqual("DIMM A2, Empty", page.Modules[1].Description);
    }

    [TestMethod]
    public void ABoardWithManySlotsListsTheUsedOnesOnOneLineEach()
    {
        // Eight slots, six of them used: the two empty ones are left to the summary.
        var six = Enumerable.Range(0, 8)
            .Select(static i => new MemoryModule($"DIMM {i}", i is 3 or 7 ? 0 : Bytes(32), i is 3 or 7 ? 0u : 4800u, "Contoso", "C32"))
            .ToArray();
        var page = MemoryPageContent.From(Memory, 35, [], new MemoryModules(6, 8, 4800, 9), six, 0, null);

        Assert.AreEqual("6 of 8 slots · DIMM", page.ModulesSummary);
        Assert.AreEqual(6, page.Modules.Count);
        Assert.IsTrue(page.ModulesAreCompact);
        Assert.IsTrue(page.Modules.All(static row => row.IsInstalled));
        Assert.AreEqual("DIMM 4", page.Modules[3].Slot);

        // Twelve used slots: eight are listed and the summary says how many are not.
        var twelve = Enumerable.Range(0, 12).Select(static i => new MemoryModule($"DIMM {i}", Bytes(32), 4800, "Contoso", "C32")).ToArray();
        var large = MemoryPageContent.From(Memory, 35, [], new MemoryModules(12, 12, 4800, 9), twelve, 0, null);
        Assert.AreEqual(MemoryPageContent.MostRows, large.Modules.Count);
        Assert.AreEqual("12 of 12 slots · DIMM · 4 more not shown", large.ModulesSummary);
    }

    [TestMethod]
    public void SlotNamesAndSizesAreMadeReadable()
    {
        Assert.AreEqual("Channel A · DIMM 0", MemoryPageContent.SlotName("Controller0-ChannelA-DIMM0"));
        Assert.AreEqual("Channel B · DIMM 1", MemoryPageContent.SlotName(" Controller1-ChannelB-DIMM1 "));
        Assert.AreEqual("DIMM A1", MemoryPageContent.SlotName("DIMM_A1"));
        Assert.AreEqual("DIMM 2", MemoryPageContent.SlotName("DIMM 2"));
        Assert.AreEqual("Bottom · Slot 1", MemoryPageContent.SlotName("Bottom-Slot 1"));
        Assert.AreEqual("A1", MemoryPageContent.SlotName("A1"));
        Assert.AreEqual(string.Empty, MemoryPageContent.SlotName("  "));

        Assert.AreEqual("16 GB", MemoryPageContent.ModuleSize(Bytes(16)));
        Assert.AreEqual("1.5 GB", MemoryPageContent.ModuleSize(Bytes(1.5)));
        Assert.AreEqual("512 MB", MemoryPageContent.ModuleSize(Bytes(0.5)));
    }

    // The four modules of the PC the mockup was drawn from.
    private static readonly MemoryModule[] ThisPcsModules =
    [
        new("Controller0-ChannelA-DIMM0", 16UL << 30, 2667, "ASint Technology", "ASLD4266616G8b193"),
        new("Controller0-ChannelA-DIMM1", 16UL << 30, 2667, "Vasekey", string.Empty),
        new("Controller0-ChannelB-DIMM0", 16UL << 30, 2667, "ASint Technology", "ASLD4266616G8b193"),
        new("Controller0-ChannelB-DIMM1", 16UL << 30, 2667, "Vasekey", string.Empty),
    ];

    [TestMethod]
    public void HighUsageIsSaid()
    {
        var page = MemoryPageContent.From(Memory with { Used = Memory.Total }, 97, [], null, [], 0, null);

        Assert.AreEqual("0.00 B", page.Available);
        Assert.EndsWith("usage 97 percent, high", page.Description);
    }

    private static ulong Bytes(double gigabytes) => (ulong)Math.Round(gigabytes * Gigabyte);
}

[TestClass]
public class GpuPageContentTests
{
    private const double Gigabyte = 1024d * 1024 * 1024;

    [TestMethod]
    public void ThePageShowsTheMockupsFigures()
    {
        var memory = new GpuMemoryInfo(Bytes(1.96), Bytes(11.8), Bytes(0.2), Bytes(31.86));
        var page = GpuPageContent.From(
            "NVIDIA GeForce RTX 3060",
            6.2,
            [4f, 6f],
            memory,
            [new GpuEngineUsage(0, 6.2f), new GpuEngineUsage(2, 0.4f)],
            [[3f, 17f, 6f], [0f, 0f], [0f, 0.4f]],
            null);

        Assert.AreEqual("NVIDIA GeForce RTX 3060", page.Name);
        Assert.AreEqual("6%", page.Utilization);
        Assert.AreEqual("1.96 / 11.8 GB", page.DedicatedMemory);
        Assert.AreEqual("Dedicated GPU memory", page.Dedicated.Name);
        Assert.AreEqual(1.96 / 11.8, page.Dedicated.Bar, 1e-6);
        Assert.AreEqual("Shared GPU memory", page.Shared.Name);
        Assert.AreEqual("0.20 / 31.86 GB", page.Shared.Text);
        Assert.AreEqual(0.2 / 31.86, page.Shared.Bar, 1e-6);
        Assert.AreEqual("NVIDIA GeForce RTX 3060, utilization 6 percent", page.Description);
    }

    [TestMethod]
    public void EveryEngineIsShownWithItsOwnScale()
    {
        var page = GpuPageContent.From("GPU", 6, [], default, [new GpuEngineUsage(0, 6.2f), new GpuEngineUsage(2, 0.4f)], [[3f, 17f, 6f], [0f, 0f], [0f, 0.4f]], null);

        CollectionAssert.AreEqual(new[] { "3D", "Copy", "Video decode", "Video encode" }, page.Engines.Select(static e => e.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "6%", "0%", "0%", "0%" }, page.Engines.Select(static e => e.Text).ToArray());

        // The highest value of the minute rounded up to 10%, and at least 10%.
        Assert.AreEqual(20, page.Engines[0].Axis.Max);
        Assert.AreEqual(10, page.Engines[1].Axis.Max);
        Assert.AreEqual(10, page.Engines[3].Axis.Max);
        Assert.HasCount(3, page.Engines[0].History);
        Assert.IsEmpty(page.Engines[3].History);
    }

    [TestMethod]
    public void AnAdapterWithoutMemoryFiguresShowsDashes()
    {
        Assert.AreEqual("—", GpuPageContent.None.DedicatedMemory);
        Assert.AreEqual(0, GpuPageContent.None.Shared.Bar);
        Assert.AreEqual("No GPU found", GpuPageContent.None.Name);
        Assert.AreEqual("0%", GpuPageContent.None.Utilization);
        Assert.HasCount(4, GpuPageContent.None.Engines);
    }

    [TestMethod]
    public void AGpuSensorIsMatchedToItsAdapterByModel()
    {
        TemperatureSensor[] sensors =
        [
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
            new(TemperatureSensorKind.Gpu, 0, "GPU 0", TemperatureLimits.Gpu(), TemperatureAvailability.Available, 41) { Device = "NVIDIA GeForce RTX 3060" },
            new(TemperatureSensorKind.Gpu, 1, "GPU 1", TemperatureLimits.Gpu(), TemperatureAvailability.Available, 55) { Device = "GeForce GTX 1050 Ti" },
        ];

        Assert.AreEqual(41, TemperatureSensors.ForGpu(sensors, "NVIDIA GeForce RTX 3060")!.Celsius);
        Assert.AreEqual(41, TemperatureSensors.ForGpu(sensors, "geforce rtx 3060")!.Celsius);
        Assert.AreEqual(55, TemperatureSensors.ForGpu(sensors, "NVIDIA GeForce GTX 1050 Ti")!.Celsius);

        // The integrated adapter beside them has no sensor PC Pulse can read.
        var intel = TemperatureSensors.ForGpu(sensors, "Intel(R) UHD Graphics 750");
        Assert.IsNotNull(intel);
        Assert.AreEqual(TemperatureAvailability.NotSupported, intel.Availability);
        Assert.AreEqual(TemperatureAvailability.NotSupported, TemperatureSensors.ForGpu(sensors, string.Empty)!.Availability);
    }

    [TestMethod]
    public void WithoutNamedSensorsTheOneListedStandsForTheGpu()
    {
        TemperatureSensor[] none = [new(TemperatureSensorKind.Gpu, 0, "GPU", TemperatureLimits.Gpu(), TemperatureAvailability.NotSupported)];

        Assert.AreSame(none[0], TemperatureSensors.ForGpu(none, "AMD Radeon RX 7600"));
        Assert.IsNull(TemperatureSensors.ForGpu([], "AMD Radeon RX 7600"));
    }

    [TestMethod]
    public void OtherSensorsAreFoundByKindAndNumber()
    {
        TemperatureSensor[] sensors =
        [
            new(TemperatureSensorKind.Cpu, 0, "CPU", TemperatureLimits.Cpu, TemperatureAvailability.NeedsAdministrator),
            new(TemperatureSensorKind.Disk, 0, "Disk 0", TemperatureLimits.HardDisk, TemperatureAvailability.NeedsAdministrator),
            new(TemperatureSensorKind.Disk, 1, "Disk 1", TemperatureLimits.SolidStateDisk, TemperatureAvailability.Available, 37),
        ];

        Assert.AreEqual("Disk 1", TemperatureSensors.Find(sensors, TemperatureSensorKind.Disk, 1)!.Name);
        Assert.AreEqual("CPU", TemperatureSensors.Find(sensors, TemperatureSensorKind.Cpu, 0)!.Name);
        Assert.IsNull(TemperatureSensors.Find(sensors, TemperatureSensorKind.Disk, 2));
        Assert.IsNull(TemperatureSensors.Find(sensors, TemperatureSensorKind.Memory, 0));
    }

    private static ulong Bytes(double gigabytes) => (ulong)Math.Round(gigabytes * Gigabyte);
}
