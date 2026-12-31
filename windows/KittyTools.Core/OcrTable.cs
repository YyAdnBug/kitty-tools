// 识字结果还原成表格（纯函数，配单测；mac Screenshot/OCRTable.swift，2026-12-30，对照原图改字窗口的「表格」）：按行框的位置排成一行行、一列列。
// 改字时格子之间用 Tab 隔开，拷贝时另带一份 HTML，粘进表格软件、文档里就是真的表格。
// Windows 没有 mac 26 那个自己认得出表格的系统接口（RecognizeDocumentsRequest），一律走 mac 在 15 上用的按位置排；
// 识字引擎有时把隔得很远的几格认成一行，先按大空隙拆开（ScreenshotOverlay.SplitWideGaps）。
using System.Globalization;
using System.Net;
using System.Text;

namespace KittyTools.Core;

public static class OcrTable
{
    /// <summary>
    /// 上下叠着一半以上的算同一行；所有行的字在横向上都没盖到的竖条（宽过半个字高）是列与列之间的空隙。至少两列、两行里各有两格才算表格，否则 null。
    /// ponytail: 一格里折成两行的字会变成两行；横跨几列的表头会把这几列并成一列（同 mac 在 15 上）。
    /// </summary>
    public static List<List<string>>? Rows(IReadOnlyList<OcrLine> source)
    {
        var lines = source.SelectMany(line => ScreenshotOverlay.SplitWideGaps(line)).ToList();
        if (lines.Count == 0)
        {
            return null;
        }

        var rows = new List<List<OcrLine>>();
        foreach (var line in lines.OrderBy(line => line.Box.MidY))
        {
            if (rows.Count > 0 && rows[^1][0].Box is var first &&
                Math.Min(first.Bottom, line.Box.Bottom) - Math.Max(first.Y, line.Box.Y) >= 0.5 * Math.Min(first.Height, line.Box.Height))
            {
                rows[^1].Add(line);
            }
            else
            {
                rows.Add(new List<OcrLine> { line });
            }
        }

        var heights = lines.Select(line => line.Box.Height).OrderBy(height => height).ToList();
        var gap = 0.5 * heights[heights.Count / 2];
        var columns = new List<(double Left, double Right)>();
        foreach (var box in lines.Select(line => line.Box).OrderBy(box => box.X))
        {
            if (columns.Count > 0 && box.X - columns[^1].Right < gap)
            {
                columns[^1] = (columns[^1].Left, Math.Max(columns[^1].Right, box.Right));
            }
            else
            {
                columns.Add((box.X, box.Right));
            }
        }

        if (columns.Count < 2 || rows.Count(row => row.Count > 1) < 2)
        {
            return null;
        }

        return rows.Select(row => columns.Select(column => OcrText.JoinLine(
            row.Where(line => line.Box.MidX >= column.Left && line.Box.MidX <= column.Right)
                .OrderBy(line => line.Box.X).Select(line => line.Text))).ToList()).ToList();
    }

    /// <summary>格子之间 Tab、行之间换行（格子里自己的 Tab 换成空格）。</summary>
    public static string Tsv(IEnumerable<IReadOnlyList<string>> rows)
        => string.Join("\n", rows.Select(row => string.Join("\t", row.Select(cell => cell.Replace('\t', ' ')))));

    public static List<List<string>> Parse(string tsv)
        => tsv.ReplaceLineEndings("\n").Split('\n').Select(row => row.Split('\t').ToList()).ToList();

    /// <summary>剪贴板里 HTML 那一份的正文。</summary>
    public static string Html(IEnumerable<IReadOnlyList<string>> rows)
        => "<table>" + string.Concat(rows.Select(row => "<tr>" + string.Concat(row.Select(cell => $"<td>{WebUtility.HtmlEncode(cell)}</td>")) + "</tr>")) + "</table>";

    /// <summary>
    /// 剪贴板「HTML Format」那一份（CF_HTML）：前面一段头写着正文从第几个字节到第几个字节（UTF-8 的字节，不是字数）。
    /// </summary>
    public static string ClipboardHtml(IEnumerable<IReadOnlyList<string>> rows)
    {
        const string Before = "<html><body>\r\n<!--StartFragment-->";
        const string After = "<!--EndFragment-->\r\n</body></html>";
        static string Header(int startHtml, int endHtml, int startFragment, int endFragment)
            => string.Create(
                CultureInfo.InvariantCulture,
                $"Version:0.9\r\nStartHTML:{startHtml:D10}\r\nEndHTML:{endHtml:D10}\r\nStartFragment:{startFragment:D10}\r\nEndFragment:{endFragment:D10}\r\n");

        var fragment = Html(rows);
        // 几个数都写满十位，头有多长先量得出来
        var start = Header(0, 0, 0, 0).Length;
        var from = start + Before.Length;
        var to = from + Encoding.UTF8.GetByteCount(fragment);
        return Header(start, to + After.Length, from, to) + Before + fragment + After;
    }

    /// <summary>第一行当表头；各行补到一样多的格子，空行不要。</summary>
    public static string Markdown(IEnumerable<IReadOnlyList<string>> source)
    {
        var rows = source.Where(row => row.Any(cell => cell.Length > 0)).ToList();
        if (rows.Count == 0)
        {
            return "";
        }

        var count = rows.Max(row => row.Count);
        var lines = rows.Select(row => "| " + string.Join(" | ", row.Select(cell => cell.Replace("|", "\\|", StringComparison.Ordinal))
            .Concat(Enumerable.Repeat("", count - row.Count))) + " |").ToList();
        lines.Insert(1, "|" + string.Concat(Enumerable.Repeat(" --- |", count)));
        return string.Join("\n", lines);
    }
}
