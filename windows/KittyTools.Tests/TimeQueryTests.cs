// 启动器算时区和日期（PLAN-v41 R208）：期望值照 mac（KittyToolsTests/TimeQueryTests.swift，第七轮体检 N3），一字不改；
// 认的说法（中英）、换算出来的钟点和日期、「明天」「昨天」、不写年份的日期取以后最近的，和对不上的不出一行（不和计算器、单位换算、
// 普通搜索抢）。现在、本机时区、语言都是注入的。时区用 Windows 的 id（China Standard Time = mac 的 Asia/Shanghai）。
// mac 的 refreshesWhenUsed（↩ / ⌘C 时按那一刻再算）靠 LauncherModel，Windows 的在 WinUI 工程里不搬：它就是 Calculator.ResultFor 再算一遍，
// 「换了现在就换了结果」由 TimeThere 里不同的 now 覆盖。
using System.Globalization;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TimeQueryTests
{
    /// <summary>2026-12-07（星期一）23:30 北京时间：东京已经是 12 月 8 日，伦敦是 12 月 7 日 15:30。</summary>
    private static readonly DateTime Now = new(2026, 12, 7, 15, 30, 0, DateTimeKind.Utc);

    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");

    private CultureInfo? _culture;

    [TestCleanup]
    public void BackToChinese()
    {
        if (_culture is not null)
        {
            CultureInfo.CurrentCulture = _culture;
        }

        L10n.Start(L10n.Chinese, Array.Empty<string>());
    }

    /// <summary>国家 / 地区钉成中国大陆：本机时区 China Standard Time 写「北京」（测试机的区域设置是香港时会写「香港」，见 LocalPlaceByRegion）。</summary>
    private static Calculator.Result? Result(string query, bool english = false) => TimeQuery.Result(query, Now, Zone, english, region: "CN");

    private static void Expect(string[] queries, string display, string note)
    {
        foreach (var query in queries)
        {
            var result = Result(query);
            var got = $"{query} → {result?.Display ?? "null"} | {result?.Note ?? "null"}";
            Assert.AreEqual(display, result?.Display, got);
            Assert.AreEqual(display, result?.Payload, got);
            Assert.AreEqual(note, result?.Note, got);
            Assert.IsFalse(result?.WritesBack ?? true, got);
        }
    }

    // mac: timeThere()
    [TestMethod]
    public void TimeThere()
    {
        Expect(new[] { "东京时间", "东京几点", "东京现在几点" }, "明天 00:30", "东京 · 12月8日 星期二");
        // 右边小字写用户打的那个名字（表里的写法），不换成标准名
        Expect(new[] { "日本时间" }, "明天 00:30", "日本 · 12月8日 星期二");
        Expect(new[] { "time in Tokyo", "Tokyo time", "what time is it in Tokyo?" }, "明天 00:30", "Tokyo · 12月8日 星期二");
        Expect(new[] { "北京时间", "北京时间现在几点" }, "23:30", "北京 · 12月7日 星期一");
        Expect(new[] { "上海时间" }, "23:30", "上海 · 12月7日 星期一");
        Expect(new[] { "UTC 时间", "utc time" }, "15:30", "UTC · 12月7日 星期一");
        // 全角的也认（中文输入法打出来的）
        Expect(new[] { "东京时间？" }, "明天 00:30", "东京 · 12月8日 星期二");
        // 换了现在就换了结果（Enter / 复制时按那一刻再算，LauncherModel.Refreshed）。这一行是 Windows 补的（mac 的 refreshesWhenUsed 不搬）：
        // 原来写 +1 小时 →「明天 01:30」，可那时北京已经是 12 月 8 日 00:30、和东京同一天；改成 +20 分钟（用户 2026-12-12 同意）
        Assert.AreEqual("明天 00:50", TimeQuery.Result("东京时间", Now.AddMinutes(20), Zone, english: false)?.Display);

        // 英文界面：城市写英文，钟点、日期跟着语言（en-US：12:30 AM）。L10n.Start 在系统区域本身是英文时用它（en-GB 的 {0:t} 是 00:30），
        // 这里先钉成 en-US，测完还原
        _culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        L10n.Start(L10n.English, Array.Empty<string>());
        var english = Result("Tokyo time", english: true);
        Assert.IsNotNull(english);
        StringAssert.Contains(english.Display, "12:30");
        StringAssert.StartsWith(english.Display, "Tomorrow");
        Assert.AreEqual("Tokyo · Tuesday, Dec 8", english.Note);

        // 日在月前的英文区域（en-GB）：日期跟区域，同 mac 的 locale（「Tuesday 8 Dec」）
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        L10n.Start(L10n.English, Array.Empty<string>());
        Assert.AreEqual("Tokyo · Tuesday 8 Dec", Result("Tokyo time", english: true)?.Note);
    }

    /// <summary>「东京time」不打空格也认（.NET 的 \b 把汉字算词里的字，mac 的 \b 按 Unicode 词界认得出）。</summary>
    [TestMethod]
    public void TimeWordNextToChinese()
    {
        Expect(new[] { "东京time", "东京 time" }, "明天 00:30", "东京 · 12月8日 星期二");
        Expect(new[] { "北京time" }, "23:30", "北京 · 12月7日 星期一");
    }

    /// <summary>
    /// 本机时区在表里是哪一座先按国家 / 地区换成 IANA 名认：香港的人（China Standard Time + HK）写「香港」、大陆写「北京」（mac 认 Asia/Hong_Kong）；
    /// 表里没有的本机时区写「GMT+3」这种（不跟系统显示语言）。要 ICU 才换得出 IANA 名，Win10 1903 起系统自带。
    /// </summary>
    [TestMethod]
    public void LocalPlaceByRegion()
    {
        Assert.AreEqual("香港 · 12月7日 星期一", TimeQuery.Result("伦敦 3pm", Now, Zone, english: false, region: "HK")?.Note);
        Assert.AreEqual("北京 · 12月7日 星期一", TimeQuery.Result("伦敦 3pm", Now, Zone, english: false, region: "CN")?.Note);
        var nairobi = TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time");
        Assert.AreEqual("GMT+3", TimeQuery.Result("伦敦 3pm", Now, nairobi, english: false, region: "KE")?.Note?.Split(" · ")[0]);
    }

    // mac: conversions()
    [TestMethod]
    public void Conversions()
    {
        Expect(new[] { "伦敦 3pm 是北京几点", "伦敦下午3点 北京", "伦敦 15:00 转北京", "伦敦 下午3点钟 是北京几点" }, "23:00", "北京 · 12月7日 星期一");
        Expect(new[] { "3pm London in Beijing", "3 PM London to Beijing" }, "23:00", "Beijing · 12月7日 星期一");
        // 换过去是那边的第二天
        Expect(new[] { "伦敦下午3点是东京几点" }, "明天 00:00", "东京 · 12月8日 星期二");
        Expect(new[] { "3pm London to Tokyo" }, "明天 00:00", "Tokyo · 12月8日 星期二");
        // 没写目标城市：换成本机时间
        Expect(new[] { "伦敦 3pm", "3pm london", "伦敦 下午3点" }, "23:00", "北京 · 12月7日 星期一");
        Expect(new[] { "纽约 9:30" }, "22:30", "北京 · 12月7日 星期一");
        // 「那边今天」：东京已经是 8 日，东京 3 点半是本机 8 日凌晨
        Expect(new[] { "东京 3点半" }, "02:30", "北京 · 12月8日 星期二");
        Expect(new[] { "东京晚上8点15分是伦敦几点" }, "11:15", "伦敦 · 12月8日 星期二");
        // 换到前一天
        Expect(new[] { "东京 早上8点 是 纽约 几点" }, "昨天 18:00", "纽约 · 12月7日 星期一");
        // 「晚上12点」是半夜、「中午12点」是中午；「3点钟」；结尾的点被去掉了的「9 a.m.」
        Expect(new[] { "伦敦 晚上12点", "伦敦 凌晨12点", "伦敦 0:00" }, "08:00", "北京 · 12月7日 星期一");
        Expect(new[] { "伦敦 中午12点", "伦敦 12pm" }, "20:00", "北京 · 12月7日 星期一");
        Expect(new[] { "伦敦 3点钟" }, "11:00", "北京 · 12月7日 星期一");
        Expect(new[] { "东京 9 a.m.", "东京 9am" }, "08:00", "北京 · 12月8日 星期二");
    }

    // mac: dateOffsets()
    [TestMethod]
    public void DateOffsets()
    {
        Expect(new[] { "今天 + 30 天", "今天+30天", "30 天后", "30天以后", "today + 30 days", "in 30 days", "30 days later" },
            "2027年1月6日 星期三", "日期");
        Expect(new[] { "30 days ago", "今天 - 30 天", "30天前" }, "2026年11月7日 星期六", "日期");
        Expect(new[] { "2 周后", "in 2 weeks", "2个星期后" }, "2026年12月21日 星期一", "日期");
        Expect(new[] { "3个月后", "today + 3 months" }, "2027年3月7日 星期日", "日期");
        Expect(new[] { "1 年后" }, "2027年12月7日 星期二", "日期");
        Assert.IsNull(Result("今天 + 999999 年"));
    }

    // mac: daysUntil()
    [TestMethod]
    public void DaysUntil()
    {
        Expect(new[]
        {
            "2027-01-01 还有几天", "距离 2027-01-01", "距2027/1/1还有多少天", "days until 2027-01-01", "2027年1月1日还有几天",
            "how many days until Jan 1, 2027",
        }, "还有 25 天", "2027年1月1日 星期五");
        Expect(new[] { "距离 2026-12-01", "days since 2026-12-01" }, "已过去 6 天", "2026年12月1日 星期二");
        Expect(new[] { "2026-12-07 还有几天" }, "今天", "2026年12月7日 星期一");
        // 不写年份：今年的已经过了就是明年的
        Expect(new[] { "距离 12月1日" }, "还有 359 天", "2027年12月1日 星期三");
    }

    // mac: weekdays()
    [TestMethod]
    public void Weekdays()
    {
        Expect(new[]
        {
            "12月25日 星期几", "2026-12-25 是星期几", "12月25号周几", "what day is Dec 25", "what day of the week is 25 December 2026",
        }, "星期五", "2026年12月25日");
        // 今天的还是今年；已经过了的取明年
        Expect(new[] { "12月7日 星期几" }, "星期一", "2026年12月7日");
        Expect(new[] { "12月1日星期几" }, "星期三", "2027年12月1日");
        Assert.IsNull(Result("2月30日 星期几"));
        // 不写年份的 2 月 29 日：往后找到下一个闰年
        Expect(new[] { "2月29日 星期几" }, "星期二", "2028年2月29日");
        Assert.IsNull(Result("2027-13-01 是星期几"));
    }

    /// <summary>mac: ignoresOthers()：对不上的不出一行：光有城市、光有钟点、城市名是别的词的一截、多出别的字、普通的搜索和算式。</summary>
    [TestMethod]
    public void IgnoresOthers()
    {
        foreach (var query in new[]
                 {
                     "东京", "时间", "3pm", "东京塔", "东京 北京 时间", "15 伦敦", "伦敦 25:00", "罗马尼亚时间", "chrome time",
                     "times square", "iphone 15", "2024-01-01", "12*3", "10 km to mi", "today", "东京时间表", "距离", "30 天",
                 })
        {
            Assert.IsNull(Result(query), query);
        }
    }

    /// <summary>mac: throughCalculator()：走计算器那一行时同样出得来（不被算式、单位换算、汇率抢走），算式照旧是算式；Tab 不写回。</summary>
    [TestMethod]
    public void ThroughCalculator()
    {
        foreach (var query in new[]
                 {
                     "东京时间", "伦敦 3pm 是北京几点", "3pm London to Tokyo", "今天 + 30 天", "today + 30 days", "in 30 days",
                     "2027-01-01 还有几天", "days until 2027-01-01", "what day is Dec 25",
                 })
        {
            var calculated = Calculator.ResultFor(query, nowUtc: Now, zone: Zone);
            Assert.IsNotNull(calculated, query);
            Assert.AreEqual(TimeQuery.Result(query, Now, Zone)?.Display, calculated.Display, query);
        }

        Assert.AreEqual("36", Calculator.ResultFor("12*3", nowUtc: Now, zone: Zone)?.Display);
        // Tab 不写回：写回去「明天 00:30」这一行就没了；算式照旧写回接着算
        Assert.IsNull(Calculator.ItemFor("东京时间", nowUtc: Now, zone: Zone)?.Completion);
        Assert.AreEqual("36", Calculator.ItemFor("12*3", nowUtc: Now, zone: Zone)?.Completion);
    }

    /// <summary>
    /// 0.6.0 真机反馈查同类问题：同一句、晚 61 秒 / 过了零点再问，计算那一行（启动器每搜一次就问一遍）跟着变，没有按输入记住的。
    /// </summary>
    [TestMethod]
    public void SameQueryLaterIsNew()
    {
        var later = Now.AddSeconds(61);
        Assert.AreEqual("明天 00:30", Calculator.ResultFor("东京时间", nowUtc: Now, zone: Zone)?.Display);
        Assert.AreEqual("明天 00:31", Calculator.ResultFor("东京时间", nowUtc: later, zone: Zone)?.Display);
        Assert.AreEqual("明天 00:31", Calculator.ItemFor("东京时间", nowUtc: later, zone: Zone)?.Payload);
        // 本机过了零点：「今天 + 1 天」「还有几天」跟着换
        var nextDay = Now.AddHours(1);
        Assert.AreNotEqual(Calculator.ResultFor("今天 + 1 天", nowUtc: Now, zone: Zone)?.Display,
            Calculator.ResultFor("今天 + 1 天", nowUtc: nextDay, zone: Zone)?.Display);
        Assert.AreNotEqual(Calculator.ResultFor("2027-01-01 还有几天", nowUtc: Now, zone: Zone)?.Display,
            Calculator.ResultFor("2027-01-01 还有几天", nowUtc: nextDay, zone: Zone)?.Display);
    }
}
