# 假装 CAD 复制图元（issue #68，REVIEW R120）：不用装 CAD，复现「在 CAD 里复制的图元被剪贴板工具读成了图片」那条路。
#
# 一轮「复制」照 CAD 这类程序的样子分两步写剪贴板，图是延迟渲染的（先放占位，有人要才现画）：
#   第 1 步  打开剪贴板、清空，放一个 CF_DIB 占位（-TextToo 时再放一个 CF_UNICODETEXT 占位），关上
#            → 开着剪贴板监听的程序（Kitty、系统的剪贴板历史……）收到 WM_CLIPBOARDUPDATE
#   忙 -BusyMs 毫秒，不处理消息（CAD 在写那份临时图纸）
#   第 2 步  再打开剪贴板，放「图元」那一份私有格式 KittyFakeCad.r25（内容是一个临时 dwg 的路径），关上
#   照常处理消息 -IdleMs 毫秒：谁要图 / 文字就现画一份，记下是第几毫秒被要的
# 每轮看三样：第 2 步开没开成剪贴板（没开成时是谁占着）、图元那份在不在（不在 = 在 CAD 里粘贴出来是图片）、被要了什么。
# 跑完把剪贴板清空，不留占位。开着 Kitty 剪贴板功能跑的话历史里会多几张 4×4 的粉色小图，用 Debug 版（.Dev 数据）跑、跑完删掉。
#
# 用法（Windows，仓库根目录）：
#   pwsh windows/tools/fake-cad-clipboard.ps1
#   pwsh windows/tools/fake-cad-clipboard.ps1 -Rounds 10 -BusyMs 600 -TextToo
# 退出码 0 = 每一轮第 2 步都写成了、图元那份都在。
param(
    [int]$Rounds = 5,
    [int]$BusyMs = 300,
    [int]$IdleMs = 1500,
    [switch]$TextToo
)

$ErrorActionPreference = "Stop"

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public static class KittyFakeCad
{
    const uint WM_RENDERFORMAT = 0x0305;
    const uint WM_RENDERALLFORMATS = 0x0306;
    const uint CF_DIB = 8;
    const uint CF_UNICODETEXT = 13;

    delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS
    {
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int x;
        public int y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassW(ref WNDCLASS wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool PeekMessageW(out MSG msg, IntPtr hwnd, uint min, uint max, uint remove);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormatW(string name);
    [DllImport("user32.dll")] static extern IntPtr GetOpenClipboardWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr handle);

    static readonly WndProc Proc = OnMessage; // 拿住委托，别被回收
    static readonly Stopwatch Clock = new Stopwatch();
    static readonly List<string> Requests = new List<string>();
    static IntPtr _window;
    static uint _private;

    public static bool LastOk;

    public static void Start()
    {
        _private = RegisterClipboardFormatW("KittyFakeCad.r25");
        var wc = new WNDCLASS();
        wc.lpfnWndProc = Proc;
        wc.hInstance = GetModuleHandleW(null);
        wc.lpszClassName = "KittyFakeCad";
        RegisterClassW(ref wc);
        _window = CreateWindowExW(0, "KittyFakeCad", "KittyFakeCad", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        if (_window == IntPtr.Zero)
        {
            throw new InvalidOperationException("建不了窗口：" + Marshal.GetLastWin32Error());
        }
    }

    public static string Round(int busyMs, int idleMs, bool textToo)
    {
        LastOk = false;
        Requests.Clear();
        if (!Open(20))
        {
            return "第 1 步就打不开剪贴板（占着的是 " + Holder() + "），算没过";
        }

        EmptyClipboard();
        SetClipboardData(CF_DIB, IntPtr.Zero);
        if (textToo)
        {
            SetClipboardData(CF_UNICODETEXT, IntPtr.Zero);
        }

        CloseClipboard();
        Clock.Restart();

        Thread.Sleep(busyMs); // 忙着，不处理消息

        string step2;
        if (Open(3))
        {
            SetClipboardData(_private, Global(Encoding.Unicode.GetBytes(@"C:\Temp\A$C0000.DWG" + "\0")));
            CloseClipboard();
            step2 = "成功";
        }
        else
        {
            step2 = "失败（占着的是 " + Holder() + "）";
        }

        Pump(idleMs);
        var kept = IsClipboardFormatAvailable(_private);
        LastOk = step2 == "成功" && kept;
        return "第 2 步打开剪贴板" + step2 + " | 图元那份" + (kept ? "在" : "不在（在 CAD 里粘贴出来是图片）") +
               " | 被要：" + (Requests.Count == 0 ? "没有" : string.Join("、", Requests.ToArray()));
    }

    public static void Stop()
    {
        if (Open(20))
        {
            EmptyClipboard();
            CloseClipboard();
        }

        DestroyWindow(_window);
    }

    static void Pump(int ms)
    {
        var until = Clock.ElapsedMilliseconds + ms;
        while (Clock.ElapsedMilliseconds < until)
        {
            MSG msg;
            while (PeekMessageW(out msg, IntPtr.Zero, 0, 0, 1 /* PM_REMOVE */))
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }

            Thread.Sleep(5);
        }
    }

    static IntPtr OnMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_RENDERFORMAT)
        {
            var format = (uint)wParam.ToInt64();
            if (format == CF_DIB)
            {
                SetClipboardData(CF_DIB, Global(TinyDib()));
                Requests.Add("图（第 " + Clock.ElapsedMilliseconds + " ms）");
            }
            else if (format == CF_UNICODETEXT)
            {
                SetClipboardData(CF_UNICODETEXT, Global(Encoding.Unicode.GetBytes("fake cad\0")));
                Requests.Add("文字（第 " + Clock.ElapsedMilliseconds + " ms）");
            }

            return IntPtr.Zero;
        }

        if (msg == WM_RENDERALLFORMATS)
        {
            // 窗口要没了还是拥有者：清掉，不留占位
            if (OpenClipboard(hwnd))
            {
                EmptyClipboard();
                CloseClipboard();
            }

            return IntPtr.Zero;
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    static bool Open(int tries)
    {
        for (var i = 0; i < tries; i++)
        {
            if (OpenClipboard(_window))
            {
                return true;
            }

            Thread.Sleep(20); // 一个普通程序的重试：不处理消息
        }

        return false;
    }

    static string Holder()
    {
        var window = GetOpenClipboardWindow();
        if (window == IntPtr.Zero)
        {
            return "没有窗口的程序";
        }

        uint pid;
        GetWindowThreadProcessId(window, out pid);
        try
        {
            return Process.GetProcessById((int)pid).ProcessName + "，pid " + pid;
        }
        catch (ArgumentException)
        {
            return "pid " + pid;
        }
    }

    static byte[] TinyDib()
    {
        var bytes = new byte[40 + 4 * 4 * 4];
        BitConverter.GetBytes(40).CopyTo(bytes, 0);        // biSize
        BitConverter.GetBytes(4).CopyTo(bytes, 4);         // biWidth
        BitConverter.GetBytes(4).CopyTo(bytes, 8);         // biHeight
        BitConverter.GetBytes((short)1).CopyTo(bytes, 12); // biPlanes
        BitConverter.GetBytes((short)32).CopyTo(bytes, 14); // biBitCount
        BitConverter.GetBytes(64).CopyTo(bytes, 20);       // biSizeImage
        for (var i = 40; i < bytes.Length; i += 4)
        {
            bytes[i] = 0xB4;
            bytes[i + 1] = 0x69;
            bytes[i + 2] = 0xFF;
            bytes[i + 3] = 0xFF;
        }

        return bytes;
    }

    static IntPtr Global(byte[] bytes)
    {
        var handle = GlobalAlloc(2 /* GMEM_MOVEABLE */, (UIntPtr)bytes.Length);
        var pointer = GlobalLock(handle);
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        GlobalUnlock(handle);
        return handle;
    }
}
'@

[KittyFakeCad]::Start()
$failed = 0
try {
    for ($i = 1; $i -le $Rounds; $i++) {
        $line = [KittyFakeCad]::Round($BusyMs, $IdleMs, $TextToo.IsPresent)
        if (-not [KittyFakeCad]::LastOk) { $failed++ }
        Write-Output "第 $i 轮：$line"
    }
}
finally {
    [KittyFakeCad]::Stop()
}

Write-Output ("{0} 轮里 {1} 轮图元那份丢了" -f $Rounds, $failed)
exit ([int]($failed -gt 0))
