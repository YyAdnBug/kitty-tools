// 截图后的角落缩略图（PLAN-v2 §3.8 / D5，mac 的常驻缩略图；PLAN-v9 S9 R1 R12 照 mac ShotShelf）：
// 复制或快速保存之后，卡片直接在屏幕右下角淡入（0.1.0 用户定：不从选区飞过去）。
// 卡片就是截图本身（缩进 200 × 140 以内，圆角和阴影是系统的）；悬停时盖一层 black 0.35 的蒙层，
// 中间「复制」「保存」两个 HUD 胶囊，左上关闭、右上钉图两个圆钮（PLAN-v7 §3.6）。
// 最多叠三张（S9）：最新的贴右下角，旧的往上叠，第四张来时最旧那张收掉；每张停 6 秒、悬停时不消失、移开后再等 2.5 秒（同 mac ShotShelf，REVIEW R97）。
// 「截完图放哪」选了晾衣绳（PLAN-v35 D4）时不出这张卡，挂到 Clothesline 上。
// 双击打开（存过的打开那个文件，没存的用临时文件打开）；右键：复制、存储、钉在屏幕上、在资源管理器中显示（存过以后）、
// 在历史里看、关闭。可以拖到别的程序（拖出去的是 PNG 文件，设置里选了存成 JPG 时是 JPG）。
// 录屏、录音、GIF 录完也出一张（R1，同一叠）：录屏是封面、GIF 是它自己、录音是麦克风图标 + 文件名；悬停「拷贝」「打开」，
// 右键还有在资源管理器中显示、转成 GIF、压缩（录屏）、移到回收站；拖出去的是那个文件。「截完图放哪」选了「都不要」时都不出。
// 设 WDA_EXCLUDEFROMCAPTURE（R12）：录屏时不录进去（截图自检用 KITTY_HUD_CAPTURE=1 放开，同录制条）。
// 右键「共享…」（PLAN-v29 S4，mac 10921d2b）：截图在「存储」后、录制卡在「拷贝」后，给的一律是文件（ShareSheet）；
// 存成 JPG / 按 100% 存（S5）：存储、拷贝成文件、拖出去、双击打开的那一份按 ScreenshotOutput.Format，缩放用卡所在那块屏的。
// 手感（PLAN-v42 R219，mac 31d0ceca / 1d07ba73 手感 F2）：触控板往右扫卡片跟手（往左有阻力），松手时扫得够远或够快就接着手速滑走，
// 否则带着手速弹回；新卡落下时上面的从下往上一张接一张被撞上去（晚 40 ms），收走一张时一张接一张落回；关闭、到点、被挤走往右滑出屏
// （0.28 s 缓入）。都是逐帧挪窗口（只挪不改大小，同一块屏最多 3 扇、不到半秒），纯函数和参数在 Core 的 ShelfSwipe；系统关了动画效果时直接到位。
// 样子对齐 mac（PLAN-v42）：HUD 底 #D11C1C1C、字 0.95、外圈 0.5 黑描边、悬停不变色；录屏卡中间是「拷贝 + 转成 GIF」、录音和 GIF 只有「拷贝」；
// 四角：左上关闭、右下钉图（截图）/ 压缩（录屏）、左下在资源管理器中显示（存过的截图、录制卡）、右上是强调色的结果角标（拷贝 ✓ / 存过的文件夹名）。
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
    private const double GapDip = 10;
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
    private readonly Grid _root;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _hideTimer;
    private readonly double _scale;
    private readonly SizeInt32 _size;
    private string? _savedPath;
    private Border? _resultBadge;
    private Grid? _hoverGrid;
    private bool _cornersShown;
    private Button? _folderButton;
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
        _root.Children.Add(_hoverLayer);
        // 右上角的结果角标（mac 落地交接的 ✓ / 存过的文件夹名）：截图卡一出来就有，录制卡没有
        if (file is null)
        {
            ShowResultBadge();
        }

        // 触控板横扫（PLAN-v42 R219）
        _root.PointerWheelChanged += OnWheel;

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
            card.CloseNow();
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
    public static async void ShowFile(string path, ShotKind kind)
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
            byte[]? poster = kind switch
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
            Stack[0].Dismiss();
        }

        Stack.Add(card);
        Layout();
        // 0.1.0 用户反馈：不飞了，直接在右下角淡入。先摆好位置再露出来。
        card.AppWindow.Show();
        card.ExcludeFromCapture();
        Motion.Appear(card._image);
        card._hideTimer.Start();
    }

    /// <summary>
    /// 最新的贴右下角，旧的一张张往上叠（同 mac ShotShelf）；都排在最新那张所在的屏上。新来的那张直接摆好，别的按弹簧挪过去：
    /// 从下往上一张接一张、晚 40 ms（离新卡最近的先动，PLAN-v42 R219）；换了屏、换了大小的直接摆。
    /// </summary>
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
        var order = 0;
        for (var index = Stack.Count - 1; index >= 0; index--)
        {
            var card = Stack[index];
            var top = Math.Max(display.Work.Top, bottom - card._size.Height);
            var left = display.Work.Right - card._size.Width - margin;
            if (!card._placed || card._baseX != left || card.AppWindow.Size.Width != card._size.Width)
            {
                card.AppWindow.MoveAndResize(new RectInt32(left, top, card._size.Width, card._size.Height));
                card.PlaceAt(left, top);
            }
            else if (Math.Abs(card._yTarget - top) > 0.5)
            {
                card.MoveY(top, order * ShelfSwipe.Stagger);
                order++;
            }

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

    /// <summary>
    /// 悬停层（照 mac ShotShelf 的卡片，PLAN-v42 样式对齐）：蒙层 + 中间的胶囊 + 角上的圆钮。平时透明、不接点击。
    /// 中间：截图「拷贝 / 存储 /（历史开着）改标注」，录屏「拷贝 / 转成 GIF」，录音、GIF 只「拷贝」（打开在双击和右键里）。
    /// 四角（卡片小于 120 × 84 不画）：左上关闭；右下钉图（截图）/ 压缩（没压过的录屏）；左下在资源管理器中显示（存过的截图、录制卡）；
    /// 右上留给结果角标。
    /// </summary>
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

        // 两个带字的胶囊约 140 宽，再加「改标注」的圆钮约 176（实测）；卡片窄了、矮了（mac：高 < 90）就只留图标的圆。
        // ponytail: mac 的宽门槛是 150，Segoe 的字宽一些，留实测的 196 / 168（MAC-DIFF）
        var withText = height >= 90 && width >= (_file is null && ShotHistory.IsOn ? 196 : 168);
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
        else
        {
            center.Children.Add(HudButton(Glyphs.Copy, T("拷贝"), withText, CopyFile));
            if (_kind == ShotKind.Video && _file is { } video)
            {
                center.Children.Add(HudButton(Glyphs.Gif, T("转成 GIF"), withText, () =>
                {
                    if (!GifService.IsRunning)
                    {
                        _ = GifService.ConvertAsync(video);
                    }
                }));
            }
        }

        layer.Children.Add(center);

        // mac：卡片小于 120 × 84 时不画角上的圆钮，免得和胶囊挤在一起。
        _hoverGrid = layer;
        _cornersShown = width >= 120 && height >= 84;
        if (_cornersShown)
        {
            var close = RoundButton(Glyphs.Close, T("关闭"), () => Dismiss());
            close.HorizontalAlignment = HorizontalAlignment.Left;
            close.VerticalAlignment = VerticalAlignment.Top;
            layer.Children.Add(close);

            Button? corner = null;
            if (_file is null)
            {
                corner = RoundButton(Glyphs.Pin, L10n.Id("shot.command.pin", "钉图"), Pin);
            }
            else if (_kind == ShotKind.Video && !CompressionRules.IsCompressed(_file))
            {
                var video = _file;
                corner = RoundButton(Glyphs.Compress, T("压缩"), () =>
                {
                    if (!CompressionService.IsRunning)
                    {
                        _ = CompressionService.CompressAsync(video);
                    }
                });
            }

            if (corner is not null)
            {
                corner.HorizontalAlignment = HorizontalAlignment.Right;
                corner.VerticalAlignment = VerticalAlignment.Bottom;
                layer.Children.Add(corner);
            }

            if (_file is not null || _savedPath is not null)
            {
                AddFolderButton();
            }
        }

        return layer;
    }

    /// <summary>左下角「在资源管理器中显示」（录制卡一直有，截图卡存过之后才有）。</summary>
    private void AddFolderButton()
    {
        if (_folderButton is not null || !_cornersShown || _hoverGrid is null || (_file ?? _savedPath) is not { } path)
        {
            return;
        }

        _folderButton = RoundButton(Glyphs.Folder, T("在资源管理器中显示"), () => NoticeActions.RevealInExplorer(_file ?? _savedPath ?? path));
        _folderButton.HorizontalAlignment = HorizontalAlignment.Left;
        _folderButton.VerticalAlignment = VerticalAlignment.Bottom;
        _hoverGrid.Children.Add(_folderButton);
    }

    private void SetHover(bool on)
    {
        _hoverLayer.IsHitTestVisible = on;
        _hoverLayer.Opacity = on ? 1 : 0;
    }

    /// <summary>HUD 胶囊：深色底 + white 0.14 内描边，高 26、12 号字、图标和字间距 6。</summary>
    private static Button HudButton(string glyph, string label, bool withText, Action action)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = 12 };
        object content = icon;
        if (withText)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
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
    /// mac 的胶囊和圆钮悬停不变色（PLAN-v42：底 #D11C1C1C、字 0.95、内描边 white 0.14）；外圈那 0.5 的黑描边 Button 只有一圈边，省了。
    /// </summary>
    private static void ApplyHudSkin(Button button)
    {
        var fill = new SolidColorBrush(Theme.Shot.HudFill);
        var text = new SolidColorBrush(Theme.Shot.HudLabel);
        var pressedText = new SolidColorBrush(Theme.Shot.HudSecondaryLabel);
        var stroke = new SolidColorBrush(Theme.Shot.HudStroke);
        button.Resources["ButtonBackground"] = fill;
        button.Resources["ButtonBackgroundPointerOver"] = fill;
        button.Resources["ButtonBackgroundPressed"] = fill;
        button.Resources["ButtonForeground"] = text;
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = pressedText;
        button.Resources["ButtonBorderBrush"] = stroke;
        button.Resources["ButtonBorderBrushPointerOver"] = stroke;
        button.Resources["ButtonBorderBrushPressed"] = stroke;
        button.Background = fill;
        button.Foreground = text;
        button.BorderBrush = stroke;
    }

    /// <summary>
    /// 右上角的结果角标（mac FlyCard 的角标，PLAN-v42）：强调色（深色那一档）底、onAccent 字；拷贝的是 22 的圆 + ✓，
    /// 存过的是高 22 的胶囊：文件夹 + 存到的文件夹名。离右上各 6（mac 伸出卡片 10，不透明窗口画不出去）。
    /// </summary>
    private void ShowResultBadge()
    {
        if (_resultBadge is not null)
        {
            _root.Children.Remove(_resultBadge);
        }

        var accent = Theme.Shot.Accent;
        var rgb = ((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B;
        var on = new SolidColorBrush(Theme.ToColor(AccentPalette.OnAccent(rgb)));
        UIElement content;
        if (_savedPath is { } saved)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            row.Children.Add(new FontIcon { Glyph = Glyphs.Folder, FontSize = 11, Foreground = on });
            var folder = Path.GetFileName(Path.GetDirectoryName(saved) ?? string.Empty);
            if (folder.Length > 0)
            {
                row.Children.Add(new TextBlock
                {
                    Text = folder,
                    FontSize = 11,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = on,
                    MaxWidth = 120,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            content = row;
        }
        else
        {
            content = new FontIcon { Glyph = Glyphs.Check, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = on };
        }

        _resultBadge = new Border
        {
            Height = 22,
            MinWidth = 22,
            Padding = _savedPath is null ? new Thickness(0) : new Thickness(8, 0, 8, 0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Child = content,
        };
        if (content is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Center;
        }

        _root.Children.Add(_resultBadge);
        Motion.Appear(_resultBadge);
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
                ShowResultBadge();
                AddFolderButton();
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

        // 正在改的那张改过了：不开、卡片留着（mac E11，被拒时它负责提示并提到前面）
        if (ScreenshotSession.RefusesEdit())
        {
            return;
        }

        CloseNow();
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

        Dismiss();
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

    /// <summary>
    /// 右键菜单（S9 R1，照 mac ShotShelf 的菜单，PLAN-v42 对过顺序和名字）：截图「拷贝 / 存储 / 共享… / 改标注 / 钉图 /（存过才有）在资源管理器中显示 /
    /// 在历史里看 ｜ 关闭」；录制「拷贝 / 共享… /（录屏）转成 GIF、压缩（压过的不再压）/ 打开 / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」。
    /// </summary>
    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        MenuFlyoutItem Add(string text, bool enabled, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }

        if (_file is not { } file)
        {
            Add(T("拷贝"), true, () => _ = CopyAsync());
            Add(T("存储"), true, () => _ = SaveAsync());
            Add(T("共享…"), true, () => _ = ShareAsync());
            Add(T("改标注"), ShotHistory.IsOn, EditAnnotations);
            Add(L10n.Id("shot.command.pin", "钉图"), true, Pin);
            if (_savedPath is { } saved)
            {
                Add(T("在资源管理器中显示"), true, () => NoticeActions.RevealInExplorer(saved));
            }

            if (ShotHistory.IsOn)
            {
                Add(T("在历史里看"), true, ShotHistoryWindow.ShowWindow);
            }
        }
        else
        {
            Add(T("拷贝"), true, CopyFile);
            Add(T("共享…"), true, () => _ = ShareAsync());
            if (_kind == ShotKind.Video)
            {
                Add(T("转成 GIF"), !GifService.IsRunning, () => _ = GifService.ConvertAsync(file));
                if (!CompressionRules.IsCompressed(file))
                {
                    Add(T("压缩"), !CompressionService.IsRunning, () => _ = CompressionService.CompressAsync(file));
                }
            }

            Add(T("打开"), true, () => _ = OpenAsync());
            Add(T("在资源管理器中显示"), true, () => NoticeActions.RevealInExplorer(file));
            if (ShotHistory.IsOn)
            {
                Add(T("在历史里看"), true, ShotHistoryWindow.ShowWindow);
            }

            menu.Items.Add(new MenuFlyoutSeparator());
            var recycle = Add(T("移到回收站"), true, () =>
            {
                if (LauncherOpeners.Recycle(file) is { } problem)
                {
                    NoticeHost.Show(T("没能移到回收站"), problem, NoticeTone.Error);
                    return;
                }

                Dismiss();
                NoticeHost.Show(T("已移到回收站"), Path.GetFileName(file), NoticeTone.Normal);
            });
            recycle.Foreground = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        Add(T("关闭"), true, () => Dismiss());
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
                card.Dismiss();
                break;
        }

        return true;
    }

    /// <summary>到点、关闭钮、被挤走、Esc：往右滑出屏（0.28 s 缓入），横扫甩走的接着松手的手速走（mac 手感 F2）；收走的这张先离开那一叠，上面的落回来。</summary>
    private void CloseCard() => Dismiss();

    private void Dismiss(double? velocity = null)
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        _hideTimer.Stop();
        _keysTimerField?.Stop();
        _swipeEnd?.Stop();
        ReleaseKeys();
        // 收掉一张，剩下的往下落（S9）
        if (Stack.Remove(this))
        {
            Layout();
        }

        if (Motion.Reduced || !_placed)
        {
            CloseNow();
            return;
        }

        // 卡片左边到了屏幕右边就算走了（mac 1d07ba73：整扇窗口出了屏，逐帧可能就不来了，停在那儿到不了终点）
        var right = Displays.MonitorBoundsAt(_baseX, (int)Math.Round(_y)).Right;
        _exit = (right - _baseX) / _scale;
        // 兜底：1.5 s 还没走完（帧不来了、屏幕睡了）照样关掉，卡片不会卡在屏外不关（mac 同）
        var fallback = DispatcherQueue.CreateTimer();
        fallback.Interval = TimeSpan.FromSeconds(1.5);
        fallback.IsRepeating = false;
        fallback.Tick += (_, _) =>
        {
            if (Moving.Contains(this))
            {
                CloseNow();
            }
        };
        fallback.Start();
        if (velocity is { } speed)
        {
            _offsetVelocity = Math.Max(speed, ShelfSwipe.MinFling);
            _horizontal = Horizontal.Flinging;
            _slideStart = Now;
        }
        else
        {
            _slideFrom = _offset;
            _slideStart = Now;
            _horizontal = Horizontal.Sliding;
        }

        Run();
    }

    /// <summary>当场关掉（改标注要开遮罩、截图自检）。</summary>
    private void CloseNow()
    {
        _leaving = true;
        _hideTimer.Stop();
        _keysTimerField?.Stop();
        _swipeEnd?.Stop();
        ReleaseKeys();
        Moving.Remove(this);
        try
        {
            AppWindow.Hide();
            Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }

        if (Stack.Remove(this))
        {
            Layout();
        }
    }

    // ---- 窗口位置的弹簧（PLAN-v42 R219，照 mac ShelfMover）：横扫松手后带着手速弹回、甩走接着手速出屏、关闭时滑出、叠放让位
    // 被一张张撞上去，都是逐帧挪窗口原点（不改大小）。全部停了就摘掉 CompositionTarget.Rendering。

    private enum Horizontal
    {
        Resting,
        Following,
        Returning,
        Flinging,
        Sliding,
    }

    /// <summary>横扫一格（WHEEL_DELTA 120）算多少 DIP。ponytail: 精确式触控板的横向滚动一下几到几十，按 120 ≈ 100 DIP 换算；方向待真机核（HANDTEST）。</summary>
    private const double WheelDip = 100.0 / 120;

    /// <summary>关闭、到点、被挤走往右滑出多久（mac 0.28 s 缓入）。</summary>
    private const double SlideSeconds = 0.28;

    private static readonly List<ScreenshotCard> Moving = new();
    private static bool _ticking;
    private static double _lastFrame;

    /// <summary>逐帧用的时刻（秒，Stopwatch；TickCount64 粒度约 15.6 ms，弹簧会一顿一顿）。</summary>
    private static double Now => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    private bool _placed;
    private bool _leaving;
    private int _baseX;
    private double _offset;
    private double _offsetVelocity;
    private Horizontal _horizontal;
    private double _exit;
    private double _slideFrom;
    private double _slideStart;
    private double _y;
    private double _yVelocity;
    private double _yTarget;
    private double _yFrom;
    private double _swipe;
    private readonly List<(double Time, double Distance)> _samples = new();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _swipeEnd;

    /// <summary>摆好（卡片出现、换了屏）：之前的动画都不要了。</summary>
    private void PlaceAt(int x, int y)
    {
        _baseX = x;
        _y = y;
        _yTarget = y;
        _yVelocity = 0;
        _offset = 0;
        _offsetVelocity = 0;
        _horizontal = Horizontal.Resting;
        _placed = true;
    }

    /// <summary>叠放让位：弹簧挪到 target（窗口顶边，物理像素），delay 秒后才动（一张接一张）；系统关了动画效果时直接到。</summary>
    private void MoveY(int target, double delay)
    {
        _yTarget = target;
        if (Motion.Reduced)
        {
            _y = target;
            _yVelocity = 0;
            ApplyPosition();
            return;
        }

        _yFrom = Now + delay;
        Run();
    }

    private void ApplyPosition()
        => AppWindow.Move(new PointInt32(_baseX + (int)Math.Round(_offset * _scale), (int)Math.Round(_y)));

    private void Run()
    {
        if (!Moving.Contains(this))
        {
            Moving.Add(this);
        }

        if (!_ticking)
        {
            _ticking = true;
            _lastFrame = Now;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private static void OnFrame(object? sender, object args)
    {
        var now = Now;
        var dt = Math.Clamp(now - _lastFrame, 0, 1.0 / 30);
        _lastFrame = now;
        foreach (var card in Moving.ToList())
        {
            if (!card.Step(now, dt))
            {
                Moving.Remove(card);
            }
        }

        if (Moving.Count == 0)
        {
            _ticking = false;
            CompositionTarget.Rendering -= OnFrame;
        }
    }

    /// <summary>走一帧；还在动交回 true。now 是秒。</summary>
    private bool Step(double now, double dt)
    {
        var moving = false;
        switch (_horizontal)
        {
            case Horizontal.Returning:
                var back = new ClotheslineMotion.Spring(_offset, _offsetVelocity);
                Integrate(ref back, dt, 0, ShelfSwipe.BackPeriod, ShelfSwipe.BackDamping);
                (_offset, _offsetVelocity) = (back.Value, back.Velocity);
                if (Math.Abs(_offset) < 0.3 && Math.Abs(_offsetVelocity) < 5)
                {
                    (_offset, _offsetVelocity, _horizontal) = (0, 0, Horizontal.Resting);
                }
                else
                {
                    moving = true;
                }

                break;
            case Horizontal.Flinging:
                _offsetVelocity += ShelfSwipe.FlingAcceleration * dt;
                _offset += _offsetVelocity * dt;
                if (_offset >= _exit)
                {
                    CloseNow();
                    return false;
                }

                moving = true;
                break;
            case Horizontal.Sliding:
                var t = (now - _slideStart) / SlideSeconds;
                if (t >= 1)
                {
                    CloseNow();
                    return false;
                }

                _offset = _slideFrom + (_exit - _slideFrom) * t * t;
                moving = true;
                break;
        }

        if (_y != _yTarget || _yVelocity != 0)
        {
            if (now >= _yFrom)
            {
                var stack = new ClotheslineMotion.Spring(_y, _yVelocity);
                Integrate(ref stack, dt, _yTarget, ShelfSwipe.StackPeriod, ShelfSwipe.StackDamping);
                (_y, _yVelocity) = (stack.Value, stack.Velocity);
                if (Math.Abs(_y - _yTarget) < 0.3 && Math.Abs(_yVelocity) < 5)
                {
                    (_y, _yVelocity) = (_yTarget, 0);
                }
            }

            moving |= _y != _yTarget || _yVelocity != 0;
        }

        ApplyPosition();
        return moving;
    }

    /// <summary>弹簧按 1/240 s 一小步走完 dt（同 ClotheslineMotion）。</summary>
    private static void Integrate(ref ClotheslineMotion.Spring spring, double dt, double target, double period, double damping)
    {
        var left = dt;
        while (left > 1e-9)
        {
            var h = Math.Min(ClotheslineMotion.Step, left);
            left -= h;
            spring.Advance(h, target, period, damping);
        }
    }

    // ---- 触控板横扫（mac swiped）：跟手往右 1:1、往左越拉越沉；Windows 的横向滚动没有「松手」那一下，停 120 ms 没有新的就算松手

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_root);
        if (!point.Properties.IsHorizontalMouseWheel || _leaving)
        {
            return;
        }

        e.Handled = true;
        var now = Now;
        // 一次新的横扫：卡片可能还在弹回的半路上，从它现在的位置接着跟
        if (_samples.Count == 0)
        {
            _swipe = ShelfSwipe.Unfollowed(_offset);
        }

        _swipe += point.Properties.MouseWheelDelta * WheelDip;
        _samples.Add((now, _swipe));
        _samples.RemoveAll(sample => now - sample.Time > 0.1);
        _horizontal = Horizontal.Following;
        _offset = ShelfSwipe.Followed(_swipe);
        _offsetVelocity = 0;
        ApplyPosition();
        if (_swipeEnd is null)
        {
            _swipeEnd = DispatcherQueue.CreateTimer();
            _swipeEnd.Interval = TimeSpan.FromSeconds(ShelfSwipe.EndAfter);
            _swipeEnd.IsRepeating = false;
            _swipeEnd.Tick += (_, _) => EndSwipe();
        }

        _swipeEnd.Stop();
        _swipeEnd.Start();
    }

    /// <summary>松手：拖过 50、或过 16 且手速到 500/秒就接着这个手速滑走，否则带着手速弹回（手速按最后一下往前 80 ms 算）。</summary>
    private void EndSwipe()
    {
        if (_samples.Count == 0 || _leaving)
        {
            return;
        }

        var velocity = ShelfSwipe.Velocity(_samples, _samples[^1].Time);
        var flung = ShelfSwipe.Flings(_swipe, velocity);
        _swipe = 0;
        _samples.Clear();
        if (flung)
        {
            Dismiss(velocity);
            return;
        }

        _horizontal = Horizontal.Returning;
        if (Motion.Reduced)
        {
            (_offset, _offsetVelocity, _horizontal) = (0, 0, Horizontal.Resting);
            ApplyPosition();
            return;
        }

        _offsetVelocity = velocity;
        Run();
    }
}
