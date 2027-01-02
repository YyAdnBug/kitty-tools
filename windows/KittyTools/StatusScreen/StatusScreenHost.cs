// 状态屏的一次会话（PLAN-v12 N5，照 mac StatusScreen/StatusScreen.swift）：进入（拦截、每屏一扇窗、保持唤醒、自动结束）、
// 退出判断（按住 Esc 或用鼠标按住退出提示两秒，Core 的 ExitHold）、挡下的触碰（计数、标题晃一下、退出提示浮出 3 秒、告示样式冒眼睛）、
// 退出密码（Core 的 Passcode，存在凭据管理器）、锁屏时让开（窗口收起、拦截暂停、屏幕常亮降成只防睡眠）、解锁 / 到时间 / 按住满了时退出。
// 定位是告示加防误触，不是安全措施：Ctrl+Alt+Del、Win+L 拦不住；忘了密码就锁屏再解锁（解锁即结束）。
// 入口：托盘、主界面、启动器直接 Enter；全局快捷键默认先出选状态的面板（StatusPicker），设置里开了「直接进入」就进排在最前面的那个。
// 退出之后拦截留到按着的键松开才撤（最多 2 秒），不然按住的 Esc 连发会落进前台程序。
// 进入后鼠标指针藏起来，挪一下就回来（mac setHiddenUntilMouseMoves；PLAN-v12 第 7 批）。
// 不遮屏（PLAN-v29 Z1，mac fe1bfc8f / f48e8317）：每块屏顶上一枚胶囊，不藏指针、不冒眼睛、不从卡片长出来；一进来先展开；「鼠标和触控板也拦」
// 关着时只拦键盘（InputBlock 不装鼠标钩子），按住胶囊的那一下由胶囊窗自己报上来。在状态屏里点托盘图标退出（RequestExit，Tray）。
// 关了「显示时间」的告示 / 透出没有那行小字（Z2，mac efca5e46）。
// 自动结束按钟点算（PLAN-v72，mac cabaef73）：睡着时定时器不走，每秒那一下和醒来那一下都看过没过点；锁着屏到点只放掉「不睡眠」，结束留给解锁。
// 拦不住键盘了马上退出、说明原因（mac 是「辅助功能」授权中途被关掉）：前台换成以管理员身份运行的程序（低级钩子收不到发给它的键，先抢一次前台，
// 抢不回来就结束；查不出是不是的按「是」算，用户 2026-12-31）、钩子断了重新装不上。退出时键盘当场还给进来之前的那个程序，画面再淡 0.15 秒。
// **测试和自检绝不能真的进入**：RunProbeAsync 用 InputBlock 的 Probe 模式（只吞带标记的注入事件，真的键盘鼠标照常放行），
// 只在自检档里、由 --status-screen-probe 打开（ShellRuntime）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace KittyTools;

internal static partial class StatusScreenHost
{
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    /// <summary>隔几秒换一份新钩子。</summary>
    private const int RenewSeconds = 5;

    private static readonly List<StatusScreenPanel> Panels = new();
    private static readonly Random Random = new();

    private static StatusPreset? _preset;

    /// <summary>提醒到点进来的：到点的是什么（写在状态屏上，退出后提示里再说一遍，PLAN-v76 R523）；自己进的是 null。</summary>
    private static string? _reminder;
    private static DateTime _startedAt;
    private static DateTime _startedUtc;
    private static int _elapsed;
    private static int _touches;
    private static ExitHold _hold = new();
    private static Passcode? _passcode;
    private static bool _asking;
    private static bool _showsHint;
    private static bool _holding;
    private static bool _animates;
    private static bool _locked;
    private static bool _probe;
    private static Peek? _peek;
    private static PeekEdge? _lastPeekEdge;
    private static (int X, int Y, long At)? _lastMouse;
    private static double _travelled;

    /// <summary>进来之前的前台窗口：退出时键盘还给它。</summary>
    private static HWND _previous;

    /// <summary>正在等那一下抢前台的结果（GuardForeground）。</summary>
    private static bool _guarding;

    /// <summary>告示那一列现在挪开了多少（换屏重摆时照着摆）。</summary>
    private static (double X, double Y) _drift;

    private static DispatcherQueueTimer? _tickTimer;
    private static DispatcherQueueTimer? _autoEndTimer;
    private static DispatcherQueueTimer? _holdTimer;
    private static DispatcherQueueTimer? _hintTimer;
    private static DispatcherQueueTimer? _promptTimer;
    private static DispatcherQueueTimer? _peekTimer;
    private static DispatcherQueueTimer? _lingerTimer;

    /// <summary>在状态屏里（退出的那一刻就不算了：拦截可能还在等按着的键松开）。热键、复制即译在这期间不响应。</summary>
    public static bool Active { get; private set; }

    /// <summary>退出之后（App 退出时不发）：在状态屏里时到点的提醒这会儿再出（mac onExit，提醒 C11）。</summary>
    public static event Action? Exited;

    /// <summary>设置里的状态列表（收拾过的；没存过 = 自带的四个）。</summary>
    public static List<StatusPreset> Presets => StatusPresets.Load(SettingsService.Current.StatusScreenPresets);

    // ---- 退出密码（凭据管理器；不进设置文件、不跟导出和备份走）

    private static string PasscodeTarget => Credentials.Target(Passcode.Account);

    /// <summary>读不到就当没设：宁可少一道验证，也不把人关在里面。</summary>
    public static Passcode? LoadPasscode()
    {
        try
        {
            return Passcode.Parse(Credentials.Get(PasscodeTarget));
        }
        catch (Exception ex)
        {
            Log.Warn($"status.passcode-read-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>存（null = 移除）。返回之后以读回来的为准。</summary>
    public static void SavePasscode(string? text)
    {
        if (text is null)
        {
            Credentials.Delete(PasscodeTarget);
        }
        else if (Passcode.Parse(text) is not null)
        {
            Credentials.Set(PasscodeTarget, text);
        }

        Log.Info($"status.passcode-saved set={LoadPasscode() is not null}");
    }

    // ---- 进入

    /// <summary>按 id 进入（托盘、主界面、启动器的状态项；提醒的「进入状态屏」找不到时用排在最前面的那个）。返回进不去的原因。</summary>
    public static string? Enter(string id, bool quiet = false, bool fallbackToFirst = false, string? reminder = null)
    {
        var presets = Presets;
        var preset = presets.FirstOrDefault(item => item.Id == id) ?? (fallbackToFirst ? presets.FirstOrDefault() : null);
        return preset is null ? T("找不到这个状态") : Enter(preset, quiet: quiet, reminder: reminder);
    }

    /// <summary>
    /// 进入一个状态。正在截图框选 / 长截图时不进（响一声）；正在录屏 / 录音时提示「先停止这一段」（录制条会被盖住、退出前停不了）；
    /// 拦截建不起来、窗口建不出来都不进。probe：自检（只拦带标记的注入事件，不记「上次进入」）。
    /// 返回进不去的原因（null = 进去了 / 本来就在里面）；quiet：不响、不出提示（提醒「进入状态屏」进不去时退成全屏、把原因写在全屏上）。
    /// growFrom：从选状态的面板进来时那张卡片在屏幕上的位置（物理像素）——它所在那块屏的画面从它长到整屏（R107，mac Z14a），其余照常；
    /// 减弱动态效果时不长。previous：进来之前的前台窗口（选状态的面板自己占着前台，它记着原来的那个）；不给就是现在的前台。
    /// reminder：提醒到点进来的，到点的是什么（标题）。
    /// </summary>
    public static string? Enter(
        StatusPreset preset, bool probe = false, bool quiet = false, PixelRect? growFrom = null, HWND previous = default, string? reminder = null)
    {
        // 自带的状态没改过的按界面语言显示（PLAN-v37 E：存的照旧是中文），id 和别的字段不变
        preset = StatusPresets.Displayed(preset);
        if (Active)
        {
            return null;
        }

        if (!probe && !Features.IsOn(Feature.StatusScreen))
        {
            return T("状态屏插件没添加");
        }

        if (ScreenshotSession.IsActive || ScrollingCapture.Active)
        {
            if (!quiet)
            {
                SystemSound.Beep();
            }

            return T("正在截图");
        }

        if (RecordingHost.IsRecording || RecordingCountdown.Active)
        {
            if (!quiet)
            {
                NoticeHost.Show(T("正在录屏"), T("先停止这一段再进入状态屏"), NoticeTone.Warning);
            }

            return T("正在录屏");
        }

        // 录音条开着、还没开始录的不算（mac audioRecorder.isStarted）
        if (AudioHost.IsRecording && !AudioHost.IsArmed)
        {
            if (!quiet)
            {
                NoticeHost.Show(T("正在录音"), T("先停止这一段再进入状态屏"), NoticeTone.Warning);
            }

            return T("正在录音");
        }

        // 上一次退出后还在等按键松开的拦截：先撤，不叠两个。
        EndLinger();
        // 便签屏幕边缘那叠连打开着的便签一起收（先落盘）；浮动便签不收（状态屏盖在它上面）。
        if (!probe)
        {
            NoteDeck.Suspend(NoteDeck.Suspension.All);
        }

        // 密码趁键盘鼠标还没被拦先读好。
        var passcode = probe ? null : LoadPasscode();
        var front = Foreground.Get();
        _previous = previous != default ? previous : front != default && !Foreground.IsOurs(front) ? front : default;
        _hold = new ExitHold();
        if (!InputBlock.Start(OnInput, OnMouseMoved, probe, pointer: StatusPresets.StopsPointer(preset), lost: OnBlockLost))
        {
            if (!quiet)
            {
                NoticeHost.Show(T("没能进入状态屏"), T("键盘鼠标的拦截没建起来"), NoticeTone.Error);
            }

            return T("键盘鼠标的拦截没建起来");
        }

        Active = true;
        if (!HiddenWindow.SessionNotices)
        {
            StartLockPoll();
        }

        _probe = probe;
        _preset = preset;
        _reminder = string.IsNullOrEmpty(reminder) ? null : reminder;
        _passcode = passcode;
        _asking = false;
        _showsHint = false;
        _holding = false;
        _locked = false;
        _touches = 0;
        _peek = null;
        _lastPeekEdge = null;
        _lastMouse = null;
        _travelled = 0;
        _startedAt = DateTime.Now;
        _startedUtc = DateTime.UtcNow;
        _elapsed = 0;
        _drift = (0, 0);
        _guarding = false;
        _animates = StatusScreenRules.Animates(SettingsService.Current.StatusScreenAnimations, Motion.Reduced);
        try
        {
            HidePanels();
            // 不遮屏的胶囊不从卡片长出来（mac）
            ArrangePanels(Motion.Reduced || preset.Style == StatusPresets.Clear ? null : growFrom);
        }
        catch (Exception ex)
        {
            Log.Error("status.panels-failed", ex);
            Exit(StatusExitReason.Quit);
            if (!quiet)
            {
                NoticeHost.Show(T("没能进入状态屏"), T("屏幕上的告示没建起来"), NoticeTone.Error);
            }

            return T("屏幕上的告示没建起来");
        }

        // R74：拿前台没拿到、前台还是提权的程序（以管理员身份运行的终端、安装程序）：普通权限的低级键盘钩子收不到发给它的键，
        // 进去了也挡不住键盘、按住 Esc 也退不出。不进：提醒退成全屏，快捷键进入给一句原因。
        // ponytail: 不遮屏只拦键盘时，进去之后用鼠标点进以管理员身份运行的窗口，键会漏给它（钩子收不到、前台也抢不回来；mac 是安全输入开着时
        // 0.3 秒抢回 key）。要堵得让程序带 uiAccess 签名或提权运行，或那时退成连鼠标一起拦。
        if (!probe && ElevatedForeground())
        {
            Log.Warn("status.enter-refused elevated-foreground");
            Exit(StatusExitReason.Quit);
            if (!quiet)
            {
                NoticeHost.Show(T("没能进入状态屏"), T("前台是以管理员身份运行的程序，挡不住它的键盘；先切到别的窗口再试"), NoticeTone.Warning);
            }

            return T("前台是以管理员身份运行的程序");
        }

        if (!probe)
        {
            HideCursor();
        }

        SetPower(preset.Power);
        _tickTimer = Timer(1000, repeating: true, Tick);
        if (preset.AutoEndMinutes > 0)
        {
            _autoEndTimer = Timer(preset.AutoEndMinutes * 60_000, repeating: false, () =>
            {
                if (_locked)
                {
                    // 锁着屏到点：结束留给解锁（锁着时结束，「状态屏已结束」没人看到），但别再拦着电脑睡觉
                    SetPower(StatusPresets.Normal);
                }
                else
                {
                    Exit(StatusExitReason.AutoEnd);
                }
            });
        }

        HiddenWindow.Message += OnSystemMessage;
        HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
        ScheduleIdlePeek();
        // 不遮屏：一进来先展开一会儿，说清楚怎么退出（mac）
        if (preset.Style == StatusPresets.Clear)
        {
            RevealHint();
        }

        var howToExit = StatusScreenRules.ExitWording(passcode is not null);
        Panels.FirstOrDefault()?.Announce(_reminder is { } due
            ? T("提醒：{0}。状态屏：{1}。{2}", due, preset.Title, howToExit)
            : T("状态屏：{0}。{1}", preset.Title, howToExit));
        if (!probe)
        {
            // 真进来了才记：选状态的面板下次默认选中它。
            SettingsService.Current.StatusScreenLastPreset = preset.Id;
            SettingsService.Save();
        }

        Log.Info($"status.enter style={preset.Style} power={preset.Power} auto={preset.AutoEndMinutes} screens={Panels.Count} probe={probe} " +
                 $"pointer={StatusPresets.StopsPointer(preset)} time={StatusPresets.ShowsClock(preset)}");
        Tray.Refresh();
        return null;
    }

    /// <summary>前台不是状态屏自己的窗口，而且是提权进程、或者查不出是不是（本进程没提权时）：低级钩子多半收不到发给它的键。</summary>
    private static unsafe bool ElevatedForeground()
    {
        var foreground = (IntPtr)PInvoke.GetForegroundWindow().Value;
        if (foreground == IntPtr.Zero || Panels.Any(panel => panel.Handles.Contains(foreground)))
        {
            return false;
        }

        var pid = Foreground.PidOf(new HWND(foreground));
        return pid != 0 && pid != (uint)Environment.ProcessId && !Foreground.IsProcessElevated((uint)Environment.ProcessId) && MayBeElevated(pid);
    }

    /// <summary>
    /// 是提权进程，或者查不出来。标准账户的电脑上 UAC 输的是另一个管理员账户的密码，那个程序跑在别的用户名下，普通权限连打开它都会被拒：
    /// 宁可多退一次，不许盖着屏却拦不住（用户 2026-12-31）。Foreground.IsProcessElevated 查不出来算「不是」，粘贴、划词那些照旧用它。
    /// </summary>
    private static unsafe bool MayBeElevated(uint pid)
    {
        var process = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        HANDLE token = default;
        try
        {
            var elevation = default(TOKEN_ELEVATION);
            var size = (uint)sizeof(TOKEN_ELEVATION);
            if (process == default || !PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, &token) ||
                !PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, size, &size))
            {
                Log.Warn($"status.elevation-unknown error={Marshal.GetLastWin32Error()}");
                return true;
            }

            return elevation.TokenIsElevated != 0;
        }
        finally
        {
            if (token != default)
            {
                PInvoke.CloseHandle(token);
            }

            if (process != default)
            {
                PInvoke.CloseHandle(process);
            }
        }
    }

    /// <summary>收起剪贴板、启动器、翻译浮窗、主界面、选状态的面板（固定的也收）。</summary>
    private static void HidePanels()
    {
        OverlayHost.Hide(restoreForeground: false);
        TranslateHost.Hide(restoreForeground: false);
        HomePanel.Hide(restoreForeground: false);
        StatusPicker.Hide();
    }

    /// <summary>
    /// 每块屏一扇（进入时、显示器变了时）；鼠标所在那块拿前台。growFrom：卡片中心所在那块屏从卡片长出来（只在进入时给）。
    /// 换屏时（mac arrangePanels）：位置、大小、缩放都没变的那几块一点不动；变了的在新地方重摆，不淡入、不重演出场；多出来的屏照进入时那样出来；
    /// 少了的收掉。换完屏前台不在自己手里（拿着前台的那块屏拔掉了）就让鼠标所在那块拿回来（mac 同）。
    /// </summary>
    private static void ArrangePanels(PixelRect? growFrom = null)
    {
        var old = Panels.ToList();
        Panels.Clear();
        if (_preset is not { } preset)
        {
            old.ForEach(panel => panel.Close());
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        var footer = Footer();
        var before = old.Count;
        var taken = before == 0;
        var monitors = ScreenCapture.Monitors().ToList();
        var growing = growFrom is { } card
            ? StatusScreenRules.GrowingIndex(card, monitors.Select(monitor => new PixelRect(
                monitor.Bounds.Left, monitor.Bounds.Top, monitor.Bounds.Width, monitor.Bounds.Height)).ToList())
            : -1;
        try
        {
            for (var index = 0; index < monitors.Count; index++)
            {
                var (bounds, scale) = monitors[index];
                // 不遮屏的胶囊还跟着工作区走（任务栏挪了、换了主屏）：换屏时一律重摆
                var kept = preset.Style == StatusPresets.Clear ? null : old.FirstOrDefault(item => item.Bounds == bounds && Math.Abs(item.Scale - scale) < 0.001);
                if (kept is not null)
                {
                    old.Remove(kept);
                    Panels.Add(kept);
                    continue;
                }

                var panel = new StatusScreenPanel(bounds, scale, preset, _animates, _passcode is not null, _reminder) { OnPointer = OnInput };
                Panels.Add(panel);
                var again = index < before;
                // 鼠标在新摆的这块上：它自己露面时会拿前台
                taken |= panel.Contains(cursor.X, cursor.Y);
                panel.Present(key: panel.Contains(cursor.X, cursor.Y), footer, index == growing ? growFrom : null, again);
                panel.SetDrift(_drift, again: true);
            }
        }
        finally
        {
            // 少了的屏、挪了地方重摆过的那几扇；建到一半抛了也别把旧的留在屏上
            old.ForEach(panel => panel.Close());
        }

        if (!taken && !_probe)
        {
            TakeForeground();
        }
    }

    /// <summary>前台不在状态屏自己的窗口上时，让鼠标所在那块屏的那一扇（没有就第一块）拿回来。不遮屏的胶囊从来不拿前台。</summary>
    private static void TakeForeground()
    {
        PInvoke.GetCursorPos(out var cursor);
        var key = (Panels.FirstOrDefault(panel => panel.Contains(cursor.X, cursor.Y)) ?? Panels.FirstOrDefault())?.KeyWindow ?? IntPtr.Zero;
        var foreground = (IntPtr)Foreground.Get();
        if (key != IntPtr.Zero && !Panels.Any(panel => panel.Handles.Contains(foreground)))
        {
            Foreground.Restore(new HWND(key));
        }
    }

    /// <summary>显示器插拔、改分辨率（WM_DISPLAYCHANGE）：按现在的屏幕重摆。锁着屏时不摆（解锁就结束了）。</summary>
    public static void OnDisplaysChanged()
    {
        if (!Active || _locked)
        {
            return;
        }

        try
        {
            ArrangePanels();
            UpdateOverlays();
        }
        catch (Exception ex)
        {
            Log.Error("status.rearrange-failed", ex);
            Exit(StatusExitReason.Quit);
            // Quit 是 App 要退出时的收场、不发 Exited；这里 App 还在跑：状态屏期间压着的提醒要当场再看一遍。
            Exited?.Invoke();
        }
    }

    /// <summary>告示那一行小字；不显示时间（熄屏、不遮屏、关了「显示时间」）是 null，那一行不要。</summary>
    private static string? Footer()
        => _preset is { } preset && StatusPresets.ShowsClock(preset)
            ? StatusScreenRules.Footer(StatusScreenRules.StartedText(_startedAt), _elapsed, preset.AutoEndMinutes)
            : null;

    /// <summary>
    /// 每秒：小字、窗口再提到最上面；跨了分钟时告示挪个位置（防残影）；每 5 秒换一份新钩子（系统万一摘了旧的；按键漏过去当场换，见 InputBlock.Watch，
    /// 滚轮、鼠标挪动看不出漏没漏，靠这一下）。
    /// 不显示时间的照旧每秒一拍（mac 一分钟一拍）：这一拍还管拦截的报平安（Heartbeat）和把窗口提到最上面，只是不换小字。
    /// </summary>
    private static void Tick()
    {
        // 报平安：UI 线程卡住超过 5 秒拦截自己放行（InputBlock.Heartbeat）。
        InputBlock.Heartbeat();
        if (!Active || _locked || _preset is not { } preset)
        {
            return;
        }

        var seconds = Seconds();
        if (StatusScreenRules.IsOver(seconds, preset.AutoEndMinutes))
        {
            Exit(StatusExitReason.AutoEnd);
            return;
        }

        GuardForeground();
        var minuteChanged = seconds / 60 != _elapsed / 60;
        var renews = seconds / RenewSeconds != _elapsed / RenewSeconds;
        _elapsed = seconds;
        var footer = Footer();
        foreach (var panel in Panels)
        {
            if (footer is not null)
            {
                panel.SetFooter(footer);
            }

            panel.RaiseAll();
        }

        if (minuteChanged)
        {
            _drift = StatusScreenRules.Drift(seconds / 60);
            foreach (var panel in Panels)
            {
                panel.SetDrift(_drift);
            }
        }

        if (renews)
        {
            InputBlock.Refresh();
        }
    }

    /// <summary>进来多少秒了：按钟点（睡着的那一段也算；mac 按 startedAt 算）。系统时间往回调过的不算成负的。</summary>
    private static int Seconds() => (int)Math.Max(0, Math.Round((DateTime.UtcNow - _startedUtc).TotalSeconds));

    private static void OnSystemMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        // WM_POWERBROADCAST：7 = PBT_APMRESUMESUSPEND、0x12 = PBT_APMRESUMEAUTOMATIC
        if (message == 0x0218 && wParam.Value is 7 or 0x12)
        {
            Woke();
        }
    }

    /// <summary>
    /// 电脑醒了（mac woke）：睡过了点就结束；没过的换一份新钩子、小字当场跟上。醒来是锁着的不管（锁屏那条通知可能还没到），解锁就结束——
    /// 只是过了点就别再拦着它睡。
    /// </summary>
    private static void Woke()
    {
        if (!Active || _preset is not { } preset)
        {
            return;
        }

        if (_locked || SessionLock.IsLocked() == true)
        {
            if (StatusScreenRules.IsOver(Seconds(), preset.AutoEndMinutes))
            {
                SetPower(StatusPresets.Normal);
            }

            return;
        }

        InputBlock.Refresh();
        Tick();
    }

    // ---- 拦不住了（mac revoked）

    /// <summary>键盘鼠标的钩子断了、重新装不上：马上退出，不留一块拦不住键盘的告示。</summary>
    private static void OnBlockLost()
    {
        if (Active && !_locked)
        {
            Exit(StatusExitReason.HookLost);
        }
    }

    private static void OnForegroundChanged(IntPtr hwnd) => GuardForeground();

    /// <summary>
    /// 前台换成了以管理员身份运行的程序（弹出来的安装程序、任务管理器；不遮屏里自己点过去的）：低级钩子收不到发给它的键，挡不住、按住 Esc 也退不出。
    /// 先把前台抢回来（告示、透出、熄屏；不遮屏的胶囊从来不拿前台），0.3 秒后还在它那儿就结束、说为什么。前台一换就看，每秒那一下兜底。
    /// </summary>
    private static void GuardForeground()
    {
        if (!Active || _locked || _probe || _guarding || !ElevatedForeground())
        {
            return;
        }

        _guarding = true;
        Log.Warn("status.elevated-foreground");
        TakeForeground();
        OneShotTimer.Run(DispatcherQueue.GetForCurrentThread()!, TimeSpan.FromMilliseconds(300), () =>
        {
            _guarding = false;
            if (Active && !_locked && ElevatedForeground())
            {
                Exit(StatusExitReason.Elevated);
            }
        });
    }

    // ---- 事件

    /// <summary>拦截交过来的按键和鼠标键。</summary>
    private static void OnInput(StatusInput input)
    {
        var now = Environment.TickCount64;
        if (!Active)
        {
            // 已经退出、拦截还留着：只等按着的键松开。
            _hold.Handle(input, now);
            if (!_hold.IsAnythingDown(now))
            {
                EndLinger();
            }

            return;
        }

        if (_locked)
        {
            return;
        }

        if (_asking)
        {
            TypePasscode(input, now);
            return;
        }

        // 不遮屏：胶囊一直在（收着时是表情那一块），按住它就是按住退出提示（mac clearHit）
        var hints = _showsHint || _preset?.Style == StatusPresets.Clear ? Panels.Select(panel => panel.HintHit).ToList() : null;
        var touched = _hold.Handle(input, now, hints);
        SyncHold();
        if (!touched)
        {
            return;
        }

        _touches++;
        foreach (var panel in Panels)
        {
            panel.Shake();
        }

        RevealHint();
    }

    /// <summary>鼠标挪了：一阵里（中间停不超过 1 秒）累计超过 40 DIP 就浮出退出提示。</summary>
    private static void OnMouseMoved(int x, int y)
    {
        RevealCursor();
        if (!Active || _locked)
        {
            return;
        }

        var now = Environment.TickCount64;
        var scale = Panels.FirstOrDefault(panel => panel.Contains(x, y))?.Scale ?? 1;
        if (_lastMouse is { } last && now - last.At < 1000)
        {
            _travelled += Math.Sqrt(Math.Pow(x - last.X, 2) + Math.Pow(y - last.Y, 2)) / scale;
        }
        else
        {
            _travelled = 0;
        }

        _lastMouse = (x, y, now);
        if (_travelled <= StatusScreenRules.MouseTravelDip)
        {
            return;
        }

        _travelled = 0;
        RevealHint();
    }

    /// <summary>退出判断变了（开始按住 / 取消）：进度环跟上，起 / 撤到点的计时；提示（开着的话）连同进度环一起出来。</summary>
    private static void SyncHold()
    {
        var holding = _hold.Holding is not null;
        if (holding == _holding)
        {
            return;
        }

        _holding = holding;
        _holdTimer?.Stop();
        _holdTimer = null;
        if (holding)
        {
            ScheduleHoldEnd(ExitHold.DurationMs);
        }

        RevealHint();
        UpdateOverlays();
    }

    private static void ScheduleHoldEnd(long milliseconds)
    {
        _holdTimer = Timer((int)Math.Max(1, milliseconds), repeating: false, () =>
        {
            if (!Active || _hold.Remaining(Environment.TickCount64) is not { } rest)
            {
                return;
            }

            if (rest <= 0)
            {
                HoldCompleted();
            }
            else
            {
                ScheduleHoldEnd(rest);
            }
        });
    }

    // ---- 退出密码

    /// <summary>按住满了：没设密码直接退出；设了的浮出密码框，输对了才退出。之后再按 Esc 是「不输了」。</summary>
    private static void HoldCompleted()
    {
        if (_passcode is not { } passcode)
        {
            Exit(StatusExitReason.Held);
            return;
        }

        _asking = true;
        passcode.Begin();
        _hold.Cancel();
        SyncHold();
        _hintTimer?.Stop();
        _showsHint = false;
        _peek = null;
        UpdateOverlays();
        RestartPromptTimer();
        Panels.FirstOrDefault()?.Announce(T("输入密码退出，按 Esc 取消"));
    }

    /// <summary>在状态屏里点了托盘图标（mac 菜单栏的「退出「X」」requestExit）：没设密码直接退出，设了的同按住满了——浮出密码框。</summary>
    public static void RequestExit()
    {
        if (!Active || _locked)
        {
            return;
        }

        HoldCompleted();
    }

    /// <summary>密码框开着时：数字、Backspace、Esc 归它，别的不理（不算触碰、不晃）。退出判断只跟着记哪些键还按着。</summary>
    private static void TypePasscode(StatusInput input, long now)
    {
        _hold.Handle(input, now);
        _hold.Cancel();
        if (_passcode is not { } passcode)
        {
            return;
        }

        var outcome = passcode.Handle(input, now);
        switch (outcome)
        {
            case PasscodeOutcome.Ignored:
                return;
            case PasscodeOutcome.Matched:
                Exit(StatusExitReason.Held);
                return;
            case PasscodeOutcome.Cancelled or PasscodeOutcome.GaveUp:
                ClosePrompt();
                return;
            case PasscodeOutcome.Wrong:
                Panels.FirstOrDefault()?.Announce(T("密码不对"));
                break;
        }

        RestartPromptTimer();
        UpdateOverlays();
    }

    private static void RestartPromptTimer()
    {
        _promptTimer?.Stop();
        _promptTimer = Timer((int)Passcode.IdleMs, repeating: false, ClosePrompt);
    }

    /// <summary>收起密码框（Esc、连错太多次、一阵没按键、锁屏）：回到告示，要退出得重新按住。</summary>
    private static void ClosePrompt()
    {
        _promptTimer?.Stop();
        _promptTimer = null;
        if (!_asking)
        {
            return;
        }

        _asking = false;
        // 回到告示：指针再藏起来（mac closePrompt 的 hideCursor，挪一下鼠标又会出来）。自检不藏。
        if (!_probe)
        {
            HideCursor();
        }

        UpdateOverlays();
    }

    // ---- 退出提示和眼睛

    /// <summary>
    /// 退出提示浮出 3 秒（设置里关了就不出，只剩按住 Esc）；告示、透出冒眼睛、和它同起同落。密码框开着时都不出。
    /// 不遮屏的胶囊就是提示：设置里关了也照样展开（不然屏幕上什么都看不出来，mac 同）。
    /// </summary>
    private static void RevealHint()
    {
        if (_asking || _preset is not { } preset)
        {
            return;
        }

        var hint = preset.Style == StatusPresets.Clear || SettingsService.Current.StatusScreenExitHint;
        var eyes = StatusScreenRules.Peeks(preset.Style, _animates);
        if (!hint && !eyes)
        {
            return;
        }

        _showsHint = hint;
        if (eyes)
        {
            PeekOut(clearOfHint: hint);
        }

        StartDwell();
        UpdateOverlays();
    }

    /// <summary>退出提示和眼睛露 3 秒再收（每次重新计；按住期间到点不收）。</summary>
    private static void StartDwell()
    {
        _hintTimer?.Stop();
        _hintTimer = Timer((int)StatusScreenRules.HintDwellMs, repeating: false, () =>
        {
            if (!Active || _holding)
            {
                return;
            }

            _showsHint = false;
            _peek = null;
            // 提示收了：指针再藏起来（mac startDwell 的 hideCursor）。自检不藏。
            if (!_probe)
            {
                HideCursor();
            }

            UpdateOverlays();
        });
    }

    /// <summary>眼睛探出来：随机挑一处（和上一次不同边）。已经露着就不换地方。</summary>
    private static void PeekOut(bool clearOfHint)
    {
        if (_peek is not null)
        {
            return;
        }

        var next = StatusScreenRules.RandomPeek(_lastPeekEdge, clearOfHint, Random);
        _lastPeekEdge = next.Edge;
        _peek = next;
    }

    /// <summary>没人碰的时候眼睛隔 15–45 秒自己冒出来看一眼；到点时正忙着（提示浮着、眼睛露着、密码框开着、锁着屏）就跳过这一次。</summary>
    private static void ScheduleIdlePeek()
    {
        _peekTimer?.Stop();
        _peekTimer = null;
        if (!Active || _preset is not { } preset || !StatusScreenRules.Peeks(preset.Style, _animates))
        {
            return;
        }

        _peekTimer = Timer(Random.Next(StatusScreenRules.PeekGapMinMs, StatusScreenRules.PeekGapMaxMs), repeating: false, () =>
        {
            ScheduleIdlePeek();
            if (_locked || _asking || _showsHint || _peek is not null)
            {
                return;
            }

            PeekOut(clearOfHint: false);
            StartDwell();
            UpdateOverlays();
        });
    }

    /// <summary>把现在的提示、进度环、密码框、眼睛交给每块屏。</summary>
    private static void UpdateOverlays()
    {
        foreach (var panel in Panels)
        {
            panel.SetHint(_showsHint && !_asking, _holding);
            panel.SetPasscode(_asking ? _passcode : null);
            panel.SetPeek(_asking ? null : _peek);
        }
    }

    // ---- 锁屏

    private static DispatcherQueueTimer? _lockPoll;

    /// <summary>锁屏之后确实看到过「锁着」：轮询只在看到过之后才认「解锁了」（mac sawAway；刚锁的那一下读到的可能还是没锁）。</summary>
    private static bool _sawAway;

    /// <summary>
    /// 每 2 秒查一次锁没锁（SessionLock），照通知那样让开、结束。两种时候跑：收不到锁屏 / 解锁的通知时（REVIEW R79：
    /// WTSRegisterSessionNotification 失败）从进来就跑；锁屏之后都跑（mac awayTimer：解锁的通知万一没到，画面收着、没有别的路能退出）。
    /// 退出时停。
    /// </summary>
    private static void StartLockPoll()
    {
        if (_lockPoll is null)
        {
            _lockPoll = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
            _lockPoll.Interval = TimeSpan.FromSeconds(2);
            _lockPoll.Tick += (_, _) =>
            {
                switch (SessionLock.IsLocked())
                {
                    case true when !_locked:
                        Locked();
                        _sawAway = true;
                        break;
                    case true:
                        _sawAway = true;
                        break;
                    case false when _locked && _sawAway:
                        Unlocked();
                        break;
                }
            };
        }

        _lockPoll.Start();
        Log.Info("status.lock-poll on");
    }

    /// <summary>
    /// 锁屏、会话切走（WTS_SESSION_LOCK）：不拦输入、窗口收掉（解锁就结束，不会再露出来：画面、表情的帧当场放掉）；「屏幕常亮」降成只防睡眠
    /// （不然锁屏界面一直亮着）。每秒那一下也停（mac 设置焕新 5b E4），到点自动结束的那个留着：锁着时到点只放掉防睡眠。
    /// </summary>
    public static void Locked()
    {
        if (!Active || _locked)
        {
            return;
        }

        _locked = true;
        _sawAway = SessionLock.IsLocked() == true;
        InputBlock.Pause();
        _hold.Reset();
        SyncHold();
        _hintTimer?.Stop();
        _peekTimer?.Stop();
        _tickTimer?.Stop();
        StartLockPoll();
        _showsHint = false;
        _peek = null;
        ClosePrompt();
        _lastMouse = null;
        foreach (var panel in Panels)
        {
            panel.Close();
        }

        Panels.Clear();

        if (_preset?.Power == StatusPresets.DisplayOn)
        {
            SetPower(StatusPresets.Awake);
        }

        Log.Info("status.locked");
    }

    /// <summary>解锁回来（WTS_SESSION_UNLOCK）：结束（mac Z9：想真防人就进入之后再锁屏）。</summary>
    public static void Unlocked()
    {
        if (Active && _locked)
        {
            Exit(StatusExitReason.Unlocked);
        }
    }

    // ---- 退出

    public static void Exit(StatusExitReason reason)
    {
        if (!Active || _preset is not { } preset)
        {
            return;
        }

        Active = false;
        Tray.Refresh();
        _lockPoll?.Stop();
        HiddenWindow.Message -= OnSystemMessage;
        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        var seconds = Seconds();
        foreach (var timer in new[] { _tickTimer, _autoEndTimer, _holdTimer, _hintTimer, _promptTimer, _peekTimer })
        {
            timer?.Stop();
        }

        _tickTimer = _autoEndTimer = _holdTimer = _hintTimer = _promptTimer = _peekTimer = null;
        _asking = false;
        _passcode = null;
        SetPower(StatusPresets.Normal);
        // 键盘先还回去再淡（mac orderOut：窗口当场移走、画面由系统淡出）：淡的这一会儿接着打的字不会被吞
        if (reason != StatusExitReason.Quit && _previous != default && Foreground.IsOurs(Foreground.Get()))
        {
            Foreground.Restore(_previous);
        }

        _previous = default;
        foreach (var panel in Panels)
        {
            panel.Close(fades: reason != StatusExitReason.Quit);
        }

        Panels.Clear();
        RevealCursor();
        // 鼠标没拦着时用鼠标按住胶囊退出的：胶囊窗关了、钩子又不收鼠标，那一下松开谁都收不到，不等它（mac 同）
        if (!StatusPresets.StopsPointer(preset))
        {
            _hold.Handle(new StatusInput(StatusInputKind.LeftUp), Environment.TickCount64);
        }

        // 按着的键（按住退出的 Esc / 左键）还没松：拦截留到松开，最多 2 秒；App 要退出、拦不住了、没有键按着就当场撤。
        if (reason == StatusExitReason.Quit || StatusScreenRules.LostBlock(reason) || !_hold.IsAnythingDown(Environment.TickCount64))
        {
            EndLinger();
        }
        else
        {
            _lingerTimer = Timer((int)StatusScreenRules.LingerLimitMs, repeating: false, EndLinger);
        }

        Log.Info($"status.exit reason={reason} seconds={seconds} touches={_touches} swallowed={InputBlock.Swallowed}");
        if (reason == StatusExitReason.Quit)
        {
            return;
        }

        // 提醒叫进来的：再说一遍提醒的是什么（熄屏上什么都不写；进去时人不在跟前）。拦不住了退出的照旧说状态屏结束了
        NoticeHost.ShowWith(
            _reminder is { } earlier && !StatusScreenRules.LostBlock(reason) ? T("刚才的提醒：{0}", earlier) : T("状态屏已结束"),
            StatusScreenRules.Summary(reason, seconds, _touches, preset.AutoEndMinutes),
            StatusScreenRules.LostBlock(reason) ? NoticeTone.Warning : NoticeTone.Normal, Glyphs.Monitor, null);
        Exited?.Invoke();
    }

    /// <summary>撤拦截（退出后等到按键松开、等满了、App 退出、又要进入时）。</summary>
    private static void EndLinger()
    {
        _lingerTimer?.Stop();
        _lingerTimer = null;
        InputBlock.Stop();
    }

    // ---- 电源

    /// <summary>照常不拦；不睡眠只防系统闲置睡眠；屏幕常亮连显示器闲置熄灭一起防（同录屏）。</summary>
    private static void SetPower(string power)
    {
        PowerFlags = power switch
        {
            StatusPresets.DisplayOn => EsSystemRequired | EsDisplayRequired,
            StatusPresets.Awake => EsSystemRequired,
            _ => 0,
        };
        RecordingSaves.KeepAwake();
    }

    /// <summary>自检：不进状态屏，只当它要了 / 放了这一档（KeepAwakeProbe）。</summary>
    internal static void SetPowerForProbe(string power) => SetPower(power);

    /// <summary>状态屏这会儿要的那几位。SetThreadExecutionState 一个线程只有一份、后设的盖掉先设的，录制也在界面线程上设：合在 RecordingSaves.KeepAwake 一处设。</summary>
    internal static uint PowerFlags { get; private set; }

    private static DispatcherQueueTimer Timer(int milliseconds, bool repeating, Action action)
    {
        var timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = repeating;
        timer.Tick += (_, _) => action();
        timer.Start();
        return timer;
    }

    // ---- 自检

    public const string ProbeArgument = "--status-screen-probe=";

    /// <summary>
    /// 自检（自检档，--status-screen-probe=&lt;目录&gt;）：自带的几个状态各进一次 Probe 模式（只吞带标记的注入事件，真的键盘鼠标照常放行），
    /// 每次：截各屏的窗口 → 发一个带标记的 A（看有没有被吞、标题晃）→ 浮出退出提示再截 → 发带标记的 Esc 按住 2.3 秒（看会不会退出）。
    /// 不遮屏（清洁键盘，只装键盘钩子）多等 3.5 秒截一张收着的；最后再进一次清洁键盘、调 RequestExit（托盘图标那条路）看退没退出。
    /// 屏幕会被盖住约 25 秒、前台被拿走，跑之前跟用户说一声；结果写日志 status.probe-*，图存进目录。
    /// </summary>
    public static async Task RunProbeAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var preset in StatusPresets.BuiltIn())
        {
            Enter(preset, probe: true);
            if (!Active)
            {
                Log.Warn($"status.probe-enter-failed style={preset.Style}");
                continue;
            }

            await Task.Delay(1200);
            // issue #38：整屏窗正好盖住每块屏（窗口不比屏大，多屏时不压到隔壁屏上）
            for (var index = 0; index < Panels.Count; index++)
            {
                if (Panels[index].FrameReport() is { } frame)
                {
                    Log.Info($"status.probe-frame style={preset.Style} screen={index} {frame}");
                }
            }

            await SnapAsync(directory, preset.Style + "-entered");
            InputBlock.SendProbeKey(0x41);
            await Task.Delay(300);
            Log.Info($"status.probe-key style={preset.Style} swallowed={InputBlock.Swallowed} touches={_touches} active={Active}");
            await SnapAsync(directory, preset.Style + "-touched");
            if (preset.Style == StatusPresets.Clear)
            {
                // 3 秒没人碰收起：缩成只剩表情的小方块，还在正中
                await Task.Delay(3500);
                for (var index = 0; index < Panels.Count; index++)
                {
                    if (Panels[index].FrameReport() is { } frame)
                    {
                        Log.Info($"status.probe-frame style={preset.Style} collapsed screen={index} {frame}");
                    }
                }

                await SnapAsync(directory, preset.Style + "-collapsed");
            }

            InputBlock.SendProbeKey(0x1B, down: true, up: false);
            await Task.Delay(2300);
            Log.Info($"status.probe-hold style={preset.Style} active-after-hold={Active}");
            InputBlock.SendProbeKey(0x1B, down: false, up: true);
            await Task.Delay(800);
            Exit(StatusExitReason.Held);
            await Task.Delay(500);
        }

        // 点托盘图标退出（RequestExit）：自检没有密码，当场退出
        var keys = StatusPresets.BuiltIn().First(item => item.Style == StatusPresets.Clear);
        Enter(keys, probe: true);
        if (Active)
        {
            await Task.Delay(800);
            RequestExit();
            await Task.Delay(300);
            Log.Info($"status.probe-tray-exit active-after={Active}");
            Exit(StatusExitReason.Held);
        }

        Log.Info("status.probe-done");
    }

    private static async Task SnapAsync(string directory, string name)
    {
        var index = 0;
        foreach (var panel in Panels)
        {
            foreach (var hwnd in panel.Handles)
            {
                await WindowShot.SaveAsync(hwnd, Path.Combine(directory, $"status-{name}-{index++}.png"));
            }
        }
    }

    // ---- 鼠标指针

    private static bool _cursorHidden;

    /// <summary>
    /// 藏起鼠标指针。ShowCursor 的计数跟着本线程走：只在指针停在本线程的窗口（每块屏的告示、压暗层）上时藏得住——正好就是状态屏盖着的时候；
    /// 一藏一放成对（_cursorHidden），计数不会越减越多。
    /// </summary>
    private static void HideCursor()
    {
        // 不遮屏不藏：屏幕上的东西还要看、要点（mac hideCursor）
        if (_preset?.Style == StatusPresets.Clear)
        {
            return;
        }

        if (!_cursorHidden)
        {
            ShowCursor(false);
            _cursorHidden = true;
        }
    }

    /// <summary>挪了鼠标、退出时放回来。</summary>
    private static void RevealCursor()
    {
        if (_cursorHidden)
        {
            ShowCursor(true);
            _cursorHidden = false;
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);
}
