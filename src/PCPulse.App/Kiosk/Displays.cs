using System.Runtime.InteropServices;

namespace PCPulse.Kiosk;

/// <summary>Lists the displays that are part of the desktop right now.</summary>
internal static class Displays
{
    private const uint MonitorInfoPrimary = 0x1;
    private const uint DisplayDeviceActive = 0x1;
    private const uint GetDeviceInterfaceName = 0x1;

    public static IReadOnlyList<DisplayInfo> GetAll()
    {
        var displays = new List<DisplayInfo>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfoEx { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                var bounds = info.Monitor;
                displays.Add(new DisplayInfo(
                    monitor,
                    HardwareIdOf(info.DeviceName),
                    bounds.Left,
                    bounds.Top,
                    bounds.Right - bounds.Left,
                    bounds.Bottom - bounds.Top,
                    (info.Flags & MonitorInfoPrimary) != 0));
            }

            return true;
        }, 0);
        return displays;
    }

    /// <summary>The hardware id of the monitor on a display adapter output such as \\.\DISPLAY9.</summary>
    private static string HardwareIdOf(string adapterDeviceName)
    {
        var first = string.Empty;
        for (uint index = 0; ; index++)
        {
            var device = new DisplayDevice { Size = (uint)Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevices(adapterDeviceName, index, ref device, GetDeviceInterfaceName))
            {
                return first;
            }

            // A cloned output lists several monitors; the active one is the one in use.
            var id = DisplayInfo.ParseHardwareId(device.DeviceId);
            if ((device.StateFlags & DisplayDeviceActive) != 0)
            {
                return id;
            }

            if (first.Length == 0)
            {
                first = id;
            }
        }
    }

    private delegate bool MonitorEnumProc(nint monitor, nint deviceContext, nint clipRect, nint data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clipRect, MonitorEnumProc callback, nint data);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfoEx info);

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice displayDevice, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public uint Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }
}
