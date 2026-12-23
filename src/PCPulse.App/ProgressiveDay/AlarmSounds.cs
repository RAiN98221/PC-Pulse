namespace PCPulse.ProgressiveDay;

/// <summary>A sound an alarm can ring with.</summary>
/// <param name="Id">The name the settings keep it by.</param>
/// <param name="Name">The name it is offered by.</param>
/// <param name="File">Its file in the app's <c>Assets\Sounds</c> folder.</param>
public sealed record AlarmSound(string Id, string Name, string File);

/// <summary>The alarm sounds, the same four as the Progressive Day extension's.</summary>
public static class AlarmSounds
{
    public const string DefaultId = "classic";

    public static IReadOnlyList<AlarmSound> All { get; } = new AlarmSound[]
    {
        new(DefaultId, "Classic Beep", "alarm-beep.wav"),
        new("chime", "Soft Chime", "alarm-chime.wav"),
        new("double", "Double Beep", "alarm-double.wav"),
        new("ping", "Bright Ping", "alarm-ping.wav"),
    };

    /// <summary>The sound the settings name, or the default for a name that is none of them.</summary>
    public static AlarmSound Find(string? id) =>
        All.FirstOrDefault(sound => string.Equals(sound.Id, id?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? All[0];

    /// <summary>Where a sound's file is, given the folder the app runs from.</summary>
    public static string PathOf(AlarmSound sound, string appFolder) => Path.Combine(appFolder, "Assets", "Sounds", sound.File);
}
