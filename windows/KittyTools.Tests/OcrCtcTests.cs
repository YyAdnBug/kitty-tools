// 识字第二步的前后处理（PLAN-v59 §3.2）：字表怎么读、CTC 怎么解、字中心怎么换回行图。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrCtcTests
{
    private static readonly string[] Symbols = ["a", "b", "\U0001F600"];

    /// <summary>每帧给一个最像的类：0 空白，1–3 字表，4 空格。</summary>
    private static OcrDecoded Decode(int[] frames, int inputWidth = 320, int used = 320, int cropWidth = 320)
    {
        const int classes = 5;
        var scores = new float[frames.Length * classes];
        for (var step = 0; step < frames.Length; step++)
        {
            scores[step * classes + frames[step]] = 0.8f;
        }

        return OcrCtc.Decode(scores, frames.Length, classes, Symbols, inputWidth, used, cropWidth);
    }

    [TestMethod]
    public void Decode_CollapsesRepeatsAndKeepsOnesSplitByBlank()
    {
        Assert.AreEqual("a", Decode([0, 1, 1, 1, 0]).Text);
        Assert.AreEqual("aa", Decode([1, 0, 1]).Text);
        Assert.AreEqual("ab", Decode([1, 2]).Text);
        Assert.AreEqual("a b", Decode([1, 4, 4, 2]).Text);
        Assert.AreEqual(0.8, Decode([1, 2]).Score, 1e-6);
        var nothing = Decode([0, 0, 0]);
        Assert.AreEqual((string.Empty, 0.0, 0), (nothing.Text, nothing.Score, nothing.Centers.Length));
    }

    [TestMethod]
    public void Decode_PutsCentersInCropPixels()
    {
        // 10 帧盖 320 列，一帧 32 列；图占前 160 列、缩放前宽 80 → 一帧在行图里 16 像素
        var decoded = Decode([0, 1, 1, 0, 2, 0, 0, 0, 0, 0], used: 160, cropWidth: 80);
        Assert.AreEqual("ab", decoded.Text);
        CollectionAssert.AreEqual(new[] { 32.0, 72.0 }, decoded.Centers);
    }

    [TestMethod]
    public void Decode_GivesBothHalvesOfAnEmojiACenter()
    {
        var decoded = Decode([1, 3, 3, 2]);
        Assert.AreEqual("a\U0001F600b", decoded.Text);
        Assert.AreEqual(decoded.Text.Length, decoded.Centers.Length);
        Assert.AreEqual(decoded.Centers[1], decoded.Centers[2]);
        Assert.IsTrue(decoded.Centers[0] < decoded.Centers[1] && decoded.Centers[2] < decoded.Centers[3]);
    }

    [TestMethod]
    public void Decode_RefusesAModelThatDoesNotMatchTheSymbols()
        => Assert.ThrowsExactly<ArgumentException>(() => OcrCtc.Decode(new float[12], 2, 6, Symbols, 320, 320, 320));

    [TestMethod]
    public void Symbols_KeepsEveryLineAsItIs()
    {
        // 全角空格自己一行：不能当空白去掉
        CollectionAssert.AreEqual(new[] { "一", "\u3000", "a" }, OcrCtc.Symbols("一\n\u3000\na\n"));
        CollectionAssert.AreEqual(new[] { "一", "\u3000", "a" }, OcrCtc.Symbols("一\r\n\u3000\r\na"));
    }

    [TestMethod]
    public void Input_ScalesTo48AndPadsShortLinesWithGray()
    {
        var bgra = new byte[40 * 24 * 4];
        Array.Fill(bgra, (byte)255);
        var (data, width, used) = OcrCtc.Input(bgra, 40, 24);
        Assert.AreEqual((320, 80), (width, used));
        Assert.AreEqual(3 * 48 * 320, data.Length);
        Assert.AreEqual(1f, data[0]);
        Assert.AreEqual(1f, data[79]);
        Assert.AreEqual(0f, data[80]);
        // 长行不补、不截
        (_, width, used) = OcrCtc.Input(new byte[1000 * 20 * 4], 1000, 20);
        Assert.AreEqual((2400, 2400), (width, used));
        // 比一条线还窄的也不能是 0
        (_, width, used) = OcrCtc.Input(new byte[1 * 200 * 4], 1, 200);
        Assert.AreEqual((320, 1), (width, used));
    }

    [TestMethod]
    public void IndexOfMax_AgreesWithTheSlowWay()
    {
        var random = new Random(59);
        for (var length = 1; length < 70; length++)
        {
            var values = Enumerable.Range(0, length).Select(_ => (float)random.Next(20)).ToArray();
            Assert.AreEqual(Array.IndexOf(values, values.Max()), OcrCtc.IndexOfMax(values), $"length={length}");
        }
    }
}
