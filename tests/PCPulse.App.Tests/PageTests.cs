using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Kiosk;
using PCPulse.Monitoring;
using PCPulse.Pages;

namespace PCPulse.App.Tests;

[TestClass]
public class DashboardViewTests
{
    [TestMethod]
    public void APageIsNamedInAnyCase()
    {
        Assert.AreEqual(DashboardView.Cpu, DashboardViews.Parse("cpu"));
        Assert.AreEqual(DashboardView.Temperatures, DashboardViews.Parse("TEMPERATURES"));
        Assert.AreEqual(DashboardView.Overview, DashboardViews.Parse("Overview"));
        Assert.AreEqual(DashboardView.Settings, DashboardViews.Parse("settings"));
    }

    [TestMethod]
    public void OnlyTheOverviewAndAPageHaveAMoveBetweenThem()
    {
        Assert.AreEqual(ViewMove.Open, DashboardViews.Move(DashboardView.Overview, DashboardView.Cpu));
        Assert.AreEqual(ViewMove.Open, DashboardViews.Move(DashboardView.Overview, DashboardView.Settings));
        Assert.AreEqual(ViewMove.Back, DashboardViews.Move(DashboardView.Network, DashboardView.Overview));
        Assert.AreEqual(ViewMove.Back, DashboardViews.Move(DashboardView.Clock, DashboardView.Overview));

        // One page in another's place, or nothing new: at once.
        Assert.AreEqual(ViewMove.None, DashboardViews.Move(DashboardView.Clock, DashboardView.Settings));
        Assert.AreEqual(ViewMove.None, DashboardViews.Move(DashboardView.Overview, DashboardView.Overview));
        Assert.AreEqual(ViewMove.None, DashboardViews.Move(DashboardView.Disk, DashboardView.Disk));
    }

    [TestMethod]
    public void AMoveStartsFromItsCardAsPartsOfTheDashboard()
    {
        Assert.AreEqual((0.5, 0.25), DashboardViews.MoveOrigin(960, 270, 1920, 1080));
        Assert.AreEqual((0, 1), DashboardViews.MoveOrigin(-40, 2000, 1920, 1080));

        // Without a card or a size to go by: the middle.
        Assert.AreEqual((0.5, 0.5), DashboardViews.MoveOrigin(double.NaN, double.NaN, 1920, 1080));
        Assert.AreEqual((0.5, 0.5), DashboardViews.MoveOrigin(960, 270, 0, 0));
    }

    [TestMethod]
    public void OtherWordsAndNumbersNameNoPage()
    {
        Assert.IsNull(DashboardViews.Parse("fans"));
        Assert.IsNull(DashboardViews.Parse("1"));
        Assert.IsNull(DashboardViews.Parse(""));
        Assert.IsNull(DashboardViews.Parse(null));
    }

    [TestMethod]
    public void TheDashboardOpensOnItsOverviewUnlessAPageIsAskedFor()
    {
        Assert.AreEqual(DashboardView.Overview, KioskOptions.Parse([]).StartView);
        Assert.AreEqual(DashboardView.Overview, KioskOptions.Parse(["--page", "fans"]).StartView);
        Assert.AreEqual(DashboardView.Overview, KioskOptions.Parse(["--page"]).StartView);
        Assert.AreEqual(DashboardView.Cpu, KioskOptions.Parse(["--windowed", "--PAGE", "Cpu", "--theme", "light"]).StartView);
        Assert.AreEqual(AppTheme.Light, KioskOptions.Parse(["--windowed", "--PAGE", "Cpu", "--theme", "light"]).Theme);
    }
}

[TestClass]
public class CpuPageContentTests
{
    [TestMethod]
    public void ThePageShowsTheMockupsFigures()
    {
        var page = Page();

        Assert.AreEqual("11th Gen Intel(R) Core(TM) i7-11700 @ 2.50GHz", page.Processor);
        Assert.AreEqual("27%", page.Utilization);
        Assert.AreEqual("4.41 GHz", page.Speed);
        Assert.AreEqual("368", page.Processes);
        Assert.AreEqual("6,761", page.Threads);
        Assert.AreEqual("193,297", page.Handles);
        Assert.AreEqual("0:02:25:07", page.UpTime);
        Assert.AreEqual("2.50 GHz", page.BaseSpeed);
        Assert.AreEqual("16", page.LogicalProcessors);
        Assert.HasCount(16, page.Cores);
        Assert.AreEqual("CPU, utilization 27 percent, 4.41 GHz", page.Description);
        Assert.IsNull(page.Temperature);
    }

    [TestMethod]
    public void TheBusiestFiveProcessesAreListed()
    {
        var page = Page();

        Assert.HasCount(5, page.TopProcesses);
        Assert.AreEqual(new BarRow("Rainmeter", 0.031, "3.1%"), page.TopProcesses[0] with { Bar = Math.Round(page.TopProcesses[0].Bar, 6) });
        Assert.AreEqual("Microsoft.CmdPal.UI", page.TopProcesses[4].Name);
        Assert.AreEqual("0.6%", page.TopProcesses[4].Text);
    }

    [TestMethod]
    public void MissingFiguresShowADash()
    {
        var page = CpuPageContent.From("CPU", 0, 0, 0, 0, 0, 0, TimeSpan.Zero, 8, [], [], [], null);

        Assert.AreEqual("0%", page.Utilization);
        Assert.AreEqual("—", page.Speed);
        Assert.AreEqual("—", page.BaseSpeed);
        Assert.AreEqual("0:00:00:00", page.UpTime);
        Assert.IsEmpty(page.TopProcesses);
        Assert.AreEqual("CPU, utilization 0 percent", page.Description);
    }

    [TestMethod]
    public void SharesAndCountsAreFormattedTheSameEverywhere()
    {
        Assert.AreEqual("0.0%", PageText.Share(0));
        Assert.AreEqual("12.3%", PageText.Share(12.34));
        Assert.AreEqual("100.0%", PageText.Share(250));
        Assert.AreEqual("0.0%", PageText.Share(double.NaN));
        Assert.AreEqual("1,234,567", PageText.Count(1234567));
        Assert.AreEqual("0", PageText.Count(0));
    }

    private static CpuPageContent Page() => CpuPageContent.From(
        "11th Gen Intel(R) Core(TM) i7-11700 @ 2.50GHz",
        27.2,
        4410,
        2500,
        368,
        6761,
        193297,
        new TimeSpan(0, 2, 25, 7),
        16,
        [20f, 24f, 27f],
        new float[16],
        [new("Rainmeter", 3.1f), new("Taskmgr", 2.4f), new("Telegram", 1.2f), new("Ferdium", 0.9f), new("Microsoft.CmdPal.UI", 0.6f), new("explorer", 0.2f)],
        null);
}
