// 识字第三步：PP-OCR 认出来的一行整理成 App 的 OcrLine（纯函数，配单测；PLAN-v59 §3.2，REVIEW R339）。
// 1. Ink：行图里的墨迹外接框。检测给的框往外扩过，App 的分段、盖回原图的排版、「在图上选字」的高亮都是照贴着墨迹的框调的；
// 2. Spaces：模型偶尔把一组组数字之间的空格丢掉（「6222 0212 3456」认成「6222 02123456」，一键打码就认不出卡号），按墨迹的空隙补回来；
// 3. FullWidth：挨着中日韩字的半角标点换成全角（模型常把「（）？：，」认成半角，PLAN-v59 D4）；
// 4. Words：按每个字的中心和墨迹的空白切词——中日韩一个字一个词、西文连着的一串一个词、空格断开（和 Windows 识字给词的样子一样）。
using System.Text;

namespace KittyTools.Core;

/// <summary>行图里墨迹的外接框（像素，右、下不含）和每一列有没有墨迹。</summary>
public readonly record struct OcrInk(int Left, int Top, int Right, int Bottom, bool[] Columns)
{
    public int Height => Bottom - Top;
}

public static class OcrShape
{
    /// <summary>离背景至少差这么多才算墨迹（照片的噪点不算）。</summary>
    private const int MinContrast = 48;

    /// <summary>行图（BGRA）里的墨迹；一点墨迹都没有时 null。背景 = 最外一圈各通道的中位数。centers 是每个字的中心（认边框碎片用）。</summary>
    public static OcrInk? Ink(byte[] bgra, int width, int height, IReadOnlyList<double> centers)
    {
        if (width < 2 || height < 2)
        {
            return null;
        }

        Span<int> background = stackalloc int[3];
        for (var c = 0; c < 3; c++)
        {
            background[c] = BorderMedian(bgra, width, height, c);
        }

        var distance = new byte[width * height];
        var max = 0;
        for (int p = 0, i = 0; p < distance.Length; p++, i += 4)
        {
            var d = Math.Max(Math.Abs(bgra[i] - background[0]), Math.Max(Math.Abs(bgra[i + 1] - background[1]), Math.Abs(bgra[i + 2] - background[2])));
            distance[p] = (byte)d;
            max = Math.Max(max, d);
        }

        // 门槛还不低于最远那个的四成：抗锯齿的淡边不算
        var threshold = Math.Max(MinContrast, max * 0.4);
        var mask = new bool[width * height];
        for (var p = 0; p < mask.Length; p++)
        {
            mask[p] = distance[p] >= threshold;
        }

        // 框比字大一圈，常带进来旁边的边框、分隔线；去掉以后什么都不剩（字顶满了整张图）就按没去算
        return Bounds(WithoutFrame(mask, width, height, centers), width, height) ?? Bounds(mask, width, height);
    }

    private static OcrInk? Bounds(bool[] mask, int width, int height)
    {
        int left = width, top = height, right = -1, bottom = -1;
        var columns = new bool[width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (mask[y * width + x])
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = y;
                    columns[x] = true;
                }
            }
        }

        return right < 0 ? null : new OcrInk(left, top, right + 1, bottom + 1, columns);
    }

    /// <summary>
    /// 去掉碰着行图的边、又不是字的墨迹块：没有一点落在字的地带（第一个字到最后一个字、上下的中间四成），并且整块在字的左边或右边（胶囊、按钮露进来的
    /// 四个角和侧边，表格竖线；离字中心不到 0.3 个行高的是字自己的偏旁，留着），或者比 1.5 个行高还长（下划线、表格的横线和拐角）。不去的话行框按边框算：标签译文的字号、「盖回截图上」认标签底都跟着错。
    /// </summary>
    private static bool[] WithoutFrame(bool[] mask, int width, int height, IReadOnlyList<double> centers)
    {
        var from = centers.Count == 0 ? 0 : centers[0] - 0.3 * height;
        var to = centers.Count == 0 ? width : centers[^1] + 0.3 * height;
        var kept = (bool[])mask.Clone();
        var seen = new bool[mask.Length];
        var stack = new Stack<int>();
        var block = new List<int>();
        for (var start = 0; start < mask.Length; start++)
        {
            var (row, column) = Math.DivRem(start, width);
            if (!mask[start] || seen[start] || (row > 0 && row < height - 1 && column > 0 && column < width - 1))
            {
                continue;
            }

            int left = width, right = -1;
            var onText = false;
            block.Clear();
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var index = stack.Pop();
                block.Add(index);
                var (y, x) = Math.DivRem(index, width);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                onText |= x >= from && x <= to && y >= height * 0.3 && y <= height * 0.7;
                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(height - 1, y + 1); ny++)
                {
                    for (var nx = Math.Max(0, x - 1); nx <= Math.Min(width - 1, x + 1); nx++)
                    {
                        var next = ny * width + nx;
                        if (mask[next] && !seen[next])
                        {
                            seen[next] = true;
                            stack.Push(next);
                        }
                    }
                }
            }

            if (!onText && (right < from || left > to || right - left > height * 1.5))
            {
                foreach (var index in block)
                {
                    kept[index] = false;
                }
            }
        }

        return kept;
    }

    private static int BorderMedian(byte[] bgra, int width, int height, int channel)
    {
        Span<int> counts = stackalloc int[256];
        counts.Clear();
        for (var x = 0; x < width; x++)
        {
            counts[bgra[x * 4 + channel]]++;
            counts[bgra[((height - 1) * width + x) * 4 + channel]]++;
        }

        for (var y = 1; y < height - 1; y++)
        {
            counts[bgra[y * width * 4 + channel]]++;
            counts[bgra[(y * width + width - 1) * 4 + channel]]++;
        }

        var half = (2 * width + 2 * (height - 2)) / 2;
        var value = 0;
        for (var below = counts[0]; below <= half && value < 255; below += counts[value])
        {
            value++;
        }

        return value;
    }

    /// <summary>
    /// 两个数字之间按墨迹的空隙补空格：centers[k] 是 text 第 k 个 char 的中心；之间最长的一段空白列不少于 max(3 像素, 0.28 个墨迹高)
    /// 就插一个，挨着「1」的每边再加 0.1（「1」两边本来就空）。插进去的空格的中心取两边的中点。
    /// 只管数字：7 种字体、9 个字号、4.8 万对西文字符量过，模型自己只漏 2% 的空格，几乎都在一组组的号码里；字母、标点之间也照空隙补，
    /// 救回一个要错加十几个（「08 :00」「. ..」「400 -820」，等宽字体和宋体尤其多），只管数字时一个都不错加。
    /// </summary>
    public static (string Text, double[] Centers) Spaces(string text, IReadOnlyList<double> centers, OcrInk ink)
    {
        var builder = new StringBuilder(text.Length);
        var result = new List<double>(centers.Count);
        for (var k = 0; k < text.Length; k++)
        {
            if (k > 0 && char.IsAsciiDigit(text[k - 1]) && char.IsAsciiDigit(text[k]) &&
                LongestGap(ink.Columns, centers[k - 1], centers[k]) >= Math.Max(3, (0.28 + Thin(text[k - 1]) + Thin(text[k])) * ink.Height))
            {
                builder.Append(' ');
                result.Add((centers[k - 1] + centers[k]) / 2);
            }

            builder.Append(text[k]);
            result.Add(centers[k]);
        }

        return (builder.ToString(), result.ToArray());

        static double Thin(char ch) => ch == '1' ? 0.1 : 0;
    }

    private static int LongestGap(bool[] columns, double from, double to)
        => Gap(columns, from, to, null) is { } gap ? (int)(gap.Right - gap.Left) : 0;

    /// <summary>两个横坐标之间的一段空白列（右边不含）：给了 near 取离它最近的那段，没给取最宽的；一列空白都没有是 null。</summary>
    private static (double Left, double Right)? Gap(bool[] columns, double from, double to, double? near)
    {
        var end = Math.Clamp((int)Math.Floor(to), 0, columns.Length);
        (double Left, double Right)? best = null;
        var start = -1;
        for (var x = Math.Clamp((int)Math.Ceiling(from), 0, columns.Length); x <= end; x++)
        {
            if (x < end && !columns[x])
            {
                start = start < 0 ? x : start;
                continue;
            }

            if (start >= 0 && (best is not { } old || Better(start, x, old)))
            {
                best = (start, x);
            }

            start = -1;
        }

        return best;

        bool Better(int left, int right, (double Left, double Right) old)
            => near is { } point ? Away(left, right, point) < Away(old.Left, old.Right, point) : right - left > old.Right - old.Left;

        static double Away(double left, double right, double point) => Math.Max(0, Math.Max(left - point, point - right));
    }

    /// <summary>
    /// 下拉框旁边的小箭头「⌄」，模型常认成一个字母 V。字母 V 差不多一样宽高，箭头扁得多；认成字的话识字多出一个 V，「盖回截图上」把箭头盖掉。
    /// </summary>
    public static bool IsArrow(string text, OcrInk ink) => text is "V" or "v" && ink.Right - ink.Left >= 1.6 * ink.Height;

    /// <summary>自己一个词的字：中日韩字、部首、全角标点，和中文里常用的弯引号、省略号、破折号。</summary>
    public static bool IsWide(char ch) => OcrText.IsCjk(ch) || ch is >= '\u2E80' and <= '\u2FFF' or '\u201C' or '\u201D' or '\u2018' or '\u2019' or '\u2026' or '\u2014';

    /// <summary>
    /// 一行切成词，带每个词在行图里的左右（像素），贴着墨迹：第一个字从墨迹左边起、最后一个到墨迹右边止，中间在两个字之间的空白处断开
    /// （隔着空格取最宽的那段空白，不隔的取离两个中心的中点最近的那段，免得断在「川」「小」自己的笔画中间；字挨着字、没有空白就断在中点）。
    /// 只按中点断会差一两个像素，一键打码盖不全号码。空格不成词。
    /// </summary>
    public static List<(string Text, double Left, double Right)> Words(string text, IReadOnlyList<double> centers, OcrInk ink)
    {
        var words = new List<(string, double, double)>();
        if (text.Length == 0 || centers.Count != text.Length)
        {
            return words;
        }

        var start = -1;
        for (var k = 0; k < text.Length; k++)
        {
            var wide = IsWide(text[k]);
            if (wide || char.IsWhiteSpace(text[k]))
            {
                Flush(k);
            }

            if (wide)
            {
                Add(k, k + 1);
            }
            else if (start < 0 && !char.IsWhiteSpace(text[k]))
            {
                start = k;
            }
        }

        Flush(text.Length);
        return words;

        void Add(int from, int to) => words.Add((text[from..to], Edge(from - 1, from).Right, Edge(to - 1, to).Left));

        // 第 before 个 char 和第 after 个之间的分界：前一个词到 Left 为止，后一个词从 Right 开始
        (double Left, double Right) Edge(int before, int after)
        {
            var spaced = false;
            for (; before >= 0 && char.IsWhiteSpace(text[before]); before--)
            {
                spaced = true;
            }

            for (; after < text.Length && char.IsWhiteSpace(text[after]); after++)
            {
                spaced = true;
            }

            if (before < 0 || after >= text.Length)
            {
                return (ink.Right, ink.Left);
            }

            var middle = (centers[before] + centers[after]) / 2;
            return Gap(ink.Columns, centers[before], centers[after], spaced ? null : middle) ?? (middle, middle);
        }

        void Flush(int end)
        {
            if (start >= 0)
            {
                Add(start, end);
                start = -1;
            }
        }
    }

    /// <summary>
    /// 挨着中日韩字（隔着空格也算）的半角 , : ; ? ! ( ) . 换成全角，一个换一个、长度不变。数字之间的「8:00」「1,299」「3.14」不动；
    /// 括号成对换：右括号跟着它配对的左括号走（「getUserInfo(user_id)时」两个都不换），没配对的才看旁边。
    /// </summary>
    public static string FullWidth(string text)
    {
        var chars = text.ToCharArray();
        var opens = new Stack<bool>();
        for (var i = 0; i < chars.Length; i++)
        {
            if (!",:;?!().".Contains(chars[i]))
            {
                continue;
            }

            var previous = Neighbor(i, -1);
            var next = Neighbor(i, 1);
            var near = IsCjkLetter(previous) || IsCjkLetter(next);
            var betweenDigits = char.IsAsciiDigit(previous) && char.IsAsciiDigit(next);
            switch (chars[i])
            {
                case ',' or ':' when near && !betweenDigits:
                case ';' or '?' or '!' when near:
                    chars[i] = ToFullWidth(chars[i]);
                    break;
                case '(':
                    opens.Push(near);
                    if (near)
                    {
                        chars[i] = ToFullWidth('(');
                    }

                    break;
                case ')' when opens.Count > 0 ? opens.Pop() : near:
                    chars[i] = ToFullWidth(')');
                    break;
                // 句点要前面是中日韩、后面没有了或者也是，才是句号
                case '.' when IsCjkLetter(previous) && (next == '\0' || IsCjkLetter(next)):
                    chars[i] = '。';
                    break;
            }
        }

        return new string(chars);

        // 旁边第一个不是空格的字；没有了是 '\0'
        char Neighbor(int index, int step)
        {
            for (var i = index + step; i >= 0 && i < chars.Length; i += step)
            {
                if (!char.IsWhiteSpace(chars[i]))
                {
                    return chars[i];
                }
            }

            return '\0';
        }

        static char ToFullWidth(char ch) => (char)(ch + 0xFEE0);

        // 刚换过的全角标点不算「中日韩字」，不然会一个带一个地换下去
        static bool IsCjkLetter(char ch) => OcrText.IsCjk(ch) && !"（），：；？！".Contains(ch);
    }
}
