using System.Globalization;
using System.IO.Pipes;
using System.Text;

namespace PCPulse.Monitoring.Tests;

/// <summary>What the code review of December 2026 found and what was changed for it.</summary>
[TestClass]
public class ReviewFixTests
{
    [TestMethod]
    public async Task TheDashboardLearnsWhetherTheReaderConnected()
    {
        using var feed = new ElevatedSensorFeed();
        var ended = 0;
        feed.Ended += (_, _) => Interlocked.Increment(ref ended);
        Assert.IsFalse(feed.WaitForConnection(TimeSpan.FromMilliseconds(50)), "nothing has connected yet");

        using (var pipe = new NamedPipeClientStream(".", feed.PipeName, PipeDirection.Out))
        {
            await pipe.ConnectAsync(5000);
            Assert.IsTrue(feed.WaitForConnection(TimeSpan.FromSeconds(5)));

            // The empty lines the reader sends when it has nothing to report are not readings.
            await pipe.WriteAsync(Encoding.ASCII.GetBytes("\n\ncpu 0 54 100\n\n"));
            await pipe.FlushAsync();
            await Until(() => feed.TryGet(TemperatureSensorKind.Cpu, 0, out _));
            Assert.AreEqual(0, Volatile.Read(ref ended));
        }

        // The reader going away by itself is reported, once.
        await Until(() => Volatile.Read(ref ended) == 1);
        Assert.IsFalse(feed.WaitForConnection(TimeSpan.FromMilliseconds(50)), "a reader that has gone is not connected");
    }

    [TestMethod]
    public async Task ClosingThePipeFromTheDashboardIsNotTheReaderGoingAway()
    {
        var feed = new ElevatedSensorFeed();
        var ended = 0;
        feed.Ended += (_, _) => Interlocked.Increment(ref ended);
        using var pipe = new NamedPipeClientStream(".", feed.PipeName, PipeDirection.Out);
        await pipe.ConnectAsync(5000);
        Assert.IsTrue(feed.WaitForConnection(TimeSpan.FromSeconds(5)));

        feed.Dispose();
        await Until(() => feed.HasEnded);
        Assert.AreEqual(0, Volatile.Read(ref ended));
    }

    [TestMethod]
    public void AReaderThatNeverConnectsIsNotWaitedForLongerThanAsked()
    {
        using var feed = new ElevatedSensorFeed();
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        Assert.IsFalse(feed.WaitForConnection(TimeSpan.FromMilliseconds(200)));
        Assert.IsLessThan(5, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds);
    }

    [TestMethod]
    public void SizesAreWrittenWithAPointWhateverTheRegion()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.AreEqual("1.5 GB", MetricFormat.FormatBytes(1610612736));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void TheDisksAreListedInAFixedOrderWithoutTheirTotal()
    {
        var names = DiskStats.ReadInstanceNames();
        Assert.IsNotNull(names);
        Assert.IsFalse(names.Contains("_Total", StringComparer.OrdinalIgnoreCase));
        CollectionAssert.AreEqual(names.Order(Comparer<string>.Create(DiskStats.CompareInstanceNames)).ToArray(), names);
    }

    [TestMethod]
    public void AHistoryStartsAgainWhenItIsCleared()
    {
        var history = new SampleHistory();
        history.Add(1);
        history.Add(2);
        history.Clear();
        history.Add(3);
        CollectionAssert.AreEqual(new[] { 3f }, history.Snapshot());

        using var cpu = new CpuStats();
        cpu.History.Add(40);
        cpu.ClearHistory();
        Assert.IsEmpty(cpu.History.Snapshot());
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(25);
        }

        Assert.IsTrue(condition(), "timed out");
    }
}
