// 滚动模式「柔和」的曲线（PLAN-v74，照 mac ScrollResponseTests、ScrollTailTests，41cd47d1）：短于 35 点和经典一模一样、总和不丢、第一帧不晚、
// 末段匀着收不回弹、换方向换地方照样扔掉剩下的。数和断言照 mac：那边一个单位是一个点，所以这里 point 一律给 1。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScrollModeTests
{
    private static readonly int[] Rates = { 60, 75, 90, 120, 144, 165, 240 };

    private static (int Dx, int Dy) Step(ref ScrollMotion motion, double dt, double tau, GlideMode mode, double? interval = null)
        => motion.Step(dt, tau, mode, interval, point: 1);

    private static List<int> Replay(int hertz, GlideMode mode, int points = 40, double tau = 0.12)
    {
        var motion = new ScrollMotion();
        motion.Add(0, points);
        var frames = new List<int>();
        while (!motion.IsIdle && frames.Count < 2 * hertz)
        {
            frames.Add(Step(ref motion, 1.0 / hertz, tau, mode).Dy);
        }

        Assert.IsTrue(motion.IsIdle);
        return frames;
    }

    [TestMethod]
    public void OnlyNotchedWheelsAreSoft()
    {
        var settings = new ScrollSettings();
        Assert.AreEqual(GlideMode.Classic, settings.ModeFor(notched: true));
        settings = settings with { Mode = GlideMode.Soft };
        Assert.AreEqual(GlideMode.Soft, settings.ModeFor(notched: true));
        Assert.AreEqual(GlideMode.Classic, settings.ModeFor(notched: false));
        Assert.AreEqual(GlideMode.Classic, (settings with { Strength = 0 }).ModeFor(notched: true));
    }

    /// <summary>每 47 毫秒拨一格、快慢交替：柔和的帧与帧之间突变更少，总和一样。</summary>
    [TestMethod]
    public void SteadierDuringInput()
    {
        foreach (var hertz in new[] { 60, 75, 120, 144 })
        {
            Assert.IsTrue(Sustained(GlideMode.Soft, hertz) < Sustained(GlideMode.Classic, hertz), $"{hertz}");
        }
    }

    private static int Sustained(GlideMode mode, int hertz)
    {
        var motion = new ScrollMotion();
        var dt = 1.0 / hertz;
        var distances = new[] { 40, 40, 145, 190, 40, 40, 130, 240 };
        var (inputs, expected, actual, changes, last) = (0, 0, 0, 0, 0);
        for (var tick = 0; tick < 3 * hertz; tick++)
        {
            if (tick * dt >= inputs * 0.047)
            {
                var points = distances[inputs % distances.Length];
                motion.Add(-points, 0);
                expected -= points;
                inputs++;
            }

            var step = Step(ref motion, dt, 0.12, mode).Dx;
            changes += tick > hertz / 2 ? Math.Abs(step - last) : 0;
            actual += step;
            last = step;
        }

        for (var i = 0; i < 2 * hertz && !motion.IsIdle; i++)
        {
            actual += Step(ref motion, dt, 0.12, mode).Dx;
        }

        Assert.IsTrue(motion.IsIdle);
        Assert.AreEqual(expected, actual);
        return changes;
    }

    [TestMethod]
    public void ReversalAndTargetChange()
    {
        var motion = new ScrollMotion();
        motion.Add(0, 400);
        Step(ref motion, 0.016, 0.12, GlideMode.Soft);
        motion.Add(0, -80);
        Assert.AreEqual(-80.0, motion.RemainingY);
        motion.Add(40, 0, new ScrollTarget(123, 123));
        Assert.AreEqual(0.0, motion.RemainingY);
        Assert.AreEqual(40, Step(ref motion, 0.01, 0, GlideMode.Soft).Dx);
        Assert.IsTrue(motion.IsIdle);
    }

    /// <summary>设置页写的「拨一格约滑几秒」：柔和是照 60 帧真放一遍、滑完九成五的那一帧（mac softGlidePreview）。</summary>
    [TestMethod]
    public void GlidePreview()
    {
        Assert.AreEqual(0.0, new ScrollSettings(0, Mode: GlideMode.Soft).PreviewSeconds());
        Assert.AreEqual(new ScrollSettings().GlideSeconds, new ScrollSettings().PreviewSeconds());
        foreach (var speed in new[] { 50, 80, 90, 100, 300 })
        {
            var settings = new ScrollSettings(50, speed, Mode: GlideMode.Soft);
            var motion = new ScrollMotion();
            motion.Add(0, settings.UnitsPerNotch);
            var frames = new List<int>();
            while (!motion.IsIdle && frames.Count < 600)
            {
                frames.Add(motion.Step(1.0 / 60, settings.Tau, GlideMode.Soft).Dy);
            }

            var frame = (int)Math.Round(settings.PreviewSeconds() * 60);
            Assert.IsTrue(frames.Take(frame).Sum() * 100 < settings.UnitsPerNotch * 95, $"{speed}");
            Assert.IsTrue(frames.Take(frame + 1).Sum() * 100 >= settings.UnitsPerNotch * 95, $"{speed}");
        }
    }

    [TestMethod]
    public void TailStaysContinuous()
    {
        foreach (var hertz in Rates)
        {
            var classic = Replay(hertz, GlideMode.Classic);
            var soft = Replay(hertz, GlideMode.Soft);
            Assert.AreEqual(40, soft.Sum());
            Assert.IsTrue(soft.Count(frame => frame == 0) < classic.Count(frame => frame == 0), $"{hertz}");
            Assert.IsTrue(LongestGap(soft) < LongestGap(classic), $"{hertz}");
            Assert.IsTrue(soft.Count * 100 >= classic.Count * 85, $"{hertz}");
        }
    }

    private static int LongestGap(List<int> frames)
    {
        var (longest, run) = (0, 0);
        foreach (var frame in frames)
        {
            run = frame == 0 ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return longest;
    }

    [TestMethod]
    public void DistanceAndOnset()
    {
        foreach (var hertz in Rates)
        {
            foreach (var tau in new[] { 0.0416, 0.08, 0.12, 0.16, 0.2 })
            {
                foreach (var points in new[] { 5, 10, 20, 30, 34, 35, 36, 40, 80, 120, 160, 480 })
                {
                    var classic = Replay(hertz, GlideMode.Classic, points, tau);
                    var soft = Replay(hertz, GlideMode.Soft, points, tau);
                    var what = $"{hertz} {tau} {points}";
                    Assert.AreEqual(points, soft.Sum(), what);
                    Assert.AreEqual(classic.FindIndex(frame => frame != 0), soft.FindIndex(frame => frame != 0), what);
                    Assert.IsTrue(soft.Count * 100 >= classic.Count * 85 && soft.Count * 100 <= classic.Count * 115, what);
                    if (points < 35)
                    {
                        CollectionAssert.AreEqual(classic, soft, what);
                    }
                }
            }
        }
    }

    [TestMethod]
    public void KeepsMovingUntilRest()
    {
        foreach (var hertz in new[] { 60, 75 })
        {
            var soft = Replay(hertz, GlideMode.Soft);
            Assert.IsFalse(soft.Contains(0), $"{hertz}");
            Assert.IsTrue(soft.TakeLast(10).All(frame => frame == 1), $"{hertz}");
        }

        // 帧的间隔有一点抖：末段照样一个一个地收，不回弹
        foreach (var rate in new[] { 60.0, 75 })
        {
            foreach (var points in new[] { -120.0, -40, 40, 80, 120 })
            {
                var motion = new ScrollMotion();
                motion.Add(points, -points);
                var frames = new List<int>();
                while (!motion.IsIdle && frames.Count < 120)
                {
                    var jitter = frames.Count % 2 == 0 ? 0.0003 : -0.0003;
                    var (dx, dy) = Step(ref motion, 1 / rate + jitter, 0.12, GlideMode.Soft, 1 / rate);
                    Assert.AreEqual(dx, -dy);
                    frames.Add(dx);
                }

                Assert.IsTrue(motion.IsIdle);
                Assert.AreEqual((int)points, frames.Sum());
                Assert.IsTrue(frames.TakeLast(10).All(frame => Math.Abs(frame) == 1), $"{rate} {points}");
            }
        }
    }

    /// <summary>连着拨一串：减速一直到快停，不会减完速再匀着滑三分之一秒。</summary>
    [TestMethod]
    public void BurstSlowsThroughFinish()
    {
        foreach (var rate in new[] { 60.0, 75 })
        {
            foreach (var sign in new[] { 1, -1 })
            {
                var motion = new ScrollMotion();
                var total = 0;
                foreach (var distance in new[] { 40, 40, 140, 200 })
                {
                    motion.Add(0, distance * sign);
                    total += Step(ref motion, 1 / rate, 0.12, GlideMode.Soft).Dy;
                    total += Step(ref motion, 1 / rate, 0.12, GlideMode.Soft).Dy;
                }

                var speeds = new List<double>();
                while (!motion.IsIdle && speeds.Count < 120)
                {
                    var before = motion.RemainingY;
                    total += Step(ref motion, 1 / rate, 0.12, GlideMode.Soft).Dy;
                    speeds.Add(Math.Abs(before - motion.RemainingY) * rate);
                }

                Assert.IsTrue(motion.IsIdle);
                Assert.AreEqual(420 * sign, total);
                Assert.IsTrue(Enumerable.Reverse(speeds).TakeWhile(speed => speed <= rate * 1.1).Count() / rate < 0.18, $"{rate}");
                Assert.IsTrue(speeds.Count / rate > 0.5, $"{rate}");
            }
        }
    }

    /// <summary>两个轴各看各的：短的那个轴照经典走，不受另一个轴影响；又拨了一小格，短不短重新算。</summary>
    [TestMethod]
    public void ShortDistancesStayClassic()
    {
        foreach (var points in new[] { 5.0, -10, 20, -34.9 })
        {
            foreach (var hertz in new[] { 60.0, 75, 120, 240 })
            {
                var classic = new ScrollMotion();
                classic.Add(points, 40);
                var soft = classic;
                var changed = false;
                for (var i = 0; i < hertz && !(classic.IsIdle && soft.IsIdle); i++)
                {
                    var a = Step(ref classic, 1 / hertz, 0.12, GlideMode.Classic);
                    var b = Step(ref soft, 1 / hertz, 0.12, GlideMode.Soft);
                    Assert.AreEqual(a.Dx, b.Dx);
                    Assert.AreEqual(classic.RemainingX, soft.RemainingX);
                    changed |= a.Dy != b.Dy;
                }

                Assert.IsTrue(changed && classic.IsIdle && soft.IsIdle, $"{points} {hertz}");
            }
        }

        var motion = new ScrollMotion();
        motion.Add(0, 40);
        for (var i = 0; i < 32; i++)
        {
            Step(ref motion, 1.0 / 120, 0.12, GlideMode.Soft);
        }

        motion.Add(0, 5);
        var original = motion;
        for (var i = 0; i < 120 && !motion.IsIdle; i++)
        {
            var a = Step(ref original, 1.0 / 120, 0.12, GlideMode.Classic);
            var b = Step(ref motion, 1.0 / 120, 0.12, GlideMode.Soft);
            Assert.AreEqual(a.Dy, b.Dy);
            Assert.AreEqual(original.RemainingY, motion.RemainingY);
        }

        Assert.IsTrue(original.IsIdle && motion.IsIdle);
    }

    /// <summary>帧的间隔忽长忽短、一串连着拨：方向不变、总和不丢。</summary>
    [TestMethod]
    public void IrregularTimingKeepsDistance()
    {
        var intervals = new[] { 0.007, 0.012, 0.016, 0.08, 0.004 };
        foreach (var tau in new[] { 0.0, 0.0416, 0.12, 0.2 })
        {
            foreach (var mode in new[] { GlideMode.Classic, GlideMode.Soft })
            {
                var motion = new ScrollMotion();
                var (x, y) = (0, 0);
                for (var i = 0; i < 200; i++)
                {
                    if (i is 0 or 2 or 5 or 8 or 12)
                    {
                        motion.Add(-40, 80);
                    }

                    var (dx, dy) = Step(ref motion, intervals[i % intervals.Length], tau, mode);
                    Assert.IsTrue(dx <= 0 && dy >= 0);
                    x += dx;
                    y += dy;
                }

                Assert.IsTrue(motion.IsIdle);
                Assert.AreEqual(-200, x);
                Assert.AreEqual(400, y);
            }
        }

        foreach (var hertz in new[] { 60, 75, 120, 144, 240 })
        {
            foreach (var scale in new[] { 0.9, 1.0, 1.5 })
            {
                var motion = new ScrollMotion();
                var distances = new[] { 40.0, 40, 140, 200, 180 };
                var total = 0;
                for (var i = 0; i < hertz * 3; i++)
                {
                    if (i % 3 == 0 && i / 3 < distances.Length)
                    {
                        motion.Add(scale * distances[i / 3], -scale * distances[i / 3]);
                    }

                    var (dx, dy) = Step(ref motion, i == 17 ? 0.08 : 1.0 / hertz, 0.12, GlideMode.Soft);
                    Assert.IsTrue(dx >= 0 && dy == -dx);
                    total += dx;
                }

                Assert.IsTrue(motion.IsIdle);
                Assert.AreEqual((int)(600 * scale), total);
            }
        }
    }

    // 跟着屏幕刷新信号出帧（mac ScrollClockTests.pulseTiming）
    [TestMethod]
    public void PulsesFollowTheScreen()
    {
        foreach (var hertz in new[] { 60, 75, 120, 144, 240 })
        {
            var interval = 1.0 / hertz;
            // 第一帧是拨下去当场发的：紧跟着的那次刷新不再发；过了投递偏移已经超过半帧的照发
            Assert.IsTrue(ScrollSmoothing.SkipsPulse(interval * 0.1, interval), $"{hertz}");
            Assert.IsFalse(ScrollSmoothing.SkipsPulse(interval * 0.25, interval), $"{hertz}");
            // 稳着走时：上一帧晚发了三成，离下一次刷新约七成帧长
            Assert.IsFalse(ScrollSmoothing.SkipsPulse(interval * (1 - ScrollSmoothing.DeliveryPhase), interval), $"{hertz}");
            Assert.IsTrue(ScrollSmoothing.PulseTimeout(interval) > interval * 2, $"{hertz}");
            Assert.IsTrue(ScrollSmoothing.PulseTimeout(interval) <= ScrollMotion.MaxStep, $"{hertz}");
        }
    }
}
