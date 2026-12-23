using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace PCPulse.Clock.Tests;

/// <summary>
/// Checks the port against what the extension's own JavaScript answers (Parity/vectors.json,
/// written by Parity/generate.mjs). Numbers must match to the last digit.
/// </summary>
[TestClass]
public class ParityTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Parity");
    private static JsonDocument _vectors = null!;
    private static WorkSchedule[] _schedules = null!;

    [ClassInitialize]
    public static void Load(TestContext context)
    {
        _vectors = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Folder, "vectors.json")));
        _schedules = _vectors.RootElement.GetProperty("schedules").EnumerateArray().Select(Schedule).ToArray();
    }

    [ClassCleanup]
    public static void Unload() => _vectors.Dispose();

    [TestMethod]
    public void ScheduleErrors()
    {
        var failures = new Failures();
        foreach (var row in _vectors.RootElement.GetProperty("scheduleError").EnumerateArray())
        {
            failures.Check(row[1].GetString(), Schedule(row[0]).Error(), row[0].GetRawText());
        }

        failures.Report(27);
    }

    [TestMethod]
    public void Durations()
    {
        var failures = new Failures();
        foreach (var row in _vectors.RootElement.GetProperty("duration").EnumerateArray())
        {
            failures.Check(row[1].GetString(), ProgressClock.Duration(row[0].GetDouble()), row[0].GetRawText());
        }

        failures.Report(19);
    }

    [TestMethod]
    public void ProgressColors()
    {
        var failures = new Failures();
        foreach (var row in _vectors.RootElement.GetProperty("progressColor").EnumerateArray())
        {
            failures.Check(row[1 + 1].GetString(), ProgressClock.ProgressColor(row[0].GetDouble(), row[1].GetBoolean()).ToString(), row.GetRawText());
        }

        failures.Report(130);
    }

    [TestMethod]
    public void DayProgress() => EachZone("dayProgress", 1_000, static (clock, row, failures) =>
    {
        var result = clock.DayProgress(row[0].GetInt64());
        failures.Check((row[1].GetDouble(), row[2].GetInt64(), row[3].GetInt64()), (result.Percent, result.Start, result.End), row.GetRawText());
    });

    [TestMethod]
    public void WorkdayProgress()
    {
        var failures = new Failures();
        foreach (var (clock, zone) in Zones())
        {
            var schedule = 0;
            foreach (var rows in zone.GetProperty("workdayProgress").EnumerateArray())
            {
                // "=" stands for the same shift as in the row before.
                string? lastShift = null;
                foreach (var row in rows.EnumerateArray())
                {
                    var result = clock.WorkdayProgress(row[0].GetInt64(), _schedules[schedule]);
                    var expectedShift = row[6].ValueKind == JsonValueKind.String ? lastShift : Text(row[6]);
                    lastShift = expectedShift;
                    failures.Check(
                        (row[1].GetString(), Number(row[2]), Whole(row[3]), Whole(row[4]), Whole(row[5]), expectedShift),
                        (result.State.ToString().ToLowerInvariant(), result.Percent, result.End, result.Resume, result.Next, Text(result.Shift)),
                        $"{clock.Zone.Id} schedule {schedule} at {row[0]}");
                }

                schedule++;
            }
        }

        failures.Report(6_000);
    }

    [TestMethod]
    public void ScheduledShifts()
    {
        var failures = new Failures();
        foreach (var (clock, zone) in Zones())
        {
            var schedule = 0;
            foreach (var rows in zone.GetProperty("scheduledShifts").EnumerateArray())
            {
                foreach (var row in rows.EnumerateArray())
                {
                    var shifts = clock.ScheduledShifts(row[0].GetInt64(), _schedules[schedule]);
                    failures.Check(
                        string.Join(' ', row[1].EnumerateArray().Select(Text)),
                        string.Join(' ', shifts.Select(Text)),
                        $"{clock.Zone.Id} schedule {schedule} at {row[0]}");
                }

                schedule++;
            }
        }

        failures.Report(100);
    }

    [TestMethod]
    public void TimelineBlocks() => EachZone("timelineBlocks", 100, static (_, row, failures) =>
    {
        TimeRange? pause = row[3].ValueKind == JsonValueKind.Null ? null : new(row[3][0].GetInt64(), row[3][1].GetInt64());
        var blocks = ProgressClock.TimelineBlocksFor(row[0].GetInt64(), row[1].GetDouble(), row[2].GetDouble(), pause);
        var expected = row[4].EnumerateArray()
            .Select(static block => new TimelineBlock(block[0].GetDouble(), block[1].GetDouble(), block[2].GetDouble(), block[3].GetBoolean(), block[4].GetBoolean(), block[5].GetDouble()))
            .ToArray();
        var where = $"now {row[0]} from {row[1]} to {row[2]} pause {row[3]}";
        failures.Check(expected.Length, blocks.Count, where);
        for (var i = 0; i < expected.Length && i < blocks.Count; i++)
        {
            failures.Check(expected[i], blocks[i], $"block {i}, {where}");
        }
    });

    [TestMethod]
    public void ScaleMarks() => EachZone("scaleMarks", 600, static (clock, row, failures) =>
    {
        var marks = clock.ScaleMarks(row[0].GetDouble(), row[1].GetDouble(), row[2].GetInt32());
        failures.Check(
            string.Join(' ', row[3].EnumerateArray().Select(static mark => $"{mark[0]}@{mark[1]}:{mark[2]}")),
            string.Join(' ', marks.Select(static mark => string.Create(CultureInfo.InvariantCulture, $"{mark.Time}@{mark.Hour}:{mark.Minute}"))),
            $"{clock.Zone.Id} from {row[0]} to {row[1]} step {row[2]}");
    });

    [TestMethod]
    public void AlarmsBetween() => EachZone("alarmsBetween", 350, static (clock, row, failures) =>
    {
        var times = row[0].EnumerateArray().Select(static time => time.GetString()!).ToArray();
        var alarms = clock.AlarmsBetween(times, row[1].GetDouble(), row[2].GetDouble());
        failures.Check(
            string.Join(' ', row[3].EnumerateArray().Select(static time => time.GetRawText())),
            string.Join(' ', alarms.Select(static time => time.ToString(CultureInfo.InvariantCulture))),
            $"{clock.Zone.Id} {row[0]} from {row[1]} to {row[2]}");
    });

    [TestMethod]
    public void NextAlarmTime() => EachZone("nextAlarmTime", 500, static (clock, row, failures) =>
        failures.Check(row[2].GetInt64(), clock.NextAlarmTime(row[0].GetString()!, row[1].GetInt64()), $"{clock.Zone.Id} {row[0]} after {row[1]}"));

    [TestMethod]
    public void ProgressPercentAndAutoDay() => EachZone("progressPercent", 900, static (clock, row, failures) =>
    {
        var now = row[0].GetInt64();
        var mode = row[1].GetString() == "workday" ? ClockMode.Workday : ClockMode.Day;
        var schedule = row[2].GetInt32() < 0 ? null : _schedules[row[2].GetInt32()];
        var autoDay = row[3].GetBoolean();
        var where = $"{clock.Zone.Id} {row.GetRawText()}";
        failures.Check(row[4].GetString(), clock.AutoDayReason(now, mode, schedule, autoDay)?.ToString().ToLowerInvariant(), where);
        failures.Check(row[5].GetInt32(), clock.ProgressPercent(now, mode, schedule, autoDay), where);
    });

    [TestMethod]
    public void FormattedTimes() => EachZone("formatTime", 60, static (clock, row, failures) =>
        failures.Check(row[3].GetString(), clock.FormatTime(row[0].GetInt64(), row[1].GetBoolean(), row[2].GetBoolean()), $"{clock.Zone.Id} {row.GetRawText()}"));

    /// <summary>
    /// vectors.json is what generate.mjs writes from the JavaScript beside it; a copy of
    /// clock.mjs that changed without the vectors being made again fails here.
    /// </summary>
    [TestMethod]
    public void TheVectorsAreWhatTheJavaScriptAnswers()
    {
        string output;
        try
        {
            using var node = Process.Start(new ProcessStartInfo("node", "generate.mjs")
            {
                WorkingDirectory = Folder,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            output = node.StandardOutput.ReadToEnd();
            node.WaitForExit();
            Assert.AreEqual(0, node.ExitCode, "generate.mjs failed");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Inconclusive("Node isn't installed, so vectors.json wasn't compared with the JavaScript's own answers.");
            return;
        }

        Assert.AreEqual(File.ReadAllText(Path.Combine(Folder, "vectors.json")).Trim(), output.Trim());
    }

    private static void EachZone(string property, int atLeast, Action<ProgressClock, JsonElement, Failures> check)
    {
        var failures = new Failures();
        foreach (var (clock, zone) in Zones())
        {
            foreach (var row in zone.GetProperty(property).EnumerateArray())
            {
                check(clock, row, failures);
            }
        }

        failures.Report(atLeast);
    }

    private static IEnumerable<(ProgressClock Clock, JsonElement Zone)> Zones()
    {
        foreach (var zone in _vectors.RootElement.GetProperty("zones").EnumerateArray())
        {
            yield return (new ProgressClock(TimeZoneInfo.FindSystemTimeZoneById(zone.GetProperty("zone").GetString()!)), zone);
        }
    }

    private static WorkSchedule Schedule(JsonElement schedule) => new(
        schedule.GetProperty("days").EnumerateArray().Select(static day => day.GetInt32()).ToArray(),
        schedule.GetProperty("start").GetString()!,
        schedule.GetProperty("end").GetString()!,
        schedule.GetProperty("breakStart").GetString()!,
        schedule.GetProperty("breakEnd").GetString()!);

    private static double? Number(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetDouble();

    private static long? Whole(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt64();

    // A shift as text: start, end and its break, the same way from either side.
    private static string? Text(JsonElement shift) => shift.ValueKind == JsonValueKind.Null
        ? null
        : $"[{shift[0]},{shift[1]},{(shift[2].ValueKind == JsonValueKind.Null ? "-" : shift[2].GetRawText())},{(shift[3].ValueKind == JsonValueKind.Null ? "-" : shift[3].GetRawText())}]";

    private static string? Text(Shift? shift) => shift is null
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"[{shift.Start},{shift.End},{(shift.Pause is { } pause ? pause.Start : "-")},{(shift.Pause is { } range ? range.End : "-")}]");

    /// <summary>Counts every comparison and keeps the first few that differ, so one run shows the pattern.</summary>
    private sealed class Failures
    {
        private readonly List<string> _first = [];
        private int _checked;
        private int _failed;

        public void Check<T>(T expected, T actual, string where)
        {
            _checked++;
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                _failed++;
                if (_first.Count < 8)
                {
                    _first.Add($"{where}\n    JavaScript: {expected}\n    C#:         {actual}");
                }
            }
        }

        /// <param name="atLeast">Guards against a vectors file that lost its cases.</param>
        public void Report(int atLeast)
        {
            Assert.IsGreaterThanOrEqualTo(atLeast, _checked, "fewer cases than expected were compared");
            if (_failed > 0)
            {
                Assert.Fail($"{_failed} of {_checked} differ. The first:\n" + string.Join('\n', _first));
            }
        }
    }
}
