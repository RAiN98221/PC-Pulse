// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class GpuTests
{
    private const string Compute = "pid_1_luid_0x00000000_0x0001766D_phys_0_eng_4_engtype_Compute_0";

    [TestMethod]
    [DataRow("NVIDIA RTX A3000 Laptop GPU", "RTX A3000")]
    [DataRow("NVidia RTX GeForce A3000 Laptop GPU", "RTX A3000")]
    [DataRow("NVIDIA GeForce RTX 4070 Ti SUPER", "RTX 4070 Ti SUPER")]
    [DataRow("NVIDIA Quadro RTX 4000", "RTX 4000")]
    [DataRow("NVIDIA Quadro P4000", "Quadro P4000")]
    [DataRow("NVIDIA RTX 5000 Ada Generation", "RTX 5000 Ada")]
    [DataRow("AMD Radeon(TM) RX 7900 XTX", "RX 7900 XTX")]
    [DataRow("AMD Radeon Pro W6600", "Pro W6600")]
    [DataRow("AMD Radeon(TM) 780M Graphics", "Radeon 780M")]
    [DataRow("AMD Radeon(TM) Graphics", "Radeon Graphics")]
    [DataRow("ATI Radeon HD 5770", "Radeon HD 5770")]
    [DataRow("Intel(R) UHD Graphics 770", "UHD 770")]
    [DataRow("Intel(R) UHD Graphics", "UHD Graphics")]
    [DataRow("Intel(R) HD Graphics 630", "HD 630")]
    [DataRow("Intel(R) Iris(R) Xe Graphics", "Iris Xe")]
    [DataRow("Intel\u00ae Iris\u00ae Xe Graphics", "Iris Xe")]
    [DataRow("Intel(R) Arc(TM) A770 Graphics", "Arc A770")]
    [DataRow("Intel Arc\u2122 A770 Graphics", "Arc A770")]
    [DataRow("  NVIDIA   GeForce RTX 3050 Ti Laptop GPU  ", "RTX 3050 Ti")]
    [DataRow("NVIDIA RTX Spark N1X (6144-core Blackwell RTX GPU)", "RTX Spark N1X")]
    public void ShortNameRemovesKnownBrandingAndKeepsModelVariants(string description, string expected)
    {
        Assert.AreEqual(expected, GpuAdapterNames.GetShortName(description));
    }

    [TestMethod]
    [DataRow("Microsoft Basic Render Driver")]
    [DataRow("Contoso GeForce Graphics Device")]
    [DataRow("Qualcomm Adreno X1-85 GPU")]
    [DataRow("NVIDIA")]
    [DataRow("Intel Graphics")]
    [DataRow("GPU 0")]
    public void ShortNamePreservesUnrecognizedOrGenericNames(string description)
    {
        Assert.AreEqual(description, GpuAdapterNames.GetShortName(description));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void MissingDescriptionHasNoShortName(string? description)
    {
        Assert.AreEqual(string.Empty, GpuAdapterNames.GetShortName(description));
    }

    [TestMethod]
    public void DisplayInfoKeepsTheFullNameAndAShortName()
    {
        const string fullName = "NVIDIA RTX A3000 Laptop GPU";
        using var stats = new GpuStats(new() { [1] = new(fullName, IsSoftware: false) }, [1]);

        var info = stats.GetDisplayInfo(0);

        Assert.AreEqual(fullName, info.Name);
        Assert.AreEqual("RTX A3000", info.ShortName);
        Assert.AreEqual(1, info.AdapterCount);
        Assert.AreSame(info.ShortName, stats.GetDisplayInfo(0).ShortName);
    }

    [TestMethod]
    public void AdapterCountIncludesHardwareWithoutActiveCounters()
    {
        using var stats = new GpuStats(
            new()
            {
                [1] = new("NVIDIA RTX A3000 Laptop GPU", IsSoftware: false),
                [2] = new("Intel(R) Iris(R) Xe Graphics", IsSoftware: false),
                [3] = new("Microsoft Basic Render Driver", IsSoftware: true),
            },
            [1]);

        var info = stats.GetDisplayInfo(0);

        Assert.AreEqual(2, info.AdapterCount);
        Assert.AreEqual("RTX A3000", info.ShortName);
        Assert.AreEqual(0, stats.GetNextGpuIndex(0));
    }

    [TestMethod]
    public void SoftwareRendererDoesNotTurnOneGpuIntoTwo()
    {
        using var stats = new GpuStats(
            new()
            {
                [1] = new("NVIDIA RTX A3000 Laptop GPU", IsSoftware: false),
                [2] = new("Microsoft Basic Render Driver", IsSoftware: true),
            },
            [2, 1]);

        Assert.AreEqual(1, stats.Count);
        Assert.AreEqual(1, stats.GetDisplayInfo(0).AdapterCount);
        Assert.AreEqual("RTX A3000", stats.GetDisplayInfo(0).ShortName);
        Assert.AreEqual(0, stats.GetNextGpuIndex(0));
    }

    [TestMethod]
    public void SoftwareOnlySystemShowsTheSoftwareAdapter()
    {
        using var stats = new GpuStats(new() { [1] = new("Microsoft Basic Render Driver", IsSoftware: true) }, [1]);

        Assert.AreEqual(1, stats.GetDisplayInfo(0).AdapterCount);
        Assert.AreEqual("Microsoft Basic Render Driver", stats.GetDisplayInfo(0).Name);
    }

    [TestMethod]
    public void MissingDxgiNamesUseIndexedFallbacks()
    {
        using var stats = new GpuStats([], [1, 2]);

        Assert.AreEqual(2, stats.GetDisplayInfo(0).AdapterCount);
        Assert.AreEqual("GPU 0", stats.GetDisplayInfo(0).ShortName);
        Assert.AreEqual("GPU 1", stats.GetDisplayInfo(1).ShortName);
    }

    [TestMethod]
    public void NamesThatBecomeIdenticalWhenShortenedAreNumbered()
    {
        const string laptop = "NVIDIA GeForce RTX 4070 Laptop GPU";
        const string desktop = "NVIDIA GeForce RTX 4070";
        using var stats = new GpuStats(
            new()
            {
                [1] = new(laptop, IsSoftware: false),
                [2] = new(desktop, IsSoftware: false),
            },
            [1, 2]);

        Assert.AreEqual("RTX 4070 (0)", stats.GetDisplayInfo(0).ShortName);
        Assert.AreEqual("RTX 4070 (1)", stats.GetDisplayInfo(1).ShortName);
        Assert.AreEqual(laptop, stats.GetDisplayInfo(0).Name);
        Assert.AreEqual(desktop, stats.GetDisplayInfo(1).Name);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(1)]
    public void InvalidIndexHasNoName(int index)
    {
        using var stats = new GpuStats(new() { [1] = new("NVIDIA RTX A3000 Laptop GPU", IsSoftware: false) }, [1]);

        var info = stats.GetDisplayInfo(index);

        Assert.AreEqual(string.Empty, info.Name);
        Assert.AreEqual(string.Empty, info.ShortName);
        Assert.AreEqual(1, info.AdapterCount);
        Assert.AreEqual(0f, stats.GetUsage(index));
    }

    [TestMethod]
    [DataRow("pid_1_luid_0x00000000_0x0001766D_phys_0_eng_0_engtype_3D", 0)]
    [DataRow("pid_1_luid_0x00000000_0x0001766D_phys_0_eng_1_engtype_Copy", 1)]
    [DataRow("pid_1_luid_0x00000000_0x0001766D_phys_0_eng_2_engtype_VideoDecode", 2)]
    [DataRow("pid_1_luid_0x00000000_0x0001766D_phys_0_eng_3_engtype_VideoEncode", 3)]
    [DataRow(Compute, -1)]
    public void EngineTypesAreRecognized(string instanceName, int expected)
    {
        Assert.AreEqual(expected, GpuStats.GetEngineType(instanceName));
    }

    [TestMethod]
    public void EachEngineTypeShowsItsBusiestEngine()
    {
        var reduced = GpuStats.ReduceEngineUsage(new()
        {
            [(1, "0", 0)] = 30f,
            [(1, "5", 0)] = 55f,
            [(1, "1", 1)] = 4f,
            [(2, "0", 0)] = 140f,
        });

        Assert.HasCount(2, reduced[1]);
        Assert.AreEqual(new GpuEngineUsage(0, 55f), reduced[1][0]);
        Assert.AreEqual(new GpuEngineUsage(1, 4f), reduced[1][1]);
        Assert.AreEqual(new GpuEngineUsage(0, 100f), reduced[2][0]);
    }

    [TestMethod]
    public void AdapterUsageIsItsBusiestEngineOfAnyType()
    {
        var compute = GpuStats.GetEngineType(Compute);
        var perEngineUsage = new Dictionary<(long Luid, string EngineId, int Type), float>
        {
            [(1, "0", 0)] = 3f,
            [(1, "1", 1)] = 4f,
            [(1, "3", 3)] = 20f,
            [(1, "4", compute)] = 85f,
            [(2, "0", 0)] = 140f,
        };

        var usage = GpuStats.ReduceAdapterUsage(perEngineUsage);
        var engines = GpuStats.ReduceEngineUsage(perEngineUsage);

        // Compute isn't listed, but it's the busiest engine, so it sets the adapter's utilization.
        Assert.AreEqual(85f, usage[1]);
        Assert.AreEqual(100f, usage[2]);
        Assert.HasCount(3, engines[1]);
        Assert.AreEqual(new GpuEngineUsage(3, 20f), engines[1][2]);
    }

    [TestMethod]
    public void AdapterMemoryInstanceNamesHoldTheLuid()
    {
        Assert.IsTrue(GpuStats.TryGetAdapterLuid("luid_0x00000001_0x0001766D_phys_0", out var luid));
        Assert.AreEqual((1L << 32) | 0x0001766D, luid);
        Assert.IsFalse(GpuStats.TryGetAdapterLuid("pid_1_luid_0x00000000_0x0001766D_phys_0", out _));
        Assert.IsFalse(GpuStats.TryGetAdapterLuid("luid", out _));
    }

    [TestMethod]
    public void MemoryReportsTheAdapterSizes()
    {
        using var stats = new GpuStats(new() { [1] = new("GPU", IsSoftware: false, DedicatedVideoMemory: 8, SharedSystemMemory: 16) }, [1]);

        var memory = stats.GetMemory(0);

        Assert.AreEqual(8UL, memory.DedicatedTotal);
        Assert.AreEqual(16UL, memory.SharedTotal);
        Assert.AreEqual(default, stats.GetMemory(1));
        Assert.IsEmpty(stats.GetEngines(0));
    }

    [TestMethod]
    public void EngineHistoryIsEmptyBeforeTheFirstSampleAndForUnknownEngines()
    {
        using var stats = new GpuStats(new() { [1] = new("GPU", IsSoftware: false) }, [1]);

        Assert.IsEmpty(stats.GetEngineHistory(0, 0));
        Assert.IsEmpty(stats.GetEngineHistory(1, 0));
        Assert.IsEmpty(stats.GetEngineHistory(0, GpuStats.EngineTypes.Count));
        Assert.IsEmpty(stats.GetEngineHistory(-1, -1));
    }
}
