// 慢启动的程序抢走面板键盘时拿回来（PLAN-v41 复查 C3，照 mac Shell/LaunchSteal.swift f5e21770；判据在 Core LaunchStealRules，单测 LaunchStealTests）。
// 点开一个启动慢的程序、它还没起来就呼出面板：它第一扇窗口出来时要是把前台拿走了（Windows 的前台锁多数时候挡得住，挡不住的时候），
// 这一下不算数：前台先还给呼出前的那个程序（慢程序开在它后面，粘贴照旧落回它），再把面板拿回来、焦点回输入框。
// 一次呼出一份：面板呼出时建（记呼出时刻、那一刻哪些进程有看得见的顶层窗口），收起时 End；开着时再按快捷键拿回键盘调 Summoned。
// 面板失去激活时调 Steals（这时前台已经是抢走它的那扇窗口）。不是这一下的照旧收起，不多等（mac 等 50 ms 是等通知到齐，这里前台、
// 进程起的时刻、鼠标键当场都读得到）。
// 听键盘借 ModifierTapListener.RawKey（Raw Input，只听不拦，只有真键盘的；只在有面板开着时订）：每次真按键记 HidKey，
// 落进本程序（前台是自己、没按着 Win / Alt）的另记 OwnKey——别的程序的快捷键、Win 组合键算别处。
// 用到的：剪贴板、启动器（OverlayWindow）、输入翻译（TranslateWindow）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed unsafe partial class LaunchSteal
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint DwmwaCloaked = 14;

    private static long _hidKey = long.MinValue / 2;
    private static long _ownKey = long.MinValue / 2;
    private static bool _win;
    private static bool _alt;
    private static int _listeners;
    private static HashSet<uint>? _collecting;

    private readonly HashSet<uint> _hadWindow;
    private readonly Dictionary<uint, int> _taken = new();
    private long _summonedAt;
    private bool _ended;

    public LaunchSteal()
    {
        _hadWindow = WindowOwners();
        if (_listeners++ == 0)
        {
            ModifierTapListener.RawKey += OnRawKey;
        }

        Summoned();
    }

    /// <summary>呼出那一下（快捷键、托盘）算自己的按键；已经开着、再按快捷键把键盘拿回来时也调。</summary>
    public void Summoned()
    {
        var now = Environment.TickCount64;
        _summonedAt = now;
        _ownKey = Math.Max(_ownKey, now);
    }

    /// <summary>面板收起（放手前调；调几次都行）。</summary>
    public void End()
    {
        if (_ended)
        {
            return;
        }

        _ended = true;
        if (--_listeners == 0)
        {
            ModifierTapListener.RawKey -= OnRawKey;
        }
    }

    /// <summary>
    /// 面板丢了前台：foreground 是抢走它的那扇窗口，clickAtLoss 是丢的那一刻鼠标键按没按着（Deactivated 时读的）。
    /// 是慢程序启动时那一下就记一次、返回 true（调用方拿回来）。
    /// </summary>
    public bool Steals(HWND foreground, bool clickAtLoss)
    {
        if (_ended || foreground == default)
        {
            return false;
        }

        GetWindowThreadProcessId((IntPtr)foreground.Value, out var pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId || CreatedAt(pid) is not { } created)
        {
            return false;
        }

        var taken = _taken.GetValueOrDefault(pid);
        var signals = new LaunchStealSignals(
            _summonedAt, Environment.TickCount64, created, _hadWindow.Contains(pid), _hidKey, _ownKey, clickAtLoss, taken);
        if (!LaunchStealRules.Steals(signals))
        {
            return false;
        }

        _taken[pid] = taken + 1;
        Log.Info($"panel.launch-steal taken={taken + 1}");
        return true;
    }

    /// <summary>鼠标左 / 右 / 中键此刻按没按着（点了别处时前台是按下那一下换的，丢前台时键还没松）。</summary>
    public static bool MouseButtonDown()
        => PInvoke.GetAsyncKeyState(0x01) < 0 || PInvoke.GetAsyncKeyState(0x02) < 0 || PInvoke.GetAsyncKeyState(0x04) < 0;

    /// <summary>主键（平常是左键）在 GetAsyncKeyState 里是哪一颗：它看的是物理上的左右，系统里对调过左右键的鼠标主键是右边那颗。</summary>
    public static int PrimaryButton
        => PInvoke.GetSystemMetrics(Windows.Win32.UI.WindowsAndMessaging.SYSTEM_METRICS_INDEX.SM_SWAPBUTTON) != 0 ? 0x02 : 0x01;

    private static void OnRawKey(uint key, bool up)
    {
        if (key is 0x5B or 0x5C)
        {
            _win = !up;
        }
        else if (key is 0x12 or 0xA4 or 0xA5)
        {
            _alt = !up;
        }

        if (up)
        {
            return;
        }

        var now = Environment.TickCount64;
        _hidKey = now;
        if (!_win && !_alt && Foreground.IsOurs(PInvoke.GetForegroundWindow()))
        {
            _ownKey = now;
        }
    }

    /// <summary>进程是什么时候起的（换成 Environment.TickCount64 的钟）；打不开（受保护的进程）null，当不是。</summary>
    private static long? CreatedAt(uint pid)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, 0, pid);
        if (process == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            if (GetProcessTimes(process, out var creation, out _, out _, out _) == 0)
            {
                return null;
            }

            var ago = (long)(DateTime.UtcNow - DateTime.FromFileTimeUtc(creation)).TotalMilliseconds;
            return Environment.TickCount64 - ago;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    /// <summary>此刻有看得见（没被隐藏）的顶层窗口的进程：几百扇窗口、一次不到 1 ms，只在呼出时做一次。</summary>
    private static HashSet<uint> WindowOwners()
    {
        var owners = new HashSet<uint>();
        _collecting = owners;
        EnumWindows((IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&Collect, IntPtr.Zero);
        _collecting = null;
        return owners;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static int Collect(IntPtr hwnd, IntPtr data)
    {
        try
        {
            if (_collecting is null || IsWindowVisible(hwnd) == 0 ||
                (DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0))
            {
                return 1;
            }

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid != 0)
            {
                _collecting.Add(pid);
            }
        }
        catch
        {
            // 枚举回调里不能抛。
        }

        return 1;
    }

    [LibraryImport("user32.dll")]
    private static partial int EnumWindows(IntPtr callback, IntPtr data);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(IntPtr hwnd, uint attribute, out int value, int size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, int inherit, uint pid);

    [LibraryImport("kernel32.dll")]
    private static partial int GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(IntPtr handle);
}
