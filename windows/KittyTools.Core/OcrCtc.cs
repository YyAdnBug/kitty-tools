// 识字第二步「这一行写的什么」（纯函数，配单测；PLAN-v59 §3.2，原型在 reference/ppocr/harness/PaddleOcr.cs）：PP-OCRv6 识别模型的前后处理。
//   摆正的一行图 → Input（高 48、宽按比例，至少 320、右边补灰）→（模型沿横向每一帧给出每个字的概率）→ Decode 取每帧最像的字、去掉重复和空白，
//   顺带按字出现在哪几帧推出它在行图里的横坐标（词框靠它，OcrShape.Words）。
// 字表 ppocrv6_small_dict.txt 一行一个字：里面有全角空格（别 Trim、别跳过空白行，不然后面的字整体错一位）、有 904 个两个 UTF-16 字符的 emoji
// （一个字追加两个 char，字中心也追加两次，不然后面切词的下标全错）。
using System.Numerics;
using System.Text;

namespace KittyTools.Core;

/// <summary>一行认出来的字（含空格）、平均把握（0–1）、每个 char 的中心在行图里的横坐标（像素）。</summary>
public readonly record struct OcrDecoded(string Text, double Score, double[] Centers);

public static class OcrCtc
{
    /// <summary>识别模型的输入高。</summary>
    public const int Height = 48;

    /// <summary>输入至少这么宽，短行右边补 0（归一化之后的 0 = 中灰），模型就是这么训的。</summary>
    public const int MinWidth = 320;

    /// <summary>字表文件的内容 → 一个元素一个字。行尾 LF、CRLF 都认；除了行尾什么都不去。</summary>
    public static string[] Symbols(string content)
    {
        var lines = content.Split('\n');
        var count = lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
        return lines.Take(count).Select(line => line.EndsWith('\r') ? line[..^1] : line).ToArray();
    }

    /// <summary>模型该有几类：第 0 类是 CTC 的空白，字表，最后一类是空格。</summary>
    public static int Classes(int symbols) => symbols + 2;

    /// <summary>
    /// 一行图 → 1 × 3 × 48 × 宽 的张量。Width 是输入的宽，Used 是其中有图的前几列（后面是补的）。
    /// </summary>
    public static (float[] Data, int Width, int Used) Input(byte[] bgra, int width, int height)
    {
        var scaled = Height * (width / (double)height);
        var inputWidth = Math.Max(MinWidth, (int)scaled);
        var used = Math.Clamp((int)Math.Ceiling(scaled), 1, inputWidth);
        var resized = OcrScale.Resize(bgra, width, height, used, Height);
        var plane = Height * inputWidth;
        var data = new float[3 * plane];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < used; x++)
            {
                var source = (y * used + x) * 4;
                var target = y * inputWidth + x;
                for (var c = 0; c < 3; c++)
                {
                    data[c * plane + target] = resized[source + c] / 127.5f - 1;
                }
            }
        }

        return (data, inputWidth, used);
    }

    /// <summary>
    /// CTC 贪心解码：scores 是 steps 帧 × classes 类的概率。inputWidth、used 是 Input 给的，cropWidth 是缩放前行图的宽（把帧换回行图的横坐标）。
    /// 类别数和字表对不上时抛 ArgumentException：模型和字表不是一套，硬解出来全是错字。
    /// </summary>
    public static OcrDecoded Decode(ReadOnlySpan<float> scores, int steps, int classes, IReadOnlyList<string> symbols, int inputWidth, int used, int cropWidth)
    {
        if (classes != Classes(symbols.Count))
        {
            throw new ArgumentException($"classes={classes} symbols={symbols.Count}", nameof(classes));
        }

        var text = new StringBuilder();
        // 每个 char 第一次、最后一次出现在哪一帧
        var first = new List<int>();
        var final = new List<int>();
        var previous = 0;
        var length = 0;
        double total = 0;
        var kept = 0;
        for (var step = 0; step < steps; step++)
        {
            var row = scores.Slice(step * classes, classes);
            var best = IndexOfMax(row);
            if (best != 0 && best != previous)
            {
                var symbol = best - 1 < symbols.Count ? symbols[best - 1] : " ";
                text.Append(symbol);
                length = symbol.Length;
                for (var k = 0; k < length; k++)
                {
                    first.Add(step);
                    final.Add(step);
                }

                total += row[best];
                kept++;
            }
            else if (best != 0)
            {
                // 同一个字又占一帧：两个 char 的字两个都往后延
                for (var k = 1; k <= length; k++)
                {
                    final[^k] = step;
                }
            }

            previous = best;
        }

        var toCrop = inputWidth / (double)steps * cropWidth / used;
        var centers = new double[first.Count];
        for (var k = 0; k < centers.Length; k++)
        {
            centers[k] = (first[k] + final[k] + 1) / 2.0 * toCrop;
        }

        return new OcrDecoded(text.ToString(), kept == 0 ? 0 : total / kept, centers);
    }

    /// <summary>最大值在哪（一样大取前面的）。一帧一万八千多类，一行上百帧，用向量比。</summary>
    public static int IndexOfMax(ReadOnlySpan<float> values)
    {
        var max = float.NegativeInfinity;
        var index = 0;
        if (values.Length >= Vector<float>.Count)
        {
            var highest = new Vector<float>(values);
            for (index = Vector<float>.Count; index <= values.Length - Vector<float>.Count; index += Vector<float>.Count)
            {
                highest = Vector.Max(highest, new Vector<float>(values[index..]));
            }

            for (var lane = 0; lane < Vector<float>.Count; lane++)
            {
                max = Math.Max(max, highest[lane]);
            }
        }

        for (; index < values.Length; index++)
        {
            max = Math.Max(max, values[index]);
        }

        return Math.Max(0, values.IndexOf(max));
    }
}
