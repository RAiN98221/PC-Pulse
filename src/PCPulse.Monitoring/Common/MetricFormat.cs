// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Globalization;

namespace PCPulse.Monitoring;

/// <summary>The unit used to show network and disk transfer rates.</summary>
public enum SpeedUnit
{
    /// <summary>Bits per second (Kbps, Mbps, Gbps), SI decimal prefixes.</summary>
    BitsPerSecond,

    /// <summary>Bytes per second (KB/s, MB/s, GB/s), SI decimal prefixes.</summary>
    BytesPerSecond,

    /// <summary>Bytes per second (KiB/s, MiB/s, GiB/s), IEC binary prefixes.</summary>
    BinaryBytesPerSecond,
}

/// <summary>Formats values the way Task Manager shows them.</summary>
public static class MetricFormat
{
    private static readonly string[] BitsUnits = ["Kbps", "Mbps", "Gbps"];
    private static readonly string[] BytesUnits = ["KB/s", "MB/s", "GB/s"];
    private static readonly string[] BinaryBytesUnits = ["KiB/s", "MiB/s", "GiB/s"];
    private static readonly string[] SizeUnits = ["B", "KB", "MB", "GB", "TB", "PB"];

    /// <summary>
    /// Formats a rate in bytes per second, starting at the kilo unit: one decimal below 100,
    /// none from 100 up, such as <c>99.9 Kbps</c>, <c>100 Kbps</c>, <c>1.0 Mbps</c>.
    /// </summary>
    public static string FormatRate(float bytesPerSecond, SpeedUnit unit)
    {
        var (multiplier, step, units) = GetUnits(unit);
        var value = bytesPerSecond * multiplier / step;
        var index = 0;
        while (index < units.Length - 1 && value >= step)
        {
            value /= step;
            index++;
        }

        return string.Format(CultureInfo.InvariantCulture, value < 100 ? "{0:0.0} {1}" : "{0:0} {1}", value, units[index]);
    }

    /// <summary>
    /// Picks one unit for a whole rate chart, so its axis reads naturally. Divide bytes per
    /// second by <c>Divisor</c> to get the unit.
    /// </summary>
    public static (float Divisor, string Unit) GetRateScale(SpeedUnit speedUnit, float maxBytesPerSecond)
    {
        var (multiplier, step, units) = GetUnits(speedUnit);
        var value = maxBytesPerSecond * multiplier / step;
        var divisor = step;
        var index = 0;
        while (index < units.Length - 1 && value >= step)
        {
            value /= step;
            divisor *= step;
            index++;
        }

        return (divisor / multiplier, units[index]);
    }

    /// <summary>
    /// Returns the top of a percentage sparkline: the highest value rounded up to the next 10%,
    /// and at least 10%, so activity fills the chart while idle noise stays flat.
    /// </summary>
    public static double GetSparklineMax(double max) => Math.Clamp(Math.Ceiling(max / 10) * 10, 10, 100);

    /// <summary>Formats a size in binary units, the way File Explorer does, such as <c>15.8 GB</c>.</summary>
    public static string FormatBytes(ulong bytes)
    {
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < SizeUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        // As every other figure on the pages: with a point, whatever the PC's region.
        return string.Format(CultureInfo.InvariantCulture, value >= 100 || unit == 0 ? "{0:0} {1}" : "{0:0.#} {1}", value, SizeUnits[unit]);
    }

    /// <summary>Formats an uptime as Task Manager does: days, hours, minutes, seconds, such as <c>3:04:05:06</c>.</summary>
    public static string FormatUptime(TimeSpan uptime) =>
        string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}:{3:00}", (int)uptime.TotalDays, uptime.Hours, uptime.Minutes, uptime.Seconds);

    private static (float Multiplier, float Step, string[] Units) GetUnits(SpeedUnit unit) => unit switch
    {
        SpeedUnit.BytesPerSecond => (1f, 1000f, BytesUnits),
        SpeedUnit.BinaryBytesPerSecond => (1f, 1024f, BinaryBytesUnits),
        _ => (8f, 1000f, BitsUnits),
    };
}
