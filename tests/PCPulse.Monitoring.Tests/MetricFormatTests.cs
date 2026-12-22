// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class MetricFormatTests
{
    [TestMethod]
    [DataRow(0f, "0.0 Kbps")]
    [DataRow(6250f, "50.0 Kbps")]
    [DataRow(12487.5f, "99.9 Kbps")]
    [DataRow(12500f, "100 Kbps")]
    [DataRow(124875f, "999 Kbps")]
    [DataRow(125000f, "1.0 Mbps")]
    [DataRow(6250000f, "50.0 Mbps")]
    [DataRow(12500000f, "100 Mbps")]
    [DataRow(125000000f, "1.0 Gbps")]
    [DataRow(6250000000f, "50.0 Gbps")]
    [DataRow(12500000000f, "100 Gbps")]
    public void BitsPerSecondBoundaries(float bytesPerSecond, string expected)
    {
        Assert.AreEqual(expected, MetricFormat.FormatRate(bytesPerSecond, SpeedUnit.BitsPerSecond));
    }

    [TestMethod]
    [DataRow(0f, "0.0 KB/s")]
    [DataRow(50000f, "50.0 KB/s")]
    [DataRow(100000f, "100 KB/s")]
    [DataRow(999000f, "999 KB/s")]
    [DataRow(1000000f, "1.0 MB/s")]
    [DataRow(50000000f, "50.0 MB/s")]
    [DataRow(100000000f, "100 MB/s")]
    [DataRow(1000000000f, "1.0 GB/s")]
    [DataRow(50000000000f, "50.0 GB/s")]
    [DataRow(100000000000f, "100 GB/s")]
    public void BytesPerSecondBoundaries(float bytesPerSecond, string expected)
    {
        Assert.AreEqual(expected, MetricFormat.FormatRate(bytesPerSecond, SpeedUnit.BytesPerSecond));
    }

    [TestMethod]
    [DataRow(0f, "0.0 KiB/s")]
    [DataRow(51200f, "50.0 KiB/s")]
    [DataRow(102400f, "100 KiB/s")]
    [DataRow(1022976f, "999 KiB/s")]
    [DataRow(1048576f, "1.0 MiB/s")]
    [DataRow(52428800f, "50.0 MiB/s")]
    [DataRow(104857600f, "100 MiB/s")]
    [DataRow(1073741824f, "1.0 GiB/s")]
    [DataRow(53687091200f, "50.0 GiB/s")]
    [DataRow(107374182400f, "100 GiB/s")]
    public void BinaryBytesPerSecondBoundaries(float bytesPerSecond, string expected)
    {
        Assert.AreEqual(expected, MetricFormat.FormatRate(bytesPerSecond, SpeedUnit.BinaryBytesPerSecond));
    }

    [TestMethod]
    public void NetworkSpeedsUseDecimalScaling()
    {
        Assert.AreEqual("902 Kbps", MetricFormat.FormatRate(902_092 / 8f, SpeedUnit.BitsPerSecond));
        Assert.AreEqual("1.0 Mbps", MetricFormat.FormatRate(1_000_000 / 8f, SpeedUnit.BitsPerSecond));
        Assert.AreEqual("51.2 KB/s", MetricFormat.FormatRate(51_200, SpeedUnit.BytesPerSecond));
        Assert.AreEqual("50.0 KiB/s", MetricFormat.FormatRate(51_200, SpeedUnit.BinaryBytesPerSecond));
    }

    [TestMethod]
    public void RateChartsPickOneUnitForTheirLargestValue()
    {
        Assert.AreEqual((125f, "Kbps"), MetricFormat.GetRateScale(SpeedUnit.BitsPerSecond, 50_000));
        Assert.AreEqual((125_000f, "Mbps"), MetricFormat.GetRateScale(SpeedUnit.BitsPerSecond, 2_000_000));
        Assert.AreEqual((1_048_576f, "MiB/s"), MetricFormat.GetRateScale(SpeedUnit.BinaryBytesPerSecond, 5_000_000));
    }

    [TestMethod]
    public void SparklinesRoundUpToTheNextTenPercent()
    {
        Assert.AreEqual(10d, MetricFormat.GetSparklineMax(0));
        Assert.AreEqual(10d, MetricFormat.GetSparklineMax(4.2));
        Assert.AreEqual(20d, MetricFormat.GetSparklineMax(12));
        Assert.AreEqual(100d, MetricFormat.GetSparklineMax(100));
        Assert.AreEqual(100d, MetricFormat.GetSparklineMax(140));
    }

    [TestMethod]
    public void UptimeUsesDaysHoursMinutesSeconds()
    {
        Assert.AreEqual("3:04:05:06", MetricFormat.FormatUptime(new TimeSpan(3, 4, 5, 6)));
        Assert.AreEqual("0:00:00:59", MetricFormat.FormatUptime(TimeSpan.FromSeconds(59)));
    }

    [TestMethod]
    public void SizesUseBinaryUnits()
    {
        Assert.AreEqual("512 B", MetricFormat.FormatBytes(512));
        Assert.AreEqual("100 GB", MetricFormat.FormatBytes(100UL << 30));
        Assert.AreEqual("1 TB", MetricFormat.FormatBytes(1UL << 40));
    }

    [TestMethod]
    public void HistoryKeepsTheNewestMinute()
    {
        var history = new SampleHistory();
        for (var i = 0; i < SampleHistory.Length + 5; i++)
        {
            history.Add(i);
        }

        var samples = history.Snapshot();
        Assert.HasCount(SampleHistory.Length, samples);
        Assert.AreEqual(5f, samples[0]);
        Assert.AreEqual(SampleHistory.Length + 4f, samples[^1]);
    }
}
