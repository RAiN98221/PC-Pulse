using PCPulse.Clock;
using PCPulse.ProgressiveDay;
using PCPulse.Settings;

namespace PCPulse.App.Tests;

[TestClass]
public class WorldClockContentTests
{
    private const string TokyoZone = "Tokyo Standard Time";
    private const string LondonZone = "GMT Standard Time";
    private const string LosAngelesZone = "Pacific Standard Time";

    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    private static readonly WorldClock Tokyo = new("Tokyo", TokyoZone);
    private static readonly WorldClock London = new("London", LondonZone);
    private static readonly WorldClock LosAngeles = new("Los Angeles", LosAngelesZone);

    /// <summary>A moment given in UTC, in milliseconds since 1970.</summary>
    private static long Utc(int year, int month, int day, int hour, int minute) =>
        new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    private static WorldClockContent One(WorldClock clock, long now, TimeZoneInfo local, bool hour12 = true) =>
        WorldClockContent.From([clock], now, local, hour12).Single();

    [TestMethod]
    public void AClockShowsTheTimeInItsZone()
    {
        // 14:37 in New York in winter is 19:37 UTC, which is 04:37 the next day in Tokyo.
        var now = Utc(2026, 12, 23, 19, 37);

        var tokyo = One(Tokyo, now, NewYork);
        Assert.AreEqual("Tokyo", tokyo.Name);
        Assert.AreEqual(" 437", tokyo.Digits);
        Assert.IsTrue(tokyo.Hour12);
        Assert.IsFalse(tokyo.IsAfternoon);
        Assert.AreEqual("Tomorrow", tokyo.DayTag);
        Assert.AreEqual("Tokyo: 4:37 AM, tomorrow", tokyo.Text);

        var london = One(London, now, NewYork);
        Assert.AreEqual(" 737", london.Digits);
        Assert.IsTrue(london.IsAfternoon);
        Assert.AreEqual(string.Empty, london.DayTag);
        Assert.AreEqual("London: 7:37 PM", london.Text);
    }

    [TestMethod]
    public void AClockFollowsThe24HourSetting()
    {
        var tokyo = One(Tokyo, Utc(2026, 12, 23, 19, 37), NewYork, hour12: false);

        Assert.AreEqual("0437", tokyo.Digits);
        Assert.IsFalse(tokyo.Hour12);
        Assert.AreEqual("Tokyo: 04:37, tomorrow", tokyo.Text);

        var london = One(London, Utc(2026, 12, 23, 19, 37), NewYork, hour12: false);
        Assert.AreEqual("1937", london.Digits);
        Assert.AreEqual("London: 19:37", london.Text);
    }

    [TestMethod]
    public void MidnightAndNoonReadTwelveOnA12HourClock()
    {
        Assert.AreEqual("1200", One(London, Utc(2026, 1, 10, 0, 0), TimeZoneInfo.Utc).Digits);
        Assert.IsFalse(One(London, Utc(2026, 1, 10, 0, 0), TimeZoneInfo.Utc).IsAfternoon);
        Assert.AreEqual("1200", One(London, Utc(2026, 1, 10, 12, 0), TimeZoneInfo.Utc).Digits);
        Assert.IsTrue(One(London, Utc(2026, 1, 10, 12, 0), TimeZoneInfo.Utc).IsAfternoon);
        Assert.AreEqual("0000", One(London, Utc(2026, 1, 10, 0, 0), TimeZoneInfo.Utc, hour12: false).Digits);
    }

    [TestMethod]
    public void AClockBehindCanStillBeOnYesterday()
    {
        // 01:30 in New York is 22:30 the evening before in Los Angeles.
        var clock = One(LosAngeles, Utc(2026, 12, 23, 6, 30), NewYork);

        Assert.AreEqual("1030", clock.Digits);
        Assert.IsTrue(clock.IsAfternoon);
        Assert.AreEqual("Yesterday", clock.DayTag);
        Assert.AreEqual("Los Angeles: 10:30 PM, yesterday", clock.Text);

        // Three hours later both are on the same date.
        Assert.AreEqual(string.Empty, One(LosAngeles, Utc(2026, 12, 23, 9, 30), NewYork).DayTag);
    }

    [TestMethod]
    public void TheDayTagGoesByTheDateHereNotTheDateInUtc()
    {
        // 23:30 UTC on the 23rd: already the 24th in Tokyo, and still the 23rd in New York.
        var now = Utc(2026, 12, 23, 23, 30);

        Assert.AreEqual("Tomorrow", One(Tokyo, now, NewYork).DayTag);
        Assert.AreEqual(string.Empty, One(Tokyo, now, TimeZoneInfo.FindSystemTimeZoneById(TokyoZone)).DayTag);
        Assert.AreEqual("Yesterday", One(new("New York", "Eastern Standard Time"), now, TimeZoneInfo.FindSystemTimeZoneById(TokyoZone)).DayTag);
    }

    [TestMethod]
    public void ZonesAtTheEndsOfTheWorldCanBeTwoDatesApart()
    {
        var bakerIsland = TimeZoneInfo.FindSystemTimeZoneById("Dateline Standard Time");
        var kiritimati = new WorldClock("Kiritimati", "Line Islands Standard Time");

        // 23:00 on the 10th at UTC−12 is 01:00 on the 12th at UTC+14.
        var clock = One(kiritimati, Utc(2026, 6, 11, 11, 0), bakerIsland);
        Assert.AreEqual(" 100", clock.Digits);
        Assert.AreEqual("+2 days", clock.DayTag);

        Assert.AreEqual("−2 days", WorldClockContent.DayTagFor(-2));
        Assert.AreEqual("Tomorrow", WorldClockContent.DayTagFor(1));
        Assert.AreEqual(string.Empty, WorldClockContent.DayTagFor(0));
    }

    [TestMethod]
    public void AClockFollowsItsZonesDaylightSavingTime()
    {
        // London's clocks went forward at 01:00 UTC on 29 March 2026, from 01:00 to 02:00.
        Assert.AreEqual("0059", One(London, Utc(2026, 3, 29, 0, 59), TimeZoneInfo.Utc, hour12: false).Digits);
        Assert.AreEqual("0200", One(London, Utc(2026, 3, 29, 1, 0), TimeZoneInfo.Utc, hour12: false).Digits);

        // And back at 01:00 UTC on 25 October 2026, from 02:00 to 01:00.
        Assert.AreEqual("0159", One(London, Utc(2026, 10, 25, 0, 59), TimeZoneInfo.Utc, hour12: false).Digits);
        Assert.AreEqual("0100", One(London, Utc(2026, 10, 25, 1, 0), TimeZoneInfo.Utc, hour12: false).Digits);

        // Los Angeles went forward at 10:00 UTC on 8 March 2026, from 02:00 to 03:00.
        Assert.AreEqual("0159", One(LosAngeles, Utc(2026, 3, 8, 9, 59), TimeZoneInfo.Utc, hour12: false).Digits);
        Assert.AreEqual("0300", One(LosAngeles, Utc(2026, 3, 8, 10, 0), TimeZoneInfo.Utc, hour12: false).Digits);
    }

    [TestMethod]
    public void AClockWithoutDaylightSavingStaysRightWhenTheClocksHereChange()
    {
        // New York went forward at 07:00 UTC on 8 March 2026. Tokyo has no daylight saving time,
        // so its clock moves on by a minute while the one here jumps an hour.
        var before = Utc(2026, 3, 8, 6, 59);
        var after = Utc(2026, 3, 8, 7, 0);
        var here = new ProgressClock(NewYork);

        Assert.AreEqual("1:59 AM", here.FormatTime(before, hour12: true));
        Assert.AreEqual("3:00 AM", here.FormatTime(after, hour12: true));
        Assert.AreEqual("Tokyo: 3:59 PM", One(Tokyo, before, NewYork).Text);
        Assert.AreEqual("Tokyo: 4:00 PM", One(Tokyo, after, NewYork).Text);
    }

    [TestMethod]
    public void AnUnknownZoneIsLeftOut()
    {
        var clocks = WorldClockContent.From(
            [Tokyo, new("Nowhere", "No Such Standard Time"), new("Blank", " "), London],
            Utc(2026, 12, 23, 19, 37),
            NewYork,
            hour12: true);

        CollectionAssert.AreEqual(new[] { "Tokyo", "London" }, clocks.Select(static clock => clock.Name).ToArray());
        Assert.AreEqual(0, WorldClockContent.From(null, 0, NewYork, hour12: true).Count);
        Assert.AreEqual(0, WorldClockContent.From([], 0, NewYork, hour12: true).Count);
    }

    [TestMethod]
    public void AClockKnowsItsPlaceInTheSettingsWhenOneBeforeItIsLeftOut()
    {
        var clocks = WorldClockContent.From(
            [Tokyo, new("Nowhere", "No Such Standard Time"), London, LosAngeles],
            Utc(2026, 12, 23, 19, 37),
            NewYork,
            hour12: true);

        // Three clocks show; dragging the third to the first place moves the settings' fourth to their first.
        CollectionAssert.AreEqual(new[] { 0, 2, 3 }, clocks.Select(static clock => clock.Index).ToArray());
    }

    [TestMethod]
    public void NoMoreThanFourClocksShow()
    {
        var six = Enumerable.Range(1, 6).Select(static n => new WorldClock($"Clock {n}", TokyoZone)).ToArray();

        Assert.AreEqual(4, WorldClockContent.From(six, 0, NewYork, hour12: true).Count);
    }

    [TestMethod]
    public void ThePanelCarriesTheWorldClocks()
    {
        var settings = new ClockSettings { Hour12 = false, WorldClocks = [Tokyo, London] };

        var panel = PanelContent.From(new ProgressClock(NewYork), Utc(2026, 12, 23, 19, 37), settings);

        Assert.AreEqual("1437", panel.ClockDigits);
        Assert.AreEqual(2, panel.WorldClocks.Count);
        Assert.AreEqual("Tokyo: 04:37, tomorrow", panel.WorldClocks[0].Text);
        Assert.AreEqual("London: 19:37", panel.WorldClocks[1].Text);
        Assert.AreEqual(0, PanelContent.From(new ProgressClock(NewYork), 0, new ClockSettings()).WorldClocks.Count);
    }
}

[TestClass]
public class WorldClockListTests
{
    private const string TokyoZone = "Tokyo Standard Time";

    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
    private static readonly long Winter = new DateTimeOffset(2026, 12, 23, 19, 37, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
    private static readonly long Summer = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    [TestMethod]
    public void AClockIsAddedAtTheEnd()
    {
        IReadOnlyList<WorldClock> clocks = [new("London", "GMT Standard Time")];

        var (added, error) = WorldClockList.Add(clocks, "  Tokyo ", TokyoZone);

        Assert.AreEqual(string.Empty, error);
        CollectionAssert.AreEqual(new WorldClock[] { new("London", "GMT Standard Time"), new("Tokyo", TokyoZone) }, added.ToArray());
        Assert.AreEqual(1, clocks.Count, "the list given is left as it was");
    }

    [TestMethod]
    public void AClockNeedsANameAndAZone()
    {
        IReadOnlyList<WorldClock> none = [];

        Assert.AreEqual("Enter a name for the clock.", WorldClockList.Add(none, "   ", TokyoZone).Error);
        Assert.AreEqual("Enter a name for the clock.", WorldClockList.Add(none, null, TokyoZone).Error);
        Assert.AreEqual("Choose a time zone.", WorldClockList.Add(none, "Tokyo", null).Error);
        Assert.AreEqual("Choose a time zone.", WorldClockList.Add(none, "Tokyo", string.Empty).Error);
        Assert.AreEqual("Choose a time zone.", WorldClockList.Add(none, "Tokyo", "No Such Standard Time").Error);
        Assert.AreSame(none, WorldClockList.Add(none, "Tokyo", null).Clocks);
    }

    [TestMethod]
    public void ALongNameIsCutToFit()
    {
        var (added, error) = WorldClockList.Add([], "San Francisco Bay Area", TokyoZone);

        Assert.AreEqual(string.Empty, error);
        Assert.AreEqual("San Francisco", added[0].Name, "14 characters, without the space left at the end");
    }

    [TestMethod]
    public void TheSameNameTwiceIsRefused()
    {
        IReadOnlyList<WorldClock> clocks = [new("Tokyo", TokyoZone)];

        Assert.AreEqual("A clock named tokyo already exists.", WorldClockList.Add(clocks, "tokyo", "Korea Standard Time").Error);
        Assert.AreEqual(string.Empty, WorldClockList.Add(clocks, "Osaka", TokyoZone).Error, "the same zone under another name is fine");
    }

    [TestMethod]
    public void AFifthClockIsRefused()
    {
        IReadOnlyList<WorldClock> clocks = [];
        foreach (var name in new[] { "One", "Two", "Three", "Four" })
        {
            (clocks, var error) = WorldClockList.Add(clocks, name, TokyoZone);
            Assert.AreEqual(string.Empty, error);
        }

        var (unchanged, refused) = WorldClockList.Add(clocks, "Five", TokyoZone);

        Assert.AreEqual("You can add up to 4 clocks. Remove one first.", refused);
        Assert.AreEqual(4, unchanged.Count);
    }

    [TestMethod]
    public void AClockIsRemovedByItsPlace()
    {
        IReadOnlyList<WorldClock> clocks = [new("A", TokyoZone), new("B", TokyoZone), new("C", TokyoZone)];

        CollectionAssert.AreEqual(new[] { "A", "C" }, WorldClockList.Remove(clocks, 1).Select(static clock => clock.Name).ToArray());
        Assert.AreEqual(3, WorldClockList.Remove(clocks, 7).Count);
    }

    [TestMethod]
    public void AClockIsMovedToAnotherPlace()
    {
        IReadOnlyList<WorldClock> clocks = [new("A", TokyoZone), new("B", TokyoZone), new("C", TokyoZone), new("D", TokyoZone)];
        static string Names(IReadOnlyList<WorldClock> list) => string.Concat(list.Select(static clock => clock.Name));

        Assert.AreEqual("DABC", Names(WorldClockList.Move(clocks, 3, 0)), "the last to the first place");
        Assert.AreEqual("BCDA", Names(WorldClockList.Move(clocks, 0, 3)), "the first to the last place");
        Assert.AreEqual("ACBD", Names(WorldClockList.Move(clocks, 1, 2)), "one place down");
        Assert.AreEqual("ACBD", Names(WorldClockList.Move(clocks, 2, 1)), "one place up");
        Assert.AreEqual("ABCD", Names(clocks), "the list given is left as it was");
    }

    [TestMethod]
    public void AMoveToOrFromAPlaceThereIsntChangesNothing()
    {
        IReadOnlyList<WorldClock> clocks = [new("A", TokyoZone), new("B", TokyoZone)];

        Assert.AreSame(clocks, WorldClockList.Move(clocks, 1, 1));
        Assert.AreSame(clocks, WorldClockList.Move(clocks, -1, 0));
        Assert.AreSame(clocks, WorldClockList.Move(clocks, 0, 2));
        Assert.AreSame(clocks, WorldClockList.Move(clocks, 2, 0));
        Assert.AreSame(clocks, WorldClockList.Move(clocks, 0, -1));
    }

    [TestMethod]
    public void AMovedListIsKeptAsAnotherSetting()
    {
        var before = new ClockSettings { WorldClocks = [new("A", TokyoZone), new("B", TokyoZone)] };
        var after = before with { WorldClocks = WorldClockList.Move(before.WorldClocks, 0, 1) };

        Assert.AreNotEqual(before, after, "so the new order is saved");
        Assert.AreEqual("B", after.Normalized().WorldClocks[0].Name);
    }

    [TestMethod]
    public void TheDifferenceFromHereIsInWords()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById(TokyoZone);
        var losAngeles = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var london = TimeZoneInfo.FindSystemTimeZoneById("GMT Standard Time");
        var india = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        var nepal = TimeZoneInfo.FindSystemTimeZoneById("Nepal Standard Time");

        Assert.AreEqual("14 hours ahead", WorldClockList.Difference(tokyo, NewYork, Winter));
        Assert.AreEqual("13 hours ahead", WorldClockList.Difference(tokyo, NewYork, Summer), "New York is on daylight saving time");
        Assert.AreEqual("3 hours behind", WorldClockList.Difference(losAngeles, NewYork, Winter));
        Assert.AreEqual("5 hours ahead", WorldClockList.Difference(london, NewYork, Winter));
        Assert.AreEqual("1 hour ahead", WorldClockList.Difference(london, TimeZoneInfo.Utc, Summer));
        Assert.AreEqual("Same time as here", WorldClockList.Difference(london, TimeZoneInfo.Utc, Winter));
        Assert.AreEqual("5 hours 30 minutes ahead", WorldClockList.Difference(india, TimeZoneInfo.Utc, Winter));
        Assert.AreEqual("15 minutes ahead", WorldClockList.Difference(nepal, india, Winter));
        Assert.AreEqual("10 hours 30 minutes behind", WorldClockList.Difference(NewYork, india, Winter));
    }

    [TestMethod]
    public void ASavedClockIsDescribedByItsZone()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById(TokyoZone);

        Assert.AreEqual(tokyo.DisplayName + " · 14 hours ahead", WorldClockList.Describe(new("Tokyo", TokyoZone), NewYork, Winter));
        Assert.AreEqual(
            "Unknown time zone (No Such Standard Time) · not shown on the dashboard",
            WorldClockList.Describe(new("Nowhere", "No Such Standard Time"), NewYork, Winter));
    }

    [TestMethod]
    public void AHandEditedListIsTidied()
    {
        IReadOnlyList<WorldClock> tidy = [new("Tokyo", TokyoZone)];
        Assert.AreSame(tidy, WorldClockList.Normalized(tidy), "a list that is fine is kept as it is");
        Assert.AreEqual(0, WorldClockList.Normalized(null).Count);

        IReadOnlyList<WorldClock> rough =
        [
            new("  Tokyo  ", " Tokyo Standard Time "),
            new(" ", TokyoZone),
            new("No zone", " "),
            null!,
            new("A name that is far too long", TokyoZone),
            new("Three", TokyoZone),
            new("Four", TokyoZone),
            new("Five", TokyoZone),
        ];

        CollectionAssert.AreEqual(
            new WorldClock[] { new("Tokyo", TokyoZone), new("A name that is", TokyoZone), new("Three", TokyoZone), new("Four", TokyoZone) },
            WorldClockList.Normalized(rough).ToArray());
    }

    [TestMethod]
    public void TheClocksAreKeptInTheSettingsFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pcpulse-test-{Guid.NewGuid():N}.json");
        try
        {
            var settings = new AppSettings
            {
                Clock = new ClockSettings { WorldClocks = [new("Tokyo", TokyoZone), new("London", "GMT Standard Time")] },
            };

            var store = new SettingsStore(path);
            Assert.IsTrue(store.Save(settings));
            Assert.AreEqual(settings, store.Load());
            var text = File.ReadAllText(path);
            StringAssert.Contains(text, "\"worldClocks\": [");
            StringAssert.Contains(text, "\"name\": \"Tokyo\"");
            StringAssert.Contains(text, "\"timeZoneId\": \"Tokyo Standard Time\"");

            // A file from before world clocks has none, and one edited by hand is tidied.
            File.WriteAllText(path, """{ "clock": { "hour12": false } }""");
            Assert.AreEqual(0, store.Load().Clock.WorldClocks.Count);
            File.WriteAllText(path, """{ "clock": { "worldClocks": [ { "name": " Tokyo ", "timeZoneId": "Tokyo Standard Time" }, { "name": "" } ] } }""");
            CollectionAssert.AreEqual(new WorldClock[] { new("Tokyo", TokyoZone) }, store.Load().Clock.WorldClocks.ToArray());
            File.WriteAllText(path, """{ "clock": { "worldClocks": null } }""");
            Assert.AreEqual(0, store.Load().Clock.WorldClocks.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void SettingsWithOtherClocksAreNotEqual()
    {
        var one = new ClockSettings { WorldClocks = [new("Tokyo", TokyoZone)] };

        Assert.AreEqual(one, new ClockSettings { WorldClocks = [new("Tokyo", TokyoZone)] });
        Assert.AreNotEqual(one, new ClockSettings());
        Assert.AreNotEqual(one, new ClockSettings { WorldClocks = [new("Osaka", TokyoZone)] });
    }
}
