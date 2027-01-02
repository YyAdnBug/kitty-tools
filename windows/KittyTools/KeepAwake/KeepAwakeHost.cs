// 保持唤醒（PLAN-v20 K1，第一个插件；照 mac KeepAwake/KeepAwake.swift，f48c5d2e）的执行层：手动开的一段（无限期 / 到某一刻）和设置里的
// 定时，哪个在生效就让系统别睡。Windows 的做法（D2）：电源请求 PowerCreateRequest + PowerSetRequest（SystemRequired，屏幕也不熄时
// 再加 DisplayRequired），原因串「Kitty Tools：保持唤醒」在 powercfg /requests 里看得到；句柄式，进程退出系统自动收回，不挂在哪条线程上。
// 合上盖子照样睡（看系统「合上盖子时」的设置，这里管不了）。
// - 手动的一段不跨重启（免得忘了一直亮着）；定时那一段开着就跟着时段走，手动开的优先（时段结束时手动的还没到点就接着）。
// - 没开、没在时段里时什么都不跑：只有一个等到「下一次要变」的计时器（手动那段到点、时段的下一个边界），醒来（PBT_APMRESUMESUSPEND）、
//   改系统时间 / 时区（WM_TIMECHANGE）、设置变了（定时、屏幕熄不熄）重新算一遍（ShellRuntime 调 Evaluate）。
// - 手动开着的一段挂在刘海两边倒数（SyncIsland，PLAN-v72 照 mac）。
// - 插件移除 = Stop()：停掉、不再听；手动开着一段时说一声。开始 / 结束 / 到点 / 进出时段在顶部轻提示说一声（mac 在刘海岛）。
// - 「这些 App 开着时」（PLAN-v45 R242，mac 第七轮体检 N7）：设置里一张 exe 名单（KeepAwakeApps，跟着这台电脑），任何一个开着就保持唤醒，
//   都退出了照常；和手动、定时三样任何一个要开就开。状态那句手动 > 定时 > App（「「Visual Studio」开着」）；开始 / 结束说一声（手动开着、
//   在时段里时不说；改名单引起的不说）。Windows 没有「程序开了」的通知（WMI 的进程事件要管理员或轮询），名单不空时每 5 秒拍一次
//   进程快照（Toolhelp，一次一两毫秒）；名单空着时不拍。ponytail: 要更省再换成 RegisterShellHookWindow 的窗口建 / 毁消息触发。
//   快照是全机的：只认跑在本会话里的（ProcessIdToSessionId，复查 A19：别的已登录用户开着的不算）。认出来的那个进程另盯着它退出
//   （Process.Exited = 系统线程池上的 RegisterWaitForSingleObject，回 UI 线程再算），退出当场知道、不等下一个 5 秒；打不开它（权限）就照旧等 5 秒。
// - 自动停（PLAN-v56，mac 71ee1c3a、57a57ac7；判断是纯函数 KeepAwakePlan.Pause）：锁屏（KeepAwakeStopOnLock，2026-12-31 起默认关、只在「屏幕也不熄」那一档算）、
//   没接电源时开着节能模式或电量低于阈值（KeepAwakeStopOnLowBattery、KeepAwakeBatteryThreshold，有 2 个百分点的回差；没有电池的电脑
//   不算）时停着（Paused）：手动那一段直接停掉（不会自己回来），定时和程序那两样先不保持唤醒、原因没了接着来。停的那一刻提示为什么；
//   锁着屏时提示看不见，等解锁再说，原因没了就带「接着保持唤醒」（接着原来那一段，PLAN-v76 R521）。新开一段时正赶上就不开、说为什么。
//   锁没锁：锁屏 / 解锁的通知（WM_WTSSESSION_CHANGE）直接给，别的时候每次重算都现读一次（SessionLock，通知漏了也不卡住）。
//   电源：接上 / 拔掉、电量变 1%、节能模式开关系统都会说（RegisterPowerSettingNotification + PBT_APMPOWERSTATUSCHANGE），
//   来了就现读 GetSystemPowerStatus；都是有变化才来，不轮询。测试档里 KITTY_FAKE_BATTERY=<百分比> 当成没接电源的笔记本（台式机上核对用）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class KeepAwakeHost
{
    private const int PowerRequestDisplayRequired = 0;
    private const int PowerRequestSystemRequired = 1;
    private const uint PowerRequestContextVersion = 0;
    private const uint PowerRequestContextSimpleString = 1;

    /// <summary>手动开的那一段到什么时候（UTC；DateTime.MaxValue = 无限期）；null = 没开。</summary>
    private static DateTime? _sessionEnd;

    /// <summary>上次算的时候定时是什么样（定时被改了引起的进出时段不说：人正看着设置页）。</summary>
    private static KeepAwakeSchedule? _lastSchedule;

    private static IntPtr _request;
    private static bool? _requestDisplay;
    private static DispatcherQueueTimer? _wake;

    public static bool IsRunning { get; private set; }

    /// <summary>定时那一段此刻生效着。</summary>
    public static bool InSchedule { get; private set; }

    /// <summary>手动开着一段（托盘、主界面、快捷键的「停止」看这个）。</summary>
    public static bool HasSession => _sessionEnd is not null;

    /// <summary>名单里正开着的那个程序的名字（按名单的顺序取第一个，PLAN-v45）；没有是 null。</summary>
    public static string? ByApp { get; private set; }

    /// <summary>ByApp 是哪个 exe（名字只在换了程序时重新取）。</summary>
    private static string? _byAppExe;

    /// <summary>上次算的时候名单是什么样（名单被改了引起的开始 / 结束不说：人正看着设置页）。</summary>
    private static string? _lastApps;

    /// <summary>名单不空时每 5 秒看一眼正在运行的程序。</summary>
    private static DispatcherQueueTimer? _appsTimer;

    /// <summary>ByApp 那个进程：盯着它退出（只在 UI 线程上换）。</summary>
    private static System.Diagnostics.Process? _watched;

    /// <summary>自动停着（锁屏、节能模式、电量低，PLAN-v56）：这时定时、程序那两样也不保持唤醒；null = 没停。</summary>
    public static KeepAwakePause? Paused { get; private set; }

    /// <summary>正在保持唤醒（手动的、定时的或因为某个程序开着），而且没被自动停着。</summary>
    public static bool IsActive => (_sessionEnd is not null || InSchedule || ByApp is not null) && Paused is null;

    /// <summary>上一次读到的锁没锁（读不出来时照旧用它）。</summary>
    private static bool _locked;

    /// <summary>
    /// 锁着屏时自动停掉的手动那一段（本来到什么时候、因为什么停）：锁着时提示看不见，解锁时再说（mac stoppedWhileLocked，PLAN-v76 R521）——
    /// 因为锁屏停的，和锁着时电量低 / 开了节能模式停的都算。
    /// </summary>
    private static (DateTime End, KeepAwakePause By)? _stoppedWhileLocked;

    /// <summary>听着的电源通知（Stop 时退掉）。</summary>
    private static readonly List<IntPtr> PowerNotifications = new();

    /// <summary>电量（1% 一档）、接没接电源、节能模式。最后那个是 24H2 起的新通知（文档标着预发布）：旧系统不认，注册不上就算了。</summary>
    private static readonly Guid[] PowerSettings =
    {
        new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1"), // GUID_BATTERY_PERCENTAGE_REMAINING
        new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548"), // GUID_ACDC_POWER_SOURCE
        new("E00958C0-C213-4ACE-AC77-FECCED2EEEA5"), // GUID_POWER_SAVING_STATUS
        new("550E8400-E29B-41D4-A716-446655440000"), // GUID_ENERGY_SAVER_STATUS
    };

    public static bool IsIndefinite => _sessionEnd == DateTime.MaxValue;

    /// <summary>状态变了（托盘、主界面、设置页跟着换字）。</summary>
    public static event Action? Changed;

    public static KeepAwakeSchedule Schedule => KeepAwakeSchedule.Decode(SettingsService.Current.KeepAwakeSchedule);

    private static TimeZoneInfo Zone => TimeZoneInfo.Local;

    /// <summary>「还剩 1 小时 12 分」「无限期」「定时 · 到 18:00」「暂停 · 电量低于 20%」「没开」：托盘、启动器、设置页现在那一行。</summary>
    public static string Status()
    {
        if (Paused is { } pause && (InSchedule || ByApp is not null))
        {
            return T("暂停 · {0}", pause.Reason);
        }

        var now = DateTime.UtcNow;
        if (_sessionEnd is { } end)
        {
            return KeepAwakePlan.Remaining(IsIndefinite ? null : end, now);
        }

        if (!InSchedule && ByApp is { } app)
        {
            return AppOpen(app);
        }

        return InSchedule ? T("定时 · {0}", ScheduleUntil(now)) : T("没开");
    }

    /// <summary>
    /// 「「Visual Studio」开着」（mac appOpen）。显式 id：同一个中文在提醒页是「这条提醒开着」（英文 “X” on），这里是程序开着（“X” is open）。
    /// </summary>
    private static string AppOpen(string name) => Core.L10n.Id("keepAwake.appOpen", "「{0}」开着", name);

    /// <summary>手动那段停了、到点了之后的说明：定时还在 / 某个程序开着、接着保持唤醒 / 电脑会照常睡。</summary>
    private static string AfterSession(DateTime now)
        => InSchedule ? T("定时还在，{0}", ScheduleUntil(now))
            : ByApp is { } app ? T("「{0}」开着，接着保持唤醒", app)
            : T("电脑会照常睡");

    /// <summary>定时那一段管到哪：「到 18:00」；一直在时段里（每天全天）的是「一直开着」。</summary>
    private static string ScheduleUntil(DateTime now)
        => Schedule.NextChange(now, Zone) is { } until ? Core.L10n.Id("keepAwake.until", "到 {0}", KeepAwakePlan.Moment(until, now, Zone)) : T("一直开着");

    // ---- 起停（插件添加 / 移除）

    public static void Start()
    {
        if (IsRunning)
        {
            return;
        }

        IsRunning = true;
        Evaluate(announcing: false);
        Listen();
        Log.Info($"keep-awake.start power-notifications={PowerNotifications.Count} paused={Paused?.Kind}");
    }

    public static void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        // 手动开着一段时移除插件：说一声，不悄悄停
        if (_sessionEnd is not null)
        {
            Say(T("已停止保持唤醒"), T("插件移除了，电脑会照常睡"));
        }

        IsRunning = false;
        StopListening();
        _lastSchedule = null;
        _lastApps = null;
        _sessionEnd = null;
        InSchedule = false;
        ByApp = null;
        _byAppExe = null;
        Paused = null;
        _stoppedWhileLocked = null;
        _wake?.Stop();
        _appsTimer?.Stop();
        Unwatch();
        Apply(false);
        SyncIsland();
        Changed?.Invoke();
        Log.Info("keep-awake.stop");
    }

    // ---- 刘海两边的倒数（mac KeepAwake.activity / syncIsland，PLAN-v72）

    private const string IslandActivity = "keep-awake";

    /// <summary>上次挂上去的样子（null = 没挂）：设置每变一次都会重算，样子没变就不重挂——不然读数的秒拍每次重来。</summary>
    private static (DateTime End, bool Display)? _hung;

    /// <summary>
    /// 手动开着的一段挂在刘海两边：左边咖啡杯，右边还剩多久（无限期不写数），点开是卡片，一个「停止」。定时、程序开着的那两样不挂（同 mac）。
    /// 插件「刘海岛」没添加时照存着，NoticeHost 自己看挂不挂得出来。
    /// </summary>
    private static void SyncIsland()
    {
        (DateTime End, bool Display)? wanted = _sessionEnd is { } end ? (end, SettingsService.Current.KeepAwakeDisplay) : null;
        if (wanted == _hung)
        {
            return;
        }

        _hung = wanted;
        if (wanted is not { } session)
        {
            NoticeHost.EndActivity(IslandActivity);
            return;
        }

        NoticeHost.SetActivity(new CapsuleActivity(IslandActivity, CapsuleActivityKind.Awake, T("保持唤醒"), Glyphs.CafeFilled)
        {
            Detail = session.Display ? T("屏幕也不熄") : T("屏幕照常熄"),
            Reading = session.End == DateTime.MaxValue ? default : CapsuleReading.Until(session.End),
            Actions = new[] { new NoticeAction(T("停止"), End) },
        });
    }

    // ---- 自动停（PLAN-v56）

    private static unsafe void Listen()
    {
        HiddenWindow.Message += OnMessage;
        foreach (var setting in PowerSettings)
        {
            var guid = setting;
            var handle = RegisterPowerSettingNotification((IntPtr)HiddenWindow.Hwnd.Value, &guid, 0 /* DEVICE_NOTIFY_WINDOW_HANDLE */);
            if (handle != IntPtr.Zero)
            {
                PowerNotifications.Add(handle);
            }
        }
    }

    private static void StopListening()
    {
        HiddenWindow.Message -= OnMessage;
        foreach (var handle in PowerNotifications)
        {
            UnregisterPowerSettingNotification(handle);
        }

        PowerNotifications.Clear();
    }

    private static void OnMessage(uint message, Windows.Win32.Foundation.WPARAM wParam, Windows.Win32.Foundation.LPARAM lParam)
    {
        if (message == 0x02B1 /* WM_WTSSESSION_CHANGE */)
        {
            // 7 = 锁屏、8 = 解锁；别的（切走 / 切回用户、远程连上断开）现读一次
            bool? locked = wParam.Value == 7 ? true : wParam.Value == 8 ? false : null;
            Evaluate(lockedNow: locked);
        }
        else if (message == 0x0218 /* WM_POWERBROADCAST */ && wParam.Value is 0x0A or 0x8013 /* PBT_APMPOWERSTATUSCHANGE、PBT_POWERSETTINGCHANGE */)
        {
            // 电量每变 1% 来一次：没引起变化就不让托盘、设置页跟着重画
            Evaluate(quiet: true);
        }
    }

    /// <summary>此刻该不该停（现读设置、电池和节能模式；锁没锁用 _locked）。</summary>
    private static KeepAwakePause? CurrentPause()
    {
        var settings = SettingsService.Current;
        var (power, saver) = ReadPower();
        return KeepAwakePlan.Pause(_locked, saver, power, settings.KeepAwakeDisplay, settings.KeepAwakeStopOnLock, settings.KeepAwakeStopOnLowBattery,
            KeepAwakePlan.Threshold(settings.KeepAwakeBatteryThreshold), Paused?.Kind == KeepAwakePauseKind.Battery);
    }

    private static unsafe ((bool Plugged, int Percent)? Power, bool Saver) ReadPower()
    {
        if (Paths.IsTestProfile && int.TryParse(Environment.GetEnvironmentVariable("KITTY_FAKE_BATTERY"), out var fake))
        {
            return ((false, fake), false);
        }

        // SYSTEM_POWER_STATUS：接没接电源、电池标志、电量、省电开没开各一个字节，后面两个 DWORD 是还能用多久（不看）
        var status = stackalloc byte[12];
        if (GetSystemPowerStatus(status) == 0)
        {
            return (null, false);
        }

        return (KeepAwakePlan.Power(status[0], status[1], status[2]), status[3] == 1);
    }

    // ---- 手动的一段

    /// <summary>开一段：until 是结束的时刻（UTC），null = 无限期；已经开着的换成这一段。</summary>
    public static void Begin(DateTime? until, string label)
    {
        if (!IsRunning)
        {
            return;
        }

        // 锁着、电量低、开着节能模式时不开：开了也会马上停，说清为什么、去哪里改
        _locked = SessionLock.IsLocked() ?? _locked;
        if (CurrentPause() is { } pause)
        {
            Say(T("没有开始保持唤醒"), T("{0} · 在保持唤醒设置里能改", pause.Reason), NoticeTone.Warning);
            Log.Info($"keep-awake.begin-refused reason={pause.Kind}");
            return;
        }

        _sessionEnd = until ?? DateTime.MaxValue;
        Evaluate(announcing: false);
        var screen = SettingsService.Current.KeepAwakeDisplay ? T("屏幕也不熄") : T("屏幕照常熄");
        var detail = until is null ? T("直到你停止 · {0}", screen) : screen;
        // 定时的时段里开成无限期（多半是按快捷键想停）：说清楚时段结束时不再自动停（mac 2027-01-01）
        var now = DateTime.UtcNow;
        if (until is null && InSchedule && Schedule.NextChange(now, Zone) is { } change)
        {
            detail = T("改成一直保持了，不再到 {0} 自动停", KeepAwakePlan.Moment(change, now, Zone));
        }

        Say(T("保持唤醒 · {0}", label), detail);
        Log.Info($"keep-awake.begin indefinite={until is null} minutes={(until is { } end ? (end - DateTime.UtcNow).TotalMinutes : 0):F0}");
    }

    /// <summary>提示前面是杯子（mac 同），不是通用的「i」。</summary>
    private static void Say(string title, string detail, NoticeTone tone = NoticeTone.Normal, params NoticeAction[] actions)
        => NoticeHost.ShowWith(title, detail, tone, Glyphs.CafeFilled, null, actions);

    /// <summary>自动停掉了手动那一段：原因还在就说怎么才能再开，没了就带「接着保持唤醒」，接着原来那一段（过了点的不给）。</summary>
    private static void SayStopped((DateTime End, KeepAwakePause By) session, DateTime now)
    {
        var (title, detail, resumes) = KeepAwakePlan.Stopped(session.By, Paused, session.End, now);
        var actions = resumes ? new[] { new NoticeAction(T("接着保持唤醒"), () => Resume(session.End)) } : Array.Empty<NoticeAction>();
        Say(title, detail, NoticeTone.Warning, actions);
    }

    /// <summary>接着原来那一段：到原来那个时刻；原来是无限期的照旧无限期。</summary>
    private static void Resume(DateTime end)
    {
        if (end == DateTime.MaxValue)
        {
            Begin(null, T("无限期"));
        }
        else
        {
            Begin(end, Core.L10n.Id("keepAwake.until", "到 {0}", KeepAwakePlan.Moment(end, DateTime.UtcNow, Zone)));
        }
    }

    /// <summary>停掉手动的那一段（定时的时段里照样保持唤醒，说清楚）。</summary>
    public static void End()
    {
        if (_sessionEnd is null)
        {
            return;
        }

        _sessionEnd = null;
        Evaluate(announcing: false);
        Say(T("已停止保持唤醒"), AfterSession(DateTime.UtcNow));
        Log.Info("keep-awake.end");
    }

    /// <summary>快捷键、主界面那一格、启动器的内置动作：开着就停，没开就开无限期。</summary>
    public static void Toggle()
    {
        if (_sessionEnd is not null)
        {
            End();
        }
        else
        {
            Begin(null, T("无限期"));
        }
    }

    // ---- 重新算

    /// <summary>
    /// 看手动那段到点了没、在不在时段里，让电源请求跟上；排下一次要变的时刻。announcing：这次进出时段要不要说——定时被改了引起的不说
    /// （人正看着设置页），开始时那一下不说；手动那段到点总要说（不是人点的）。醒来、改时间、设置变了都调它。
    /// quiet：每 5 秒看一眼程序、电量变了的那一下——什么都没变就不发 Changed（mac「变了才写」：不然托盘、主界面每 5 秒重排一遍，
    /// 设置页「开始」那个下拉每 5 秒重建、开着的菜单被关掉）。lockedNow：锁屏 / 解锁的通知来的那一下直接给；别的时候现读。
    /// </summary>
    public static void Evaluate(bool announcing = true, bool quiet = false, bool? lockedNow = null)
    {
        if (!IsRunning)
        {
            return;
        }

        _locked = lockedNow ?? SessionLock.IsLocked() ?? _locked;
        var before = (_sessionEnd, InSchedule, ByApp, Paused);
        var now = DateTime.UtcNow;
        var plan = Schedule;
        var edited = _lastSchedule is null || !_lastSchedule.Equals(plan);
        _lastSchedule = plan;
        var inside = plan.Contains(now, Zone);
        var enteredOrLeft = inside != InSchedule;
        InSchedule = inside;
        var list = SettingsService.Current.KeepAwakeApps;
        var appsSignature = string.Join("\n", list);
        var appsEdited = _lastApps is null || _lastApps != appsSignature;
        _lastApps = appsSignature;
        var app = RunningApp(list);
        var appCameOrWent = (app is not null) != (ByApp is not null);
        var previousApp = ByApp;
        ByApp = app;
        var expired = false;
        if (_sessionEnd is { } end && end <= now)
        {
            _sessionEnd = null;
            expired = true;
        }

        // 自动停：手动那段直接停掉；定时、程序那两样先不保持唤醒，原因没了接着来
        var pause = CurrentPause();
        var wasActive = IsActive; // Paused 还是上一次的
        var newlyPaused = pause is not null && pause != Paused;
        Paused = pause;
        if (_stoppedWhileLocked is { } earlier && !_locked)
        {
            _stoppedWhileLocked = null;
            SayStopped(earlier, now);
        }

        if (newlyPaused && pause is { } reason)
        {
            (DateTime End, KeepAwakePause By)? stopped = _sessionEnd is { } sessionEnd ? (sessionEnd, reason) : null;
            _sessionEnd = null;
            Log.Info($"keep-awake.auto-stop reason={reason.Kind} session={stopped is not null}");
            if (stopped is { } session)
            {
                if (_locked)
                {
                    _stoppedWhileLocked = session;
                }
                else
                {
                    SayStopped(session, now);
                }
            }
            else if (reason.Kind != KeepAwakePauseKind.Locked && announcing && (wasActive || expired))
            {
                Say(T("已停止保持唤醒"), reason.Reason);
            }
        }
        else if (expired)
        {
            Say(T("保持唤醒到点了"), AfterSession(now));
        }
        else if (pause is not null)
        {
            // 停着：进出时段、程序开关都不说（没在保持唤醒）
        }
        else if (announcing && enteredOrLeft && !edited && _sessionEnd is null && app is null)
        {
            Say(inside ? T("按时段保持唤醒") : T("时段结束，不再保持唤醒"), inside ? plan.Summary : T("电脑会照常睡"));
        }
        else if (announcing && appCameOrWent && !appsEdited && _sessionEnd is null && !inside && (app ?? previousApp) is { } name)
        {
            // 因为某个程序开着才保持唤醒的开始 / 结束（mac N7）；手动开着、在时段里时本来就醒着，不说
            Say(app is not null ? T("保持唤醒 · {0}", AppOpen(name)) : T("「{0}」退出了，不再保持唤醒", name),
                app is not null ? T("退出它之后电脑照常睡") : T("电脑会照常睡"));
        }

        // 名单不空才盯着正在运行的程序
        if (list.Count > 0)
        {
            if (_appsTimer is null)
            {
                _appsTimer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
                _appsTimer.Interval = TimeSpan.FromSeconds(5);
                _appsTimer.Tick += (_, _) => Evaluate(quiet: true);
            }

            if (!_appsTimer.IsRunning)
            {
                _appsTimer.Start();
            }
        }
        else
        {
            _appsTimer?.Stop();
        }

        if (expired || enteredOrLeft || appCameOrWent)
        {
            Log.Info($"keep-awake.state expired={expired} session={_sessionEnd is not null} schedule={inside} app={app is not null}");
        }

        Apply(IsActive);
        SyncIsland();
        var next = new[] { _sessionEnd == DateTime.MaxValue ? null : _sessionEnd, plan.NextChange(now, Zone) }
            .OfType<DateTime>().DefaultIfEmpty(DateTime.MaxValue).Min();
        if (next == DateTime.MaxValue)
        {
            _wake?.Stop();
        }
        else
        {
            _wake ??= CreateTimer();
            _wake.Stop();
            // 计时器按经过的时间算（睡着时不走）：醒来另有 Evaluate 兜底；太远的先睡一天再算
            _wake.Interval = TimeSpan.FromMilliseconds(Math.Clamp((next - now).TotalMilliseconds + 50, 50, TimeSpan.FromDays(1).TotalMilliseconds));
            _wake.Start();
        }

        if (!quiet || before != (_sessionEnd, InSchedule, ByApp, Paused))
        {
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// 名单里正开着的第一个程序的名字（名单空着时不拍快照）：进程快照里按 exe 名对（KeepAwakePlan.Trigger），只认本会话里的，
    /// 名字取文件说明（同一个程序一直开着时不重新取）。本 App 自己不算。认出来的那个进程盯着它退出（Watch）。
    /// </summary>
    private static string? RunningApp(List<string> list)
    {
        if (list.Count == 0)
        {
            _byAppExe = null;
            Unwatch();
            return null;
        }

        // 先按名单筛（一般一个都不剩），剩下的才问会话：Toolhelp 列的是全机的进程，别的已登录用户开着的不算（A19）
        var mine = ClipboardFormats.SnapshotProcesses()
            .Where(pair => list.Contains(pair.Value.Name, StringComparer.OrdinalIgnoreCase) && InThisSession(pair.Key))
            .ToList();
        var running = mine.Select(pair => (pair.Value.Name, pair.Value.Name)).ToList();
        if (KeepAwakePlan.Trigger(list, running, Path.GetFileName(Environment.ProcessPath)) is not { } hit)
        {
            _byAppExe = null;
            Unwatch();
            return null;
        }

        var pid = mine.First(pair => string.Equals(pair.Value.Name, hit.Exe, StringComparison.OrdinalIgnoreCase)).Key;
        Watch(pid);
        if (string.Equals(hit.Exe, _byAppExe, StringComparison.OrdinalIgnoreCase) && ByApp is { } known)
        {
            return known;
        }

        _byAppExe = hit.Exe;
        return ClipboardFormats.ProcessImage(pid) is { } path ? ClipboardFormats.DisplayName(path) : Path.GetFileNameWithoutExtension(hit.Exe);
    }

    /// <summary>这个进程跑在本会话里（读不到会话的——受保护的、别的用户的——不算）。</summary>
    private static bool InThisSession(uint pid)
        => ProcessIdToSessionId((uint)Environment.ProcessId, out var own) && ProcessIdToSessionId(pid, out var session) && session == own;

    /// <summary>
    /// 盯着 ByApp 那个进程退出（C §7.3 1.1）：Exited 在系统线程池上来，回 UI 线程先放掉句柄（拿着句柄，它可能还留在快照里）再重算。
    /// 已经盯着同一个进程就不动；打不开（已经退出了、管理员的进程不给）就不盯，照旧靠每 5 秒那一下。
    /// </summary>
    private static void Watch(uint pid)
    {
        if (_watched is { } current && current.Id == (int)pid)
        {
            return;
        }

        Unwatch();
        var queue = DispatcherQueue.GetForCurrentThread();
        System.Diagnostics.Process? process = null;
        try
        {
            process = System.Diagnostics.Process.GetProcessById((int)pid);
            var watched = process;
            watched.Exited += (_, _) => queue?.TryEnqueue(() =>
            {
                if (ReferenceEquals(_watched, watched))
                {
                    Unwatch();
                    Evaluate(quiet: true);
                }
            });
            watched.EnableRaisingEvents = true;
            _watched = watched;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            process?.Dispose();
            Log.Info($"keep-awake.watch-skipped {ex.GetType().Name}");
        }
    }

    private static void Unwatch()
    {
        if (_watched is not { } watched)
        {
            return;
        }

        _watched = null;
        watched.Dispose();
    }

    private static DispatcherQueueTimer CreateTimer()
    {
        var timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.IsRepeating = false;
        timer.Tick += (_, _) => Evaluate();
        return timer;
    }

    /// <summary>电源请求跟上：要开、开着的屏幕档位不对就换（先起新的再还旧的，中间不留空档）；不要了就还掉。</summary>
    private static void Apply(bool on)
    {
        var display = SettingsService.Current.KeepAwakeDisplay;
        if (!on)
        {
            Release(ref _request);
            _requestDisplay = null;
            return;
        }

        if (_requestDisplay == display && _request != IntPtr.Zero)
        {
            return;
        }

        var next = Create(display);
        if (next == IntPtr.Zero)
        {
            return;
        }

        Release(ref _request);
        _request = next;
        _requestDisplay = display;
        Log.Info($"keep-awake.request display={display}");
    }

    private static unsafe IntPtr Create(bool display)
    {
        fixed (char* reason = T("Kitty Tools：保持唤醒"))
        {
            var context = new ReasonContext { Version = PowerRequestContextVersion, Flags = PowerRequestContextSimpleString, Reason = (IntPtr)reason };
            var handle = PowerCreateRequest(&context);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            {
                Log.Warn($"keep-awake.create-failed {Marshal.GetLastWin32Error()}");
                return IntPtr.Zero;
            }

            var ok = PowerSetRequest(handle, PowerRequestSystemRequired) && (!display || PowerSetRequest(handle, PowerRequestDisplayRequired));
            if (!ok)
            {
                Log.Warn($"keep-awake.set-failed {Marshal.GetLastWin32Error()}");
                CloseHandle(handle);
                return IntPtr.Zero;
            }

            return handle;
        }
    }

    private static void Release(ref IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        // 关句柄就撤掉这个请求的全部类型（PowerClearRequest 是给同一个句柄换类型用的）
        CloseHandle(handle);
        handle = IntPtr.Zero;
    }

    /// <summary>REASON_CONTEXT 只用「简单字符串」那一种：版本、标志、一个字符串指针（联合体里别的字段不读）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;
        public IntPtr Reason;
        private IntPtr _detail1;
        private IntPtr _detail2;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static unsafe partial IntPtr PowerCreateRequest(ReasonContext* context);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PowerSetRequest(IntPtr request, int type);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ProcessIdToSessionId(uint processId, out uint sessionId);

    [LibraryImport("kernel32.dll")]
    private static unsafe partial int GetSystemPowerStatus(byte* status);

    [LibraryImport("user32.dll")]
    private static unsafe partial IntPtr RegisterPowerSettingNotification(IntPtr recipient, Guid* setting, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int UnregisterPowerSettingNotification(IntPtr handle);
}
