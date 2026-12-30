namespace PCPulse.Monitoring;

/// <summary>Whether a device's fan can be read, and if not, why.</summary>
public enum FanAvailability
{
    /// <summary>The device has no fan PC Pulse can read; nothing is shown for it.</summary>
    None,

    Available,

    /// <summary>Reading it needs PC Pulse to run as administrator.</summary>
    NeedsAdministrator,
}

/// <summary>The speed of the fan that cools a device, beside the temperature it answers to.</summary>
/// <param name="Rpm">Revolutions per minute; 0 for a fan that stands still, as a GPU's does while it is cool.</param>
/// <param name="Percent">The share of the fan's full speed, 0 to 100, where its source knows it.</param>
public readonly record struct FanReading(FanAvailability Availability, int Rpm, int? Percent = null)
{
    /// <summary>The fastest a fan is taken to turn; a reading past it is no reading.</summary>
    public const int MaximumRpm = 99_999;

    public static readonly FanReading None;

    public static readonly FanReading NeedsAdministrator = new(FanAvailability.NeedsAdministrator, 0);

    public bool IsAvailable => Availability == FanAvailability.Available;

    /// <summary>A fan that was read. A share of full speed that can't be one is left out.</summary>
    public static FanReading Of(int rpm, int? percent = null) =>
        new(FanAvailability.Available, Math.Clamp(rpm, 0, MaximumRpm), percent is >= 0 and <= 100 ? percent : null);
}
