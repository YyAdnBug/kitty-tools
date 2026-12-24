// 让已有的功能找得到（PLAN-v41 R209，mac 可发现性 f0c40a27 / cdd7b64a / 036e71c2）：设置搜索认用户在 issue 里的说法、空格隔开的几个词、
// 拼音和首字母、按顺序出现的字；启动器里也搜得到设置项。期望值照 mac SettingsIndexTests.usersWordsFindTheRow / charactersInOrder、
// LauncherSettingRowsTests.rows，行的 id 换成 Windows 登记表里同一行的（mac 的菜单栏图标、刘海岛 Windows 没有，换成 Windows 有的行）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SettingsDiscoverabilityTests
{
    private static readonly string[] Pages =
    {
        "general", "clipboard", "launcher", "translate", "screenshot", "record", "snippets", "notes", "reminders", "statusScreen", "keepAwake",
        "bluetoothSnooze", "smoothScroll", "appShortcuts", "finderMenu", "windowSwitcher", "windowLayout", "hotkeys", "about",
    };

    private static List<string> Hits(string query)
        => SettingsIndex.Matching(query, Pages, limit: int.MaxValue).Select(item => item.Id).ToList();

    // mac: usersWordsFindTheRow()
    [TestMethod]
    public void UsersWordsFindTheRow()
    {
        // #74：没有一个词和标题一样
        Assert.AreEqual("translate.overlay", Hits("原图")[0]);
        CollectionAssert.Contains(Hits("覆盖"), "translate.overlay");
        CollectionAssert.Contains(Hits("盖回原图"), "translate.overlay");
        // 空格隔开的几个词各自对上；拼音、拼音首字母
        CollectionAssert.Contains(Hits("截图 翻译"), "translate.overlay");
        CollectionAssert.Contains(Hits("翻译 原图"), "translate.overlay");
        CollectionAssert.Contains(Hits("jietufanyi"), "translate.overlay");
        CollectionAssert.Contains(Hits("jtfy"), "translate.overlay");
        // 不打空格、字按顺序出现（「这些停用」不是哪个标题、搜索词的一段，只有按顺序那一档对得上）
        CollectionAssert.Contains(Hits("这些停用"), "hotkeys.blocked");
        Assert.AreEqual(4, SettingsIndex.Rank(SettingsIndex.Find("hotkeys.blocked")!, "这些停用"));
        // 两个英文字母不靠夹在全拼中间的那一段凑数（mac 评审：「an」原来多出 163 行）
        var loose = SettingsIndex.Items.Count(item => SettingsIndex.Rank(item, "an") == 3);
        Assert.IsTrue(loose < 40, $"「an」第 3 档 {loose} 行");
        Assert.IsTrue(SettingsIndex.Items.Count(item => SettingsIndex.Rank(item, "ai") == 3) < 5);
        Assert.AreEqual("clipboard.autoClear", Hits("定时清空")[0]);
        CollectionAssert.Contains(Hits("清空历史"), "clipboard.clearNow");
        // 截图历史的打开、清空分两行登记（PLAN-v44 复查，同 mac historyOpen / historyClear）：清空是另一行（mac SettingsIndexTests 同样查 screenshotHistoryClear）
        CollectionAssert.Contains(Hits("清空历史"), "screenshot.historyClear");
        Assert.AreEqual("launcher.fileSearch", Hits("搜文件")[0]);
        Assert.AreEqual("launcher.fileSearch", Hits("默认搜文件")[0]); // issue #86
        Assert.AreEqual("launcher.scripts", Hits("工作流")[0]);
        Assert.AreEqual("launcher.scripts", Hits("workflow")[0]);
        CollectionAssert.Contains(Hits("恢复默认"), "hotkeys.panels");
        CollectionAssert.Contains(Hits("缩放"), "smoothScroll.excluded");
        // PLAN-v56（mac 2026-12-18）：装了平滑滚动想给侧键设动作的，搜的是这几个说法
        foreach (var words in new[] { "按键映射", "鼠标侧键", "侧键映射" })
        {
            Assert.AreEqual("hotkeys.mouse", Hits(words)[0], words);
        }

        // PLAN-v53：mac 这几行现在的搜索词
        CollectionAssert.Contains(Hits("截图工具栏 翻译"), "translate.overlay");
        CollectionAssert.Contains(Hits("滚轮反向"), "smoothScroll.reverseVertical"); // #93
        Assert.AreEqual("translate.services", Hits("机器翻译")[0]);
        Assert.AreEqual("screenshot.editKeys", Hits("改按键")[0]);
        // 放宽的两档排在原来三档后面：标题里就有「截图翻译」的排在只是拼音对上的前面
        CollectionAssert.AreEqual(new[] { "translate.overlay", "translate.copyRecognized" }, Hits("截图翻译").Take(2).ToList());
        // 截图翻译那两行挪出了「高级」（mac L1）
        Assert.IsNull(SettingsIndex.Find("translate.overlay")!.Sub);
        Assert.IsNull(SettingsIndex.Find("translate.copyRecognized")!.Sub);
    }

    // mac: charactersInOrder()
    [TestMethod]
    public void CharactersInOrder()
    {
        Assert.IsTrue(SettingsIndex.AppearsInOrder("菜单栏图标", new[] { "在菜单栏显示图标" }));
        Assert.IsTrue(SettingsIndex.AppearsInOrder("app里停用", new[] { "在这些 App 里停用" }));
        Assert.IsFalse(SettingsIndex.AppearsInOrder("图标菜单栏", new[] { "在菜单栏显示图标" }));
        // 一两个字不按顺序认；不带汉字的不认（英文交给拼音和首字母那一档）
        Assert.IsFalse(SettingsIndex.AppearsInOrder("菜图", new[] { "在菜单栏显示图标" }));
        Assert.IsFalse(SettingsIndex.AppearsInOrder("mbi", new[] { "menu bar icon" }));
    }

    // mac: LauncherSettingRowsTests.rows()
    [TestMethod]
    public void LauncherRows()
    {
        var rows = SettingsIndex.LauncherRows("盖回", Pages);
        Assert.AreEqual(SettingsIndex.LauncherPrefix + "translate.overlay", rows[0].Target);
        Assert.AreEqual("截图翻译", rows[0].Title);
        Assert.AreEqual("设置 › 翻译", rows[0].Subtitle);
        Assert.AreEqual(LauncherKind.Prompt, rows[0].Kind);
        Assert.AreEqual("translate.overlay", SettingsIndex.FromLauncher(rows[0].Target)?.Id);
        Assert.IsNull(SettingsIndex.FromLauncher("plugin-keepAwake"));
        Assert.AreEqual(3, SettingsIndex.LauncherRows("显示", Pages).Count);
        Assert.AreEqual(0, SettingsIndex.LauncherRows("盖", Pages).Count);
        Assert.AreEqual(0, SettingsIndex.LauncherRows("  ", Pages).Count);
        // 没添加的插件（侧栏里没有它的页）：它的设置不列（它有「添加…插件」那一行）；添加了就列
        Assert.AreEqual(0, SettingsIndex.LauncherRows("屏幕也不熄", Pages.Where(page => page != "keepAwake").ToList()).Count);
        Assert.AreEqual("keepAwake", SettingsIndex.FromLauncher(SettingsIndex.LauncherRows("屏幕也不熄", Pages)[0].Target)?.Page);
        // 子页里的写全（PLAN-v53）；「高级」里的写成「翻译 · 高级」
        Assert.AreEqual("设置 › 截图 › 框选与截取", SettingsIndex.LauncherRows("放大镜", Pages)[0].Subtitle);
        Assert.AreEqual("设置 › 翻译 · 高级", SettingsIndex.LauncherRows("译文字号", Pages)[0].Subtitle);
    }
}
