// 增量翻译的规则（PLAN-v60 §1）：新带来的一段接不接、怎么接，整篇重翻的时候卡片上摆什么。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TranslateAppendTests
{
    private const int Max = CopyTranslateRules.MaxSourceBytes;

    [TestMethod]
    public void NewTextStartsItsOwnParagraph()
    {
        Assert.AreEqual("A\n\nB", TranslateAppend.Source("A", "B"));
        Assert.AreEqual("B", TranslateAppend.Source("", " B\r\n"));
        Assert.AreEqual("A", TranslateAppend.Source("A", " "));
        // 原文框里的换行是 \r，划词来的是 \r\n：接起来都是 \n，段间只空一行
        Assert.AreEqual("a\nb\n\nc\nd", TranslateAppend.Source("a\rb\r\r", "\r\nc\r\nd\r\n"));
    }

    [TestMethod]
    public void TheSamePieceTwiceIsNotAppended()
    {
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan("A", " A\r\n", Max));
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan("A\r\rB\rb", "B\r\nb", Max));
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\n\nB", "A", Max), "隔了一段的照接");
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\n\nxB", "B", Max), "只是结尾几个字一样");
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("", "A", Max), "第一段");
        Assert.IsFalse(TranslateAppend.Repeats("A", "  "));
        Assert.IsFalse(TranslateAppend.Repeats("", "A"));
    }

    [TestMethod]
    public void TheLimitCountsTheWholeText()
    {
        var source = new string('字', 10);
        // 10 个字 30 字节 + 空行 2 + 新的一段
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan(source, "abc", 35));
        Assert.AreEqual(AppendStep.TooLong, TranslateAppend.Plan(source, "abcd", 35));
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan(source, source, 35), "没接就不算超");
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan(" \r", new string('a', 100), 35), "第一段自己太长由开会话那边说");
    }

    /// <summary>整篇重翻时照协调器的走法出一遍字：一直不比上一次的短，最后是新的整篇。</summary>
    [TestMethod]
    public void TheEarlierTranslationStaysUntilTheNewOneCatchesUp()
    {
        const string earlier = "他到了银行。";
        const string whole = "他走到了河岸。\n\n水很深。";
        var shown = Enumerable.Range(1, whole.Length).Select(length => TranslateAppend.Shown(earlier, whole[..length])).ToList();
        Assert.AreEqual(earlier, shown[0], "刚开始出字：还摆着上一次的");
        Assert.AreEqual(whole[..earlier.Length], shown[earlier.Length - 1], "出到一样长就换过去（前面的译文也跟着上下文改了）");
        Assert.AreEqual(whole, shown[^1]);
        Assert.IsTrue(shown.All(text => text.Length >= earlier.Length));
        Assert.AreEqual("他", TranslateAppend.Shown("", "他"), "平时来一个字出一个字");
    }
}
