using PCPulse.Dashboard;

namespace PCPulse.App.Tests;

[TestClass]
public class ReorderLayoutTests
{
    // Three clocks in a row, 36 apart: they start at 0, 136 and 372, and the row is 492 long.
    private static readonly double[] Clocks = [100, 200, 120];
    private const double Spacing = 36;

    // Four settings rows in a column, with nothing between them.
    private static readonly double[] Rows = [76, 76, 76, 76];

    [TestMethod]
    public void AnItemThatHasNotMovedStaysInItsPlace()
    {
        for (var i = 0; i < Clocks.Length; i++)
        {
            Assert.AreEqual(i, ReorderLayout.Target(Clocks, Spacing, i, 0));
            CollectionAssert.AreEqual(new double[] { 0, 0, 0 }, ReorderLayout.Shifts(Clocks, Spacing, i, i));
        }
    }

    [TestMethod]
    public void AnItemPassesItsNeighbourWhenItsLeadingEdgeIsOverTheNeighboursMiddle()
    {
        // The first clock ends at 100; the second's middle is at 236.
        Assert.AreEqual(0, ReorderLayout.Target(Clocks, Spacing, 0, 135));
        Assert.AreEqual(1, ReorderLayout.Target(Clocks, Spacing, 0, 137));

        // The third's middle is at 432.
        Assert.AreEqual(1, ReorderLayout.Target(Clocks, Spacing, 0, 331));
        Assert.AreEqual(2, ReorderLayout.Target(Clocks, Spacing, 0, 333));

        // Towards the start it is the other edge: the third clock starts at 372.
        Assert.AreEqual(2, ReorderLayout.Target(Clocks, Spacing, 2, -135));
        Assert.AreEqual(1, ReorderLayout.Target(Clocks, Spacing, 2, -137));
        Assert.AreEqual(1, ReorderLayout.Target(Clocks, Spacing, 2, -321));
        Assert.AreEqual(0, ReorderLayout.Target(Clocks, Spacing, 2, -323));
    }

    [TestMethod]
    public void HalfARowIsEnoughToChangePlacesInTheSettings()
    {
        Assert.AreEqual(1, ReorderLayout.Target(Rows, 0, 1, 37));
        Assert.AreEqual(2, ReorderLayout.Target(Rows, 0, 1, 39));
        Assert.AreEqual(3, ReorderLayout.Target(Rows, 0, 1, 115));
        Assert.AreEqual(0, ReorderLayout.Target(Rows, 0, 1, -39));
        Assert.AreEqual(0, ReorderLayout.Target(Rows, 0, 3, -400), "however far past the top");
        Assert.AreEqual(3, ReorderLayout.Target(Rows, 0, 0, 4000), "however far past the bottom");
    }

    [TestMethod]
    public void TheItemsItPassedMoveItsLengthTheOtherWay()
    {
        // The last clock to the first place: it goes back to 0, the others make room for 120 and a spacing.
        CollectionAssert.AreEqual(new double[] { 156, 156, -372 }, ReorderLayout.Shifts(Clocks, Spacing, 2, 0));

        // The first clock to the last place: the others close up, and it stands where the row ends.
        CollectionAssert.AreEqual(new double[] { 392, -136, -136 }, ReorderLayout.Shifts(Clocks, Spacing, 0, 2));

        // One place only: the clock beyond stays.
        CollectionAssert.AreEqual(new double[] { 236, -136, 0 }, ReorderLayout.Shifts(Clocks, Spacing, 0, 1));
        CollectionAssert.AreEqual(new double[] { 0, 156, -236 }, ReorderLayout.Shifts(Clocks, Spacing, 2, 1));
    }

    [TestMethod]
    public void TheRowIsAsLongAfterAMoveAsBefore()
    {
        // Whatever goes where, the items stand one after the other with the same spacing, from 0.
        for (var dragged = 0; dragged < Clocks.Length; dragged++)
        {
            for (var target = 0; target < Clocks.Length; target++)
            {
                var shifts = ReorderLayout.Shifts(Clocks, Spacing, dragged, target);
                var starts = new double[Clocks.Length];
                for (var i = 1; i < Clocks.Length; i++)
                {
                    starts[i] = starts[i - 1] + Clocks[i - 1] + Spacing;
                }

                var order = Enumerable.Range(0, Clocks.Length).OrderBy(i => starts[i] + shifts[i]).ToArray();
                var at = 0.0;
                foreach (var i in order)
                {
                    Assert.AreEqual(at, starts[i] + shifts[i], 1e-9, $"{dragged} to {target}, item {i}");
                    at += Clocks[i] + Spacing;
                }

                Assert.AreEqual(target, Array.IndexOf(order, dragged), $"{dragged} to {target}");
            }
        }
    }

    [TestMethod]
    public void APlaceThereIsntIsTheNearestThereIs()
    {
        CollectionAssert.AreEqual(ReorderLayout.Shifts(Rows, 0, 1, 3), ReorderLayout.Shifts(Rows, 0, 1, 9));
        CollectionAssert.AreEqual(ReorderLayout.Shifts(Rows, 0, 1, 0), ReorderLayout.Shifts(Rows, 0, 1, -4));
        CollectionAssert.AreEqual(new double[4], ReorderLayout.Shifts(Rows, 0, 7, 0));
        Assert.AreEqual(7, ReorderLayout.Target(Rows, 0, 7, 50));
    }
}
