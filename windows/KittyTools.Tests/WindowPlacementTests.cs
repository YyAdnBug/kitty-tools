// PLAN-v55 插件「窗口布局」的纯函数（期望值照 mac WindowLayoutTests / WindowLayoutReviewTests，f50c5fbe；坐标同 mac：y 往上）：
// 按动作算目标框（半屏、四分之一、三分之一、居中、几乎最大化）、换屏换算、两种坐标互换、几块屏的先后和窗口算在哪块屏、设不进去的大小怎么对齐、
// 还原的记账；十九个动作的默认键、让给放大镜和 AltGr 的那些、别的摆窗口工具。Windows 自己加的：缩放不同的两块屏先换成同一种像素、认全屏的窗口。
// 摆窗口（SetWindowPlacement、边框、两遍）不测，见 HANDTEST。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class WindowPlacementTests
{
    /// <summary>一块 1440 × 900 的屏去掉 25 高的菜单栏、底下 75 高的程序坞（同 mac 单测，y 往上）。</summary>
    private static readonly RectD Visible = new(0, 75, 1440, 800);

    private static readonly RectD Window = new(100, 200, 600, 400);

    private static RectD Frame(string action, RectD? visible = null)
        => WindowPlacement.Frame(action, visible ?? Visible, Window) ?? throw new AssertFailedException(action);

    [TestMethod]
    public void HalvesAndQuarters()
    {
        Assert.AreEqual(new RectD(0, 75, 720, 800), Frame(WindowLayoutActions.LeftHalf));
        Assert.AreEqual(new RectD(720, 75, 720, 800), Frame(WindowLayoutActions.RightHalf));
        Assert.AreEqual(new RectD(0, 475, 1440, 400), Frame(WindowLayoutActions.TopHalf));
        Assert.AreEqual(new RectD(0, 75, 1440, 400), Frame(WindowLayoutActions.BottomHalf));
        Assert.AreEqual(new RectD(0, 475, 720, 400), Frame(WindowLayoutActions.TopLeft));
        Assert.AreEqual(new RectD(720, 475, 720, 400), Frame(WindowLayoutActions.TopRight));
        Assert.AreEqual(new RectD(0, 75, 720, 400), Frame(WindowLayoutActions.BottomLeft));
        Assert.AreEqual(new RectD(720, 75, 720, 400), Frame(WindowLayoutActions.BottomRight));
        // 宽是奇数：往下取整，右半屏贴着右边（中间空出的一点在左右两半之间）
        var odd = new RectD(-1001, 10, 1001, 601);
        Assert.AreEqual(new RectD(-1001, 10, 500, 601), Frame(WindowLayoutActions.LeftHalf, odd));
        Assert.AreEqual(new RectD(-500, 10, 500, 601), Frame(WindowLayoutActions.RightHalf, odd));
        Assert.AreEqual(new RectD(-1001, 311, 1001, 300), Frame(WindowLayoutActions.TopHalf, odd));
    }

    [TestMethod]
    public void ThirdsFollowOrientation()
    {
        Assert.AreEqual(new RectD(0, 75, 480, 800), Frame(WindowLayoutActions.FirstThird));
        Assert.AreEqual(new RectD(480, 75, 480, 800), Frame(WindowLayoutActions.CenterThird));
        Assert.AreEqual(new RectD(960, 75, 480, 800), Frame(WindowLayoutActions.LastThird));
        Assert.AreEqual(new RectD(0, 75, 960, 800), Frame(WindowLayoutActions.FirstTwoThirds));
        Assert.AreEqual(new RectD(480, 75, 960, 800), Frame(WindowLayoutActions.LastTwoThirds));
        // 宽不是 3 的倍数：两边各取整，余下的给中间
        Assert.AreEqual(new RectD(333, 0, 334, 500), Frame(WindowLayoutActions.CenterThird, new RectD(0, 0, 1000, 500)));
        // 竖着的屏：上中下
        var tall = new RectD(1440, 0, 1080, 1800);
        Assert.AreEqual(new RectD(1440, 1200, 1080, 600), Frame(WindowLayoutActions.FirstThird, tall));
        Assert.AreEqual(new RectD(1440, 600, 1080, 600), Frame(WindowLayoutActions.CenterThird, tall));
        Assert.AreEqual(new RectD(1440, 0, 1080, 600), Frame(WindowLayoutActions.LastThird, tall));
        Assert.AreEqual(new RectD(1440, 600, 1080, 1200), Frame(WindowLayoutActions.FirstTwoThirds, tall));
        Assert.AreEqual(new RectD(1440, 0, 1080, 1200), Frame(WindowLayoutActions.LastTwoThirds, tall));
    }

    [TestMethod]
    public void MaximizeAndCenter()
    {
        Assert.AreEqual(Visible, Frame(WindowLayoutActions.Maximize));
        Assert.AreEqual(new RectD(72, 115, 1296, 720), Frame(WindowLayoutActions.AlmostMaximize));
        Assert.AreEqual(new RectD(420, 275, 600, 400), Frame(WindowLayoutActions.Center));
        // 比屏高：高度铺满、宽照旧居中；两边都大：最大化
        Assert.AreEqual(new RectD(420, 75, 600, 800), WindowPlacement.Centered(new RectD(0, 0, 600, 1000), Visible));
        Assert.AreEqual(Visible, WindowPlacement.Centered(new RectD(0, 0, 2000, 1000), Visible));
        // 还原、换屏、别的动作不在这里算
        Assert.IsNull(WindowPlacement.Frame(WindowLayoutActions.Restore, Visible, Window));
        Assert.IsNull(WindowPlacement.Frame(WindowLayoutActions.NextDisplay, Visible, Window));
        Assert.IsNull(WindowPlacement.Frame("clipboard", Visible, Window));
    }

    /// <summary>换屏：贴边的照贴、没贴的按比例、铺满的到那边也铺满、太大的截到屏那么大。</summary>
    [TestMethod]
    public void TransferBetweenDisplays()
    {
        var laptop = new RectD(0, 75, 1440, 800);
        var monitor = new RectD(1440, 0, 1920, 1055);
        // 左半屏（贴左、上、下）：到大屏还是贴左、上下拉满，宽照旧
        Assert.AreEqual(new RectD(1440, 0, 720, 1055), WindowPlacement.Transferred(new RectD(0, 75, 720, 800), laptop, monitor));
        // 铺满的：到那边也铺满
        Assert.AreEqual(monitor, WindowPlacement.Transferred(laptop, laptop, monitor));
        // 离边 3 点也算贴着：左右到那边照留 3 点，上边照贴（离上边 3 点）
        Assert.AreEqual(new RectD(1443, 658, 1914, 394), WindowPlacement.Transferred(new RectD(3, 478, 1434, 394), laptop, monitor));
        // 哪边都不贴：中心点按比例，大小不变
        Assert.AreEqual(new RectD(1440 + 960 - 300, 527.5 - 200, 600, 400),
            WindowPlacement.Transferred(new RectD(420, 275, 600, 400), laptop, monitor));
        // 竖屏换横屏：贴着左、右、上三条边（上半屏）的那扇，宽改成原来的长度居中，不拉成一条
        Assert.AreEqual(new RectD(1440 + 460, 255, 1000, 800),
            WindowPlacement.Transferred(new RectD(0, 800, 1000, 800), new RectD(0, 0, 1000, 1600), monitor));
        // 比目标屏大：截到屏那么大
        var small = new RectD(-800, 0, 800, 600);
        Assert.AreEqual(small, WindowPlacement.Transferred(new RectD(100, 100, 1200, 700), laptop, small));
        // 空的屏：不动
        Assert.AreEqual(Window, WindowPlacement.Transferred(Window, laptop, new RectD(0, 0, 0, 600)));
    }

    /// <summary>Windows 自己的：两块屏缩放不同（100% → 150%），换过去看着还是原来那么大（像素乘 1.5），离边 3 像素换成 4.5。</summary>
    [TestMethod]
    public void TransferAcrossScalesKeepsTheVisibleSize()
    {
        var plain = new RectD(0, 0, 1920, 1040);
        var dense = new RectD(1920, 0, 2880, 1560);
        const double Ratio = 1.5;
        RectD Move(RectD window) => WindowPlacement.Transferred(
            WindowPlacement.Rescaled(window, plain, Ratio), WindowPlacement.Rescaled(plain, plain, Ratio), dense, WindowPlacement.EdgeTolerance * Ratio);
        Assert.AreEqual(new RectD(0, 0, 2880, 1560), WindowPlacement.Rescaled(plain, plain, Ratio));
        // 正中一扇 600 × 400：到那边 900 × 600、还在正中
        Assert.AreEqual(new RectD(1920 + 990, 480, 900, 600), Move(new RectD(660, 320, 600, 400)));
        // 左半屏：还是左半屏那么宽的一半（两块屏的工作区按缩放一样大）
        Assert.AreEqual(new RectD(1920, 0, 1440, 1560), Move(new RectD(0, 0, 960, 1040)));
        // 离左边 3 像素：算贴着，到那边离 4.5
        Assert.AreEqual(new RectD(1924.5, 480, 900, 600), Move(new RectD(3, 320, 600, 400)));
    }

    /// <summary>屏幕坐标（左上原点）和这里的（左下原点）互换：主屏 900 高，菜单栏下面那一条。</summary>
    [TestMethod]
    public void CoordinatesFlip()
    {
        var up = new RectD(10, 800, 300, 75);
        var screen = WindowPlacement.Flipped(up, 900);
        Assert.AreEqual(new RectD(10, 25, 300, 75), screen);
        Assert.AreEqual(up, WindowPlacement.Flipped(screen, 900));
        // 主屏上面摆着的副屏：屏幕坐标里 y 是负的
        Assert.AreEqual(new RectD(0, -1080, 1920, 1080), WindowPlacement.Flipped(new RectD(0, 900, 1920, 1080), 900));
    }

    /// <summary>窗口在哪块屏：装得下的那块、跨着的按面积、都不沾是 null。</summary>
    [TestMethod]
    public void ScreenContainingWindow()
    {
        var frames = new[] { new RectD(0, 0, 1440, 900), new RectD(1440, -200, 1920, 1080) };
        Assert.AreEqual(0, WindowPlacement.ScreenOf(new RectD(100, 100, 50, 50), frames));
        Assert.AreEqual(1, WindowPlacement.ScreenOf(new RectD(1300, 100, 400, 300), frames));
        Assert.AreEqual(0, WindowPlacement.ScreenOf(new RectD(1340, 100, 150, 300), frames));
        Assert.IsNull(WindowPlacement.ScreenOf(new RectD(9000, 0, 10, 10), frames));
    }

    /// <summary>跨着上下两块屏：看标题栏在哪块，不看哪块盖得多；标题栏哪块都不在才看面积（mac screenFollowsTitleBar，期望值照 mac）。</summary>
    [TestMethod]
    public void ScreenFollowsTitleBar()
    {
        var frames = new[] { new RectD(0, 0, 1440, 900), new RectD(0, 900, 1440, 900) };
        Assert.AreEqual(1, WindowPlacement.ScreenOf(new RectD(100, 400, 800, 600), frames));
        var above = new RectD(100, 1300, 800, 600);
        Assert.AreEqual(1, WindowPlacement.ScreenOf(above, frames));
        Assert.IsNull(WindowPlacement.ScreenOf(above, frames[..1]));
    }

    /// <summary>还原：原来的地方还够得着就原样回去，那块屏拔掉了就在现在这块屏里居中（mac restoreWhenTheDisplayIsGone，期望值照 mac）。</summary>
    [TestMethod]
    public void RestoreWhenTheDisplayIsGone()
    {
        var visible = new RectD(0, 75, 1440, 800);
        var laptop = new RectD(0, 0, 1440, 900);
        var monitor = new RectD(1440, 0, 1920, 1080);
        RectD Restored(RectD before, params RectD[] frames) => WindowPlacement.Restored(before, frames, visible);
        var onMonitor = new RectD(1800, 300, 600, 400);
        Assert.AreEqual(onMonitor, Restored(onMonitor, laptop, monitor));
        var centered = new RectD(420, 275, 600, 400);
        Assert.AreEqual(centered, Restored(onMonitor, laptop));
        Assert.AreEqual(visible, Restored(monitor, laptop));
        // 原来在左边、上边（标题栏刚好压着这块屏的上沿也不算露着）、下边那块屏；跨着两块、这边只露 10 点的也够不着
        Assert.AreEqual(centered, Restored(new RectD(-1500, 300, 600, 400), laptop));
        Assert.AreEqual(centered, Restored(new RectD(100, 528, 600, 400), laptop));
        Assert.AreEqual(centered, Restored(new RectD(100, -600, 600, 400), laptop));
        Assert.AreEqual(centered, Restored(new RectD(1430, 300, 600, 400), laptop));
        // 自己拖到屏幕边、还露着 100 点标题栏的原样回去；本来就比 40 点窄的整个露着就行
        var halfOut = new RectD(1340, 300, 600, 400);
        Assert.AreEqual(halfOut, Restored(halfOut, laptop));
        var tiny = new RectD(10, 300, 30, 30);
        Assert.AreEqual(tiny, Restored(tiny, laptop));
    }

    /// <summary>屏的先后：上面一排在前、每排从左到右；错落着摆的也排得出；只有一块屏没有上一块 / 下一块。</summary>
    [TestMethod]
    public void DisplayOrder()
    {
        var main = new RectD(0, 0, 1440, 900);
        var right = new RectD(1440, -100, 1920, 1080);
        var left = new RectD(-1280, 100, 1280, 800);
        var three = new[] { main, right, left };
        CollectionAssert.AreEqual(new[] { 2, 0, 1 }, WindowPlacement.Ordered(three));
        Assert.AreEqual(1, WindowPlacement.Neighbor(0, three, next: true));
        Assert.AreEqual(2, WindowPlacement.Neighbor(0, three, next: false));
        Assert.AreEqual(2, WindowPlacement.Neighbor(1, three, next: true));
        // 摞在主屏上面的那块：在上面一排，排第一
        var stacked = new[] { main, new RectD(200, 900, 1920, 1080) };
        CollectionAssert.AreEqual(new[] { 1, 0 }, WindowPlacement.Ordered(stacked));
        Assert.AreEqual(1, WindowPlacement.Neighbor(0, stacked, next: true));
        Assert.IsNull(WindowPlacement.Neighbor(0, new[] { main }, next: true));
    }

    /// <summary>设不进去的大小（最小宽度比半屏大、固定大小）：照目标贴着的边对齐，再挪回屏里。</summary>
    [TestMethod]
    public void SettleWindowsThatRefuseTheSize()
    {
        static RectD TooWide(double x) => new(x, 75, 900, 800);
        var left = Frame(WindowLayoutActions.LeftHalf);
        Assert.AreEqual(0, WindowPlacement.Settled(TooWide(0), left, Visible).X, 1e-9);
        Assert.AreEqual(1440, WindowPlacement.Settled(TooWide(720), Frame(WindowLayoutActions.RightHalf), Visible).Right, 1e-9);
        // 中间三分之一放不下：在那一块里居中
        Assert.AreEqual(720, WindowPlacement.Settled(TooWide(480), Frame(WindowLayoutActions.CenterThird), Visible).MidX, 1e-9);
        // 比屏还大：左边、上边留在屏上
        var settled = WindowPlacement.Settled(new RectD(300, 0, 2000, 1000), Visible, Visible);
        Assert.AreEqual(0, settled.X, 1e-9);
        Assert.AreEqual(Visible.Y + Visible.Height, settled.Y + settled.Height, 1e-9);
        // 大小对得上的不动
        Assert.AreEqual(left, WindowPlacement.Settled(left, left, Visible));
        Assert.IsTrue(WindowPlacement.SizeMatches(new RectD(0, 0, 720, 800), new RectD(9, 9, 721, 799)));
        Assert.IsFalse(WindowPlacement.SizeMatches(new RectD(0, 0, 720, 800), new RectD(0, 0, 722, 800)));
    }

    /// <summary>Windows 自己的：盖满整块屏、没有标题栏、不是最大化的才算全屏（任务栏自动隐藏时最大化的也盖满整块屏）。</summary>
    [TestMethod]
    public void FullScreenWindowsAreLeftAlone()
    {
        var screen = new RectD(0, 0, 1920, 1080);
        Assert.IsTrue(WindowPlacement.IsFullScreen(screen, screen, maximized: false, hasCaption: false));
        Assert.IsTrue(WindowPlacement.IsFullScreen(new RectD(-1, -1, 1922, 1082), screen, maximized: false, hasCaption: false));
        Assert.IsFalse(WindowPlacement.IsFullScreen(screen, screen, maximized: true, hasCaption: false));
        Assert.IsFalse(WindowPlacement.IsFullScreen(screen, screen, maximized: false, hasCaption: true));
        Assert.IsFalse(WindowPlacement.IsFullScreen(new RectD(0, 0, 1920, 1040), screen, maximized: false, hasCaption: false));
    }

    /// <summary>还原的记账：没动过接着用最早那一次之前的、手动挪过重记、还原成了才忘掉、程序退了扔掉、最多 64 扇。</summary>
    [TestMethod]
    public void RestoreBookkeeping()
    {
        var restores = new WindowRestores<int>();
        var original = new WindowFrame(new RectD(100, 100, 600, 400));
        var left = new WindowFrame(new RectD(0, 25, 720, 800));
        var right = new WindowFrame(new RectD(720, 25, 720, 800));
        // 第一次摆：之前的就是现在的
        Assert.AreEqual(original, restores.Before(1, original));
        restores.Record(1, 10, original, left, left.Rect);
        // 没动过再摆：接着用最早那一次之前的
        Assert.AreEqual(original, restores.Before(1, left));
        restores.Record(1, 10, original, right, right.Rect);
        Assert.AreEqual(1, restores.Entries.Count);
        // 手动挪过：从现在重记
        var dragged = new WindowFrame(new RectD(300, 300, 720, 800));
        Assert.AreEqual(dragged, restores.Before(1, dragged));
        // 框一样、但自己最大化了：也算动过（Windows 自己的：最大化是单独一种状态）
        var zoomed = right with { Restored = original.Rect };
        Assert.IsTrue(zoomed.Maximized);
        Assert.AreEqual(zoomed, restores.Before(1, zoomed));
        // 大小写不写：一样大不写；上次要的也是这么大、只少给 1 点的不写；要的换了（哪怕只差 1 点）、差得多的照写（期望值照 mac）
        var shorter = new WindowFrame(new RectD(0, 25, 720, 799));
        restores.Record(1, 10, original, shorter, left.Rect);
        Assert.IsFalse(restores.NeedsResize(1, left, right.Rect));
        Assert.IsFalse(restores.NeedsResize(1, shorter, right.Rect));
        Assert.IsTrue(restores.NeedsResize(1, shorter, new RectD(720, 25, 721, 800)));
        Assert.IsTrue(restores.NeedsResize(2, shorter, right.Rect));
        var refused = new WindowFrame(new RectD(0, 25, 900, 800));
        restores.Record(1, 10, original, refused, left.Rect);
        Assert.IsTrue(restores.NeedsResize(1, refused, right.Rect));
        // 只问不忘（没写成时能再按一次），成了才忘
        Assert.AreEqual(original, restores.Saved(1));
        Assert.AreEqual(original, restores.Saved(1));
        restores.Forget(1);
        Assert.IsNull(restores.Saved(1));
        // 程序退了的扔掉，别的留着
        restores.Record(1, 10, original, left, left.Rect);
        restores.Record(2, 20, original, right, right.Rect);
        restores.Forget(entry => entry.Owner == 10);
        CollectionAssert.AreEqual(new[] { 2 }, restores.Entries.Select(entry => entry.Window).ToArray());
        // 上限：扔最早摆的；又摆一次的挪到最后
        restores.ForgetAll();
        for (var window = 0; window < WindowRestores<int>.Limit; window++)
        {
            restores.Record(window, 1, original, left, left.Rect);
        }

        restores.Record(0, 1, original, right, right.Rect);
        restores.Record(1000, 1, original, right, right.Rect);
        Assert.AreEqual(WindowRestores<int>.Limit, restores.Entries.Count);
        Assert.AreEqual(2, restores.Entries[0].Window);
        Assert.AreEqual(1000, restores.Entries[^1].Window);
        Assert.IsTrue(restores.Entries.Any(entry => entry.Window == 0));
        Assert.IsFalse(restores.Entries.Any(entry => entry.Window == 1));
    }

    /// <summary>
    /// 十九个动作：默认键两两不同、都能当全局快捷键用、都带 Ctrl+Alt（别的动作的默认键都是单 Alt，撞不上）；只有几乎最大化不设；
    /// 让给放大镜和 AltGr 的是修饰键恰好 Ctrl+Alt 的十六个，换屏那两个（多一个 Shift）照常。
    /// </summary>
    [TestMethod]
    public void ActionsAndDefaultKeys()
    {
        Assert.AreEqual(19, WindowLayoutActions.All.Count);
        Assert.AreEqual(19, WindowLayoutActions.Ids.Distinct().Count());
        Assert.IsTrue(WindowLayoutActions.All.All(item => L10n.Has(item.Title)), "动作名要有英文");
        CollectionAssert.AreEqual(new[] { WindowLayoutActions.AlmostMaximize },
            WindowLayoutActions.All.Where(item => item.VirtualKey == 0).Select(item => item.Action).ToArray());
        var keys = WindowLayoutActions.All.Where(item => item.VirtualKey != 0).ToList();
        Assert.AreEqual(18, keys.Select(item => (item.Modifiers, item.VirtualKey)).Distinct().Count(), "默认键有重复");
        foreach (var item in keys)
        {
            var validation = HotKeyRules.Validate(item.VirtualKey, item.Modifiers);
            Assert.IsTrue(validation.Ok, $"{item.Action} {validation.Reason}");
            Assert.AreEqual(HotKeyModifiers.Control | HotKeyModifiers.Alt, item.Modifiers & ~HotKeyModifiers.Shift, item.Action);
        }

        static string Shown(string action)
            => WindowLayoutActions.Find(action) is { } item ? HotKeyRules.Display(item.VirtualKey, item.Modifiers) : string.Empty;
        Assert.AreEqual("Ctrl+Alt+←", Shown(WindowLayoutActions.LeftHalf));
        Assert.AreEqual("Ctrl+Alt+Enter", Shown(WindowLayoutActions.Maximize));
        Assert.AreEqual("Ctrl+Alt+Backspace", Shown(WindowLayoutActions.Restore));
        Assert.AreEqual("Ctrl+Alt+Shift+→", Shown(WindowLayoutActions.NextDisplay));
        Assert.AreEqual("Ctrl+Alt+Left", HotKeyRules.Format(HotKeyRules.VkLeft, HotKeyModifiers.Control | HotKeyModifiers.Alt), "存的、导出的写法不变");
        Assert.AreEqual(16, keys.Count(item => WindowLayoutActions.YieldsCtrlAlt(item.Modifiers)));
        Assert.IsFalse(WindowLayoutActions.YieldsCtrlAlt(HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift));
        Assert.IsTrue(WindowLayoutActions.Contains("layoutCenter"));
        Assert.IsFalse(WindowLayoutActions.Contains("clipboard"));
    }

    /// <summary>
    /// 别处都认得这十九个（照 mac actionsAndDefaultKeys、launcherFindsLayoutActions）：主界面不摆格子，快捷键页一节、托盘一行子菜单，先后一样；
    /// 启动器打这几个词找得到，打「窗口」只算词首对上、不压在别的结果上面。
    /// </summary>
    [TestMethod]
    public void EverySurfaceKnowsTheActions()
    {
        var ids = WindowLayoutActions.Ids.ToArray();
        Assert.IsTrue(HomeLayout.Unlisted.IsSupersetOf(ids));
        var sections = ActionSections.Visible(WindowLayoutActions.Contains, action => WindowLayoutActions.Contains(action) ? "窗口布局" : null);
        Assert.AreEqual(1, sections.Count);
        CollectionAssert.AreEqual(ids, sections[0].Actions.ToArray());
        var menu = TrayMenuLayout.Entries(new TrayMenuState(sections)).Single(entry => entry.Kind == TrayEntryKind.Submenu);
        CollectionAssert.AreEqual(ids, menu.Actions!.ToArray());

        static double Found(string query, string action)
        {
            var layout = WindowLayoutActions.Find(action)!;
            var (title, names, initials) = LauncherMatch.Localized(layout.Title, new[] { layout.English, layout.Aliases });
            return LauncherMatch.Score(query, new LauncherItem { Title = title, Names = names, Initials = initials });
        }

        Assert.IsTrue(Found("左半", WindowLayoutActions.LeftHalf) > 0);
        Assert.IsTrue(Found("left half", WindowLayoutActions.LeftHalf) > 0);
        Assert.IsTrue(Found("最大化", WindowLayoutActions.Maximize) > 0);
        Assert.IsTrue(Found("maximize", WindowLayoutActions.Maximize) > 0);
        Assert.IsTrue(Found("居中", WindowLayoutActions.Center) > 0);
        Assert.AreEqual(60, Found("窗口", WindowLayoutActions.LeftHalf));
        Assert.AreEqual(60, Found("放大", WindowLayoutActions.Maximize));
    }

    /// <summary>十九个动作的符号两两不同（期望照 mac hotKeySymbols）；画的那些解析得了、都在 24 格里。</summary>
    [TestMethod]
    public void GlyphsAreDistinct()
    {
        var glyphs = WindowLayoutActions.Ids.Select(WindowLayoutGlyphs.For).Append(WindowLayoutGlyphs.Plugin).ToList();
        Assert.AreEqual(20, glyphs.Distinct().Count());
        foreach (var glyph in glyphs.Where(glyph => glyph.StartsWith("F1 ", StringComparison.Ordinal)))
        {
            var parsed = PathData.Parse(glyph);
            Assert.IsTrue(parsed.NonZero);
            foreach (var figure in parsed.Figures)
            {
                Assert.IsTrue(figure.Closed);
                Assert.IsTrue(figure.StartX is >= 0 and <= 24 && figure.StartY is >= 0 and <= 24, glyph);
                Assert.IsTrue(figure.Segments.All(segment => segment.X1 is >= 0 and <= 24 && segment.Y1 is >= 0 and <= 24 &&
                    segment.X2 is >= 0 and <= 24 && segment.Y2 is >= 0 and <= 24), glyph);
            }
        }
    }

    [TestMethod]
    public void OtherWindowManagers()
    {
        Assert.IsTrue(WindowLayoutActions.OtherManagerRunning(new[] { "explorer", "AquaSnap" }));
        Assert.IsTrue(WindowLayoutActions.OtherManagerRunning(new[] { "DISPLAYFUSION" }), "不分大小写");
        Assert.IsFalse(WindowLayoutActions.OtherManagerRunning(new[] { "explorer", "PowerToys.FancyZones" }), "它的键都带 Win，撞不上");
    }

    /// <summary>录快捷键查重：没添加的插件还带着默认键的不算（看不见也清不掉，添加时默认键让给这里录的）；改过的、添加着的、不是插件的照算。</summary>
    [TestMethod]
    public void AbsentPluginDefaultsDoNotBlockRecording()
    {
        Assert.IsFalse(HotKeyConflicts.Counts(isPlugin: true, added: false, isDefault: true));
        Assert.IsTrue(HotKeyConflicts.Counts(isPlugin: true, added: false, isDefault: false));
        Assert.IsTrue(HotKeyConflicts.Counts(isPlugin: true, added: true, isDefault: true));
        Assert.IsTrue(HotKeyConflicts.Counts(isPlugin: false, added: false, isDefault: true), "关着的功能照旧算：重新打开时别抢同一个组合");
    }

    /// <summary>插件的默认键让给别的动作、启动器命令已经设了的同一个组合（那时这个动作当没设）；自己改过的、别人没占的照用。</summary>
    [TestMethod]
    public void DefaultKeysYieldToKeysSetElsewhere()
    {
        var center = new HotKeyChord('C', HotKeyModifiers.Control | HotKeyModifiers.Alt);
        var other = new HotKeyChord('K', HotKeyModifiers.Control | HotKeyModifiers.Alt);
        Assert.IsTrue(HotKeyConflicts.DefaultYields(center, center, new[] { center }));
        Assert.IsFalse(HotKeyConflicts.DefaultYields(center, center, new[] { other }));
        Assert.IsFalse(HotKeyConflicts.DefaultYields(other, center, new[] { other }), "自己改过的不让");
        Assert.IsFalse(HotKeyConflicts.DefaultYields(default, default, new[] { default(HotKeyChord) }), "没设键的不算");
    }
}
