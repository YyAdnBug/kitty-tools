// 弹簧采样（PLAN-v62）：和 SwiftUI 的 Spring(duration:bounce:) 逐点对得上。期望值是在 mac 上直接问 SwiftUI 的
// （Spring(duration:bounce:).value(target: 1, initialVelocity:, time:)，2026-12-31），别改：对不上就是弹簧写错了。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class SpringEaseTests
{
    private static readonly double[] Times = { 0.02, 0.05, 0.1, 0.15, 0.2, 0.3, 0.4 };

    /// <summary>七条命名曲线在 0.02–0.4 s 走到哪（SwiftUI 给的五位小数；停稳以后我们直接给 1，所以容差 0.0011）。</summary>
    [TestMethod]
    [DataRow(0.16, 0.15, new[] { 0.19759, 0.64234, 0.96662, 1.00627, 1.00239, 0.99996, 1.00000 }, DisplayName = "snap")]
    [DataRow(0.26, 0.10, new[] { 0.08756, 0.35878, 0.73993, 0.92129, 0.98368, 1.00152, 1.00038 }, DisplayName = "glide")]
    [DataRow(0.24, 0.0, new[] { 0.09744, 0.37636, 0.73607, 0.90292, 0.96681, 0.99656, 0.99968 }, DisplayName = "settle")]
    [DataRow(0.32, 0.25, new[] { 0.06317, 0.29025, 0.68791, 0.92469, 1.01412, 1.01815, 1.00149 }, DisplayName = "pop")]
    [DataRow(0.42, 0.22, new[] { 0.03826, 0.18826, 0.50291, 0.75767, 0.91342, 1.01622, 1.01438 }, DisplayName = "island")]
    [DataRow(0.34, 0.0, new[] { 0.05359, 0.23631, 0.55129, 0.76411, 0.88343, 0.97441, 0.99483 }, DisplayName = "retract")]
    [DataRow(0.5, 0.55, new[] { 0.02918, 0.15976, 0.49569, 0.83368, 1.07422, 1.19932, 1.07426 }, DisplayName = "swing")]
    public void MatchesSwiftUI(double duration, double bounce, double[] expected)
    {
        var spec = new SpringSpec(duration, bounce);
        for (var index = 0; index < Times.Length; index++)
        {
            Assert.AreEqual(expected[index], SpringEase.At(spec, Times[index]), 0.0011, $"{Times[index]} s");
        }
    }

    [TestMethod]
    public void SettlesExactlyAtTheEnd()
    {
        foreach (var curve in Enum.GetValues<MotionCurve>())
        {
            if (MotionCurves.Of(curve) is not { } spec)
            {
                continue;
            }

            Assert.AreEqual(0, SpringEase.At(spec, 0), 1e-12);
            Assert.AreEqual(0, SpringEase.At(spec, -1), 1e-12);
            Assert.AreEqual(1, SpringEase.At(spec, spec.SettleSeconds));
            // 停稳那一刻离终点不到千分之一，以后也不再超出；停稳时间比感知时长长、不到它的三倍
            for (var late = spec.SettleSeconds; late < 3; late += 0.01)
            {
                Assert.AreEqual(1, MotionCurves.SpringProgress(spec, late), 0.0011, curve.ToString());
            }

            Assert.IsTrue(spec.SettleSeconds > spec.Duration && spec.SettleSeconds < 3 * spec.Duration, curve.ToString());
        }
    }

    /// <summary>采样的关键帧：时刻严格往后、最后一帧正好在终点、帧与帧之间连直线离解析解不到 1.5%。</summary>
    [TestMethod]
    public void SamplesFollowTheCurve()
    {
        foreach (var spec in new[] { new SpringSpec(0.16, 0.15), new SpringSpec(0.24, 0), new SpringSpec(0.42, 0.22), new SpringSpec(0.5, 0.55) })
        {
            var last = new SpringSample(0, 0, 0);
            foreach (var sample in SpringEase.Samples(spec))
            {
                Assert.IsTrue(sample.At > last.At);
                var middle = (last.At + sample.At) / 2 * spec.SettleSeconds;
                Assert.AreEqual(MotionCurves.SpringProgress(spec, middle), (last.Progress + sample.Progress) / 2, 0.015, $"{spec} {middle}");
                last = sample;
            }

            Assert.AreEqual(new SpringSample(1, 1, 0), last);
        }
    }

    /// <summary>带着速度接上（SwiftUI：glide、initialVelocity 5 的四个点）：采样里的 Carry 乘上速度加进去就是它。</summary>
    [TestMethod]
    public void VelocityCarriesOver()
    {
        var glide = new SpringSpec(0.26, 0.10);
        var run = new SpringRun(glide, 0, 1, 5);
        Assert.AreEqual(0.15181, run.At(0.02).Value, 1e-4);
        Assert.AreEqual(0.43920, run.At(0.05).Value, 1e-4);
        Assert.AreEqual(0.78680, run.At(0.10).Value, 1e-4);
        Assert.AreEqual(0.98894, run.At(0.20).Value, 1e-4);
        foreach (var sample in SpringEase.Samples(glide))
        {
            Assert.AreEqual(run.At(sample.At * glide.SettleSeconds).Value, sample.Progress + 5 * sample.Carry, 1e-9);
        }
    }

    [TestMethod]
    public void TurningKeepsPositionAndSpeed()
    {
        var run = new SpringRun(new SpringSpec(0.18, 0), 100, 400);
        var (value, velocity) = run.At(0.05);
        var turned = run.Turn(new SpringSpec(0.14, 0), 100, 0.05);
        Assert.AreEqual((value, velocity), turned.At(0), "半路换目标：位置、速度都接着");
        Assert.IsTrue(turned.At(0.005).Value > value, "先顺着原来的方向再走一点才回头");
        Assert.AreEqual(100, turned.At(1).Value);
        Assert.AreEqual((400.0, 0.0), run.At(1), "停稳了就是终点、不动");
    }
}
