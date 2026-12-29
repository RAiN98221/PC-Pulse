using System.Text;
using PCPulse.Charts;
using PCPulse.Dashboard;

namespace PCPulse.App.Tests;

[TestClass]
public class PathTextTests
{
    [TestMethod]
    public void NoRectanglesAreNoPathData()
    {
        Assert.AreEqual(string.Empty, PathText.Of([]));
    }

    [TestMethod]
    public void EachRectangleIsAClosedFigureAndOverlapsAreFilled()
    {
        var data = PathText.Of([new GraphRect(0, 10, 40, 3), new GraphRect(38.5, 4, 3, 9)]);

        Assert.AreEqual("F1M0,10h40v3h-40zM38.5,4h3v9h-3z", data);
    }

    [TestMethod]
    [DataRow(0, "0")]
    [DataRow(12, "12")]
    [DataRow(-12, "-12")]
    [DataRow(1.5, "1.5")]
    [DataRow(-0.75, "-0.75")]
    [DataRow(2.0004, "2")]
    [DataRow(2.0006, "2.001")]
    [DataRow(0.05, "0.05")]
    [DataRow(-0.0001, "0")]
    public void ALengthIsWrittenToAThousandthWithoutNeedlessPlaces(double value, string expected)
    {
        Assert.AreEqual(expected, PathText.Number(new StringBuilder(), value).ToString());
    }
}

[TestClass]
public class PulseCurveTests
{
    private static readonly PulseCurve Blink = new(1200, 1, 0.35);

    [TestMethod]
    public void AFadeStartsFullIsLowestHalfWayAndComesBack()
    {
        Assert.AreEqual(1, Blink.At(0));
        Assert.AreEqual(0.35, Blink.At(600));
        Assert.AreEqual(1, Blink.At(1200));
    }

    [TestMethod]
    public void AFadeIsSlowAtItsEndsAndFastBetweenThem()
    {
        // A quarter of the way it is half-way down; near the start it has hardly moved.
        Assert.AreEqual(0.675, Blink.At(300), 0.0005);
        Assert.IsTrue(Blink.At(60) > 0.98);
        Assert.AreEqual(Blink.At(300), Blink.At(900));
    }

    [TestMethod]
    public void AFadeRepeatsAndCountsBackwardsToo()
    {
        Assert.AreEqual(Blink.At(250), Blink.At(250 + (5 * 1200)));
        Assert.AreEqual(Blink.At(950), Blink.At(-250));
    }

    [TestMethod]
    public void AFadeCanGoUpAsACardsWarningTintDoes()
    {
        var tint = new PulseCurve(1200, 0, 1);

        Assert.AreEqual(0, tint.At(0));
        Assert.AreEqual(1, tint.At(600));
    }
}
