// 插件的声明（PLAN-v44 复查，照 mac PluginTests）：每个插件都写了分组、能做什么、怎么用、后台；插件页的分节（「已添加」在上、
// 没添加的按用途分组、空节不画）；「同步」那一行和同步表对得上。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PluginCatalogTests
{
    [TestMethod]
    public void EveryPluginIsDeclared()
    {
        foreach (var key in PluginCatalog.Keys)
        {
            Assert.IsTrue(PluginCatalog.Groups.Contains(PluginCatalog.Group(key)), $"{key} 没归组");
            Assert.IsTrue(PluginCatalog.Points(key).Count is >= 2 and <= 3, $"{key} 的「能做什么」要两三条");
            Assert.AreNotEqual(string.Empty, PluginCatalog.HowTo(key), $"{key} 没写怎么用");
            Assert.AreNotEqual(string.Empty, PluginCatalog.Background(key), $"{key} 没写后台");
        }

        // 侧栏把这些页都算成「插件」那一行
        CollectionAssert.IsSubsetOf(PluginCatalog.Keys.ToList(), SettingsSidebar.PluginPages.ToList());
    }

    [TestMethod]
    public void SectionsPutAddedFirstThenGroupsByUse()
    {
        // mac PluginsPage.groups：「已添加」按先后在最上面；没添加的按用途分组，组内按先后，空的组不画
        var sections = PluginCatalog.Sections(PluginCatalog.Keys, new HashSet<string> { "keepAwake", "notes" });
        CollectionAssert.AreEqual(new[] { "已添加", "记录与提醒", "桌面", "键盘与鼠标", "睡眠与屏幕" }, sections.Select(section => section.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "notes", "keepAwake" }, sections[0].Plugins.ToArray());
        // 片段排在插件最前面（PLAN-v48，mac Feature.plugins）
        CollectionAssert.AreEqual(new[] { "snippets", "reminders" }, sections[1].Plugins.ToArray());
        CollectionAssert.AreEqual(new[] { "statusScreen", "bluetoothSnooze" }, sections[4].Plugins.ToArray());
        // 一个都没添加：没有「已添加」；这台电脑上没有的（睡眠关蓝牙要有盖子）不列
        var none = PluginCatalog.Sections(PluginCatalog.Keys.Where(key => key != "bluetoothSnooze").ToList(), new HashSet<string>());
        Assert.AreEqual("记录与提醒", none[0].Title);
        CollectionAssert.AreEqual(new[] { "statusScreen", "keepAwake" }, none[^1].Plugins.ToArray());
        // 全添加了：只有「已添加」一节
        Assert.AreEqual(1, PluginCatalog.Sections(PluginCatalog.Keys, PluginCatalog.Keys.ToHashSet()).Count);
    }

    [TestMethod]
    public void SyncLineMatchesTheSyncTable()
    {
        // 「同步」那一行说的和同步表一致：片段、便签、提醒、状态屏和 mac 互通，保持唤醒、App 快捷键只在 Windows 之间，别的不同步
        foreach (var key in PluginCatalog.Keys)
        {
            var synced = SettingsSyncMap.FindShared(SettingsSyncMap.PrefPrefix + "feature." + key) is not null ||
                         SettingsSyncMap.FindWindows(SettingsSyncMap.PrefPrefix + "feature." + key) is not null;
            Assert.AreEqual(synced, PluginCatalog.SyncsAddition(key), key);
        }
    }
}
