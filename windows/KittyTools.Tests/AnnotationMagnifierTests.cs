// 局部放大标注（PLAN-v76-shot；照 mac AnnotationMagnifierTests，期望值一样——mac 原点左下，这里的 y 按 300 高翻过来）：
// 拖出来放在哪、挪和整个平移的区别、手柄、改大小、画的时候放大哪一块、点中、键、存盘，和方向键连着挪算一步。画法在 App 里，这里测不到。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class AnnotationMagnifierTests
{
    private static readonly RectD Area = new(0, 0, 400, 300);

    private static Annotation Lens(PointD source, RectD rect, int weight = 1, int option = 0)
        => new() { Kind = AnnotationKind.Magnifier, From = source, Rect = rect, Style = AnnotationStyle.Default with { Weight = weight, Option = option } };

    private static Annotation Draw(PointD from, PointD to, RectD room, double unit = 1)
        => Annotation.Drawn(AnnotationKind.Magnifier, from, to, false, AnnotationStyle.Default, room: room, unit: unit)!;

    [TestMethod]
    public void DrawsWhereTheDragEnds()
    {
        var room = Annotation.Room(AnnotationKind.Magnifier, AnnotationStyle.Default, Area, 1);
        Assert.AreEqual(new RectD(1.5, 1.5, 397, 297), room);
        // 单击：原地放大；拖到边上：镜片整个留在框里，放大的还是按下的地方
        var click = Draw(new(100, 200), new(100, 200), room);
        Assert.AreEqual(new PointD(100, 200), click.From);
        Assert.AreEqual(new RectD(30, 130, 140, 140), click.Rect);
        Assert.IsTrue(click.IsMeaningful(1));
        Assert.AreEqual(new RectD(258.5, 30, 140, 140), Draw(new(100, 200), new(390, 100), room).Rect);
        // 小选区里镜片跟着小；150 % 的屏上 140 DIP 是 210 像素
        var small = Draw(new(5, 295), new(5, 295), new RectD(0, 0, 50, 300));
        Assert.AreEqual(new PointD(5, 295), small.From);
        Assert.AreEqual(new RectD(0, 270, 30, 30), small.Rect);
        Assert.AreEqual(210, Draw(new(500, 500), new(500, 500), new RectD(0, 0, 1000, 1000), 1.5).Rect.Width);
    }

    [TestMethod]
    public void MovingKeepsTheSource()
    {
        var lens = Lens(new(60, 240), new RectD(200, 100, 100, 100));
        foreach (var moved in new[] { lens.Moved(12, 5), lens.Duplicated(12, 5), lens.Moved(12, 5).Kept(Area, 1) })
        {
            Assert.AreEqual(new PointD(60, 240), moved.From);
            Assert.AreEqual(new RectD(212, 105, 100, 100), moved.Rect);
        }

        // 裁剪、换到出图的坐标里：两样一起平移；别的标注挪就是平移
        var shifted = lens.Offset(12, 5);
        Assert.AreEqual(new PointD(72, 245), shifted.From);
        Assert.AreEqual(new RectD(212, 105, 100, 100), shifted.Rect);
        var box = new Annotation { Kind = AnnotationKind.Rectangle, Rect = new RectD(1, 2, 3, 4) };
        Assert.AreEqual(box.Offset(5, 6), box.Moved(5, 6));
        // 整个挪出去的往回拉 8 DIP，拉的也只是镜片
        var kept = lens.Moved(900, 0).Kept(Area, 1);
        Assert.AreEqual(392, kept.Rect.X);
        Assert.AreEqual(new PointD(60, 240), kept.From);
    }

    [TestMethod]
    public void HandlesAndResizing()
    {
        var lens = Lens(new(60, 240), new RectD(200, 100, 100, 100));
        var handles = lens.Handles(1);
        Assert.AreEqual(9, handles.Count);
        Assert.AreEqual((AnnotationHandle.Start, new PointD(60, 240)), handles[^1]);
        // 镜片盖着放大的那一块：没有放大处的手柄
        Assert.AreEqual(8, Lens(new(250, 150), new RectD(200, 100, 100, 100)).Handles(1).Count);
        var moved = lens.Resized(AnnotationHandle.Start, new(80, 260), false, 1, within: Area);
        Assert.AreEqual(new PointD(80, 260), moved.From);
        Assert.AreEqual(lens.Rect, moved.Rect);
        // 拖角：正的一直是正的；拖边只改那一边
        Assert.AreEqual(new RectD(200, 50, 150, 150), lens.Resized(AnnotationHandle.TopRight, new(350, 90), false, 1, within: Area).Rect);
        Assert.AreEqual(new RectD(200, 100, 150, 100), lens.Resized(AnnotationHandle.Right, new(350, 150), false, 1, within: Area).Rect);
        Assert.AreEqual(new PointD(60, 240), lens.Resized(AnnotationHandle.Right, new(350, 150), false, 1, within: Area).From);
    }

    [TestMethod]
    public void MagnifiesInsideTheArea()
    {
        // 三档是放大几倍：同一个 120 的镜片里放大的那块越来越小；贴着选区边的往里挪到放得满
        foreach (var (weight, side) in new[] { (0, 80.0), (1, 60.0), (2, 40.0) })
        {
            Assert.AreEqual(
                new RectD(200 - side / 2, 150 - side / 2, side, side),
                Lens(new(200, 150), new RectD(0, 0, 120, 120), weight).MagnifiedIn(Area));
        }

        var corner = Lens(new(4, 4), new RectD(200, 100, 120, 120));
        Assert.AreEqual(new RectD(0, 0, 60, 60), corner.MagnifiedIn(Area));
        Assert.IsTrue(corner.ShowsSource(Area));
        Assert.IsFalse(Lens(new(260, 160), new RectD(200, 100, 120, 120)).ShowsSource(Area), "镜片盖着放大的那一块");
        Assert.IsFalse(corner.ShowsSource(new RectD(100, 50, 300, 250)), "放大处在选区外");
        // 选中框、裁剪留不留只看镜片
        Assert.AreEqual(new RectD(198.5, 98.5, 123, 123), corner.Bounds(1));
    }

    [TestMethod]
    public void HitsTheLensShape()
    {
        var rect = new RectD(200, 100, 100, 100);
        var round = Lens(new(60, 240), rect);
        Assert.IsTrue(round.Contains(new PointD(250, 150), 1));
        Assert.IsTrue(round.Contains(new PointD(200, 150), 1));
        Assert.IsFalse(round.Contains(new PointD(203, 103), 1), "圆外面的角");
        Assert.IsTrue(Lens(new(60, 240), rect, option: 1).Contains(new PointD(203, 103), 1), "方的角上");
        Assert.IsFalse(round.Contains(new PointD(60, 240), 1), "放大处不算点中");
    }

    [TestMethod]
    public void KeyAndStyle()
    {
        Assert.AreEqual(("magnifier", false), ShotKeys.Matching('M', HotKeyModifiers.None, null));
        // 早就把别的动作改到 M 上的人，M 还是他设的那个
        Assert.AreEqual(
            ("pin", false), ShotKeys.Matching('M', HotKeyModifiers.None, new Dictionary<string, string> { ["pin"] = "M" }));
        Assert.AreEqual(AnnotationStyle.Default, AnnotationStyle.DefaultFor(AnnotationKind.Magnifier));
        CollectionAssert.AreEqual(new[] { "圆形", "方形" }, AnnotationKinds.OptionTitles(AnnotationKind.Magnifier));
        CollectionAssert.AreEqual(new[] { "1.5×", "2×", "3×" }, AnnotationKinds.WeightTitles(AnnotationKind.Magnifier));
        Assert.AreEqual(3, AnnotationStyle.Default.Stepped(1, AnnotationKind.Magnifier).Zoom);
        var saved = new Dictionary<string, string>();
        AnnotationStyle.Remember(saved, AnnotationKind.Magnifier, new AnnotationStyle(5, 2, 1));
        Assert.AreEqual(new AnnotationStyle(5, 2, 1), AnnotationStyle.Remembered(saved, AnnotationKind.Magnifier));
    }

    [TestMethod]
    public void UnknownToolsDropOnlyThemselves()
    {
        var items = new[]
        {
            Lens(new(5, 6), new RectD(40, 40, 30, 30)),
            new Annotation { Kind = AnnotationKind.Rectangle, Rect = new RectD(1, 2, 30, 40) },
        };
        var json = ShotHistoryRules.EncodeAnnotations(items.Select(item => ShotHistoryRules.ToData(item, 0, 0)).ToList())!;
        static List<Annotation> Read(string text) => ShotHistoryRules.DecodeAnnotations(text)
            .Select(item => ShotHistoryRules.FromData(item, 0, 0)).OfType<Annotation>().ToList();
        Assert.AreEqual(2, Read(json).Count);
        // 旧版本眼里的 magnifier 就是不认识的名字；字段类型变了的那条也只丢自己
        Assert.AreEqual(AnnotationKind.Rectangle, Read(json.Replace("magnifier", "hologram")).Single().Kind);
        Assert.AreEqual(AnnotationKind.Rectangle, Read(json.Replace("[[5,6]]", "[[\"5\",6]]")).Single().Kind);
    }

    [TestMethod]
    public void NudgesMergeOnlyWhenConsecutive()
    {
        // 照 mac nudgeRunMergesOnlyConsecutive
        var one = new Annotation { Kind = AnnotationKind.Rectangle, Rect = new RectD(0, 0, 50, 50) };
        var two = one with { Id = Guid.NewGuid() };
        var document = new AnnotationDocument();
        document.Load(new[] { one, two });
        Assert.IsTrue(document.Nudge(one.Moved(1, 0), 1000));
        Assert.IsTrue(document.Nudge(one.Moved(2, 0), 1900));
        Assert.AreEqual(1, document.UndoDepth);
        Assert.IsFalse(document.Nudge(one.Moved(2, 0), 1950), "挪不动了不算");
        Assert.IsTrue(document.Nudge(one.Moved(3, 0), 3000), "隔了 1 秒另起一步");
        Assert.AreEqual(2, document.UndoDepth);
        Assert.IsTrue(document.Nudge(two.Moved(1, 0), 3100), "换了一条另起一步");
        Assert.AreEqual(3, document.UndoDepth);
        document.Commit(document.Items.Select(item => item with { Style = item.Style with { Weight = 2 } }));
        Assert.IsTrue(document.Nudge(document.Find(two.Id)!.Moved(1, 0), 3200), "中间改过别的另起一步");
        Assert.AreEqual(5, document.UndoDepth);
        // 撤一下就回到挪之前；撤销之后接着挪也是新的一步
        document.Load(new[] { one });
        document.Nudge(one.Moved(1, 0), 5000);
        document.Nudge(one.Moved(2, 0), 5100);
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(one, document.Items[0]);
        document.Nudge(one.Moved(1, 0), 5200);
        Assert.AreEqual(1, document.UndoDepth);
        Assert.IsFalse(document.CanRedo);
    }
}
