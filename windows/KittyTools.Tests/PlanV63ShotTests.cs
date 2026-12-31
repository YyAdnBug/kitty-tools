// PLAN-v63：截图的框选、标注跟上 mac 0.12.1。期望值照 mac 的 AnnotationInSelectionTests、AnnotationToolTests、TextRowTests、ShotPasteTests、
// ScreenshotTests、SelectionGeometryTests、WindowShotTests（mac 原点左下、这里原点左上，上下翻过来；AX 的角色换成 UIA 的控件类型编号）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV63ShotTests
{
    /// <summary>mac 的 (200,150,600,400)，视图高 800。</summary>
    private static readonly RectD Area = new(200, 250, 600, 400);

    private static readonly AnnotationStyle Medium = AnnotationStyle.Default;

    private static Annotation Drawn(AnnotationKind kind, bool shift = false, bool alt = false)
        => Annotation.Drawn(
            kind, new PointD(400, 500), new PointD(80, 760), shift, Medium, alt, Annotation.Room(kind, Medium, Area, 1))!;

    // MARK: 待在框里

    [TestMethod]
    public void RoomLeavesHalfTheLine()
    {
        var area = new RectD(0, 0, 100, 80);
        Assert.AreEqual(new RectD(2, 2, 96, 76), Annotation.Room(AnnotationKind.Rectangle, Medium, area, 1));
        Assert.AreEqual(area, Annotation.Room(AnnotationKind.Pen, Medium, area, 1));
        var thin = new RectD(0, 0, 3, 80);
        Assert.AreEqual(thin, Annotation.Room(AnnotationKind.Line, Medium, thin, 1), "让不出来就不让");
    }

    [TestMethod]
    public void DrawnShapesStopAtTheEdge()
    {
        Assert.AreEqual(new RectD(202, 500, 198, 148), Drawn(AnnotationKind.Rectangle).Rect);
        Assert.AreEqual(new RectD(200, 500, 200, 150), Drawn(AnnotationKind.Mosaic).Rect);
        Assert.AreEqual(new RectD(252, 500, 148, 148), Drawn(AnnotationKind.Ellipse, shift: true).Rect);
        Assert.AreEqual(new RectD(202, 352, 396, 296), Drawn(AnnotationKind.Rectangle, alt: true).Rect);
        Assert.AreEqual(new PointD(202, 648), Drawn(AnnotationKind.Line).To);
        var tip = Drawn(AnnotationKind.Arrow, shift: true).To;
        Assert.AreEqual(252, tip.X, 0.01, "Shift 的 45° 线缩短，角度不变");
        Assert.AreEqual(648, tip.Y, 0.01);
        Assert.AreEqual(new PointD(80, 760), Drawn(AnnotationKind.Pen).Points[^1], "画笔照手走，只裁画面");
    }

    [TestMethod]
    public void CounterNearTheEdgeIsWhole()
    {
        var counter = Annotation.Counter(new PointD(212, 262), Medium, Array.Empty<Annotation>(), Area, 1);
        Assert.AreEqual(new PointD(214, 264), counter.From);
        Assert.AreEqual(1, counter.Number);
    }

    [TestMethod]
    public void MovedAnnotationsStayReachable()
    {
        var line = new Annotation { Kind = AnnotationKind.Line, Style = Medium, From = new PointD(150, 20), To = new PointD(150, 60) };
        // 竖线没有宽：至少留 min(8, 边长 / 2) 按选区的边长算
        Assert.AreEqual(92, line.Kept(new RectD(0, 0, 100, 80), 1).From.X, 0.001);
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = Medium, Rect = new RectD(10, 10, 20, 20) };
        Assert.AreSame(box, box.Kept(new RectD(0, 0, 100, 80), 1), "够的原样返回");
    }

    [TestMethod]
    public void ResizingStopsAtTheEdge()
    {
        var area = new RectD(0, 0, 100, 80);
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = Medium, Rect = new RectD(10, 10, 20, 20) };
        Assert.AreEqual(88, box.Resized(AnnotationHandle.Right, new PointD(500, 20), false, 1, within: area).Rect.Width);
        // 本来就伸在外面的：一按住不会先跳回边上，更往外拖不出去
        var outside = new Annotation { Kind = AnnotationKind.Rectangle, Style = Medium, Rect = new RectD(120, 500, 300, 100) };
        Assert.AreEqual(new RectD(124, 500, 296, 100), outside.Resized(AnnotationHandle.Left, new PointD(124, 550), false, 1, within: Area).Rect);
        Assert.AreEqual(outside.Rect, outside.Resized(AnnotationHandle.Left, new PointD(20, 550), false, 1, within: Area).Rect);
    }

    [TestMethod]
    public void HiddenInkDoesNotCatchTheMouse()
    {
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = Medium, Rect = new RectD(120, 500, 300, 100) };
        var list = new[] { box };
        Assert.IsNull(Annotation.Hit(list, new PointD(120, 550), Area, null, 1), "框外看不见的那截抓不到");
        Assert.AreEqual(box, Annotation.Hit(list, new PointD(120, 550), Area, box.Id, 1), "选中的那条伸在外面照样抓得住");
        Assert.AreEqual(box, Annotation.Hit(list, new PointD(300, 500), Area, null, 1));
        // 没有手柄的只框看得见的那块；整个在外面时画全
        var text = new Annotation { Kind = AnnotationKind.Text, Style = Medium, Rect = new RectD(700, 300, 300, 30), Text = "字" };
        Assert.AreEqual(Area.Right, text.Outline(Area, 1).Right);
        var gone = text with { Rect = new RectD(900, 300, 50, 30) };
        Assert.AreEqual(gone.Bounds(1), gone.Outline(Area, 1));
    }

    // MARK: 样式

    [TestMethod]
    public void FinerStyles()
    {
        var style = new AnnotationStyle(1, 2, 0);
        Assert.AreEqual(6, style.LineWidth);
        Assert.AreEqual(26, style.HighlighterHeight);
        Assert.AreEqual(1, style.AlphaFor(AnnotationKind.Pen));
        Assert.AreEqual(0.45, style.AlphaFor(AnnotationKind.Highlighter));
        style = style with { Width = 10, Opacity = 0.5, Dash = AnnotationDash.Dotted };
        Assert.AreEqual(12.5, style.Stepped(1, AnnotationKind.Pen).Width);
        Assert.AreEqual(8, style.Stepped(-1, AnnotationKind.Pen).Width);
        Assert.AreEqual(20, (style with { Width = 20 }).Stepped(1, AnnotationKind.Pen).Width);
        Assert.IsNull(style.Picked(0).Width);
        Assert.AreEqual(2, style.Picked(0).LineWidth);
        Assert.AreEqual(AnnotationDash.Solid, style.DashToggled(AnnotationDash.Dotted).Dash);
        Assert.AreEqual(AnnotationDash.Dashed, style.DashToggled(AnnotationDash.Dashed).Dash);
        CollectionAssert.AreEqual(
            new[] { AnnotationKind.Rectangle, AnnotationKind.Ellipse, AnnotationKind.Arrow, AnnotationKind.Line },
            AnnotationKinds.All.Where(AnnotationKinds.HasDash).ToArray());
        Assert.IsFalse(AnnotationKinds.CanDash(AnnotationKind.Rectangle, style with { Option = 2 }), "不透明的边和底同色");

        // 记住、存进历史都带得回来
        var saved = new Dictionary<string, string>();
        AnnotationStyle.Remember(saved, AnnotationKind.Rectangle, style);
        Assert.AreEqual("1,2,0,,,,10,0.5,2", saved["rectangle"]);
        Assert.AreEqual(style, AnnotationStyle.Remembered(saved, AnnotationKind.Rectangle));
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = style, Rect = new RectD(1, 2, 30, 40) };
        var json = ShotHistoryRules.EncodeAnnotations(new[] { ShotHistoryRules.ToData(box, 0, 0) });
        Assert.AreEqual(style, ShotHistoryRules.FromData(ShotHistoryRules.DecodeAnnotations(json)[0], 0, 0)!.Style);
    }

    [TestMethod]
    public void RowHeightIsNotRemembered()
    {
        var snapped = new AnnotationStyle(AnnotationPalette.Yellow, 1, 0) { Width = 19 };
        var recolored = snapped with { Color = 4 };
        var kept = recolored.RememberedAfter(snapped, new AnnotationStyle(AnnotationPalette.Yellow, 1, 0));
        Assert.AreEqual(4, kept.Color);
        Assert.IsNull(kept.Width);
        Assert.AreEqual(30, (recolored with { Width = 30 }).RememberedAfter(snapped, snapped).Width);
    }

    [TestMethod]
    public void DashFits()
    {
        foreach (var total in new[] { 24, 37.5, 200, 1234.5 })
        {
            var open = Annotation.DashLengths(total, 4, closed: false)!.Value;
            var count = Math.Round((total - open.On) / (open.On + open.Off));
            Assert.AreEqual(total, count * (open.On + open.Off) + open.On, 0.001);
            if (total < 40)
            {
                continue;
            }

            var ring = Annotation.DashLengths(total, 4, closed: true)!.Value;
            var turns = total / (ring.On + ring.Off);
            Assert.AreEqual(Math.Round(turns), turns, 0.001);
            Assert.IsTrue(turns >= 2 && ring.Off > 4 * 1.5);
        }

        Assert.IsNull(Annotation.DashLengths(23, 4, closed: false));
        Assert.IsNull(Annotation.DashLengths(39, 4, closed: true));
    }

    [TestMethod]
    public void DashedArrowKeepsWholeHeads()
    {
        var style = Medium with { Dash = AnnotationDash.Dashed };
        var arrow = new Annotation { Kind = AnnotationKind.Arrow, Style = style, From = new PointD(20, 100), To = new PointD(280, 100) };
        var spine = arrow.DashedSpine(1)!.Value;
        Assert.AreEqual(1, spine.Tips.Count);
        Assert.AreEqual(2, (arrow with { Style = style with { Option = 1 } }).DashedSpine(1)!.Value.Tips.Count);
        Assert.AreEqual(0, (arrow with { Kind = AnnotationKind.Line }).DashedSpine(1)!.Value.Tips.Count);
        Assert.IsNull((arrow with { To = new PointD(40, 100) }).DashedSpine(1), "太短：照实线画");
        Assert.IsNull((arrow with { Style = Medium }).DashedSpine(1));
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = style, Rect = new RectD(20, 100, 260, 80) };
        Assert.IsNotNull(box.BoxDash(1));
        Assert.IsNull((box with { Style = style with { Option = 2 } }).BoxDash(1), "不透明的照实线画");
    }

    [TestMethod]
    public void WheelStepsMergeIntoOneUndo()
    {
        var document = new AnnotationDocument();
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Style = Medium with { Width = 4 }, Rect = new RectD(0, 0, 50, 50) };
        document.Commit(new[] { box });
        document.SelectedId = box.Id;
        void Roll(int step, long now)
        {
            var depth = document.UndoDepth;
            document.RestyleSelected(style => style.Stepped(step, AnnotationKind.Rectangle));
            document.MergeWheelStep(depth, now);
        }

        Roll(1, 0);
        Roll(1, 300);
        Roll(1, 600);
        Assert.AreEqual(2, document.UndoDepth, "连着滚三档是一步");
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(4, document.Items[0].Style.Width);
        document.Redo();
        Roll(1, 5000);
        Assert.AreEqual(3, document.UndoDepth, "隔了一秒另起一步");
        Roll(-1, 5200);
        Assert.AreEqual(2, document.UndoDepth, "滚回原样那一步去掉");
    }

    // MARK: 荧光笔贴着字行

    /// <summary>800 × 240、2 倍屏：三行「字」（24 像素高的竖条），行距 60 像素。</summary>
    private static byte[] Page(byte ink, byte paper, bool rule)
    {
        var image = new byte[800 * 240 * 4];
        for (var y = 0; y < 240; y++)
        {
            for (var x = 0; x < 800; x++)
            {
                var row = y % 60;
                var letter = row is >= 20 and < 44 && x is >= 60 and < 360 && x % 14 < 5;
                var line = rule && x is >= 30 and < 34;
                image.AsSpan((y * 800 + x) * 4, 3).Fill(letter || line ? ink : paper);
            }
        }

        return image;
    }

    [TestMethod]
    public void FindsTheRow()
    {
        foreach (var (ink, paper) in new[] { ((byte)0, (byte)255), ((byte)255, (byte)30) })
        {
            var image = Page(ink, paper, rule: true);
            var rows = new[] { 30.0, 90, 150 }.Select(y => TextRow.At(new PointD(180, y), image, 800, 240, 2)!.Value).ToArray();
            Assert.AreEqual(32, rows[0].MidY);
            Assert.AreEqual(92, rows[1].MidY);
            Assert.AreEqual(152, rows[2].MidY);
            Assert.IsTrue(rows.All(row => row.Height is >= 12 and <= 22));
            Assert.AreEqual(rows[1], TextRow.At(new PointD(280, 100), image, 800, 240, 2), "偏下几点还是同一行");
        }
    }

    [TestMethod]
    public void LeavesOtherPlacesAlone()
    {
        var image = Page(0, 255, rule: false);
        Assert.IsNull(TextRow.At(new PointD(790, 120), image, 800, 240, 2), "一大片空白");
        Assert.IsNull(TextRow.At(new PointD(1000, 120), image, 800, 240, 2), "图外");
        var noise = new byte[400 * 200 * 4];
        new Random(7).NextBytes(noise);
        Assert.IsNull(TextRow.At(new PointD(200, 100), noise, 400, 200, 2), "照片一样的底");
    }

    [TestMethod]
    public void MarksAlongTheRow()
    {
        var row = new TextRow(60, 18);
        var area = new RectD(10, 0, 300, 120);
        var mark = row.Mark(new PointD(40, 65), new PointD(400, 50), Medium with { Weight = 2 }, area, 1)!;
        Assert.AreEqual(new PointD(40, 60), mark.From);
        Assert.AreEqual(new PointD(310, 60), mark.To);
        Assert.AreEqual(18, mark.Style.HighlighterHeight);
        Assert.AreEqual(2, mark.Style.Weight);
        Assert.IsNull(row.Mark(new PointD(40, 65), new PointD(60, 110), Medium, area, 1), "往下拖得比往右多");
    }

    // MARK: 框选

    [TestMethod]
    public void NudgedHandle()
    {
        var bounds = new RectD(0, 0, 1200, 800);
        var rect = new RectD(300, 200, 400, 300);
        foreach (var (handle, expected) in new[]
                 {
                     (SelectionHandle.Left, new RectD(302, 200, 398, 300)),
                     (SelectionHandle.Right, new RectD(300, 200, 402, 300)),
                     (SelectionHandle.Bottom, new RectD(300, 200, 400, 303)),
                     (SelectionHandle.Top, new RectD(300, 203, 400, 297)),
                     (SelectionHandle.BottomLeft, new RectD(302, 200, 398, 303)),
                     (SelectionHandle.TopRight, new RectD(300, 203, 402, 297)),
                 })
        {
            Assert.AreEqual(expected, SelectionChrome.Nudged(rect, handle, 2, 3, bounds, 8), handle.ToString());
            Assert.AreEqual(rect, SelectionChrome.Nudged(expected, handle, -2, -3, bounds, 8), "往回走同样多就是原样");
            var far = SelectionChrome.Nudged(rect, handle, 5000, 5000, bounds, 8);
            Assert.IsTrue(far.X >= 0 && far.Y >= 0 && far.Right <= 1200 && far.Bottom <= 800 && far.Width >= 8 && far.Height >= 8);
        }
    }

    [TestMethod]
    public void MagnifierKeepsOffTheSelection()
    {
        var bounds = new RectD(0, 0, 1000, 800);
        (bool, bool) Side(double x, double y, RectD? selection = null)
            => SelectionChrome.MagnifierSide(new PointD(x, y), 120, 160, bounds, selection);
        Assert.AreEqual((false, false), Side(500, 400));
        Assert.AreEqual((true, true), Side(950, 750));
        var box = new RectD(300, 300, 400, 200);
        Assert.AreEqual((false, false), Side(700, 500, box), "往右下拖：本来就在外面");
        Assert.AreEqual((true, false), Side(300, 300, box), "往左上拖：翻到左边");
        Assert.AreEqual((false, true), Side(500, 300, box), "拖上边：翻到上面");
        Assert.AreEqual((true, false), Side(300, 400, box), "拖左边");
        Assert.AreEqual((false, true), Side(0, 300, new RectD(0, 300, 400, 200)));
        Assert.AreEqual((false, false), Side(0, 0, bounds), "四个角都不行照旧只看屏幕边");
    }

    // MARK: 悬停先框整块

    private const int Button = 50000, ListBox = 50008, Document = 50030, Pane = 50033;

    /// <summary>从小到大、每层比里面那层大一圈的几层，最后是 800 × 600 的窗口。</summary>
    private static int Home(params int[] roles)
        => ElementLayers.Home(roles
            .Select((role, index) => new ElementLayer(0, 0, 40 + index * 20, 20, role))
            .Append(new ElementLayer(0, 0, 800, 600, ElementLayers.Window)).ToList());

    [TestMethod]
    public void HomePicksTheWholeThing()
    {
        Assert.AreEqual(1, Home(ElementLayers.Text, Button, ElementLayers.ListItem), "按钮里的字 → 按钮");
        Assert.AreEqual(1, Home(ElementLayers.Text, ElementLayers.ListItem, ListBox), "行里的字 → 那一行");
        Assert.AreEqual(2, Home(ElementLayers.Image, ElementLayers.Group, ElementLayers.Hyperlink));
        Assert.AreEqual(0, Home(Button, ElementLayers.ListItem), "行里的按钮就停在按钮");
        Assert.AreEqual(1, Home(ElementLayers.Text, ElementLayers.ParagraphRole, ElementLayers.Group), "段落里的字 → 整段");
        Assert.AreEqual(3, Home(ElementLayers.Text, ElementLayers.ParagraphRole, ElementLayers.Group, ElementLayers.ListItem));
        Assert.AreEqual(2, Home(ElementLayers.Text, ElementLayers.DataItem, ElementLayers.DataItem), "表格：一格 → 一行");
        Assert.AreEqual(1, Home(ElementLayers.Edit, ElementLayers.ListItem), "资源管理器：一格 → 一行");
        Assert.AreEqual(0, Home(ElementLayers.Text, Pane, ElementLayers.ListItem), "大容器里的东西不属于容器外面的那一行");
        Assert.AreEqual(0, Home(ElementLayers.Group, 0, Document));
        Assert.AreEqual(0, Home());
        Assert.AreEqual(0, ElementLayers.Home(new[]
        {
            new ElementLayer(0, 0, 200, 20, ElementLayers.Text), new ElementLayer(0, 0, 780, 400, ElementLayers.DataItem),
            new ElementLayer(0, 0, 800, 600, ElementLayers.Window),
        }), "占了窗口一半以上的一「行」不算");
    }

    [TestMethod]
    public void LayersKeepTheSpecificRole()
    {
        ElementLayer Merged(int first, int second)
        {
            var layers = ElementLayers.Layers(120, 110, (0, 0, 800, 600), new[]
            {
                new ElementLayer(98, 98, 182, 132, second, "外"), new ElementLayer(100, 100, 180, 130, first, "里"),
            });
            Assert.AreEqual(2, layers.Count);
            return layers[0];
        }

        Assert.AreEqual(new ElementLayer(98, 98, 182, 132, Button, "里"), Merged(Button, ElementLayers.Group));
        Assert.AreEqual(new ElementLayer(98, 98, 182, 132, Pane, "外"), Merged(ElementLayers.Group, Pane));
    }

    [TestMethod]
    public void ParagraphJoinsItsRuns()
    {
        static ElementLayer Run(int x, int y, int width, int height, int role = ElementLayers.Text) => new(x, y, x + width, y + height, role);
        var link = Run(541, 200, 93, 17, ElementLayers.Hyperlink);
        Assert.AreEqual((541, 179, 1208, 217), ElementLayers.Paragraph(new[] { link, Run(541, 179, 667, 38) }));
        Assert.AreEqual((0, 0, 300, 46), ElementLayers.Paragraph(new[] { Run(0, 28, 300, 18), Run(0, 0, 200, 18) }));
        Assert.IsNull(ElementLayers.Paragraph(new[] { Run(0, 60, 300, 18), Run(0, 0, 200, 18) }));
        Assert.IsNull(ElementLayers.Paragraph(new[] { Run(0, 0, 60, 18), Run(500, 0, 60, 18) }));
        Assert.IsNull(ElementLayers.Paragraph(new[] { Run(0, 0, 60, 18) }));
        Assert.IsNull(ElementLayers.Paragraph(new[] { link, link }));
        Assert.IsNull(ElementLayers.Paragraph(Array.Empty<ElementLayer>()));

        // 摊平的一串里认：分组后面紧跟着的几截是它的；停在字上先停整段
        var page = new[]
        {
            Run(0, 0, 700, 580, Document), Run(20, 20, 660, 60, ElementLayers.Group),
            Run(20, 20, 300, 18), Run(322, 20, 80, 18, ElementLayers.Hyperlink), Run(20, 44, 500, 18), Run(20, 200, 300, 18),
        };
        var layers = ElementLayers.Layers(100, 30, (0, 0, 800, 600), page);
        Assert.AreEqual((20, 20, 520, 62), layers[ElementLayers.Home(layers)].Frame);
    }

    // MARK: 几扇窗口一起截

    [TestMethod]
    public void CoveredRegions()
    {
        // mac 的 target (100,100,400,300)，视图高 600
        var windows = new[]
        {
            new RectD(0, 450, 150, 150), new RectD(300, 250, 100, 50), new RectD(450, 150, 100, 100), new RectD(100, 200, 400, 300),
            new RectD(0, 0, 800, 600),
        };
        CollectionAssert.AreEqual(
            new[] { new RectD(0, 220, 98, 80) }, WindowGroup.Covered(3, windows, new uint[] { 11, 22, 0, 22, 33 }, 1));
        Assert.AreEqual(0, WindowGroup.Covered(3, windows, Array.Empty<uint>(), 1).Count);
        Assert.AreEqual(new RectD(0, 200, 500, 400), WindowGroup.Union(new[] { windows[0], windows[3] }));
    }

    [TestMethod]
    public void SnapshotsMustLookLikeTheWindow()
    {
        static byte[] Image(int width, int height, Func<int, int, byte> alpha)
        {
            var image = new byte[width * height * 4];
            for (var index = 0; index < width * height; index++)
            {
                image[index * 4 + 3] = alpha(index % width, index / width);
            }

            return image;
        }

        bool Fits(int width, int height, Func<int, int, byte> alpha) => WindowGroup.Fits(WindowGroup.AlphaGrid(Image(width, height, alpha), width, height));
        Assert.IsTrue(Fits(200, 100, (_, _) => 255));
        Assert.IsTrue(Fits(200, 100, (x, _) => x is > 90 and < 110 ? (byte)102 : (byte)255), "半透明的侧栏");
        Assert.IsFalse(Fits(200, 100, (_, _) => 0), "几乎全透明");
        Assert.IsFalse(Fits(1000, 476, (x, _) => x < 564 ? (byte)255 : (byte)0), "一边整条空着");
        Assert.IsFalse(Fits(1000, 476, (x, _) => x < 900 ? (byte)255 : (byte)0));
        // 铺满整块屏的才单独看
        var screen = new RectD(0, 0, 1512, 982);
        Assert.IsTrue(WindowGroup.CoversAScreen(new RectD(-5, -5, 1522, 992), new[] { screen }));
        Assert.IsFalse(WindowGroup.CoversAScreen(new RectD(0, 20, 1512, 942), new[] { screen }));
    }

    // MARK: 贴进 App、划词软件的 Ctrl+C

    [TestMethod]
    public void PasteTargets()
    {
        CollectionAssert.AreEqual(
            new[] { "chat", "editor", "mail" },
            ShotPasteRules.Order(new[] { "chat", "quit" }, new[] { "editor", "chat", "editor" }, new[] { "mail", "editor", "chat" }));
        Assert.AreEqual(
            ShotPasteRules.Listed,
            ShotPasteRules.Order(Array.Empty<string>(), Array.Empty<string>(), Enumerable.Range(0, 20).Select(index => $"app{index}").ToList()).Count);
        var kept = new List<string>();
        foreach (var exe in new[] { "a", "b", "a", "c", "d", "e", "f" })
        {
            kept = ShotPasteRules.Remember(exe, kept);
        }

        CollectionAssert.AreEqual(new[] { "f", "e", "d", "c", "a" }, kept);
        Assert.AreEqual(("paste", false), ShotKeys.Matching('V', HotKeyModifiers.None, null));
    }

    /// <summary>触控板触感（§8）：参考线刚出现、换到另一条边才震，一直贴着、离开都不震；扫得快时不连着震。</summary>
    [TestMethod]
    public void SnapHaptics()
    {
        Assert.IsTrue(RegionMath.FeelsSnap((null, null), (100, null), 1));
        Assert.IsTrue(RegionMath.FeelsSnap((100, null), (300, null), 1), "换到另一条边");
        Assert.IsTrue(RegionMath.FeelsSnap((100, null), (100, 50), 1), "另一个方向也吸上了");
        Assert.IsFalse(RegionMath.FeelsSnap((100, null), (100, null), 1), "一直贴着");
        Assert.IsFalse(RegionMath.FeelsSnap((100, null), (null, null), 1), "离开");
        Assert.IsFalse(RegionMath.FeelsSnap((null, null), (100, null), 0.05), "刚震过");
    }

    /// <summary>进度条拖到头 / 尾那一下（期望值照 mac hitEnd）。</summary>
    [TestMethod]
    public void ScrubHitsEnd()
    {
        Assert.IsTrue(IslandRules.HitsEnd(170, 180, 180));
        Assert.IsTrue(IslandRules.HitsEnd(3, 0, 180));
        Assert.IsFalse(IslandRules.HitsEnd(180, 180, 180), "已经在那一头");
        Assert.IsFalse(IslandRules.HitsEnd(0, 0, 180));
        Assert.IsFalse(IslandRules.HitsEnd(50, 60, 180));
        Assert.IsFalse(IslandRules.HitsEnd(0, 0, 0), "还不知道多长");
    }

    [TestMethod]
    public void StrayCopy()
    {
        Assert.IsTrue(ShotKeys.IsStrayCopy(0.104, injected: true));
        Assert.IsFalse(ShotKeys.IsStrayCopy(0.25, injected: true));
        Assert.IsTrue(ShotKeys.IsStrayCopy(0.1, injected: false));
        Assert.IsFalse(ShotKeys.IsStrayCopy(0.2, injected: false));
        Assert.IsFalse(ShotKeys.IsStrayCopy(-1, injected: true));
    }
}
