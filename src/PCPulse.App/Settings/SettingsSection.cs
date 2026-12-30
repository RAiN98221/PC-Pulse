namespace PCPulse.Settings;

/// <summary>A section of the settings, each a page of its own.</summary>
public enum SettingsSection
{
    Schedule,
    Alarms,
    Clocks,
    Appearance,
    Dashboard,
    Temperatures,
}

public static class SettingsSections
{
    /// <summary>Reads a section's name as the command line gives it, in any case; null if it names none.</summary>
    public static SettingsSection? Parse(string? name) =>
        Enum.TryParse<SettingsSection>(name, ignoreCase: true, out var section) && Enum.IsDefined(section) && !int.TryParse(name, out _)
            ? section
            : null;
}
