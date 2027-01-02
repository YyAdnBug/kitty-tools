// PLAN-v55 插件「窗口切换器」的纯函数（期望值照 mac WindowSwitcherTests，f50c5fbe；没有「没有窗口的 App」那一格，mac 的「已隐藏」当已最小化）：
// 先后、筛选、合成一格、一开始选哪张、几种样式的排法、上下挪、搜索、哪几个键要按着、数字键。Windows 自己加的：前台换过来的先后怎么
// 排成名次、面板里的键认成什么、低级钩子哪一下吞哪一下放、每一格在面板里的位置。启动器搜窗口的副标题、挑哪几扇、排在哪也在这里。
// 列窗口、活缩略图、切过去、钩子本身不测，见 HANDTEST。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class WindowSwitcherTests
{
    private static SwitcherEntry Window(int id, int app, SwitcherState state = SwitcherState.Shown, RectD frame = default)
        => new(id, app.ToString(), $"App {app}", $"窗口 {id}", state, frame);

    private static SwitcherEntry Named(int id, string title, string app, int appId) => new(id, appId.ToString(), app, title, SwitcherState.Shown, default);

    private static string Ids(IEnumerable<SwitcherEntry> entries) => string.Join(" ", entries.Select(entry => entry.Id));

    private static List<SwitcherBox> Boxes(int count) => Enumerable.Repeat(new SwitcherBox(1200, 800), count).ToList();

    // ---- 先后、筛选、选中

    [TestMethod]
    public void OrdersByRecencyThenApps()
    {
        var entries = new[]
        {
            Window(1, 10, SwitcherState.Minimized), Window(2, 20), Window(3, 10), Window(4, 30, SwitcherState.Elsewhere),
            Window(5, 20, SwitcherState.Minimized), Window(6, 40, SwitcherState.Elsewhere), Window(7, 30, SwitcherState.Elsewhere),
        };
        var ranks = new Dictionary<nint, int> { [3] = 5, [2] = 9 };
        var recent = new[] { "30", "10", "20" };
        Assert.AreEqual("3 2 4 7 1 5 6", Ids(SwitcherRules.Ordered(entries, ranks, recent)));
        Assert.AreEqual("3 2 4 7 6 1 5", Ids(SwitcherRules.Ordered(entries, ranks, recent, tuckedLast: true)));
        Assert.AreEqual("3 1 2 5 4 7 6", Ids(SwitcherRules.Ordered(entries, ranks, recent, byApp: true)));
        Assert.AreEqual("3 1 2 5 4 7 6", Ids(SwitcherRules.Ordered(entries, ranks, recent, tuckedLast: true, byApp: true)));
    }

    /// <summary>前台换过来的先后在最前（最小化的、别的桌面的也算），没记到的露着的窗口按系统的前后跟在后面。</summary>
    [TestMethod]
    public void RanksRecordedWindowsFirst()
    {
        // 系统从上到下：置顶的 9 永远在最前，可它好久没用过
        var windows = new[]
        {
            Window(9, 90), Window(1, 10), Window(2, 20), Window(3, 30), Window(4, 10, SwitcherState.Minimized), Window(5, 50, SwitcherState.Minimized),
        };
        var ranks = SwitcherRules.Ranks(windows, new nint[] { 1, 4, 77, 2, 1 });
        Assert.AreEqual(
            "1:0 4:1 2:2 9:3 3:4", string.Join(" ", ranks.OrderBy(pair => pair.Value).Select(pair => $"{pair.Key}:{pair.Value}")),
            "关掉了的 77 不占位置，没记到的最小化的没有名次");
        var recent = SwitcherRules.RecentApps(windows, ranks);
        CollectionAssert.AreEqual(new[] { "10", "20", "90", "30" }, recent);
        Assert.AreEqual("1 2 9 3 4 5", Ids(SwitcherRules.Ordered(windows, ranks, recent)), "最小化的 4 刚用过也不排在露着的前面");
        Assert.AreEqual("1 2 9 3 4 5", Ids(SwitcherRules.Ordered(windows, ranks, recent, tuckedLast: true)));
    }

    /// <summary>按窗口记的先后跨着桌面也算（mac orderedByLastUsedAcrossDesktops）。</summary>
    [TestMethod]
    public void OrdersByLastUsedAcrossDesktops()
    {
        nint Previous(SwitcherEntry[] windows, params nint[] used)
        {
            var ranks = SwitcherRules.Ranks(windows, used);
            var ordered = SwitcherRules.Ordered(windows, ranks, SwitcherRules.RecentApps(windows, ranks));
            return ordered[SwitcherRules.InitialSelection(ordered, windows.First(window => window.Id == used[0]).App)].Id;
        }

        // 桌面 1 开着同一个程序的两扇（1、2，一直在用 2），切到别的桌面的 3
        var code = new[] { Window(1, 10, SwitcherState.Elsewhere), Window(2, 10, SwitcherState.Elsewhere), Window(3, 20) };
        Assert.AreEqual((nint)2, Previous(code, 3, 2, 1));
        // 从 1 切到另一个桌面上的 3（和 2 同一个程序）；那边还露着没用过的 4
        var chrome = new[] { Window(1, 10, SwitcherState.Elsewhere), Window(2, 20, SwitcherState.Elsewhere), Window(3, 20), Window(4, 30) };
        Assert.AreEqual((nint)1, Previous(chrome, 3, 1, 2, 4));
        // 刚收起 1、露着 2，再换到 3：上一扇是 2，不是收起来的 1
        var away = new[] { Window(1, 10, SwitcherState.Minimized), Window(2, 20, SwitcherState.Elsewhere), Window(3, 30) };
        Assert.AreEqual((nint)2, Previous(away, 3, 1, 2));
        // 刚最小化的（1）排在露着的后面；没记到的（5）最后
        var tucked = new[] { Window(1, 10, SwitcherState.Minimized), Window(2, 20), Window(3, 30), Window(5, 40, SwitcherState.Elsewhere) };
        var order = SwitcherRules.Ranks(tucked, new nint[] { 2, 1, 3 });
        Assert.AreEqual("2 3 1 5", Ids(SwitcherRules.Ordered(tucked, order, SwitcherRules.RecentApps(tucked, order))));
    }

    [TestMethod]
    public void KeepsFollowsTheFilters()
    {
        var left = new RectD(0, 0, 1000, 800);
        var right = new RectD(1000, 0, 1000, 800);
        var screens = new[] { left, right };
        bool Keeps(SwitcherEntry window, SwitcherOptions options) => SwitcherRules.Keeps(window, options, left, screens);

        var all = new SwitcherOptions();
        foreach (var state in Enum.GetValues<SwitcherState>())
        {
            Assert.IsTrue(Keeps(Window(1, 10, state, new(1200, 100, 600, 400)), all), "默认都列");
        }

        var here = new SwitcherOptions { OtherDesktops = false };
        Assert.IsFalse(Keeps(Window(1, 10, SwitcherState.Elsewhere), here));
        Assert.IsTrue(Keeps(Window(1, 10), here));
        var awake = new SwitcherOptions { Tucked = SwitcherTucked.Hide };
        Assert.IsFalse(Keeps(Window(1, 10, SwitcherState.Minimized), awake));
        Assert.IsTrue(Keeps(Window(1, 10), awake));

        var near = new SwitcherOptions { OtherScreens = false };
        Assert.IsFalse(Keeps(Window(1, 10, frame: new(1200, 100, 600, 400)), near));
        Assert.IsFalse(Keeps(Window(1, 10, SwitcherState.Minimized, new(700, 100, 600, 400)), near), "中心正好在两块屏的缝上：算右边那块");
        Assert.IsTrue(Keeps(Window(1, 10, frame: new(100, 100, 300, 300)), near));
        Assert.IsTrue(Keeps(Window(1, 10), near), "不知道在哪的照列");
        Assert.IsTrue(Keeps(Window(1, 10, frame: new(3000, 100, 600, 400)), near), "不在任何一块屏上的照列");
    }

    /// <summary>「只列这块屏幕上的」这一次把别的桌面、别的屏幕都关掉，别的设置不动；另外两种范围照设置。</summary>
    [TestMethod]
    public void ScreenScopeOverridesTheFilters()
    {
        var options = new SwitcherOptions { Tucked = SwitcherTucked.Show, Look = SwitcherLook.Icons };
        Assert.AreEqual(options, options.Scoped(SwitcherScope.All));
        Assert.AreEqual(options, options.Scoped(SwitcherScope.FrontApp));
        Assert.AreEqual(options with { OtherDesktops = false, OtherScreens = false }, options.Scoped(SwitcherScope.Screen));
    }

    /// <summary>切过去以后前面还有没有别的进程的窗口压着它（期望值照 mac DockPreviewTests）。</summary>
    [TestMethod]
    public void CoveredMeansAnotherProcessOnTop()
    {
        static (nint Id, uint Process, RectD Frame) At(int id, uint process, double x = 0) => (id, process, new RectD(x, 0, 800, 600));

        Assert.IsTrue(SwitcherRules.IsCovered(1, new[] { At(2, 9, x: 700), At(1, 7) }));
        Assert.IsFalse(SwitcherRules.IsCovered(1, new[] { At(1, 7), At(2, 9) }), "在它后面");
        Assert.IsFalse(SwitcherRules.IsCovered(1, new[] { At(3, 7), At(1, 7) }), "自己的对话框");
        Assert.IsFalse(SwitcherRules.IsCovered(1, new[] { At(2, 9, x: 900), At(1, 7) }), "挨不着");
        Assert.IsFalse(SwitcherRules.IsCovered(1, new[] { At(2, 9, x: 800), At(1, 7) }), "并排贴着边");
        Assert.IsFalse(SwitcherRules.IsCovered(1, new[] { At(2, 9) }), "不在屏上");
    }

    [TestMethod]
    public void InitialSelectionIsThePreviousWindow()
    {
        var entries = new[] { Window(1, 10), Window(2, 20) };
        Assert.AreEqual(1, SwitcherRules.InitialSelection(entries, "10"), "排第一的就是现在用着的：选上一扇");
        Assert.AreEqual(0, SwitcherRules.InitialSelection(entries, "99"), "前台的不在里面：第一张");
        Assert.AreEqual(0, SwitcherRules.InitialSelection(entries, null), "前台是桌面、任务栏");
        Assert.AreEqual(0, SwitcherRules.InitialSelection(new[] { Window(1, 10) }, "10"), "只有一张");
        Assert.AreEqual(0, SwitcherRules.InitialSelection(new[] { Window(1, 10, SwitcherState.Minimized), Window(2, 20) }, "10"));
        Assert.AreEqual(0, SwitcherRules.InitialSelection(Array.Empty<SwitcherEntry>(), "10"));
        // 按程序分组：上一扇照最近用过那一份认，再找它分组以后在哪
        var recent = new[] { Window(1, 10), Window(2, 20), Window(3, 10) };
        var previous = recent[SwitcherRules.InitialSelection(recent, "10")];
        var grouped = SwitcherRules.Grouped(recent);
        Assert.AreEqual("1 3 2", Ids(grouped));
        Assert.AreEqual(2, SwitcherRules.IndexOf(grouped, previous.Id));
        Assert.AreEqual(-1, SwitcherRules.IndexOf(grouped, 9));
    }

    [TestMethod]
    public void MergedKeepsOneCellPerApp()
    {
        var (cells, members) = SwitcherRules.Merged(new[] { Window(1, 10), Window(2, 20), Window(3, 10), Window(4, 30) });
        Assert.AreEqual("1 2 4", Ids(cells));
        Assert.AreEqual("1 3", Ids(members["10"]));
        Assert.AreEqual("2", Ids(members["20"]));
    }

    // ---- 排法

    [TestMethod]
    public void ThumbnailSizes()
    {
        double Height(int count, SwitcherSize size) => SwitcherLayout.Plan(Boxes(count), size, 1300, 700).Thumbs[0].Height;

        Assert.AreEqual(200, Height(3, SwitcherSize.Auto));
        Assert.AreEqual(100, Height(3, SwitcherSize.Small));
        Assert.AreEqual(140, Height(3, SwitcherSize.Medium));
        Assert.AreEqual(200, Height(3, SwitcherSize.Large));
        // 自动：一排放不下先缩；大：换行，不缩
        Assert.IsTrue(Height(8, SwitcherSize.Auto) < 200);
        var large = SwitcherLayout.Plan(Boxes(8), SwitcherSize.Large, 1300, 700);
        Assert.AreEqual(200, large.Thumbs[0].Height);
        Assert.IsTrue(large.Lines.Count > 1);
        // 排满屏了几档都接着缩
        var many = SwitcherLayout.Plan(Boxes(40), SwitcherSize.Large, 1300, 700);
        Assert.IsTrue(many.Thumbs[0].Height < 200);
        Assert.IsTrue(many.Thumbs.Count == 40 || many.Thumbs[0].Height == SwitcherLayout.FixedFloor);
        Assert.IsTrue(
            SwitcherLayout.Plan(Boxes(40), SwitcherSize.Auto, 1300, 700).Thumbs.Count >=
            SwitcherLayout.Plan(Boxes(40), SwitcherSize.Small, 1300, 700).Thumbs.Count);
        // 宽夹在上下限里，跟着高等比缩；窗口的画面按比例缩进去、居中
        Assert.AreEqual(new SwitcherBox(260, 140), SwitcherLayout.Thumb(new(4000, 500), 140));
        Assert.AreEqual(new SwitcherBox(80, 140), SwitcherLayout.Thumb(new(200, 1000), 140));
        Assert.AreEqual(new SwitcherBox(130, 70), SwitcherLayout.Thumb(new(4000, 500), 70));
        Assert.AreEqual(new RectD(0, 53.75, 260, 32.5), SwitcherLayout.Fitted(new(4000, 500), new(260, 140)));
        Assert.AreEqual(new RectD(0, 0, 140, 140), SwitcherLayout.Fitted(default, new(140, 140)));
        Assert.AreEqual(0, SwitcherLayout.Plan(Boxes(0), SwitcherSize.Auto, 1300, 700).Thumbs.Count);
    }

    [TestMethod]
    public void IconSizes()
    {
        double Side(int count, SwitcherSize size) => SwitcherLayout.IconPlan(count, size, 1300, 700).Thumbs[0].Width - (SwitcherLayout.IconPadding * 2);

        Assert.AreEqual(96, Side(5, SwitcherSize.Auto));
        Assert.AreEqual(48, Side(5, SwitcherSize.Small));
        Assert.AreEqual(64, Side(5, SwitcherSize.Medium));
        Assert.AreEqual(96, Side(5, SwitcherSize.Large));
        // 自动：一排放不下先缩到 48，再换行；大的直接换行
        Assert.AreEqual(48, Side(20, SwitcherSize.Auto));
        var rows = SwitcherLayout.IconPlan(20, SwitcherSize.Auto, 1300, 700);
        Assert.AreEqual(2, rows.Lines.Count);
        Assert.AreEqual(20, rows.Thumbs.Count);
        Assert.AreEqual(96, Side(20, SwitcherSize.Large));
        Assert.AreEqual(SwitcherLayout.IconFloor, Side(500, SwitcherSize.Large), "排满屏接着缩到最小");
        var few = SwitcherLayout.IconPlan(3, SwitcherSize.Small, 1300, 700);
        Assert.AreEqual(
            few.Content.Height + (SwitcherLayout.Padding * 2) + SwitcherLayout.Header + SwitcherLayout.IconFooter, few.Panel.Height,
            "顶上一行程序名、底下一行标题");
    }

    [TestMethod]
    public void TitleColumns()
    {
        var plan = SwitcherLayout.TitlePlan(30, SwitcherSize.Auto, 1300, 700);
        CollectionAssert.AreEqual(new[] { new SwitcherLine(0, 20), new SwitcherLine(20, 30) }, plan.Lines.ToList());
        Assert.AreEqual(new SwitcherBox(420, 30), plan.Thumbs[0]);
        Assert.AreEqual(new SwitcherBox(844, 676), plan.Content);
        var narrow = SwitcherLayout.TitlePlan(100, SwitcherSize.Large, 600, 300);
        Assert.AreEqual(1, narrow.Lines.Count);
        Assert.AreEqual(540, narrow.Thumbs[0].Width);
        Assert.AreEqual(narrow.Lines[0].Count, narrow.Thumbs.Count, "放不下的不列");
    }

    /// <summary>Windows 自己加的：每一格在面板里的位置（活缩略图的小窗按它摆），一排排居中，搜着、空着时面板怎么变。</summary>
    [TestMethod]
    public void ArrangePlacesEveryCell()
    {
        // 小：100 高 → 150 宽，卡片 162 × 132；1300 宽一排放 7 张，8 张是两排
        var plan = SwitcherLayout.Plan(Boxes(8), SwitcherSize.Small, 1300, 700);
        CollectionAssert.AreEqual(new[] { new SwitcherLine(0, 7), new SwitcherLine(7, 8) }, plan.Lines.ToList());
        var placed = SwitcherLayout.Arrange(plan, SwitcherLook.Thumbnails, searching: false);
        Assert.AreEqual((1178, 314), ((int)placed.Width, (int)placed.Height));
        Assert.AreEqual(8, placed.Cells.Count);
        Assert.AreEqual(new RectD(10, 36, 162, 132), placed.Cells[0]);
        Assert.AreEqual(new RectD(176, 36, 162, 132), placed.Cells[1]);
        Assert.AreEqual(new RectD(508, 172, 162, 132), placed.Cells[7], "最后一排居中");

        // 标题列表：没有顶上那一行，搜着时才有；一列列往右排
        var titles = SwitcherLayout.TitlePlan(30, SwitcherSize.Auto, 1300, 700);
        var list = SwitcherLayout.Arrange(titles, SwitcherLook.Titles, searching: false);
        Assert.AreEqual(new RectD(10, 10, 420, 30), list.Cells[0]);
        Assert.AreEqual(new RectD(10, 44, 420, 30), list.Cells[1]);
        Assert.AreEqual(new RectD(434, 10, 420, 30), list.Cells[20]);
        var searching = SwitcherLayout.Arrange(titles, SwitcherLook.Titles, searching: true);
        Assert.AreEqual(list.Height + SwitcherLayout.Header, searching.Height);
        Assert.AreEqual(36, searching.Cells[0].Y);

        // 搜着：至少 360 宽，格子还在中间；一个都没对上多一行说明
        var one = SwitcherLayout.IconPlan(1, SwitcherSize.Small, 1300, 700);
        var wide = SwitcherLayout.Arrange(one, SwitcherLook.Icons, searching: true);
        Assert.AreEqual(SwitcherLayout.SearchMinWidth, wide.Width);
        Assert.AreEqual(new RectD(148, 36, 64, 64), wide.Cells[0]);
        var none = SwitcherLayout.IconPlan(0, SwitcherSize.Small, 1300, 700);
        Assert.AreEqual(
            none.Panel.Height + SwitcherLayout.EmptyHeight, SwitcherLayout.Arrange(none, SwitcherLook.Icons, searching: true).Height);
    }

    /// <summary>三种样式排不下时都记着少列了几扇，给「还有 N 扇」留一行；排得下时不留（mac plansCountWhatDoesNotFit）。</summary>
    [TestMethod]
    public void PlansCountWhatDoesNotFit()
    {
        var icons = SwitcherLayout.IconPlan(900, SwitcherSize.Small, 600, 300);
        Assert.IsTrue(icons.Hidden > 0);
        Assert.AreEqual(900 - icons.Thumbs.Count, icons.Hidden);
        Assert.IsTrue(icons.Panel.Height <= 300);
        var titles = SwitcherLayout.TitlePlan(100, SwitcherSize.Large, 600, 300);
        Assert.IsTrue(titles.Hidden > 0);
        Assert.AreEqual(100 - titles.Thumbs.Count, titles.Hidden);
        Assert.IsTrue(titles.Panel.Height <= 300);
        var few = SwitcherLayout.TitlePlan(3, SwitcherSize.Medium, 1300, 700);
        Assert.AreEqual(0, few.Hidden);
        Assert.AreEqual(few.Content.Height + 20, few.Panel.Height);

        // 缩略图：缩到 60 高（卡片 102 × 92），一排 11 张，320 高放得下两排
        var thumbs = SwitcherLayout.Plan(Boxes(60), SwitcherSize.Auto, 1200, 320);
        Assert.AreEqual(22, thumbs.Thumbs.Count);
        Assert.AreEqual(38, thumbs.Hidden);
        Assert.AreEqual((92 * 2) + 4 + SwitcherLayout.Header + 20 + SwitcherLayout.NoteHeight, thumbs.Panel.Height);
        // 三排正好排满不留这一行；多出一扇就要留，第三排让给它
        var full = SwitcherLayout.Plan(Boxes(33), SwitcherSize.Auto, 1200, 330);
        Assert.AreEqual((33, 0, 330.0), (full.Thumbs.Count, full.Hidden, full.Panel.Height));
        var over = SwitcherLayout.Plan(Boxes(34), SwitcherSize.Auto, 1200, 330);
        Assert.AreEqual((22, 12), (over.Thumbs.Count, over.Hidden));
    }

    [TestMethod]
    public void VerticalMovesByLines()
    {
        var lines = new[] { new SwitcherLine(0, 4), new SwitcherLine(4, 8), new SwitcherLine(8, 10) };
        Assert.AreEqual(5, SwitcherLayout.Vertical(1, 1, lines));
        Assert.AreEqual(9, SwitcherLayout.Vertical(7, 1, lines), "那一排短：停在它最后一张");
        Assert.AreEqual(5, SwitcherLayout.Vertical(9, -1, lines));
        Assert.AreEqual(2, SwitcherLayout.Vertical(2, -1, lines), "到头不动");
        Assert.AreEqual(9, SwitcherLayout.Vertical(9, 1, lines));
        Assert.AreEqual(0, SwitcherLayout.Vertical(0, 1, Array.Empty<SwitcherLine>()));
    }

    // ---- 搜索

    [TestMethod]
    public void SearchMatchesTitlesAppsAndPinyin()
    {
        var entries = new[]
        {
            Named(1, "起始页", "Safari", 10), Named(2, "下载", "访达", 20), Named(3, "周报.docx", "Microsoft Word", 30), Named(4, "文稿", "访达", 20),
        };
        string Found(string query) => Ids(SwitcherRules.Searched(entries, query));

        Assert.AreEqual("1 2 3 4", Found(string.Empty));
        Assert.AreEqual("1 2 3 4", Found("  "));
        Assert.AreEqual("1", Found("safari"));
        Assert.AreEqual("1", Found("qsy"));
        Assert.AreEqual("2 4", Found("fangda"));
        Assert.AreEqual("3", Found("word"));
        Assert.AreEqual("3", Found("zhoubao"));
        Assert.AreEqual(string.Empty, Found("xyzzy"));

        // 合成一格：格里每一扇都比，给对得最好的那扇；一样好留现在摆的
        var (cells, members) = SwitcherRules.Merged(entries);
        Assert.AreEqual("1 2 3", Ids(cells));
        Assert.AreEqual("4", Ids(SwitcherRules.Searched(cells, "文稿", members)));
        Assert.AreEqual("2", Ids(SwitcherRules.Searched(cells, "访达", members)));

        // 先算好的和当场算的一样
        var terms = entries.ToDictionary(entry => entry.Id, SwitcherRules.ToLauncher);
        foreach (var query in new[] { "fangda", "zb", "页", "xyzzy" })
        {
            Assert.AreEqual(Found(query), Ids(SwitcherRules.Searched(entries, query, terms: terms)), query);
        }
    }

    [TestMethod]
    public void LauncherSubtitleCarriesTheState()
    {
        Assert.AreEqual("App 10", SwitcherRules.LauncherSubtitle(Window(1, 10)));
        Assert.AreEqual("App 10 · 已最小化", SwitcherRules.LauncherSubtitle(Window(1, 10, SwitcherState.Minimized)));
        var untitled = Window(1, 10, SwitcherState.Elsewhere) with { Title = string.Empty };
        Assert.AreEqual("在别的桌面", SwitcherRules.LauncherSubtitle(untitled));
        Assert.AreEqual("App 10", untitled.Label);
        var item = SwitcherRules.ToLauncher(Window(1, 10));
        Assert.AreEqual((LauncherKind.Window, "1", "窗口 1"), (item.Kind, item.Target, item.Title));
        Assert.IsFalse(item.Kind.IsRecorded(), "不记使用、不能收藏");
    }

    /// <summary>启动器里排在哪（mac launcherListsWindows）：开头对上的是第一行，只是中间对上的排在兜底搜索后面；有本地结果时都接在后面。</summary>
    [TestMethod]
    public void LauncherPlacesWindows()
    {
        var rows = new[] { Named(43, "我的周报草稿", "Microsoft Word", 30), Named(42, "周报.docx", "Microsoft Word", 30), Named(44, "下载", "访达", 20) }
            .Select(SwitcherRules.ToLauncher).ToList();
        var windows = SwitcherRules.LauncherMatches(rows, "周报");
        Assert.AreEqual("42 43", string.Join(" ", windows.Select(window => window.Item.Target)), "对得好的在前，不管谁刚用过");
        Assert.AreEqual(0, SwitcherRules.LauncherMatches(rows, "xyzzy").Count);

        LauncherItem Row(LauncherKind kind, string target) => new() { Kind = kind, Target = target };
        string Placed(params LauncherItem[] head) => string.Join(" ", SwitcherRules
            .PlaceInLauncher(head, windows, new[] { Row(LauncherKind.MenuItem, "菜单") }, new[] { Row(LauncherKind.Search, "搜") })
            .Select(item => item.Target));
        Assert.AreEqual("42 搜 43 菜单", Placed());
        Assert.AreEqual("应用 42 43 菜单 搜", Placed(Row(LauncherKind.App, "应用")));

        // 一样好的按最近用过（给来的先后），最多六扇
        var many = Enumerable.Range(1, 8).Select(id => SwitcherRules.ToLauncher(Window(id, 10))).ToList();
        Assert.AreEqual("1 2 3 4 5 6", string.Join(" ", SwitcherRules.LauncherMatches(many, "窗口").Select(window => window.Item.Target)));
    }

    // ---- 按键

    [TestMethod]
    public void HoldingFollowsTheShortcut()
    {
        const HotKeyModifiers alt = HotKeyModifiers.Alt;
        const HotKeyModifiers shift = HotKeyModifiers.Shift;
        const HotKeyModifiers control = HotKeyModifiers.Control;
        const HotKeyModifiers win = HotKeyModifiers.Win;
        Assert.AreEqual(alt, SwitcherRules.Holding(alt));
        Assert.AreEqual(win, SwitcherRules.Holding(win | shift), "Shift 是往回挑，不算");
        Assert.AreEqual(control | alt, SwitcherRules.Holding(control | alt));
        Assert.AreEqual(HotKeyModifiers.None, SwitcherRules.Holding(HotKeyModifiers.None), "连按两下、单个功能键、从别处打开的");
        Assert.IsTrue(SwitcherRules.IsHolding(alt, alt | shift));
        Assert.IsFalse(SwitcherRules.IsHolding(alt, shift));
        Assert.IsFalse(SwitcherRules.IsHolding(control | alt, alt), "少一个就算松了");
        Assert.IsTrue(SwitcherRules.IsHolding(HotKeyModifiers.None, HotKeyModifiers.None));
    }

    [TestMethod]
    public void DigitsPickDirectly()
    {
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 9).ToList(), Enumerable.Range(0x31, 9).Select(key => SwitcherRules.Digit((uint)key) ?? 0).ToList());
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 9).ToList(), Enumerable.Range(0x61, 9).Select(key => SwitcherRules.Digit((uint)key) ?? 0).ToList());
        Assert.IsNull(SwitcherRules.Digit(0x30));
        Assert.IsNull(SwitcherRules.Digit(0x60));
        Assert.IsNull(SwitcherRules.Digit('A'));
    }

    [TestMethod]
    public void KeysInsideThePanel()
    {
        const HotKeyModifiers alt = HotKeyModifiers.Alt;
        const HotKeyModifiers shift = HotKeyModifiers.Shift;
        const HotKeyModifiers control = HotKeyModifiers.Control;
        var backtick = new HotKeyChord(SwitcherRules.VkBacktick, alt);
        var tab = new HotKeyChord(0x09, alt);
        SwitcherCommand At(uint key, HotKeyModifiers pressed, HotKeyChord? opener = null, bool merged = false)
            => SwitcherRules.CommandFor(key, pressed, opener ?? backtick, merged);

        // 打开它的键、Tab、` 往后挑，加 Shift 往前
        Assert.AreEqual(SwitcherCommand.Next, At(SwitcherRules.VkBacktick, alt));
        Assert.AreEqual(SwitcherCommand.Previous, At(SwitcherRules.VkBacktick, alt | shift));
        Assert.AreEqual(SwitcherCommand.Next, At(0x09, alt));
        Assert.AreEqual(SwitcherCommand.Next, At(0x09, HotKeyModifiers.None), "从别处打开的也认");
        Assert.AreEqual(SwitcherCommand.Next, At(0x09, alt | shift, new HotKeyChord(0x09, alt | shift)), "快捷键自己带 Shift 的不算往回");
        // 合成一格：` 不是打开它的键时在格里挑
        Assert.AreEqual(SwitcherCommand.CycleNext, At(SwitcherRules.VkBacktick, alt, tab, merged: true));
        Assert.AreEqual(SwitcherCommand.CyclePrevious, At(SwitcherRules.VkBacktick, alt | shift, tab, merged: true));
        Assert.AreEqual(SwitcherCommand.Next, At(SwitcherRules.VkBacktick, alt, backtick, merged: true));
        Assert.AreEqual(SwitcherCommand.Next, At(SwitcherRules.VkBacktick, alt, tab));
        // 方向键、Enter、空格、Esc
        Assert.AreEqual(SwitcherCommand.Left, At(0x25, alt));
        Assert.AreEqual(SwitcherCommand.Up, At(0x26, alt));
        Assert.AreEqual(SwitcherCommand.Right, At(0x27, alt));
        Assert.AreEqual(SwitcherCommand.Down, At(0x28, alt));
        Assert.AreEqual(SwitcherCommand.Commit, At(0x0D, alt));
        Assert.AreEqual(SwitcherCommand.Commit, At(0x20, alt));
        Assert.AreEqual(SwitcherCommand.Cancel, At(0x1B, alt));
        // 字母、数字、/
        Assert.AreEqual(SwitcherCommand.Close, At('W', alt));
        Assert.AreEqual(SwitcherCommand.Minimize, At('M', alt));
        Assert.AreEqual(SwitcherCommand.Quit, At('Q', alt));
        Assert.AreEqual(SwitcherCommand.Hide, At('H', alt));
        Assert.AreEqual(SwitcherCommand.FullScreen, At('F', alt));
        Assert.AreEqual(SwitcherCommand.Pick, At('3', alt));
        Assert.AreEqual(SwitcherCommand.Search, At(0xBF, alt));
        Assert.AreEqual(SwitcherCommand.Search, At(0x6F, HotKeyModifiers.None));
        Assert.AreEqual(SwitcherCommand.None, At('0', alt));
        Assert.AreEqual(SwitcherCommand.None, At('J', alt));
        // 多按了 Ctrl：只有 Ctrl+W 有用（收起、不切）；快捷键自己带 Ctrl 的不算多按
        Assert.AreEqual(SwitcherCommand.Cancel, At('W', control, tab));
        Assert.AreEqual(SwitcherCommand.None, At('Q', control, tab));
        Assert.AreEqual(SwitcherCommand.None, At('3', alt | control, tab));
        var both = new HotKeyChord(SwitcherRules.VkBacktick, control | alt);
        Assert.AreEqual(SwitcherCommand.Close, At('W', control | alt, both));
        Assert.AreEqual(SwitcherCommand.None, At('W', control | alt | HotKeyModifiers.Win, both));

        // 按住不放：只有挑来挑去的认连着来的
        Assert.IsTrue(SwitcherRules.Repeats(SwitcherCommand.Next));
        Assert.IsTrue(SwitcherRules.Repeats(SwitcherCommand.CyclePrevious));
        Assert.IsTrue(SwitcherRules.Repeats(SwitcherCommand.Down));
        Assert.IsFalse(SwitcherRules.Repeats(SwitcherCommand.Close));
        Assert.IsFalse(SwitcherRules.Repeats(SwitcherCommand.Commit));
        Assert.IsFalse(SwitcherRules.Repeats(SwitcherCommand.Pick));
        Assert.IsFalse(SwitcherRules.Repeats(SwitcherCommand.None));
    }

    [TestMethod]
    public void SearchKeysStayWithTheBox()
    {
        const HotKeyModifiers none = HotKeyModifiers.None;
        Assert.AreEqual(SwitcherCommand.Commit, SwitcherRules.SearchCommandFor(0x0D, none));
        Assert.AreEqual(SwitcherCommand.EndSearch, SwitcherRules.SearchCommandFor(0x1B, none));
        Assert.AreEqual(SwitcherCommand.Next, SwitcherRules.SearchCommandFor(0x09, none));
        Assert.AreEqual(SwitcherCommand.Previous, SwitcherRules.SearchCommandFor(0x09, HotKeyModifiers.Shift));
        Assert.AreEqual(SwitcherCommand.Next, SwitcherRules.SearchCommandFor(0x28, none));
        Assert.AreEqual(SwitcherCommand.Previous, SwitcherRules.SearchCommandFor(0x26, none));
        Assert.AreEqual(SwitcherCommand.Cancel, SwitcherRules.SearchCommandFor('W', HotKeyModifiers.Control));
        // 打的字、← → 归搜索框
        Assert.AreEqual(SwitcherCommand.None, SwitcherRules.SearchCommandFor('W', none));
        Assert.AreEqual(SwitcherCommand.None, SwitcherRules.SearchCommandFor('3', none));
        Assert.AreEqual(SwitcherCommand.None, SwitcherRules.SearchCommandFor(0x20, none));
        Assert.AreEqual(SwitcherCommand.None, SwitcherRules.SearchCommandFor(0x25, none));
        Assert.AreEqual(SwitcherCommand.None, SwitcherRules.SearchCommandFor(0x27, none));
    }

    // ---- 低级钩子的判断

    private const uint Tab = 0x09;
    private const uint LeftAlt = 0xA4;

    /// <summary>放过去、什么都不说。</summary>
    private static readonly SwitcherKeyVerdict Passed = default;

    private static SwitcherKeyVerdict Feed(
        SwitcherKeyGate gate, uint key, bool down, HotKeyModifiers pressed, bool replace = false, bool capturing = false, bool own = false,
        HotKeyChord? owned = null)
        => gate.Feed(key, down, own, pressed, replace, capturing, chord => chord == owned);

    [TestMethod]
    public void ReplacesAltTabOnly()
    {
        const HotKeyModifiers alt = HotKeyModifiers.Alt;
        const HotKeyModifiers shift = HotKeyModifiers.Shift;
        var gate = new SwitcherKeyGate();
        Assert.AreEqual(Passed, Feed(gate, Tab, true, alt), "没开「换掉系统的 Alt+Tab」");
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Open), Feed(gate, Tab, true, alt, replace: true));
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Open, Repeat: true), Feed(gate, Tab, true, alt, replace: true), "按住不放");
        Assert.AreEqual(new SwitcherKeyVerdict(true), Feed(gate, Tab, false, alt, replace: true), "吞了按下，抬起也吞");
        Assert.AreEqual(Passed, Feed(gate, Tab, false, alt, replace: true));
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Open), Feed(gate, Tab, true, alt | shift, replace: true), "Alt+Shift+Tab");
        Feed(gate, Tab, false, alt, replace: true);
        foreach (var pressed in new[]
                 {
                     HotKeyModifiers.None, HotKeyModifiers.Control, HotKeyModifiers.Win, alt | HotKeyModifiers.Control, alt | HotKeyModifiers.Win, shift,
                 })
        {
            Assert.AreEqual(Passed, Feed(gate, Tab, true, pressed, replace: true), pressed.ToString());
        }

        Assert.AreEqual(Passed, Feed(gate, Tab, true, alt, replace: true, own: true), "我们自己发的放过");
        Assert.AreEqual(Passed, Feed(gate, 0x20, true, alt, replace: true), "别的键不管");
    }

    [TestMethod]
    public void CapturesEverythingWhileHolding()
    {
        const HotKeyModifiers alt = HotKeyModifiers.Alt;
        var gate = new SwitcherKeyGate();
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Key), Feed(gate, 'W', true, alt, capturing: true));
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Key, Repeat: true), Feed(gate, 'W', true, alt, capturing: true));
        // 收起以后才松开的键：抬起照样吞（前台没见过按下）
        Assert.AreEqual(new SwitcherKeyVerdict(true), Feed(gate, 'W', false, HotKeyModifiers.None));
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Key), Feed(gate, Tab, true, alt, replace: true, capturing: true), "面板开着：交给面板认");
        // 修饰键一律放过去，松开时说一声
        Assert.AreEqual(Passed, Feed(gate, LeftAlt, true, alt, capturing: true));
        Assert.AreEqual(new SwitcherKeyVerdict(false, SwitcherKeySignal.Released), Feed(gate, LeftAlt, false, alt, capturing: true));
        Assert.AreEqual(Passed, Feed(gate, LeftAlt, false, alt), "没有面板开着：不用说");
        // 本 App 别的快捷键、音量键、PrintScreen 照旧
        Assert.AreEqual(Passed, Feed(gate, 'A', true, alt, capturing: true, owned: new HotKeyChord('A', alt)));
        Assert.AreEqual(new SwitcherKeyVerdict(true, SwitcherKeySignal.Key), Feed(gate, 'A', true, HotKeyModifiers.None, capturing: true, owned: new HotKeyChord('A', alt)));
        Assert.AreEqual(Passed, Feed(gate, 0xAF, true, alt, capturing: true));
        Assert.AreEqual(Passed, Feed(gate, 0x2C, true, alt, capturing: true));
        Assert.AreEqual(HotKeyModifiers.Win, SwitcherKeyGate.ModifierOf(0x5C));
        Assert.AreEqual(HotKeyModifiers.None, SwitcherKeyGate.ModifierOf('A'));
    }

    // ---- 设置

    [TestMethod]
    public void OptionsReadStoredKeysAndFallBack()
    {
        CollectionAssert.AreEqual(new[] { "thumbnails", "icons", "titles" }, SwitcherOptions.Keys<SwitcherLook>());
        CollectionAssert.AreEqual(new[] { "auto", "small", "medium", "large" }, SwitcherOptions.Keys<SwitcherSize>());
        CollectionAssert.AreEqual(new[] { "focus", "stay" }, SwitcherOptions.Keys<SwitcherRelease>());
        CollectionAssert.AreEqual(new[] { "mouse", "front", "main" }, SwitcherOptions.Keys<SwitcherScreen>());
        CollectionAssert.AreEqual(new[] { "show", "last", "hide" }, SwitcherOptions.Keys<SwitcherTucked>());
        CollectionAssert.AreEqual(new[] { "recent", "app" }, SwitcherOptions.Keys<SwitcherOrder>());
        Assert.AreEqual(SwitcherSize.Large, SwitcherOptions.Parse("large", SwitcherSize.Auto));
        Assert.AreEqual(SwitcherRelease.Stay, SwitcherOptions.Parse("stay", SwitcherRelease.Focus));
        Assert.AreEqual(SwitcherSize.Auto, SwitcherOptions.Parse("huge", SwitcherSize.Auto), "认不出的按默认");
        Assert.AreEqual(SwitcherLook.Thumbnails, SwitcherOptions.Parse("cards", SwitcherLook.Thumbnails));
        Assert.AreEqual(SwitcherTucked.Last, SwitcherOptions.Parse(null, SwitcherTucked.Last));
        // 默认值同 mac
        var defaults = new SwitcherOptions();
        Assert.AreEqual(
            (SwitcherLook.Thumbnails, SwitcherSize.Auto, SwitcherRelease.Focus, SwitcherScreen.Mouse, SwitcherTucked.Last, SwitcherOrder.Recent),
            (defaults.Look, defaults.Size, defaults.Release, defaults.Screen, defaults.Tucked, defaults.Order));
        Assert.AreEqual((false, false, true, true), (defaults.Merges, defaults.Preview, defaults.OtherDesktops, defaults.OtherScreens));
    }
}
