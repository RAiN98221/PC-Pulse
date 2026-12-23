namespace PCPulse.Charts;

/// <summary>A point of a chart, in the chart's own pixels.</summary>
public readonly record struct ChartPoint(double X, double Y);

/// <summary>One cubic Bézier piece of a curve: two control points and the point it ends at.</summary>
public readonly record struct CurveSegment(ChartPoint Control1, ChartPoint Control2, ChartPoint End);

/// <summary>
/// Draws a smooth line through samples without overshooting them: a monotone cubic curve, as
/// PowerToys' charts use (its <c>ChartCurve.CreateMonotoneSegments</c>). Between two samples the
/// line never rises above the higher or dips below the lower one.
/// </summary>
public static class ChartCurve
{
    /// <summary>
    /// Returns the pieces that join <paramref name="points"/>, one per gap, starting from the
    /// first point. The points must run left to right.
    /// </summary>
    public static CurveSegment[] Monotone(IReadOnlyList<ChartPoint> points)
    {
        var n = points.Count;
        if (n < 2)
        {
            return [];
        }

        var segments = new CurveSegment[n - 1];
        if (n < 3)
        {
            // Two points make a straight line.
            segments[0] = new CurveSegment(points[0], points[1], points[1]);
            return segments;
        }

        var slopes = new double[n - 1];
        for (var i = 0; i < n - 1; i++)
        {
            slopes[i] = (points[i + 1].Y - points[i].Y) / (points[i + 1].X - points[i].X);
        }

        var tangents = new double[n];
        tangents[0] = slopes[0];
        tangents[n - 1] = slopes[n - 2];
        for (var i = 1; i < n - 1; i++)
        {
            // Flat at a peak or a dip, so the line turns exactly at the sample.
            tangents[i] = slopes[i - 1] * slopes[i] <= 0 ? 0 : (slopes[i - 1] + slopes[i]) / 2;
        }

        for (var i = 0; i < n - 1; i++)
        {
            if (slopes[i] == 0)
            {
                tangents[i] = 0;
                tangents[i + 1] = 0;
                continue;
            }

            // Fritsch–Carlson: shorten tangents that would overshoot.
            var a = tangents[i] / slopes[i];
            var b = tangents[i + 1] / slopes[i];
            var sum = (a * a) + (b * b);
            if (sum > 9)
            {
                var tau = 3 / Math.Sqrt(sum);
                tangents[i] = tau * a * slopes[i];
                tangents[i + 1] = tau * b * slopes[i];
            }
        }

        for (var i = 0; i < n - 1; i++)
        {
            var dx = (points[i + 1].X - points[i].X) / 3;
            segments[i] = new CurveSegment(
                new ChartPoint(points[i].X + dx, points[i].Y + (tangents[i] * dx)),
                new ChartPoint(points[i + 1].X - dx, points[i + 1].Y - (tangents[i + 1] * dx)),
                points[i + 1]);
        }

        return segments;
    }
}
