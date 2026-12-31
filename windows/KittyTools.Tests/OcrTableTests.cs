// 识字结果还原成表格（Core OcrTable）。样本和期望值照 mac TextProofTests（41cd47d1：rowsFromPositions、tableFormats）；最后一条是 Windows 才有的：
// 引擎把几格认成一行时先按大空隙拆开。
using System.Globalization;
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OcrTableTests
{
    private static OcrLine Line(string text, double x, double y, double width = 0.1)
        => new(text, new RectD(x * 1000, 1000 - y * 1000 - 40, width * 1000, 40));

    private static string Flat(List<List<string>>? rows) => rows is null ? "null" : string.Join("/", rows.Select(row => string.Join(",", row)));

    [TestMethod]
    public void RowsComeFromPositions()
    {
        var table = new[]
        {
            Line("名称", 0.1, 0.8), Line("数量", 0.4, 0.801), Line("价格", 0.7, 0.799), Line("苹果", 0.1, 0.7), Line("12", 0.42, 0.7, 0.03),
            Line("梨", 0.1, 0.6), Line("8.50", 0.72, 0.6, 0.08),
        };
        Assert.AreEqual("名称,数量,价格/苹果,12,/梨,,8.50", Flat(OcrTable.Rows(table.Reverse().ToList())));
        // 一段普通的字、只有一行分开的字，都不是表格
        Assert.IsNull(OcrTable.Rows(Enumerable.Range(0, 4).Select(index => Line("一行字", 0.1, 0.8 - 0.1 * index, 0.8)).ToList()));
        Assert.IsNull(OcrTable.Rows(new[] { Line("左", 0.1, 0.5), Line("右", 0.6, 0.5) }));
        Assert.IsNull(OcrTable.Rows(Array.Empty<OcrLine>()));
    }

    [TestMethod]
    public void Formats()
    {
        var rows = new List<List<string>> { new() { "名称", "a<b" }, new() { "x|y", "1\t2" }, new() };
        Assert.AreEqual("名称\ta<b\nx|y\t1 2\n", OcrTable.Tsv(rows));
        Assert.AreEqual("名称,a/b", Flat(OcrTable.Parse("名称\ta\nb")));
        Assert.AreEqual("<table><tr><td>a&lt;b</td><td>&amp;</td></tr></table>", OcrTable.Html(new[] { new[] { "a<b", "&" } }));
        Assert.AreEqual("| 名称 | 数 |\n| --- | --- |\n| x\\|y |  |", OcrTable.Markdown(new[] { new[] { "名称", "数" }, new[] { "x|y" }, new[] { "" } }));
        Assert.AreEqual("", OcrTable.Markdown(new[] { new[] { "" } }));
    }

    /// <summary>CF_HTML 头上写的位置是 UTF-8 的字节，照它切出来的正好是那张表。</summary>
    [TestMethod]
    public void ClipboardHtmlOffsetsPointAtTheTable()
    {
        var rows = new[] { new[] { "名称", "a" } };
        var bytes = Encoding.UTF8.GetBytes(OcrTable.ClipboardHtml(rows));
        var html = Encoding.UTF8.GetString(bytes);
        int At(string key) => int.Parse(html.Substring(html.IndexOf(key, StringComparison.Ordinal) + key.Length, 10), CultureInfo.InvariantCulture);
        Assert.AreEqual(OcrTable.Html(rows), Encoding.UTF8.GetString(bytes[At("StartFragment:")..At("EndFragment:")]));
        Assert.AreEqual("<html>", Encoding.UTF8.GetString(bytes[At("StartHTML:")..(At("StartHTML:") + 6)]));
        Assert.AreEqual(bytes.Length, At("EndHTML:"));
    }

    [TestMethod]
    public void WideGapsInsideALineAreCells()
    {
        static OcrLine Row(double y, params (string Text, double X)[] cells)
        {
            var words = cells.Select(cell => new OcrWord(cell.Text, new RectD(cell.X, y, cell.Text.Length * 10, 20))).ToList();
            return new OcrLine(
                string.Join(" ", cells.Select(cell => cell.Text)), RectD.FromLtrb(words[0].Box.X, y, words[^1].Box.Right, y + 20), words);
        }

        Assert.AreEqual("Name,Size/a.txt,12/b.txt,8", Flat(OcrTable.Rows(new[]
        {
            Row(0, ("Name", 0), ("Size", 200)), Row(40, ("a.txt", 0), ("12", 200)), Row(80, ("b.txt", 0), ("8", 200)),
        })));
    }
}
