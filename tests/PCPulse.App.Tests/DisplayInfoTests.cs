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
}
