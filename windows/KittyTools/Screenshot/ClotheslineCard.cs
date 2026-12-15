// 晾衣绳上挂着的一张（PLAN-v35 D4，照 mac Screenshot/ClotheslineView.swift 的 ClotheslineCard / CardMouse；PLAN-v42 R217 照 mac 重做第 2、3 批）：
// 一扇不透明的小窗，系统画的 DWM 圆角和阴影（同角落缩略图 ScreenshotCard；透明的大窗在用户的机器上是白的，MAC-DIFF）。
// 图是截图历史里那条的缩略图（<id>-t.png，和历史窗口同一份）；不是截图的左下角一枚 HUD 胶囊角标（长截图 / 录屏 / 录音 / GIF）。
// 弹簧夹、绳子画在盖在卡片上面的那层分层窗口里（ClotheslineLayer，块 4 复查 C1）；卡片在摆的时候，那层画它的快照转着摆
// （CaptureFaceAsync），这扇小窗按转过的形状裁小（Clip）、被快照整个盖住，点它照样点在这里。
// 悬停：右上角的图钉（固定 / 取消固定，mac cf6fd34f d1f37877）和 ✕ 从 0.6 弹到 1（系统关了动画效果时只出现），图不压暗（mac 第 2 批）；
// mac 的「放大 3%、阴影变深」做不到（窗口不能逐帧改大小）。
// 单击当场拷贝（不等双击间隔，mac 4e49d698；双击的第一下也拷了）、双击改标注（录制的是打开）、拖出去是一个文件、右键一整套菜单（ClotheslineLayout.Menu），
// 键盘 / 讲述人的上下文菜单键也弹这一套（mac 是读屏的自定义动作，WinUI 没有，块 4 复查 A11）。
// 拖进文件夹就取下（mac 第 3 批）：拖的都是拖出目录里另做的一份——截图是拷贝，录制在同一块盘上是硬链接（常数时间，mac 克隆，块 4 复查 C3），
// 许移动：放下后那一份不在了（被挪走、进了回收站）就取下（不只认报回来的「移动」：资源管理器同盘优化移动时可能报「没有」，块 4 复查 B2）。
// 录制在另一块盘上、做不了硬链接的拖原文件，只许拷贝，卡片留着。
// 键盘（Ctrl+C / Ctrl+S / Esc / 空格 / Backspace / Ctrl+Z）由 Clothesline 在指针停够时临时挂上。
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;

namespace KittyTools;

internal sealed partial class ClotheslineCard : Window
{
    private readonly ContentControl _host;
    private readonly Grid _root;
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly Border? _badge;
    /// <summary>
    /// 图钉和 ✕：外层管 XAML 的透明度过渡（淡入淡出），里面那一排做合成器的缩放——同一个元素设了 OpacityTransition 再拿它的合成器 Visual
    /// 是不允许的（GetElementVisual 抛「拒绝访问」，在计时器回调里就是整个程序崩掉；2026-12-12 核验时晾衣绳一收起就崩）。
    /// </summary>
    private readonly Grid _buttons;

    private readonly StackPanel _buttonRow;
    private readonly Button _keep;
    private readonly Button _close;
    private readonly double _widthDip;
    private readonly TaskCompletionSource _imageReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _kept;
    private Grid? _result;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _resultTimer;
    private ShotItem _item;
    private string? _dragCopy;
    private bool _clipped;
    private bool _frameOff;
    private bool _resultHeld;
    private SizeInt32 _clientSize;

    public ClotheslineCard(ShotItem item, bool kept)
    {
        _item = item;
        _kept = kept;
        _widthDip = ClotheslineLayout.CardWidth(item.PixelWidth, item.PixelHeight);
        _root = new Grid
        {
            // HUD 一律深色（同角落缩略图）
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            CanDrag = true,
        };
        _root.Children.Add(new FontIcon
        {
            Glyph = item.Kind == ShotKind.Audio ? Glyphs.Microphone : item.Kind == ShotKind.Video ? Glyphs.Play : Glyphs.Image,
            FontSize = 24,
            Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        });
        _root.Children.Add(_image);
        // 快照等图解出来再拍（CaptureFaceAsync），不然摆起来的是一张没图的底
        _image.ImageOpened += (_, _) => _imageReady.TrySetResult();
        _image.ImageFailed += (_, _) => _imageReady.TrySetResult();
        LoadThumbnail();

        if (item.Kind != ShotKind.Shot)
        {
            // 种类角标：HUD 胶囊（mac KindBadge：HUD 底、10 号半粗白字、左右 6 上下 2、没有外圈描边）
            _badge = new Border
            {
                Background = new SolidColorBrush(Theme.Shot.HudFill),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = ShotHistoryRules.Title(item.Kind),
                    FontSize = 10,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                },
            };
            _root.Children.Add(_badge);
        }

        // 右上角：图钉（左）和 ✕，隔 ButtonGap（mac buttonGap）
        _keep = RoundButton(kept ? Glyphs.Pinned : Glyphs.Pin);
        _keep.Click += (_, _) => Clothesline.Perform(_kept ? ShelfCommand.Unkeep : ShelfCommand.Keep, Item, this);
        _close = RoundButton(Glyphs.Close);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_close, T("取下"));
        ToolTipService.SetToolTip(_close, T("取下（还在截图历史里）"));
        _close.Click += (_, _) => Clothesline.Perform(ShelfCommand.Unpeg, Item, this);
        UpdateKeepButton();
        _buttonRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = ClotheslineLayout.ButtonGap,
            Children = { Outlined(_keep), Outlined(_close) },
        };
        _buttons = new Grid
        {
            Margin = new Thickness(ClotheslineLayout.CloseInset),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
            Children = { _buttonRow },
        };
        _root.Children.Add(_buttons);

        _root.PointerEntered += (_, _) =>
        {
            SetHover(true);
            Clothesline.Hovered(this, true);
        };
        _root.PointerExited += (_, _) =>
        {
            SetHover(false);
            Clothesline.Hovered(this, false);
        };
        // 点了一张卡：系统把这扇小窗提到最上面，绳子、夹子那一层再提回它上面
        _root.PointerPressed += (_, _) => ClotheslineLayer.Raise();
        // 单击当场拷贝（mac 4e49d698：等双击间隔的话提示晚半秒）；双击的第一下也拷了，剪贴板里多这张图不碍事
        _root.Tapped += (_, e) =>
        {
            // 点了卡片：开着的大图先收（mac 点外面就收）
            ClotheslinePreview.Close();
            if (e.OriginalSource is DependencyObject source && IsInside(source, _buttons))
            {
                return;
            }

            Clothesline.Perform(ShelfCommand.Copy, Item, this);
        };
        _root.DoubleTapped += (_, _) =>
            Clothesline.Perform(ShotHistoryRules.IsRecording(Item.Kind) ? ShelfCommand.Open : ShelfCommand.Edit, Item, this);
        _root.RightTapped += (_, e) =>
        {
            ShowMenu(e.GetPosition(_root));
            e.Handled = true;
        };
        _root.DragStarting += OnDragStarting;
        _root.DropCompleted += OnDropCompleted;
        // 读屏：整张一个元素、读「种类，时间 · 尺寸 · 来源」（mac kind.title + caption）；上下文菜单键弹右键那一套（mac 的自定义动作）
        _host = new ContentControl
        {
            Content = _root,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        _host.ContextRequested += (_, e) =>
        {
            ShowMenu(null);
            e.Handled = true;
        };
        UpdateName();
        Content = _host;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        // 窗口 = 客户区（2026-12-12 用户真机：图片外面多一圈框）：以前留着系统的细边框，客户区比窗口小一圈（100% 下右 16、下 8），
        // 图只铺在客户区，DWM 的细边和阴影却按整扇窗口画，图外面空着一圈透明的；竖图的卡还被顶层窗口的最小宽（约 136）撑宽。
        // 改成没有系统边框（带边框的窗口 WinUI 还有约 70 的最小宽，便签药丸 PLAN-v16 V1 查过）、去掉非客户区、放开最小宽（NoteDeckTiny），
        // DWM 的 8 圆角、阴影、细边照画，正好贴着图。
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Title = T("{0} 晾衣绳", Paths.ProductName);
        NoteDeckTiny.Allow(Hwnd, frameless: true);
        var round = 2; // DWMWCP_ROUND
        DwmSetWindowAttribute(Hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        var rendered = 2; // DWMNCRP_ENABLED：没有系统边框也照样画圆角、细边和阴影（摆的时候 DrawFrame 关、摆完开回这个）
        DwmSetWindowAttribute(Hwnd, 2 /* DWMWA_NCRENDERING_POLICY */, ref rendered, sizeof(int));
        SetWindowPos(Hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020 /* NOSIZE NOMOVE NOZORDER NOACTIVATE FRAMECHANGED */);
        FrameX = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
        FrameY = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        ExcludeFromCapture();
    }

    /// <summary>挂的是历史里的哪一条（改了标注、存过之后 Clothesline 换成历史里最新的那份）。</summary>
    public ShotItem Item
    {
        get => _item;
        set
        {
            _item = value;
            UpdateName();
        }
    }

    public int FrameX { get; }

    public int FrameY { get; }

    /// <summary>卡片该多大（Resize 要的客户区，物理像素；--clothesline-screen-test 拿它和窗口实际多大比）。</summary>
    public SizeInt32 CardSize => _clientSize;

    public IntPtr Hwnd => WinRT.Interop.WindowNative.GetWindowHandle(this);

    /// <summary>右键菜单开着（Clothesline 这时不收起：菜单会伸到卡片外面）。</summary>
    public bool MenuOpen { get; private set; }

    /// <summary>客户区多大（物理像素）。</summary>
    public void Resize(int width, int height)
    {
        _clientSize = new SizeInt32(width, height);
        var size = new SizeInt32(width + FrameX, height + FrameY);
        if (AppWindow.Size.Width != size.Width || AppWindow.Size.Height != size.Height)
        {
            AppWindow.Resize(size);
        }
    }

    /// <summary>挪到这个位置（物理像素，客户区左上）：逐帧调，位置没变不动。</summary>
    public void MoveTo(int x, int y)
    {
        var position = new PointInt32(x, y);
        if (AppWindow.Position.X != position.X || AppWindow.Position.Y != position.Y)
        {
            AppWindow.Move(position);
        }
    }

    /// <summary>露出来但不抢前台。</summary>
    public void Show() => AppWindow.Show(activateWindow: false);

    /// <summary>
    /// 新露出来的那张到了它那块屏上再按要的大小摆一次（块 4 复查 B9，同 StatusScreenPanel.PlaceAgain）：建在另一块缩放不同的屏上时，
    /// 第一次挪过来会碰上 WM_DPICHANGED，大小被按两块屏的缩放比改掉；这时已经在这块屏上了，再摆不再变。
    /// </summary>
    public void PlaceAgain()
    {
        if (_clientSize.Width > 0)
        {
            AppWindow.Resize(new SizeInt32(_clientSize.Width + FrameX, _clientSize.Height + FrameY));
        }
    }

    /// <summary>
    /// 裁这扇小窗（物理像素，相对窗口左上）：polygon 是转过的卡片往里收一点的那一圈（摆的时候被分层窗口里的快照整个盖住，
    /// 裁掉的角不露出来、点不到）；top 是这一行以上不要（出来 / 收起时露在工作区上面的那一截，块 4 复查 C11）。都没有就不裁。
    /// </summary>
    public unsafe void Clip(Point32[]? polygon, int? top)
    {
        // 摆的时候 DWM 不画这扇的细边和阴影：窗口裁成了转过的形状，DWM 照旧按没转的矩形画，转着的快照外面露出一圈直的框，
        // 摆完（一两秒）才没（2026-12-12 用户真机「外边框超出了图片，过一会儿才消失」）。快照自己带着投影和细边
        DrawFrame(polygon is null);
        if (polygon is null && top is null)
        {
            if (_clipped)
            {
                SetWindowRgn(Hwnd, IntPtr.Zero, true);
                _clipped = false;
            }

            return;
        }

        var size = AppWindow.Size;
        IntPtr region;
        if (polygon is null)
        {
            region = CreateRectRgn(0, 0, size.Width, size.Height);
        }
        else
        {
            fixed (Point32* points = polygon)
            {
                region = CreatePolygonRgn(points, polygon.Length, 2 /* WINDING */);
            }
        }

        if (region == IntPtr.Zero)
        {
            return;
        }

        if (top is { } cut)
        {
            var keep = CreateRectRgn(0, Math.Max(0, cut), size.Width, size.Height);
            CombineRgn(region, region, keep, 1 /* RGN_AND */);
            DeleteObject(keep);
        }

        // 交给系统之后归它管；没交成自己删
        if (SetWindowRgn(Hwnd, region, true) == 0)
        {
            DeleteObject(region);
        }

        _clipped = true;
    }

    /// <summary>
    /// 露出来之前先整个藏着（截完图飞过来的那张，2026-12-15：窗口要先露面才读得进缩略图、拍得了摆的快照，落到那一帧才露）：
    /// 区域是空的（看不见、点不到）、DWM 不画外框；下一次 Clip 换掉。
    /// </summary>
    public void Conceal()
    {
        DrawFrame(false);
        var region = CreateRectRgn(0, 0, 0, 0);
        if (region != IntPtr.Zero && SetWindowRgn(Hwnd, region, true) == 0)
        {
            DeleteObject(region);
        }

        _clipped = true;
    }

    /// <summary>
    /// DWM 画不画这扇窗口的圆角细边和阴影（非客户区渲染开 / 关）。关着的时候每次都再设一遍（摆的时候逐帧调）：刚建好、第一次露出来的
    /// 那扇设了以后又被设回去过，转着的快照外面照样露一圈直框（逐帧自检量到第一张卡挂上来那次 18 帧）；开回来只在状态变了时设。
    /// </summary>
    private void DrawFrame(bool on)
    {
        if (on && !_frameOff)
        {
            return;
        }

        _frameOff = !on;
        // 打开时不能还原成「按窗口样式」：这扇没有系统边框，按样式 DWM 只画细边、不画阴影
        var policy = on ? 2 /* DWMNCRP_ENABLED */ : 1 /* DWMNCRP_DISABLED */;
        DwmSetWindowAttribute(Hwnd, 2 /* DWMWA_NCRENDERING_POLICY */, ref policy, sizeof(int));
        // Windows 11 那圈 1 像素细边另算：新建的窗口第一次摆的时候关了非客户区渲染它还在，颜色设成「不画」
        var border = on ? unchecked((int)0xFFFFFFFF) /* DWMWA_COLOR_DEFAULT */ : unchecked((int)0xFFFFFFFE) /* DWMWA_COLOR_NONE */;
        DwmSetWindowAttribute(Hwnd, 34 /* DWMWA_BORDER_COLOR */, ref border, sizeof(int));
    }

    /// <summary>
    /// 这张卡此刻的样子（BGRA 预乘、物理像素）：分层窗口拿它转着画（摆、取下往下坠）。等缩略图解出来（最多 0.4 秒）再拍；
    /// 拍不成交回 null（那次就不转，照旧是这扇小窗）。
    /// </summary>
    public async Task<(byte[] Pixels, int Width, int Height)?> CaptureFaceAsync()
    {
        try
        {
            await Task.WhenAny(_imageReady.Task, Task.Delay(400));
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(_root);
            var pixels = await bitmap.GetPixelsAsync();
            return bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0 ? (pixels.ToArray(), bitmap.PixelWidth, bitmap.PixelHeight) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.face-capture-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>屏幕上这一点（物理像素）在不在这张卡上。</summary>
    public bool Contains(int x, int y)
        => x >= AppWindow.Position.X && x < AppWindow.Position.X + AppWindow.Size.Width &&
           y >= AppWindow.Position.Y && y < AppWindow.Position.Y + AppWindow.Size.Height;

    /// <summary>
    /// 挂上去那一下右上角弹出的结果角标（mac ClotheslineView 的 badge，b489ebd7）：拷贝的是 22 的强调色圆 + ✓，存过的是高 22 的胶囊
    /// 文件夹 + 文件夹名（资源管理器里的名字：「桌面」不是「Desktop」，块 4 复查 A20）；投影 black 0.25、半径 3、往下 1（mac FlyCard）；
    /// 从 0.4 弹到 1（pop）、淡入，停 1.3 s 淡掉。离右上各 6（mac 伸出卡片，不透明窗口画不出去）。
    /// 悬停出图钉和 ✕ 时先藏起来（都在右上）。系统关了动画效果时只淡入淡出。
    /// hold：挂上来那一下要摆（Clothesline）——角标直接出来（不弹、不淡入），好一起拍进摆的快照里、跟着卡片一起摆；摆完
    /// （ReleaseResult）再算 1.3 秒，最多等 4 秒。
    /// </summary>
    public void ShowResult(string? savedPath, bool hold = false)
    {
        if (_result is not null)
        {
            _root.Children.Remove(_result);
        }

        var accent = Theme.Shot.Accent;
        var on = new SolidColorBrush(Theme.Shot.OnAccent);
        UIElement content = new FontIcon
        {
            Glyph = Glyphs.Check, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = on,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        if (savedPath is { Length: > 0 })
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(new FontIcon { Glyph = Glyphs.Folder, FontSize = 11, Foreground = on });
            var folder = Path.GetDirectoryName(savedPath) is { Length: > 0 } directory ? ShellIcons.DisplayName(directory) : string.Empty;
            if (folder.Length > 0)
            {
                row.Children.Add(new TextBlock
                {
                    Text = folder, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = on,
                    MaxWidth = Math.Max(40, _widthDip - 40), TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            content = row;
        }

        var badge = new Border
        {
            Height = 22,
            MinWidth = 22,
            Padding = savedPath is { Length: > 0 } ? new Thickness(8, 0, 8, 0) : new Thickness(0),
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(accent),
            Child = content,
        };
        // 垫一块同样大小的黑圆角矩形给投影当形状（同角落缩略图的角标）
        var shape = new Microsoft.UI.Xaml.Shapes.Rectangle { RadiusX = 11, RadiusY = 11, Fill = new SolidColorBrush(Microsoft.UI.Colors.Black) };
        // 外层管淡掉（XAML 的透明度过渡），里面那一层做弹出来的缩放（同 _buttons：一个元素不能两样都用）
        var pop = new Grid { Children = { shape, badge } };
        var holder = new Grid
        {
            Margin = new Thickness(6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(0.12) },
            Children = { pop },
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(holder, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        ScreenshotCard.AddShadow(shape);
        _result = holder;
        _root.Children.Add(holder);
        _resultHeld = hold;
        if (!hold)
        {
            if (!Motion.Reduced)
            {
                pop.Loaded += (_, _) =>
                {
                    var visual = ElementCompositionPreview.GetElementVisual(pop);
                    visual.CenterPoint = new Vector3((float)(pop.ActualWidth / 2), (float)(pop.ActualHeight / 2), 0);
                    visual.Scale = new Vector3(0.4f, 0.4f, 1);
                    Motion.Zoom(pop, 1f, MotionCurve.Pop);
                };
            }

            Motion.Appear(pop);
        }

        _resultTimer ??= CreateResultTimer();
        _resultTimer.Stop();
        _resultTimer.Interval = TimeSpan.FromMilliseconds(hold ? 4000 : 1300);
        _resultTimer.Start();
    }

    /// <summary>挂上来那一下摆完了：拍进快照里的结果角标从这时起再停 1.3 秒淡掉。</summary>
    public void ReleaseResult()
    {
        if (!_resultHeld || _resultTimer is null)
        {
            return;
        }

        _resultHeld = false;
        _resultTimer.Stop();
        _resultTimer.Interval = TimeSpan.FromMilliseconds(1300);
        _resultTimer.Start();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateResultTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(1300);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            if (_result is not null)
            {
                _result.Opacity = 0;
            }
        };
        return timer;
    }

    /// <summary>改完标注、缩略图重做好了：重读（BitmapImage 按地址缓存，换一个实例、不用缓存）。</summary>
    public void LoadThumbnail()
    {
        var path = ShotHistory.ThumbnailPath(Item.Id);
        _image.Source = File.Exists(path)
            ? new BitmapImage
            {
                DecodePixelType = DecodePixelType.Logical,
                DecodePixelWidth = (int)Math.Ceiling(_widthDip),
                CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                UriSource = new Uri(path),
            }
            : null;
    }

    /// <summary>固定着的（夹子深灰由 Clothesline 画；这里换图钉的样子）。</summary>
    public bool Kept => _kept;

    /// <summary>固定 / 取消固定：图钉换成实心 / 空心（mac pin.fill / pin）。</summary>
    public void SetKept(bool kept)
    {
        _kept = kept;
        UpdateKeepButton();
    }

    /// <summary>
    /// 悬停：图钉和 ✕ 从 0.6 弹到 1、淡入，移开缩回 0.6、淡出（mac .transition(.scale(0.6).combined(with: .opacity))）；
    /// 种类角标、结果角标让出来；图不压暗。系统关了动画效果时只淡入淡出。
    /// </summary>
    public void SetHover(bool on)
    {
        _buttons.IsHitTestVisible = on;
        _buttons.Opacity = on ? 1 : 0;
        if (_badge is not null)
        {
            _badge.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        }

        if (on && _result is not null)
        {
            _result.Opacity = 0;
        }

        if (!Motion.Reduced && _buttonRow.ActualWidth > 0)
        {
            var visual = ElementCompositionPreview.GetElementVisual(_buttonRow);
            visual.CenterPoint = new Vector3((float)_buttonRow.ActualWidth, 0, 0);
            if (on)
            {
                visual.Scale = new Vector3(0.6f, 0.6f, 1);
            }

            Motion.Zoom(_buttonRow, on ? 1f : 0.6f, MotionCurve.Glide);
        }
    }

    public void CloseCard()
    {
        _resultTimer?.Stop();
        try
        {
            AppWindow.Hide();
            Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }
    }

    private static bool IsInside(DependencyObject source, DependencyObject container)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, container))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>右上角的一颗圆钮（同角落缩略图的 22 圆钮：HUD 底、内圈 HudStroke，外圈 0.5 黑另套一层 Outlined）：悬停、按下的底照旧是 HUD 底。</summary>
    private static Button RoundButton(string glyph)
    {
        var size = ClotheslineLayout.CloseSide - 1;
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 10 },
            Width = size,
            Height = size,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(size / 2),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Background = new SolidColorBrush(Theme.Shot.HudFill),
            Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
        };
        // mac 的圆钮悬停不变色
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudFill);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Theme.Shot.HudFill);
        button.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudLabel);
        button.Resources["ButtonForegroundPressed"] = new SolidColorBrush(Theme.Shot.HudSecondaryLabel);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Theme.Shot.HudStroke);
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Theme.Shot.HudStroke);
        return button;
    }

    /// <summary>外圈 0.5 黑（mac HUD.outerStroke）套在圆钮外面。</summary>
    private static Border Outlined(Button button) => new()
    {
        Width = ClotheslineLayout.CloseSide,
        Height = ClotheslineLayout.CloseSide,
        CornerRadius = new CornerRadius(ClotheslineLayout.CloseSide / 2),
        BorderThickness = new Thickness(0.5),
        BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
        Child = button,
    };

    /// <summary>图钉跟着固没固定换（实心 = 固定着）；名字、提示说点了会怎样。</summary>
    private void UpdateKeepButton()
    {
        if (_keep.Content is FontIcon icon)
        {
            icon.Glyph = _kept ? Glyphs.Pinned : Glyphs.Pin;
        }

        var title = ClotheslineLayout.Title(_kept ? ShelfCommand.Unkeep : ShelfCommand.Keep);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_keep, title);
        ToolTipService.SetToolTip(_keep, title);
    }

    /// <summary>读屏的名字（mac item.kind.title + 逗号 + ShotHistoryModel.caption）：种类，时间 · 尺寸 · 来源。</summary>
    private void UpdateName()
    {
        if (_host is not null)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                _host, T("{0}，{1}", ShotHistoryRules.Title(_item.Kind), ShotHistoryWindow.Caption(_item)));
        }
    }

    /// <summary>右键 / 上下文菜单键：at 是右键点的地方（键盘弹的没有，挂在卡片上）。</summary>
    private void ShowMenu(Windows.Foundation.Point? at)
    {
        ClotheslinePreview.Close();
        var shots = Clothesline.PeggedShots().Count;
        var menu = new MenuFlyout();
        var groups = ClotheslineLayout.Menu(
            Item.Kind, Item.SavedPath is { Length: > 0 }, Features.IsOn(Feature.Screenshot), shots, Clothesline.IsKept(Item.Id),
            CompressionRules.IsCompressed(Item.FilePath));
        foreach (var group in groups)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            foreach (var command in group)
            {
                // 转成 GIF、压缩、修剪都不置灰（同 mac：同一段正忙时点了说「这一段还没做完」，PLAN-v43）
                var entry = new MenuFlyoutItem { Text = ClotheslineLayout.Title(command, shots) };
                // 危险项（从历史里删掉）用危险色，同截图历史的右键菜单
                if (command == ShelfCommand.Forget)
                {
                    entry.Foreground = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
                }

                entry.Click += (_, _) => Clothesline.Perform(command, Item, this);
                menu.Items.Add(entry);
            }
        }

        menu.Opened += (_, _) => MenuOpen = true;
        menu.Closed += (_, _) => MenuOpen = false;
        if (at is { } point)
        {
            menu.ShowAt(_root, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = point });
        }
        else
        {
            menu.ShowAt(_root);
        }
    }

    /// <summary>
    /// 拖出去：拖出去的那一份（截图按设置的格式现做、存过的给存的那个；录制的就是那个文件），同截图历史（REVIEW R11：deferral + await）。
    /// 每次另做一份放在拖出目录里、许移动：截图拷一份；录制做硬链接（同一块盘上常数时间，几百 MB 也不用拷；挪走、删掉的只是这个链接，
    /// 原来的录像还在）。录制在另一块盘上做不了硬链接的，拖原文件、只许拷贝。
    /// </summary>
    private async void OnDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        ClotheslinePreview.Close();
        _dragCopy = null;
        var deferral = args.GetDeferral();
        try
        {
            if (await ShotHistoryWindow.DragFileAsync(Item) is not { } path)
            {
                args.Cancel = true;
                return;
            }

            var folder = Path.Combine(ScreenshotOutput.TempFolder, "clothesline", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var copy = Path.Combine(folder, Path.GetFileName(path));
            var movable = true;
            if (!ShotHistoryRules.IsRecording(Item.Kind))
            {
                File.Copy(path, copy);
            }
            else if (!CreateHardLink(copy, path, IntPtr.Zero))
            {
                // ponytail: 不同的盘做不了硬链接，拖原文件只许拷贝（mac 克隆不了时同样）；要也许移动就得整份拷一遍
                movable = false;
            }

            if (movable)
            {
                path = copy;
                _dragCopy = copy;
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new[] { file });
            args.AllowedOperations = movable ? DataPackageOperation.Copy | DataPackageOperation.Move : DataPackageOperation.Copy;
            // 不指定想要哪种：资源管理器在同一块盘上默认移动；聊天程序照它自己的（指定 Move 的话有的会照着报移动，卡片被误取下）
            args.Data.RequestedOperation = movable ? DataPackageOperation.None : DataPackageOperation.Copy;
            args.Data.Properties.Title = Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.drag-failed {ex.GetType().Name}");
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>
    /// 放下了：拖出去的那一份被挪走了（拖进文件夹、回收站）就取下（还在历史里，能 Ctrl+Z 挂回，mac 第 3 批）。报回来的是「移动」算，
    /// 报的不是、但那一份已经不在了也算（资源管理器同盘优化移动时 DoDragDrop 可能报「没有」，真结果只在它自己的 Performed DropEffect 里）。
    /// </summary>
    private void OnDropCompleted(UIElement sender, DropCompletedEventArgs args)
    {
        var copy = _dragCopy;
        _dragCopy = null;
        if (args.DropResult == DataPackageOperation.Move || (copy is not null && !File.Exists(copy)))
        {
            Log.Info("clothesline.dragged-away");
            Clothesline.Unpeg(Item.Id, undoable: true);
        }
    }

    /// <summary>录屏时不把它录进去（同角落缩略图 R12；截图自检用 KITTY_HUD_CAPTURE=1 放开）。</summary>
    private void ExcludeFromCapture()
    {
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") == "1")
        {
            return;
        }

        if (!SetWindowDisplayAffinity(Hwnd, 0x11))
        {
            Log.Warn($"clothesline.affinity-failed {Marshal.GetLastWin32Error()}");
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string link, string existing, IntPtr security);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial IntPtr CreatePolygonRgn(Point32* points, int count, int mode);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [LibraryImport("gdi32.dll")]
    private static partial int CombineRgn(IntPtr destination, IntPtr first, IntPtr second, int mode);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);
}

/// <summary>一个点（物理像素，Win32 POINT）。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Point32
{
    public int X;
    public int Y;

    public Point32(int x, int y)
    {
        X = x;
        Y = y;
    }
}
