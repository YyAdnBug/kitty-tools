// 截图页里就地翻译的小规则（PLAN-v64，Core OverlayPage）。期望值照 mac 0.12.1 的 ScreenshotOverlayTests / SelectionInteractionTests，
// 坐标换成 Windows 的（屏幕：物理像素、左上原点）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OverlayPageTests
{
    /// <summary>mac coversMapIntoTheCrop：视图 1000 × 800 点、图 2000 × 1600 像素、选区 (300, 200, 400, 300)，换成左上原点的像素。</summary>
    private static readonly RectD Selection = new(600, 600, 800, 600);

    [TestMethod]
    public void CoversMapIntoTheCrop()
    {
        Assert.AreEqual(new OverlayRect(100, 100, 100, 40), OverlayPage.Covered(new RectD(700, 1060, 100, 40), Selection));
        // 跨出去的截到图里
        Assert.AreEqual(new OverlayRect(0, 0, 100, 100), OverlayPage.Covered(new RectD(400, 1100, 300, 300), Selection));
        // 不在选区里的不给，只贴着边的也不算
        Assert.IsNull(OverlayPage.Covered(new RectD(0, 1500, 100, 100), Selection));
        Assert.IsNull(OverlayPage.Covered(new RectD(500, 700, 100, 100), Selection));
        // 倒过来：图里的一段在屏幕的哪儿
        Assert.AreEqual(new RectD(700, 1060, 100, 40), OverlayPage.OnScreen(new OverlayRect(100, 100, 100, 40), Selection));
    }

    [TestMethod]
    public void OverlappingBlocksPickTheSmallerOne()
    {
        var areas = new[] { new RectD(0, 0, 200, 100), new RectD(20, 20, 60, 20), new RectD(300, 0, 50, 50) };
        Assert.AreEqual(1, OverlayPage.BlockAt(areas, new PointD(30, 30)));
        Assert.AreEqual(0, OverlayPage.BlockAt(areas, new PointD(150, 80)));
        Assert.IsNull(OverlayPage.BlockAt(areas, new PointD(250, 30)));
    }

    [TestMethod]
    public void HintsNameWhatIsMissing()
    {
        CollectionAssert.AreEqual(new[] { "已替换为译文", "点一段看原文" }, OverlayPage.Hints(0, 0, drewAny: true));
        CollectionAssert.AreEqual(new[] { "有 2 段放不下，译文放在卡片里" }, OverlayPage.Hints(2, 0, drewAny: true));
        CollectionAssert.AreEqual(new[] { "选区太小，译文放在卡片里" }, OverlayPage.Hints(1, 0, drewAny: false));
        CollectionAssert.AreEqual(
            new[] { "有 2 段没翻成，点「翻译」再试一次", "有 1 段放不下，译文放在卡片里" }, OverlayPage.Hints(1, 2, drewAny: true));
    }

    /// <summary>打码、不透明的矩形和椭圆算盖住了底下的字；空心、半透明的填色不算。</summary>
    [TestMethod]
    public void OnlyOpaqueAnnotationsCover()
    {
        var rect = new RectD(10, 20, 30, 40);
        Annotation Make(AnnotationKind kind, int option)
            => new() { Kind = kind, Rect = rect, Style = AnnotationStyle.Default with { Option = option } };
        Assert.AreEqual(rect, OverlayPage.Cover(Make(AnnotationKind.Mosaic, 0)));
        Assert.AreEqual(rect, OverlayPage.Cover(Make(AnnotationKind.Rectangle, 2)));
        Assert.AreEqual(rect, OverlayPage.Cover(Make(AnnotationKind.Ellipse, 2)));
        Assert.IsNull(OverlayPage.Cover(Make(AnnotationKind.Rectangle, 1)));
        Assert.IsNull(OverlayPage.Cover(Make(AnnotationKind.Ellipse, 0)));
        Assert.IsNull(OverlayPage.Cover(Make(AnnotationKind.Spotlight, 2)));
    }

    /// <summary>上下都放不下的长菜单（语言「更多…」）夹在屏里，盖住一点锚点（mac HUDMenu.present）。</summary>
    [TestMethod]
    public void LongMenuStaysOnScreen()
    {
        var anchor = new RectD(300, 500, 44, 32);
        Assert.AreEqual((300.0, 538.0, true), SelectionChrome.Menu(anchor, 130, 120, 1280, 720));
        Assert.AreEqual((300.0, 374.0, false), SelectionChrome.Menu(anchor, 130, 120, 1280, 650));
        Assert.AreEqual((300.0, 6.0, false), SelectionChrome.Menu(anchor, 130, 624, 1280, 720));
    }

    /// <summary>盖回原图、在图上选字成了默认：没动过的跟着开，特意关过的（存过的键里有它）不变。</summary>
    [TestMethod]
    public void NewDefaultLeavesDeliberateChoicesAlone()
    {
        var stored = new List<string> { "TranslateScreenshotOverlay", "Theme" };
        Assert.IsFalse(NewInstallDefaults.FollowsNewDefault(false, "TranslateScreenshotOverlay", stored));
        Assert.IsTrue(NewInstallDefaults.FollowsNewDefault(false, "ScreenshotPicksText", stored));
        Assert.IsTrue(NewInstallDefaults.FollowsNewDefault(true, "TranslateScreenshotOverlay", stored));
        Assert.IsTrue(NewInstallDefaults.FollowsNewDefault(false, "TranslateScreenshotOverlay", null));
    }

    [TestMethod]
    public void LanguageMenuListsCommonOnes()
    {
        CollectionAssert.AreEqual(
            new[] { Lang.ZhHans, Lang.En, Lang.Ja, Lang.Ko, Lang.Fr, Lang.De, Lang.Es, Lang.Ru, Lang.Th },
            OverlayPage.Languages(Lang.Th, Lang.ZhHans, Lang.En));
        CollectionAssert.AreEqual(new[] { Lang.It, Lang.Ja }, OverlayPage.Languages(null, Lang.It, Lang.Ja).Take(2).ToList());
    }
}
