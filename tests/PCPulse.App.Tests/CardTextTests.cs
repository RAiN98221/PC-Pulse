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
