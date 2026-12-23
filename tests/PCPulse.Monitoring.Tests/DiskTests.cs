// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class DiskTests
{
    [TestMethod]
    [DataRow(100f, 0f)]
    [DataRow(75f, 25f)]
    [DataRow(2.5f, 97.5f)]
    [DataRow(0f, 100f)]
    public void ActiveTimeIsTheTimeTheDiskWasNotIdle(float idlePercent, float expected)
    {
        Assert.AreEqual(expected, DiskStats.GetActiveTimePercent(idlePercent, hasPreviousSample: true), 0.001f);
    }

    [TestMethod]
    public void ActiveTimeStaysBetweenZeroAndOneHundred()
    {
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(104.2f, hasPreviousSample: true));
        Assert.AreEqual(100f, DiskStats.GetActiveTimePercent(-3f, hasPreviousSample: true));
    }

    [TestMethod]
    public void ActiveTimeIsZeroWhenTheReadingIsNotANumber()
    {
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(float.NaN, hasPreviousSample: true));
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(float.PositiveInfinity, hasPreviousSample: true));
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(float.NegativeInfinity, hasPreviousSample: true));
    }

    [TestMethod]
    public void FirstReadingIsNotShownAsBusy()
    {
        // NextValue() returns 0 before the counter has a previous sample.
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(0f, hasPreviousSample: false));
        Assert.AreEqual(0f, DiskStats.GetActiveTimePercent(40f, hasPreviousSample: false));
    }

    [TestMethod]
    public void ADiskIsFoundByADriveLetterItHolds()
    {
        string[] disks = ["0 D: E: F:", "1 C:", "2"];

        Assert.AreEqual(1, DiskStats.FindDiskIndex(disks, "C:"));
        Assert.AreEqual(1, DiskStats.FindDiskIndex(disks, @"c:\"));
        Assert.AreEqual(0, DiskStats.FindDiskIndex(disks, "E:"));
        Assert.AreEqual(-1, DiskStats.FindDiskIndex(disks, "Z:"));
        Assert.AreEqual(-1, DiskStats.FindDiskIndex(disks, "C"));
        Assert.AreEqual(-1, DiskStats.FindDiskIndex(disks, string.Empty));
        Assert.AreEqual(-1, DiskStats.FindDiskIndex([], "C:"));
    }

    [TestMethod]
    public void DisksAreOrderedByNumber()
    {
        string[] names = ["10 E:", "2 D:", "0 C:", "unnumbered", "1"];

        Array.Sort(names, DiskStats.CompareInstanceNames);

        CollectionAssert.AreEqual(new[] { "0 C:", "1", "2 D:", "10 E:", "unnumbered" }, names);
    }

    [TestMethod]
    public void InstanceNamesBecomeTaskManagerNames()
    {
        Assert.AreEqual("Disk 0 (C: Z:)", DiskVolumes.GetDisplayName("0 C: z:"));
        Assert.AreEqual("Disk 3", DiskVolumes.GetDisplayName("3"));
        Assert.AreEqual("odd", DiskVolumes.GetDisplayName("odd"));
        CollectionAssert.AreEqual(new[] { "C:", "Z:" }, DiskVolumes.GetDriveLetters("0 C: Z: junk").ToArray());
    }

    [TestMethod]
    public void DiskTypesAreDescribedAsInTaskManager()
    {
        Assert.AreEqual("SSD (NVMe)", DiskVolumes.GetTypeText(new(true, "NVMe")));
        Assert.AreEqual("HDD", DiskVolumes.GetTypeText(new(false, null)));
        Assert.AreEqual("USB", DiskVolumes.GetTypeText(new(null, "USB")));
        Assert.IsNull(DiskVolumes.GetTypeText(new(null, null)));
    }

    [TestMethod]
    public void FullVolumesAskForAttention()
    {
        Assert.AreEqual(CapacityLevel.Normal, DiskVolumes.GetCapacityLevel(84.9));
        Assert.AreEqual(CapacityLevel.Warning, DiskVolumes.GetCapacityLevel(85));
        Assert.AreEqual(CapacityLevel.Attention, DiskVolumes.GetCapacityLevel(95));
    }

    [TestMethod]
    public void IndexesWrapAround()
    {
        using var stats = new DiskStats();
        if (stats.Count == 0)
        {
            Assert.Inconclusive("This machine has no PhysicalDisk counters.");
        }

        Assert.AreEqual(stats.Count - 1, stats.GetPrevDiskIndex(0));
        Assert.AreEqual(0, stats.GetNextDiskIndex(stats.Count - 1));
        Assert.AreEqual(string.Empty, stats.GetInstanceName(stats.Count));
    }
}
