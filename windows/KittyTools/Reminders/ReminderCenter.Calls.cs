// 提醒的「开会、通话时」（PLAN-v45 块 7 复查，照 mac Reminders/ReminderCenter.swift「专注模式」那一节 + ReminderFocus.swift 第 ③ 段，mac 6e454d02 N6）。
// Windows 认不出专注模式，只认开会：别的程序正在用麦克风（MicrophoneUse 读系统隐私记录，本 App 自己录音不算），挂断后 25 秒才算开完。
// 设置 › 提醒「开会、通话时，到点的提醒」那一档（Core ReminderCalls）：
// - 只挂在顶部胶囊上（默认）：到点的（没开「开会、通话时也照常提醒」的）先压着——不弹、不响、不升方式、不催，顶部胶囊上挂一个
//   「reminder-held」活动（闹钟 + 几条，点开是卡片：知道了 / 稍后 N 分钟，同 mac 耳朵上那个）。提示不在顶部、胶囊上的提醒关着时挂不上，
//   改成照弹提示、不出声、不升方式、不催（mac 刘海岛没添加时）。
// - 先不提醒、开完再响：压着，什么都不挂。
// - 开完了（不再压着）：压着的照提示的样子弹一次、响一声（不升全屏、不进状态屏，mac B5）；锁着屏、在状态屏里、暂停着时等回来再弹。
// - 间隔提醒开会时照常往下数，到了点的同样压着、开完补一次，之后从处理的那一刻数；开完时已经出了它的时段的不补（PLAN-v57 R325，mac 06206deb：
//   原来期间不数、开完从头数，说一句语音输入就被当成开会，45 分钟从零开始）。顶部胶囊上一小时以内的倒数照常挂（mac B7）。
// 不常驻盯麦克风：到点那一刻现读一次；压着提醒时每 5 秒看一眼开完了没有，别的时候一下都不读（mac 是用得上才盯）。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class ReminderCenter
{
    /// <summary>顶部胶囊上「开会时压着的提醒」那个活动的编号（mac heldActivity）。</summary>
    private const string HeldActivity = "reminder-held";

    /// <summary>压着提醒时多久看一眼开完了没有（秒）：开完要等 25 秒，晚 5 秒弹出来无妨。</summary>
    private const double CallPollSeconds = 5;

    /// <summary>开会时到点、先压着的（按出现的顺序）：到点的、错过的。</summary>
    private static readonly List<string> HeldFired = new();
    private static readonly List<string> HeldMissed = new();

    /// <summary>上一次看的时候那一档（照常 / 挂胶囊 / 开完再响，Check 里更新）。</summary>
    private static string _callStyle = ReminderCalls.Normal;

    /// <summary>设置里那一档、挂不挂得上胶囊：变了才重看（设置每存一次都来）。</summary>
    private static string _callsSignature = string.Empty;

    private static DispatcherQueueTimer? _callPoll;

    /// <summary>正挂着的 + 开会时压着的：这些不再响、不再倒数。</summary>
    private static HashSet<string> Showing()
        => Firing.Concat(Missed).Concat(HeldFired).Concat(HeldMissed).ToHashSet(StringComparer.Ordinal);

    /// <summary>压着的挂得上顶部胶囊：胶囊上的提醒开着（NoticeHost.VisibleActivities 同样看它）。</summary>
    private static bool CanPin => SettingsService.Current.CapsuleReminder && Features.IsOn(Feature.Island);

    /// <summary>现在这一档（设成照常时不读麦克风的记录）。</summary>
    private static string CallStyle()
    {
        var settings = SettingsService.Current;
        if (ReminderCalls.Setting(settings.RemindersDuringCalls, settings.RemindersDuringFocus) == ReminderCalls.Normal)
        {
            return ReminderCalls.Normal;
        }

        return ReminderCalls.Effective(settings.RemindersDuringCalls, settings.RemindersDuringFocus, MicrophoneUse.InCall());
    }

    /// <summary>现读一次这一档、记下来，给出这会儿怎么算（Check 开头调）。</summary>
    private static (bool Holds, bool Silent, bool Rests) CallOutcome()
    {
        _callStyle = CallStyle();
        return ReminderCalls.Outcome(_callStyle, CanPin);
    }

    /// <summary>到点的先压着（只在这里认，各处都读它）。</summary>
    private static bool HeldHolds => ReminderCalls.Outcome(_callStyle, CanPin).Holds;

    /// <summary>这几条里照常出声、升方式、催的：挂不上胶囊、照弹的那一档里只有开了「开会、通话时也照常提醒」的。</summary>
    private static List<Reminder> Audible(IEnumerable<Reminder> reminders)
        => ReminderCalls.Audible(reminders, ReminderCalls.Outcome(_callStyle, CanPin).Silent);

    private static string CallsSignature()
    {
        var settings = SettingsService.Current;
        return $"{ReminderCalls.Setting(settings.RemindersDuringCalls, settings.RemindersDuringFocus)}|{CanPin}";
    }

    /// <summary>设置 › 提醒那一行下面的「现在：…」（mac FocusSection.status）：现读一次。</summary>
    public static string CallStatus() => ReminderCalls.Status(CallStyle(), CanPin);

    /// <summary>
    /// 开完了、压着的这会儿能弹了（Check 里、锁着屏 / 在状态屏里 / 暂停着时不调，回来那一下的 Check 再弹——mac 评审：结束时还锁着屏，
    /// 不在锁屏上响）：照提示的样子弹一次、响一声（mac B5）。放不放看 ReminderCalls.Released：间隔类要等不压着了才放，
    /// 此刻出了它的时段的不补响、从现在数。
    /// </summary>
    private static void ReleaseHeld((bool Holds, bool Silent, bool Rests) outcome, DateTime now)
    {
        if (HeldFired.Count == 0 && HeldMissed.Count == 0)
        {
            return;
        }

        var fired = ReminderCalls.Released(HeldFired, _list, outcome.Holds, outcome.Rests, now, Zone);
        var lost = ReminderCalls.Released(HeldMissed, _list, outcome.Holds, outcome.Rests, now, Zone);
        var freed = fired.Release.Concat(fired.Rested).Concat(lost.Release).Concat(lost.Rested).ToHashSet(StringComparer.Ordinal);
        if (freed.Count == 0)
        {
            return;
        }

        Log.Info($"reminder.release count={fired.Release.Count + lost.Release.Count} over={fired.Rested.Count + lost.Rested.Count}");
        foreach (var id in fired.Rested.Concat(lost.Rested))
        {
            Anchors[id] = now;
        }

        HeldFired.RemoveAll(freed.Contains);
        HeldMissed.RemoveAll(freed.Contains);
        Firing.AddRange(fired.Release);
        Missed.AddRange(lost.Release);
        PresentHeld();
        if (fired.Release.Count == 0 && lost.Release.Count == 0)
        {
            return;
        }

        var newly = fired.Release.Select(Find).OfType<Reminder>().ToList();
        if (newly.Count > 0)
        {
            _nags = 0;
            _quiet = false;
        }

        Sound(newly);
        Present();
        ScheduleNag();
    }

    /// <summary>
    /// 压着的挂到顶部胶囊上（mac presentHeld）：只在「只挂在顶部胶囊上」时——左边闹钟、右边几条，点开是卡片（知道了 / 稍后）；
    /// 单独一类（HeldReminder）：已经到点了，比倒数、保持唤醒、别的程序挂上来的都先露。
    /// 「开完再响」、挂不上、没有压着的时候收掉。
    /// </summary>
    private static void PresentHeld()
    {
        var fired = HeldFired.Select(Find).OfType<Reminder>().ToList();
        var lost = HeldMissed.Select(Find).OfType<Reminder>().ToList();
        if (!_running || _callStyle != ReminderCalls.Light || !HeldHolds || ReminderAlerts.Notice(fired, lost) is not { } notice)
        {
            NoticeHost.EndActivity(HeldActivity);
            return;
        }

        var actions = new List<NoticeAction> { new(T("知道了"), AcknowledgeHeld) };
        if (fired.Count > 0)
        {
            actions.Add(new NoticeAction(T("稍后 {0} 分钟", SnoozeMinutes), SnoozeHeld));
        }

        NoticeHost.SetActivity(new CapsuleActivity(HeldActivity, CapsuleActivityKind.HeldReminder, notice.Title, NoticeHost.AlarmGlyph)
        {
            Detail = notice.Detail ?? string.Empty,
            Reading = CapsuleReading.Fixed((fired.Count + lost.Count).ToString(CultureInfo.CurrentCulture)),
            Actions = actions.ToArray(),
        });
    }

    /// <summary>胶囊卡片上的「知道了」：压着的都算处理了（一次的拿掉、给「撤销」，间隔的从这一刻数）。</summary>
    private static void AcknowledgeHeld()
    {
        if (!_running)
        {
            return;
        }

        var handled = HeldFired.Concat(HeldMissed).ToList();
        Log.Info($"reminder.held-acknowledged count={handled.Count}");
        var shelf = new Shelf(new List<string>(), new List<string>(), HeldFired.ToList(), HeldMissed.ToList());
        HeldFired.Clear();
        HeldMissed.Clear();
        NoticeHost.EndActivity(HeldActivity);
        Finish(handled, shelf);
    }

    /// <summary>「稍后」：压着的到点的推 N 分钟（到点时还在开会就再压着），错过的算处理了。</summary>
    private static void SnoozeHeld()
    {
        if (!_running)
        {
            return;
        }

        var until = ReminderTime.FromUtc(DateTime.UtcNow.AddMinutes(SnoozeMinutes));
        Log.Info($"reminder.held-snoozed count={HeldFired.Count} minutes={SnoozeMinutes}");
        foreach (var id in HeldFired)
        {
            _state.Snoozed[id] = until;
        }

        var handled = HeldMissed.ToList();
        var shelf = new Shelf(new List<string>(), new List<string>(), null, HeldMissed.ToList());
        HeldFired.Clear();
        HeldMissed.Clear();
        NoticeHost.EndActivity(HeldActivity);
        Finish(handled, shelf);
    }

    /// <summary>压着提醒时每隔几秒看一眼开完了没有；没有压着的就不看（Check 末尾调）。</summary>
    private static void WatchCalls()
    {
        if (!_running || (HeldFired.Count == 0 && HeldMissed.Count == 0))
        {
            _callPoll?.Stop();
            return;
        }

        if (_callPoll is null)
        {
            _callPoll = CreateTimer(PollCalls);
            _callPoll.IsRepeating = true;
            _callPoll.Interval = TimeSpan.FromSeconds(CallPollSeconds);
        }

        if (!_callPoll.IsRunning)
        {
            _callPoll.Start();
        }
    }

    /// <summary>这一档变了（开完了、又开起来了）才重看一遍（mac focusChanged）。</summary>
    private static void PollCalls()
    {
        if (!_running || CallStyle() == _callStyle)
        {
            return;
        }

        Check();
        PresentHeld();
    }

    /// <summary>功能关掉：压着的都放下（同 mac stop），不再看。</summary>
    private static void StopCalls()
    {
        _callPoll?.Stop();
        HeldFired.Clear();
        HeldMissed.Clear();
        _callStyle = ReminderCalls.Normal;
        NoticeHost.EndActivity(HeldActivity);
    }
}
