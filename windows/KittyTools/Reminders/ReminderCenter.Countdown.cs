// 一小时以内的提醒倒数挂在顶部胶囊上（PLAN-v34 D3，mac ReminderCenter.updateCountdown / postpone / nextOnce，40895f7e；胶囊上的写法 0b1a6184、拍板 C1 C4）。
// 每次 Check 都看一遍：开着、没挂着、还没到点的一次性提醒里最近的那条（推过的按推到的时刻），一小时以内就挂上倒数（左边闹钟、右边剩多久，
// 胶囊上十分钟以上只写分钟、最后十分钟走秒、最后一分钟强调色，规则在 Core CapsuleActivities），还早就把「该开始倒数的那一刻」交回 Check 当下一次醒来。
// 卡片上「提前结束」= 当它到点、点了「知道了」（一次性的从列表里拿掉，底部给「撤销」）；「推后 5 分钟」= 从原来要响的那一刻往后推。
// 暂停着（托盘「暂停提醒」）时不倒数，同 mac。挂不挂得出来（提示在不在顶部、设置里的开关）NoticeHost 自己看。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class ReminderCenter
{
    private const string CountdownActivity = "reminder-countdown";

    /// <summary>一小时以内要响的那条挂上倒数（没有就收掉）；还早时返回该开始倒数的那一刻（Check 把它算进下一次醒来）。</summary>
    private static DateTime? UpdateCountdown(DateTime now)
    {
        var showing = Firing.Concat(Missed).ToHashSet(StringComparer.Ordinal);
        var next = PausedUntil is not null
            ? default
            : _list.Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Once && !showing.Contains(reminder.Id))
                .Select(reminder => (Reminder: reminder, At: ReminderCheck.Due(reminder, _state, Anchors, Zone)))
                .Where(item => item.At is { } at && at > now)
                .OrderBy(item => item.At)
                .FirstOrDefault();
        if (next.Reminder is not { } reminder || next.At is not { } due)
        {
            NoticeHost.EndActivity(CountdownActivity);
            return null;
        }

        var start = due.AddSeconds(-CapsuleActivities.ReminderWindowSeconds);
        if (start > now)
        {
            NoticeHost.EndActivity(CountdownActivity);
            return start;
        }

        var id = reminder.Id;
        NoticeHost.SetActivity(new CapsuleActivity(CountdownActivity, CapsuleActivityKind.Reminder, Reminders.DisplayTitle(reminder), NoticeHost.AlarmGlyph)
        {
            Detail = Core.L10n.Id("reminders.countdownAt", "{0} 提醒", Core.L10n.Id("time.hourMinute", "{0:H:mm}", due.ToLocalTime())),
            // 胶囊左边画这条提醒的表情（mac 耳朵上是它的图标；没选表情时照旧闹钟，PLAN-v45 §8）
            Emoji = reminder.Symbol.Length > 0 ? reminder.Symbol : null,
            Reading = CapsuleReading.Until(due),
            Actions = new[]
            {
                new NoticeAction(T("提前结束"), () => FinishEarly(id)),
                new NoticeAction(T("推后 5 分钟"), () => Postpone(id)),
            },
        });
        return null;
    }

    /// <summary>倒数上的「提前结束」：当它到点了、点了「知道了」（一次性的拿掉，底部给「撤销」，mac finish(undo: Shelf())）。</summary>
    private static void FinishEarly(string id)
    {
        if (_running && Find(id) is not null)
        {
            Finish(new[] { id }, new Shelf(new List<string>(), new List<string>()));
        }
    }

    /// <summary>倒数上的「推后 5 分钟」：从它原来要响的那一刻往后推（mac postpone）。</summary>
    private static void Postpone(string id)
    {
        if (!_running || Find(id) is not { } reminder || ReminderCheck.Due(reminder, _state, Anchors, Zone) is not { } due)
        {
            return;
        }

        _state.Snoozed[id] = ReminderTime.FromUtc(due.AddSeconds(CapsuleActivities.PostponeSeconds));
        SaveState();
        Check();
    }
}
