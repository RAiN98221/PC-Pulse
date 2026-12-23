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
    public void AHighPercentageMakesTheCardBlink()
    {
        Assert.AreEqual(UsageLevel.Warning, CardContent.Percent("Memory", 87, string.Empty, []).Level);
        Assert.AreEqual(UsageLevel.Attention, CardContent.Percent("Memory", 96, string.Empty, []).Level);
    }

    [TestMethod]
    public void ARateCardShowsBothDirectionsInOneUnit()
    {
        // 26 500 B/s received is 212 Kbps; 7 425 B/s sent is 59.4 Kbps.
        var card = CardContent.Rates("Network", 26_500, 7_425, new float[] { 12_500, 66_625, 26_500 }, new float[] { 2_500, 13_375, 7_425 }, usedPercent: 0.02);

        Assert.AreEqual("↓ 212 Kbps", card.Reading);
        Assert.AreEqual("↑ 59.4 Kbps", card.Detail);
        Assert.AreEqual("Last 60 s · Kbps", card.Span);
        Assert.AreEqual("Peak ↓ 533 · ↑ 107", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(750, 250), card.Axis);
        Assert.AreEqual(2, card.Series.Count);
        Assert.AreEqual(533f, card.Series[0][1], 0.01f);
        Assert.AreEqual(107f, card.Series[1][1], 0.01f);
        Assert.AreEqual("Network, receiving 212 Kbps, sending 59.4 Kbps", card.Description);
        Assert.AreEqual(UsageLevel.Normal, card.Level);
    }

    [TestMethod]
    public void AFastTransferSwitchesTheChartToALargerUnit()
    {
        // 25 MB/s is 200 Mbps.
        var card = CardContent.Rates("Network", 25_000_000, 125_000, new float[] { 0, 25_000_000 }, new float[] { 0, 125_000 }, usedPercent: 20);

        Assert.AreEqual("↓ 200 Mbps", card.Reading);
        Assert.AreEqual("↑ 1.0 Mbps", card.Detail);
        Assert.AreEqual("Last 60 s · Mbps", card.Span);
        Assert.AreEqual("Peak ↓ 200 · ↑ 1", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(300, 100), card.Axis);
    }

    [TestMethod]
    public void AnIdleRateCardStillHasAScale()
    {
        var card = CardContent.Rates("Network", 0, 0, [], [], usedPercent: 0);

        Assert.AreEqual("↓ 0.0 Kbps", card.Reading);
        Assert.AreEqual("Peak ↓ 0 · ↑ 0", card.Stats);
        Assert.AreEqual(new PCPulse.Charts.ChartAxis(1, 0.5), card.Axis);
    }

    [TestMethod]
    public void ANearlyFullLinkMakesTheCardBlink()
    {
        var card = CardContent.Rates("Network", 1, 1, [], [], usedPercent: 90);

        Assert.AreEqual(UsageLevel.Warning, card.Level);
        Assert.IsTrue(card.Description.EndsWith(", high", StringComparison.Ordinal));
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
