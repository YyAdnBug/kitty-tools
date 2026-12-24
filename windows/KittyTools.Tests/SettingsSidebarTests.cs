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
        // PLAN-v44 复查（同 mac SettingsPage.groups）：便签、提醒、状态屏成了插件，「便签与提醒」那组没了，换成只有一行「插件」的一组（不写标题）
        CollectionAssert.AreEqual(new string?[] { null, "文字与搜索", "截图与录制", null, null }, groups.Select(group => group.Title).ToArray());
        CollectionAssert.AreEqual(
            // PLAN-v48：片段是插件了，不在这一组里（mac 0.12.0 SettingsPage.groups）
            new[] { "general", "clipboard", "launcher", "translate", "screenshot", "record", "plugins", "hotkeys", "about" },
            groups.SelectMany(group => group.Pages).ToArray());
    }

    [TestMethod]
    public void OffFeaturesMoveToTheClosedGroup()
    {
        // PLAN-v44 复查：便签、提醒、状态屏是插件，没添加的哪儿都不出（也不进「已关闭」），这里换成两个功能
        var off = new HashSet<string> { "record", "launcher" };
        var groups = SettingsSidebar.Build(SettingsSidebar.AllPages.ToList(), off);
        // 截图与录制只剩截图；「已关闭（2）」在最底下、照侧栏顺序
        CollectionAssert.AreEqual(new[] { "screenshot" }, groups.Single(group => group.Title == "截图与录制").Pages.ToArray());
        var closed = groups[^1];
        Assert.IsTrue(closed.IsOff);
        Assert.AreEqual("已关闭（2）", closed.Title);
        CollectionAssert.AreEqual(new[] { "launcher", "record" }, closed.Pages.ToArray());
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

    /// <summary>
    /// PLAN-v29 G4：mac 0.10.5 ed4e96ca（产品体检 A5）新装把录制也开上，期望值跟着加了 recording。PLAN-v44 复查起便签、提醒、状态屏是插件，
    /// 照旧在明写的那几个键里（App Features.AllKeys：没存过时添加着的），新装写成关（同 mac seedNewInstall 把核心以外的都写成关）。
    /// </summary>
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
    public void PluginPagesLightThePluginsRow()
    {
        // PLAN-v28 D2 / PLAN-v44 复查（mac SettingsPage.sidebarPage、2026-11-23 插件侧栏改版 L1）：插件在侧栏只有「插件」一行，
        // 在通用、截图那几组后面、快捷键与关于前面；各插件的页（便签、提醒、状态屏、保持唤醒……）不进侧栏，搜到它们时亮「插件」那一行
        Assert.AreEqual("plugins", SettingsSidebar.SidebarPage("notes"));
        Assert.AreEqual("plugins", SettingsSidebar.SidebarPage("snippets"));
        Assert.AreEqual("plugins", SettingsSidebar.SidebarPage("keepAwake"));
        Assert.AreEqual("record", SettingsSidebar.SidebarPage("record"));
        var searched = SettingsSidebar.Build(new[] { "general", "statusScreen" }, None);
        CollectionAssert.AreEqual(new[] { "general", "plugins" }, searched.SelectMany(group => group.Pages).ToArray());
        Assert.IsNull(searched[1].Title);
        // 一个插件都没对上：没有「插件」那一行
        Assert.IsFalse(SettingsSidebar.Build(new[] { "general", "record" }, None).SelectMany(group => group.Pages).Contains("plugins"));
        // 没添加的插件（off 里有它）不进「已关闭」；关着的功能照样进
        var off = SettingsSidebar.Build(SettingsSidebar.AllPages.Append("notes").ToList(), new HashSet<string> { "record", "notes" });
        Assert.AreEqual("已关闭（1）", off[^1].Title);
        CollectionAssert.AreEqual(new[] { "record" }, off[^1].Pages.ToArray());
        CollectionAssert.AreEqual(new[] { "plugins" }, off[^3].Pages.ToArray());
    }
}
