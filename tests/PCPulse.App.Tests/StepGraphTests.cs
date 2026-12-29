using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.App.Tests;

[TestClass]
public class StepSecondsTests
{
    [TestMethod]
    public void TheNumberOfSamplesTakenSaysHowFarTheNewestSecondIs()
    {
        Assert.AreEqual(1, StepSeconds.NewestSamples(1));
        Assert.AreEqual(2, StepSeconds.NewestSamples(2));
        Assert.AreEqual(1, StepSeconds.NewestSamples(3));
        Assert.AreEqual(2, StepSeconds.NewestSamples(120));
        Assert.AreEqual(2, StepSeconds.NewestSamples(0));
    }

    [TestMethod]
    public void ASecondThatIsOverIsTheAverageOfItsSamples()
    {
        // Three whole seconds and a newest one with both its samples.
        var seconds = StepSeconds.From([10, 20, 30, 50, 0, 100, 7, 9], newestSamples: 2);

        CollectionAssert.AreEqual(new[] { 15f, 40f, 50f, 9f }, seconds);
    }

    [TestMethod]
    public void TheNewestSecondIsItsLatestSampleSoTheGraphEndsAtTheReading()
    {
        CollectionAssert.AreEqual(new[] { 15f, 40f, 50f, 7f }, StepSeconds.From([10, 20, 30, 50, 0, 100, 7], newestSamples: 1));
    }

    [TestMethod]
    public void TheSecondsDoNotChangeWhenASampleIsAdded()
    {
        // The same samples grouped after one more arrives: every finished second keeps its value.
        var before = StepSeconds.From([10, 20, 30, 50, 4], newestSamples: 1);
        var after = StepSeconds.From([10, 20, 30, 50, 4, 8], newestSamples: 2);

        CollectionAssert.AreEqual(new[] { 15f, 40f, 4f }, before);
        CollectionAssert.AreEqual(new[] { 15f, 40f, 8f }, after);
    }

    [TestMethod]
    public void AFullHistoryGivesAMinuteAndDropsTheHalfSecondBeforeIt()
    {
        var samples = Enumerable.Range(0, SampleHistory.Length).Select(i => (float)i).ToArray();

        var even = StepSeconds.From(samples, newestSamples: 2);
        Assert.HasCount(60, even);
        Assert.AreEqual(0.5f, even[0]);
        Assert.AreEqual(119f, even[^1]);

        // One sample into a new second, the oldest sample has no partner left and is not drawn.
        var odd = StepSeconds.From(samples, newestSamples: 1);
        Assert.HasCount(60, odd);
        Assert.AreEqual(1.5f, odd[0]);
        Assert.AreEqual(117.5f, odd[^2]);
        Assert.AreEqual(119f, odd[^1]);
    }

    [TestMethod]
    public void NoSamplesGiveNoSecondsAndSamplesThatAreNotNumbersAreLeftOut()
    {
        Assert.IsEmpty(StepSeconds.From([], 2));
        CollectionAssert.AreEqual(new[] { 30f, 5f }, StepSeconds.From([float.NaN, 30, 5], newestSamples: 1));
        Assert.IsTrue(float.IsNaN(StepSeconds.From([float.NaN, float.NaN, 5], newestSamples: 1)[0]));
    }
}

[TestClass]
public class StepGraphLayoutTests
{
    // A card's graph.
    private const double Width = 524, Height = 138;

    [TestMethod]
    public void AValueIsDrawnWithItsWholeTraceInsideTheGraph()
    {
        Assert.AreEqual(136, StepGraphLayout.MapY(0, 100, Height));
        Assert.AreEqual(69, StepGraphLayout.MapY(50, 100, Height));
        Assert.AreEqual(2, StepGraphLayout.MapY(100, 100, Height));
        Assert.AreEqual(2, StepGraphLayout.MapY(250, 100, Height));
        Assert.AreEqual(136, StepGraphLayout.MapY(double.NaN, 100, Height));
        Assert.AreEqual(136, StepGraphLayout.MapY(50, 0, Height));
    }

    [TestMethod]
    public void TheDottedRowsAreAtEveryQuarterWithADotForEachSecond()
    {
        var dots = StepGraphLayout.DottedRows(Width, Height);

        Assert.HasCount(5 * 60, dots);
        CollectionAssert.AreEqual(new[] { 0d, 34, 68, 103, 136 }, dots.Select(dot => dot.Y).Distinct().ToArray());
        Assert.IsTrue(dots.All(dot => dot is { Width: 3, Height: 2 } && dot.X >= 0 && dot.Right <= Width));
        Assert.IsTrue(dots.All(dot => dot.X == Math.Floor(dot.X)));

        // A small graph has a dot for every third second.
        Assert.HasCount(5 * 20, StepGraphLayout.DottedRows(236, 72, every: 3));
    }

    [TestMethod]
    public void ATraceIsFlatForEachSecondAndJoinedByUprightPieces()
    {
        var seconds = Enumerable.Repeat(25f, 30).Concat(Enumerable.Repeat(75f, 30)).ToArray();

        var trace = StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: true);

        // 59 flat pieces (the newest second is the square) and one step up in the middle.
        var flat = trace.Line.Where(piece => piece.Height == StepGraphLayout.Trace).ToArray();
        var upright = trace.Line.Where(piece => piece.Height > StepGraphLayout.Trace).ToArray();
        Assert.HasCount(59, flat);
        Assert.HasCount(1, upright);
        Assert.AreEqual(0, flat[0].X);
        Assert.IsTrue(flat.Take(30).All(piece => piece.Y == 102));
        Assert.IsTrue(flat.Skip(30).All(piece => piece.Y == 33));

        // The step joins the two levels, a trace thick, where the second half starts.
        Assert.AreEqual(new GraphRect(262 - 2, 33, 4, 73), upright[0]);

        // Pieces meet edge to edge on whole pixels.
        for (var i = 1; i < flat.Length; i++)
        {
            Assert.AreEqual(flat[i - 1].Right, flat[i].X);
        }

        // The square is on the newest value at the right edge.
        Assert.AreEqual(new GraphRect(Width - 12, 35 - 6, 12, 12), trace.Now);
    }

    [TestMethod]
    public void ScanLinesFillTheRoomUnderTheTraceAndKeepClearOfIt()
    {
        var seconds = Enumerable.Repeat(25f, 30).Concat(Enumerable.Repeat(75f, 30)).ToArray();

        var trace = StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: true);

        // Lines every 6 from 3 above the bottom; under the low half only those below its trace.
        Assert.IsTrue(trace.Scan.All(line => line.Height == 2 && (Height - 3 - line.Y) % 6 == 0));
        Assert.IsTrue(trace.Scan.Where(line => line.X == 0).All(line => line.Y >= 104 + 4));
        Assert.IsTrue(trace.Scan.All(line => line.Y >= 35 + 4));
        Assert.AreEqual(135, trace.Scan.Max(line => line.Y));

        // A line that runs under both halves is one piece as far as the newest second, which has its own.
        var newestEdge = trace.NewestScan[0].X;
        Assert.IsTrue(trace.OlderScan.Any(line => line.X == 0 && line.Right == newestEdge));
        Assert.IsTrue(trace.NewestScan.All(line => line.X == newestEdge && line.Right == Width));

        // A second series on the same graph has no scan lines.
        Assert.IsEmpty(StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: false).Scan);
    }

    [TestMethod]
    public void ASampleWithinASecondChangesOnlyTheNewestSecondsShapes()
    {
        var seconds = Enumerable.Range(0, 60).Select(static second => (float)(second * 7 % 90)).ToArray();
        var before = StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: true);

        // The next sample of the same second: the newest value moves, the seconds before it stay.
        seconds[^1] = 95;
        var after = StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: true);

        CollectionAssert.AreEqual(before.OlderLine.ToArray(), after.OlderLine.ToArray());
        CollectionAssert.AreEqual(before.OlderScan.ToArray(), after.OlderScan.ToArray());
        CollectionAssert.AreNotEqual(before.NewestLine.ToArray(), after.NewestLine.ToArray());
        Assert.AreNotEqual(before.Now, after.Now);

        // The newest second's shapes are few: its flat piece and the piece that joins it, and
        // its scan lines; nothing of them lies left of where the upright piece stands.
        Assert.IsTrue(after.NewestLine.Count <= 2);
        var edge = after.OlderLine.Where(static piece => piece.Height == StepGraphLayout.Trace).Max(static piece => piece.Right);
        Assert.IsTrue(after.NewestLine.All(piece => piece.X >= edge - StepGraphLayout.Trace));
        Assert.IsTrue(after.NewestScan.All(line => line.X == edge && line.Right == Width));
        Assert.IsTrue(after.OlderScan.All(line => line.Right <= edge));
    }

    [TestMethod]
    public void TheOlderAndTheNewestShapesTogetherAreTheWholeTrace()
    {
        var seconds = Enumerable.Repeat(25f, 30).Concat(Enumerable.Repeat(75f, 30)).ToArray();
        var trace = StepGraphLayout.TraceOf(seconds, 100, Width, Height, scan: true);

        Assert.HasCount(trace.OlderLine.Count + trace.NewestLine.Count, trace.Line);
        Assert.HasCount(trace.OlderScan.Count + trace.NewestScan.Count, trace.Scan);

        // Every scan row covers each second it is under exactly once, with no gap at the newest second.
        foreach (var row in trace.Scan.GroupBy(static line => line.Y))
        {
            var pieces = row.OrderBy(static line => line.X).ToArray();
            for (var i = 1; i < pieces.Length; i++)
            {
                Assert.IsTrue(pieces[i - 1].Right <= pieces[i].X);
            }
        }

        // The lowest row runs under everything: the two parts meet and reach both edges.
        var lowest = trace.Scan.Where(line => line.Y == trace.Scan.Max(static each => each.Y)).OrderBy(static line => line.X).ToArray();
        Assert.HasCount(2, lowest);
        Assert.AreEqual(0, lowest[0].X);
        Assert.AreEqual(lowest[0].Right, lowest[1].X);
        Assert.AreEqual(Width, lowest[1].Right);

        // A single second is all newest.
        var one = StepGraphLayout.TraceOf([50], 100, Width, Height, scan: true);
        Assert.IsEmpty(one.OlderLine);
        Assert.IsEmpty(one.OlderScan);
        Assert.IsNotEmpty(one.NewestScan);
    }

    [TestMethod]
    public void FewerThanAMinuteOfSecondsSitAtTheRight()
    {
        var trace = StepGraphLayout.TraceOf([10, 10, 10], 100, 600, 100, scan: false);

        // Seconds are 10 wide; three of them start 30 from the right edge.
        Assert.AreEqual(570, trace.Line.Min(piece => piece.X));
        Assert.AreEqual(588, trace.Now!.Value.X);
        Assert.AreSame(StepTrace.None, StepGraphLayout.TraceOf([], 100, 600, 100, scan: true));
    }

    [TestMethod]
    public void ALevelBarIsLitUpToTheReadingAndUnlitAfterIt()
    {
        var bar = StepGraphLayout.LevelBar(176, 0.5, 0.8);

        // The trace ends in the square at the reading; four faint lines run beside it.
        Assert.AreEqual(new GraphRect(0, 10, 88 - 12, 4), bar.Line);
        Assert.AreEqual(new GraphRect(88 - 12, 6, 12, 12), bar.Now);
        CollectionAssert.AreEqual(new[] { 0d, 5, 17, 22 }, bar.Dim.Select(line => line.Y).ToArray());
        Assert.IsTrue(bar.Dim.All(line => line is { X: 0, Width: 88, Height: 2 }));

        // The rest of the scale keeps the same lines and the trace, unlit.
        Assert.HasCount(5, bar.Unlit);
        Assert.IsTrue(bar.Unlit.All(line => line is { X: 88, Width: 88 }));

        // The tick at the warning level is the bar's full height.
        Assert.AreEqual(new GraphRect(139, 0, 3, 24), bar.Mark);
    }

    [TestMethod]
    public void ALevelBarAlwaysShowsItsSquareAndAnUnreadableOneIsAllUnlit()
    {
        var low = StepGraphLayout.LevelBar(176, 0, null);
        Assert.IsNull(low.Line);
        Assert.AreEqual(new GraphRect(0, 6, 12, 12), low.Now);
        Assert.IsNull(low.Mark);

        var full = StepGraphLayout.LevelBar(176, 1.4, 1);
        Assert.IsEmpty(full.Unlit);
        Assert.AreEqual(176, full.Now!.Value.Right);
        Assert.AreEqual(176, full.Mark!.Value.Right);

        var unreadable = StepGraphLayout.LevelBar(176, null, 0.8);
        Assert.IsNull(unreadable.Now);
        Assert.IsNull(unreadable.Line);
        Assert.IsEmpty(unreadable.Dim);
        Assert.IsTrue(unreadable.Unlit.All(line => line is { X: 0, Width: 176 }));
        Assert.IsNotNull(unreadable.Mark);
    }

    [TestMethod]
    public void APartsBarGivesEachAmountItsOwnTraceWithAGapBeforeTheNext()
    {
        var bar = StepGraphLayout.PartsBar(1000, [300, 100, 400], 1000);

        // The first amount ends in the square; each one stops 4 short of where the next starts.
        Assert.AreEqual(new GraphRect(0, 10, 284, 4), bar.Parts[0].Line);
        Assert.AreEqual(new GraphRect(284, 6, 12, 12), bar.Now);
        Assert.AreEqual(new GraphRect(300, 10, 96, 4), bar.Parts[1].Line);
        Assert.AreEqual(new GraphRect(400, 10, 396, 4), bar.Parts[2].Line);
        Assert.IsTrue(bar.Parts[1].Dim.All(line => line is { X: 300, Width: 96, Height: 2 }));
        CollectionAssert.AreEqual(new[] { 0d, 5, 17, 22 }, bar.Parts[2].Dim.Select(line => line.Y).ToArray());

        // What is left of the total keeps the lines and the trace, unlit.
        Assert.HasCount(5, bar.Unlit);
        Assert.IsTrue(bar.Unlit.All(line => line is { X: 800, Width: 200 }));
    }

    [TestMethod]
    public void ASmallAmountOfAPartsBarStillShowsAndOneOfNothingDoesNot()
    {
        var small = StepGraphLayout.PartsBar(1000, [300, 1, 400], 1000);
        Assert.AreEqual(new GraphRect(300, 10, 2, 4), small.Parts[1].Line);
        Assert.AreEqual(new GraphRect(306, 10, 391, 4), small.Parts[2].Line);

        var none = StepGraphLayout.PartsBar(1000, [300, 0, 400], 1000);
        Assert.AreSame(BarPart.None, none.Parts[1]);
        Assert.AreEqual(new GraphRect(300, 10, 396, 4), none.Parts[2].Line);

        // Amounts that fill the total leave nothing unlit, and stay inside the bar.
        var full = StepGraphLayout.PartsBar(1000, [600, 600], 1000);
        Assert.IsEmpty(full.Unlit);
        Assert.IsTrue(full.Parts.All(part => part.Line is null || part.Line.Value.Right <= 1000));

        // Without a total there is nothing to share out: the whole bar is unlit.
        var unknown = StepGraphLayout.PartsBar(1000, [300, 100], 0);
        Assert.IsNull(unknown.Now);
        Assert.IsTrue(unknown.Parts.All(part => ReferenceEquals(part, BarPart.None)));
        Assert.IsTrue(unknown.Unlit.All(line => line is { X: 0, Width: 1000 }));
    }

    [TestMethod]
    public void AColumnIsATraceAtItsValueWithLinesLitUnderItAndUnlitAboveIt()
    {
        var columns = StepGraphLayout.Columns([50f, 0f, 100f, float.NaN], 400, 150);

        // A column fills two thirds of its slot, at most 48, in the middle of it.
        Assert.AreEqual(new GraphRect(26, 73, 48, 4), columns.Line[0]);
        Assert.AreEqual(new GraphRect(126, 146, 48, 4), columns.Line[1]);
        Assert.AreEqual(new GraphRect(226, 0, 48, 4), columns.Line[2]);
        Assert.AreEqual(columns.Line[1].Y, columns.Line[3].Y);

        // Half way up: twelve lines under the trace, twelve above, and none touching it.
        var lit = columns.Dim.Where(line => line.X == 26).ToArray();
        var unlit = columns.Unlit.Where(line => line.X == 26).ToArray();
        Assert.HasCount(12, lit);
        Assert.HasCount(12, unlit);
        Assert.AreEqual(81, lit.Min(line => line.Y));
        Assert.AreEqual(69, unlit.Max(line => line.Y));

        // Nothing at all leaves every line unlit; everything lights every line that fits under the trace.
        Assert.AreEqual(0, columns.Dim.Count(line => line.X == 126));
        Assert.AreEqual(24, columns.Unlit.Count(line => line.X == 126));
        Assert.AreEqual(24, columns.Dim.Count(line => line.X == 226));
        Assert.AreEqual(0, columns.Unlit.Count(line => line.X == 226));
    }

    [TestMethod]
    public void ColumnsShareTheWidthAndTheirLabelsKeepTheirDistance()
    {
        var columns = StepGraphLayout.Columns(new float[16], 1148, 150);
        Assert.HasCount(16, columns.Line);
        Assert.IsTrue(columns.Line.All(line => line.Width == 47));
        Assert.IsTrue(columns.Line[^1].Right <= 1148);

        Assert.AreEqual(1, StepGraphLayout.ColumnLabelEvery(8, 1148));
        Assert.AreEqual(1, StepGraphLayout.ColumnLabelEvery(16, 1148));
        Assert.AreEqual(1, StepGraphLayout.ColumnLabelEvery(24, 1148));
        Assert.AreEqual(2, StepGraphLayout.ColumnLabelEvery(32, 1148));
        Assert.AreEqual(3, StepGraphLayout.ColumnLabelEvery(64, 1148));
        Assert.AreEqual(1, StepGraphLayout.ColumnLabelEvery(0, 1148));
        Assert.IsEmpty(StepGraphLayout.Columns([], 1148, 150).Line);
    }

    [TestMethod]
    public void ALevelLineHasADashInTheMiddleOfEachSecond()
    {
        var line = StepGraphLayout.LevelLine(0.8, 942, 156);

        Assert.HasCount(60, line);
        Assert.IsTrue(line.All(dash => dash is { Y: 30, Width: 6, Height: 2 }));
        Assert.AreEqual(5, line[0].X);
        Assert.IsTrue(line[^1].Right <= 942);

        // The line stays inside the graph at both ends of the scale.
        Assert.AreEqual(0, StepGraphLayout.LevelLine(1, 942, 156)[0].Y);
        Assert.AreEqual(154, StepGraphLayout.LevelLine(0, 942, 156)[0].Y);
        Assert.IsEmpty(StepGraphLayout.LevelLine(double.NaN, 942, 156));
    }
}

[TestClass]
public class ReadoutTextTests
{
    [TestMethod]
    public void AReadingIsSplitIntoItsNumbersAndTheTextAroundThem()
    {
        Assert.AreEqual(new ReadoutText(string.Empty, "27", "%", string.Empty, string.Empty), ReadoutText.Split("27%"));
        Assert.AreEqual(new ReadoutText(string.Empty, "4.41", " GHz", string.Empty, string.Empty), ReadoutText.Split("4.41 GHz"));
        Assert.AreEqual(new ReadoutText(string.Empty, "22.8", " / ", "63.7", " GB"), ReadoutText.Split("22.8 / 63.7 GB"));
        Assert.AreEqual(new ReadoutText("Avg ", "24", "% · Peak ", "54", "%"), ReadoutText.Split("Avg 24% · Peak 54%"));
        Assert.AreEqual(new ReadoutText(string.Empty, "7,318", string.Empty, string.Empty, string.Empty), ReadoutText.Split("7,318"));
        Assert.AreEqual(new ReadoutText(string.Empty, "0:02:25:07", string.Empty, string.Empty, string.Empty), ReadoutText.Split("0:02:25:07"));
    }

    [TestMethod]
    public void TextWithoutFiguresStaysTextAndAThirdNumberDoesToo()
    {
        var words = ReadoutText.Split("Active time");
        Assert.AreEqual("Active time", words.Before);
        Assert.IsFalse(words.HasFirst);

        Assert.AreEqual(new ReadoutText(string.Empty, "1", " of ", "2", " in 3 s"), ReadoutText.Split("1 of 2 in 3 s"));
        Assert.AreEqual("RTX 3060", ReadoutText.AllText("RTX 3060").Before);
        Assert.IsFalse(ReadoutText.AllText("RTX 3060").HasFirst);
    }

    [TestMethod]
    public void APointThatEndsANumberBelongsToTheText()
    {
        Assert.AreEqual(new ReadoutText("Up ", "3", ". Down ", "4", ":"), ReadoutText.Split("Up 3. Down 4:"));
    }

    [TestMethod]
    public void ANumberBecomesPlacesAndWhatTheyShow()
    {
        Assert.AreEqual(("88", "27"), ReadoutText.Digits("27"));
        Assert.AreEqual(("88.8", "228"), ReadoutText.Digits("22.8"));
        Assert.AreEqual(("8,888", "7318"), ReadoutText.Digits("7,318"));
        Assert.AreEqual(("8:88:88:88", "0022507"), ReadoutText.Digits("0:02:25:07"));
    }

    [TestMethod]
    public void AReadingWithFixedPlacesLeavesTheUnusedOnesUnlit()
    {
        Assert.AreEqual(("888", " 27"), ReadoutText.Digits("27", places: 3));
        Assert.AreEqual(("888", "  6"), ReadoutText.Digits("6", places: 3));
        Assert.AreEqual(("888", "100"), ReadoutText.Digits("100", places: 3));
        Assert.AreEqual(("888.8", " 422"), ReadoutText.Digits("42.2", places: 3));

        // A longer number keeps all its places.
        Assert.AreEqual(("8888", "1234"), ReadoutText.Digits("1234", places: 3));
        Assert.AreEqual(("888", "   "), ReadoutText.NoDigits(3));
    }

    [TestMethod]
    public void LabelsAreInCapitalsAndUnitsKeepTheirLetters()
    {
        Assert.AreEqual("8 CORES · 16 THREADS", ReadoutText.Caps("8 cores · 16 threads"));
        Assert.AreEqual("2667 MHz · 4 OF 4 SLOTS", ReadoutText.Caps("2667 MHz · 4 of 4 slots"));
        Assert.AreEqual("ETHERNET · 100 Mbps", ReadoutText.Caps("Ethernet · 100 Mbps"));
        Assert.AreEqual("NVMe SSD · 477 GB", ReadoutText.Caps("NVMe SSD · 477 GB"));
        Assert.AreEqual("LAST 60 S · Kbps", ReadoutText.Caps("Last 60 s · Kbps"));
        Assert.AreEqual("AVG 24% · PEAK 54%", ReadoutText.Caps("Avg 24% · Peak 54%"));
        Assert.AreEqual("4.41 GHz", ReadoutText.Caps("4.41 GHz"));
        Assert.AreEqual("THROUGHPUT (Kbps)", ReadoutText.Caps("Throughput (Kbps)"));
        Assert.AreEqual("TRANSFER RATE (MB/s)", ReadoutText.Caps("Transfer rate (MB/s)"));
        Assert.AreEqual("TEMPERATURE (°C)", ReadoutText.Caps("Temperature (°C)"));
        Assert.AreEqual(string.Empty, ReadoutText.Caps(string.Empty));
    }
}
