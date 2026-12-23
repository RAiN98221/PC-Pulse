using PCPulse.Kiosk;

namespace PCPulse.App.Tests;

[TestClass]
public class KioskOptionsTests
{
    [TestMethod]
    public void WithNoArgumentsTheDefaultDisplayIsUsedFullScreen()
    {
        var options = KioskOptions.Parse([]);

        Assert.AreEqual(KioskOptions.DefaultDisplayId, options.DisplayId);
        Assert.IsFalse(options.Windowed);
    }

    [TestMethod]
    public void DisplayNamesAnotherDisplay()
    {
        Assert.AreEqual("RTK2277", KioskOptions.Parse(["--display", "RTK2277"]).DisplayId);
    }

    [TestMethod]
    public void WindowedTurnsFullScreenOff()
    {
        Assert.IsTrue(KioskOptions.Parse(["--windowed"]).Windowed);
    }

    [TestMethod]
    public void OptionsCombineInAnyOrderAndCase()
    {
        var options = KioskOptions.Parse(["--Windowed", "--DISPLAY", "primary"]);

        Assert.IsTrue(options.Windowed);
        Assert.AreEqual("primary", options.DisplayId);
    }

    [TestMethod]
    public void DisplayWithoutAValueKeepsTheDefault()
    {
        Assert.AreEqual(KioskOptions.DefaultDisplayId, KioskOptions.Parse(["--display"]).DisplayId);
    }

    [TestMethod]
    public void UnknownArgumentsAreIgnored()
    {
        var options = KioskOptions.Parse(["--verbose", "extra"]);

        Assert.AreEqual(KioskOptions.DefaultDisplayId, options.DisplayId);
        Assert.IsFalse(options.Windowed);
    }
}
