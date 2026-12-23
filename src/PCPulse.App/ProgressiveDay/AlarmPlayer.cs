using System.Runtime.InteropServices;

namespace PCPulse.ProgressiveDay;

/// <summary>Plays an alarm's sound, once, as the Progressive Day extension does.</summary>
internal static class AlarmPlayer
{
    private const uint Async = 0x0001;
    private const uint NoDefault = 0x0002;
    private const uint FileName = 0x0002_0000;

    /// <summary>
    /// Starts the sound and returns at once. A sound that can't be played is noted in app.log
    /// and the alarm still shows; nothing else is played in its place.
    /// </summary>
    public static bool Play(AlarmSound sound)
    {
        var path = AlarmSounds.PathOf(sound, AppContext.BaseDirectory);
        try
        {
            if (File.Exists(path) && PlaySound(path, 0, FileName | Async | NoDefault))
            {
                return true;
            }

            CrashLog.Note($"The alarm sound {path} couldn't be played.", null);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            CrashLog.Note("Windows' sound player is missing.", ex);
        }

        return false;
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string? sound, nint module, uint flags);
}
