// 列表挪一格（Core/ListStep.cs）。期望值照 mac StyleTests.listStep。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class ListStepTests
{
    [TestMethod]
    public void SinglePressWraps()
    {
        Assert.AreEqual(4, ListStep.Next(0, -1, 5, repeats: false));
        Assert.AreEqual(0, ListStep.Next(4, 1, 5, repeats: false));
    }

    [TestMethod]
    public void HoldingStopsAtTheEnds()
    {
        Assert.AreEqual(0, ListStep.Next(0, -1, 5, repeats: true));
        Assert.AreEqual(4, ListStep.Next(4, 1, 5, repeats: true));
        Assert.AreEqual(3, ListStep.Next(2, 1, 5, repeats: true));
    }

    [TestMethod]
    public void OneRowStaysPut()
    {
        Assert.AreEqual(0, ListStep.Next(0, 1, 1, repeats: false));
        Assert.AreEqual(0, ListStep.Next(0, -1, 1, repeats: true));
    }
}
