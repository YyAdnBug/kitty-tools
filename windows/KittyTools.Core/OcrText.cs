// 识字的文字整理（纯函数，配单测）：按行框切段，段内的行接成一行。
// 中日文之间直接连、其它加一个空格；行尾是紧跟字母的连字符时，下一行小写开头是断开的单词（exam-/ple），
// 大写开头是复合词（State-/Of-the-art），连字符留着。空行是段落分隔。
// PLAN-v16（mac 2cd75c5b 的 OCR.groups）：列表项（• / 1. / ① 开头的行）另起一段；句末短行后面跟着的一行，第一个词在上一行剩下的
// 地方放不下（被长词挤断的）不算段落结尾。截图翻译的原位覆盖要每段的行框和词框，所以先按段分组行本身（Groups）。
// 对齐复查 R103（mac d829b1b1）：横向几乎不重叠的两行（右上角的「New」和下面的正文）不接成一段。
// PLAN-v64（mac 2026-11-08 拍板 F2 F3，之前漏了没跟）：标题和下面的小字（估出来的字号差三成）断开；一列短标签（侧栏、一排按钮）一行一段，
// 行前粘着的图标字去掉。
using System.Text.RegularExpressions;

namespace KittyTools.Core;

/// <summary>识字的一个词和它的框（像素、左上原点）。</summary>
public readonly record struct OcrWord(string Text, RectD Box);

/// <summary>识字的一行：文字 + 行框（像素、左上原点）+ 各个词（截图翻译认行内代码块用；别处不用可以不给）。</summary>
public readonly record struct OcrLine(string Text, RectD Box, IReadOnlyList<OcrWord>? Words = null);

public static partial class OcrText
{
    [GeneratedRegex(@"^(?:[•◦▪▫‣●○■□·・]|[-*–]\s|\d{1,3}[.)](?:\s|(?=[^\d\s.)]))|\d{1,3}、|[(（]\d{1,3}[)）]|[①-⑳])\s*")]
    private static partial Regex ListMarkerPattern();

    /// <summary>
    /// 行首的列表记号（连同后面的空白）；不是列表项时 null（mac OCR.listMarker）。「1.」后面没有空格也算（识字在中文里常把它丢掉：
    /// 「1.Alt+Shift+A截图」，PLAN-v18 S12 / mac 43931601），紧跟着数字、点的不算（「3.14」「1.5倍」「192.168…」）。
    /// </summary>
    public static string? ListMarker(string text) => ListMarkerPattern().Match(text) is { Success: true } match ? match.Value : null;

    public static List<List<string>> Paragraphs(IReadOnlyList<OcrLine> lines)
        => Groups(lines).Select(group => group.Select(line => line.Text).ToList()).ToList();

    /// <summary>
    /// 去掉多半是图标的行（mac droppingIconLines）：整行只有一个字、框近似正方形（宽高差不到两成）、又比中位行高高出三成以上。
    /// 只在盖回原图时用：去掉只是不翻、不擦，原样留着；识字不用——大号的单字（评级的「A」、章节的「序」）是真字。
    /// </summary>
    public static IReadOnlyList<OcrLine> DroppingIconLines(IReadOnlyList<OcrLine> lines)
    {
        if (lines.Count == 0)
        {
            return lines;
        }

        var median = lines.Select(line => line.Box.Height).OrderBy(value => value).ElementAt(lines.Count / 2);
        return lines.Where(line =>
            line.Box.Height <= 1.3 * median || new System.Globalization.StringInfo(line.Text).LengthInTextElements != 1 ||
            Math.Abs(line.Box.Width - line.Box.Height) > 0.2 * Math.Max(line.Box.Width, line.Box.Height)).ToList();
    }

    /// <summary>按段分组的行本身（mac OCR.groups）：截图翻译要每段的行框。</summary>
    public static List<List<OcrLine>> Groups(IReadOnlyList<OcrLine> lines)
    {
        var result = new List<List<OcrLine>>();
        if (lines.Count == 0)
        {
            return result;
        }

        var heights = lines.Select(line => line.Box.Height).OrderBy(value => value).ToList();
        var widths = lines.Select(line => line.Box.Width).OrderBy(value => value).ToList();
        var rights = lines.Select(line => line.Box.Right).OrderBy(value => value).ToList();
        var lineHeight = heights[heights.Count / 2];
        var lineWidth = widths[widths.Count / 2];
        var lineRight = rights[rights.Count / 2];
        OcrLine? previous = null;
        // 这一段是列表项时：记号的左边界，和往左缩回多少算出了这一项（半个字宽）
        (double Left, double Slack)? item = null;
        foreach (var line in lines)
        {
            if (previous is { } last)
            {
                var gap = line.Box.Y - last.Box.Bottom;
                var endsSentence = last.Text.Length > 0 && "。！？.!?".Contains(last.Text[^1]);
                // 句末短行：上一行剩下的地方连下一行的第一个词都放得下，才是段落结尾；放不下说明是被长词挤断的
                var room = lineRight - last.Box.Right;
                // 词是拉丁词：中日文随便哪个字都能断行；行首是中文、标点时看后面第一个（mac line.words 只收拉丁词）
                var wrapped = line.Words?.Where(word => word.Text.Any(char.IsAsciiLetterOrDigit)).Select(word => word.Box.Width > room).FirstOrDefault() ?? false;
                // 短标签可能紧贴下一段的右上角（New + 正文），只看行距会被接成正文的第一个词（对齐复查 R103，mac d829b1b1）：
                // 两行横向至少盖住窄的那行的一半才接段；居中的标题、列表缩进、普通折行都盖得住
                var overlap = Math.Max(0, Math.Min(last.Box.Right, line.Box.Right) - Math.Max(last.Box.X, line.Box.X));
                var narrow = Math.Min(last.Box.Width, line.Box.Width);
                var breaks = gap > 1.2 * lineHeight || gap < -0.5 * lineHeight ||
                             (narrow > 0 && overlap < narrow * 0.5) ||
                             (endsSentence && last.Box.Width < 0.8 * lineWidth && !wrapped) ||
                             ListMarker(line.Text) is not null || DiffersInSize(last, line) ||
                             // 列表项后面一行的左边界比记号还靠左半个字以上：列表后面接着的正文（折行接着写的列表项缩进到正文列，不缩回去）
                             (item is { } open && line.Box.X < open.Left - open.Slack);
                if (breaks)
                {
                    result.Add(new List<OcrLine>());
                    item = null;
                }
            }
            else
            {
                result.Add(new List<OcrLine>());
            }

            if (result[^1].Count == 0 && ListMarker(line.Text) is not null)
            {
                item = (line.Box.X, Math.Max(2, 0.5 * (EmSize(line) ?? 0)));
            }

            result[^1].Add(line);
            previous = line;
        }

        return result.SelectMany(group => SplittingLabelColumn(group, lineHeight)).ToList();
    }

    /// <summary>
    /// 标题和下面的小字：相邻两行按宽 ÷ 字数估出来的字号差三成以上，而且字号大的那行框也确实高一些。只比同一种字的两行（中西文的字宽估算
    /// 各有偏差）；字号大的那行往左多出一个字以上的不拆（那是行前粘着图标字，宽度多出一截）。mac differsInSize。
    /// </summary>
    private static bool DiffersInSize(OcrLine a, OcrLine b)
    {
        if (EmSize(a) is not { } first || EmSize(b) is not { } second || MostlyCjk(a.Text) != MostlyCjk(b.Text))
        {
            return false;
        }

        var (big, small) = first > second ? (a, b) : (b, a);
        return Math.Max(first, second) > 1.3 * Math.Min(first, second) &&
               big.Box.Height > 1.05 * small.Box.Height &&
               small.Box.X - big.Box.X <= 0.8 * Math.Min(first, second);
    }

    /// <summary>
    /// 一列一行一个的短标签（mac splittingLabelColumn）：三行以上、每行都短（汉字算 2、别的算 1，不超过 24）、左边 / 右边 / 中线对齐
    /// （至多四分之一的行例外：图标被认成字粘在前面时左边界是歪的）、除最后一行外最宽的超过最窄的一半以上（窄栏里折行的一段话几乎一样宽）、
    /// 没有一行接着上一行往下说（逗号这类结尾、小写开头），就一行一段。
    /// </summary>
    private static IEnumerable<List<OcrLine>> SplittingLabelColumn(List<OcrLine> group, double lineHeight)
    {
        var whole = new[] { group };
        if (group.Count < 3 || group.Any(line => line.Text.EnumerateRunes().Sum(rune => rune.Value >= 0x2E80 ? 2 : 1) > 24))
        {
            return whole;
        }

        // mac 是归一化的 0.01（1000 像素宽的选区里 10 像素）；这里没有图宽，按行高折算
        var tolerance = Math.Max(0.3 * lineHeight, 0.1 * group.Min(line => line.Box.Width));
        double? AlignedEdge(Func<RectD, double> edge)
        {
            var values = group.Select(line => edge(line.Box)).OrderBy(value => value).ToList();
            var spare = Math.Max(1, values.Count / 4);
            var span = values.Count - spare;
            for (var start = 0; start <= spare; start++)
            {
                if (values[start + span - 1] - values[start] <= tolerance)
                {
                    return values[start];
                }
            }

            return null;
        }

        var left = AlignedEdge(box => box.X);
        if (left is null && AlignedEdge(box => box.Right) is null && AlignedEdge(box => box.X + box.Width / 2) is null)
        {
            return whole;
        }

        var widths = group.SkipLast(1).Select(line => line.Box.Width).ToList();
        if (widths.Max() <= 1.5 * widths.Min())
        {
            return whole;
        }

        for (var index = 1; index < group.Count; index++)
        {
            var (before, after) = (group[index - 1].Text, group[index].Text);
            if ((before.Length > 0 && "，、,;；：:-—–".Contains(before[^1])) || (after.Length > 0 && char.IsLower(after[0])))
            {
                return whole;
            }
        }

        return group.Select(line => new List<OcrLine> { left is { } edge ? TrimmingIcon(line, edge, tolerance) : line });
    }

    /// <summary>左对齐的一列标签里往左歪出去约一个字的行：歪出去的那个「字」是行前的图标，去掉它、框收到对齐的那条边（mac trimmingIcon）。</summary>
    private static OcrLine TrimmingIcon(OcrLine line, double edge, double tolerance)
    {
        var offset = edge - line.Box.X;
        var rest = line.Text.Length > 1 ? line.Text[(char.IsHighSurrogate(line.Text[0]) ? 2 : 1)..].TrimStart() : string.Empty;
        if (offset <= tolerance || rest.Length == 0 || EmSize(line) is not { } em || offset < 0.8 * em)
        {
            return line;
        }

        return new OcrLine(
            rest, new RectD(edge, line.Box.Y, line.Box.Right - edge, line.Box.Height),
            line.Words?.Where(word => word.Box.X + word.Box.Width / 2 >= edge).ToList());
    }

    private static bool MostlyCjk(string text)
    {
        double units = 0;
        double cjk = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            units += Units(rune);
            cjk += rune.Value >= 0x2E80 ? 1 : 0;
        }

        return cjk * 2 >= units;
    }

    /// <summary>按字数估的字宽（像素；同 mac OCR.emSize）：中日文一个字算 1，窄字母 0.3，宽字母 0.85，大写 0.65，其余 0.53；不到两个字宽 null。</summary>
    private static double? EmSize(OcrLine line)
    {
        var units = line.Text.EnumerateRunes().Sum(rune => Units(rune));
        return units >= 2 ? line.Box.Width / units : null;
    }

    private static double Units(System.Text.Rune rune)
        => rune.Value >= 0x2E80 ? 1
            : System.Text.Rune.IsWhiteSpace(rune) || (rune.IsAscii && "iljtfrI.,:;!'|()[]".Contains((char)rune.Value)) ? 0.3
            : rune.IsAscii && "mwMW".Contains((char)rune.Value) ? 0.85
            : System.Text.Rune.IsUpper(rune) ? 0.65
            : 0.53;

    /// <summary>段内接起来，段间用 separator（识字 \n，截图翻译 \n\n）；不接时一行一行原样。</summary>
    public static string Text(IReadOnlyList<OcrLine> lines, bool joined, string separator = "\n")
        => joined
            ? string.Join(separator, Paragraphs(lines).Select(paragraph => JoinLine(paragraph)))
            : string.Join("\n", lines.Select(line => line.Text));

    /// <summary>纯文本的「把同一段里的换行接起来」：空行分段，段内按 JoinLine 接。</summary>
    public static string JoiningLines(string text, string paragraphSeparator = "\n")
    {
        var paragraphs = System.Text.RegularExpressions.Regex.Split(
            text.Replace("\r\n", "\n").Replace('\r', '\n'), @"\n[ \t]*\n\s*");
        return string.Join(
            paragraphSeparator,
            paragraphs
                .Select(paragraph => JoinLine(paragraph.Split('\n')))
                .Where(joined => joined.Length > 0));
    }

    public static string JoinLine(IEnumerable<string> lines)
    {
        var joined = new System.Text.StringBuilder();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (joined.Length == 0 || line.Length == 0)
            {
                joined.Append(line);
                continue;
            }

            var last = joined[^1];
            var first = line[0];
            if (last == '-' && joined.Length > 1 && char.IsLetter(joined[^2]))
            {
                if (char.IsLower(first))
                {
                    joined.Length--;
                }
            }
            else if (!(IsCjk(last) || IsCjk(first)))
            {
                joined.Append(' ');
            }

            joined.Append(line);
        }

        return joined.ToString();
    }

    public static bool IsCjk(char character) => character is
        >= '\u3000' and <= '\u30FF' or
        >= '\u3400' and <= '\u4DBF' or
        >= '\u4E00' and <= '\u9FFF' or
        >= '\uF900' and <= '\uFAFF' or
        >= '\uFF00' and <= '\uFFEF';

    /// <summary>
    /// 一行的字从词拼回来（PLAN-v26 O1，Windows 核验 R103 时量的）：Windows 的识字常把一个短英文词拆成两块（「G ot it」「N ew」「github ℃ om」），
    /// 拆开的两块之间的空只有字高的 0.07–0.16，真的词间空在 0.3 以上——两边都是字母数字、空不到字高的 0.2 就不加空格。
    /// 词没有框（全是 0）时照原来用空格连。
    /// </summary>
    public static string JoinWords(IReadOnlyList<(string Text, double Left, double Right, double Height)> words)
    {
        var builder = new System.Text.StringBuilder();
        for (var index = 0; index < words.Count; index++)
        {
            var word = words[index];
            if (index > 0)
            {
                var previous = words[index - 1];
                var height = Math.Max(previous.Height, word.Height);
                var gap = word.Left - previous.Right;
                var tight = height > 0 && gap < height * 0.2 && previous.Text.Length > 0 && word.Text.Length > 0 &&
                            char.IsAsciiLetterOrDigit(previous.Text[^1]) && char.IsAsciiLetterOrDigit(word.Text[0]);
                if (!tight)
                {
                    builder.Append(' ');
                }
            }

            builder.Append(word.Text);
        }

        return builder.ToString();
    }

    /// <summary>Windows 的识字会在汉字 / 假名之间插空格：两边都是 CJK 的空格去掉（英文词之间的保留）。</summary>
    public static string RemoveCjkSpaces(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsWhiteSpace(character) && builder.Length > 0 && index + 1 < text.Length &&
                IsCjk(builder[^1]) && IsCjk(text[index + 1]))
            {
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
