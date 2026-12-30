using System.Runtime.InteropServices;

namespace PCPulse.Monitoring;

/// <summary>A GPU's temperature and its limit, in °C.</summary>
internal readonly record struct GpuTemperature(float Celsius, float? Critical);

/// <summary>A GPU's fastest fan: its revolutions per minute and its share of full speed in percent, where known.</summary>
internal readonly record struct GpuFan(int Rpm, int? Percent);

internal interface IGpuTemperatureSource : IDisposable
{
    /// <summary>Gets the number of GPUs whose temperature can be read.</summary>
    int Count { get; }

    /// <summary>Reads GPU <paramref name="index"/>, or returns null if the read fails.</summary>
    GpuTemperature? Read(int index);

    /// <summary>Returns the model of GPU <paramref name="index"/>, such as <c>NVIDIA GeForce RTX 3060</c>; empty if unknown.</summary>
    string GetName(int index);

    /// <summary>
    /// Reads the fans of GPU <paramref name="index"/> and returns the fastest, or null if it has
    /// none that can be read. A card often has two or three, and stops some of them while it is cool.
    /// </summary>
    GpuFan? ReadFan(int index);
}

/// <summary>
/// Reads NVIDIA GPU temperatures and fan speeds through NVML, the library that ships with the
/// driver (<c>nvml.dll</c> in System32). It needs no administrator rights. On a PC without an
/// NVIDIA driver the library isn't there and <see cref="Count"/> is 0.
/// </summary>
internal sealed class NvidiaTemperatures : IGpuTemperatureSource
{
    private const int Success = 0;
    private const int SensorGpu = 0;

    // nvmlTemperatureThresholds_t
    private const int ThresholdSlowdown = 1;
    private const int ThresholdGpuMax = 3;

    // nvmlFanSpeedInfo_t is three numbers; its version is its size with a 1 in the top byte.
    private const uint FanSpeedInfoVersion = 12 | (1u << 24);
    private const uint MostFans = 8;

    private readonly nint[] _devices = [];
    private readonly float?[] _limits = [];
    private readonly string[] _names = [];
    private readonly uint[] _fanCounts = [];
    private bool _initialized;
    private bool _readFailureLogged;
    private bool _fanFailureLogged;

    public NvidiaTemperatures()
    {
        try
        {
            if (nvmlInit_v2() != Success)
            {
                return;
            }

            _initialized = true;
            if (nvmlDeviceGetCount_v2(out var count) != Success)
            {
                return;
            }

            var devices = new List<nint>();
            for (uint i = 0; i < count; i++)
            {
                if (nvmlDeviceGetHandleByIndex_v2(i, out var device) == Success)
                {
                    devices.Add(device);
                }
            }

            _devices = [.. devices];
            _limits = [.. _devices.Select(ReadLimit)];
            _names = [.. _devices.Select(ReadName)];
            _fanCounts = [.. _devices.Select(ReadFanCount)];
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            // No NVIDIA driver, or one too old to have these functions.
        }
        catch (Exception ex)
        {
            MonitorLog.Error("Failed to start reading NVIDIA GPU temperatures.", ex);
        }
    }

    public int Count => _devices.Length;

    public GpuTemperature? Read(int index)
    {
        if ((uint)index >= (uint)_devices.Length)
        {
            return null;
        }

        try
        {
            return nvmlDeviceGetTemperature(_devices[index], SensorGpu, out var celsius) == Success && celsius is > 0 and < 200
                ? new GpuTemperature(celsius, _limits[index])
                : null;
        }
        catch (Exception ex)
        {
            if (!_readFailureLogged)
            {
                _readFailureLogged = true;
                MonitorLog.Error("Failed while reading an NVIDIA GPU temperature.", ex);
            }

            return null;
        }
    }

    public string GetName(int index) => (uint)index < (uint)_names.Length ? _names[index] : string.Empty;

    public GpuFan? ReadFan(int index)
    {
        if ((uint)index >= (uint)_fanCounts.Length || _fanCounts[index] == 0)
        {
            return null;
        }

        try
        {
            GpuFan? fastest = null;
            for (uint fan = 0; fan < _fanCounts[index]; fan++)
            {
                var info = new FanSpeedInfo { Version = FanSpeedInfoVersion, Fan = fan };
                if (nvmlDeviceGetFanSpeedRPM(_devices[index], ref info) != Success || info.Speed > FanReading.MaximumRpm)
                {
                    continue;
                }

                // The driver may give a little over 100 for a fan at full speed.
                int? percent = nvmlDeviceGetFanSpeed_v2(_devices[index], fan, out var share) == Success && share <= 200
                    ? (int)Math.Min(share, 100)
                    : null;
                if (fastest is null || info.Speed > fastest.Value.Rpm)
                {
                    fastest = new GpuFan((int)info.Speed, percent);
                }
            }

            return fastest;
        }
        catch (EntryPointNotFoundException)
        {
            // A driver too old to say how fast its fans turn.
            _fanCounts[index] = 0;
            return null;
        }
        catch (Exception ex)
        {
            if (!_fanFailureLogged)
            {
                _fanFailureLogged = true;
                MonitorLog.Error("Failed while reading an NVIDIA GPU's fans.", ex);
            }

            return null;
        }
    }

    public void Dispose()
    {
        if (_initialized)
        {
            _initialized = false;
            try
            {
                _ = nvmlShutdown();
            }
            catch (Exception)
            {
                // Nothing to do if the driver's library fails while closing.
            }
        }
    }

    /// <summary>The GPU's maximum operating temperature, or the temperature at which it slows itself down.</summary>
    private static float? ReadLimit(nint device)
    {
        if (nvmlDeviceGetTemperatureThreshold(device, ThresholdGpuMax, out var max) == Success && max is > 50 and < 150)
        {
            return max;
        }

        return nvmlDeviceGetTemperatureThreshold(device, ThresholdSlowdown, out var slowdown) == Success && slowdown is > 50 and < 150
            ? slowdown
            : null;
    }

    /// <summary>How many fans the card has; 0 for a card without any, or a driver that can't say.</summary>
    private static uint ReadFanCount(nint device)
    {
        try
        {
            return nvmlDeviceGetNumFans(device, out var count) == Success ? Math.Min(count, MostFans) : 0;
        }
        catch (EntryPointNotFoundException)
        {
            return 0;
        }
    }

    private static string ReadName(nint device)
    {
        // NVML_DEVICE_NAME_V2_BUFFER_SIZE is 96.
        var name = new byte[96];
        if (nvmlDeviceGetName(device, name, (uint)name.Length) != Success)
        {
            return string.Empty;
        }

        var length = Array.IndexOf(name, (byte)0);
        return System.Text.Encoding.ASCII.GetString(name, 0, length < 0 ? name.Length : length).Trim();
    }

    // Only ever loaded from System32, where the driver installs it.
    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlInit_v2();

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlShutdown();

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetCount_v2(out uint count);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out nint device);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetTemperature(nint device, int sensorType, out uint celsius);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetTemperatureThreshold(nint device, int thresholdType, out uint celsius);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetName(nint device, [Out] byte[] name, uint length);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetNumFans(nint device, out uint count);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetFanSpeed_v2(nint device, uint fan, out uint percent);

    [DllImport("nvml.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetFanSpeedRPM(nint device, ref FanSpeedInfo info);

    // nvmlFanSpeedInfo_t
    [StructLayout(LayoutKind.Sequential)]
    private struct FanSpeedInfo
    {
        public uint Version;
        public uint Fan;
        public uint Speed;
    }
}
