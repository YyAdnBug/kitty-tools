// PLAN-v39（mac issue #88）：剪贴板置顶的排法、卡片样式的摆位 / 顶栏 / 对话框 / 色带。期望值照 mac ClipboardStoreTests（置顶）
// 和 ClipShelfTests（卡片），数照搬，标「照 mac」。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV39ClipboardTests
{
    private sealed record Clip(string Text, long CopiedAt, long? ToppedAt = null);

    private static List<string> Ordered(IEnumerable<Clip> clips)
        => ClipOrder.ToppedFirst(clips.OrderByDescending(clip => clip.CopiedAt).ToList(), clip => clip.ToppedAt, clip => clip.CopiedAt)
            .Select(clip => clip.Text).ToList();

    /// <summary>照 mac toppedItemsLeadTheList：先置顶的在上，新复制的排在置顶那一组后面，别的照时间新→旧。</summary>
    [TestMethod]
    public void ToppedItemsLeadTheList()
    {
        var clips = new Dictionary<string, Clip> { ["a"] = new("a", 70), ["b"] = new("b", 80), ["c"] = new("c", 90) };
        CollectionAssert.AreEqual(new[] { "c", "b", "a" }, Ordered(clips.Values));
        clips["a"] = clips["a"] with { ToppedAt = 100 };
        CollectionAssert.AreEqual(new[] { "a", "c", "b" }, Ordered(clips.Values));
        clips["b"] = clips["b"] with { ToppedAt = 200 };
        clips["d"] = new Clip("d", 95);
        var ordered = Ordered(clips.Values);
        CollectionAssert.AreEqual(new[] { "a", "b", "d", "c" }, ordered);
        // 「置顶」那一组：开头连着的两条
        var list = ClipOrder.ToppedFirst(clips.Values.OrderByDescending(clip => clip.CopiedAt).ToList(), clip => clip.ToppedAt, clip => clip.CopiedAt);
        Assert.AreEqual(2, ClipOrder.ToppedCount(list, clip => clip.ToppedAt));
        // 已置顶的不换时刻：a 还是 100，c 300 排在 b 后面
        clips["c"] = clips["c"] with { ToppedAt = 300 };
        CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, Ordered(clips.Values));
        // 同一刻置顶的照复制时间新→旧
        clips["a"] = clips["a"] with { ToppedAt = 500 };
        clips["d"] = clips["d"] with { ToppedAt = 500 };
        CollectionAssert.AreEqual(new[] { "b", "c", "d", "a" }, Ordered(clips.Values));
    }

    [TestMethod]
    public void NoTopsKeepsTheSameList()
    {
        var items = new List<Clip> { new("a", 2), new("b", 1) };
        Assert.AreSame(items, ClipOrder.ToppedFirst(items, clip => clip.ToppedAt, clip => clip.CopiedAt));
        Assert.AreEqual(0, ClipOrder.ToppedCount(items, clip => clip.ToppedAt));
    }

    [TestMethod]
    public void SchemaAddsTopAtLast()
    {
        // 第 13 步（12 是块 4 的 shots.ocr_text，并完以后连着）
        Assert.AreEqual(13, Schema.CurrentVersion);
        StringAssert.Contains(Schema.Steps[^1].Sql, "top_at");
        StringAssert.Contains(Schema.DropHalfTops, "favorite = 0");
    }

    /// <summary>照 mac panelSpansTheBottomOfTheVisibleArea：工作区底部横跨，左右下各留 8；比工作区还高时夹进去。</summary>
    [TestMethod]
    public void PanelSpansTheBottomOfTheWorkArea()
    {
#pragma warning disable MSTEST0032 // 常量：钉住 mac 的 318，改了要有意
        Assert.AreEqual(318.0, ClipShelfLayout.Height);
#pragma warning restore MSTEST0032
        var work = new WorkArea(0, 0, 1470, 849);
        Assert.AreEqual(new PixelRect(8, 849 - 8 - 318, 1454, 318), ClipShelfLayout.Frame(work, 1, ClipShelfLayout.Height));
        Assert.AreEqual(-1912, ClipShelfLayout.Frame(new WorkArea(-1920, 0, 0, 1050), 1, 318).X);
        Assert.AreEqual(184, ClipShelfLayout.Frame(new WorkArea(0, 0, 800, 200), 1, 318).Height);
        // 150% 缩放：像素按比例
        Assert.AreEqual(new PixelRect(12, 1400 - 12 - 477, 2536, 477), ClipShelfLayout.Frame(new WorkArea(0, 0, 2560, 1400), 1.5, 318));
    }

    /// <summary>照 mac cardPositions。</summary>
    [TestMethod]
    public void CardPositions()
    {
        const double stride = ClipShelfLayout.Stride;
        Assert.AreEqual(ClipShelfLayout.Inset, ClipShelfLayout.X(0, 0));
        Assert.AreEqual(ClipShelfLayout.Inset + 3 * stride, ClipShelfLayout.X(3, 0));
        Assert.AreEqual(ClipShelfLayout.Inset + stride, ClipShelfLayout.X(1, 2));
        Assert.AreEqual(ClipShelfLayout.Inset + 2 * stride + ClipShelfLayout.Divider, ClipShelfLayout.X(2, 2));
        Assert.AreEqual(ClipShelfLayout.Inset * 2 + 2 * stride + ClipShelfLayout.CardWidth, ClipShelfLayout.ContentWidth(3, 0));
        Assert.AreEqual(0.0, ClipShelfLayout.ContentWidth(0, 0));
    }

    /// <summary>照 mac drawnRange：前后各多建 2 张、不越界；第一次排版前（宽 0）也至少建出开头几张。</summary>
    [TestMethod]
    public void DrawnRange()
    {
        Assert.AreEqual((0, 9), ClipShelfLayout.Range(0, 1454, 5000));
        Assert.AreEqual((38, 49), ClipShelfLayout.Range(40, 1454, 5000));
        Assert.AreEqual((4996, 5000), ClipShelfLayout.Range(4998, 1454, 5000));
        Assert.AreEqual((0, 3), ClipShelfLayout.Range(0, 1454, 3));
        Assert.AreEqual((0, 3), ClipShelfLayout.Range(0, 0, 50));
        Assert.AreEqual((0, 0), ClipShelfLayout.Range(9, 1454, 0));
        Assert.AreEqual(0, ClipShelfLayout.BandOf(0));
        Assert.AreEqual(1, ClipShelfLayout.BandOf(ClipShelfLayout.Inset + ClipShelfLayout.Stride));
    }

    /// <summary>照 mac revealTarget。</summary>
    [TestMethod]
    public void RevealTarget()
    {
        Assert.IsNull(ClipShelfLayout.RevealTarget(1, 0, 0, 1454));
        Assert.AreEqual(802.0, ClipShelfLayout.RevealTarget(8, 0, 0, 1454));
        Assert.AreEqual(496.0, ClipShelfLayout.RevealTarget(2, 0, 2000, 1454));
        Assert.AreEqual(0.0, ClipShelfLayout.RevealTarget(0, 0, 300, 1454));
    }

    /// <summary>照 mac topBarMiddle。</summary>
    [TestMethod]
    public void TopBarMiddle()
    {
        var widths = new double[] { 70, 70, 90, 90, 70 };
        var groups = new HashSet<int> { 2, 3 };
        var wide = ClipShelfLayout.Middle(1000, widths, groups);
        Assert.AreEqual(440.0, wide.Search);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, wide.Shown.ToArray());
        Assert.IsFalse(wide.More);
        var narrow = ClipShelfLayout.Middle(600, widths, groups);
        CollectionAssert.AreEqual(new[] { 0, 1, 4 }, narrow.Shown.ToArray());
        Assert.IsTrue(narrow.More);
        Assert.AreEqual(298.0, narrow.Search);
        var tiny = ClipShelfLayout.Middle(300, widths, groups);
        Assert.AreEqual(0, tiny.Shown.Count);
        Assert.IsTrue(tiny.More);
        Assert.AreEqual(214.0, tiny.Search);
        Assert.AreEqual(194.0, ClipShelfLayout.Middle(300, widths, groups, current: 2).Search);
        Assert.AreEqual(160.0, ClipShelfLayout.Middle(100, widths, groups).Search);
        var none = ClipShelfLayout.Middle(600, Array.Empty<double>(), new HashSet<int>());
        Assert.AreEqual(440.0, none.Search);
        Assert.IsFalse(none.More);
    }

    /// <summary>照 mac middleShift。</summary>
    [TestMethod]
    public void MiddleShift()
    {
        Assert.AreEqual(0.0, ClipShelfLayout.MiddleShift(1454, 60, 260, 700));
        Assert.AreEqual(154.0, ClipShelfLayout.MiddleShift(1264, 600, 200, 300));
        Assert.AreEqual(-154.0, ClipShelfLayout.MiddleShift(1264, 60, 600, 300));
        Assert.AreEqual(154.0, ClipShelfLayout.MiddleShift(1264, 600, 600, 300));
    }

    /// <summary>照 mac dialogLayout。</summary>
    [TestMethod]
    public void DialogLayout()
    {
        Assert.AreEqual((300.0, 318.0), ClipShelfLayout.DialogLayout(300, double.PositiveInfinity));
        Assert.AreEqual((382.0, 250.0), ClipShelfLayout.DialogLayout(450, 700));
        Assert.AreEqual((0.0, 0.0), ClipShelfLayout.DialogLayout(450, 200));
    }

    /// <summary>照 mac shelfTabs：全部 · 收藏 · 各个收藏夹 · 片段；Shift+Tab / Ctrl+←→ 绕着换；片段关着没有「片段」，只剩片段时一个都不摆。</summary>
    [TestMethod]
    public void ShelfTabs()
    {
        var tabs = ClipShelfLayout.Tabs(ClipPanelMode.Both, new[] { "G1" });
        CollectionAssert.AreEqual(
            new[] { new ShelfTab(ClipScope.All), new ShelfTab(ClipScope.Favorites), ShelfTab.Group("G1"), new ShelfTab(ClipScope.Snippets) },
            tabs.ToArray());
        Assert.AreEqual(new ShelfTab(ClipScope.Favorites), ClipShelfLayout.Cycle(tabs, new ShelfTab(ClipScope.All), 1));
        Assert.AreEqual(new ShelfTab(ClipScope.Snippets), ClipShelfLayout.Cycle(tabs, new ShelfTab(ClipScope.All), -1));
        Assert.AreEqual(new ShelfTab(ClipScope.All), ClipShelfLayout.Cycle(tabs, new ShelfTab(ClipScope.Snippets), 1));
        Assert.AreEqual(ShelfTab.Group("G1"), ClipShelfLayout.Current(ClipScope.Favorites, "G1", new[] { "G1" }));
        // 收藏夹被删了（别的电脑同步删的）：标签回到范围
        Assert.AreEqual(new ShelfTab(ClipScope.Favorites), ClipShelfLayout.Current(ClipScope.Favorites, "G1", Array.Empty<string>()));
        Assert.AreEqual(ShelfTab.Group("G1"), ClipShelfLayout.Tabs(new ClipPanelMode(true, false), new[] { "G1" })[^1]);
        Assert.AreEqual(0, ClipShelfLayout.Tabs(new ClipPanelMode(false, true), new[] { "G1" }).Count);
    }

    /// <summary>照 mac bandIsSofterAndReadable：色带比放大卡页眉淡（饱和度低），白字时对比度到 4.5 : 1，太亮的换黑字。</summary>
    [TestMethod]
    public void BandIsSofterAndReadable()
    {
        var tints = new (byte R, byte G, byte B)[] { (31, 115, 230), (26, 191, 77), (245, 196, 0), (230, 51, 77), (128, 128, 128) };
        foreach (var (r, g, b) in tints)
        {
            var band = ClipPreviewRules.BandStyle(r, g, b);
            var luminance = ClipPreviewRules.Luminance(band.R / 255.0, band.G / 255.0, band.B / 255.0);
            if (band.DarkText)
            {
                Assert.IsTrue(luminance >= 0.3 - 1e-3, $"{r},{g},{b}");
            }
            else
            {
                Assert.IsTrue(1.05 / (luminance + 0.05) >= 4.5 - 0.05, $"{r},{g},{b}");
            }

            var header = ClipPreviewRules.HeaderStyle(r, g, b);
            Assert.IsTrue(Saturation(band.R, band.G, band.B) <= Saturation(header.R, header.G, header.B) + 0.01, $"{r},{g},{b}");
        }
    }

    private static double Saturation(byte r, byte g, byte b)
    {
        var max = Math.Max(r, Math.Max(g, b)) / 255.0;
        var min = Math.Min(r, Math.Min(g, b)) / 255.0;
        return max <= 0 ? 0 : (max - min) / max;
    }
}
