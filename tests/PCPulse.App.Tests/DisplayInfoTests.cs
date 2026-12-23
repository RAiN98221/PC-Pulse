using PCPulse.Kiosk;

namespace PCPulse.App.Tests;

[TestClass]
public class DisplayInfoTests
{
    [TestMethod]
    // The interface name EnumDisplayDevices returns with EDD_GET_DEVICE_INTERFACE_NAME.
    [DataRow(@"\\?\DISPLAY#HJP7000#5&60e4c4c&0&UID4358#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}", "HJP7000")]
    // The device id it returns without that flag.
    [DataRow(@"MONITOR\HJP7000\{4d36e96e-e325-11ce-bfc1-08002be10318}\0003", "HJP7000")]
    // The instance name WMI reports.
    [DataRow(@"DISPLAY\RTK2277\5&60e4c4c&0&UID4352_0", "RTK2277")]
    [DataRow(@"\\?\display#mtkffff#5&60e4c4c&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}", "MTKFFFF")]
    public void HardwareIdIsReadFromADeviceId(string deviceId, string expected)
    {
        Assert.AreEqual(expected, DisplayInfo.ParseHardwareId(deviceId));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(@"\\.\DISPLAY9")]
    [DataRow("HJP7000")]
    [DataRow(@"DISPLAY\")]
    public void HardwareIdIsEmptyWhenTheDeviceIdHasNone(string deviceId)
    {
        Assert.AreEqual(string.Empty, DisplayInfo.ParseHardwareId(deviceId));
    }

    private static readonly DisplayInfo Main = new(1, "RTK2277", 0, 0, 2560, 1440, IsPrimary: true);
    private static readonly DisplayInfo Side = new(2, "RTK2277", 2560, 0, 2560, 1440, IsPrimary: false);
    private static readonly DisplayInfo Small = new(3, "HJP7000", 320, 1440, 1920, 1080, IsPrimary: false);

    [TestMethod]
    public void TheDisplayWithTheWantedIdIsChosen()
    {
        Assert.AreEqual(Small, DisplayInfo.Find([Main, Side, Small], "HJP7000"));
    }

    [TestMethod]
    public void TheIdIsMatchedWithoutRegardToCase()
    {
        Assert.AreEqual(Small, DisplayInfo.Find([Main, Small], "hjp7000"));
    }

    [TestMethod]
    public void NoDisplayIsChosenWhileTheWantedOneIsUnplugged()
    {
        Assert.IsNull(DisplayInfo.Find([Main, Side], "HJP7000"));
    }

    [TestMethod]
    public void TheFirstOfTwoIdenticalDisplaysIsChosen()
    {
        Assert.AreEqual(Main, DisplayInfo.Find([Main, Side], "RTK2277"));
    }

    [TestMethod]
    public void PrimaryNamesThePrimaryDisplay()
    {
        Assert.AreEqual(Main, DisplayInfo.Find([Small, Main], "primary"));
    }

    [TestMethod]
    public void NoDisplayIsChosenForAnEmptyId()
    {
        Assert.IsNull(DisplayInfo.Find([new DisplayInfo(4, string.Empty, 0, 0, 800, 600, IsPrimary: false)], string.Empty));
    }

    // This PC's four displays: two monitors of one model, the ultrawide below them and the 7-inch panel.
    private static readonly DisplayInfo First = new(1, "RTK2277", 0, 0, 1920, 1080, IsPrimary: true);
    private static readonly DisplayInfo Twin = new(2, "RTK2277", -709, 2520, 1920, 1080, IsPrimary: false);
    private static readonly DisplayInfo Wide = new(3, "MTKFFFF", -1519, 1080, 3440, 1440, IsPrimary: false);
    private static readonly DisplayInfo Panel = new(4, "HJP7000", -1920, 0, 1920, 1080, IsPrimary: false);
    private static readonly DisplayInfo[] Desk = [Wide, Twin, Panel, First];

    [TestMethod]
    public void OfTwoMonitorsOfOneModelTheOneMadeFullScreenOnIsChosen()
    {
        // By the id alone it is the main display; with the corner it was made full screen on, that one.
        Assert.AreSame(First, DisplayInfo.Find(Desk, "RTK2277"));
        Assert.AreSame(Twin, DisplayInfo.Find(Desk, "RTK2277", new ScreenPoint(-709, 2520)));
        Assert.AreSame(First, DisplayInfo.Find(Desk, "RTK2277", new ScreenPoint(0, 0)));

        // A corner no display of that model is at any more, or another model's corner, changes nothing.
        Assert.AreSame(First, DisplayInfo.Find(Desk, "RTK2277", new ScreenPoint(5000, 5000)));
        Assert.AreSame(First, DisplayInfo.Find(Desk, "RTK2277", new ScreenPoint(-1920, 0)));
        Assert.AreSame(Panel, DisplayInfo.Find(Desk, "hjp7000", new ScreenPoint(0, 0)));
    }

    [TestMethod]
    public void APointIsOnTheDisplayThatHoldsItOrTheNearest()
    {
        Assert.AreSame(First, DisplayInfo.At(Desk, new ScreenPoint(960, 540)));
        Assert.AreSame(Panel, DisplayInfo.At(Desk, new ScreenPoint(-1, 0)));
        Assert.AreSame(First, DisplayInfo.At(Desk, new ScreenPoint(0, 0)));
        Assert.AreSame(Wide, DisplayInfo.At(Desk, new ScreenPoint(1920, 1080)), "a display's far edge is the next display's");
        Assert.AreSame(Twin, DisplayInfo.At(Desk, new ScreenPoint(0, 3000)));

        // Off every display: the nearest.
        Assert.AreSame(First, DisplayInfo.At(Desk, new ScreenPoint(2500, 500)));
        Assert.AreSame(Panel, DisplayInfo.At(Desk, new ScreenPoint(-2500, -400)));
        Assert.IsNull(DisplayInfo.At([], new ScreenPoint(0, 0)));
    }

    [TestMethod]
    public void ADisplayIsSavedByItsIdOrAsThePrimaryOne()
    {
        Assert.AreEqual("HJP7000", Panel.SavedId);
        Assert.AreEqual(DisplayInfo.Primary, new DisplayInfo(5, string.Empty, 0, 0, 800, 600, IsPrimary: true).SavedId);
        Assert.AreEqual(string.Empty, new DisplayInfo(6, string.Empty, 800, 0, 800, 600, IsPrimary: false).SavedId);
    }

    [TestMethod]
    public void ARememberedWindowIsUsedOnlyWhereItCanStillBeReached()
    {
        // On the panel, and across two displays.
        Assert.IsTrue(new WindowBounds(-1800, 100, 1200, 700).IsReachableOn(Desk));
        Assert.IsTrue(new WindowBounds(-400, 200, 1280, 720).IsReachableOn(Desk));

        // Its display was unplugged: nothing of it is on the displays that are left.
        Assert.IsFalse(new WindowBounds(-1800, 100, 1200, 700).IsReachableOn([First]));

        // Only a sliver of its top edge shows, or its top edge is above every display.
        Assert.IsFalse(new WindowBounds(1900, 100, 1280, 720).IsReachableOn([First]));
        Assert.IsTrue(new WindowBounds(1800, 100, 1280, 720).IsReachableOn([First]));
        Assert.IsFalse(new WindowBounds(100, -400, 1280, 720).IsReachableOn([First]));
        Assert.IsFalse(new WindowBounds(100, 1070, 1280, 720).IsReachableOn([First]));

        // Too small to be a window, and no displays at all.
        Assert.IsFalse(new WindowBounds(100, 100, 200, 100).IsReachableOn(Desk));
        Assert.IsFalse(new WindowBounds(100, 100, 1280, 720).IsReachableOn([]));
        Assert.AreEqual(new ScreenPoint(740, 460), new WindowBounds(100, 100, 1280, 720).Centre);
    }
}
