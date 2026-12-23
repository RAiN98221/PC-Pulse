// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Diagnostics;
using Windows.Win32.System.Power;

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class CpuStatsTests
{
    [TestMethod]
    public void CoresAreCountedByTheirRecords()
    {
        // Three records of 48, 32 and 48 bytes: relationship, then size. A fourth is cut short.
        var buffer = new byte[48 + 32 + 48 + 6];
        BitConverter.TryWriteBytes(buffer.AsSpan(4), 48u);
        BitConverter.TryWriteBytes(buffer.AsSpan(48 + 4), 32u);
        BitConverter.TryWriteBytes(buffer.AsSpan(48 + 32 + 4), 48u);

        Assert.AreEqual(3, CpuStats.CountRecords(buffer));
        Assert.AreEqual(0, CpuStats.CountRecords([]));

        // A record that claims more than is there, or less than its own header, ends the count.
        BitConverter.TryWriteBytes(buffer.AsSpan(48 + 4), 4000u);
        Assert.AreEqual(1, CpuStats.CountRecords(buffer));
        BitConverter.TryWriteBytes(buffer.AsSpan(48 + 4), 0u);
        Assert.AreEqual(1, CpuStats.CountRecords(buffer));
    }

    [TestMethod]
    public void BaseSpeedIsTheFastestClustersRating()
    {
        // Two core clusters rated 2808 and 4004 MHz. Current speeds don't matter.
        PROCESSOR_POWER_INFORMATION[] processors =
        [
            new() { Number = 0, MaxMhz = 2808, CurrentMhz = 2808 },
            new() { Number = 1, MaxMhz = 2808, CurrentMhz = 1200 },
            new() { Number = 2, MaxMhz = 4004, CurrentMhz = 3100 },
            new() { Number = 3, MaxMhz = 4004, CurrentMhz = 4400 },
        ];

        Assert.AreEqual(4004u, CpuStats.GetBaseSpeed(processors));
    }

    [TestMethod]
    public void BaseSpeedIsUnknownWithoutRatings()
    {
        PROCESSOR_POWER_INFORMATION[] unrated = [new() { Number = 0 }, new() { Number = 1 }];

        Assert.AreEqual(0u, CpuStats.GetBaseSpeed(unrated));
        Assert.AreEqual(0u, CpuStats.GetBaseSpeed([]));
    }

    [TestMethod]
    [DataRow("0,0", true, 0, 0)]
    [DataRow("1,17", true, 1, 17)]
    [DataRow("0,_Total", false, 0, 0)]
    [DataRow("_Total", false, 0, 0)]
    public void ProcessorInstanceNamesAreParsed(string instanceName, bool parsed, int group, int index)
    {
        Assert.AreEqual(parsed, CpuStats.TryParseProcessor(instanceName, out var parsedGroup, out var parsedIndex));
        if (parsed)
        {
            Assert.AreEqual(group, parsedGroup);
            Assert.AreEqual(index, parsedIndex);
        }
    }

    [TestMethod]
    public void CoreUsageWaitsForAnEarlierSampleOfEveryProcessor()
    {
        var current = new Dictionary<string, CounterSample>
        {
            ["0,0"] = ProcessorTimeSample(idle: 5_000_000, time: 10_000_000),
            ["0,1"] = ProcessorTimeSample(idle: 5_000_000, time: 10_000_000),
        };
        var partial = new Dictionary<string, CounterSample> { ["0,0"] = ProcessorTimeSample(idle: 0, time: 0) };

        Assert.IsEmpty(CpuStats.ComputeCoreUsage(new Dictionary<string, CounterSample>(), current));
        Assert.IsEmpty(CpuStats.ComputeCoreUsage(partial, current));
    }

    [TestMethod]
    public void CoreUsageIsInProcessorOrder()
    {
        var previous = new Dictionary<string, CounterSample>
        {
            ["0,10"] = ProcessorTimeSample(idle: 0, time: 0),
            ["0,2"] = ProcessorTimeSample(idle: 0, time: 0),
            ["1,0"] = ProcessorTimeSample(idle: 0, time: 0),
        };

        // Idle for all, a quarter, and half of one second.
        var current = new Dictionary<string, CounterSample>
        {
            ["1,0"] = ProcessorTimeSample(idle: 10_000_000, time: 10_000_000),
            ["0,10"] = ProcessorTimeSample(idle: 2_500_000, time: 10_000_000),
            ["0,2"] = ProcessorTimeSample(idle: 5_000_000, time: 10_000_000),
        };

        var usage = CpuStats.ComputeCoreUsage(previous, current);

        Assert.HasCount(3, usage);
        Assert.AreEqual(50f, usage[0], 0.5f);
        Assert.AreEqual(75f, usage[1], 0.5f);
        Assert.AreEqual(0f, usage[2], 0.5f);
    }

    // "% Processor Time" counts idle time, in 100-nanosecond units, against elapsed time.
    private static CounterSample ProcessorTimeSample(long idle, long time) =>
        new(idle, 0, 10_000_000, 10_000_000, time, time, PerformanceCounterType.Timer100NsInverse);
}
