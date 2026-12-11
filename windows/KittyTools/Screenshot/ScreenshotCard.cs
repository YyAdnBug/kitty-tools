// 截图后的角落缩略图（PLAN-v2 §3.8 / D5，mac 的常驻缩略图；PLAN-v9 S9 R1 R12 照 mac ShotShelf）：
// 复制或快速保存之后，卡片直接在屏幕右下角淡入（0.1.0 用户定：不从选区飞过去）。
// 卡片就是截图本身（缩进 200 × 140 以内，圆角和阴影是系统的）；悬停时盖一层 black 0.35 的蒙层，
// 中间「复制」「保存」两个 HUD 胶囊，左上关闭、右上钉图两个圆钮（PLAN-v7 §3.6）。
// 最多叠三张（S9）：最新的贴右下角，旧的往上叠，第四张来时最旧那张收掉；每张停 6 秒、悬停时不消失、移开后再等 2.5 秒（同 mac ShotShelf，REVIEW R97）。
// 「截完图放哪」选了晾衣绳（PLAN-v35 D4）时不出这张卡，挂到 Clothesline 上。
// 双击打开（存过的打开那个文件，没存的用临时文件打开）；右键：复制、存储、钉在屏幕上、在资源管理器中显示（存过以后）、
// 在历史里看、关闭。可以拖到别的程序（拖出去的是 PNG 文件，设置里选了存成 JPG 时是 JPG）。
// 录屏、录音、GIF 录完也出一张（R1，同一叠；PLAN-v43 R231 照 mac 视频卡 / 录音卡 / GIF 卡对齐）：录屏是封面、GIF 是它自己、录音是麦克风图标 + 文件名
// （mac 是画出来的波形，Windows 没做）；常显左下角的时长胶囊（GIF 卡写「GIF」）、录屏中间一个播放记号，悬停时让出来；悬停中间「拷贝」（录屏另有
// 「转成 GIF」）、左上关闭、左下在资源管理器中显示、右下压缩（录屏）；右键「拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 /
// 在历史里看 ｜ 移到回收站 ｜ 关闭」（同 mac 的顺序）；拖出去的是那个文件。「截完图放哪」选了「都不要」时都不出。
// 设 WDA_EXCLUDEFROMCAPTURE（R12）：录屏时不录进去（截图自检用 KITTY_HUD_CAPTURE=1 放开，同录制条）。
// 右键「共享…」（PLAN-v29 S4，mac 10921d2b）：截图在「存储」后、录制卡在「拷贝」后，给的一律是文件（ShareSheet）；
// 存成 JPG / 按 100% 存（S5）：存储、拷贝成文件、拖出去、双击打开的那一份按 ScreenshotOutput.Format，缩放用卡所在那块屏的。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KittyTools;

internal sealed partial class ScreenshotCard : Window
{
    // mac：卡片缩到 200 × 140 以内；太窄太矮的照样留出能放下按钮的最小尺寸（图按比例裁中间）。
    private const double MaxWidthDip = 200;
    private const double MaxHeightDip = 140;
    private const double MinWidthDip = 112;
    private const double MinHeightDip = 72;
    private const double MarginDip = 16;
    private const double GapDip = 8;
    private const double CapsuleHeightDip = 26;
    private const double RoundButtonDip = 22;

    /// <summary>最多叠几张（S9，同 mac ShotShelf）。</summary>
    private const int MaxCards = 3;

    /// <summary>屏幕上的卡，旧的在前。</summary>
    private static readonly List<ScreenshotCard> Stack = new();

    private readonly byte[]? _png;
    private readonly string? _file;
    private readonly ShotKind _kind;
    private readonly PixelBounds _origin;
    private readonly Displays.Display _display;
    private readonly Image _image;
    private readonly Grid _hoverLayer;
    /// <summary>录制卡常显的那几样（时长 / GIF 胶囊、播放记号），悬停时让给操作；截图卡是 null。</summary>
    private readonly Grid? _marks;
    private readonly Grid _root;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _hideTimer;
    private readonly double _scale;
    private readonly SizeInt32 _size;
    private string? _savedPath;
    private Border? _savedBadge;
    private bool _hovering;

    /// <summary>点了「共享…」之后的这一刻往后 60 秒：指针移开不按 2.5 秒收走（系统面板开着时卡片没了，面板也跟着没）。</summary>
    private long _sharedUntil;

    /// <param name="png">截图（图片卡）；录制的卡是封面，可以没有。</param>
    /// <param name="file">录制的那个文件（录制卡）；截图卡是 null。</param>
    /// <summary>图本身的像素宽高（长截图比选区长）；录完的卡没有图时是选区的。</summary>
    private readonly (int Width, int Height) _pixelSize;

    private ScreenshotCard(byte[]? png, string? file, ShotKind kind, PixelBounds origin, string? savedPath)
    {
        _png = png;
        _file = file;
        _kind = kind;
        _origin = origin;
        _savedPath = savedPath;
        _display = file is null ? Displays.AtPoint(origin.Left, origin.Top) : Displays.AtCursor();
        _scale = _display.Scale <= 0 ? 1 : _display.Scale;

        _hideTimer = DispatcherQueue.CreateTimer();
        _hideTimer.Interval = TimeSpan.FromSeconds(6);
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) =>
        {
            if (!_hovering)
            {
                CloseCard();
            }
        };

        // 卡片的比例按图本身的像素：长截图比选区长得多（PLAN-v11 M16）；录完的卡没有图，按选区。
        _pixelSize = png is not null && PngInfo.Size(png) is { } size ? size : (origin.Width, origin.Height);
        var (cardWidth, cardHeight) = CardSize(_pixelSize.Width, _pixelSize.Height);

        _image = new Image
        {
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _image.CanDrag = true;
        _image.DragStarting += OnDragStarting;

        _hoverLayer = BuildHoverLayer(cardWidth, cardHeight);

        _root = new Grid
        {
            // HUD 一律深色：按钮的悬停提示、焦点框跟着深色走。
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            CanDrag = file is not null,
        };
        if (file is not null)
        {
            // 录制卡整张都能拖（录音没有图，拖的是空白处）。
            _root.DragStarting += OnDragStarting;
        }

        if (png is null && file is not null)
        {
            // 没有封面（录音）：中间一个大图标 + 文件名。
            var placeholder = new StackPanel
            {
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            placeholder.Children.Add(new FontIcon
            {
                Glyph = kind == ShotKind.Audio ? Glyphs.Microphone : Glyphs.Play,
                FontSize = 28,
                Foreground = new SolidColorBrush(Theme.Shot.HudText),
            });
            placeholder.Children.Add(new TextBlock
            {
                Text = Path.GetFileNameWithoutExtension(file),
                FontSize = Theme.FontSize("Kitty.FontSize.KeyCap"),
                Foreground = new SolidColorBrush(Theme.Shot.HudTextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = cardWidth - 16,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            _root.Children.Add(placeholder);
        }

        _root.Children.Add(_image);
        if (file is not null)
        {
            _marks = BuildRecordingMarks(kind, cardHeight);
            _root.Children.Add(_marks);
        }

        _root.Children.Add(_hoverLayer);
        if (savedPath is not null)
        {
            ShowSavedBadge();
        }

        _root.PointerEntered += (_, _) =>
        {
            _hovering = true;
            _hideTimer.Stop();
            SetHover(true);
            _keysTimer.Start();
        };
        _root.PointerExited += (_, _) =>
        {
            _hovering = false;
            SetHover(false);
            _keysTimer.Stop();
            ReleaseKeys();
            // ponytail: 系统不告诉共享面板什么时候关，点了共享后 60 秒内移开都等 60 秒
            _hideTimer.Interval = TimeSpan.FromSeconds(Environment.TickCount64 < _sharedUntil ? 60 : 2.5);
            _hideTimer.Start();
        };
        _root.DoubleTapped += (_, _) => _ = OpenAsync();
        _root.RightTapped += OnRightTapped;
        Content = _root;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Title = file is null ? T("{0} 截图", Paths.ProductName) : T("{0} 录制", Paths.ProductName);

        // 窗口留着系统的细边框（圆角和阴影靠它），客户区比窗口小一圈：按客户区算卡片，
        // 再把边框加回窗口尺寸。原来直接按窗口尺寸排，图和按钮被挤出底边一截。
        var frameX = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
        var frameY = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        _size = new SizeInt32(
            MonitorLayout.Pixels(cardWidth, _scale) + frameX,
            MonitorLayout.Pixels(cardHeight, _scale) + frameY);

        if (png is not null)
        {
            _ = LoadImageAsync();
        }
    }

    /// <summary>截图自检用（`--ui-snapshots` 的 shot-card / shot-card-hover）。</summary>
    internal static IntPtr HandleForProbe =>
        Stack.Count == 0 ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(Stack[^1]);

    internal static void HoverForProbe()
    {
        if (Stack.Count > 0 && Stack[^1] is var card)
        {
            card._hovering = true;
            card._hideTimer.Stop();
            card.SetHover(true);
        }
    }

    internal static void CloseForProbe()
    {
        foreach (var card in Stack.ToList())
        {
            card.CloseCard();
        }
    }

    /// <summary>卡片的客户区尺寸（DIP）：按截图比例缩进 200 × 140，再保住最小尺寸。</summary>
    internal static (double Width, double Height) CardSize(int pixelWidth, int pixelHeight)
    {
        var ratio = pixelWidth > 0 && pixelHeight > 0 ? (double)pixelWidth / pixelHeight : MaxWidthDip / MaxHeightDip;
        var width = MaxWidthDip;
        var height = MaxWidthDip / ratio;
        if (height > MaxHeightDip)
        {
            height = MaxHeightDip;
            width = MaxHeightDip * ratio;
        }

        return (Math.Round(Math.Max(width, MinWidthDip)), Math.Round(Math.Max(height, MinHeightDip)));
    }

    public static void Show(byte[] png, PixelBounds origin, string? savedPath = null)
    {
        try
        {
            Add(new ScreenshotCard(png, null, ShotKind.Shot, origin, savedPath));
            Log.Info($"screenshot.card {origin.Width}x{origin.Height}");
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-failed", ex);
        }
    }

    /// <summary>
    /// 录完的卡（R1）：录屏 / GIF / 录音存好以后调。录屏取封面（和截图历史同一个取法）、GIF 用它自己、录音没有图。
    /// 「截完图放哪」选了「都不要」时不出。
    /// </summary>
    /// <param name="poster">录音卡的波形图（PNG，PLAN-v43 R231：录完画的，mac 录音卡的 poster）；别的种类照旧自己读。</param>
    public static async void ShowFile(string path, ShotKind kind, byte[]? poster = null)
    {
        if (SettingsService.Current.ShotPlacement == "none" || !File.Exists(path))
        {
            return;
        }

        // 挂到晾衣绳上（PLAN-v35 D4）：等它进了截图历史挂上去；挂不上（历史关着）同「都不要」
        if (SettingsService.Current.ShotPlacement == "clothesline")
        {
            Clothesline.PegFile(path);
            return;
        }

        try
        {
            poster ??= kind switch
            {
                ShotKind.Video => await ShotHistory.VideoPosterAsync(path),
                ShotKind.Gif => await File.ReadAllBytesAsync(path),
                _ => null,
            };
            var size = poster is not null && await ImageCodec.ReadPngAsync(poster) is { } decoded
                ? new PixelBounds(0, 0, decoded.Width, decoded.Height)
                : new PixelBounds(0, 0, 200, 112);
            Add(new ScreenshotCard(poster, path, kind, size, null));
            Log.Info($"screenshot.file-card {kind}");
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.file-card-failed {ex.GetType().Name}");
        }
    }

    /// <summary>放进那一叠：满了先收最旧的，再按新的顺序排好位置，然后露出来、开始计时。</summary>
    private static void Add(ScreenshotCard card)
    {
        while (Stack.Count >= MaxCards)
        {
            Stack[0].CloseCard();
        }

        Stack.Add(card);
        Layout();
        // 0.1.0 用户反馈：不飞了，直接在右下角淡入。先摆好位置再露出来。
        card.AppWindow.Show();
        card.ExcludeFromCapture();
        Motion.Appear(card._image);
        card._hideTimer.Start();
    }

    /// <summary>最新的贴右下角，旧的一张张往上叠（同 mac ShotShelf）；都排在最新那张所在的屏上。</summary>
    private static void Layout()
    {
        if (Stack.Count == 0)
        {
            return;
        }

        var display = Stack[^1]._display;
        var scale = Stack[^1]._scale;
        var margin = MonitorLayout.Pixels(MarginDip, scale);
        var gap = MonitorLayout.Pixels(GapDip, scale);
        var bottom = display.Work.Bottom - margin;
        for (var index = Stack.Count - 1; index >= 0; index--)
        {
            var card = Stack[index];
            var top = Math.Max(display.Work.Top, bottom - card._size.Height);
            card.AppWindow.MoveAndResize(new RectInt32(
                display.Work.Right - card._size.Width - margin, top, card._size.Width, card._size.Height));
            bottom = top - gap;
        }
    }

    /// <summary>R12：录屏时不把角落卡录进去（同录制条）。</summary>
    private void ExcludeFromCapture()
    {
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") == "1")
        {
            return;
        }

        if (!SetWindowDisplayAffinity(WinRT.Interop.WindowNative.GetWindowHandle(this), 0x11))
        {
            Log.Warn($"screenshot.card-affinity-failed {Marshal.GetLastWin32Error()}");
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    /// <summary>悬停层：蒙层 + 中间两个胶囊 + 两个角上的圆钮。平时透明、不接点击。</summary>
    private Grid BuildHoverLayer(double width, double height)
    {
        // 淡入淡出走 XAML 自己的透明度过渡：XAML 的 Opacity 和合成层那份是相乘的，
        // 先设 0 再用 Motion.Fade 动合成层，悬停层永远出不来。
        var layer = new Grid
        {
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        layer.Children.Add(new Border
        {
            Background = new SolidColorBrush(Theme.Shot.CardScrim),
            IsHitTestVisible = false,
        });

        // 两个带字的胶囊约 140 宽，再加「改标注」的圆钮约 176（实测）；卡片窄了就只留图标（mac：矮卡只剩图标的圆）。
        var withText = width >= (_file is null && ShotHistory.IsOn ? 196 : 168);
        var center = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (_file is null)
        {
            center.Children.Add(HudButton(Glyphs.Copy, T("拷贝"), withText, () => _ = CopyAsync()));
            center.Children.Add(HudButton(Glyphs.Save, T("存储"), withText, () => _ = SaveAsync()));
            // 截完马上想补个箭头（PLAN-v11 F4，mac X7）：以前得打开截图历史找到它再双击。历史关着时没这个钮。
            if (ShotHistory.IsOn)
            {
                center.Children.Add(HudButton(Glyphs.Edit, T("改标注"), false, EditAnnotations));
            }
        }
        else if (_file is { } recording)
        {
            // 录制卡（R1；PLAN-v43 照 mac 视频卡）：中间只有「拷贝」（拷的是文件），录屏另有「转成 GIF」；打开是双击，别的在右键里。
            center.Children.Add(HudButton(Glyphs.Copy, T("拷贝"), withText, CopyFile));
            if (_kind == ShotKind.Video)
            {
                center.Children.Add(HudButton(Glyphs.Image, T("转成 GIF"), withText, () => _ = GifService.ConvertAsync(recording)));
            }
        }

        layer.Children.Add(center);

        // mac：卡片小于 120 × 84 时不画角上的圆钮，免得和胶囊挤在一起。
        if (width >= 120 && height >= 84)
        {
            var close = RoundButton(Glyphs.Close, T("关闭"), CloseCard);
            close.HorizontalAlignment = HorizontalAlignment.Left;
            close.VerticalAlignment = VerticalAlignment.Top;
            layer.Children.Add(close);

            if (_file is { } file)
            {
                // 录制卡同 mac：左下在资源管理器中显示、右下压缩（录屏，截图卡放钉图的位置）
                var reveal = RoundButton(Glyphs.Folder, T("在资源管理器中显示"), () => NoticeActions.RevealInExplorer(file));
                reveal.HorizontalAlignment = HorizontalAlignment.Left;
                reveal.VerticalAlignment = VerticalAlignment.Bottom;
                layer.Children.Add(reveal);
                if (_kind == ShotKind.Video)
                {
                    var compress = RoundButton(Glyphs.Down, T("压缩"), () => _ = CompressionService.CompressAsync(file));
                    compress.HorizontalAlignment = HorizontalAlignment.Right;
                    compress.VerticalAlignment = VerticalAlignment.Bottom;
                    layer.Children.Add(compress);
                }
            }
            else
            {
                var corner = RoundButton(Glyphs.Pin, T("钉到屏幕"), Pin);
                corner.HorizontalAlignment = HorizontalAlignment.Right;
                corner.VerticalAlignment = VerticalAlignment.Top;
                layer.Children.Add(corner);
            }
        }

        return layer;
    }

    private void SetHover(bool on)
    {
        _hoverLayer.IsHitTestVisible = on;
        _hoverLayer.Opacity = on ? 1 : 0;
        if (_marks is not null)
        {
            _marks.Opacity = on ? 0 : 1;
        }
    }

    /// <summary>
    /// 录制卡常显的（mac 视频卡 / 录音卡 / GIF 卡）：左下一枚胶囊（11 号半粗、深色底、高 18、离角 6）写时长，GIF 卡写「GIF」；
    /// 录屏有封面时中间一个播放记号（点它不会播：双击才打开）。不接点击，悬停时淡掉。
    /// </summary>
    private Grid BuildRecordingMarks(ShotKind kind, double cardHeight)
    {
        var marks = new Grid
        {
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        // 尺寸同 mac FlyCard：播放圆 28（矮卡 22）、图标 12（矮卡 9），HUD 底 + 一圈 white 0.14 的内描边
        var compact = cardHeight < 84;
        var hairline = new SolidColorBrush(Theme.Shot.HudStroke);
        if (kind == ShotKind.Video && _png is not null)
        {
            var side = compact ? 22 : 28;
            marks.Children.Add(new Border
            {
                Width = side,
                Height = side,
                CornerRadius = new CornerRadius(side / 2.0),
                Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
                BorderBrush = hairline,
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new FontIcon { Glyph = Glyphs.Play, FontSize = compact ? 9 : 12, Foreground = new SolidColorBrush(Theme.Shot.HudText) },
            });
        }

        // 录音卡左上 18 的波形记号（mac waveform 标记，HUD 底圆；三根竖条画的，Segoe 没有这个符号）
        if (kind == ShotKind.Audio)
        {
            var wave = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 1.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            foreach (var height in new[] { 4.0, 8.0, 5.0 })
            {
                wave.Children.Add(new Border
                {
                    Width = 1.5,
                    Height = height,
                    CornerRadius = new CornerRadius(0.75),
                    Background = new SolidColorBrush(Theme.Shot.HudText),
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            marks.Children.Add(new Border
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(6),
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
                BorderBrush = hairline,
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Child = wave,
            });
        }

        var label = new TextBlock
        {
            Text = kind == ShotKind.Gif ? "GIF" : string.Empty,
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.Shot.HudText),
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 时长的数字等宽（mac monospacedDigit）
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(label, Microsoft.UI.Xaml.FontNumeralAlignment.Tabular);
        var chip = new Border
        {
            Height = 18,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
            BorderBrush = hairline,
            BorderThickness = new Thickness(0.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = label,
            Visibility = kind == ShotKind.Gif ? Visibility.Visible : Visibility.Collapsed,
        };
        marks.Children.Add(chip);
        if (kind != ShotKind.Gif && _file is { } file)
        {
            _ = FillDurationAsync(file, kind, label, chip);
        }

        return marks;
    }

    /// <summary>时长胶囊：读文件的时长（录屏读视频属性、录音读音频属性），读不到就不出。</summary>
    private static async Task FillDurationAsync(string path, ShotKind kind, TextBlock label, Border chip)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var duration = kind == ShotKind.Audio
                ? (await file.Properties.GetMusicPropertiesAsync()).Duration
                : (await file.Properties.GetVideoPropertiesAsync()).Duration;
            if (duration <= TimeSpan.Zero)
            {
                return;
            }

            label.Text = CapsuleActivities.Clock((long)duration.TotalSeconds);
            chip.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-duration {ex.GetType().Name}");
        }
    }

    /// <summary>HUD 胶囊：深色底 + white 0.14 内描边，高 26、12 号字、图标和字间距 6。</summary>
    private static Button HudButton(string glyph, string label, bool withText, Action action)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = 13 };
        object content = icon;
        if (withText)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            content = row;
        }

        var button = new Button
        {
            Content = content,
            Height = CapsuleHeightDip,
            MinWidth = 0,
            MinHeight = 0,
            Width = withText ? double.NaN : CapsuleHeightDip,
            Padding = withText ? new Thickness(10, 0, 10, 0) : new Thickness(0),
            CornerRadius = new CornerRadius(CapsuleHeightDip / 2),
            BorderThickness = new Thickness(0.5),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ApplyHudSkin(button);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>角上的 22 圆钮（离两边各 6）。</summary>
    private static Button RoundButton(string glyph, string label, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 10 },
            Width = RoundButtonDip,
            Height = RoundButtonDip,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(RoundButtonDip / 2),
            BorderThickness = new Thickness(0.5),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ApplyHudSkin(button);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>
    /// 按钮的几种状态都换成 HUD 的颜色（轻量样式）：只设 Background 的话，悬停时模板换回主题的浅灰底。
    /// </summary>
    private static void ApplyHudSkin(Button button)
    {
        var fill = new SolidColorBrush(Theme.Shot.HudBackgroundStrong);
        var hover = new SolidColorBrush(Theme.Shot.HudHover);
        var pressed = new SolidColorBrush(Theme.Shot.HudPressed);
        var text = new SolidColorBrush(Theme.Shot.HudText);
        var stroke = new SolidColorBrush(Theme.Shot.HudStroke);
        button.Resources["ButtonBackground"] = fill;
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = pressed;
        button.Resources["ButtonForeground"] = text;
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = text;
        button.Resources["ButtonBorderBrush"] = stroke;
        button.Resources["ButtonBorderBrushPointerOver"] = stroke;
        button.Resources["ButtonBorderBrushPressed"] = stroke;
        button.Background = fill;
        button.Foreground = text;
        button.BorderBrush = stroke;
    }

    /// <summary>左下角「已保存」的小 HUD 胶囊（快速保存过就一直挂着）。</summary>
    private void ShowSavedBadge()
    {
        if (_savedBadge is not null)
        {
            return;
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        row.Children.Add(new FontIcon
        {
            Glyph = Glyphs.Check,
            FontSize = 10,
            Foreground = new SolidColorBrush(Theme.Shot.HudText),
        });
        row.Children.Add(new TextBlock
        {
            Text = T("已保存"),
            FontSize = Theme.FontSize("Kitty.FontSize.KeyCap"),
            Foreground = new SolidColorBrush(Theme.Shot.HudText),
            VerticalAlignment = VerticalAlignment.Center,
        });
        _savedBadge = new Border
        {
            Height = 20,
            Padding = new Thickness(7, 0, 8, 0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(0.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Child = row,
        };
        _root.Children.Add(_savedBadge);
        Motion.Appear(_savedBadge);
    }

    private async Task LoadImageAsync()
    {
        if (_png is null)
        {
            return;
        }

        try
        {
            // 按卡片大小解码（REVIEW R52）：一张 4K 截图整张解码约 23 MB，卡片上只露两三百像素宽；
            // 三张 4K 卡实测 +69.5 MB → +5.6 MB。UniformToFill 裁掉一边，所以按「高度也铺满」时要的宽来解。
            // 卡片不放大、也没有飞入了（0.1.0 起直接淡入），按卡片像素解码不会糊。
            var (cardWidth, cardHeight) = CardSize(_pixelSize.Width, _pixelSize.Height);
            var width = MonitorLayout.Pixels(cardWidth, _scale);
            var height = MonitorLayout.Pixels(cardHeight, _scale);
            var decodeWidth = Math.Max(width, (int)Math.Ceiling(height * (double)_pixelSize.Width / Math.Max(1, _pixelSize.Height)));
            _image.Source = await ImageCodec.ToBitmapAsync(_png, decodeWidth);
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-image-failed {ex.GetType().Name}");
        }
    }

    private async Task CopyAsync()
    {
        if (_png is null)
        {
            return;
        }

        try
        {
            // 同框选后的拷贝（PLAN-v15）：设置里选了 PNG 文件时剪贴板里是文件；占着剪贴板的提示也在那里。
            await ScreenshotOutput.CopyPngAsync(_png, _pixelSize.Width, _pixelSize.Height, scale: _scale);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-copy-failed", ex);
            NoticeHost.Show(T("没能复制"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    private async Task SaveAsync()
    {
        if (_png is null)
        {
            return;
        }

        try
        {
            var path = await ScreenshotOutput.QuickSavePngAsync(_png, scale: _scale);
            if (path is not null)
            {
                _savedPath = path;
                ShowSavedBadge();
            }
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-save-failed", ex);
        }
    }

    /// <summary>
    /// 改标注（PLAN-v11 F4）：找到这张在截图历史里的那一条，照历史里双击的那条路打开（截图遮罩 / 长图标注窗口），
    /// 改完存回同一条。卡片先收起，免得盖在遮罩上、被拍进冻结画面。
    /// </summary>
    private void EditAnnotations()
    {
        if (_png is null)
        {
            return;
        }

        if (ShotHistory.IdFor(_png) is not { } id || ShotHistory.Instance?.Find(id) is not { } item)
        {
            NoticeHost.Show(T("还没记进截图历史"), T("稍等一下再点，或者到截图历史里找它"), NoticeTone.Warning);
            return;
        }

        CloseCard();
        ScreenshotSession.StartEditing(item);
    }

    private void Pin()
    {
        if (_png is null)
        {
            return;
        }

        // 钉回框的那一块；长截图（图比选区长）、那块屏拔掉了的按图的比例钉在鼠标旁边（第四轮体检 E3，以前长截图被压成一条）。
        var center = ((_origin.Left + _origin.Right) / 2, (_origin.Top + _origin.Bottom) / 2);
        if (_pixelSize == (_origin.Width, _origin.Height) && Displays.IsOnScreen(center.Item1, center.Item2))
        {
            PinHost.Show(_png, _origin);
        }
        else
        {
            PinHost.ShowNearCursor(_png, _pixelSize.Width, _pixelSize.Height);
        }

        CloseCard();
    }

    /// <summary>
    /// 双击打开：录制卡打开那个文件；截图存过的打开存的那个，没存的先写一份临时 PNG 再打开（用系统默认的看图程序）。
    /// </summary>
    private async Task OpenAsync()
    {
        try
        {
            var path = _file ?? _savedPath;
            if (path is null && _png is not null)
            {
                path = await TemporaryPngAsync();
            }

            if (path is not null && LauncherOpeners.Start(path) is { } error)
            {
                NoticeHost.Show(T("没能打开"), error, NoticeTone.Error);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-open-failed {ex.GetType().Name}");
        }
    }

    /// <summary>录制卡的「拷贝」：把文件本身放进剪贴板（在资源管理器、聊天软件里能直接粘贴）。</summary>
    private void CopyFile()
    {
        if (_file is null)
        {
            return;
        }

        if (ClipboardWriter.WriteFiles(new[] { _file }))
        {
            ClipboardService.Instance?.MarkOwnWrite();
            NoticeHost.Show(T("已拷贝"), Path.GetFileName(_file), NoticeTone.Normal);
        }
        else
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
        }
    }

    /// <summary>右键菜单（S9 R1，同 mac ShotShelf 的菜单）。</summary>
    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        void Add(string text, bool enabled, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }

        if (_file is not { } file)
        {
            Add(T("拷贝"), true, () => _ = CopyAsync());
            Add(T("存储"), true, () => _ = SaveAsync());
            Add(T("共享…"), true, () => _ = ShareAsync());
            Add(T("改标注"), ShotHistory.IsOn, EditAnnotations);
            Add(T("钉到屏幕"), true, Pin);
            Add(T("打开"), true, () => _ = OpenAsync());
            Add(T("在资源管理器中显示"), _savedPath is not null, () =>
            {
                if (_savedPath is { } saved)
                {
                    NoticeActions.RevealInExplorer(saved);
                }
            });
        }
        else
        {
            // 同 mac 视频卡的顺序（PLAN-v43）：拷贝 / 共享… / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭
            Add(T("拷贝"), true, CopyFile);
            Add(T("共享…"), true, () => _ = ShareAsync());
            if (_kind == ShotKind.Video)
            {
                // 名字同 mac「转成 GIF」「压缩」；不置灰（同一段正忙时点了说「这一段还没做完」，VideoJobs）
                Add(T("转成 GIF"), true, () => _ = GifService.ConvertAsync(file));
                Add(T("压缩"), true, () => _ = CompressionService.CompressAsync(file));
            }

            Add(T("打开"), true, () => _ = OpenAsync());
            if (_kind == ShotKind.Video)
            {
                // 修剪首尾（PLAN-v43 R225，mac 第七轮体检 N5）
                Add(T("修剪…"), true, () => _ = VideoTrimWindow.ShowAsync(file, showCard: true));
            }

            Add(T("在资源管理器中显示"), true, () => NoticeActions.RevealInExplorer(file));
            if (ShotHistory.IsOn)
            {
                Add(T("在历史里看"), true, ShotHistoryWindow.ShowWindow);
            }

            menu.Items.Add(new MenuFlyoutSeparator());
            Add(T("移到回收站"), true, () =>
            {
                if (LauncherOpeners.Recycle(file) is { } problem)
                {
                    NoticeHost.Show(T("没能移到回收站"), problem, NoticeTone.Error);
                    return;
                }

                CloseCard();
                NoticeHost.Show(T("已移到回收站"), Path.GetFileName(file), NoticeTone.Normal);
            });
        }

        if (_file is null && ShotHistory.IsOn)
        {
            Add(T("在历史里看"), true, ShotHistoryWindow.ShowWindow);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        Add(T("关闭"), true, CloseCard);
        menu.ShowAt(_root, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = e.GetPosition(_root) });
        e.Handled = true;
    }

    /// <summary>
    /// 没存过的截图：在临时文件夹写一份（双击打开、拖出去、共享用；PLAN-v29 S5 起按 Format 存成 PNG / JPG，放进 kitty-shots\copy\&lt;编号&gt;\，
    /// 以前放在 kitty-shots 根上、只清 *.png）。
    /// </summary>
    private Task<string?> TemporaryPngAsync()
        => _png is null ? Task.FromResult<string?>(null) : ScreenshotOutput.WriteTempFileAsync(_png, _scale);

    /// <summary>
    /// 「共享…」（PLAN-v29 S4）：系统的共享面板挂在这张卡上，给文件——录制的就是那个文件，截图存过的给存的那个，没存过写一份临时的。
    /// 之后 60 秒里指针移开不急着收走（_sharedUntil）。
    /// </summary>
    private async Task ShareAsync()
    {
        _sharedUntil = Environment.TickCount64 + 60_000;
        _hideTimer.Stop();
        var path = _file ?? (_savedPath is { } saved && File.Exists(saved) ? saved : await TemporaryPngAsync());
        if (path is null)
        {
            NoticeHost.Show(T("没能共享"), T("临时文件写不进去"), NoticeTone.Warning);
            return;
        }

        ShareSheet.Show(WinRT.Interop.WindowNative.GetWindowHandle(this), new[] { path });
        if (!_hovering)
        {
            _hideTimer.Interval = TimeSpan.FromSeconds(60);
            _hideTimer.Start();
        }
    }

    private async void OnDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        // REVIEW R11：不要在 UI 线程上同步等异步（第二版第 1 批这样卡死过一次），用 deferral + await。
        var deferral = args.GetDeferral();
        try
        {
            // 录制卡拖的是那个文件本身；截图拖一份临时 PNG。
            var path = _file ?? await TemporaryPngAsync();
            if (path is null)
            {
                args.Cancel = true;
                return;
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new[] { file });
            args.Data.RequestedOperation = DataPackageOperation.Copy;
            args.Data.Properties.Title = Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-drag-failed {ex.GetType().Name}");
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    // ---- 指针停在卡上时的键盘（PLAN-v26 S5，照 mac 0.10.1 A3 HoverKeyPanel）：停 0.4 秒后临时挂 Ctrl+C 拷贝、Ctrl+S 存储、Esc 关，
    // 移开 / 关掉就撤。卡片不抢前台（不当 key），所以是临时的全局热键（同录屏倒数的 Esc）。
    // ponytail: mac 还看「最近 1 秒没打字」才接键盘；这里没看，指针停在卡上时在别处按 Ctrl+C 会被卡片接走。

    public const int CopyKeyId = 932;
    public const int SaveKeyId = 933;
    public const int CloseKeyId = 934;

    private static ScreenshotCard? _keyed;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _keysTimerField;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer _keysTimer
    {
        get
        {
            if (_keysTimerField is null)
            {
                _keysTimerField = DispatcherQueue.CreateTimer();
                _keysTimerField.Interval = TimeSpan.FromMilliseconds(400);
                _keysTimerField.IsRepeating = false;
                _keysTimerField.Tick += (_, _) => TakeKeys();
            }

            return _keysTimerField;
        }
    }

    private void TakeKeys()
    {
        if (!_hovering)
        {
            return;
        }

        _keyed?.ReleaseKeys();
        _keyed = this;
        var hwnd = HiddenWindow.Hwnd;
        Windows.Win32.PInvoke.RegisterHotKey(hwnd, CopyKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x43);
        Windows.Win32.PInvoke.RegisterHotKey(hwnd, SaveKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x53);
        Windows.Win32.PInvoke.RegisterHotKey(hwnd, CloseKeyId, 0, 0x1B);
    }

    private void ReleaseKeys()
    {
        if (_keyed != this)
        {
            return;
        }

        _keyed = null;
        var hwnd = HiddenWindow.Hwnd;
        Windows.Win32.PInvoke.UnregisterHotKey(hwnd, CopyKeyId);
        Windows.Win32.PInvoke.UnregisterHotKey(hwnd, SaveKeyId);
        Windows.Win32.PInvoke.UnregisterHotKey(hwnd, CloseKeyId);
    }

    /// <summary>ShellRuntime 的 WM_HOTKEY：是卡片临时挂的那几个键就交给它，返回 true。</summary>
    public static bool HandleKey(int id)
    {
        if (_keyed is not { } card || id is not (CopyKeyId or SaveKeyId or CloseKeyId))
        {
            return false;
        }

        switch (id)
        {
            case CopyKeyId:
                _ = card.CopyAsync();
                break;
            case SaveKeyId:
                _ = card.SaveAsync();
                break;
            default:
                card.CloseCard();
                break;
        }

        return true;
    }

    private void CloseCard()
    {
        _hideTimer.Stop();
        _keysTimerField?.Stop();
        ReleaseKeys();
        try
        {
            AppWindow.Hide();
            Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }

        // 收掉一张，剩下的往下挪（S9）。
        if (Stack.Remove(this))
        {
            Layout();
        }
    }
}
