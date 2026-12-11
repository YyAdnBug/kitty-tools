// 晾衣绳上按空格看大图（PLAN-v42 R217，照 mac Clothesline 第 3 批的 Quick Look 大卡）：指针停在一张卡上按空格，在卡片下面那块工作区正中
// 出一扇不抢前台的大图（WS_EX_NOACTIVATE，同剪贴板的放大预览），截图是成品（原图 + 标注），录屏是封面，GIF 会动；录音没有能看的，空格不接。
// 再按空格 / Esc 收起；指针在大图上也算还在晾衣绳上（Clothesline.Tick）；绳子收起、正在看的那张被取下时跟着收。
// 和 mac 不一样（MAC-DIFF）：mac 是 Quick Look，录屏能播；Windows 没有 Quick Look，录屏只给封面（要播放双击卡片用默认程序打开）。
// 摆在卡片下面那一块（不压卡片），mac 是可见区正中、摆在绳子面板下面。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;

namespace KittyTools;

internal static partial class ClotheslinePreview
{
    private static Window? _window;
    private static Image? _image;
    private static string? _showing;

    public static bool IsShowing => _showing is not null;

    /// <summary>有没有能看的：截图、长截图看成品，录屏看封面，GIF 看它自己；录音没有。</summary>
    public static bool CanShow(ShotItem item) => item.Kind switch
    {
        ShotKind.Audio => false,
        ShotKind.Gif => item.FilePath is { Length: > 0 } path && File.Exists(path),
        ShotKind.Video => File.Exists(ShotHistory.ThumbnailPath(item.Id)),
        _ => File.Exists(ShotHistory.ComposedPath(item.Id)) || File.Exists(ShotHistory.ImagePath(item.Id)),
    };

    /// <summary>从这张卡长出大图：摆在 cardsBottom（物理像素）下面那块工作区的正中，按原图大小、放不下等比缩到八成（ClotheslineLayout.PreviewFrame）。</summary>
    public static void Show(ShotItem item, Displays.Display display, int cardsBottom)
    {
        var source = item.Kind switch
        {
            ShotKind.Gif => item.FilePath!,
            ShotKind.Video => ShotHistory.ThumbnailPath(item.Id),
            _ => File.Exists(ShotHistory.ComposedPath(item.Id)) ? ShotHistory.ComposedPath(item.Id) : ShotHistory.ImagePath(item.Id),
        };
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var top = Math.Min(cardsBottom + (int)Math.Round(8 * scale), display.Work.Bottom - 1);
        var visible = new RectD(
            display.Work.Left / scale, top / scale, display.Work.Width / scale, (display.Work.Bottom - top) / scale);
        // 一律按大图所在那块屏的倍率（mac 同；原图在 150% 屏上截的，在这块屏上也按这块屏的倍率换成 DIP）
        var frame = ClotheslineLayout.PreviewFrame(item.PixelWidth, item.PixelHeight, scale, visible);
        var window = _window ?? Create();
        _image!.Source = new BitmapImage
        {
            DecodePixelType = DecodePixelType.Logical,
            DecodePixelWidth = (int)Math.Ceiling(frame.Width),
            CreateOptions = BitmapCreateOptions.IgnoreImageCache,
            UriSource = new Uri(source),
        };
        window.AppWindow.MoveAndResize(new RectInt32(
            (int)Math.Round(frame.X * scale), (int)Math.Round(frame.Y * scale),
            (int)Math.Round(frame.Width * scale), (int)Math.Round(frame.Height * scale)));
        if (_showing is null)
        {
            window.AppWindow.Show(activateWindow: false);
            Motion.Entrance((FrameworkElement)window.Content, MotionCurve.Glide, rise: -8);
        }

        _showing = item.Id;
        Log.Info($"clothesline.preview kind={ShotHistoryRules.StorageName(item.Kind)}");
    }

    /// <summary>收起；本来就没开着交回 false（调用方这时把键交给别的动作）。</summary>
    public static bool Close()
    {
        if (_showing is null)
        {
            return false;
        }

        _showing = null;
        _window?.AppWindow.Hide();
        if (_image is not null)
        {
            _image.Source = null;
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

    private static Window Create()
    {
        // 四边留 6（mac 的大卡）
        var image = new Image { Stretch = Stretch.Uniform, Margin = new Thickness(6) };
        var root = new Grid
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            Children = { image },
        };
        var window = new Window { Content = root, Title = T("{0} 晾衣绳", Paths.ProductName) };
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
        window.Closed += (_, _) =>
        {
            _window = null;
            _image = null;
            _showing = null;
        };
        _window = window;
        _image = image;
        return window;
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);
}
