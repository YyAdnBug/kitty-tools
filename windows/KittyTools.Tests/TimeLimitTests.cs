using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TimeLimitTests
{
    [TestMethod]
    public void ReturnsWhatTheWorkReturns()
        => Assert.AreEqual(7, TimeLimit.Within(Environment.TickCount64 + 5000, () => 7));

    [TestMethod]
    public void StuckWorkTimesOut()
    {
        var began = Environment.TickCount64;
        Assert.ThrowsExactly<TimeoutException>(() => TimeLimit.Within(began + 100, () =>
        {
            Thread.Sleep(3000);
            return 0;
        }));
        Assert.IsTrue(Environment.TickCount64 - began < 2000);
    }

    [TestMethod]
    public void WorkErrorsComeOutAsThemselves()
        => Assert.ThrowsExactly<InvalidOperationException>(
            () => TimeLimit.Within<int>(Environment.TickCount64 + 5000, () => throw new InvalidOperationException()));
}
