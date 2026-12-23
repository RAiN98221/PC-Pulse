// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;
using System.Globalization;

namespace PCPulse.Monitoring;

/// <summary>A network adapter's latest sample.</summary>
public sealed class NetworkUsage
{
    /// <summary>Gets the share of the link speed in use, from 0 to 1.</summary>
    public float Usage { get; init; }

    /// <summary>Gets the send rate in bytes per second.</summary>
    public float Sent { get; init; }

    /// <summary>Gets the receive rate in bytes per second.</summary>
    public float Received { get; init; }
}

/// <summary>Send and receive rates in bytes per second, one value per sample.</summary>
public sealed record NetworkHistory(SampleHistory Sent, SampleHistory Received);

/// <summary>
/// Send and receive rates of the physical network adapters. Index 0 is all adapters combined;
/// the adapters follow, sorted by name.
/// </summary>
public sealed class NetworkStats
{
    public const string AllPhysicalAdaptersId = "all-physical-network-adapters";
    public const string AllPhysicalAdaptersName = "All network adapters";
    private const string PhysicalAdapterIdPrefix = "network-interface:";

    private readonly IPhysicalNetworkInterfaceSnapshotProvider _snapshotProvider;
    private readonly string _allAdaptersName;
    private readonly Dictionary<ulong, CounterSample> _previousSamples = [];
    private readonly Dictionary<ulong, NetworkHistory> _history = [];
    private readonly NetworkHistory _allAdaptersHistory = new(new SampleHistory(), new SampleHistory());
    private readonly List<ulong> _missingInterfaceIds = [];
    private NetworkAdapterData[] _networkAdapters = [];
    private long? _lastTimestamp;
    private bool _snapshotReadFailureLogged;

    private sealed record NetworkAdapterData(string Id, string Name, NetworkUsage Usage, NetworkHistory History, double LinkSpeed);

    private readonly record struct CounterSample(ulong ReceivedBytes, ulong SentBytes);

    public NetworkStats()
        : this(new PhysicalNetworkInterfaceSnapshotProvider(), AllPhysicalAdaptersName)
    {
        GetData();
    }

    internal NetworkStats(IPhysicalNetworkInterfaceSnapshotProvider snapshotProvider, string allAdaptersName)
    {
        _snapshotProvider = snapshotProvider;
        _allAdaptersName = allAdaptersName;
        _networkAdapters = [new(AllPhysicalAdaptersId, _allAdaptersName, new NetworkUsage(), _allAdaptersHistory, 0)];
    }

    /// <summary>Gets the number of entries: all adapters combined, then each adapter.</summary>
    public int Count => Volatile.Read(ref _networkAdapters).Length;

    public void GetData()
    {
        try
        {
            var snapshots = _snapshotProvider.GetSnapshots();
            var timestamp = Stopwatch.GetTimestamp();
            var elapsedSeconds = _lastTimestamp is long previousTimestamp
                ? Stopwatch.GetElapsedTime(previousTimestamp, timestamp).TotalSeconds
                : 0;

            ApplySnapshots(snapshots, elapsedSeconds);
            _lastTimestamp = timestamp;
        }
        catch (Exception ex)
        {
            if (!_snapshotReadFailureLogged)
            {
                _snapshotReadFailureLogged = true;
                MonitorLog.Error("Failed while reading physical network interface statistics.", ex);
            }
        }
    }

    internal void ApplySnapshots(IReadOnlyList<PhysicalNetworkInterfaceSnapshot> snapshots, double elapsedSeconds)
    {
        var currentInterfaceIds = new HashSet<ulong>(snapshots.Count);
        var adapterMeasurements = new List<(PhysicalNetworkInterfaceSnapshot Snapshot, NetworkUsage Usage)>(snapshots.Count);
        double totalSent = 0;
        double totalReceived = 0;
        double totalBandwidth = 0;

        foreach (var snapshot in snapshots)
        {
            currentInterfaceIds.Add(snapshot.InterfaceLuid);

            var sent = 0d;
            var received = 0d;
            if (elapsedSeconds > 0 && _previousSamples.TryGetValue(snapshot.InterfaceLuid, out var previousSample))
            {
                sent = GetBytesPerSecond(previousSample.SentBytes, snapshot.SentBytes, elapsedSeconds);
                received = GetBytesPerSecond(previousSample.ReceivedBytes, snapshot.ReceivedBytes, elapsedSeconds);
            }

            _previousSamples[snapshot.InterfaceLuid] = new(snapshot.ReceivedBytes, snapshot.SentBytes);

            var usage = CreateUsage(sent, received, snapshot.LinkSpeed);
            adapterMeasurements.Add((snapshot, usage));
            totalSent += sent;
            totalReceived += received;
            totalBandwidth += snapshot.LinkSpeed;
        }

        RemoveMissingInterfaces(currentInterfaceIds);

        var aggregateUsage = CreateUsage(totalSent, totalReceived, totalBandwidth);
        AddHistory(_allAdaptersHistory, aggregateUsage);

        var adapters = new NetworkAdapterData[adapterMeasurements.Count + 1];
        adapters[0] = new(AllPhysicalAdaptersId, _allAdaptersName, aggregateUsage, _allAdaptersHistory, totalBandwidth);

        for (var index = 0; index < adapterMeasurements.Count; index++)
        {
            var (snapshot, usage) = adapterMeasurements[index];
            if (!_history.TryGetValue(snapshot.InterfaceLuid, out var history))
            {
                history = new NetworkHistory(new SampleHistory(), new SampleHistory());
                _history.Add(snapshot.InterfaceLuid, history);
            }

            AddHistory(history, usage);
            adapters[index + 1] = new(GetPhysicalAdapterId(snapshot), snapshot.Name, usage, history, snapshot.LinkSpeed);
        }

        Volatile.Write(ref _networkAdapters, adapters);
    }

    public NetworkHistory GetHistory(int networkIndex) => Resolve(networkIndex).History;

    /// <summary>Forgets the samples so far, for when sampling starts again after a pause. Called between samples.</summary>
    public void ClearHistory()
    {
        _allAdaptersHistory.Sent.Clear();
        _allAdaptersHistory.Received.Clear();
        foreach (var history in _history.Values)
        {
            history.Sent.Clear();
            history.Received.Clear();
        }
    }

    /// <summary>Gets the link speed in bits per second; for all adapters, the combined speed.</summary>
    public double GetLinkSpeed(int networkIndex) => Resolve(networkIndex).LinkSpeed;

    public string GetNetworkName(int networkIndex) => Resolve(networkIndex).Name;

    /// <summary>Gets a stable id for an adapter, to remember the user's choice across restarts.</summary>
    public string GetNetworkId(int networkIndex) => Resolve(networkIndex).Id;

    public NetworkUsage GetNetworkUsage(int networkIndex) => Resolve(networkIndex).Usage;

    /// <summary>Returns the index of the adapter with <paramref name="adapterId"/>, or -1 if it isn't present.</summary>
    public int GetNetworkIndex(string adapterId)
    {
        var adapters = Volatile.Read(ref _networkAdapters);
        for (var index = 0; index < adapters.Length; index++)
        {
            if (string.Equals(adapters[index].Id, adapterId, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    public int GetPrevNetworkIndex(int networkIndex)
    {
        var adapterCount = Count;
        if (adapterCount == 0)
        {
            return 0;
        }

        return networkIndex <= 0 || networkIndex >= adapterCount ? adapterCount - 1 : networkIndex - 1;
    }

    public int GetNextNetworkIndex(int networkIndex)
    {
        var adapterCount = Count;
        if (adapterCount == 0 || networkIndex < 0 || networkIndex >= adapterCount - 1)
        {
            return 0;
        }

        return networkIndex + 1;
    }

    /// <summary>Reads the interface GUID from an adapter id, or null for the aggregate and LUID-only ids.</summary>
    public static Guid? TryGetInterfaceId(string adapterId) =>
        adapterId.StartsWith(PhysicalAdapterIdPrefix, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParseExact(adapterId.AsSpan(PhysicalAdapterIdPrefix.Length), "D", out var id)
            ? id
            : null;

    private NetworkAdapterData Resolve(int networkIndex)
    {
        var adapters = Volatile.Read(ref _networkAdapters);
        return adapters[(uint)networkIndex < (uint)adapters.Length ? networkIndex : 0];
    }

    private static double GetBytesPerSecond(ulong previousValue, ulong currentValue, double elapsedSeconds) =>
        currentValue >= previousValue ? (currentValue - previousValue) / elapsedSeconds : 0;

    private static string GetPhysicalAdapterId(PhysicalNetworkInterfaceSnapshot snapshot) =>
        snapshot.InterfaceGuid != Guid.Empty
            ? PhysicalAdapterIdPrefix + snapshot.InterfaceGuid.ToString("D")
            : PhysicalAdapterIdPrefix + snapshot.InterfaceLuid.ToString("X16", CultureInfo.InvariantCulture);

    private static NetworkUsage CreateUsage(double sent, double received, double bandwidth)
    {
        var usage = bandwidth > 0 ? Math.Min(8 * (sent + received) / bandwidth, 1) : 0;
        return new NetworkUsage
        {
            Sent = (float)sent,
            Received = (float)received,
            Usage = (float)usage,
        };
    }

    private static void AddHistory(NetworkHistory history, NetworkUsage usage)
    {
        history.Sent.Add(usage.Sent);
        history.Received.Add(usage.Received);
    }

    private void RemoveMissingInterfaces(HashSet<ulong> currentInterfaceIds)
    {
        _missingInterfaceIds.Clear();
        foreach (var interfaceId in _previousSamples.Keys)
        {
            if (!currentInterfaceIds.Contains(interfaceId))
            {
                _missingInterfaceIds.Add(interfaceId);
            }
        }

        foreach (var interfaceId in _missingInterfaceIds)
        {
            _previousSamples.Remove(interfaceId);
            _history.Remove(interfaceId);
        }
    }
}
