// PLAN-v9-clipboard 6a 的纯函数单测：内容形态、透镜定高表、标题显示全的判断、列表前缀和 / 吸顶 / 跟随滚动、
// 列表顺序（导入按时间插）、取消留下后是否超期。期望值能搬的照 mac ContentFormTests / SettingsArchiveTests 原样搬。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ClipboardAlignTests
{
    /// <summary>假的量字：汉字 14、其余 7（14 号 Segoe 大致的比例）。</summary>
    private static double Measure(string text) => text.Sum(ch => ch > 0x2E80 ? 14.0 : 7.0);

    private static double Body(string text, bool rich = false, bool snippet = false, bool favorite = false)
        => ClipLens.BodyHeight(
            ClipKind.Text,
            ContentForms.Detect(text),
            text,
            ClipLens.ShowsWholeText(text, rich, snippet, favorite, Measure));

    [TestMethod]
    public void ColorsParseLikeMac()
    {
        Assert.AreEqual(new Rgba(1, 0, 0, 1), ContentForms.Color(" #f00 "));
        Assert.AreEqual(0x80 / 255.0, ContentForms.Color("#00ff0080")!.Value.Alpha, 1e-9);
        Assert.AreEqual(new Rgba(0, 0, 1, 0.5), ContentForms.Color("rgba(0, 0, 255, 0.5)"));
        var green = ContentForms.Color("hsl(120, 100%, 50%)")!.Value;
        Assert.IsTrue(Math.Abs(green.Green - 1) < 0.001 && green.Red < 0.001);
        Assert.IsNull(ContentForms.Color("#12345"));
        Assert.IsNull(ContentForms.Color("rgb(1, 2)"));
        Assert.AreEqual(ContentForm.Color, ContentForms.Detect("#ABCDEF"));
    }

    [TestMethod]
    public void JsonLinkCodeLikeMac()
    {
        Assert.AreEqual(ContentForm.Json, ContentForms.Detect("{\"a\": [1, 2]}"));
        Assert.AreNotEqual(ContentForm.Json, ContentForms.Detect("{not json"));
        Assert.AreEqual(ContentForm.Link, ContentForms.Detect("https://example.com/a?b=1"));
        Assert.IsNull(ContentForms.Detect("看这个 https://example.com"));
        Assert.AreEqual("example.com", ContentForms.FirstLink("看这个 https://example.com/x。")?.Host);
        Assert.AreEqual(ContentForm.Code, ContentForms.Detect("import SwiftUI\nstruct A {}"));
        Assert.AreEqual(ContentForm.Code, ContentForms.Detect("SELECT *\nFROM t"));
        Assert.IsNull(ContentForms.Detect("今天天气不错\n明天也是"));
    }

    [TestMethod]
    public void LensHeightsLikeMac()
    {
        // 行标题已经原样显示全的一行字没有正文区：首尾空白、末尾的换行不算差别。
        Assert.AreEqual(0, Body("  一句短话  "));
        Assert.AreEqual(0, Body("git status\n"));
        Assert.AreEqual(70, ClipLens.Height(ClipKind.Text, null, "一句短话", showsWholeText: true));
        // 一行但标题列放不下、或者标题把连续空白压成了一个空格：两行高的正文。
        Assert.AreEqual(36, Body(new string('长', 60)));
        Assert.AreEqual(36, Body("a\tb"));
        Assert.AreEqual(90, Body(new string('长', 61)));
        Assert.AreEqual(90, Body("两行\n文本"));
        Assert.AreEqual(128, ClipLens.BodyHeight(ClipKind.Text, ContentForm.Code, "x", false));
        Assert.AreEqual(128, ClipLens.BodyHeight(ClipKind.Text, ContentForm.Json, "{}", false));
        Assert.AreEqual(72, ClipLens.BodyHeight(ClipKind.Text, ContentForm.Color, "#fff", false));
        Assert.AreEqual(90, ClipLens.BodyHeight(ClipKind.Text, ContentForm.Link, "https://a.com", false));
        Assert.AreEqual(108, ClipLens.BodyHeight(ClipKind.Image, null, null, false));
        Assert.AreEqual(76, ClipLens.BodyHeight(ClipKind.Files, null, null, false));
        Assert.AreEqual(198, ClipLens.Height(ClipKind.Text, ContentForm.Json, "{}", false));
    }

    [TestMethod]
    public void WholeTitleBudgetMatchesMac()
    {
        // 按宽度量、不按字数（原来只认 30 字以内）：45 个字母的一行放得下（315），25 个汉字也放得下（350）。
        Assert.AreEqual(0, Body("dotnet publish -c Release -r win-x64 --no-res"));
        // 截图里那句 60 字的 SQL 在最窄的标题列里放不下（420），照 mac 给两行高的正文。
        Assert.AreEqual(36, Body("SELECT id, text FROM clips ORDER BY copied_at DESC LIMIT 20;"));
        // 标记占地方：带格式 + 片段 + 收藏一共 34 + 26 + 26。
        Assert.AreEqual(86, ClipLens.MarkersWidth(rich: true, snippet: true, favorite: true));
        var tight = new string('字', 25); // 350，标题列最窄 352
        Assert.IsTrue(ClipLens.ShowsWholeText(tight, false, false, false, Measure));
        Assert.IsFalse(ClipLens.ShowsWholeText(tight, false, false, favorite: true, Measure));
        Assert.AreEqual("a b c", ClipLens.TextTitle("  a \n\t b   c "));
    }

    [TestMethod]
    public void PrettyJsonIndentsAndKeepsChinese()
    {
        Assert.AreEqual("{\n  \"n\": [\n    1,\n    2\n  ],\n  \"名字\": \"kitty\"\n}",
            ClipPreviewRules.PrettyJson("{\"名字\":\"kitty\",\"n\":[1,2]}")!.Replace("\r\n", "\n"));
        Assert.IsNull(ClipPreviewRules.PrettyJson("{not json"));
    }

    [TestMethod]
    public void SyntaxSpansLikeMac()
    {
        static string Kinds(string text, bool json) => string.Concat(ClipPreviewRules.Highlight(text, json)
            .Select(span => $"{text.Substring(span.Start, span.Length)}={span.Kind};"));

        // JSON：键蓝、字符串红、数字紫、true / null 关键字。
        Assert.AreEqual("{=Plain;\"a\"=Key;: =Plain;\"b\"=String;, =Plain;\"n\"=Key;: =Plain;12=Number;, =Plain;\"t\"=Key;: =Plain;true=Keyword;}=Plain;",
            Kinds("{\"a\": \"b\", \"n\": 12, \"t\": true}", json: true));
        // 代码：字符串里的 // 不是注释、注释里的引号不是字符串（先开始的赢）。
        Assert.AreEqual("let=Keyword; x = =Plain;\"a//b\"=String; =Plain;// \"c\"=Comment;",
            Kinds("let x = \"a//b\" // \"c\"", json: false));
        // 盖满整段文字。
        Assert.AreEqual(9, ClipPreviewRules.Highlight("plain txt", json: false).Sum(span => span.Length));
    }

    [TestMethod]
    public void ColorValuesAndInk()
    {
        CollectionAssert.AreEqual(
            new[] { "#FF2D55", "rgb(255, 45, 85)", "hsl(349, 100%, 59%)", "rgba(255, 45, 85, 1.00)" },
            ClipPreviewRules.ColorValues(ContentForms.Color("#FF2D55")!.Value));
        CollectionAssert.AreEqual(
            new[] { "#34C75999", "rgb(52, 199, 89)", "hsla(135, 59%, 49%, 0.60)", "rgba(52, 199, 89, 0.60)" },
            ClipPreviewRules.ColorValues(ContentForms.Color("rgba(52, 199, 89, 0.6)")!.Value));
        Assert.IsTrue(ClipPreviewRules.IsLight(ContentForms.Color("#FFCC00")!.Value));
        Assert.IsFalse(ClipPreviewRules.IsLight(ContentForms.Color("#007AFF")!.Value));
        Assert.IsTrue(ClipPreviewRules.IsLight(ContentForms.Color("#00000040")!.Value));
    }

    [TestMethod]
    public void HitRangesCoverEveryTokenOnce()
    {
        // 标题里命中词的位置：每个词每一处、不分大小写 / 全半角，重叠的并起来。
        CollectionAssert.AreEqual(
            new[] { (15, 7) },
            Search.HitRanges("dotnet publish Release", "release").ToArray());
        CollectionAssert.AreEqual(
            new[] { (0, 3), (8, 3) },
            Search.HitRanges("abc xyz ABC", "abc").ToArray());
        CollectionAssert.AreEqual(
            new[] { (0, 5) },
            Search.HitRanges("hello", "hel llo").ToArray());
        Assert.AreEqual(0, Search.HitRanges("hello", "  ").Count);
    }

    [TestMethod]
    public void QuickLookSizeFollowsImageRatio()
    {
        // 照 mac quickLookSizeFollowsImageRatio：整屏截图放不下时等比缩小，窗口跟着图片的比例走，不是宽高各夹各的。
        var (width, height) = ClipPreviewRules.QuickLookSize(ClipKind.Image, null, null, 3840, 2160, false, 0, 1200, 800, 2);
        Assert.AreEqual((width - 52) / 1920.0, (height - 134) / 1080.0, 1e-9);
        Assert.AreEqual(1200, width, 1e-9);
        Assert.IsTrue(height <= 800);
        // 小图到最小 560 × 420；文本按行数，短的 420、长的 720 封顶；都夹进可见区。
        Assert.AreEqual((560.0, 420.0), ClipPreviewRules.QuickLookSize(ClipKind.Image, null, null, 100, 80, false, 0, 1600, 1000, 1));
        Assert.AreEqual((820.0, 420.0), ClipPreviewRules.QuickLookSize(ClipKind.Text, null, "一行", 0, 0, false, 0, 1600, 1000, 1));
        Assert.AreEqual((820.0, 720.0), ClipPreviewRules.QuickLookSize(ClipKind.Text, null, string.Join('\n', Enumerable.Repeat("x", 80)), 0, 0, false, 0, 1600, 1000, 1));
        Assert.AreEqual((700.0, 500.0), ClipPreviewRules.QuickLookSize(ClipKind.Files, null, null, 0, 0, false, 1, 700, 500, 1));
    }

    [TestMethod]
    public void HeaderTextStaysReadable()
    {
        foreach (var (r, g, b) in new[] { ((byte)0, (byte)122, (byte)255), ((byte)255, (byte)204, (byte)0), ((byte)40, (byte)40, (byte)40), ((byte)250, (byte)250, (byte)250) })
        {
            var style = ClipPreviewRules.HeaderStyle(r, g, b);
            var luminance = ClipPreviewRules.Luminance(style.R / 255.0, style.G / 255.0, style.B / 255.0);
            if (style.DarkText)
            {
                Assert.IsTrue(luminance >= 0.3);
            }
            else
            {
                Assert.IsTrue(1.05 / (luminance + 0.05) >= 4.5, $"{r},{g},{b} 白字对比度不够");
            }
        }

        Assert.IsTrue(ClipPreviewRules.HeaderStyle(255, 204, 0).DarkText);
        Assert.IsFalse(ClipPreviewRules.HeaderStyle(0, 122, 255).DarkText);
    }

    [TestMethod]
    public void ClickPastesOnlyWhenAsked()
    {
        Assert.AreEqual(ClipClick.Select, ClipOrder.Click(false, false, 1, pastesOnClick: false));
        Assert.AreEqual(ClipClick.Paste, ClipOrder.Click(false, false, 1, pastesOnClick: true));
        Assert.AreEqual(ClipClick.Paste, ClipOrder.Click(false, false, 2, pastesOnClick: false));
        // 读屏激活（连击数 0）只选中；Ctrl / Shift 单击照常多选。
        Assert.AreEqual(ClipClick.Select, ClipOrder.Click(false, false, 0, pastesOnClick: true));
        Assert.AreEqual(ClipClick.Check, ClipOrder.Click(true, false, 1, pastesOnClick: true));
        Assert.AreEqual(ClipClick.Range, ClipOrder.Click(false, true, 1, pastesOnClick: true));
    }

    [TestMethod]
    public void MenuFilterMatchesPinyin()
    {
        Assert.IsTrue(Search.MatchesTitle("收藏", "收"));
        Assert.IsTrue(Search.MatchesTitle("收藏", "sc"));
        Assert.IsTrue(Search.MatchesTitle("收藏", "shoucang"));
        Assert.IsTrue(Search.MatchesTitle("在资源管理器中显示", "zyglq"));
        Assert.IsTrue(Search.MatchesTitle("JSON", "json"));
        Assert.IsFalse(Search.MatchesTitle("复制", "sc"));
        Assert.IsTrue(Search.MatchesTitle("删除", "  "));
    }

    /// <summary>鼠标底下是哪一条：期望值照 mac ListLayout.rowID(atY:)（顶不超过 y 的最后一项，标题和两头外面没有）。</summary>
    [TestMethod]
    public void HoverFindsTheRowUnderThePointer()
    {
        // 标题 0–24，三行 24–64、64–262（透镜）、262–302，标题 302–326，两行 326–366、366–406
        var layout = new ClipListLayout(new long[] { 2, 2, 2, 1, 1 }, lensItem: 1, lensHeight: 198);
        int At(double y, double offset = 0) => layout.ItemAt(y + ClipListLayout.Inset, offset);
        Assert.AreEqual(-1, At(10));
        Assert.AreEqual(0, At(24));
        Assert.AreEqual(0, At(63));
        Assert.AreEqual(1, At(64));
        Assert.AreEqual(1, At(261));
        Assert.AreEqual(2, At(262));
        Assert.AreEqual(-1, At(310));
        Assert.AreEqual(4, At(405));
        Assert.AreEqual(-1, At(406));
        Assert.AreEqual(-1, At(-1));
        // 滚了 300：同一个地方底下换成别的
        Assert.AreEqual(3, At(30, offset: 300));
        Assert.AreEqual(-1, new ClipListLayout(new long[] { 5 }, -1, 0, newSnippetRow: true).ItemAt(ClipListLayout.Inset + 5, 0));
    }

    [TestMethod]
    public void LayoutIsAPrefixSum()
    {
        // 两天：今天 3 条、昨天 2 条；第 1 条（下标 1）展开透镜 198。
        var days = new long[] { 2, 2, 2, 1, 1 };
        var layout = new ClipListLayout(days, lensItem: 1, lensHeight: 198);
        Assert.AreEqual(7, layout.Entries.Count);
        CollectionAssert.AreEqual(new[] { 3, 2 }, layout.SectionCounts.ToArray());
        Assert.AreEqual(24, layout.RowTop(0));
        Assert.AreEqual(64, layout.RowTop(1));
        Assert.AreEqual(64 + 198, layout.RowTop(2));
        Assert.AreEqual(64 + 198 + 40, layout.SectionTops[1]);
        Assert.AreEqual(24 * 2 + 40 * 4 + 198, layout.TotalHeight);
        // 透镜换到别的行，总高不变（窗口不跟着动）。
        Assert.AreEqual(layout.TotalHeight, new ClipListLayout(days, 4, 198).TotalHeight);

        // 片段范围第一行「＋ 新建片段」。
        var snippets = new ClipListLayout(new long[] { 5 }, -1, 0, newSnippetRow: true);
        Assert.AreEqual(ClipListEntryKind.NewSnippet, snippets.Entries[0].Kind);
        Assert.AreEqual(40 + 24, snippets.RowTop(0));
    }

    [TestMethod]
    public void StickyHeaderIsPushedUpByTheNextOne()
    {
        var layout = new ClipListLayout(new long[] { 2, 2, 2, 1, 1 }, -1, 0);
        // 第二组标题在 24 + 3 × 40 = 144。
        Assert.AreEqual(144, layout.SectionTops[1]);
        Assert.AreEqual((-1, 0.0), layout.Sticky(0));
        Assert.AreEqual((0, 50.0), layout.Sticky(50 + ClipListLayout.Inset));
        // 滚到 130：第二组的标题（144）离顶只有 14，把第一组的推上去 10。
        Assert.AreEqual((0, 120.0), layout.Sticky(130 + ClipListLayout.Inset));
        Assert.AreEqual((1, 150.0), layout.Sticky(150 + ClipListLayout.Inset));
    }

    [TestMethod]
    public void WindowAndRevealFollowPrefixSums()
    {
        var days = Enumerable.Repeat(1L, 5000).ToArray();
        var layout = new ClipListLayout(days, 4000, 198);
        var top = layout.RowTop(4000);
        var (first, end) = layout.Window(top, 400);
        Assert.IsTrue(layout.Entries[first].Kind == ClipListEntryKind.Header || layout.Top(first) <= top - 320);
        Assert.IsTrue(end - first < 40, $"只实例化可见区附近的项（{end - first}）");

        // 往下：行底对齐、留出下内缩。
        var down = layout.Reveal(4000, 0, 400)!.Value;
        Assert.AreEqual(top + ClipListLayout.Inset + 198 + ClipListLayout.Inset - 400, down, 1e-9);
        // 往上：行的上面让出吸顶标题 24。
        var up = layout.Reveal(4000, top + 500, 400)!.Value;
        Assert.AreEqual(top + ClipListLayout.Inset - ClipListLayout.HeaderHeight, up, 1e-9);
        // 看得见就不滚；第一条往上滚到顶。
        Assert.IsNull(layout.Reveal(4000, down, 400));
        Assert.AreEqual(0, layout.Reveal(0, 300, 400));
        // 视口比这一行还矮（呼出那一刻还是上次收起时的高度）：第一条不往下滚，别的露出行顶。
        Assert.IsNull(layout.Reveal(0, 0, 131));
        Assert.AreEqual(up, layout.Reveal(4000, 0, 131)!.Value, 1e-9);
        Assert.IsNull(layout.Reveal(4000, up, 131));
    }

    [TestMethod]
    public void AdoptedClipsKeepFileOrderForEqualTimestamps()
    {
        // 照 mac adoptKeepsFileOrderForEqualTimestamps：文件里同一秒的 A、B、C（新→旧），已有一条更新的 X、一条更旧的 Y。
        var items = new List<(long Time, long Id, string Name)> { (2000, 1, "X"), (500, 2, "Y") };
        var file = new[] { ("A", 1000L), ("B", 1000L), ("C", 1000L) };
        var nextId = 3L;
        foreach (var (name, time) in file.Reverse().OrderBy(clip => clip.Item2))
        {
            var id = nextId++;
            items.Insert(ClipOrder.InsertIndex(items, item => item.Time, item => item.Id, time, id), (time, id, name));
        }

        CollectionAssert.AreEqual(new[] { "X", "A", "B", "C", "Y" }, items.Select(item => item.Name).ToArray());
        // 和库里 copied_at DESC, rowid DESC 读回来的一样。
        var fromDatabase = items.OrderByDescending(item => item.Time).ThenByDescending(item => item.Id).Select(item => item.Name);
        CollectionAssert.AreEqual(items.Select(item => item.Name).ToArray(), fromDatabase.ToArray());
    }

    [TestMethod]
    public void UnretainedClipExpiresOnlyPastTheRetentionDays()
    {
        var limits = new RetentionLimits(7, 0);
        var now = 100L * 86_400_000;
        Assert.IsTrue(Retention.IsExpired(now - 8L * 86_400_000, limits, now));
        Assert.IsFalse(Retention.IsExpired(now - 6L * 86_400_000, limits, now));
        Assert.IsFalse(Retention.IsExpired(0, new RetentionLimits(0, 0), now));
        // 备份只留「留下的」：片段没收藏也留（同 mac retainedSQL）。
        StringAssert.Contains(BackupPlan.DroppedStatements(true)[0], "snippet = 1");
    }
}
