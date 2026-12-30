using System.IO.Pipes;
using System.Text;

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class FanTests
{
    [TestMethod]
    public void AFanThatWasReadKeepsToWhatAFanCanDo()
    {
        Assert.AreEqual(new FanReading(FanAvailability.Available, 1853, 54), FanReading.Of(1853, 54));
        Assert.AreEqual(new FanReading(FanAvailability.Available, 0, null), FanReading.Of(-5));
        Assert.AreEqual(FanReading.MaximumRpm, FanReading.Of(int.MaxValue).Rpm);
        Assert.IsNull(FanReading.Of(1853, 101).Percent);
        Assert.IsNull(FanReading.Of(1853, -1).Percent);

        Assert.IsTrue(FanReading.Of(0).IsAvailable, "a fan that stands still is a reading");
        Assert.IsFalse(FanReading.None.IsAvailable);
        Assert.IsFalse(FanReading.NeedsAdministrator.IsAvailable);
        Assert.AreEqual(FanAvailability.None, default(FanReading).Availability);
    }

    [TestMethod]
    public void AFansSpeedIsOneLineOfText()
    {
        Assert.AreEqual("fan 0 1120", SensorWire.FormatFan(0, 1120));

        Assert.IsTrue(SensorWire.TryParseFan("fan 0 1120", out var index, out var rpm));
        Assert.AreEqual(0, index);
        Assert.AreEqual(1120, rpm);
        Assert.IsTrue(SensorWire.TryParseFan("fan 7 0", out index, out rpm));
        Assert.AreEqual(7, index);
        Assert.AreEqual(0, rpm);
        Assert.IsTrue(SensorWire.TryParseFan("fan 1 99999", out _, out rpm));
        Assert.AreEqual(99999, rpm);

        // A fan's line is no temperature, and a temperature's line no fan.
        Assert.IsFalse(SensorWire.TryParse("fan 0 1120", out _));
        Assert.IsFalse(SensorWire.TryParseFan("cpu 0 54 100", out _, out _));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("fan")]
    [DataRow("fan 0")]
    [DataRow("fan 0 1120 5")]
    [DataRow("fan  0 1120")]
    [DataRow(" fan 0 1120")]
    [DataRow("FAN 0 1120")]
    [DataRow("fans 0 1120")]
    [DataRow("fan 8 1120")]
    [DataRow("fan 00 1120")]
    [DataRow("fan -1 1120")]
    [DataRow("fan 0 100000")]
    [DataRow("fan 0 -1")]
    [DataRow("fan 0 +1120")]
    [DataRow("fan 0 1,120")]
    [DataRow("fan 0 1120.5")]
    [DataRow("fan 0 0x460")]
    [DataRow("fan 0 1120\0")]
    [DataRow("fan 0 99999999999999999999")]
    [DataRow("fan 0 1120 and a good deal more text than any line has")]
    public void AnythingElseIsNotAFan(string line)
    {
        Assert.IsFalse(SensorWire.TryParseFan(line, out _, out _), line);
    }

    [TestMethod]
    public void TheTableKeepsEachFansLatestSpeedForAFewSeconds()
    {
        var now = TimeSpan.Zero;
        var table = new ElevatedReadingTable(() => now);

        Assert.IsTrue(table.Accept("fan 0 1120"));
        Assert.IsTrue(table.Accept("cpu 0 54 100"));
        Assert.IsTrue(table.Accept("fan 0 1180"));
        Assert.IsFalse(table.Accept("fan 9 1180"));

        Assert.IsTrue(table.TryGetFan(0, out var rpm));
        Assert.AreEqual(1180, rpm);
        Assert.IsFalse(table.TryGetFan(1, out _));

        // A speed that stops arriving goes long before a temperature does.
        now = ElevatedReadingTable.FanLifetime;
        Assert.IsTrue(table.TryGetFan(0, out _));
        now += TimeSpan.FromSeconds(1);
        Assert.IsFalse(table.TryGetFan(0, out _));
        Assert.IsTrue(table.TryGet(TemperatureSensorKind.Cpu, 0, out _));

        table.Accept("fan 0 900");
        Assert.IsTrue(table.TryGetFan(0, out _));
        table.Clear();
        Assert.IsFalse(table.TryGetFan(0, out _));
    }

    [TestMethod]
    public async Task AFanTheReaderWritesReachesTheDashboard()
    {
        using var feed = new ElevatedSensorFeed();
        Assert.IsFalse(feed.TryGetFan(0, out _));

        using (var pipe = new NamedPipeClientStream(".", feed.PipeName, PipeDirection.Out))
        {
            await pipe.ConnectAsync(5000);
            await pipe.WriteAsync(Encoding.ASCII.GetBytes("cpu 0 54 100\nfan 0 1120\nfan 0 fast\n"));
            await pipe.FlushAsync();

            for (var i = 0; i < 200 && !feed.TryGetFan(0, out _); i++)
            {
                await Task.Delay(25);
            }

            Assert.IsTrue(feed.TryGetFan(0, out var rpm));
            Assert.AreEqual(1120, rpm);
        }

        // When the reader goes, so does its fan.
        for (var i = 0; i < 200 && !feed.HasEnded; i++)
        {
            await Task.Delay(25);
        }

        Assert.IsFalse(feed.TryGetFan(0, out _));
    }

    [TestMethod]
    public void TheInterfacesInstanceIsFoundByItsName()
    {
        const string Name = @"ACPI\PNP0C14\GMZN_0";
        var data = AllData(Name);

        Assert.AreEqual(Name, LenovoFans.InstanceName(data));
    }

    [TestMethod]
    public void DataThatHoldsNoNameGivesNone()
    {
        var data = AllData(@"ACPI\PNP0C14\GMZN_0");

        Assert.IsNull(LenovoFans.InstanceName([]));
        Assert.IsNull(LenovoFans.InstanceName(new byte[59]));
        Assert.IsNull(LenovoFans.InstanceName(new byte[200]), "no instances");

        // Cut short anywhere, it is no name; and it never reads past its end.
        for (var length = 0; length < data.Length; length++)
        {
            Assert.IsNull(LenovoFans.InstanceName(data.AsSpan(0, length)), $"cut to {length}");
        }

        // An offset that points outside the data.
        var outside = (byte[])data.Clone();
        BitConverter.TryWriteBytes(outside.AsSpan(56), 60000u);
        Assert.IsNull(LenovoFans.InstanceName(outside));

        var nameOutside = (byte[])data.Clone();
        BitConverter.TryWriteBytes(nameOutside.AsSpan(64), 60000u);
        Assert.IsNull(LenovoFans.InstanceName(nameOutside));

        // A name longer than the data that is left, or of an odd number of bytes.
        var tooLong = (byte[])data.Clone();
        BitConverter.TryWriteBytes(tooLong.AsSpan(68), (ushort)400);
        Assert.IsNull(LenovoFans.InstanceName(tooLong));

        var odd = (byte[])data.Clone();
        BitConverter.TryWriteBytes(odd.AsSpan(68), (ushort)7);
        Assert.IsNull(LenovoFans.InstanceName(odd));
    }

    [TestMethod]
    public void OnlyTheTwoMethodsThatReadFansAreKnown()
    {
        // The interface also has methods that set things; PC Pulse has no number for any of them.
        Assert.AreEqual(18u, LenovoFans.GetFanList);
        Assert.AreEqual(19u, LenovoFans.GetFanSpeed);
    }

    [TestMethod]
    public void TheProcessorsFanIsTheFirstOfTheFirmwaresList()
    {
        Assert.AreEqual(1u, LenovoFans.CpuFan);

        // 0x91 is what a Legion T5 26IOB6 gives.
        Assert.IsTrue(LenovoFans.ListsCpuFan(0x91));
        Assert.IsTrue(LenovoFans.ListsCpuFan(1));
        Assert.IsFalse(LenovoFans.ListsCpuFan(0x90), "a list without fan 1");
        Assert.IsFalse(LenovoFans.ListsCpuFan(0));
        Assert.IsFalse(LenovoFans.ListsCpuFan(null), "the firmware didn't answer");
    }

    /// <summary>
    /// A WNODE_ALL_DATA with one instance: the header up to 60, where the names' offsets are
    /// said to be at 64; there the one name's offset, 68; and there its length and its letters.
    /// </summary>
    private static byte[] AllData(string name)
    {
        var letters = Encoding.Unicode.GetBytes(name);
        var data = new byte[70 + letters.Length];
        BitConverter.TryWriteBytes(data.AsSpan(0), (uint)data.Length);
        BitConverter.TryWriteBytes(data.AsSpan(52), 1u);
        BitConverter.TryWriteBytes(data.AsSpan(56), 64u);
        BitConverter.TryWriteBytes(data.AsSpan(64), 68u);
        BitConverter.TryWriteBytes(data.AsSpan(68), (ushort)letters.Length);
        letters.CopyTo(data, 70);
        return data;
    }
}
