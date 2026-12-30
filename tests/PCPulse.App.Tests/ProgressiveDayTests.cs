using System.Text.Json;
using PCPulse.Clock;
using PCPulse.ProgressiveDay;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class PanelContentTests
{
    private static readonly ProgressClock Clock = new(TimeZoneInfo.Utc);
    private static readonly WorkSchedule WithBreak = new([1, 2, 3, 4, 5], "09:00", "17:00", "12:00", "13:00");

    // 17 June 2026 is a Wednesday.
    internal static long At(int hour, int minute = 0, int second = 0, int day = 17) =>
        new DateTimeOffset(2026, 6, day, hour, minute, second, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [TestMethod]
    public void TheDayShowsItsPercentAndTheTime()
    {
        var panel = PanelContent.From(Clock, At(14, 37, 5), new ClockSettings());

        Assert.IsTrue(panel.IsDay);
        Assert.IsTrue(panel.ShowPercent);
        Assert.AreEqual(61, panel.Percent);
        Assert.AreEqual(" 61", panel.PercentDigits);
        Assert.AreEqual("of today", panel.Unit);
        Assert.AreEqual(string.Empty, panel.Tag);
        Assert.AreEqual(" 237", panel.ClockDigits);
        Assert.AreEqual("05", panel.SecondDigits);
        Assert.IsTrue(panel.Hour12);
        Assert.IsTrue(panel.IsAfternoon);
        Assert.AreEqual("2:37 PM", panel.ClockText);
        Assert.AreEqual(new TimeRange(At(0), At(0, day: 18)), panel.Range);
        Assert.AreEqual("Progressive Day. 61% of today. 2:37 PM", panel.Description);
        Assert.AreEqual("Day progress", panel.MeterLabel);
    }

    [TestMethod]
    public void A24HourClockKeepsItsLeadingZero()
    {
        var panel = PanelContent.From(Clock, At(7, 5), new ClockSettings { Hour12 = false });

        Assert.AreEqual("0705", panel.ClockDigits);
        Assert.AreEqual("07:05", panel.ClockText);
        Assert.IsFalse(panel.Hour12);
    }

    [TestMethod]
    public void MidnightAndNoonRead12OnA12HourClock()
    {
        var midnight = PanelContent.From(Clock, At(0), new ClockSettings());
        Assert.AreEqual("1200", midnight.ClockDigits);
        Assert.IsFalse(midnight.IsAfternoon);
        Assert.AreEqual("  0", midnight.PercentDigits);

        var noon = PanelContent.From(Clock, At(12), new ClockSettings());
        Assert.AreEqual("1200", noon.ClockDigits);
        Assert.IsTrue(noon.IsAfternoon);
        Assert.AreEqual(" 50", noon.PercentDigits);
    }

    [TestMethod]
    public void TheEndOfTheDayRoundsTo100()
    {
        Assert.AreEqual("100", PanelContent.From(Clock, At(23, 59, 30), new ClockSettings()).PercentDigits);
    }

    [TestMethod]
    public void WorkdayModeUsesTheSuggestedHoursUntilSomeAreSet()
    {
        var panel = PanelContent.From(Clock, At(13), new ClockSettings { Mode = ClockMode.Workday });

        Assert.IsFalse(panel.IsDay);
        Assert.IsTrue(panel.ShowPercent);
        Assert.AreEqual(" 50", panel.PercentDigits);
        Assert.AreEqual("of shift", panel.Unit);
        Assert.AreEqual(new TimeRange(At(9), At(17)), panel.Range);
        Assert.IsFalse(panel.NeedsSetup);
        Assert.AreEqual("Workday progress", panel.MeterLabel);
        Assert.AreEqual("Progressive Day. 50% of shift. 1:00 PM", panel.Description);
    }

    [TestMethod]
    public void ABreakIsTaggedAndDoesNotCountAsWork()
    {
        var panel = PanelContent.From(Clock, At(12, 30), new ClockSettings { Mode = ClockMode.Workday, Schedule = WithBreak });

        Assert.IsTrue(panel.ShowPercent);
        Assert.AreEqual(43, panel.Percent); // three of seven working hours
        Assert.AreEqual("On break", panel.Tag);
        Assert.AreEqual("Progressive Day. 43% of shift, on break. 12:30 PM", panel.Description);
    }

    [TestMethod]
    public void TheDayShowsOutsideWorkHoursUntilThatIsSwitchedOff()
    {
        Assert.IsTrue(new ClockSettings().AutoDay);

        var after = PanelContent.From(Clock, At(18), new ClockSettings { Mode = ClockMode.Workday });
        Assert.IsTrue(after.IsDay);
        Assert.AreEqual("Shift done", after.Tag);

        var working = PanelContent.From(Clock, At(13), new ClockSettings { Mode = ClockMode.Workday });
        Assert.IsFalse(working.IsDay);
    }

    [TestMethod]
    [DataRow(7, 17, "Before work", 17)]
    [DataRow(18, 17, "Shift complete", 17)]
    [DataRow(10, 20, "Day off", 22)] // Saturday: the timeline shows Monday's shift
    public void OutsideTheShiftTheStateReplacesThePercent(int hour, int day, string state, int shiftDay)
    {
        // With "Show the day outside work hours" switched off, the shift stays.
        var panel = PanelContent.From(Clock, At(hour, day: day), new ClockSettings { Mode = ClockMode.Workday, AutoDay = false });

        Assert.IsFalse(panel.IsDay);
        Assert.IsFalse(panel.ShowPercent);
        Assert.AreEqual(state, panel.State);
        Assert.AreEqual(new TimeRange(At(9, day: shiftDay), At(17, day: shiftDay)), panel.Range);
        StringAssert.StartsWith(panel.Description, $"Progressive Day. {state}. ");
    }

    [TestMethod]
    public void WorkHoursThatDoNotAddUpAskForSetup()
    {
        var broken = new WorkSchedule([], "09:00", "17:00");
        var panel = PanelContent.From(Clock, At(10), new ClockSettings { Mode = ClockMode.Workday, Schedule = broken });

        Assert.IsTrue(panel.NeedsSetup);
        Assert.AreEqual("No work hours yet", panel.State);
        Assert.IsNull(panel.Range);
    }

    [TestMethod]
    [DataRow(7, 17, "Before work")]
    [DataRow(18, 17, "Shift done")]
    [DataRow(10, 20, "Day off")]
    public void OutsideWorkHoursTheDayCanTakeOver(int hour, int day, string tag)
    {
        var settings = new ClockSettings { Mode = ClockMode.Workday, AutoDay = true };
        var panel = PanelContent.From(Clock, At(hour, day: day), settings);

        Assert.IsTrue(panel.IsDay);
        Assert.IsTrue(panel.ShowPercent);
        Assert.AreEqual("of today", panel.Unit);
        Assert.AreEqual(tag, panel.Tag);
        Assert.AreEqual(new TimeRange(At(0, day: day), At(0, day: day + 1)), panel.Range);

        // Pressing Workday then looks at the shift without changing the mode.
        var peek = PanelContent.From(Clock, At(hour, day: day), settings, peekWorkday: true);
        Assert.IsFalse(peek.IsDay);
        Assert.IsFalse(peek.ShowPercent);
        Assert.AreEqual(string.Empty, peek.Tag);
    }

    [TestMethod]
    public void PressingDayOrWorkdaySetsTheMode()
    {
        var day = new ClockSettings();

        var (chosen, peek) = PanelContent.Choose(Clock, At(10), day, ClockMode.Workday);
        Assert.AreEqual(ClockMode.Workday, chosen.Mode);
        Assert.IsFalse(peek);

        // Pressing the mode that is already set changes nothing.
        Assert.AreSame(day, PanelContent.Choose(Clock, At(10), day, ClockMode.Day).Settings);
        Assert.AreEqual(ClockMode.Day, PanelContent.Choose(Clock, At(10), chosen, ClockMode.Day).Settings.Mode);
    }

    [TestMethod]
    public void WhileTheDayShowsAfterWorkTheModeStaysWorkday()
    {
        var settings = new ClockSettings { Mode = ClockMode.Workday, AutoDay = true };

        // After the shift: Workday looks at it, Day goes back, and neither changes what is saved.
        var look = PanelContent.Choose(Clock, At(18), settings, ClockMode.Workday);
        Assert.AreSame(settings, look.Settings);
        Assert.IsTrue(look.PeekWorkday);

        var back = PanelContent.Choose(Clock, At(18), settings, ClockMode.Day);
        Assert.AreSame(settings, back.Settings);
        Assert.IsFalse(back.PeekWorkday);

        // During the shift the switch works as usual.
        var during = PanelContent.Choose(Clock, At(10), settings, ClockMode.Day);
        Assert.AreEqual(ClockMode.Day, during.Settings.Mode);
        Assert.IsFalse(during.PeekWorkday);
    }

    [TestMethod]
    public void DuringTheShiftTheDayDoesNotTakeOver()
    {
        var panel = PanelContent.From(Clock, At(10), new ClockSettings { Mode = ClockMode.Workday, AutoDay = true });

        Assert.IsFalse(panel.IsDay);
        Assert.AreEqual("of shift", panel.Unit);
    }
}

[TestClass]
public class TimelineContentTests
{
    private const double Hour = 3_600_000;
    private static readonly ProgressClock Clock = new(TimeZoneInfo.Utc);
    private static readonly WorkSchedule WithBreak = new([1, 2, 3, 4, 5], "09:00", "17:00", "12:00", "13:00");

    private static long At(int hour, int minute = 0, int day = 17) => PanelContentTests.At(hour, minute, 0, day);

    private static TimelineContent Day(long now, ClockSettings? settings = null)
    {
        var panel = PanelContent.From(Clock, now, settings ?? new ClockSettings());
        return panel.Timeline(panel.Range!.Value.Start, panel.Range.Value.End, dark: true);
    }

    private static TimelineContent Workday(long now, WorkSchedule? schedule = null, IReadOnlyList<string>? alarms = null)
    {
        var settings = new ClockSettings { Mode = ClockMode.Workday, Schedule = schedule, AlarmTimes = alarms ?? [] };
        var panel = PanelContent.From(Clock, now, settings);
        return panel.Timeline(panel.Range!.Value.Start, panel.Range.Value.End, dark: true);
    }

    [TestMethod]
    public void TheDaysScaleHasHalfHourTicksAndEveryHourNumbered()
    {
        var timeline = Day(At(14, 37));

        Assert.HasCount(49, timeline.Ticks);
        Assert.AreEqual(new ScaleTick(0, 2, 12, ScaleColor.TickPast), timeline.Ticks[0]);
        Assert.AreEqual(new ScaleTick(0.5 / 24, 2, 8, ScaleColor.TickPast), timeline.Ticks[1]);
        Assert.AreEqual(new ScaleTick(14.5 / 24, 2, 8, ScaleColor.TickPast), timeline.Ticks[29]);
        Assert.AreEqual(new ScaleTick(15.0 / 24, 2, 12, ScaleColor.Tick), timeline.Ticks[30]);
        Assert.AreEqual(new ScaleTick(1, 2, 12, ScaleColor.Tick), timeline.Ticks[48]);

        Assert.HasCount(25, timeline.Labels);
        Assert.AreEqual(new ScaleLabel(0, "0", 24, false, ScaleColor.LabelPast), timeline.Labels[0]);
        Assert.AreEqual(new ScaleLabel(14.0 / 24, "14", 24, false, ScaleColor.LabelPast), timeline.Labels[14]);
        Assert.AreEqual(new ScaleLabel(15.0 / 24, "15", 24, false, ScaleColor.Label), timeline.Labels[15]);
        Assert.AreEqual(new ScaleLabel(1, "24", 24, false, ScaleColor.Label), timeline.Labels[24]);
    }

    [TestMethod]
    public void TheDaysBlocksFillUpToNow()
    {
        var timeline = Day(At(14, 37));

        Assert.HasCount(ProgressClock.TimelineBlockCount, timeline.Blocks);
        Assert.IsTrue(timeline.Blocks.All(block => block.Kind == BlockKind.Fill));
        Assert.IsTrue(timeline.Blocks.Take(29).All(block => block is { Current: false, FillOpacity: 1 }));
        Assert.IsTrue(timeline.Blocks[29].Current);
        Assert.AreEqual(0.3 + (0.7 * 7 / 30), timeline.Blocks[29].FillOpacity, 1e-9);
        Assert.IsTrue(timeline.Blocks.Skip(30).All(block => block is { Current: false, FillOpacity: 0 }));
        Assert.AreEqual(1, timeline.Blocks.Count(block => block.Current));

        // The colour runs from blue through violet to red across the bar.
        Assert.AreEqual(ProgressClock.ProgressColor(0.5 / 48, true), timeline.Blocks[0].Fill);
        Assert.AreEqual(ProgressClock.ProgressColor(47.5 / 48, true), timeline.Blocks[47].Fill);
        Assert.AreNotEqual(timeline.Blocks[0].Fill, Day(At(14, 37)).Blocks[47].Fill);
    }

    [TestMethod]
    public void TheDayShowsTheShiftUnderTheBar()
    {
        var timeline = Day(At(14, 37), new ClockSettings { Schedule = WithBreak });

        Assert.HasCount(3, timeline.Segments);
        AssertSegment(9.0 / 24, 3.0 / 24, false, timeline.Segments[0]);
        AssertSegment(12.0 / 24, 1.0 / 24, true, timeline.Segments[1]);
        AssertSegment(13.0 / 24, 4.0 / 24, false, timeline.Segments[2]);
        CollectionAssert.AreEqual(new[] { 9.0 / 24, 17.0 / 24 }, timeline.Caps.ToArray());
    }

    [TestMethod]
    public void ADayOffHasNoShiftLine()
    {
        var timeline = Day(At(10, day: 20));

        Assert.IsEmpty(timeline.Segments);
        Assert.IsEmpty(timeline.Caps);
    }

    [TestMethod]
    public void AnOvernightShiftShowsItsTwoPartsOfTheDay()
    {
        // Monday to Friday, 22:00 to 06:00: Wednesday has the end of Tuesday's and the start of its own.
        var timeline = Day(At(12), new ClockSettings { Schedule = new([1, 2, 3, 4, 5], "22:00", "06:00") });

        Assert.HasCount(2, timeline.Segments);
        AssertSegment(0, 6.0 / 24, false, timeline.Segments[0]);
        AssertSegment(22.0 / 24, 2.0 / 24, false, timeline.Segments[1]);
        CollectionAssert.AreEqual(new[] { 6.0 / 24, 22.0 / 24 }, timeline.Caps.ToArray());
    }

    [TestMethod]
    public void AShiftsScaleIsFinerAndMarksItsEnds()
    {
        var timeline = Workday(At(13));

        // Eight hours is 226 px an hour: a tick every five minutes from 9 to 5, the shortest
        // between the ten-minute ones, and a block for each five minutes.
        Assert.HasCount(97, timeline.Ticks);
        Assert.AreEqual(new ScaleTick(0, 4, 18, ScaleColor.ShiftPast), timeline.Ticks[0]);
        Assert.AreEqual(new ScaleTick(1.0 / 96, 2, 3, ScaleColor.TickPast), timeline.Ticks[1]);
        Assert.AreEqual(new ScaleTick(2.0 / 96, 2, 5, ScaleColor.TickPast), timeline.Ticks[2]);
        Assert.AreEqual(new ScaleTick(6.0 / 96, 2, 8, ScaleColor.TickPast), timeline.Ticks[6]);
        Assert.AreEqual(new ScaleTick(12.0 / 96, 2, 12, ScaleColor.TickPast), timeline.Ticks[12]);
        Assert.AreEqual(new ScaleTick(49.0 / 96, 2, 3, ScaleColor.Tick), timeline.Ticks[49]);
        Assert.AreEqual(new ScaleTick(50.0 / 96, 2, 5, ScaleColor.Tick), timeline.Ticks[50]);
        Assert.AreEqual(new ScaleTick(1, 4, 18, ScaleColor.Shift), timeline.Ticks[96]);
        Assert.HasCount(TimelineContent.FineBlockCount, timeline.Blocks);
        Assert.IsTrue(timeline.Blocks[48].Current, "13:00 starts the 49th five-minute block.");

        var halves = timeline.Labels.Where(label => label.Text == ":30").ToArray();
        Assert.HasCount(8, halves);
        Assert.AreEqual(new ScaleLabel(0.5 / 8, ":30", 19, false, ScaleColor.LabelPast), halves[0]);

        var hours = timeline.Labels.Where(label => label.Text != ":30").ToArray();
        Assert.HasCount(9, hours);
        Assert.AreEqual(new ScaleLabel(0, "9", 24, true, ScaleColor.ShiftPast), hours[0]);
        Assert.AreEqual(new ScaleLabel(4.0 / 8, "13", 24, false, ScaleColor.LabelPast), hours[4]);
        Assert.AreEqual(new ScaleLabel(5.0 / 8, "14", 24, false, ScaleColor.Label), hours[5]);
        Assert.AreEqual(new ScaleLabel(1, "17", 24, true, ScaleColor.Shift), hours[8]);

        Assert.IsEmpty(timeline.Segments);
        Assert.IsEmpty(timeline.Caps);
    }

    [TestMethod]
    public void AShiftsBreakIsStriped()
    {
        // Five-minute blocks: the break is blocks 36 to 47, and 12:30 starts block 42.
        var timeline = Workday(At(12, 30), WithBreak);
        var kinds = timeline.Blocks.Select(block => block.Kind).ToArray();

        Assert.IsTrue(kinds.Take(36).All(kind => kind == BlockKind.Fill));
        Assert.IsTrue(kinds.Skip(36).Take(6).All(kind => kind == BlockKind.BreakPassed));
        Assert.AreEqual(BlockKind.BreakNow, kinds[42]);
        Assert.IsTrue(kinds.Skip(43).Take(5).All(kind => kind == BlockKind.Break));
        Assert.IsTrue(kinds.Skip(48).All(kind => kind == BlockKind.Fill));
        Assert.IsTrue(timeline.Blocks[42].Current);
        Assert.IsTrue(timeline.Blocks.Take(36).All(block => block.FillOpacity == 1));
        Assert.IsTrue(timeline.Blocks.Skip(48).All(block => block.FillOpacity == 0));

        // The colour follows time worked, so across the break it moves on by two blocks' worth, not fourteen.
        var step = timeline.Blocks[35].Fill.R - timeline.Blocks[33].Fill.R;
        Assert.AreEqual(step, timeline.Blocks[49].Fill.R - timeline.Blocks[35].Fill.R, 1.0);
        Assert.IsGreaterThan(0, step);
    }

    [TestMethod]
    public void AnAlarmIsMarkedOnTheScale()
    {
        var timeline = Workday(At(13), alarms: ["15:00", "10:20", "20:00"]);

        // Two more ticks than the scale's own 97; the alarm at 20:00 is outside the shift.
        Assert.HasCount(99, timeline.Ticks);
        Assert.AreEqual(80.0 / 480, timeline.Ticks[97].Position, 1e-9);
        Assert.AreEqual(new ScaleTick(timeline.Ticks[97].Position, 4, 18, ScaleColor.Alarm), timeline.Ticks[97]);
        Assert.AreEqual(new ScaleTick(6.0 / 8, 4, 18, ScaleColor.Alarm), timeline.Ticks[98]);
        Assert.AreEqual(ScaleColor.Alarm, timeline.Labels.Single(label => label.Text == "15").Color);
        Assert.AreEqual(ScaleColor.LabelPast, timeline.Labels.Single(label => label.Text == "10").Color);
    }

    [TestMethod]
    public void ARangePartWayBetweenTheDayAndTheShiftCanBeDrawn()
    {
        // About half-way through the zoom from the day to a 9-to-5 shift.
        var panel = PanelContent.From(Clock, At(13), new ClockSettings { Mode = ClockMode.Workday });
        var timeline = panel.Timeline(At(4, 30) - 7_000, At(20, 30) + 7_000, dark: false);

        // Sixteen hours is 113 px an hour: ten-minute ticks and the usual 48 blocks, and no
        // tick is at an end of this range.
        Assert.HasCount(97, timeline.Ticks);
        Assert.IsTrue(timeline.Ticks.All(tick => tick.Height is 12 or 8 or 5));
        Assert.HasCount(ProgressClock.TimelineBlockCount, timeline.Blocks);
        Assert.IsTrue(timeline.Ticks.All(tick => tick.Width == 2));
        Assert.IsTrue(timeline.Ticks.All(tick => tick.Position is >= 0 and <= 1));
        Assert.AreEqual(1, timeline.Blocks.Count(block => block.Current));
    }

    [TestMethod]
    public void ALongRangeKeepsToHalfHourTicks()
    {
        var panel = PanelContent.From(Clock, At(13), new ClockSettings { Mode = ClockMode.Workday });
        var timeline = panel.Timeline(At(0), At(0) + (26 * Hour), dark: true);

        Assert.HasCount(53, timeline.Ticks);
        Assert.IsFalse(timeline.Labels.Any(label => label.Text == ":30"));
        Assert.HasCount(ProgressClock.TimelineBlockCount, timeline.Blocks);
    }

    private static void AssertSegment(double position, double width, bool isBreak, ShiftSegment actual)
    {
        Assert.AreEqual(position, actual.Position, 1e-9);
        Assert.AreEqual(width, actual.Width, 1e-9);
        Assert.AreEqual(isBreak, actual.Break);
    }
}

[TestClass]
public class SevenSegmentLayoutTests
{
    [TestMethod]
    public void EachDigitLightsItsSegments()
    {
        Assert.AreEqual("abcdef", SevenSegmentLayout.LitSegments('0'));
        Assert.AreEqual("bc", SevenSegmentLayout.LitSegments('1'));
        Assert.AreEqual("abc", SevenSegmentLayout.LitSegments('7'));
        Assert.AreEqual("abcdefg", SevenSegmentLayout.LitSegments('8'));
        Assert.AreEqual(string.Empty, SevenSegmentLayout.LitSegments(' '));
        Assert.AreEqual(string.Empty, SevenSegmentLayout.LitSegments(':'));
    }

    [TestMethod]
    public void AClockHasFourDigitsAndAColon()
    {
        var layout = SevenSegmentLayout.Create("88:88", 56);

        Assert.AreEqual(4, layout.DigitCount);
        Assert.HasCount(28, layout.Segments);
        Assert.HasCount(2, layout.Dots);
        Assert.AreEqual(56, layout.Height);
        Assert.AreEqual(5.6, layout.Shift, 1e-9);

        // Four digits 0.52 high wide, three gaps of 0.16, a colon of 0.22 + 0.064, and 0.12 for the lean.
        Assert.AreEqual(56 * ((4 * 0.52) + (3 * 0.16) + 0.22 + 0.064 + 0.12), layout.Width, 1e-9);

        // Everything is drawn inside the digits' height and before the room kept for the lean.
        var points = layout.Segments.SelectMany(segment => segment.Points).ToArray();
        Assert.AreEqual(0, points.Min(point => point.X), 1e-9);
        Assert.AreEqual(0, points.Min(point => point.Y), 1e-9);
        Assert.AreEqual(56, points.Max(point => point.Y), 1e-9);
        Assert.AreEqual(layout.Width - (56 * 0.12), points.Max(point => point.X), 1e-9);

        // The dots sit between the second and the third digit.
        var second = layout.Segments.Where(segment => segment.Digit == 1).SelectMany(segment => segment.Points).Max(point => point.X);
        var third = layout.Segments.Where(segment => segment.Digit == 2).SelectMany(segment => segment.Points).Min(point => point.X);
        Assert.IsTrue(layout.Dots.All(dot => dot.X > second && dot.X + dot.Size < third));
        Assert.IsTrue(layout.Dots[0].Y < 28 && layout.Dots[1].Y > 28);
    }

    [TestMethod]
    public void EverySegmentIsASixCorneredBar()
    {
        var layout = SevenSegmentLayout.Create("888", 62);

        Assert.AreEqual(3, layout.DigitCount);
        Assert.IsEmpty(layout.Dots);
        Assert.IsTrue(layout.Segments.All(segment => segment.Points.Count == 6));
        CollectionAssert.AreEqual("agdfbec".ToCharArray(), layout.Segments.Take(7).Select(segment => segment.Name).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, layout.Segments.Select(segment => segment.Digit).Distinct().ToArray());
    }

    [TestMethod]
    public void ADecimalPointSitsOnTheBaselineBetweenTwoDigits()
    {
        var layout = SevenSegmentLayout.Create("88.8", 60);

        Assert.AreEqual(3, layout.DigitCount);
        Assert.HasCount(1, layout.Dots);
        var point = layout.Dots[0];
        Assert.AreEqual(60, point.Y + point.Size, 1e-9);

        // The point starts in the gap after the second digit, and the third digit starts after it.
        double Left(int digit) => layout.Segments.Where(segment => segment.Digit == digit).SelectMany(segment => segment.Points).Min(p => p.X);
        double Right(int digit) => layout.Segments.Where(segment => segment.Digit == digit).SelectMany(segment => segment.Points).Max(p => p.X);
        Assert.IsTrue(point.X > Right(1) && point.X + point.Size < Left(2));

        // It takes less room than a digit does.
        Assert.IsTrue(layout.Width < SevenSegmentLayout.Create("8888", 60).Width);
        Assert.IsTrue(layout.Width > SevenSegmentLayout.Create("888", 60).Width);
    }

    [TestMethod]
    public void AThousandsCommaIsAGapWithNothingDrawn()
    {
        var plain = SevenSegmentLayout.Create("8888", 40);
        var grouped = SevenSegmentLayout.Create("8,888", 40);

        Assert.AreEqual(4, grouped.DigitCount);
        Assert.IsEmpty(grouped.Dots);
        Assert.AreEqual(plain.Width + (40 * 0.16 * 0.9), grouped.Width, 1e-9);
    }
}

[TestClass]
public class ClockSettingsTests
{
    [TestMethod]
    public void TheClocksSettingsAreKeptInTheFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                NetworkAdapterId = "x",
                Clock = new ClockSettings
                {
                    Mode = ClockMode.Workday,
                    Hour12 = false,
                    Schedule = new([1, 3, 5], "08:30", "16:45", "12:00", "12:30"),
                    AlarmTimes = ["07:00", "15:00"],
                    AutoDay = true,
                },
            };

            Assert.IsTrue(new SettingsStore(path).Save(settings));
            Assert.AreEqual(settings, new SettingsStore(path).Load());

            // The mode is written as a word, and the hours in use are not written at all.
            var text = File.ReadAllText(path);
            StringAssert.Contains(text, "\"Workday\"");
            Assert.IsFalse(text.Contains("EffectiveSchedule", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(text.Contains("isValid", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AFileFromBeforeTheClockLoadsWithTheDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """{ "NetworkAdapterId": "x" }""");
            var settings = new SettingsStore(path).Load();

            Assert.AreEqual("x", settings.NetworkAdapterId);
            Assert.AreEqual(new ClockSettings(), settings.Clock);
            Assert.AreEqual(ClockMode.Day, settings.Clock.Mode);
            Assert.IsTrue(settings.Clock.Hour12);
            Assert.AreEqual(WorkSchedule.Suggested, settings.Clock.EffectiveSchedule);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void AHandEditedFileMayLeaveThingsOut()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """
                {
                  // comments and a trailing comma are fine
                  "Clock": { "Mode": "Workday", "AlarmTimes": null, },
                }
                """);
            var settings = new SettingsStore(path).Load();

            Assert.AreEqual(ClockMode.Workday, settings.Clock.Mode);
            Assert.IsEmpty(settings.Clock.AlarmTimes);

            File.WriteAllText(path, """{ "Clock": null }""");
            Assert.AreEqual(new ClockSettings(), new SettingsStore(path).Load().Clock);

            // Work hours with parts missing load, and count as not set.
            File.WriteAllText(path, """{ "clock": { "mode": "Workday", "schedule": { "start": "09:00" } } }""");
            var partial = new SettingsStore(path).Load().Clock;
            Assert.IsFalse(partial.EffectiveSchedule.IsValid);
            Assert.IsTrue(PanelContent.From(new ProgressClock(TimeZoneInfo.Utc), 0, partial).NeedsSetup);

            // A mode that does not exist is a damaged file: the defaults.
            File.WriteAllText(path, """{ "networkAdapterId": "x", "clock": { "mode": "Weekend" } }""");
            Assert.AreEqual(new AppSettings(), new SettingsStore(path).Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void SettingsWithTheSameAlarmsAndHoursAreEqual()
    {
        var one = new ClockSettings { AlarmTimes = ["07:00"], Schedule = new([1, 2], "09:00", "17:00") };
        var other = new ClockSettings { AlarmTimes = ["07:00"], Schedule = new([1, 2], "09:00", "17:00") };

        Assert.AreEqual(one, other);
        Assert.AreEqual(one.GetHashCode(), other.GetHashCode());
        Assert.AreNotEqual(one, other with { AlarmTimes = ["07:30"] });
        Assert.AreNotEqual(one, other with { Schedule = new([1, 3], "09:00", "17:00") });
    }
}
