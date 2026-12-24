// PLAN-v29 第 2 批（片段和剪贴板，C1–C5）：剪贴板面板的三种样子（mac ClipboardPanelTests.snippetsAndHistoryModes，fe98a71c）、
// 没记下来的复制那一句（mac ClipboardFilterTests.skippedCopiesNotice，003b3778）、启动器 sn（mac LauncherTests.snippetCommandOpensSnippets）、
// 快捷键页 / 主界面的节名（mac FeatureTests，fe98a71c）、侧栏 / 新装 / 同步对照表 / 登记表、两个新生成的图标。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29SnippetsTests
{
    /// <summary>mac 那条单测的三条：普通的、只是片段的、又是收藏的片段。</summary>
    private static readonly (string Text, bool Snippet, bool Favorite)[] Items =
    {
        ("普通", false, false), ("片段", true, false), ("收藏的片段", true, true),
    };

    private static string[] Visible(ClipPanelMode mode)
        => Items.Where(item => mode.Shows(item.Snippet, item.Favorite)).Select(item => item.Text).ToArray();

    [TestMethod]
    public void SnippetsOnlyLocksTheScope()
    {
        var mode = new ClipPanelMode(ShowsHistory: false, ShowsSnippets: true);
        Assert.AreEqual(ClipScope.Snippets, mode.Home);
        CollectionAssert.AreEqual(new[] { ClipScope.Snippets }, mode.Scopes.ToArray());
        CollectionAssert.AreEqual(new[] { "片段", "收藏的片段" }, Visible(mode));
        // Shift+Tab、删掉范围标签都不动；外面给的全部 / 收藏落回片段
        Assert.AreEqual(ClipScope.Snippets, mode.Next(ClipScope.Snippets));
        Assert.AreEqual(ClipScope.Snippets, mode.Normalize(ClipScope.All));
        Assert.AreEqual(ClipScope.Snippets, mode.Normalize(ClipScope.Favorites));
    }

    [TestMethod]
    public void SnippetsOffHidesSnippetOnlyItems()
    {
        var mode = new ClipPanelMode(ShowsHistory: true, ShowsSnippets: false);
        Assert.AreEqual(ClipScope.All, mode.Home);
        CollectionAssert.AreEqual(new[] { ClipScope.All, ClipScope.Favorites }, mode.Scopes.ToArray());
        // 只是片段的不列，又是收藏的照列
        CollectionAssert.AreEqual(new[] { "普通", "收藏的片段" }, Visible(mode));
        Assert.AreEqual(ClipScope.All, mode.Normalize(ClipScope.Snippets));
        // Shift+Tab 两下回到全部
        Assert.AreEqual(ClipScope.All, mode.Next(mode.Next(ClipScope.All)));
    }

    [TestMethod]
    public void BothOnCyclesThroughThreeScopes()
    {
        var mode = ClipPanelMode.Both;
        Assert.AreEqual(ClipScope.All, mode.Home);
        CollectionAssert.AreEqual(new[] { "普通", "片段", "收藏的片段" }, Visible(mode));
        Assert.AreEqual(ClipScope.Favorites, mode.Next(ClipScope.All));
        Assert.AreEqual(ClipScope.Snippets, mode.Next(ClipScope.Favorites));
        Assert.AreEqual(ClipScope.All, mode.Next(ClipScope.Snippets));
        Assert.AreEqual(ClipScope.Snippets, mode.Normalize(ClipScope.Snippets));
    }

    [TestMethod]
    public void SkippedCopiesNotice()
    {
        // PLAN-v40 R203：期望值照 mac 8dc4b540（U7 改成「上次以来」、短说法，图片也算）
        Assert.IsNull(PanelFooterText.ClipSkipped(0, 0));
        Assert.AreEqual("上次以来 1 条没记录：疑似密钥", PanelFooterText.ClipSkipped(1, 0));
        Assert.AreEqual("上次以来 2 条没记录：超长文字", PanelFooterText.ClipSkipped(0, 2));
        Assert.AreEqual("上次以来 3 条没记录：疑似密钥、超长文字", PanelFooterText.ClipSkipped(1, 2));
        Assert.AreEqual("上次以来 3 条没记录：疑似密钥、超长文字、太大的图片", PanelFooterText.ClipSkipped(1, 1, 1));
    }

    [TestMethod]
    public void SnippetCommandOpensSnippets()
    {
        Assert.AreEqual(string.Empty, LauncherCommands.SnippetQuery("sn"));
        Assert.AreEqual("邮箱", LauncherCommands.SnippetQuery("SN  邮箱"));
        Assert.IsNull(LauncherCommands.SnippetQuery("snap"));
        // cb 照旧
        Assert.AreEqual("发票 抬头", LauncherCommands.ClipQuery("cb  发票 抬头"));
        Assert.IsNull(LauncherCommands.ClipQuery("cba"));

        var row = LauncherCommands.ClipItem("邮箱", snippets: true);
        Assert.AreEqual("在片段里搜索「邮箱」", row.Title);
        Assert.AreEqual("片段", row.Note);
        Assert.AreEqual("snippets", row.HotKeyAction);
        Assert.IsTrue(LauncherCommands.IsSnippetsClip(row));
        Assert.AreEqual("打开片段", LauncherCommands.ClipItem(string.Empty, snippets: true).Title);
        Assert.IsFalse(LauncherCommands.IsSnippetsClip(LauncherCommands.ClipItem("邮箱")));
        Assert.AreEqual("clipboard", LauncherCommands.ClipItem("邮箱").HotKeyAction);

        Assert.AreEqual("片段指令", WebSearch.ReservedKeywords["sn"]);
        Assert.IsTrue(LauncherCommandTable.BuiltIns.Any(command => command.Id == "builtin:sn" && command.Keyword == "sn"));
    }

    [TestMethod]
    public void SectionTitlesJoinWhatIsLeft()
    {
        string[] owners = { "剪贴板", "片段", "启动器" };
        Assert.AreEqual("剪贴板与启动器", HotKeyRules.SectionTitle("剪贴板与启动器", owners, owners));
        Assert.AreEqual("片段与启动器", HotKeyRules.SectionTitle("剪贴板与启动器", owners, new[] { "片段", "启动器" }));
        Assert.AreEqual("剪贴板与片段", HotKeyRules.SectionTitle("剪贴板与启动器", owners, new[] { "剪贴板", "片段" }));
        Assert.AreEqual("启动器", HotKeyRules.SectionTitle("剪贴板与启动器", owners, new[] { "启动器" }));
        Assert.AreEqual("片段", HotKeyRules.SectionTitle("剪贴板与启动器", owners, new[] { "片段" }));
        // 两个功能合一节的照旧：只剩一个时是它的名字
        Assert.AreEqual("截图", HotKeyRules.SectionTitle("截图与录制", new[] { "截图", "录制" }, new[] { "截图" }));
        Assert.AreEqual("截图与录制", HotKeyRules.SectionTitle("截图与录制", new[] { "截图", "录制" }, new[] { "截图", "录制" }));
        Assert.AreEqual("翻译", HotKeyRules.SectionTitle("翻译", new[] { "翻译" }, new[] { "翻译" }));
    }

    /// <summary>PLAN-v48：片段改成插件（mac 0.12.0 d10dcf0d），页从 设置 › 插件 推进去；新装没添加，升级上来存过的不动。</summary>
    [TestMethod]
    public void SnippetsPageIsAPluginPage()
    {
        Assert.AreEqual("plugins", SettingsSidebar.SidebarPage("snippets"));
        Assert.IsNull(SettingsSidebar.GroupTitle("snippets"));
        // 剪贴板关着：剪贴板进「已关闭」；片段的页不在侧栏里，算「插件」那一行
        var groups = SettingsSidebar.Build(SettingsSidebar.AllPages.Append("snippets").ToList(), new HashSet<string> { "clipboard" });
        CollectionAssert.AreEqual(new[] { "launcher", "translate" }, groups.Single(group => group.Title == "文字与搜索").Pages.ToArray());
        CollectionAssert.AreEqual(new[] { "clipboard" }, groups[^1].Pages.ToArray());
        Assert.IsFalse(groups.SelectMany(group => group.Pages).Contains("snippets"));
        // 新装明写成关（mac core 里没有它了）；存过的照旧
        Assert.IsFalse(SettingsSidebar.SeedNewInstall(new[] { "clipboard", "snippets", "notes" }, null)["snippets"]);
        Assert.IsTrue(SettingsSidebar.SeedNewInstall(new[] { "clipboard", "snippets" }, new Dictionary<string, bool> { ["snippets"] = true })["snippets"]);
    }

    [TestMethod]
    public void SnippetsSwitchSyncsWithMac()
    {
        var key = SettingsSyncMap.FindShared(SettingsSyncMap.PrefPrefix + "feature.snippets")!;
        Assert.IsNotNull(key);
        Assert.AreEqual("feature.snippets", key.Field);
        Assert.AreEqual(SettingType.Bool, key.Type);
        Assert.AreEqual("false", key.Outgoing(SettingValue.Of(false)));
    }

    [TestMethod]
    public void IndexMovesExpandToSnippetsAndRenamesLens()
    {
        Assert.IsNull(SettingsIndex.Find("clipboard.snippetExpand"));
        var expand = SettingsIndex.Find("snippets.expand")!;
        Assert.AreEqual("snippets", expand.Page);
        CollectionAssert.AreEqual(new[] { "ClipboardSnippetExpand" }, expand.Keys.ToArray());
        Assert.AreEqual("片段", SettingsIndex.Location(expand));
        // 片段的页是插件的页（PLAN-v48）：添加着时搜得到它的行，没添加时不列
        var pages = SettingsSidebar.AllPages.Append("snippets").ToList();
        Assert.IsTrue(SettingsIndex.Matching("关键词", pages).Any(item => item.Id == "snippets.expand"));
        Assert.IsFalse(SettingsIndex.Matching("关键词", SettingsSidebar.AllPages.ToList()).Any(item => item.Id == "snippets.expand"));
        // C5：改名后搜「透镜」照样落到这一行
        var lens = SettingsIndex.Matching("透镜", pages)[0];
        Assert.AreEqual("clipboard.lens", lens.Id);
        Assert.AreEqual("选中时原地展开预览", lens.Title);
    }

    [TestMethod]
    public void NewIconsParse()
    {
        foreach (var icon in new[] { FeatureIcons.Snippets, FeatureIcons.KeepAwake })
        {
            var parsed = PathData.Parse(icon);
            Assert.IsTrue(parsed.Figures.Count > 0);
            Assert.IsTrue(parsed.Figures.All(figure => figure.Segments.Count > 0));
        }
    }
}
