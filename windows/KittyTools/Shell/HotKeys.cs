// 全局热键。默认键在 SettingsDefaults；注册失败 = 被别的程序占了，
// Windows 能查出来，设置 › 快捷键里那一行标红，托盘菜单里不写这个键。
// 被别的程序占着的（1409）前台一换就再试一次，快捷键页开着时每两秒也试（RetryOccupied，REVIEW R351）：那个程序放开了就当场接上，不用重启。
// 按应用停用（PLAN-v17）：HotKeyBlocker 在前台一变时算出规则交给 Apply，被停的动作注销、键原样到前台那个应用；
// 规则和上次一样就什么都不做，不一样只动变了的那几个 id（失败原因留着，设置页那几行橙字不闪）。
// 截图框选、录快捷键这些时候 UnregisterAll 停着全部热键，这期间前台变了只记规则，RegisterAll 时按那时的前台注册。
// 设成连按两下修饰键的（PLAN-v18 L9，HotKeyRules.IsDoubleTap）不走 RegisterHotKey，交给 ModifierTapListener（Raw Input）。
// 「用 Win+V 打开剪贴板」（issue #66）也不走 RegisterHotKey（系统占着），交给 WinVHook（低级钩子），起停同上。
// 启动器每条命令的快捷键（PLAN-v18 L3）也在这里注册：动作名是「cmd:编号」，热键号从 1000 起、每条命令这次运行里一个固定的号、不复用；
// 停用名单选「全部」时连它们一起停（PLAN-v17 H3），只停几个的不管它们。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using KittyTools.Core;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal sealed class HotKeyManager
{
    private readonly Dictionary<int, string> _idToAction = new();
    private readonly HashSet<string> _registered = new();
    private readonly Dictionary<string, string> _failures = new();
    /// <summary>因为停用规则才没注册的动作（不算失败；规则变了要补上）。</summary>
    private readonly HashSet<string> _blocked = new();
    /// <summary>设成连按两下的动作（键 → 动作 id）。</summary>
    private readonly Dictionary<TapKey, string> _taps = new();
    /// <summary>被别的程序占着没注册上的（动作 → 热键号和组合），等它放开再试。</summary>
    private readonly Dictionary<string, (int Id, HotKeyBinding Binding)> _occupied = new();
    private HotKeyBlockRule? _rule;
    private bool _suspended = true;

    public event Action<string>? Pressed;

    /// <summary>启动器命令的快捷键按下了（命令编号）。</summary>
    public event Action<string>? CommandPressed;

    /// <summary>让给放大镜、AltGr 的变了，重新注册过了（快捷键页开着时换那几行下面的话）。</summary>
    public event Action? Reregistered;

    /// <summary>原来被占用的动作注册上了（设置页那几行去掉「被占用」）。</summary>
    public event Action? Recovered;

    public const string CommandPrefix = "cmd:";

    /// <summary>动作写进日志的名字：自己的脚本的编号里是路径（「cmd:script:C:\…」），只写 script。</summary>
    public static string LogName(string action) => action.Contains("script:", StringComparison.Ordinal) ? "script" : action;

    /// <summary>每条命令的热键号（这次运行里固定、不复用：注销后再注册还是这个号）。</summary>
    private readonly Dictionary<string, int> _commandIds = new();
    private int _nextCommandId = 1000;

#if DEBUG
    internal int CommandHotKeyIdForProbe(string command) => CommandHotKeyId(command);
#endif

    private int CommandHotKeyId(string command)
    {
        if (!_commandIds.TryGetValue(command, out var id))
        {
            _commandIds[command] = id = _nextCommandId++;
        }

        return id;
    }

    /// <summary>此刻注册着几个（SettingsProbe 看录快捷键时停没停）。</summary>
    internal int RegisteredCountForProbe => _registered.Count;

    internal bool HeldForProbe => _held;

    /// <summary>上一次注册 / 注销用了多久（PLAN-v17 W5，报告用）。</summary>
    public double LastApplyMilliseconds { get; private set; }

    /// <summary>设置窗正在录快捷键（PLAN-v23 H1，mac center.suspend）：全部停着，这期间别处（截图结束、前台规则）的 RegisterAll 不算数。</summary>
    private bool _held;

    /// <summary>录快捷键开始 / 结束：开始时停掉全部热键（连按两下、命令的键一起），结束时按那时的设置注册回来。</summary>
    public void Hold(bool held, Settings settings)
    {
        if (held)
        {
            _held = true;
            UnregisterAll();
            Log.Info("hotkeys.held");
        }
        else if (_held)
        {
            _held = false;
            RegisterAll(settings);
            Log.Info("hotkeys.released");
        }
    }

    /// <summary>按设置注册全部热键（截图、录快捷键结束时也是它）；被前台规则停的动作跳过；录快捷键时不注册。</summary>
    public void RegisterAll(Settings settings)
    {
        UnregisterAll();
        // 截图框选中（PLAN-v45 R247，mac 5e563b04 E13）：同步落下别的电脑改的快捷键、功能开关时不当场注册回来；框选结束
        // （ScreenshotSession.Finish 先清 _current）再按当时的设置注册。框完转去长截图时遮罩已经收了，不算
        if (_held || ScreenshotSession.IsSelecting)
        {
            return;
        }

        _suspended = false;
        var started = Stopwatch.GetTimestamp();
        // 窗口布局的 Ctrl+Alt 一套要不要让给放大镜、AltGr（PLAN-v55）：注册之前看一眼
        if (Features.IsOn(Feature.WindowLayout))
        {
            WindowLayoutHost.RefreshYields();
        }

        var id = 1;
        foreach (var definition in SettingsDefaults.DefaultHotKeys)
        {
            RegisterOne(id++, definition.Action, settings);
        }

        _commandKeys = CommandKeys();
        foreach (var (command, binding) in LauncherCommandKeys.Bindings())
        {
            RegisterBinding(CommandHotKeyId(command), CommandPrefix + command, binding, _rule?.BlocksCommands == true);
        }

        SyncListeners();
        LastApplyMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        Log.Info($"hotkeys.registered count={_registered.Count} failed={_failures.Count} blocked={_blocked.Count} ms={LastApplyMilliseconds:F2}");
    }

    /// <summary>让路的条件变了（放大镜开关、换了键盘布局，WindowLayoutHost）：重新注册；停着时（截图、录快捷键）不动，恢复时按那时的算。</summary>
    public void Reregister()
    {
        if (!_suspended)
        {
            RegisterAll(SettingsService.Current);
            Reregistered?.Invoke();
        }
    }

    /// <summary>上次注册的命令快捷键（编号 + 组合）。</summary>
    private string _commandKeys = string.Empty;

    private static string CommandKeys()
        => string.Join('|', LauncherCommandKeys.Bindings().Select(item => $"{item.Id}={item.Binding.VirtualKey}:{item.Binding.Modifiers}"));

    /// <summary>
    /// 脚本读完一遍（mac reloadCommandsIfChanged）：脚本来了（网络盘后来才连上）、走了（删了文件），要注册的和上次不一样才重新注册。
    /// 停着时不动，恢复时按那时的算。
    /// </summary>
    public void ReregisterIfCommandsChanged()
    {
        if (CommandKeys() != _commandKeys)
        {
            Reregister();
        }
    }

    /// <summary>停掉全部热键（截图框选、状态屏、录快捷键时）；之后 RegisterAll 按那时的前台规则注册回来。</summary>
    public void UnregisterAll()
    {
        foreach (var id in _idToAction.Keys)
        {
            PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, id);
        }

        _idToAction.Clear();
        _registered.Clear();
        _failures.Clear();
        _occupied.Clear();
        _blocked.Clear();
        _taps.Clear();
        _suspended = true;
        SyncListeners();
    }

    /// <summary>
    /// 前台规则变了（HotKeyBlocker）：和上次一样什么都不做；停着时只记下，RegisterAll 时用。
    /// 不一样只注销新停的、补注册新放开的那几个。
    /// </summary>
    public void Apply(HotKeyBlockRule? rule)
    {
        if (Equals(rule, _rule))
        {
            return;
        }

        _rule = rule;
        if (_suspended)
        {
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var settings = SettingsService.Current;
        var id = 1;
        foreach (var definition in SettingsDefaults.DefaultHotKeys)
        {
            var action = definition.Action;
            var blocks = rule?.Blocks(action) == true;
            if (blocks && _registered.Contains(action))
            {
                if (_taps.FirstOrDefault(pair => pair.Value == action) is { Value: not null } tap)
                {
                    _taps.Remove(tap.Key);
                }
                else
                {
                    PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, id);
                }

                _idToAction.Remove(id);
                _registered.Remove(action);
                _blocked.Add(action);
            }
            else if (!blocks && _blocked.Remove(action))
            {
                RegisterOne(id, action, settings);
            }

            id++;
        }

        // 命令的快捷键只跟着「全部」
        foreach (var (command, binding) in LauncherCommandKeys.Bindings())
        {
            var action = CommandPrefix + command;
            var hotKeyId = CommandHotKeyId(command);
            var blocks = rule?.BlocksCommands == true;
            if (blocks && _registered.Remove(action))
            {
                PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, hotKeyId);
                _idToAction.Remove(hotKeyId);
                _blocked.Add(action);
            }
            else if (!blocks && _blocked.Remove(action))
            {
                RegisterBinding(hotKeyId, action, binding, blocked: false);
            }
        }

        SyncListeners();
        LastApplyMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        Log.Info($"hotkey.block-applied rule={(rule is null ? "none" : rule.AllActions ? "all" : rule.Only.Count.ToString())} ms={LastApplyMilliseconds:F2}");
    }

    /// <summary>
    /// 被占用的再试一次：占着它的程序改了键、退出了，系统不通知，只能自己试（一次 RegisterHotKey 几微秒，只试没注册上的那几个）。
    /// 停着时（截图、录快捷键）_occupied 是空的。测试档默认不试：开发时和正式版一起跑，正式版截图时放开热键的那一下会被它抢走；
    /// 要测设 KITTY_HOTKEY_RETRY=1。
    /// </summary>
    public void RetryOccupied()
    {
        if (_occupied.Count == 0 || !RetriesOccupied)
        {
            return;
        }

        var recovered = 0;
        foreach (var (action, (id, binding)) in _occupied.ToList())
        {
            // 名单里的应用在前台时键归它，这会儿不抢；放开以后再试
            if (action.StartsWith(CommandPrefix, StringComparison.Ordinal) ? _rule?.BlocksCommands == true : _rule?.Blocks(action) == true)
            {
                continue;
            }

            if (PInvoke.RegisterHotKey(HiddenWindow.Hwnd, id, NativeModifiers(binding), binding.VirtualKey))
            {
                _occupied.Remove(action);
                _failures.Remove(action);
                _idToAction[id] = action;
                _registered.Add(action);
                recovered++;
            }
        }

        if (recovered > 0)
        {
            Log.Info($"hotkeys.recovered count={recovered} failed={_failures.Count}");
            Recovered?.Invoke();
        }
    }

    private static bool RetriesOccupied => !Paths.IsTestProfile || Environment.GetEnvironmentVariable("KITTY_HOTKEY_RETRY") == "1";

    private static HOT_KEY_MODIFIERS NativeModifiers(HotKeyBinding binding)
    {
        var native = HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if ((binding.Modifiers & HotKeyModifiers.Control) != 0) native |= HOT_KEY_MODIFIERS.MOD_CONTROL;
        if ((binding.Modifiers & HotKeyModifiers.Alt) != 0) native |= HOT_KEY_MODIFIERS.MOD_ALT;
        if ((binding.Modifiers & HotKeyModifiers.Shift) != 0) native |= HOT_KEY_MODIFIERS.MOD_SHIFT;
        if ((binding.Modifiers & HotKeyModifiers.Win) != 0) native |= HOT_KEY_MODIFIERS.MOD_WIN;
        return native;
    }

    private void RegisterOne(int id, string action, Settings settings)
    {
        // 功能关掉了：热键不注册（第三版 §2.3）。
        if (!Features.IsOnFor(action))
        {
            return;
        }

        var binding = SettingsDefaults.EffectiveBinding(settings, action);
        if (binding.VirtualKey == 0)
        {
            return;
        }

        // 窗口布局的 Ctrl+Alt 一套：让给放大镜、AltGr 打字的不注册，原因写在那一行下面（PLAN-v55，同 mac 让给旁白）
        if (WindowLayoutActions.Contains(action) && WindowLayoutHost.YieldReason(binding) is { } reason)
        {
            _failures[action] = reason;
            return;
        }

        RegisterBinding(id, action, binding, _rule?.Blocks(action) == true);
    }

    /// <summary>注册一个组合（全局动作、启动器命令共用）；blocked：名单里的应用在前台，不注册、不算失败。</summary>
    private void RegisterBinding(int id, string action, HotKeyBinding binding, bool blocked)
    {
        var validation = HotKeyRules.Validate(binding.VirtualKey, binding.Modifiers);
        if (!validation.Ok)
        {
            _failures[action] = validation.Reason ?? T("组合无效");
            return;
        }

        // 名单里的应用在前台：不注册，键原样到它（不算失败）
        if (blocked)
        {
            _blocked.Add(action);
            return;
        }

        // 连按两下修饰键：不注册组合，交给 Raw Input 的监听（同一个键只认第一个动作）
        if (HotKeyRules.IsDoubleTap(binding.VirtualKey, binding.Modifiers) && !action.StartsWith(CommandPrefix, StringComparison.Ordinal) &&
            ModifierTaps.FromVirtualKey(binding.VirtualKey) is { } tap)
        {
            if (!_taps.TryAdd(tap, action))
            {
                _failures[action] = T("和「{0}」重复", SettingsDefaults.RowTitleShown(_taps[tap]));
                return;
            }

            _registered.Add(action);
            _failures.Remove(action);
            return;
        }

        if (PInvoke.RegisterHotKey(HiddenWindow.Hwnd, id, NativeModifiers(binding), binding.VirtualKey))
        {
            _idToAction[id] = action;
            _registered.Add(action);
            _failures.Remove(action);
        }
        else
        {
            var error = Marshal.GetLastWin32Error();
            _failures[action] = error == 1409 ? T("被占用") : T("注册失败（{0}）", error);
            if (error == 1409)
            {
                _occupied[action] = (id, binding);
            }

            // 日志可记 error：Win32 的错误码
            Log.Warn($"hotkey.failed {LogName(action)} {error}");
        }
    }

    /// <summary>不走 RegisterHotKey 的那几样跟着此刻的状态起停：连按两下的监听、Win+V 和 Alt+Tab 的钩子、鼠标按键。</summary>
    private void SyncListeners()
    {
        ModifierTapListener.Set(_taps, OnDoubleTap);
        // 用 Win+V 打开剪贴板（issue #66）：设置开着、剪贴板功能开着、没停着（截图、录快捷键、状态屏）、前台不在停用名单里才装钩子；
        // 和剪贴板自己的键（默认 Alt+C）设没设、注册成没成无关。
        WinVHook.Set(
            SettingsService.Current.ClipboardWinV && !_suspended && Features.IsOnFor(HotKeyActions.Clipboard) &&
                _rule?.Blocks(HotKeyActions.Clipboard) != true,
            () => Fire(HotKeyActions.Clipboard));
        // 换掉系统的 Alt+Tab（插件「窗口切换器」，PLAN-v55）：同样的几条才算开，停着、让出去的时候 Alt+Tab 当场还给系统
        SwitcherHook.Replace(
            SettingsService.Current.SwitcherReplacesAltTab && !_suspended && Features.IsOnFor(HotKeyActions.WindowSwitcher) &&
                _rule?.Blocks(HotKeyActions.WindowSwitcher) != true);
        // 鼠标按键（PLAN-v56）：热键停着时（截图框选、录快捷键、状态屏）整个放过去；停用名单它自己按指针下面的程序看
        MouseButtonsHost.SetPaused(_suspended);
    }

    private void OnDoubleTap(string action, long lagMs)
    {
        if (!_registered.Contains(action))
        {
            return;
        }

        Fire(action, lagMs);
    }

    public void OnHotKey(int id)
    {
        if (_idToAction.TryGetValue(id, out var action))
        {
            // 按下到这里隔了多久（PLAN-v41 R212）：WM_HOTKEY 的消息时间和 Environment.TickCount 是同一个钟；隔得离谱（消息时间不是它的）当 0
            var lag = unchecked((uint)(Environment.TickCount - PInvoke.GetMessageTime()));
            Fire(action, lag <= 10_000 ? lag : 0);
        }
    }

    /// <summary>
    /// 正在处理的这一下快捷键（按下、处理到它的时刻）：只在 Pressed 回调里有，别的入口（托盘、启动器）是 null。
    /// 翻译浮窗慢了记日志用（PLAN-v41 R212，mac HotKeyCenter.lastPress）。
    /// </summary>
    public HotKeyPress? CurrentPress { get; private set; }

    /// <summary>
    /// 这一下要等托盘菜单收了再做（TrayMenu.CloseThen）：做的时候 CurrentPress 还是它。不记着的话窗口切换器当成从别处点的，
    /// 松开修饰键不切（PLAN-v55）。
    /// </summary>
    public Action Later(Action run)
    {
        var press = CurrentPress;
        return () =>
        {
            CurrentPress = press;
            try
            {
                run();
            }
            finally
            {
                CurrentPress = null;
            }
        };
    }

    /// <param name="lagMs">按下到现在隔了多久（连按修饰键的按第二下按下算，PLAN-v41 复查 C6；Win+V 钩子来的当 0）。</param>
    private void Fire(string action, long lagMs = 0)
    {
        // 全屏游戏（PLAN-v17 W2）：全屏进出系统不发通知，按下时再查一次；是就这一下不做事，并且全部停到下次前台变化（后面几下到游戏）
        if (HotKeyBlocker.FullscreenGameNow())
        {
            Log.Info("hotkey.fullscreen-swallowed");
            Apply(HotKeyBlockRule.All);
            return;
        }

        if (action.StartsWith(CommandPrefix, StringComparison.Ordinal))
        {
            CommandPressed?.Invoke(action[CommandPrefix.Length..]);
            return;
        }

        var now = Environment.TickCount64;
        CurrentPress = new HotKeyPress(now - lagMs, now);
        try
        {
            Pressed?.Invoke(action);
        }
        finally
        {
            CurrentPress = null;
        }
    }

    public bool IsRegistered(string action) => _registered.Contains(action);

    /// <summary>这个动作此刻因为停用名单没注册（托盘菜单照样写键，不当成失败）。</summary>
    public bool IsBlocked(string action) => _blocked.Contains(action);

    public string? ShortcutFor(string action)
    {
        if (!_registered.Contains(action) && !_blocked.Contains(action))
        {
            return null;
        }

        var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
        return HotKeyRules.Display(binding.VirtualKey, binding.Modifiers);
    }

    public string? FailureFor(string action) => _failures.GetValueOrDefault(action);

    /// <summary>
    /// 启动时说一次（ShellRuntime，mac AppDelegate+Lifecycle）：有快捷键没注册上，按了没反应又不知道为什么。只数全局动作（启动器命令的
    /// 不算，同 mac）；窗口布局让给放大镜、AltGr 的不算，那是有意让的。先把被占的再试一遍：刚更新完重启、别的程序刚放开的不误报。
    /// 测试档默认不说：和正式版一起开着时默认键全被它占着，自检截图会被这条盖住；要看设 KITTY_HOTKEY_RETRY=1。
    /// </summary>
    public void WarnFailures()
    {
        if (!RetriesOccupied)
        {
            return;
        }

        RetryOccupied();
        var failed = SettingsDefaults.DefaultHotKeys.Select(definition => definition.Action)
            .Where(action => _failures.ContainsKey(action) &&
                             !(WindowLayoutActions.Contains(action) &&
                               WindowLayoutHost.YieldReason(SettingsDefaults.EffectiveBinding(SettingsService.Current, action)) is not null))
            .ToList();
        if (failed.Count == 0)
        {
            return;
        }

        Log.Info($"hotkeys.warned count={failed.Count}");
        NoticeHost.ShowWith(
            failed.Count == 1 ? T("「{0}」快捷键没注册上", SettingsDefaults.RowTitleShown(failed[0])) : T("有 {0} 个快捷键没注册上", failed.Count),
            T("到 设置 › 快捷键 里看原因、换一个组合"), NoticeTone.Warning, Glyphs.Keyboard, null, NoticeActions.AppSettings("hotkeys"));
    }

    /// <summary>
    /// 这个动作现在的组合（「Ctrl+Alt+K」）；没设是标记 "未设置"——调用方拿它比（== "未设置"），**显示时再 T("未设置")**
    /// （PLAN-v37 B：标记不跟语言变，比对才不会在英文界面里失灵；SettingsUi.KeyCaps 两样都认）。
    /// </summary>
    public static string FormatFor(string action)
    {
        var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
        return binding.VirtualKey == 0
            ? "未设置"
            : HotKeyRules.Display(binding.VirtualKey, binding.Modifiers);
    }
}
