// PLAN-v9 第 5e 批：选区旁的工具栏、尺寸胶囊放哪，Ctrl / Alt + 方向键推收边，尺寸胶囊输宽高（照 mac RegionSelectorTests 的
// pushed / sized，mac 原点左下、这里原点左上）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SelectionChromeTests
{
    private static readonly RectD Screen = new(0, 0, 1920, 1080);

    /// <summary>工具栏从哪一点长出来（期望值照 mac ShotChromeTests.toolbarPlacementAlignsRight / BesideTallSelection，栏宽 700）。</summary>
    [TestMethod]
    public void ToolbarGrowsFromTheCornerItHangsOn()
    {
        static double Anchor(RectD selection, double screenWidth, bool alignRight = true)
        {
            var (x, _, side) = SelectionChrome.Toolbar(selection, 700, 40, 40, screenWidth, 800, alignRight);
            return SelectionChrome.ToolbarAnchor(x, 700, selection, side, alignRight) * 700;
        }

        // 栏的右头 = 选区右下角
        Assert.AreEqual(700, Anchor(new RectD(600, 300, 400, 300), 1200), 0.01);
        // 栏被屏幕左边顶住：对着选区右下角
        Assert.AreEqual(390, Anchor(new RectD(100, 300, 300, 300), 1200), 0.01);
        // 贴着屏幕右边、整屏（栏放进选区）：不出栏
        Assert.AreEqual(700, Anchor(new RectD(900, 300, 300, 300), 1200), 0.01);
        Assert.AreEqual(700, Anchor(new RectD(0, 0, 1200, 800), 1200), 0.01);
        // 居中：中点
        Assert.AreEqual(350, Anchor(new RectD(600, 300, 400, 300), 1200, alignRight: false), 0.01);
        // 在选区旁边：挨着选区的那一头
        Assert.AreEqual(0, Anchor(new RectD(0, 0, 800, 800), 1600), 0.01);
        Assert.AreEqual(700, Anchor(new RectD(800, 0, 800, 800), 1600), 0.01);
    }

    [TestMethod]
    public void ToolbarSitsBelowCenteredThenAboveThenInside()
    {
        // 下方 10、水平居中
        var below = SelectionChrome.Toolbar(new RectD(500, 200, 400, 300), 600, 40, 40, 1920, 1080);
        Assert.AreEqual((400.0, 510.0, ToolbarSide.Below), below);
        // 下方连托盘放不下 → 上方
        var above = SelectionChrome.Toolbar(new RectD(500, 600, 400, 420), 600, 40, 40, 1920, 1080);
        Assert.AreEqual((400.0, 550.0, ToolbarSide.Above), above);
        // 上下都放不下 → 选区底部里面
        var inside = SelectionChrome.Toolbar(new RectD(0, 30, 1920, 1040), 600, 40, 40, 1920, 1080);
        Assert.AreEqual((660.0, 1020.0, ToolbarSide.Inside), inside);
        // 靠屏幕左边：夹在屏内 10
        Assert.AreEqual(10, SelectionChrome.Toolbar(new RectD(0, 100, 100, 100), 600, 40, 0, 1920, 1080).X);
        // 没有托盘时下方刚好放得下
        Assert.AreEqual(ToolbarSide.Below, SelectionChrome.Toolbar(new RectD(0, 0, 100, 1020), 300, 40, 0, 1920, 1080).Side);
        Assert.AreEqual(ToolbarSide.Above, SelectionChrome.Toolbar(new RectD(0, 100, 100, 920), 300, 40, 40, 1920, 1080).Side);
    }

    /// <summary>长图标注窗口里图摆在哪（PLAN-v50，期望值照 mac AnnotateOverlayTests.imageBoxFitsTheScreen）：可见区 1600 × 1000。</summary>
    [TestMethod]
    public void ImageBoxFitsTheScreen()
    {
        var visible = new RectD(0, 0, 1600, 1000);
        var big = SelectionChrome.ImageBox(4000, 3000, visible);
        Assert.IsTrue(big.Width <= 1600 * 0.84 + 1 && big.Height <= 1000 * 0.78 + 1);
        Assert.AreEqual(4.0 / 3, big.Width / big.Height, 0.01);
        Assert.AreEqual(800.0, big.MidX, 1);
        // 小图不放大；居中往上 28
        Assert.AreEqual(new RectD(650, 372, 300, 200), SelectionChrome.ImageBox(300, 200, visible));
        // 特别小的图：框也有 240 × 160
        Assert.AreEqual(new RectD(680, 392, 240, 160), SelectionChrome.ImageBox(20, 20, visible));
        // 很长的长图：高按框封顶（里面滚），宽照原大——和 mac 不一样，mac 缩成 240 宽
        Assert.AreEqual(new RectD(500, 82, 600, 780), SelectionChrome.ImageBox(600, 15000, visible));
        // 任务栏在左边、上边：跟着可见区走
        Assert.AreEqual(new RectD(698, 392, 300, 200), SelectionChrome.ImageBox(300, 200, new RectD(96, 40, 1504, 960)));
    }

    /// <summary>
    /// 尺寸胶囊放哪（PLAN-v50，期望值照 mac ShotChromeTests.sizeFieldOrigin：屏 1200 × 800、胶囊 150 × 26）。表里的数是 mac 的（原点左下），
    /// Box / 比较时换成 Windows 的左上原点。
    /// </summary>
    [TestMethod]
    public void SizeCapsuleStaysOnTheLeftLine()
    {
        static RectD Box(double x, double y, double width, double height) => new(x, 800 - y - height, width, height);
        static (double X, double Y, bool Interactive) Place(RectD selection, bool card, params RectD[] avoid)
            => SelectionChrome.SizeCapsule(selection, 150, 26, 1200, 800, avoid, sidesFirst: card);

        var middle = Box(300, 300, 400, 200);
        var cases = new (string Name, RectD Selection, bool Card, RectD[] Avoid, double X, double Y)[]
        {
            ("左上角外 8", middle, false, [], 300, 508),
            ("取整到整点", Box(300.4, 300.6, 400, 200), false, [], 300, 509),
            ("比胶囊小的选区", Box(500, 400, 20, 20), false, [], 500, 428),
            ("贴着屏幕左边", Box(0, 300, 400, 200), false, [], 0, 508),
            ("贴着屏幕右边：夹在屏内", Box(1150, 300, 50, 200), false, [], 1050, 508),
            ("贴着屏幕顶：左下角外", Box(300, 700, 400, 100), false, [], 300, 666),
            ("贴顶、下面是工具栏：进选区", Box(300, 700, 400, 100), false, [Box(250, 646, 450, 44)], 308, 766),
            ("贴底、上面是工具栏：进选区", Box(300, 0, 400, 100), false, [Box(200, 110, 500, 44)], 308, 66),
            ("上面是顶部提示：左下角外", Box(300, 650, 400, 100), false, [Box(200, 750, 800, 28)], 300, 616),
            ("离工具栏 4，不够 6", middle, false, [Box(454, 500, 200, 44)], 300, 266),
            ("离工具栏 7", middle, false, [Box(457, 500, 200, 44)], 300, 508),
            ("整屏", Box(0, 0, 1200, 800), false, [], 8, 766),
            ("上下贴边", Box(300, 0, 400, 800), false, [], 308, 766),
            ("又高又窄：左侧外", Box(500, 0, 100, 800), false, [], 342, 774),
            ("又高又窄、贴着左边：右侧外", Box(0, 0, 100, 800), false, [], 108, 774),
            ("贴顶又矮、下面是工具栏：左侧外", Box(500, 776, 60, 24), false, [Box(300, 722, 450, 44)], 342, 774),
            ("挂着译文卡片：先放两侧", middle, true, [Box(300, 510, 400, 120), Box(0, 246, 700, 44)], 142, 474),
            ("没有卡片：进选区", middle, false, [Box(300, 510, 400, 120), Box(0, 246, 700, 44)], 308, 466),
            ("挂着卡片、两侧没地方：进选区", Box(0, 300, 1200, 200), true, [Box(0, 510, 420, 120), Box(0, 246, 1200, 44)], 8, 466),
        };
        foreach (var (name, selection, card, avoid, x, y) in cases)
        {
            Assert.AreEqual((x, 800 - y - 26, true), Place(selection, card, avoid), name);
        }

        // 哪儿都挡着：放进选区左上角、只读
        Assert.AreEqual((8.0, 8.0, false), Place(Box(0, 0, 1200, 800), false, Box(0, 0, 1200, 800)));
    }

    // PLAN-v50：截图里的 HUD 菜单（mac HUDMenu.present）：屏 1000 × 800，菜单 150 × 64，锚点 44 × 32
    [TestMethod]
    public void MenuHangsUnderItsButton()
    {
        (double, double, bool) Place(double x, double y) => SelectionChrome.Menu(new RectD(x, y, 44, 32), 150, 64, 1000, 800);

        Assert.AreEqual((300.0, 538.0, true), Place(300, 500));
        // 下面正好剩 6 还算放得下，再少一点就翻到按钮上面
        Assert.AreEqual((300.0, 730.0, true), Place(300, 692));
        Assert.AreEqual((300.0, 623.0, false), Place(300, 693));
        // 靠着屏幕两边：夹在屏内 6
        Assert.AreEqual((844.0, 538.0, true), Place(900, 500));
        Assert.AreEqual((6.0, 538.0, true), Place(0, 500));
    }

    // PLAN-v50：改截图时的键的小胶囊（mac showRebindTip）：屏 1000 × 800，胶囊 200 × 32，选区中线 350
    [TestMethod]
    public void KeyTipHangsBesideTheToolbar()
    {
        (double, double) Place(RectD bar, RectD? tray = null, double button = 400) => SelectionChrome.KeyTip(
            new RectD(button, bar.Y + 4, 32, 32), bar, tray, 350, 200, 32, 1000, 800);

        // 栏在选区下面：挂在栏下面 8；样式托盘露着再往下让；下面放不下换到上面
        Assert.AreEqual((316.0, 558.0), Place(new RectD(300, 510, 400, 40)));
        Assert.AreEqual((316.0, 598.0), Place(new RectD(300, 510, 400, 40), new RectD(400, 556, 200, 34)));
        Assert.AreEqual((316.0, 710.0), Place(new RectD(300, 750, 400, 40)));
        // 栏在选区上面：挂在栏上面 8，放不下换到下面
        Assert.AreEqual((316.0, 20.0), Place(new RectD(300, 60, 400, 40)));
        Assert.AreEqual((316.0, 78.0), Place(new RectD(300, 30, 400, 40)));
        // 横着夹在屏内 8
        Assert.AreEqual((8.0, 558.0), Place(new RectD(0, 510, 400, 40), button: 4));
    }

    [TestMethod]
    public void PushAndPullEdgesKeepAMinimumAndStayOnScreen()
    {
        var rect = new RectD(100, 100, 200, 100);
        Assert.AreEqual(new RectD(90, 100, 210, 100), SelectionChrome.Pushed(rect, SelectionHandle.Left, 10, Screen, 8));
        Assert.AreEqual(new RectD(100, 100, 201, 100), SelectionChrome.Pushed(rect, SelectionHandle.Right, 1, Screen, 8));
        Assert.AreEqual(new RectD(100, 99, 200, 101), SelectionChrome.Pushed(rect, SelectionHandle.Top, 1, Screen, 8));
        Assert.AreEqual(new RectD(100, 100, 200, 90), SelectionChrome.Pushed(rect, SelectionHandle.Bottom, -10, Screen, 8));
        // 收到不小于 8
        Assert.AreEqual(8, SelectionChrome.Pushed(rect, SelectionHandle.Left, -500, Screen, 8).Width);
        // 本来就比 8 小的不再收
        var thin = new RectD(100, 100, 5, 100);
        Assert.AreEqual(5, SelectionChrome.Pushed(thin, SelectionHandle.Right, -1, Screen, 8).Width);
        // 推不出屏
        Assert.AreEqual(0, SelectionChrome.Pushed(new RectD(5, 5, 10, 10), SelectionHandle.Left, 10, Screen, 8).X);
        Assert.AreEqual(1080, SelectionChrome.Pushed(new RectD(5, 1070, 10, 5), SelectionHandle.Bottom, 10, Screen, 8).Bottom);
        // 角不认
        Assert.AreEqual(rect, SelectionChrome.Pushed(rect, SelectionHandle.TopLeft, 10, Screen, 8));
    }

    [TestMethod]
    public void SizedKeepsTheTopLeftPixelAndClamps()
    {
        Assert.AreEqual(new RectD(100, 50, 640, 480), SelectionChrome.Sized(new RectD(100.6, 50.2, 10, 10), 640, 480, Screen));
        Assert.AreEqual(new RectD(1800, 1000, 120, 80), SelectionChrome.Sized(new RectD(1800, 1000, 10, 10), 4000, 4000, Screen));
        Assert.AreEqual(new RectD(0, 0, 1, 1), SelectionChrome.Sized(new RectD(0, 0, 10, 10), 0, -5, Screen));
    }

    [TestMethod]
    public void ApplyingARatioKeepsTheTopEdgeAndCenter()
    {
        // 宽不变、高按比例，顶边和水平中心不动
        Assert.AreEqual(new RectD(100, 100, 400, 225), RegionMath.ApplyingRatio(16.0 / 9, new RectD(100, 100, 400, 300), Screen));
        // 下面放不下：按剩下的高反推宽，变窄、居中
        var squeezed = RegionMath.ApplyingRatio(1, new RectD(100, 980, 400, 50), Screen);
        Assert.AreEqual(new RectD(250, 980, 100, 100), squeezed);
    }

    [TestMethod]
    public void RatioTitles()
    {
        Assert.AreEqual("自由", SelectionChrome.RatioTitle(null));
        Assert.AreEqual("16:9", SelectionChrome.RatioTitle(16.0 / 9));
        Assert.AreEqual("自由", SelectionChrome.RatioTitle(2.5));
        Assert.AreEqual(6, SelectionChrome.Ratios.Length);
    }

    /// <summary>mac keepingColorsDropsTheShade：待选 0.18、有洞 0.45，保持原色时不压。</summary>
    [TestMethod]
    public void ShadeIsLightUntilThereIsAHole()
    {
        Assert.AreEqual(0.18, SelectionChrome.ShadeAlpha(hasHole: false, keepsColors: false));
        Assert.AreEqual(0.45, SelectionChrome.ShadeAlpha(hasHole: true, keepsColors: false));
        Assert.AreEqual(0, SelectionChrome.ShadeAlpha(hasHole: false, keepsColors: true));
        Assert.AreEqual(0, SelectionChrome.ShadeAlpha(hasHole: true, keepsColors: true));
    }

    /// <summary>顶部提示折行（期望值照 mac SelectionInteractionTests）：一段不拆、放不下才折、折了各行差不多宽。</summary>
    [TestMethod]
    public void HintRowsBreakBetweenParts()
    {
        CollectionAssert.AreEqual(new[] { 3 }, SelectionChrome.HintRows(new double[] { 100, 100, 100 }, 20, 400));
        CollectionAssert.AreEqual(new[] { 2, 1 }, SelectionChrome.HintRows(new double[] { 100, 100, 100 }, 20, 300));
        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, SelectionChrome.HintRows(new double[] { 100, 100, 100 }, 20, 219));
        CollectionAssert.AreEqual(new[] { 1, 2 }, SelectionChrome.HintRows(new double[] { 500, 50, 50 }, 20, 300));
        Assert.AreEqual(0, SelectionChrome.HintRows(Array.Empty<double>(), 20, 300).Count);
        // 不把最后一段孤零零挂着：两行各三段，不是五段加一段
        CollectionAssert.AreEqual(new[] { 3, 3 }, SelectionChrome.HintRows(new double[] { 80, 80, 80, 80, 80, 60 }, 10, 470));
        Assert.AreEqual(1448, SelectionChrome.HintWidthLimit(1512, null));
        Assert.AreEqual(1366, SelectionChrome.HintWidthLimit(1512, 1430));
        Assert.AreEqual(240, SelectionChrome.HintWidthLimit(200, null));
    }

    // PLAN-v18 S7 S9：译文卡片放哪（mac SelectionInteractionTests cardPlacement 那几条，y 换成左上原点：屏 1000 × 800，卡片 400 × 80，托盘 6 + 34）
    [TestMethod]
    public void TranslationCardSitsOnTheOtherSideOfTheToolbar()
    {
        (double, double, bool) Place(RectD selection, RectD? toolbar, double width = 400)
            => SelectionChrome.TranslationCard(width, 80, selection, toolbar, 40, 1000, 800);

        var selection = new RectD(300, 400, 400, 100);
        Assert.AreEqual((300, 310, false), Place(selection, new RectD(300, 510, 400, 40)));
        Assert.AreEqual((300, 510, true), Place(selection, new RectD(300, 350, 400, 40)));
        // 选区贴着屏幕顶：上面放不下，挂到栏（和托盘）外面
        Assert.AreEqual((300, 196, true), Place(new RectD(300, 0, 400, 100), new RectD(300, 110, 400, 40)));
        // 上面、栏外面都放不下：放进选区左下角；栏在选区下面时托盘在栏下面，左下角压不到它
        Assert.AreEqual((108, 652, false), Place(new RectD(100, 90, 800, 650), new RectD(100, 750, 400, 40)));
        // 整屏：选区里左下角离边 8；栏在选区里靠下，压到了就挪到栏和托盘上面
        var screen = new RectD(0, 0, 1000, 800);
        Assert.AreEqual((10, 710, false), Place(screen, null));
        Assert.AreEqual((10, 624, false), Place(screen, new RectD(0, 750, 600, 40)));
        // 贴着屏幕右边的窄竖条：卡片比选区宽，夹回屏内（✕ 和拷贝在右上角，不能跑出屏幕）
        Assert.AreEqual((750, 707, false), Place(new RectD(850, 5, 150, 790), null, 240));
        // 截图翻译模式没有工具栏：先挂上面，上面放不下挂下面
        Assert.AreEqual((300, 510, true), Place(new RectD(300, 50, 400, 450), null));
    }

    [TestMethod]
    public void TranslationCardTitleAndHint()
    {
        Assert.AreEqual("译文", SelectionChrome.CardTitle(0));
        Assert.AreEqual("放不下的译文", SelectionChrome.CardTitle(1));
        Assert.AreEqual("放不下的 3 段译文", SelectionChrome.CardTitle(3));
        Assert.AreEqual("已替换为译文", SelectionChrome.TranslatedHint(0, drewAny: true));
        Assert.AreEqual("有 2 段放不下，译文放在卡片里", SelectionChrome.TranslatedHint(2, drewAny: true));
        Assert.AreEqual("选区太小，译文放在卡片里", SelectionChrome.TranslatedHint(1, drewAny: false));
    }
}
