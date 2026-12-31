// PLAN-v8 第 1 批：截图历史的清理规则、标注 JSON 往返、缩略图尺寸、按天分组的标题；PLAN-v15：临时文件夹清哪些；
// PLAN-v42 R216：搜图里的字、卡片底下的摘录（期望值照 mac ShotHistoryTests.searchesTextInImages）；复查 A23：按字素切。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShotHistoryTests
{
    private const long Day = 86_400_000L;

    [TestMethod]
    public void StaleDropsExpiredAndOverBudgetButKeepsNewest()
    {
        var now = 100 * Day;
        var items = new[]
        {
            new ShotStaleItem("old", now - 31 * Day, 10),
            new ShotStaleItem("a", now - 1 * Day, 600),
            new ShotStaleItem("newest", now, 600),
            new ShotStaleItem("b", now - 2 * Day, 600),
        };

        // 30 天：old 过期；1000 字节：newest 留着（最新那条不按总量删），a 累计 1200 超了，b 也超了。
        CollectionAssert.AreEquivalent(
            new[] { "old", "a", "b" }, ShotHistoryRules.Stale(items, now, 30, 1000));
        // 不限天数、不限总量：一条都不删。
        Assert.AreEqual(0, ShotHistoryRules.Stale(items, now, 0, 0).Count);
        // 上限比一张图还小：最新那条照样留着。
        CollectionAssert.AreEquivalent(
            new[] { "a", "b", "old" }, ShotHistoryRules.Stale(items, now, 0, 1));
    }

    // PLAN-v15：临时文件夹里一天以前的才删；钟往回调过、时间比现在还晚的不删（留给启动时清）。
    [TestMethod]
    public void StaleTempKeepsTheLastDay()
    {
        var now = new DateTime(2026, 11, 6, 12, 0, 0, DateTimeKind.Utc);
        var entries = new[]
        {
            (@"C:\t\old", now.AddHours(-25)),
            (@"C:\t\recent", now.AddHours(-23)),
            (@"C:\t\future", now.AddHours(1)),
        };
        CollectionAssert.AreEqual(new[] { @"C:\t\old" }, ShotHistoryRules.StaleTemp(entries, now));
    }

    // PLAN-v65（期望值照 mac orphanFilesAreRemoved）：没有记录的图清掉；有记录的、刚写的、别的名字的不动。成品图（-c）是 Windows 独有的
    [TestMethod]
    public void OrphansAreOnlyOldFilesWithoutARecord()
    {
        const string kept = "0B0E2F5C-6C0C-4C6E-8A57-0A9E0C8D1F11";
        const string lost = "7D1C6E0A-2F3B-4B0E-9C55-5B7F2A6E3C22";
        const string fresh = "C2A9D4E7-8E1F-4D2A-B6B3-1F0C9D8E7A33";
        var started = new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc);
        var old = started.AddHours(-1);
        var files = new[]
        {
            (kept + ".png", old), (kept + "-t.png", old), (kept + "-c.png", old),
            (lost + ".png", old), (lost + "-t.png", old), (lost + "-c.png", old),
            (fresh + ".png", started.AddSeconds(1)), ("笔记.png", old), (lost + ".txt", old), (lost + "-x.png", old),
            (kept + "-c.png.new", old), ("笔记.png.new", old),
        };
        // 库里的编号大小写不一样也算有记录
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { kept.ToLowerInvariant() };
        CollectionAssert.AreEqual(
            new[] { lost + ".png", lost + "-t.png", lost + "-c.png", kept + "-c.png.new" },
            ShotHistoryRules.Orphans(files, known, DateTime.MinValue, started));
        // 库是空的那一次留的记号之前的：不认得是谁的，一张不动
        Assert.AreEqual(0, ShotHistoryRules.Orphans(files, known, old, started).Count);
    }

    [TestMethod]
    public void StyleExtrasRoundTripAndOldJsonStillReads()
    {
        // PLAN-v18 S15 S18 S19：字号、序号直径、取的颜色是可选字段；旧格式的样式串（PLAN-v16 时存的，没有这三个键）照读、照原来三档
        const string old = "[{\"tool\":\"text\",\"rect\":[10,10,80,20],\"points\":[],\"text\":\"旧的字\",\"color\":\"#FFFF3B30\",\"width\":4,\"palette\":1,\"weight\":2}]";
        var decoded = ShotHistoryRules.DecodeAnnotations(old);
        Assert.AreEqual(1, decoded.Count);
        Assert.IsNull(decoded[0].TextSize);
        var restored = ShotHistoryRules.FromData(decoded[0], 0, 0)!;
        Assert.AreEqual(new AnnotationStyle(1, 2, 0), restored.Style);
        Assert.AreEqual(28, restored.Style.FontSize);

        var text = new Annotation { Kind = AnnotationKind.Text, Text = "大字", Rect = new RectD(5, 5, 60, 30), Style = AnnotationStyle.Default with { TextSize = 56, Custom = 0x336699 } };
        var counter = new Annotation { Kind = AnnotationKind.Counter, From = new PointD(40, 40), Number = 7, Style = AnnotationStyle.Default with { Diameter = 90 } };
        var json = ShotHistoryRules.EncodeAnnotations(new[] { ShotHistoryRules.ToData(text, 0, 0), ShotHistoryRules.ToData(counter, 0, 0) })!;
        StringAssert.Contains(json, "\"textSize\":56");
        StringAssert.Contains(json, "\"diameter\":90");
        var back = ShotHistoryRules.DecodeAnnotations(json).Select(data => ShotHistoryRules.FromData(data, 0, 0)!).ToList();
        Assert.AreEqual(text.Style, back[0].Style);
        Assert.AreEqual(counter.Style, back[1].Style);
        Assert.AreEqual(7, back[1].Number);
    }

    [TestMethod]
    public void AnnotationsRoundTrip()
    {
        var annotations = new List<ShotAnnotationData>
        {
            new("rectangle", new RectD(1.5, 2, 30, 40), Array.Empty<PointD>(), string.Empty, 0xFFFF2D55, 3),
            new("pen", new RectD(0, 0, 0, 0), new[] { new PointD(1, 2), new PointD(3.25, 4) }, string.Empty, 0x80112233, 5),
            new("text", new RectD(10, 10, 100, 20), Array.Empty<PointD>(), "你好 \"<&>\"", 0xFF000000, 2),
        };

        var json = ShotHistoryRules.EncodeAnnotations(annotations);
        Assert.IsNotNull(json);
        StringAssert.Contains(json, "\"tool\":\"rectangle\"");
        StringAssert.Contains(json, "\"color\":\"#80112233\"");
        var decoded = ShotHistoryRules.DecodeAnnotations(json);
        Assert.AreEqual(3, decoded.Count);
        for (var index = 0; index < annotations.Count; index++)
        {
            Assert.AreEqual(annotations[index].Tool, decoded[index].Tool);
            Assert.AreEqual(annotations[index].Rect, decoded[index].Rect);
            CollectionAssert.AreEqual(annotations[index].Points.ToList(), decoded[index].Points.ToList());
            Assert.AreEqual(annotations[index].Text, decoded[index].Text);
            Assert.AreEqual(annotations[index].Argb, decoded[index].Argb);
            Assert.AreEqual(annotations[index].Width, decoded[index].Width);
        }

        Assert.IsNull(ShotHistoryRules.EncodeAnnotations(new List<ShotAnnotationData>()));
        Assert.AreEqual(0, ShotHistoryRules.DecodeAnnotations(null).Count);
        Assert.AreEqual(0, ShotHistoryRules.DecodeAnnotations("不是 JSON").Count);
        // 坏一条不连累别的。
        Assert.AreEqual(1, ShotHistoryRules.DecodeAnnotations(
            "[{\"tool\":\"arrow\"},{\"tool\":\"arrow\",\"rect\":[0,0,1,1]}]").Count);
    }

    [TestMethod]
    public void KindsAndTitles()
    {
        foreach (var kind in Enum.GetValues<ShotKind>())
        {
            Assert.AreEqual(kind, ShotHistoryRules.Parse(ShotHistoryRules.StorageName(kind)));
        }

        Assert.IsNull(ShotHistoryRules.Parse("nope"));
        Assert.IsTrue(ShotHistoryRules.IsRecording(ShotKind.Gif));
        Assert.IsFalse(ShotHistoryRules.IsRecording(ShotKind.Scroll));
    }

    [TestMethod]
    public void ThumbnailSizeAndDayTitle()
    {
        Assert.AreEqual((480, 270), ShotHistoryRules.ThumbnailSize(1920, 1080));
        Assert.AreEqual((24, 480), ShotHistoryRules.ThumbnailSize(1000, 20000));
        Assert.AreEqual((300, 200), ShotHistoryRules.ThumbnailSize(300, 200));

        var today = new DateTime(2026, 10, 26, 23, 0, 0);
        Assert.AreEqual("今天", ShotHistoryRules.DayTitle(new DateTime(2026, 10, 26, 1, 0, 0), today));
        Assert.AreEqual("昨天", ShotHistoryRules.DayTitle(new DateTime(2026, 10, 25, 23, 59, 0), today));
        Assert.AreEqual("10/24", ShotHistoryRules.DayTitle(new DateTime(2026, 10, 24), today));
        Assert.AreEqual("2025/12/31", ShotHistoryRules.DayTitle(new DateTime(2025, 12, 31), today));
        // 英文区域是日在月前的（en-GB）
        Assert.AreEqual("{0:d/M/yyyy}", L10n.DayFirstDates("{0:M/d/yyyy}"));
    }

    // PLAN-v42 R216（期望值照 mac searchesTextInImages）：不分大小写、全半角；按空白切词，每个词都要命中、可以落在不同的地方；
    // 只命中来源的不露摘录，命中字的露从命中处前面几个字起的一段，拉丁文字从词首开始。
    [TestMethod]
    public void SearchesTextInImages()
    {
        const string text = "Order summary\nInvoice No. 2026-118\n合计 ¥128";
        var items = new (string Name, string Fields, byte[]? Text)[]
        {
            ("invoice", "截图 Safari", Search.FoldBytes(text)),
            ("empty", "长截图 Chrome", Search.FoldBytes(string.Empty)),
            ("video", "录屏 Invoice Maker", null),
        };
        string[] Shown(string query) => items
            .Where(item => ShotHistoryRules.Matches(item.Fields, item.Text, query))
            .Select(item => item.Name).ToArray();

        CollectionAssert.AreEqual(new[] { "invoice", "video" }, Shown("invoice"));
        CollectionAssert.AreEqual(new[] { "invoice" }, Shown("ＩＮＶＯＩＣＥ"));
        CollectionAssert.AreEqual(new[] { "invoice" }, Shown("合计"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Shown("nothing"));
        CollectionAssert.AreEqual(new[] { "invoice" }, Shown("summary invoice"));
        CollectionAssert.AreEqual(new[] { "invoice" }, Shown("safari 合计"));
        CollectionAssert.AreEqual(new[] { "video" }, Shown("invoice maker"));
        CollectionAssert.AreEqual(Array.Empty<string>(), Shown("invoice nothing"));
        CollectionAssert.AreEqual(new[] { "invoice", "empty", "video" }, Shown("  "));

        Assert.AreEqual("…summary Invoice No. 2026-118 合计 ¥128", ShotHistoryRules.TextExcerpt(text, "invoice"));
        Assert.AreEqual("…2026-118 合计 ¥128", ShotHistoryRules.TextExcerpt(text, "safari 合计"));
        Assert.AreEqual("…summary Invoice No. 2026-118 合计 ¥128", ShotHistoryRules.TextExcerpt(text, "合计 invoice"));
        Assert.AreEqual("…invoice", ShotHistoryRules.TextExcerpt("Supercalifragilisticexpialidocious invoice", "invoice"));
        Assert.AreEqual(text.Replace("\n", " "), ShotHistoryRules.TextExcerpt(text, "order"));
        Assert.IsNull(ShotHistoryRules.TextExcerpt(text, "safari"));
        Assert.IsNull(ShotHistoryRules.TextExcerpt(text, "  "));
        Assert.IsNull(ShotHistoryRules.TextExcerpt(null, "invoice"));
    }

    // PLAN-v42 R216：录制的不识；存之前去掉 NUL、截到上限
    [TestMethod]
    public void StoredTextIsCleanAndCapped()
    {
        Assert.IsTrue(ShotHistoryRules.ReadsText(ShotKind.Shot));
        Assert.IsTrue(ShotHistoryRules.ReadsText(ShotKind.Scroll));
        Assert.IsFalse(ShotHistoryRules.ReadsText(ShotKind.Video));
        Assert.IsFalse(ShotHistoryRules.ReadsText(ShotKind.Gif));
        Assert.AreEqual("ab", ShotHistoryRules.StoredText(" a\0b \n"));
        Assert.AreEqual(string.Empty, ShotHistoryRules.StoredText(null));
        Assert.AreEqual(ShotHistoryRules.MaxTextCharacters, ShotHistoryRules.StoredText(new string('x', 5000)).Length);
    }

    // PLAN-v42 复查 A23：上限和摘录的起止按字素算（同 mac 的 Character），emoji 不切成半个
    [TestMethod]
    public void TextCutsWholeCharacters()
    {
        var head = new string('a', ShotHistoryRules.MaxTextCharacters - 1);
        Assert.AreEqual(head + "😀", ShotHistoryRules.StoredText(head + "😀b"));
        Assert.AreEqual("…😀😀😀😀😀😀发票", ShotHistoryRules.TextExcerpt("a😀😀😀😀😀😀😀发票", "发票"));
        Assert.AreEqual("😀发票", ShotHistoryRules.TextExcerpt("😀发票", "发票"));
    }
}
