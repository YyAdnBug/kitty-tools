// 平滑滚动（PLAN-v31、PLAN-v56，照 mac SmoothScrollTests：f9252831、bd4141a8、28ba3264，0.12.0 的 d59a20eb、4f332c22、5367d9a3）的纯函数：
// 哪些滚轮归它管（触控板和高分辨率滚轮分开）、修饰键和反向、滚多远、怎么滑（两级低通、整数单位不丢、换地方扔掉剩下的）、滚轮抖一下不理、
// 停用的程序、设置页的橙字、屏幕边上的滚轮。钩子、注入、亮度和音量不测（HANDTEST 2430 起、PLAN-v56 §4）。柔和模式的曲线在 ScrollModeTests。
// 期望值照 mac：那边一行 40 点，这边一格 120 个滚轮单位，倍数一样。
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
    public void OnlyMouseWheelsAreSmoothed()
    {
        // 一格一格的：一格 120；两格并成一个事件的照算
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120), Defaults, excluded: false));
        Assert.AreEqual(Smooth(240), ScrollSmoothing.Decide(new WheelInput(240), Defaults, excluded: false));
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), Defaults, excluded: false));
        // 触控板发的（WheelOrigin 认出来的）：原样放过，开着反向也不反
        var reverse = Defaults with { ReverseVertical = true, ReverseHorizontal = true };
        foreach (var delta in new[] { 1, -3, 8, 40, -119, 120, 300 })
        {
            Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(delta, Touchpad: true), reverse, excluded: false), $"delta {delta}");
        }

        // 停用的程序：不平滑、照样反向（mac issue #89 excludedAppsStillReverse，期望值照 mac）；没开反向就原样放过
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120), reverse, excluded: true));
        Assert.AreEqual(Flip(-120), ScrollSmoothing.Decide(new WheelInput(120, Horizontal: true), reverse, excluded: true));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120), Defaults, excluded: true));
        // 注入的（别的程序发的、我们自己的帧）、没有距离的：放过
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Injected: true), reverse, excluded: false));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(0), reverse, excluded: false));
    }

    /// <summary>
    /// 高分辨率滚轮（mac issue #103 hiResWheelIsSmoothedByPixels）：一格拆成好几小段、delta 是 120 的几分之一，原来当成触控板放过、平滑完全不起
    /// 作用。照样平滑，按它自己的零头算、不放大成一整格；反向、修饰键、停用的程序、平滑程度 0 和一格一格的一样。
    /// </summary>
    [TestMethod]
    public void HiResWheelIsSmoothed()
    {
        var notch = new WheelInput(-15);
        Assert.IsFalse(notch.Notched);
        Assert.AreEqual(Smooth(-15), ScrollSmoothing.Decide(notch, Defaults, excluded: false));
        // 一串加起来和不平滑时一样远：30 下，一点不差地放出去
        var motion = new ScrollMotion();
        for (var i = 0; i < 30; i++)
        {
            motion.Add(0, ScrollSmoothing.Decide(notch, Defaults, excluded: false).Amount);
        }

        var sent = 0;
        while (!motion.IsIdle)
        {
            sent += motion.Step(1.0 / 60, Defaults.Tau).Dy;
        }

        Assert.AreEqual(-450, sent);
        // 滚动距离照乘；拇指滚轮（横着的）同样；按着 Shift 的照样平滑
        Assert.AreEqual(Smooth(-30), ScrollSmoothing.Decide(notch, Defaults with { Speed = 200 }, excluded: false));
        Assert.AreEqual(Smooth(5), ScrollSmoothing.Decide(new WheelInput(5, Horizontal: true), Defaults, excluded: false));
        Assert.AreEqual(Smooth(-15), ScrollSmoothing.Decide(notch with { Shift = true }, Defaults, excluded: false));
        // 反向；按着 Alt / Ctrl、停用的程序、平滑程度 0：不平滑、照样反，正在滑的停下
        var reverse = Defaults with { ReverseVertical = true };
        Assert.AreEqual(Smooth(15), ScrollSmoothing.Decide(notch, reverse, excluded: false));
        Assert.AreEqual(Flip(15), ScrollSmoothing.Decide(notch with { Alt = true }, reverse, excluded: false));
        Assert.AreEqual(Flip(15), ScrollSmoothing.Decide(notch with { Control = true }, reverse, excluded: false));
        Assert.AreEqual(Flip(15), ScrollSmoothing.Decide(notch, reverse, excluded: true));
        Assert.AreEqual(Flip(15), ScrollSmoothing.Decide(notch, reverse with { Strength = 0 }, excluded: false));
        Assert.IsTrue(ScrollSmoothing.Halts(notch with { Control = true }, Flip(15)));
        // 屏幕边上的滚轮不换成调一档（一下只是一格的几分之一）
        Assert.IsNull(ScrollSmoothing.EdgeStep(notch, excluded: false));
    }

    /// <summary>
    /// 触控板和高分辨率滚轮都发零碎的 delta（PLAN-v56）：手指搭着触控板、或者接着触控板那一串（抬手之后的惯性）的是触控板，别的是滚轮鼠标。
    /// </summary>
    [TestMethod]
    public void OriginTellsTouchpadFromHiResWheel()
    {
        // 没碰过触控板：零碎的、整格的都是滚轮鼠标
        var origin = new WheelOrigin();
        Assert.IsFalse(origin.IsTouchpad(-15, 1000));
        Assert.IsFalse(origin.IsTouchpad(120, 1010));

        // 手指搭着、刚抬起：触控板；惯性接着发，离触点越来越远也还是它；断开一会儿再来的零碎就是滚轮鼠标
        origin.Touch(2000);
        Assert.IsTrue(origin.IsTouchpad(-3, 2010));
        for (uint time = 2100; time <= 4000; time += 100)
        {
            Assert.IsTrue(origin.IsTouchpad(-2, time), $"惯性 {time}");
        }

        Assert.IsFalse(origin.IsTouchpad(-15, 4000 + WheelOrigin.StreakWindow + 1));

        // 触控板上的手指离开很久之后拨滚轮：不算
        origin.Touch(6000);
        Assert.IsFalse(origin.IsTouchpad(-15, 6000 + WheelOrigin.TouchWindow + 1));

        // 触控板那一串里凑出来的整格还是触控板；手指搭着时拨一格一格的鼠标滚轮（没有零碎的那一串）照样是鼠标
        origin.Touch(8000);
        Assert.IsFalse(origin.IsTouchpad(120, 8005));
        Assert.IsTrue(origin.IsTouchpad(-7, 8010));
        Assert.IsTrue(origin.IsTouchpad(-120, 8020));
        // 整格的不续那一串：惯性停了接着拨鼠标，过了 StreakWindow 就认回来
        Assert.IsTrue(origin.IsTouchpad(-120, 8200));
        Assert.IsFalse(origin.IsTouchpad(-120, 8300));

        // 时刻绕回去（开机 49.7 天）、触点那条消息排在后面到：照样按差算
        origin.Touch(uint.MaxValue - 10);
        Assert.IsTrue(origin.IsTouchpad(-3, 20));
        origin = new WheelOrigin();
        origin.Touch(5000);
        Assert.IsTrue(origin.IsTouchpad(-3, 4980));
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
    /// 按住 Alt / Win（mac 的 ⌥ / ⌃，modifierActions）：原样（默认，不平滑）、滚快 4 倍、滚慢 4 倍；Ctrl 照旧交给程序；两个一起按有一个是原样就原样；
    /// 平滑程度 0 时滚快 / 滚慢照样放大缩小（τ 是 0，一帧放完）；滚快 / 滚慢的一格不停正在滑的那一段。
    /// </summary>
    [TestMethod]
    public void ModifierActions()
    {
        Assert.AreEqual(4.0, ScrollSmoothing.Factor(WheelModifierAction.Fast), "选单上写的是 4 倍");
        Assert.AreEqual(0.25, ScrollSmoothing.Factor(WheelModifierAction.Slow));
        var alt = new WheelInput(-120, Alt: true);
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(alt, Defaults, excluded: false));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Win: true), Defaults, excluded: false));
        var set = Defaults with { AltAction = WheelModifierAction.Fast, WinAction = WheelModifierAction.Slow };
        var fast = ScrollSmoothing.Decide(alt, set, excluded: false);
        Assert.AreEqual(Smooth(-480), fast);
        Assert.IsFalse(ScrollSmoothing.Halts(alt, fast));
        Assert.AreEqual(Smooth(60), ScrollSmoothing.Decide(new WheelInput(240, Win: true), set, excluded: false));
        Assert.AreEqual(Smooth(-480), ScrollSmoothing.Decide(alt with { Shift = true }, set, excluded: false));
        Assert.AreEqual(Smooth(-480), ScrollSmoothing.Decide(alt with { Win = true }, set, excluded: false), "一快一慢的照 Alt");
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(alt with { Control = true }, set, excluded: false), "Ctrl 照旧交给程序");
        // 停用的程序里照旧只反向
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(alt, set, excluded: true));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(alt with { Win = true }, set with { WinAction = WheelModifierAction.Raw }, excluded: false));
        // 平滑程度 0：不按修饰键的照原样，按着滚快的照样放大、一帧放完
        var off = set with { Strength = 0 };
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120), off, excluded: false));
        Assert.AreEqual(Smooth(-480), ScrollSmoothing.Decide(alt, off, excluded: false));
        var motion = new ScrollMotion();
        motion.Add(0, -480);
        Assert.AreEqual((0, -480), motion.Step(1.0 / 120, off.Tau));
        Assert.IsTrue(motion.IsIdle);
    }

    [TestMethod]
    public void ModifierValues()
    {
        Assert.AreEqual(WheelModifierAction.Fast, ScrollSmoothing.ParseModifier("fast"));
        Assert.AreEqual(WheelModifierAction.Slow, ScrollSmoothing.ParseModifier("slow"));
        foreach (var value in new[] { "raw", "zoom", "Fast", string.Empty, null })
        {
            Assert.AreEqual(WheelModifierAction.Raw, ScrollSmoothing.ParseModifier(value), value ?? "null");
        }

        foreach (var action in Enum.GetValues<WheelModifierAction>())
        {
            Assert.AreEqual(action, ScrollSmoothing.ParseModifier(ScrollSmoothing.ModifierValue(action)));
        }
    }

    /// <summary>「快速拨时滚得更远」关着（mac accelerationCanBeTurnedOff）：几格并成一个事件的也只算一格；高分辨率滚轮不管它。</summary>
    [TestMethod]
    public void AccelerationCanBeTurnedOff()
    {
        Assert.AreEqual(Smooth(360), ScrollSmoothing.Decide(new WheelInput(360), Defaults, excluded: false));
        var even = Defaults with { Accelerates = false };
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(360), even, excluded: false));
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120), even, excluded: false));
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-720, Horizontal: true), even, excluded: false));
        Assert.AreEqual(Smooth(-9), ScrollSmoothing.Decide(new WheelInput(-9), even, excluded: false));
        Assert.AreEqual(Smooth(120), ScrollSmoothing.Decide(new WheelInput(-240), even with { ReverseVertical = true }, excluded: false));
    }

    /// <summary>「左右滚动也平滑」关着（mac horizontalSmoothingCanBeTurnedOff）：横着的滚轮、按着 Shift 拨的照原样，开着的反向照旧；上下的照样平滑。</summary>
    [TestMethod]
    public void HorizontalSmoothingCanBeTurnedOff()
    {
        var vertical = Defaults with { SmoothsHorizontal = false };
        var sideways = new WheelInput(120, Horizontal: true);
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(sideways, vertical, excluded: false));
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-120, Shift: true), vertical, excluded: false));
        Assert.AreEqual(Smooth(-120), ScrollSmoothing.Decide(new WheelInput(-120), vertical, excluded: false));
        var reverse = vertical with { ReverseVertical = true, ReverseHorizontal = true };
        Assert.AreEqual(Flip(-120), ScrollSmoothing.Decide(sideways, reverse, excluded: false));
        Assert.AreEqual(Flip(120), ScrollSmoothing.Decide(new WheelInput(-120, Shift: true), reverse, excluded: false));
        Assert.IsTrue(ScrollSmoothing.Halts(sideways, WheelDecision.Pass), "不归平滑管的一下：滑着的那一段停下");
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
        // 触控板、注入的照旧放过
        Assert.AreEqual(WheelDecision.Pass, ScrollSmoothing.Decide(new WheelInput(-8, Touchpad: true), reverse, excluded: true));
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
        Assert.AreEqual(0.0416, (Defaults with { Strength = 1 }).Tau, 1e-9);
        Assert.AreEqual(0.2, (Defaults with { Strength = 100 }).Tau, 1e-9);
        Assert.AreEqual(0.2, (Defaults with { Strength = 500 }).Tau, 1e-9);
        // 平滑程度 0 不平滑：τ 是 0（按着滚快 / 滚慢的修饰键时一帧放完）
        Assert.AreEqual(0.0, (Defaults with { Strength = 0 }).Tau);
        // 设置页「拨一格约滑几秒」
        Assert.AreEqual(0.372, Defaults.GlideSeconds, 1e-9);
        Assert.AreEqual(0.0, (Defaults with { Strength = 0 }).GlideSeconds);
    }

    /// <summary>不归平滑管、又有距离的（触控板、按着修饰键的）：滑着的那一段停下；注入的（自己的帧）不停。</summary>
    [TestMethod]
    public void HaltsOnOtherWheels()
    {
        foreach (var wheel in new[] { new WheelInput(-120, Control: true), new WheelInput(-120, Alt: true), new WheelInput(8, Touchpad: true) })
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

    /// <summary>
    /// 起步是软的（两级低通，mac motionStartsSoftly）：第一帧不是最大的一步，几帧之内到最快，之后越来越慢；加起来照样一点不差；
    /// 设置页写的「拨一格约滑几秒」和真的滑完九成五差不多。
    /// </summary>
    [TestMethod]
    public void MotionStartsSoftly()
    {
        var motion = new ScrollMotion();
        motion.Add(0, 400);
        var frames = new List<int>();
        while (!motion.IsIdle && frames.Count < 1000)
        {
            frames.Add(motion.Step(1.0 / 120, Defaults.Tau).Dy);
        }

        Assert.AreEqual(400, frames.Sum());
        var peak = frames.IndexOf(frames.Max());
        Assert.IsTrue(frames[0] > 0 && frames[0] < frames[1], string.Join(", ", frames.Take(6)));
        Assert.IsTrue(peak is >= 1 and <= 4, $"最快的那一帧在第 {peak} 帧");
        // 过了最快那一帧就只慢不快（整数单位，允许差 1）
        for (var i = peak + 1; i + 1 < frames.Count; i++)
        {
            Assert.IsTrue(frames[i + 1] <= frames[i] + 1, $"第 {i} 帧");
        }

        var glide = frames.Where((_, index) => (index + 1) / 120.0 <= Defaults.GlideSeconds).Sum();
        Assert.IsTrue(glide is >= 370 and <= 392, $"{Defaults.GlideSeconds} 秒滑了 {glide}");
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
        motion.Add(-5, -10);
        Assert.AreEqual(-5.0, motion.RemainingX);
        Assert.AreEqual(-20.0, motion.RemainingY);
    }

    /// <summary>上下滑到一半改拨左右：剩下的扔掉，不斜着走；改回来同样（mac motionDropsOtherAxis，期望值照 mac）。</summary>
    [TestMethod]
    public void MotionDropsOtherAxis()
    {
        var tau = Defaults.Tau;
        var motion = new ScrollMotion();
        for (var i = 0; i < 5; i++)
        {
            motion.Add(0, -40);
        }

        for (var i = 0; i < 6; i++)
        {
            motion.Step(1.0 / 60, tau);
        }

        Assert.IsTrue(motion.RemainingY < -40);
        motion.Add(40, 0);
        Assert.AreEqual(40.0, motion.RemainingX);
        Assert.AreEqual(0.0, motion.RemainingY);
        var sent = 0;
        for (var i = 0; i < 3; i++)
        {
            var (dx, dy) = motion.Step(1.0 / 60, tau);
            Assert.AreEqual(0, dy);
            sent += dx;
        }

        Assert.IsTrue(sent > 0 && motion.RemainingX > 0);
        motion.Add(0, 40);
        Assert.AreEqual(0.0, motion.RemainingX);
        Assert.AreEqual(40.0, motion.RemainingY);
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
        // 两级加起来是浮点和：差在最后几位
        Assert.AreEqual(left + 120, motion.RemainingY, 1e-9);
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

    /// <summary>连着快拨：第三下起一下比一下远；慢慢翻、拨得少、停久了、一直不抬手、换方向换地方都是 1 倍（mac flicksReachFurther，期望值照 mac）。</summary>
    [TestMethod]
    public void FlicksReachFurther()
    {
        var flicks = new WheelFlicks();
        CollectionAssert.AreEqual(new[] { 1, 1, 1.5, 2.25 }, Roll(ref flicks, 4));
        flicks = default;
        Assert.AreEqual(WheelFlicks.Limit, Roll(ref flicks, 20)[^1]);
        foreach (var (notches, step, rest) in new[] { (1, 0.0, 0.2), (2, 0.03, 0.25), (6, 0.1, 0.25), (5, 0.03, 0.5) })
        {
            flicks = default;
            Assert.IsTrue(Roll(ref flicks, 8, notches, step, rest).All(factor => factor == 1), $"{notches} 格、{step} 秒、停 {rest} 秒");
        }

        flicks = default;
        CollectionAssert.AreEqual(new[] { 1.0 }, Roll(ref flicks, 1, notches: 200));
        foreach (var (dx, dy, target) in new[] { (0.0, 40.0, default(ScrollTarget)), (-40.0, 0.0, default(ScrollTarget)), (0.0, -40.0, new ScrollTarget(7, 7)) })
        {
            flicks = default;
            Assert.AreEqual(3.375, Roll(ref flicks, 5)[^1]);
            Assert.AreEqual(1.0, flicks.Factor(dx, dy, 101.7, target));
        }

        // Windows 上把几格并成一个事件的鼠标：两个事件四格也算一下快拨
        flicks = default;
        var time = 0.0;
        var last = 0.0;
        for (var i = 0; i < 3; i++, time += 0.25)
        {
            flicks.Factor(0, -240, time, notches: 2);
            time += 0.03;
            last = flicks.Factor(0, -240, time, notches: 2);
        }

        Assert.AreEqual(1.5, last);
    }

    /// <summary>拨 count 下，每下 notches 格、格与格 step 秒、两下之间停 rest 秒；返回每一下最后一格的倍数。</summary>
    private static double[] Roll(ref WheelFlicks flicks, int count, int notches = 5, double step = 0.03, double rest = 0.25)
    {
        var time = 100.0;
        var factors = new double[count];
        for (var i = 0; i < count; i++)
        {
            for (var notch = 0; notch < notches; notch++)
            {
                time += notch > 0 ? step : 0;
                factors[i] = flicks.Factor(0, -40, time);
            }

            time += rest;
        }

        return factors;
    }

    /// <summary>按住 Ctrl 平滑缩放：只认单独按着 Ctrl 的上下滚轮，往前拨一律放大，不管反向（mac commandZooms；mac 的 0.1 对数 = 这里的一格）。</summary>
    [TestMethod]
    public void ControlZooms()
    {
        var settings = Defaults with { CtrlZooms = true, ReverseVertical = true, Speed = 300 };
        int? Zoom(WheelInput wheel, bool excluded = false) => ScrollSmoothing.ZoomStep(wheel, settings, excluded);
        Assert.IsNull(ScrollSmoothing.ZoomStep(new WheelInput(120, Control: true), Defaults, excluded: false));
        Assert.AreEqual(120, Zoom(new WheelInput(120, Control: true)));
        Assert.AreEqual(-120, Zoom(new WheelInput(-120, Control: true)));
        Assert.IsNull(Zoom(new WheelInput(120, Control: true), excluded: true));
        foreach (var wheel in new[]
                 {
                     new WheelInput(120), new WheelInput(120, Horizontal: true, Control: true), new WheelInput(0, Control: true),
                     new WheelInput(120, Alt: true, Control: true), new WheelInput(120, Shift: true, Control: true),
                     new WheelInput(120, Control: true, Win: true), new WheelInput(30, Control: true, Touchpad: true),
                     new WheelInput(30, Control: true, Injected: true),
                 })
        {
            Assert.IsNull(Zoom(wheel), $"{wheel}");
        }

        // 高分辨率滚轮照它自己的零头，一下最多一格
        Assert.AreEqual(30, Zoom(new WheelInput(30, Control: true)));
        Assert.AreEqual(-120, Zoom(new WheelInput(-1210, Control: true)));
    }

    [TestMethod]
    public void FrameRateFollowsTheScreen()
    {
        foreach (var (hertz, rate) in new[] { (0u, 60.0), (1u, 60.0), (50u, 50.0), (60u, 60.0), (75u, 75.0), (144u, 144.0), (360u, 240.0) })
        {
            Assert.AreEqual(rate, ScrollSmoothing.FrameRate(hertz), $"{hertz}");
        }

        Assert.IsTrue(ScrollSmoothing.IsMenuClass("#32768") && ScrollSmoothing.IsMenuClass("ComboLBox"));
        Assert.IsFalse(ScrollSmoothing.IsMenuClass("Chrome_WidgetWin_1") || ScrollSmoothing.IsMenuClass(null));
        Assert.AreEqual(ScrollMode.Soft, ScrollSmoothing.ParseMode("soft"));
        Assert.AreEqual(ScrollMode.Classic, ScrollSmoothing.ParseMode("别的"));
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

    /// <summary>哪一格换成调一档：只要一格一格的竖着的滚轮、不带修饰键、不是注入的和触控板的、没停用；往前拨是调高。</summary>
    [TestMethod]
    public void EdgeStepFollowsTheHand()
    {
        Assert.AreEqual(1, ScrollSmoothing.EdgeStep(new WheelInput(120), excluded: false));
        Assert.AreEqual(-1, ScrollSmoothing.EdgeStep(new WheelInput(-360), excluded: false));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120), excluded: true));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120, Horizontal: true), excluded: false));
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(8), excluded: false), "高分辨率滚轮");
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120, Touchpad: true), excluded: false), "触控板");
        Assert.IsNull(ScrollSmoothing.EdgeStep(new WheelInput(120, Injected: true), excluded: false));
        foreach (var wheel in new[]
                 {
                     new WheelInput(120, Alt: true), new WheelInput(120, Shift: true), new WheelInput(120, Control: true), new WheelInput(120, Win: true),
                 })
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
