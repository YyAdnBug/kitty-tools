// 晾衣绳上按空格看大图（PLAN-v42 R217，照 mac Clothesline 第 3 批的 Quick Look 大卡）：指针停在一张卡上按空格，从那张卡长出来
// （mac OverlayPanel.zoom：spring 0.42 / 0.12）、摆到绳子那一整排下面的工作区正中，再按空格 / Esc 缩回那张卡（unzoom：0.24 s 缓入缓出）。
// 是一扇不抢前台的大图（WS_EX_NOACTIVATE，同剪贴板的放大预览），截图是成品（原图 + 标注），GIF 会动，录屏、录音用系统的播放器放
// （MediaPlayerElement，带播放条；块 4 复查 C4，mac 是 Quick Look 能播）。
// 再按空格 / Esc 收起、点它外面收起（低级鼠标钩子只在开着时挂，只看按下的位置，块 4 复查 A19：原来每 100 ms 查一次鼠标键的「按过」位，
// 快点一下会漏）；指针在大图上也算还在晾衣绳上（Clothesline.Tick）；绳子收起、正在看的那张被取下时跟着收。
// 收起就把窗口关掉（mac TransientPanel 收起放掉），不进截图 / 录屏（同卡片）。图先解好再出来，解的时候再按一下、收起都作废它（mac previewLoading）。
// 和 mac 不一样（MAC-DIFF）：长出来、缩回去时不淡（窗口整体变透明要分层窗口，分层窗口再设「不进录屏」在用户的机器上整个看不见）；
// 起点就是那张卡、画的是同一张图，看着是卡片自己长大。
using System.Diagnostics;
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
using Windows.Storage.Streams;

namespace KittyTools;

internal static partial class ClotheslinePreview
{
    private const int WhMouseLowLevel = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMButtonDown = 0x0207;

    /// <summary>长出来的那根弹簧（mac Style.Curve.islandGrow）、缩回去多久（mac Style.Beat.unzoom）。</summary>
    private static readonly SpringSpec Grow = new(0.42, 0.12);
    private const double UnzoomSeconds = 0.24;

    /// <summary>长出来时逐帧摆窗口（从卡片的框到大图的框，物理像素）。</summary>
    private static readonly FrameSpring Frames = new(progress => MoveTo(_window, PinFrame.Lerp(_from, _to, progress), grows: true));
    private static RectD _from;
    private static RectD _to;

    /// <summary>第几次叫出来 / 收起：图还在解的那次对不上号就作废。</summary>
    private static int _generation;
    private static bool _loading;
    private static Window? _window;
    private static MediaPlayerElement? _player;
    private static string? _showing;
    private static IntPtr _hook;
    private static DispatcherQueue? _queue;

    public static bool IsShowing => _showing is not null;

    /// <summary>有没有能看的：截图、长截图看成品，GIF 看它自己，录屏、录音放文件本身。</summary>
    public static Task<bool> CanShowAsync(ShotItem item) => item.Kind switch
    {
        ShotKind.Gif or ShotKind.Video or ShotKind.Audio => ShotHistory.FileExistsAsync(item),
        _ => Task.FromResult(File.Exists(ShotHistory.ComposedPath(item.Id)) || File.Exists(ShotHistory.ImagePath(item.Id))),
    };

    /// <summary>
    /// 从这张卡长出大图：摆在 top（物理像素，绳子那一整排的下沿）下面那块工作区的正中，按原图大小、放不下等比缩到八成（ClotheslineLayout.PreviewFrame）。
    /// 已经开着别的一张时直接换过去（mac zoom：露着就不再长一次）。
    /// </summary>
    public static async void Show(ShotItem item, Displays.Display display, int top)
    {
        var generation = ++_generation;
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        top = Math.Min(top, display.Work.Bottom - 1);
        var visible = new RectD(
            display.Work.Left / scale, top / scale, display.Work.Width / scale, (display.Work.Bottom - top) / scale);
        // 一律按大图所在那块屏的倍率（mac 同；原图在 150% 屏上截的，在这块屏上也按这块屏的倍率换成 DIP）；录音没有尺寸，是最小的那一块
        var frame = ClotheslineLayout.PreviewFrame(item.PixelWidth, item.PixelHeight, scale, visible);
        _loading = true;
        var picture = item.Kind is ShotKind.Video or ShotKind.Audio ? null : await PictureAsync(item, frame.Width);
        if (generation != _generation)
        {
            // 解图的时候又按了一下、绳子收了、这张取下了
            return;
        }

        _loading = false;
        try
        {
            Present(item, picture, new RectD(frame.X * scale, frame.Y * scale, frame.Width * scale, frame.Height * scale));
        }
        catch (Exception ex)
        {
            Log.Error("clothesline.preview-failed", ex);
            Close();
        }
    }

    private static void Present(ShotItem item, BitmapImage? picture, RectD target)
    {
        var fresh = _showing is null;
        var window = _window ?? Create();
        var root = (Grid)window.Content;
        StopPlayer();
        root.Children.Clear();
        if (picture is null)
        {
            _player = new MediaPlayerElement
            {
                Source = MediaSource.CreateFromUri(new Uri(item.FilePath!)),
                AutoPlay = true,
                AreTransportControlsEnabled = true,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(6),
            };
            if (File.Exists(ShotHistory.ThumbnailPath(item.Id)))
            {
                // 第一帧出来之前先是卡片上那张封面
                _player.PosterSource = new BitmapImage(new Uri(ShotHistory.ThumbnailPath(item.Id)));
            }

            root.Children.Add(_player);
        }
        else
        {
            // 四边留 6（mac 的大卡）
            root.Children.Add(new Image { Stretch = Stretch.Uniform, Margin = new Thickness(6), Source = picture });
        }

        _showing = item.Id;
        _to = target;
        if (fresh && !Motion.Reduced && Clothesline.FrameOf(item.Id) is { } card)
        {
            _from = card;
            MoveTo(window, card);
            WindowReveal.WhenDrawn(window, () => window.AppWindow.Show(activateWindow: false), () =>
            {
                if (_window == window)
                {
                    var lead = WindowStage.Hold(window, target.Width * 1.05, target.Height * 1.05);
                    Frames.Start(0, 1, Grow, lead);
                }
            });
        }
        else
        {
            Frames.Stop();
            MoveTo(window, target);
            if (fresh)
            {
                WindowReveal.WhenDrawn(window, () => window.AppWindow.Show(activateWindow: false));
            }
        }

        InstallHook();
        // 日志可记 StorageName：图片、视频、GIF 这几种
        Log.Info($"clothesline.preview kind={ShotHistoryRules.StorageName(item.Kind)}");
    }

    /// <summary>
    /// 要看的那张图：静止的先整张解好（一出来就有图），会动的 GIF 交给控件边放边解（先解好的话流关了就不动了）。
    /// </summary>
    private static async Task<BitmapImage> PictureAsync(ShotItem item, double width)
    {
        var picture = new BitmapImage
        {
            DecodePixelType = DecodePixelType.Logical,
            DecodePixelWidth = (int)Math.Ceiling(width),
            CreateOptions = BitmapCreateOptions.IgnoreImageCache,
        };
        if (item.Kind == ShotKind.Gif)
        {
            picture.UriSource = new Uri(item.FilePath!);
            return picture;
        }

        var path = File.Exists(ShotHistory.ComposedPath(item.Id)) ? ShotHistory.ComposedPath(item.Id) : ShotHistory.ImagePath(item.Id);
        try
        {
            using var stream = await FileRandomAccessStream.OpenAsync(path, Windows.Storage.FileAccessMode.Read);
            await picture.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.preview-decode-failed {ex.GetType().Name}");
        }

        return picture;
    }

    /// <summary>
    /// 收起（窗口关掉、放掉）；本来就没开着、也没在备着的交回 false（调用方这时把键交给别的动作）。
    /// animated：按空格、Esc 收的缩回那张卡再关（mac unzoom）；点外面、绳子收了、那张取下了当场关（mac 同）。
    /// </summary>
    public static bool Close(bool animated = false)
    {
        var active = _showing is not null || _loading;
        _generation++;
        _loading = false;
        if (!active)
        {
            return false;
        }

        var card = _showing is { } id && animated && !Motion.Reduced ? Clothesline.FrameOf(id) : null;
        _showing = null;
        Frames.Stop();
        UninstallHook();
        StopPlayer();
        var window = _window;
        _window = null;
        if (window is null)
        {
            return true;
        }

        if (card is { } back)
        {
            Shrink(window, back);
        }
        else
        {
            CloseWindow(window);
        }

        return true;
    }

    /// <summary>缩回那张卡，到了再关（缓入缓出，CAMediaTimingFunction easeInEaseOut）。</summary>
    private static void Shrink(Window window, RectD card)
    {
        var from = new RectD(
            window.AppWindow.Position.X, window.AppWindow.Position.Y, window.AppWindow.Size.Width, window.AppWindow.Size.Height);
        var started = Stopwatch.GetTimestamp();
        void Step(object? sender, object args)
        {
            var t = Stopwatch.GetElapsedTime(started).TotalSeconds / UnzoomSeconds;
            if (t < 1 && MoveTo(window, PinFrame.Lerp(from, card, ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, t))))
            {
                return;
            }

            CompositionTarget.Rendering -= Step;
            CloseWindow(window);
        }

        CompositionTarget.Rendering += Step;
    }

    /// <summary>
    /// 摆窗口（物理像素）；窗口已经关了交回 false。grows：放大那一路让图先按新大小排好、窗口晚一帧跟过去（WindowStage），
    /// 不然右边、下边每帧露一条底色。
    /// </summary>
    private static bool MoveTo(Window? window, RectD frame, bool grows = false)
    {
        var rect = new RectInt32(
            (int)Math.Round(frame.X), (int)Math.Round(frame.Y), (int)Math.Round(frame.Width), (int)Math.Round(frame.Height));
        try
        {
            if (window is null)
            {
                return false;
            }

            if (grows)
            {
                WindowStage.Place(window, rect);
            }
            else
            {
                window.AppWindow.MoveAndResize(rect);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.preview-move-failed {ex.GetType().Name}");
            return false;
        }
    }

    private static void CloseWindow(Window window)
    {
        try
        {
            WindowReveal.HideNow(window);
            window.Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }
    }

    /// <summary>正在看的那张被取下了：跟着收。</summary>
    public static void CloseIfShowing(string id)
    {
        // 还在备着的也作废：不知道备的是不是这张，取下的时候一律不出（mac 出来之前看这张还在不在）
        if (_showing == id || _loading)
        {
            Close();
        }
    }

    /// <summary>屏幕上这一点（物理像素）在不在大图上（slack：四边再放宽几像素）。</summary>
    public static bool Contains(int x, int y, int slack = 0)
    {
        if (_showing is null || _window is null)
        {
            return false;
        }

        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        return x >= position.X - slack && x < position.X + size.Width + slack &&
               y >= position.Y - slack && y < position.Y + size.Height + slack;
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
        // 没有系统边框、去掉非客户区、放开最小宽（同 ClotheslineCard）：起点是一张最窄 64 的卡，带边框的窗口缩不到那么小
        presenter.SetBorderAndTitleBar(false, false);
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        NoteDeckTiny.Allow(handle, frameless: true);
        var round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        var rendered = 2; // DWMNCRP_ENABLED：没有系统边框也照样画圆角、细边和阴影
        DwmSetWindowAttribute(handle, 2 /* DWMWA_NCRENDERING_POLICY */, ref rendered, sizeof(int));
        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020 /* NOSIZE NOMOVE NOZORDER NOACTIVATE FRAMECHANGED */);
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

    private static unsafe void InstallHook()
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
    private static unsafe IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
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

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
}
