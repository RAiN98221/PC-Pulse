// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;
using System.Globalization;

namespace PCPulse.Monitoring;

/// <summary>An adapter's names, and how many GPUs the system has.</summary>
public sealed record GpuDisplayInfo(string Name, string ShortName, int AdapterCount);

/// <summary>An adapter's memory use and size, in bytes. Sizes are zero when unknown.</summary>
public readonly record struct GpuMemoryInfo(ulong DedicatedUsed, ulong DedicatedTotal, ulong SharedUsed, ulong SharedTotal);

/// <summary>The utilization of one engine type, as an index into <see cref="GpuStats.EngineTypes"/>, in percent.</summary>
public readonly record struct GpuEngineUsage(int Type, float Percent);

/// <summary>
/// Per adapter GPU utilization and memory, from the "GPU Engine" and "GPU Adapter Memory"
/// performance counters, computed the way Task Manager does. Adapters are keyed by LUID and
/// named through DXGI.
/// </summary>
public sealed class GpuStats : PerformanceCounterSourceBase, IDisposable
{
    private const string GpuEngineCategoryName = "GPU Engine";
    private const string UtilizationPercentageCounter = "Utilization Percentage";
    private const string GpuAdapterMemoryCategoryName = "GPU Adapter Memory";
    private const string DedicatedUsageCounter = "Dedicated Usage";
    private const string SharedUsageCounter = "Shared Usage";

    /// <summary>
    /// The engine types shown per adapter, in Task Manager's order. The GPU's overall utilization is
    /// its busiest engine of any type, as in Task Manager, including types that aren't listed here.
    /// </summary>
    public static readonly IReadOnlyList<string> EngineTypes = ["3D", "Copy", "VideoDecode", "VideoEncode"];

    /// <summary>The display names of <see cref="EngineTypes"/>.</summary>
    public static readonly IReadOnlyList<string> EngineNames = ["3D", "Copy", "Video Decode", "Video Encode"];

    private static readonly string[] EngineTypeSuffixes = ["3D", "engtype_Copy", "engtype_VideoDecode", "engtype_VideoEncode"];

    // Instance-name key tokens
    private const string KeyPid = "pid";
    private const string KeyLuid = "luid";
    private const string KeyEngineType = "engtype";
    private const string KeyPhys = "phys";
    private const string KeyEng = "eng";

    private const string EngineType3D = "3D";
    private const string GpuNamePrefix = "GPU ";

    // Batch reads through the category: one kernel transition per sample.
    private readonly PerformanceCounterCategory? _gpuEngineCategory;
    private readonly PerformanceCounterCategory? _gpuAdapterMemoryCategory;

    // Friendly adapter names (and software flag) keyed by LUID, resolved through DXGI.
    private readonly Dictionary<long, GpuAdapterNames.AdapterInfo> _adaptersByLuid;

    // LUIDs already turned into an adapter, or deliberately skipped (software adapters).
    private readonly HashSet<long> _knownLuids = [];

    private readonly List<Adapter> _adapters = [];

    // Guards _adapters, _knownLuids, and _adaptersByLuid. They're changed on the sampling
    // thread but read on the UI thread, and List<T> isn't safe for concurrent add and read.
    private readonly Lock _statsLock = new();

    // Previous raw samples for computing cooked (delta-based) values
    private Dictionary<string, CounterSample> _previousSamples = [];
    private bool _gpuEnumerationFailureLogged;
    private bool _gpuReadFailureLogged;
    private bool _gpuMemoryReadFailureLogged;

    private sealed class Adapter
    {
        public string Name { get; init; } = string.Empty;

        public string ShortName { get; init; } = string.Empty;

        public long LuidKey { get; init; }

        public float Usage { get; set; }

        public SampleHistory History { get; } = new();

        public ulong DedicatedMemoryTotal { get; init; }

        public ulong SharedMemoryTotal { get; init; }

        public ulong DedicatedMemoryUsed { get; set; }

        public ulong SharedMemoryUsed { get; set; }

        public GpuEngineUsage[] Engines { get; set; } = [];

        public SampleHistory[] EngineHistories { get; } = [.. EngineTypes.Select(static _ => new SampleHistory())];
    }

    public GpuStats()
        : this(GpuAdapterNames.GetByLuid(), [])
    {
        _gpuEngineCategory = CreatePerformanceCounterCategory(GpuEngineCategoryName);
        _gpuAdapterMemoryCategory = CreatePerformanceCounterCategory(GpuAdapterMemoryCategoryName, logFailure: false);
        DiscoverGpusFromCounters();
    }

    internal GpuStats(Dictionary<long, GpuAdapterNames.AdapterInfo> adaptersByLuid, IEnumerable<long> gpuLuids)
    {
        _adaptersByLuid = adaptersByLuid;
        lock (_statsLock)
        {
            foreach (var luid in gpuLuids)
            {
                AddGpuLocked(luid);
            }
        }
    }

    /// <summary>Gets the number of adapters with counters.</summary>
    public int Count
    {
        get
        {
            lock (_statsLock)
            {
                return _adapters.Count;
            }
        }
    }

    private void DiscoverGpusFromCounters()
    {
        if (_gpuEngineCategory is null)
        {
            return;
        }

        try
        {
            // Dev Home keyed GPUs by the "phys_N" token, but on modern Windows it's effectively
            // always "phys_0", even with several discrete GPUs. The LUID tells adapters apart.
            var seenLuids = new HashSet<long>();
            foreach (var instanceName in _gpuEngineCategory.GetInstanceNames())
            {
                if (instanceName.EndsWith(EngineType3D, StringComparison.Ordinal)
                    && TryGetLuidAndEngine(instanceName, out var luidKey, out _))
                {
                    seenLuids.Add(luidKey);
                }
            }

            DiscoverGpus(seenLuids);
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _gpuEnumerationFailureLogged, "Failed while enumerating GPU performance counters.", ex);
        }
    }

    public void GetData()
    {
        if (_gpuEngineCategory is null)
        {
            return;
        }

        try
        {
            // Single batch read: one kernel transition for every GPU Engine instance.
            var categoryData = _gpuEngineCategory.ReadCategory();
            if (!categoryData.Contains(UtilizationPercentageCounter))
            {
                return;
            }

            // Each instance (pid_<pid>_luid_<luid>_phys_<phys>_eng_<engId>_engtype_3D) reports the
            // share of time one process spent on one engine. Summing across processes for the same
            // engine gives the engine's utilization. Summing engines of the same type is wrong: it
            // showed values above 100% (microsoft/PowerToys#48677). As Task Manager does, take the
            // busiest engine per adapter and type, clamped to 0-100, and the adapter's overall
            // utilization is its busiest engine of any type, including types not listed, such as Compute.
            var perEngineUsage = new Dictionary<(long Luid, string EngineId, int Type), float>();
            var currentSamples = new Dictionary<string, CounterSample>();
            var seenLuids = new HashSet<long>();

            foreach (InstanceData instance in categoryData[UtilizationPercentageCounter]!.Values)
            {
                var instanceName = instance.InstanceName;
                var engineType = GetEngineType(instanceName);
                if (!TryGetLuidAndEngine(instanceName, out var luidKey, out var engineId))
                {
                    continue;
                }

                // Adapters are discovered from their 3D engines, batched after the loop so the
                // lock isn't taken per instance (there can be hundreds).
                if (engineType == 0)
                {
                    seenLuids.Add(luidKey);
                }

                var sample = instance.Sample;
                currentSamples[instanceName] = sample;

                // Record every engine, even before it has a value, so the adapter lists its engine types.
                var key = (luidKey, engineId, engineType);
                var engineUsage = perEngineUsage.GetValueOrDefault(key);
                if (_previousSamples.TryGetValue(instanceName, out var prevSample))
                {
                    try
                    {
                        var cookedValue = CounterSampleCalculator.ComputeCounterValue(prevSample, sample);
                        if (float.IsFinite(cookedValue) && cookedValue >= 0f)
                        {
                            engineUsage += cookedValue;
                        }
                    }
                    catch (Exception)
                    {
                        // Skip this instance on calculation error.
                    }
                }

                perEngineUsage[key] = engineUsage;
            }

            // Swap samples; stale entries drop out.
            _previousSamples = currentSamples;

            DiscoverGpus(seenLuids);

            var adapterEngines = ReduceEngineUsage(perEngineUsage);
            var adapterUsage = ReduceAdapterUsage(perEngineUsage);
            var adapterMemory = ReadAdapterMemory();

            lock (_statsLock)
            {
                foreach (var gpu in _adapters)
                {
                    var engines = adapterEngines.TryGetValue(gpu.LuidKey, out var found) ? found : [];
                    var percents = new float[EngineTypes.Count];
                    foreach (var engine in engines)
                    {
                        percents[engine.Type] = engine.Percent;
                    }

                    var usage = adapterUsage.GetValueOrDefault(gpu.LuidKey);
                    gpu.Usage = usage / 100f;
                    gpu.Engines = engines;
                    if (adapterMemory.TryGetValue(gpu.LuidKey, out var memory))
                    {
                        gpu.DedicatedMemoryUsed = memory.Dedicated;
                        gpu.SharedMemoryUsed = memory.Shared;
                    }

                    gpu.History.Add(usage);
                    for (var type = 0; type < percents.Length; type++)
                    {
                        gpu.EngineHistories[type].Add(percents[type]);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _gpuReadFailureLogged, "Failed while reading GPU performance counters.", ex);
        }
    }

    /// <summary>Returns the index into <see cref="EngineTypes"/> of an engine instance, or -1.</summary>
    internal static int GetEngineType(string instanceName)
    {
        for (var type = 0; type < EngineTypeSuffixes.Length; type++)
        {
            if (instanceName.EndsWith(EngineTypeSuffixes[type], StringComparison.Ordinal))
            {
                return type;
            }
        }

        return -1;
    }

    /// <summary>
    /// Reduces per-engine utilization to one value per adapter and engine type: the busiest
    /// engine of that type, clamped to 0-100. Engine types the adapter doesn't have, and types
    /// not listed in <see cref="EngineTypes"/>, are omitted.
    /// </summary>
    internal static Dictionary<long, GpuEngineUsage[]> ReduceEngineUsage(Dictionary<(long Luid, string EngineId, int Type), float> perEngineUsage)
    {
        var maxima = new Dictionary<long, float[]>();
        foreach (var ((luid, _, type), value) in perEngineUsage)
        {
            if (type < 0)
            {
                continue;
            }

            if (!maxima.TryGetValue(luid, out var values))
            {
                values = new float[EngineTypes.Count];
                Array.Fill(values, float.NaN);
                maxima[luid] = values;
            }

            var clamped = Math.Clamp(value, 0f, 100f);
            values[type] = float.IsNaN(values[type]) ? clamped : Math.Max(values[type], clamped);
        }

        var result = new Dictionary<long, GpuEngineUsage[]>(maxima.Count);
        foreach (var (luid, values) in maxima)
        {
            var engines = new List<GpuEngineUsage>(values.Length);
            for (var type = 0; type < values.Length; type++)
            {
                if (!float.IsNaN(values[type]))
                {
                    engines.Add(new GpuEngineUsage(type, values[type]));
                }
            }

            result[luid] = engines.ToArray();
        }

        return result;
    }

    /// <summary>
    /// Reduces per-engine utilization to one value per adapter, as Task Manager does: its busiest
    /// engine of any type, clamped to 0-100.
    /// </summary>
    internal static Dictionary<long, float> ReduceAdapterUsage(Dictionary<(long Luid, string EngineId, int Type), float> perEngineUsage)
    {
        var usage = new Dictionary<long, float>();
        foreach (var ((luid, _, _), value) in perEngineUsage)
        {
            usage[luid] = Math.Max(usage.GetValueOrDefault(luid), Math.Clamp(value, 0f, 100f));
        }

        return usage;
    }

    /// <summary>Reads each adapter's dedicated and shared memory use, in bytes, keyed by LUID.</summary>
    private Dictionary<long, (ulong Dedicated, ulong Shared)> ReadAdapterMemory()
    {
        var memory = new Dictionary<long, (ulong Dedicated, ulong Shared)>();
        if (_gpuAdapterMemoryCategory is null)
        {
            return memory;
        }

        try
        {
            var categoryData = _gpuAdapterMemoryCategory.ReadCategory();
            if (categoryData.Contains(DedicatedUsageCounter))
            {
                foreach (InstanceData instance in categoryData[DedicatedUsageCounter]!.Values)
                {
                    if (TryGetAdapterLuid(instance.InstanceName, out var luidKey))
                    {
                        memory[luidKey] = (ToBytes(instance.RawValue), memory.GetValueOrDefault(luidKey).Shared);
                    }
                }
            }

            if (categoryData.Contains(SharedUsageCounter))
            {
                foreach (InstanceData instance in categoryData[SharedUsageCounter]!.Values)
                {
                    if (TryGetAdapterLuid(instance.InstanceName, out var luidKey))
                    {
                        memory[luidKey] = (memory.GetValueOrDefault(luidKey).Dedicated, ToBytes(instance.RawValue));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _gpuMemoryReadFailureLogged, "Failed while reading GPU memory performance counters.", ex);
        }

        return memory;
    }

    private static ulong ToBytes(long rawValue) => rawValue > 0 ? (ulong)rawValue : 0;

    /// <summary>Reads the LUID from a GPU Adapter Memory instance name, such as <c>luid_0x00000000_0x0001766D_phys_0</c>.</summary>
    internal static bool TryGetAdapterLuid(string instanceName, out long luidKey)
    {
        luidKey = 0;
        var parts = instanceName.Split('_');
        return parts.Length >= 3
            && string.Equals(parts[0], KeyLuid, StringComparison.Ordinal)
            && TryParseLuidKey($"{parts[1]}_{parts[2]}", out luidKey);
    }

    // Adds newly seen adapters. DXGI enumeration for an adapter that appeared after creation
    // (such as an eGPU plugged in) runs outside the lock, which the UI thread also takes.
    private void DiscoverGpus(HashSet<long> seenLuids)
    {
        List<long>? newLuids = null;
        var needDxgiRefresh = false;

        lock (_statsLock)
        {
            foreach (var luidKey in seenLuids)
            {
                if (_knownLuids.Contains(luidKey))
                {
                    continue;
                }

                (newLuids ??= []).Add(luidKey);
                if (!_adaptersByLuid.ContainsKey(luidKey))
                {
                    needDxgiRefresh = true;
                }
            }
        }

        if (newLuids is null)
        {
            return;
        }

        var refreshedNames = needDxgiRefresh ? GpuAdapterNames.GetByLuid() : null;

        lock (_statsLock)
        {
            if (refreshedNames is not null)
            {
                foreach (var adapter in refreshedNames)
                {
                    _adaptersByLuid[adapter.Key] = adapter.Value;
                }
            }

            foreach (var luidKey in newLuids)
            {
                AddGpuLocked(luidKey);
            }
        }
    }

    // The caller holds _statsLock.
    private void AddGpuLocked(long luidKey)
    {
        if (!_knownLuids.Add(luidKey))
        {
            return;
        }

        _adaptersByLuid.TryGetValue(luidKey, out var info);

        // Hide software adapters (Microsoft Basic Render Driver / WARP) only when there's a real
        // GPU to show instead. On VMs, RDP, and headless machines it's the only adapter.
        if (info.IsSoftware && HasHardwareAdapter())
        {
            return;
        }

        var name = string.IsNullOrEmpty(info.Description)
            ? GpuNamePrefix + _adapters.Count.ToString(CultureInfo.InvariantCulture)
            : info.Description;

        _adapters.Add(new Adapter
        {
            LuidKey = luidKey,
            Name = name,
            ShortName = GpuAdapterNames.GetShortName(name),
            DedicatedMemoryTotal = info.DedicatedVideoMemory,
            SharedMemoryTotal = info.SharedSystemMemory,
        });
    }

    // DXGI lists hardware adapters whatever their power state, so this holds even when the real
    // GPU is idle and has no counters yet. The caller holds _statsLock.
    private bool HasHardwareAdapter()
    {
        foreach (var adapter in _adaptersByLuid.Values)
        {
            if (!adapter.IsSoftware)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the utilization from 0 to 1, or 0 for an unknown adapter.</summary>
    public float GetUsage(int gpuIndex)
    {
        lock (_statsLock)
        {
            return IsValidLocked(gpuIndex) ? _adapters[gpuIndex].Usage : 0;
        }
    }

    /// <summary>Returns a copy of the utilization history in percent, oldest first.</summary>
    /// <summary>Forgets the samples so far, for when sampling starts again after a pause.</summary>
    public void ClearHistory()
    {
        lock (_statsLock)
        {
            foreach (var gpu in _adapters)
            {
                gpu.History.Clear();
                foreach (var history in gpu.EngineHistories)
                {
                    history.Clear();
                }
            }
        }
    }

    public float[] GetHistory(int gpuIndex)
    {
        lock (_statsLock)
        {
            return IsValidLocked(gpuIndex) ? _adapters[gpuIndex].History.Snapshot() : [];
        }
    }

    /// <summary>Returns the utilization history of one engine type, as an index into <see cref="EngineTypes"/>.</summary>
    public float[] GetEngineHistory(int gpuIndex, int engineType)
    {
        lock (_statsLock)
        {
            return IsValidLocked(gpuIndex) && (uint)engineType < (uint)EngineTypes.Count
                ? _adapters[gpuIndex].EngineHistories[engineType].Snapshot()
                : [];
        }
    }

    public GpuMemoryInfo GetMemory(int gpuIndex)
    {
        lock (_statsLock)
        {
            if (!IsValidLocked(gpuIndex))
            {
                return default;
            }

            var gpu = _adapters[gpuIndex];
            return new(gpu.DedicatedMemoryUsed, gpu.DedicatedMemoryTotal, gpu.SharedMemoryUsed, gpu.SharedMemoryTotal);
        }
    }

    /// <summary>Returns the utilization of each engine type the adapter has, in <see cref="EngineTypes"/> order.</summary>
    public GpuEngineUsage[] GetEngines(int gpuIndex)
    {
        lock (_statsLock)
        {
            return IsValidLocked(gpuIndex) ? _adapters[gpuIndex].Engines : [];
        }
    }

    public GpuDisplayInfo GetDisplayInfo(int gpuIndex)
    {
        lock (_statsLock)
        {
            // Include idle hardware that has no performance-counter instance yet.
            var hardwareCount = 0;
            foreach (var adapter in _adaptersByLuid.Values)
            {
                if (!adapter.IsSoftware)
                {
                    hardwareCount++;
                }
            }

            var adapterCount = Math.Max(hardwareCount, _adapters.Count);
            if (!IsValidLocked(gpuIndex))
            {
                return new(string.Empty, string.Empty, adapterCount);
            }

            var gpu = _adapters[gpuIndex];
            var shortName = gpu.ShortName;
            for (var index = 0; index < _adapters.Count; index++)
            {
                if (index != gpuIndex && string.Equals(shortName, _adapters[index].ShortName, StringComparison.OrdinalIgnoreCase))
                {
                    shortName += " (" + gpuIndex.ToString(CultureInfo.InvariantCulture) + ")";
                    break;
                }
            }

            return new(gpu.Name, shortName, adapterCount);
        }
    }

    public int GetPrevGpuIndex(int gpuIndex)
    {
        lock (_statsLock)
        {
            return _adapters.Count == 0 ? 0 : gpuIndex <= 0 || gpuIndex >= _adapters.Count ? _adapters.Count - 1 : gpuIndex - 1;
        }
    }

    public int GetNextGpuIndex(int gpuIndex)
    {
        lock (_statsLock)
        {
            return _adapters.Count == 0 || gpuIndex < 0 || gpuIndex >= _adapters.Count - 1 ? 0 : gpuIndex + 1;
        }
    }

    private bool IsValidLocked(int gpuIndex) => (uint)gpuIndex < (uint)_adapters.Count;

    private static bool TryGetLuidAndEngine(string instanceName, out long luidKey, out string engineId)
    {
        // Instance names look like:
        //   pid_1234_luid_0x00000000_0x0001766D_phys_0_eng_0_engtype_3D
        // Advance past pid, read the luid, skip phys, then read the engine index.
        luidKey = 0;

        var counterKey = instanceName;
        GetKeyValueFromCounterKey(KeyPid, ref counterKey);
        var luid = GetKeyValueFromCounterKey(KeyLuid, ref counterKey);
        GetKeyValueFromCounterKey(KeyPhys, ref counterKey);
        engineId = GetKeyValueFromCounterKey(KeyEng, ref counterKey);

        if (string.IsNullOrEmpty(engineId) || engineId == "error")
        {
            return false;
        }

        return TryParseLuidKey(luid, out luidKey);
    }

    private static bool TryParseLuidKey(string luid, out long luidKey)
    {
        luidKey = 0;

        // The luid token is "0x{HighPart}_0x{LowPart}", matching DXGI's LUID.HighPart and
        // LUID.LowPart, so the key lines up with GpuAdapterNames.
        var separator = luid.IndexOf('_');
        if (separator < 0)
        {
            return false;
        }

        if (!TryParseHex(luid.AsSpan(0, separator), out var high) ||
            !TryParseHex(luid.AsSpan(separator + 1), out var low))
        {
            return false;
        }

        luidKey = ((long)high << 32) | low;
        return true;
    }

    private static bool TryParseHex(ReadOnlySpan<char> token, out uint value)
    {
        if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            token = token[2..];
        }

        return uint.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private static string GetKeyValueFromCounterKey(string key, ref string counterKey)
    {
        if (!counterKey.StartsWith(key, StringComparison.Ordinal) || counterKey.Length <= key.Length)
        {
            return "error";
        }

        counterKey = counterKey[(key.Length + 1)..];
        if (key.Equals(KeyEngineType, StringComparison.Ordinal))
        {
            return counterKey;
        }

        var pos = counterKey.IndexOf('_');
        if (key.Equals(KeyLuid, StringComparison.Ordinal) && pos >= 0)
        {
            pos = counterKey.IndexOf('_', pos + 1);
        }

        if (pos < 0)
        {
            return "error";
        }

        var retValue = counterKey[..pos];
        counterKey = counterKey[(pos + 1)..];
        return retValue;
    }

    public void Dispose()
    {
        _previousSamples.Clear();
    }
}
