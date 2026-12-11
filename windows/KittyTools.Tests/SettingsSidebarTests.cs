// 设置侧栏分组、「已关闭」组、新装只开四个（PLAN-v16 G2，照 mac SettingsListTests / FeatureTests.seedsNewInstallOnly）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsSidebarTests
{
    private static readonly HashSet<string> None = new();

    [TestMethod]
    public void GroupsFollowTheMacOrder()
    {
        var groups = SettingsSidebar.Build(SettingsSidebar.AllPages.ToList(), None);
        CollectionAssert.AreEqual(new string?[] { null, "文字与搜索", "截图与录制", "便签与提醒", null }, groups.Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(
            // PLAN-v29 C1：片段紧跟剪贴板（mac 0.10.6 SettingsPage.groups）
            new[] { "general", "clipboard", "snippets", "launcher", "translate", "screenshot", "record", "notes", "reminders", "statusScreen", "hotkeys", "about" },
            groups.SelectMany(group => group.Pages).ToArray());
    }

    [TestMethod]
    public void OffFeaturesMoveToTheClosedGroup()
    {
        var off = new HashSet<string> { "record", "statusScreen", "notes", "reminders" };
        var groups = SettingsSidebar.Build(SettingsSidebar.AllPages.ToList(), off);
        // 截图与录制只剩截图；便签与提醒整组空了不画；「已关闭（4）」在最底下、照侧栏顺序
        CollectionAssert.AreEqual(new[] { "screenshot" }, groups.Single(group => group.Title == "截图与录制").Pages.ToArray());
        Assert.IsFalse(groups.Any(group => group.Title == "便签与提醒"));
        var closed = groups[^1];
        Assert.IsTrue(closed.IsOff);
        Assert.AreEqual("已关闭（4）", closed.Title);
        CollectionAssert.AreEqual(new[] { "record", "notes", "reminders", "statusScreen" }, closed.Pages.ToArray());
        // 搜索时只留匹配的
        var searched = SettingsSidebar.Build(new[] { "translate", "record" }, off);
        Assert.AreEqual(2, searched.Count);
        Assert.AreEqual("已关闭（1）", searched[1].Title);
    }

    [TestMethod]
    public void CollapsedGroupsOpenWhenSearchingOrShowingTheirPage()
    {
        var text = new SidebarGroup("文字与搜索", new[] { "clipboard", "launcher", "translate" });
        var collapsed = new HashSet<string> { "文字与搜索" };
        Assert.IsFalse(SettingsSidebar.IsExpanded(text, false, collapsed, false, "general"));
        Assert.IsTrue(SettingsSidebar.IsExpanded(text, true, collapsed, false, "general"));
        // PLAN-v44（同 mac）：当前页在里面也能收起；换到收起的组里的页时那组自己展开是另一回事（换页时从「收起了」里拿掉）
        Assert.IsFalse(SettingsSidebar.IsExpanded(text, false, collapsed, false, "launcher"));
        Assert.IsTrue(SettingsSidebar.IsExpanded(text, false, None, false, "general"));
        var closed = new SidebarGroup("已关闭（1）", new[] { "record" }, true);
        Assert.IsFalse(SettingsSidebar.IsExpanded(closed, false, None, false, "general"));
        Assert.IsTrue(SettingsSidebar.IsExpanded(closed, false, None, true, "general"));
        Assert.IsTrue(SettingsSidebar.IsExpanded(closed, false, None, false, "record"));
    }

    /// <summary>PLAN-v29 G4：mac 0.10.5 ed4e96ca（产品体检 A5）新装把录制也开上，期望值跟着加了 recording。</summary>
    [TestMethod]
    public void SeedsNewInstallWithFourFeatures()
    {
        var keys = new[] { "clipboard", "translate", "launcher", "screenshot", "recording", "notes", "statusScreen", "reminders" };
        var seeded = SettingsSidebar.SeedNewInstall(keys, null);
        CollectionAssert.AreEquivalent(new[] { "clipboard", "translate", "launcher", "screenshot", "recording" }, seeded.Where(pair => pair.Value).Select(pair => pair.Key).ToArray());
        Assert.AreEqual(8, seeded.Count);
        // 已经存过的不动
        var kept = SettingsSidebar.SeedNewInstall(keys, new Dictionary<string, bool> { ["notes"] = true, ["clipboard"] = false });
        Assert.IsTrue(kept["notes"]);
        Assert.IsFalse(kept["clipboard"]);
    }

    [TestMethod]
    public void AddedPluginsGetTheirOwnGroupBeforeHotkeys()
    {
        // PLAN-v20 K2（mac 侧栏「插件」一组）：添加了的插件在功能那几组后面、快捷键与关于前面；没添加的哪儿都不出
        var pages = SettingsSidebar.AllPages.Concat(SettingsSidebar.PluginPages).ToList();
        var none = SettingsSidebar.Build(pages, None);
        Assert.IsFalse(none.SelectMany(group => group.Pages).Contains("keepAwake"));
        var added = SettingsSidebar.Build(pages, None, new[] { "keepAwake" });
        CollectionAssert.AreEqual(new string?[] { null, "文字与搜索", "截图与录制", "便签与提醒", "插件", null }, added.Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "keepAwake" }, added[4].Pages.ToArray());
        // PLAN-v28 D2：只放「全部插件」那一行时没有组标题
        var single = SettingsSidebar.Build(pages.Append("plugins").ToList(), None, new[] { "plugins" });
        CollectionAssert.AreEqual(new string?[] { null, "文字与搜索", "截图与录制", "便签与提醒", null, null }, single.Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "plugins" }, single[4].Pages.ToArray());
        // 关着的功能照样进「已关闭」，插件不进
        var off = SettingsSidebar.Build(pages, new HashSet<string> { "record" }, new[] { "keepAwake" });
        Assert.AreEqual("插件", off[^3].Title);
        Assert.AreEqual("已关闭（1）", off[^1].Title);
    }
}
