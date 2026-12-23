using System.Runtime.InteropServices;

namespace PCPulse.Kiosk;

/// <summary>
/// The names monitors give themselves, such as <c>HJ070NA</c>, by hardware id. Windows' older
/// display functions only say "Generic PnP Monitor"; these come from the display configuration.
/// </summary>
internal static class DisplayNames
{
    private const uint OnlyActivePaths = 2;
    private const uint GetTargetName = 2;

    /// <summary>Reads the names of the monitors in use. Empty if Windows won't tell.</summary>
    public static IReadOnlyDictionary<string, string> GetAll()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (GetDisplayConfigBufferSizes(OnlyActivePaths, out var pathCount, out var modeCount) != 0)
            {
                return names;
            }

            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];
            if (QueryDisplayConfig(OnlyActivePaths, ref pathCount, paths, ref modeCount, modes, 0) != 0)
            {
                return names;
            }

            for (var i = 0; i < pathCount && i < paths.Length; i++)
            {
                var request = new TargetDeviceName
                {
                    Type = GetTargetName,
                    Size = (uint)Marshal.SizeOf<TargetDeviceName>(),
                    AdapterId = paths[i].TargetAdapterId,
                    Id = paths[i].TargetId,
                };
                if (DisplayConfigGetDeviceInfo(ref request) != 0)
                {
                    continue;
                }

                var id = DisplayInfo.ParseHardwareId(request.MonitorDevicePath ?? string.Empty);
                var name = request.MonitorFriendlyDeviceName?.Trim();
                if (id.Length > 0 && !string.IsNullOrEmpty(name))
                {
                    names.TryAdd(id, name);
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or ArgumentException)
        {
            // The list then shows hardware ids, which is what the names are an improvement on.
        }

        return names;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [In, Out] PathInfo[] paths, ref uint modeCount, [In, Out] ModeInfo[] modes, nint currentTopology);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName request);

    // DISPLAYCONFIG_PATH_INFO: the source (20 bytes), the target (48) and flags. Packed, as the
    // adapter ids are pairs of 32-bit numbers and so aren't aligned as a 64-bit one would be.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PathInfo
    {
        public long SourceAdapterId;
        public uint SourceId;
        public uint SourceModeIndex;
        public uint SourceStatus;
        public long TargetAdapterId;
        public uint TargetId;
        public uint TargetModeIndex;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public uint RefreshNumerator;
        public uint RefreshDenominator;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint TargetStatus;
        public uint Flags;
    }

    // DISPLAYCONFIG_MODE_INFO, which isn't read here: only its size matters.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct ModeInfo
    {
        public uint InfoType;
    }

    // DISPLAYCONFIG_TARGET_DEVICE_NAME, with its header's fields first.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    private struct TargetDeviceName
    {
        public uint Type;
        public uint Size;
        public long AdapterId;
        public uint Id;
        public uint NameFlags;
        public uint OutputTechnology;
        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string MonitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string MonitorDevicePath;
    }
}
