// PP-OCR 结果整理成 App 的 OcrLine（纯函数）：
// 1. InkBounds：行图里的墨迹外接框（背景色取四边像素的中位数，离背景够远的算墨迹）——DB 的框外扩过，App 的分段 / 盖回原图是照贴着墨迹的框调的；
// 2. Words：CTC 每个字出现在第几帧 → 字在行图里的横向位置；中日韩每个字一个词，西文连着的一串一个词，空格断开（同 Windows 识字给词的样子）；
// 3. Spaces：模型常把西文之间窄的空格丢掉（「6222 0212 3456」认成「6222 02123456」，打码就认不出卡号）——两个西文字符之间的墨迹空隙
//    至少有 0.28 个墨迹高（且不少于 3 像素）就补一个空格；字母之间的空隙一般只有 1–2 像素；
// 4. FullWidth：挨着中日韩字的半角标点换成全角（模型常把「（）？：，」认成半角）；数字之间的「:」「,」「.」不动（8:00、1,299、3.14）。
namespace KittyTools.Core;

public static class OcrShape
{
    /// <summary>墨迹外接框（行图像素，左上原点，右下不含）；一个墨迹像素都没有时 null。</summary>
    public static (int Left, int Top, int Right, int Bottom)? InkBounds(byte[] bgra, int width, int height) => Ink(bgra, width, height)?.Bounds;

    /// <summary>墨迹外接框 + 每一列有没有墨迹。</summary>
    public static ((int Left, int Top, int Right, int Bottom) Bounds, bool[] Columns)? Ink(byte[] bgra, int width, int height)
    {
        if (width < 2 || height < 2)
        {
            return null;
        }

        var border = new List<int>[3] { new(), new(), new() };
        void Add(int x, int y)
        {
            var i = (y * width + x) * 4;
            for (var c = 0; c < 3; c++)
            {
                border[c].Add(bgra[i + c]);
            }
        }

        for (var x = 0; x < width; x++)
        {
            Add(x, 0);
            Add(x, height - 1);
        }

        for (var y = 1; y < height - 1; y++)
        {
            Add(0, y);
            Add(width - 1, y);
        }

        var background = new int[3];
        for (var c = 0; c < 3; c++)
        {
            border[c].Sort();
            background[c] = border[c][border[c].Count / 2];
        }

        var distance = new int[width * height];
        var max = 0;
        for (var p = 0; p < distance.Length; p++)
        {
            var i = p * 4;
            var d = Math.Max(Math.Abs(bgra[i] - background[0]), Math.Max(Math.Abs(bgra[i + 1] - background[1]), Math.Abs(bgra[i + 2] - background[2])));
            distance[p] = d;
            max = Math.Max(max, d);
        }

        // 门槛：离背景至少 48，且不低于最远那个的四成（照片的噪点、抗锯齿的淡边不算）
        var threshold = Math.Max(48, max * 0.4);
        int left = width, top = height, right = -1, bottom = -1;
        var columns = new bool[width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (distance[y * width + x] >= threshold)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                    columns[x] = true;
                }
            }
        }

        return right < 0 ? null : ((left, top, right + 1, bottom + 1), columns);
    }

    /// <summary>
    /// 西文字符之间按墨迹空隙补空格：text 第 k 个字的中心在 centers[k]；相邻两个都是西文（不是空格、不是中日韩）、之间最长的一段空白列
    /// 不少于 minimumGap 就插一个空格。返回新的字和对应的中心（插进去的空格中心取两边中点）。
    /// </summary>
    public static (string Text, double[] Centers) Spaces(string text, IReadOnlyList<double> centers, bool[] columns, double minimumGap)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        var result = new List<double>(centers.Count);
        for (var k = 0; k < text.Length; k++)
        {
            if (k > 0 && IsNarrow(text[k - 1]) && IsNarrow(text[k]))
            {
                var from = Math.Clamp((int)Math.Ceiling(centers[k - 1]), 0, columns.Length);
                var to = Math.Clamp((int)Math.Floor(centers[k]), 0, columns.Length);
                var run = 0;
                var longest = 0;
                for (var x = from; x < to; x++)
                {
                    run = columns[x] ? 0 : run + 1;
                    longest = Math.Max(longest, run);
                }

                if (longest >= minimumGap)
                {
                    builder.Append(' ');
                    result.Add((centers[k - 1] + centers[k]) / 2);
                }
            }

            builder.Append(text[k]);
            result.Add(centers[k]);
        }

        return (builder.ToString(), result.ToArray());
    }

    private static bool IsNarrow(char ch) => !char.IsWhiteSpace(ch) && !IsWide(ch);

    /// <summary>中日韩字、全角标点：自己一个词。</summary>
    public static bool IsWide(char ch) => OcrText.IsCjk(ch) || ch is >= '\u2E80' and <= '\u2FFF' || ch is '“' or '”' or '‘' or '’' or '…' or '—';

    /// <summary>
    /// 一行的词：text 里第 k 个字的中心在行图的横坐标 centers[k]（像素）；行的墨迹左右是 inkLeft / inkRight。
    /// 相邻两个字的分界取两个中心的中点，第一个字从墨迹左边起、最后一个字到墨迹右边止。返回 (词, 左, 右)，空格不成词。
    /// </summary>
    public static List<(string Text, double Left, double Right)> Words(string text, IReadOnlyList<double> centers, double inkLeft, double inkRight)
    {
        var words = new List<(string, double, double)>();
        if (text.Length == 0 || centers.Count != text.Length)
        {
            return words;
        }

        double Boundary(int k) => k <= 0 ? inkLeft : k >= text.Length ? inkRight : (centers[k - 1] + centers[k]) / 2;
        var start = -1;
        void Flush(int end)
        {
            if (start >= 0)
            {
                words.Add((text[start..end], Math.Max(inkLeft, Boundary(start)), Math.Min(inkRight, Boundary(end))));
                start = -1;
            }
        }

        for (var k = 0; k < text.Length; k++)
        {
            var ch = text[k];
            if (char.IsWhiteSpace(ch))
            {
                Flush(k);
            }
            else if (IsWide(ch))
            {
                Flush(k);
                words.Add((ch.ToString(), Math.Max(inkLeft, Boundary(k)), Math.Min(inkRight, Boundary(k + 1))));
            }
            else if (start < 0)
            {
                start = k;
            }
        }

        Flush(text.Length);
        return words;
    }

    /// <summary>挨着中日韩字的半角标点换成全角（一个字换一个字，长度不变）。</summary>
    public static string FullWidth(string text)
    {
        var chars = text.ToCharArray();
        char? Neighbor(int index, int step)
        {
            for (var i = index + step; i >= 0 && i < chars.Length; i += step)
            {
                if (!char.IsWhiteSpace(chars[i]))
                {
                    return chars[i];
                }
            }

            return null;
        }

        static bool Cjk(char? ch) => ch is { } c && OcrText.IsCjk(c) && c is not ('（' or '）' or '，' or '：' or '；' or '？' or '！');
        // 括号成对换：右括号跟着它配对的左括号走（「getUserInfo(user_id)时」两个都不换），没配对的才看旁边
        var opens = new Stack<bool>();
        for (var i = 0; i < chars.Length; i++)
        {
            var prev = Neighbor(i, -1);
            var next = Neighbor(i, 1);
            var nearCjk = Cjk(prev) || Cjk(next);
            var betweenDigits = prev is { } p && char.IsAsciiDigit(p) && next is { } n && char.IsAsciiDigit(n);
            switch (chars[i])
            {
                case ',' or ':' when nearCjk && !betweenDigits:
                case ';' or '?' or '!' when nearCjk:
                    chars[i] = (char)(chars[i] + 0xFEE0);
                    break;
                case '(':
                    opens.Push(nearCjk);
                    if (nearCjk)
                    {
                        chars[i] = '（';
                    }

                    break;
                case ')':
                    if (opens.Count > 0 ? opens.Pop() : nearCjk)
                    {
                        chars[i] = '）';
                    }

                    break;
                case '.' when Cjk(prev) && (next is null || Cjk(next)):
                    chars[i] = '。';
                    break;
            }
        }

        return new string(chars);
    }
}
