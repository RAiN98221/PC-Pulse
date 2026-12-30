using PCPulse.Dashboard;

namespace PCPulse.App.Tests;

[TestClass]
public class CardTextTests
{
    [TestMethod]
    [DataRow(26.6, "27%")]
    [DataRow(0.4, "0%")]
    [DataRow(99.5, "100%")]
    [DataRow(140, "100%")]
    [DataRow(-3, "0%")]
    [DataRow(double.NaN, "0%")]
    public void PercentagesAreWhole(double percent, string expected)
    {
        Assert.AreEqual(expected, CardText.Percent(percent));
    }

    [TestMethod]
    public void SpeedIsShownInGigahertz()
    {
        Assert.AreEqual("4.41 GHz", CardText.Speed(4410));
        Assert.AreEqual("0.80 GHz", CardText.Speed(799.6));
        Assert.AreEqual(string.Empty, CardText.Speed(0));
    }

    [TestMethod]
    public void StatsGiveTheAverageAndThePeak()
    {
        Assert.AreEqual("Avg 24% · Peak 54%", CardText.PercentStats(new float[] { 10, 54, 8 }));
        Assert.AreEqual(string.Empty, CardText.PercentStats([]));
    }

    [TestMethod]
    [DataRow(84.9, UsageLevel.Normal)]
    [DataRow(85, UsageLevel.Warning)]
    [DataRow(94.9, UsageLevel.Warning)]
    [DataRow(95, UsageLevel.Attention)]
    [DataRow(100, UsageLevel.Attention)]
    public void HighUsageHasTwoLevels(double percent, UsageLevel expected)
    {
        Assert.AreEqual(expected, UsageLevels.ForPercent(percent));
    }

    [TestMethod]
    public void TheSpokenReadingSaysWhenItIsHigh()
    {
        Assert.AreEqual("CPU 27 percent", CardText.PercentDescription("CPU", 27, UsageLevel.Normal));
        Assert.AreEqual("CPU 96 percent, high", CardText.PercentDescription("CPU", 96, UsageLevel.Attention));
    }
}

[TestClass]
public class CardContentTests
{
    [TestMethod]
    public void APercentageCardHasItsReadingScaleAndStatistics()
    {
        var card = CardContent.Percent("CPU", 26.6, "4.41 GHz", new float[] { 10, 54, 8 });

        Assert.AreEqual("27%", card.Reading);
        Assert.AreEqual("4.41 GHz", card.Detail);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(100, 25), card.Axis);
        Assert.AreEqual("Last 60 s", card.Span);
        Assert.AreEqual("Avg 24% · Peak 54%", card.Stats);
        Assert.AreEqual(UsageLevel.Normal, card.Level);
        Assert.AreEqual("CPU 27 percent", card.Description);
        Assert.AreEqual(1, card.Series.Count);
    }

    [TestMethod]
    public void APercentageThatStaysHighMakesTheCardBlink()
    {
        Assert.AreEqual(UsageLevel.Warning, CardContent.Percent("Memory", 87, string.Empty, Held(87)).Level);
        Assert.AreEqual(UsageLevel.Attention, CardContent.Percent("Memory", 96, string.Empty, Held(96)).Level);
        Assert.AreEqual("Memory 87 percent, high", CardContent.Percent("Memory", 87, string.Empty, Held(87)).Description);
    }

    [TestMethod]
    public void AShortSpikeDoesNotMakeTheCardBlink()
    {
        // What a disk does all day: idle, and at 100% for one half-second sample.
        var spike = Held(2);
        spike[^1] = 100;
        var card = CardContent.Percent("Disk 1 (C:) active time", 100, "Active time", spike);

        Assert.AreEqual("100%", card.Reading);
        Assert.AreEqual(UsageLevel.Normal, card.Level);
        Assert.AreEqual("Disk 1 (C:) active time 100 percent", card.Description);

        // Two seconds at 100% in an otherwise quiet five: still not high.
        var burst = Held(30);
        burst[^1] = burst[^2] = burst[^3] = burst[^4] = 100;
        Assert.AreEqual(UsageLevel.Normal, CardContent.Percent("CPU", 100, string.Empty, burst).Level);
    }

    [TestMethod]
    public void ALoadThatStaysHighKeepsBlinkingThroughADip()
    {
        var busy = Held(97);
        busy[^1] = 70;

        Assert.AreEqual(UsageLevel.Warning, CardContent.Percent("CPU", 70, string.Empty, busy).Level);
    }

    [TestMethod]
    public void TheLevelLooksAtTheLastFiveSecondsOnly()
    {
        // High a while ago, quiet for the last five seconds.
        var over = Enumerable.Repeat(100f, 50).Concat(Held(20)).ToArray();
        Assert.AreEqual(UsageLevel.Normal, UsageLevels.ForLastSeconds(over));

        // Quiet for most of the minute, high for the last five seconds.
        var started = Enumerable.Repeat(5f, 110).Concat(Held(90)).ToArray();
        Assert.AreEqual(UsageLevel.Warning, UsageLevels.ForLastSeconds(started));

        // Exactly at the level counts.
        Assert.AreEqual(UsageLevel.Warning, UsageLevels.ForLastSeconds(Held(85)));
        Assert.AreEqual(UsageLevel.Attention, UsageLevels.ForLastSeconds(Held(95)));
    }

    [TestMethod]
    public void BeforeFiveSecondsAreMeasuredNothingIsHigh()
    {
        Assert.AreEqual(UsageLevel.Normal, UsageLevels.ForLastSeconds([]));
        Assert.AreEqual(UsageLevel.Normal, UsageLevels.ForLastSeconds(Enumerable.Repeat(100f, 9).ToArray()));
        Assert.AreEqual(UsageLevel.Attention, UsageLevels.ForLastSeconds(Enumerable.Repeat(100f, 10).ToArray()));
    }

    // Five seconds of samples at one value.
    private static float[] Held(float percent) => Enumerable.Repeat(percent, UsageLevels.HeldSamples).ToArray();

    [TestMethod]
    public void ACardForTwoDisksShowsBothOnOneLevelAndOnTheirOwnGraphs()
    {
        var card = CardContent.Percents("Disk 1 (C:) active time", "C:", 3.4, new float[] { 2, 4, 3 }, "Disk 0 (D: E:)", "D:", 41.6, new float[] { 20, 60, 40 });

        Assert.AreEqual("3%", card.Reading);
        Assert.AreEqual("42%", card.SecondReading);
        Assert.IsTrue(card.HasTwoReadings);
        Assert.AreEqual(string.Empty, card.Detail);
        Assert.IsFalse(CardContent.Percent("CPU", 27, "4.41 GHz", new float[] { 27 }).HasTwoReadings);
        Assert.AreEqual("Avg C: 3% · D: 40%", card.Stats);
        Assert.AreEqual(2, card.Series.Count);
        Assert.AreEqual(PCPulse.Charts.ChartScale.Percent, card.Axis);
        Assert.AreEqual(PCPulse.Charts.ChartScale.Percent, card.SecondAxis);
        Assert.AreEqual(string.Empty, card.AxisUnit);
        Assert.AreEqual("Disk 1 (C:) active time 3 percent, Disk 0 (D: E:) 42 percent", card.Description);
        Assert.AreEqual(UsageLevel.Normal, card.Level);

        // Either disk staying busy makes the card blink.
        var busy = CardContent.Percents("Disk 1 (C:) active time", "C:", 3, Held(3), "Disk 0 (D: E:)", "D:", 100, Held(100));
        Assert.AreEqual(UsageLevel.Attention, busy.Level);
        Assert.IsTrue(busy.Description.EndsWith(", high", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ARateCardShowsEachDirectionOnItsOwnScale()
    {
        // 26 500 B/s received is 212 Kbps; 7 425 B/s sent is 59.4 Kbps. The second before
        // had 533 Kbps and 107 Kbps.
        var card = CardContent.Rates("Network", 26_500, 7_425, new float[] { 66_625, 66_625, 26_500 }, new float[] { 13_375, 13_375, 7_425 }, linkBitsPerSecond: 1e9, newestSamples: 1);

        Assert.AreEqual("↓ 212 Kbps", card.Reading);
        Assert.AreEqual("↑ 59.4 Kbps", card.SecondReading);
        Assert.AreEqual(string.Empty, card.Detail);
        Assert.AreEqual("Last 60 s", card.Span);
        Assert.AreEqual("Peak ↓ 533 Kbps · ↑ 107 Kbps", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(600, 300), card.Axis);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(120, 60), card.SecondAxis);
        Assert.AreEqual("Kbps", card.AxisUnit);
        Assert.AreEqual("Kbps", card.SecondAxisUnit);
        Assert.AreEqual(2, card.Series.Count);
        Assert.AreEqual(533f, card.Series[0][1], 0.01f);
        Assert.AreEqual(107f, card.Series[1][1], 0.01f);
        Assert.AreEqual("Network, receiving 212 Kbps, sending 59.4 Kbps", card.Description);
        Assert.AreEqual(UsageLevel.Normal, card.Level);
    }

    [TestMethod]
    public void AFastTransferSwitchesOnlyItsOwnDirectionToALargerUnit()
    {
        // 25 MB/s is 200 Mbps; 12.5 KB/s is 100 Kbps.
        var card = CardContent.Rates("Network", 25_000_000, 12_500, new float[] { 0, 25_000_000 }, new float[] { 0, 12_500 }, linkBitsPerSecond: 1e9);

        Assert.AreEqual("↓ 200 Mbps", card.Reading);
        Assert.AreEqual("↑ 100 Kbps", card.SecondReading);
        Assert.AreEqual("Last 60 s", card.Span);
        Assert.AreEqual("Peak ↓ 200 Mbps · ↑ 100 Kbps", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(200, 100), card.Axis);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(100, 50), card.SecondAxis);
        Assert.AreEqual("Mbps", card.AxisUnit);
        Assert.AreEqual("Kbps", card.SecondAxisUnit);
        Assert.AreEqual(200f, card.Series[0][1], 0.01f);
        Assert.AreEqual(100f, card.Series[1][1], 0.01f);
    }

    [TestMethod]
    public void AnIdleRateCardStillHasAScale()
    {
        var card = CardContent.Rates("Network", 0, 0, [], [], linkBitsPerSecond: 0);

        Assert.AreEqual("↓ 0.0 Kbps", card.Reading);
        Assert.AreEqual("Peak ↓ 0.0 Kbps · ↑ 0.0 Kbps", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(1, 0.5), card.Axis);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(1, 0.5), card.SecondAxis);
    }

    [TestMethod]
    public void ARateCardTakesItsScaleFromTheSecondsThatAreDrawn()
    {
        // Half a second at 2.1 Mbps and half at 0.9 Mbps is a second at 1.5 Mbps: that is the
        // step the graph draws, so the scale ends at 1.6 Mbps and not at 2.4.
        var card = CardContent.Rates("Network", 0, 0, new float[] { 262_500, 112_500, 0 }, new float[] { 0, 0, 0 }, linkBitsPerSecond: 0, newestSamples: 1);

        Assert.AreEqual(new PCPulse.Charts.ChartAxis(1.6, 0.8), card.Axis);
        Assert.AreEqual("Mbps", card.AxisUnit);
        Assert.AreEqual("Peak ↓ 1.5 Mbps · ↑ 0.0 Kbps", card.Stats);
    }

    [TestMethod]
    public void ARateCardsScaleComesDownTwentySecondsAfterABurst()
    {
        // One second at 20 Mbps, then seconds at 100 Kbps: two samples a second, the newest
        // second being its latest sample.
        static float[] After(int quietSeconds) =>
            [2_500_000, 2_500_000, .. Enumerable.Repeat(12_500f, (quietSeconds - 1) * 2), 12_500, 12_500];

        // While the burst is among the newest 20 seconds, it sets the scale.
        var card = CardContent.Rates("Network", 12_500, 0, After(19), new float[40], linkBitsPerSecond: 0);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(20, 10), card.Axis);
        Assert.AreEqual("Mbps", card.AxisUnit);

        // A second later it doesn't: the scale fits what came after, the burst stands above
        // it, and it is still the minute's peak.
        card = CardContent.Rates("Network", 12_500, 0, After(20), new float[42], linkBitsPerSecond: 0);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(100, 50), card.Axis);
        Assert.AreEqual("Kbps", card.AxisUnit);
        Assert.AreEqual(20_000f, card.Series[0][0], 0.5f);
        Assert.AreEqual("Peak ↓ 20.0 Mbps · ↑ 0.0 Kbps", card.Stats);
    }

    [TestMethod]
    public void AScaleThatReachesTheNextUnitIsWrittenInIt()
    {
        // 850 Kbps gets a top of 1 Mbps, which is not written 1000 Kbps.
        var card = CardContent.Rates("Network", 0, 0, new float[] { 106_250, 106_250, 0 }, new float[] { 0, 0, 0 }, linkBitsPerSecond: 0, newestSamples: 1);

        Assert.AreEqual(new PCPulse.Charts.ChartAxis(1, 0.5), card.Axis);
        Assert.AreEqual("Mbps", card.AxisUnit);
        Assert.AreEqual(0.85f, card.Series[0][0], 0.001f);
        Assert.AreEqual("Peak ↓ 850 Kbps · ↑ 0.0 Kbps", card.Stats);
    }

    [TestMethod]
    public void ALinkThatStaysNearlyFullMakesTheCardBlink()
    {
        // A 100 Mbps link carries 12.5 MB a second; 11 MB down and 0.25 MB up is 90% of it.
        var card = CardContent.Rates("Network", 11_000_000, 250_000, Held(11_000_000), Held(250_000), linkBitsPerSecond: 100e6);

        Assert.AreEqual(UsageLevel.Warning, card.Level);
        Assert.IsTrue(card.Description.EndsWith(", high", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheConnectionIsFullAt100MbpsWhateverTheAdaptersLinkIs()
    {
        // The adapter's link to the router is 1 Gbps, the line behind it 100 Mbps: 90 Mbps is nearly all of it.
        Assert.AreEqual(UsageLevel.Warning, CardContent.Rates("Network", 11_000_000, 250_000, Held(11_000_000), Held(250_000), linkBitsPerSecond: 1e9).Level);

        // 96 Mbps and more is the higher level, 80 Mbps is neither.
        Assert.AreEqual(UsageLevel.Attention, CardContent.Rates("Network", 12_000_000, 0, Held(12_000_000), Held(0), linkBitsPerSecond: 1e9).Level);
        Assert.AreEqual(UsageLevel.Normal, CardContent.Rates("Network", 10_000_000, 0, Held(10_000_000), Held(0), linkBitsPerSecond: 1e9).Level);

        // The same for a link whose speed isn't known, as with all adapters together.
        Assert.AreEqual(UsageLevel.Warning, CardContent.Rates("Network", 11_000_000, 0, Held(11_000_000), Held(0), linkBitsPerSecond: 0).Level);

        // A link slower than the connection is full sooner: 9 Mbps of 10.
        Assert.AreEqual(UsageLevel.Warning, CardContent.Rates("Network", 1_125_000, 0, Held(1_125_000), Held(0), linkBitsPerSecond: 10e6).Level);
    }

    [TestMethod]
    public void AShortBurstOnTheLinkDoesNotMakeTheCardBlink()
    {
        var received = Held(20_000);
        received[^1] = 12_500_000;
        var card = CardContent.Rates("Network", 12_500_000, 0, received, Held(0), linkBitsPerSecond: 100e6);

        Assert.AreEqual(UsageLevel.Normal, card.Level);
    }

    [TestMethod]
    public void ACardWithNothingToMeasureSaysSo()
    {
        var card = CardContent.Unavailable("GPU", "No GPU found");

        Assert.AreEqual("—", card.Reading);
        Assert.AreEqual("No GPU found", card.Detail);
        Assert.AreEqual(0, card.Series.Count);
        Assert.AreEqual(UsageLevel.Normal, card.Level);
    }

    [TestMethod]
    public void MemoryIsShownInGigabytes()
    {
        Assert.AreEqual("22.8 / 63.7 GB", CardText.MemoryInUse(24_481_313_587, 68_397_355_827));
    }
}
