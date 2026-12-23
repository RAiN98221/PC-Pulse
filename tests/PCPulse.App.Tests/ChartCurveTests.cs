using PCPulse.Charts;

namespace PCPulse.App.Tests;

[TestClass]
public class ChartCurveTests
{
    [TestMethod]
    public void FewerThanTwoPointsDrawNothing()
    {
        Assert.AreEqual(0, ChartCurve.Monotone([]).Length);
        Assert.AreEqual(0, ChartCurve.Monotone([new ChartPoint(0, 0)]).Length);
    }

    [TestMethod]
    public void TwoPointsMakeAStraightLine()
    {
        var segments = ChartCurve.Monotone([new ChartPoint(0, 0), new ChartPoint(10, 5)]);

        Assert.AreEqual(1, segments.Length);
        Assert.AreEqual(new ChartPoint(10, 5), segments[0].End);
    }

    [TestMethod]
    public void TheCurvePassesThroughEverySample()
    {
        ChartPoint[] points = [new(0, 10), new(10, 40), new(20, 15), new(30, 15), new(40, 90)];

        var segments = ChartCurve.Monotone(points);

        Assert.AreEqual(points.Length - 1, segments.Length);
        for (var i = 0; i < segments.Length; i++)
        {
            Assert.AreEqual(points[i + 1], segments[i].End);
        }
    }

    [TestMethod]
    public void TheCurveNeverOvershootsItsSamples()
    {
        // A spike between flat stretches: the classic case where a plain spline dips below zero.
        ChartPoint[] points = [new(0, 0), new(10, 0), new(20, 100), new(30, 0), new(40, 0), new(50, 3), new(60, 97)];

        var segments = ChartCurve.Monotone(points);

        for (var i = 0; i < segments.Length; i++)
        {
            var low = Math.Min(points[i].Y, points[i + 1].Y) - 1e-9;
            var high = Math.Max(points[i].Y, points[i + 1].Y) + 1e-9;
            for (var t = 0.0; t <= 1.0; t += 0.05)
            {
                var y = Bezier(points[i].Y, segments[i].Control1.Y, segments[i].Control2.Y, segments[i].End.Y, t);
                Assert.IsTrue(y >= low && y <= high, $"piece {i} at {t:0.00} reaches {y}");
            }
        }
    }

    [TestMethod]
    public void AFlatLineStaysFlat()
    {
        var segments = ChartCurve.Monotone([new ChartPoint(0, 7), new ChartPoint(10, 7), new ChartPoint(20, 7)]);

        foreach (var segment in segments)
        {
            Assert.AreEqual(7, segment.Control1.Y);
            Assert.AreEqual(7, segment.Control2.Y);
        }
    }

    private static double Bezier(double p0, double p1, double p2, double p3, double t)
    {
        var u = 1 - t;
        return (u * u * u * p0) + (3 * u * u * t * p1) + (3 * u * t * t * p2) + (t * t * t * p3);
    }
}
