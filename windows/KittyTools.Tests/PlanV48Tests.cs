// PLAN-v48（剪贴板面板跟上 mac 0.12.0、片段改成插件）的纯函数。期望值照 mac：ClipShelfTests（3c77e725 开着范围标签时的断言）、
// ClipRowTests / StyleTests 里行尾时间那几条（19290123）、HomeTests 和 SettingsListTests（d10dcf0d）。审查方在 Mac 上写的，没跑过。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV48Tests
{
    // ---- 列表样式的范围标签

    /// <summary>
    /// 搜索线右边的标签和输入框怎么分：搜索线 720 去掉左右 18 和线头 32 剩 652，分法同卡片样式的顶栏（mac ClipShelfView.middle）——
    /// 输入框留够 260，从后往前收收藏夹；拖到最窄时整组收成一个按钮。
    /// </summary>
    [TestMethod]
    public void ListTabsShareTheSearchLine()
    {
        Assert.AreEqual(652.0, ClipShelfLayout.ListRoom(720));
        var groups = new HashSet<int> { 2, 3 };
        var widths = new double[] { 70, 70, 90, 90, 70 };
        var usual = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(720), widths, groups);
        CollectionAssert.AreEqual(new[] { 0, 1, 4 }, usual.Shown.ToArray());
        Assert.IsTrue(usual.More);
        Assert.AreEqual(350.0, usual.Search);
        // 没有收藏夹：三个都摆得下
        var plain = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(720), new double[] { 70, 70, 70 }, new HashSet<int>());
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, plain.Shown.ToArray());
        Assert.IsFalse(plain.More);
        Assert.AreEqual(422.0, plain.Search);
        // 拖到 600：收了收藏夹还不到 260，整组收成一个写着当前标签的按钮
        var narrow = ClipShelfLayout.Middle(ClipShelfLayout.ListRoom(600), widths, groups, current: 1);
        Assert.AreEqual(0, narrow.Shown.Count);
        Assert.IsTrue(narrow.More);
    }

    /// <summary>设置里那一行：默认关，和 mac 同一个键，跟着导出和同步。</summary>
    [TestMethod]
    public void ListTabsSettingIsShared()
    {
        var key = SettingsSyncMap.Shared.Single(item => item.Id == "clipboardListTabs");
        Assert.AreEqual("ClipboardListTabs", key.Field);
        Assert.AreEqual("clipboard.listTabs", SettingsIndex.Items.Single(item => item.Title == "搜索框右边显示收藏和收藏夹").Id);
    }
}
