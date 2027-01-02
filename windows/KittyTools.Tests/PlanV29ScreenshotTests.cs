// PLAN-v29 第 6 批（截图其余 S2–S8）：工具栏放到选区旁边、拖开（照 mac c507bb96 ShotChromeTests.toolbarPlacementBesideTallSelection /
// draggedToolbarClampsAndPicksTraySide，mac 原点左下换成左上：top = 800 − macY − 高）、托盘夹在哪一侧、录制 HUD 同一档、H 键；
// 截图历史底下那一行（mac a42b9b3e clearsWholeHistory）；存成 JPG / 按 100% 存（mac 10921d2b）；钉图的滚轮（mac 8ce1d977，换成 Alt / 触控板）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV29ScreenshotTests
{
    private static (double X, double Y, ToolbarSide Side) Place(RectD selection, bool alignRight = true, double tray = 40)
        => SelectionChrome.Toolbar(selection, 700, 40, tray, 1600, 800, alignRight);

    [TestMethod]
    public void ToolbarGoesBesideTallSelection()
    {
        // 左半屏的窗口：右边空 800，放右边、和选区底边对齐（不低过屏幕底 10）
        Assert.AreEqual((810.0, 750.0, ToolbarSide.Beside), Place(new RectD(0, 0, 800, 800)));
        // 右半屏：右边没地方，放左边
        Assert.AreEqual((90.0, 750.0, ToolbarSide.Beside), Place(new RectD(800, 0, 800, 800)));
        // 居中：先试空得多的那边（左边 760、右边 280 → 左边）
        Assert.AreEqual((50.0, 750.0, ToolbarSide.Beside), Place(new RectD(760, 0, 560, 800), alignRight: false));
        // 靠右时右边放得下就放右边，即使左边更空
        Assert.AreEqual((890.0, 750.0, ToolbarSide.Beside), Place(new RectD(760, 0, 120, 800)));
        // 选区没到屏幕底：和选区底边对齐；小数点的选区落在整 DIP 上
        Assert.AreEqual((710.0, 700.0, ToolbarSide.Beside), Place(new RectD(100.4, 0, 600, 739.7)));
        // 旁边差一点放不下（要栏宽 + 两边各 10）：照旧进选区底部
        Assert.AreEqual((171.0, 750.0, ToolbarSide.Inside), Place(new RectD(0, 0, 881, 800)));
        Assert.AreEqual((890.0, 750.0, ToolbarSide.Beside), Place(new RectD(0, 0, 880, 800)));
        // 整屏：照旧进选区
        Assert.AreEqual((890.0, 750.0, ToolbarSide.Inside), Place(new RectD(0, 0, 1600, 800)));
        // 录制条（没有托盘）同一个摆法
        Assert.AreEqual(810, Place(new RectD(0, 0, 800, 800), tray: 0).X);
        // 选区下方放得下时不变
        Assert.AreEqual(ToolbarSide.Below, Place(new RectD(0, 200, 800, 400)).Side);
    }

    [TestMethod]
    public void DraggedToolbarClampsAndPicksTraySide()
    {
        var selection = new RectD(0, 0, 1200, 800);
        // 取整；栏的中线（480）在选区中线（400）下面：托盘往下叠
        Assert.AreEqual((121.0, 460.0, ToolbarSide.Below), SelectionChrome.DraggedToolbar(120.6, 459.8, 700, 40, selection, 1200, 800));
        Assert.AreEqual(ToolbarSide.Above, SelectionChrome.DraggedToolbar(120, 260, 700, 40, selection, 1200, 800).Side);
        // 拖出屏幕：夹回屏内 10
        var out1 = SelectionChrome.DraggedToolbar(900, 810, 700, 40, selection, 1200, 800);
        Assert.AreEqual((490.0, 750.0), (out1.X, out1.Y));
        var corner = SelectionChrome.DraggedToolbar(-40, -140, 700, 40, selection, 1200, 800);
        Assert.AreEqual((10.0, 10.0), (corner.X, corner.Y));
    }

    [TestMethod]
    public void TrayStaysOnTheToolbarSide()
    {
        // 栏在选区右边：托盘夹在选区右边到屏幕边，离两边各 10；在左边同理
        Assert.AreEqual((810.0, 1590.0), SelectionChrome.TrayLane(new RectD(810, 750, 700, 40), new RectD(0, 0, 800, 800), 300, 1600));
        Assert.AreEqual((10.0, 790.0), SelectionChrome.TrayLane(new RectD(90, 750, 700, 40), new RectD(800, 0, 800, 800), 300, 1600));
        // 栏在选区里：托盘也夹在选区里、离左右两边 8（PLAN-v50，mac placeBars；原来夹在屏内、压着能拖的边）
        Assert.AreEqual((8.0, 1592.0), SelectionChrome.TrayLane(new RectD(890, 750, 700, 40), new RectD(0, 0, 1600, 800), 300, 1600));
        // 那一块放不下托盘、栏在选区下面：夹在屏内
        Assert.IsNull(SelectionChrome.TrayLane(new RectD(810, 750, 700, 40), new RectD(0, 0, 800, 800), 900, 1600));
        Assert.IsNull(SelectionChrome.TrayLane(new RectD(90, 750, 200, 40), new RectD(80, 0, 310, 800), 300, 1600));
        Assert.IsNull(SelectionChrome.TrayLane(new RectD(0, 610, 700, 40), new RectD(0, 200, 800, 400), 300, 1600));
    }

    [TestMethod]
    public void RecordHudGoesBesideTallRegion()
    {
        // 上下占满、右边放得下（条宽 300 + 两边各 8）：放右边，底边对齐（不低过工作区底 8）
        var right = HudPlacement.Compute(0, 0, 960, 1080, 0, 0, 1920, 1080, 1.0, widthDip: 300, alignRight: true);
        Assert.AreEqual(new HudPlacement.Rect(968, 1026, 300, 46), right);
        // 右边没地方：放左边
        var left = HudPlacement.Compute(960, 0, 1920, 1080, 0, 0, 1920, 1080, 1.0, widthDip: 300, alignRight: true);
        Assert.AreEqual(652, left.X);
        // 150%：间距 12、高 69，都按物理像素
        var scaled = HudPlacement.Compute(0, 0, 960, 1080, 0, 0, 1920, 1080, 1.5, widthDip: 300, alignRight: true);
        Assert.AreEqual(new HudPlacement.Rect(972, 999, 450, 69), scaled);
        // 整屏：照旧贴在选区里面
        Assert.AreEqual(1080 - 46 - 8, HudPlacement.Compute(0, 0, 1920, 1080, 0, 0, 1920, 1080, 1.0).Y);
    }

    [TestMethod]
    public void HideBarsKeyIsLastAndDefaultsToH()
    {
        // 后来加的局部放大（M，PLAN-v76-shot）又排在它后面
        Assert.AreEqual("hideBars", ShotKeys.All[^2].Id);
        Assert.AreEqual("H", ShotKeys.All[^2].Default.Display);
        Assert.AreEqual(("hideBars", false), ShotKeys.Matching('H', HotKeyModifiers.None, null));
        // 以前把别的键改成 H 的：H 照旧归它（按表的顺序先认前面的），藏工具栏要另设；设置页里再录 H 会说重复
        var stored = new Dictionary<string, string> { ["pin"] = "H" };
        Assert.AreEqual(("pin", false), ShotKeys.Matching('H', HotKeyModifiers.None, stored));
        Assert.AreEqual(
            "和截图里的「隐藏 / 显示工具栏」重复",
            ShotKeys.Problem(new ShotKeyBinding('H', HotKeyModifiers.None), "pin", null, Array.Empty<(string, ShotKeyBinding)>()));
    }

    [TestMethod]
    public void HistoryCountLine()
    {
        Assert.AreEqual("共 2 条 · 保留 30 天", ShotHistoryRules.CountLine(2, 30));
        Assert.AreEqual("共 2 条 · 一直留着", ShotHistoryRules.CountLine(2, 0));
    }

    [TestMethod]
    public void FileFormatScalesAndFlattens()
    {
        var plain = new ShotFileFormat(false, false);
        Assert.IsFalse(plain.Changes(2));
        Assert.AreEqual(".png", plain.Extension);
        Assert.AreEqual(string.Empty, plain.Folder);

        var oneX = new ShotFileFormat(false, true);
        Assert.IsTrue(oneX.Changes(1.5));
        Assert.IsFalse(oneX.Changes(1), "100% 的屏不用重编");
        Assert.AreEqual((200, 133), oneX.Size(300, 200, 1.5));
        Assert.AreEqual((2000, 1333), oneX.Size(3000, 2000, 1.5));
        Assert.AreEqual((150, 100), oneX.Size(300, 200, 2));
        Assert.AreEqual((300, 200), oneX.Size(300, 200, 1));
        Assert.AreEqual((300, 200), plain.Size(300, 200, 1.5));

        var jpeg = new ShotFileFormat(true, true);
        Assert.IsTrue(jpeg.Changes(1));
        Assert.AreEqual(".jpg", jpeg.Extension);
        Assert.AreEqual("JPG 图片", jpeg.TypeTitle);
        Assert.AreEqual(oneX, jpeg.ForClipboard, "拷贝成图像只跟 100%，照旧 PNG");
        Assert.AreEqual("jpg-1x", jpeg.Folder);

        // 预乘的 BGRA 铺白：全透明 → 白，半透明的红 → 粉，不透明的不动
        var pixels = new byte[] { 0, 0, 0, 0, 0, 0, 128, 128, 10, 20, 30, 255 };
        ShotFileFormat.FlattenOnWhite(pixels);
        CollectionAssert.AreEqual(new byte[] { 255, 255, 255, 255, 127, 127, 255, 255, 10, 20, 30, 255 }, pixels);
    }

    [TestMethod]
    public void PinWheelSplitsZoomAndOpacity()
    {
        var up = PinWheel.Use(120, alt: false, control: false, touchpad: false);
        Assert.AreEqual(PinWheelUse.Zoom, up.Use);
        // PLAN-v42 对齐 mac：一格 ×e^0.08 ≈ 1.083
        Assert.AreEqual(Math.Exp(0.08), up.Value, 1e-9);
        Assert.AreEqual(Math.Exp(-0.08), PinWheel.Use(-120, alt: false, control: false, touchpad: false).Value, 1e-9);
        // 捏合的小增量按比例
        Assert.AreEqual(Math.Exp(0.008), PinWheel.Use(12, alt: false, control: true, touchpad: true).Value, 1e-9);
        // 触控板两指滑（没按 Ctrl）不缩放
        Assert.AreEqual(PinWheelUse.None, PinWheel.Use(120, alt: false, control: false, touchpad: true).Use);
        // Alt：一格 5%（PLAN-v42 对齐 mac），触控板也算
        var lighter = PinWheel.Use(120, alt: true, control: false, touchpad: false);
        Assert.AreEqual(PinWheelUse.Opacity, lighter.Use);
        Assert.AreEqual(0.05, lighter.Value, 1e-9);
        Assert.AreEqual(PinWheelUse.Opacity, PinWheel.Use(-30, alt: true, control: false, touchpad: true).Use);
        Assert.AreEqual(PinWheelUse.None, PinWheel.Use(0, alt: true, control: false, touchpad: false).Use);

        // 夹在 10%–100%、不取整（复查 B6，照 mac：触控板一下不到 1% 的也照加）
        var opacity = 1.0;
        for (var step = 0; step < 30; step++)
        {
            opacity = PinWheel.Opacity(opacity, -PinWheel.OpacityStep);
        }

        Assert.AreEqual(0.1, opacity, 1e-9);
        Assert.AreEqual(1.0, PinWheel.Opacity(0.95, 0.1), 1e-9);
        Assert.AreEqual(0.4, PinWheel.Opacity(0.5, -0.1), 1e-9);
        Assert.AreEqual(0.529, PinWheel.Opacity(0.5, 0.029), 1e-9);
        // Alt + 触控板一下 12（0.5%）：十下攒成 5%，不被取整吞掉
        var small = 0.5;
        for (var step = 0; step < 10; step++)
        {
            small = PinWheel.Opacity(small, PinWheel.Use(12, alt: true, control: false, touchpad: true).Value);
        }

        Assert.AreEqual(0.55, small, 1e-9);
    }
}
