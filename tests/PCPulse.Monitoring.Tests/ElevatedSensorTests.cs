using System.IO.Pipes;
using System.Text;

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class ElevatedSensorTests
{
    [TestMethod]
    public void AReadingIsOneLineOfText()
    {
        Assert.AreEqual("cpu 0 54 100", SensorWire.Format(new(TemperatureSensorKind.Cpu, 0, 54.4f, 100)));
        Assert.AreEqual("disk 2 35 0", SensorWire.Format(new(TemperatureSensorKind.Disk, 2, 34.5f, 0)));

        Assert.IsTrue(SensorWire.TryParse("cpu 0 54 100", out var cpu));
        Assert.AreEqual(new ElevatedReading(TemperatureSensorKind.Cpu, 0, 54, 100), cpu);
        Assert.IsTrue(SensorWire.TryParse("disk 2 35 0", out var disk));
        Assert.AreEqual(new ElevatedReading(TemperatureSensorKind.Disk, 2, 35, 0), disk);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("cpu")]
    [DataRow("cpu 0 54")]
    [DataRow("cpu 0 54 100 7")]
    [DataRow("cpu  0 54 100")]
    [DataRow(" cpu 0 54 100")]
    [DataRow("CPU 0 54 100")]
    [DataRow("gpu 0 54 100")]
    [DataRow("memory 0 40 85")]
    [DataRow("cpu 1 54 100")]
    [DataRow("disk 64 35 0")]
    [DataRow("disk -1 35 0")]
    [DataRow("disk 0 0 0")]
    [DataRow("disk 0 150 0")]
    [DataRow("disk 0 35 150")]
    [DataRow("disk 0 35.5 0")]
    [DataRow("disk 0 +35 0")]
    [DataRow("disk 0 0x23 0")]
    [DataRow("disk 0 35 0\0")]
    [DataRow("disk 0 99999999999999999999 0")]
    [DataRow("disk 0 35 0 and a good deal more text than any reading has")]
    public void AnythingElseIsNotAReading(string line)
    {
        Assert.IsFalse(SensorWire.TryParse(line, out _), line);
    }

    [TestMethod]
    public void TheTableKeepsTheLatestReadingOfEachDevice()
    {
        var now = TimeSpan.Zero;
        var table = new ElevatedReadingTable(() => now);

        Assert.IsTrue(table.Accept("cpu 0 54 100"));
        Assert.IsTrue(table.Accept("disk 0 35 0"));
        Assert.IsFalse(table.Accept("rm -rf"));
        Assert.IsTrue(table.Accept("cpu 0 61 100"));

        Assert.IsTrue(table.TryGet(TemperatureSensorKind.Cpu, 0, out var cpu));
        Assert.AreEqual(61, cpu.Celsius);
        Assert.IsTrue(table.TryGet(TemperatureSensorKind.Disk, 0, out var disk));
        Assert.AreEqual(35, disk.Celsius);
        Assert.IsFalse(table.TryGet(TemperatureSensorKind.Disk, 1, out _));
    }

    [TestMethod]
    public void AReadingThatStopsArrivingIsForgotten()
    {
        var now = TimeSpan.Zero;
        var table = new ElevatedReadingTable(() => now);
        table.Accept("disk 0 35 0");

        now = ElevatedReadingTable.Lifetime;
        Assert.IsTrue(table.TryGet(TemperatureSensorKind.Disk, 0, out _));

        now += TimeSpan.FromSeconds(1);
        Assert.IsFalse(table.TryGet(TemperatureSensorKind.Disk, 0, out _));

        table.Accept("disk 0 36 0");
        Assert.IsTrue(table.TryGet(TemperatureSensorKind.Disk, 0, out _));
        table.Clear();
        Assert.IsFalse(table.TryGet(TemperatureSensorKind.Disk, 0, out _));
    }

    [TestMethod]
    public void TheReaderIsStartedWithThePipeAndTheDashboardsProcess()
    {
        const string Pipe = "PCPulse.Sensors.0123456789abcdef0123456789abcdef";

        Assert.AreEqual("--sensor-helper " + Pipe + " 4242", SensorHelper.Arguments(Pipe, 4242));
        Assert.IsTrue(SensorHelper.TryParse(["--sensor-helper", Pipe, "4242"], out var pipe, out var process));
        Assert.AreEqual(Pipe, pipe);
        Assert.AreEqual(4242, process);
    }

    [TestMethod]
    public void TheReaderTakesNoOtherCommandLine()
    {
        const string Pipe = "PCPulse.Sensors.0123456789abcdef0123456789abcdef";

        Assert.IsFalse(SensorHelper.TryParse([], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper", Pipe], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper", Pipe, "4242", "--mute"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--mute", "--sensor-helper", Pipe, "4242"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--SENSOR-HELPER", Pipe, "4242"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper", Pipe, "0"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper", Pipe, "-5"], out _, out _));
        Assert.IsFalse(SensorHelper.TryParse(["--sensor-helper", Pipe, "42x"], out _, out _));

        // A pipe name is the fixed prefix and 32 lower-case hexadecimal digits, nothing else.
        Assert.IsFalse(SensorHelper.IsPipeName("PCPulse.Sensors."));
        Assert.IsFalse(SensorHelper.IsPipeName("PCPulse.Sensors.0123456789ABCDEF0123456789ABCDEF"));
        Assert.IsFalse(SensorHelper.IsPipeName("PCPulse.Sensors.0123456789abcdef0123456789abcde"));
        Assert.IsFalse(SensorHelper.IsPipeName("PCPulse.Sensors.0123456789abcdef0123456789abcdef0"));
        Assert.IsFalse(SensorHelper.IsPipeName(@"..\..\pipe\0123456789abcdef0123456789abcdef"));
        Assert.IsFalse(SensorHelper.IsPipeName("Other.Sensors..0123456789abcdef0123456789abcdef"));
        Assert.IsNull(SensorHelper.Arguments("somewhere else", 4242));
        Assert.IsNull(SensorHelper.Arguments(Pipe, 0));
    }

    [TestMethod]
    public void TheDashboardsPipeHasANameTheReaderAccepts()
    {
        using var feed = new ElevatedSensorFeed();

        Assert.IsTrue(SensorHelper.IsPipeName(feed.PipeName), feed.PipeName);
        Assert.IsFalse(feed.IsConnected);
        Assert.IsFalse(feed.TryGet(TemperatureSensorKind.Cpu, 0, out _));
    }

    [TestMethod]
    public async Task WhatTheReaderWritesReachesTheDashboard()
    {
        using var feed = new ElevatedSensorFeed();
        using (var pipe = new NamedPipeClientStream(".", feed.PipeName, PipeDirection.Out))
        {
            await pipe.ConnectAsync(5000);

            // Two readings, rubbish, an overlong line, and a reading split over two writes.
            await pipe.WriteAsync(Encoding.ASCII.GetBytes("cpu 0 54 100\ndisk 0 35 0\r\nnonsense\n" + new string('9', 500) + "\ndisk 1 4"));
            await pipe.WriteAsync(Encoding.ASCII.GetBytes("1 0\n"));
            await pipe.FlushAsync();

            await Until(() => feed.TryGet(TemperatureSensorKind.Disk, 1, out _));
            Assert.IsTrue(feed.IsConnected);
            Assert.IsTrue(feed.TryGet(TemperatureSensorKind.Cpu, 0, out var cpu));
            Assert.AreEqual(new ElevatedReading(TemperatureSensorKind.Cpu, 0, 54, 100), cpu);
            Assert.IsTrue(feed.TryGet(TemperatureSensorKind.Disk, 0, out var disk));
            Assert.AreEqual(35, disk.Celsius);
            Assert.IsTrue(feed.TryGet(TemperatureSensorKind.Disk, 1, out var second));
            Assert.AreEqual(41, second.Celsius);
        }

        // When the reader goes, so do its readings.
        await Until(() => feed.HasEnded);
        Assert.IsFalse(feed.IsConnected);
        Assert.IsFalse(feed.TryGet(TemperatureSensorKind.Cpu, 0, out _));
    }

    [TestMethod]
    public void TheProcessorsTemperatureIsItsLimitMinusTheDistanceToIt()
    {
        // Valid, 46 below; the target says 100.
        Assert.AreEqual(new CpuTemperature(54, 100), IntelCpuTemperature.FromRegisters(0x8000_0000 | (46u << 16) | 0x0800, 100u << 16));

        // Other bits of the registers don't matter.
        Assert.AreEqual(new CpuTemperature(90, 105), IntelCpuTemperature.FromRegisters(0xFFFF_FFFF_8000_0000 | (15u << 16) | 0xFFFF, (105u << 16) | 0x0A00_FFFF));

        // At the limit.
        Assert.AreEqual(new CpuTemperature(100, 100), IntelCpuTemperature.FromRegisters(0x8000_0000, 100u << 16));
    }

    [TestMethod]
    public void AnInvalidReadingGivesNothingAndAMissingLimitIsAssumed()
    {
        Assert.IsNull(IntelCpuTemperature.FromRegisters(46u << 16, 100u << 16));
        Assert.IsNull(IntelCpuTemperature.FromRegisters(0, 0));

        Assert.AreEqual(new CpuTemperature(60, 100), IntelCpuTemperature.FromRegisters(0x8000_0000 | (40u << 16), 0));
        Assert.AreEqual(new CpuTemperature(60, 100), IntelCpuTemperature.FromRegisters(0x8000_0000 | (40u << 16), 20u << 16));
        Assert.AreEqual(new CpuTemperature(60, 100), IntelCpuTemperature.FromRegisters(0x8000_0000 | (40u << 16), 200u << 16));
    }

    [TestMethod]
    public void ARequestToTheDriverIsTheFunctionsNameThenItsArguments()
    {
        var request = PawnIoDevice.BuildRequest("ioctl_read_msr", [IntelCpuTemperature.PackageThermalStatus]);

        Assert.AreEqual(40, request.Length);
        Assert.AreEqual("ioctl_read_msr", Encoding.ASCII.GetString(request, 0, 14));
        Assert.IsTrue(request[14..32].All(static value => value == 0));
        CollectionAssert.AreEqual(new byte[] { 0xB1, 0x01, 0, 0, 0, 0, 0, 0 }, request[32..]);

        // The limit is the other register read; no other is asked for.
        CollectionAssert.AreEqual(new byte[] { 0xA2, 0x01, 0, 0, 0, 0, 0, 0 }, PawnIoDevice.BuildRequest("ioctl_read_msr", [IntelCpuTemperature.TemperatureTarget])[32..]);

        // A name is cut to leave its closing zero.
        var long_ = PawnIoDevice.BuildRequest(new string('a', 50), []);
        Assert.AreEqual(32, long_.Length);
        Assert.AreEqual((byte)'a', long_[30]);
        Assert.AreEqual(0, long_[31]);
    }

    [TestMethod]
    public void AHardDriveIsAskedWhetherItIsSpunDown()
    {
        var command = new byte[DiskTemperatures.AtaPassThroughSize];
        Array.Fill(command, (byte)0xEE);

        DiskTemperatures.WritePowerModeCommand(command);

        // The structure's size, "drive must be ready", a three second timeout, and CHECK POWER MODE.
        CollectionAssert.AreEqual(new byte[] { 48, 0, 1, 0 }, command[..4]);
        CollectionAssert.AreEqual(new byte[] { 3, 0, 0, 0 }, command[12..16]);
        Assert.AreEqual(0xE5, command[46]);
        Assert.AreEqual(4, command.Count(static value => value != 0));

        var answer = new byte[DiskTemperatures.AtaPassThroughSize];
        Assert.IsTrue(DiskTemperatures.IsStandby(answer));
        answer[41] = 0xFF;
        Assert.IsFalse(DiskTemperatures.IsStandby(answer));
        answer[41] = 0x80;
        Assert.IsFalse(DiskTemperatures.IsStandby(answer));

        // An answer that is cut short says nothing.
        Assert.IsFalse(DiskTemperatures.IsStandby(new byte[10]));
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
