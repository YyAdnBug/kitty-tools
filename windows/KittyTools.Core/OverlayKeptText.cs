// 截图翻译盖回原图时不翻的字（PLAN-v64，mac Translate/KeptText.swift，2026-12-30）：网址、邮箱、@账号。整段只有它们的不发请求、图上留原文；
// 夹在句子里的先照常翻，译文里原样还在就行，少了、被改了的才把它们拆出来、只翻中间的字再拼回去（App 的 ScreenshotTranslator）。
// 不往原文里塞占位符：每家服务对占位符的处理都不一样（加空格、换成全角、翻掉），拆开翻不看服务的脸色。
// ponytail: 只认英文字母的 @账号（「@张三你好」分不出名字到哪为止）；网址被识字拆出空格的那种只认得出空格前面那半截（同 mac）。
using System.Text;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class OverlayKeptText
{
    /// <summary>一段字按「要原样留着的」和别的切开，按顺序接起来就是原文。</summary>
    public readonly record struct Piece(string Text, bool IsKept);

    /// <summary>网址（带 http 的，或者常见后缀的域名）、邮箱、@账号（含 @types/node 这样的包名）；前面紧挨着字母数字的是一个词的后半截，不算。</summary>
    [GeneratedRegex(
        @"(?<![A-Za-z0-9_@.\-])(?:https?://[!#-;=?-~]+" +
        @"|[A-Za-z0-9._%+\-]+@(?:[A-Za-z0-9\-]+\.)+[A-Za-z]{2,}" +
        @"|@[A-Za-z0-9_][A-Za-z0-9_.\-]*(?:/[A-Za-z0-9_.\-]+)?" +
        @"|(?:[A-Za-z0-9\-]+\.)+(?:com|cn|net|org|io|dev|app|ai|co|me|gov|edu|info|xyz|tv|cc|jp|uk|de)(?![A-Za-z0-9])(?:[/?#][!#-;=?-~]*)?)")]
    private static partial Regex Pattern();

    public static List<Piece> Pieces(string text)
    {
        var pieces = new List<Piece>();
        var start = 0;
        void Add(int from, int to, bool kept)
        {
            if (to > from)
            {
                pieces.Add(new Piece(text[from..to], kept));
            }
        }

        foreach (Match match in Pattern().Matches(text))
        {
            // 句末的标点、括号不算网址的
            var end = match.Index + match.Length;
            while (end > match.Index && ".,;:!?)]}'*".Contains(text[end - 1]))
            {
                end--;
            }

            Add(start, match.Index, false);
            Add(match.Index, end, true);
            start = end;
        }

        Add(start, text.Length, false);
        return pieces;
    }

    /// <summary>译文里每个要留的都还在：换回原文的大小写交回；少了哪个是 null（同一个出现两次就得有两处）。</summary>
    public static string? Restored(IReadOnlyList<Piece> pieces, string translation)
    {
        var result = translation;
        // 译文的语序会变，长的先找（短的可能是长的一截）；找过的位置不能再算一次，所以换成记号再一起换回来
        var kept = pieces.Where(piece => piece.IsKept).Select(piece => piece.Text).OrderByDescending(text => text.Length).ToList();
        for (var index = 0; index < kept.Count; index++)
        {
            var at = result.IndexOf(kept[index], StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                return null;
            }

            result = result[..at] + $"\uE000{index}\uE001" + result[(at + kept[index].Length)..];
        }

        for (var index = 0; index < kept.Count; index++)
        {
            result = result.Replace($"\uE000{index}\uE001", kept[index], StringComparison.Ordinal);
        }

        return result;
    }

    /// <summary>只翻要留的那些字中间的部分，再按原来的顺序拼回去（两头的空格照原文）。</summary>
    public static async Task<string> TranslateAroundAsync(IReadOnlyList<Piece> pieces, Func<string, Task<string>> translate)
    {
        var result = new StringBuilder();
        foreach (var piece in pieces)
        {
            if (piece.IsKept || !piece.Text.Any(char.IsLetter))
            {
                result.Append(piece.Text);
                continue;
            }

            var words = piece.Text.Trim();
            var start = piece.Text.IndexOf(words, StringComparison.Ordinal);
            result.Append(piece.Text, 0, start).Append((await translate(words)).Trim()).Append(piece.Text, start + words.Length, piece.Text.Length - start - words.Length);
        }

        return result.ToString();
    }
}
