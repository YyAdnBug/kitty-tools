// 一键打码（PLAN-v18 S17，照 mac Screenshot/Redaction.swift，ee303f55；密钥是 PLAN-v64，mac 41cd47d1）：打码托盘上的「自动」。在识出来的
// 每一行里找手机号、邮箱、银行卡号、身份证号、密钥，各加一块普通打码标注（能挪、能删、能撤销）。这里是找哪几段、换成哪几块的纯函数，配单测；识字在
// App 的 OcrService，什么时候跑、结果落进标注列表归截图遮罩。
// 只认格式明确的几类，宁可漏也不乱打：卡号 15–19 位、按卡组织号段开头、过 Luhn；身份证号的地区码、出生日期、校验位都对得上——
// 单靠 Luhn / 校验位，时间戳、订单号、雪花 ID 一成上下会碰巧过（mac 评审随机实测）。认出来的几段互相重叠时合成一段（隐私功能，
// 宁可多盖，不能丢掉一段把号码露出半截）。
// 密钥：固定开头的（sk-、ghp_、AKIA、AIza、JWT…）、Bearer 后面的、「API Key:」这类标签后面的；还有要看上下几行的三种（Matches）——
// 折到下一行的后半截、标签和值被识字分成左右两块的、私钥块的正文。规矩另写一份、不用剪贴板过滤（ClipboardFilter）那份：识字会把 0 认成 O、
// l 认成 1、少认一个字，按密钥的准确长度比会漏；那边认错了是丢掉一条剪贴板历史，得严，这边只是多盖一块。
// Windows 和 mac 不一样的一处：Windows 的识字给的是一个个词的框（中日文一个字一个词），没有「这几个字在哪」，所以一行的字按词拼起来
// （词之间一个空格；挨得很近的是引擎拆开的一个词，不加——不然长密钥断成几截就认不出了），认出来的那一段盖住和它沾边的所有词的框；
// 没有词框的行整行盖。
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class Redaction
{
    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    /// <summary>中国大陆手机号：1 开头 11 位，可带 +86，可按 3-4-4 用空格或横线隔开；后面不能紧挨别的数字（前面见 StartsClean）。</summary>
    [GeneratedRegex(@"(?:\+?86[ \-]?)?1[3-9][0-9](?:[ \-]?[0-9]{4}){2}(?![0-9])")]
    private static partial Regex Mobile();

    [GeneratedRegex(@"[0-9]{17}[0-9Xx](?![0-9A-Za-z])")]
    private static partial Regex IdNumber();

    /// <summary>
    /// 卡号的写法：连着写 15–19 位，或四位一组用空格 / 横线隔开（最后一组 1–4 位）；后面不能紧挨数字。
    /// 不许任意两位之间都能断开：不然一行里按空格分组的两个手机号会被连成一串「卡号」。
    /// </summary>
    [GeneratedRegex(@"(?:[0-9]{15,19}|[0-9]{4}(?:[ \-][0-9]{4}){2,3}(?:[ \-][0-9]{1,4})?)(?![0-9])")]
    private static partial Regex CardNumber();

    // —— 找密钥的几条

    /// <summary>密钥里的字：识字会夹进带变音的拉丁字母和西里尔字母（ø、у），也算；汉字不算。</summary>
    private const string Letters = @"A-Za-z0-9_\-.\u00C0-\u024F\u0370-\u052F";

    /// <summary>说明是密钥的标签：API Key、access_token、AWS_SECRET_ACCESS_KEY…（「API Ke」是识字吃掉了最后一个字）。</summary>
    private const string Label =
        @"(?i:(?:api|access|secret|private|client|auth|app|signing|encryption)[ _\-]?(?:access[ _\-]?)?(?:key?|token|secret)|token|secret)";

    private const string Value = "[" + Letters + "+/=~]{16,}";

    /// <summary>固定开头的密钥：OpenAI / Anthropic、Stripe、GitHub、Slack、GitLab、npm、Hugging Face、Google、JWT，AWS 的 Access Key ID。</summary>
    [GeneratedRegex(
        "(?:sk-|[sr]k_(?:live|test)_|gh[a-z]_|github_pat_|xox[a-z]-|glpat-|npm_|hf_|AIza|eyJ)[" + Letters + "]{16,}|A[KS]IA[A-Z0-9]{12,}")]
    private static partial Regex KnownSecret();

    /// <summary>标签（后面有冒号、等号，或者隔着空格）和 Bearer 后面的那一串（第 1 组）。</summary>
    [GeneratedRegex(
        "(?:" + Label + @"[""'”’]?(?:\s*[:=：]\s*[""'“‘]?|\s+)|(?i:bearer)\s+)(" + Value + ")", RegexOptions.CultureInvariant)]
    private static partial Regex LabeledSecret();

    /// <summary>整行只有标签（行首可以有别的字）。</summary>
    [GeneratedRegex(Label + @"[""'”’]?\s*[:=：]?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex SecretLabel();

    /// <summary>整行只有一串值。</summary>
    [GeneratedRegex(@"^[""'“‘]?" + Value + @"[""'”’]?,?$")]
    private static partial Regex SecretValue();

    /// <summary>行首的一整串（第 1 组），后面是行尾、空格或引号。</summary>
    [GeneratedRegex(@"^\s*([" + Letters + @"+/~]{6,}={0,2})(?=$|[\s""'”’,])")]
    private static partial Regex SecretTail();

    [GeneratedRegex(@"BEGIN (?:[A-Z]+ ){0,2}PRIVATE KEY[\s\-\u2010-\u2015]*")]
    private static partial Regex PrivateKeyHeader();

    /// <summary>识字认出的一行：文字 + 行框（像素、左上原点）。</summary>
    public readonly record struct Row(string Text, RectD Box);

    /// <summary>整块图里每一行要打码的那几段（和 rows 一一对应）：一行里就认得出的（Ranges），加上要看上下几行才认得出的密钥。</summary>
    public static List<List<(int Start, int Length)>> Matches(IReadOnlyList<Row> rows, int? thisYear = null)
    {
        var found = rows.Select(row => Ranges(row.Text, thisYear).Select(range => (range.Start, End: range.Start + range.Length)).ToList()).ToList();
        for (var index = 0; index < rows.Count; index++)
        {
            var text = rows[index].Text;
            // 私钥块：从 BEGIN 那行往下，一行行都是密文就盖，到 END 或别的字为止。横线识字常吃掉几根，不数它
            if (PrivateKeyHeader().Match(text) is { Success: true } begin)
            {
                if (begin.Index + begin.Length < text.Length)
                {
                    found[index].Add((begin.Index + begin.Length, text.Length)); // .env 里整块写成一行的
                }

                for (var next = RowBelow(index, rows); next >= 0 && IsKeyBody(rows[next].Text); next = RowBelow(next, rows))
                {
                    found[next].Add((0, rows[next].Text.Length));
                }

                continue;
            }

            // 折行：密钥一直写到行尾，下一行又不比这行宽，接着的那一截也盖
            if (Secrets(text) is { Count: > 0 } secrets && secrets[^1].End == text.Length)
            {
                var current = index;
                while (RowBelow(current, rows) is >= 0 and var next &&
                       rows[next].Box.Right <= rows[current].Box.Right + rows[current].Box.Height &&
                       WrappedSecret(rows[next].Text) is { } rest)
                {
                    found[next].Add(rest);
                    if (rest.End != rows[next].Text.Length)
                    {
                        break;
                    }

                    current = next;
                }
            }

            // 设置页、表格：标签和值隔得远，识字分成左右两块
            if (SecretLabel().IsMatch(text) && RowBeside(index, rows) is >= 0 and var value &&
                SecretValue().IsMatch(rows[value].Text) && HasLetterAndDigit(rows[value].Text))
            {
                found[value].Add((0, rows[value].Text.Length));
            }
        }

        return found.Select(Merged).Select(ranges => ranges.Select(range => (range.Start, range.End - range.Start)).ToList()).ToList();
    }

    /// <summary>一行里的密钥（按出现顺序）：固定开头的、Bearer 和标签后面的。都要有数字，免得盖掉连字符英文。</summary>
    private static List<(int Start, int End)> Secrets(string text)
    {
        var found = new List<(int Start, int End)>();
        foreach (Match match in KnownSecret().Matches(text))
        {
            if (StartsClean(text, match.Index, letters: true) && match.Value.Any(char.IsNumber))
            {
                found.Add((match.Index, match.Index + match.Length));
            }
        }

        foreach (Match match in LabeledSecret().Matches(text))
        {
            var value = match.Groups[1];
            if (HasLetterAndDigit(value.Value))
            {
                found.Add((value.Index, value.Index + value.Length));
            }
        }

        return Merged(found);
    }

    /// <summary>
    /// 折到下一行的那一截：行首一整串（后面是行尾、空格或引号），字母数字都有、或者大写跟在小写后面（最后剩的几个字常常没有数字）。
    /// 「PORT=8080」「README.md」「Copied」都不像。
    /// </summary>
    private static (int Start, int End)? WrappedSecret(string text)
    {
        if (SecretTail().Match(text) is not { Success: true } match)
        {
            return null;
        }

        var tail = match.Groups[1];
        var camel = tail.Value.Zip(tail.Value.Skip(1)).Any(pair => char.IsLower(pair.First) && char.IsUpper(pair.Second));
        return camel || HasLetterAndDigit(tail.Value) ? (tail.Index, tail.Index + tail.Length) : null;
    }

    /// <summary>私钥块的正文：去掉空格、引号、「\n」以后 8 个字以上，全是字母、数字、+ / =。</summary>
    private static bool IsKeyBody(string text)
    {
        var body = text.Where(character => !char.IsWhiteSpace(character) && !"\"'\\,".Contains(character)).ToList();
        return body.Count >= 8 &&
               body.All(character => character < 0x530 && (char.IsLetter(character) || char.IsAsciiDigit(character) || "+/=".Contains(character)));
    }

    private static bool HasLetterAndDigit(string text) => text.Any(char.IsLetter) && text.Any(char.IsNumber);

    /// <summary>正下面那一行：左右有重叠，上下最多隔一行高；没有 -1。</summary>
    private static int RowBelow(int index, IReadOnlyList<Row> rows)
    {
        var box = rows[index].Box;
        return Enumerable.Range(0, rows.Count).Where(other => rows[other].Box is var below &&
                below.MidY > box.Bottom && below.Y - box.Bottom <= box.Height && below.X < box.Right && below.Right > box.X)
            .OrderBy(other => rows[other].Box.MidY).DefaultIfEmpty(-1).First();
    }

    /// <summary>同一行右边最近的那一块；没有 -1。</summary>
    private static int RowBeside(int index, IReadOnlyList<Row> rows)
    {
        var box = rows[index].Box;
        return Enumerable.Range(0, rows.Count).Where(other => rows[other].Box is var beside &&
                beside.X >= box.Right && Math.Abs(beside.MidY - box.MidY) <= 0.5 * box.Height)
            .OrderBy(other => rows[other].Box.X).DefaultIfEmpty(-1).First();
    }

    /// <summary>按出现顺序，重叠的合成一段。</summary>
    private static List<(int Start, int End)> Merged(List<(int Start, int End)> found)
    {
        var merged = new List<(int Start, int End)>();
        foreach (var range in found.OrderBy(range => range.Start))
        {
            if (merged.Count > 0 && merged[^1].End > range.Start)
            {
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, range.End));
            }
            else
            {
                merged.Add(range);
            }
        }

        return merged;
    }

    /// <summary>一行字里要打码的那几段（起点、长度；按出现顺序，重叠的合成一段）。thisYear：身份证号的出生年最多到哪年（单测注入）。</summary>
    public static List<(int Start, int Length)> Ranges(string text, int? thisYear = null)
    {
        var year = thisYear ?? DateTime.UtcNow.Year;
        var found = Secrets(text);
        foreach (Match match in Email().Matches(text))
        {
            if (!IsAssetName(match.Value))
            {
                found.Add((match.Index, match.Index + match.Length));
            }
        }

        foreach (Match match in IdNumber().Matches(text))
        {
            if (StartsClean(text, match.Index, letters: true) && IsIDNumber(match.Value, year))
            {
                found.Add((match.Index, match.Index + match.Length));
            }
        }

        foreach (Match match in CardNumber().Matches(text))
        {
            if (StartsClean(text, match.Index) && IsCardNumber(match.Value.Where(char.IsAsciiDigit).Select(c => c - '0').ToList()))
            {
                found.Add((match.Index, match.Index + match.Length));
            }
        }

        foreach (Match match in Mobile().Matches(text))
        {
            if (StartsClean(text, match.Index))
            {
                found.Add((match.Index, match.Index + match.Length));
            }
        }

        return Merged(found).Select(range => (range.Start, range.End - range.Start)).ToList();
    }

    /// <summary>
    /// 银行卡号：15–19 位，开头是卡组织的号段（3 开头的运通 / JCB / 大来、4 Visa、5 万事达、6 银联 / 发现，2221–2720 的
    /// 万事达新号段），过 Luhn。2 开头的日期式订单号、1 开头的时间戳都不认。
    /// </summary>
    public static bool IsCardNumber(IReadOnlyList<int> digits)
    {
        if (digits.Count is < 15 or > 19)
        {
            return false;
        }

        var prefix = digits.Take(4).Aggregate(0, (sum, digit) => sum * 10 + digit);
        return (digits[0] is >= 3 and <= 6 || prefix is >= 2221 and <= 2720) && PassesLuhn(digits);
    }

    /// <summary>Luhn 校验（银行卡号）：从右往左每隔一位乘 2，各位相加能被 10 整除。</summary>
    public static bool PassesLuhn(IReadOnlyList<int> digits)
    {
        var sum = 0;
        for (var index = 0; index < digits.Count; index++)
        {
            var digit = digits[digits.Count - 1 - index];
            var value = index % 2 == 0 ? digit : digit * 2;
            sum += value > 9 ? value - 9 : value;
        }

        return digits.Count > 0 && sum % 10 == 0;
    }

    /// <summary>
    /// 18 位身份证号（GB 11643）：地区码首位 1–8，第 7–14 位是 1900 年到 thisYear 之间真有的日子，
    /// 校验位对（前 17 位乘权重求和模 11，对应 1 0 X 9 8 7 6 5 4 3 2）。
    /// </summary>
    public static bool IsIDNumber(string text, int thisYear)
    {
        var characters = text.ToUpperInvariant();
        if (characters.Length != 18 || characters[0] is < '1' or > '8' ||
            !int.TryParse(characters.AsSpan(6, 8), out var birthday) || !IsBirthday(birthday, thisYear))
        {
            return false;
        }

        int[] weights = { 7, 9, 10, 5, 8, 4, 2, 1, 6, 3, 7, 9, 10, 5, 8, 4, 2 };
        var sum = 0;
        for (var index = 0; index < 17; index++)
        {
            if (!char.IsAsciiDigit(characters[index]))
            {
                return false;
            }

            sum += (characters[index] - '0') * weights[index];
        }

        return "10X98765432"[sum % 11] == characters[17];
    }

    /// <summary>yyyyMMdd 是不是 1900 年到 thisYear 之间真有的一天（公历）。</summary>
    private static bool IsBirthday(int value, int thisYear)
    {
        var (year, month, day) = (value / 10000, value / 100 % 100, value % 100);
        return year >= 1900 && year <= thisYear && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);
    }

    /// <summary>图片资源名（icon@2x.png、AppIcon@3x.png）长得像邮箱：@ 后面是「数字 + x」的不算。</summary>
    private static bool IsAssetName(string text)
    {
        var at = text.IndexOf('@');
        if (at < 0)
        {
            return false;
        }

        var domain = text[(at + 1)..].Split('.')[0];
        return domain.Length >= 2 && domain[^1] == 'x' && domain[..^1].All(char.IsAsciiDigit);
    }

    /// <summary>前面不紧挨着数字（letters：也不挨着字母）。</summary>
    private static bool StartsClean(string text, int start, bool letters = false)
    {
        if (start == 0)
        {
            return true;
        }

        var previous = text[start - 1];
        return !(char.IsAscii(previous) && (char.IsAsciiDigit(previous) || letters && char.IsAsciiLetter(previous)));
    }

    /// <summary>
    /// 识字结果里要盖的那几块（和识字同一个坐标系）：每一行按词拼成一串，整张图的行一起找（Matches），认出来的每一段盖住和它沾边的所有词的框
    /// （并起来）；没有词框的行有一段就整行盖。
    /// </summary>
    public static List<RectD> Boxes(IReadOnlyList<OcrLine> lines, int? thisYear = null)
    {
        var assembled = lines.Select(Assemble).ToList();
        var matches = Matches(lines.Select((line, index) => new Row(assembled[index].Text, line.Box)).ToList(), thisYear);
        var boxes = new List<RectD>();
        for (var row = 0; row < lines.Count; row++)
        {
            foreach (var (start, length) in matches[row])
            {
                var covered = (lines[row].Words ?? Array.Empty<OcrWord>())
                    .Where((_, index) => assembled[row].Spans[index].Start < start + length && assembled[row].Spans[index].End > start)
                    .Select(word => word.Box).ToList();
                if (covered.Count == 0)
                {
                    boxes.Add(lines[row].Box);
                    break;
                }

                boxes.Add(RectD.FromLtrb(
                    covered.Min(box => box.X), covered.Min(box => box.Y), covered.Max(box => box.Right), covered.Max(box => box.Bottom)));
            }
        }

        return boxes;
    }

    /// <summary>一行的词拼成一串，和每个词在里面的位置：词之间一个空格，两边都是西文、空不到字高 0.2 的不加（同 OcrText.JoinWords 的门槛，这里标点也算）。</summary>
    private static (string Text, List<(int Start, int End)> Spans) Assemble(OcrLine line)
    {
        var spans = new List<(int Start, int End)>();
        if (line.Words is not { Count: > 0 } words)
        {
            return (line.Text, spans);
        }

        var builder = new System.Text.StringBuilder();
        for (var index = 0; index < words.Count; index++)
        {
            var word = words[index];
            if (builder.Length > 0)
            {
                var previous = words[index - 1];
                var height = Math.Max(previous.Box.Height, word.Box.Height);
                var tight = height > 0 && word.Box.X - previous.Box.Right < 0.2 * height && word.Text.Length > 0 &&
                            char.IsAscii(builder[^1]) && char.IsAscii(word.Text[0]);
                if (!tight)
                {
                    builder.Append(' ');
                }
            }

            spans.Add((builder.Length, builder.Length + word.Text.Length));
            builder.Append(word.Text);
        }

        return (builder.ToString(), spans);
    }

    /// <summary>
    /// 字框换成打码框：四周各放 pad（框贴着字，留点边才盖得严），夹回 area（选区）里；字框本身不到 minimum 的是识错的碎渣，
    /// 夹回之后太窄的（字压在区域边上）也不要；已经被某块打码整个盖住的不要（连按两下不叠两层）。
    /// ponytail: 只按「整个盖住」去重（同 mac），和已有打码只部分重叠的照样加一块。
    /// </summary>
    public static List<RectD> Areas(IEnumerable<RectD> boxes, RectD area, IEnumerable<RectD> existing, double pad, double minimum)
    {
        var covered = existing.ToList();
        var result = new List<RectD>();
        foreach (var box in boxes)
        {
            if (box.Width < minimum || box.Height < minimum)
            {
                continue;
            }

            var left = Math.Max(box.X - pad, area.X);
            var top = Math.Max(box.Y - pad, area.Y);
            var right = Math.Min(box.Right + pad, area.Right);
            var bottom = Math.Min(box.Bottom + pad, area.Bottom);
            if (right - left < minimum * 1.5 || bottom - top < minimum * 1.5)
            {
                continue;
            }

            var rect = RectD.FromLtrb(left, top, right, bottom);
            if (covered.Concat(result).Any(other => other.X <= rect.X && other.Y <= rect.Y && other.Right >= rect.Right && other.Bottom >= rect.Bottom))
            {
                continue;
            }

            result.Add(rect);
        }

        return result;
    }
}
