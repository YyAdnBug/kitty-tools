// 提醒什么时候响（PLAN-v12 N6，照 mac Reminders/ReminderSchedule.swift），全是纯函数，单测锁住（ReminderTests）：
// - 一次 / 每周 / 每月：严格晚于某一刻的下一次（按当地钟表时间算：换了时区还是当地的 9 点；夏令时跳过的那个钟点取它后面最近的有效时刻，
//   重复的钟点取第一次）。
// - 间隔：从「锚点」起数 every 分钟，那一刻落在勾了的那天的时段里才算；落在时段外就是下一个时段开始再数 every 分钟。
//   锚点由 ReminderCenter 管：启动、离开电脑满 5 分钟回来（锁屏、睡眠、不碰键盘鼠标同一个标准）、暂停结束、点了「知道了」时设成那一刻；
//   退出不到 5 分钟又打开的接着原来的数（ReminderState.Counting，PLAN-v57 R325，mac 06206deb）。
// - Check：此刻哪几条该响、哪几条算错过（晚了超过 5 分钟）、下一次最早什么时候要再看。间隔类晚了也不补；正挂着的不重复响；
//   锁着屏、在状态屏里、暂停着（held）时一条都不响，等回来再看。开会不在这里管：间隔类照常往下数、到点照样给出来，压不压着由执行层定。一次 / 每周 / 每月都只算「上次处理到的那一刻」之后的。
// 时刻都是 UTC 的 DateTime，当地的日历用传进来的 TimeZoneInfo（单测用固定时区）。
namespace KittyTools.Core;

public static class ReminderMath
{
    /// <summary>
    /// 当地的墙上时刻 → UTC（同 mac bySettingHour 的 .nextTime / .first）：夏令时跳过的钟点取跳过之后的第一刻（2:30 → 3:00），
    /// 重复的钟点取第一次（夏令时那次，偏移大的那个；ConvertTimeToUtc 取的是标准时间那次，晚一小时）。时刻都是整分钟，逐分钟往后挪一定落在跳变那一刻。
    /// </summary>
    public static DateTime LocalToUtc(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        return zone.IsAmbiguousTime(local)
            ? DateTime.SpecifyKind(local - zone.GetAmbiguousTimeOffsets(local).Max(), DateTimeKind.Utc)
            : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>UTC → 当地（很久以前 / 很久以后的夹住，不抛）。</summary>
    public static DateTime Local(DateTime utc, TimeZoneInfo zone)
    {
        try
        {
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
        }
    }

    /// <summary>mac Calendar 的 weekday：1 = 周日 … 7 = 周六。</summary>
    public static int Weekday(DateTime local) => (int)local.DayOfWeek + 1;

    /// <summary>某一天（当地日期）的第几分钟；1440 = 第二天零点，再往后是第二天的第几分钟（跨过半夜的时段的结束）。</summary>
    public static DateTime Moment(int minutes, DateTime day, TimeZoneInfo zone)
        => LocalToUtc(day.Date.AddMinutes(Math.Clamp(minutes, 0, 2880)), zone);

    /// <summary>严格晚于 after 的下一次（一次 / 每周 / 每月）；间隔类走 NextFromAnchor，这里给 null。</summary>
    public static DateTime? NextAfter(ReminderSchedule schedule, DateTime after, TimeZoneInfo zone)
    {
        switch (schedule.Kind)
        {
            case ReminderSchedule.Once:
            {
                var date = ReminderTime.ToUtc(schedule.Date);
                return date > after ? date : null;
            }

            case ReminderSchedule.Weekly:
            {
                var start = Local(after, zone).Date;
                // 今天 + 后面 7 天：今天的时刻已经过了时，下周的同一天也在里面。
                for (var offset = 0; offset <= 7; offset++)
                {
                    var day = start.AddDays(offset);
                    if (!schedule.Days.Contains(Weekday(day)))
                    {
                        continue;
                    }

                    var at = Moment(schedule.Time, day, zone);
                    if (at > after)
                    {
                        return at;
                    }
                }

                return null;
            }

            case ReminderSchedule.Monthly:
            {
                var local = Local(after, zone);
                var month = new DateTime(local.Year, local.Month, 1);
                for (var offset = 0; offset <= 12; offset++)
                {
                    var first = month.AddMonths(offset);
                    var count = DateTime.DaysInMonth(first.Year, first.Month);
                    var at = Moment(schedule.Time, first.AddDays(Math.Min(schedule.Day, count) - 1), zone);
                    if (at > after)
                    {
                        return at;
                    }
                }

                return null;
            }

            default:
                return null;
        }
    }

    /// <summary>
    /// 间隔：从锚点数 every 分钟，那一刻落在某个时段里就是它；落在时段外，就是那之后第一个时段的开始 + every
    /// （时段比 every 还短、一次都响不了的跳过）。
    /// </summary>
    public static DateTime? NextFromAnchor(ReminderSchedule schedule, DateTime anchor, TimeZoneInfo zone)
    {
        if (schedule.Kind != ReminderSchedule.Interval)
        {
            return null;
        }

        var candidate = anchor.AddMinutes(schedule.Every);
        if (WindowContaining(schedule, candidate, zone) is not null)
        {
            return candidate;
        }

        var start = Local(candidate, zone).Date;
        for (var offset = 0; offset <= 8; offset++)
        {
            if (Window(schedule, start.AddDays(offset), zone) is not { } window || window.Start <= candidate)
            {
                continue;
            }

            var at = window.Start.AddMinutes(schedule.Every);
            if (at < window.End)
            {
                return at;
            }
        }

        return null;
    }

    /// <summary>date 落在哪个时段里（间隔类）：那天勾了、而且在 time…until 之间；跨过半夜的时段是前一天开始的，前一天的也看。</summary>
    public static (DateTime Start, DateTime End)? WindowContaining(ReminderSchedule schedule, DateTime date, TimeZoneInfo zone)
    {
        var day = Local(date, zone).Date;
        foreach (var start in new[] { day.AddDays(-1), day })
        {
            if (Window(schedule, start, zone) is { } window && window.Start <= date && date < window.End)
            {
                return window;
            }
        }

        return null;
    }

    /// <summary>某一天（当地日期）开始的时段；那天没勾给 null。结束早于开始的跨过半夜、结束在第二天（mac 0.10.1 U10）。</summary>
    private static (DateTime Start, DateTime End)? Window(ReminderSchedule schedule, DateTime day, TimeZoneInfo zone)
    {
        if (!schedule.Days.Contains(Weekday(day)))
        {
            return null;
        }

        var start = Moment(schedule.Time, day, zone);
        var end = Moment(schedule.Until > schedule.Time ? schedule.Until : schedule.Until + 1440, day, zone);
        return start < end ? (start, end) : null;
    }
}

/// <summary>每条开着的提醒已经处理到哪一刻，连着记下当时的时间规则（改了规则就从改的那一刻重新算）。时刻是 mac Date 秒数。</summary>
public sealed class ReminderMark
{
    public double At { get; set; }

    public ReminderSchedule Schedule { get; set; } = new();
}

/// <summary>退出的那一刻，和每条间隔提醒从哪一刻数起（连着当时的时间规则）：不到 5 分钟又打开就接着数（mac ReminderState.Counting）。</summary>
public sealed class ReminderCounting
{
    public double At { get; set; }

    public Dictionary<string, ReminderMark> Anchors { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>这台电脑自己的提醒状态（Settings.RemindersState，不导出、不同步）：每条处理到哪一刻、推到几点、暂停到几点。</summary>
public sealed class ReminderState
{
    public Dictionary<string, ReminderMark> Marks { get; set; } = new(StringComparer.Ordinal);

    /// <summary>点了「稍后」的：推到几点（到点照常响）。</summary>
    public Dictionary<string, double> Snoozed { get; set; } = new(StringComparer.Ordinal);

    /// <summary>「暂停全部提醒」到几点：这之前一条都不响，之后照「错过的」规矩补。</summary>
    public double? PausedUntil { get; set; }

    /// <summary>退出时间隔提醒数到哪儿：只在退出时写、打开时读一次就清掉；Reconciled 不带它。</summary>
    public ReminderCounting? Counting { get; set; }

    public ReminderState Copy() => new()
    {
        Marks = Copied(Marks),
        Snoozed = new Dictionary<string, double>(Snoozed, StringComparer.Ordinal),
        PausedUntil = PausedUntil,
        Counting = Counting is { } counting ? new ReminderCounting { At = counting.At, Anchors = Copied(counting.Anchors) } : null,
    };

    private static Dictionary<string, ReminderMark> Copied(Dictionary<string, ReminderMark> marks)
        => marks.ToDictionary(pair => pair.Key, pair => new ReminderMark { At = pair.Value.At, Schedule = pair.Value.Schedule.Copy() }, StringComparer.Ordinal);

    /// <summary>
    /// 重新打开时接着数（mac resumed，06206deb）：退出不到 gapSeconds（App 内更新、退出再打开）的，给每条接着的锚点——规则没变、退出时在数的才有，
    /// 别的从现在数；推到的时刻也都留着。关得更久（可能离开过）、没记下（闪退）、时钟往回调过的给 null：照旧从现在数。
    /// </summary>
    public Dictionary<string, DateTime>? Resumed(DateTime nowUtc, double gapSeconds, IReadOnlyList<Reminder> list)
    {
        var now = ReminderTime.FromUtc(nowUtc);
        if (Counting is not { } counting || counting.At > now || now - counting.At >= gapSeconds)
        {
            return null;
        }

        var anchors = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        foreach (var reminder in list.Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Interval))
        {
            if (counting.Anchors.TryGetValue(reminder.Id, out var mark) && mark.Schedule.SameAs(reminder.Schedule) && mark.At <= now)
            {
                anchors[reminder.Id] = ReminderTime.ToUtc(mark.At);
            }
        }

        return anchors;
    }

    public bool SameAs(ReminderState other)
        => PausedUntil.Equals(other.PausedUntil) && (Counting is null) == (other.Counting is null) && Snoozed.Count == other.Snoozed.Count &&
           Snoozed.All(pair => other.Snoozed.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value)) &&
           Marks.Count == other.Marks.Count &&
           Marks.All(pair => other.Marks.TryGetValue(pair.Key, out var mark) && mark.At.Equals(pair.Value.At) &&
                             mark.Schedule.SameAs(pair.Value.Schedule));

    /// <summary>这几条的记录（处理到哪一刻、推到几点）：撤销「知道了」时原样放回（PLAN-v29 E2，mac ReminderState.records，4322f41d）。</summary>
    public ReminderState Records(IReadOnlySet<string> ids)
    {
        var copy = Copy();
        return new ReminderState
        {
            Marks = copy.Marks.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Snoozed = copy.Snoozed.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
        };
    }

    /// <summary>放回 Records 存下的、ids 里那几条的记录（推后过的连推到的时刻一起回来，不然回到原来的时刻、当场就响）。</summary>
    public ReminderState Restoring(ReminderState part, IReadOnlySet<string> ids)
    {
        var next = Copy();
        foreach (var (id, mark) in part.Marks.Where(pair => ids.Contains(pair.Key)))
        {
            next.Marks[id] = new ReminderMark { At = mark.At, Schedule = mark.Schedule.Copy() };
        }

        foreach (var (id, at) in part.Snoozed.Where(pair => ids.Contains(pair.Key)))
        {
            next.Snoozed[id] = at;
        }

        return next;
    }

    /// <summary>时钟往回调多少秒以内不算（对时的几秒、几十秒；PLAN-v26 E1，同 mac 0.10.1 E5）。</summary>
    public const double ClockSlack = 60;

    /// <summary>暂停最远到哪（秒）：「暂停到明天」到明天第一个时段开始，不会超过后天零点。</summary>
    public const double MaxPause = 2 * 86_400;

    /// <summary>
    /// 系统时间变了：只收明显往回调过的（E5）——记在「将来」超过 ClockSlack 的处理时刻收回到现在（差几秒的对时不动，免得刚响过的又响一次）；
    /// 推到的时刻超过 maxSnooze（实际能推到的最远）才截回那么远，正常推后的一律不动；暂停超过 MaxPause 才截回。
    /// </summary>
    public ReminderState PulledBack(DateTime nowUtc, double maxSnooze)
    {
        var now = ReminderTime.FromUtc(nowUtc);
        var next = Copy();
        foreach (var mark in next.Marks.Values.Where(mark => mark.At > now + ClockSlack))
        {
            mark.At = now;
        }

        foreach (var id in next.Snoozed.Keys.ToList().Where(id => next.Snoozed[id] > now + maxSnooze))
        {
            next.Snoozed[id] = now + maxSnooze;
        }

        if (next.PausedUntil is { } paused && paused > now + MaxPause)
        {
            next.PausedUntil = now + MaxPause;
        }

        return next;
    }

    /// <summary>暂停到点了（E6）：清掉、返回 true——间隔提醒从这一刻重新数（暂停期间它们不攒，同离开电脑）。</summary>
    public bool EndPause(DateTime nowUtc)
    {
        if (PausedUntil is not { } paused || paused > ReminderTime.FromUtc(nowUtc))
        {
            return false;
        }

        PausedUntil = null;
        return true;
    }
}

public static class ReminderCheck
{
    /// <summary>晚了多久以内照常响；再晚算错过、合成一条告诉你。</summary>
    public static readonly TimeSpan LateLimit = TimeSpan.FromMinutes(5);

    /// <summary>离开电脑多少秒算休息过了：锁屏、睡眠、没碰键盘鼠标同一个标准，退出再打开也按它（mac awayAfter）。</summary>
    public const double AwaySeconds = 5 * 60;

    public sealed class Result
    {
        public List<string> Fire { get; } = new();

        public List<string> Missed { get; } = new();

        public DateTime? Next { get; set; }

        /// <summary>过了点、此刻又不在它的时段里的间隔类（E6）：不响，执行层从现在重新数、交给下一个时段。</summary>
        public List<string> Rested { get; } = new();
    }

    /// <summary>
    /// 提醒全暂停着、这一条一次的到点早于暂停结束（mac 2027-01-01，PLAN-v76 R520）：到点不会响，要到那之后才响。pausedUntilUtc null = 没暂停。
    /// </summary>
    public static bool WaitsForPause(ReminderSchedule schedule, DateTime? pausedUntilUtc)
        => pausedUntilUtc is { } until && schedule.Kind == ReminderSchedule.Once && ReminderTime.ToUtc(schedule.Date) < until;

    /// <summary>没设时段的「暂停到明天」到几点（一天里的第几分钟）。</summary>
    public const int Morning = 8 * 60;

    /// <summary>
    /// 「暂停到明天」暂停到哪一刻（E6，同 mac pauseUntilTomorrow）：明天第一个时段开始；半夜 0:00 之后、今天第一个时段还没到时点的，
    /// 是今天的那一刻。某一天的第一个时段 = 开着的、那天勾了的、设了时段（不是全天）的间隔提醒里最早的开始；一条都没有就是 8:00。
    /// </summary>
    public static DateTime PauseUntilTomorrow(IReadOnlyList<Reminder> list, DateTime nowUtc, TimeZoneInfo zone)
    {
        var today = ReminderMath.Local(nowUtc, zone).Date;
        foreach (var day in new[] { today, today.AddDays(1) })
        {
            var weekday = ReminderMath.Weekday(day);
            var starts = list
                .Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Interval &&
                                   reminder.Schedule.WindowMinutes() < 1440 && reminder.Schedule.Days.Contains(weekday))
                .Select(reminder => reminder.Schedule.Time)
                .ToList();
            var at = ReminderMath.Moment(starts.Count > 0 ? starts.Min() : Morning, day, zone);
            if (at > nowUtc)
            {
                return at;
            }
        }

        return ReminderMath.Moment(0, today.AddDays(1), zone);
    }

    /// <summary>每条该什么时候响：推过的按推到的时刻；间隔按锚点；一次 / 每周 / 每月按上一次处理到的那一刻往后算。</summary>
    public static DateTime? Due(Reminder reminder, ReminderState state, IReadOnlyDictionary<string, DateTime> anchors, TimeZoneInfo zone)
    {
        if (state.Snoozed.TryGetValue(reminder.Id, out var snoozed))
        {
            return ReminderTime.ToUtc(snoozed);
        }

        if (reminder.Schedule.Kind == ReminderSchedule.Interval)
        {
            return anchors.TryGetValue(reminder.Id, out var anchor) ? ReminderMath.NextFromAnchor(reminder.Schedule, anchor, zone) : null;
        }

        return state.Marks.TryGetValue(reminder.Id, out var mark)
            ? ReminderMath.NextAfter(reminder.Schedule, ReminderTime.ToUtc(mark.At), zone)
            : null;
    }

    /// <summary>
    /// 此刻的检查。关着的、正挂着的不算；held（锁着屏、在状态屏里、暂停着）时一条都不响也不算错过；away（5 分钟没碰键盘鼠标）时
    /// 间隔类（没推过的）不响也不等，回来重设锚点再数；间隔类晚了不算错过，但过了点、此刻已经出了它的时段的不补响、交给下一个时段
    /// （晚了 LateLimit 以内的照响：计时器本来就晚一点醒，17:59 该响的 18:00:01 才看到不算出了时段，mac 06206deb）。
    /// 开会、通话不在这里管：间隔类照常往下数、到点照样给出来，压不压着由执行层按 ReminderCalls.HeldBack 定。
    /// </summary>
    public static Result Check(
        IReadOnlyList<Reminder> list, ReminderState state, IReadOnlyDictionary<string, DateTime> anchors, IReadOnlySet<string> showing,
        DateTime nowUtc, TimeZoneInfo zone, bool held = false, bool away = false)
    {
        var result = new Result();
        foreach (var reminder in list.Where(reminder => reminder.IsOn && !showing.Contains(reminder.Id)))
        {
            var isInterval = reminder.Schedule.Kind == ReminderSchedule.Interval;
            if (isInterval && away && !state.Snoozed.ContainsKey(reminder.Id))
            {
                continue;
            }

            if (Due(reminder, state, anchors, zone) is not { } due)
            {
                continue;
            }

            if (due > nowUtc)
            {
                result.Next = result.Next is { } next && next < due ? next : due;
            }
            else if (held)
            {
                continue;
            }
            else if (isInterval && !state.Snoozed.ContainsKey(reminder.Id) && nowUtc - due > LateLimit &&
                     ReminderMath.WindowContaining(reminder.Schedule, nowUtc, zone) is null)
            {
                // 过了点、已经出了时段（从状态屏出来、时钟往前跳、醒得晚）：不在时段外补响，从现在数（E6）
                result.Rested.Add(reminder.Id);
                if (ReminderMath.NextFromAnchor(reminder.Schedule, nowUtc, zone) is { } next)
                {
                    result.Next = result.Next is { } soonest && soonest < next ? soonest : next;
                }
            }
            else if (nowUtc - due <= LateLimit || isInterval)
            {
                result.Fire.Add(reminder.Id);
            }
            else
            {
                result.Missed.Add(reminder.Id);
            }
        }

        return result;
    }

    /// <summary>
    /// 列表变了之后把状态跟上：开着的提醒没有记录（新加的、刚打开的）或者时间规则改了的，从 now 重新算、推到的时刻作废；
    /// 关掉的、删掉的连记录带推到的时刻一起去掉。
    /// </summary>
    public static ReminderState Reconciled(ReminderState state, IReadOnlyList<Reminder> list, DateTime nowUtc)
    {
        var next = new ReminderState { PausedUntil = state.PausedUntil };
        foreach (var reminder in list.Where(reminder => reminder.IsOn))
        {
            if (state.Marks.TryGetValue(reminder.Id, out var mark) && mark.Schedule.SameAs(reminder.Schedule))
            {
                next.Marks[reminder.Id] = new ReminderMark { At = mark.At, Schedule = mark.Schedule.Copy() };
                if (state.Snoozed.TryGetValue(reminder.Id, out var snoozed))
                {
                    next.Snoozed[reminder.Id] = snoozed;
                }
            }
            else
            {
                next.Marks[reminder.Id] = new ReminderMark { At = ReminderTime.FromUtc(nowUtc), Schedule = reminder.Schedule.Copy() };
            }
        }

        return next;
    }

    /// <summary>时间规则变了的（新旧列表里同一个 id、规则不一样）：正挂着的要撤下来。</summary>
    public static HashSet<string> Rescheduled(IReadOnlyList<Reminder> old, IReadOnlyList<Reminder> current)
    {
        var before = new Dictionary<string, ReminderSchedule>(StringComparer.Ordinal);
        foreach (var reminder in old)
        {
            before.TryAdd(reminder.Id, reminder.Schedule);
        }

        return current.Where(reminder => before.TryGetValue(reminder.Id, out var schedule) && !schedule.SameAs(reminder.Schedule))
            .Select(reminder => reminder.Id)
            .ToHashSet(StringComparer.Ordinal);
    }
}

/// <summary>到点之后怎么摆（mac ReminderCenter 里的静态函数）。</summary>
public static class ReminderAlerts
{
    /// <summary>几条一起到点时用哪种方式：最显眼的那条；正在录屏录音时一律轻提醒。</summary>
    public static string Alert(IEnumerable<Reminder> reminders, bool recording)
        => recording ? Reminder.Light : reminders.Select(reminder => reminder.Alert).OrderByDescending(Rank).FirstOrDefault() ?? Reminder.Light;

    public static int Rank(string alert) => alert switch
    {
        Reminder.Glow => 1,
        Reminder.Full => 2,
        Reminder.Status => 3,
        _ => 0,
    };

    /// <summary>全屏多久自己收：有一条要「点了才收」就点了才收，否则取最长的；不是全屏的那几条（含进不去状态屏、退成全屏的）不算。</summary>
    public static int FullSeconds(IEnumerable<Reminder> reminders)
    {
        var seconds = reminders.Where(reminder => reminder.Alert == Reminder.Full).Select(reminder => reminder.FullSeconds).ToList();
        return seconds.Count == 0 || seconds.Contains(0) ? 0 : seconds.Max();
    }

    /// <summary>全屏上「稍后」的几个选项：设置里定的那个 + 15 分钟 + 1 小时，去重、从小到大。</summary>
    public static IReadOnlyList<int> SnoozeChoices(int minutes) => new[] { minutes, 15, 60 }.Distinct().Order().ToList();

    /// <summary>
    /// 实际能推到的最远（分钟，E5）：全屏上最多推 60 分钟，再算 5 分钟的余量（mac farthestSnooze 65 分钟）。
    /// 时钟往回调时只把超过它的截回来。
    /// </summary>
    public const int FarthestSnoozeMinutes = 65;

    /// <summary>
    /// 全屏自己收起时还要挂在提示上等处理的（E7）：出来的这 shownSeconds 秒里没人碰过键盘鼠标（空闲得比它还久）、或者人不在（锁着屏）时，
    /// 不是间隔类的那几条；有人碰过、或者全是间隔类，是空的（都算知道了；「休息眼睛」照做的人正好不碰键鼠）。
    /// </summary>
    public static List<string> Unattended(
        IEnumerable<string> ids, IReadOnlyList<Reminder> list, double idleSeconds, double shownSeconds, bool away)
        => away || idleSeconds >= shownSeconds
            ? ids.Where(id => list.FirstOrDefault(reminder => reminder.Id == id)?.Schedule.Kind != ReminderSchedule.Interval).ToList()
            : new List<string>();

    /// <summary>
    /// 提示上那一条写什么：到点的标题连在一起（只有一条时带它的说明），错过的写在详情里；只有错过的时
    /// 「错过了提醒：喝水」/「错过了 3 个提醒」+ 是哪几个。都没有给 null。
    /// </summary>
    public static (string Title, string? Detail)? Notice(IReadOnlyList<Reminder> fired, IReadOnlyList<Reminder> missed)
    {
        // 示例提醒没改过的按界面语言显示（Reminders.DisplayTitle，PLAN-v37 E）
        var lostTitles = L10n.List(missed.Select(Reminders.DisplayTitle));
        if (fired.Count == 0)
        {
            if (missed.Count == 0)
            {
                return null;
            }

            return missed.Count == 1
                ? (T("错过了提醒：{0}", Reminders.DisplayTitle(missed[0])), Reminders.DisplayDetail(missed[0]))
                : (T("错过了 {0} 个提醒", missed.Count), lostTitles);
        }

        var detail = fired.Count == 1 ? Reminders.DisplayDetail(fired[0]) : null;
        if (missed.Count > 0)
        {
            var line = T("还错过了：{0}", lostTitles);
            detail = detail is null ? line : L10n.Clauses(new[] { detail, line });
        }

        return (string.Join(" · ", fired.Select(Reminders.DisplayTitle)), detail);
    }
}

/// <summary>
/// 提醒边框的渐变和呼吸（PLAN-v12 第 7 批，照 mac ReminderGlow）：贴着屏幕边那头 0.85、往里 Depth 淡到 0（线性，同 CAGradientLayer）；
/// 出现先淡入 FadeIn 秒，之后透明度在 1 和 0.35 之间来回（单程 1.2 s、缓入缓出），减弱动态效果时只亮着。
/// </summary>
public static class ReminderGlowCurve
{
    public const double Depth = 28;
    public const double EdgeAlpha = 0.85;
    public const double Breath = 1.2;
    public const double Dimmest = 0.35;

    /// <summary>离屏幕边 distance 个像素（像素中心）的那一行的不透明度；depth 是这条的厚度（像素）。</summary>
    public static double Alpha(int distance, int depth)
        => depth <= 0 ? 0 : EdgeAlpha * Math.Clamp(1 - (distance + 0.5) / depth, 0, 1);

    /// <summary>出现后 seconds 秒时整条的透明度（0–1）。</summary>
    public static double Opacity(double seconds, bool reduced)
    {
        var fade = MotionCurves.FadeInSeconds;
        if (seconds < fade)
        {
            return Math.Max(0, seconds / fade);
        }

        if (reduced)
        {
            return 1;
        }

        var phase = (seconds - fade) / Breath % 2;
        var progress = phase <= 1 ? phase : 2 - phase;
        var eased = (1 - Math.Cos(Math.PI * progress)) / 2;
        return 1 - (1 - Dimmest) * eased;
    }
}
