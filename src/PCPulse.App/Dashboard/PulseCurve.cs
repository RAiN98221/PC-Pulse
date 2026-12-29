namespace PCPulse.Dashboard;

/// <summary>
/// A fade that repeats: from <see cref="From"/> to <see cref="To"/> and back in
/// <see cref="Milliseconds"/>, slow at both ends and fast between them, each way.
/// </summary>
internal readonly record struct PulseCurve(double Milliseconds, double From, double To)
{
    /// <summary>How many times a second something that fades is redrawn.</summary>
    public const int StepsPerSecond = 12;

    /// <summary>Gets the opacity at a time counted from the start of a fade.</summary>
    public double At(double milliseconds)
    {
        var phase = (((milliseconds % Milliseconds) + Milliseconds) % Milliseconds) / Milliseconds;
        var there = (1 - Math.Cos(2 * Math.PI * phase)) / 2;
        return Math.Round(From + ((To - From) * there), 3);
    }
}
