// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;

namespace PCPulse.Monitoring;

/// <summary>A physical disk's latest sample.</summary>
public sealed class DiskUsage
{
    /// <summary>Gets the active time, the share of time the disk was busy, from 0 to 1.</summary>
    public float ActiveTime { get; internal set; }

    /// <summary>Gets the read rate in bytes per second.</summary>
    public float Read { get; internal set; }

    /// <summary>Gets the write rate in bytes per second.</summary>
    public float Written { get; internal set; }

    /// <summary>Gets the average time each transfer took, in seconds.</summary>
    public float ResponseTime { get; internal set; }
}

/// <summary>Active time (percent) and read and write rates (bytes per second), one value per sample.</summary>
public sealed record DiskHistory(SampleHistory ActiveTime, SampleHistory Read, SampleHistory Write);

/// <summary>Per physical disk activity, from the PhysicalDisk performance counters.</summary>
public sealed class DiskStats : PerformanceCounterSourceBase, IDisposable
{
    private static readonly DiskHistory EmptyHistory = new(new SampleHistory(), new SampleHistory(), new SampleHistory());

    // In discovery order; the order defines the disk index. Disks are found once, at creation.
    private readonly List<Disk> _disks = [];
    private bool _diskCounterReadFailureLogged;

    private sealed record Disk(
        string InstanceName,
        PerformanceCounter BytesRead,
        PerformanceCounter BytesWritten,
        PerformanceCounter IdleTime,
        PerformanceCounter? ResponseTime,
        DiskUsage Usage,
        DiskHistory History)
    {
        // Whether % Idle Time has a previous sample, so NextValue() returns a real value.
        public bool IdleTimeSampled { get; set; }
    }

    public DiskStats()
    {
        try
        {
            var category = CreatePerformanceCounterCategory("PhysicalDisk");
            if (category is null)
            {
                return;
            }

            var instanceNames = category.GetInstanceNames();
            Array.Sort(instanceNames, CompareInstanceNames);
            foreach (var instanceName in instanceNames)
            {
                if (string.Equals(instanceName, "_Total", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var bytesRead = CreatePerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", instanceName, logFailure: false);
                var bytesWritten = CreatePerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", instanceName, logFailure: false);

                // Active time is 100 minus idle time, as in Task Manager. % Disk Time is the average
                // queue length, so it overstates a disk that serves requests in parallel.
                var idleTime = CreatePerformanceCounter("PhysicalDisk", "% Idle Time", instanceName, logFailure: false);
                if (bytesRead is null || bytesWritten is null || idleTime is null)
                {
                    bytesRead?.Dispose();
                    bytesWritten?.Dispose();
                    idleTime?.Dispose();
                    continue;
                }

                // Optional: Task Manager's average response time.
                var responseTime = CreatePerformanceCounter("PhysicalDisk", "Avg. Disk sec/Transfer", instanceName, logFailure: false);
                _disks.Add(new Disk(
                    instanceName,
                    bytesRead,
                    bytesWritten,
                    idleTime,
                    responseTime,
                    new DiskUsage(),
                    new DiskHistory(new SampleHistory(), new SampleHistory(), new SampleHistory())));
            }
        }
        catch (Exception ex)
        {
            MonitorLog.Error("Failed to initialize disk performance counters.", ex);
        }
    }

    /// <summary>Gets the number of physical disks.</summary>
    public int Count => _disks.Count;

    /// <summary>
    /// Lists the physical disks Windows has now, by their counter names such as <c>0 C: D:</c>, in
    /// a fixed order. Null if they can't be listed.
    /// </summary>
    public static string[]? ReadInstanceNames()
    {
        try
        {
            if (!PerformanceCounterCategory.Exists("PhysicalDisk"))
            {
                return [];
            }

            var names = new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames()
                .Where(static name => !string.Equals(name, "_Total", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            Array.Sort(names, CompareInstanceNames);
            return names;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Forgets the samples so far, for when sampling starts again after a pause.</summary>
    public void ClearHistory()
    {
        foreach (var disk in _disks)
        {
            disk.History.ActiveTime.Clear();
            disk.History.Read.Clear();
            disk.History.Write.Clear();
        }
    }

    public void GetData()
    {
        foreach (var disk in _disks)
        {
            try
            {
                var read = disk.BytesRead.NextValue();
                var written = disk.BytesWritten.NextValue();
                var idlePercent = disk.IdleTime.NextValue();
                var activeTimePercent = GetActiveTimePercent(idlePercent, disk.IdleTimeSampled);
                disk.IdleTimeSampled = true;

                disk.Usage.Read = read;
                disk.Usage.Written = written;
                disk.Usage.ActiveTime = activeTimePercent / 100f;
                if (disk.ResponseTime is not null)
                {
                    disk.Usage.ResponseTime = Math.Max(0f, disk.ResponseTime.NextValue());
                }

                disk.History.ActiveTime.Add(activeTimePercent);
                disk.History.Read.Add(read);
                disk.History.Write.Add(written);
            }
            catch (Exception ex)
            {
                LogFailureOnce(ref _diskCounterReadFailureLogged, "Failed while reading disk performance counters.", ex);
            }
        }
    }

    /// <summary>
    /// Converts a % Idle Time reading to active time, the percentage of time the disk was busy, from 0 to 100.
    /// A counter's first reading has no previous sample and is 0, which would read as fully busy, so it counts
    /// as 0, as does a reading that isn't a number.
    /// </summary>
    internal static float GetActiveTimePercent(float idlePercent, bool hasPreviousSample) =>
        hasPreviousSample && float.IsFinite(idlePercent) ? Math.Clamp(100f - idlePercent, 0f, 100f) : 0f;

    /// <summary>Returns a disk's counter instance name, such as <c>0 C: D:</c>, or an empty string.</summary>
    public string GetInstanceName(int diskIndex) =>
        IsValid(diskIndex) ? _disks[diskIndex].InstanceName : string.Empty;

    public DiskUsage GetUsage(int diskIndex) =>
        IsValid(diskIndex) ? _disks[diskIndex].Usage : new DiskUsage();

    public DiskHistory GetHistory(int diskIndex) =>
        IsValid(diskIndex) ? _disks[diskIndex].History : EmptyHistory;

    /// <summary>
    /// Returns the index of the disk that holds <paramref name="driveLetter"/> (such as <c>C:</c>
    /// or <c>C:\</c>), or -1 if no disk does.
    /// </summary>
    public int GetDiskIndex(string driveLetter)
    {
        var names = new string[_disks.Count];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = _disks[i].InstanceName;
        }

        return FindDiskIndex(names, driveLetter);
    }

    internal static int FindDiskIndex(IReadOnlyList<string> instanceNames, string driveLetter)
    {
        if (driveLetter.Length < 2 || !char.IsAsciiLetter(driveLetter[0]) || driveLetter[1] != ':')
        {
            return -1;
        }

        var wanted = driveLetter[..2].ToUpperInvariant();
        for (var i = 0; i < instanceNames.Count; i++)
        {
            if (DiskVolumes.GetDriveLetters(instanceNames[i]).Contains(wanted))
            {
                return i;
            }
        }

        return -1;
    }

    public int GetPrevDiskIndex(int diskIndex) =>
        _disks.Count == 0 ? 0 : diskIndex <= 0 || diskIndex >= _disks.Count ? _disks.Count - 1 : diskIndex - 1;

    public int GetNextDiskIndex(int diskIndex) =>
        _disks.Count == 0 || diskIndex < 0 || diskIndex >= _disks.Count - 1 ? 0 : diskIndex + 1;

    /// <summary>Orders disks by number, so Disk 0 comes first, as in Task Manager.</summary>
    internal static int CompareInstanceNames(string left, string right)
    {
        var leftHasNumber = DiskVolumes.TryGetDiskNumber(left, out var leftNumber);
        var rightHasNumber = DiskVolumes.TryGetDiskNumber(right, out var rightNumber);
        if (leftHasNumber && rightHasNumber && leftNumber != rightNumber)
        {
            return leftNumber.CompareTo(rightNumber);
        }

        if (leftHasNumber != rightHasNumber)
        {
            return leftHasNumber ? -1 : 1;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    private bool IsValid(int diskIndex) => (uint)diskIndex < (uint)_disks.Count;

    public void Dispose()
    {
        foreach (var disk in _disks)
        {
            disk.BytesRead.Dispose();
            disk.BytesWritten.Dispose();
            disk.IdleTime.Dispose();
            disk.ResponseTime?.Dispose();
        }
    }
}
