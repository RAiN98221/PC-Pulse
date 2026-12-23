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
/// administrator can read, so for them the query fails. When it does, the SMART data is asked
/// for directly: that works when PC Pulse runs as administrator, and needs no driver. It is
/// asked for with an ATA pass-through command first, and with the older SMART request where
/// that fails: some SATA drivers (Intel's, on the PC this was written on) refuse the older one.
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

    // SMART_RCV_DRIVE_DATA, and what it takes and gives: SENDCMDINPARAMS (the buffer size, the
    // ATA registers at 4, the drive number at 12) and SENDCMDOUTPARAMS (a 16 byte header, then
    // the 512 bytes the drive answered with).
    private const uint SmartReceiveDriveData = 0x0007C088;
    private const uint ReadAndWrite = 0xC0000000;
    internal const int SmartCommandSize = 32;
    internal const int SmartHeaderSize = 16;
    internal const int SmartDataSize = 512;

    // IOCTL_ATA_PASS_THROUGH with an ATA_PASS_THROUGH_EX (48 bytes on x64): its length, flags
    // at 2, the timeout at 12, and at 40 the eight task file registers, sent and returned.
    private const uint AtaPassThrough = 0x0004D02C;
    internal const int AtaPassThroughSize = 48;
    private const int TaskFileOffset = 40;
    private const byte CheckPowerMode = 0xE5;

    // The same request with data coming back: the 512 bytes follow the structure.
    internal const int SmartPassThroughSize = AtaPassThroughSize + SmartDataSize;
    private const ushort DriveMustBeReady = 1;
    private const ushort DataComesBack = 2;

    // The attribute table in the drive's answer: 30 entries of 12 bytes after a 2 byte revision.
    // An entry is its id, 2 bytes of flags, the value, the worst value, then 6 raw bytes.
    private const int AttributeTableOffset = 2;
    private const int AttributeSize = 12;
    private const int AttributeCount = 30;
    private const int AttributeRawOffset = 5;
    private const byte TemperatureAttribute = 194;
    private const byte AirflowTemperatureAttribute = 190;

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
            var availability = GetAvailabilityForError(Marshal.GetLastPInvokeError());
            return availability == TemperatureAvailability.NeedsAdministrator ? ReadSmart(diskNumber) : new(availability, default);
        }

        return Parse(new ReadOnlySpan<byte>(buffer, (int)Math.Min(returned, BufferSize))) is { } temperature
            ? new(TemperatureAvailability.Available, temperature)
            : new(TemperatureAvailability.NotSupported, default);
    }

    /// <summary>
    /// Fills in the command that asks an ATA drive for its SMART attributes: SMART (B0h) with
    /// the READ DATA feature (D0h) and the signature C24Fh in the cylinder registers.
    /// </summary>
    internal static void WriteSmartCommand(Span<byte> command, int diskNumber)
    {
        command.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(command, SmartDataSize);
        command[4] = 0xD0;  // features: read the attributes
        command[5] = 1;     // sector count
        command[6] = 1;     // sector number
        command[7] = 0x4F;  // cylinder low
        command[8] = 0xC2;  // cylinder high
        command[9] = 0xA0;  // drive and head
        command[10] = 0xB0; // command: SMART
        command[12] = (byte)diskNumber;
    }

    /// <summary>
    /// Reads the temperature from a drive's SMART attributes: attribute 194, or 190 on drives
    /// that only have that one. The lowest raw byte is the temperature in whole °C; the bytes
    /// above it hold the drive's lowest and highest, which are not used. Null if there is none.
    /// </summary>
    internal static float? ParseSmart(ReadOnlySpan<byte> data)
    {
        float? airflow = null;
        for (var i = 0; i < AttributeCount; i++)
        {
            var offset = AttributeTableOffset + (i * AttributeSize);
            if (offset + AttributeSize > data.Length)
            {
                break;
            }

            var id = data[offset];
            var celsius = data[offset + AttributeRawOffset];
            if (celsius is 0 or >= 150)
            {
                continue;
            }

            if (id == TemperatureAttribute)
            {
                return celsius;
            }

            if (id == AirflowTemperatureAttribute)
            {
                airflow ??= celsius;
            }
        }

        return airflow;
    }

    /// <summary>
    /// Fills in the ATA pass-through request for a drive's SMART attributes: the same SMART READ
    /// DATA command as <see cref="WriteSmartCommand"/>, with room for its 512 bytes after it.
    /// </summary>
    internal static void WriteSmartPassThrough(Span<byte> request)
    {
        request.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(request, AtaPassThroughSize);
        BinaryPrimitives.WriteUInt16LittleEndian(request[2..], DriveMustBeReady | DataComesBack);
        BinaryPrimitives.WriteUInt32LittleEndian(request[8..], SmartDataSize);
        BinaryPrimitives.WriteUInt32LittleEndian(request[12..], 3); // seconds to wait
        BinaryPrimitives.WriteUInt64LittleEndian(request[24..], AtaPassThroughSize); // where the data goes
        request[TaskFileOffset] = 0xD0;     // features: read the attributes
        request[TaskFileOffset + 1] = 1;    // sector count
        request[TaskFileOffset + 2] = 1;    // sector number
        request[TaskFileOffset + 3] = 0x4F; // cylinder low
        request[TaskFileOffset + 4] = 0xC2; // cylinder high
        request[TaskFileOffset + 5] = 0xA0; // drive and head
        request[TaskFileOffset + 6] = 0xB0; // command: SMART
    }

    /// <summary>
    /// Reads the temperature from the answer to <see cref="WriteSmartPassThrough"/>. Null if the
    /// answer is cut short, the drive reported an error (bit 0 of its status register), or its
    /// attributes hold no temperature.
    /// </summary>
    internal static float? ParseSmartPassThrough(ReadOnlySpan<byte> answer) =>
        answer.Length >= SmartPassThroughSize && (answer[TaskFileOffset + 6] & 1) == 0
            ? ParseSmart(answer.Slice(AtaPassThroughSize, SmartDataSize))
            : null;

    /// <summary>Fills in the command that asks an ATA drive whether it is spun down (CHECK POWER MODE, E5h).</summary>
    internal static void WritePowerModeCommand(Span<byte> command)
    {
        command.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(command, AtaPassThroughSize);
        BinaryPrimitives.WriteUInt16LittleEndian(command[2..], 1); // the drive must be ready
        BinaryPrimitives.WriteUInt32LittleEndian(command[12..], 3); // seconds to wait
        command[TaskFileOffset + 6] = CheckPowerMode;
    }

    /// <summary>
    /// Whether the drive answered that it is in standby: its sector count register is 0 then,
    /// 80h when idle and FFh when active.
    /// </summary>
    internal static bool IsStandby(ReadOnlySpan<byte> answer) =>
        answer.Length >= AtaPassThroughSize && answer[TaskFileOffset + 1] == 0;

    // Asks the drive itself. Opening a disk for this is what only an administrator may do.
    private static unsafe DiskTemperatureResult ReadSmart(int diskNumber)
    {
        using var handle = PInvoke.CreateFile(
            $@"\\.\PhysicalDrive{diskNumber}",
            ReadAndWrite,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);
        if (handle.IsInvalid)
        {
            return new(GetAvailabilityForError(Marshal.GetLastPInvokeError()), default);
        }

        // A hard drive that Windows has spun down is left alone: reading it could wake it.
        var power = stackalloc byte[AtaPassThroughSize];
        WritePowerModeCommand(new Span<byte>(power, AtaPassThroughSize));
        uint powerReturned;
        if (PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), AtaPassThrough, power, AtaPassThroughSize, power, AtaPassThroughSize, &powerReturned, null)
            && IsStandby(new ReadOnlySpan<byte>(power, (int)Math.Min(powerReturned, AtaPassThroughSize))))
        {
            return new(TemperatureAvailability.NotSupported, default);
        }

        var request = stackalloc byte[SmartPassThroughSize];
        WriteSmartPassThrough(new Span<byte>(request, SmartPassThroughSize));
        uint requestReturned;
        if (PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), AtaPassThrough, request, SmartPassThroughSize, request, SmartPassThroughSize, &requestReturned, null)
            && ParseSmartPassThrough(new ReadOnlySpan<byte>(request, (int)Math.Min(requestReturned, SmartPassThroughSize))) is { } direct)
        {
            return new(TemperatureAvailability.Available, new DiskTemperature(direct, 0, 0));
        }

        // The older way, for a driver that has no pass-through.
        var command = stackalloc byte[SmartCommandSize];
        WriteSmartCommand(new Span<byte>(command, SmartCommandSize), diskNumber);
        const int AnswerSize = SmartHeaderSize + SmartDataSize;
        var answer = stackalloc byte[AnswerSize];
        uint returned;
        if (!PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), SmartReceiveDriveData, command, SmartCommandSize, answer, AnswerSize, &returned, null)
            || returned <= SmartHeaderSize)
        {
            // The drive, or the adapter it sits behind, doesn't speak SMART.
            return new(TemperatureAvailability.NotSupported, default);
        }

        var data = new ReadOnlySpan<byte>(answer + SmartHeaderSize, (int)Math.Min(returned, AnswerSize) - SmartHeaderSize);
        return ParseSmart(data) is { } celsius
            ? new(TemperatureAvailability.Available, new DiskTemperature(celsius, 0, 0))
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
