using System.Runtime.InteropServices;

namespace PCPulse.Monitoring;

/// <summary>A GPU's temperature and its limit, in °C.</summary>
internal readonly record struct GpuTemperature(float Celsius, float? Critical);

internal interface IGpuTemperatureSource : IDisposable
{
    /// <summary>Gets the number of GPUs whose temperature can be read.</summary>
    int Count { get; }

    /// <summary>Reads GPU <paramref name="index"/>, or returns null if the read fails.</summary>
    GpuTemperature? Read(int index);

    /// <summary>Returns the model of GPU <paramref name="index"/>, such as <c>NVIDIA GeForce RTX 3060</c>; empty if unknown.</summary>
    string GetName(int index);
}

/// <summary>
/// Reads NVIDIA GPU temperatures through NVML, the library that ships with the driver
/// (<c>nvml.dll</c> in System32). It needs no administrator rights. On a PC without an NVIDIA
/// driver the library isn't there and <see cref="Count"/> is 0.
/// </summary>
internal sealed class NvidiaTemperatures : IGpuTemperatureSource
{
    private const int Success = 0;
    private const int SensorGpu = 0;

    // nvmlTemperatureThresholds_t
    private const int ThresholdSlowdown = 1;
    private const int ThresholdGpuMax = 3;

    private readonly nint[] _devices = [];
    private readonly float?[] _limits = [];
    private readonly string[] _names = [];
    private bool _initialized;
    private bool _readFailureLogged;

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
}
