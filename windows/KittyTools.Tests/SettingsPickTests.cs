// 侧栏点了先挪选中块、下一拍才换页（PLAN-v53）。期望值照 mac SettingsListTests.sidebarPickMovesHighlightFirst、searchCancelsPendingPickOnCurrentPage。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsPickTests
{
    [TestMethod]
    public void PickMovesHighlightFirst()
    {
        var pick = new SettingsPick("general");
        Assert.IsTrue(pick.Pick("clipboard"), "第一下要起一个等待");
        Assert.IsFalse(pick.Pick("about"), "等着时又点了别的：不另起");
        Assert.AreEqual("about", pick.Picked);
        Assert.AreEqual("about", pick.Shown, "选中块先过去");
        Assert.AreEqual("general", pick.Page, "右边还没换");

        Assert.AreEqual("about", pick.Commit(), "只换到最后点的那一页");
        Assert.AreEqual("about", pick.Page);
        Assert.IsNull(pick.Picked);

        // 换页不写「上次停在哪一页」，问到时才说要写；写过了就不再写
        Assert.IsTrue(pick.ShouldRemember(null));
        Assert.IsFalse(pick.ShouldRemember("about"));

        // 点了还没换过去，别处直接换了页：以它为准
        Assert.IsTrue(pick.Pick("clipboard"));
        pick.Go("hotkeys");
        Assert.IsNull(pick.Commit());
        Assert.AreEqual("hotkeys", pick.Page);
        Assert.IsNull(pick.Picked);
    }

    [TestMethod]
    public void GoingToTheCurrentPageCancelsThePick()
    {
        var pick = new SettingsPick("clipboard");
        pick.Pick("hotkeys");
        pick.Go("clipboard");
        Assert.IsNull(pick.Picked, "搜到的恰好是当前页：不能被上一下还没生效的选择带走");
        Assert.IsNull(pick.Commit());
        Assert.AreEqual("clipboard", pick.Page);
        Assert.IsTrue(pick.Pick("about"), "作废以后再点照样要起等待");
    }
}
