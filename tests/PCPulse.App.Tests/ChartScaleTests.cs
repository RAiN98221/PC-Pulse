using PCPulse.Charts;

namespace PCPulse.App.Tests;

[TestClass]
public class ChartScaleTests
{
    [TestMethod]
    [DataRow(27, 25)]
    [DataRow(17.5, 20)]
    [DataRow(7.35, 5)]
    [DataRow(48, 50)]
    [DataRow(0.3, 0.25)]
    [DataRow(130, 100)]
    public void NiceNumberRoundsToTheNearestRoundStep(double value, double expected)
    {
        Assert.AreEqual(expected, ChartScale.NiceNumber(value, round: true), 1e-9);
    }

    [TestMethod]
    [DataRow(1.1, 2)]
    [DataRow(2.1, 2.5)]
    [DataRow(2.6, 5)]
    [DataRow(51, 100)]
    public void NiceNumberWithoutRoundingGoesUp(double value, double expected)
    {
        Assert.AreEqual(expected, ChartScale.NiceNumber(value, round: false), 1e-9);
    }

    [TestMethod]
    public void NiceNumberOfNothingIsOne()
    {
        Assert.AreEqual(1, ChartScale.NiceNumber(0, round: true));
        Assert.AreEqual(1, ChartScale.NiceNumber(double.NaN, round: true));
    }

    [TestMethod]
    [DataRow(54, 75, 25)]
    [DataRow(35, 40, 20)]
    [DataRow(14.7, 15, 5)]
    [DataRow(26, 30, 10)]
    [DataRow(50, 50, 25)]
    public void ACardAxisEndsJustPastThePeak(double peak, double max, double step)
    {
        Assert.AreEqual(new ChartAxis(max, step), ChartScale.ForCard(peak, percent: true));
    }

    [TestMethod]
    public void AnIdlePercentageAxisStillReachesTen()
    {
        Assert.AreEqual(new ChartAxis(10, 5), ChartScale.ForCard(0.4, percent: true));
        Assert.AreEqual(new ChartAxis(10, 5), ChartScale.ForCard(double.NaN, percent: true));
    }

    [TestMethod]
    [DataRow(96)]
    [DataRow(100)]
    [DataRow(76)]
    public void APercentageAxisNeverPassesOneHundred(double peak)
    {
        Assert.AreEqual(new ChartAxis(100, 50), ChartScale.ForCard(peak, percent: true));
    }

    [TestMethod]
    public void ARateAxisHasNoCeiling()
    {
        Assert.AreEqual(new ChartAxis(750, 250), ChartScale.ForCard(533, percent: false));
        Assert.AreEqual(new ChartAxis(1, 0.5), ChartScale.ForCard(0, percent: false));
    }

    [TestMethod]
    public void TicksRunFromZeroToTheTop()
    {
        CollectionAssert.AreEqual(new double[] { 0, 25, 50, 75 }, ChartScale.ForCard(54, percent: true).Ticks().ToArray());
        CollectionAssert.AreEqual(new double[] { 0, 2.5, 5, 7.5 }, new ChartAxis(7.5, 2.5).Ticks().ToArray());
        Assert.AreEqual(0, new ChartAxis(0, 0).Ticks().Count);
    }

    [TestMethod]
    [DataRow(0, "0")]
    [DataRow(25, "25")]
    [DataRow(2.5, "2.5")]
    [DataRow(750, "750")]
    [DataRow(1000, "1K")]
    [DataRow(1500, "1.5K")]
    public void AxisNumbersAreShort(double value, string expected)
    {
        Assert.AreEqual(expected, ChartScale.CompactNumber(value));
    }
}
