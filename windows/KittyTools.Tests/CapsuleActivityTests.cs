// 顶部胶囊的活动（PLAN-v34）：读数、先后、换下一个，正在播放的进度、上不上胶囊、跳到哪、拖过之后先顶着、封面取色、颜色三档。
// 期望值照搬 mac IslandActivityTests（readings / wingReadings / top）和 NowPlayingTests（position / seeking / holding / artworkTint / wings / decode）。
// 收着那一行的标题、详情最宽多少（PLAN-v45，NoticeRules.RowRoom）照 mac LocalizationTests.islandRowFits（mac 量真字，这里给量好的宽）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class CapsuleActivityTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);

    private static MediaSnapshot Snapshot(
        double? elapsed = 10, bool timestamp = true, double rate = 1, bool playing = true, double? duration = 240, bool canSeek = true)
        => new()
        {
            Title = "歌", Artist = "人", Elapsed = elapsed, Timestamp = timestamp ? Now : null, Rate = rate, IsPlaying = playing,
            Duration = duration, CanSeek = canSeek, CanPrevious = true, CanNext = true,
        };

    /// <summary>右边的字：计时同录制条，倒数往上取整、到 0 停住，百分比取整、夹在 0–100；最后 1 分钟变色（mac readings）。</summary>
    [TestMethod]
    public void Readings()
    {
        string? Reading(CapsuleReading reading) => CapsuleActivities.Reading(reading, Now);
        Assert.AreEqual("0:42", Reading(CapsuleReading.Since(Now.AddSeconds(-42))));
        Assert.AreEqual("1:02:03", Reading(CapsuleReading.Since(Now.AddSeconds(-3723))));
        Assert.AreEqual("0:00", Reading(CapsuleReading.Since(Now.AddSeconds(5))));
        Assert.AreEqual("9:42", Reading(CapsuleReading.Until(Now.AddSeconds(581.2))));
        Assert.AreEqual("0:00", Reading(CapsuleReading.Until(Now.AddSeconds(-3))));
        bool Closing(double seconds) => CapsuleActivities.IsClosing(CapsuleReading.Until(Now.AddSeconds(seconds)), Now);
        Assert.IsTrue(Closing(60) && Closing(0.5));
        Assert.IsFalse(Closing(60.5) || Closing(0) || Closing(-3));
        Assert.IsFalse(CapsuleActivities.IsClosing(CapsuleReading.Since(Now), Now));
        Assert.AreEqual("37%", Reading(CapsuleReading.Of(0.376)));
        Assert.AreEqual("100%", Reading(CapsuleReading.Of(1.4)));
        Assert.AreEqual("1 小时", Reading(CapsuleReading.Fixed("1 小时")));
        Assert.IsNull(Reading(default));
        Assert.IsTrue(CapsuleReading.Since(Now).Ticks && CapsuleReading.Until(Now).Ticks);
        Assert.IsFalse(CapsuleReading.Of(0.3).Ticks || CapsuleReading.Fixed("0:42").Ticks);
    }

    /// <summary>胶囊两边的字：倒数一小时以上「N小时」（往下取整），10 分钟以上「N分」（往上取整），最后 10 分钟按秒；正计时、百分比不变（mac wingReadings）。</summary>
    [TestMethod]
    public void WingReadings()
    {
        string? Wing(CapsuleReading reading) => CapsuleActivities.WingReading(reading, Now);
        Assert.AreEqual("4小时", Wing(CapsuleReading.Until(Now.AddSeconds(4 * 3600 + 3599))));
        Assert.AreEqual("1小时", Wing(CapsuleReading.Until(Now.AddSeconds(3600))));
        Assert.AreEqual("60分", Wing(CapsuleReading.Until(Now.AddSeconds(3599))));
        Assert.AreEqual("42分", Wing(CapsuleReading.Until(Now.AddSeconds(2520))));
        Assert.AreEqual("11分", Wing(CapsuleReading.Until(Now.AddSeconds(600.5))));
        Assert.AreEqual("10:00", Wing(CapsuleReading.Until(Now.AddSeconds(600))));
        Assert.AreEqual("9:42", Wing(CapsuleReading.Until(Now.AddSeconds(581.2))));
        Assert.AreEqual("15小时", Wing(CapsuleReading.Until(Now.AddSeconds(15 * 3600))));
        Assert.AreEqual("1:02:03", Wing(CapsuleReading.Since(Now.AddSeconds(-3723))));
        Assert.AreEqual("37%", Wing(CapsuleReading.Of(0.376)));
        // 卡片、读屏用的精确那份不变
        Assert.AreEqual("1:00:00", CapsuleActivities.Reading(CapsuleReading.Until(Now.AddSeconds(3600)), Now));
    }

    /// <summary>露哪一个：类别要紧的先（录制 &gt; 提醒 &gt; 正在播放），同一类后开始的先；上不了胶囊的（暂停久了的歌）不露（mac top）。</summary>
    [TestMethod]
    public void TopPicksMostUrgent()
    {
        var early = Now.AddMinutes(-10);
        Assert.IsNull(CapsuleActivities.Top(Array.Empty<CapsuleSlot>()));
        Assert.AreEqual("录屏", CapsuleActivities.Top(new[]
        {
            new CapsuleSlot("歌", CapsuleActivityKind.Media, Now), new CapsuleSlot("录屏", CapsuleActivityKind.Record, early),
            new CapsuleSlot("提醒", CapsuleActivityKind.Reminder, Now),
        }));
        Assert.AreEqual("提醒", CapsuleActivities.Top(new[]
        {
            new CapsuleSlot("歌", CapsuleActivityKind.Media, Now), new CapsuleSlot("提醒", CapsuleActivityKind.Reminder, early),
        }));
        Assert.AreEqual("晚", CapsuleActivities.Top(new[]
        {
            new CapsuleSlot("早", CapsuleActivityKind.Record, early), new CapsuleSlot("晚", CapsuleActivityKind.Record, Now),
        }));
        Assert.IsNull(CapsuleActivities.Top(new[] { new CapsuleSlot("歌", CapsuleActivityKind.Media, Now, OnWings: false) }));
        // 文件暂存最不要紧：有别的活动时让给它们（PLAN-v57 R321）
        Assert.AreEqual("歌", CapsuleActivities.Top(new[]
        {
            new CapsuleSlot("暂存", CapsuleActivityKind.Shelf, Now), new CapsuleSlot("歌", CapsuleActivityKind.Media, early),
        }));
    }

    /// <summary>换下一个：照先后轮，轮完回到第一个；往回滚倒着轮；只有一个不换；现在这个没了从第一个开始。上不了胶囊的也轮得到（mac rotate）。</summary>
    [TestMethod]
    public void NextRotatesAndWraps()
    {
        var slots = new[]
        {
            new CapsuleSlot("歌", CapsuleActivityKind.Media, Now, OnWings: false), new CapsuleSlot("录屏", CapsuleActivityKind.Record, Now),
            new CapsuleSlot("提醒", CapsuleActivityKind.Reminder, Now),
        };
        Assert.AreEqual("提醒", CapsuleActivities.Next(slots, "录屏"));
        Assert.AreEqual("歌", CapsuleActivities.Next(slots, "提醒"));
        Assert.AreEqual("录屏", CapsuleActivities.Next(slots, "歌"));
        Assert.AreEqual("歌", CapsuleActivities.Next(slots, "录屏", step: -1));
        Assert.AreEqual("录屏", CapsuleActivities.Next(slots, "没了"));
        Assert.IsNull(CapsuleActivities.Next(new[] { slots[1] }, "录屏"));
        Assert.IsNull(CapsuleActivities.Next(Array.Empty<CapsuleSlot>(), null));
    }

    /// <summary>进度：在播且速率 &gt; 0 才往前走，夹在 0–时长（mac position）。</summary>
    [TestMethod]
    public void MediaPosition()
    {
        var at = Now.AddSeconds(30);
        Assert.AreEqual(40, MediaRules.Position(Snapshot(), at));
        Assert.AreEqual(70, MediaRules.Position(Snapshot(rate: 2), at));
        Assert.AreEqual(10, MediaRules.Position(Snapshot(playing: false), at));
        Assert.AreEqual(10, MediaRules.Position(Snapshot(rate: 0), at));
        Assert.AreEqual(20, MediaRules.Position(Snapshot(duration: 20), at));
        Assert.AreEqual(40, MediaRules.Position(Snapshot(duration: null), at));
        Assert.AreEqual(10, MediaRules.Position(Snapshot(timestamp: false), at));
        Assert.IsNull(MediaRules.Position(Snapshot(elapsed: null), at));
    }

    /// <summary>进度条：跳到的秒数夹进这一首，不支持跳、没有时长就跳不了；位置换成 0–1；右边写还剩多久（mac seeking）。</summary>
    [TestMethod]
    public void MediaSeeking()
    {
        Assert.AreEqual(100, MediaRules.SeekTarget(100, Snapshot()));
        Assert.AreEqual(0, MediaRules.SeekTarget(-5, Snapshot()));
        Assert.AreEqual(240, MediaRules.SeekTarget(999, Snapshot()));
        Assert.IsNull(MediaRules.SeekTarget(100, Snapshot(canSeek: false)));
        Assert.IsNull(MediaRules.SeekTarget(100, Snapshot(duration: null)));
        Assert.IsNull(MediaRules.SeekTarget(100, Snapshot(duration: 0)));
        Assert.IsNull(MediaRules.SeekTarget(double.NaN, Snapshot()));
        Assert.AreEqual(0.25, MediaRules.Fraction(60, 240));
        Assert.AreEqual(1, MediaRules.Fraction(999, 240));
        Assert.AreEqual(0, MediaRules.Fraction(-1, 240));
        Assert.AreEqual(0, MediaRules.Fraction(10, 0));
        Assert.AreEqual("-0:55", MediaRules.Remaining(185, 240));
        Assert.AreEqual("-0:00", MediaRules.Remaining(240, 240));
        Assert.AreEqual("-0:00", MediaRules.Remaining(999, 240));
        Assert.AreEqual("99:59:59", MediaRules.Clock(1e20));
        Assert.AreEqual("0:00", MediaRules.Clock(double.PositiveInfinity));
        Assert.AreEqual("0:00", MediaRules.Clock(-5));
    }

    /// <summary>拖过进度条：播放器还没报回新位置时先顶着跳到的位置，报到附近、换了歌、过了 2 秒照它报的（mac holding）。</summary>
    [TestMethod]
    public void MediaHoldsAfterSeek()
    {
        var served = Snapshot();
        var hold = new MediaHold(200, Now, "歌");
        var later = Now.AddSeconds(1);
        var held = MediaRules.Holding(hold, served, later)!;
        Assert.AreEqual(200, held.Elapsed);
        Assert.AreEqual(Now, held.Timestamp);
        Assert.AreEqual(201, MediaRules.Position(held, later));
        // 先到的一条是旧位置配新时间：还顶着
        var stale = Snapshot(elapsed: 40) with { Timestamp = Now.AddSeconds(0.1) };
        Assert.AreEqual(200, MediaRules.Holding(hold, stale, later)!.Elapsed);
        // 报到了附近：照它的
        var reported = Snapshot(elapsed: 199) with { Timestamp = Now.AddSeconds(0.2) };
        Assert.AreEqual(reported, MediaRules.Holding(hold, reported, later));
        // 暂停着跳：停在跳到的地方
        Assert.AreEqual(200, MediaRules.Position(MediaRules.Holding(hold, Snapshot(rate: 0, playing: false), later)!, later));
        // 换了歌、到点了、没有在播的、没跳过
        var other = served with { Title = "另一首" };
        Assert.AreEqual(other, MediaRules.Holding(hold, other, later));
        Assert.AreEqual(served, MediaRules.Holding(hold, served, Now.AddSeconds(MediaRules.HoldSeconds)));
        Assert.IsNull(MediaRules.Holding(hold, null, Now));
        Assert.AreEqual(served, MediaRules.Holding(null, served, Now));
    }

    /// <summary>上胶囊：在播；从在播变成暂停还不到 30 秒；一打开就是暂停着的不上（mac wings）。</summary>
    [TestMethod]
    public void MediaShowsOnWings()
    {
        Assert.IsTrue(MediaRules.ShowsOnWings(true, null));
        Assert.IsFalse(MediaRules.ShowsOnWings(false, null));
        Assert.IsTrue(MediaRules.ShowsOnWings(false, TimeSpan.FromSeconds(10)));
        Assert.IsFalse(MediaRules.ShowsOnWings(false, MediaRules.PausedLinger));
    }

    /// <summary>系统给的值收拾一遍：字截短，时长、进度是负的 / 超上限 / 不是有限数的不要，速率夹住（mac decode）。</summary>
    [TestMethod]
    public void MediaSanitized()
    {
        var clean = MediaRules.Sanitized(Snapshot(elapsed: -3) with { Title = new string('长', 500) });
        Assert.AreEqual(200, clean.Title.Length);
        Assert.IsNull(clean.Elapsed);
        Assert.AreEqual(240, clean.Duration);
        var huge = MediaRules.Sanitized(Snapshot(elapsed: 1e19, duration: 1e20, rate: 1e9));
        Assert.IsNull(huge.Duration);
        Assert.IsNull(huge.Elapsed);
        Assert.AreEqual(MediaRules.MaxRate, huge.Rate);
        Assert.AreEqual(1, MediaRules.Sanitized(Snapshot(rate: double.NaN)).Rate);
    }

    /// <summary>放歌的程序名：exe 去掉后缀，商店应用取包名最后一段；第二行「艺人 · 程序」缺哪个不写哪个。</summary>
    [TestMethod]
    public void MediaAppLabelAndByline()
    {
        Assert.AreEqual("Spotify", MediaRules.AppLabel("Spotify.exe"));
        Assert.AreEqual("ZuneMusic", MediaRules.AppLabel("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic"));
        Assert.AreEqual("chrome", MediaRules.AppLabel("chrome"));
        Assert.AreEqual("MSEdge", MediaRules.AppLabel("MSEdge"));
        Assert.IsNull(MediaRules.AppLabel(""));
        Assert.IsNull(MediaRules.AppLabel(null));
        Assert.AreEqual("人 · Spotify", MediaRules.Byline(Snapshot() with { App = "Spotify" }));
        Assert.AreEqual("Spotify", MediaRules.Byline(Snapshot() with { Artist = null, App = "Spotify" }));
        Assert.AreEqual("人", MediaRules.Byline(Snapshot()));
    }

    /// <summary>封面的主色：鲜艳的那一块赢，收拾成黑底上看得清的；黑白封面没有主色（mac artworkTint）。</summary>
    [TestMethod]
    public void ArtworkTint()
    {
        static byte[] Pixels(params (byte R, byte G, byte B, int Count)[] colors)
            => colors.SelectMany(color => Enumerable.Range(0, color.Count).SelectMany(_ => new[] { color.R, color.G, color.B, (byte)255 })).ToArray();

        var red = MediaRules.Dominant(Pixels((255, 0, 0, 16)))!.Value;
        Assert.AreEqual(0, red.Hue);
        Assert.AreEqual(0.8, red.Saturation);
        Assert.AreEqual(1, red.Brightness);
        var navy = MediaRules.Dominant(Pixels((20, 30, 110, 16)))!.Value;
        Assert.AreEqual(0.648, navy.Hue, 0.01);
        Assert.AreEqual(0.55, navy.Saturation);
        Assert.AreEqual(1, navy.Brightness);
        Assert.AreEqual(0.9, MediaRules.Dominant(Pixels((10, 90, 30, 16)))!.Value.Brightness);
        var reds = MediaRules.Dominant(Pixels((255, 0, 20, 20), (255, 20, 0, 20), (0, 0, 255, 30)))!.Value;
        Assert.IsTrue(reds.Hue < 0.02 || reds.Hue > 0.98);
        Assert.AreEqual(0.0915, MediaRules.Dominant(Pixels((128, 128, 128, 80), (255, 140, 0, 20)))!.Value.Hue, 0.01);
        Assert.AreEqual(0, MediaRules.Dominant(Pixels((255, 0, 0, 30), (0, 0, 255, 20)))!.Value.Hue);
        Assert.IsNull(MediaRules.Dominant(Pixels((200, 200, 200, 8), (30, 30, 30, 8))));
        Assert.IsNull(MediaRules.Dominant(Pixels((0, 0, 0, 16))));
        Assert.IsNull(MediaRules.Dominant(Array.Empty<byte>()));
        Assert.AreEqual(0.5, MediaRules.Dominant(Pixels((255, 190, 190, 16)))!.Value.Saturation);
    }

    /// <summary>颜色三档（mac tint）：封面的颜色（没有就是 null = 强调色）/ 强调色 / 白；HSB 换成 RGB。</summary>
    [TestMethod]
    public void MediaTint()
    {
        Assert.AreEqual(0x123456u, MediaRules.Tint(0x123456, "artwork"));
        Assert.IsNull(MediaRules.Tint(null, "artwork"));
        Assert.IsNull(MediaRules.Tint(0x123456, "accent"));
        Assert.AreEqual(0xFFFFFFu, MediaRules.Tint(0x123456, "white"));
        Assert.AreEqual(0x123456u, MediaRules.Tint(0x123456, "认不出"));
        CollectionAssert.AreEqual(new[] { "artwork", "accent", "white" }, MediaRules.Colors);
        Assert.AreEqual(0xFF0000u, MediaRules.FromHsb(0, 1, 1));
        Assert.AreEqual(0x00FF00u, MediaRules.FromHsb(1.0 / 3, 1, 1));
        Assert.AreEqual(0x0000FFu, MediaRules.FromHsb(2.0 / 3, 1, 1));
        Assert.AreEqual(0xFFFFFFu, MediaRules.FromHsb(0.5, 0, 1));
        Assert.AreEqual(0xFF3333u, MediaRules.FromHsb(0, 0.8, 1));
    }

    /// <summary>
    /// 顶部胶囊收着那一行（mac LocalizationTests.islandRowFits）：放得下时标题不限、详情 280；英文长标题加详情、按钮放不下时截短，
    /// 整行不超过 460；挂着的提醒两个按钮都算进去，整行照样不超过。
    /// </summary>
    [TestMethod]
    public void IslandRowFits()
    {
        Assert.AreEqual(((double?)null, 280.0), NoticeRules.RowRoom(100, 170, new[] { 24.0 }, fraction: false), "已复制到剪贴板 + 一句详情 + 撤销");
        Assert.IsNull(NoticeRules.RowRoom(40, null, Array.Empty<double>(), fraction: false).Title, "Copied");

        // 前导 26、左右 18、间距 10；按钮的字宽 + 左右各 10、按钮之间 8
        static double Row(double titleRoom, double detailRoom, params double[] buttonTexts)
            => 36 + 26 + 10 + titleRoom + 10 + detailRoom + 10 + buttonTexts.Sum(width => width + 20) + (buttonTexts.Length - 1) * 8;

        var turnOn = 48.0;
        var (title, detail) = NoticeRules.RowRoom(380, 280, new[] { turnOn }, fraction: false);
        Assert.IsNotNull(title);
        Assert.IsTrue(detail >= NoticeRules.RowDetailMin);
        Assert.IsTrue(Row(title!.Value, detail, turnOn) <= NoticeRules.RowMaxWidth + 1e-9);

        var buttons = new[] { 36.0, 90.0 };
        var (pinnedTitle, pinnedDetail) = NoticeRules.RowRoom(400, 260, buttons, fraction: false);
        Assert.IsNotNull(pinnedTitle);
        Assert.IsTrue(pinnedDetail >= NoticeRules.RowDetailMin);
        Assert.IsTrue(Row(pinnedTitle!.Value, pinnedDetail, buttons) <= NoticeRules.RowMaxWidth + 1e-9);

        // 进度条也占地方（56 + 间距 10）：同样的标题不带进度条放得下，带了就截到 388 − 66
        Assert.IsNull(NoticeRules.RowRoom(350, null, Array.Empty<double>(), fraction: false).Title);
        Assert.AreEqual((double?)322, NoticeRules.RowRoom(350, null, Array.Empty<double>(), fraction: true).Title);
    }

    /// <summary>缩到两边的进行中展开成卡片：百分比只写一遍，搬了多少、后面排着几批留着（PLAN-v76 R540）。</summary>
    [TestMethod]
    public void TuckedProgressKeepsWhatThePercentDoesNotSay()
    {
        Assert.AreEqual("1.2 GB / 2.9 GB · 后面还排着 2 批", CapsuleActivities.ProgressDetail("42% · 1.2 GB / 2.9 GB · 后面还排着 2 批", 0.42));
        Assert.AreEqual("img.example.com", CapsuleActivities.ProgressDetail("img.example.com · 42%", 0.42));
        Assert.AreEqual(string.Empty, CapsuleActivities.ProgressDetail("42%", 0.42));
        Assert.AreEqual("37/2000", CapsuleActivities.ProgressDetail("37/2000", 0.0185));
        Assert.AreEqual("准备中", CapsuleActivities.ProgressDetail("准备中", double.NaN));
    }

    /// <summary>
    /// 顶部胶囊的阴影（mac islandShadow black 0.45 / 模糊 14）拆成 14 圈：叠起来贴着形体那一段约 0.21（高斯照在边上一半出头），
    /// 往外一圈比一圈淡，最外面那段几乎看不见（硬边看不出来）；每圈都是 0–1 之间的透明度。
    /// </summary>
    [TestMethod]
    public void ShadowRingsFadeOut()
    {
        var alphas = NoticeRules.ShadowRings(14, 14, 0.45);
        Assert.AreEqual(14, alphas.Length);
        Assert.IsTrue(alphas.All(alpha => alpha > 0 && alpha < 1));

        // 形体外面第 k 段被第 k 圈往外的都盖着：叠起来的黑 = 1 − Π(1 − a)
        double Covered(int band) => 1 - alphas.Skip(band).Aggregate(1.0, (left, alpha) => left * (1 - alpha));
        Assert.AreEqual(0.212, Covered(0), 0.005, "贴着形体");
        Assert.AreEqual(0.45 * 0.0228, Covered(13), 0.005, "最外面那段");
        for (var band = 1; band < alphas.Length; band++)
        {
            Assert.IsTrue(Covered(band) < Covered(band - 1), $"第 {band} 段比里面一段淡");
        }
    }
}
