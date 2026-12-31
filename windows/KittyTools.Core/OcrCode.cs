// 识字认出代码、终端输出（纯函数，配单测；mac Clipboard/OCR.swift 的 codeText / looksLikeCode / isCodeLine / isCommand，2026-12-30）：
// 截图识字「接行」开着时，像代码的不接，换行、缩进、空行照图上的位置补回来；截图翻译盖回时，代码段留原文（ScreenshotOverlay.MarkSourceCode）。
using System.Text;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class OcrCode
{
    [GeneratedRegex(@"^(?://|/\*|\*|<!--|#\s|--\s)")]
    private static partial Regex Comment();

    [GeneratedRegex(@"^(?:\S+@\S+.*)?[$%❯]\s+[a-z]")]
    private static partial Regex Prompt();

    /// <summary>像代码的一行：花括号、分号收尾和单独的右括号；函数、类型的定义；声明；控制语句；导入和返回；预处理；赋值和 .env；JSON 的键；HTML 标签；调用；注释。</summary>
    [GeneratedRegex(
        @"[{};]$|^[\])}][,;)]*$" +
        @"|^(?:\w+\s+){0,3}(?:func|function|def|class|struct|enum|interface|fn|impl)\s+\w+" +
        @"|^(?:let|var|const|val)\s+\w+" +
        @"|^(?:if|elif|else|for|while|try|except|finally|with|case|switch)\b.*[:{]$" +
        @"|^(?:return|import|from|package|using|include|require|export)\s+[\w.{*""']+(?:\s+import\s+.+)?;?$" +
        @"|^#(?:include|import|define|!)" +
        @"|^[\w.$\[\]]+(?:\s*:\s*\w+)?\s*(?:[+\-*/|]?=|:=)\s*[^=\s]" +
        @"|^[""“][^""“”]+[""”]\s*:\s*\S" +
        @"|^</?[a-zA-Z][\w\-]*(?:\s[^<>]*)?/?>" +
        @"|\w\.\w+\s?\(|\w\([^()]*\)[;,]?$" +
        @"|^(?://|/\*|<!--)")]
    private static partial Regex Signs();

    /// <summary>
    /// 识出来的是代码：一行一行给，缩进（两个空格一档）和空行按行框的位置补回来；不像代码 null。左右分成几块的只保住换行。
    /// </summary>
    public static string? CodeText(IReadOnlyList<OcrLine> lines)
    {
        if (lines.Count == 0 || !LooksLikeCode(lines.Select(line => line.Text)))
        {
            return null;
        }

        var texts = lines.Select(line => line.Text.Trim()).ToList();
        if (lines.Count == 1)
        {
            return texts[0]; // 只有一行「$ 命令」：没有行距可算
        }

        var steps = new List<double>();
        for (var index = 1; index < lines.Count; index++)
        {
            var step = lines[index].Box.MidY - lines[index - 1].Box.MidY;
            if (step <= 0.5 * Math.Max(lines[index - 1].Box.Height, lines[index].Box.Height))
            {
                return string.Join("\n", texts);
            }

            steps.Add(step);
        }

        // 字宽：纯 ASCII 的行各估一个（宽 ÷ 字数）取偏大的——识字会多认出空格，估出来只会偏小
        var widths = lines.Where(line => line.Text.Length >= 4 && line.Text.All(char.IsAscii))
            .Select(line => line.Box.Width / line.Text.Length).OrderBy(width => width).ToList();
        // 行号自己成一行的不算左边界
        var left = lines.Where(line => !line.Text.All(char.IsNumber)).Select(line => line.Box.X).DefaultIfEmpty(0).Min();
        var pitch = steps.OrderBy(step => step).ElementAt((steps.Count - 1) / 2);
        var result = new StringBuilder();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index > 0)
            {
                result.Append(steps[index - 1] > 1.6 * pitch ? "\n\n" : "\n");
            }

            var columns = widths.Count == 0 ? 0 : (lines[index].Box.X - left) / widths[widths.Count * 3 / 4];
            result.Append(' ', Math.Max(0, 2 * (int)Math.Round(columns / 2, MidpointRounding.AwayFromZero))).Append(texts[index]);
        }

        return result.ToString();
    }

    /// <summary>这几行是不是代码或终端输出：像代码的至少 3 行、占一半以上；或者第一行就是「$ 命令」这样的提示符。</summary>
    public static bool LooksLikeCode(IEnumerable<string> texts)
    {
        var lines = texts.Select(text => text.Trim()).Where(text => text.Length > 0).ToList();
        if (lines.Count > 0 && Prompt().IsMatch(lines[0]))
        {
            return true;
        }

        var count = lines.Count(line => Signs().IsMatch(line));
        return count >= 3 && count * 2 >= lines.Count;
    }

    /// <summary>
    /// 截图翻译盖回时哪几行是代码（不翻）。注释不算：注释里是人话，要翻。只靠行尾一个分号认出来的，三个词以内才算（合同条款、列举也用分号收尾）。
    /// </summary>
    public static bool IsCodeLine(string text)
    {
        var line = text.Trim();
        if (Comment().IsMatch(line) || !Signs().IsMatch(line))
        {
            return IsCommand(line);
        }

        return !line.EndsWith(';') || line.IndexOfAny(CodePunctuation) >= 0 ||
               (line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3 && !line.Any(OcrText.IsCjk));
    }

    private static readonly char[] CodePunctuation = "=(){}[]<>_\"'.:".ToCharArray();

    /// <summary>「$ 命令」「user@mac ~ % 命令」：一行就认得出来。光一个 % 不算（「% of users」）。</summary>
    public static bool IsCommand(string text) => !text.StartsWith('%') && Prompt().IsMatch(text);
}
