// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Win32;

namespace PCPulse.Monitoring;

/// <summary>Physical memory and commit, composed the way Task Manager shows them.</summary>
public sealed class MemoryStats : PerformanceCounterSourceBase, IDisposable
{
    private readonly PerformanceCounter? _memCommitted;
    private readonly PerformanceCounter? _memCommittedLimit;
    private readonly PerformanceCounter? _memPoolPaged;
    private readonly PerformanceCounter? _memPoolNonPaged;
    private readonly PerformanceCounter? _memModified;
    private readonly PerformanceCounter? _memStandbyCore;
    private readonly PerformanceCounter? _memStandbyNormal;
    private readonly PerformanceCounter? _memStandbyReserve;
    private readonly PerformanceCounter? _memFree;
    private bool _memoryCounterReadFailureLogged;

    public MemoryStats()
    {
        _memCommitted = CreatePerformanceCounter("Memory", "Committed Bytes");
        _memCommittedLimit = CreatePerformanceCounter("Memory", "Commit Limit");
        _memPoolPaged = CreatePerformanceCounter("Memory", "Pool Paged Bytes");
        _memPoolNonPaged = CreatePerformanceCounter("Memory", "Pool Nonpaged Bytes");
        _memModified = CreatePerformanceCounter("Memory", "Modified Page List Bytes");
        _memStandbyCore = CreatePerformanceCounter("Memory", "Standby Cache Core Bytes");
        _memStandbyNormal = CreatePerformanceCounter("Memory", "Standby Cache Normal Priority Bytes");
        _memStandbyReserve = CreatePerformanceCounter("Memory", "Standby Cache Reserve Bytes");
        _memFree = CreatePerformanceCounter("Memory", "Free & Zero Page List Bytes");
    }

    /// <summary>Gets the share of physical memory in use, from 0 to 1.</summary>
    public float Usage { get; private set; }

    /// <summary>Gets the usable physical memory in bytes.</summary>
    public ulong Total { get; private set; }

    /// <summary>Gets the physical memory in use in bytes: everything that isn't available.</summary>
    public ulong Used { get; private set; }

    public ulong Available => Total - Used;

    public ulong Committed { get; private set; }

    public ulong CommitLimit { get; private set; }

    public ulong PagedPool { get; private set; }

    public ulong NonPagedPool { get; private set; }

    /// <summary>Gets the memory that holds data waiting to be written to disk before reuse.</summary>
    public ulong Modified { get; private set; }

    /// <summary>Gets cached memory that's available for immediate reuse.</summary>
    public ulong Standby { get; private set; }

    /// <summary>Gets memory that holds no data.</summary>
    public ulong Free { get; private set; }

    /// <summary>
    /// Gets cached memory as Task Manager counts it: standby and modified memory. The
    /// <c>Memory\Cache Bytes</c> counter is the system working set, which is much smaller.
    /// </summary>
    public ulong Cached => Standby + Modified;

    /// <summary>
    /// Gets memory in use by processes, drivers, and the operating system, excluding modified
    /// pages. In use, modified, standby, and free add up to the total, as in Task Manager.
    /// </summary>
    public ulong InUse => Used > Modified ? Used - Modified : Used;

    /// <summary>Gets the usage history in percent, one value per sample.</summary>
    public SampleHistory History { get; } = new();

    /// <summary>Forgets the samples so far, for when sampling starts again after a pause.</summary>
    public void ClearHistory() => History.Clear();

    public void GetData()
    {
        Windows.Win32.System.SystemInformation.MEMORYSTATUSEX memStatus = default;
        memStatus.dwLength = (uint)Marshal.SizeOf<Windows.Win32.System.SystemInformation.MEMORYSTATUSEX>();
        if (PInvoke.GlobalMemoryStatusEx(ref memStatus) && memStatus.ullTotalPhys > 0)
        {
            Total = memStatus.ullTotalPhys;
            Used = Total - memStatus.ullAvailPhys;
            Usage = (float)Used / Total;
            History.Add(Usage * 100);
        }

        try
        {
            Committed = (ulong)(_memCommitted?.NextValue() ?? 0);
            CommitLimit = (ulong)(_memCommittedLimit?.NextValue() ?? 0);
            PagedPool = (ulong)(_memPoolPaged?.NextValue() ?? 0);
            NonPagedPool = (ulong)(_memPoolNonPaged?.NextValue() ?? 0);
            Modified = (ulong)(_memModified?.NextValue() ?? 0);
            Standby = (ulong)((_memStandbyCore?.NextValue() ?? 0)
                + (_memStandbyNormal?.NextValue() ?? 0)
                + (_memStandbyReserve?.NextValue() ?? 0));
            Free = (ulong)(_memFree?.NextValue() ?? 0);
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _memoryCounterReadFailureLogged, "Failed while reading memory performance counters.", ex);
        }
    }

    public void Dispose()
    {
        _memCommitted?.Dispose();
        _memCommittedLimit?.Dispose();
        _memPoolPaged?.Dispose();
        _memPoolNonPaged?.Dispose();
        _memModified?.Dispose();
        _memStandbyCore?.Dispose();
        _memStandbyNormal?.Dispose();
        _memStandbyReserve?.Dispose();
        _memFree?.Dispose();
    }
}
