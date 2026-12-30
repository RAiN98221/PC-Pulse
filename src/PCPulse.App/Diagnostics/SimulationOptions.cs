using System.Globalization;
using PCPulse.Monitoring;

namespace PCPulse.Diagnostics;

/// <summary>
/// Readings changed on purpose, to see how the dashboard shows what is hard to arrange:
/// <c>--add-degrees &lt;n&gt;</c> adds n °C to every temperature that is read, for a hot PC
/// without heating one, <c>--add-mbps &lt;n&gt;</c> adds n Mbps to what the network receives,
/// for a full connection without filling one, <c>--clock-time &lt;yyyy-MM-ddTHH:mm:ss&gt;</c> starts the Progressive
/// Day clock at that local time, for any part of a day or a shift, <c>--mute</c> lets alarms
/// ring without their sound, <c>--mouse-on &lt;name&gt;</c> shows the button with that name
/// as it looks with the mouse on it, for a picture of it, and <c>--drag-clock &lt;from&gt;-&lt;to&gt;</c>
/// drags the world clock in one place to another without a hand on the mouse: it is picked up,
/// held over its new place for three seconds and let go. The same place twice, as in <c>2-2</c>,
/// presses that clock and lets it go where it is. <c>--focus-on &lt;name&gt;</c> moves the keyboard to
/// the button with that name, for a key sent to the window. <c>--cpu-fan &lt;rpm&gt;</c> and
/// <c>--gpu-fan &lt;rpm&gt;[,&lt;percent&gt;]</c> show a fan at that speed, for a fan that can't be read
/// without administrator rights or a speed that is hard to arrange.
/// </summary>
/// <param name="AddDegrees">The degrees added to every temperature.</param>
/// <param name="ClockTime">The local time the clock starts at, from where it runs on; none for the real time.</param>
/// <param name="Mute">Whether alarms ring without their sound.</param>
/// <param name="MouseOn">The name of the button shown as with the mouse on it; none for none.</param>
public sealed record SimulationOptions(float AddDegrees, DateTime? ClockTime = null, bool Mute = false, string? MouseOn = null)
{
    public const float MaximumDegrees = 150;
    public const float MaximumMbps = 10_000;

    // A megabit per second in bytes per second, which is what the rates are kept in.
    private const float BytesPerMbps = 125_000;

    /// <summary>Gets the megabits per second added to what the network receives; 0 for none.</summary>
    public float AddMbps { get; init; }

    /// <summary>Gets the world clock that is dragged and the place it is dragged to, both counted from 0; none for none.</summary>
    public (int From, int To)? DragClock { get; init; }

    /// <summary>Gets the name of the button the keyboard is moved to; none for none.</summary>
    public string? FocusOn { get; init; }

    /// <summary>Gets the speed the CPU's fan is shown at; none for the one that is read.</summary>
    public FanReading? CpuFan { get; init; }

    /// <summary>Gets the speed every GPU's fan is shown at; none for the one that is read.</summary>
    public FanReading? GpuFan { get; init; }

    public static readonly SimulationOptions None = new(0);

    private static readonly string[] ClockTimeFormats = ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm"];

    public static SimulationOptions Parse(IReadOnlyList<string> args)
    {
        float? addDegrees = null;
        DateTime? clockTime = null;
        string? mouseOn = null;
        float? addMbps = null;
        (int From, int To)? dragClock = null;
        string? focusOn = null;
        FanReading? cpuFan = null, gpuFan = null;
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (cpuFan is null && args[i].Equals("--cpu-fan", StringComparison.OrdinalIgnoreCase))
            {
                cpuFan = ParseFan(args[i + 1]);
            }

            if (gpuFan is null && args[i].Equals("--gpu-fan", StringComparison.OrdinalIgnoreCase))
            {
                gpuFan = ParseFan(args[i + 1]);
            }

            if (focusOn is null && args[i].Equals("--focus-on", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                focusOn = args[i + 1].Trim();
            }

            if (dragClock is null && args[i].Equals("--drag-clock", StringComparison.OrdinalIgnoreCase))
            {
                dragClock = ParseDrag(args[i + 1]);
            }

            if (addMbps is null
                && args[i].Equals("--add-mbps", StringComparison.OrdinalIgnoreCase)
                && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var mbps)
                && float.IsFinite(mbps))
            {
                addMbps = Math.Clamp(mbps, 0, MaximumMbps);
            }

            if (addDegrees is null
                && args[i].Equals("--add-degrees", StringComparison.OrdinalIgnoreCase)
                && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees)
                && float.IsFinite(degrees))
            {
                addDegrees = Math.Clamp(degrees, -MaximumDegrees, MaximumDegrees);
            }
            else if (clockTime is null
                && args[i].Equals("--clock-time", StringComparison.OrdinalIgnoreCase)
                && DateTime.TryParseExact(args[i + 1], ClockTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                clockTime = time;
            }
            else if (mouseOn is null
                && args[i].Equals("--mouse-on", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(args[i + 1]))
            {
                mouseOn = args[i + 1].Trim();
            }
        }

        var mute = args.Any(static arg => arg.Equals("--mute", StringComparison.OrdinalIgnoreCase));
        return addDegrees is null && clockTime is null && !mute && mouseOn is null && (addMbps ?? 0) == 0 && dragClock is null && focusOn is null && cpuFan is null && gpuFan is null
            ? None
            : new(addDegrees ?? 0, clockTime, mute, mouseOn) { AddMbps = addMbps ?? 0, DragClock = dragClock, FocusOn = focusOn, CpuFan = cpuFan, GpuFan = gpuFan };
    }

    // Revolutions per minute, and after a comma the share of full speed in percent: "2950,92".
    private static FanReading? ParseFan(string text)
    {
        var parts = text.Split(',');
        if (parts.Length is < 1 or > 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var rpm)
            || rpm > FanReading.MaximumRpm)
        {
            return null;
        }

        if (parts.Length == 1)
        {
            return FanReading.Of(rpm);
        }

        return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var percent) && percent <= 100
            ? FanReading.Of(rpm, percent)
            : null;
    }

    // Two places as they are counted on screen, from 1: "3-1" is the third clock to the first place.
    // The same place twice is a press that goes nowhere.
    private static (int From, int To)? ParseDrag(string text)
    {
        var places = text.Split('-');
        return places.Length == 2
            && int.TryParse(places[0], NumberStyles.None, CultureInfo.InvariantCulture, out var from)
            && int.TryParse(places[1], NumberStyles.None, CultureInfo.InvariantCulture, out var to)
            && from is >= 1 and <= 4 && to is >= 1 and <= 4
                ? (from - 1, to - 1)
                : null;
    }

    /// <summary>
    /// How far the simulated clock is from the real one, in milliseconds: what to add to the real
    /// time. <paramref name="simulated"/> is <see cref="ClockTime"/> as an instant.
    /// </summary>
    public static long ClockOffset(long? simulated, long realNow) => simulated is { } time ? time - realNow : 0;

    /// <summary>Returns a receive rate in bytes per second as the dashboard is to show it.</summary>
    public float Faster(float received) => AddMbps == 0 ? received : received + (AddMbps * BytesPerMbps);

    /// <summary>Returns the receive rates of the last minute as the dashboard is to show them.</summary>
    public float[] Faster(float[] received)
    {
        if (AddMbps == 0)
        {
            return received;
        }

        var faster = new float[received.Length];
        for (var i = 0; i < faster.Length; i++)
        {
            faster[i] = received[i] + (AddMbps * BytesPerMbps);
        }

        return faster;
    }

    /// <summary>Returns the sensors as the dashboard is to show them.</summary>
    public IReadOnlyList<TemperatureSensor> Apply(IReadOnlyList<TemperatureSensor> sensors) =>
        AddDegrees == 0 && CpuFan is null && GpuFan is null ? sensors : sensors.Select(Warmer).ToArray();

    private TemperatureSensor Warmer(TemperatureSensor sensor)
    {
        var warmer = new TemperatureSensor(sensor.Kind, sensor.Index, sensor.Name, sensor.Limits, sensor.Availability, sensor.Celsius + AddDegrees)
        {
            Device = sensor.Device,
            IsHardDisk = sensor.IsHardDisk,
            ReportsLimits = sensor.ReportsLimits,
            Fan = sensor.Kind switch
            {
                TemperatureSensorKind.Cpu => CpuFan ?? sensor.Fan,
                TemperatureSensorKind.Gpu => GpuFan ?? sensor.Fan,
                _ => sensor.Fan,
            },
        };
        foreach (var celsius in sensor.History.Snapshot())
        {
            warmer.History.Add(celsius + AddDegrees);
        }

        return warmer;
    }
}
