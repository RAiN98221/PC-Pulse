using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace PCPulse.Monitoring;

/// <summary>
/// The PawnIO driver (pawnio.eu) with one of its modules loaded. PawnIO is a signed kernel
/// driver that only administrators can open and that only runs modules signed by its author;
/// a module offers a few named functions and nothing else. PC Pulse does not install it.
/// </summary>
internal sealed class PawnIoDevice : IDisposable
{
    internal const int FunctionNameLength = 32;

    // PawnIO's device type and its two requests: load a module, run one of its functions.
    private const uint DeviceType = 41394u << 16;
    private const uint LoadBinary = DeviceType | (0x821 << 2);
    private const uint ExecuteFunction = DeviceType | (0x841 << 2);
    private const uint ReadAndWriteData = 3;
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    private readonly SafeFileHandle _handle;

    private PawnIoDevice(SafeFileHandle handle) => _handle = handle;

    /// <summary>Gets the installed PawnIO's version, or null if it isn't installed. Any user can ask.</summary>
    public static Version? InstalledVersion
    {
        get
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                    using var key = machine.OpenSubKey(UninstallKey);
                    if (Version.TryParse(key?.GetValue("DisplayVersion") as string, out var version))
                    {
                        return version;
                    }
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    // Treated as not installed.
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Opens the driver and loads <paramref name="module"/> into it. Null if the driver isn't
    /// installed, this process isn't an administrator, or the driver refuses the module, which
    /// it does to any module its author didn't sign.
    /// </summary>
    public static unsafe PawnIoDevice? Open(ReadOnlySpan<byte> module)
    {
        if (module.IsEmpty)
        {
            return null;
        }

        var handle = PInvoke.CreateFile(
            @"\\?\GLOBALROOT\Device\PawnIO",
            ReadAndWriteData,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            FILE_FLAGS_AND_ATTRIBUTES.FILE_ATTRIBUTE_NORMAL,
            null);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        fixed (byte* bytes = module)
        {
            if (PInvoke.DeviceIoControl((HANDLE)handle.DangerousGetHandle(), LoadBinary, bytes, (uint)module.Length, null, 0, null, null))
            {
                return new(handle);
            }
        }

        handle.Dispose();
        return null;
    }

    /// <summary>Runs one of the module's functions; false if the driver or the module refuses.</summary>
    public unsafe bool TryExecute(string function, ReadOnlySpan<long> input, Span<long> output)
    {
        var request = BuildRequest(function, input);
        uint returned;
        fixed (byte* sent = request)
        fixed (long* received = output)
        {
            return PInvoke.DeviceIoControl((HANDLE)_handle.DangerousGetHandle(), ExecuteFunction, sent, (uint)request.Length, received, (uint)(output.Length * sizeof(long)), &returned, null)
                && returned == output.Length * sizeof(long);
        }
    }

    public void Dispose() => _handle.Dispose();

    /// <summary>A request to run a function: its name in 32 bytes, zero filled, then its arguments.</summary>
    internal static byte[] BuildRequest(string function, ReadOnlySpan<long> input)
    {
        var request = new byte[FunctionNameLength + (input.Length * sizeof(long))];
        Encoding.ASCII.GetBytes(function.AsSpan(0, Math.Min(function.Length, FunctionNameLength - 1)), request);
        MemoryMarshal.AsBytes(input).CopyTo(request.AsSpan(FunctionNameLength));
        return request;
    }
}
