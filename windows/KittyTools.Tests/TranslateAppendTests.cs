// 增量翻译的规则（PLAN-v60 §1）：新带来的一段接不接、怎么接、每家还差哪一截没翻。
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
        // 原文框里的换行是 \r，划词来的是 \r\n：接起来都是 \n，段间只空一行
        Assert.AreEqual("a\nb\n\nc\nd", TranslateAppend.Source("a\rb\r\r", "\r\nc\r\nd\r\n"));
        Assert.AreEqual("甲", TranslateAppend.Join("甲", ""));
        Assert.AreEqual("乙", TranslateAppend.Join("", "乙"));
    }

    [TestMethod]
    public void PlansTheNextStep()
    {
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A", "B", "A", continues: true, Max));
        Assert.AreEqual(AppendStep.Restart, TranslateAppend.Plan("", "B", null, continues: false, Max), "第一段");
        Assert.AreEqual(AppendStep.Restart, TranslateAppend.Plan("  \r", "B", "A", continues: true, Max), "清空过");
        Assert.AreEqual(AppendStep.Restart, TranslateAppend.Plan("A 改过", "B", "A", continues: true, Max), "改过还没翻");
        Assert.AreEqual(AppendStep.Restart, TranslateAppend.Plan("stuff", "B", "stuff", continues: false, Max), "前面是查词");
        // 原文框把换行换成了 \r：不算改过，不然每接一段都整篇重翻
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\r\rB", "C", "A\n\nB", continues: true, Max));
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\r\rB", "C", "A\r\n\r\nB", continues: true, Max));
    }

    [TestMethod]
    public void TheSamePieceTwiceIsNotAppended()
    {
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan("A", " A\r\n", "A", continues: true, Max));
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan("A\r\rB\rb", "B\r\nb", "A\n\nB\nb", continues: true, Max));
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\n\nB", "A", "A\n\nB", continues: true, Max), "隔了一段的照接");
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan("A\n\nxB", "B", "A\n\nxB", continues: true, Max), "只是结尾几个字一样");
        Assert.IsFalse(TranslateAppend.Repeats("A", "  "));
        Assert.IsFalse(TranslateAppend.Repeats("", "A"));
    }

    [TestMethod]
    public void TheLimitCountsTheWholeText()
    {
        var source = new string('字', 10);
        // 10 个字 30 字节 + 空行 2 + 新的一段
        Assert.AreEqual(AppendStep.Append, TranslateAppend.Plan(source, "abc", source, continues: true, 35));
        Assert.AreEqual(AppendStep.TooLong, TranslateAppend.Plan(source, "abcd", source, continues: true, 35));
        Assert.AreEqual(AppendStep.Repeat, TranslateAppend.Plan(source, source, source, continues: true, 35), "没接就不算超");
        Assert.AreEqual(AppendStep.Restart, TranslateAppend.Plan("", new string('a', 100), null, continues: false, 35), "第一段自己太长由开会话那边说");
    }

    [TestMethod]
    public void EachCardTranslatesWhatItLacks()
    {
        const string text = "A\n\nB\n\nC";
        Assert.AreEqual(text, TranslateAppend.Pending(text, 0));
        Assert.AreEqual("B\n\nC", TranslateAppend.Pending(text, 1), "翻着 A 的时候接上了 B 和 C：一起翻");
        Assert.AreEqual("C", TranslateAppend.Pending(text, 4));
        Assert.AreEqual("", TranslateAppend.Pending(text, text.Length));
        Assert.AreEqual("", TranslateAppend.Pending(text, 99));

        Assert.IsTrue(TranslateAppend.RetriesWhole(text, text.Length), "翻完了再点 = 要一份新的");
        Assert.IsFalse(TranslateAppend.RetriesWhole(text, 4), "断在 C：只重试 C");
        Assert.IsFalse(TranslateAppend.RetriesWhole(text, 0));
    }

    /// <summary>照协调器的走法走一遍：翻着时又接、中间断一次、重试，最后译文齐、每个字只发过该发的次数。</summary>
    [TestMethod]
    public void WalkThroughWithAFailure()
    {
        var text = "A";
        var (settled, covered) = (string.Empty, 0);
        var sent = new List<string>();
        void Translate(bool fails = false)
        {
            var end = text.Length;
            var piece = TranslateAppend.Pending(text, covered);
            sent.Add(piece);
            if (!fails)
            {
                settled = TranslateAppend.Join(settled, piece.ToLowerInvariant());
                covered = end;
            }
        }

        Translate();
        text = TranslateAppend.Join(text, "B");
        Translate(fails: true);
        Assert.AreEqual("a", settled, "前面的留着");
        text = TranslateAppend.Join(text, "C");
        Translate();
        CollectionAssert.AreEqual(new[] { "A", "B", "B\n\nC" }, sent);
        Assert.AreEqual("a\n\nb\n\nc", settled);
        Assert.IsTrue(TranslateAppend.RetriesWhole(text, covered));
    }
}
