using System.Runtime.InteropServices;

namespace PCPulse.Monitoring;

/// <summary>
/// The fans of a Lenovo desktop PC, asked from the PC's own firmware through the interface
/// Lenovo puts in Windows for its own programs: the WMI class <c>LENOVO_GAMEZONE_DATA</c>.
/// Windows lets only an administrator use it, so this runs in the sensor reader. It needs no
/// driver of PC Pulse's. Of the interface's methods only two are ever called, and both only
/// read: the list of fans and one fan's speed. A PC without the interface has no
/// <see cref="LenovoFans"/>.
/// <para>
/// What is known of the interface was found on a Legion T5 26IOB6, as Lenovo publishes no
/// description of it: the list of fans is a number whose lowest bit stands for fan 1, and fan 1
/// is the processor's, which speeds up and slows down with the processor's load. That PC's
/// list, 0x91, has two more bits set; no other fan up to number 10 answered with a speed.
/// </para>
/// </summary>
internal sealed class LenovoFans : IDisposable
{
    /// <summary>The method that gives the list of fans; it takes nothing.</summary>
    internal const uint GetFanList = 18;

    /// <summary>The method that gives one fan's revolutions per minute; it takes the fan's index.</summary>
    internal const uint GetFanSpeed = 19;

    /// <summary>The index of the processor's fan.</summary>
    internal const uint CpuFan = 1;

    // WMIGUID_QUERY and WMIGUID_EXECUTE.
    private const uint Query = 0x0001;
    private const uint Execute = 0x0010;

    private const uint Success = 0;
    private const uint AccessDenied = 5;
    private const uint InsufficientBuffer = 122;

    // Where a WNODE_ALL_DATA keeps how many instances it lists and where their names' offsets are.
    private const int InstanceCountOffset = 52;
    private const int NameOffsetsOffset = 56;
    private const int MostNameBytes = 512;

    // LENOVO_GAMEZONE_DATA as Lenovo's desktops have it.
    private static readonly Guid Interface = new("887B54F3-DDDC-4B2C-8B88-68A26A8835D0");

    private readonly nint _block;
    private readonly string _instance;
    private readonly bool _hasCpuFan;

    private LenovoFans(nint block, string instance)
    {
        _block = block;
        _instance = instance;

        // Asked once: the fans a PC has don't change while it runs.
        _hasCpuFan = ListsCpuFan(ReadFanList());
    }

    /// <summary>
    /// Gets whether this PC has the interface. Any user can ask: Windows answers a user who may
    /// not use it with "access denied", and with "not found" where there is no such interface.
    /// </summary>
    public static bool IsPresent
    {
        get
        {
            try
            {
                var guid = Interface;
                var result = WmiOpenBlock(ref guid, Query, out var block);
                if (result == Success)
                {
                    _ = WmiCloseBlock(block);
                }

                return result is Success or AccessDenied;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                return false;
            }
        }
    }

    /// <summary>Opens the interface. Null on a PC that hasn't got it, and for anyone but an administrator.</summary>
    public static LenovoFans? Open()
    {
        try
        {
            var guid = Interface;
            if (WmiOpenBlock(ref guid, Query | Execute, out var block) != Success)
            {
                return null;
            }

            if (ReadInstanceName(block) is { } instance)
            {
                return new LenovoFans(block, instance);
            }

            _ = WmiCloseBlock(block);
            return null;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Asks for the list of fans as the firmware gives it, or null if it doesn't answer.</summary>
    public uint? ReadFanList() => Call(GetFanList, null);

    /// <summary>Asks for the speed of the fan with this index, as the firmware gives it, or null if it doesn't answer.</summary>
    public uint? ReadFanSpeed(uint index) => Call(GetFanSpeed, index);

    /// <summary>
    /// The CPU fan's revolutions per minute; 0 for a fan that stands still. Null where the
    /// firmware lists no such fan, doesn't answer, or gives a number no fan turns at.
    /// </summary>
    public int? ReadCpuFan() =>
        _hasCpuFan && ReadFanSpeed(CpuFan) is { } rpm && rpm <= FanReading.MaximumRpm ? (int)rpm : null;

    /// <summary>Whether a list of fans, as the firmware gives it, has the processor's fan in it.</summary>
    internal static bool ListsCpuFan(uint? fanList) => fanList is { } list && (list & 1) != 0;

    public void Dispose() => _ = WmiCloseBlock(_block);

    /// <summary>
    /// The name of the first instance in what <c>WmiQueryAllData</c> gives: a count of bytes
    /// and that many bytes of UTF-16. Null where the data doesn't hold one.
    /// </summary>
    internal static string? InstanceName(ReadOnlySpan<byte> allData)
    {
        if (allData.Length < NameOffsetsOffset + 4
            || BitConverter.ToUInt32(allData[InstanceCountOffset..]) == 0)
        {
            return null;
        }

        var offsets = BitConverter.ToUInt32(allData[NameOffsetsOffset..]);
        if (offsets == 0 || offsets > allData.Length - 4)
        {
            return null;
        }

        var name = BitConverter.ToUInt32(allData[(int)offsets..]);
        if (name == 0 || name > allData.Length - 2)
        {
            return null;
        }

        var bytes = BitConverter.ToUInt16(allData[(int)name..]);
        if (bytes is 0 or > MostNameBytes || bytes % 2 != 0 || name + 2 + bytes > allData.Length)
        {
            return null;
        }

        var text = MemoryMarshal.Cast<byte, char>(allData.Slice((int)name + 2, bytes)).ToString().TrimEnd('\0');
        return text.Length > 0 ? text : null;
    }

    private static string? ReadInstanceName(nint block)
    {
        uint size = 0;
        if (WmiQueryAllDataW(block, ref size, null) != InsufficientBuffer || size is 0 or > 65536)
        {
            return null;
        }

        var data = new byte[size];
        return WmiQueryAllDataW(block, ref size, data) == Success && size <= data.Length
            ? InstanceName(data.AsSpan(0, (int)size))
            : null;
    }

    // Every method here takes one number or nothing, and gives one number.
    private uint? Call(uint method, uint? argument)
    {
        var input = argument is { } value ? BitConverter.GetBytes(value) : null;
        var output = new byte[16];
        var size = (uint)output.Length;
        return WmiExecuteMethodW(_block, _instance, method, (uint)(input?.Length ?? 0), input, ref size, output) == Success && size >= 4
            ? BitConverter.ToUInt32(output)
            : null;
    }

    // Windows' own WMI functions, only ever loaded from System32.
    [DllImport("advapi32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WmiOpenBlock(ref Guid guid, uint desiredAccess, out nint block);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WmiCloseBlock(nint block);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WmiQueryAllDataW(nint block, ref uint bufferSize, [Out] byte[]? buffer);

    [DllImport("advapi32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint WmiExecuteMethodW(nint block, string instanceName, uint methodId, uint inputSize, byte[]? input, ref uint outputSize, [Out] byte[] output);
}
