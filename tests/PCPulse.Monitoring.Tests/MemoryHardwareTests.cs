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

    [TestMethod]
    public void EachSlotIsListedWithItsModule()
    {
        // As this PC's firmware describes two of its four slots, and an empty one between them.
        var table = Table(
            NamedDevice(16384, 2667, "Controller0-ChannelA-DIMM0", "BANK 0", "ASint Technology", "ASLD4266616G8b193  "),
            NamedDevice(0, 0, "Controller0-ChannelA-DIMM1", "BANK 0", "NO DIMM", "NO DIMM"),
            NamedDevice(16384, 2667, "Controller0-ChannelB-DIMM0", "BANK 1", "Vasekey", "    "),
            EndOfTable());

        var devices = MemoryHardware.ParseDevices(table);

        Assert.AreEqual(3, devices.Count);
        Assert.AreEqual(new MemoryModule("Controller0-ChannelA-DIMM0", 16UL << 30, 2667, "ASint Technology", "ASLD4266616G8b193"), devices[0]);
        Assert.IsTrue(devices[0].IsInstalled);

        // An empty slot keeps its name and nothing else.
        Assert.AreEqual(new MemoryModule("Controller0-ChannelA-DIMM1", 0, 0, string.Empty, string.Empty), devices[1]);
        Assert.IsFalse(devices[1].IsInstalled);
        Assert.AreEqual(new MemoryModule("Controller0-ChannelB-DIMM0", 16UL << 30, 2667, "Vasekey", string.Empty), devices[2]);

        // The same table still counts as before.
        Assert.AreEqual(2, MemoryHardware.Parse(table)!.Value.SlotsUsed);
        Assert.AreEqual(3, MemoryHardware.Parse(table)!.Value.SlotCount);
    }

    [TestMethod]
    public void AModulesSizeIsReadInEveryFormTheFirmwareHas()
    {
        // 32 GB and more does not fit the 16-bit field: 7FFFh points to the extended size, in megabytes.
        var large = NamedDevice(0x7FFF, 4800, "DIMM 1", "P0 CHANNEL A", "Contoso", "X1");
        BitConverter.TryWriteBytes(large.AsSpan(MemoryHardware.ExtendedSizeOffset), 65536u);

        // Bit 15 set: the size is in kilobytes.
        var small = NamedDevice(0x8000 | 512, 0, "U1", string.Empty, string.Empty, string.Empty);
        var unknown = NamedDevice(0xFFFF, 0, "U2", string.Empty, string.Empty, string.Empty);

        var devices = MemoryHardware.ParseDevices(Table(large, small, unknown, EndOfTable()));

        Assert.AreEqual(64UL << 30, devices[0].SizeBytes);
        Assert.AreEqual(512UL << 10, devices[1].SizeBytes);
        Assert.AreEqual(0UL, devices[2].SizeBytes);
        Assert.AreEqual("U2", devices[2].Locator);
    }

    [TestMethod]
    public void DevicesWithoutStringsOrInAShortTableAreStillListed()
    {
        // The older tests' device has no strings at all.
        var devices = MemoryHardware.ParseDevices(Table(MemoryDevice(8192, 0x09, 3200, 0), EndOfTable()));

        Assert.AreEqual(1, devices.Count);
        Assert.AreEqual(new MemoryModule(string.Empty, 8UL << 30, 3200, string.Empty, string.Empty), devices[0]);

        // A string number past the strings there are gives nothing.
        var broken = NamedDevice(8192, 3200, "DIMM 0", string.Empty, string.Empty, string.Empty);
        broken[MemoryHardware.ManufacturerOffset] = 9;
        Assert.AreEqual(string.Empty, MemoryHardware.ParseDevices(Table(broken, EndOfTable()))[0].Manufacturer);

        Assert.AreEqual(0, MemoryHardware.ParseDevices(Table(EndOfTable())).Count);
        Assert.AreEqual(0, MemoryHardware.ParseDevices([]).Count);
        Assert.AreEqual(0, MemoryHardware.ParseDevices([17, 200, 0, 0]).Count);
    }

    private static byte[] Table(params byte[][] structures) => [.. structures.SelectMany(static s => s)];

    // An SMBIOS 2.7 memory device with its strings: the slot's name, its bank, the maker and the part number.
    private static byte[] NamedDevice(ushort size, ushort speed, string locator, string bank, string maker, string part)
    {
        var device = new byte[0x28];
        device[0] = 17;
        device[1] = 0x28;
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.SizeOffset), size);
        device[MemoryHardware.FormFactorOffset] = 0x09;
        device[MemoryHardware.MemoryTypeOffset] = 0x1A;
        BitConverter.TryWriteBytes(device.AsSpan(MemoryHardware.ConfiguredSpeedOffset), speed);

        // Only the strings that are there get a number, in this order.
        var strings = new List<byte>();
        var number = 0;
        foreach (var (offset, text) in new[] { (MemoryHardware.DeviceLocatorOffset, locator), (0x11, bank), (MemoryHardware.ManufacturerOffset, maker), (MemoryHardware.PartNumberOffset, part) })
        {
            if (text.Length > 0)
            {
                device[offset] = (byte)++number;
                strings.AddRange(System.Text.Encoding.ASCII.GetBytes(text));
                strings.Add(0);
            }
        }

        // The strings end with one more zero; a structure without strings ends with two.
        strings.Add(0);
        if (number == 0)
        {
            strings.Add(0);
        }

        return [.. device, .. strings];
    }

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
