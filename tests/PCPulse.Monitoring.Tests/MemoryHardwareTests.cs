// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class MemoryHardwareTests
{
    [TestMethod]
    public void CountsSlotsAndReadsTheConfiguredSpeed()
    {
        var table = Table(
            MemoryDevice(sizeMegabytes: 16384, formFactor: 0x0D, ratedSpeed: 5600, configuredSpeed: 5200),
            MemoryDevice(sizeMegabytes: 0, formFactor: 0x0D, ratedSpeed: 0, configuredSpeed: 0),
            MemoryDevice(sizeMegabytes: 16384, formFactor: 0x0D, ratedSpeed: 5600, configuredSpeed: 5200),
            EndOfTable());

        var modules = MemoryHardware.Parse(table);

        Assert.IsNotNull(modules);
        Assert.AreEqual(2, modules.Value.SlotsUsed);
        Assert.AreEqual(3, modules.Value.SlotCount);
        Assert.AreEqual(5200u, modules.Value.SpeedMegaTransfers);
        Assert.AreEqual((byte)0x0D, modules.Value.FormFactor);
    }

    [TestMethod]
    public void ReadsTheMemoryTypeOfTheModules()
    {
        // The empty slot in front has no type worth reading.
        var empty = MemoryDevice(0, 0x09, 0, 0);
        empty[MemoryHardware.MemoryTypeOffset] = 0x02;
        var modules = MemoryHardware.Parse(Table(empty, MemoryDevice(16384, 0x09, 4800, 4800), EndOfTable()));

        Assert.AreEqual((byte)0x22, modules!.Value.MemoryType);
        Assert.AreEqual("DDR5", MemoryHardware.GetMemoryTypeName(0x22));
        Assert.AreEqual("DDR4", MemoryHardware.GetMemoryTypeName(0x1A));
        Assert.AreEqual("LPDDR5", MemoryHardware.GetMemoryTypeName(0x23));
        Assert.IsNull(MemoryHardware.GetMemoryTypeName(0x02), "'Unknown' isn't shown.");
    }

    [TestMethod]
    public void FallsBackToTheRatedSpeed()
    {
        var modules = MemoryHardware.Parse(Table(MemoryDevice(8192, 0x09, ratedSpeed: 3200, configuredSpeed: 0), EndOfTable()));

        Assert.IsNotNull(modules);
        Assert.AreEqual(3200u, modules.Value.SpeedMegaTransfers);
    }

    [TestMethod]
    public void ReadsTheExtendedSpeedWhenTheWordFieldOverflows()
    {
        // SMBIOS 3.3 adds 32-bit speeds; 0xFFFF in the 16-bit field points to them.
        var device = new byte[0x5C + 2];
        device[0] = 17;
        device[1] = 0x5C;
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.SizeOffset), (ushort)16384);
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.ConfiguredSpeedOffset), (ushort)0xFFFF);
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.ExtendedConfiguredSpeedOffset), 70000u);

        var modules = MemoryHardware.Parse(Table(device, EndOfTable()));

        Assert.IsNotNull(modules);
        Assert.AreEqual(70000u, modules.Value.SpeedMegaTransfers);
    }

    [TestMethod]
    public void SkipsOtherStructuresAndTheirStrings()
    {
        var other = new List<byte> { 0, 4, 0, 0 };
        other.AddRange("Contoso\0BIOS 1.0\0\0"u8.ToArray());

        var modules = MemoryHardware.Parse(Table(other.ToArray(), MemoryDevice(8192, 0x0B, 6400, 6400), EndOfTable()));

        Assert.IsNotNull(modules);
        Assert.AreEqual(1, modules.Value.SlotCount);
        Assert.AreEqual((byte)0x0B, modules.Value.FormFactor);
    }

    [TestMethod]
    public void TablesWithoutMemoryDevicesHaveNoModules()
    {
        Assert.IsNull(MemoryHardware.Parse(Table(EndOfTable())));
        Assert.IsNull(MemoryHardware.Parse([]));
        Assert.IsNull(MemoryHardware.Parse([17, 200, 0, 0]));
    }

    [TestMethod]
    public void CommonFormFactorsHaveNames()
    {
        Assert.AreEqual("SODIMM", MemoryHardware.GetFormFactorName(0x0D));
        Assert.AreEqual("DIMM", MemoryHardware.GetFormFactorName(0x09));
        Assert.AreEqual("Row of chips", MemoryHardware.GetFormFactorName(0x0B));
        Assert.IsNull(MemoryHardware.GetFormFactorName(0x02));
    }

    private static byte[] Table(params byte[][] structures) => [.. structures.SelectMany(static s => s)];

    // An SMBIOS 2.7 memory device (type 17, 0x28 bytes) with no strings.
    private static byte[] MemoryDevice(ushort sizeMegabytes, byte formFactor, ushort ratedSpeed, ushort configuredSpeed)
    {
        var device = new byte[0x28 + 2];
        device[0] = 17;
        device[1] = 0x28;
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.SizeOffset), sizeMegabytes);
        device[MemoryHardware.FormFactorOffset] = formFactor;
        device[MemoryHardware.MemoryTypeOffset] = 0x22;
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.SpeedOffset), ratedSpeed);
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.ConfiguredSpeedOffset), configuredSpeed);
        return device;
    }

    private static byte[] EndOfTable() => [127, 4, 0, 0, 0, 0];
}
