// 保持唤醒（PLAN-v20 K1，第一个插件；照 mac KeepAwake/KeepAwakePlan.swift，f48c5d2e）的纯函数，单测锁住（KeepAwakeTests）：
// - 定时（KeepAwakeSchedule）：一条，勾星期几 + 一天里的时段；时段在里面就保持唤醒、出了就停。结束早于开始 = 跨午夜，算在开始那天
//   （周五 22:00–02:00 管到周六凌晨两点）；「全天」单独一个开关：开始等于结束不当全天（拨时间时两边会短暂相等），只是那天没有时段。
//   几点按那天的钟点算（时区、夏令时由 TimeZoneInfo 换算）。下一次要变的时刻只算真的进 / 出的那一刻（连着的两天全天之间的半夜不算）。
// - 启动器「awake 2小时」「保持唤醒 到18点」「awake 30m」「awake 无限期」：多久之后、几点都借提醒的解析（ReminderPhrase），
//   时间以外只许剩下「到 / 直到 / 至 / until」这类连接词，别的字认不出就给 Invalid（不猜）。
// - 剩多久的说法（托盘、启动器、设置页、轻提示同一句）。
// - 自动停（PLAN-v56，照 mac KeepAwake.pause：71ee1c3a、57a57ac7）：锁屏、没接电源时开着节能模式、电量低于阈值，该不该停、为什么。
// 星期的编号同 mac 的日历（1 = 周日 … 7 = 周六），存进 settings.json 的也是这个，和 mac 导出的写法一样。
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KittyTools.Core;

/// <summary>设置 › 保持唤醒「定时」（跟着这台电脑，不同步；导出导入带着）。</summary>
public sealed record KeepAwakeSchedule
{
    public bool IsOn { get; init; }

    /// <summary>星期（1 = 周日 … 7 = 周六）；默认工作日。</summary>
    public IReadOnlyList<int> Weekdays { get; init; } = new[] { 2, 3, 4, 5, 6 };

    /// <summary>一天里的第几分钟（0…1439）；默认 9:00–18:00。</summary>
    public int Start { get; init; } = 9 * 60;

    public int End { get; init; } = 18 * 60;

    /// <summary>那天整整 24 小时（勾了全天时 Start / End 留着，关掉全天回到原来的时段）。</summary>
    public bool AllDay { get; init; }

    public bool Equals(KeepAwakeSchedule? other)
        => other is not null && IsOn == other.IsOn && Start == other.Start && End == other.End && AllDay == other.AllDay &&
           Weekdays.OrderBy(day => day).SequenceEqual(other.Weekdays.OrderBy(day => day));

    public override int GetHashCode() => HashCode.Combine(IsOn, Start, End, AllDay, Weekdays.Count);

    /// <summary>读出来：读不出、字段越界的回到默认 / 夹回来（设置导入、手改过的 settings.json）。</summary>
    public static KeepAwakeSchedule Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new KeepAwakeSchedule();
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return new KeepAwakeSchedule();
            }

            var fallback = new KeepAwakeSchedule();
            bool Flag(string name, bool value) => root.TryGetProperty(name, out var field) && field.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? field.GetBoolean()
                : value;
            int Minutes(string name, int value) => root.TryGetProperty(name, out var field) && field.TryGetInt32(out var number)
                ? Math.Clamp(number, 0, 24 * 60 - 1)
                : value;
            var days = fallback.Weekdays;
            if (root.TryGetProperty("weekdays", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                days = list.EnumerateArray()
                    .Where(item => item.TryGetInt32(out _)).Select(item => item.GetInt32())
                    .Where(day => day is >= 1 and <= 7).Distinct().OrderBy(day => day).ToArray();
            }

            return new KeepAwakeSchedule
            {
                IsOn = Flag("isOn", fallback.IsOn),
                Weekdays = days,
                Start = Minutes("start", fallback.Start),
                End = Minutes("end", fallback.End),
                AllDay = Flag("allDay", fallback.AllDay),
            };
        }
        catch (JsonException)
        {
            return new KeepAwakeSchedule();
        }
    }

    /// <summary>存成 JSON（键同 mac：allDay、end、isOn、start、weekdays，按字母排）。</summary>
    public string Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteBoolean("allDay", AllDay);
            writer.WriteNumber("end", End);
            writer.WriteBoolean("isOn", IsOn);
            writer.WriteNumber("start", Start);
            writer.WriteStartArray("weekdays");
            foreach (var day in Weekdays.OrderBy(day => day))
            {
                writer.WriteNumberValue(day);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>从 day 那天（当地日期）开始的那一段（UTC）；那天没勾、没有时段的给 null。</summary>
    public (DateTime From, DateTime To)? Window(DateTime localDay, TimeZoneInfo zone)
    {
        var midnight = localDay.Date;
        if (!Weekdays.Contains((int)midnight.DayOfWeek + 1))
        {
            return null;
        }

        if (AllDay)
        {
            return (KeepAwakePlan.ToUtc(midnight, zone), KeepAwakePlan.ToUtc(midnight.AddDays(1), zone));
        }

        if (Start == End)
        {
            return null;
        }

        var from = KeepAwakePlan.ToUtc(midnight.AddMinutes(Start), zone);
        var to = KeepAwakePlan.ToUtc(midnight.AddDays(End > Start ? 0 : 1).AddMinutes(End), zone);
        return to > from ? (from, to) : null;
    }

    /// <summary>这一刻（UTC）在不在时段里（定时开着才算）。</summary>
    public bool Contains(DateTime nowUtc, TimeZoneInfo zone)
        => IsOn && Windows(nowUtc, zone).Any(window => window.From <= nowUtc && nowUtc < window.To);

    /// <summary>这一刻之后下一次真的进 / 出时段的时刻（UTC）；连着的两段之间的接缝不算。定时关着、一天都没勾、一直在时段里的给 null。</summary>
    public DateTime? NextChange(DateTime nowUtc, TimeZoneInfo zone)
    {
        if (!IsOn)
        {
            return null;
        }

        var now = Contains(nowUtc, zone);
        foreach (var moment in Windows(nowUtc, zone).SelectMany(window => new[] { window.From, window.To })
                     .Where(moment => moment > nowUtc).Distinct().OrderBy(moment => moment))
        {
            if (Contains(moment, zone) != now)
            {
                return moment;
            }
        }

        return null;
    }

    /// <summary>前一天起往后一周多的每一段（跨午夜的前一天那段管到今天凌晨）。</summary>
    private IEnumerable<(DateTime From, DateTime To)> Windows(DateTime nowUtc, TimeZoneInfo zone)
    {
        var today = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;
        for (var offset = -1; offset <= 8; offset++)
        {
            if (Window(today.AddDays(offset), zone) is { } window)
            {
                yield return window;
            }
        }
    }

    /// <summary>「工作日 9:00–18:00」「周六、周日 22:00–次日 2:00」「每天 全天」：设置页、轻提示的说法（同 mac）。</summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            var set = Weekdays.ToHashSet();
            string days;
            if (set.SetEquals(new[] { 2, 3, 4, 5, 6 }))
            {
                days = T("工作日");
            }
            else if (set.SetEquals(Enumerable.Range(1, 7)))
            {
                days = T("每天");
            }
            else if (set.SetEquals(new[] { 1, 7 }))
            {
                days = T("周末");
            }
            else if (set.Count == 0)
            {
                days = T("没选哪天");
            }
            else
            {
                days = L10n.List(Order.Where(set.Contains).Select(DayName));
            }

            if (AllDay)
            {
                return L10n.Id("keepAwake.allDay", "{0} 全天", days);
            }

            return End < Start
                ? L10n.Id("keepAwake.overnight", "{0} {1}–次日 {2}", days, KeepAwakePlan.Clock(Start), KeepAwakePlan.Clock(End))
                : L10n.Id("keepAwake.span", "{0} {1}–{2}", days, KeepAwakePlan.Clock(Start), KeepAwakePlan.Clock(End));
        }
    }

    /// <summary>周一排在最前（设置页那一排也是这个顺序）。</summary>
    public static readonly int[] Order = { 2, 3, 4, 5, 6, 7, 1 };

    public static readonly string[] Names = { "日", "一", "二", "三", "四", "五", "六" };

    /// <summary>「周一」…；英文界面「Mon」…（跟界面语言，mac shortStandaloneWeekdaySymbols；day：1 = 周日）。</summary>
    public static string DayName(int day)
        => L10n.IsEnglish ? L10n.Culture.DateTimeFormat.AbbreviatedDayNames[day - 1] : "周" + Names[day - 1];

    /// <summary>设置页那一排开关上的字：「一」…；英文「Mo」…。</summary>
    public static string ShortDayName(int day)
        => L10n.IsEnglish ? L10n.Culture.DateTimeFormat.ShortestDayNames[day - 1] : Names[day - 1];
}

/// <summary>启动器里「awake」后面那截解析出来的样子。</summary>
public abstract record KeepAwakeParsed
{
    /// <summary>什么都没写（列几档让你挑）。</summary>
    public sealed record Empty : KeepAwakeParsed;

    public sealed record Indefinitely : KeepAwakeParsed;

    /// <summary>到这一刻（UTC）；Label 是行上写的「2 小时」「到 18:00」。</summary>
    public sealed record Until(DateTime AtUtc, string Label) : KeepAwakeParsed;

    /// <summary>写了认不出的。</summary>
    public sealed record Invalid : KeepAwakeParsed;
}

/// <summary>为什么自动停（mac KeepAwake.Pause）；mac 的「低电量模式」在 Windows 上是节能模式（24H2 之前叫节电模式）。</summary>
public enum KeepAwakePauseKind
{
    Locked,
    EnergySaver,
    Battery,
}

/// <summary>自动停着：哪一种；电量低的带着设的那个百分比。</summary>
public readonly record struct KeepAwakePause(KeepAwakePauseKind Kind, int Threshold = 0)
{
    /// <summary>提示、设置页、托盘里那句（「电量低于 20%」）。</summary>
    public string Reason => Kind switch
    {
        KeepAwakePauseKind.Locked => T("锁屏了"),
        KeepAwakePauseKind.EnergySaver => T("开着节能模式"),
        _ => T("电量低于 {0}%", Threshold),
    };
}

public static class KeepAwakePlan
{
    /// <summary>托盘子菜单、设置页「开始」的几档（null = 无限期）。Title 存中文、显示时 T（PLAN-v37 §3）。</summary>
    public static readonly (string Title, int? Minutes)[] Presets =
    {
        ("30 分钟", 30), ("1 小时", 60), ("2 小时", 120), ("5 小时", 300), ("无限期", null),
    };

    /// <summary>启动器的关键词（同 mac；也是网页搜索的保留词）。</summary>
    public static readonly string[] Keywords = { "awake", "保持唤醒", "防息屏" };

    // 英文的 indefinitely / always、连接词 for 照 mac（PLAN-v37 E 补的英文关键词）
    private static readonly string[] Forever = { "无限期", "无限", "一直", "永久", "不限", "forever", "indefinitely", "indefinite", "always", "∞" };

    /// <summary>「到 18 点」里的连接词：去掉之后什么都不剩才算认出来了。</summary>
    private static readonly string[] Joiners = { "直到", "一直到", "到", "至", "until", "till", "to", "for", "后", "以后", "之后" };

    public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);

    public static KeepAwakeParsed Parse(string raw, DateTime nowUtc, TimeZoneInfo zone)
    {
        var text = ReminderPhrase.HalfWidth(raw).Trim();
        if (text.Length == 0)
        {
            return new KeepAwakeParsed.Empty();
        }

        if (Forever.Contains(text.ToLowerInvariant()))
        {
            return new KeepAwakeParsed.Indefinitely();
        }

        // 两样都有时按先出现的（同提醒）
        var span = ReminderPhrase.Duration(text);
        var point = ReminderPhrase.Moment(text, nowUtc, zone);
        if (span is { } duration && (point is null || duration.Start <= point.Value.Start))
        {
            return Leftover(text, duration.Start, duration.Length)
                ? new KeepAwakeParsed.Until(nowUtc.AddMinutes(duration.Minutes), Length((int)duration.Minutes))
                : new KeepAwakeParsed.Invalid();
        }

        if (point is { } moment && moment.At > nowUtc)
        {
            return Leftover(text, moment.Start, moment.Length)
                ? new KeepAwakeParsed.Until(moment.At, L10n.Id("keepAwake.until", "到 {0}", Moment(moment.At, nowUtc, zone)))
                : new KeepAwakeParsed.Invalid();
        }

        return new KeepAwakeParsed.Invalid();
    }

    /// <summary>时间那一段去掉之后，剩下的只有连接词。</summary>
    private static bool Leftover(string text, int start, int length)
    {
        var rest = (text[..start] + text[(start + length)..]).ToLowerInvariant().Replace(" ", string.Empty);
        foreach (var word in Joiners.OrderByDescending(word => word.Length))
        {
            rest = rest.Replace(word, string.Empty);
        }

        return rest.Length == 0;
    }

    /// <summary>「2 小时」「1 小时 30 分钟」「45 分钟」。</summary>
    public static string Length(int minutes)
    {
        var hours = minutes / 60;
        var rest = minutes % 60;
        if (hours == 0)
        {
            return T("{0} 分钟", rest);
        }

        // 小时、分钟两段各自分单复数，中间一个空格（中英都这么写，同 mac length）
        return rest == 0 ? T("{0} 小时", hours) : T("{0} 小时", hours) + " " + T("{0} 分钟", rest);
    }

    /// <summary>「18:00」「明天 8:00」「11月20日 9:00」：到哪一刻。</summary>
    public static string Moment(DateTime atUtc, DateTime nowUtc, TimeZoneInfo zone)
    {
        var at = TimeZoneInfo.ConvertTimeFromUtc(atUtc, zone);
        var now = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone);
        // 钟点跟界面语言（英文按当地 12 / 24 小时），中文和以前一样「9:05」
        var time = L10n.Id("time.hourMinute", "{0:H:mm}", at);
        if (at.Date == now.Date)
        {
            return time;
        }

        return at.Date == now.Date.AddDays(1)
            ? L10n.Id("keepAwake.tomorrow", "明天 {0}", time)
            : L10n.Id("keepAwake.dateTime", "{0} {1}", T("{0:M月d日}", at), time);
    }

    /// <summary>「还剩 1 小时 12 分」「还剩 42 分」「还剩不到 1 分钟」；null（无限期）是「无限期」。</summary>
    public static string Remaining(DateTime? endUtc, DateTime nowUtc)
    {
        if (endUtc is not { } end)
        {
            return T("无限期");
        }

        var minutes = (int)Math.Ceiling((end - nowUtc).TotalMinutes);
        if (minutes <= 1)
        {
            return T("还剩不到 1 分钟");
        }

        var hours = minutes / 60;
        var rest = minutes % 60;
        if (hours == 0)
        {
            return T("还剩 {0} 分", rest);
        }

        return rest == 0 ? T("还剩 {0} 小时", hours) : T("还剩 {0} 小时 {1} 分", hours, rest);
    }

    /// <summary>
    /// 自动停掉了手动那一段要说的（mac sayStopped，PLAN-v76 R521）。by：那时因为什么停；paused：此刻还为什么停着（null = 原因没了）；
    /// end：那一段本来到什么时候（UTC，DateTime.MaxValue = 无限期）。Resumes：给不给「接着保持唤醒」——原因还在、或者原来那一段已经过了点的不给。
    /// </summary>
    public static (string Title, string Detail, bool Resumes) Stopped(KeepAwakePause by, KeepAwakePause? paused, DateTime end, DateTime nowUtc)
    {
        var locked = by.Kind == KeepAwakePauseKind.Locked;
        var title = locked ? T("锁屏时停了保持唤醒") : T("已停止保持唤醒");
        return paused is { } still
            ? (title, T("{0} · 接上电源后可以再开", still.Reason), false)
            : (title, locked ? T("要接着保持唤醒就再开一次") : by.Reason, end > nowUtc);
    }

    public static string Clock(int minutes) => Reminders.Clock(minutes);

    /// <summary>
    /// 关键词后面的那截；不是这几个关键词加空格开头的给 null。中文的关键词后面不打空格也认（「保持唤醒2小时」），只打关键词本身的照旧给 null
    /// （那是内置动作那一行）。
    /// </summary>
    public static string? Query(string text)
    {
        foreach (var keyword in Keywords)
        {
            var joined = !keyword.All(char.IsAscii) && text.Length > keyword.Length;
            if (text.StartsWith(keyword + " ", StringComparison.OrdinalIgnoreCase) ||
                joined && text.StartsWith(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return text[keyword.Length..].Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// 「这些 App 开着时」（PLAN-v45 R242，mac 第七轮体检 N7 KeepAwakePlan.trigger）：名单（exe 名）里正开着的第一个——按名单的顺序；
    /// 同一个程序开了几份取第一份；exe 名不分大小写；own（本 App 自己，一直开着）不算。给的是那个正在跑的（exe、显示名），没有是 null。
    /// </summary>
    public static (string Exe, string Name)? Trigger(IReadOnlyList<string> list, IReadOnlyList<(string Exe, string Name)> running, string? own = null)
    {
        foreach (var wanted in list)
        {
            if (own is not null && string.Equals(wanted, own, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var app in running)
            {
                if (string.Equals(app.Exe, wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return app;
                }
            }
        }

        return null;
    }

    // ---- 自动停（PLAN-v56，mac 全局优化 C1）

    /// <summary>「电量低于」能选的几档（%）。</summary>
    public static readonly int[] BatteryThresholds = { 10, 20, 30, 50 };

    /// <summary>因为电量低停了以后，要回到阈值 + 这么多个百分点（或接上电源）才接着来：读数在阈值上下跳时不反复停开。</summary>
    public const int BatteryHysteresis = 2;

    /// <summary>
    /// 「锁屏后停」2026-12-31 起默认关（mac 27f3a799：0.12.0 默认开，升级上来的人一锁屏手动那一段就停、接着电源合盖也睡）。没动过这个开关的
    /// 跟着变成关，动过的不变。「动过」= SyncStoredKeys 里有它：值和默认不一样过就一直记着（mac 是偏好里存着这个键）——默认还是「开」的时候
    /// 关过又打开的在里面；开着、不在里面的就是从没碰过。记录还没有过的（很旧的版本）当没碰过。
    /// </summary>
    public static bool StopOnLockAfterUpgrade(bool stored, IReadOnlyCollection<string>? touched)
        => stored && touched?.Contains(StopOnLockField) == true;

    public const string StopOnLockField = "KeepAwakeStopOnLock";

    /// <summary>存的阈值不在那几档里（导入的、手改过的 settings.json）按默认的 20。</summary>
    public static int Threshold(int stored) => Array.IndexOf(BatteryThresholds, stored) >= 0 ? stored : 20;

    /// <summary>
    /// GetSystemPowerStatus 的三个字节 → 接没接电源、电量。没有电池（标志带 128；读不出来是 255，也带）、读不出电量（255）的给 null：
    /// 电量、节能模式都不算，同 mac 没有内建电池的那些。接没接电源读不出来（255）当成接着：宁可不停。
    /// </summary>
    public static (bool Plugged, int Percent)? Power(byte acLine, byte batteryFlag, byte percent)
    {
        if ((batteryFlag & 128) != 0 || percent > 100)
        {
            return null;
        }

        return (acLine != 0, percent);
    }

    /// <summary>
    /// 该不该停、为什么（mac KeepAwake.pause）：锁着屏（开着「锁屏后停」、而且是「屏幕也不熄」那一档时——屏幕照常熄时熄屏就可能自己锁屏，
    /// 一锁就停等于白开）；没接电源时开着节能模式，或者电量低于阈值（开着「电量低时停」时；已经因为电量低停着的，要回到
    /// 阈值 + BatteryHysteresis 才不算）。power 是 null = 没有电池：电量、节能模式都不算。
    /// </summary>
    public static KeepAwakePause? Pause(
        bool locked, bool energySaver, (bool Plugged, int Percent)? power, bool displayOn,
        bool stopOnLock, bool stopOnBattery, int threshold, bool pausedForBattery = false)
    {
        if (stopOnLock && displayOn && locked)
        {
            return new KeepAwakePause(KeepAwakePauseKind.Locked);
        }

        if (!stopOnBattery || power is null || power.Value.Plugged)
        {
            return null;
        }

        if (energySaver)
        {
            return new KeepAwakePause(KeepAwakePauseKind.EnergySaver);
        }

        var line = pausedForBattery ? threshold + BatteryHysteresis : threshold;
        return power.Value.Percent < line ? new KeepAwakePause(KeepAwakePauseKind.Battery, threshold) : null;
    }
}

/// <summary>
/// 启动器里「awake …」那几行（PLAN-v20 K1，mac LauncherModel.keepAwakeItems，纯函数）：手动开着时先是「停止保持唤醒」；后面什么都没写列几档时长，
/// 写了认得出的就那一行，认不出给提示。目标：awake-stop、awake-for:&lt;分钟&gt;（空的是无限期）、awake-until（Payload 是打的那截，Enter 时再算一遍）、
/// awake-hint（认不出，Enter 只响一声）。都是提示行（Kind = Prompt），右侧小字「保持唤醒」。
/// </summary>
public static class KeepAwakeLauncher
{
    public const string Prefix = "awake-";

    public static bool IsKeepAwake(string target) => target.StartsWith(Prefix, StringComparison.Ordinal);

    public static List<LauncherItem> Items(string rest, string? status, DateTime nowUtc, TimeZoneInfo zone)
    {
        var items = new List<LauncherItem>();
        if (status is not null)
        {
            items.Add(Row("stop", T("停止保持唤醒"), T("保持唤醒中 · {0}", status)));
        }

        LauncherItem Start(string title, int? minutes)
            => Row("for:" + (minutes?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty), T("保持唤醒 {0}", T(title)),
                minutes is { } value ? L10n.Id("keepAwake.until", "到 {0}", KeepAwakePlan.Moment(nowUtc.AddMinutes(value), nowUtc, zone)) : T("直到你停止"));

        switch (KeepAwakePlan.Parse(rest, nowUtc, zone))
        {
            case KeepAwakeParsed.Empty:
                items.AddRange(KeepAwakePlan.Presets.Select(preset => Start(preset.Title, preset.Minutes)));
                break;
            case KeepAwakeParsed.Indefinitely:
                items.Add(Start("无限期", null));  // Start 里显示时 T
                break;
            case KeepAwakeParsed.Until until:
                items.Add(Row("until", T("保持唤醒 {0}", until.Label), L10n.Id("keepAwake.until", "到 {0}", KeepAwakePlan.Moment(until.AtUtc, nowUtc, zone))) with { Payload = rest });
                break;
            default:
                items.Add(Row("hint", T("认不出要多久"), T("试试「2小时」「30分钟」「到18点」「无限期」")));
                break;
        }

        return items;
    }

    private static LauncherItem Row(string command, string title, string subtitle) => new()
    {
        Kind = LauncherKind.Prompt, Target = Prefix + command, Title = title, Subtitle = subtitle, Note = T("保持唤醒"),
    };
}

/// <summary>一个插件在启动器「添加…插件」里认的东西（PLAN-v20 K2）。</summary>
public sealed record PluginInfo(string Key, string Title, string Blurb, IReadOnlyList<string> Words);

/// <summary>
/// 启动器里「添加…插件」那一行（PLAN-v20 K2，mac LauncherModel.pluginOffers，纯函数）：没添加的插件里，打的字对得上名字或关键词的——
/// 整个词打全了（后面还可以接别的，「awake 2小时」；中文常不打空格，以这个词开头也算；英文的词后面不能紧跟字母、数字：打 awakening 不算），
/// 或者打了一个词的开头：英文至少 4 个字母、中文至少 2 个字（「ca」「aw」不该冒出来）。目标 plugin-&lt;键&gt;，Enter 去设置里那张卡。
/// </summary>
public static class PluginOffers
{
    public const string Prefix = "plugin-";

    public static List<LauncherItem> For(string typed, IEnumerable<PluginInfo> plugins, IReadOnlySet<string> added)
    {
        var text = LauncherMatch.Fold(typed.Trim());
        var head = new string(text.TakeWhile(character => !char.IsWhiteSpace(character)).ToArray());
        if (head.Length < 2)
        {
            return new List<LauncherItem>();
        }

        var least = head.All(char.IsAscii) ? 4 : 2;
        return plugins.Where(plugin => !added.Contains(plugin.Key))
            .Where(plugin => new[] { plugin.Title }.Concat(plugin.Words).Select(LauncherMatch.Fold).Any(word =>
                (head.StartsWith(word, StringComparison.Ordinal) &&
                 (!word.All(char.IsAscii) || head.Length == word.Length || !char.IsAsciiLetterOrDigit(head[word.Length]))) ||
                (word.StartsWith(head, StringComparison.Ordinal) && head.Length >= least)))
            .Select(plugin => new LauncherItem
            {
                Kind = LauncherKind.Prompt,
                Target = Prefix + plugin.Key,
                Title = T("添加「{0}」插件", plugin.Title),
                Subtitle = plugin.Blurb,
                Note = T("插件"),
            })
            .ToList();
    }
}
