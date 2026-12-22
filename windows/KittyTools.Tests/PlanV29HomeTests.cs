// PLAN-v29 第 7 批：启动器命令放到主界面（PinnedCommands）、分节标题（ActionSections）、主界面自己挑自己排（PLAN-v54 起在 HomeLayoutTests）、
// 托盘右键菜单的排法（TrayMenuLayout，照 mac StatusMenuLayoutTests）、端口 / IP 两页（HomeDetail、PortEnding，照 mac HomeDetailTests）。
// 表里先写上的片段（第 2 批）、记下选中的字（第 8 批）在这里当已经有了来测（App 那边这一版还没有它们时 isOn 给 false）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29HomeTests
{
    /// <summary>动作归哪个功能（同 App Features.ForHotKey + Features.Title）。</summary>
    private static readonly Dictionary<string, string> FeatureOf = new(StringComparer.Ordinal)
    {
        ["clipboard"] = "剪贴板", ["pasteNext"] = "剪贴板", ["snippets"] = "片段", ["launcher"] = "启动器",
        ["selectionTranslate"] = "翻译", ["inputTranslate"] = "翻译", ["translateReplace"] = "翻译", ["screenshotTranslate"] = "翻译",
        ["screenshot"] = "截图", ["screenshotLast"] = "截图", ["delayedScreenshot"] = "截图", ["ocr"] = "截图", ["pinClipboard"] = "截图",
        ["shotHistory"] = "截图", ["record"] = "录制", ["audioRecord"] = "录制", ["recordPause"] = "录制",
        ["noteCapture"] = "便签", ["noteNew"] = "便签", ["noteAll"] = "便签", ["noteDeck"] = "便签", ["noteFromSelection"] = "便签",
        ["reminderNew"] = "提醒", ["statusScreen"] = "状态屏", ["keepAwake"] = "保持唤醒",
    };

    /// <summary>全开（连插件保持唤醒）。</summary>
    private static readonly string[] All = { "剪贴板", "片段", "启动器", "翻译", "截图", "录制", "便签", "提醒", "状态屏", "保持唤醒" };

    /// <summary>新装默认：功能全开、插件没添加。</summary>
    private static readonly string[] Fresh = All.Where(feature => feature != "保持唤醒").ToArray();

    private static List<ActionSection> Visible(IEnumerable<string> on)
    {
        var set = on.ToHashSet();
        return ActionSections.Visible(
            action => action == "home" || (FeatureOf.TryGetValue(action, out var feature) && set.Contains(feature)),
            action => FeatureOf.GetValueOrDefault(action));
    }

    // ---- 分节标题（ActionSections，mac visibleSections）

    [TestMethod]
    public void SectionTitlesFollowWhatIsLeft()
    {
        CollectionAssert.AreEqual(new[] { "剪贴板与启动器", "翻译", "截图与录制", "便签", "提醒", "状态屏", "保持唤醒", "主界面" },
            Visible(All).Select(section => section.Title).ToArray());
        // 剪贴板关、片段开：那一节剩两格，节名是两个的名字连起来（mac sectionsFollowFeatures）
        var noClipboard = Visible(All.Where(feature => feature != "剪贴板"));
        Assert.AreEqual("片段与启动器", noClipboard[0].Title);
        CollectionAssert.AreEqual(new[] { "snippets", "launcher" }, noClipboard[0].Actions.ToArray());
        Assert.AreEqual("启动器", Visible(All.Where(feature => feature is not ("剪贴板" or "片段")))[0].Title);
        Assert.IsTrue(Visible(All.Where(feature => feature != "截图")).Any(section => section.Title == "录制"));
        Assert.IsTrue(Visible(All.Where(feature => feature != "录制")).Any(section => section.Title == "截图"));
        // 这一版还没有片段（第 2 批没并进来）：那一节只算剪贴板和启动器两个功能
        // （粘贴下一条 pasteNext 也归剪贴板，PLAN-v40 加进这一节；剪贴板不在时它一起不在）
        var withoutSnippets = ActionSections.Visible(
            action => action is not ("snippets" or "clipboard" or "pasteNext") && FeatureOf.ContainsKey(action),
            action => action == "snippets" ? null : FeatureOf.GetValueOrDefault(action));
        Assert.AreEqual("启动器", withoutSnippets[0].Title);
        // 全关了只剩「主界面」那一节
        CollectionAssert.AreEqual(new[] { "主界面" }, Visible(Array.Empty<string>()).Select(section => section.Title).ToArray());
    }

    // ---- 主界面：放上来的命令、存哪几个键（分节、常用、折行在 HomeLayoutTests）

    [TestMethod]
    public void PinnedCommands()
    {
        var stored = HomeLayout.SetPinned(null, "builtin:port", true);
        stored = HomeLayout.SetPinned(stored, "system:lock", true);
        stored = HomeLayout.SetPinned(stored, "builtin:port", true);
        CollectionAssert.AreEqual(new[] { "system:lock", "builtin:port" }, HomeLayout.PinnedCommands(stored));
        stored = HomeLayout.SetPinned(stored, "system:lock", false);
        CollectionAssert.AreEqual(new[] { "builtin:port" }, HomeLayout.PinnedCommands(stored));
        CollectionAssert.AreEqual(new[] { "a", "b" }, HomeLayout.PinnedCommands("a\n\n a \nb"));
        Assert.AreEqual(1, HomeLayout.PinnedCommands("script:" + new string('x', 1000)).Count, "脚本路径放宽到 4096");
        // 推进行的状态：这一版认识的才算
        Assert.AreEqual("全部显示", HomeLayout.Summary(string.Empty, new[] { "ocr" }));
        Assert.AreEqual("藏了 1 个", HomeLayout.Summary("ocr\nfuture.action", new[] { "ocr", "screenshot" }));
    }

    [TestMethod]
    public void HomeKeysSyncOnlyBetweenWindows()
    {
        foreach (var field in new[] { "HomeFavorites", "HomeOrder", "HomeHidden", "HomeGrouped", "HomeCommands" })
        {
            Assert.IsNotNull(SettingsSyncMap.FindWindows(SettingsSyncMap.PrefPrefix + field), field);
        }

        // 左键点图标做什么、图标样式和 mac 互认（PLAN-v54）
        Assert.AreEqual("HomeOnLeftClick", SettingsSyncMap.FindShared("pref:homeOnLeftClick")?.Field);
        Assert.AreEqual("StatusItemStyle", SettingsSyncMap.FindShared("pref:statusItemStyle")?.Field);

        Assert.IsNull(SettingsSyncMap.FindShared("pref:homeOrder"), "mac 的 homeOrder 原样透传（格子编号两边不一样）");
        // 单色图标同 mac d59f21eb 删了（块 7 复查 A21）：旧版本发来的这一项不认、原样透传
        Assert.IsNull(SettingsSyncMap.FindWindows("pref:HomeIconStyle"));
        Assert.AreEqual("\"clipboard\\nlauncher\"", SettingsSyncMap.FindWindows("pref:HomeOrder")!.Outgoing(SettingValue.Of("clipboard\nlauncher")));
        // 设置 › 通用 › 托盘 最后一行「恢复默认」管这几个键（PLAN-v54，mac 菜单栏那一页）：
        // 放进去的命令 HomeCommands 是用户攒的，不归恢复默认管（PLAN-v45 R247，mac 5e563b04 U2）
        CollectionAssert.AreEquivalent(new[] { "HomeGrouped", "HomeFavorites", "HomeOrder", "HomeHidden", "HomeOnLeftClick", "StatusItemStyle" },
            SettingsIndex.ResetKeys("general", "home"));
    }

    // ---- 托盘右键菜单（mac StatusMenuLayoutTests）

    private static readonly string[] Usual = HomeLayout.Ids(HomeLayout.DefaultFavorites).ToArray();

    private static List<TrayEntry> Tray(
        IEnumerable<string> on, IReadOnlyList<string>? live = null, bool pauses = false, bool pins = false, IReadOnlyList<string>? top = null)
        => TrayMenuLayout.Entries(new TrayMenuState(Visible(on)) { Live = live ?? Array.Empty<string>(), Pauses = pauses, Pins = pins }, top ?? Usual);

    private static TrayEntry? Submenu(List<TrayEntry> entries, string title)
        => entries.FirstOrDefault(entry => entry.Kind == TrayEntryKind.Submenu && entry.Id == title);

    private static TrayEntry Act(string id) => new(TrayEntryKind.Action, id);

    private static TrayEntry Ext(string id) => new(TrayEntryKind.Extra, id);

    private static readonly TrayEntry Separator = new(TrayEntryKind.Separator);

    [TestMethod]
    public void TrayEverythingOn()
    {
        var list = Tray(All);
        CollectionAssert.AreEqual(Usual.Select(Act).Append(Separator).ToList(), list.Take(6).ToList());
        var translate = Submenu(list, "翻译")!;
        // PLAN-v40 R204 同 mac：划词翻译在常用里，「翻译 ›」里整节都在（最上面有的也在里面）
        CollectionAssert.AreEqual(new[] { "selectionTranslate", "inputTranslate", "translateReplace", "screenshotTranslate" }, translate.Actions!.ToArray());
        CollectionAssert.AreEqual(new[] { TrayMenuLayout.CopyTranslate }, translate.Extras!.ToArray());
        var shots = Submenu(list, "截图与录制")!;
        var shotActions = shots.Actions!;
        Assert.AreEqual("screenshot", shotActions[0]);
        Assert.AreEqual(0, shots.Extras!.Count);
        Assert.IsFalse(shotActions.Contains("recordPause"), "暂停 / 继续只在录着时列");
        Assert.IsTrue(shotActions.Contains("pinClipboard"));
        Assert.AreEqual(5, Submenu(list, "便签")!.Actions!.Count, "快速记一条、新建、全部便签、屏幕边缘那叠、记下选中的字");
        Assert.IsNull(Submenu(list, "剪贴板与启动器"));
        Assert.IsTrue(list.Contains(Act("snippets")), "片段：剪贴板与启动器那一节只有它不在最上面，单列一项");
        foreach (var kind in new[] { TrayEntryKind.Reminders, TrayEntryKind.StatusScreen, TrayEntryKind.KeepAwake })
        {
            Assert.AreEqual(1, list.Count(entry => entry.Kind == kind), kind.ToString());
        }

        Assert.IsFalse(list.Contains(Act("home")));
        Assert.IsTrue(list.Contains(Act("selectionTranslate")));
        Assert.IsFalse(list.Contains(Act("pasteNext")), "粘贴下一条只在排着粘贴队列时列");
        var tail = new[]
        {
            Separator, Ext(TrayMenuLayout.PauseClipboard), new TrayEntry(TrayEntryKind.HotKeyBlock), Separator,
            Ext(TrayMenuLayout.Settings), Ext(TrayMenuLayout.About), Ext(TrayMenuLayout.Updates), Ext(TrayMenuLayout.Quit),
        };
        CollectionAssert.AreEqual(tail, list.Skip(list.Count - tail.Length).ToList());
        Assert.IsTrue(list.Count <= 25, $"外面 {list.Count} 行");
    }

    [TestMethod]
    public void TrayLiveThingsFirst()
    {
        var list = Tray(All, new[] { "record" }, pauses: true, pins: true);
        CollectionAssert.AreEqual(new[]
        {
            Act("record"), Act("recordPause"), Ext(TrayMenuLayout.PinsToggle), Ext(TrayMenuLayout.PinsClose), Separator,
        }, list.Take(5).ToList());
        Assert.IsTrue(Submenu(list, "截图与录制")!.Actions!.Contains("recordPause"));
        // 只有钉图
        CollectionAssert.AreEqual(new[] { Ext(TrayMenuLayout.PinsToggle), Ext(TrayMenuLayout.PinsClose), Separator },
            Tray(All, pins: true).Take(3).ToList());
        // 录屏放进了常用：最上面已经有「停止录屏」，常用那一组不再列一遍（mac liveThingsFirst）
        var pinned = Tray(All, new[] { "record" }, pauses: true, top: new[] { "launcher", "record" });
        Assert.AreEqual(1, pinned.Count(entry => entry == Act("record")));
        Assert.IsTrue(pinned.Contains(Act("launcher")));
    }

    [TestMethod]
    public void TrayFollowsFavorites()
    {
        // 常用换了：最上面照它来；挪出去的（启动器）在下面有一行；没录着时不列「暂停录制」（mac followsFavorites）
        var list = Tray(All, top: new[] { "shotHistory", "clipboard", "recordPause" });
        CollectionAssert.AreEqual(new[] { Act("shotHistory"), Act("clipboard"), Separator }, list.Take(3).ToList());
        CollectionAssert.AreEqual(new[] { "clipboard", "snippets", "launcher" }, Submenu(list, "剪贴板与启动器")!.Actions!.ToArray());
        // 一节里只剩一项不在常用里：单列它，常用里的不再列第二遍
        var single = Tray(All, top: new[] { "launcher", "snippets" });
        Assert.AreEqual(1, single.Count(entry => entry == Act("clipboard")));
        Assert.AreEqual(1, single.Count(entry => entry == Act("snippets")));
        // 一个常用都没有：不多一道分隔线
        Assert.AreNotEqual(Separator, Tray(All, top: Array.Empty<string>())[0]);
    }

    [TestMethod]
    public void TrayNewInstallAndFeaturesOff()
    {
        // 新装：插件没添加，没有保持唤醒；关了录制的那一节叫「截图」、只剩截图的
        var fresh = Tray(Fresh);
        Assert.IsFalse(fresh.Any(entry => entry.Kind == TrayEntryKind.KeepAwake));
        Assert.IsTrue(Submenu(fresh, "截图与录制")!.Actions!.Contains("record"));
        Assert.IsFalse(Submenu(Tray(Fresh.Where(feature => feature != "录制")), "截图")!.Actions!.Contains("record"));
        // 便签插件没添加：常用里「快速记一条」不列、不占位（mac newInstall）
        CollectionAssert.AreEqual(Usual.Take(4).Select(Act).Append(Separator).ToList(), Tray(Fresh.Where(feature => feature != "便签")).Take(5).ToList());
        // 功能全关：不以分隔线开头；没有暂停记录剪贴板
        var none = Tray(Array.Empty<string>());
        Assert.AreEqual(TrayEntryKind.HotKeyBlock, none[0].Kind);
        Assert.IsFalse(none.Contains(Ext(TrayMenuLayout.PauseClipboard)));
        // 常用里关着的不列
        var some = Tray(new[] { "启动器", "翻译" });
        CollectionAssert.AreEqual(new[] { Act("launcher"), Act("selectionTranslate") }, some.Take(2).ToList());
        Assert.IsFalse(some.Contains(Act("clipboard")));
        Assert.IsNotNull(Submenu(some, "翻译"), "复制即译还在「翻译 ›」里");
    }

    // ---- 端口、IP 两页（mac HomeDetailTests）

    private static PortOwner Owner(int pid, int parent = 1, bool window = false, bool service = false, params int[] ports)
        => new(pid, parent, "node", 1_000_000, ports, window, service);

    private static PortListener Row(int pid, params int[] ports) => new(Owner(pid, ports: ports), ports);

    [TestMethod]
    public void ListenersGroupByProcess()
    {
        const int own = 42;
        var rows = HomeDetail.Listeners(new[]
        {
            Owner(100, ports: new[] { 8080, 3000 }), Owner(101, 100, ports: new[] { 3000 }), Owner(200, ports: new[] { 8000 }),
            Owner(own, ports: new[] { 7777 }), Owner(300, own, ports: new[] { 9999 }), Owner(400, window: true, ports: new[] { 5432 }),
            Owner(600),
        }, own);
        CollectionAssert.AreEqual(new[] { 100, 400, 200 }, rows.Select(row => row.Pid).ToArray(), "父进程也在听的端口不算；本 App 和它的子进程不列");
        CollectionAssert.AreEqual(new[] { 3000, 8080 }, rows[0].Ports.ToArray());
        Assert.IsTrue(rows[1].Owner.HasWindow);
    }

    /// <summary>端口行的项目目录（PLAN-v45 复查 §8.3，mac Processes.listeners 的 directory）：家目录缩成 ~、系统目录和空的不写、去掉结尾的「\」。</summary>
    [TestMethod]
    public void PortRowsShowProjectDirectory()
    {
        const string home = @"C:\Users\yy";
        const string windows = @"C:\WINDOWS";
        Assert.AreEqual(@"~\code\site", HomeDetail.ProjectDirectory(@"C:\Users\yy\code\site\", home, windows));
        Assert.AreEqual("~", HomeDetail.ProjectDirectory(@"c:\users\yy\", home, windows), "家目录本身");
        Assert.AreEqual(@"C:\Users\yyy\app", HomeDetail.ProjectDirectory(@"C:\Users\yyy\app\", home, windows), "只认整段，yyy 不在 yy 下面");
        Assert.AreEqual(@"D:\work\api", HomeDetail.ProjectDirectory(@"D:\work\api\", home, windows));
        Assert.AreEqual(@"D:\", HomeDetail.ProjectDirectory(@"D:\", home, windows), "盘的根目录留着「\\」");
        Assert.IsNull(HomeDetail.ProjectDirectory(@"C:\Windows\system32\", home, windows), "服务、系统进程的工作目录不写（mac 不写 /）");
        Assert.IsNull(HomeDetail.ProjectDirectory(null, home, windows));
        Assert.IsNull(HomeDetail.ProjectDirectory("  ", home, windows));
        // PortRowHeight 是常量（MSTEST0032）；留着是为了有人改行高时这里先红。
#pragma warning disable MSTEST0032
        Assert.AreEqual(62.0, HomeDetail.PortRowHeight, "同 mac portRowHeight（没有目录的行也这么高）");
#pragma warning restore MSTEST0032
    }

    [TestMethod]
    public void KindsHeightsAndTitles()
    {
        Assert.AreEqual(HomeDetailKind.Ports, HomeDetail.KindOf("builtin:port"));
        Assert.AreEqual(HomeDetailKind.Ip, HomeDetail.KindOf("builtin:ip"));
        Assert.IsNull(HomeDetail.KindOf("builtin:kill"));
        Assert.AreEqual("localhost:3000", HomeDetail.Address(3000));
        // 至少留一行的位置；多了在里面滚
        var one = HomeDetail.Height(HomeDetailKind.Ports, 0);
        Assert.AreEqual(one, HomeDetail.Height(HomeDetailKind.Ports, 1), 1e-9);
        Assert.AreEqual(one + (HomeDetail.MaxRows - 1) * HomeDetail.PortRowHeight, HomeDetail.Height(HomeDetailKind.Ports, 50), 1e-9);
        Assert.AreEqual("结束", HomeDetail.EndTitle(app: false, force: false, armed: false));
        Assert.AreEqual("再点一次强制结束", HomeDetail.EndTitle(app: false, force: true, armed: true));
        Assert.AreEqual("退出", HomeDetail.EndTitle(app: true, force: false, armed: false));
        Assert.AreEqual("再点一次强制退出", HomeDetail.EndTitle(app: true, force: true, armed: true));
        // 系统服务：System、会话 0、读不到会话的、svchost；用户会话里的 node 不是
        Assert.IsTrue(HomeDetail.IsService(4, 0, "System"));
        Assert.IsTrue(HomeDetail.IsService(1234, 0, "spoolsv.exe"));
        Assert.IsTrue(HomeDetail.IsService(1234, -1, "node.exe"));
        Assert.IsTrue(HomeDetail.IsService(1234, 1, "svchost.exe"));
        Assert.IsFalse(HomeDetail.IsService(1234, 1, "node.exe"));
    }

    [TestMethod]
    public void EndArmsThenEnds()
    {
        var ending = new PortEnding();
        var node = Row(100, 3000);
        var now = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        ending.Apply(new[] { node }, now);
        Assert.IsNull(ending.End(node, now));
        Assert.AreEqual(100, ending.Armed);
        Assert.AreEqual((100, false), ending.End(node, now));
        Assert.IsNull(ending.Armed);
        // 马上刷新还在：还不算没退出
        ending.Apply(new[] { node }, now);
        Assert.AreEqual(0, ending.Stubborn.Count);
        // 过了 1.5 秒还在：换成强制
        ending.Apply(new[] { node }, now + HomeDetail.StubbornAfter + TimeSpan.FromMilliseconds(100));
        Assert.IsTrue(ending.Stubborn.SetEquals(new[] { 100 }));
        Assert.IsNull(ending.End(node, now));
        Assert.AreEqual((100, true), ending.End(node, now));
        // 上了膛的那个不在了：退膛
        ending.End(node, now);
        ending.Apply(Array.Empty<PortListener>(), now);
        Assert.IsNull(ending.Armed);
        Assert.AreEqual(0, ending.Stubborn.Count);
        // 3 秒没再点：退膛；换成别的了就不管
        ending.End(node, now);
        ending.Disarm(999);
        Assert.AreEqual(100, ending.Armed);
        ending.Disarm(100);
        Assert.IsNull(ending.Armed);
    }

    [TestMethod]
    public void ServicesCannotBeEnded()
    {
        var ending = new PortEnding();
        var system = new PortListener(Owner(4, 0, service: true, ports: new[] { 445, 139 }), new[] { 139, 445 });
        Assert.IsNull(ending.End(system, DateTime.UtcNow));
        Assert.IsNull(ending.End(system, DateTime.UtcNow));
        Assert.IsNull(ending.Armed);
        var node = Row(900, 1234);
        ending.End(node, DateTime.UtcNow);
        Assert.AreEqual((900, false), ending.End(node, DateTime.UtcNow));
    }

    [TestMethod]
    public void SelectionMovesAndFollows()
    {
        // ↑↓ 在行里走、夹在头尾；还没选中时 ↓ 是第一行、↑ 是最后一行
        Assert.AreEqual(0, HomeDetail.Moved(null, 3, down: true));
        Assert.AreEqual(2, HomeDetail.Moved(null, 3, down: false));
        Assert.AreEqual(2, HomeDetail.Moved(2, 3, down: true));
        Assert.AreEqual(0, HomeDetail.Moved(0, 3, down: false));
        Assert.AreEqual(1, HomeDetail.Moved(2, 3, down: false));
        Assert.IsNull(HomeDetail.Moved(null, 0, down: true));
        // 选中跟着那个进程走：前面多了一行，选中的还是 PID 200；它不在了就不选
        var before = new[] { 100, 200, 300 };
        Assert.AreEqual(2, HomeDetail.Follow(1, before, new[] { 50, 100, 200, 300 }));
        Assert.IsNull(HomeDetail.Follow(1, before, new[] { 100 }));
        Assert.IsNull(HomeDetail.Follow(null, before, before));
        Assert.AreEqual(0, HomeDetail.Follow(1, new[] { "lan", "public" }, new[] { "public", "public-overseas" }));
    }
}
