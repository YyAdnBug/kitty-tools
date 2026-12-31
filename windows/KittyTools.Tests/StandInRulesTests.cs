// 面板淡入淡出的照片照多大（Core StandInRules，PLAN-v74 §8）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class StandInRulesTests
{
    private static readonly PixelRect Frame = new(500, 200, 800, 600);
    private static readonly PixelRect Ring = new(440, 140, 920, 720);
    private static readonly PixelRect Screen = new(0, 0, 1920, 1080);

    private static StandInReach Reach(bool entering, params StandInWindow[] below) => StandInRules.Reach(below, Frame, Ring, entering);

    [TestMethod]
    public void NothingUnseenKeepsTheRing()
    {
        Assert.AreEqual(StandInReach.Ring, Reach(true));
        Assert.AreEqual(StandInReach.Ring, Reach(true, new StandInWindow(Frame, false, true), new StandInWindow(Screen, false, true)));
        // 够不着的、这会儿什么都没露着的（收成空的窗口区域）不管
        Assert.AreEqual(StandInReach.Ring, Reach(true, new StandInWindow(new PixelRect(900, 400, 0, 0), true, false)));
        Assert.AreEqual(StandInReach.Ring, Reach(true, new StandInWindow(new PixelRect(1500, 900, 300, 100), true, false)));
    }

    [TestMethod]
    public void UnseenBesideThePanelDropsTheRing()
    {
        // 右下角的截图卡片只碰到那一圈
        var card = new StandInWindow(new PixelRect(1310, 700, 300, 200), true, false);
        Assert.AreEqual(StandInReach.Frame, Reach(true, card));
        Assert.AreEqual(StandInReach.Frame, Reach(false, card));
    }

    [TestMethod]
    public void UnseenUnderThePanelMattersOnlyWhenEntering()
    {
        var card = new StandInWindow(new PixelRect(1200, 700, 300, 200), true, false);
        Assert.AreEqual(StandInReach.None, Reach(true, card));
        // 收起时它正被面板挡着；只是露在圈里的那一截不能盖
        Assert.AreEqual(StandInReach.Frame, Reach(false, card));
    }

    [TestMethod]
    public void WindowsBehindASolidOneDoNotCount()
    {
        var browser = new StandInWindow(Screen, false, true);
        var passwords = new StandInWindow(Screen, true, true);
        Assert.AreEqual(StandInReach.Ring, Reach(true, browser, passwords));
        Assert.AreEqual(StandInReach.None, Reach(true, passwords, browser));
        // 半透明的挡不住
        Assert.AreEqual(StandInReach.None, Reach(true, browser with { Solid = false }, passwords));
    }
}
