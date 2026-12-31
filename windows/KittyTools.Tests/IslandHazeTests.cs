// 刘海岛换内容时糊多少（Core IslandHaze.cs，PLAN-v67；数照 mac IslandView：8 / 6、离开 .18 easeIn、来 smooth .28 晚 .06）。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandHazeTests
{
    private static readonly HazeArrival Emerge = new(new SpringSpec(0.28, 0), Delay: 0.06);

    [TestMethod]
    public void LeavingEndsAtTheFullRadius()
    {
        var (seconds, keys) = IslandHaze.Frames(leaves: true, comes: null, IslandHaze.Content);
        Assert.AreEqual(0.18, seconds, 1e-9);
        Assert.AreEqual(0, keys[0].Amount, 1e-6);
        Assert.AreEqual(8, keys[^1].Amount, 1e-6);
        for (var index = 1; index < keys.Count; index++)
        {
            Assert.IsTrue(keys[index].Amount >= keys[index - 1].Amount, $"第 {index} 帧");
        }
    }

    [TestMethod]
    public void ArrivingStartsBlurredAndEndsSharp()
    {
        var (seconds, keys) = IslandHaze.Frames(leaves: false, Emerge, IslandHaze.Content);
        Assert.AreEqual(0.06 + Emerge.Spring.SettleSeconds, seconds, 1e-9);
        Assert.AreEqual(8, keys[0].Amount, 1e-6);
        Assert.AreEqual(0, keys[^1].Amount, 1e-6);
    }

    [TestMethod]
    public void SwappingRisesAndFallsWithoutAJump()
    {
        var (_, keys) = IslandHaze.Frames(leaves: true, Emerge, IslandHaze.Content);
        // 一上来旧的还清楚，最后新的是清楚的，中间糊一下
        Assert.AreEqual(0, keys[0].Amount, 1e-6);
        Assert.AreEqual(0, keys[^1].Amount, 1e-6);
        var peak = keys.Max(key => key.Amount);
        Assert.IsTrue(peak is > 2 and < 8, $"{peak}");
        for (var index = 1; index < keys.Count; index++)
        {
            Assert.IsTrue(Math.Abs(keys[index].Amount - keys[index - 1].Amount) < 2.5, $"第 {index} 帧");
        }
    }

    [TestMethod]
    public void NothingMovingNeedsNoFrames() => Assert.AreEqual(0, IslandHaze.Frames(leaves: false, comes: null, 8).Seconds);
}
