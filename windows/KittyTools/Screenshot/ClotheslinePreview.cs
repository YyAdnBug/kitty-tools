// 晾衣绳上按空格看大图（PLAN-v42 R217，照 mac Clothesline 第 3 批的 Quick Look 大卡）：指针停在一张卡上按空格，在卡片下面那块工作区正中
// 出一扇不抢前台的大图（WS_EX_NOACTIVATE，同剪贴板的放大预览），截图是成品（原图 + 标注），GIF 会动，录屏、录音用系统的播放器放
// （MediaPlayerElement，带播放条；块 4 复查 C4，mac 是 Quick Look 能播）。
// 再按空格 / Esc 收起、点它外面收起（低级鼠标钩子只在开着时挂，只看按下的位置，块 4 复查 A19：原来每 100 ms 查一次鼠标键的「按过」位，
// 快点一下会漏）；指针在大图上也算还在晾衣绳上（Clothesline.Tick）；绳子收起、正在看的那张被取下时跟着收。
// 收起就把窗口关掉（mac TransientPanel 收起放掉），不进截图 / 录屏（同卡片）。
// 和 mac 不一样（MAC-DIFF）：摆在卡片下面那一块（不压卡片），mac 是可见区正中、摆在绳子面板下面。
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Media.Core;

namespace KittyTools;

internal static unsafe partial class ClotheslinePreview
{
    private const int WhMouseLowLevel = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMButtonDown = 0x0207;

    private static Window? _window;
    private static MediaPlayerElement? _player;
    private static string? _showing;
    private static IntPtr _hook;
    private static DispatcherQueue? _queue;

    public static bool IsShowing => _showing is not null;

    /// <summary>有没有能看的：截图、长截图看成品，GIF 看它自己，录屏、录音放文件本身。</summary>
    public static bool CanShow(ShotItem item) => item.Kind switch
    {
        ShotKind.Gif or ShotKind.Video or ShotKind.Audio => item.FilePath is { Length: > 0 } path && File.Exists(path),
        _ => File.Exists(ShotHistory.ComposedPath(item.Id)) || File.Exists(ShotHistory.ImagePath(item.Id)),
    };

    /// <summary>从这张卡长出大图：摆在 cardsBottom（物理像素）下面那块工作区的正中，按原图大小、放不下等比缩到八成（ClotheslineLayout.PreviewFrame）。</summary>
    public static void Show(ShotItem item, Displays.Display display, int cardsBottom)
    {
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var top = Math.Min(cardsBottom + (int)Math.Round(8 * scale), display.Work.Bottom - 1);
        var visible = new RectD(
            display.Work.Left / scale, top / scale, display.Work.Width / scale, (display.Work.Bottom - top) / scale);
        // 一律按大图所在那块屏的倍率（mac 同；原图在 150% 屏上截的，在这块屏上也按这块屏的倍率换成 DIP）；录音没有尺寸，是最小的那一块
        var frame = ClotheslineLayout.PreviewFrame(item.PixelWidth, item.PixelHeight, scale, visible);
        var fresh = _window is null;
        var window = _window ?? Create();
        var root = (Grid)window.Content;
        StopPlayer();
        root.Children.Clear();
        if (item.Kind is ShotKind.Video or ShotKind.Audio)
        {
            _player = new MediaPlayerElement
            {
                Source = MediaSource.CreateFromUri(new Uri(item.FilePath!)),
                AutoPlay = true,
                AreTransportControlsEnabled = true,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(6),
            };
            root.Children.Add(_player);
        }
        else
        {
            var source = item.Kind == ShotKind.Gif
                ? item.FilePath!
                : File.Exists(ShotHistory.ComposedPath(item.Id)) ? ShotHistory.ComposedPath(item.Id) : ShotHistory.ImagePath(item.Id);
            // 四边留 6（mac 的大卡）
            root.Children.Add(new Image
            {
                Stretch = Stretch.Uniform,
                Margin = new Thickness(6),
                Source = new BitmapImage
                {
                    DecodePixelType = DecodePixelType.Logical,
                    DecodePixelWidth = (int)Math.Ceiling(frame.Width),
                    CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                    UriSource = new Uri(source),
                },
            });
        }

        window.AppWindow.MoveAndResize(new RectInt32(
            (int)Math.Round(frame.X * scale), (int)Math.Round(frame.Y * scale),
            (int)Math.Round(frame.Width * scale), (int)Math.Round(frame.Height * scale)));
        if (_showing is null || fresh)
        {
            window.AppWindow.Show(activateWindow: false);
            Motion.Entrance(root, MotionCurve.Glide, rise: -8);
        }

        _showing = item.Id;
        InstallHook();
        // 日志可记 StorageName：图片、视频、GIF 这几种
        Log.Info($"clothesline.preview kind={ShotHistoryRules.StorageName(item.Kind)}");
    }

    /// <summary>收起（窗口关掉、放掉）；本来就没开着交回 false（调用方这时把键交给别的动作）。</summary>
    public static bool Close()
    {
        if (_showing is null)
        {
            return false;
        }

        _showing = null;
        UninstallHook();
        StopPlayer();
        var window = _window;
        _window = null;
        try
        {
            window?.Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }

        return true;
    }

    /// <summary>正在看的那张被取下了：跟着收。</summary>
    public static void CloseIfShowing(string id)
    {
        if (_showing == id)
        {
            Close();
        }
    }

    /// <summary>屏幕上这一点（物理像素）在不在大图上。</summary>
    public static bool Contains(int x, int y)
    {
        if (_showing is null || _window is null)
        {
            return false;
        }

        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        return x >= position.X && x < position.X + size.Width && y >= position.Y && y < position.Y + size.Height;
    }

    private static void StopPlayer()
    {
        if (_player is null)
        {
            return;
        }

        try
        {
            _player.MediaPlayer?.Pause();
            _player.Source = null;
        }
        catch
        {
            // 播放器已经没了
        }

        _player = null;
    }

    private static Window Create()
    {
        var root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
        };
        var window = new Window { Content = root, Title = T("{0} 晾衣绳", Paths.ProductName) };
        MemoryProbe.Watch(window);
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        // WS_EX_NOACTIVATE：点它不抢前台（键还在晾衣绳临时挂着的那几个热键上）
        SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x08000000);
        // 不进截图、录屏（同卡片；截图自检用 KITTY_HUD_CAPTURE=1 放开）
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") != "1")
        {
            SetWindowDisplayAffinity(handle, 0x11);
        }

        WindowRelease.OnClosed(window, () =>
        {
            if (_window == window)
            {
                _window = null;
                _showing = null;
                UninstallHook();
                StopPlayer();
            }
        });
        _window = window;
        return window;
    }

    // ---- 点外面就收（开着时才挂的低级鼠标钩子；回调里只记坐标，收起丢回界面线程）

    private static void InstallHook()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        _queue = DispatcherQueue.GetForCurrentThread();
        _hook = SetWindowsHookExW(WhMouseLowLevel, &MouseProc, IntPtr.Zero, 0);
        if (_hook == IntPtr.Zero)
        {
            Log.Warn($"clothesline.preview-hook-failed {Marshal.GetLastWin32Error()}");
        }
    }

    private static void UninstallHook()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && (int)wParam is WmLButtonDown or WmRButtonDown or WmMButtonDown && _queue is { } queue)
        {
            // MSLLHOOKSTRUCT 开头就是 POINT
            var x = *(int*)lParam;
            var y = *((int*)lParam + 1);
            queue.TryEnqueue(() =>
            {
                if (_showing is not null && !Contains(x, y))
                {
                    Close();
                }
            });
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
}
