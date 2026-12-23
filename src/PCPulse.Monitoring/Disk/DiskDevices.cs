// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Collections.Concurrent;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Ioctl;

namespace PCPulse.Monitoring;

/// <summary>The kind of a physical disk: whether it's solid state, and the name of its bus, such as NVMe.</summary>
public readonly record struct DiskDeviceInfo(bool? IsSolidState, string? BusName)
{
    /// <summary>Gets the disk's model as it names itself, such as <c>Samsung SSD 980 PRO 1TB</c>; empty if unknown.</summary>
    public string Model { get; init; } = string.Empty;

    /// <summary>Gets the disk's size in bytes; 0 if unknown.</summary>
    public ulong SizeBytes { get; init; }
}

/// <summary>Reads what kind of disk a physical disk is, as Task Manager shows it, such as SSD (NVMe), with its model and size.</summary>
public static class DiskDevices
{
    private static readonly ConcurrentDictionary<int, DiskDeviceInfo> Cache = new();

    /// <summary>Returns the kind of disk <paramref name="diskNumber"/>. It's read once, since it doesn't change.</summary>
    public static DiskDeviceInfo Get(int diskNumber) => Cache.GetOrAdd(diskNumber, Read);

    /// <summary>Forgets what was read: a disk was plugged in or out, and a number may now be another disk's.</summary>
    public static void Forget() => Cache.Clear();

    /// <summary>Returns the name of a bus type, such as NVMe, or null for buses Task Manager doesn't name.</summary>
    internal static string? GetBusName(STORAGE_BUS_TYPE busType) => busType switch
    {
        STORAGE_BUS_TYPE.BusTypeNvme => "NVMe",
        STORAGE_BUS_TYPE.BusTypeSata => "SATA",
        STORAGE_BUS_TYPE.BusTypeAta => "ATA",
        STORAGE_BUS_TYPE.BusTypeUsb => "USB",
        STORAGE_BUS_TYPE.BusTypeSas => "SAS",
        STORAGE_BUS_TYPE.BusTypeScsi => "SCSI",
        STORAGE_BUS_TYPE.BusTypeSd or STORAGE_BUS_TYPE.BusTypeMmc => "SD",
        STORAGE_BUS_TYPE.BusTypeUfs => "UFS",
        STORAGE_BUS_TYPE.BusTypeRAID => "RAID",
        _ => null,
    };

    private static unsafe DiskDeviceInfo Read(int diskNumber)
    {
        // Querying device properties needs no access rights, so this works without elevation.
        using var handle = PInvoke.CreateFile(
            $@"\\.\PhysicalDrive{diskNumber}",
            0,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);
        if (handle.IsInvalid)
        {
            return new(null, null);
        }

        // The SafeFileHandle keeps the handle open while the queries use it.
        var device = (HANDLE)handle.DangerousGetHandle();
        var query = new STORAGE_PROPERTY_QUERY
        {
            PropertyId = STORAGE_PROPERTY_ID.StorageDeviceSeekPenaltyProperty,
            QueryType = STORAGE_QUERY_TYPE.PropertyStandardQuery,
        };

        bool? isSolidState = null;
        DEVICE_SEEK_PENALTY_DESCRIPTOR seekPenalty = default;
        uint returned;
        if (PInvoke.DeviceIoControl(device, PInvoke.IOCTL_STORAGE_QUERY_PROPERTY, &query, (uint)sizeof(STORAGE_PROPERTY_QUERY), &seekPenalty, (uint)sizeof(DEVICE_SEEK_PENALTY_DESCRIPTOR), &returned, null))
        {
            // Disks without seek penalty, such as SSDs, don't need to move a head.
            isSolidState = !seekPenalty.IncursSeekPenalty;
        }

        // The descriptor ends with variable-length strings; the fixed part holds the bus type.
        query.PropertyId = STORAGE_PROPERTY_ID.StorageDeviceProperty;
        var buffer = stackalloc byte[1024];
        var busType = STORAGE_BUS_TYPE.BusTypeUnknown;
        var model = string.Empty;
        if (PInvoke.DeviceIoControl(device, PInvoke.IOCTL_STORAGE_QUERY_PROPERTY, &query, (uint)sizeof(STORAGE_PROPERTY_QUERY), buffer, 1024, &returned, null)
            && returned >= sizeof(STORAGE_DEVICE_DESCRIPTOR) - 1)
        {
            var descriptor = (STORAGE_DEVICE_DESCRIPTOR*)buffer;
            busType = descriptor->BusType;
            var data = new ReadOnlySpan<byte>(buffer, (int)Math.Min(returned, 1024));
            model = GetModel(ReadText(data, descriptor->VendorIdOffset), ReadText(data, descriptor->ProductIdOffset));
        }

        // Asking for the geometry needs no access rights either; the size follows the geometry.
        ulong size = 0;
        DISK_GEOMETRY_EX geometry = default;
        if (PInvoke.DeviceIoControl(device, PInvoke.IOCTL_DISK_GET_DRIVE_GEOMETRY_EX, null, 0, &geometry, (uint)sizeof(DISK_GEOMETRY_EX), &returned, null)
            && geometry.DiskSize > 0)
        {
            size = (ulong)geometry.DiskSize;
        }

        return new(isSolidState, GetBusName(busType)) { Model = model, SizeBytes = size };
    }

    /// <summary>
    /// The text at <paramref name="offset"/> in a device descriptor: single-byte characters up
    /// to a zero byte. An offset of 0 means the device doesn't give that text.
    /// </summary>
    internal static string ReadText(ReadOnlySpan<byte> descriptor, uint offset)
    {
        if (offset == 0 || offset >= descriptor.Length)
        {
            return string.Empty;
        }

        var text = descriptor[(int)offset..];
        var end = text.IndexOf((byte)0);
        return System.Text.Encoding.ASCII.GetString(end < 0 ? text : text[..end]).Trim();
    }

    /// <summary>
    /// A disk's model from its vendor and product texts. Many disks leave the vendor empty or
    /// repeat it in the product, and NVMe disks give their bus as the vendor.
    /// </summary>
    internal static string GetModel(string vendor, string product)
    {
        vendor = string.Join(' ', vendor.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        product = string.Join(' ', product.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return vendor.Length == 0
            || vendor.Equals("NVMe", StringComparison.OrdinalIgnoreCase)
            || vendor.Equals("ATA", StringComparison.OrdinalIgnoreCase)
            || product.StartsWith(vendor, StringComparison.OrdinalIgnoreCase)
            ? product
            : product.Length == 0 ? vendor : vendor + " " + product;
    }
}
