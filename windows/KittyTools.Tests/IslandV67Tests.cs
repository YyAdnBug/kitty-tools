// 刘海岛跟上 mac 0.12.1（PLAN-v67）的几条纯规则：同时露两件事、所有显示器归哪块、贴着边走、每块屏的全屏、这一首、暂停不闪回、同名 U 盘。
// 期望值照 mac IslandActivityTests、IslandOptionsTests、NowPlayingTests、IslandShelfTests。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandV67Tests
{
    private static readonly DateTime Start = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private static CapsuleSlot Slot(string id, CapsuleActivityKind kind, int minute = 0, bool onWings = true) => new(id, kind, Start.AddMinutes(minute), onWings);

    [TestMethod]
    public void TwoThingsAtOnce()
    {
        var record = Slot("record", CapsuleActivityKind.Record);
        var media = Slot("media", CapsuleActivityKind.Media);
        var build = Slot("build", CapsuleActivityKind.External);
        Assert.IsNull(CapsuleActivities.Second(Array.Empty<CapsuleSlot>()));
        Assert.IsNull(CapsuleActivities.Second(new[] { media }));
        Assert.AreEqual("media", CapsuleActivities.Second(new[] { media, record }));
        Assert.AreEqual("build", CapsuleActivities.Second(new[] { media, build, record }), "第三件起不露");
        Assert.IsNull(CapsuleActivities.Second(new[] { record, Slot("paused", CapsuleActivityKind.Media, onWings: false) }), "暂停一阵的不上两边");
        // 别的程序挂上来的：盖过正在播放、提醒倒数，让着长任务和录制
        Assert.AreEqual("build", CapsuleActivities.Top(new[] { media, build, Slot("reminder", CapsuleActivityKind.Reminder) }));
        Assert.AreEqual("progress", CapsuleActivities.Top(new[] { build, Slot("progress", CapsuleActivityKind.Progress) }));
    }

    /// <summary>先后照 mac Kind 的排法（media, reminder, awake, external, heldReminder, progress, record）；暂存垫底。</summary>
    [TestMethod]
    public void KindsRankLikeTheMac()
    {
        var slots = Enum.GetValues<CapsuleActivityKind>().Select(kind => Slot(kind.ToString(), kind)).Reverse();
        CollectionAssert.AreEqual(
            new[] { "Record", "Progress", "HeldReminder", "External", "Awake", "Reminder", "Media", "Shelf" },
            CapsuleActivities.Ranked(slots).Select(slot => slot.Id).ToArray());
    }

    [TestMethod]
    public void SecondSitsWhereThereIsRoom()
    {
        Assert.AreEqual(SecondPlace.None, CapsuleActivities.PlaceSecond(CapsuleActivityKind.Record, true, hasSecond: false));
        Assert.AreEqual(SecondPlace.Right, CapsuleActivities.PlaceSecond(CapsuleActivityKind.Record, hasReading: false, hasSecond: true));
        Assert.AreEqual(SecondPlace.Slot, CapsuleActivities.PlaceSecond(CapsuleActivityKind.Reminder, hasReading: true, hasSecond: true));
        Assert.AreEqual(SecondPlace.None, CapsuleActivities.PlaceSecond(CapsuleActivityKind.Media, hasReading: false, hasSecond: true));
        // 形体 100–382：左边那一格 30，鼓着再加 12；占着右边时是右边 36
        Assert.IsTrue(IslandRules.OnSecond(129, 100, 382, SecondPlace.Slot, peeking: false));
        Assert.IsFalse(IslandRules.OnSecond(131, 100, 382, SecondPlace.Slot, peeking: false));
        Assert.IsTrue(IslandRules.OnSecond(141, 100, 382, SecondPlace.Slot, peeking: true));
        Assert.IsTrue(IslandRules.OnSecond(350, 100, 382, SecondPlace.Right, peeking: false));
        Assert.IsFalse(IslandRules.OnSecond(200, 100, 382, SecondPlace.Right, peeking: false));
        Assert.IsFalse(IslandRules.OnSecond(101, 100, 382, SecondPlace.None, peeking: false));
    }

    [TestMethod]
    public void HoverExpandsOutsideThePlayButton()
    {
        Assert.IsTrue(IslandRules.HoverExpands(110, 100, 352, onMedia: true, slot: 0, notch: false));
        Assert.IsFalse(IslandRules.HoverExpands(340, 100, 352, onMedia: true, slot: 0, notch: true));
        Assert.IsTrue(IslandRules.HoverExpands(340, 100, 352, onMedia: false, slot: 0, notch: false));
        Assert.IsTrue(IslandRules.HoverExpands(220, 100, 352, onMedia: true, slot: 0, notch: true));
        Assert.IsFalse(IslandRules.HoverExpands(220, 100, 352, onMedia: true, slot: 0, notch: false), "点刘海打开关着时中间不算");
        Assert.IsTrue(IslandRules.HoverExpands(170, 100, 382, onMedia: false, slot: 30, notch: false));
    }

    [TestMethod]
    public void WingsRideTheEdge()
    {
        Assert.AreEqual(36, IslandRules.Ride(36, 36), "还是刘海那么宽：整个缩在里面");
        Assert.AreEqual(10, IslandRules.Ride(36, 10));
        Assert.AreEqual(0, IslandRules.Ride(36, -84), "形体比它宽（从卡片缩回来）：不挪");
        Assert.AreEqual(36, IslandRules.Ride(36, 90));
    }

    [TestMethod]
    public void HomeFollowsThePointer()
    {
        Assert.AreEqual(1, IslandRules.PickHome(2, current: 0, pointer: 1, stays: false));
        Assert.AreEqual(0, IslandRules.PickHome(2, current: 0, pointer: 1, stays: true), "正开着就不动");
        Assert.AreEqual(1, IslandRules.PickHome(2, current: 1, pointer: -1, stays: false));
        Assert.AreEqual(0, IslandRules.PickHome(2, current: -1, pointer: -1, stays: true), "原来那块拔掉了");
        Assert.AreEqual(1, IslandRules.PickHome(2, current: 5, pointer: 1, stays: true));
        Assert.AreEqual(-1, IslandRules.PickHome(0, current: 0, pointer: 0, stays: false));
    }

    [TestMethod]
    public void FullScreenIsPerDisplay()
    {
        var main = new WorkArea(0, 0, 1920, 1080);
        var side = new WorkArea(1920, 0, 3840, 1080);
        NoticeRules.ScreenWindow Window(WorkArea frame, bool hasFrame = false, bool shell = false) => new(frame, hasFrame, shell);
        Assert.IsTrue(NoticeRules.IsFullScreen(new[] { Window(main) }, main));
        Assert.IsTrue(NoticeRules.IsFullScreen(new[] { Window(new WorkArea(-8, -8, 1928, 1088)) }, main));
        Assert.IsFalse(NoticeRules.IsFullScreen(new[] { Window(main, hasFrame: true) }, main), "任务栏自动隐藏时放大到底的普通窗口");
        Assert.IsFalse(NoticeRules.IsFullScreen(new[] { Window(new WorkArea(0, 0, 1920, 1040)) }, main));
        Assert.IsFalse(NoticeRules.IsFullScreen(new[] { Window(main, shell: true) }, main), "桌面、任务栏");
        Assert.IsFalse(NoticeRules.IsFullScreen(Array.Empty<NoticeRules.ScreenWindow>(), main));
        // 别的屏上在看片，这块屏上用着普通窗口：各看各的
        var windows = new[] { Window(new WorkArea(100, 100, 900, 700), hasFrame: true), Window(side) };
        Assert.IsFalse(NoticeRules.IsFullScreen(windows, main));
        Assert.IsTrue(NoticeRules.IsFullScreen(windows, side));
        // 上面盖着一扇普通窗口
        Assert.IsFalse(NoticeRules.IsFullScreen(new[] { Window(new WorkArea(100, 100, 900, 700), hasFrame: true), Window(main) }, main));
    }

    private static MediaSnapshot Song(string title, double? elapsed = 10, double at = 0, double? duration = 240, string source = "music", bool playing = true, double rate = 1)
        => new()
        {
            Title = title, Artist = "人", Duration = duration, Elapsed = elapsed, Timestamp = Start.AddSeconds(at), Rate = rate, IsPlaying = playing, Source = source,
        };

    /// <summary>一份一份来，返回算换了歌、要垂歌名的那几个（第 n 份在它自己的时刻后 1 秒到，同 mac 的 glances）。</summary>
    private static string[] Glances(params MediaSnapshot[] steps)
    {
        var glances = new List<string>();
        MediaSnapshot? old = null;
        MediaTrackMark? track = null;
        var now = Start.AddSeconds(32);
        foreach (var step in steps)
        {
            now = step.Timestamp > now ? step.Timestamp.Value : now;
            var next = MediaRules.Track(track, old, step, now);
            if (MediaRules.ChangedTrack(track, next, step.IsPlaying))
            {
                glances.Add(step.Title);
            }

            (old, track) = (step, next);
        }

        return glances.ToArray();
    }

    /// <summary>播放器把歌词逐句写进歌名：不算换歌（mac lyricsInTitleAreNotNewTracks）。</summary>
    [TestMethod]
    public void LyricsInTitleAreNotNewTracks()
    {
        static void Same(string[] expected, params MediaSnapshot[] steps) => CollectionAssert.AreEqual(expected, Glances(steps));
        Same(Array.Empty<string>(), Song("歌"), Song("第一句"), Song("第二句", 42.3, 32));
        Same(Array.Empty<string>(), Song("歌"), Song("一"), Song("一", 200, 32), Song("二", 201, 33));
        Same(new[] { "新歌" }, Song("一"), Song("二"), Song("新歌", 0, 32, 180));
        Same(new[] { "新歌" }, Song("一"), Song("二"), Song("新歌", 0, 32));
        // 分两步报的换歌：先换歌名、后换时长；先换时长和进度、后换歌名
        Same(new[] { "新歌" }, Song("歌"), Song("新歌"), Song("新歌", 0, 32, 180));
        Same(new[] { "新歌" }, Song("歌"), Song("歌", 0, 31, 180), Song("新歌", 1, 32, 180));
        // 没有时长的电台、没有进度的、换了个程序：照旧看歌名
        Same(new[] { "下一段" }, Song("台", duration: null), Song("下一段", duration: null));
        Same(new[] { "新歌" }, Song("歌", null), Song("新歌", null));
        Same(new[] { "新歌" }, Song("歌"), Song("新歌", source: "other"));
        // 刚开始放、暂停着换的不算
        Same(Array.Empty<string>(), Song("歌"));
        Same(Array.Empty<string>(), Song("歌"), Song("新歌", 0, 32, 180, playing: false));
    }

    [TestMethod]
    public void PausingDoesNotJumpBack()
    {
        // 0 那一刻在 10 秒、在播；30 秒时听说停了，报的还是那一份
        var at = Start.AddSeconds(30);
        var stopped = MediaRules.Stopped(Song("歌", playing: false), Song("歌"), at);
        Assert.IsFalse(stopped.IsPlaying);
        Assert.AreEqual(40.0, MediaRules.Position(stopped, at.AddMinutes(1)));
        var fresh = Song("歌", 39.8, 30, playing: false);
        Assert.AreEqual(fresh, MediaRules.Stopped(fresh, Song("歌"), at), "报来了新的位置就用它");
        var other = Song("另一首", playing: false);
        Assert.AreEqual(other, MediaRules.Stopped(other, Song("歌"), at));
        // 缓冲着（速率 0）时停下：没往前走
        Assert.AreEqual(10.0, MediaRules.Stopped(Song("歌", playing: false, rate: 0), Song("歌", rate: 0), at).Elapsed);
    }

    [TestMethod]
    public void JumpsWhenThereIsNoNextOne()
    {
        var single = Song("视频") with { CanSeek = true };
        Assert.IsTrue(MediaRules.UsesJumps(single));
        Assert.IsFalse(MediaRules.UsesJumps(single with { CanNext = true }));
        Assert.IsFalse(MediaRules.UsesJumps(single with { CanSeek = false }));
        Assert.IsFalse(MediaRules.UsesJumps(single with { Elapsed = null }));
        Assert.AreEqual(MediaRepeat.List, MediaRules.NextRepeat(MediaRepeat.None));
        Assert.AreEqual(MediaRepeat.Track, MediaRules.NextRepeat(MediaRepeat.List));
        Assert.AreEqual(MediaRepeat.None, MediaRules.NextRepeat(MediaRepeat.Track));
    }

    /// <summary>盘符换给了另一块 U 盘：上面的东西是没接上，不是没了（mac 同名 U 盘）。</summary>
    [TestMethod]
    public void AnotherDriveOnTheSameLetterIsAway()
    {
        var file = Path.GetTempFileName();
        try
        {
            Assert.AreEqual(ShelfPresence.Here, IslandShelf.Check(file, 7, _ => 7u));
            Assert.AreEqual(ShelfPresence.Away, IslandShelf.Check(file, 7, _ => 8u));
            Assert.AreEqual(ShelfPresence.Away, IslandShelf.Check(file, 7, _ => null));
            Assert.AreEqual(ShelfPresence.Here, IslandShelf.Check(file, null, _ => 8u), "没记下的照旧只看文件");
        }
        finally
        {
            File.Delete(file);
        }

        Assert.AreEqual(ShelfPresence.Away, IslandShelf.Check(file, 7, _ => 8u));
    }

    /// <summary>来了另一条先排着，还是当场换（PLAN-v76 R540，mac Island.show 的 busy）：手在进行中的那条上时结果照样原地换，占着位置的除外。</summary>
    [TestMethod]
    public void NoticesWaitForTheHandButNotForProgress()
    {
        Assert.IsFalse(NoticeRules.Waits(board: false, engaged: false, progress: false, heldByOther: false));
        Assert.IsTrue(NoticeRules.Waits(board: true, engaged: false, progress: false, heldByOther: false), "那一张开着");
        Assert.IsTrue(NoticeRules.Waits(board: false, engaged: true, progress: false, heldByOther: false), "手在上面");
        Assert.IsFalse(NoticeRules.Waits(board: false, engaged: true, progress: true, heldByOther: false), "进行中换成它的结果");
        Assert.IsTrue(NoticeRules.Waits(board: false, engaged: true, progress: true, heldByOther: true), "占着位置、来的是别的事");
        Assert.IsFalse(NoticeRules.Waits(board: false, engaged: false, progress: true, heldByOther: true), "手没在上面：让开，它缩到两边");
    }
}
