// 对照原图改字窗口的几处算术（Core TextProofLayout，PLAN-v64）。制表位的期望值照 mac ProofText.tabStops：每列最宽的一格（至少 24）再加 24。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TextProofLayoutTests
{
    [TestMethod]
    public void RevealMovesOnlyAsFarAsNeeded()
    {
        // 全在眼前：不动
        Assert.AreEqual(100.0, TextProofLayout.Reveal(100, 200, 120, 150));
        // 在上面、在下面：刚好露出来
        Assert.AreEqual(40.0, TextProofLayout.Reveal(100, 200, 40, 70));
        Assert.AreEqual(250.0, TextProofLayout.Reveal(100, 200, 400, 450));
        // 比视野还大、贴着边外扩到负数
        Assert.AreEqual(300.0, TextProofLayout.Reveal(100, 200, 300, 900));
        Assert.AreEqual(0.0, TextProofLayout.Reveal(100, 200, -4, 30));
    }

    [TestMethod]
    public void TabStopsFollowTheWidestCell()
    {
        var rows = new List<List<string>> { new() { "名称", "a" }, new() { "很长的一格" }, new() { "", "b", "ccccc" } };
        var stops = TextProofLayout.TabStops(rows, cell => cell.Length * 10);
        CollectionAssert.AreEqual(new[] { 74.0, 122.0, 196.0 }, stops.ToArray());
        Assert.AreEqual(0, TextProofLayout.TabStops(new List<List<string>>(), _ => 0).Count);
    }

    [TestMethod]
    public void FindWrapsAround()
    {
        const string Text = "one two ONE two";
        Assert.AreEqual(0, TextProofLayout.Find(Text, "one", 0, 0, backwards: false));
        Assert.AreEqual(8, TextProofLayout.Find(Text, "one", 3, 0, backwards: false));
        Assert.AreEqual(0, TextProofLayout.Find(Text, "one", 11, 8, backwards: false));
        Assert.AreEqual(0, TextProofLayout.Find(Text, "one", 11, 8, backwards: true));
        Assert.AreEqual(8, TextProofLayout.Find(Text, "one", 3, 0, backwards: true));
        Assert.AreEqual(-1, TextProofLayout.Find(Text, "three", 0, 0, backwards: false));
        Assert.AreEqual(-1, TextProofLayout.Find(Text, "", 0, 0, backwards: false));
    }
}
