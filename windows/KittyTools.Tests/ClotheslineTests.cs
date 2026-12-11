// PLAN-v35 D4 晾衣绳：排法（从两边往中间、中间留一段、屏幕窄时挂得少、最多 8 张）、卡片宽、该不该出来 / 收起、右键菜单。
// 期望值照搬 mac KittyToolsTests/ClotheslineTests.swift 里不涉及绳子物理的那几条（mac 的刘海留空、菜单栏那一条换成 Windows 的
// 固定中间段和屏幕最上沿）；菜单多了 Windows 的「全部存储」，少了 mac 的转文字（修剪 PLAN-v43 起有）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ClotheslineTests
{
    /// <summary>一张 4:3 的图。</summary>
    private static readonly (int Width, int Height) Photo = (1600, 1200);

    private static List<(int Width, int Height)> Photos(int count) => Enumerable.Repeat(Photo, count).ToList();

    [TestMethod]
    public void CardsHangFromBothEndsAndLeaveTheMiddleAlone()
    {
        const double width = 1512;
        var plan = ClotheslineLayout.Plan(Photos(4), width);
        Assert.AreEqual(4, plan.Cards.Count);
        // 一、三在左边（从左往右），二、四在右边（从右往左）
        Assert.AreEqual(ClotheslineLayout.SideInset, plan.Cards[0].X);
        Assert.IsTrue(plan.Cards[2].X > plan.Cards[0].X);
        Assert.AreEqual(width - ClotheslineLayout.SideInset, plan.Cards[1].Right);
        Assert.IsTrue(plan.Cards[3].Right < plan.Cards[1].Right);
        // 中间那一段（顶部提示胶囊的位置）空着
        var holeLeft = (width - ClotheslineLayout.Gap) / 2;
        var holeRight = holeLeft + ClotheslineLayout.Gap;
        Assert.IsTrue(plan.Cards.All(card => card.Right <= holeLeft || card.X >= holeRight));
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, plan.Indices.ToArray());
        // 一条直线：都顶着这一排的上沿、一样高
        Assert.IsTrue(plan.Cards.All(card => card.Y == 0 && card.Height == ClotheslineLayout.CardHeight));
    }

    [TestMethod]
    public void CapacityFollowsTheScreenWidth()
    {
        var twelve = Photos(12);
        Assert.AreEqual(ClotheslineLayout.MaxCards, ClotheslineLayout.Fits(twelve, 3008));
        var narrow = ClotheslineLayout.Fits(twelve, 1280);
        Assert.IsTrue(narrow > 0 && narrow < ClotheslineLayout.MaxCards, $"1280 宽挂了 {narrow} 张");
        // 太窄了（整块屏比中间那一段还小）：一张都挂不上，也不崩
        Assert.AreEqual(0, ClotheslineLayout.Plan(twelve, 200).Cards.Count);
    }

    [TestMethod]
    public void NarrowScreenSkipsWhatDoesNotFitButKeepsIndices()
    {
        // 一边只放得下一张宽的：第 3 张（宽的）两边都放不下就跳过，第 4 张（窄的）还能挂上——按下标配对，不按先后硬配（mac B9）
        var sizes = new List<(int Width, int Height)> { (1800, 920), (1800, 920), (1800, 920), (640, 920) };
        // 816 宽：每边 (816 − 220) / 2 = 298，减去离边 44 只放得下一张 180 宽的，剩下的 64 宽的那张还挂得上
        var plan = ClotheslineLayout.Plan(sizes, 816);
        CollectionAssert.AreEqual(new[] { 0, 1, 3 }, plan.Indices.ToArray());
    }

    [TestMethod]
    public void CardWidthFollowsTheImageButIsClamped()
    {
        Assert.AreEqual(Math.Round(ClotheslineLayout.CardHeight * 4 / 3, MidpointRounding.AwayFromZero), ClotheslineLayout.CardWidth(1600, 1200));
        Assert.AreEqual(ClotheslineLayout.MinCardWidth, ClotheslineLayout.CardWidth(1200, 9000));
        Assert.AreEqual(ClotheslineLayout.MaxCardWidth, ClotheslineLayout.CardWidth(5000, 300));
        Assert.AreEqual(ClotheslineLayout.CardHeight, ClotheslineLayout.CardWidth(0, 0));
    }

    [TestMethod]
    public void ShowsOnTheTopEdgeOnly()
    {
        var monitor = new WorkArea(0, 0, 1920, 1080);
        Assert.IsTrue(ClotheslineLayout.WantsShow(100, 0, monitor));
        Assert.IsTrue(ClotheslineLayout.WantsShow(1919, 1, monitor));
        Assert.IsFalse(ClotheslineLayout.WantsShow(100, 2, monitor), "离上沿两个像素就不算");
        Assert.IsFalse(ClotheslineLayout.WantsShow(1920, 0, monitor), "别的屏");
        // 副屏在主屏上面（负坐标）
        Assert.IsTrue(ClotheslineLayout.WantsShow(-500, -1080, new WorkArea(-1920, -1080, 0, 0)));
    }

    [TestMethod]
    public void KeepsOpenNearTheRowThenLingers()
    {
        var monitor = new WorkArea(0, 0, 1920, 1080);
        // 卡片底在 108：上沿到 112 这一整条都算（卡片之间的缝、卡片上面的缝也算）
        Assert.IsTrue(ClotheslineLayout.KeepsOpen(10, 0, monitor, 108));
        Assert.IsTrue(ClotheslineLayout.KeepsOpen(960, 50, monitor, 108));
        Assert.IsTrue(ClotheslineLayout.KeepsOpen(960, 112, monitor, 108));
        Assert.IsFalse(ClotheslineLayout.KeepsOpen(960, 113, monitor, 108));
        Assert.IsFalse(ClotheslineLayout.KeepsOpen(2000, 50, monitor, 108));

        // 离开满 0.4 秒才收（同 mac Linger）
        var linger = new ClotheslineLinger();
        var hides = new[]
        {
            linger.Update(true, 100_000), linger.Update(false, 100_000), linger.Update(false, 100_300), linger.Update(false, 100_400),
        };
        CollectionAssert.AreEqual(new[] { false, false, false, true }, hides);
        // 回来了就重新算
        linger = new ClotheslineLinger();
        hides = new[]
        {
            linger.Update(false, 200_000), linger.Update(true, 200_500), linger.Update(false, 200_500), linger.Update(false, 200_800),
        };
        CollectionAssert.AreEqual(new[] { false, false, false, false }, hides);
    }

    [TestMethod]
    public void CardMenu()
    {
        static ShelfCommand[][] Menu(ShotKind kind, bool saved = false, bool on = true, int shots = 1)
            => ClotheslineLayout.Menu(kind, saved, on, shots).Select(group => group.ToArray()).ToArray();

        static void Same(ShelfCommand[][] expected, ShelfCommand[][] actual)
        {
            Assert.AreEqual(expected.Length, actual.Length);
            for (var index = 0; index < expected.Length; index++)
            {
                CollectionAssert.AreEqual(expected[index], actual[index]);
            }
        }

        // 截图：同 mac [改标注 拷贝 存储 共享 钉图 在历史里看] [取下] [从历史里删掉]
        Same(new[]
        {
            new[] { ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Pin, ShelfCommand.History },
            new[] { ShelfCommand.Unpeg }, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Shot));
        // 存过的多「在资源管理器中显示」
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Pin, ShelfCommand.Reveal,
                ShelfCommand.History,
            },
            new[] { ShelfCommand.Unpeg }, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Shot, saved: true));
        // 挂着两张以上截图：多一节「全部存储」（Windows 先做了的）
        Same(new[]
        {
            new[] { ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Pin, ShelfCommand.History },
            new[] { ShelfCommand.SaveAll }, new[] { ShelfCommand.Unpeg }, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Scroll, shots: 3));
        // 录屏：拷贝 共享 转 GIF 压缩 打开 修剪… 在资源管理器中显示 在历史里看（同 mac；mac 的转文字 Windows 没有）
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Copy, ShelfCommand.Share, ShelfCommand.Gif, ShelfCommand.Compress, ShelfCommand.Open, ShelfCommand.Trim,
                ShelfCommand.Reveal, ShelfCommand.History,
            },
            new[] { ShelfCommand.Unpeg }, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Video, shots: 3));
        // 录音、GIF 没有转换那两样；录制的不算进「全部存储」
        Same(new[]
        {
            new[] { ShelfCommand.Copy, ShelfCommand.Share, ShelfCommand.Open, ShelfCommand.Reveal, ShelfCommand.History },
            new[] { ShelfCommand.Unpeg }, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Audio));
        Assert.AreEqual(3, Menu(ShotKind.Gif, shots: 2).Length);
        // 截图功能关着（绳子本来就没了）不给钉图
        Assert.IsFalse(Menu(ShotKind.Shot, on: false)[0].Contains(ShelfCommand.Pin));
        Assert.AreEqual("全部存储（3 张）", ClotheslineLayout.Title(ShelfCommand.SaveAll, 3));
    }
}
