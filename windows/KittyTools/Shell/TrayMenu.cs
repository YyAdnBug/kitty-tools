// 托盘菜单：系统的 Win32 弹出菜单（2026-10-27，用户：「托盘图标右键弹出的窗口怎么位置不对，没有使用官方的吗」）。
// 照微软 NotificationIcon 示例：NOTIFYICON_VERSION_4 回调的 wParam 给这次的位置（鼠标处；键盘选中时是图标处），
// SetForegroundWindow(托盘的隐藏窗口) → TrackPopupMenuEx（按 SM_MENUDROPALIGNMENT 左 / 右对齐）→ PostMessage(WM_NULL)。
// 位置、翻转、多屏、DPI、键盘、读屏、Windows 11 的圆角都由系统管；快捷键用「\t」右对齐。
// 分节和 mac 菜单栏菜单一样（剪贴板与启动器 / 翻译 / 截图与录制 / 通用），菜单项前面不带图标（系统菜单是纯文字）。
// 深色：Win32 菜单没有公开的深色接口，用 uxtheme 没写进文档的 SetPreferredAppMode（序号 135）+ FlushMenuThemes（136），
// 资源管理器、记事本的深色菜单也是这一套；拿不到就是浅色菜单，功能不受影响。
// 以前（PLAN-v2 D2）是 WinUI 的菜单弹在一块自己摆位置的透明窗口里，位置是自己按鼠标算的，会偏。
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
        try
        {
            Append(_menu, items, flat);

            ApplyMenuTheme();
            var hwnd = (IntPtr)HiddenWindow.Hwnd;
            // 官方示例的两步：先把托盘的窗口设成前台（不然点菜单外面菜单不收），收起后发一个 WM_NULL。
            SetForegroundWindow(hwnd);
            var align = GetSystemMetrics(SmMenuDropAlignment) != 0 ? TpmRightAlign : 0;
            var command = TrackPopupMenuEx(_menu, TpmRightButton | TpmReturnCmd | align, x, y, hwnd, IntPtr.Zero);
            PostMessage(hwnd, 0, 0, 0);
            // REVIEW R67：收起后（选了、Esc、点外面都一样）把焦点还给通知区域，不然下一次点图标可能没反应。
            Tray.ReturnFocus();
            if (command > 0 && command <= flat.Count)
            {
                chosen = flat[command - 1].Run;
                capture = flat[command - 1].Capture;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"tray.menu-open-failed {ex.GetType().Name}");
        }
        finally
        {
            DestroyMenu(_menu);
            _menu = IntPtr.Zero;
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

    /// <summary>把一层菜单项加进 menu；带 Children 的建成子菜单（MF_POPUP，DestroyMenu 时跟着父菜单一起销毁）。</summary>
    private static void Append(IntPtr menu, IReadOnlyList<Item> items, List<Item> flat)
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

                Append(submenu, children, flat);
                AppendMenu(menu, MfString | MfPopup | (item.Enabled ? 0 : MfGrayed), (nuint)submenu, text);
                continue;
            }

            flat.Add(item);
            var flags = MfString | (item.Enabled ? 0 : MfGrayed) | (item.Checked ? MfChecked : 0);
            AppendMenu(menu, flags, (nuint)flat.Count, text);
        }
    }

    public static void Close()
    {
        if (_menu != IntPtr.Zero)
        {
            EndMenu();
        }
    }

    /// <summary>Text 为 null 是分隔线；Capture = 要拍屏幕的（截图、识字、录屏），等菜单淡完再开始；Children 不为 null 是子菜单（Run 不用）。</summary>
    private sealed record Item(
        string? Text, string? Shortcut, Action Run, bool Enabled = true, bool Checked = false, bool Capture = false,
        IReadOnlyList<Item>? Children = null, bool IsNew = false);

    /// <summary>这次弹菜单时要标「新」的（PLAN-v16 G3）。</summary>
    private static List<Core.WhatsNewEntry> _fresh = new();

    private static bool IsNew(string action) => Core.WhatsNew.MarksAction(action, _fresh);

    private static void Build(List<Item> menu)
    {
        var runtime = ShellRuntime.Instance;
        var settings = SettingsService.Current;
        var clipboardReady = runtime?.Clipboard is not null && Features.IsOn(Feature.Clipboard);

        // 第一节：剪贴板与启动器。
        if (Features.IsOn(Feature.Clipboard))
        {
            Add(menu, "剪贴板历史", HotKeyActions.Clipboard,
                () => runtime?.OpenClipboard(), clipboardReady);
        }

        // 片段（PLAN-v29 C1）：剪贴板关着照样在；剪贴板库打不开时灰着
        if (Features.IsOn(Feature.Snippets))
        {
            Add(menu, "片段", HotKeyActions.Snippets, () => OverlayHost.ShowSnippets(null), runtime?.Clipboard is not null);
        }

        if (Features.IsOn(Feature.Launcher))
        {
            Add(menu, "启动器", HotKeyActions.Launcher, () => OverlayHost.Toggle(OverlayKind.Launcher));
        }

        if (Features.IsOn(Feature.Clipboard))
        {
            menu.Add(new Item(
                "暂停记录剪贴板", null, () => runtime?.TogglePauseClipboard(), clipboardReady,
                runtime?.Clipboard?.Paused == true));
        }

        AddSeparator(menu);

        // 第二节：翻译。
        if (Features.IsOn(Feature.Translate))
        {
            Add(menu, "输入翻译", HotKeyActions.InputTranslate,
                () => TranslateHost.ToggleInput());
            // 截图翻译归翻译（mac HotKeyAction.sections），截图关着照样在（REVIEW R90）
            Add(menu, "截图翻译", HotKeyActions.ScreenshotTranslate,
                () => ScreenshotSession.Start(ScreenshotMode.Translate), capture: true);
            menu.Add(new Item(
                "复制即译", null, () => runtime?.ToggleCopyTranslate(), runtime is not null, settings.CopyTranslate));
        }

        AddSeparator(menu);

        // 第三节：截图与录制（先后同 mac：截图、截取上次区域、识字、录屏、录音、钉住剪贴板内容、截图历史、钉图两项，REVIEW R90）。
        // 「压缩最近的录屏」「转成 GIF」不在菜单里（mac 也没有；截图历史、角落的视频卡里有，REVIEW R96）。
        var screenshot = Features.IsOn(Feature.Screenshot);
        if (screenshot)
        {
            Add(menu, "截图", HotKeyActions.Screenshot,
                () => ScreenshotSession.Start(ScreenshotMode.Capture), capture: true);
            // PLAN-v9 G1（同 mac 菜单栏）：截取上次区域、钉图那几项、关于。划词翻译不放：一点托盘原来的程序就不在前台了。
            Add(menu, "截取上次区域", HotKeyActions.ScreenshotLast, ScreenshotSession.StartLast, capture: true);
            Add(menu, "延时截图", HotKeyActions.DelayedScreenshot, DelayedShot.Toggle);
            Add(menu, "识字", HotKeyActions.Ocr, () => ScreenshotSession.Start(ScreenshotMode.Ocr), capture: true);
        }

        if (Features.IsOn(Feature.Recording))
        {
            if (RecordingHost.IsRecording)
            {
                Add(menu, "停止录屏 " + RecordingHost.Elapsed, HotKeyActions.Record,
                    RecordingHost.Stop);
                Add(menu, RecordingHost.IsPaused ? "继续录屏" : "暂停录屏", HotKeyActions.RecordPause, RecordingHost.TogglePause);
            }
            else
            {
                Add(menu, "录屏", HotKeyActions.Record, RecordingHost.Toggle, capture: true);
            }

            // 录音（PLAN-v9 F2）：同录屏，右边写它的快捷键；待录时不算在录，仍叫「录音」，点它是开始（同 mac）。
            if (AudioHost.IsRecording)
            {
                Add(menu, "停止录音 " + AudioHost.Elapsed, HotKeyActions.Audio, AudioHost.Stop);
                if (!AudioHost.IsArmed && !RecordingHost.IsRecording)
                {
                    Add(menu, AudioHost.IsPaused ? "继续录音" : "暂停录音", HotKeyActions.RecordPause, RecordingHost.TogglePauseAny);
                }
            }
            else
            {
                Add(menu, "录音", HotKeyActions.Audio, AudioHost.Toggle);
            }
        }

        if (screenshot)
        {
            Add(menu, "钉住剪贴板内容", HotKeyActions.PinClipboard, () => _ = PinHost.PinClipboardAsync());
            Add(menu, "截图历史", HotKeyActions.ShotHistory, ShotHistoryWindow.ShowWindow);
            if (PinHost.Count > 0)
            {
                Add(menu, PinHost.AllHidden ? "显示全部钉图" : "隐藏全部钉图", string.Empty, PinHost.ToggleHidden);
                Add(menu, "关闭全部钉图", string.Empty, PinHost.CloseAll);
            }
        }

        // 便签（PLAN-v13，同 mac 那一节：节标题 + 三项，右边写快捷键）。
        if (Features.IsOn(Feature.Notes))
        {
            AddSeparator(menu);
            Add(menu, "快速记一条", HotKeyActions.NoteCapture, NoteCaptureWindow.Toggle);
            Add(menu, "新建便签", HotKeyActions.NoteNew, NotesHost.NewNote);
            Add(menu, "全部便签", HotKeyActions.NoteAll, NotesWindow.ShowWindow);
        }

        // 提醒（PLAN-v12 N6，mac addReminderMenu；便签 → 提醒 → 状态屏，REVIEW R90）：一项「提醒」带子菜单——新建提醒…（快捷键）、下一个、几分钟后提醒我、暂停全部 / 恢复、管理提醒…。
        if (Features.IsOn(Feature.Reminders))
        {
            AddSeparator(menu);
            var children = new List<Item>
            {
                new("新建提醒…", runtime?.HotKeys.ShortcutFor(HotKeyActions.ReminderNew), () =>
                {
                    WhatsNewHost.Touch(HotKeyActions.ReminderNew);
                    runtime?.NewReminder();
                }, IsNew: IsNew(HotKeyActions.ReminderNew)),
            };
            if (ReminderCenter.NextUp() is { } next)
            {
                var when = Core.Reminders.ScheduleSummary(
                    new Core.ReminderSchedule { Kind = Core.ReminderSchedule.Once, Date = Core.ReminderTime.FromUtc(next.At) },
                    DateTime.UtcNow, TimeZoneInfo.Local);
                children.Add(new Item($"下一个：{next.Reminder.Title}（{when}）", null, () => runtime?.OpenReminder(next.Reminder.Id)));
            }

            children.Add(new Item(null, null, static () => { }));
            foreach (var minutes in new[] { 5, 10, 25, 60 })
            {
                children.Add(new Item(minutes == 60 ? "1 小时后提醒我" : $"{minutes} 分钟后提醒我", null, () => ReminderCenter.AddAndAnnounce(new Core.Reminder
                {
                    Id = Guid.NewGuid().ToString().ToUpperInvariant(),
                    Title = Core.ReminderPhrase.DefaultTitle,
                    Schedule = new Core.ReminderSchedule
                    {
                        Kind = Core.ReminderSchedule.Once, Date = Core.ReminderTime.FromUtc(DateTime.UtcNow.AddMinutes(minutes)),
                    },
                })));
            }

            children.Add(new Item(null, null, static () => { }));
            if (ReminderCenter.PausedUntil is { } until)
            {
                children.Add(new Item($"恢复提醒（暂停到 {until.ToLocalTime():H:mm}）", null, () =>
                {
                    ReminderCenter.Pause(null);
                    NoticeHost.Show("提醒恢复了", string.Empty, NoticeTone.Normal);
                }));
            }
            else
            {
                // 「暂停到明天」到明天第一个时段开始（没设时段的到 8:00；凌晨点的是今天的），菜单上写到几点（PLAN-v26 E1）
                var tomorrow = ReminderCenter.PauseUntilTomorrow();
                var tomorrowTitle = tomorrow.ToLocalTime().Date == DateTime.Today
                    ? $"暂停到 {tomorrow.ToLocalTime():H:mm}"
                    : $"暂停到明天 {tomorrow.ToLocalTime():H:mm}";
                foreach (var (title, pauseUntil) in new[] { ("暂停全部提醒 1 小时", DateTime.UtcNow.AddHours(1)), (tomorrowTitle, tomorrow) })
                {
                    children.Add(new Item(title, null, () =>
                    {
                        ReminderCenter.Pause(pauseUntil);
                        NoticeHost.Show($"提醒暂停到 {pauseUntil.ToLocalTime():H:mm}", "这期间到点的，之后合成一条告诉你", NoticeTone.Normal);
                    }));
                }
            }

            children.Add(new Item(null, null, static () => { }));
            children.Add(new Item("管理提醒…", null, () => runtime?.ShowSettings(welcome: false, "reminders")));
            menu.Add(new Item("提醒", null, static () => { }, Children: children, IsNew: IsNew(HotKeyActions.ReminderNew)));
        }

        // 状态屏（PLAN-v12 N5，mac buildStatusMenu）：不画节标题，一项「状态屏」带子菜单——「选择状态…」（全局快捷键，打开选状态的面板；
        // 设置里开了「直接进入」时没有它，键位写在第一个状态右边）、每个状态一行（点了直接进入）、「管理状态…」。
        if (Features.IsOn(Feature.StatusScreen))
        {
            AddSeparator(menu);
            var shortcut = runtime?.HotKeys.ShortcutFor(HotKeyActions.StatusScreen);
            var entersFirst = settings.StatusScreenHotKeyEntersFirst;
            var children = new List<Item>();
            if (!entersFirst)
            {
                children.Add(new Item("选择状态…", shortcut, () =>
                {
                    WhatsNewHost.Touch(HotKeyActions.StatusScreen);
                    StatusPicker.ToggleOrEnterFirst();
                }, IsNew: IsNew(HotKeyActions.StatusScreen)));
                children.Add(new Item(null, null, static () => { }));
            }

            var presets = StatusScreenHost.Presets;
            for (var index = 0; index < presets.Count; index++)
            {
                var preset = presets[index];
                children.Add(new Item(preset.Title, entersFirst && index == 0 ? shortcut : null, () =>
                {
                    WhatsNewHost.Touch(HotKeyActions.StatusScreen);
                    StatusScreenHost.Enter(preset);
                }));
            }

            children.Add(new Item(null, null, static () => { }));
            children.Add(new Item("管理状态…", null, () => runtime?.ShowSettings(welcome: false, "statusScreen")));
            menu.Add(new Item("状态屏", null, static () => { }, Children: children, IsNew: IsNew(HotKeyActions.StatusScreen)));
        }

        // 保持唤醒（插件，PLAN-v20 K1，mac addKeepAwakeMenu）：一项「保持唤醒」带子菜单——开着时项名后写还剩多久、「停止保持唤醒」；
        // 没开时「开始（无限期）」和几档；定时的时段里一行说明；「保持唤醒设置…」。
        if (Features.IsOn(Feature.KeepAwake))
        {
            AddSeparator(menu);
            var shortcut = runtime?.HotKeys.ShortcutFor(HotKeyActions.KeepAwake);
            var children = new List<Item>();
            if (KeepAwakeHost.HasSession)
            {
                children.Add(new Item("停止保持唤醒", shortcut, KeepAwakeHost.End));
            }
            else
            {
                foreach (var (title, minutes) in Core.KeepAwakePlan.Presets)
                {
                    children.Add(new Item(minutes is null ? "开始（无限期）" : title, minutes is null ? shortcut : null,
                        () => KeepAwakeHost.Begin(minutes is { } value ? DateTime.UtcNow.AddMinutes(value) : null, title)));
                }
            }

            if (KeepAwakeHost.InSchedule && !KeepAwakeHost.HasSession)
            {
                children.Add(new Item(null, null, static () => { }));
                children.Add(new Item("按定时保持唤醒中 · " + KeepAwakeHost.Status(), null, () => runtime?.ShowSettings(welcome: false, "keepAwake")));
            }

            children.Add(new Item(null, null, static () => { }));
            children.Add(new Item("保持唤醒设置…", null, () => runtime?.ShowSettings(welcome: false, "keepAwake")));
            var name = KeepAwakeHost.IsActive ? $"保持唤醒（{KeepAwakeHost.Status()}）" : "保持唤醒";
            menu.Add(new Item(name, null, static () => { }, Children: children));
        }

        AddSeparator(menu);
        // 按应用停用快捷键（PLAN-v17 H6）：点托盘时前台已经是任务栏，用最后一个外部应用；资源管理器、我们自己、关掉了的不出
        if (HotKeyBlocker.MenuApp() is { } app)
        {
            menu.Add(new Item(app.Blocked ? $"在「{app.Name}」中恢复快捷键" : $"在「{app.Name}」中停用快捷键", null, () =>
            {
                HotKeyBlocker.Toggle(app.Exe);
                if (app.Blocked)
                {
                    NoticeHost.Show($"「{app.Name}」里恢复了快捷键", string.Empty, NoticeTone.Normal);
                }
                else
                {
                    NoticeHost.Show($"「{app.Name}」里不再响应快捷键", "按键交给它；设置 › 快捷键 里可以改", NoticeTone.Normal);
                }
            }));
        }

        menu.Add(new Item("设置…", null, () => runtime?.ShowSettings(welcome: false), IsNew: Core.WhatsNew.InSettingsOnly(_fresh)));
        menu.Add(new Item("关于 Kitty Tools", null, () => runtime?.ShowSettings(welcome: false, "about")));
        // 下载中这一项是「正在下载 37% · 取消」，点了就取消（第四轮体检 E23）。
        var updateText = AutoUpdater.ProgressMenuText is { } progress
            ? progress + " · 取消"
            : UpdateService.OfferedVersion is { } available
                ? $"更新到 {available}"
                : "检查更新";
        menu.Add(new Item(
            updateText,
            null,
            () =>
            {
                if (AutoUpdater.IsBusy)
                {
                    AutoUpdater.Cancel();
                }
                else if (UpdateService.OfferedVersion is not null)
                {
                    _ = AutoUpdater.StartAsync();
                }
                else
                {
                    _ = UpdateService.CheckAsync(userInitiated: true);
                }
            }));
        menu.Add(new Item("退出 Kitty Tools", null, () => runtime?.Exit(installUpdate: true)));
    }

    private static void Add(
        List<Item> menu, string text, string action, Action run, bool enabled = true, bool capture = false)
        => menu.Add(new Item(text, ShellRuntime.Instance?.HotKeys.ShortcutFor(action), () =>
        {
            WhatsNewHost.Touch(action);
            run();
        }, enabled, Capture: capture, IsNew: action.Length > 0 && IsNew(action)));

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
}
