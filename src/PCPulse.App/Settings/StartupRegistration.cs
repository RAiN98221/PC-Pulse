using Microsoft.Win32;

namespace PCPulse.Settings;

/// <summary>
/// Starting PC Pulse when the user signs in to Windows: a value under the user's own Run key,
/// which needs no administrator rights. Windows keeps a second value when the user turns the
/// entry off in Task Manager or Settings (Startup apps); that is respected when reading and
/// cleared when the user turns starting on again here.
/// </summary>
public sealed class StartupRegistration(string runKeyPath, string approvedKeyPath, string valueName, string executablePath)
{
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string ValueName = "PCPulse";

    /// <summary>The registration of the copy of PC Pulse that is running.</summary>
    public static StartupRegistration ForThisApp() =>
        new(RunKeyPath, ApprovedKeyPath, ValueName, Environment.ProcessPath ?? string.Empty);

    /// <summary>
    /// The registration of this copy, or with <c>--startup-key &lt;key&gt;</c> one kept under that key of
    /// the user's registry instead of Windows' own: for trying the switch out without changing what
    /// starts with Windows.
    /// </summary>
    public static StartupRegistration FromArguments(string[] args)
    {
        var at = Array.FindIndex(args, static arg => arg.Equals("--startup-key", StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 1 < args.Length && args[at + 1].Trim('\\') is { Length: > 0 } key
            ? new(key + @"\Run", key + @"\StartupApproved", ValueName, Environment.ProcessPath ?? string.Empty)
            : ForThisApp();
    }

    /// <summary>The command Windows runs: the program's path in quotes, as paths can hold spaces.</summary>
    public string Command => $"\"{executablePath}\"";

    /// <summary>
    /// Gets whether this copy of PC Pulse starts with Windows. A registration that points at
    /// another copy (the program was moved) counts as off, so turning it on repairs it.
    /// </summary>
    public bool IsEnabled
    {
        get
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(runKeyPath);
                if (run?.GetValue(valueName) is not string command
                    || !string.Equals(command.Trim().Trim('"'), executablePath, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                // Windows marks an entry the user turned off with an odd first byte.
                using var approved = Registry.CurrentUser.OpenSubKey(approvedKeyPath);
                return approved?.GetValue(valueName) is not byte[] { Length: > 0 } state || (state[0] & 1) == 0;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                return false;
            }
        }
    }

    /// <summary>Turns starting with Windows on or off. Returns false if the registry couldn't be written.</summary>
    public bool Set(bool enabled)
    {
        if (enabled && executablePath.Length == 0)
        {
            return false;
        }

        try
        {
            using (var approved = Registry.CurrentUser.OpenSubKey(approvedKeyPath, writable: true))
            {
                approved?.DeleteValue(valueName, throwOnMissingValue: false);
            }

            if (enabled)
            {
                using var run = Registry.CurrentUser.CreateSubKey(runKeyPath, writable: true);
                run.SetValue(valueName, Command, RegistryValueKind.String);
            }
            else
            {
                using var run = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
                run?.DeleteValue(valueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
