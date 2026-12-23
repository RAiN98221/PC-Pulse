// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.System.Power;
using Windows.Win32.System.SystemInformation;

namespace PCPulse.Monitoring;

/// <summary>Processor utilization and speed, as Task Manager shows them.</summary>
public sealed class CpuStats : PerformanceCounterSourceBase, IDisposable
{
    private static readonly Lazy<string> CachedProcessorName = new(ReadProcessorName);
    private static readonly Lazy<int> CachedCoreCount = new(ReadCoreCount);

    // A processor's rated speed doesn't change while it runs, so it's read once.
    private static readonly Lazy<uint> CachedBaseSpeed = new(ReadBaseSpeed);

    // A longer gap between per-processor samples means sampling stopped while nothing showed
    // them, and utilization averaged over the gap wouldn't be current.
    private static readonly TimeSpan CoreSampleMaximumGap = TimeSpan.FromSeconds(3);

    private readonly PerformanceCounter? _procPerf;
    private readonly PerformanceCounter? _procPerformance;
    private readonly PerformanceCounter? _procFrequency;

    // Per-processor utilization and the busiest processes, only while a view shows them.
    private readonly ProcessCpuSampler _processSampler = new();
    private bool _cpuCounterReadFailureLogged;
    private bool _usagePrimed;
    private PerformanceCounterCategory? _processorCategory;
    private bool _processorCategoryCreated;
    private Dictionary<string, CounterSample> _previousCoreSamples = [];
    private long _previousCoreTimestamp;
    private int _detailRequests;
    private bool _detailsRead;
    private bool _coreReadFailureLogged;
    private bool _processReadFailureLogged;

    public CpuStats()
    {
        BaseSpeed = CachedBaseSpeed.Value;

        // "% Processor Time", not "% Processor Utility": the latter is unbounded above 100% when
        // cores boost above their base frequency, which showed values like 144% under heavy load.
        // % Processor Time is the counter Task Manager shows and stays within 0-100%.
        // See microsoft/PowerToys#46381.
        _procPerf = CreatePerformanceCounter("Processor Information", "% Processor Time", "_Total");
        _procPerformance = CreatePerformanceCounter("Processor Information", "% Processor Performance", "_Total");
        _procFrequency = CreatePerformanceCounter("Processor Information", "Processor Frequency", "_Total");
    }

    /// <summary>Gets the utilization of all processors, from 0 to 1.</summary>
    public float Usage { get; private set; }

    /// <summary>Gets the current speed in MHz.</summary>
    public float Speed { get; private set; }

    /// <summary>Gets the base speed in MHz, as Task Manager shows it: the rated speed of the fastest cores.</summary>
    public float BaseSpeed { get; private set; }

    public uint ProcessCount { get; private set; }

    public uint ThreadCount { get; private set; }

    public uint HandleCount { get; private set; }

    /// <summary>Gets the utilization history in percent, one value per sample.</summary>
    public SampleHistory History { get; } = new();

    /// <summary>Forgets the samples so far, for when sampling starts again after a pause.</summary>
    public void ClearHistory() => History.Clear();

    /// <summary>Gets each logical processor's utilization in percent; empty unless details are requested.</summary>
    public float[] CoreUsage { get; private set; } = [];

    /// <summary>Gets the busiest processes, busiest first; empty unless details are requested.</summary>
    public ProcessUsage[] TopProcesses { get; private set; } = [];

    public static string ProcessorName => CachedProcessorName.Value;

    public static int LogicalProcessorCount => Environment.ProcessorCount;

    /// <summary>Gets the number of processor cores, or 0 if Windows doesn't say.</summary>
    public static int CoreCount => CachedCoreCount.Value;

    public static TimeSpan Uptime => TimeSpan.FromMilliseconds(Environment.TickCount64);

    public void GetData()
    {
        try
        {
            if (_procPerf is not null)
            {
                Usage = Math.Clamp(_procPerf.NextValue() / 100, 0f, 1f);
            }

            if (_procFrequency is not null && _procPerformance is not null)
            {
                var frequency = _procFrequency.NextValue();
                if (CachedBaseSpeed.Value == 0)
                {
                    // Without the rated speeds, use the counter's frequency. It's the same on chips
                    // with one core cluster.
                    BaseSpeed = frequency;
                }

                Speed = frequency * (_procPerformance.NextValue() / 100);
            }

            ReadSystemCounts();

            if (DetailsRequested)
            {
                _detailsRead = true;
                ReadCoreUsage();
                ReadTopProcesses();
            }
            else if (_detailsRead)
            {
                _detailsRead = false;
                CoreUsage = [];
                TopProcesses = [];
                _previousCoreSamples = [];
                _processSampler.Reset();
            }

            // A rate counter needs two readings: its first value is always 0, which would draw a
            // dip to zero at the start of every chart. (PowerToys records it; PC Pulse doesn't.)
            if (_usagePrimed || _procPerf is null)
            {
                History.Add(Usage * 100);
            }

            _usagePrimed = true;
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _cpuCounterReadFailureLogged, "Failed while reading CPU performance counters.", ex);
        }
    }

    /// <summary>
    /// Gets or sets whether to read per-processor utilization and the busiest processes. Only
    /// detail views show them, so compact views don't pay for them. <see cref="SystemMonitor"/> sets it.
    /// </summary>
    internal bool DetailsRequested
    {
        get => Volatile.Read(ref _detailRequests) > 0;
        set => Volatile.Write(ref _detailRequests, value ? 1 : 0);
    }

    /// <summary>Reads the system-wide process, thread, and handle counts in one call.</summary>
    private void ReadSystemCounts()
    {
        var info = new Windows.Win32.System.ProcessStatus.PERFORMANCE_INFORMATION
        {
            cb = (uint)Marshal.SizeOf<Windows.Win32.System.ProcessStatus.PERFORMANCE_INFORMATION>(),
        };
        if (PInvoke.GetPerformanceInfo(ref info, info.cb))
        {
            ProcessCount = info.ProcessCount;
            ThreadCount = info.ThreadCount;
            HandleCount = info.HandleCount;
        }
    }

    private void ReadTopProcesses()
    {
        try
        {
            TopProcesses = _processSampler.Sample(5);
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _processReadFailureLogged, "Failed while reading process CPU times.", ex);
        }
    }

    private void ReadCoreUsage()
    {
        if (!_processorCategoryCreated)
        {
            _processorCategoryCreated = true;
            _processorCategory = CreatePerformanceCounterCategory("Processor Information", logFailure: false);
        }

        if (_processorCategory is null)
        {
            return;
        }

        try
        {
            // One batch read for every processor.
            var categoryData = _processorCategory.ReadCategory();
            if (!categoryData.Contains("% Processor Time"))
            {
                return;
            }

            var timestamp = Stopwatch.GetTimestamp();
            var samples = new Dictionary<string, CounterSample>();
            foreach (InstanceData instance in categoryData["% Processor Time"]!.Values)
            {
                if (TryParseProcessor(instance.InstanceName, out _, out _))
                {
                    samples[instance.InstanceName] = instance.Sample;
                }
            }

            var previous = _previousCoreSamples;
            if (Stopwatch.GetElapsedTime(_previousCoreTimestamp, timestamp) > CoreSampleMaximumGap)
            {
                previous = [];
            }

            _previousCoreSamples = samples;
            _previousCoreTimestamp = timestamp;
            CoreUsage = ComputeCoreUsage(previous, samples);
        }
        catch (Exception ex)
        {
            LogFailureOnce(ref _coreReadFailureLogged, "Failed while reading per-processor performance counters.", ex);
        }
    }

    /// <summary>
    /// Computes each processor's utilization in percent from two samples per processor, or nothing
    /// until every processor has an earlier sample.
    /// </summary>
    internal static float[] ComputeCoreUsage(
        IReadOnlyDictionary<string, CounterSample> previous,
        IReadOnlyDictionary<string, CounterSample> current)
    {
        var cores = new List<(int Group, int Index, float Usage)>(current.Count);
        foreach (var (name, sample) in current)
        {
            if (!TryParseProcessor(name, out var group, out var index))
            {
                continue;
            }

            if (!previous.TryGetValue(name, out var earlier))
            {
                return [];
            }

            var cooked = CounterSampleCalculator.ComputeCounterValue(earlier, sample);
            cores.Add((group, index, float.IsFinite(cooked) ? Math.Clamp(cooked, 0f, 100f) : 0f));
        }

        cores.Sort(static (left, right) => left.Group != right.Group ? left.Group.CompareTo(right.Group) : left.Index.CompareTo(right.Index));
        return cores.Select(static core => core.Usage).ToArray();
    }

    /// <summary>
    /// Parses a Processor Information instance name, such as <c>0,3</c> for processor 3 in group 0.
    /// Totals such as <c>_Total</c> and <c>0,_Total</c> return false.
    /// </summary>
    internal static bool TryParseProcessor(string instanceName, out int group, out int index)
    {
        group = 0;
        index = 0;
        var comma = instanceName.IndexOf(',');
        return comma > 0
            && int.TryParse(instanceName.AsSpan(0, comma), NumberStyles.None, CultureInfo.InvariantCulture, out group)
            && int.TryParse(instanceName.AsSpan(comma + 1), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    private static string ReadProcessorName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var name = key?.GetValue("ProcessorNameString") as string;
            return string.IsNullOrWhiteSpace(name)
                ? string.Empty
                : string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    /// <summary>Reads the number of processor cores in every processor group, or 0 if it can't be read.</summary>
    private static unsafe int ReadCoreCount()
    {
        try
        {
            // The first call, with no buffer, returns the size needed.
            uint length = 0;
            PInvoke.GetLogicalProcessorInformationEx(LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore, null, &length);
            if (length == 0)
            {
                return 0;
            }

            var buffer = new byte[length];
            fixed (byte* pointer = buffer)
            {
                if (!PInvoke.GetLogicalProcessorInformationEx(
                    LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore,
                    (SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX*)pointer,
                    &length))
                {
                    return 0;
                }
            }

            return CountRecords(buffer.AsSpan(0, (int)Math.Min(length, (uint)buffer.Length)));
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>
    /// Counts the records GetLogicalProcessorInformationEx returned, one for each core. Records
    /// differ in length; each starts with its relationship and its size, four bytes each.
    /// </summary>
    internal static int CountRecords(ReadOnlySpan<byte> buffer)
    {
        const int SizeOffset = 4, HeaderLength = 8;
        var count = 0;
        var offset = 0;
        while (offset + HeaderLength <= buffer.Length)
        {
            var size = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(buffer[(offset + SizeOffset)..]);
            if (size < HeaderLength || size > buffer.Length - offset)
            {
                break;
            }

            count++;
            offset += (int)size;
        }

        return count;
    }

    /// <summary>
    /// Reads the processor's base speed in MHz, or 0 if it can't be read. Chips with more than one
    /// core cluster rate each cluster differently, and Task Manager shows the highest rating.
    /// </summary>
    private static unsafe uint ReadBaseSpeed()
    {
        try
        {
            // The call fails unless the buffer has room for every active processor.
            var count = PInvoke.GetActiveProcessorCount(PInvoke.ALL_PROCESSOR_GROUPS);
            if (count == 0)
            {
                return 0;
            }

            var processors = new PROCESSOR_POWER_INFORMATION[count];
            fixed (PROCESSOR_POWER_INFORMATION* buffer = processors)
            {
                var status = PInvoke.CallNtPowerInformation(
                    POWER_INFORMATION_LEVEL.ProcessorInformation,
                    null,
                    0,
                    buffer,
                    (uint)(processors.Length * sizeof(PROCESSOR_POWER_INFORMATION)));
                if (status.Value != 0)
                {
                    return 0;
                }
            }

            return GetBaseSpeed(processors);
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>Returns the highest rated speed of the processors in MHz, or 0 if none is known.</summary>
    internal static uint GetBaseSpeed(ReadOnlySpan<PROCESSOR_POWER_INFORMATION> processors)
    {
        uint fastest = 0;
        foreach (var processor in processors)
        {
            fastest = Math.Max(fastest, processor.MaxMhz);
        }

        return fastest;
    }

    public void Dispose()
    {
        _procPerf?.Dispose();
        _procPerformance?.Dispose();
        _procFrequency?.Dispose();
    }
}
