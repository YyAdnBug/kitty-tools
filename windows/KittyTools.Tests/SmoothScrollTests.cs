// 平滑滚动（PLAN-v31，照 mac SmoothScrollTests：f9252831、bd4141a8、28ba3264）的纯函数：哪些滚轮归它管、修饰键和反向、滚多远、
// 怎么滑（指数逼近、整数单位不丢、换地方扔掉剩下的）、滚轮抖一下不理、停用的程序、设置页的橙字、屏幕边上的滚轮。
// 钩子、注入、亮度和音量不测（HANDTEST 2430 起）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SmoothScrollTests
{
    private static readonly ScrollSettings Defaults = new();

    private static WheelDecision Smooth(double amount) => new(WheelAction.Smooth, amount);

    private static WheelDecision Flip(int delta) => new(WheelAction.Flip, delta);

    [TestMethod]
    public void OnlyNotchedWheelsAreSmoothed()
    {
        // 一格一格的：一格 120；两格并成一个事件的照算
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120), Defaults, excluded: false));
        Assert.AreEqual(Smooth(240), ScrollSmoothing.Decide(new WheelInput(240), Defaults, excluded: false));
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), Defaults, excluded: false));
        // 精确式触控板 / 高分辨率滚轮（不是 120 的整数倍）：原样放过，开着反向也不反
        var reverse = Defaults with { ReverseVertical = true, ReverseHorizontal = true };
        foreach (var delta in new[] { 1, -3, 8, 40, -119, 121, 300 })
        {
            Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(delta), reverse, excluded: false), $"delta {delta}");
        }

        // 停用的程序：不平滑、照样反向（mac issue #89 excludedAppsStillReverse，期望值照 mac）；没开反向就原样放过
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120), reverse, excluded: true));
        Assert.AreEqual(Flip(-120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), reverse, excluded: true));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120), Defaults, excluded: true));
        // 注入的（别的程序发的、我们自己的帧）、没有距离的：放过
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Injected: true), reverse, excluded: false));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(0), reverse, excluded: false));
    }

    [TestMethod]
    public void DistanceFollowsSpeed()
    {
        Assert.AreEqual(Smooth(240), ScrollSmoothing.Decide(new WheelInput(120), Defaults with { Speed = 200 }, excluded: false));
        Assert.AreEqual(Smooth(-60), ScrollSmoothing.Decide(new WheelInput(-120), Defaults with { Speed = 50 }, excluded: false));
        // 范围外的（导入、同步来的）夹进 50–300%
        Assert.AreEqual(60.0, (Defaults with { Speed = 10 }).UnitsPerNotch);
        Assert.AreEqual(360.0, (Defaults with { Speed = 1000 }).UnitsPerNotch);
    }

    [TestMethod]
    public void ModifiersAndReverse()
    {
        // Alt：不平滑；Ctrl：交给程序（缩放）
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Alt: true), Defaults, excluded: false));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Control: true), Defaults, excluded: false));
        // Shift：照样平滑、还是竖着的滚轮（程序自己把 Shift + 滚轮换成左右滚）
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120, Shift: true), Defaults, excluded: false));
        // 反向：平滑的距离反过来；按着修饰键时不平滑，但照样反
        var vertical = Defaults with { ReverseVertical = true };
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(-120), vertical, excluded: false));
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120, Alt: true), vertical, excluded: false));
        Assert.AreEqual(Flip(-240), ScrollSmoothing.Decide(new WheelInput(240, Control: true), vertical, excluded: false));
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(-120, Shift: true), vertical, excluded: false), "Shift 拨的还是上下那个滚轮");
        // 「上下反向」不管横着的滚轮，「左右反向」只管它
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true, Control: true), vertical, excluded: false));
        var horizontal = Defaults with { ReverseHorizontal = true };
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), horizontal, excluded: false));
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120), horizontal, excluded: false));
        // 停用的程序里照样反（PLAN-v45 R245，mac issue #89 改了同一条断言）
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120, Alt: true), vertical, excluded: true));
    }

    /// <summary>
    /// mac issue #89 excludedAppsStillReverse（期望值照 mac，bundle id 换成 exe 名）：远程桌面（自带停用）里「鼠标上下反向」原来不起作用——
    /// 停用连反向一起不管。停用的程序在前台时只是不平滑：一格还是一格，反向照开关来，正在滑的那一段停下；没开反向的原样放过。
    /// </summary>
    [TestMethod]
    public void ExcludedAppsStillReverse()
    {
        var remote = ScrollSmoothing.IsExcluded("mstsc.exe", Array.Empty<string>(), fullScreenGame: false);
        Assert.IsTrue(remote);
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120), Defaults, excluded: remote));
        var reverse = Defaults with { ReverseVertical = true };
        var down = ScrollSmoothing.Decide(new WheelInput(-120), reverse, excluded: remote);
        Assert.AreEqual(Flip(120), down);
        Assert.IsTrue(ScrollSmoothing.Halts(new WheelInput(-120), down), "正在滑的那一段停下");
        // 用户名单里的、全屏游戏同样；左右反向管横着的滚轮。Shift 拨的还是上下那个滚轮（Windows 由程序自己换成左右），跟着上下反向
        var both = reverse with { ReverseHorizontal = true };
        Assert.AreEqual(Flip(-120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), both, excluded: true));
        Assert.AreEqual(Flip(-120), ScrollSmoothing.Decide(new WheelInput(120, Shift: true), reverse, excluded: true));
        Assert.AreEqual(Flip(-240), ScrollSmoothing.Decide(new WheelInput(240), reverse with { Strength = 0 }, excluded: true), "两格并成一个的照样一次反");
        // 触控板（不是 120 的整数倍）、注入的照旧放过
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-8), reverse, excluded: true));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Injected: true), reverse, excluded: true));
        // 屏幕边上的滚轮在停用的程序里照旧不调档
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120), excluded: true));
    }

    [TestMethod]
    public void ZeroStrengthOnlyReverses()
    {
        var off = Defaults with { Strength = 0 };
        Assert.IsFalse(off.Smooths);
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120), off, excluded: false));
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120), off with { ReverseVertical = true }, excluded: false));
    }

    [TestMethod]
    public void StrengthMapsToTau()
    {
        Assert.AreEqual(0.12, Defaults.Tau, 1e-9);
        Assert.AreEqual(0.04, (Defaults with { Strength = 0 }).Tau, 1e-9);
        Assert.AreEqual(0.2, (Defaults with { Strength = 100 }).Tau, 1e-9);
        Assert.AreEqual(0.2, (Defaults with { Strength = 500 }).Tau, 1e-9);
    }

    /// <summary>不归平滑管、又有距离的（触控板、按着修饰键的）：滑着的那一段停下；注入的（自己的帧）不停。</summary>
    [TestMethod]
    public void HaltsOnOtherWheels()
    {
        foreach (var wheel in new[] { new WheelInput(-120, Control: true), new WheelInput(-120, Alt: true), new WheelInput(8) })
        {
            Assert.IsTrue(ScrollSmoothing.Halts(wheel, ScrollSmoothing.Decide(wheel, Defaults, excluded: false)), wheel.ToString());
        }

        var plain = new WheelInput(-120);
        Assert.IsFalse(ScrollSmoothing.Halts(plain, ScrollSmoothing.Decide(plain, Defaults, excluded: false)));
        Assert.IsFalse(ScrollSmoothing.Halts(new WheelInput(12, Injected: true), WheelDecision.Pass), "自己的帧回到钩子里不停");
        Assert.IsFalse(ScrollSmoothing.Halts(new WheelInput(0), WheelDecision.Pass));
    }

    [TestMethod]
    public void MotionDeliversEveryUnit()
    {
        var tau = Defaults.Tau;
        foreach (var distance in new[] { 1.0, 7.3, 40, 120, -333.7, 4000 })
        {
            var motion = new ScrollMotion();
            motion.Add(0, distance);
            var sent = 0;
            var frames = new List<int>();
            while (!motion.IsIdle && frames.Count < 1000)
            {
                var (dx, dy) = motion.Step(1.0 / 120, tau);
                Assert.AreEqual(0, dx);
                sent += dy;
                frames.Add(dy);
            }

            Assert.AreEqual((int)Math.Round(distance, MidpointRounding.AwayFromZero), sent, $"{distance}");
            Assert.IsTrue(frames.All(frame => frame == 0 || frame > 0 == distance > 0), $"{distance}：方向不变");
            Assert.IsTrue(frames.Count / 120.0 < 1.2, $"{distance}：{frames.Count} 帧");
        }

        // 0.4 秒放出去九成五以上
        var quick = new ScrollMotion();
        quick.Add(0, 400);
        var early = 0;
        for (var i = 0; i < (int)(0.4 * 120); i++)
        {
            early += quick.Step(1.0 / 120, tau).Dy;
        }

        Assert.IsTrue(early >= 380, $"{early}");
    }

    /// <summary>同向接着拨：叠上去；往回拨：没滚完的扔掉、马上往回走；两个轴各管各的。</summary>
    [TestMethod]
    public void MotionAccumulatesAndReverses()
    {
        var motion = new ScrollMotion();
        motion.Add(0, 120);
        motion.Add(0, 120);
        Assert.AreEqual(240.0, motion.RemainingY);
        motion.Step(1.0 / 60, 0.12);
        Assert.IsTrue(motion.RemainingY is > 0 and < 240);
        motion.Add(0, -120);
        Assert.AreEqual(-120.0, motion.RemainingY);
        var sent = 0;
        while (!motion.IsIdle)
        {
            sent += motion.Step(1.0 / 60, 0.12).Dy;
        }

        Assert.AreEqual(-120, sent);
        motion.Add(30, -10);
        motion.Add(-5, 0);
        Assert.AreEqual(-5.0, motion.RemainingX);
        Assert.AreEqual(-10.0, motion.RemainingY);
    }

    /// <summary>再拨一格换了地方（mac issue #50）：原来没滚完的扔掉、新地方只滚新拨的这一格；同一扇窗口里手晃几个像素接着叠。</summary>
    [TestMethod]
    public void MotionDropsRemainderOnNewTarget()
    {
        var right = new ScrollTarget(100, 101, 900, 400);
        var motion = new ScrollMotion();
        motion.Add(0, 360, right);
        motion.Step(1.0 / 60, 0.12);
        var left = motion.RemainingY;
        var jitter = new ScrollTarget(100, 101, 920, 430);
        motion.Add(0, 120, jitter);
        Assert.AreEqual(left + 120, motion.RemainingY);
        Assert.AreEqual(jitter, motion.Target);
        var other = new ScrollTarget(200, 201, 925, 430);
        motion.Add(0, 120, other);
        Assert.AreEqual(120.0, motion.RemainingY);
        Assert.AreEqual(other, motion.Target);
        // 同一扇窗口里挪开 40 像素以上（侧栏和正文）也算换了地方
        motion.Add(10, 0, new ScrollTarget(200, 202, 300, 430));
        Assert.AreEqual(10.0, motion.RemainingX);
        Assert.AreEqual(0.0, motion.RemainingY);
    }

    /// <summary>线程被耽搁了很久：这一帧也只按 MaxStep 放，不一下子跳到底；时间倒着走的不放。</summary>
    [TestMethod]
    public void LongGapsAreCapped()
    {
        var motion = new ScrollMotion();
        motion.Add(0, 1000);
        var step = motion.Step(5, 0.12).Dy;
        Assert.IsTrue(step is > 0 and < 400, $"{step}");
        Assert.AreEqual(0, motion.Step(-1, 0.12).Dy);
    }

    /// <summary>一串里夹的单独一格反向不理；连着两格反向才认（只丢第一格）；隔得久的反向马上认（同 mac bounceIsIgnored）。</summary>
    [TestMethod]
    public void BounceIsIgnored()
    {
        var bounce = new WheelBounce();
        var steps = new (bool Horizontal, double Amount, double Time, bool Accepted)[]
        {
            (false, -120, 0, true), (false, -120, 0.03, true),
            // 一串里夹的单独一格反向
            (false, 120, 0.04, false), (false, -120, 0.06, true),
            // 真往回拨：第一格丢，第二格认，之后照常
            (false, 120, 0.08, false), (false, 120, 0.1, true), (false, 120, 0.12, true),
            // 停了一会儿再往回：马上认
            (false, -120, 0.5, true),
            // 换到另一个轴不算反向；左右之间也认抖动
            (true, 120, 0.51, true), (true, -120, 0.52, false),
        };
        foreach (var (horizontal, amount, time, accepted) in steps)
        {
            Assert.AreEqual(accepted, bounce.Accept(horizontal, amount, time), $"时刻 {time}");
        }
    }

    [TestMethod]
    public void ExcludedPrograms()
    {
        Assert.IsTrue(ScrollSmoothing.IsExcluded("Game.EXE", new[] { "game.exe" }, fullScreenGame: false));
        Assert.IsTrue(ScrollSmoothing.IsExcluded("mstsc.exe", Array.Empty<string>(), fullScreenGame: false), "远程桌面自带停用");
        Assert.IsTrue(ScrollSmoothing.IsExcluded("VirtualBoxVM.exe", Array.Empty<string>(), fullScreenGame: false));
        Assert.IsTrue(ScrollSmoothing.IsExcluded("chrome.exe", Array.Empty<string>(), fullScreenGame: true), "全屏游戏 / 放映");
        Assert.IsFalse(ScrollSmoothing.IsExcluded("chrome.exe", new[] { "game.exe" }, fullScreenGame: false));
        Assert.IsFalse(ScrollSmoothing.IsExcluded(null, new[] { "game.exe" }, fullScreenGame: false));
    }

    [TestMethod]
    public void WarningNamesOtherTools()
    {
        Assert.IsNull(ScrollSmoothing.Warning(failed: false, Array.Empty<string>()));
        var both = ScrollSmoothing.Warning(failed: true, new[] { "A", "B" }) ?? string.Empty;
        StringAssert.Contains(both, "接不住滚轮");
        StringAssert.Contains(both, "「A」「B」也在处理鼠标滚轮");
    }

    // ---- 屏幕边上的滚轮

    /// <summary>认外沿：两块屏相接的那段不算、角上先看近的那条、只认设了动作的、离边 2 像素以内（同 mac edgesAreOuterSidesOnly 的排法）。</summary>
    [TestMethod]
    public void EdgesAreOuterSidesOnly()
    {
        // 主屏 1440×900；右边接一块 1920×1080（底对齐）；主屏上面还有一块 1440×900
        var displays = new[]
        {
            new WorkArea(0, 0, 1440, 900),
            new WorkArea(1440, -180, 3360, 900),
            new WorkArea(0, -900, 1440, 0),
        };
        var all = new HashSet<ScreenEdge>(Enum.GetValues<ScreenEdge>());
        ScreenEdge? Edge(int x, int y, IReadOnlySet<ScreenEdge>? wanted = null) => ScrollSmoothing.EdgeAt(x, y, displays, wanted ?? all);

        Assert.AreEqual(ScreenEdge.Left, Edge(0, 450));
        Assert.AreEqual(ScreenEdge.Left, Edge(1, 450));
        Assert.IsNull(Edge(2, 450));
        Assert.AreEqual(ScreenEdge.Right, Edge(3359, 500));
        Assert.AreEqual(ScreenEdge.Top, Edge(700, -900));
        Assert.AreEqual(ScreenEdge.Bottom, Edge(700, 899));
        // 主屏右边接着另一块、上边接着另一块，右边那块的左边整段贴着别的屏：都不算
        Assert.IsNull(Edge(1439, 450));
        Assert.IsNull(Edge(700, 0));
        Assert.IsNull(Edge(1440, -100));
        // 角上：先看离得近的；它没设动作就看另一条
        Assert.AreEqual(ScreenEdge.Left, Edge(0, 898));
        Assert.AreEqual(ScreenEdge.Bottom, Edge(0, 899, new HashSet<ScreenEdge> { ScreenEdge.Bottom }));
        Assert.IsNull(Edge(0, 450, new HashSet<ScreenEdge> { ScreenEdge.Right }));
        Assert.IsNull(Edge(0, 450, new HashSet<ScreenEdge>()));
        // 不在任何一块屏里
        Assert.IsNull(Edge(-50, 450));
    }

    /// <summary>哪一格换成调一档：只要一格一格的竖着的滚轮、不带修饰键、不是注入的、没停用；往前拨是调高。</summary>
    [TestMethod]
    public void EdgeStepFollowsTheHand()
    {
        Assert.AreEqual(1, ScrollSmoothing.EdgeStep(new WheelInput(120), excluded: false));
        Assert.AreEqual(-1, ScrollSmoothing.EdgeStep(new WheelInput(-360), excluded: false));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120), excluded: true));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120, Horizontal: true), excluded: false));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(8), excluded: false), "触控板");
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120, Injected: true), excluded: false));
        foreach (var wheel in new[] { new WheelInput(120, Alt: true), new WheelInput(120, Shift: true), new WheelInput(120, Control: true) })
        {
            Assert.IsNull(ScrollSmoothing.EdgeStep(wheel, excluded: false), wheel.ToString());
        }
    }

    [TestMethod]
    public void EdgeEffectValues()
    {
        Assert.AreEqual(EdgeEffect.Brightness, ScrollSmoothing.ParseEffect("brightness"));
        Assert.AreEqual(EdgeEffect.Volume, ScrollSmoothing.ParseEffect("volume"));
        // mac 触控板手势那几种（switchApps、seek）、认不出的、空的都当关
        foreach (var value in new[] { "off", "switchApps", "seek", "Brightness", string.Empty, null })
        {
            Assert.AreEqual(EdgeEffect.Off, ScrollSmoothing.ParseEffect(value), value ?? "null");
        }

        foreach (var effect in Enum.GetValues<EdgeEffect>())
        {
            Assert.AreEqual(effect, ScrollSmoothing.ParseEffect(ScrollSmoothing.EffectValue(effect)));
        }
    }

    [TestMethod]
    public void BrightnessSteps()
    {
        Assert.AreEqual(60, ScrollSmoothing.NextBrightness(50, 1));
        Assert.AreEqual(30, ScrollSmoothing.NextBrightness(50, -2));
        Assert.AreEqual(100, ScrollSmoothing.NextBrightness(95, 1));
        Assert.AreEqual(0, ScrollSmoothing.NextBrightness(5, -1));
        // 外接屏报的范围不是 0–100（DDC/CI 的最大值）：一档还是一成
        Assert.AreEqual(25, ScrollSmoothing.NextBrightness(0, 1, 0, 255));
    }
}
