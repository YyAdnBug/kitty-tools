// 窗口切换器（插件，PLAN-v55；照 mac DockPreview/WindowSwitcher.swift，f50c5fbe）的流程：按快捷键列出窗口、按住挑、松开切过去，
// 面板开着时关、最小化、退出、搜索。列哪些、切过去在 Shell/OpenWindows.cs，先后、按键、排法是 Core 的 Switcher*（纯的，单测），
// 画在 WindowSwitcherPanel，按住时的键盘在 SwitcherHook。都在界面线程上。
// 三种打开的来路：自己的三个快捷键（RegisterHotKey；全部、当前程序的、这块屏幕上的，SwitcherScope）、「换掉系统的 Alt+Tab」（钩子吞掉
// 的那一下）、别处点的（没有要按着的键，一直开着）。
// 键盘从按下那一刻就归我们（R542）：列窗口、面板出来都要时间，这期间紧接着按的 Q、W、字母不能落到前台程序里。做法是先让钩子收着
// （SwitcherHook.Capture），打开以后按着修饰键的接着由它收，手已经松开的收到面板露出来、拿到前台为止；哪条路没开成都由 Trigger 放开。
// 一次打开里的几样状态：
// - _captured：还按着、这期间键都从钩子来的修饰键（Alt+Tab、Alt+Esc 这些系统会抢先拿走）；松开就还给系统。
// - _holding：松开就切过去的修饰键。「松开后保持开着」、开始打字搜索以后是空的——_captured 照旧留到手松开为止。
// - _front：打开时在用的那扇，Esc 收起时把前台还给它。
// 收起的先后不能乱：先把面板藏掉（还占着前台），把前台交给要去的窗口，再真的隐藏——反过来系统会先把前台闪给别的窗口。
// 日志只写开了几扇、切没切成，不写标题、程序名。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class WindowSwitcherHost
{
    private static readonly HotKeyChord AltTab = new(0x09, HotKeyModifiers.Alt);

    /// <summary>关掉、退出、最小化之后这么久里别的窗口抢走前台，都当成那一下带出来的，把键盘拿回来接着挑。</summary>
    private const int KeepKeyboardMs = 400;

    /// <summary>「预览所选窗口」：选中停这么久再盖，多透明（0.85）。</summary>
    private const int PreviewDelayMs = 50;

    private const byte PreviewOpacity = 217;

    private static bool _on;
    private static WindowSwitcherPanel? _panel;
    private static bool _reclaims;

    private static bool _open;

    /// <summary>这一次面板弹没弹（按一下马上松开的不弹），露没露出来。</summary>
    private static bool _shown;

    private static bool _revealed;
    private static SwitcherScope _scope;
    private static HotKeyChord _opener;
    private static HotKeyModifiers _captured;
    private static HotKeyModifiers _holding;

    /// <summary>
    /// 打开时前台是管理员窗口：系统这时候一律说「没按着」（GetAsyncKeyState 给 0），读不到手松没松。当成还按着，
    /// 面板露出来、前台换成我们以后再看。
    /// </summary>
    private static bool _blind;

    private static IntPtr _front;
    private static long _lastCommit;
    private static long _keepUntil;

    private static SwitcherOptions _options = new();
    private static Displays.Display _display;
    private static SwitcherPlan? _plan;
    private static List<SwitcherEntry> _entries = new();
    private static int _selected;

    /// <summary>同一个程序合成一格时：每个程序的全部窗口，和格子里现在摆着第几扇。没合成是空的。</summary>
    private static Dictionary<string, List<SwitcherEntry>> _members = new();

    private static readonly Dictionary<string, int> Inner = new();

    /// <summary>搜着的字；没在搜是 null。_searchBase：开始搜之前的那一份。</summary>
    private static string? _query;

    private static List<SwitcherEntry> _searchBase = new();
    private static Dictionary<nint, LauncherItem> _terms = new();

    private static DispatcherQueueTimer? _watch;
    private static DispatcherQueueTimer? _previewLater;
    private static LiveThumbnail? _preview;

    public static bool IsOpen => _open;

    /// <summary>屏上自检量面板摆在哪；没建是 0。</summary>
    internal static IntPtr HandleForProbe => _panel is { } panel ? WinRT.Interop.WindowNative.GetWindowHandle(panel) : IntPtr.Zero;

    private static SwitcherEntry? Selected => At(_selected);

    private static SwitcherEntry? At(int index) => index >= 0 && index < _entries.Count ? _entries[index] : null;

    private static bool Merged => _members.Count > 0;

    // ---- 起停（插件添加 / 移除）

    /// <summary>跟上插件开关；没变什么都不做（快捷键、钩子注册不注册由 HotKeyManager 看功能开关）。</summary>
    public static void Apply()
    {
        var on = Features.IsOn(Feature.WindowSwitcher);
        if (on == _on)
        {
            return;
        }

        _on = on;
        OpenWindows.Track(on);
        SwitcherHook.Signaled = on ? OnSignal : null;
        if (!on)
        {
            Close();
            DropPanel();
        }

        Log.Info(on ? "switcher.start" : "switcher.stop");
    }

    private static void DropPanel()
    {
        if (!_open && _panel is { } panel)
        {
            _panel = null;
            panel.Close();
        }
    }

    // ---- 打开、挑、切

    /// <summary>
    /// 打开，已经开着就往后挑一张。scope：列哪些；opener：按的是哪个组合（从别处点的给 default，一直开着）；
    /// pressedMs：按下的时刻（Environment.TickCount64）。
    /// </summary>
    public static void Trigger(SwitcherScope scope, HotKeyChord opener, long pressedMs)
    {
        try
        {
            Begin(scope, opener, pressedMs);
        }
        finally
        {
            SettleKeyboard();
        }
    }

    /// <summary>
    /// 先收着的键盘还不还：没开成（一扇都没有、正在截图、手早松开了、出错）当场还，不然全系统的键都落进空里；面板已经占着前台、
    /// 又没按着修饰键的也还——键自己会到面板上，搜索框也要靠它打字。
    /// </summary>
    private static void SettleKeyboard()
    {
        if (!_open || (_revealed && _captured == HotKeyModifiers.None))
        {
            SwitcherHook.Release();
        }
    }

    private static void Begin(SwitcherScope scope, HotKeyChord opener, long pressedMs)
    {
        // 列窗口时排着的那几下（按住连按两下马上松开）：上一下已经切过去了，这一下不再开
        if (!_on || (!_open && pressedMs < _lastCommit))
        {
            return;
        }

        // 按着 Shift 是往回挑（快捷键自己带的不算）
        var back = (SwitcherHook.Pressed() & HotKeyModifiers.Shift) != 0 && (opener.Modifiers & HotKeyModifiers.Shift) == 0;
        var again = _open;
        if (again)
        {
            var delta = back ? -1 : 1;
            if (scope == _scope)
            {
                Step(delta);
                return;
            }

            // 合成一格时按「只列当前程序」的那个键：在选中那个程序的窗口里挑，不换范围
            if (scope == SwitcherScope.FrontApp && Merged)
            {
                Cycle(delta);
                return;
            }
        }
        else if (ScreenshotSession.IsActive || StatusScreenHost.Active)
        {
            return;
        }

        var holding = SwitcherRules.Holding(opener.Modifiers);
        if ((holding & (HotKeyModifiers.Alt | HotKeyModifiers.Win)) != 0)
        {
            // 按着 Alt / Win 的那一下被我们拿走了：敲一下没分配的键，不然松开时原来的程序亮菜单栏、系统弹开始菜单
            Keyboard.TapUnassigned();
        }

        var started = Environment.TickCount64;
        if (!again)
        {
            // 先拿键盘再列窗口（见文件头）
            _opener = opener;
            _scope = scope;
            SwitcherHook.Capture(Owned(), _revealed);
        }

        _options = SettingsService.Current.SwitcherChoices().Scoped(scope);
        var windows = OpenWindows.List(SettingsService.Current.SwitcherExcludedApps);
        if (!again)
        {
            // 前台是我们自己的浮层（启动器开着时按的）：算它下面那个程序的窗口
            var front = (IntPtr)Foreground.Get();
            _front = Foreground.IsOurs(new HWND(front)) && OpenWindows.Find(windows, front) is null ? HotKeyBlocker.LastAppWindow : front;
            _blind = front != IntPtr.Zero && !Environment.IsPrivilegedProcess && Foreground.IsProcessElevated(Foreground.PidOf(new HWND(front)));
            // 剪贴板面板、启动器先收起：固定着的剪贴板面板失去前台也不收，会和切换器叠在一起。要在认完前台是谁之后，收起会换前台
            OverlayHost.Hide(restoreForeground: false);
        }

        var current = OpenWindows.Find(windows, _front);
        // 开着时换范围：留在原来那块屏上
        var display = again ? _display : TargetDisplay(current);
        var screen = Rect(Displays.MonitorBoundsAt((display.Work.Left + display.Work.Right) / 2, (display.Work.Top + display.Work.Bottom) / 2));
        var screens = Displays.All().Select(item => Rect(item.Bounds)).ToList();
        var recency = OpenWindows.Ordered(
            windows.Where(window => (scope != SwitcherScope.FrontApp || window.App == current?.App) &&
                                    SwitcherRules.Keeps(window, _options, screen, screens)).ToList(),
            tuckedLast: _options.Tucked == SwitcherTucked.Last);
        if (recency.Count == 0)
        {
            if (again)
            {
                // 开着时换到一扇都没有的范围：原来那一批也收掉，不然松开会切到它里面去
                Close();
            }

            SystemSound.Beep();
            return;
        }

        // 一开始选中的「上一扇」按最近用过认；按程序分组时它挪到哪就选哪
        var previous = recency[SwitcherRules.InitialSelection(recency, current?.App)];
        var entries = _options.Order == SwitcherOrder.App ? SwitcherRules.Grouped(recency) : recency;
        var selected = SwitcherRules.IndexOf(entries, previous.Id);
        var members = new Dictionary<string, List<SwitcherEntry>>();
        if (_options.Look == SwitcherLook.Icons && _options.Merges && scope != SwitcherScope.FrontApp)
        {
            // 一个程序一格：按一下马上松开切到上一个程序，不是现在这个程序的另一扇。只列当前程序时不合成（合成了只剩一格）
            (entries, members) = SwitcherRules.Merged(entries);
            selected = SwitcherRules.InitialSelection(entries, current?.App);
        }

        if (back)
        {
            // Alt+Shift+Tab 打开的：从现在这扇往回数，就是最后一张（同系统的）
            selected = entries.Count - 1;
        }

        _open = true;
        _scope = scope;
        _opener = opener;
        _display = display;
        _entries = entries;
        _members = members;
        _selected = selected;
        Inner.Clear();
        _query = null;
        _searchBase = new();
        _terms = new();
        _captured = _blind || SwitcherRules.IsHolding(holding, SwitcherHook.Pressed()) ? holding : HotKeyModifiers.None;
        _holding = _options.Release == SwitcherRelease.Stay ? HotKeyModifiers.None : holding;
        if (holding != _captured && _holding != HotKeyModifiers.None)
        {
            // 列窗口这一会儿已经松开了：不弹，直接切到上一扇
            Commit();
            return;
        }

        if (_captured != HotKeyModifiers.None || !_revealed)
        {
            // 没有要按着的键、手已经松开了：收到面板露出来为止（OnRevealed）。合没合成一格这时才知道，归谁的键重算一遍
            SwitcherHook.Capture(Owned(), _revealed);
        }

        if (_captured != HotKeyModifiers.None)
        {
            Watch();
        }

        Plan();
        if (again)
        {
            Redraw();
            UpdatePreview();
        }
        else
        {
            Show();
        }

        Log.Info($"switcher.open count={_entries.Count} listed={_plan?.Thumbs.Count} ms={Environment.TickCount64 - started}");
    }

    /// <summary>出在哪块屏：鼠标所在的、前台窗口所在的（前台没有窗口就退回鼠标所在的）、主屏。</summary>
    private static Displays.Display TargetDisplay(SwitcherEntry? current)
    {
        switch (_options.Screen)
        {
            case SwitcherScreen.Main:
                var main = Displays.All()[0];
                return new Displays.Display(main.Work, main.Scale);
            case SwitcherScreen.Front when current is { State: SwitcherState.Shown }:
                return Displays.AtWindow(new HWND(current.Id));
            default:
                return Displays.AtCursor();
        }
    }

    private static RectD Rect(WorkArea area) => new(area.Left, area.Top, area.Width, area.Height);

    private static void Show()
    {
        if (_panel is null)
        {
            _panel = new WindowSwitcherPanel { KeyPressed = HandleKey };
            _panel.Opened += index =>
            {
                Select(index);
                Commit();
            };
            _panel.Hovered += index => Select(index);
            _panel.CloseAsked += CloseWindow;
            _panel.MinimizeAsked += Minimize;
            _panel.FullScreenAsked += ToggleFullScreen;
            _panel.Scrolled += Scroll;
            _panel.QueryChanged += Search;
            _panel.Revealed += OnRevealed;
            _panel.Dismissed += OnDismissed;
            if (!_reclaims)
            {
                _reclaims = true;
                IdleReclaimer.Register(DropPanel);
            }
        }

        _shown = true;
        _panel.Open(_display.Work, _display.Scale, Scene());
    }

    private static void OnRevealed()
    {
        _revealed = true;
        // 钩子没装上、前台是管理员窗口时听不到松开的那一下：露出来之后（前台已经是我们，读得到了）再看一眼
        _blind = false;
        CheckHeld();
        SettleKeyboard();
        if (_open)
        {
            SwitcherHook.Confirm();
            UpdatePreview();
        }
    }

    /// <summary>切到选中的那扇。</summary>
    private static void Commit()
    {
        var target = Selected;
        if (_query is not null && target is null)
        {
            // 搜着、一个都没对上：响一声、面板留着
            SystemSound.Beep();
            return;
        }

        _lastCommit = Environment.TickCount64;
        var front = _front;
        var panel = Clear();
        if (target is not null && !OpenWindows.Focus(target.Id))
        {
            Log.Info("switcher.focus-missed");
            if (!OpenWindows.Exists(target.Id))
            {
                // 列的时候在、现在关掉了
                SystemSound.Beep();
                OpenWindows.GiveBack(front);
            }
        }

        panel?.Finish();
    }

    /// <summary>
    /// 收起、不切，前台还给原来那扇：Esc、按了本 App 别的快捷键、锁屏、换了显示器。没开着什么都不做。
    /// fades：用户在面板上关掉的（Esc、Ctrl+W）淡掉，别的当场没（mac dismiss / hide）。
    /// </summary>
    public static void Close(bool fades = false)
    {
        if (!_open)
        {
            return;
        }

        var front = _front;
        if (Clear(fades) is { } panel)
        {
            OpenWindows.GiveBack(front);
            panel.Finish();
        }
    }

    /// <summary>点了面板外面、别的窗口到了前台：收起，前台归它。刚关掉、退出的程序弹了出来：键盘拿回来接着挑。</summary>
    private static void OnDismissed()
    {
        if (_open && Environment.TickCount64 < _keepUntil)
        {
            _panel?.TakeKeyboard();
            return;
        }

        if (_open)
        {
            Clear(fades: true)?.Finish();
        }
    }

    /// <summary>收拾这一次的状态，面板从屏幕上藏掉。面板弹过的给出它：前台交出去以后调它的 Finish。</summary>
    private static WindowSwitcherPanel? Clear(bool fades = false)
    {
        _open = false;
        _captured = _holding = HotKeyModifiers.None;
        _watch?.Stop();
        SwitcherHook.Release();
        HidePreview();
        _entries = new();
        _members = new();
        Inner.Clear();
        _query = null;
        _searchBase = new();
        _terms = new();
        _plan = null;
        _keepUntil = 0;
        _revealed = false;
        var panel = _shown ? _panel : null;
        _shown = false;
        panel?.Vanish(fades);
        return panel;
    }

    // ---- 按着的修饰键、按键

    private static void OnSignal(SwitcherKeyEvent e)
    {
        switch (e.Signal)
        {
            case SwitcherKeySignal.Open:
                // 全屏游戏进出系统不发通知，按下时再看一眼（同 HotKeyManager.Fire）：钩子跟着停，下一下 Alt+Tab 就是系统的
                if (HotKeyBlocker.FullscreenGameNow())
                {
                    ShellRuntime.Instance?.HotKeys.Apply(HotKeyBlockRule.All);
                }
                else if (!TrayMenu.IsOpen || !TrayMenu.CloseThen(() => Trigger(SwitcherScope.All, AltTab, e.At)))
                {
                    WhatsNewHost.Touch(HotKeyActions.WindowSwitcher);
                    Trigger(SwitcherScope.All, AltTab, e.At);
                }

                // 钩子吞下这一下时就先收着键盘了（SwitcherHook）：等菜单收完再开的先还回去，到时候再拿
                SettleKeyboard();
                break;
            case SwitcherKeySignal.Key:
                HandleKey(e.Key, e.Pressed, e.Repeat);
                break;
            case SwitcherKeySignal.Released when !SwitcherRules.IsHolding(_captured, e.Pressed & ~SwitcherKeyGate.ModifierOf(e.Key)):
                LetGo();
                break;
        }
    }

    /// <summary>钩子听不到松开的时候（没装上、前台是管理员窗口）靠它：按着的期间每 50 毫秒看一眼。</summary>
    private static void Watch()
    {
        if (_watch is null)
        {
            _watch = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _watch.Interval = TimeSpan.FromMilliseconds(50);
            _watch.Tick += (_, _) => CheckHeld();
        }

        _watch.Start();
    }

    private static void CheckHeld()
    {
        if (!_blind && !SwitcherRules.IsHolding(_captured, SwitcherHook.Pressed()))
        {
            LetGo();
        }
    }

    /// <summary>打开它的修饰键松开了：键盘还给系统；要「松开就切」的切过去，不然面板留着、键盘走它自己的。</summary>
    private static void LetGo()
    {
        _captured = HotKeyModifiers.None;
        _watch?.Stop();
        if (_open && _holding != HotKeyModifiers.None)
        {
            Commit();
        }

        // 面板留着、还没露出来的：前台还是原来的程序，接着收到它露出来（OnRevealed）
        SettleKeyboard();
    }

    /// <summary>
    /// 按着修饰键期间照旧归本 App 别的快捷键的组合：另外两种范围的，和面板不认的那些（按了面板先收起，再做它的事）。
    /// 面板认的键（W、数字、空格……）和别的快捷键撞上时归面板。
    /// </summary>
    private static HashSet<HotKeyChord> Owned()
    {
        bool Free(HotKeyChord chord)
            => SwitcherRules.CommandFor(chord.VirtualKey, chord.Modifiers, _opener, Merged) == SwitcherCommand.None;

        bool Switches(string action) => action switch
        {
            HotKeyActions.WindowSwitcher => _scope != SwitcherScope.All,
            HotKeyActions.WindowSwitcherApp => _scope != SwitcherScope.FrontApp,
            HotKeyActions.WindowSwitcherScreen => _scope != SwitcherScope.Screen,
            _ => false,
        };

        var owned = LauncherCommandKeys.Bindings()
            .Select(command => new HotKeyChord(command.Binding.VirtualKey, command.Binding.Modifiers)).Where(Free).ToHashSet();
        foreach (var action in SettingsDefaults.DefaultHotKeys.Select(hotkey => hotkey.Action))
        {
            if (ShellRuntime.Instance?.HotKeys.IsRegistered(action) != true)
            {
                continue;
            }

            var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
            var chord = new HotKeyChord(binding.VirtualKey, binding.Modifiers);
            if (Switches(action) || Free(chord))
            {
                owned.Add(chord);
            }
        }

        owned.Remove(_opener);
        return owned;
    }

    /// <summary>面板开着时的一个键（按着修饰键时从钩子来，松开以后从面板来）。返回归不归切换器：搜着时打的字给 false，留给搜索框。</summary>
    // ponytail: 搜着时手还按着 Alt 打的字不进搜索框（钩子吞了、没处送）；Alt+字母本来也打不出字，松开手就好
    private static bool HandleKey(uint key, HotKeyModifiers pressed, bool repeat)
    {
        if (!_open)
        {
            return true;
        }

        var command = _query is null
            ? SwitcherRules.CommandFor(key, pressed, _opener, Merged)
            : SwitcherRules.SearchCommandFor(key, pressed);
        if (command == SwitcherCommand.None)
        {
            // 没在搜时别的键也吃掉：不该落到别处，也不该响
            return _query is null;
        }

        if (!repeat || SwitcherRules.Repeats(command))
        {
            Run(command, key, repeat);
        }

        return true;
    }

    private static void Run(SwitcherCommand command, uint key, bool repeat)
    {
        // 标题列表一列列排：↑↓ 挨个挑、←→ 换列；合成一格时 ↑↓ 先在那个程序的窗口里挑
        var columns = _options.Look == SwitcherLook.Titles;
        switch (command)
        {
            case SwitcherCommand.Next:
                Step(1, repeat);
                break;
            case SwitcherCommand.Previous:
                Step(-1, repeat);
                break;
            case SwitcherCommand.CycleNext:
                Cycle(1);
                break;
            case SwitcherCommand.CyclePrevious:
                Cycle(-1);
                break;
            case SwitcherCommand.Left or SwitcherCommand.Right:
                var side = command == SwitcherCommand.Right ? 1 : -1;
                if (columns)
                {
                    Vertical(side, repeat);
                }
                else
                {
                    Step(side, repeat);
                }

                break;
            case SwitcherCommand.Up or SwitcherCommand.Down:
                var way = command == SwitcherCommand.Down ? 1 : -1;
                if (columns)
                {
                    Step(way, repeat);
                }
                else if (!Cycle(way))
                {
                    Vertical(way, repeat);
                }

                break;
            case SwitcherCommand.Commit:
                Commit();
                break;
            case SwitcherCommand.Cancel:
                Close(fades: true);
                break;
            case SwitcherCommand.Close:
                CloseWindow(_selected);
                break;
            case SwitcherCommand.Minimize:
                Minimize(_selected);
                break;
            case SwitcherCommand.Quit:
                Quit(_selected);
                break;
            case SwitcherCommand.Hide:
                ToggleHidden(_selected);
                break;
            case SwitcherCommand.FullScreen:
                ToggleFullScreen(_selected);
                break;
            case SwitcherCommand.Search:
                StartSearch();
                break;
            case SwitcherCommand.EndSearch:
                EndSearch();
                break;
            case SwitcherCommand.Pick:
                Pick((SwitcherRules.Digit(key) ?? 0) - 1);
                break;
        }
    }

    // ---- 挑

    private static void Select(int index, bool instant = false)
    {
        if (index < 0 || index >= _plan?.Thumbs.Count || index == _selected || _plan is null)
        {
            return;
        }

        _selected = index;
        _panel?.Select(index, instant);
        UpdatePreview();
    }

    /// <summary>往后 / 往前挑一张，到头绕回来。</summary>
    private static void Step(int delta, bool instant = false)
    {
        if (_plan is { Thumbs.Count: > 0 and var count })
        {
            Select((((_selected + delta) % count) + count) % count, instant);
        }
    }

    private static void Vertical(int delta, bool instant = false)
    {
        if (_plan is { } plan)
        {
            Select(SwitcherLayout.Vertical(_selected, delta, plan.Lines), instant);
        }
    }

    /// <summary>滚轮一格：往下 / 往上翻一排；只有一排、标题列表时挨个挑。</summary>
    private static void Scroll(int delta)
    {
        if (_options.Look != SwitcherLook.Titles && _plan?.Lines.Count > 1)
        {
            Vertical(delta);
        }
        else
        {
            Step(delta);
        }
    }

    /// <summary>1–9：直接切到第几张；没有、排不下没列出来的响一声。</summary>
    private static void Pick(int index)
    {
        if (index < 0 || index >= (_plan?.Thumbs.Count ?? 0))
        {
            SystemSound.Beep();
            return;
        }

        Select(index);
        Commit();
    }

    /// <summary>合成一格时：选中那一格换成它的下一扇 / 上一扇（到头绕回来）；这一格只有一扇时 false。</summary>
    private static bool Cycle(int delta)
    {
        if (Selected is not { } entry || _members.GetValueOrDefault(entry.App) is not { Count: > 1 } list)
        {
            return false;
        }

        var at = (((Inner.GetValueOrDefault(entry.App) + delta) % list.Count) + list.Count) % list.Count;
        Inner[entry.App] = at;
        Swap(entry.Id, list[at]);
        Redraw();
        UpdatePreview();
        return true;
    }

    // ---- 关掉、退出、最小化、全屏

    /// <summary>关掉那扇（W、✕、中键）：关得掉就从面板上拿掉。</summary>
    private static void CloseWindow(int index)
    {
        KeepKeyboard();
        if (At(index) is not { } entry || !OpenWindows.Close(entry.Id))
        {
            SystemSound.Beep();
            return;
        }

        if (_members.GetValueOrDefault(entry.App) is { Count: > 1 } list)
        {
            // 合成的那一格还剩别的窗口：这一格换成下一扇，不拿掉
            var rest = list.Where(window => window.Id != entry.Id).ToList();
            var at = Math.Min(Inner.GetValueOrDefault(entry.App), rest.Count - 1);
            _members[entry.App] = rest;
            Inner[entry.App] = at;
            Swap(entry.Id, rest[at]);
            Redraw();
            UpdatePreview();
        }
        else
        {
            Remove(window => window.Id == entry.Id);
        }
    }

    /// <summary>
    /// 退出那个程序（Q）：Windows 没有「退出程序」这一下，把它的窗口都关掉（没列出来的也关；没存的由它自己问）。
    /// 资源管理器响一声（桌面和任务栏也是它，同 mac 的访达）。
    /// </summary>
    private static void Quit(int index)
    {
        KeepKeyboard();
        if (At(index) is not { } entry ||
            OpenWindows.AppFor(entry.App)?.Exe?.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase) == true ||
            WindowsOf(entry.App).Count(window => OpenWindows.Close(window.Id)) == 0)
        {
            SystemSound.Beep();
            return;
        }

        Remove(window => window.App == entry.App);
    }

    /// <summary>
    /// H：Windows 没有「隐藏程序」，有露着的就把它露着的窗口都最小化，没有就把最小化的都还原。选了「最小化的不列」时收起来的从面板上拿掉。
    /// </summary>
    private static void ToggleHidden(int index)
    {
        KeepKeyboard();
        var windows = At(index) is { } entry ? WindowsOf(entry.App) : new List<SwitcherEntry>();
        var hiding = windows.Any(window => window.State == SwitcherState.Shown);
        var from = hiding ? SwitcherState.Shown : SwitcherState.Minimized;
        var changed = windows.Where(window => window.State == from).ToList();
        // 还原的那一下会把窗口提到最前：从最底下的开始，原来谁在上面还是谁在上面
        var done = Enumerable.Reverse(changed).Where(window => hiding ? OpenWindows.Minimize(window.Id) : OpenWindows.Restore(window.Id))
            .Select(window => window.Id).ToHashSet();
        if (done.Count == 0)
        {
            SystemSound.Beep();
            return;
        }

        if (hiding && _options.Tucked == SwitcherTucked.Hide)
        {
            Remove(window => done.Contains(window.Id));
            return;
        }

        SetState(done, hiding ? SwitcherState.Minimized : SwitcherState.Shown);
    }

    /// <summary>最小化那扇（M、−）：露着的才行，卡片换上「已最小化」。</summary>
    private static void Minimize(int index)
    {
        KeepKeyboard();
        if (At(index) is not { State: SwitcherState.Shown } entry || !OpenWindows.Minimize(entry.Id))
        {
            SystemSound.Beep();
            return;
        }

        SetState(new HashSet<nint> { entry.Id }, SwitcherState.Minimized);
    }

    /// <summary>切过去并最大化 / 还原（F，Windows 上没有 mac 那种全屏）：只对露着的，别的响一声、面板不收。</summary>
    private static void ToggleFullScreen(int index)
    {
        if (At(index) is not { State: SwitcherState.Shown } entry)
        {
            SystemSound.Beep();
            return;
        }

        Select(index);
        Commit();
        if (!OpenWindows.ToggleMaximized(entry.Id))
        {
            SystemSound.Beep();
        }
    }

    private static void KeepKeyboard() => _keepUntil = Environment.TickCount64 + KeepKeyboardMs;

    /// <summary>这个程序此刻的全部窗口，从上到下（设置里不列的那些也算）。</summary>
    private static List<SwitcherEntry> WindowsOf(string app)
        => OpenWindows.List(Array.Empty<string>()).Where(window => window.App == app).ToList();

    // ---- 换掉几张、拿掉几张

    /// <summary>一张换成另一张：搜着时开始那一份里的也换，清掉搜索时不回到旧样子。</summary>
    private static void Swap(nint old, SwitcherEntry entry)
    {
        List<SwitcherEntry> Swapped(List<SwitcherEntry> list) => list.Select(window => window.Id == old ? entry : window).ToList();
        _entries = Swapped(_entries);
        _searchBase = Swapped(_searchBase);
    }

    private static void SetState(HashSet<nint> ids, SwitcherState state)
    {
        List<SwitcherEntry> Marked(List<SwitcherEntry> list)
            => list.Select(window => ids.Contains(window.Id) ? window with { State = state } : window).ToList();
        _entries = Marked(_entries);
        _searchBase = Marked(_searchBase);
        _members = _members.ToDictionary(pair => pair.Key, pair => Marked(pair.Value));
        // 选中那扇自己变了：盖着的预览先收掉，再按现在的样子盖
        HidePreview();
        Redraw();
        UpdatePreview();
    }

    /// <summary>从面板上拿掉几张：对着原来的中心重排缩小；拿光了收起（搜着时还有别的就不收：清掉搜索回到它们）。</summary>
    private static void Remove(Predicate<SwitcherEntry> gone)
    {
        // 拿掉的在选中的前面：选中跟着往前挪，还是原来那扇；选中的被拿掉了就落到它后面那张
        _selected -= _entries.Take(_selected).Count(window => gone(window));
        List<SwitcherEntry> Kept(List<SwitcherEntry> list) => list.Where(window => !gone(window)).ToList();
        _entries = Kept(_entries);
        _searchBase = Kept(_searchBase);
        _members = _members.Select(pair => (pair.Key, Value: Kept(pair.Value))).Where(pair => pair.Value.Count > 0)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        if (_entries.Count == 0 && _searchBase.Count == 0)
        {
            Close();
            return;
        }

        Plan();
        Redraw();
        UpdatePreview();
    }

    // ---- 搜索

    /// <summary>「/」：开始搜。搜着时松开修饰键不切过去（要接着打字）。</summary>
    private static void StartSearch()
    {
        _searchBase = _entries.ToList();
        _terms = _searchBase.SelectMany(entry => _members.GetValueOrDefault(entry.App) ?? new List<SwitcherEntry> { entry })
            .DistinctBy(entry => entry.Id).ToDictionary(entry => entry.Id, SwitcherRules.ToLauncher);
        _holding = HotKeyModifiers.None;
        _query = string.Empty;
        Plan();
        Redraw();
    }

    private static void Search(string query)
    {
        if (_query is null || query == _query)
        {
            return;
        }

        _query = query;
        _entries = SwitcherRules.Searched(_searchBase, query, _members, _terms);
        foreach (var entry in _entries)
        {
            // 合成一格时对上的可能是格里另一扇：这一格就摆它，Enter 切到的是它
            if (_members.GetValueOrDefault(entry.App) is { } list)
            {
                Inner[entry.App] = Math.Max(SwitcherRules.IndexOf(list, entry.Id), 0);
            }
        }

        _selected = 0;
        Plan();
        Redraw();
        UpdatePreview();
    }

    private static void EndSearch()
    {
        var current = Selected?.Id;
        _query = null;
        // 合成的格子摆搜的时候换到的那扇
        _entries = _searchBase
            .Select(entry => _members.GetValueOrDefault(entry.App)?.ElementAtOrDefault(Inner.GetValueOrDefault(entry.App)) ?? entry).ToList();
        _searchBase = new();
        _terms = new();
        _selected = current is { } id ? Math.Max(SwitcherRules.IndexOf(_entries, id), 0) : 0;
        Plan();
        Redraw();
        UpdatePreview();
    }

    // ---- 排、画

    /// <summary>排：最多占这块屏工作区的 90% 宽、80% 高。排不下、没列出来的不能被选中。</summary>
    private static void Plan()
    {
        _plan = SwitcherLayout.Plan(
            _entries.Select(entry => entry.Size).ToList(), _options,
            _display.Work.Width / _display.Scale * SwitcherLayout.WidthShare, _display.Work.Height / _display.Scale * SwitcherLayout.HeightShare);
        _selected = Math.Min(_selected, Math.Max(_plan.Thumbs.Count - 1, 0));
    }

    private static void Redraw() => _panel?.Render(Scene());

    private static SwitcherScene Scene()
    {
        var plan = _plan!;
        return new SwitcherScene(
            _entries, plan, SwitcherLayout.Arrange(plan, _options.Look, _query is not null), _options,
            _members.Where(pair => pair.Value.Count > 1).ToDictionary(pair => pair.Key, pair => pair.Value.Count), _selected, _query is not null);
    }

    // ---- 预览所选窗口

    /// <summary>选中换了：停一会儿再把选中的那扇在它原来的位置盖一层。</summary>
    private static void UpdatePreview()
    {
        if (!_options.Preview || !_revealed)
        {
            return;
        }

        if (_previewLater is null)
        {
            _previewLater = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _previewLater.Interval = TimeSpan.FromMilliseconds(PreviewDelayMs);
            _previewLater.IsRepeating = false;
            _previewLater.Tick += (_, _) => ShowPreview();
        }

        _previewLater.Stop();
        _previewLater.Start();
    }

    /// <summary>盖上去：在面板正下面一层；没有框的、最小化着的（没有画面）不盖。</summary>
    private static void ShowPreview()
    {
        var before = _preview;
        _preview = null;
        if (_open && _panel is { } panel && Selected is { } entry && entry.State != SwitcherState.Minimized && entry.Frame is { Width: > 0, Height: > 0 } frame &&
            LiveThumbnail.Create(entry.Id, IntPtr.Zero, PreviewOpacity, LiveThumbnail.WindowCorner) is { } thumbnail)
        {
            thumbnail.Place(new PixelRect((int)frame.X, (int)frame.Y, (int)frame.Width, (int)frame.Height));
            thumbnail.Show(panel.Handle);
            _preview = thumbnail;
        }

        // 新的盖上了再撤旧的，中间不露底
        before?.Dispose();
    }

    private static void HidePreview()
    {
        _previewLater?.Stop();
        _preview?.Dispose();
        _preview = null;
    }
}
