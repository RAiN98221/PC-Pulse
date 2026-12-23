namespace PCPulse.Monitoring;

/// <summary>A processor's temperature and the temperature it throttles at, in °C.</summary>
internal readonly record struct CpuTemperature(float Celsius, float Limit);

/// <summary>
/// Reads an Intel processor's package temperature through PawnIO's IntelMSR module. Two
/// registers are read and none is written: the package's thermal status, which gives how far
/// below its limit the processor is, and the temperature target, which gives that limit.
/// </summary>
internal sealed class IntelCpuTemperature : IDisposable
{
    internal const long PackageThermalStatus = 0x1B1;
    internal const long TemperatureTarget = 0x1A2;
    private const string ReadRegister = "ioctl_read_msr";

    private readonly PawnIoDevice _device;

    private IntelCpuTemperature(PawnIoDevice device) => _device = device;

    /// <summary>
    /// Opens the reader with the module at <paramref name="modulePath"/>. Null without the
    /// driver, without administrator rights, without the module, or on a processor that isn't Intel's.
    /// </summary>
    public static IntelCpuTemperature? Open(string modulePath)
    {
        try
        {
            return File.Exists(modulePath) && PawnIoDevice.Open(File.ReadAllBytes(modulePath)) is { } device ? new(device) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public CpuTemperature? Read()
    {
        Span<long> value = stackalloc long[1];
        if (!_device.TryExecute(ReadRegister, [PackageThermalStatus], value))
        {
            return null;
        }

        var status = (ulong)value[0];

        // Without the target the usual limit is assumed, as other monitors do.
        var target = _device.TryExecute(ReadRegister, [TemperatureTarget], value) ? (ulong)value[0] : 0;
        return FromRegisters(status, target);
    }

    public void Dispose() => _device.Dispose();

    /// <summary>
    /// The temperature from the two registers. The status holds a validity flag in bit 31 and,
    /// in bits 16 to 22, how many degrees below the limit the package is; the target holds the
    /// limit in bits 16 to 23.
    /// </summary>
    internal static CpuTemperature? FromRegisters(ulong thermalStatus, ulong temperatureTarget)
    {
        if ((thermalStatus & 0x8000_0000) == 0)
        {
            return null;
        }

        var limit = (int)((temperatureTarget >> 16) & 0xFF);
        if (limit is < 50 or > 130)
        {
            limit = 100;
        }

        var below = (int)((thermalStatus >> 16) & 0x7F);
        return new(limit - below, limit);
    }
}
