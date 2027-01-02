// PLAN-v12 第 5 批：提醒的纯逻辑（照 mac ReminderTests.swift 的口径）。时区固定 UTC+8，「现在」是 2026-11-05（周四）10:00。
// 同步的那一行和 mac 一字不差：Golden 里的几行是在 Mac 上用 mac 的 Reminder 结构 + SyncRecords.encoder（sortedKeys、withoutEscapingSlashes）
// 真编出来的（2026-11-05）。
// 一句话建提醒在 mac 0.10.0–0.10.5 新加的（英文、英文的哪天几点、重复的草稿）逐条照搬 mac 的 phraseEnglish / phraseEnglishMoments /
// phraseRepeating，「现在」也照 mac 用 2026-11-02（周一）10:00（At）。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Core.Sync;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ReminderTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("UTC+8", TimeSpan.FromHours(8), "UTC+8", "UTC+8");

    /// <summary>当地 2026-11-05 10:00（周四）。</summary>
    private static readonly DateTime Now = Local(2026, 11, 5, 10, 0);

    private static DateTime Local(int year, int month, int day, int hour, int minute)
        => new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc).AddHours(-8);

    /// <summary>mac ReminderTests.at(day, hour, minute, month:, year:)：从 mac 搬来的一句话测试用它，「现在」同 mac 是 2026-11-02（周一）10:00。</summary>
    private static DateTime At(int day, int hour, int minute = 0, int month = 11, int year = 2026) => Local(year, month, day, hour, minute);

    private static readonly string[] Golden =
    {
        "{\"alert\":\"light\",\"chime\":\"Glass\",\"duringFocus\":false,\"fullSeconds\":0,\"id\":\"water\",\"isOn\":false,\"nagMinutes\":0,\"schedule\":{\"date\":-63114076800,\"day\":1,\"days\":[2,3,4,5,6],\"every\":60,\"kind\":\"interval\",\"time\":540,\"until\":1080},\"sound\":\"chime\",\"statusID\":\"\",\"symbol\":\"hot-beverage\",\"title\":\"喝水\"}",
        "{\"alert\":\"full\",\"chime\":\"Glass\",\"detail\":\"看看 6 米外的地方，20 秒\",\"duringFocus\":false,\"fullSeconds\":20,\"id\":\"eyes\",\"isOn\":false,\"nagMinutes\":0,\"schedule\":{\"date\":-63114076800,\"day\":1,\"days\":[1,2,3,4,5,6,7],\"every\":20,\"kind\":\"interval\",\"time\":0,\"until\":1440},\"sound\":\"chime\",\"statusID\":\"\",\"symbol\":\"sleeping-face\",\"title\":\"休息眼睛\"}",
        "{\"alert\":\"glow\",\"chime\":\"Glass\",\"duringFocus\":false,\"fullSeconds\":0,\"id\":\"walk\",\"isOn\":false,\"nagMinutes\":0,\"schedule\":{\"date\":-63114076800,\"day\":1,\"days\":[2,3,4,5,6],\"every\":45,\"kind\":\"interval\",\"time\":540,\"until\":1080},\"sound\":\"chime\",\"statusID\":\"\",\"symbol\":\"waving-hand\",\"title\":\"起来走走\"}",
        "{\"alert\":\"status\",\"chime\":\"Ping\",\"detail\":\"第二行\\n带换行\",\"duringFocus\":false,\"fullSeconds\":60,\"id\":\"A1B2\",\"isOn\":true,\"nagMinutes\":10,\"schedule\":{\"date\":815545273.628506,\"day\":1,\"days\":[1,2,3,4,5,6,7],\"every\":60,\"kind\":\"once\",\"time\":540,\"until\":1080},\"sound\":\"speak\",\"statusID\":\"busy\",\"symbol\":\"rocket\",\"title\":\"交周报 \\\"Q4\\\" / 汇总\"}",
        "{\"alert\":\"light\",\"chime\":\"Glass\",\"duringFocus\":false,\"fullSeconds\":0,\"id\":\"M1\",\"isOn\":true,\"nagMinutes\":0,\"schedule\":{\"date\":-63114076800,\"day\":31,\"days\":[1,2,3,4,5,6,7],\"every\":60,\"kind\":\"monthly\",\"time\":1050,\"until\":1080},\"sound\":\"chime\",\"statusID\":\"\",\"symbol\":\"\",\"title\":\"月报\"}",
        "{\"alert\":\"light\",\"chime\":\"Glass\",\"duringFocus\":false,\"fullSeconds\":0,\"id\":\"W1\",\"isOn\":true,\"nagMinutes\":0,\"schedule\":{\"date\":-63114076800,\"day\":1,\"days\":[2,4,6],\"every\":60,\"kind\":\"weekly\",\"time\":600,\"until\":1080},\"sound\":\"chime\",\"statusID\":\"\",\"symbol\":\"\",\"title\":\"周会\"}",
    };

    private static List<Reminder> GoldenCases()
    {
        var cases = Reminders.Examples().ToList();
        cases.Add(new Reminder
        {
            Id = "A1B2", Title = "交周报 \"Q4\" / 汇总", Detail = "第二行\n带换行", Symbol = "rocket", IsOn = true,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = 815545273.628506 },
            Alert = Reminder.Status, StatusID = "busy", FullSeconds = 60, Sound = Reminder.SoundSpeak, Chime = "Ping", NagMinutes = 10,
        });
        cases.Add(new Reminder { Id = "M1", Title = "月报", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Monthly, Time = 17 * 60 + 30, Day = 31 } });
        cases.Add(new Reminder { Id = "W1", Title = "周会", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Time = 600, Days = new() { 2, 4, 6 } } });
        return cases;
    }

    [TestMethod]
    public void Canonical_MatchesMacByteForByte()
    {
        var cases = GoldenCases();
        for (var index = 0; index < cases.Count; index++)
        {
            Assert.AreEqual(Golden[index], Reminders.Canonical(cases[index]), cases[index].Id);
            var decoded = ReminderSync.Decode(Golden[index]);
            Assert.IsNotNull(decoded, cases[index].Id);
            Assert.IsTrue(decoded.SameAs(cases[index]));
        }

        Assert.AreEqual(
            "{\"date\":815545273.628506,\"day\":1,\"days\":[1,2,3,4,5,6,7],\"every\":60,\"kind\":\"once\",\"time\":540,\"until\":1080}",
            Reminders.CanonicalSchedule(cases[3].Schedule));
        Assert.AreEqual("交周报 \"Q4\" / 汇总\n" + Reminders.CanonicalSchedule(cases[3].Schedule), ReminderSync.JoinKey(Golden[3]));
    }

    [TestMethod]
    public void Sync_DecodeExactAndPlan()
    {
        // 不认识的方式、种类、多了个键、键序不对：编回去不一样 = 更新的版本写的，不落。
        Assert.IsNull(ReminderSync.Decode(Golden[0].Replace("\"light\"", "\"popup\"")));
        Assert.IsNull(ReminderSync.Decode(Golden[0].Replace("\"interval\"", "\"yearly\"")));
        Assert.IsNull(ReminderSync.Decode(Golden[0].Replace("{\"alert\"", "{\"zzz\":1,\"alert\"")));
        Assert.IsNull(ReminderSync.Decode("{\"id\":\"x\",\"title\":\"t\"}"));

        var values = ReminderSync.Values(GoldenCases());
        Assert.AreEqual(Golden[4], values["M1"]);
        Assert.AreEqual("[\"water\",\"eyes\",\"walk\",\"A1B2\",\"M1\",\"W1\"]", values[SyncEngine.OrderID]);
        Assert.AreEqual(1, ReminderSync.Values(null).Count, "没存过列表：交出去只有空的顺序");

        var changes = new Dictionary<string, string?>
        {
            ["water"] = null,
            ["W1"] = Golden[5].Replace("周会", "周例会"),
            [SyncEngine.OrderID] = "[\"W1\",\"eyes\",\"walk\"]",
        };
        var planned = ReminderSync.Plan(changes, Reminders.Examples().Append(GoldenCases()[5]).ToList(), out var failure);
        Assert.IsNull(failure);
        CollectionAssert.AreEqual(new[] { "W1", "eyes", "walk" }, planned!.Select(reminder => reminder.Id).ToList());
        Assert.AreEqual("周例会", planned![0].Title);
        Assert.IsNull(ReminderSync.Plan(new Dictionary<string, string?> { ["x"] = "{" }, null, out failure));
        Assert.IsNotNull(failure);
    }

    [TestMethod]
    public void Sanitized_AndLoad()
    {
        var list = Reminders.Sanitized(new Reminder?[]
        {
            new() { Id = "a", Title = " 多行\n标题 ", Symbol = "nope", Alert = "popup", Sound = "beep", FullSeconds = 7, NagMinutes = 121, Chime = "../Nope",
                Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 2000, Until = 10, Days = new() { 9, 3, 3 }, Day = 40, Every = 1 } },
            new() { Id = "a", Title = "重复" },
            new() { Id = "", Title = "没 id" },
            null,
        });
        Assert.AreEqual(1, list.Count);
        var reminder = list[0];
        Assert.AreEqual("多行 标题", reminder.Title);
        Assert.AreEqual(string.Empty, reminder.Symbol);
        Assert.AreEqual(Reminder.Light, reminder.Alert);
        Assert.AreEqual(Reminder.SoundChime, reminder.Sound);
        Assert.AreEqual(0, reminder.FullSeconds);
        Assert.AreEqual(0, reminder.NagMinutes);
        Assert.AreEqual(Reminders.DefaultChime, reminder.Chime);
        Assert.AreEqual(1439, reminder.Schedule.Time);
        Assert.AreEqual(10, reminder.Schedule.Until, "间隔类的结束早于开始是跨过半夜，留着（mac 0.10.1 U10）");
        var weekly = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Time = 20 * 60, Until = 10 }.Sanitized();
        Assert.AreEqual(1440, weekly.Until, "别的种类没有时段：结束早于开始照旧收拾成到半夜");
        Assert.AreEqual(1440, new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 600, Until = 0 }.Sanitized().Until, "0 不算跨半夜");
        CollectionAssert.AreEqual(new[] { 3 }, reminder.Schedule.Days);
        Assert.AreEqual(31, reminder.Schedule.Day);
        Assert.AreEqual(5, reminder.Schedule.Every);

        Assert.AreEqual(3, Reminders.Load(null).Count, "没存过是示例");
        Assert.AreEqual(0, Reminders.Load(new List<Reminder>()).Count, "存过空的就是空的");
        Assert.IsTrue(Reminders.IsPristine(Reminders.Examples()[0].Copy()));
        var on = Reminders.Examples()[0].Copy();
        on.IsOn = true;
        Assert.IsTrue(Reminders.IsPristine(on), "开没开不算");
        on.Title = "多喝水";
        Assert.IsFalse(Reminders.IsPristine(on));
    }

    /// <summary>
    /// mac 能存、这一版用不上的值都留着（审查方 2026-11-05，照 mac ReminderTests.chimeIDs / StatusScreenTests.customEmojiSymbols）：
    /// 收拾掉的话同步下一轮当本机改动传回去，把 mac 上选的声音、催促、表情抹掉。
    /// </summary>
    [TestMethod]
    public void Sanitized_KeepsWhatMacCanStore()
    {
        Assert.IsTrue(Reminders.IsValidChime("Glass") && Reminders.IsValidChime("我的铃声"));
        Assert.IsTrue(Reminders.IsValidChime("file:下课铃.mp3") && Reminders.IsValidChime("file:a.M4A"));
        foreach (var bad in new[]
                 {
                     "", "../x", "a/b", ".hidden", "file:", "file:../x.mp3", "file:x.exe", "file:.x.mp3", "file:a/b.mp3", "file:x", "a:b",
                     new string('长', 101),
                 })
        {
            Assert.IsFalse(Reminders.IsValidChime(bad), bad);
        }

        CollectionAssert.AreEqual(new[] { 0, 1, 5, 10, 15, 30, 60 }, Reminders.NagChoices);
        foreach (var (minutes, kept) in new[] { (7, 7), (120, 120), (121, 0), (-1, 0) })
        {
            var nag = new Reminder { Id = "n", Title = "催", NagMinutes = minutes };
            Assert.AreEqual(kept, Reminders.Sanitized(new[] { nag })[0].NagMinutes, minutes.ToString());
        }

        foreach (var emoji in new[] { "🍵", "👩‍💻", "🇨🇳", "❤️", "1️⃣", "👍🏽", char.ConvertFromUtf32(0x1FAFE) })
        {
            Assert.IsTrue(StatusEmojiCatalog.IsCustom(emoji), emoji);
        }

        foreach (var text in new[] { "1", "©", "a", "🍵🍵", "zzz", "eyes", "", "🍵 ", char.ConvertFromUtf32(0x10FFF0) })
        {
            Assert.IsFalse(StatusEmojiCatalog.IsCustom(text), text);
        }

        Assert.IsTrue(StatusEmojiCatalog.IsStorable("pack:dog") && StatusEmojiCatalog.IsStorable("pack:from-a-newer-pack"));
        Assert.IsFalse(StatusEmojiCatalog.IsStorable("pack:../x") || StatusEmojiCatalog.IsStorable("eyes"));
        foreach (var (symbol, chime) in new[] { ("cook", "file:别的 Mac 上的.m4a"), ("pack:dog", "我的铃声"), ("🍵", "Glass") })
        {
            var other = new Reminder { Id = "x", Title = "别的 Mac 上的", Symbol = symbol, Chime = chime };
            var clean = Reminders.Sanitized(new[] { other })[0];
            Assert.AreEqual(symbol, clean.Symbol);
            Assert.AreEqual(chime, clean.Chime);
            Assert.AreEqual(Reminders.Canonical(other), Reminders.Canonical(clean), "收拾过编出来一样：同步不会当成本机改了");
        }

        Assert.AreEqual("下课铃（这台电脑放通知声）", Reminders.ChimeTitle("file:下课铃.mp3"));
        Assert.AreEqual("叮", Reminders.ChimeTitle("Ping"));
    }

    /// <summary>夏令时（审查方 2026-11-05，同 mac bySettingHour 的 .nextTime / .first）：跳过的钟点取跳过之后的第一刻，重复的取第一次。</summary>
    [TestMethod]
    public void LocalToUtc_DaylightSavingLikeMac()
    {
        // 照美东定的：3 月第 2 个周日 2:00 拨快、11 月第 1 个周日 2:00 拨回（2026 年是 3 月 8 日、11 月 1 日）。
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1), new DateTime(9999, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday));
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Eastern", TimeSpan.FromHours(-5), "Test/Eastern", "EST", "EDT", new[] { rule });
        Assert.AreEqual(new DateTime(2026, 3, 8, 7, 0, 0, DateTimeKind.Utc), ReminderMath.LocalToUtc(new DateTime(2026, 3, 8, 2, 30, 0), zone));
        Assert.AreEqual(new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc), ReminderMath.LocalToUtc(new DateTime(2026, 11, 1, 1, 30, 0), zone));
        Assert.AreEqual(new DateTime(2026, 7, 1, 13, 0, 0, DateTimeKind.Utc), ReminderMath.LocalToUtc(new DateTime(2026, 7, 1, 9, 0, 0), zone));
    }

    [TestMethod]
    public void Archive_RoundTripsWithIsoDates()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Reminders.WriteArchive(writer, GoldenCases()[3]);
        }

        var text = Encoding.UTF8.GetString(stream.ToArray());
        StringAssert.Contains(text, "\"date\":\"2026-11-05T04:21:13Z\"");
        using var document = JsonDocument.Parse(text);
        var read = Reminders.Read(document.RootElement)!;
        Assert.AreEqual(815545273, read.Schedule.Date, 1e-9, "ISO 只到秒（同 mac .iso8601）");
        Assert.AreEqual("busy", read.StatusID);

        // mac 导出的（缺字段的用默认值，种类不认识的当很久以前的一次）。
        using var mac = JsonDocument.Parse("[{\"id\":\"x\",\"title\":\"t\",\"schedule\":{\"kind\":\"yearly\",\"date\":\"2026-01-01T00:00:00Z\"}},{\"title\":\"没 id\"}]");
        var list = Reminders.ReadList(mac.RootElement)!;
        Assert.AreEqual(1, list.Count);
        Assert.AreEqual(ReminderSchedule.Once, list[0].Schedule.Kind);
        Assert.AreEqual(ReminderTime.DistantPast, list[0].Schedule.Date);
        Assert.IsFalse(list[0].IsOn);
    }

    [TestMethod]
    public void Merged_KeepsLocalSkipsPastOnes()
    {
        var local = Reminders.Examples().ToList();
        var past = new Reminder { Id = "past", Title = "早就过了", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Now.AddDays(-1)) } };
        var fresh = new Reminder { Id = "fresh", Title = "明天", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Now.AddDays(1)) } };
        var renamed = local[1].Copy();
        renamed.Title = "看远处";
        var merged = Reminders.Merged(new[] { renamed, past, fresh }, local, Now);
        CollectionAssert.AreEqual(new[] { "eyes", "fresh", "water", "walk" }, merged.Select(reminder => reminder.Id).ToList());
        Assert.AreEqual("看远处", merged[0].Title);
    }

    [TestMethod]
    public void Schedule_WeeklyMonthlyOnce()
    {
        var weekly = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Time = 600, Days = new() { 2, 4, 6 } };
        Assert.AreEqual(Local(2026, 11, 6, 10, 0), ReminderMath.NextAfter(weekly, Now, Zone), "周四 10:00 之后是周五 10:00");
        Assert.AreEqual(Local(2026, 11, 9, 10, 0), ReminderMath.NextAfter(weekly, Local(2026, 11, 6, 10, 0), Zone), "严格晚于");

        var monthly = new ReminderSchedule { Kind = ReminderSchedule.Monthly, Time = 1050, Day = 31 };
        Assert.AreEqual(Local(2026, 11, 30, 17, 30), ReminderMath.NextAfter(monthly, Now, Zone), "没有 31 号在最后一天");
        Assert.AreEqual(Local(2026, 12, 31, 17, 30), ReminderMath.NextAfter(monthly, Local(2026, 11, 30, 18, 0), Zone));

        var once = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Local(2026, 11, 5, 12, 0)) };
        Assert.AreEqual(Local(2026, 11, 5, 12, 0), ReminderMath.NextAfter(once, Now, Zone));
        Assert.IsNull(ReminderMath.NextAfter(once, Local(2026, 11, 5, 12, 0), Zone));
    }

    [TestMethod]
    public void Schedule_Interval()
    {
        var work = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.Workdays.ToList(), Every = 60 };
        Assert.AreEqual(Local(2026, 11, 5, 11, 0), ReminderMath.NextFromAnchor(work, Now, Zone));
        Assert.AreEqual(Local(2026, 11, 5, 9, 30), ReminderMath.NextFromAnchor(work, Local(2026, 11, 5, 8, 30), Zone), "8:30 开始用电脑 = 9:30");
        Assert.AreEqual(Local(2026, 11, 6, 10, 0), ReminderMath.NextFromAnchor(work, Local(2026, 11, 5, 17, 30), Zone), "时段外：明天开始 + 60");
        Assert.AreEqual(Local(2026, 11, 9, 10, 0), ReminderMath.NextFromAnchor(work, Local(2026, 11, 6, 17, 30), Zone), "周末不算");

        var allDay = new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 0, Until = 1440, Every = 20 };
        Assert.AreEqual(Local(2026, 11, 6, 0, 10), ReminderMath.NextFromAnchor(allDay, Local(2026, 11, 5, 23, 50), Zone), "全天的跨过半夜接着数");
    }

    [TestMethod]
    public void Check_FireMissedHeldAway()
    {
        var once = new Reminder { Id = "o", Title = "开会", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Now) } };
        var interval = new Reminder { Id = "i", Title = "喝水", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.Workdays.ToList(), Every = 60 } };
        var list = new List<Reminder> { once, interval };
        var state = ReminderCheck.Reconciled(new ReminderState(), list, Now.AddHours(-1));
        var anchors = new Dictionary<string, DateTime> { ["i"] = Local(2026, 11, 5, 8, 0) };
        var none = new HashSet<string>();

        var result = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(3), Zone);
        CollectionAssert.AreEqual(new[] { "o", "i" }, result.Fire, "晚 3 分钟照常响；间隔的晚了也响");

        result = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(6), Zone);
        CollectionAssert.AreEqual(new[] { "o" }, result.Missed, "晚 6 分钟算错过");
        CollectionAssert.AreEqual(new[] { "i" }, result.Fire);

        result = ReminderCheck.Check(list, state, anchors, none, Local(2026, 11, 5, 8, 59), Zone);
        Assert.AreEqual(0, result.Fire.Count + result.Missed.Count);
        Assert.AreEqual(Local(2026, 11, 5, 9, 0), result.Next, "间隔的 9:00 最早");

        result = ReminderCheck.Check(list, state, anchors, none, Now.AddMinutes(3), Zone, held: true);
        Assert.AreEqual(0, result.Fire.Count + result.Missed.Count, "锁着屏 / 状态屏里 / 暂停着：一条都不响");

        result = ReminderCheck.Check(list, state, anchors, new HashSet<string> { "o" }, Now.AddMinutes(3), Zone, away: true);
        Assert.AreEqual(0, result.Fire.Count, "正挂着的不重复响；离开了的间隔先不响");

        state.Snoozed["i"] = ReminderTime.FromUtc(Now.AddMinutes(5));
        result = ReminderCheck.Check(list, state, anchors, new HashSet<string> { "o" }, Now.AddMinutes(5), Zone, away: true);
        CollectionAssert.AreEqual(new[] { "i" }, result.Fire, "推过的到点照常响（离开了也响）");
    }

    [TestMethod]
    public void Reconciled_AndRescheduled()
    {
        var a = new Reminder { Id = "a", Title = "a", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Weekly } };
        var b = new Reminder { Id = "b", Title = "b", IsOn = false };
        var state = ReminderCheck.Reconciled(new ReminderState(), new[] { a, b }, Now);
        Assert.IsTrue(state.Marks.ContainsKey("a"));
        Assert.IsFalse(state.Marks.ContainsKey("b"), "关着的不记");
        state.Snoozed["a"] = 1;
        var changed = a.Copy();
        changed.Schedule.Time = 600;
        var next = ReminderCheck.Reconciled(state, new[] { changed }, Now.AddHours(1));
        Assert.AreEqual(ReminderTime.FromUtc(Now.AddHours(1)), next.Marks["a"].At, "改了时间从现在重新算");
        Assert.IsFalse(next.Snoozed.ContainsKey("a"), "推到的时刻作废");
        CollectionAssert.AreEqual(new[] { "a" }, ReminderCheck.Rescheduled(new[] { a }, new[] { changed }).ToList());

        state.PausedUntil = ReminderTime.FromUtc(Now.AddDays(5));
        state.Marks["a"].At = ReminderTime.FromUtc(Now.AddDays(2));
        var pulled = state.PulledBack(Now, 1800);
        Assert.AreEqual(ReminderTime.FromUtc(Now), pulled.Marks["a"].At);
        // PLAN-v26 E1（mac 0.10.1 E5）：暂停最远两天（「暂停到明天」到明天第一个时段开始，不会超过后天零点）
        Assert.AreEqual(ReminderTime.FromUtc(Now) + ReminderState.MaxPause, pulled.PausedUntil);
    }

    [TestMethod]
    public void Phrase_Durations()
    {
        Assert.AreEqual("10分钟 喝水", ReminderPhrase.Query("提醒 10分钟 喝水"));
        Assert.AreEqual("x", ReminderPhrase.Query("TX x"));
        Assert.IsNull(ReminderPhrase.Query("提醒事项"));
        Assert.IsTrue(ReminderPhrase.IsKeyword(" remind "));

        var parsed = ReminderPhrase.Parse("10分钟 喝水", Now, Zone)!.Value;
        Assert.AreEqual(Now.AddMinutes(10), parsed.At);
        Assert.AreEqual("喝水", parsed.Title);
        parsed = ReminderPhrase.Parse("1个半小时后 关火", Now, Zone)!.Value;
        Assert.AreEqual(Now.AddMinutes(90), parsed.At);
        Assert.AreEqual("关火", parsed.Title);
        parsed = ReminderPhrase.Parse("半小时", Now, Zone)!.Value;
        Assert.AreEqual(Now.AddMinutes(30), parsed.At);
        Assert.AreEqual(ReminderPhrase.DefaultTitle, parsed.Title);
        Assert.AreEqual(Now.AddMinutes(80), ReminderPhrase.Parse("1小时20分 出门", Now, Zone)!.Value.At);
        Assert.AreEqual(Now.AddMinutes(120), ReminderPhrase.Parse("2h 下载完了", Now, Zone)!.Value.At);
        Assert.AreEqual(Now.AddMinutes(10), ReminderPhrase.Parse("１０分钟 全角", Now, Zone)!.Value.At);
        Assert.IsNull(ReminderPhrase.Parse("每天9点 吃药", Now, Zone), "重复的去设置里建");
        Assert.IsNull(ReminderPhrase.Parse("喝水", Now, Zone));
    }

    [TestMethod]
    public void Phrase_Moments()
    {
        (DateTime At, string Title) Parse(string text) => ReminderPhrase.Parse(text, Now, Zone)!.Value;
        Assert.AreEqual((Local(2026, 11, 6, 9, 0), "交周报"), Parse("明天9点 交周报"));
        Assert.AreEqual((Local(2026, 11, 5, 15, 30), "开会"), Parse("下午3点半 开会"));
        Assert.AreEqual((Local(2026, 11, 5, 21, 0), "吃药"), Parse("9点 吃药"), "现在 10:00 说 9 点 = 今晚 21:00");
        Assert.AreEqual((Local(2026, 11, 5, 15, 15), "开会"), Parse("3点15分 开会"), "不当成 15 分钟后");
        Assert.AreEqual((Local(2026, 11, 6, 15, 0), "开会1小时"), Parse("周五下午3点 开会1小时"), "按先出现的那个");
        Assert.AreEqual((Local(2026, 11, 6, 9, 0), "3号会议室"), Parse("明天9点 3号会议室"));
        Assert.AreEqual((Local(2026, 12, 25, 9, 0), "圣诞"), Parse("12月25日 圣诞"));
        Assert.AreEqual((Local(2027, 11, 1, 9, 0), "交房租"), Parse("11月1日 交房租"), "过了就是明年");
        Assert.AreEqual((Local(2026, 11, 9, 9, 0), "开会"), Parse("下周一 开会"));
        Assert.AreEqual((Local(2026, 11, 12, 9, 0), "例会"), Parse("周四 例会"), "今天就是周四而 9 点已过：下周四");
        Assert.AreEqual((Local(2026, 11, 5, 20, 0), "看球"), Parse("今晚 看球"));
        Assert.AreEqual((Local(2026, 11, 5, 18, 30), "下班"), Parse("18:30 下班"));
        Assert.IsNull(ReminderPhrase.Parse("2月30日 不存在", Now, Zone));
        Assert.IsNull(ReminderPhrase.Parse("25点 不存在", Now, Zone));
    }

    /// <summary>mac phraseEnglish（f6a3f7e8，0.10.0 多语言第 8 批：英文的「多久之后」、remind me … to …；1df3d20b：夹在单词里的 an hour 不算）。</summary>
    /// <summary>
    /// 汉字写的钟点、时长、几月几日（PLAN-v76 R520，照 mac phraseChineseNumerals：「明天下午五点」原来认成 15:00、「十一小时后」认成 1 小时）：
    /// 和阿拉伯数字一样认，标题里的字不改写，「买一点水果」「三点水」「十分重要」不是时间。
    /// </summary>
    [TestMethod]
    public void Phrase_ChineseNumerals()
    {
        var now = At(2, 10); // 周一 10:00
        (DateTime At, string Title)? Parse(string text) => ReminderPhrase.Parse(text, now, Zone);
        void Expect(DateTime date, string title, string text) => Assert.AreEqual(((DateTime, string)?)(date, title), Parse(text), text);
        void After(int minutes, string title, string text) => Expect(now.AddMinutes(minutes), title, text);
        void When(DateTime date, string text) => Assert.AreEqual((DateTime?)date, Parse(text)?.At, text);

        Expect(At(3, 17), "开会", "明天下午五点 开会");
        Expect(At(2, 21), "看球", "今晚九点 看球");
        When(At(3, 10), "明天十点");
        Expect(At(3, 8, 30), "出门", "明天早上八点半 出门");
        Expect(At(11, 14), "复诊", "下周三下午两点 复诊");
        Expect(At(2, 15), "开会", "三点 开会");
        Expect(At(2, 15), "开会", "三点开会");
        Expect(At(2, 15, 30), "开会", "开会三点半");
        Expect(At(25, 8, 30, month: 12), "买礼物", "十二月二十五日八点半 买礼物");
        When(At(25, 9, month: 12), "12月二十五号");
        // 几分：一刻、三刻、二十五分、不写「分」的、零五；几点钟、几点整
        Expect(At(2, 15, 15), "接孩子", "三点一刻 接孩子");
        When(At(2, 15, 45), "3点三刻");
        Expect(At(2, 21, 35), "看直播", "二十一点三十五分 看直播");
        Expect(At(2, 20, 25), "出门", "八点二十五 出门");
        When(At(2, 20, 5), "八点零五 出门");
        Expect(At(2, 22), "开会", "十点钟 开会");
        Expect(At(2, 22), "开会", "10点钟开会");
        Expect(At(2, 15), "开会", "下午三点整 开会");
        Expect(At(3, 0, 30), "抢票", "零点三十 抢票");
        // 多久之后
        After(150, "开会", "两个半小时后 开会");
        After(660, "吃药", "十一小时后 吃药");
        After(120, ReminderPhrase.DefaultTitle, "两小时后");
        After(10, "关火", "十分钟后 关火");
        After(10, "开会", "十分后 开会");
        After(45, "出门", "三刻钟后 出门");
        After(140, "出门", "两小时二十分 出门");
        After(90, "开会", "一点五小时后 开会");
        After(150, "开会", "两小时半后 开会");
        // 标题里的字原样；几号会议室、几个人不当成几分
        Expect(At(3, 3), "买三个苹果", "明天三点 买三个苹果");
        Expect(At(3, 9), "一起吃饭", "明天一起吃饭");
        After(20, "站一会儿", "二十分钟后站一会儿");
        Expect(At(3, 9), "十二号会议室", "明天九点十二号会议室");
        Expect(At(2, 15), "二十个人开会", "三点二十个人开会");
        Expect(At(3, 9), "买一点水果", "买一点水果 明天九点");
        Expect(At(2, 22), "早一点睡", "早一点睡 今晚十点");
        Expect(At(2, 14), "👨‍👩‍👧 十分重要的会", "👨‍👩‍👧两点 十分重要的会");
        // 星期几的一二三不受影响；和钟点连着写的，头一个字是星期几
        Expect(At(4, 3), "开会", "周三三点 开会");
        Expect(At(3, 10, 30), "开会", "周二十点半 开会");
        Assert.AreEqual("点名", Parse("周一点名")?.Title);
        // 不是时间的、说得含糊的：认不出，不乱认
        foreach (var text in new[]
                 {
                     "一起吃饭", "一会儿", "等一下", "三点水", "一点点", "买一点水果", "晚一点出门", "提三点意见", "十分重要的会", "一分耕耘", "第三小时",
                     "两三个小时后", "几十分钟后", "一百二十分钟后", "三四点", "二十五点", "二月三十日",
                 })
        {
            Assert.IsNull(Parse(text), text);
        }
    }

    [TestMethod]
    public void Phrase_English()
    {
        var now = At(2, 10);
        (DateTime At, string Title) Parse(string text) => ReminderPhrase.Parse(text, now, Zone)!.Value;
        (DateTime At, string Title) After(double minutes, string title) => (now.AddMinutes(minutes), title);
        // 启动器提示行里举的两个例子
        Assert.AreEqual(After(10, "stretch"), Parse("10 min stretch"));
        Assert.AreEqual(After(120, "check the oven"), Parse("2 h check the oven"));
        Assert.AreEqual(After(10, "stretch"), Parse("in 10 minutes stretch"));
        Assert.AreEqual(After(15, "stretch"), Parse("stretch in 15 mins"));
        Assert.AreEqual(After(90, "call mom"), Parse("1.5 hours call mom"));
        Assert.AreEqual(After(20, "tea"), Parse("tea 20 min later"));
        Assert.AreEqual(After(30, "tea"), Parse("half an hour from now tea"));
        Assert.AreEqual(After(60, "Lunch"), Parse("in an hour Lunch"));
        Assert.AreEqual(After(80, "leave"), Parse("1 hour 20 min leave"));
        // 单词里夹着的 an hour 不算（原来「plan hour-long meeting」被认成一小时后，后面的 10m 反倒没用上）
        Assert.AreEqual(After(10, "plan hour-long meeting"), Parse("plan hour-long meeting in 10m"));
        Assert.AreEqual(After(5, "clean hourglass"), Parse("clean hourglass 5 min"));
        // remind me … to …
        Assert.AreEqual("in 10 min to stretch", ReminderPhrase.Query("remind me in 10 min to stretch"));
        Assert.AreEqual("5m", ReminderPhrase.Query("Remind me 5m"));
        Assert.AreEqual("meeting 9:30", ReminderPhrase.Query("remind meeting 9:30"));
        Assert.AreEqual(After(10, "stretch"), Parse("in 10 min to stretch"));
        // 重复的去设置里建；单词里带着 every、in 的不误认
        Assert.IsTrue(ReminderPhrase.IsRepeating("every day 9:00 pills"));
        Assert.IsNull(ReminderPhrase.Parse("every 30 min stretch", now, Zone));
        Assert.IsTrue(ReminderPhrase.IsRepeating("daily standup"));
        Assert.IsFalse(ReminderPhrase.IsRepeating("check everything 10 min"));
        Assert.AreEqual(After(10, "begin"), Parse("begin 10 min"));
        Assert.AreEqual((At(3, 9), "stretch"), Parse("tomorrow stretch"));
        // 没写内容：标题是「时间到了」
        Assert.AreEqual(ReminderPhrase.DefaultTitle, Parse("10 min").Title);
    }

    /// <summary>
    /// mac phraseEnglishMoments（4322f41d，产品体检 C4）：today / tonight / tomorrow、星期几、next，at 3、3pm、9:30、10:30am；12 小时制；
    /// 没写哪天、没写 am pm 的取最近的将来；光写一个数不算几点（tonight 后面的算）。
    /// </summary>
    [TestMethod]
    public void Phrase_EnglishMoments()
    {
        (DateTime At, string Title) Parse(string text, int hour = 10) => ReminderPhrase.Parse(text, At(2, hour), Zone)!.Value;
        Assert.AreEqual((At(3, 9), "call mom"), Parse("tomorrow 9am call mom"));
        Assert.AreEqual((At(2, 15), "call mom"), Parse("call mom at 3pm"));
        Assert.AreEqual((At(2, 15), "call mom"), Parse("to call mom at 3pm"));
        Assert.AreEqual((At(2, 20), "movie"), Parse("tonight 8 movie"));
        Assert.AreEqual(At(2, 20), Parse("tonight gym").At);
        // 今天就是周一、10:30 还没到：今天（同中文「周一 11点」）
        Assert.AreEqual((At(2, 10, 30), "standup"), Parse("monday 10:30 standup"));
        Assert.AreEqual(At(9, 9), Parse("monday 9am standup").At);
        Assert.AreEqual(At(6, 16), Parse("Friday 4pm report").At);
        Assert.AreEqual(At(9, 9), Parse("next monday report").At);
        Assert.AreEqual(At(4, 9, 15), Parse("wed at 9:15 dentist").At);
        Assert.AreEqual(At(2, 17), Parse("today 5 pm tea").At);
        Assert.AreEqual(At(3, 0), Parse("12am").At);
        Assert.AreEqual(At(2, 12), Parse("12pm lunch").At);
        Assert.AreEqual(At(2, 23, 30), Parse("11:30pm").At);
        // 没写哪天、没写 am pm：最近的将来（10:00 说 at 9 是今晚 21:00）；过了今天的就是明天
        Assert.AreEqual(At(2, 21), Parse("at 9 standup").At);
        Assert.AreEqual(At(3, 9), Parse("at 9am standup").At);
        Assert.AreEqual(At(3, 21, 30), Parse("9:30pm", hour: 22).At);
        // 光写一个数：没写哪天的不算时间，写了哪天的那个数留在标题里
        Assert.IsNull(ReminderPhrase.Parse("buy 3 apples", At(2, 10), Zone));
        Assert.AreEqual((At(3, 9), "3 apples"), Parse("tomorrow 3 apples"));
        // 写错了；单词里带着这些字的不误认
        foreach (var text in new[] { "13pm", "monthly", "friends", "mondays" })
        {
            Assert.IsNull(ReminderPhrase.Parse(text, At(2, 10), Zone), text);
        }

        // 中文那一套照旧；「多久之后」先出现时按它
        Assert.AreEqual((At(3, 9), "交周报"), Parse("明天9点 交周报"));
        Assert.AreEqual(At(2, 10, 10), Parse("in 10 min stretch tomorrow").At);
    }

    /// <summary>
    /// mac phraseRepeating（4322f41d，产品体检 C4）：重复的认成详情页的草稿——哪种、哪几天、几点、标题；几点不按「最近的将来」挑；
    /// 认不出是哪种的给 null。mac 只比了时间规则的那几条这里也只比时间规则。
    /// </summary>
    [TestMethod]
    public void Phrase_Repeating()
    {
        var now = At(2, 10);
        (ReminderSchedule Schedule, string Title)? Draft(string text) => ReminderPhrase.Repeating(text, now, Zone);
        static ReminderSchedule Weekly(int[] days, int hour, int minute = 0)
            => new() { Kind = ReminderSchedule.Weekly, Time = hour * 60 + minute, Days = days.ToList() };
        static ReminderSchedule Every(int minutes) => new() { Kind = ReminderSchedule.Interval, Every = minutes };
        static ReminderSchedule Monthly(int day) => new() { Kind = ReminderSchedule.Monthly, Time = 9 * 60, Day = day };
        void Expect(ReminderSchedule schedule, string text, string? title = null)
        {
            var draft = Draft(text) ?? throw new AssertFailedException(text + "：认不出");
            var actual = draft.Schedule;
            Assert.IsTrue(
                schedule.SameAs(actual), $"{text}：{actual.Kind} {actual.Time} [{string.Join(",", actual.Days)}] {actual.Day} {actual.Every}");
            if (title is not null)
            {
                Assert.AreEqual(title, draft.Title, text);
            }
        }

        Expect(Weekly(ReminderSchedule.AllDays, 9), "每天9点 吃药", "吃药");
        Expect(Weekly(ReminderSchedule.AllDays, 8, 30), "每天早上8点半 跑步");
        Expect(Weekly(ReminderSchedule.AllDays, 22), "每晚10点 背单词", "背单词");
        Expect(Weekly(ReminderSchedule.AllDays, 20), "每晚 泡脚");
        Expect(Weekly(ReminderSchedule.AllDays, 9), "天天 喝水");
        Expect(Weekly(ReminderSchedule.Workdays, 18, 30), "工作日 18:30 写日报", "写日报");
        Expect(Weekly(new[] { 6 }, 16), "每周五下午4点 交周报", "交周报");
        Expect(Weekly(new[] { 2, 4, 6 }, 9), "每周一三五 健身");
        Expect(Weekly(new[] { 2 }, 9), "每周 打扫"); // 今天周一
        Expect(Weekly(new[] { 1, 7 }, 9), "每个周末 买菜");
        Expect(Monthly(1), "每月1号 交房租", "交房租");
        Expect(Monthly(2), "每月 还信用卡");
        Expect(Every(45), "每隔45分钟 站一会儿", "站一会儿");
        Expect(Every(30), "每半小时 喝水");
        Expect(Every(60), "每小时 活动");
        Assert.AreEqual(20, Draft("每隔25分钟")!.Value.Schedule.Every, "取详情页有的最近一档");
        Assert.AreEqual("喝水", Draft("每隔40分钟 喝水")!.Value.Title);
        // 汉字数字（PLAN-v76 R520）：钟点、每隔多久、每月几号；和星期几连着写的
        Expect(Weekly(ReminderSchedule.AllDays, 8), "每天八点 吃药", "吃药");
        Expect(Weekly(ReminderSchedule.AllDays, 22, 20), "每晚十点二十 背单词", "背单词");
        Expect(Weekly(new[] { 4 }, 14), "每周三下午两点 例会", "例会");
        Expect(Weekly(new[] { 4 }, 3), "每周三三点 例会", "例会");
        Expect(Weekly(new[] { 2, 4, 6 }, 3), "每周一、三、五三点 健身", "健身");
        Expect(Weekly(new[] { 2, 4, 6 }, 9), "每周一三五 买三个苹果", "买三个苹果");
        Expect(Every(120), "每隔两小时 喝水", "喝水");
        Expect(Every(45), "每四十五分钟 站一会儿", "站一会儿");
        Expect(Every(90), "每隔一个半小时 活动");
        Expect(Monthly(25), "每月二十五号九点 还信用卡", "还信用卡");
        // 「每三天」照「每3天」：是重复、认不出是哪种，不当成一次性的八点
        Assert.IsTrue(ReminderPhrase.IsRepeating("每三天八点 浇花"));
        Assert.IsNull(Draft("每三天八点 浇花"));
        // 英文
        Expect(Weekly(ReminderSchedule.AllDays, 9), "every day at 9am to take pills", "take pills");
        Expect(Weekly(ReminderSchedule.AllDays, 9), "daily standup");
        Expect(Weekly(ReminderSchedule.Workdays, 18), "weekdays 6pm wrap up");
        Expect(Weekly(new[] { 2 }, 10, 30), "every monday 10:30 standup", "standup");
        Expect(Weekly(ReminderSchedule.AllDays, 20), "every evening walk");
        Expect(Every(30), "every 30 min stretch", "stretch");
        Expect(Every(60), "hourly water");
        Expect(Monthly(5), "every month on the 5th rent");
        Expect(Weekly(new[] { 2 }, 9), "weekly review");
        // 没写内容：标题是「时间到了」
        Assert.AreEqual(ReminderPhrase.DefaultTitle, Draft("每天9点")!.Value.Title);
        // 认不出是哪种的；不是重复的；写错的钟点
        Assert.IsNull(Draft("每隔一天 浇花"));
        Assert.IsTrue(ReminderPhrase.IsRepeating("每隔一天 浇花"));
        Assert.IsNull(Draft("every other day"));
        Assert.IsTrue(ReminderPhrase.IsRepeating("every other day"));
        Assert.IsNull(Draft("明天9点 交周报"));
        Assert.IsNull(Draft("每天25点"));
        // 这些都算重复的（一次性的那条路不拿它们建）
        foreach (var text in new[] { "每45分钟 站起来", "天天 喝水", "weekdays 6pm", "every monday 10am", "monthly rent" })
        {
            Assert.IsTrue(ReminderPhrase.IsRepeating(text), text);
            Assert.IsNull(ReminderPhrase.Parse(text, now, Zone), text);
        }

        Assert.IsFalse(ReminderPhrase.IsRepeating("this weekend groceries"));
        // 评审：「每」后面不是时间单位、英文的 weekly 不在开头也不挨着钟点——照旧是一次性的
        foreach (var (text, date) in new[]
                 {
                     ("10分钟后 检查每一项", now.AddMinutes(10)), ("下午3点 把每一份合同签了", At(2, 15)),
                     ("in 10 min to send the weekly report", now.AddMinutes(10)), ("in 30 min weekly sync", now.AddMinutes(30)),
                 })
        {
            Assert.IsFalse(ReminderPhrase.IsRepeating(text), text);
            Assert.IsNull(Draft(text), text);
            Assert.AreEqual(date, ReminderPhrase.Parse(text, now, Zone)!.Value.At, text);
        }

        Assert.IsTrue(ReminderPhrase.IsRepeating("standup daily at 9am"));
        Assert.IsTrue(ReminderPhrase.IsRepeating("6pm weekdays"));
        Assert.IsFalse(ReminderPhrase.IsRepeating("下午3点 处理工作日报"));
        Assert.IsFalse(ReminderPhrase.IsRepeating("每一分钱都记下"));
        // 评审：只写了哪段时间、没写几点——那段的钟点（同一次性的口径），时段词不留在标题里
        Expect(Weekly(new[] { 6 }, 15), "每周五下午 开会", "开会");
        Expect(Weekly(ReminderSchedule.AllDays, 20), "每天晚上 遛狗", "遛狗");
        Expect(Weekly(ReminderSchedule.Workdays, 12), "工作日中午 吃药");
        Expect(Monthly(1), "每月1号上午 交房租");
    }

    [TestMethod]
    public void Alerts_AndNotice()
    {
        var light = new Reminder { Id = "l", Title = "喝水", Alert = Reminder.Light };
        var full = new Reminder { Id = "f", Title = "休息", Detail = "看远处", Alert = Reminder.Full, FullSeconds = 20 };
        var full60 = new Reminder { Id = "g", Title = "走走", Alert = Reminder.Full, FullSeconds = 60 };
        Assert.AreEqual(Reminder.Full, ReminderAlerts.Alert(new[] { light, full }, recording: false));
        Assert.AreEqual(Reminder.Light, ReminderAlerts.Alert(new[] { light, full }, recording: true), "录屏录音时一律轻提醒");
        Assert.AreEqual(60, ReminderAlerts.FullSeconds(new[] { full, full60, light }));
        Assert.AreEqual(0, ReminderAlerts.FullSeconds(new[] { light }));
        CollectionAssert.AreEqual(new[] { 5, 15, 60 }, ReminderAlerts.SnoozeChoices(5).ToList());
        CollectionAssert.AreEqual(new[] { 15, 60 }, ReminderAlerts.SnoozeChoices(15).ToList());

        Assert.AreEqual(("休息", "看远处"), ReminderAlerts.Notice(new[] { full }, Array.Empty<Reminder>())!.Value);
        Assert.AreEqual(("喝水 · 休息", "还错过了：走走"), ReminderAlerts.Notice(new[] { light, full }, new[] { full60 })!.Value);
        Assert.AreEqual(("错过了提醒：休息", "看远处"), ReminderAlerts.Notice(Array.Empty<Reminder>(), new[] { full })!.Value);
        Assert.AreEqual(("错过了 2 个提醒", "喝水、走走"), ReminderAlerts.Notice(Array.Empty<Reminder>(), new[] { light, full60 })!.Value);
        Assert.IsNull(ReminderAlerts.Notice(Array.Empty<Reminder>(), Array.Empty<Reminder>()));
    }

    [TestMethod]
    public void Summary_AndNew()
    {
        var examples = Reminders.Examples();
        Assert.AreEqual("工作日 9:00–18:00 每 60 分钟 · 轻提醒", Reminders.Summary(examples[0], Now, Zone));
        Assert.AreEqual("每 20 分钟 · 全屏 20 秒", Reminders.Summary(examples[1], Now, Zone));
        Assert.AreEqual("工作日 9:00–18:00 每 45 分钟 · 边框", Reminders.Summary(examples[2], Now, Zone));
        var weekly = new Reminder { Title = "x", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Weekly, Time = 600, Days = new() { 1, 2, 4 } }, Alert = Reminder.Status };
        Assert.AreEqual("每周一、三、日 10:00 · 进入「请勿触碰」", Reminders.Summary(weekly, Now, Zone, "请勿触碰"));
        var once = new Reminder { Title = "x", Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(Local(2026, 11, 6, 9, 5)) } };
        Assert.AreEqual("明天 9:05 · 轻提醒", Reminders.Summary(once, Now, Zone));
        once.Schedule.Date = ReminderTime.FromUtc(Local(2027, 1, 2, 9, 5));
        Assert.AreEqual("2027年1月2日 9:05 · 轻提醒", Reminders.Summary(once, Now, Zone));
        Assert.AreEqual("周末", Reminders.DaysTitle(new[] { 1, 7 }));

        var created = Reminders.New(Local(2026, 11, 5, 10, 55), Zone, "N");
        Assert.AreEqual(ReminderTime.FromUtc(Local(2026, 11, 5, 12, 0)), created.Schedule.Date, "离整点不到 10 分钟就再下一个");
        Assert.AreEqual("这个时间已经过了，不会再提醒", Reminders.Problem(created, Local(2026, 11, 5, 12, 1)));
        Assert.IsNull(Reminders.Problem(created, Now));
    }

    [TestMethod]
    public void Launcher_ItemsAndPrompts()
    {
        // 「提醒 10分钟 喝水」：第一行是建一条，后面没有同名的。
        var list = Reminders.Examples();
        var items = ReminderLauncher.Items("10分钟 喝水", list, Now, Zone);
        Assert.AreEqual(ReminderLauncher.NewTarget, items[0].Target);
        Assert.AreEqual("提醒我：喝水", items[0].Title);
        Assert.AreEqual("10分钟 喝水", items[0].Payload);
        Assert.IsNull(ReminderLauncher.IdOf(items[0].Target));
        // 提醒全暂停着（PLAN-v76 R520）：暂停结束之前的那条说一声到点不会响，之后的照旧
        var until = Now.AddHours(1);
        StringAssert.EndsWith(ReminderLauncher.Items("10分钟 喝水", list, Now, Zone, until)[0].Subtitle, "提醒暂停着，恢复后才响");
        Assert.IsFalse(ReminderLauncher.Items("2小时 喝水", list, Now, Zone, until)[0].Subtitle.Contains("暂停"));

        // 只写了「提醒 」：列出全部已有的，没有建一条也没有提示。
        items = ReminderLauncher.Items(string.Empty, list, Now, Zone);
        CollectionAssert.AreEqual(new[] { "reminder:water", "reminder:eyes", "reminder:walk" }, items.Select(item => item.Target).ToList());
        Assert.AreEqual("off", items[0].Payload);
        StringAssert.EndsWith(items[0].Subtitle, " · 已暂停");
        Assert.AreEqual("water", ReminderLauncher.IdOf(items[0].Target));

        // 认不出时间：按标题筛已有的，末尾一行提示。
        items = ReminderLauncher.Items("喝水", list, Now, Zone);
        CollectionAssert.AreEqual(new[] { "reminder:water", ReminderLauncher.HintTarget }, items.Select(item => item.Target).ToList());
        Assert.AreEqual("认不出时间", items[^1].Title);
        // 重复的（PLAN-v29 E1，同 mac ReminderTests.launcherRows 4322f41d 那一处）：「新建提醒：喝水…」，副标题是认出来的时间规则，
        // Enter 推进详情页；认不出是哪种的照旧叫去设置里建
        var repeating = ReminderLauncher.Items("每天9点 喝水", list, Now, Zone);
        CollectionAssert.AreEqual(new[] { "新建提醒：喝水…" }, repeating.Select(item => item.Title).ToList());
        Assert.AreEqual(ReminderLauncher.RepeatTarget, repeating[0].Target);
        Assert.AreEqual("每天9点 喝水", repeating[0].Payload);
        Assert.AreEqual("每天 9:00", repeating[0].Subtitle);
        Assert.AreEqual("重复的提醒到设置里建", ReminderLauncher.Items("每隔一天 浇花", list, Now, Zone)[^1].Title);

        Assert.AreEqual(1, ReminderLauncher.Prompts("TX").Count);
        Assert.AreEqual("提醒 ", ReminderLauncher.Prompts(" 提醒 ")[0].Completion);
        Assert.AreEqual(0, ReminderLauncher.Prompts("提醒 10分钟").Count);

        // 三个关键词都留给提醒：网页搜索里不能再用。
        foreach (var keyword in ReminderPhrase.Keywords)
        {
            Assert.AreEqual("提醒", WebSearch.ReservedKeywords[keyword]);
        }
    }

    [TestMethod]
    public void Glow_GradientAndBreath()
    {
        // 贴边那行最亮（0.85 往里一点点）、越往里越淡、到厚度为 0；28 像素厚。
        Assert.AreEqual(0.85 * (1 - 0.5 / 28), ReminderGlowCurve.Alpha(0, 28), 1e-9);
        Assert.IsTrue(ReminderGlowCurve.Alpha(10, 28) > ReminderGlowCurve.Alpha(20, 28));
        Assert.AreEqual(0.0, ReminderGlowCurve.Alpha(28, 28));
        Assert.AreEqual(0.0, ReminderGlowCurve.Alpha(3, 0));

        // 淡入、之后 1 ↔ 0.35 来回（单程 1.2 s）；减弱动态效果时淡入完一直是 1。
        var fade = MotionCurves.FadeInSeconds;
        Assert.AreEqual(0.0, ReminderGlowCurve.Opacity(0, reduced: false));
        Assert.AreEqual(0.5, ReminderGlowCurve.Opacity(fade / 2, reduced: false), 1e-9);
        Assert.AreEqual(1, ReminderGlowCurve.Opacity(fade, reduced: false), 1e-9);
        Assert.AreEqual(0.35, ReminderGlowCurve.Opacity(fade + 1.2, reduced: false), 1e-9);
        Assert.AreEqual(1, ReminderGlowCurve.Opacity(fade + 2.4, reduced: false), 1e-9);
        Assert.AreEqual(1.0, ReminderGlowCurve.Opacity(fade + 1.2, reduced: true));
    }

    [TestMethod]
    public void AlertChoices_HideStatusScreenWhenItIsOff()
    {
        // REVIEW R102（mac ReminderDetail.swift:127-132）：状态屏关着时不列「进入状态屏」，已经选了的照旧列着。
        CollectionAssert.AreEqual(Reminders.Alerts, Reminders.AlertChoices(Reminder.Light, statusScreenOn: true));
        CollectionAssert.AreEqual(new[] { Reminder.Light, Reminder.Glow, Reminder.Full }, Reminders.AlertChoices(Reminder.Light, statusScreenOn: false));
        CollectionAssert.AreEqual(Reminders.Alerts, Reminders.AlertChoices(Reminder.Status, statusScreenOn: false));
    }

    [TestMethod]
    public void Chimes_EveryMacNameHasItsOwnWindowsSound()
    {
        CollectionAssert.AreEqual(Reminders.Chimes, Reminders.WindowsChimes.Select(chime => chime.Name).ToArray());
        Assert.AreEqual(Reminders.WindowsChimes.Length, Reminders.WindowsChimes.Select(chime => chime.File).Distinct().Count());
        Assert.AreEqual(Reminders.WindowsChimes.Length, Reminders.WindowsChimes.Select(chime => chime.Title).Distinct().Count());
        Assert.AreEqual("Windows Ding.wav", Reminders.ChimeFile("Ping"));
        Assert.AreEqual("Windows Notify System Generic.wav", Reminders.ChimeFile("不认识的"));
    }
}
