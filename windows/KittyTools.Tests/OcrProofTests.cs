// 对照原图改字的模型（期望值照 mac TextProofTests.editsSurviveLayoutChanges / saysWhenThereIsNoTable；归一化的框换成 1000 × 1000 像素、左上原点）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrProofTests
{
    private static OcrLine Line(string text, double x, double y, double width = 0.15)
        => new(text, new RectD(x * 1000, (1 - y - 0.04) * 1000, width * 1000, 40));

    /// <summary>改过的字换排版不丢；光标在哪一行就标哪一行，加减过行就不标。</summary>
    [TestMethod]
    public void EditsSurviveLayoutChanges()
    {
        var lines = new[] { Line("第一行字很长很长很长", 0.1, 0.8, 0.8), Line("第二行", 0.1, 0.74, 0.3), Line("另起一段", 0.1, 0.4, 0.3) };
        var proof = new OcrProof(lines, 1000, joined: false);
        Assert.AreEqual("第一行字很长很长很长\n第二行\n另起一段", proof.Text);
        proof.CaretLine = 1;
        CollectionAssert.AreEqual(new[] { lines[1].Box }, proof.Highlighted.ToArray());
        Assert.AreEqual<int?>(2, proof.Pick(200, 580));
        Assert.AreEqual(2, proof.CaretLine);
        Assert.IsNull(proof.Pick(900, 900));
        Assert.AreEqual((15, 4), proof.LineRange(2));
        Assert.AreEqual(2, OcrProof.LineAt(proof.Text, 15));
        Assert.AreEqual(1, OcrProof.LineAt(proof.Text, 14));

        Assert.IsFalse(proof.HasUncopiedEdits);
        proof.Edit("第一行字很长很长很长\n第二行改\n另起一段");
        Assert.IsTrue(proof.HasUncopiedEdits);
        Assert.IsTrue(proof.Choose(OcrProofLayout.Paragraphs));
        Assert.IsTrue(proof.Text.Contains("第二行改") && proof.Text.EndsWith("另起一段", StringComparison.Ordinal), proof.Text);
        proof.Edit(proof.Text + "\n\n加的");
        Assert.AreEqual(0, proof.Highlighted.Count);
        proof.Choose(OcrProofLayout.Lines);
        Assert.AreEqual("第一行字很长很长很长\n第二行改\n另起一段", proof.Text);
        proof.Choose(OcrProofLayout.Paragraphs);
        Assert.IsTrue(proof.Text.EndsWith("加的", StringComparison.Ordinal));
        proof.Copied();
        Assert.IsFalse(proof.HasUncopiedEdits);
    }

    [TestMethod]
    public void TableLayoutOrSaysThereIsNone()
    {
        var plain = new OcrProof(new[] { Line("一行字", 0.1, 0.8, 0.8), Line("又一行", 0.1, 0.7, 0.8) }, 1000, joined: false);
        Assert.IsFalse(plain.Choose(OcrProofLayout.Table));
        Assert.IsTrue(plain.HasNoTable);
        Assert.AreEqual(OcrProofLayout.Lines, plain.Layout);

        var table = new OcrProof(
            new[]
            {
                Line("名称", 0.1, 0.8), Line("数量", 0.4, 0.8), Line("苹果", 0.1, 0.7), Line("12", 0.42, 0.7, 0.03),
            }, 1000, joined: true);
        Assert.IsTrue(table.Choose(OcrProofLayout.Table));
        Assert.AreEqual("名称\t数量\n苹果\t12", table.Text);
        Assert.AreEqual(2, table.TableRows);
        Assert.AreEqual(0, table.Highlighted.Count);
    }

    [TestMethod]
    public void EditsInLinesReachTheTable()
    {
        // 一行里两格隔得远：格子按词拼，改过的字要跟过去
        static OcrLine Row(double y, string left, string right) => new(
            left + " " + right, new RectD(0, y, 260, 20),
            new[] { new OcrWord(left, new RectD(0, y, 60, 20)), new OcrWord(right, new RectD(200, y, 60, 20)) });
        var proof = new OcrProof(new[] { Row(0, "Name", "Size"), Row(40, "a.txt", "1O") }, 1000, joined: false);
        Assert.IsTrue(proof.Choose(OcrProofLayout.Table));
        Assert.AreEqual("Name\tSize\na.txt\t1O", proof.Text);
        proof.Choose(OcrProofLayout.Lines);
        proof.Edit("Name Size\na.txt 10");
        proof.Choose(OcrProofLayout.Table);
        Assert.AreEqual("Name\tSize\na.txt\t10", proof.Text);
    }
}
