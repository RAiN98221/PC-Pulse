using PCPulse.Diagnostics;

namespace PCPulse.App.Tests;

[TestClass]
public class SnapshotOptionsTests
{
    [TestMethod]
    public void NoSnapshotUnlessAskedFor()
    {
        Assert.IsNull(SnapshotOptions.Parse([]));
        Assert.IsNull(SnapshotOptions.Parse(["--windowed", "--snapshot-after", "3"]));
        Assert.IsNull(SnapshotOptions.Parse(["--snapshot"]));
    }

    [TestMethod]
    public void ASnapshotIsOnePictureAfterFiveSeconds()
    {
        var options = SnapshotOptions.Parse(["--snapshot", @"C:\Temp\pulse.png"]);

        Assert.IsNotNull(options);
        Assert.AreEqual(@"C:\Temp\pulse.png", options.Path);
        Assert.AreEqual(TimeSpan.FromSeconds(5), options.After);
        Assert.AreEqual(1, options.Frames);
        Assert.AreEqual(@"C:\Temp\pulse.png", options.FramePath(0));
    }

    [TestMethod]
    public void TheWaitAndTheNumberOfFramesCanBeSet()
    {
        var options = SnapshotOptions.Parse(["--SNAPSHOT-FRAMES", "3", "--snapshot", "a.png", "--snapshot-after", "12"]);

        Assert.IsNotNull(options);
        Assert.AreEqual(TimeSpan.FromSeconds(12), options.After);
        Assert.AreEqual(3, options.Frames);
    }

    [TestMethod]
    public void SeveralFramesAreNumbered()
    {
        var options = new SnapshotOptions(@"C:\Temp\pulse.png", TimeSpan.Zero, 3);

        Assert.AreEqual(@"C:\Temp\pulse-1.png", options.FramePath(0));
        Assert.AreEqual(@"C:\Temp\pulse-3.png", options.FramePath(2));
        Assert.AreEqual("shot-2", new SnapshotOptions("shot", TimeSpan.Zero, 2).FramePath(1));
    }

    [TestMethod]
    public void NumbersOutOfRangeAreLimited()
    {
        var options = SnapshotOptions.Parse(["--snapshot", "a.png", "--snapshot-after", "-4", "--snapshot-frames", "999"]);

        Assert.IsNotNull(options);
        Assert.AreEqual(TimeSpan.Zero, options.After);
        Assert.AreEqual(SnapshotOptions.MaximumFrames, options.Frames);
    }

    [TestMethod]
    public void NumbersThatAreNotNumbersAreIgnored()
    {
        var options = SnapshotOptions.Parse(["--snapshot", "a.png", "--snapshot-after", "soon"]);

        Assert.IsNotNull(options);
        Assert.AreEqual(TimeSpan.FromSeconds(SnapshotOptions.DefaultSeconds), options.After);
    }
}
