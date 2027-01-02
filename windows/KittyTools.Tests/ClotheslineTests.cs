// PLAN-v35 D4 晾衣绳：排法（从两边往中间、中间留一段、屏幕窄时挂得少、最多 8 张）、卡片宽、该不该出来 / 收起、右键菜单。
// 期望值照搬 mac KittyToolsTests/ClotheslineTests.swift 里不涉及绳子物理的那几条（mac 的刘海留空、菜单栏那一条换成 Windows 的
// 固定中间段和屏幕最上沿）；菜单多了 Windows 的「全部存储」，少了 mac 的转文字（修剪 PLAN-v43 起有）。
// PLAN-v42 R217 R218（mac 晾衣绳重做 b489ebd7 c4fc7d0a 5c6a4d5a）：取下不换边、固定的排最前、按编号错落、大图的框、挪位置的弹簧
// （期望值照 mac sidesStayPutWhenACardLeaves / clipsScatterAndCardsHangUnderThem / dragAndPreviewGeometry / ropeBumpsStayOnTheirSegment /
// fallingLineLandsWithAJolt / cardsSlideToNewPlaces / motionFollowsTime）。块 4 复查 C1 C2：绳子的弧线（ropeSagsInTheMiddle）、
// 绕夹子的摆（caughtCardSwingsThenRests，Windows 静止角是 0、不飞过来所以横向速度是 0）也照 mac 搬。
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
        Assert.IsTrue(plan.Cards.All(card => card.Height == ClotheslineLayout.CardHeight));
        // 卡片跟着绳子垂下来：靠中间那张比靠边那张低
        Assert.IsTrue(plan.Cards[2].Y > plan.Cards[0].Y);
    }

    /// <summary>绳子两端固定、中间垂 RestSag（mac ropeSagsInTheMiddle）。</summary>
    [TestMethod]
    public void RopeSagsInTheMiddle()
    {
        Assert.AreEqual(0, ClotheslineLayout.Drop(0, 0, 600));
        Assert.AreEqual(0, ClotheslineLayout.Drop(600, 0, 600));
        Assert.AreEqual(ClotheslineLayout.RestSag(600), ClotheslineLayout.Drop(300, 0, 600), 1e-9);
        // mac 量出来的那条线：跨度 400 / 646 / 900 / 1292 真的绳子垂 50.4 / 66.3 / 86.5 / 116.5。RestSag 是 mac 照它拟合的直线
        // （min(span × 0.074 + 21, span × 0.25)，一字不差），mac 的 ropeSettlesIntoASag 也只要求和实测差 10% 以内（用户 2026-12-12 同意这样改）
        foreach (var (span, measured) in new[] { (400.0, 50.4), (646.0, 66.3), (900.0, 86.5), (1292.0, 116.5) })
        {
            Assert.AreEqual(measured, ClotheslineLayout.RestSag(span), ClotheslineLayout.RestSag(span) * 0.1, $"跨度 {span}");
        }
        Assert.IsTrue(ClotheslineLayout.RestSag(1200) > ClotheslineLayout.RestSag(600));
        Assert.IsTrue(ClotheslineLayout.PanelHeight(1512) >
                      ClotheslineLayout.RestSag((1512 - ClotheslineLayout.Gap) / 2) + ClotheslineLayout.CardHeight);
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
        const ClotheslineReveal whole = ClotheslineReveal.Whole;
        Assert.IsTrue(ClotheslineLayout.WantsShow(100, 0, monitor, whole));
        Assert.IsTrue(ClotheslineLayout.WantsShow(1919, 1, monitor, whole));
        Assert.IsFalse(ClotheslineLayout.WantsShow(100, 2, monitor, whole), "离上沿两个像素就不算");
        Assert.IsFalse(ClotheslineLayout.WantsShow(1920, 0, monitor, whole), "别的屏");
        // 副屏在主屏上面（负坐标）
        Assert.IsTrue(ClotheslineLayout.WantsShow(-500, -1080, new WorkArea(-1920, -1080, 0, 0), whole));
    }

    [TestMethod]
    public void ShowsOnTheChosenPartButNotUnderTheCapsule()
    {
        // 期望值照 mac ClotheslineTests.showsBesideTheNotchButNotOnTheIsland 里「没有刘海、没有活动」那几条：1512 宽，正中 756
        var monitor = new WorkArea(0, 0, 1512, 982);
        bool Shows(int x, ClotheslineReveal reveal, (int, int)? taken = null) => ClotheslineLayout.WantsShow(x, 0, monitor, reveal, taken);
        Assert.IsTrue(Shows(750, ClotheslineReveal.Left));
        Assert.IsFalse(Shows(760, ClotheslineReveal.Left));
        Assert.IsTrue(Shows(760, ClotheslineReveal.Right));
        Assert.IsFalse(Shows(750, ClotheslineReveal.Right));
        Assert.IsTrue(Shows(100, ClotheslineReveal.Whole) && Shows(1400, ClotheslineReveal.Whole));
        // 顶部胶囊占着 600–912：那一块归胶囊
        Assert.IsTrue(Shows(590, ClotheslineReveal.Left, (600, 912)));
        Assert.IsFalse(Shows(620, ClotheslineReveal.Left, (600, 912)));
        Assert.IsTrue(Shows(950, ClotheslineReveal.Right, (600, 912)));
        Assert.IsFalse(Shows(880, ClotheslineReveal.Right, (600, 912)));
        Assert.IsFalse(Shows(756, ClotheslineReveal.Whole, (600, 912)));
        foreach (var x in new[] { 5, 700, 756, 1500 })
        {
            Assert.IsFalse(Shows(x, ClotheslineReveal.Off), "不用悬停：哪儿都不出");
        }
    }

    [TestMethod]
    public void OnlyRestingCounts()
    {
        // 期望值照 mac：(704, 974) 离 (700, 970) 算停着，(707, 970) 不算
        Assert.IsTrue(ClotheslineLayout.IsResting(704, 974, 700, 970, 1));
        Assert.IsFalse(ClotheslineLayout.IsResting(707, 970, 700, 970, 1));
        Assert.IsTrue(ClotheslineLayout.IsResting(707, 970, 700, 970, 1.5), "6 是 DIP：150% 的屏上是 9 个像素");
    }

    [TestMethod]
    public void RevealSettingsAreNotTrusted()
    {
        Assert.AreEqual(ClotheslineReveal.Right, ClotheslineLayout.Reveal("right"));
        Assert.AreEqual(ClotheslineReveal.Whole, ClotheslineLayout.Reveal("whole"));
        Assert.AreEqual(ClotheslineReveal.Off, ClotheslineLayout.Reveal("off"));
        foreach (var other in new[] { "left", "middle", "乱写的", null })
        {
            Assert.AreEqual(ClotheslineReveal.Left, ClotheslineLayout.Reveal(other), "认不得的按默认的左半边");
        }

        Assert.AreEqual(300, ClotheslineLayout.RevealDelayMs(0.3));
        Assert.AreEqual(100, ClotheslineLayout.RevealDelayMs(0));
        Assert.AreEqual(3000, ClotheslineLayout.RevealDelayMs(99));
        Assert.AreEqual(300, ClotheslineLayout.RevealDelayMs(double.NaN));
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
        static ShelfCommand[][] Menu(ShotKind kind, bool saved = false, bool on = true, int shots = 1, bool kept = false, bool compressed = false)
            => ClotheslineLayout.Menu(kind, saved, on, shots, kept, compressed).Select(group => group.ToArray()).ToArray();

        static void Same(ShelfCommand[][] expected, ShelfCommand[][] actual)
        {
            Assert.AreEqual(expected.Length, actual.Length);
            for (var index = 0; index < expected.Length; index++)
            {
                CollectionAssert.AreEqual(expected[index], actual[index]);
            }
        }

        var line = new[] { ShelfCommand.Keep, ShelfCommand.Unpeg };
        // 截图：同 mac [改标注 拷贝 存储 共享 上传 钉图 在历史里看] [固定 取下] [从历史里删掉]
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Upload, ShelfCommand.Pin,
                ShelfCommand.History,
            },
            line, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Shot));
        // 固定着的那张是「取消固定」
        CollectionAssert.AreEqual(new[] { ShelfCommand.Unkeep, ShelfCommand.Unpeg }, Menu(ShotKind.Shot, kept: true)[1]);
        // 存过的多「在资源管理器中显示」
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Upload, ShelfCommand.Pin,
                ShelfCommand.Reveal, ShelfCommand.History,
            },
            line, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Shot, saved: true));
        // 挂着两张以上截图：多一节「全部存储」（Windows 先做了的）
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.Upload, ShelfCommand.Pin,
                ShelfCommand.History,
            },
            new[] { ShelfCommand.SaveAll }, line, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Scroll, shots: 3));
        // 录屏：拷贝 共享 上传 转 GIF 压缩 打开 修剪… 在资源管理器中显示 在历史里看（同 mac；mac 的转文字 Windows 没有）
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Copy, ShelfCommand.Share, ShelfCommand.Upload, ShelfCommand.Gif, ShelfCommand.Compress, ShelfCommand.Open,
                ShelfCommand.Trim, ShelfCommand.Reveal, ShelfCommand.History,
            },
            line, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Video, shots: 3));
        // 压缩出来的那段不再压（同 mac VideoJob.available）
        CollectionAssert.DoesNotContain(Menu(ShotKind.Video, compressed: true)[0], ShelfCommand.Compress);
        Assert.IsTrue(CompressionRules.IsCompressed(@"C:\Videos\录屏 2026-12-11 压缩版.mp4"));
        Assert.IsTrue(CompressionRules.IsCompressed(@"C:\Videos\录屏 压缩版 (2).mp4"));
        Assert.IsFalse(CompressionRules.IsCompressed(@"C:\Videos\录屏.mp4"));
        // 录音、GIF 没有转换那两样；录制的不算进「全部存储」
        Same(new[]
        {
            new[]
            {
                ShelfCommand.Copy, ShelfCommand.Share, ShelfCommand.Upload, ShelfCommand.Open, ShelfCommand.Reveal, ShelfCommand.History,
            },
            line, new[] { ShelfCommand.Forget },
        }, Menu(ShotKind.Audio));
        Assert.AreEqual(3, Menu(ShotKind.Gif, shots: 2).Length);
        // 截图功能关着（绳子本来就没了）不给上传、钉图
        CollectionAssert.AreEqual(
            new[] { ShelfCommand.Edit, ShelfCommand.Copy, ShelfCommand.Save, ShelfCommand.Share, ShelfCommand.History },
            Menu(ShotKind.Shot, on: false)[0]);
        CollectionAssert.DoesNotContain(Menu(ShotKind.Video, on: false)[0], ShelfCommand.Upload);
        Assert.AreEqual("全部存储（3 张）", ClotheslineLayout.Title(ShelfCommand.SaveAll, 3));
        // 名字：同一个动作全 App 一个叫法（同 mac）
        CollectionAssert.AreEqual(
            new[] { "改标注", "拷贝", "存储", "共享…", "上传并拷贝链接", "钉图", "在历史里看", "固定", "取下", "从历史里删掉" },
            Menu(ShotKind.Shot).SelectMany(group => group).Select(command => ClotheslineLayout.Title(command)).ToArray());
    }

    [TestMethod]
    public void SidesStayPutWhenACardLeaves()
    {
        var first = ClotheslineLayout.Plan(Photos(3), 1512);
        CollectionAssert.AreEqual(new[] { 0, 1, 0 }, first.Sides.ToArray());
        // 第一张取下：剩下的照原来那一边排（右边那张还在右边、左边那张往外挪到最左）
        var after = ClotheslineLayout.Plan(Photos(2), 1512, new int?[] { 1, 0 });
        CollectionAssert.AreEqual(new[] { 1, 0 }, after.Sides.ToArray());
        Assert.AreEqual(1512 - ClotheslineLayout.SideInset, after.Cards[0].Right);
        Assert.AreEqual(ClotheslineLayout.SideInset, after.Cards[1].X);
        // 再挂一张新的（没定边）：挂到张数少的那一边，一样多挂左边
        var next = ClotheslineLayout.Plan(Photos(3), 1512, new int?[] { 1, 0, null });
        CollectionAssert.AreEqual(new[] { 1, 0, 0 }, next.Sides.ToArray());
    }

    [TestMethod]
    public void KeptCardsComeFirst()
    {
        var pegged = new[] { "a", "b", "c", "d" };
        CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, ClotheslineLayout.Hangable(pegged, Array.Empty<string>()));
        CollectionAssert.AreEqual(new[] { "c", "a", "b", "d" }, ClotheslineLayout.Hangable(pegged, new[] { "c" }));
        // 固定的先后照固定的顺序；固定了但已经不挂着的不算
        CollectionAssert.AreEqual(new[] { "d", "b", "a", "c" }, ClotheslineLayout.Hangable(pegged, new[] { "d", "x", "b" }));
    }

    [TestMethod]
    public void ClipsScatterAndCardsHangStaggered()
    {
        var ids = Enumerable.Range(0, 40).Select(_ => Guid.NewGuid().ToString("D").ToUpperInvariant()).ToList();
        var clips = ids.Select(ClotheslineLayout.Clip).ToList();
        CollectionAssert.AreEqual(clips, ids.Select(ClotheslineLayout.Clip).ToList(), "同一张每次一样");
        Assert.IsTrue(clips.All(clip => Math.Abs(clip) <= ClotheslineLayout.ClipRange));
        Assert.IsTrue(clips.Any(clip => clip > 0.1) && clips.Any(clip => clip < -0.1));
        Assert.IsTrue(clips.Select(clip => Math.Round(clip * 100)).Distinct().Count() > 10, "散得太少");
        var hangs = ids.Select(ClotheslineLayout.Hang).ToList();
        Assert.IsTrue(hangs.All(hang => hang >= ClotheslineLayout.HangDrop + ClotheslineLayout.HangLow &&
                                        hang <= ClotheslineLayout.HangDrop + ClotheslineLayout.HangHigh));
        Assert.IsTrue(hangs.Max() - hangs.Min() > 6, "高低差得太少");
        // 大小写不同的同一个编号散得一样（按 GUID 的字节算）
        Assert.AreEqual(ClotheslineLayout.Scatter(ids[0]), ClotheslineLayout.Scatter(ids[0].ToLowerInvariant()));
        // 夹子挪了，卡片的位置不挪；卡片挂在夹子那一点的绳子下面、按它自己的高低（mac clipsScatterAndCardsHangUnderThem）
        var plain = ClotheslineLayout.Plan(Photos(1), 1512);
        var hung = ClotheslineLayout.Plan(Photos(1), 1512, clips: new[] { 0.2 }, hangs: new[] { 11.0 });
        var card = plain.Cards[0];
        Assert.AreEqual(card.X, hung.Cards[0].X);
        var (from, to) = ClotheslineLayout.Segment(0, 1512);
        var under = ClotheslineLayout.RopeTop + ClotheslineLayout.Drop(card.X + card.Width / 2 + 0.2 * card.Width, from, to) + 11;
        Assert.AreEqual(under, hung.Cards[0].Y, 0.001);
    }

    [TestMethod]
    public void PreviewFrame()
    {
        var visible = new RectD(0, 0, 1512, 900);
        var big = ClotheslineLayout.PreviewFrame(6000, 3000, 2, visible);
        Assert.AreEqual(1512 * 0.8, big.Width, 0.5);
        Assert.AreEqual(big.Width / 2, big.Height, 0.5);
        Assert.AreEqual(visible.X + visible.Width / 2, big.X + big.Width / 2, 0.5);
        Assert.AreEqual(visible.Y + visible.Height / 2, big.Y + big.Height / 2, 0.5);
        var small = ClotheslineLayout.PreviewFrame(200, 100, 2, visible);
        Assert.AreEqual(ClotheslineLayout.PreviewMinWidth, small.Width);
        Assert.AreEqual(ClotheslineLayout.PreviewMinHeight, small.Height);
    }

    /// <summary>悬停抬起：以夹子夹着的那一点为轴放大 3%，夹子和顶边不动（mac scaleEffect，锚点 (0.5 + clip, 0)）。</summary>
    [TestMethod]
    public void HoverLiftsAroundThePeg()
    {
        const string id = "0B6A2C3E-8E3B-4C1D-9B4A-2F6D3C5E7A11";
        var rest = new RectD(100, 40, 120, 92);
        Assert.AreEqual(rest, ClotheslineLayout.Lifted(rest, id, 0));
        var lifted = ClotheslineLayout.Lifted(rest, id, 1);
        Assert.AreEqual(120 * 1.03, lifted.Width, 1e-9);
        Assert.AreEqual(92 * 1.03, lifted.Height, 1e-9);
        Assert.AreEqual(rest.Y, lifted.Y);
        Assert.AreEqual(ClotheslineLayout.PinX(id, rest), ClotheslineLayout.PinX(id, lifted), 1e-9);
    }

    /// <summary>收起从那一刻的高度缓入滑走，不先跳到底（mac tuck：0.2 s easeIn，easeIn 走一半时间才走三成路）。</summary>
    [TestMethod]
    public void TucksAwayFromWhereItIs()
    {
        Assert.AreEqual(30, ClotheslineLayout.TuckHeight(30, 330, 0), 1e-6);
        Assert.AreEqual(124.607, ClotheslineLayout.TuckHeight(30, 330, 0.5), 0.01);
        Assert.AreEqual(330, ClotheslineLayout.TuckHeight(30, 330, 1), 1e-6);
    }

    /// <summary>结果角标：从 0.4 弹到 1（pop，冲过一点）、停 1.3 秒、缩回去淡掉，收完了没有。</summary>
    [TestMethod]
    public void BadgePopsStaysThenShrinks()
    {
        var start = ClotheslineBadge.Pose(0)!.Value;
        Assert.AreEqual(0.4, start.Scale, 1e-9);
        Assert.AreEqual(0, start.Opacity, 1e-9);
        var early = ClotheslineBadge.Pose(0.1)!.Value;
        Assert.AreEqual(0.8127, early.Scale, 0.001);
        Assert.AreEqual(0.6879, early.Opacity, 0.001);
        var full = ClotheslineBadge.Pose(1)!.Value;
        Assert.AreEqual(1, full.Scale, 1e-9);
        Assert.AreEqual(1, full.Opacity, 1e-9);
        var leaving = ClotheslineBadge.Pose(ClotheslineBadge.HoldSeconds + 0.1)!.Value;
        Assert.AreEqual(0.4 + 0.6 * (1 - 0.6879), leaving.Scale, 0.001);
        Assert.AreEqual(1 - 0.6879, leaving.Opacity, 0.001);
        Assert.IsNull(ClotheslineBadge.Pose(ClotheslineBadge.HoldSeconds + 0.5));
    }

    // ---- 挪位置的弹簧（ClotheslineMotion）

    private static int Run(ClotheslineMotion motion, Action? each = null)
    {
        var frames = 0;
        while (!motion.IsAtRest && frames < 600)
        {
            motion.Advance(1.0 / 60);
            each?.Invoke();
            frames++;
        }

        return frames;
    }

    [TestMethod]
    public void BumpsStayOnTheirSegmentAndSettle()
    {
        var motion = new ClotheslineMotion();
        motion.Release(300, 0);
        motion.Advance(0.05);
        Assert.IsTrue(motion.Offset(300, 0, 0, 646) < 0, "取下那儿先往上弹");
        Assert.AreEqual(0, motion.Offset(0, 0, 0, 646), 1e-9, "两端不动");
        Assert.AreEqual(0, motion.Offset(300, 1, 866, 1512), 1e-9, "另一段不动");
        Run(motion);
        Assert.IsTrue(motion.IsAtRest && motion.BumpCount == 0);

        // 挂上来那儿往下砸，再弹回、停
        var deepest = 0.0;
        var caught = new ClotheslineMotion();
        caught.Catch("a", 160, 200, 0);
        Assert.AreEqual(0, caught.Offset(200, 0, 0, 646), 1e-9);
        var frames = Run(caught, () => deepest = Math.Max(deepest, caught.Offset(200, 0, 0, 646)));
        // 砸的是夹子那一点（200），不是卡片左边（160）
        Assert.AreEqual(160, caught.X("a"));
        Assert.IsTrue(deepest > 2 && deepest <= ClotheslineMotion.Dip, $"最深压下去 {deepest}");
        Assert.IsTrue(frames < 180, $"{frames} 帧才停");
    }

    [TestMethod]
    public void FallingRowLandsWithAJolt()
    {
        var motion = new ClotheslineMotion();
        motion.Place("left", 100);
        motion.Place("right", 300);
        Assert.IsTrue(motion.IsAtRest);
        motion.StartFalling(220);
        Assert.AreEqual(220, motion.Lifted);
        Assert.IsFalse(motion.IsAtRest);
        motion.Advance(0.1);
        var early = 220 - motion.Lifted;
        motion.Advance(0.1);
        Assert.IsTrue(220 - motion.Lifted - early > early, "越掉越快");
        var landed = false;
        var deepest = 0.0;
        Run(motion, () =>
        {
            landed |= motion.Lifted == 0;
            deepest = Math.Max(deepest, motion.Offset(323, 0, 0, 646));
        });
        Assert.IsTrue(landed && motion.IsAtRest);
        Assert.IsTrue(deepest > 5 && deepest <= ClotheslineMotion.Sink, $"整排一沉 {deepest}");
    }

    /// <summary>
    /// 挂上来：卡片从正着开始摆、摆两三下一秒多就停、停在 0（Windows 静止不歪），至少摆 8°（mac caughtCardSwingsThenRests：
    /// 不是飞过来的照样摆一下、不小于 8°）；拷贝时轻晃一下，也会停。
    /// </summary>
    [TestMethod]
    public void CaughtCardSwingsThenRests()
    {
        var motion = new ClotheslineMotion();
        motion.Catch("a", 160, 200, 0);
        Assert.AreEqual(0, motion.Angle("a"));
        Assert.IsTrue(motion.Swinging("a"));
        motion.Advance(0.05);
        Assert.IsTrue(motion.Angle("a") < 0, "横向速度 0 的往右摆（逆时针，同 mac velocity .zero）");
        var swing = 0.0;
        var seconds = Run(motion, () => swing = Math.Max(swing, Math.Abs(motion.Angle("a")))) / 60.0;
        Assert.IsTrue(motion.IsAtRest && !motion.Swinging("a"));
        Assert.IsTrue(seconds > 1 && seconds < 3, $"摆了 {seconds} 秒");
        Assert.IsTrue(swing >= 8 * Math.PI / 180 && swing <= ClotheslineMotion.SwingMax + 0.002, $"最大摆幅 {swing * 180 / Math.PI}°");
        Assert.AreEqual(0, motion.Angle("a"), 0.001);

        motion.Nudge("a", ClotheslineMotion.CopyNudge);
        Assert.IsTrue(motion.Swinging("a"));
        var nudge = 0.0;
        Run(motion, () => nudge = Math.Max(nudge, Math.Abs(motion.Angle("a"))));
        Assert.IsTrue(nudge > 1 * Math.PI / 180 && nudge < 4 * Math.PI / 180, $"拷贝晃了 {nudge * 180 / Math.PI}°");
        Assert.IsTrue(motion.IsAtRest);
    }

    /// <summary>
    /// 飞过来的接住（mac catchCard 带速度，2026-12-15 照 mac 飞）：往左飞来往左摆、横向快的摆满 12°（不超过）；往下落得快的砸得深（夹在最小一半…Dip）。
    /// </summary>
    [TestMethod]
    public void TossedCardSwingsWithItsVelocity()
    {
        double Peak(ClotheslineMotion motion)
        {
            var peak = 0.0;
            Run(motion, () => peak = Math.Abs(motion.Angle("a")) > Math.Abs(peak) ? motion.Angle("a") : peak);
            return peak;
        }

        var fromRight = new ClotheslineMotion();
        fromRight.Catch("a", 160, 200, 0, velocityX: -600, velocityY: 400);
        fromRight.Advance(0.05);
        Assert.IsTrue(fromRight.Angle("a") > 0, "往左飞来（横向速度负）往左摆：角度为正");
        var left = Peak(fromRight);
        Assert.AreEqual(ClotheslineMotion.SwingMax, left, 0.6 * Math.PI / 180, $"横向快的摆满 12°，实际 {left * 180 / Math.PI}°");

        var fromLeft = new ClotheslineMotion();
        fromLeft.Catch("a", 160, 200, 0, velocityX: 600, velocityY: 400);
        Assert.IsTrue(Peak(fromLeft) < 0, "往右飞来往右摆");

        double Deepest(double velocityY)
        {
            var motion = new ClotheslineMotion();
            motion.Catch("a", 160, 200, 0, velocityX: 0, velocityY: velocityY);
            var deepest = 0.0;
            Run(motion, () => deepest = Math.Max(deepest, motion.Offset(200, 0, 0, 400)));
            return deepest;
        }

        var soft = Deepest(0);
        var hard = Deepest(900);
        Assert.IsTrue(hard > soft * 1.6 && hard <= ClotheslineMotion.Dip, $"落得快砸得深：{soft} → {hard}");
        Assert.AreEqual(soft, Deepest(100), 0.001, "往下的速度慢于 150 按最小的一半砸");
    }

    /// <summary>出来到位那一下挂着的卡左右交替晃（mac fallingLineLandsWithAJolt 的 swings）；沿绳子滑过去被带着晃一点（cardsSlideToNewPlaces）。</summary>
    [TestMethod]
    public void LandingAndSlidingSwingTheCards()
    {
        var motion = new ClotheslineMotion();
        motion.Place("left", 100);
        motion.Place("right", 300);
        motion.StartFalling(220);
        var swings = new[] { 0.0, 0.0 };
        Run(motion, () =>
        {
            if (swings[0] == 0 && Math.Abs(motion.Angle("left")) > 0.001)
            {
                swings = new[] { motion.Angle("left"), motion.Angle("right") };
            }
        });
        Assert.IsTrue(swings[0] * swings[1] < 0, "两张往两边晃");

        var sliding = new ClotheslineMotion();
        sliding.Place("a", 300);
        sliding.Place("a", 150);
        var swing = 0.0;
        Run(sliding, () => swing = Math.Max(swing, Math.Abs(sliding.Angle("a"))));
        Assert.IsTrue(swing > 0.005 && swing <= ClotheslineMotion.SwingLimit, $"滑过去被带着晃 {swing}");
        Assert.AreEqual(0.65, ClotheslineMotion.FirstPeak, 0.02);
    }

    [TestMethod]
    public void CardsSlideToNewPlacesAndFollowTime()
    {
        var motion = new ClotheslineMotion();
        motion.Place("a", 300);
        motion.Place("a", 150);
        Assert.AreEqual(300, motion.X("a"));
        Run(motion);
        Assert.AreEqual(150, motion.X("a")!.Value, 0.1);
        // 换了一边的直接摆过去
        motion.Place("a", 1200);
        motion.Snap("a");
        Assert.AreEqual(1200, motion.X("a"));
        // 只留这几张
        motion.Keep(Array.Empty<string>());
        Assert.AreEqual(0, motion.Count);

        // 按真过去的时间走：一帧 1/30 秒和两帧 1/60 秒走到差不多同一个地方；卡了很久一帧最多补 MaxFrame
        var slow = new ClotheslineMotion();
        slow.Place("b", 0);
        slow.Place("b", 400);
        var fast = new ClotheslineMotion();
        fast.Place("b", 0);
        fast.Place("b", 400);
        for (var index = 0; index < 15; index++)
        {
            slow.Advance(1.0 / 30);
        }

        for (var index = 0; index < 30; index++)
        {
            fast.Advance(1.0 / 60);
        }

        Assert.AreEqual(slow.X("b")!.Value, fast.X("b")!.Value, 1e-6);
        var stuck = new ClotheslineMotion();
        stuck.StartFalling(1000);
        stuck.Advance(5);
        Assert.IsTrue(stuck.Lifted > 1000 - ClotheslineMotion.Gravity * ClotheslineMotion.MaxFrame);
        // 跑到静止
        stuck.Settle();
        Assert.IsTrue(stuck.IsAtRest);
    }

    /// <summary>停在卡片 / 钉图上临时接键盘的条件（mac HoverKeyPanel.takesKeyboard，块 4 复查 A17 C12 A4 三处共用）。</summary>
    [TestMethod]
    public void HoverKeysTakeOnlyWhenQuietAndUnderPointer()
    {
        // mac HoverKeyPanel.takesKeyboard
        Assert.IsTrue(HoverKeys.Takes(allowed: true, underPointer: true, msSinceKey: 1000, keyboardInOwnWindow: false));
        Assert.IsFalse(HoverKeys.Takes(allowed: true, underPointer: true, msSinceKey: 999, keyboardInOwnWindow: false));
        Assert.IsFalse(HoverKeys.Takes(allowed: true, underPointer: false, msSinceKey: 5000, keyboardInOwnWindow: false));
        Assert.IsFalse(HoverKeys.Takes(allowed: true, underPointer: true, msSinceKey: 5000, keyboardInOwnWindow: true));
        Assert.IsFalse(HoverKeys.Takes(allowed: false, underPointer: true, msSinceKey: 5000, keyboardInOwnWindow: false));
    }
}
