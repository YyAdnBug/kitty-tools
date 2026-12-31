// 一键打码（PLAN-v18 S17；密钥 PLAN-v64）的单测，样本和期望值照 mac RedactionTests（ee303f55、41cd47d1）：一行字里认哪几段（手机号、邮箱、过 Luhn 的卡号、
// 过校验位的身份证号）、不认哪些（订单号、半截号码、紧挨着别的数字）；Windows 的词框怎么并成打码框、框怎么换成打码区域。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RedactionTests
{
    private static List<string> Found(string text)
        => Redaction.Ranges(text, 2026).Select(range => text.Substring(range.Start, range.Length)).ToList();

    [TestMethod]
    public void FindsPhonesEmailsCardsAndIds()
    {
        CollectionAssert.AreEqual(new[] { "138 0013 8000", "13800138000" }, Found("电话 138 0013 8000，备用 13800138000"));
        CollectionAssert.AreEqual(new[] { "+86 139-1234-5678" }, Found("+86 139-1234-5678"));
        CollectionAssert.AreEqual(new[] { "zhang.xm@example.com" }, Found("邮箱 zhang.xm@example.com 联系"));
        CollectionAssert.AreEqual(new[] { "4111 1111 1111 1111" }, Found("卡号 4111 1111 1111 1111"));
        CollectionAssert.AreEqual(new[] { "11010519491231002X" }, Found("身份证 11010519491231002X"));
        CollectionAssert.AreEqual(new[] { "a@b.co", "4111111111111111" }, Found("a@b.co 和 4111111111111111"));
    }

    [TestMethod]
    public void AdjacentNumbersAreBothCovered()
    {
        // mac 评审实测的漏洞：两个按空格分组的手机号挨着，不能连成一串「卡号」吃掉一个、另一个露出半截
        CollectionAssert.AreEqual(new[] { "138 0000 8000", "139 1820 5678" }, Found("138 0000 8000 139 1820 5678"));
        Assert.AreEqual(0, Found("6222 0212 3456 7890 123").Count, "19 位但过不了 Luhn");
        CollectionAssert.AreEqual(new[] { "4111-1111-1111-1111" }, Found("4111-1111-1111-1111"));
    }

    [TestMethod]
    public void LeavesOtherNumbersAlone()
    {
        foreach (var text in new[]
                 {
                     "1731395200123", // 13 位毫秒时间戳
                     "2026111200384756 2026111200384757 2026111200384758", // 2 开头的订单号
                     "100 200 300 400 500",
                     "icon@2x.png AppIcon@3x.png",
                     "110105194913310021", // 13 月
                     "910105194912310021", // 地区码 9 开头
                     "订单号 2026111200384756",
                     "验证码 482913，5 分钟内有效",
                     "12345678901", // 2 开头不是手机号段
                     "9138001380001", // 手机号前面紧挨着数字
                     "1380013800012345", // 16 位、过不了 Luhn，也不拆出手机号
                     "11010519491231002Y",
                     "110105194912310021", // 校验位不对
                     "Q1 ¥1200 +0%",
                 })
        {
            Assert.AreEqual(0, Found(text).Count, text);
        }
    }

    [TestMethod]
    public void Checksums()
    {
        int[] visa = { 4, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        Assert.IsTrue(Redaction.PassesLuhn(visa));
        Assert.IsFalse(Redaction.PassesLuhn(visa[..^1].Append(2).ToArray()));
        Assert.IsFalse(Redaction.PassesLuhn(Array.Empty<int>()));
        Assert.IsTrue(Redaction.IsIDNumber("11010519491231002x", 2026));
        Assert.IsFalse(Redaction.IsIDNumber("110105202712310020", 2026), "出生年在今年之后");
        Assert.IsTrue(Redaction.IsCardNumber(visa));
        Assert.IsFalse(Redaction.IsCardNumber(new[] { 1, 7, 3, 1, 3, 9, 5, 2, 0, 0, 1, 2, 3, 4, 5, 6 }), "1 开头");
        Assert.IsFalse(Redaction.IsIDNumber("1101051949123100", 2026));
    }

    // —— 密钥（期望值照 mac findsSecrets / leavesOtherWordsAlone / findsSecretsAcrossRows；样本都是随手编的假密钥）

    [TestMethod]
    [DataRow("OPENAI_API_KEY=sk-proj-YhEU2tmwDmtauGoUADeT", "sk-proj-YhEU2tmwDmtauGoUADeT")]
    [DataRow("用 sk-ant-api03-oGSAD9MATwjCeyøqWLCvq。", "sk-ant-api03-oGSAD9MATwjCeyøqWLCvq")]
    [DataRow("ghp_3nfqQPzL13Zo0hCFtV1KDSz", "ghp_3nfqQPzL13Zo0hCFtV1KDSz")]
    [DataRow("id AKIA2M63B3BFCY7S6IL ok", "AKIA2M63B3BFCY7S6IL")] // 少认了一个字
    [DataRow("xoxb-422743015355-MYkDQh0JBfjr", "xoxb-422743015355-MYkDQh0JBfjr")]
    [DataRow("Authorization: Bearer 61XXDR08vYtFOYtiN3y1gpuc", "61XXDR08vYtFOYtiN3y1gpuc")]
    [DataRow("AWS_SECRET_ACCESS_KEY=at6BpvB1KID0u7Xzcns/wAQQ1KR4ZTcDz13Zv501", "at6BpvB1KID0u7Xzcns/wAQQ1KR4ZTcDz13Zv501")]
    [DataRow("\"client_secret\": \"9PFvoXCjBYZ70HMiIDRMZXjP\",", "9PFvoXCjBYZ70HMiIDRMZXjP")]
    [DataRow("ZHIPU_API_KEY=12360bf3447329fdfd84fa2a.8DNE2Vnu23Ff", "12360bf3447329fdfd84fa2a.8DNE2Vnu23Ff")]
    public void FindsSecrets(string text, string secret) => CollectionAssert.AreEqual(new[] { secret }, Found(text));

    [TestMethod]
    public void LeavesOtherWordsAlone()
    {
        foreach (var text in new[]
                 {
                     "PORT=8080", "LOG_LEVEL=debug", "sk-organizer-product-description-long", "task-2024-roadmap-planning-document-v2",
                     "Bearer authentication-is-required-here", "max_tokens: 1024", "API key 2026-12-30",
                     "commit 8ee7b0b2f4a8ddf6e1f227d343ffba99", "Your access token expires in 30 days", "api_key: YOUR_API_KEY_GOES_HERE",
                 })
        {
            Assert.AreEqual(0, Found(text).Count, text);
        }
    }

    /// <summary>一行一行的样本：左边界、第几行；行高 20、行距 30、一个字宽 10（同 mac 的样本）。每行找到的几段用「|」连，行之间换行。</summary>
    private static string Rows(params (string Text, double X, int Line)[] rows)
    {
        var found = Redaction.Matches(rows.Select(row => new Redaction.Row(row.Text, new RectD(row.X, row.Line * 30, row.Text.Length * 10, 20))).ToList(), 2026);
        return string.Join("\n", found.Select((ranges, index) => string.Join("|", ranges.Select(range => rows[index].Text.Substring(range.Start, range.Length)))));
    }

    [TestMethod]
    public void FindsSecretsAcrossRows()
    {
        // 折行的后半截
        Assert.AreEqual(
            "\nsk-proj-NmauD1P8KB5HA8pbC117U1\nfQ34iexbImMFqWFn3NqnKH4ceHqTJDxVThkCzLngq3wW3\nGdGWoFkV\n\n",
            Rows(
                ("$ cat .env", 0, 0), ("OPENAI_API_KEY=sk-proj-NmauD1P8KB5HA8pbC117U1", 0, 1),
                ("fQ34iexbImMFqWFn3NqnKH4ceHqTJDxVThkCzLngq3wW3", 0, 2), ("GdGWoFkV", 0, 3), ("PORT=8080", 0, 4), ("README.md package.json", 0, 5)));
        // 下一行比这行宽：不是折下来的
        Assert.AreEqual(
            "ghp_3nfqQPzL13Zo0hCFtV1KDSz\n",
            Rows(("ghp_3nfqQPzL13Zo0hCFtV1KDSz", 0, 0), ("v0.12.1-beta 已经发布，下面这些是这一版改过的地方", 0, 1)));
        // 私钥块
        Assert.AreEqual(
            "\n11W74T2yNyLzEBB3hHEJF00C+xMS4AwpxRsMoM80у+Ue1\nCF1Lg+wvkj51bZcOJWFt=\n\n",
            Rows(
                ("-----BEGIN RSA PRIVATE KEY--", 0, 0), ("11W74T2yNyLzEBB3hHEJF00C+xMS4AwpxRsMoM80у+Ue1", 0, 1),
                ("CF1Lg+wvkj51bZcOJWFt=", 0, 2), ("-----END RSA PRIVATE KEY----", 0, 3), ("done", 0, 4)));
        // 标签和值分成左右两块
        Assert.AreEqual(
            "\n\nc61d5b815173a47615da2cc9e60c636b\n",
            Rows(("API Ke", 0, 0), ("Model", 0, 1), ("c61d5b815173a47615da2cc9e60c636b", 200, 0), ("gpt-5-2026-preview-build", 200, 1)));
    }

    [TestMethod]
    public void SplitSecretsAreCoveredWhole()
    {
        // Windows 识字把一串密钥拆成挨得很近的几个词（标点处最常见）：照样认成一串，几个词的框并成一块；前面的标签不盖
        static OcrWord Word(string text, double x) => new(text, new RectD(x, 10, text.Length * 8, 16));
        var line = new OcrLine("key: sk- proj-NmauD7P8KB5 HA8pbW", new RectD(0, 10, 300, 16), new[]
        {
            Word("key:", 0), Word("sk-", 40), Word("proj-NmauD7P8KB5", 65), Word("HA8pbW", 194),
        });
        var boxes = Redaction.Boxes(new[] { line }, 2026);
        Assert.AreEqual(1, boxes.Count);
        Assert.AreEqual(RectD.FromLtrb(40, 10, 242, 26), boxes[0]);
    }

    [TestMethod]
    public void WordsCoveredByARangeBecomeOneBox()
    {
        // Windows 识字：中文一个字一个词。「电话 138 0013 8000」→ 盖住后三个词并起来；订单号那行不盖；没有词框的行整行盖。
        static OcrWord Word(string text, double x) => new(text, new RectD(x, 10, text.Length * 8, 16));
        var phone = new OcrLine("电话1380013 8000", new RectD(0, 10, 200, 16), new[]
        {
            Word("电", 0), Word("话", 16), Word("138", 40), Word("0013", 72), Word("8000", 112),
        });
        var order = new OcrLine("订单号2026111200384756", new RectD(0, 40, 200, 16), new[] { Word("订", 0), Word("2026111200384756", 40) });
        var bare = new OcrLine("kitty@example.com", new RectD(0, 70, 150, 16));
        var boxes = Redaction.Boxes(new[] { phone, order, bare }, 2026);
        Assert.AreEqual(2, boxes.Count);
        Assert.AreEqual(RectD.FromLtrb(40, 10, 144, 26), boxes[0]);
        Assert.AreEqual(bare.Box, boxes[1]);
    }

    [TestMethod]
    public void BoxesBecomeAreas()
    {
        // 照 mac boxesBecomeAreas：四周放 pad、夹回区域；伸出区域的夹回来；太小的不要；已经被盖住的不叠第二层
        var area = new RectD(100, 200, 400, 100);
        var boxes = new[]
        {
            new RectD(140, 240, 100, 20),
            new RectD(460, 280, 80, 40), // 伸出区域
            new RectD(300, 250, 0.4, 0.4), // 太小
        };
        var areas = Redaction.Areas(boxes, area, Array.Empty<RectD>(), 3, 2);
        Assert.AreEqual(2, areas.Count);
        Assert.AreEqual(new RectD(137, 237, 106, 26), areas[0]);
        Assert.AreEqual(500, areas[1].Right);
        Assert.AreEqual(300, areas[1].Bottom);
        Assert.AreEqual(0, Redaction.Areas(boxes, area, areas, 3, 2).Count);
    }

    [TestMethod]
    public void SkewedOcrBoxesAreTurnedBack()
    {
        // PLAN-v20 A1 实测：1200 × 4000 的一条判成顺时针斜 1.3°，「138」报在 (85, 331)，实际在 (123, 320)。
        var straight = OcrScale.Unrotate(new RectD(85, 331, 46, 30), 1.3, 600, 2000);
        Assert.AreEqual(123, straight.X, 2);
        Assert.AreEqual(320, straight.Y, 2);
        Assert.IsTrue(straight.Width >= 46 && straight.Height >= 30, "外接矩形只会比原来大");
        Assert.AreEqual(new RectD(10, 20, 30, 40), OcrScale.Unrotate(new RectD(10, 20, 30, 40), 0, 600, 2000), "没斜就原样");
    }
}
