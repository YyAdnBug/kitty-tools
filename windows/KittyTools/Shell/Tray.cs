// 托盘图标（Shell_NotifyIcon，NOTIFYICON_VERSION_4；悬停提示是系统画的标准提示，靠 NIF_SHOWTIP）。
// Windows 11 默认把新图标收进「^」溢出区；资源管理器重启时靠 TaskbarCreated 重新加。
// 菜单是系统的 Win32 弹出菜单（Shell/TrayMenu.cs，2026-10-27 R66；以前是 WinUI 的 MenuFlyout）。
// v4 下右键会先后收到 WM_RBUTTONUP 和 WM_CONTEXTMENU，只认后者；左键认 NIN_SELECT，键盘认 NIN_KEYSELECT。
// PLAN-v10 §5：左键 / 在图标上按 Enter、空格 → 主界面（HomePanel，贴着任务栏弹出）；右键、菜单键 → 照旧弹菜单（主界面开着就先收起）。
// 左键也能弹菜单（PLAN-v54，mac StatusItem.prefersMenu）：设置里「左键点图标」选了「弹出菜单」，或者主界面一个都没有（不开一块只剩底栏的空面板）。
// 图标的样子（PLAN-v54，mac StatusItem）：默认是单色剪影（Shell/TrayGlyph），任务栏浅的画黑、深的画白，任务栏换了深浅当场重画；
// 设置 › 通用 › 托盘「图标样式」能换成彩色的应用图标。都是运行时画的（MenuBitmaps.TrayIcon），画不出来退回应用图标。
// 角标跟着状态换（Refresh，PLAN-v11 F9，mac X13），右下角同时只露一个：录屏 / 录音中的红点 > 状态屏的靛底举手 > 排着粘贴队列时蓝底白字的剩几条 >
// 暂停记录剪贴板的灰底两竖（暂停只在这次运行里有效，容易忘了自己暂停过）；有新版本时右上角一颗强调色小圆点，挂到更新或跳过为止。
// 悬停提示跟着写：状态一句、「粘贴队列 2 / 5」、「有新版本 x」各一行。
// 在状态屏里（PLAN-v29 Z1，mac 菜单栏的「退出「X」」）：左键、右键点图标都是退出状态屏（设了退出密码先浮出密码框），不弹主界面、不弹菜单；
// 悬停提示写怎么退出。
using System.Runtime.InteropServices;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static unsafe partial class Tray
{
    private const uint TrayIconId = 1;
    public const uint CallbackMessage = 0x8000 + 1; // WM_APP + 1

    // NOTIFYICON_VERSION_4 的回调消息（WM_APP + 1 之外的那几种通知码）。
    private const uint NinSelect = 0x0400;     // 左键单击
    private const uint NinKeySelect = 0x0401;  // 键盘选中
    private const uint NinContextMenu = 0x0403; // 右键（键盘菜单键也是它）
    private const uint WmContextMenu = 0x007B;

    /// <summary>左键弹着菜单时再点一下图标 = 收起：菜单收起后这么久内来的左键不再弹（ms，同 HomePanel 的那一个）。</summary>
    private const long ReopenGuardMs = 300;

    private static HICON _icon;
    private static bool _added;

    /// <summary>图标和悬停提示此刻该是什么样；和上一次一样就不换。Ink 只有单色用得着，Accent 是「有新版本」那颗小圆点的颜色（没有新版本是 null）。</summary>
    private readonly record struct Look(TrayBadge Badge, int Count, bool Color, Windows.UI.Color Ink, Windows.UI.Color? Accent, string Tip);

    private static Look _look;

    private static Look CurrentLook()
    {
        var badge = CurrentBadge();
        var color = SettingsService.Current.StatusItemStyle == "color";
        return new Look(
            badge, badge == TrayBadge.Queue ? PasteQueueHost.Remaining : 0, color, color ? default : TrayGlyph.Ink,
            UpdateService.OfferedVersion is null ? null : Theme.AccentColor, Tip(badge));
    }

    /// <summary>右下角露哪一个：录制优先，状态屏压过粘贴队列和暂停记录（剪贴板功能开着时才算暂停）。</summary>
    private static TrayBadge CurrentBadge()
        => RecordingHost.IsRecording || AudioHost.IsRecording
            ? TrayBadge.Recording
            : StatusScreenHost.Active
                ? TrayBadge.StatusScreen
                : PasteQueueHost.IsActive
                    ? TrayBadge.Queue
                    : ClipboardPaused
                        ? TrayBadge.Paused
                        : TrayBadge.None;

    private static bool ClipboardPaused => ShellRuntime.Instance?.Clipboard?.Paused == true && Features.IsOn(Feature.Clipboard);

    /// <summary>
    /// 悬停提示：状态那一句（没什么可说时是产品名；排着队时角标让给了队列，暂停着的话照样写）；录着 / 在状态屏里又暂停着记录、
    /// 排着粘贴队列、有新版本时各再加一行（mac 悬停提示几样都写）。
    /// </summary>
    private static string Tip(TrayBadge badge)
    {
        var lines = new List<string>
        {
            badge switch
            {
                TrayBadge.Recording => T("{0} · 正在录制", Paths.ProductName),
                TrayBadge.StatusScreen => T("{0} · 在状态屏里：点图标退出", Paths.ProductName),
                _ when ClipboardPaused => T("{0} · 已暂停记录剪贴板", Paths.ProductName),
                _ => Paths.ProductName,
            },
        };
        if (badge is TrayBadge.Recording or TrayBadge.StatusScreen && ClipboardPaused)
        {
            lines.Add(T("已暂停记录剪贴板"));
        }

        if (PasteQueueHost.Position is { } position)
        {
            lines.Add(T("粘贴队列 {0}", position));
        }

        if (UpdateService.OfferedVersion is { } version)
        {
            lines.Add(T("有新版本 {0}", version));
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// 该换样子了就换图标和悬停提示（录制开始 / 停止、暂停 / 恢复记录、粘贴队列换了一条、进出状态屏、有新版本、改了设置、任务栏换了深浅时调；
    /// 没变什么都不做）。
    /// </summary>
    public static void Refresh()
    {
        var look = CurrentLook();
        if (!_added || look == _look)
        {
            return;
        }

        var icon = DrawIcon(look);
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP,
            hIcon = icon,
        };
        SetText(ref data.szTip, look.Tip);
        lock (MotionGate)
        {
            // 正在走的那一段动画是旧样子画的：作废（TrayMotion.cs）
            _motion++;
            if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, in data))
            {
                Log.Warn($"tray.modify-failed {Marshal.GetLastWin32Error()}");
                if (icon != default)
                {
                    PInvoke.DestroyIcon(icon);
                }

                return;
            }

            if (_icon != default)
            {
                PInvoke.DestroyIcon(_icon);
            }

            _icon = icon;
            _look = look;
        }

        if (_working)
        {
            Breathe();
        }

        Log.Info($"tray.look badge={look.Badge} color={look.Color} update={look.Accent is not null}");
    }

    public static bool Add()
    {
        if (_added)
        {
            return true;
        }

        // 自检进程不登记：每个不同路径的 exe 都会在「其他系统托盘图标」里永久多一条（AutomatedRun 文件头）。
        if (AutomatedRun.IsActive)
        {
            Log.Info("tray.skipped automated-run");
            return true;
        }

        _look = CurrentLook();
        _icon = DrawIcon(_look);
        if (_icon == default)
        {
            Log.Error($"tray.icon-failed {Marshal.GetLastWin32Error()}");
        }

        // NIF_SHOWTIP：v4 下系统默认不画标准提示（留给程序自己画弹窗），悬停只剩一个空框；带上它才显示 szTip 里的名字。
        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP |
                     NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP,
            uCallbackMessage = CallbackMessage,
            hIcon = _icon,
        };
        SetText(ref data.szTip, _look.Tip);

        if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, in data))
        {
            Log.Error($"tray.add-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        var version = data;
        version.Anonymous.uVersion = 4; // NOTIFYICON_VERSION_4
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, in version);
        _added = true;
        Log.Info("tray.added");
        if (_working)
        {
            Breathe();
        }

        var identifier = new NOTIFYICONIDENTIFIER
        {
            cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
        };
        if (PInvoke.Shell_NotifyIconGetRect(identifier, out var rect).Succeeded)
        {
            Log.Info($"tray.rect {rect.left},{rect.top},{rect.right},{rect.bottom}");
        }

        return true;
    }

    /// <summary>照 look 画一张；单色 / 角标画不出来（取不到像素、句柄用光）时退回应用图标。</summary>
    private static HICON DrawIcon(Look look)
    {
        var size = IconSize;
        if (look is { Color: true, Badge: TrayBadge.None, Accent: null })
        {
            return AppIcon(size);
        }

        var app = look.Color ? AppIcon(size) : default;
        var drawn = MenuBitmaps.TrayIcon((IntPtr)app.Value, look.Ink, size, look.Badge, look.Count, look.Accent);
        if (drawn == IntPtr.Zero)
        {
            Log.Warn("tray.draw-failed");
            return look.Color ? app : AppIcon(size);
        }

        if (app != default)
        {
            PInvoke.DestroyIcon(app);
        }

        return (HICON)drawn;
    }

    /// <summary>
    /// 按主显示器现在的缩放取托盘该用的那一档，不拿 32 px 的大图标硬缩（PLAN §5.2）。不问 SM_CXSMICON：它是进程起来那一刻的缩放，后来改了不跟着变。
    /// </summary>
    private static int IconSize => Math.Max(16, Core.MonitorLayout.Pixels(16, Displays.AtPoint(0, 0).Scale));

    private static byte[]? PixelsOf(Look look) => PixelsForProbe(IconSize, look.Color, look.Ink, look.Badge, look.Count, look.Accent);

    /// <summary>这一种样子的像素（直通 alpha 的 BGRA；截图自检、图标的动画用）；彩色的底是应用图标，取不出是 null。</summary>
    internal static byte[]? PixelsForProbe(int size, bool color, Windows.UI.Color ink, TrayBadge badge, int count, Windows.UI.Color? update)
    {
        var app = color ? AppIcon(size) : default;
        try
        {
            return MenuBitmaps.TrayPixels((IntPtr)app.Value, ink, size, badge, count, update);
        }
        finally
        {
            if (app != default)
            {
                PInvoke.DestroyIcon(app);
            }
        }
    }

    /// <summary>
    /// 应用图标（exe 的，里面有手调过的 16 px），按 size 取。用 SHDefExtractIcon 按像素尺寸取：应用清单没有引 comctl32 v6，
    /// LoadIconWithScaleDown 在这个进程里找不到入口点（实测 EntryPointNotFoundException），所以不走它。
    /// </summary>
    private static HICON AppIcon(int size)
    {
        if (Environment.ProcessPath is { Length: > 0 } path)
        {
            fixed (char* location = path)
            {
                HICON icon = default;
                if (PInvoke.SHDefExtractIcon(
                        new PCWSTR(location), 0, 0, &icon, null, (uint)(size | (size << 16))).Succeeded &&
                    icon != default)
                {
                    return icon;
                }
            }
        }

        // 取不到（极少数精简系统）：退回 exe 主图标。
        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        return PInvoke.LoadIcon(new HINSTANCE(module.Value), new PCWSTR((char*)32512));
    }

    /// <summary>
    /// 菜单收起后把焦点还给通知区域（NOTIFYICON_VERSION_4 的规矩：图标弹的界面做完了要 NIM_SETFOCUS）。
    /// REVIEW R67：不还的话，用过一次右键菜单以后再点图标常常没反应。
    /// </summary>
    public static void ReturnFocus()
    {
        if (!_added)
        {
            return;
        }

        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
        };
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETFOCUS, in data);
    }

    /// <summary>
    /// 收到 TaskbarCreated 时重新登记。资源管理器重启过的，图标已经没了；Win10 起主显示器的缩放变了也广播它，那时旧图标还在，不先删掉就加不进去，
    /// 之后图标不再变、退出了还留着。
    /// </summary>
    public static void ReAdd()
    {
        Remove();
        Add();
    }

    public static void Remove()
    {
        lock (MotionGate)
        {
            // 动画还在走的话到这儿为止：图标没了，后台那一头别再碰 _icon
            _motion++;
        }

        if (_added)
        {
            var data = new NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(NOTIFYICONDATAW),
                hWnd = HiddenWindow.Hwnd,
                uID = TrayIconId,
            };
            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, in data);
            _added = false;
        }

        if (_icon != default)
        {
            PInvoke.DestroyIcon(_icon);
            _icon = default;
        }
    }

    public static void OnCallback(uint message, WPARAM wParam, LPARAM lParam)
    {
        // v4：lParam 低字是鼠标消息，wParam 是图标中心 / 鼠标位置。
        var mouseMessage = (uint)(lParam.Value & 0xFFFF);
        // 在状态屏里：点图标（左键、右键、键盘选中）就是退出，不弹主界面、不弹菜单（完整菜单里的截图这些在键盘被拦着时用不了）
        if (StatusScreenHost.Active && mouseMessage is WmContextMenu or NinContextMenu or NinSelect or NinKeySelect)
        {
            StatusScreenHost.RequestExit();
            return;
        }

        switch (mouseMessage)
        {
            // 只认 WM_CONTEXTMENU：右键在 v4 下先来一个 WM_RBUTTONUP，两个都弹菜单会弹两次或重入。
            case WmContextMenu:
            case NinContextMenu:
            {
                // v4 的 wParam 是这次弹菜单的位置（鼠标处；键盘选中时是图标处），屏幕物理坐标。照微软
                // NotificationIcon 示例在这一点弹；以前一律取鼠标位置，键盘选中时菜单跑到鼠标那儿去了。
                var x = (short)(wParam.Value & 0xFFFF);
                var y = (short)((wParam.Value >> 16) & 0xFFFF);
                HomePanel.Hide(restoreForeground: false);
                TrayMenu.Show(x, y);
                break;
            }

            // 左键 / 键盘选中：v4 发 NIN_SELECT 和 NIN_KEYSELECT，不再发 WM_LBUTTONUP。
            case NinSelect:
            case NinKeySelect:
            {
                var x = (short)(wParam.Value & 0xFFFF);
                var y = (short)((wParam.Value >> 16) & 0xFFFF);
                var keyboard = mouseMessage == NinKeySelect;
                if (SettingsService.Current.HomeOnLeftClick && !HomeTiles.IsEmpty)
                {
                    HomePanel.ShowFromTray(x, y, keyboard);
                }
                else if (keyboard || Environment.TickCount64 - TrayMenu.ClosedAt >= ReopenGuardMs)
                {
                    HomePanel.Hide(restoreForeground: false);
                    TrayMenu.Show(x, y);
                }

                break;
            }
        }
    }

    public static void ShowMenu() => TrayMenu.Show();

    /// <summary>托盘图标在屏幕上的矩形（物理像素）；图标收在「^」溢出区里、溢出区没展开时系统给的是溢出区按钮那一块，拿不到返回 false。</summary>
    public static bool TryGetIconRect(out int left, out int top, out int right, out int bottom)
    {
        left = top = right = bottom = 0;
        if (!_added)
        {
            return false;
        }

        var identifier = new NOTIFYICONIDENTIFIER
        {
            cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
        };
        if (PInvoke.Shell_NotifyIconGetRect(identifier, out var rect).Failed || rect.right <= rect.left)
        {
            return false;
        }

        (left, top, right, bottom) = (rect.left, rect.top, rect.right, rect.bottom);
        return true;
    }

    private static void SetText(ref Windows.Win32.__char_128 buffer, string text)
    {
        var length = Math.Min(text.Length, 127);
        for (var i = 0; i < length; i++)
        {
            buffer[i] = text[i];
        }
        buffer[length] = '\0';
    }
}
