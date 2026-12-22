// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;

namespace PCPulse.Monitoring;

/// <summary>Creates performance counters without throwing, logging the ones that can't be created.</summary>
public abstract class PerformanceCounterSourceBase
{
    private protected static PerformanceCounter? CreatePerformanceCounter(string categoryName, string counterName, string instanceName = "", bool readOnly = true, bool logFailure = true)
    {
        try
        {
            return new PerformanceCounter(categoryName, counterName, instanceName, readOnly);
        }
        catch (Exception ex)
        {
            if (logFailure)
            {
                var suffix = string.IsNullOrEmpty(instanceName) ? string.Empty : $@"\{instanceName}";
                MonitorLog.Error($@"Failed to initialize performance counter '{categoryName}\{counterName}{suffix}'.", ex);
            }

            return null;
        }
    }

    private protected static PerformanceCounterCategory? CreatePerformanceCounterCategory(string categoryName, bool logFailure = true)
    {
        try
        {
            if (!PerformanceCounterCategory.Exists(categoryName))
            {
                if (logFailure)
                {
                    MonitorLog.Error($"Performance counter category '{categoryName}' does not exist on this system.");
                }

                return null;
            }

            return new PerformanceCounterCategory(categoryName);
        }
        catch (Exception ex)
        {
            if (logFailure)
            {
                MonitorLog.Error($"Failed to initialize performance counter category '{categoryName}'.", ex);
            }

            return null;
        }
    }

    private protected static void LogFailureOnce(ref bool hasLoggedFailure, string message, Exception ex)
    {
        if (!hasLoggedFailure)
        {
            hasLoggedFailure = true;
            MonitorLog.Error(message, ex);
        }
    }
}
