// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using Windows.Win32;
using Windows.Win32.System.Power;

namespace PCPulse.Monitoring;

/// <summary>Battery charge and power source, from GetSystemPowerStatus and the aggregate battery report.</summary>
public sealed class BatteryStats
{
    // GetSystemPowerStatus returns 255 (0xFF) for percent and time when unknown.
    private const byte BatteryPercentUnknown = 255;
    private const uint BatteryLifeTimeUnknown = 0xFFFFFFFF;

    // BatteryFlag bits.
    private const byte BatteryFlagCharging = 0x08;
    private const byte BatteryFlagNoBattery = 0x80;
    private const byte BatteryFlagUnknown = 0xFF;

    public bool HasBattery { get; private set; }

    public bool IsCharging { get; private set; }

    public bool IsOnAcPower { get; private set; }

    /// <summary>Gets the charge level from 0 to 1, or -1 when unknown.</summary>
    public float ChargePercent { get; private set; } = -1f;

    /// <summary>Gets the estimated seconds of battery life remaining, or -1 when unknown, charging, or on AC.</summary>
    public int SecondsRemaining { get; private set; } = -1;

    /// <summary>Gets the charge rate: positive while charging, negative while discharging.</summary>
    public int? ChargeRateMilliwatts { get; private set; }

    public int? DesignCapacityMilliwattHours { get; private set; }

    public int? FullChargeCapacityMilliwattHours { get; private set; }

    public void GetData()
    {
        if (!PInvoke.GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
        {
            HasBattery = false;
            IsCharging = false;
            IsOnAcPower = false;
            ChargePercent = -1f;
            SecondsRemaining = -1;
            return;
        }

        HasBattery = status.BatteryFlag != BatteryFlagUnknown && (status.BatteryFlag & BatteryFlagNoBattery) == 0;
        IsCharging = HasBattery && (status.BatteryFlag & BatteryFlagCharging) != 0;
        IsOnAcPower = status.ACLineStatus == 1;

        ChargePercent = status.BatteryLifePercent != BatteryPercentUnknown
            ? status.BatteryLifePercent / 100f
            : -1f;

        SecondsRemaining = status.BatteryLifeTime != BatteryLifeTimeUnknown
            ? (int)status.BatteryLifeTime
            : -1;

        if (HasBattery)
        {
            ReadReport();
        }
    }

    /// <summary>Reads rates and capacities from the aggregate battery report.</summary>
    private void ReadReport()
    {
        try
        {
            var report = global::Windows.Devices.Power.Battery.AggregateBattery.GetReport();
            ChargeRateMilliwatts = report.ChargeRateInMilliwatts;
            DesignCapacityMilliwattHours = report.DesignCapacityInMilliwattHours;
            FullChargeCapacityMilliwattHours = report.FullChargeCapacityInMilliwattHours;
        }
        catch (Exception)
        {
            ChargeRateMilliwatts = null;
            DesignCapacityMilliwattHours = null;
            FullChargeCapacityMilliwattHours = null;
        }
    }
}
