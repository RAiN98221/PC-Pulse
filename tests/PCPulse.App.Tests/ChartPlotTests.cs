using PCPulse.Charts;

namespace PCPulse.App.Tests;

[TestClass]
public class ChartPlotTests
{
    // A dashboard card's chart: 524 × 138 at 2.6 times PowerToys' size.
    private static readonly ChartPlot Card = ChartPlot.Create(524, 138, 2.6);

    [TestMethod]
    public void ThePlotLeavesHeadroomAndRoomForTheDot()
    {
        Assert.AreEqual(15.6, Card.Top, 1e-9);
        Assert.AreEqual(135.4, Card.Bottom, 1e-9);
        Assert.AreEqual(10.4, Card.RightInset, 1e-9);
        Assert.AreEqual(20.8, ChartPlot.Create(524, 138, 2.6, compact: false).RightInset, 1e-9);
    }

    [TestMethod]
    public void ValuesMapFromTheBottomToTheTop()
    {
        Assert.AreEqual(Card.Bottom, Card.MapY(0, 75), 1e-9);
        Assert.AreEqual(Card.Top, Card.MapY(75, 75), 1e-9);
        Assert.AreEqual((Card.Top + Card.Bottom) / 2, Card.MapY(37.5, 75), 1e-9);
    }

    [TestMethod]
    public void ValuesOffTheAxisStayInsideThePlot()
    {
        Assert.AreEqual(Card.Top, Card.MapY(120, 75), 1e-9);
        Assert.AreEqual(Card.Bottom, Card.MapY(-5, 75), 1e-9);
        Assert.AreEqual(Card.Bottom, Card.MapY(float.NaN, 75), 1e-9);
        Assert.AreEqual(Card.Bottom, Card.MapY(10, 0), 1e-9);
    }

    [TestMethod]
    public void AFullMinuteSpansThePlot()
    {
        var points = Card.MapPoints(new float[ChartPlot.Slots], 100);

        Assert.AreEqual(ChartPlot.Slots, points.Length);
        Assert.AreEqual(0, points[0].X, 1e-9);
        Assert.AreEqual(524 - 10.4, points[^1].X, 1e-9);
    }

    [TestMethod]
    public void FewerSamplesSitAtTheRight()
    {
        var points = Card.MapPoints(new float[] { 1, 2, 3 }, 100);

        Assert.AreEqual(3, points.Length);
        Assert.AreEqual(524 - 10.4, points[^1].X, 1e-9);
        Assert.IsTrue(points[0].X > 480);
    }

    [TestMethod]
    public void OnlyTheNewestMinuteIsDrawn()
    {
        var values = Enumerable.Range(0, ChartPlot.Slots + 15).Select(static i => i / 2f).ToArray();

        var points = Card.MapPoints(values, 100);

        Assert.AreEqual(ChartPlot.Slots, points.Length);
        Assert.AreEqual(Card.MapY(7.5, 100), points[0].Y, 1e-9);
        Assert.AreEqual(Card.MapY((ChartPlot.Slots + 14) / 2f, 100), points[^1].Y, 1e-9);
    }

    [TestMethod]
    public void NoSamplesDrawNothing()
    {
        Assert.AreEqual(0, Card.MapPoints([], 100).Length);
    }
}
