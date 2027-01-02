// 提醒的执行层（PLAN-v12 N6，照 mac Reminders/ReminderCenter.swift）：只挂一个计时器，指向最近要响的那一刻；醒来、解锁、改系统时间、
// 列表变了、退出状态屏时重新看一遍（Core 的 ReminderCheck.Check）。到点的挂在屏幕顶部的提示上直到处理（NoticeHost.Pin），
// 几条同时到点合成一条，错过的（晚了超过 5 分钟：睡着、锁着屏、App 没开）合成一条「错过了 N 个提醒」。
// 「知道了」（或提示上的 ×）：一次的从列表里删掉，间隔的从这一刻重新数；「稍后」推 N 分钟（设置 › 提醒）。
// 间隔提醒离开电脑满 5 分钟算休息过了，回来重新数：有开着的间隔提醒时每分钟看一眼空闲了多久，没有就不看；锁屏、睡眠、熄屏从最后一次
// 碰键盘鼠标算起，同一个标准（PLAN-v57 R325，mac 06206deb：原来不论多短都算，锁一下屏、合一下盖子就从头数）——不到 5 分钟的接着原来的数，
// 期间到点的回来就响，推到的时刻也留着。
// 方式：几条一起到点时按最显眼的那条（状态屏 > 全屏 > 边框 > 轻提醒）；轻提醒挂在提示上，边框 = 四边的光 + 提示，全屏 = ReminderScreen，
// 进入状态屏 = 到点直接进那个状态、算处理了（进不去时退成全屏、写原因）。正在录屏、录音时全都降成轻提醒、也不出声；
// 在状态屏里、锁着屏、暂停着时一条都不响，退出 / 解锁 / 到时间后再看。
// 声音：提示音（Windows 的通知声；mac 的 14 种提示音名照存）或朗读标题，只响一声。催促：挂着没理的，每隔 N 分钟再响一声、提示晃一下，
// 第 3 次换成全屏，之后不再催。
// 状态（每条处理到哪一刻、推到几点、暂停到几点）存在 Settings.RemindersState：这台电脑自己的，不导出、不同步；间隔的锚点在内存里，退出时记一份
// （ReminderState.Counting），不到 5 分钟又打开（App 内更新、退出再开）接着数，更久的从打开那一刻重新数（mac 06206deb）。
// 起停跟着功能开关（ShellRuntime.ApplyFeatures）；关掉时挂着的收掉，数据和状态不动。
// ponytail: 已经出来的边框 / 全屏，之后才开始录屏的不收（会录进去）；要的话在录屏开始时调一次 Present。
// 撤销「知道了」（PLAN-v29 E2，mac 4322f41d C3）：「知道了」/ × / 全屏里 Enter、Esc 拿掉了一次性的，顶部提示「已从列表里拿掉」带「撤销」，
// 原样放回原处（连处理进度、推到的时刻），原样挂回去（不出声、不升方式）；几条一起拿掉的一次全回来。倒数完自己收起、进了状态屏算处理的不给。
// 挂着的那条也给托盘用（CurrentNotice / Acknowledge / Snooze，mac issue #51：边框亮着、提示看不见时总还有一条路关掉）。
// 开会、通话时（PLAN-v45 块 7 复查，mac 6e454d02 N6）：别的程序正在用麦克风时，到点的提醒照设置 › 提醒「开会、通话时」那一档出——
// 压着、只挂在顶部胶囊上 / 开完再响，挂不上胶囊时照弹、不出声；开完（挂断 25 秒后）压着的照提示的样子弹一次。在 ReminderCenter.Calls.cs。
// 熄屏（没锁）时边框同锁屏一样先收起，亮屏再亮（mac 0.11.0 设置焕新 5b E2；GUID_CONSOLE_DISPLAY_STATE）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class ReminderCenter
{
    private static bool _running;
    private static List<Reminder> _list = new();
    private static string _signature = string.Empty;
    private static ReminderState _state = new();
    private static readonly Dictionary<string, DateTime> Anchors = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ReminderSchedule> AnchorRules = new(StringComparer.Ordinal);
    private static readonly List<string> Firing = new();
    private static readonly List<string> Missed = new();
    private static string _mode = Reminder.Light;
    private static string? _note;
    private static int _nags;
    private static bool _locked;
    private static bool _away;

    /// <summary>锁屏、睡眠、熄屏时人是从哪一刻离开的（那时最后一次碰键盘鼠标的时刻，UTC）：回来时离开满 5 分钟才算休息过（CameBack）。</summary>
    private static DateTime? _leftAt;
    private static DispatcherQueueTimer? _wake;
    private static DispatcherQueueTimer? _idlePoll;
    private static DispatcherQueueTimer? _nagTimer;

    private static TimeZoneInfo Zone => TimeZoneInfo.Local;

    /// <summary>「稍后」推几分钟（设置 › 提醒；托盘「稍后 N 分钟」也用，PLAN-v29 E3）。</summary>
    public static int SnoozeMinutes
        => Reminders.SnoozeChoices.Contains(SettingsService.Current.RemindersSnoozeMinutes)
            ? SettingsService.Current.RemindersSnoozeMinutes
            : Reminders.SnoozeChoices[0];

    private static bool IsRecording => RecordingHost.IsRecording || AudioHost.IsRecording;

    /// <summary>设置里的列表（收拾过；没存过是示例）。</summary>
    public static List<Reminder> List => Reminders.Load(SettingsService.Current.Reminders);

    public static void Start()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        _list = List;
        _signature = Signature(SettingsService.Current.Reminders);
        _state = SettingsService.Current.RemindersState?.Copy() ?? new ReminderState();
        SettingsService.Changed += OnSettingsChanged;
        StatusScreenHost.Exited += Recheck;
        if (SettingsService.Current.Reminders is not null)
        {
            // 自己选过的提示音文件，没有提醒在用的清掉（PLAN-v16 E2）
            // 其他 App 发来的提示选的那一声也留着（PLAN-v45，同 mac）
            ReminderSound.Purge(_list.Select(reminder => reminder.Chime).Append(SettingsService.Current.ExternalSound ?? string.Empty));
        }

        _callsSignature = CallsSignature();
        WatchDisplay();
        ResumeCounting(DateTime.UtcNow);
        Reconcile();
        Check();
        Log.Info($"reminder.start count={_list.Count} on={_list.Count(reminder => reminder.IsOn)}");
    }

    /// <summary>功能关掉：计时、监听都停，挂着的收掉；状态留着，打开后接着算（错过的照样告诉你）。</summary>
    public static void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        NoticeHost.EndActivity(CountdownActivity);
        StopCalls();
        StopDisplayWatch();
        SettingsService.Changed -= OnSettingsChanged;
        StatusScreenHost.Exited -= Recheck;
        _wake?.Stop();
        _idlePoll?.Stop();
        _idlePoll = null;
        ReminderSound.Stop();
        if (Firing.Count > 0 || Missed.Count > 0)
        {
            NoticeHost.Unpin();
        }

        HideSurfaces();
        Firing.Clear();
        Missed.Clear();
        Anchors.Clear();
        AnchorRules.Clear();
        _locked = false;
        _away = false;
        _leftAt = null;
    }

    /// <summary>
    /// 打开时间隔提醒从哪儿数（mac start）：退出不到 5 分钟又打开（App 内更新、退出再开）的接着原来的数、推到的时刻留着；更久的、闪退的从现在数。
    /// 记着的那份读一次就清。
    /// </summary>
    private static void ResumeCounting(DateTime now)
    {
        var resumed = _state.Resumed(now, ReminderCheck.AwaySeconds, _list);
        if (resumed is null)
        {
            RestartIntervals(now);
        }
        else
        {
            foreach (var reminder in _list.Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Interval))
            {
                Anchors[reminder.Id] = resumed.TryGetValue(reminder.Id, out var anchor) ? anchor : now;
                AnchorRules[reminder.Id] = reminder.Schedule.Copy();
            }

            Log.Info($"reminder.resumed count={resumed.Count}");
        }

        if (_state.Counting is not null)
        {
            _state.Counting = null;
            SaveState();
        }
    }

    /// <summary>
    /// 退出时（ShellRuntime.FinishSession：托盘退出、更新重开、关机）记下间隔提醒数到哪儿：不到 5 分钟又打开就接着数（mac rememberCounting）。
    /// 人已经离开了的不记（回来本来就要重新数）。
    /// </summary>
    public static void RememberCounting()
    {
        if (!_running || _away || _leftAt is not null)
        {
            return;
        }

        _state.Counting = new ReminderCounting
        {
            At = ReminderTime.FromUtc(DateTime.UtcNow),
            Anchors = Anchors.Where(pair => AnchorRules.ContainsKey(pair.Key)).ToDictionary(
                pair => pair.Key,
                pair => new ReminderMark { At = ReminderTime.FromUtc(pair.Value), Schedule = AnchorRules[pair.Key].Copy() },
                StringComparer.Ordinal),
        };
        SaveState();
    }

    // ---- 外面调的

    /// <summary>状态屏退出后：在里面时收着的再摆出来（Present 在状态屏里不摆），在里面时到点的这会儿再看。</summary>
    public static void Recheck()
    {
        if (_running && (Firing.Count > 0 || Missed.Count > 0))
        {
            Present();
        }

        Check();
    }

    /// <summary>
    /// 暂停全部提醒到 untilUtc（托盘，null = 恢复）：这期间一条都不响，之后晚了 5 分钟以内照常响、更晚的合成「错过了」。
    /// 自己点「恢复」同暂停到点：间隔类从这一刻重新数（mac pause，E6）——不然暂停前数到一半的、暂停里过了点的当场就响。
    /// </summary>
    public static void Pause(DateTime? untilUtc)
    {
        if (!_running)
        {
            return;
        }

        _state.PausedUntil = untilUtc is { } until ? ReminderTime.FromUtc(until) : null;
        Log.Info($"reminder.pause on={untilUtc is not null} minutes={(untilUtc is { } end ? (end - DateTime.UtcNow).TotalMinutes : 0):F0}");
        if (untilUtc is null)
        {
            RestartIntervals(DateTime.UtcNow);
        }

        SaveState();
        Check();
    }

    /// <summary>暂停到几点（还在暂停才有，UTC）。</summary>
    public static DateTime? PausedUntil
        => _state.PausedUntil is { } paused && ReminderTime.ToUtc(paused) > DateTime.UtcNow ? ReminderTime.ToUtc(paused) : null;

    /// <summary>「暂停到明天」暂停到哪一刻：明天第一个时段开始，没设时段的到 8:00（PLAN-v26 E1，mac 0.10.1 E6）。</summary>
    public static DateTime PauseUntilTomorrow() => ReminderCheck.PauseUntilTomorrow(_list, DateTime.UtcNow, Zone);

    /// <summary>下一条要响的是哪条、几点（托盘「下一个」）；正挂着的不算，暂停着时间隔类不列、推后过的也不列（暂停结束重新数、推后的作废，E6）。</summary>
    public static (Reminder Reminder, DateTime At)? NextUp()
    {
        var now = DateTime.UtcNow;
        var showing = Showing();
        var paused = PausedUntil is not null;
        return _list.Where(reminder => reminder.IsOn && !showing.Contains(reminder.Id) &&
                                       !(paused && reminder.Schedule.Kind == ReminderSchedule.Interval))
            .Select(reminder => (Reminder: reminder, At: ReminderCheck.Due(reminder, _state, Anchors, Zone)))
            .Where(item => item.At is { } at && at > now)
            .OrderBy(item => item.At)
            .Select(item => ((Reminder Reminder, DateTime At)?)(item.Reminder, item.At!.Value))
            .FirstOrDefault();
    }

    /// <summary>加一条（启动器一句话建、托盘「N 分钟后提醒我」）：存进设置，执行层看着设置变化自己跟上。</summary>
    public static void Add(Reminder reminder)
    {
        var settings = SettingsService.Current;
        settings.Reminders = Reminders.Adding(reminder, Reminders.Load(settings.Reminders));
        SettingsService.Save();
        Log.Info($"reminder.added kind={reminder.Schedule.Kind}");
    }

    /// <summary>
    /// 加一条并说一句（mac AppDelegate.addReminder，REVIEW R100）：满 50 条说「提醒已经满了」、不加；加上了说「提醒建好了」带「编辑」，
    /// 点了打开设置里那一条。启动器一句话建、托盘「N 分钟后提醒我」都走它。提醒全暂停着、这一条在暂停结束之前（PLAN-v76 R520）：
    /// 到点不会响，说清到什么时候、能当场「恢复提醒」。
    /// </summary>
    public static bool AddAndAnnounce(Reminder reminder)
    {
        if (Reminders.Load(SettingsService.Current.Reminders).Count >= Reminders.MaxCount)
        {
            NoticeHost.Show(T("提醒已经满了"), T("最多 {0} 条，先到 设置 › 提醒 里删掉几条", Reminders.MaxCount), NoticeTone.Warning);
            return false;
        }

        Add(reminder);
        var id = reminder.Id;
        var edit = new NoticeAction(T("编辑"), () => ShellRuntime.Instance?.OpenReminder(id));
        if (PausedUntil is { } until && ReminderCheck.WaitsForPause(reminder.Schedule, until))
        {
            NoticeHost.ShowWith(PauseTitle(until), T("「{0}」建好了，要到那之后才响", Reminders.DisplayTitle(reminder)), NoticeTone.Warning,
                Glyphs.AlarmFilled, null, new NoticeAction(T("恢复提醒"), Resume), edit);
            return true;
        }

        NoticeHost.Show(T("提醒建好了"), Reminders.ScheduleSummary(reminder.Schedule, DateTime.UtcNow, TimeZoneInfo.Local) + " · " + Reminders.DisplayTitle(reminder),
            NoticeTone.Success, edit);
        return true;
    }

    /// <summary>「提醒暂停到 15:30」「提醒暂停到明天 8:00」（PLAN-v40 R204）：暂停的那一下、暂停着时又建了一条到不了点的。</summary>
    public static string PauseTitle(DateTime untilUtc)
    {
        var local = untilUtc.ToLocalTime();
        return local.Date == DateTime.Today ? T("提醒暂停到 {0:H:mm}", local) : T("提醒暂停到明天 {0:H:mm}", local);
    }

    /// <summary>恢复提醒：托盘「恢复提醒」、建好提醒时提示上的按钮。</summary>
    public static void Resume()
    {
        Pause(null);
        NoticeHost.Show(T("提醒恢复了"), string.Empty, NoticeTone.Success);
    }

    /// <summary>
    /// 锁屏（WTS_SESSION_LOCK）：一条都不响，解锁后再看。亮着的边框先收起（mac 0.11.0 设置焕新 5b E2：锁着屏没人看，
    /// 呼吸不用挂一整夜），提醒本身照旧挂着，解锁时照现在的屏再亮。
    /// </summary>
    public static void Locked()
    {
        _locked = true;
        Leaving();
        ReminderGlow.Dismiss();
    }

    /// <summary>解锁：离开满 5 分钟的间隔提醒算休息过了；锁着时到点的这会儿再看（晚了 5 分钟以内照常响）；锁屏时收起的边框再亮。</summary>
    public static void Unlocked()
    {
        _locked = false;
        if (_running)
        {
            CameBack();
            if (_mode == Reminder.Glow && Firing.Count > 0 && !StatusScreenHost.Active && !_displayOff)
            {
                ReminderGlow.Show();
            }

            Check();
        }
    }

    // ---- 熄屏（没锁）

    /// <summary>GUID_CONSOLE_DISPLAY_STATE：这个会话的显示器开 / 关 / 变暗（数据是一个 DWORD：0 关、1 开、2 变暗）。</summary>
    private static readonly Guid ConsoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private static bool _displayOff;
    private static bool _displayHooked;
    private static IntPtr _displayNotification;

    /// <summary>
    /// 开始听显示器开关（mac 0.11.0 设置焕新 5b E2：熄屏时边框收起，醒了照现在的屏再出）。注册时系统马上报一次现在的状态。
    /// 消息在 HiddenWindow 上（同睡眠关蓝牙听合盖）。
    /// </summary>
    private static unsafe void WatchDisplay()
    {
        if (!_displayHooked)
        {
            _displayHooked = true;
            HiddenWindow.Message += OnDisplayMessage;
        }

        if (_displayNotification == IntPtr.Zero)
        {
            var guid = ConsoleDisplayState;
            _displayNotification = RegisterPowerSettingNotification((IntPtr)HiddenWindow.Hwnd.Value, &guid, 0 /* DEVICE_NOTIFY_WINDOW_HANDLE */);
        }
    }

    private static void StopDisplayWatch()
    {
        if (_displayNotification != IntPtr.Zero)
        {
            UnregisterPowerSettingNotification(_displayNotification);
            _displayNotification = IntPtr.Zero;
        }

        _displayOff = false;
    }

    private static unsafe void OnDisplayMessage(uint message, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        // WM_POWERBROADCAST / PBT_POWERSETTINGCHANGE：POWERBROADCAST_SETTING { Guid; uint DataLength; byte Data[] }
        if (!_running || message != 0x0218 || (uint)wParam.Value != 0x8013)
        {
            return;
        }

        var setting = (byte*)lParam.Value;
        if (setting == null || *(Guid*)setting != ConsoleDisplayState || *(uint*)(setting + 16) < 4)
        {
            return;
        }

        var off = *(uint*)(setting + 20) == 0; // 变暗（2）还算开着：人可能就在跟前
        if (off == _displayOff)
        {
            return;
        }

        _displayOff = off;
        if (off)
        {
            // 新式待机的笔记本合上盖子不一定发睡眠消息、只熄屏：熄屏也记一下从哪一刻离开（同一个 5 分钟的标准，不会多算）
            Leaving();
            ReminderGlow.Dismiss();
            return;
        }

        if (_mode == Reminder.Glow && Firing.Count > 0 && !StatusScreenHost.Active && !_locked)
        {
            // 亮屏：照现在的屏再亮（ReminderGlow.Show 每次按现在的屏摆）
            ReminderGlow.Show();
        }

        BackIfUnlocked();
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr RegisterPowerSettingNotification(IntPtr recipient, Guid* setting, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterPowerSettingNotification(IntPtr handle);

    /// <summary>要睡了（PBT_APMSUSPEND）：记下人从哪一刻离开（mac willSleep）。</summary>
    public static void Suspending() => Leaving();

    /// <summary>
    /// 醒来（PBT_APMRESUMESUSPEND / 自动唤醒）：离开满 5 分钟的间隔提醒算休息过了，再看一遍；锁没锁不碰——设了醒来要登录的，睡前就锁了，
    /// 醒来时锁屏界面还在，清掉的话提示音在锁屏上响、全屏倒数到 0 没人看见就把一次性的删了：等解锁那一下（WTS 8）再算。
    /// 只有现读一次、确实已经不锁了的（解锁的通知漏了）才当解锁办：不然一直当成锁着，一条都不响（mac clearStaleLock，PLAN-v76 R520）。
    /// </summary>
    public static void Resumed() => BackIfUnlocked();

    private static void BackIfUnlocked()
    {
        if (!_running)
        {
            return;
        }

        if (_locked && SessionLock.IsLocked() == false)
        {
            Unlocked();
            return;
        }

        if (!_locked)
        {
            CameBack();
        }

        Check();
    }

    /// <summary>锁屏、睡眠、熄屏：记下人从哪一刻离开（最后一次碰键盘鼠标；已经记着的不改，锁了屏再睡着算一次离开）。</summary>
    private static void Leaving()
    {
        if (_running)
        {
            _leftAt ??= DateTime.UtcNow.AddSeconds(-IdleSeconds());
        }
    }

    /// <summary>
    /// 解锁、醒来、亮屏时没锁着：离开满 5 分钟（同不碰键盘鼠标的标准）才算休息过、间隔提醒从现在重新数；不到的接着原来的数——期间到点的
    /// 这会儿就响，推到的时刻也留着（mac cameBack，06206deb）。没看到离开（这次运行之前就锁着了）的也接着数。
    /// </summary>
    private static void CameBack()
    {
        if (_leftAt is not { } left)
        {
            return;
        }

        _leftAt = null;
        var now = DateTime.UtcNow;
        var isRested = (now - left).TotalSeconds >= ReminderCheck.AwaySeconds;
        Log.Info($"reminder.back minutes={(int)(now - left).TotalMinutes} rested={isRested}");
        if (isRested)
        {
            _away = false;
            RestartIntervals(now);
        }
    }

    /// <summary>系统时间改了、换了时区（WM_TIMECHANGE）：记在「将来」的时刻收回来，不然要等真实时间追上才响。</summary>
    public static void ClockChanged()
    {
        TimeZoneInfo.ClearCachedData();
        if (!_running)
        {
            return;
        }

        // 推后的上限按实际能推到的最远（全屏上能推 1 小时，E5；以前截到 30 分钟，推 1 小时的一对时就提前了）
        var pulled = _state.PulledBack(DateTime.UtcNow, ReminderAlerts.FarthestSnoozeMinutes * 60);
        if (!pulled.SameAs(_state))
        {
            _state = pulled;
            SaveState();
        }

        // 间隔提醒数起的那一刻同样收回：不然往回调了一小时，下一次就晚一小时（mac 06206deb）
        var now = DateTime.UtcNow;
        foreach (var id in Anchors.Where(pair => pair.Value > now.AddSeconds(ReminderState.ClockSlack)).Select(pair => pair.Key).ToList())
        {
            Anchors[id] = now;
        }

        Check();
    }

    // ---- 列表变了

    private static string Signature(IEnumerable<Reminder>? stored)
        => stored is null ? "\u0000" : string.Join('\u0001', Reminders.Sanitized(stored).Select(Reminders.Canonical));

    private static void OnSettingsChanged()
    {
        if (!_running)
        {
            return;
        }

        // 开会、通话时那一档、提示在不在顶部 / 胶囊上的提醒开没开变了（mac focusChanged）：再看一遍，压着的跟着挂 / 收 / 放出来
        var calls = CallsSignature();
        if (calls != _callsSignature)
        {
            _callsSignature = calls;
            Check();
            PresentHeld();
        }

        var signature = Signature(SettingsService.Current.Reminders);
        if (signature == _signature)
        {
            return;
        }

        _signature = signature;
        var old = _list;
        _list = List;
        // 删掉的、关掉的、改了时间的不再挂着（改了时间的按新时间再算）；还在的换上新标题。
        var before = (Firing.ToList(), Missed.ToList());
        var on = _list.Where(reminder => reminder.IsOn).Select(reminder => reminder.Id).ToHashSet(StringComparer.Ordinal);
        on.ExceptWith(ReminderCheck.Rescheduled(old, _list));
        Firing.RemoveAll(id => !on.Contains(id));
        Missed.RemoveAll(id => !on.Contains(id));
        // 压着的打开了「开会、通话时也照常提醒」：放出来照常挂（mac defaultsChanged 的 urgent）
        var urgent = _list.Where(reminder => reminder.DuringFocus).Select(reminder => reminder.Id).ToHashSet(StringComparer.Ordinal);
        Firing.AddRange(HeldFired.Where(id => on.Contains(id) && urgent.Contains(id)));
        Missed.AddRange(HeldMissed.Where(id => on.Contains(id) && urgent.Contains(id)));
        HeldFired.RemoveAll(id => !on.Contains(id) || urgent.Contains(id));
        HeldMissed.RemoveAll(id => !on.Contains(id) || urgent.Contains(id));
        Reconcile();
        if (!Firing.SequenceEqual(before.Item1) || !Missed.SequenceEqual(before.Item2) || Firing.Count > 0 || Missed.Count > 0)
        {
            Present();
        }

        PresentHeld();
        Check();
    }

    /// <summary>状态跟上列表：每周 / 每月的处理记录、间隔的锚点（新开的、改了规则的从现在数）；空闲检查按有没有间隔提醒起停。</summary>
    private static void Reconcile()
    {
        var now = DateTime.UtcNow;
        var next = ReminderCheck.Reconciled(_state, _list, now);
        if (!next.SameAs(_state))
        {
            _state = next;
            SaveState();
        }

        var intervals = _list.Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Interval).ToList();
        var anchors = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        var rules = new Dictionary<string, ReminderSchedule>(StringComparer.Ordinal);
        foreach (var reminder in intervals)
        {
            rules[reminder.Id] = reminder.Schedule.Copy();
            var same = AnchorRules.TryGetValue(reminder.Id, out var rule) && rule.SameAs(reminder.Schedule);
            // 正挂着的没有锚点（处理了才从那一刻数），规则没变就别给它补一个。
            if (same && Showing().Contains(reminder.Id))
            {
                continue;
            }

            anchors[reminder.Id] = same && Anchors.TryGetValue(reminder.Id, out var anchor) ? anchor : now;
        }

        Anchors.Clear();
        foreach (var (id, anchor) in anchors)
        {
            Anchors[id] = anchor;
        }

        AnchorRules.Clear();
        foreach (var (id, rule) in rules)
        {
            AnchorRules[id] = rule;
        }

        WatchIdle(intervals.Count > 0);
    }

    /// <summary>间隔提醒都从 at 重新数（启动、离开电脑满 5 分钟回来、暂停结束），推过的也作废（算休息过了）；正挂着的、压着的不动。</summary>
    private static void RestartIntervals(DateTime at)
    {
        var cleared = false;
        var showing = Showing();
        foreach (var reminder in _list.Where(reminder => reminder.IsOn && reminder.Schedule.Kind == ReminderSchedule.Interval))
        {
            if (showing.Contains(reminder.Id))
            {
                continue;
            }

            Anchors[reminder.Id] = at;
            AnchorRules[reminder.Id] = reminder.Schedule.Copy();
            cleared |= _state.Snoozed.Remove(reminder.Id);
        }

        if (cleared)
        {
            SaveState();
        }
    }

    // ---- 看一遍

    private static void Check()
    {
        if (!_running)
        {
            return;
        }

        _wake?.Stop();
        var now = DateTime.UtcNow;
        // 到点前一刻才离开的，等不到下一次空闲检查：有间隔提醒要看时现读一次。
        if (!_away && _idlePoll is not null && IdleSeconds() >= ReminderCheck.AwaySeconds)
        {
            _away = true;
        }

        // 暂停到点了：间隔类从这一刻重新数（暂停期间它们不攒，E6）
        if (_state.EndPause(now))
        {
            RestartIntervals(now);
            SaveState();
        }

        var paused = PausedUntil;
        var holding = _locked || StatusScreenHost.Active || paused is not null;
        // 开会、通话时那一档（mac focusOutcome）：压着到点的，一次 / 每周 / 每月看 Holds，间隔类看 Rests（挂不上胶囊、照弹不出声时也照旧压着）
        var outcome = CallOutcome();
        if (!holding)
        {
            ReleaseHeld(outcome, now);
        }

        // 暂停着的间隔类同离开电脑：不响也不等，暂停结束重新数（E6）
        var result = ReminderCheck.Check(
            _list, _state, Anchors, Showing(), now, Zone, held: holding, away: _away || paused is not null);
        // 过了点、已经出了时段的间隔类：不补响，从现在数（下一个时段，E6）
        foreach (var id in result.Rested)
        {
            if (Find(id) is { } rested)
            {
                Anchors[id] = now;
                AnchorRules[id] = rested.Schedule.Copy();
            }
        }

        var fresh = result.Fire.Concat(result.Missed).ToList();
        if (fresh.Count > 0)
        {
            foreach (var id in fresh)
            {
                _state.Snoozed.Remove(id);
                // 一次性的不挪：没点「知道了」就退出了，下次打开还要告诉你。
                if (Find(id)?.Schedule.Kind != ReminderSchedule.Once && _state.Marks.TryGetValue(id, out var mark))
                {
                    mark.At = ReminderTime.FromUtc(now);
                }

                Anchors.Remove(id);
            }

            // 开会时先压着的（mac B2 B4）：不弹、不响、不升方式、不催
            var heldNow = ReminderCalls.HeldBack(result.Fire, _list, outcome.Holds, outcome.Rests);
            var heldLost = ReminderCalls.HeldBack(result.Missed, _list, outcome.Holds, outcome.Rests);
            HeldFired.AddRange(heldNow);
            HeldMissed.AddRange(heldLost);
            var fire = result.Fire.Where(id => !heldNow.Contains(id)).ToList();
            var lost = result.Missed.Where(id => !heldLost.Contains(id)).ToList();
            Firing.AddRange(fire);
            Missed.AddRange(lost);
            SaveState();
            Log.Info($"reminder.fire fire={fire.Count} missed={lost.Count} held={heldNow.Count + heldLost.Count}");
            if (heldNow.Count > 0 || heldLost.Count > 0)
            {
                PresentHeld();
            }

            if (fire.Count > 0 || lost.Count > 0)
            {
                var newly = fire.Select(Find).OfType<Reminder>().ToList();
                if (newly.Count > 0)
                {
                    _nags = 0;
                    _quiet = false;
                }

                Sound(newly);
                // 进了状态屏的只算这一批处理了：之前挂着没理的、这次一起算出来错过的照样留着。
                if (Escalate(newly))
                {
                    Firing.RemoveAll(fire.Contains);
                    Finish(fire);
                    return;
                }

                Present();
                ScheduleNag();
            }
        }

        // 压着提醒的时候，每隔几秒看一眼开完了没有（ReminderCenter.Calls.cs）
        WatchCalls();

        // 顶部胶囊上一小时以内的倒数（PLAN-v34，ReminderCenter.Countdown.cs）：还早时到该开始倒数的那一刻再看一眼
        var countdown = UpdateCountdown(now);
        // 暂停着的到点了要再看一眼（那时补响 / 合成错过的）。
        var next = new[] { result.Next, paused, countdown }.Where(at => at is not null).Select(at => at!.Value).DefaultIfEmpty(DateTime.MaxValue).Min();
        if (next == DateTime.MaxValue)
        {
            return;
        }

        var wait = Math.Clamp((next - now).TotalMilliseconds + 50, 50, TimeSpan.FromDays(1).TotalMilliseconds);
        _wake ??= CreateTimer(Check);
        _wake.Interval = TimeSpan.FromMilliseconds(wait);
        _wake.Start();
    }

    private static Reminder? Find(string id) => _list.FirstOrDefault(reminder => reminder.Id == id);

    // ---- 方式

    /// <summary>新到点的这几条要什么方式：比现在挂着的更显眼才换（只升不降）。要进状态屏的当场进；进成了返回 true，进不去退成全屏、记下原因。</summary>
    private static bool Escalate(IReadOnlyList<Reminder> newly)
    {
        if (newly.Count == 0)
        {
            return false;
        }

        // 开会时静音的那几条（挂不上顶部胶囊、照弹不出声）不算：只按照常提醒的那几条升方式（mac audible）
        var loud = Audible(newly);
        var target = ReminderAlerts.Alert(loud, IsRecording);
        if (target == Reminder.Status)
        {
            var preset = loud.First(reminder => reminder.Alert == Reminder.Status).StatusID;
            // 状态屏上写着这一批到点的是什么（PLAN-v76 R523）：一次性的进去就从列表里拿掉了，光看状态自己的标题不知道提醒的是什么
            var title = ReminderAlerts.Notice(newly, Array.Empty<Reminder>())?.Title;
            if (StatusScreenHost.Enter(preset, quiet: true, fallbackToFirst: true, reminder: title) is not { } failure)
            {
                return true;
            }

            target = Reminder.Full;
            _note = T("没能进入状态屏：{0}", failure);
        }

        if (ReminderAlerts.Rank(target) > ReminderAlerts.Rank(_mode))
        {
            _mode = target;
        }

        return false;
    }

    /// <summary>把挂着的（到点的 + 错过的）按现在的方式摆出来：全屏 / 边框 + 提示 / 提示；只剩错过的一律在提示上；都没有了就全收掉。</summary>
    private static void Present()
    {
        // 在状态屏里先都收着（_mode、_note 不动）：全屏提醒和状态屏每秒都把自己提到最上面，会来回抢；拦截也让人点不到按钮。
        // 退出状态屏时 Recheck 再摆出来。mac 的状态屏层级更高、盖得住，Windows 两边都是置顶。
        if (StatusScreenHost.Active)
        {
            ReminderScreen.Dismiss();
            ReminderGlow.Dismiss();
            NoticeHost.Unpin();
            return;
        }

        var fired = Firing.Select(Find).Where(reminder => reminder is not null).Select(reminder => reminder!).ToList();
        var lost = Missed.Select(Find).Where(reminder => reminder is not null).Select(reminder => reminder!).ToList();
        if (ReminderAlerts.Notice(fired, lost) is not { } notice)
        {
            HideSurfaces();
            NoticeHost.Unpin();
            return;
        }

        if (fired.Count == 0)
        {
            HideSurfaces();
        }

        if (fired.Count > 0 && _mode == Reminder.Full)
        {
            ReminderGlow.Dismiss();
            NoticeHost.Unpin();
            if (ReminderScreen.Show(
                    new ReminderScreen.Content(
                        notice.Title, notice.Detail, fired.FirstOrDefault(reminder => reminder.Symbol.Length > 0)?.Symbol ?? string.Empty,
                        ReminderAlerts.FullSeconds(fired), ReminderAlerts.SnoozeChoices(SnoozeMinutes), _note),
                    Acknowledge,
                    minutes => Snooze(minutes),
                    Expired))
            {
                return;
            }

            // 全屏没建起来（R78）：退回底部的轻提醒。
        }

        ReminderScreen.Dismiss();
        // 锁着屏、熄着屏时边框先不亮（解锁 / 亮屏时再亮）
        if (fired.Count > 0 && _mode == Reminder.Glow && !_locked && !_displayOff)
        {
            ReminderGlow.Show();
        }
        else
        {
            ReminderGlow.Dismiss();
        }

        // 第一个是主按钮（收着时露在行尾）。
        var actions = new List<NoticeAction> { new(T("知道了"), Acknowledge) };
        if (fired.Count > 0)
        {
            actions.Add(new NoticeAction(T("稍后 {0} 分钟", SnoozeMinutes), () => Snooze(null)));
        }

        NoticeHost.Pin(notice.Title, notice.Detail ?? string.Empty, Acknowledge, actions.ToArray());
    }

    private static void HideSurfaces()
    {
        ReminderScreen.Dismiss();
        ReminderGlow.Dismiss();
        _nagTimer?.Stop();
        _mode = Reminder.Light;
        _note = null;
        _nags = 0;
    }

    // ---- 催促

    /// <summary>挂着的里头有要催的（提示上、边框；全屏不催）：按最短的间隔排下一次。</summary>
    private static void ScheduleNag()
    {
        _nagTimer?.Stop();
        // 开会时静音的那几条不催：催就是再响一声（mac audible）
        var minutes = Audible(Firing.Select(Find).OfType<Reminder>()).Where(reminder => reminder.NagMinutes > 0)
            .Select(reminder => reminder.NagMinutes).ToList();
        if (_mode == Reminder.Full || _quiet || minutes.Count == 0)
        {
            return;
        }

        _nagTimer ??= CreateTimer(Nag);
        _nagTimer.Interval = TimeSpan.FromMinutes(minutes.Min());
        _nagTimer.Start();
    }

    /// <summary>再响一声、提示晃一下；第 3 次（到点那次算第 1 次）换成全屏，之后不再催。锁着屏、在状态屏里、暂停着时等下一轮。</summary>
    private static void Nag()
    {
        if (!_running || Firing.Count == 0 || _mode == Reminder.Full)
        {
            return;
        }

        if (_locked || StatusScreenHost.Active || PausedUntil is not null)
        {
            ScheduleNag();
            return;
        }

        var fired = Firing.Select(Find).Where(reminder => reminder is not null).Select(reminder => reminder!).ToList();
        // 排下这一次之后开起了会、剩下的都静音：不催
        if (Audible(fired).Count == 0)
        {
            return;
        }

        _nags++;
        Sound(fired);
        if (_nags >= 2)
        {
            if (IsRecording)
            {
                NoticeHost.Nudge();
            }
            else
            {
                _mode = Reminder.Full;
                Present();
            }

            return;
        }

        NoticeHost.Nudge();
        ScheduleNag();
    }

    // ---- 处理

    /// <summary>
    /// 全屏倒数完自己收起（E7，同 mac expired）：倒数期间有人碰过键盘鼠标才算「知道了」；一直没人碰、锁着屏（人不在跟前）时，
    /// 不是间隔类的不算——收起全屏、挂到顶部的提示上等处理（以前一次性的就这样被删掉了）；间隔类照旧算处理了、从这一刻重新数。
    /// 挂上去不再催（全屏已经出过）。
    /// </summary>
    private static void Expired(double shownSeconds)
    {
        var pending = ReminderAlerts.Unattended(Firing.Concat(Missed), _list, IdleSeconds(), shownSeconds, _locked);
        if (pending.Count == 0)
        {
            Acknowledge();
            return;
        }

        var handled = Firing.Concat(Missed).Where(id => !pending.Contains(id)).ToList();
        Firing.RemoveAll(id => !pending.Contains(id));
        Missed.RemoveAll(id => !pending.Contains(id));
        _mode = Reminder.Light;
        _quiet = true;
        Log.Info($"reminder.unattended pending={pending.Count}");
        Finish(handled);
    }

    /// <summary>全屏自己收起后挂在提示上的那几条：不再催（E7）；有新的到点时清掉。</summary>
    private static bool _quiet;

    /// <summary>
    /// 现在挂着的那一条（提示 / 边框 / 全屏写的标题）、能不能「稍后」（有到点的才能）；没挂着是 null。
    /// 托盘「提醒」里也能处理它（PLAN-v29 E3，mac currentNotice，issue #51：边框亮着、提示找不到时总还有这一条路）。
    /// </summary>
    public static (string Title, bool Snoozes)? CurrentNotice
    {
        get
        {
            var fired = Firing.Select(Find).OfType<Reminder>().ToList();
            var lost = Missed.Select(Find).OfType<Reminder>().ToList();
            return ReminderAlerts.Notice(fired, lost) is { } notice ? (notice.Title, fired.Count > 0) : null;
        }
    }

    /// <summary>「知道了」：挂着的都算处理了（拿掉的一次性的给「撤销」）。托盘也调（E3）。</summary>
    public static void Acknowledge()
    {
        if (!_running)
        {
            return;
        }

        StopSound();
        var handled = Firing.Concat(Missed).ToList();
        Log.Info($"reminder.acknowledged count={handled.Count}");
        var shelf = new Shelf(Firing.ToList(), Missed.ToList());
        Firing.Clear();
        Missed.Clear();
        Finish(handled, shelf);
    }

    /// <summary>「稍后」：到点的推 N 分钟（提示上是设置里定的那个，全屏上能另选；null = 设置里的）；一起挂着的错过的算处理了。托盘也调（E3）。</summary>
    public static void Snooze(int? minutes)
    {
        if (!_running)
        {
            return;
        }

        StopSound();
        var until = ReminderTime.FromUtc(DateTime.UtcNow.AddMinutes(minutes ?? SnoozeMinutes));
        Log.Info($"reminder.snoozed count={Firing.Count} minutes={minutes ?? SnoozeMinutes}");
        foreach (var id in Firing)
        {
            _state.Snoozed[id] = until;
        }

        var handled = Missed.ToList();
        var shelf = new Shelf(new List<string>(), Missed.ToList());
        Firing.Clear();
        Missed.Clear();
        Finish(handled, shelf);
    }

    /// <summary>处理了就别再响：自己选的长提示音停下，念标题的也停（Speaker 里正在念的只会是它，或者用户自己点的朗读，一并停掉）。</summary>
    private static void StopSound()
    {
        ReminderSound.Stop();
        if (Speech.Speaking is not null)
        {
            Speech.Stop();
        }
    }

    /// <summary>处理前挂在哪儿（撤销时原样挂回去）：到点的、错过的、开会时压着的（mac Shelf）。</summary>
    private sealed record Shelf(List<string> Firing, List<string> Missed, List<string>? HeldFired = null, List<string>? HeldMissed = null);

    /// <summary>「知道了」拿掉的一次性提醒：原样和在列表里的位置、处理进度和推到几点的记录、处理前挂在哪儿。</summary>
    private sealed record Removal(List<(int Index, Reminder Reminder)> Items, ReminderState Records, Shelf Shelf);

    /// <summary>
    /// 处理完：一次的从列表里删掉（推过的不删，它还要再响），间隔的从这一刻重新数，提示收掉，再看一遍。
    /// shelf：用户点的「知道了」/「稍后」（提示上、全屏的 Enter / Esc、托盘）——拿掉了一次性的就在顶部提示上给「撤销」；倒数完自己收起、
    /// 进了状态屏算处理的是 null，不给。
    /// </summary>
    private static void Finish(IReadOnlyList<string> handled, Shelf? shelf = null)
    {
        if (!_running)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var removed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in handled)
        {
            if (Find(id) is not { } reminder)
            {
                continue;
            }

            if (reminder.Schedule.Kind == ReminderSchedule.Once)
            {
                removed.Add(id);
            }
            else if (reminder.Schedule.Kind == ReminderSchedule.Interval)
            {
                Anchors[id] = now;
                AnchorRules[id] = reminder.Schedule.Copy();
            }
        }

        Removal? removal = null;
        if (removed.Count > 0)
        {
            if (shelf is not null)
            {
                removal = new Removal(
                    _list.Select((reminder, index) => (Index: index, Reminder: reminder.Copy()))
                        .Where(item => removed.Contains(item.Reminder.Id)).ToList(),
                    _state.Records(removed),
                    shelf);
            }

            _list.RemoveAll(reminder => removed.Contains(reminder.Id));
            SettingsService.Current.Reminders = _list.Select(reminder => reminder.Copy()).ToList();
            _signature = Signature(SettingsService.Current.Reminders);
            _state = ReminderCheck.Reconciled(_state, _list, now);
        }

        SaveState();
        // 还有没处理的（进状态屏只处理了那一批）就照样摆着，都处理了才全收。
        if (Firing.Count == 0 && Missed.Count == 0)
        {
            HideSurfaces();
            NoticeHost.Unpin();
        }
        else
        {
            Present();
        }

        if (removal is not null)
        {
            OfferUndo(removal);
        }

        Check();
    }

    // ---- 撤销「知道了」（PLAN-v29 E2）

    /// <summary>顶部提示说一声、带「撤销」（mac 刘海岛；带按钮的提示停 6 秒）。几条一起拿掉的，一次全回来。</summary>
    private static void OfferUndo(Removal removal)
        => NoticeHost.ShowWith(T("已从列表里拿掉"), string.Join(" · ", removal.Items.Select(item => Reminders.DisplayTitle(item.Reminder))), NoticeTone.Normal,
            Glyphs.Check, null, new NoticeAction(T("撤销"), () => Undo(removal)));

    /// <summary>
    /// 撤销：放回原处（不是新建一条），连处理进度和推到的时刻（不然回到原来的时刻、当场就响）；原来挂着的原样挂回去——这一下不出声、不升方式。
    /// 列表里已经有同一个编号的、满 50 条之后的不放。
    /// </summary>
    private static void Undo(Removal removal)
    {
        if (!_running)
        {
            return;
        }

        var back = Reminders.Restoring(removal.Items, _list);
        var restored = back.Select(reminder => reminder.Id).ToHashSet(StringComparer.Ordinal);
        restored.ExceptWith(_list.Select(reminder => reminder.Id));
        if (restored.Count == 0)
        {
            return;
        }

        _list = back;
        SettingsService.Current.Reminders = _list.Select(reminder => reminder.Copy()).ToList();
        _signature = Signature(SettingsService.Current.Reminders);
        _state = _state.Restoring(removal.Records, restored);
        // 压着的回到顶部胶囊上；这会儿已经不压着了就挂回提示上（mac undo）
        var shelf = removal.Shelf;
        var holds = HeldHolds;
        var heldFired = shelf.HeldFired ?? new List<string>();
        var heldMissed = shelf.HeldMissed ?? new List<string>();
        Firing.AddRange(shelf.Firing.Concat(holds ? Enumerable.Empty<string>() : heldFired).Where(restored.Contains));
        Missed.AddRange(shelf.Missed.Concat(holds ? Enumerable.Empty<string>() : heldMissed).Where(restored.Contains));
        if (holds)
        {
            HeldFired.AddRange(heldFired.Where(restored.Contains));
            HeldMissed.AddRange(heldMissed.Where(restored.Contains));
        }

        Log.Info($"reminder.undo count={restored.Count}");
        Reconcile();
        SaveState();
        Present();
        PresentHeld();
        Check();
    }

    /// <summary>声音（只响一声）：几条一起到点时按第一条要出声的——提示音，或者把这几条的标题念出来。录屏录音时不出声。</summary>
    private static void Sound(IReadOnlyList<Reminder> all)
    {
        // 开会时挂不上顶部胶囊、照弹的那几条不出声（mac audible）
        var reminders = Audible(all);
        if (IsRecording || reminders.FirstOrDefault(reminder => reminder.Sound != Reminder.SoundNone) is not { } first)
        {
            return;
        }

        if (first.Sound == Reminder.SoundSpeak)
        {
            // 示例没改过的念翻过的标题；英文界面用系统默认的声音（mac 不指定语言）
            Speech.Speak(string.Join(Core.L10n.Id("list.separator", "，"), reminders.Select(Reminders.DisplayTitle)), Core.L10n.IsEnglish ? null : "zh-Hans");
        }
        else
        {
            ReminderSound.Play(first.Chime);
        }
    }

    private static void SaveState()
    {
        SettingsService.Current.RemindersState = _state.Copy();
        SettingsService.Save();
    }

    // ---- 离开电脑

    /// <summary>有开着的间隔提醒时每分钟看一眼空闲了多久：离开 5 分钟以上先不响，回来从回来那一刻重新数。</summary>
    private static void WatchIdle(bool needed)
    {
        if (!needed)
        {
            _idlePoll?.Stop();
            _idlePoll = null;
            _away = false;
            return;
        }

        if (_idlePoll is not null)
        {
            return;
        }

        _idlePoll = CreateTimer(PollIdle);
        _idlePoll.Interval = TimeSpan.FromSeconds(60);
        _idlePoll.IsRepeating = true;
        _idlePoll.Start();
    }

    private static void PollIdle()
    {
        var idle = IdleSeconds();
        if (idle >= ReminderCheck.AwaySeconds)
        {
            if (!_away)
            {
                Log.Info("reminder.away");
                _away = true;
                Check();
            }
        }
        else if (_away)
        {
            Log.Info("reminder.back rested=True");
            _away = false;
            RestartIntervals(DateTime.UtcNow.AddSeconds(-idle));
            Check();
        }
    }

    /// <summary>离上一次碰键盘鼠标过了几秒（GetLastInputInfo，不要权限）。</summary>
    private static double IdleSeconds()
    {
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) / 1000.0 : 0;
    }

    private static DispatcherQueueTimer CreateTimer(Action tick)
    {
        var timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.IsRepeating = false;
        timer.Tick += (_, _) => tick();
        return timer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetLastInputInfo(ref LastInputInfo info);
}
