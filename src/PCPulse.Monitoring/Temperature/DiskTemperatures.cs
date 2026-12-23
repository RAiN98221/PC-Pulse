using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;
using Windows.Win32.System.Ioctl;

namespace PCPulse.Monitoring;

/// <summary>A disk's temperature and the warning and critical temperatures it reports, in °C (0 where it reports none).</summary>
internal readonly record struct DiskTemperature(float Celsius, float Warning, float Critical);

/// <summary>The result of asking a disk for its temperature.</summary>
internal readonly record struct DiskTemperatureResult(TemperatureAvailability Availability, DiskTemperature Temperature);

internal interface IDiskTemperatureSource
{
    DiskTemperatureResult Read(int diskNumber);
}

/// <summary>
/// Reads a disk's temperature with the storage temperature query
/// (<c>IOCTL_STORAGE_QUERY_PROPERTY</c>, <c>StorageDeviceTemperatureProperty</c>). NVMe drives
/// answer it for any user. SATA drives keep their temperature in SMART data, which only an
/// administrator can read, so for them the query fails.
/// </summary>
internal sealed class DiskTemperatures : IDiskTemperatureSource
{
    // STORAGE_TEMPERATURE_DATA_DESCRIPTOR: Version, Size, CriticalTemperature, WarningTemperature,
    // InfoCount, 2 + 8 reserved bytes, then InfoCount × STORAGE_TEMPERATURE_INFO (16 bytes each:
    // Index, Temperature, ...). Temperatures are whole degrees Celsius.
    private const int HeaderSize = 24;
    private const int InfoSize = 16;
    private const int ErrorAccessDenied = 5;
    private const int ErrorIoDevice = 1117;

    public unsafe DiskTemperatureResult Read(int diskNumber)
    {
        // Querying device properties needs no access rights.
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
            return new(TemperatureAvailability.NotSupported, default);
        }

        var query = new STORAGE_PROPERTY_QUERY
        {
            PropertyId = STORAGE_PROPERTY_ID.StorageDeviceTemperatureProperty,
            QueryType = STORAGE_QUERY_TYPE.PropertyStandardQuery,
        };
        const int BufferSize = 512;
        var buffer = stackalloc byte[BufferSize];
        uint returned;
        if (!PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), PInvoke.IOCTL_STORAGE_QUERY_PROPERTY, &query, (uint)sizeof(STORAGE_PROPERTY_QUERY), buffer, BufferSize, &returned, null))
        {
            return new(GetAvailabilityForError(Marshal.GetLastPInvokeError()), default);
        }

        return Parse(new ReadOnlySpan<byte>(buffer, (int)Math.Min(returned, BufferSize))) is { } temperature
            ? new(TemperatureAvailability.Available, temperature)
            : new(TemperatureAvailability.NotSupported, default);
    }

    /// <summary>
    /// Why a disk didn't answer: a device error or a refusal means its temperature is in SMART data,
    /// which an administrator can read; anything else means the disk has no temperature to give.
    /// </summary>
    internal static TemperatureAvailability GetAvailabilityForError(int error) =>
        error is ErrorIoDevice or ErrorAccessDenied ? TemperatureAvailability.NeedsAdministrator : TemperatureAvailability.NotSupported;

    /// <summary>
    /// Reads the first plausible temperature from a temperature descriptor: for an NVMe drive
    /// that is its composite temperature. Returns null if there is none.
    /// </summary>
    internal static DiskTemperature? Parse(ReadOnlySpan<byte> descriptor)
    {
        if (descriptor.Length < HeaderSize + InfoSize)
        {
            return null;
        }

        var critical = BinaryPrimitives.ReadInt16LittleEndian(descriptor[8..]);
        var warning = BinaryPrimitives.ReadInt16LittleEndian(descriptor[10..]);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(descriptor[12..]);
        for (var i = 0; i < count && HeaderSize + ((i + 1) * InfoSize) <= descriptor.Length; i++)
        {
            var celsius = BinaryPrimitives.ReadInt16LittleEndian(descriptor[(HeaderSize + (i * InfoSize) + 2)..]);
            if (celsius is > 0 and < 150)
            {
                return new DiskTemperature(celsius, Math.Max((short)0, warning), Math.Max((short)0, critical));
            }
        }

        return null;
    }
}
