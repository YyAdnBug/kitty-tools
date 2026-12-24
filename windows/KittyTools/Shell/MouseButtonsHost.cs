// 鼠标按键（PLAN-v56，照 mac Shell/MouseButtons.swift，issue #92）：设置 › 快捷键「鼠标按键」里给中键、侧键设的动作，在这里接、在这里做。
// 不是插件：设了哪颗才接哪颗，一颗都没设（或者设的那些功能都关着）时不要钩子（MouseHook.Want）。
// - 钩子线程上只判断这一下归不归我们（Takes）：设了这颗键、修饰键完全对上、热键没停着（截图框选、录快捷键、状态屏）、指针下面那扇窗口的程序
//   没让出（快捷键页「在这些应用里停用」、自带的虚拟机和远程桌面、全屏游戏）。归我们的吞掉，抬起跟着按下走（MouseCapture）；活儿投回界面线程（Fired）。
// - 按程序停用看**指针下面**那扇窗口，不看前台（同 mac 按「这一下要送去的进程」）：中键点后面那扇窗口的标签，那一下本来就是给它的。
// - 发快捷键发给前台程序；按着的修饰键（「Alt+侧键 4」的 Alt）先补抬起、发完按回去，见 Keyboard.SendChordThrough。
// - 注入的鼠标键也认：有的鼠标驱动自己注入侧键。以管理员身份运行的程序在前台时系统不把输入交给我们（UIPI），设置页写明。
// - 锁屏不用另外挡：Windows 的锁屏在另一个桌面上，这条钩子收不到那里的鼠标。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static unsafe partial class MouseButtonsHost
{
    public enum HookStatus
    {
        /// <summary>没有设了的、此刻用得上的键。</summary>
        Off,
        Running,

        /// <summary>设了，钩子装不上（极少见）；下次存设置时再试。</summary>
        Failed,
    }

    /// <summary>钩子线程读的那一份（界面线程整份换；回调里只读一次）。</summary>
    private sealed record State(IReadOnlyDictionary<MouseButton, MouseTarget> Active, IReadOnlyList<string> Blocked, IReadOnlyList<string> Actions);

    private static volatile State? _state;
    private static volatile bool _paused;
    private static volatile bool _game;
    private static DispatcherQueue? _queue;

    /// <summary>按下时吞了、还没抬起的那几颗（只在钩子线程上碰）。</summary>
    private static MouseCapture _capture;

    public static HookStatus Status { get; private set; }

    /// <summary>状态变了（设置页的橙字跟着换）。</summary>
    public static event Action? Changed;

    /// <summary>全部全局动作的编号（读设置里那一段要用：认不出的动作原样留着、不响）。</summary>
    public static IReadOnlyList<string> Actions { get; } = SettingsDefaults.DefaultHotKeys.Select(definition => definition.Action).ToList();

    /// <summary>设置里此刻那一段。</summary>
    public static MouseButtonBindings Bindings => MouseButtonBindings.Parse(SettingsService.Current.MouseButtonBindings, Actions);

    /// <summary>照设置和功能开关起 / 停、那一份跟上（启动时、设置变了、功能开关变了，界面线程上调）：没变也不碍事。</summary>
    public static void Apply()
    {
        var active = Bindings.Active(IsOn);
        if (active.Count == 0)
        {
            _state = null;
            MouseHook.Want(MouseHook.Needs.Buttons, false);
            Set(HookStatus.Off);
            return;
        }

        if (_queue is null)
        {
            _queue = DispatcherQueue.GetForCurrentThread();
            HotKeyBlocker.ForegroundChanged += _ => CheckGame();
        }

        if (_state is null)
        {
            CheckGame();
        }

        // 设了自己的脚本、脚本还没读过（启动器还没打开过）：在后台读，不然按了找不到它（同主界面的命令格子）
        if (!ScriptLibrary.IsLoaded &&
            active.Values.Any(target => target.Kind == MouseTargetKind.Command && target.Id.StartsWith("script:", StringComparison.Ordinal)))
        {
            ScriptLibrary.Refresh();
        }

        _state = new State(active, SettingsService.Current.HotKeyBlockedApps.ToArray(), Actions);
        Set(MouseHook.Want(MouseHook.Needs.Buttons, true) ? HookStatus.Running : HookStatus.Failed);
    }

    /// <summary>热键停了 / 恢复了（HotKeyManager.SyncListeners）：停着时鼠标键整个放过去。</summary>
    public static void SetPaused(bool paused) => _paused = paused;

    /// <summary>这个目标此刻用得上：动作的功能开着，命令的启动器开着（脚本命令要等读完才列得出来，真按的时候 Run 自己再看）。</summary>
    private static bool IsOn(MouseTarget target) => target.Kind switch
    {
        MouseTargetKind.Action => Features.IsOnFor(target.Id),
        MouseTargetKind.Command => Features.IsOn(Feature.Launcher),
        _ => true,
    };

    private static void Set(HookStatus status)
    {
        if (Status == status)
        {
            return;
        }

        Status = status;
        if (status == HookStatus.Failed)
        {
            Log.Warn("mouse-buttons.hook-failed");
        }
        else
        {
            Log.Info($"mouse-buttons.{(status == HookStatus.Running ? "start" : "stop")}");
        }

        Changed?.Invoke();
    }

    /// <summary>前台是不是全屏游戏 / 演示（跟着「全屏游戏时停用快捷键」那个开关）：换前台时查，还记着「是」又按了键时再查一次。</summary>
    private static void CheckGame() => _game = HotKeyBlocker.FullscreenGameNow();

    // ---- 钩子线程

    /// <summary>按下了第 number 颗键：归不归我们（true = 吞掉）。taken：别的工具已经吞了。</summary>
    internal static bool Pressed(int number, MouseHook.MsllHookStruct* info, bool taken) => _capture.Down(number, !taken && Takes(number, info));

    /// <summary>抬起了：按下时吞了的这一下也吞。</summary>
    internal static bool Released(int number) => _capture.Up(number);

    private static bool Takes(int number, MouseHook.MsllHookStruct* info)
    {
        if (_paused || _state is not { } state || MouseButton.Of(number, HeldModifiers()) is not { } button ||
            !state.Active.TryGetValue(button, out var target))
        {
            return false;
        }

        var under = MouseHook.ProgramsAt(info->X, info->Y);
        var game = _game && under.IsFront;
        if (game)
        {
            // 退出全屏时前台不一定换：这一下照样给游戏，顺手让界面线程再查一次
            _queue?.TryEnqueue(CheckGame);
        }

        if (!under.IsOurs && (MouseButtonRules.Yields(under.Inner, target, state.Blocked, state.Actions, game) ||
                              MouseButtonRules.Yields(under.Outer, target, state.Blocked, state.Actions, game)))
        {
            return false;
        }

        return _queue?.TryEnqueue(() => Fired(button, target, under.IsFront)) == true;
    }

    private static HotKeyModifiers HeldModifiers()
        => (Down(0x11) ? HotKeyModifiers.Control : 0) | (Down(0x12) ? HotKeyModifiers.Alt : 0) | (Down(0x10) ? HotKeyModifiers.Shift : 0) |
           (Down(0x5B) || Down(0x5C) ? HotKeyModifiers.Win : 0);

    private static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    // ---- 界面线程

    /// <summary>吞下的那一下：投过来这一会儿里停了、改了、进了状态屏就不做（已经吞了，只能丢掉）。</summary>
    private static void Fired(MouseButton button, MouseTarget target, bool front)
    {
        if (_paused || StatusScreenHost.Active || _state is not { } state || !state.Active.TryGetValue(button, out var current) || current != target)
        {
            return;
        }

        // 全屏进出系统不发通知，做之前再查一次（同热键）：是就这一下不做，后面几下到游戏
        if (front && HotKeyBlocker.FullscreenGameNow())
        {
            _game = true;
            Log.Info("mouse-buttons.fullscreen-swallowed");
            return;
        }

        // 只记哪颗键、哪一种：发的组合、命令的编号（脚本的带路径）不写
        Log.Info($"mouse-buttons.run button={button.Key} kind={target.Kind}{(target.Kind == MouseTargetKind.Action ? " action=" + target.Id : string.Empty)}");
        (HotKeyModifiers Modifiers, uint Key)? chord = target.Kind switch
        {
            MouseTargetKind.Keys => (target.Modifiers, target.Key),
            MouseTargetKind.System => MouseSystemActions.Chord(target.Id),
            _ => null,
        };
        if (chord is { } keys)
        {
            if (!Keyboard.SendChordThrough(keys))
            {
                Log.Warn("mouse-buttons.send-failed");
            }

            return;
        }

        // 按着 Alt / Win 点的，松手时程序会以为只按了一下它：激活菜单栏、弹开始菜单。先敲一下没人用的键
        if ((button.Modifiers & (HotKeyModifiers.Alt | HotKeyModifiers.Win)) != 0)
        {
            Keyboard.TapUnassigned();
        }

        switch (target.Kind)
        {
            case MouseTargetKind.Action:
                ShellRuntime.Instance?.RunAction(target.Id);
                break;
            case MouseTargetKind.Command:
                // 同命令的快捷键（ShellRuntime 接 HotKeys.CommandPressed 那一处）：切换器开着先收
                WindowSwitcherHost.Close();
                LauncherCommandKeys.Run(target.Id);
                break;
            case MouseTargetKind.System:
                // 没有组合的只有「打开系统的截图工具」：Windows 11 是应用商店那个的别名，Windows 10 在 System32
                if (LauncherOpeners.Start("SnippingTool.exe") is { } error)
                {
                    NoticeHost.Show(T("没能{0}", MouseSystemActions.Title(target.Id)), error, NoticeTone.Error);
                }

                break;
        }
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int virtualKey);
}
