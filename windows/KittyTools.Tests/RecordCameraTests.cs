// PLAN-v52（录屏叠加摄像头）：小窗的默认位置、让开录制条 / 控制条 / 按键胶囊、拖出屏幕夹回来、换大小按中心、悬停控件放哪、三档和设置里的值
// ——期望值照 mac RecordCameraTests（mac 原点在左下，这里换成左上：屏 1440 × 900、可见区 mac y 70…875 = 这里 25…830）；
// 授权不够并成一条照 mac ScreenRecorderTests.deniedNoticeMergesWhatWasMissing；控制条接在哪照 mac RecordingHUDTests。
// Windows 自己的：挑哪个摄像头、读多大、开不起来算哪一种、三层隐私开关、录单个窗口时小窗画到画面的哪里。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RecordCameraTests
{
    private static readonly WorkArea Screen = new(0, 0, 1440, 900);
    private static readonly WorkArea Visible = new(0, 25, 1440, 830);
    private static readonly PixelRect Region = new(200, 200, 800, 500);

    private static PixelRect Frame(PixelRect region, int diameter, params PixelRect[] avoid)
        => RecordCameraRules.DefaultFrame(diameter, region, Visible, 24, avoid);

    [TestMethod]
    public void DefaultFrameSitsInTheRegionsBottomRightCorner()
    {
        // 期望值照 mac：区域里的右下角，离右边、底边各 24
        Assert.AreEqual(new PixelRect(1000 - 24 - 180, 700 - 24 - 180, 180, 180), Frame(Region, 180));
        Assert.AreEqual(new PixelRect(1000 - 24 - 120, 700 - 24 - 120, 120, 120), Frame(Region, 120));
        Assert.AreEqual(new PixelRect(1000 - 24 - 260, 700 - 24 - 260, 260, 260), Frame(Region, 260));
        // 整屏：可见区的右下角（躲开任务栏）
        Assert.AreEqual(new PixelRect(1440 - 24 - 180, 830 - 24 - 180, 180, 180), Frame(new PixelRect(0, 0, 1440, 900), 180));
        // 区域压着任务栏：按露在可见区里的那一块算
        Assert.AreEqual(626, Frame(new PixelRect(100, 500, 600, 400), 180).Y);
        // 整个在可见区外面（只框了任务栏）：夹回可见区里
        Assert.AreEqual(830, Frame(new PixelRect(100, 840, 600, 50), 180).Bottom);
    }

    [TestMethod]
    public void TinyRegionsStillKeepTheBubbleOnScreen()
    {
        // 期望值照 mac：区域比小窗还小，右下角对齐、往左上伸出去
        var tiny = new PixelRect(300, 520, 100, 80);
        var frame = Frame(tiny, 180);
        Assert.AreEqual(tiny.Right - 24, frame.Right);
        Assert.AreEqual(tiny.Bottom - 24, frame.Bottom);
        // 伸出可见区的夹回来
        var corner = Frame(new PixelRect(0, 750, 100, 80), 180);
        Assert.AreEqual(0, corner.X);
        Assert.IsTrue(corner.Y >= Visible.Top && corner.Bottom <= Visible.Bottom);
    }

    [TestMethod]
    public void DefaultFrameLiftsOverWhatItWouldCover()
    {
        // 期望值照 mac defaultFrameLiftsOverWhatItWouldCover：任务栏藏着（可见区到 896），录制条贴着选区右边、离底 10
        var full = new PixelRect(0, 0, 1440, 900);
        var visible = new WorkArea(0, 25, 1440, 896);
        PixelRect Lifted(PixelRect region, params PixelRect[] avoid) => RecordCameraRules.DefaultFrame(180, region, visible, 24, avoid);

        var bar = new PixelRect(1440 - 10 - 334, 846, 334, 40);
        Assert.AreEqual(new PixelRect(1440 - 24 - 180, bar.Y - 24 - 180, 180, 180), Lifted(full, bar));
        // 不压着就不动
        Assert.AreEqual(692, Lifted(full, new PixelRect(10, 846, 334, 40)).Y);
        // 按键胶囊横着压到小窗：抬到胶囊上面
        var keys = RecordCameraRules.KeycapBand(Region, 800);
        var overKeys = Lifted(Region, keys);
        Assert.AreEqual(keys.Y - 24, overKeys.Bottom);
        // 宽区域：胶囊在正中、横向碰不到右下角的小窗，不抬
        var wide = new PixelRect(0, 100, 1440, 700);
        Assert.AreEqual(wide.Bottom - 24, Lifted(wide, RecordCameraRules.KeycapBand(wide, 1440)).Bottom);
        // 两块叠着要让：抬过下面那块又压着上面那块，再抬
        var upper = new PixelRect(1100, 760, 300, 40);
        Assert.AreEqual(upper.Y - 24, Lifted(full, bar, upper).Bottom);
    }

    [TestMethod]
    public void KeycapBandIsWhereTheRecorderDrawsIt()
    {
        // 最长的一串 36 个字：532 宽、34 高，离底边 16、水平居中；区域窄时夹到两边各 8
        Assert.AreEqual(RecordingOverlay.LongestKeycap, "Ctrl + Alt + Shift + Win + Backspace".Length);
        Assert.AreEqual(new PixelRect(334, 650, 532, 34), RecordCameraRules.KeycapBand(Region, 800));
        Assert.AreEqual(new PixelRect(108, 550, 284, 34), RecordCameraRules.KeycapBand(new PixelRect(100, 200, 300, 400), 300));
        // 「标准」清晰度：4K 的屏录成 1920 宽，胶囊在屏幕上占两倍大
        Assert.AreEqual(new PixelRect(1388, 2060, 1064, 68), RecordCameraRules.KeycapBand(new PixelRect(0, 0, 3840, 2160), 1920));
    }

    [TestMethod]
    public void DroppingOutsideAScreenClampsBack()
    {
        // 期望值照 mac droppingOutsideAScreenClampsBack：主屏 + 右边一块低 20 的副屏
        var screens = new[] { Screen, new WorkArea(1440, 20, 3360, 1100) };
        PixelRect Clamped(int x, int y) => RecordCameraRules.Clamped(new PixelRect(x, y, 180, 180), screens);

        Assert.AreEqual(new PixelRect(600, 420, 180, 180), Clamped(600, 420), "在屏里不动");
        Assert.AreEqual(720, Clamped(600, 780).Y, "伸出主屏底边：夹回主屏");
        Assert.AreEqual(1440, Clamped(1400, 420).X, "中心在副屏：整个夹进副屏");
        Assert.AreEqual(new PixelRect(600, 0, 180, 180), Clamped(600, -230), "中心不在任何屏上：离得最近的那块");
        var inside = new PixelRect(600, 420, 180, 180);
        Assert.AreEqual(inside, RecordCameraRules.Clamped(inside, Array.Empty<WorkArea>()), "没有屏原样");
    }

    [TestMethod]
    public void ResizingKeepsTheCenter()
    {
        var frame = new PixelRect(600, 420, 180, 180);
        Assert.AreEqual(new PixelRect(560, 380, 260, 260), RecordCameraRules.Resized(frame, 260));
        Assert.AreEqual(new PixelRect(630, 450, 120, 120), RecordCameraRules.Resized(frame, 120));
    }

    [TestMethod]
    public void ControlsGoBelowOrAbove()
    {
        // 期望值照 mac controlsGoBelowOrAbove（154 × 40）
        (int X, int Y) Origin(PixelRect bubble) => RecordCameraRules.ControlsOrigin(154, 40, bubble, Screen, 8);

        Assert.AreEqual((613, 608), Origin(new PixelRect(600, 420, 180, 180)), "正下方居中、隔 8");
        Assert.AreEqual((613, 662), Origin(new PixelRect(600, 710, 180, 180)), "下面放不下：上面");
        Assert.AreEqual(0, Origin(new PixelRect(0, 480, 120, 120)).X, "左右夹进屏");
    }

    [TestMethod]
    public void OnlyTheCircleTakesTheMouse()
    {
        var circle = new PixelRect(100, 100, 180, 180);
        Assert.IsTrue(RecordCameraRules.Hits(circle, 190, 190));
        Assert.IsTrue(RecordCameraRules.Hits(circle, 101, 190));
        Assert.IsFalse(RecordCameraRules.Hits(circle, 102, 102), "方框的角不在圆里");
        Assert.IsFalse(RecordCameraRules.Hits(circle, 285, 190), "四周那圈投影");
    }

    [TestMethod]
    public void SizesAndSavedValue()
    {
        CollectionAssert.AreEqual(new[] { 120.0, 180.0, 260.0 }, Enum.GetValues<CameraSize>().Select(RecordCameraRules.Diameter).ToArray());
        foreach (var size in Enum.GetValues<CameraSize>())
        {
            Assert.AreEqual(size, RecordCameraRules.Parse(RecordCameraRules.Key(size)));
        }

        Assert.AreEqual("medium", RecordCameraRules.Key(CameraSize.Medium));
        Assert.AreEqual(CameraSize.Medium, RecordCameraRules.Parse("huge"), "认不出的按中号");
        Assert.AreEqual(CameraSize.Medium, RecordCameraRules.Parse(null));
        CollectionAssert.AreEqual(new[] { "小号", "中号", "大号" }, Enum.GetValues<CameraSize>().Select(RecordCameraRules.Title).ToArray());
    }

    [TestMethod]
    public void DeniedNoticeMergesWhatWasMissing()
    {
        Assert.IsNull(RecordCameraRules.DeniedNotice(false, false));
        Assert.AreEqual(("没有麦克风授权", "这段录屏不带麦克风"), RecordCameraRules.DeniedNotice(true, false)!.Value);
        Assert.AreEqual(("没有摄像头授权", "这段录屏不带摄像头"), RecordCameraRules.DeniedNotice(false, true)!.Value);
        Assert.AreEqual(("没有麦克风和摄像头授权", "这段录屏不带麦克风和摄像头"), RecordCameraRules.DeniedNotice(true, true)!.Value);
    }

    [TestMethod]
    public void PrivacySwitches()
    {
        Assert.AreEqual(CameraAccess.Allowed, RecordCameraRules.Access("Allow", "Allow", "Allow"));
        Assert.AreEqual(CameraAccess.Allowed, RecordCameraRules.Access(null, null, null), "读不到当开着");
        Assert.AreEqual(CameraAccess.Denied, RecordCameraRules.Access("Deny", "Allow", "Allow"));
        Assert.AreEqual(CameraAccess.Denied, RecordCameraRules.Access("Allow", "deny", "Deny"));
        Assert.AreEqual(CameraAccess.DeniedForDesktopApps, RecordCameraRules.Access("Allow", "Allow", "Deny"));
        // 只有「允许桌面应用…」关着时说清是哪一个
        StringAssert.Contains(RecordCameraRules.AllowHint(CameraAccess.DeniedForDesktopApps), "允许桌面应用访问你的相机");
        Assert.AreNotEqual(RecordCameraRules.AllowHint(CameraAccess.Denied), RecordCameraRules.AllowHint(CameraAccess.DeniedForDesktopApps));
    }

    [TestMethod]
    public void FailuresFallIntoThreeKinds()
    {
        Assert.AreEqual(CameraStart.NoAccess, RecordCameraRules.Failure(unchecked((int)0x80070005)));
        Assert.AreEqual(CameraStart.NoCamera, RecordCameraRules.Failure(unchecked((int)0xC00DABE0)));
        Assert.AreEqual(CameraStart.NoCamera, RecordCameraRules.Failure(unchecked((int)0xC00D36D5)));
        // 被别的程序占着、别的错：不是「没有摄像头」（开关不动）
        Assert.AreEqual(CameraStart.Unavailable, RecordCameraRules.Failure(unchecked((int)0xC00D3704)));
        Assert.AreEqual(CameraStart.Unavailable, RecordCameraRules.Failure(unchecked((int)0x80004005)));
    }

    [TestMethod]
    public void PicksTheColorCameraFacingYou()
    {
        var infrared = new CameraSource(0, 0, Color: false, Preview: true, Front: true, Back: false);
        var back = new CameraSource(1, 0, Color: true, Preview: true, Front: false, Back: true);
        var external = new CameraSource(2, 0, Color: true, Preview: true, Front: false, Back: false);
        var record = new CameraSource(3, 0, Color: true, Preview: false, Front: true, Back: false);
        var front = new CameraSource(3, 1, Color: true, Preview: true, Front: true, Back: false);
        Assert.AreEqual(front, RecordCameraRules.Pick(new[] { infrared, back, external, record, front })!.Value);
        // 只有录像流也行；外接的排在背面的前面；一样的按先后
        Assert.AreEqual(record, RecordCameraRules.Pick(new[] { external, record })!.Value);
        Assert.AreEqual(external, RecordCameraRules.Pick(new[] { back, external, external with { Group = 5 } })!.Value);
        Assert.AreEqual(back, RecordCameraRules.Pick(new[] { infrared, back })!.Value);
        Assert.IsNull(RecordCameraRules.Pick(new[] { infrared }), "只有红外的：当没有摄像头");
        Assert.IsNull(RecordCameraRules.Pick(Array.Empty<CameraSource>()));
    }

    [TestMethod]
    public void ReadsNoLargerThanItNeeds()
    {
        Assert.AreEqual((960, 540), RecordCameraRules.ReadSize(1920, 1080));
        Assert.AreEqual((720, 540), RecordCameraRules.ReadSize(1600, 1200));
        Assert.AreEqual((540, 960), RecordCameraRules.ReadSize(1080, 1920), "竖着的画面");
        Assert.AreEqual((640, 480), RecordCameraRules.ReadSize(640, 480), "本来就小的原样");
        Assert.AreEqual(new RectD(280, 0, 720, 720), RecordCameraRules.SquareCrop(1280, 720));
        Assert.AreEqual(new RectD(0, 80, 480, 480), RecordCameraRules.SquareCrop(480, 640));
    }

    [TestMethod]
    public void BubbleLandsAtTheSameSpotInTheVideo()
    {
        // 窗口在 (300, 200)、800 × 600，视频一样大：小窗相对窗口的位置原样
        var window = new PixelRect(300, 200, 800, 600);
        var bubble = new PixelRect(896, 596, 180, 180);
        Assert.AreEqual(new RectD(596, 396, 180, 180), RecordCameraRules.InVideo(bubble, window, 800, 600, 800, 600));
        // 「标准」清晰度缩一半：位置、大小跟着缩
        Assert.AreEqual(new RectD(298, 198, 90, 90), RecordCameraRules.InVideo(bubble, window, 800, 600, 400, 300));
        // 录着把窗口拉宽了（视频大小不变）：画面等比缩、上下补黑，小窗跟着画面走
        var wide = new PixelRect(300, 200, 1600, 600);
        Assert.AreEqual(new RectD(298, 150 + 198, 90, 90), RecordCameraRules.InVideo(bubble, wide, 1600, 600, 800, 600));
        // 挪到窗口外面：画到画面外面（看不见），不夹回来
        Assert.IsTrue(RecordCameraRules.InVideo(new PixelRect(0, 0, 180, 180), window, 800, 600, 800, 600).Right < 0);
        Assert.AreEqual(default, RecordCameraRules.InVideo(bubble, window, 0, 0, 800, 600));
        // 点按圈走同一条：录 (100, 100) 起的一块，点在屏幕 (150, 160) 就是画面里的 (50, 60)
        Assert.AreEqual(
            new RectD(50, 60, 1, 1),
            RecordCameraRules.InVideo(new PixelRect(150, 160, 1, 1), new PixelRect(100, 100, 800, 600), 800, 600, 800, 600));
    }

    [TestMethod]
    public void HudFollowsTheMacOrder()
    {
        // 期望值照 mac draggedRecordBarPlacesTheHUD / draggedPositionWinsAndStaysVisible / followsARightAlignedRecordBar
        Assert.AreEqual(HudAnchor.RecordBar, HudPlacement.Anchor(hasBar: true, barDragged: true, remembered: true, fullScreen: true), "这一次拖过录制条压过记着的位置");
        Assert.AreEqual(HudAnchor.Dragged, HudPlacement.Anchor(hasBar: true, barDragged: false, remembered: true, fullScreen: true));
        Assert.AreEqual(HudAnchor.BottomCenter, HudPlacement.Anchor(hasBar: true, barDragged: false, remembered: false, fullScreen: true), "整屏不跟录制条");
        Assert.AreEqual(HudAnchor.RecordBar, HudPlacement.Anchor(hasBar: true, barDragged: false, remembered: false, fullScreen: false));
        Assert.AreEqual(HudAnchor.Region, HudPlacement.Anchor(hasBar: false, barDragged: false, remembered: false, fullScreen: false));
    }
}
