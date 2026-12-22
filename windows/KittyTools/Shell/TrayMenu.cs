// 托盘菜单：系统的 Win32 弹出菜单（2026-10-27，用户：「托盘图标右键弹出的窗口怎么位置不对，没有使用官方的吗」）。
// 照微软 NotificationIcon 示例：NOTIFYICON_VERSION_4 回调的 wParam 给这次的位置（鼠标处；键盘选中时是图标处），
// SetForegroundWindow(托盘的隐藏窗口) → TrackPopupMenuEx（按 SM_MENUDROPALIGNMENT 左 / 右对齐）→ PostMessage(WM_NULL)。
// 位置、翻转、多屏、DPI、键盘、读屏、Windows 11 的圆角都由系统管；快捷键用「\t」右对齐。
// 排法照 mac 0.10.5 改短了的右键菜单（PLAN-v29 M4，Core 的 TrayMenuLayout）：有新版本时最上面「更新到 x…」｜正在进行的（停止录屏 / 录音、暂停、
// 钉图两项、粘贴队列两项）｜常用（PLAN-v54：和主界面最上面一排同一份）｜每一族一行（多于一项的是子菜单，提醒、状态屏、保持唤醒照旧自己的子菜单）｜暂停记录剪贴板 ▸、在「X」中停用快捷键 ｜
// 设置…、关于、检查更新…、退出（PLAN-v40 R204 又对了一遍 mac 0.11.0 的 StatusMenuLayout / buildStatusMenu）。
// 每一项前面家族色的符号（PLAN-v40 C3，mac 菜单项的 SF 符号）：Win32 菜单只认位图，Shell/MenuBitmaps 按系统小图标的大小、当下的深浅色画成
// 预乘 alpha 的位图挂上去（MIIM_BITMAP），菜单收起后删掉；打勾的项不挂（挂了系统就不画勾）。「设置…」「退出」右边写 Ctrl+, / Ctrl+Q，
// 菜单开着时按得动（WH_MSGFILTER，同 mac 的 ⌘, ⌘Q，PLAN-v40 C5）。和 mac 不一样、做不到的（PLAN-v40 §6）：「新」是写在名字后面的字
// （系统菜单画不了 mac 那种徽标）。状态屏各状态前面是它的表情（PLAN-v54：StatusEmoji.MenuPixels 用 Win2D 画成位图）。字跟着界面语言（PLAN-v37 A）。
// 深色：Win32 菜单没有公开的深色接口，用 uxtheme 没写进文档的 SetPreferredAppMode（序号 135）+ FlushMenuThemes（136），
// 资源管理器、记事本的深色菜单也是这一套；拿不到就是浅色菜单，功能不受影响。
// 以前（PLAN-v2 D2）是 WinUI 的菜单弹在一块自己摆位置的透明窗口里，位置是自己按鼠标算的，会偏。
// 菜单开着时按了截图、识字、截图翻译、录屏的快捷键（PLAN-v42 R221，mac 2b023154）：热键在菜单的模态循环里照常派发，冻结帧先拍进菜单，
// 再由 CloseThen 收起菜单、等 TrackPopupMenuEx 退出（菜单让出鼠标）才出遮罩，收起后不把焦点还给通知区域（遮罩要拿前台）；
// 接着做的没拿走前台（遮罩没出）时照样还（块 4 复查 B10）。别的快捷键（启动器、剪贴板……）先收菜单、等它退出再做
// （块 4 复查 A10，mac 对截图家族以外的键先 cancelTracking 再派发），ShellRuntime.OnHotKey 里分。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal static partial class TrayMenu
{
    private const uint MfString = 0x0000;
    private const uint MfGrayed = 0x0001;
    private const uint MfChecked = 0x0008;
    private const uint MfSeparator = 0x0800;
    private const uint MfPopup = 0x0010;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmRightAlign = 0x0008;
    private const uint TpmReturnCmd = 0x0100;
    private const int SmMenuDropAlignment = 40;

    private static IntPtr _menu;

    public static bool IsOpen => _menu != IntPtr.Zero;

    /// <summary>上一次收起是什么时候：左键弹菜单时（PLAN-v54）再点一下图标，菜单先因为点了外面收起，紧接着来的 NIN_SELECT 不能又把它弹出来。</summary>
    public static long ClosedAt { get; private set; }

    /// <summary>菜单收起之后接着做的（截图家族冻结完要出遮罩）。</summary>
    private static Action? _afterClose;

    /// <summary>
    /// 菜单开着就收起它，等 TrackPopupMenuEx 退出再做 next（在 UI 线程上排队），交回 true；没开着交回 false、不做 next（调用方当场做）。
    /// 遮罩要接鼠标：菜单的模态循环没退出时鼠标还归菜单，所以不能在循环里直接出遮罩。
    /// </summary>
    public static bool CloseThen(Action next)
    {
        if (_menu == IntPtr.Zero)
        {
            return false;
        }

        _afterClose = next;
        EndMenu();
        return true;
    }

    /// <summary>没有托盘回调给的位置时（别处调）：弹在鼠标处。</summary>
    public static void Show()
    {
        PInvoke.GetCursorPos(out var cursor);
        Show(cursor.X, cursor.Y);
    }

    /// <summary>在 (x, y)（屏幕物理坐标）弹菜单；TrackPopupMenuEx 一直等到菜单收起，选中的那一项收起之后再执行。</summary>
    public static void Show(int x, int y)
    {
        if (_menu != IntPtr.Zero)
        {
            return;
        }

        var items = new List<Item>();
        _fresh = WhatsNewHost.Current();
        Build(items);
        _menu = CreatePopupMenu();
        if (_menu == IntPtr.Zero)
        {
            Log.Warn("tray.menu-create-failed");
            return;
        }

        Action? chosen = null;
        var capture = false;
        // 菜单项的 id 是它在这张平铺表里的位置 + 1（子菜单里的项也排进来）。
        var flat = new List<Item>();
        var bitmaps = new List<IntPtr>();
        var hook = IntPtr.Zero;
        try
        {
            ApplyMenuTheme();
            Append(_menu, items, flat, bitmaps);

            var hwnd = (IntPtr)HiddenWindow.Hwnd;
            // 官方示例的两步：先把托盘的窗口设成前台（不然点菜单外面菜单不收），收起后发一个 WM_NULL。
            SetForegroundWindow(hwnd);
            var align = GetSystemMetrics(SmMenuDropAlignment) != 0 ? TpmRightAlign : 0;
            // 菜单开着时 Ctrl+, / Ctrl+Q（同 mac ⌘, ⌘Q）：菜单自己的消息循环里只有消息过滤钩子看得到按键
            _shortcut = 0;
            unsafe
            {
                hook = SetWindowsHookExW(WhMsgFilter, &MenuFilter, IntPtr.Zero, GetCurrentThreadId());
            }
            var command = TrackPopupMenuEx(_menu, TpmRightButton | TpmReturnCmd | align, x, y, hwnd, IntPtr.Zero);
            PostMessage(hwnd, 0, 0, 0);
            // REVIEW R67：收起后（选了、Esc、点外面都一样）把焦点还给通知区域，不然下一次点图标可能没反应。
            // 截图家族收起的（CloseThen）不还：遮罩接着要拿前台。
            if (_afterClose is null)
            {
                Tray.ReturnFocus();
            }

            if (command > 0 && command <= flat.Count)
            {
                chosen = flat[command - 1].Run;
                capture = flat[command - 1].Capture;
            }
            else if (_shortcut == ShortcutSettings)
            {
                chosen = () => ShellRuntime.Instance?.ShowSettings(welcome: false);
            }
            else if (_shortcut == ShortcutQuit)
            {
                chosen = () => ShellRuntime.Instance?.Exit(installUpdate: true);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"tray.menu-open-failed {ex.GetType().Name}");
        }
        finally
        {
            if (hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook);
            }

            DestroyMenu(_menu);
            _menu = IntPtr.Zero;
            ClosedAt = Environment.TickCount64;
            // 菜单不管位图的死活：销毁菜单之后再删
            foreach (var bitmap in bitmaps)
            {
                DeleteObject(bitmap);
            }
        }

        if (_afterClose is { } after)
        {
            _afterClose = null;
            void RunAfter()
            {
                after();
                // 接着做的没把前台拿走（会话被换掉、遮罩没出；别的快捷键做的是不出窗口的事）：前台还是托盘的隐藏窗口，
                // 照样把焦点还给通知区域，不然 R67「下一次点图标没反应」又回来（块 4 复查 B10）
                if (PInvoke.GetForegroundWindow() == HiddenWindow.Hwnd)
                {
                    Tray.ReturnFocus();
                }
            }

            var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            if (dispatcher?.TryEnqueue(RunAfter) != true)
            {
                RunAfter();
            }

            return;
        }

        if (chosen is null)
        {
            return;
        }

        // 选中的那一项等菜单收起、从托盘的窗口过程（WM_CONTEXTMENU 回调）里出来以后再做；截图、识字、录屏这些
        // 还要等系统菜单选中项的淡出（约 0.25 s）做完，免得拍进冻结帧。
        Action run = chosen;
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        var queued = queue?.TryEnqueue(async () =>
        {
            if (capture)
            {
                await Task.Delay(300);
            }

            run();
        }) == true;
        if (!queued)
        {
            run();
        }
    }

    /// <summary>
    /// 把一层菜单项加进 menu；带 Children 的建成子菜单（MF_POPUP，DestroyMenu 时跟着父菜单一起销毁）。有符号的挂上家族色的位图
    /// （画好的位图记进 bitmaps，菜单销毁后删）。
    /// </summary>
    private static void Append(IntPtr menu, IReadOnlyList<Item> items, List<Item> flat, List<IntPtr> bitmaps)
    {
        foreach (var item in items)
        {
            if (item.Text is null)
            {
                AppendMenu(menu, MfSeparator, 0, null);
                continue;
            }

            // & 在菜单里是助记符，原样显示要写成 &&。新功能（PLAN-v16 G3）文字后面跟一个「新」：系统菜单画不了强调色的小圆点。
            var text = item.Text.Replace("&", "&&") + (item.IsNew ? "　" + Core.WhatsNew.Label : string.Empty) +
                       (string.IsNullOrEmpty(item.Shortcut) ? string.Empty : "\t" + item.Shortcut);
            if (item.Children is { } children)
            {
                var submenu = CreatePopupMenu();
                if (submenu == IntPtr.Zero)
                {
                    continue;
                }

                Append(submenu, children, flat, bitmaps);
                AppendMenu(menu, MfString | MfPopup | (item.Enabled ? 0 : MfGrayed), (nuint)submenu, text);
                AttachSymbol(menu, item, bitmaps);
                continue;
            }

            flat.Add(item);
            var flags = MfString | (item.Enabled ? 0 : MfGrayed) | (item.Checked ? MfChecked : 0);
            AppendMenu(menu, flags, (nuint)flat.Count, text);
            AttachSymbol(menu, item, bitmaps);
        }
    }

    /// <summary>刚加进去的那一项（菜单的最后一项）挂上它的符号；打勾的不挂（挂了位图系统就不画勾）。</summary>
    private static unsafe void AttachSymbol(IntPtr menu, Item item, List<IntPtr> bitmaps)
    {
        if (item.Glyph is not { } glyph || item.Checked)
        {
            return;
        }

        var size = Math.Max(16, GetSystemMetrics(SmCxSmIcon));
        var bitmap = item.Emoji is { } emoji && StatusEmoji.MenuPixels(emoji, size, Theme.EffectiveTheme == Microsoft.UI.Xaml.ElementTheme.Dark) is { } pixels
            ? MenuBitmaps.Picture(pixels, size)
            : MenuBitmaps.Symbol(glyph, item.Tint ?? Theme.Family.General, size);
        if (bitmap == IntPtr.Zero)
        {
            return;
        }

        bitmaps.Add(bitmap);
        var info = new MenuItemInfo
        {
            Size = (uint)sizeof(MenuItemInfo),
            Mask = MiimBitmap,
            BitmapItem = bitmap,
        };
        SetMenuItemInfoW(menu, (uint)(GetMenuItemCount(menu) - 1), 1, &info);
    }

    private const int WhMsgFilter = -1;
    private const int MsgfMenu = 2;
    private const uint WmKeyDown = 0x0100;
    private const int ShortcutSettings = 1;
    private const int ShortcutQuit = 2;
    private const uint MiimBitmap = 0x80;
    private const int SmCxSmIcon = 49;

    /// <summary>菜单开着时按了哪个快捷键（1 设置…、2 退出）；0 = 没按。</summary>
    private static int _shortcut;

    /// <summary>菜单自己的消息循环里的按键（WH_MSGFILTER，MSGF_MENU）：Ctrl+, 打开设置、Ctrl+Q 退出，收起菜单之后再做。</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static unsafe nint MenuFilter(int code, nuint wParam, nint lParam)
    {
        if (code == MsgfMenu && lParam != 0)
        {
            var message = (Msg*)lParam;
            if (message->Message == WmKeyDown && (GetKeyState(0x11) & 0x8000) != 0 && (GetKeyState(0x12) & 0x8000) == 0)
            {
                // VK_OEM_COMMA、Q
                var shortcut = message->WParam switch
                {
                    0xBC => ShortcutSettings,
                    0x51 => ShortcutQuit,
                    _ => 0,
                };
                if (shortcut != 0)
                {
                    _shortcut = shortcut;
                    EndMenu();
                    return 1;
                }
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Window;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MenuItemInfo
    {
        public uint Size;
        public uint Mask;
        public uint Type;
        public uint State;
        public uint Id;
        public IntPtr SubMenu;
        public IntPtr BitmapChecked;
        public IntPtr BitmapUnchecked;
        public nuint ItemData;
        public IntPtr TypeData;
        public uint Chars;
        public IntPtr BitmapItem;
    }

    public static void Close()
    {
        if (_menu != IntPtr.Zero)
        {
            EndMenu();
        }
    }

    /// <summary>Text 为 null 是分隔线；Capture = 要拍屏幕的（截图、识字、录屏），等菜单淡完再开始；Children 不为 null 是子菜单（Run 不用）；
    /// Emoji 是状态屏的图标值，画得出就用它代替 Glyph。</summary>
    private sealed record Item(
        string? Text, string? Shortcut, Action Run, bool Enabled = true, bool Checked = false, bool Capture = false,
        IReadOnlyList<Item>? Children = null, bool IsNew = false, string? Glyph = null, Windows.UI.Color? Tint = null, string? Emoji = null);

    /// <summary>给一项挂上符号和家族色（mac 菜单项的 symbol / color）。</summary>
    private static Item Sym(Item item, string glyph, string family) => item with { Glyph = glyph, Tint = Theme.Family.For(family) };

    /// <summary>这次弹菜单时要标「新」的（PLAN-v16 G3）。</summary>
    private static List<Core.WhatsNewEntry> _fresh = new();

    private static bool IsNew(string action) => Core.WhatsNew.MarksAction(action, _fresh);

    /// <summary>
    /// 排法在 Core 的 TrayMenuLayout（PLAN-v29 M4，mac StatusMenuLayout）：分节同主界面、快捷键页（ActionSections；关着的功能不出现，
    /// 这一版还没有的动作不出现），这里只把每一项画成菜单项。
    /// </summary>
    private static void Build(List<Item> menu)
    {
        // 正在录的（菜单上是「停止…」）
        var live = new List<string>();
        if (RecordingHost.IsRecording)
        {
            live.Add(HotKeyActions.Record);
        }

        if (AudioHost.IsRecording)
        {
            live.Add(HotKeyActions.Audio);
        }

        var state = new Core.TrayMenuState(HomeTiles.Visible())
        {
            Live = live,
            // 录屏录着、或者录音真的在录（控制条待录时不算）：列「暂停 / 继续」
            Pauses = RecordingHost.IsRecording || (AudioHost.IsRecording && !AudioHost.IsArmed),
            Pins = PinHost.Count > 0,
            PasteQueue = PasteQueueHost.IsActive,
        };
        // 有新版本时最上面一项就是更新（mac buildStatusMenu：现在该操作的东西）；下载中是「正在下载 37% · 取消」
        if (AutoUpdater.ProgressMenuText is { } progress)
        {
            menu.Add(new Item(T("{0} · 取消", progress), null, AutoUpdater.Cancel, Glyph: Glyphs.Update, Tint: Theme.AccentColor));
            menu.Add(new Item(null, null, static () => { }));
        }
        else if (UpdateService.OfferedVersion is { } available)
        {
            if (AutoUpdater.Obstacle is { } obstacle)
            {
                // 原地换不了（装在写不进去的地方）：改成去发布页，下面一行灰字写原因（PLAN-v54，mac updater.obstacle）
                menu.Add(new Item(T("到发布页下载 {0}", available), null, UpdateService.OpenAvailable, Glyph: Glyphs.Update, Tint: Theme.AccentColor));
                menu.Add(new Item(obstacle, null, static () => { }, Enabled: false));
            }
            else
            {
                menu.Add(new Item(T("更新到 {0}…", available), null, () => _ = AutoUpdater.StartAsync(), Glyph: Glyphs.Update, Tint: Theme.AccentColor));
                // 下面一行灰字：这一版改了什么（PLAN-v45 复查，mac 这一项的 subtitle）
                if (UpdateNotesItem() is { } notes)
                {
                    menu.Add(notes);
                }
            }

            menu.Add(new Item(null, null, static () => { }));
        }

        foreach (var entry in Core.TrayMenuLayout.Entries(state, HomeTiles.Arrangement().Favorites))
        {
            switch (entry.Kind)
            {
                case Core.TrayEntryKind.Action:
                    menu.Add(ActionItem(entry.Id));
                    break;
                case Core.TrayEntryKind.Extra:
                    menu.Add(ExtraItem(entry.Id));
                    break;
                case Core.TrayEntryKind.Submenu:
                    var actions = entry.Actions ?? Array.Empty<string>();
                    var children = actions.Select(ActionItem).Concat((entry.Extras ?? Array.Empty<string>()).Select(ExtraItem)).ToList();
                    // 子菜单的名字是 ActionSections.Visible 给的节名（已经跟着界面语言）
                    // 父项的符号、颜色用这一节的第一项（mac 同快捷键页那一节的色块）
                    var parent = new Item(entry.Id, null, static () => { }, Children: children, IsNew: actions.Any(IsNew));
                    menu.Add(actions.Count > 0 ? Sym(parent, SettingsWindow.HotKeyGlyph(actions[0]), SettingsWindow.HotKeyFamily(actions[0])) : parent);
                    break;
                case Core.TrayEntryKind.Reminders:
                    menu.Add(ReminderMenu());
                    break;
                case Core.TrayEntryKind.StatusScreen:
                    menu.Add(StatusScreenMenu());
                    break;
                case Core.TrayEntryKind.KeepAwake:
                    menu.Add(KeepAwakeMenu());
                    break;
                case Core.TrayEntryKind.HotKeyBlock:
                    if (HotKeyBlockItem() is { } block)
                    {
                        menu.Add(block);
                    }

                    break;
                default:
                    AddSeparator(menu);
                    break;
            }
        }

        // 停用快捷键那一项画不出来时（前台没有外部应用），别在最后留一条分隔线
        if (menu.Count > 0 && menu[^1].Text is null)
        {
            menu.RemoveAt(menu.Count - 1);
        }
    }

    /// <summary>
    /// 一行动作：名字同快捷键页（录着时「停止录屏 00:12」「暂停录屏」这些跟着变），右边是它的快捷键。剪贴板历史走 OpenClipboard（库打不开时灰着）；
    /// 别的同按它的全局快捷键（ShellRuntime.RunAction）；截图、识字、截图翻译、开始录屏等菜单淡完再开始（Capture）。
    /// </summary>
    private static Item ActionItem(string action)
    {
        var runtime = ShellRuntime.Instance;
        return action switch
        {
            HotKeyActions.Clipboard => Make(T("剪贴板历史"), action, () => runtime?.OpenClipboard(),
                enabled: runtime?.Clipboard is not null),
            HotKeyActions.Record when RecordingHost.IsRecording => Make(T("停止录屏 {0}", RecordingHost.Elapsed), action, RecordingHost.Stop),
            HotKeyActions.Audio when AudioHost.IsRecording => Make(T("停止录音 {0}", AudioHost.Elapsed), action, AudioHost.Stop),
            HotKeyActions.RecordPause when RecordingHost.IsRecording =>
                Make(RecordingHost.IsPaused ? T("继续录屏") : T("暂停录屏"), action, RecordingHost.TogglePause),
            HotKeyActions.RecordPause => Make(AudioHost.IsPaused ? T("继续录音") : T("暂停录音"), action, RecordingHost.TogglePauseAny),
            // 划词翻译、划词翻译并替换（PLAN-v40 R204，mac 托盘里列着）：点托盘时前台是任务栏，先把前台还给最上面那扇程序窗口、等它接住再取字
            // （同「记下选中的字」）
            HotKeyActions.SelectionTranslate or HotKeyActions.TranslateReplace => Make(T(SettingsDefaults.Find(action)?.DisplayName ?? action), action, async () =>
            {
                Foreground.Restore((Windows.Win32.Foundation.HWND)RunningProcesses.TopAppWindow());
                await Task.Delay(180);
                runtime?.RunAction(action);
            }),
            // 保持唤醒放进了常用（PLAN-v54）：名字跟着开没开（同主界面；快捷键页那句「再按一次停止」不写在这里）
            HotKeyActions.KeepAwake => Make(KeepAwakeHost.HasSession ? T("停止保持唤醒") : T("保持唤醒"), action, () => runtime?.RunAction(action)),
            // 片段（PLAN-v29 C1）：剪贴板关着照样在；剪贴板库打不开时灰着
            HotKeyActions.Snippets => Make(Core.L10n.Id("settings.page.snippets", "片段"), action, () => OverlayHost.ShowSnippets(null), enabled: runtime?.Clipboard is not null),
            // 记下选中的字（PLAN-v29 N1）：点托盘时前台是任务栏，先把前台还给最上面那扇应用窗口、等它接住再取字（同主界面 HomePanel 的做法）
            HotKeyActions.NoteFromSelection => Make(T("记下选中的字"), action, async () =>
            {
                Foreground.Restore((Windows.Win32.Foundation.HWND)RunningProcesses.TopAppWindow());
                await Task.Delay(180);
                NotesHost.NoteFromSelection();
            }),
            // 动作名是快捷键表里的中文（HotKeyDefaults，同时是快捷键页的行名），显示时 T；同字不同义的「截图」用 mac 的显式键（Take Screenshot）
            _ => Make(action == HotKeyActions.Screenshot ? Core.L10n.Id("action.screenshot", "截图") : T(SettingsDefaults.Find(action)?.DisplayName ?? action),
                action, () => runtime?.RunAction(action),
                capture: action is HotKeyActions.Screenshot or HotKeyActions.ScreenshotLast or HotKeyActions.Ocr
                             or HotKeyActions.ScreenshotTranslate || (action == HotKeyActions.Record && !RecordingHost.IsRecording)),
        };
    }

    private static Item Make(string text, string action, Action run, bool enabled = true, bool capture = false)
        => Sym(new(text, ShellRuntime.Instance?.HotKeys.ShortcutFor(action), () =>
        {
            WhatsNewHost.Touch(action);
            run();
        }, enabled, Capture: capture, IsNew: IsNew(action)), SettingsWindow.HotKeyGlyph(action), SettingsWindow.HotKeyFamily(action));

    /// <summary>一行不是全局动作的：钉图两项、停止粘贴队列、复制即译（在「翻译 ›」里打勾）、暂停记录剪贴板（暂停着打勾、没暂停是子菜单）、设置那一组。</summary>
    private static Item ExtraItem(string id)
    {
        var runtime = ShellRuntime.Instance;
        return id switch
        {
            Core.TrayMenuLayout.PinsToggle => Sym(new Item(PinHost.AllHidden ? T("显示全部钉图") : T("隐藏全部钉图"), null, PinHost.ToggleHidden),
                Glyphs.Pin, "capture"),
            Core.TrayMenuLayout.PinsClose => Sym(new Item(T("关闭全部钉图"), null, PinHost.CloseAll), Glyphs.Unpin, "capture"),
            Core.TrayMenuLayout.StopPasteQueue => Sym(new Item(T("停止粘贴队列"), null, PasteQueueHost.StopByUser), Glyphs.Stop, "clipboard"),
            Core.TrayMenuLayout.CopyTranslate => Sym(new Item(
                T("复制即译"), null, () => runtime?.ToggleCopyTranslate(), runtime is not null, SettingsService.Current.CopyTranslate),
                Glyphs.Copy, "translate"),
            Core.TrayMenuLayout.PauseClipboard => PauseClipboardItem(runtime),
            // 右边的 Ctrl+, / Ctrl+Q 菜单开着时按得动（MenuFilter，同 mac ⌘, ⌘Q）
            Core.TrayMenuLayout.Settings => Sym(new Item(T("设置…"), "Ctrl+,", () => runtime?.ShowSettings(welcome: false),
                IsNew: Core.WhatsNew.InSettingsOnly(_fresh)), Glyphs.Settings, "general"),
            Core.TrayMenuLayout.About => Sym(new Item(T("关于 Kitty Tools"), null, () => runtime?.ShowSettings(welcome: false, "about")), Glyphs.Info, "general"),
            Core.TrayMenuLayout.Updates => UpdateItem(),
            _ => Sym(new Item(T("退出 Kitty Tools"), "Ctrl+Q", () => runtime?.Exit(installUpdate: true)), Glyphs.Shutdown, "general"),
        };
    }

    /// <summary>
    /// 暂停记录剪贴板（PLAN-v40 R202，mac 8dc4b540 U6）：暂停着时打勾、点它就是恢复；没暂停时是子菜单——忽略下一次复制（等着时打勾）｜
    /// 15 分钟、1 小时、直到我恢复。剪贴板库打不开时灰着。
    /// </summary>
    private static Item PauseClipboardItem(ShellRuntime? runtime)
    {
        var clipboard = runtime?.Clipboard;
        if (clipboard is null || clipboard.Paused)
        {
            return Sym(new Item(T("暂停记录剪贴板"), null, () => runtime?.TogglePauseClipboard(), clipboard is not null, clipboard?.Paused == true),
                Glyphs.Pause, "clipboard");
        }

        var children = new List<Item>
        {
            Sym(new(T("忽略下一次复制"), null, () => runtime?.ToggleSkipNextCopy(), Checked: clipboard.SkipsNextCopy), Glyphs.Hide, "clipboard"),
            new(null, null, static () => { }),
            Sym(new(T("15 分钟"), null, () => runtime?.PauseClipboard(TimeSpan.FromMinutes(15))), Glyphs.Clock, "clipboard"),
            Sym(new(T("1 小时"), null, () => runtime?.PauseClipboard(TimeSpan.FromHours(1))), Glyphs.Clock, "clipboard"),
            Sym(new(T("直到我恢复"), null, () => runtime?.PauseClipboard(null)), Glyphs.Pause, "clipboard"),
        };
        return Sym(new Item(T("暂停记录剪贴板"), null, static () => { }, Children: children), Glyphs.Pause, "clipboard");
    }

    /// <summary>检查更新…（mac MenuExtra.updates）：有新版本、下载中的那一行在菜单最上面（Build）；这里一直是再查一次。</summary>
    private static Item UpdateItem()
        => Sym(new(T("检查更新…"), null, () =>
        {
            if (!AutoUpdater.IsBusy)
            {
                _ = UpdateService.CheckAsync(userInitiated: true);
            }
        }), Glyphs.Update, "general");

    /// <summary>
    /// 「更新到 x」下面那行灰字（PLAN-v45 复查，mac StatusMenu 的 subtitle，75fdf28e N4）：这一版摘要截到 40 个半角宽（mac menuColumns，
    /// 菜单不被撑宽）；正在下载、没有摘要时不画。ponytail: Win32 菜单项画不了小一号的副标题、也没有逐项的悬停提示——灰着的一项
    /// 同字号，全句在 设置 › 关于；要做得换成自绘菜单（丢掉系统的深色、读屏、键盘）。
    /// </summary>
    private static Item? UpdateNotesItem()
        => AutoUpdater.ProgressMenuText is null && UpdateService.OfferedVersion is not null && UpdateService.AvailableNotes is { } notes
            ? new Item(Core.UpdateNotes.Brief(notes, 40), null, static () => { }, Enabled: false)
            : null;

    /// <summary>
    /// 提醒（PLAN-v12 N6，mac addReminderMenu；便签 → 提醒 → 状态屏，REVIEW R90）：一项「提醒」带子菜单——新建提醒…（快捷键）、下一个、
    /// 几分钟后提醒我、暂停全部 / 恢复、管理提醒…。
    /// </summary>
    private static Item ReminderMenu()
    {
        var runtime = ShellRuntime.Instance;
        var children = new List<Item>();
        // 挂着的那条提醒（PLAN-v29 E3，mac f6c01fe2 issue #51）：边框亮着、底部提示看不见时总还有一条路关掉。
        // 全屏方式挡着托盘点不到，它自己有按钮和 Enter / Esc
        if (ReminderCenter.CurrentNotice is { } notice)
        {
            children.Add(Sym(new Item(notice.Title, null, static () => { }, Enabled: false), FeatureIcons.Reminders, "reminders"));
            children.Add(Sym(new Item(T("知道了"), null, ReminderCenter.Acknowledge), Glyphs.Check, "reminders"));
            if (notice.Snoozes)
            {
                children.Add(Sym(new Item(T("稍后 {0} 分钟", ReminderCenter.SnoozeMinutes), null, () => ReminderCenter.Snooze(null)), Glyphs.Clock, "reminders"));
            }

            children.Add(new Item(null, null, static () => { }));
        }

        children.Add(Sym(
            new(T("新建提醒…"), runtime?.HotKeys.ShortcutFor(HotKeyActions.ReminderNew), () =>
            {
                WhatsNewHost.Touch(HotKeyActions.ReminderNew);
                runtime?.NewReminder();
            }, IsNew: IsNew(HotKeyActions.ReminderNew)), Glyphs.Add, "reminders"));
        if (ReminderCenter.NextUp() is { } next)
        {
            var when = Core.Reminders.ScheduleSummary(
                new Core.ReminderSchedule { Kind = Core.ReminderSchedule.Once, Date = Core.ReminderTime.FromUtc(next.At) },
                DateTime.UtcNow, TimeZoneInfo.Local);
            children.Add(Sym(new Item(T("下一个：{0}（{1}）", Core.Reminders.DisplayTitle(next.Reminder), when), null, () => runtime?.OpenReminder(next.Reminder.Id)),
                Glyphs.Clock, "reminders"));
        }

        children.Add(new Item(null, null, static () => { }));
        foreach (var minutes in new[] { 5, 10, 25, 60 })
        {
            children.Add(Sym(new Item(minutes == 60 ? T("1 小时后提醒我") : T("{0} 分钟后提醒我", minutes), null, () =>
            {
                // 子菜单里的快捷提醒也算用过提醒（新功能标记，同 mac）
                WhatsNewHost.Touch(HotKeyActions.ReminderNew);
                ReminderCenter.AddAndAnnounce(new Core.Reminder
                {
                    Id = Guid.NewGuid().ToString().ToUpperInvariant(),
                    Title = Core.ReminderPhrase.DefaultTitle,
                    Schedule = new Core.ReminderSchedule
                    {
                        Kind = Core.ReminderSchedule.Once, Date = Core.ReminderTime.FromUtc(DateTime.UtcNow.AddMinutes(minutes)),
                    },
                });
            }), Glyphs.Clock, "reminders"));
        }

        children.Add(new Item(null, null, static () => { }));
        if (ReminderCenter.PausedUntil is { } until)
        {
            // 到明天的带上「明天」（PLAN-v40 R204，同 mac：今天之内只写钟点）
            var resumeTitle = until.ToLocalTime().Date == DateTime.Today
                ? T("恢复提醒（暂停到 {0:H:mm}）", until.ToLocalTime())
                : T("恢复提醒（暂停到明天 {0:H:mm}）", until.ToLocalTime());
            children.Add(Sym(new Item(resumeTitle, null, () =>
            {
                ReminderCenter.Pause(null);
                NoticeHost.Show(T("提醒恢复了"), string.Empty, NoticeTone.Normal);
            }), Glyphs.Play, "reminders"));
        }
        else
        {
            // 「暂停到明天」到明天第一个时段开始（没设时段的到 8:00；凌晨点的是今天的），菜单上写到几点（PLAN-v26 E1）
            var tomorrow = ReminderCenter.PauseUntilTomorrow();
            var tomorrowTitle = tomorrow.ToLocalTime().Date == DateTime.Today
                ? T("暂停到 {0:H:mm}", tomorrow.ToLocalTime())
                : T("暂停到明天 {0:H:mm}", tomorrow.ToLocalTime());
            foreach (var (title, pauseUntil) in new[] { (T("暂停全部提醒 1 小时"), DateTime.UtcNow.AddHours(1)), (tomorrowTitle, tomorrow) })
            {
                children.Add(Sym(new Item(title, null, () =>
                {
                    ReminderCenter.Pause(pauseUntil);
                    // 到明天的说「明天」（PLAN-v40 R204，同 mac：「提醒暂停到明天 8:00」）
                    var local = pauseUntil.ToLocalTime();
                    NoticeHost.Show(local.Date == DateTime.Today ? T("提醒暂停到 {0:H:mm}", local) : T("提醒暂停到明天 {0:H:mm}", local),
                        T("这期间到点的，之后合成一条告诉你"), NoticeTone.Normal);
                }), Glyphs.Pause, "reminders"));
            }
        }

        children.Add(new Item(null, null, static () => { }));
        children.Add(Sym(new Item(T("管理提醒…"), null, () => runtime?.ShowSettings(welcome: false, "reminders")), Glyphs.Settings, "general"));
        return Sym(new Item(T("提醒"), null, static () => { }, Children: children, IsNew: IsNew(HotKeyActions.ReminderNew)), FeatureIcons.Reminders, "reminders");
    }

    /// <summary>
    /// 状态屏（PLAN-v12 N5，mac buildStatusMenu）：一项「状态屏」带子菜单——「选择状态…」（全局快捷键，打开选状态的面板；
    /// 设置里开了「直接进入」时没有它，键位写在第一个状态右边）、每个状态一行（点了直接进入）、「管理状态…」。
    /// </summary>
    private static Item StatusScreenMenu()
    {
        var runtime = ShellRuntime.Instance;
        var shortcut = runtime?.HotKeys.ShortcutFor(HotKeyActions.StatusScreen);
        var entersFirst = SettingsService.Current.StatusScreenHotKeyEntersFirst;
        var children = new List<Item>();
        if (!entersFirst)
        {
            // mac square.grid.2x2.fill：Segoe 的 GridView
            children.Add(Sym(new Item(T("选择状态…"), shortcut, () =>
            {
                WhatsNewHost.Touch(HotKeyActions.StatusScreen);
                StatusPicker.ToggleOrEnterFirst();
            }, IsNew: IsNew(HotKeyActions.StatusScreen)), "\uE80A", "statusScreen"));
            children.Add(new Item(null, null, static () => { }));
        }

        var presets = StatusScreenHost.Presets;
        for (var index = 0; index < presets.Count; index++)
        {
            var preset = presets[index];
            // 自带的状态没改过时显示翻过的名字（StatusPresets.DisplayTitle 按 id 认，mac「自带的东西存中文、显示时翻」）；用户写的原样。
            // 前面是它的表情（mac menuImage），画不出是状态屏的符号
            children.Add(Sym(new Item(Core.StatusPresets.DisplayTitle(preset), entersFirst && index == 0 ? shortcut : null, () =>
            {
                WhatsNewHost.Touch(HotKeyActions.StatusScreen);
                StatusScreenHost.Enter(preset);
            }, Emoji: preset.Symbol), FeatureIcons.StatusScreen, "statusScreen"));
        }

        children.Add(new Item(null, null, static () => { }));
        children.Add(Sym(new Item(T("管理状态…"), null, () => runtime?.ShowSettings(welcome: false, "statusScreen")), Glyphs.Settings, "general"));
        return Sym(new Item(T("状态屏"), null, static () => { }, Children: children, IsNew: IsNew(HotKeyActions.StatusScreen)), FeatureIcons.StatusScreen, "statusScreen");
    }

    /// <summary>
    /// 保持唤醒（插件，PLAN-v20 K1，mac addKeepAwakeMenu）：一项「保持唤醒」带子菜单——开着时项名后写还剩多久、「停止保持唤醒」；
    /// 没开时「开始（无限期）」和几档；定时的时段里一行说明；「保持唤醒设置…」。
    /// </summary>
    private static Item KeepAwakeMenu()
    {
        var runtime = ShellRuntime.Instance;
        var shortcut = runtime?.HotKeys.ShortcutFor(HotKeyActions.KeepAwake);
        var children = new List<Item>();
        if (KeepAwakeHost.HasSession)
        {
            children.Add(Sym(new Item(T("停止保持唤醒"), shortcut, KeepAwakeHost.End), Glyphs.Stop, "keepAwake"));
        }
        else
        {
            // 定时的时段里、或者名单里的程序开着（PLAN-v45 R242，mac inSchedule || byApp）：最上面一行灰字写到几点 /「X」开着
            // （只是说明，点不了；PLAN-v40 R204 同 mac addKeepAwakeMenu，原来在下面、点了去设置；符号定时是时钟、程序开着是程序）
            if (KeepAwakeHost.InSchedule || KeepAwakeHost.ByApp is not null)
            {
                children.Add(Sym(new Item(KeepAwakeHost.Status(), null, static () => { }, Enabled: false),
                    KeepAwakeHost.InSchedule ? Glyphs.Clock : Glyphs.App, "keepAwake"));
                children.Add(new Item(null, null, static () => { }));
            }

            foreach (var (title, minutes) in Core.KeepAwakePlan.Presets)
            {
                // 几档的名字在 Core KeepAwakePlan.Presets（中文，也是开始时提示里的字）：显示时 T
                children.Add(Sym(new Item(minutes is null ? T("开始（无限期）") : T(title), minutes is null ? shortcut : null,
                    () => KeepAwakeHost.Begin(minutes is { } value ? DateTime.UtcNow.AddMinutes(value) : null, T(title))), Glyphs.Clock, "keepAwake"));
            }
        }

        children.Add(new Item(null, null, static () => { }));
        children.Add(Sym(new Item(T("保持唤醒设置…"), null, () => runtime?.ShowSettings(welcome: false, "keepAwake")), Glyphs.Settings, "general"));
        // 开着时项名后面写还剩多久（mac「保持唤醒 · 还剩 1 小时」）
        var name = KeepAwakeHost.IsActive ? T("保持唤醒 · {0}", KeepAwakeHost.Status()) : T("保持唤醒");
        return Sym(new Item(name, null, static () => { }, Children: children, IsNew: IsNew(HotKeyActions.KeepAwake)), FeatureIcons.KeepAwake, "keepAwake");
    }

    /// <summary>按应用停用快捷键（PLAN-v17 H6）：点托盘时前台已经是任务栏，用最后一个外部应用；资源管理器、我们自己、关掉了的不出。</summary>
    private static Item? HotKeyBlockItem()
    {
        if (HotKeyBlocker.MenuApp() is not { } app)
        {
            return null;
        }

        return Sym(new Item(app.Blocked ? T("在「{0}」中恢复快捷键", app.Name) : T("在「{0}」中停用快捷键", app.Name), null, () =>
        {
            HotKeyBlocker.Toggle(app.Exe);
            if (app.Blocked)
            {
                NoticeHost.Show(T("「{0}」里恢复了快捷键", app.Name), string.Empty, NoticeTone.Normal);
            }
            else
            {
                NoticeHost.Show(T("「{0}」里不再响应快捷键", app.Name), T("按键交给它；设置 › 快捷键 里可以改"), NoticeTone.Normal);
            }
        }), Glyphs.Keyboard, "general");
    }

    /// <summary>某一节整个没有（功能关了）时不留连着的两条分隔线，也不在最前面放一条。</summary>
    private static void AddSeparator(List<Item> menu)
    {
        if (menu.Count > 0 && menu[^1].Text is not null)
        {
            menu.Add(new Item(null, null, static () => { }));
        }
    }

    /// <summary>
    /// 让 Win32 菜单跟着深浅色走。ponytail: 用的是 uxtheme 没写进文档的两个序号（135 SetPreferredAppMode、
    /// 136 FlushMenuThemes，Windows 10 1903 起有）；哪天系统改了拿不到，就是浅色菜单。微软出了公开接口就换过去。
    /// </summary>
    private static unsafe void ApplyMenuTheme()
    {
        try
        {
            var uxtheme = LoadLibrary("uxtheme.dll");
            if (uxtheme == IntPtr.Zero)
            {
                return;
            }

            var setMode = GetProcAddress(uxtheme, 135);
            var flush = GetProcAddress(uxtheme, 136);
            if (setMode == IntPtr.Zero || flush == IntPtr.Zero)
            {
                return;
            }

            // PreferredAppMode：1 跟随系统，2 一直深色，3 一直浅色（设置 › 外观选了和系统不一样的时候）。
            var mode = SettingsService.Current.Theme switch
            {
                "dark" => 2,
                "light" => 3,
                _ => 1,
            };
            ((delegate* unmanaged[Stdcall]<int, int>)setMode)(mode);
            ((delegate* unmanaged[Stdcall]<void>)flush)();
        }
        catch (Exception ex)
        {
            Log.Warn($"tray.menu-theme-failed {ex.GetType().Name}");
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "CreatePopupMenu")]
    private static partial IntPtr CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(IntPtr menu, uint flags, nuint id, string? text);

    /// <summary>带 TPM_RETURNCMD 时返回选中项的 id，没选返回 0。</summary>
    [LibraryImport("user32.dll", EntryPoint = "TrackPopupMenuEx")]
    private static partial int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr parameters);

    [LibraryImport("user32.dll", EntryPoint = "DestroyMenu")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(IntPtr menu);

    [LibraryImport("user32.dll", EntryPoint = "EndMenu")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EndMenu();

    [LibraryImport("user32.dll", EntryPoint = "SetForegroundWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr hwnd);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(IntPtr hwnd, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "GetSystemMetrics")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("kernel32.dll", EntryPoint = "LoadLibraryW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr LoadLibrary(string name);

    [LibraryImport("kernel32.dll", EntryPoint = "GetProcAddress")]
    private static partial IntPtr GetProcAddress(IntPtr module, nint ordinal);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static unsafe partial IntPtr SetWindowsHookExW(int hookType, delegate* unmanaged[Stdcall]<int, nuint, nint, nint> procedure, IntPtr module, uint threadId);

    [LibraryImport("user32.dll", EntryPoint = "UnhookWindowsHookEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll", EntryPoint = "CallNextHookEx")]
    private static partial nint CallNextHookEx(IntPtr hook, int code, nuint wParam, nint lParam);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll", EntryPoint = "GetKeyState")]
    private static partial short GetKeyState(int key);

    [LibraryImport("user32.dll", EntryPoint = "SetMenuItemInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool SetMenuItemInfoW(IntPtr menu, uint item, int byPosition, MenuItemInfo* info);

    [LibraryImport("user32.dll", EntryPoint = "GetMenuItemCount")]
    private static partial int GetMenuItemCount(IntPtr menu);

    [LibraryImport("gdi32.dll", EntryPoint = "DeleteObject")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr gdiObject);
}
