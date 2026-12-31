// 对照原图改字窗口（App 的 TextProofWindow，PLAN-v64）里的几处算术：滚到看得见、表格的制表位、查找。纯函数，配单测。
namespace KittyTools.Core;

public static class TextProofLayout
{
    /// <summary>RichEdit 一段最多认多少个制表位。</summary>
    private const int MaxTabs = 32;

    /// <summary>
    /// 从 from 到 to 这一段要露出来，滚到哪（mac scrollToVisible：已经全在眼前就不动，不然只挪刚够露出来的那么多；比视野还大时对齐开头）。
    /// </summary>
    public static double Reveal(double offset, double viewport, double from, double to)
        => to - from >= viewport || from < offset ? Math.Max(0, from) : to > offset + viewport ? to - viewport : offset;

    /// <summary>每一列按最宽的那一格排开（至少 24），列和列之间再空 24（mac ProofText.tabStops）。</summary>
    public static IReadOnlyList<double> TabStops(IReadOnlyList<List<string>> rows, Func<string, double> width)
    {
        var stops = new List<double>();
        double edge = 0;
        for (var column = 0; column < Math.Min(MaxTabs, rows.Count == 0 ? 0 : rows.Max(row => row.Count)); column++)
        {
            var at = column;
            edge += Math.Max(24, rows.Where(row => at < row.Count).Max(row => width(row[at]))) + 24;
            stops.Add(edge);
        }

        return stops;
    }

    /// <summary>从 from 往后找（backwards 时从 start 往前找），到头了从另一头接着；一处都没有是 -1。</summary>
    public static int Find(string text, string query, int from, int start, bool backwards)
    {
        const StringComparison Loose = StringComparison.CurrentCultureIgnoreCase;
        if (query.Length == 0)
        {
            return -1;
        }

        if (backwards)
        {
            var before = text[..Math.Clamp(start, 0, text.Length)].LastIndexOf(query, Loose);
            return before >= 0 ? before : text.LastIndexOf(query, Loose);
        }

        var after = text.IndexOf(query, Math.Clamp(from, 0, text.Length), Loose);
        return after >= 0 ? after : text.IndexOf(query, Loose);
    }
}
