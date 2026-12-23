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
    [DataRow(0.4)]
    [DataRow(9)]
    [DataRow(34)]
    [DataRow(54)]
    [DataRow(76)]
    [DataRow(100)]
    [DataRow(double.NaN)]
    public void APercentageCardAlwaysRunsFromZeroToOneHundred(double peak)
    {
        Assert.AreEqual(new ChartAxis(100, 25), ChartScale.ForCard(peak, percent: true));
    }

    [TestMethod]
    [DataRow(4, 5, 2.5)]
    [DataRow(7.1, 10, 5)]
    [DataRow(37, 50, 25)]
    [DataRow(200, 300, 100)]
    [DataRow(1800, 3000, 1000)]
    public void ARateCardLeavesRoomAboveThePeak(double peak, double max, double step)
    {
        Assert.AreEqual(new ChartAxis(max, step), ChartScale.ForCard(peak, percent: false));
    }

    [TestMethod]
    public void ARateNeverRunsAlongTheTopOfACard()
    {
        foreach (var peak in new[] { 0.02, 0.7, 3.3, 47, 533, 1800, 96000 })
        {
            var axis = ChartScale.ForCard(peak, percent: false);
            Assert.IsTrue(peak <= (axis.Max * 0.8) + 1e-9, $"A peak of {peak} got a top of {axis.Max}.");
            Assert.IsTrue(axis.Ticks().Count is 3 or 4, $"A peak of {peak} got {axis.Ticks().Count} lines.");
        }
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
        CollectionAssert.AreEqual(new double[] { 0, 25, 50, 75, 100 }, ChartScale.ForCard(54, percent: true).Ticks().ToArray());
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
