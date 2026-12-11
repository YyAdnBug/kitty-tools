// 剪贴板 Ctrl+K「转换 ›」（PLAN-v40 R200，照 mac Clipboard/TextTransform.swift，a57ba750 第七轮体检 N1）：一条文字能换成的几种样子——
// 大小写、空白、繁简、URL、Base64、JSON。纯函数，配单测 PlanV40Tests（期望值照 mac TextTransformTests）；面板只列给出来的那几项，选了把结果当新文字粘贴。
// 只给这一条用得上的：解不出来的（不是合法 Base64、解出来不是文字、不是 JSON、URL 解码没变化）、换完和原文一样的都不给。不做自定义转换、正则（mac 拍板）。
// 繁简换法 Core 里没有（要 Windows 的 LCMapStringEx）：App 传进来（ChineseScript），单测传假的。
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace KittyTools.Core;

public enum TextTransformKind
{
    Uppercase,
    Lowercase,
    Capitalized,
    Tidy,
    OneLine,
    Simplified,
    Traditional,
    UrlEncode,
    UrlDecode,
    Base64Encode,
    Base64Decode,
    PrettyJson,
    CompactJson,
}

public static class TextTransform
{
    /// <summary>
    /// ponytail: 超过 64 KB 的文字不给转换（同 mac）：进子列表时要把每一项都真转一遍（界面线程，结果按条目缓存，PaletteItem.LoadSubmenu）。
    /// 要放开就改成只判断便宜的几项、选了再转。
    /// </summary>
    public const int MaxBytes = 64 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private static readonly char[] Newlines = { '\n', '\r', '\v', '\f', '\u0085', '\u2028', '\u2029' };

    /// <summary>「转换 ›」那一行给不给：不是空的、不太长就给（至少有「Base64 编码」）。</summary>
    public static bool Offers(string? text) => !string.IsNullOrEmpty(text) && Encoding.UTF8.GetByteCount(text) <= MaxBytes;

    public static string Title(TextTransformKind kind) => kind switch
    {
        TextTransformKind.Uppercase => T("大写"),
        TextTransformKind.Lowercase => T("小写"),
        TextTransformKind.Capitalized => T("首字母大写"),
        TextTransformKind.Tidy => T("去掉首尾空白和空行"),
        TextTransformKind.OneLine => T("合成一行"),
        TextTransformKind.Simplified => T("繁体转简体"),
        TextTransformKind.Traditional => T("简体转繁体"),
        TextTransformKind.UrlEncode => T("URL 编码"),
        TextTransformKind.UrlDecode => T("URL 解码"),
        TextTransformKind.Base64Encode => T("Base64 编码"),
        TextTransformKind.Base64Decode => T("Base64 解码"),
        TextTransformKind.PrettyJson => T("JSON 排版"),
        _ => T("JSON 压成一行"),
    };

    /// <summary>子列表里的分节（中间画发丝线）：大小写 | 空白 | 繁简 | URL | Base64 | JSON。</summary>
    public static int Section(TextTransformKind kind) => kind switch
    {
        TextTransformKind.Uppercase or TextTransformKind.Lowercase or TextTransformKind.Capitalized => 0,
        TextTransformKind.Tidy or TextTransformKind.OneLine => 1,
        TextTransformKind.Simplified or TextTransformKind.Traditional => 2,
        TextTransformKind.UrlEncode or TextTransformKind.UrlDecode => 3,
        TextTransformKind.Base64Encode or TextTransformKind.Base64Decode => 4,
        _ => 5,
    };

    /// <summary>这段文字用得上的几项和换出来的字，按枚举的顺序。chinese：(字, 要不要换成繁体) → 换出来的字；null = 这一版换不了繁简。</summary>
    public static List<(TextTransformKind Kind, string Text)> Results(string? text, Func<string, bool, string?>? chinese)
    {
        var results = new List<(TextTransformKind, string)>();
        if (!Offers(text))
        {
            return results;
        }

        foreach (var kind in Enum.GetValues<TextTransformKind>())
        {
            if (Apply(kind, text!, chinese) is { } result)
            {
                results.Add((kind, result));
            }
        }

        return results;
    }

    /// <summary>换出来的字；用不上（解不出来，或者和原文一样）是 null。</summary>
    public static string? Apply(TextTransformKind kind, string text, Func<string, bool, string?>? chinese = null)
    {
        string? result;
        try
        {
            result = kind switch
            {
                TextTransformKind.Uppercase => Uppercased(text),
                TextTransformKind.Lowercase => text.ToLowerInvariant(),
                TextTransformKind.Capitalized => Capitalized(text),
                TextTransformKind.Tidy => Tidied(text),
                TextTransformKind.OneLine => OneLine(text),
                TextTransformKind.Simplified => HasHan(text) ? chinese?.Invoke(text, false) : null,
                TextTransformKind.Traditional => HasHan(text) ? chinese?.Invoke(text, true) : null,
                // RFC 3986 的不保留字符以外都编（同 encodeURIComponent、mac unreserved）
                TextTransformKind.UrlEncode => Uri.EscapeDataString(text),
                TextTransformKind.UrlDecode => UrlDecoded(text),
                TextTransformKind.Base64Encode => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)),
                TextTransformKind.Base64Decode => Base64Decoded(text),
                TextTransformKind.PrettyJson => Json(text, pretty: true),
                _ => Json(text, pretty: false),
            };
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException)
        {
            // 落单的代理项这类编不了的
            return null;
        }

        // 按字比（mac 按字节比）：一样的不给
        return result is null || string.Equals(result, text, StringComparison.Ordinal) ? null : result;
    }

    /// <summary>
    /// 大写（mac uppercased()）：.NET 的 ToUpperInvariant 只做一对一的映射，ß、ﬁ 这类一个字变两三个字的不换，这里补上常见的那几个。
    /// ponytail: 只补了德文 ß 和拉丁连字（ﬀ ﬁ ﬂ ﬃ ﬄ ﬅ ﬆ）；亚美尼亚连字、带下标 iota 的希腊字母这类没补，要全就照 Unicode SpecialCasing.txt 生成一张表。
    /// </summary>
    public static string Uppercased(string text)
    {
        var upper = text.ToUpperInvariant();
        if (upper.AsSpan().IndexOfAny("ßﬀﬁﬂﬃﬄﬅﬆ") < 0)
        {
            return upper;
        }

        return upper.Replace("ß", "SS").Replace("ﬀ", "FF").Replace("ﬁ", "FI").Replace("ﬂ", "FL").Replace("ﬃ", "FFI")
            .Replace("ﬄ", "FFL").Replace("ﬅ", "ST").Replace("ﬆ", "ST");
    }

    /// <summary>
    /// 首字母大写（mac String.capitalized，2026-12-11 在 mac 上实测）：前一个字不是有大小写的字母就大写，是的话小写；撇号不算断开——
    /// hello-world → Hello-World，中文abc def → 中文Abc Def，1st place → 1St Place，hello_world foo/bar → Hello_World Foo/Bar，o'neil → O'neil。
    /// </summary>
    public static string Capitalized(string text)
    {
        var builder = new StringBuilder(text.Length);
        var afterCased = false;
        foreach (var character in text)
        {
            var cased = char.IsUpper(character) || char.IsLower(character) ||
                        CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.TitlecaseLetter;
            if (cased)
            {
                builder.Append(afterCased ? char.ToLowerInvariant(character) : char.ToUpperInvariant(character));
                afterCased = true;
            }
            else
            {
                builder.Append(character);
                afterCased = afterCased && character is '\'' or '’';
            }
        }

        return builder.ToString();
    }

    /// <summary>每行去掉首尾空白、去掉空行（缩进也去掉：要留缩进的代码别用它）。</summary>
    public static string Tidied(string text)
        => string.Join('\n', text.Split(Newlines, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0));

    /// <summary>几行接成一行：和识字、翻译的「接行」同一个规则（OcrText.JoinLine）；本来就只有一行（空行不算）的不给。</summary>
    public static string? OneLine(string text)
    {
        var lines = text.Split(Newlines, StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 1 ? OcrText.JoinLine(lines) : null;
    }

    /// <summary>有没有汉字：没有的不跑繁简转换。</summary>
    private static bool HasHan(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x3134F)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// URL 解码，同 mac removingPercentEncoding：% 后面不是两位十六进制、解出来不是 UTF-8 的整个不给（.NET 的 UnescapeDataString 遇到这种原样留着）；
    /// 加号不当空格。
    /// </summary>
    private static string? UrlDecoded(string text)
    {
        if (!text.Contains('%'))
        {
            return null;
        }

        var bytes = new List<byte>(text.Length);
        var literal = new StringBuilder();
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] != '%')
            {
                literal.Append(text[index]);
                continue;
            }

            if (index + 2 >= text.Length || !Uri.IsHexDigit(text[index + 1]) || !Uri.IsHexDigit(text[index + 2]))
            {
                return null;
            }

            bytes.AddRange(Encoding.UTF8.GetBytes(literal.ToString()));
            literal.Clear();
            bytes.Add((byte)Convert.ToInt32(text.Substring(index + 1, 2), 16));
            index += 2;
        }

        bytes.AddRange(Encoding.UTF8.GetBytes(literal.ToString()));
        try
        {
            return StrictUtf8.GetString(bytes.ToArray());
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>
    /// Base64 解出来的文字（同 mac）：认换行折开的、网址安全的（- _）、没补 = 的；中间有空格、解出来不是 UTF-8、带换行和制表以外的控制字符的都不算。
    /// 普通的词和数字很多也是「合法的 Base64」（mac 评审拿词典试：acme、academy、12345 这类），所以还要：没补 = 的至少 8 个字、大小写混着，
    /// 解出来的每个字都像人写的（IsReadable）。
    /// </summary>
    public static string? Base64Decoded(string text)
    {
        // 先扫一遍：有字母表和空白以外的就不是（大段普通文字当场返回）
        foreach (var character in text)
        {
            if (!IsBase64Char(character))
            {
                return null;
            }
        }

        var code = new string(text.Trim(' ', '\t', '\n', '\r').Where(character => character is not ('\n' or '\r')).ToArray());
        // .NET 的 Base64 会跳过中间的空格、制表；mac 不认（这种多半是几个词）
        if (code.Contains(' ') || code.Contains('\t'))
        {
            return null;
        }

        var padded = code.EndsWith('=');
        if (!(padded ? code.Length >= 4 : code.Length >= 8 && code.Skip(1).Any(char.IsUpper)) || code.Length % 4 == 1)
        {
            return null;
        }

        code = code.Replace('-', '+').Replace('_', '/');
        code += new string('=', (4 - code.Length % 4) % 4);
        var buffer = new byte[code.Length];
        if (!Convert.TryFromBase64String(code, buffer, out var written))
        {
            return null;
        }

        string decoded;
        try
        {
            decoded = StrictUtf8.GetString(buffer, 0, written);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        foreach (var rune in decoded.EnumerateRunes())
        {
            if (!IsReadable(rune.Value))
            {
                return null;
            }
        }

        return decoded;
    }

    /// <summary>
    /// 解出来像人写的字（同 mac isReadable）：ASCII 能打出来的字和换行制表、西欧文字的带音标字母、中日韩的字和标点、常用标点。
    /// ponytail: 俄文、希腊文的 Base64 也认不出来，要认就把它们的区段加进来、再拿词典试一遍误认。
    /// </summary>
    private static bool IsReadable(int value) => value is 0x09 or 0x0A or 0x0D or >= 0x20 and <= 0x7E or >= 0xA0 and <= 0x17F
        or >= 0x2000 and <= 0x206F or 0x20AC or >= 0x3000 and <= 0x30FF or >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF
        or >= 0xAC00 and <= 0xD7AF or >= 0xF900 and <= 0xFAFF or >= 0xFF00 and <= 0xFFEF;

    private static bool IsBase64Char(char character) => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9'
        or '+' or '/' or '-' or '_' or '=' or ' ' or '\t' or '\n' or '\r';

    /// <summary>
    /// JSON 排版 / 压成一行（同 mac）：顶层要是对象或数组。不经序列化写回去（会把 0.1 写成别的样子、1e3 写成 1000、重复的键只留一个、键的顺序也丢了）：
    /// 只让 JsonDocument 验一遍是合法的 JSON，再按原文的字重排——字符串（连转义）、数字、true / false / null 原样照抄，只换结构符号 {}[],: 旁边的空白；
    /// 排版缩进两格、冒号后一个空格，空的 {} [] 不拆开。
    /// </summary>
    public static string? Json(string text, bool pretty)
    {
        var first = text.FirstOrDefault(character => !char.IsWhiteSpace(character));
        if (first is not ('{' or '['))
        {
            return null;
        }

        try
        {
            // mac 的 JSONSerialization 不限这么浅：放到 1000 层（.NET 默认 64，更深的合法 JSON 会不给排版；重排本身不递归）
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 1000 });
        }
        catch (JsonException)
        {
            return null;
        }

        static bool IsSpace(char character) => character is ' ' or '\t' or '\n' or '\r';
        var output = new StringBuilder(text.Length * 2);
        var depth = 0;
        void NewLine()
        {
            if (pretty)
            {
                output.Append('\n').Append(' ', depth * 2);
            }
        }

        var inString = false;
        var escaped = false;
        for (var index = 0; index < text.Length;)
        {
            var character = text[index++];
            if (inString)
            {
                output.Append(character);
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (IsSpace(character))
            {
                continue;
            }

            output.Append(character);
            switch (character)
            {
                case '"':
                    inString = true;
                    break;
                case '{' or '[':
                    var next = index;
                    while (next < text.Length && IsSpace(text[next]))
                    {
                        next++;
                    }

                    // 空的：} 和 ] 正好比 { [ 大 2
                    if (next < text.Length && text[next] == character + 2)
                    {
                        output.Append(text[next]);
                        index = next + 1;
                    }
                    else
                    {
                        depth++;
                        NewLine();
                    }

                    break;
                case '}' or ']':
                    output.Length--;
                    depth--;
                    NewLine();
                    output.Append(character);
                    break;
                case ',':
                    NewLine();
                    break;
                case ':' when pretty:
                    output.Append(' ');
                    break;
            }
        }

        return output.ToString();
    }
}
