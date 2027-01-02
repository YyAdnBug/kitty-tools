// 各步耗时只记最慢的一步和总共多久（Core/StepTimer.cs）。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class StepTimerTests
{
    [TestMethod]
    public void KeepsTheSlowestStepAndTheTotal()
    {
        var now = 100L;
        var timer = new StepTimer(() => now);
        Assert.AreEqual(("-", 0L), timer.Slowest);
        now = 103;
        timer.Mark("source");
        now = 143;
        timer.Mark("text");
        now = 150;
        timer.Mark("record");
        now = 155;
        Assert.AreEqual(("text", 40L), timer.Slowest);
        Assert.AreEqual(55L, timer.Total, "没记步的那一段也算在总共里");
    }
}
