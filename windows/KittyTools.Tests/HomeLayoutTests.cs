// 主界面的纯函数（PLAN-v54 起分主次，照 mac 0.12.0）：常用在最前面、其余按颜色那几组分开、折行和面板高、选中怎么移动、常用怎么读怎么放进移出、
// 升级迁移。期望值照 mac HomeTests：动作名换成 Windows 的，字宽按 14 号字算（中文 14、别的 7，App 里是真的量出来的）。
// 任务栏在哪条边、贴着托盘摆在哪是 Windows 自己的。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class HomeLayoutTests
{
    /// <summary>动作归哪个功能（键，同 App Features.ForHotKey + Features.Key）、写出来的名字。</summary>
    private static readonly Dictionary<string, (string Feature, string Title)> Actions = new(StringComparer.Ordinal)
    {
        ["clipboard"] = ("clipboard", "剪贴板历史"), ["pasteNext"] = ("clipboard", "粘贴下一条"), ["snippets"] = ("snippets", "片段"),
        ["launcher"] = ("launcher", "启动器"),
        ["selectionTranslate"] = ("translate", "划词翻译"), ["inputTranslate"] = ("translate", "输入翻译"),
        ["translateReplace"] = ("translate", "划词翻译并替换"), ["screenshotTranslate"] = ("translate", "截图翻译"),
        ["screenshot"] = ("screenshot", "截图"), ["screenshotLast"] = ("screenshot", "截取上次区域"), ["delayedScreenshot"] = ("screenshot", "延时截图"),
        ["ocr"] = ("screenshot", "识字"), ["record"] = ("recording", "录屏"), ["audioRecord"] = ("recording", "录音"),
        ["recordPause"] = ("recording", "暂停录制"), ["pinClipboard"] = ("screenshot", "钉住剪贴板内容"), ["shotHistory"] = ("screenshot", "截图历史"),
        ["clothesline"] = ("screenshot", "晾衣绳"),
        ["noteCapture"] = ("notes", "快速记一条"), ["noteNew"] = ("notes", "新建便签"), ["noteAll"] = ("notes", "全部便签"),
        ["noteDeck"] = ("notes", "屏幕边缘的便签"), ["noteFromSelection"] = ("notes", "记下选中的字"),
        ["reminderNew"] = ("reminders", "新建提醒"), ["statusScreen"] = ("statusScreen", "状态屏"), ["keepAwake"] = ("keepAwake", "保持唤醒"),
        ["appShortcuts"] = ("appShortcuts", "显示 App 快捷键"),
    };

    /// <summary>新装开着的（mac Feature.core）。</summary>
    private static readonly string[] NewInstall = { "clipboard", "launcher", "translate", "screenshot", "recording" };

    private static readonly string[] All = Actions.Values.Select(action => action.Feature).Distinct().ToArray();

    /// <summary>全开时小字那几组（mac 的「桌面」组里 Windows 没有能列的动作）。</summary>
    private static readonly string[] GroupNames = { "文字与搜索", "截图与录制", "记录与提醒", "键盘与鼠标", "睡眠与屏幕" };

    /// <summary>一个名字 14 号字多宽。</summary>
    private static double Measure(HomeTile tile) => tile.Label.Sum(character => character > '\u2E80' ? 14.0 : 7.0);

    private static HomeTile Command(string title) => new(title, title, string.Empty, "command");

    /// <summary>面板里排之前的全部（同 App HomeTiles.Tiles）：快捷键页的先后，不放的去掉；停止粘贴队列、钉图两项接在后面，命令最后。</summary>
    private static List<HomeTile> Tiles(
        IEnumerable<string>? on = null, bool recording = false, bool pins = false, bool queue = false, string? keyed = null,
        IReadOnlyList<HomeTile>? commands = null)
    {
        var enabled = (on ?? All).ToHashSet();
        var tiles = ActionSections.All.SelectMany(section => section.Actions)
            .Where(action => Actions.TryGetValue(action, out var entry) && enabled.Contains(entry.Feature))
            .Where(action => !HomeLayout.Unlisted.Contains(action) && HomeLayout.Lists(action, recording))
            .Select(action => new HomeTile(action, Actions[action].Title, string.Empty, Actions[action].Feature, action == keyed ? "Alt + A" : null)
            {
                Group = HomeLayout.GroupOf(Actions[action].Feature),
            }).ToList();
        if (queue)
        {
            tiles.Add(new HomeTile("extra:stop-paste-queue", "停止粘贴队列", string.Empty, "clipboard") { Group = HomeLayout.GroupOf("clipboard") });
        }

        if (pins)
        {
            tiles.Add(new HomeTile("extra:pins-toggle", "隐藏全部钉图", string.Empty, "capture") { Group = HomeLayout.GroupOf("screenshot") });
            tiles.Add(new HomeTile("extra:pins-close", "关闭全部钉图", string.Empty, "capture") { Group = HomeLayout.GroupOf("screenshot") });
        }

        return tiles.Concat(commands ?? Array.Empty<HomeTile>()).ToList();
    }

    private static HomeArrangement Layout(string? order = null, string? hidden = null, bool grouped = true, string favorites = HomeLayout.DefaultFavorites)
        => HomeArrangement.Parse(favorites, order, hidden, grouped);

    private static List<HomeSection> Arranged(IReadOnlyList<HomeTile> tiles, HomeArrangement? layout = null)
        => HomeLayout.Arranged(tiles, layout ?? HomeArrangement.Default);

    private static string[] Ids(HomeSection section) => section.Tiles.Select(tile => tile.Id).ToArray();

    // ---- 分节

    [TestMethod]
    public void SectionsGroupLikeTheColors()
    {
        var sections = Arranged(Tiles(keyed: "screenshot"));
        CollectionAssert.AreEqual(GroupNames.Prepend(string.Empty).ToArray(), sections.Select(section => section.Title).ToArray());
        CollectionAssert.AreEqual(new[] { true, false, false, false, false, false }, sections.Select(section => section.IsFavorites).ToArray());
        var tiles = sections.SelectMany(section => section.Tiles).ToList();
        Assert.AreEqual(tiles.Count, tiles.Select(tile => tile.Id).Distinct().Count(), "每个动作只出现一次");
        foreach (var unlisted in new[] { "home", "pinClipboard", "noteFromSelection", "pasteNext", "recordPause" })
        {
            Assert.IsFalse(tiles.Any(tile => tile.Id == unlisted), unlisted);
        }

        CollectionAssert.AreEqual(HomeLayout.Ids(HomeLayout.DefaultFavorites).ToArray(), Ids(sections[0]));
        CollectionAssert.AreEqual(new[] { "inputTranslate", "translateReplace", "screenshotTranslate" }, Ids(sections[1]));
        CollectionAssert.AreEqual(new[] { "screenshotLast", "delayedScreenshot", "ocr", "record", "audioRecord", "shotHistory", "clothesline" }, Ids(sections[2]));
        CollectionAssert.AreEqual(new[] { "snippets", "noteNew", "noteAll", "noteDeck", "reminderNew" }, Ids(sections[3]), "片段是「记录与提醒」那一组的");
        CollectionAssert.AreEqual(new[] { "appShortcuts" }, Ids(sections[4]));
        CollectionAssert.AreEqual(new[] { "statusScreen", "keepAwake" }, Ids(sections[5]));
        Assert.AreEqual("Alt + A", tiles.First(tile => tile.Id == "screenshot").Key);
        Assert.IsNull(tiles.First(tile => tile.Id == "clipboard").Key);
    }

    [TestMethod]
    public void EveryFeatureHasAGroup()
    {
        // 功能归侧栏那一组，插件归插件页那一组；不归哪个功能的（打开主界面、启动器命令）归「命令」
        Assert.AreEqual("文字与搜索", HomeLayout.GroupOf("launcher"));
        Assert.AreEqual("截图与录制", HomeLayout.GroupOf("recording"));
        Assert.AreEqual("记录与提醒", HomeLayout.GroupOf("snippets"));
        Assert.AreEqual(HomeLayout.CommandsGroup, HomeLayout.GroupOf(null));
        foreach (var feature in All.Concat(PluginCatalog.Keys))
        {
            Assert.IsTrue(HomeLayout.Groups.Contains(HomeLayout.GroupOf(feature)) && HomeLayout.GroupOf(feature) != HomeLayout.CommandsGroup, feature);
        }
    }

    [TestMethod]
    public void SectionsFollowState()
    {
        var sections = Arranged(Tiles(recording: true, pins: true, queue: true));
        Assert.IsTrue(Ids(sections[2]).Contains("recordPause"), "录着时列暂停 / 继续");
        CollectionAssert.AreEqual(new[] { "extra:pins-toggle", "extra:pins-close" }, Ids(sections[2])[^2..], "钉图两项接在截图那一组末尾");
        Assert.AreEqual("extra:stop-paste-queue", Ids(sections[1])[^1], "停止粘贴队列接在文字那一组末尾");
    }

    [TestMethod]
    public void SectionsFollowFeatures()
    {
        // 关着的功能不在：常用里它那一格不出现、别的补齐铺开
        var some = Arranged(Tiles(All.Except(new[] { "clipboard", "notes" })));
        CollectionAssert.AreEqual(new[] { "launcher", "screenshot", "selectionTranslate" }, Ids(some[0]));
        Assert.IsFalse(some.SelectMany(section => section.Tiles).Any(tile => tile.Id == "noteAll"));

        var core = Arranged(Tiles(NewInstall));
        CollectionAssert.AreEqual(new[] { string.Empty, "文字与搜索", "截图与录制" }, core.Select(section => section.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "clipboard", "launcher", "screenshot", "selectionTranslate" }, Ids(core[0]));
        CollectionAssert.AreEqual(new[] { "reminderNew" }, Ids(Arranged(Tiles(NewInstall.Append("reminders")))[^1]));

        // 只有一个插件时只有它那一组、没有常用；全关了一个都没有
        var lone = Arranged(Tiles(new[] { "keepAwake" }));
        Assert.AreEqual(1, lone.Count);
        Assert.IsFalse(lone[0].IsFavorites);
        Assert.AreEqual("睡眠与屏幕", lone[0].Title);
        Assert.AreEqual(0, Arranged(Tiles(Array.Empty<string>())).Count);
    }

    // ---- 折行、面板多高

    [TestMethod]
    public void HeightFollowsRows()
    {
        var sections = Arranged(Tiles());
        var frames = HomeLayout.Frames(sections, Measure, wraps: false);
        Assert.AreEqual(sections.Sum(section => section.Tiles.Count), frames.Count);
        CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0 }, frames.Take(5).Select(frame => frame.Row).ToArray());
        Assert.AreEqual(sections.Count, frames.Max(frame => frame.Row) + 1, "中文每组都是一行");
        // 一个快捷键都没有：常用那一排矮一行小字
        var expected = HomeLayout.Top + HomeLayout.Bottom + HomeLayout.TileHeight - HomeLayout.KeyLine + HomeLayout.FavoritesGap +
                       5 * HomeLayout.ItemHeight + 4 * HomeLayout.GroupGap + HomeLayout.BarHeight;
        Assert.AreEqual(expected, HomeLayout.Height(sections, 0, Measure), 1e-9);
        Assert.AreEqual(expected + HomeLayout.NoteHeight, HomeLayout.Height(sections, 2, Measure), 1e-9);
        Assert.AreEqual(488.0, 2 * HomeLayout.Inset + HomeLayout.ContentWidth, 1e-9, "面板宽同 mac（10 × 2 + 5 × 92 + 4 × 2）");
    }

    [TestMethod]
    public void ItemsWrapWhenTheyDoNotFit()
    {
        var line = HomeLayout.ContentWidth - HomeLayout.MarkerWidth;
        var many = new HomeSection("x", Enumerable.Range(0, 30).Select(index => Command($"第 {index} 个")).ToList());
        var wrapped = HomeLayout.Wrapped(many, Measure);
        Assert.IsTrue(wrapped.Count > 1);
        CollectionAssert.AreEqual(Enumerable.Range(0, 30).ToArray(), wrapped.SelectMany(row => Enumerable.Range(row.Start, row.Count)).ToArray());
        foreach (var (start, count) in wrapped)
        {
            Assert.IsTrue(many.Tiles.Skip(start).Take(count).Sum(tile => HomeLayout.ItemWidth(many, tile, Measure)) <= line);
        }

        // 一项比一整行还宽时收到一整行；不分组时没有小方块、多出那一列
        Assert.AreEqual(line, HomeLayout.ItemWidth(many, Command(string.Concat(Enumerable.Repeat("很长", 60))), Measure), 1e-9);
        Assert.AreEqual(HomeLayout.ContentWidth, HomeLayout.ItemWidth(many with { Title = string.Empty }, Command(new string('长', 120)), Measure), 1e-9);
        Assert.AreEqual(0, HomeLayout.Wrapped(new HomeSection(string.Empty, Array.Empty<HomeTile>()), Measure).Count);
        Assert.AreEqual(HomeLayout.ItemWidth(7, isNew: false, 400) + HomeLayout.DotWidth, HomeLayout.ItemWidth(7, isNew: true, 400), 1e-9);
    }

    [TestMethod]
    public void LongNamesWrapTheFavorites()
    {
        // mac longNamesWrapToTwoLines：有一个的名字一行放不下，整排高一行；中文七个字缩一点就放得下、不折
        Assert.IsTrue(HomeLayout.FitsOneLine(7 * 12, isNew: false), "「划词翻译并替换」12 号字 84 宽");
        Assert.IsTrue(HomeLayout.FitsOneLine(7 * 12, isNew: true), "带「新」的圆点时缩到 0.85 放得下");
        Assert.IsFalse(HomeLayout.FitsOneLine(180, isNew: false), "Translate and Replace Selection");
        var bare = Arranged(Tiles())[0].Tiles;
        var keyed = Arranged(Tiles(keyed: "clipboard"))[0].Tiles;
        Assert.AreEqual(HomeLayout.TileHeight, HomeLayout.FavoritesHeight(keyed, wraps: false), 1e-9);
        Assert.AreEqual(HomeLayout.TileHeight + HomeLayout.SecondLine - HomeLayout.KeyLine, HomeLayout.FavoritesHeight(bare, wraps: true), 1e-9);
    }

    [TestMethod]
    public void FramesFollowTheRows()
    {
        // 选中高亮滑到的位置：常用在内容宽里平均铺开、整格；小字是那一项的宽 × 24，左边让出小方块
        var sections = Arranged(Tiles(NewInstall, keyed: "screenshot"));
        var frames = HomeLayout.Frames(sections, Measure, wraps: false);
        var slot = HomeLayout.ContentWidth / 4;
        Assert.AreEqual(new HomeFrame(0, HomeLayout.Inset + slot + (slot - HomeLayout.TileWidth) / 2, HomeLayout.Top, HomeLayout.TileWidth, HomeLayout.TileHeight), frames[1]);
        var first = HomeLayout.Top + HomeLayout.TileHeight + HomeLayout.FavoritesGap;
        var input = HomeLayout.ItemWidth(sections[1], sections[1].Tiles[0], Measure);
        Assert.AreEqual(new HomeFrame(1, HomeLayout.Inset + HomeLayout.MarkerWidth, first + 2, input, HomeLayout.ItemFillHeight), frames[4]);
        Assert.AreEqual(HomeLayout.Inset + HomeLayout.MarkerWidth + input, frames[5].X, 1e-9);
        Assert.AreEqual(first + HomeLayout.ItemHeight + HomeLayout.GroupGap + 2, frames[7].Y, 1e-9, "下一组");
    }

    // ---- 选中怎么移动

    [TestMethod]
    public void MovesLandOnTheNearest()
    {
        // 每一行有哪几个、每一个的横向中点（mac movement 的后半：上面一排大格子、下面几行宽窄不一的小字）
        var rows = new[] { new[] { 0, 1, 2 }, new[] { 3, 4, 5, 6, 7 }, new[] { 8, 9 } };
        double[] centers = { 47, 234, 421, 30, 70, 120, 200, 260, 40, 300 };
        var frames = centers.Select((center, index) => new HomeFrame(Array.FindIndex(rows, row => row.Contains(index)), center, 0, 0, 0)).ToList();
        Assert.AreEqual(0, HomeLayout.Moved(null, HomeMove.Down, frames));
        Assert.AreEqual(9, HomeLayout.Moved(0, HomeMove.Left, frames));
        Assert.AreEqual(0, HomeLayout.Moved(9, HomeMove.Right, frames));
        Assert.AreEqual(7, HomeLayout.Moved(2, HomeMove.Down, frames));
        Assert.AreEqual(3, HomeLayout.Moved(0, HomeMove.Down, frames));
        Assert.AreEqual(9, HomeLayout.Moved(7, HomeMove.Down, frames));
        Assert.AreEqual(7, HomeLayout.Moved(9, HomeMove.Up, frames));
        Assert.AreEqual(1, HomeLayout.Moved(1, HomeMove.Up, frames), "第一行不动");
        Assert.AreEqual(8, HomeLayout.Moved(8, HomeMove.Down, frames), "最后一行不动");
        Assert.IsNull(HomeLayout.Moved(null, HomeMove.Right, Array.Empty<HomeFrame>()));
    }

    // ---- 自己挑、自己排

    [TestMethod]
    public void LayoutParsesStoredText()
    {
        var layout = HomeArrangement.Parse(string.Empty, " screenshot\n\nclipboard\nscreenshot\nfuture.action\n", "b\na\n\na", grouped: false);
        CollectionAssert.AreEqual(new[] { "screenshot", "clipboard", "future.action" }, layout.Order.ToArray());
        Assert.IsTrue(layout.Hidden.SetEquals(new[] { "a", "b" }));
        Assert.IsFalse(layout.Grouped);
        Assert.AreEqual(0, layout.Favorites.Count, "空的就是一个常用都没有，不是默认的五个");
        Assert.AreEqual("a\nb", HomeLayout.HiddenText(new[] { "b", "a" }));
        Assert.AreEqual("clipboard\nscreenshot\nfuture.action", HomeLayout.OrderText(new[] { "clipboard", "screenshot" }, layout.Order));
        Assert.IsTrue(HomeLayout.Hiding(layout.Hidden, "c", true).SetEquals(new[] { "a", "b", "c" }));
        Assert.IsTrue(HomeLayout.Hiding(layout.Hidden, "a", false).SetEquals(new[] { "b" }));
        var flood = string.Concat(Enumerable.Repeat("x\n", 10)) + string.Join("\n", Enumerable.Range(0, 1000));
        Assert.AreEqual(HomeLayout.MaxIds, HomeLayout.Ids(flood).Count);
        Assert.AreEqual(0, HomeLayout.Ids(new string('a', 513)).Count, "一个编号长过 512 的不要");
        CollectionAssert.AreEqual(new[] { "a", "b" }, HomeLayout.Ids("a\r\nb\r\n").ToArray(), "Windows 的换行也认");
        CollectionAssert.AreEqual(HomeLayout.Ids(HomeLayout.DefaultFavorites).ToArray(), HomeArrangement.Default.Favorites.ToArray());
        Assert.IsTrue(HomeArrangement.Default.Grouped);
    }

    [TestMethod]
    public void HiddenAndOrdered()
    {
        var layout = Layout("ocr\nfuture.action\nshotHistory", "screenshotLast\nlauncher");
        var sections = Arranged(Tiles(), layout);
        Assert.AreEqual("截图与录制", sections[2].Title);
        CollectionAssert.AreEqual(new[] { "ocr", "shotHistory", "delayedScreenshot" }, Ids(sections[2]).Take(3).ToArray());
        CollectionAssert.AreEqual(new[] { "clipboard", "screenshot", "selectionTranslate", "noteCapture" }, Ids(sections[0]), "常用里藏掉的也不出现");
        Assert.IsFalse(sections.SelectMany(section => section.Tiles).Any(tile => tile.Id is "launcher" or "screenshotLast"));
        // 设置里的列表：藏掉的照样列着，在自己那一组里
        var listed = HomeLayout.Arranged(Tiles(), layout, keepsHidden: true);
        Assert.IsTrue(Ids(listed[1]).Contains("launcher"));
        Assert.IsFalse(Ids(listed[0]).Contains("launcher"));
    }

    [TestMethod]
    public void Ungrouped()
    {
        var sections = Arranged(Tiles(), Layout("keepAwake\ninputTranslate", grouped: false));
        Assert.AreEqual(2, sections.Count);
        Assert.IsTrue(sections[0].IsFavorites, "常用照旧在最前面");
        Assert.AreEqual(string.Empty, sections[1].Title);
        // 没挪过的跟在它那一组挪过的最后一个后面：状态屏跟着保持唤醒、翻译那几个跟着输入翻译；一个都没挪过的组排在最后
        var flat = Ids(sections[1]).ToList();
        CollectionAssert.AreEqual(new[] { "keepAwake", "statusScreen", "inputTranslate", "translateReplace" }, flat.Take(4).ToArray());
        Assert.IsTrue(flat.IndexOf("record") > flat.IndexOf("inputTranslate"));
        Assert.AreEqual(Arranged(Tiles()).Sum(section => section.Tiles.Count), sections.Sum(section => section.Tiles.Count));
        // 全藏光了：没有节；面板中间多一块「编辑主界面…」
        var everything = string.Join("\n", Tiles().Select(tile => tile.Id));
        Assert.AreEqual(0, Arranged(Tiles(), Layout(hidden: everything)).Count);
        var none = HomeLayout.Height(Array.Empty<HomeSection>(), 0, Measure);
        Assert.AreEqual(none + HomeLayout.EmptyHeight, HomeLayout.Height(Array.Empty<HomeSection>(), 0, Measure, emptied: true), 1e-9);
    }

    [TestMethod]
    public void PinsStayWithScreenshotWhenUngrouped()
    {
        // 不分组、挪过先后之后：钉图那两项（设置的列表里没有、没有位置）跟在截图那一组挪过的最后一个后面，不掉到插件后面
        var order = string.Join("\n", HomeLayout.Ordered(HomeLayout.Families(Tiles()), Array.Empty<string>(), grouped: false)[0].Tiles.Select(tile => tile.Id));
        var flat = Ids(Arranged(Tiles(pins: true), Layout(order, grouped: false))[1]).ToList();
        Assert.AreEqual("clothesline", flat[flat.IndexOf("extra:pins-toggle") - 1]);
    }

    [TestMethod]
    public void CommandsHaveTheirOwnGroup()
    {
        // 放上来的启动器命令：单独一组「命令」，在功能之后、插件之前；不分组时照排的先后混在一起
        var port = new[] { new HomeTile("builtin:port", "查看端口占用", string.Empty, "command") };
        var sections = Arranged(Tiles(commands: port));
        CollectionAssert.AreEqual(new[] { string.Empty, "文字与搜索", "截图与录制", "命令", "记录与提醒", "键盘与鼠标", "睡眠与屏幕" },
            sections.Select(section => section.Title).ToArray());
        CollectionAssert.AreEqual(new[] { "builtin:port" }, Ids(sections[3]));
        Assert.AreEqual("命令", Arranged(Tiles(NewInstall, commands: port))[^1].Title);
        Assert.AreEqual("builtin:port", Arranged(Tiles(commands: port), Layout("builtin:port", grouped: false))[1].Tiles[0].Id);
    }

    [TestMethod]
    public void GroupedMoveKeepsTheFlatOrder()
    {
        // 分组时在一组里挪：只换这一组的几个在整片先后里的位置，别的（不分组时排到最前的）不动
        var flat = new[] { "keepAwake", "clipboard", "launcher", "selectionTranslate", "inputTranslate" };
        CollectionAssert.AreEqual(new[] { "keepAwake", "clipboard", "launcher", "inputTranslate", "selectionTranslate" },
            HomeLayout.Merged(flat, new[] { "inputTranslate", "selectionTranslate" }));
        CollectionAssert.AreEqual(flat, HomeLayout.Merged(flat, Array.Empty<string>()));

        // 设置里存：排到最前的保持唤醒不动、不认识的编号接在最后
        var layout = Layout("keepAwake\nfuture.action");
        var moved = new[] { "screenshotTranslate", "inputTranslate", "translateReplace" };
        var saved = HomeLayout.Ids(HomeLayout.Reordered(Tiles(), layout, moved));
        Assert.AreEqual("keepAwake", saved[0]);
        Assert.AreEqual("future.action", saved[^1]);
        CollectionAssert.AreEqual(moved, saved.Where(id => moved.Contains(id)).ToArray());
        // 不分组时存的就是整片的新先后
        Assert.AreEqual("b\na\nkeepAwake\nfuture.action", HomeLayout.Reordered(Tiles(), layout with { Grouped = false }, new[] { "b", "a" }));
    }

    // ---- 常用（mac 界面做减法 B1）

    [TestMethod]
    public void FavoritesParse()
    {
        CollectionAssert.AreEqual(new[] { "shotHistory", "launcher" }, HomeLayout.Favorites("shotHistory\nunknown\nhome\nlauncher\nshotHistory\nbuiltin:port\n"));
        CollectionAssert.AreEqual(new[] { "clipboard" }, HomeLayout.Favorites("launcher\nclipboard", new HashSet<string> { "launcher" }));
        Assert.AreEqual(0, HomeLayout.Favorites(string.Empty).Count);
        var many = new[] { "shotHistory", "appShortcuts", "statusScreen", "keepAwake", "snippets", "launcher" };
        CollectionAssert.AreEqual(many.Take(5).ToArray(), HomeLayout.Favorites(string.Join("\n", many)));
        var usual = HomeLayout.Ids(HomeLayout.DefaultFavorites);
        Assert.AreEqual(HomeLayout.MaxFavorites, usual.Count);
        Assert.IsTrue(usual.All(HomeLayout.CanFavorite));
        Assert.IsFalse(HomeLayout.CanFavorite("recordPause"));
        Assert.IsFalse(HomeLayout.CanFavorite("home"));
        Assert.IsFalse(HomeLayout.CanFavorite("extra:pins-toggle"));
    }

    [TestMethod]
    public void FavoritingAppendsAndEvictsUnseen()
    {
        var usual = HomeLayout.Ids(HomeLayout.DefaultFavorites);
        Assert.IsNull(HomeLayout.Favoriting("keepAwake", true, usual, _ => true), "满了放不下");
        CollectionAssert.AreEqual(new[] { "clipboard", "launcher", "screenshot", "selectionTranslate", "record" },
            HomeLayout.Favoriting("record", true, usual, id => id != "noteCapture"), "看不见的（插件没添加的）占着位子时挤掉它");
        CollectionAssert.AreEqual(new[] { "clipboard", "screenshot", "selectionTranslate", "noteCapture" },
            HomeLayout.Favoriting("launcher", false, usual, _ => true));
        CollectionAssert.AreEqual(new[] { "keepAwake", "launcher" }, HomeLayout.Favoriting("launcher", true, new[] { "launcher", "keepAwake" }, _ => true));
        Assert.IsTrue(HomeLayout.FavoritesFull(usual, _ => true));
        Assert.IsFalse(HomeLayout.FavoritesFull(usual, id => id != "noteCapture"));
    }

    [TestMethod]
    public void MigratesOldOrders()
    {
        // 主界面不分组、整片排过的：最前面看得见的五个就是常用
        Assert.AreEqual("keepAwake\nlauncher\nclipboard\nscreenshot\nsnippets", HomeLayout.MigratedFavorites(
            "keepAwake\nshotHistory\nbuiltin:port\nlauncher\nclipboard\nscreenshot\nsnippets", "shotHistory", grouped: false, _ => true));
        // 旧排法里关着的功能不占位子
        Assert.AreEqual("clipboard\nscreenshot\nrecord\nselectionTranslate\nocr", HomeLayout.MigratedFavorites(
            "launcher\nclipboard\nscreenshot\nrecord\nselectionTranslate\nocr", null, grouped: false, id => id != "launcher"));
        // 分着组的、没排过的、排法里一个能放的都没有的：照默认的五个
        Assert.IsNull(HomeLayout.MigratedFavorites("launcher\nclipboard", null, grouped: true, _ => true));
        Assert.IsNull(HomeLayout.MigratedFavorites(null, null, grouped: false, _ => true));
        Assert.IsNull(HomeLayout.MigratedFavorites("builtin:port\nhome", null, grouped: false, _ => true));
    }

    // ---- 摆在哪（Windows 自己的）

    [TestMethod]
    public void EdgeFollowsWhereTheWorkAreaIsShorter()
    {
        var monitor = new WorkArea(0, 0, 1920, 1080);
        Assert.AreEqual(TaskbarEdge.Bottom, HomeLayout.Edge(monitor, new WorkArea(0, 0, 1920, 1032), 1800, 1060));
        Assert.AreEqual(TaskbarEdge.Top, HomeLayout.Edge(monitor, new WorkArea(0, 48, 1920, 1080), 1800, 20));
        Assert.AreEqual(TaskbarEdge.Left, HomeLayout.Edge(monitor, new WorkArea(60, 0, 1920, 1080), 30, 1000));
        Assert.AreEqual(TaskbarEdge.Right, HomeLayout.Edge(monitor, new WorkArea(0, 0, 1860, 1080), 1890, 1000));
        // 自动隐藏：工作区就是整块屏，按图标离哪条边近。
        Assert.AreEqual(TaskbarEdge.Bottom, HomeLayout.Edge(monitor, monitor, 1800, 1075));
    }

    [TestMethod]
    public void NearTrayHugsTheTaskbarAndTheIcon()
    {
        var work = new WorkArea(0, 0, 1920, 1032);
        // 底部任务栏，图标 1700–1724：右边对着图标右边，底边离任务栏 12。
        Assert.AreEqual((1724 - 548, 1032 - 12 - 400), HomeLayout.NearTray(work, TaskbarEdge.Bottom, 1700, 1040, 1724, 1064, 548, 400, 12));
        // 图标太靠左：夹回工作区。
        Assert.AreEqual((12, 1032 - 12 - 400), HomeLayout.NearTray(work, TaskbarEdge.Bottom, 100, 1040, 124, 1064, 548, 400, 12));
        // 左边的任务栏：左边离任务栏 12，底边对着图标底边。
        var left = new WorkArea(60, 0, 1920, 1080);
        Assert.AreEqual((72, 1000 - 400), HomeLayout.NearTray(left, TaskbarEdge.Left, 18, 976, 42, 1000, 548, 400, 12));
    }
}
