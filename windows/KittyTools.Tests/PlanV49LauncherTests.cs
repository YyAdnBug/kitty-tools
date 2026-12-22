// 启动器跟上 mac 0.12.0（PLAN-v49）：打字时改高度不带动画、查询只折一遍（结果不变）、设置项按折好的字比、port 的行带项目目录。
// 期望值能对上 mac 单测的照抄，出处写在每个测试上面。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV49LauncherTests
{
    // 期望值照 mac LauncherTests.typingSkipsHeightAnimation（那边是秒，这里是毫秒）：第一个字也算，停下来以后后到的结果照常动画
    [TestMethod]
    public void TypingSettlesTheHeightAtOnce()
    {
        const long gap = LauncherListLayout.TypingGapMs;
        Assert.IsTrue(LauncherListLayout.IsTyping(100_000, now: 100_000));
        Assert.IsTrue(LauncherListLayout.IsTyping(100_000, now: 100_000 + (gap / 2)));
        Assert.IsFalse(LauncherListLayout.IsTyping(100_000, now: 100_000 + gap));
        Assert.IsFalse(LauncherListLayout.IsTyping(0, now: 100_000));
    }

    // 名字和词照 mac LauncherTests.byteContainsMatchesFoundation：打分先看「有没有」再切词，对没对上要和直接找子串一样
    [TestMethod]
    public void TierStillFollowsContains()
    {
        var names = new[] { "visual studio code", "系统设置", "xitongshezhi", "cafe", "", "ａｂｃ" }.Select(LauncherMatch.Fold).ToList();
        var parts = new[] { "studio", "code", "设置", "系统设", "shez", "zz", "", "Café", "ＡＢ", "e" };
        foreach (var name in names)
        {
            var item = new LauncherItem { Names = new List<string> { name } };
            foreach (var part in parts)
            {
                var query = new LauncherQuery(part);
                var expected = query.Whole.Length > 0 && name.Contains(query.Whole, StringComparison.Ordinal);
                Assert.AreEqual(expected, LauncherMatch.Score(query, item) > 0, $"{name} / {part}");
                Assert.AreEqual(LauncherMatch.Score(part, item), LauncherMatch.Score(query, item), $"折好的和现折的一样：{name} / {part}");
            }
        }
    }

    [TestMethod]
    public void QueryIsFoldedAndSplitOnce()
    {
        var query = new LauncherQuery("  Visual　ＣＯＤＥ ");
        Assert.AreEqual("visual code", query.Whole);
        CollectionAssert.AreEqual(new[] { "visual", "code" }, query.Tokens);
        Assert.AreEqual(0, new LauncherQuery("   ").Tokens.Length);
    }

    // mac SettingsIndex 的 prepared：先在后台算好的那份和现算的是同一份，大小写、全角都对得上
    [TestMethod]
    public void SettingsSearchComparesFoldedWords()
    {
        var pages = SettingsIndex.PageTitles.Keys.ToList();
        var before = SettingsIndex.Matching("翻译", pages, limit: int.MaxValue).Select(item => item.Id).ToList();
        SettingsIndex.Prepare();
        CollectionAssert.AreEqual(before, SettingsIndex.Matching("翻译", pages, limit: int.MaxValue).Select(item => item.Id).ToList());
        var appearance = SettingsIndex.Find("general.appearance")!;
        Assert.AreEqual(0, SettingsIndex.Rank(appearance, "外观"));
        Assert.AreEqual(2, SettingsIndex.Rank(appearance, "ＴＨＥＭＥ"));
        Assert.AreEqual(2, SettingsIndex.Rank(appearance, " theme "));
        Assert.IsNull(SettingsIndex.Rank(appearance, " "));
    }

    // mac Processes.portItems：没有窗口的写工作目录（分清几个 node），也搜得到；有窗口的、读不出来的不写
    [TestMethod]
    public void PortRowsCarryTheProjectDirectory()
    {
        var node = new LauncherProcess(20, "node", "node", 0, new[] { 3000 }, false, null);
        var chrome = new LauncherProcess(30, "chrome", "Google Chrome", 0, new[] { 9222 }, true, null);
        var items = LauncherCommands.PortItems(
            new[] { node, chrome }, new Dictionary<int, int>(), new Dictionary<int, string> { [20] = @"~\code\site" });
        Assert.AreEqual(@"node · PID 20 · ~\code\site", items[0].Subtitle);
        Assert.AreEqual("Google Chrome · PID 30", items[1].Subtitle);
        CollectionAssert.AreEqual(new[] { ":3000" }, LauncherCommands.FilterTargets(items, LauncherMode.Port, "site").Select(item => item.Title).ToArray());
    }
}
