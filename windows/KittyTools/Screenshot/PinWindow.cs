// 钉图：截完的图钉在屏幕上（无边框、置顶、可拖、滚轮 10%–500%、双击 / Esc 关闭）。
// Ctrl+C 拷贝、Ctrl+S 存储、Ctrl+Shift+S 另存为、O 识字并拷贝、Ctrl+0 原始大小、Ctrl+W 关闭；右键菜单同这些（同 mac PinPanel，REVIEW R97）。
// 钉图上的字能直接拖选（PLAN-v26 S8，设置 › 截图「钉图上的字可以直接选」）：指针第一次停够 0.3 秒时在后台识字，字上按下拖选、Ctrl+C 拷选中的、
// Ctrl+A 全选、右键翻译 / 搜索 / 查词；空白处照旧拖着挪，按住 Alt 在哪都能挪。
// 缩放（PLAN-v29 S6，mac 8ce1d977，换成 Windows 的手势）：滚轮、触控板捏合（到这里是 Ctrl + 滚轮）以钉图中心缩放，触控板两指滑不缩放；
// Alt + 滚轮调透明度（一格 10%，Core PinWheel）；Ctrl+= / Ctrl+-（含小键盘）放大 / 缩小一档 1.25，右键菜单里也有。
// 右键「共享…」（S4）给一张图（按设置存成 PNG / JPG）；存储、另存为、拷贝、共享按 100% 存时用钉图所在那块屏的缩放（S5）。
// 样子对齐 mac（PLAN-v42）：窗口圆角（DWM 的 8）、右上四颗分开的 22 圆钮「缩小 / 放大 / 透明度 / 关闭」（mac d33f60f4；HUD 底、
// 外圈 0.5 黑描边、间距 6、离角 6，钉图小于 64 × 34 不出，窄于 118 DIP 只留后两颗；按下缩到 0.90），缩放 / 调透明度时正中一枚
// 「N%」「透明度 N%」的 HUD（一下子出来，0.7 s 后淡出）；滚轮一格 ×1.083、Alt + 滚轮一格 5%（小增量照加），滚轮缩放以鼠标为中心、
// 圆钮缩放以右上角，宽高都不小于 24 DIP，大小按 DIP 算（拖到缩放不同的屏上不跳，复查 B4）；认出了字时右键有「全选文字」。
// 键盘（复查 A4，mac 2d657f50）：钉上时不抢前台；指针停 0.3 s、最近 1 秒没打字、键盘不在本程序别的窗口里时临时挂上钉图的键
// （RegisterHotKey，同晾衣绳），移开、点了钉图（它到前台、KeyDown 接）、按了别的键、划词发合成 Ctrl+C 之前撤。
// PLAN-v50（mac 0.11.0 补的 d33f60f4 → c4345255）：连续缩放从没取整的框接着算、不往一边漂（PinFrame.Zoomed）；换大小之前先按新的宽高把
// 圆钮摆好，不晚一帧跳；在指针底下变大小时系统误报的「离开」不当真（真的光标还压在这张上就不算）；字上双击选词、空白处双击才关；
// 选字的状态和截图框选共用 Core 的 TextPicker。调透明度是整扇窗口淡下去、透得出底下的东西（WS_EX_LAYERED，PLAN-v42 B1；原来只把图调淡、
// 底是黑的）。没地方可回的（剪贴板内容、那块屏拔掉了）钉在鼠标那块屏正中、和已有的错开（PinHost.Centered）。
// 开多大照 mac restoredFrame（Core PinFrame）：图的比例和选区不同（长截图、带阴影的窗口截图）时按图的比例开，不压扁；
// 带阴影的窗口截图只显示中间的窗口本体（复查 B5：钉图窗口不透明，画好的阴影透不出底下，换成系统的阴影和圆角），拷贝、存储照旧是整张。
// PLAN-v65（mac 0.12.1）：出现、关掉、放回、按键缩放的动画，隐藏边框和阴影，拖边拖角，方向键，A 标注——都在 PinWindow.Frame.cs。
using KitTools = KittyTools;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal sealed partial class PinWindow : Window
{
    /// <summary>钉着的这张（标注过的是标好的）。</summary>
    private byte[] _png;
    /// <summary>显示、选字用的那一张：平常就是 _png；带阴影的窗口截图是去掉四周阴影边的窗口本体（B5）。</summary>
    private byte[] _shown;
    /// <summary>带阴影的窗口截图四周各多少像素的阴影边（0 = 不是；标注时裁过的当普通图）。</summary>
    private int _shadow;
    private Task _loaded;
    /// <summary>钉上时的窗口（客户区，物理像素）：PinFrame.Restored 按图的比例重算过的。</summary>
    private readonly PixelBounds _origin;
    /// <summary>钉上时的大小（DIP，mac 的点）：缩放的基准，拖到缩放不同的屏上也按它算（B4）。标注时裁过的换成裁好的大小。</summary>
    private (double Width, double Height) _baseDip;
    private readonly CursorHost _root;
    private readonly Image _image;
    /// <summary>选中的字的高亮（一行一块，PinTextSelection.Boxes）。</summary>
    private readonly Canvas _marks = new() { IsHitTestVisible = false };
    /// <summary>认出来的字和选中的哪一段（原图像素；和截图框选共用，PLAN-v50）。</summary>
    private readonly TextPicker _picker = new();
    /// <summary>认过没有（认不了的下次进来再试）、正在认。</summary>
    private bool _read;
    private bool _reading;
    /// <summary>左键按在字上还没松。</summary>
    private bool _selecting;
    private readonly StackPanel _hover;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer _hoverTimer = null!;
    /// <summary>圆钮栏的淡入淡出（进 0.12、出 0.10，换方向前改时长）。</summary>
    private readonly ScalarTransition _hoverFade = new() { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) };
    /// <summary>缩小、放大两颗：窄于 118 DIP 时收起，只留透明度、关闭（mac zoomButtonsWidth）。</summary>
    private FrameworkElement[] _zoomButtons = Array.Empty<FrameworkElement>();
    /// <summary>指针在钉图上（拿键盘的条件之一）。</summary>
    private bool _hovering;
    /// <summary>系统报了「离开」、真的光标却还压在这张上：隔一会儿看一眼，真走了再收（MovedAway）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _leaveTimer;
    private bool _closed;
    /// <summary>停在上面没拿成键盘（正在别处打字）时隔一会儿再看（mac 每隔 dwell 0.4 s）。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _keyTimer;
    /// <summary>图的不透明度 0.1–1（PLAN-v9 S10：滑块 10–100%，同 mac PinPanel；以前四档循环）。</summary>
    private double _opacity = 1;
    private readonly HWND _hwnd;
    private double _scale = 1;
    private bool _dragging;
    private (int Left, int Top, int Width, int Height) _inset;

    /// <summary>
    /// 图（客户区）现在的中心，物理像素：窗口的位置去掉系统细边框（_inset）。PinHost.Centers 用（PLAN-v45 复查 A17），只读。
    /// 带阴影边的窗口截图（_shadow，PLAN-v42）四周一样宽，中心不变。
    /// </summary>
    public (int X, int Y) ImageCenter
    {
        get
        {
            var position = AppWindow.Position;
            var size = AppWindow.Size;
            return (position.X + _inset.Left + (size.Width - _inset.Width) / 2, position.Y + _inset.Top + (size.Height - _inset.Height) / 2);
        }
    }

    public PinWindow(byte[] png, PixelBounds origin, int shadowMargin = 0)
    {
        MemoryProbe.Watch(this);
        _png = png;
        _shown = png;
        var pixels = PngInfo.Size(png) ?? (origin.Width, origin.Height);
        _shadow = shadowMargin > 0 && pixels.Width > 2 * shadowMargin && pixels.Height > 2 * shadowMargin ? shadowMargin : 0;
        var display = Displays.AtPoint((origin.Left + origin.Right) / 2, (origin.Top + origin.Bottom) / 2);
        var frame = PinFrame.Restored(
            pixels.Width - 2 * _shadow, pixels.Height - 2 * _shadow, origin.Left, origin.Top, origin.Width, origin.Height, display.Work);
        _origin = new PixelBounds(frame.Left, frame.Top, frame.Left + frame.Width, frame.Top + frame.Height);
        var dip = display.Scale <= 0 ? 1 : display.Scale;
        _baseDip = (_origin.Width / dip, _origin.Height / dip);
        _root = new CursorHost
        {
            Background = new SolidColorBrush(Colors.Black),
            IsTabStop = true,
            RequestedTheme = Theme.ElementTheme,
        };
        // 窗口已经按图的比例开（PinFrame）：UniformToFill 不压扁，取整差的那不到一个像素裁掉、不留黑边（B5）
        _image = new Image { IsHitTestVisible = false, Stretch = Stretch.UniformToFill };
        _root.Children.Add(_image);
        _root.Children.Add(_marks);
        _root.SizeChanged += (_, _) =>
        {
            DrawSelection();
            UpdateZoomButtons(_root.ActualWidth);
        };
        _hover = BuildHoverBar();
        _root.Children.Add(_hover);
        Content = _root;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        // 没有系统边框，圆角、细边、阴影单独让 DWM 画（PrepareFrame）
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Title = T("{0} 钉图", Paths.ProductName);
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        _frames = new FrameSpring(progress => Land(PinFrame.Lerp(_from, _to, progress)));
        PrepareFrame();
        // 读屏（复查 A11，mac accessibilityLabel / Value）：整张一个元素「钉图」，状态里是大小和透明度
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_root, L10n.Id("shot.pin.name", "钉图"));
        UpdateAutomation();

        _root.PointerPressed += OnPressed;
        _root.PointerMoved += OnMoved;
        _root.PointerReleased += OnReleased;
        _root.PointerCaptureLost += (_, _) => EndDrag();
        _root.PointerWheelChanged += OnWheel;
        _root.PointerEntered += (_, _) =>
        {
            _hovering = true;
            if (_read && !SettingsService.Current.PinSelectsText)
            {
                // 设置里把选字关了：再停上来就摘掉认出来的字，下次打开再认（mac startText）
                _read = false;
                _picker.Load(Array.Empty<OcrLine>());
                DrawSelection();
            }
        };
        _root.PointerExited += (_, e) => MovedAway(e);
        _root.KeyDown += OnKeyDown;
        _root.RightTapped += (_, e) =>
        {
            ShowMenu(e.GetPosition(_root));
            e.Handled = true;
        };
        // 上下文菜单键、Shift+F10 弹同一份（mac 的读屏自定义动作）
        _root.ContextRequested += (_, e) =>
        {
            ShowMenu(null);
            e.Handled = true;
        };
        KeyActivity.Watch(this, true);
        KeyActivity.Released += ReleaseKeys;
        WindowRelease.OnClosed(this, () =>
        {
            // 内容拆掉之前当场藏起来、不走系统收窗口的动画：不然那 130 ms 缩下去的是一块空窗口（浅色白、深色先黑一帧再灰，WindowReveal）
            WindowReveal.HideNow(this);
            _closed = true;
            _frames.Stop();
            ReleaseKeys();
            KeyActivity.Released -= ReleaseKeys;
            KeyActivity.Watch(this, false);
        });

        _loaded = LoadImageAsync();
        // 先摆一次量客户区差多少（去掉了边框应该是 0；去不掉的系统上照旧加回窗口），让客户区（图）正好落在 origin、一像素对一像素。
        // 以前图被压进小一圈的客户区：普通钉图糊一点、偏几个像素，细长的长截图钉图横向压了约 8%（PLAN-v11 M1 真屏上量的）。
        AppWindow.MoveAndResize(new RectInt32(_origin.Left, _origin.Top, _origin.Width, _origin.Height));
        _inset = ClientInset();
        AppWindow.MoveAndResize(new RectInt32(
            _origin.Left - _inset.Left, _origin.Top - _inset.Top, _origin.Width + _inset.Width, _origin.Height + _inset.Height));
        UpdateZoomButtons(_baseDip.Width);
        HidesFrame = SettingsService.Current.PinHidesFrame;
    }

    /// <summary>客户区相对窗口的左上偏移，和窗口比客户区多出的宽高（物理像素）。</summary>
    private unsafe (int Left, int Top, int Width, int Height) ClientInset()
    {
        if (!PInvoke.GetWindowRect(_hwnd, out var window) || !PInvoke.GetClientRect(_hwnd, out var client))
        {
            return default;
        }

        var corner = new System.Drawing.Point(0, 0);
        PInvoke.ClientToScreen(_hwnd, &corner);
        return (corner.X - window.left, corner.Y - window.top,
            Math.Max(0, window.right - window.left - client.right), Math.Max(0, window.bottom - window.top - client.bottom));
    }

    /// <summary>窗口句柄（PinHost.Owns：前台是钉图时不算「键盘在本程序别的窗口里」）。</summary>
    public HWND Handle => _hwnd;

    /// <summary>读屏里的状态：「宽 × 高 点，透明度 N%」（DIP，mac accessibilityValue）。缩放、调透明度后跟着换。</summary>
    private void UpdateAutomation()
        => Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(_root, T("{0} × {1} 点，透明度 {2}%",
            Math.Round(_baseDip.Width * _scale), Math.Round(_baseDip.Height * _scale), Math.Round(_opacity * 100)));

    /// <summary>指针还在钉图里（PointerExited 从圆钮冒泡上来时用）。</summary>
    private bool IsInside(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_root).Position;
        return point.X >= 0 && point.Y >= 0 && point.X < _root.ActualWidth && point.Y < _root.ActualHeight;
    }

    /// <summary>
    /// 指针离开了没有。圆钮上的「离开」会冒泡到这里（还在钉图里不算）；点放大、捏合时窗口在指针底下变大小，系统偶尔报一下离开、
    /// 指针其实还压在这张上（mac c4345255：圆钮点两下就没了）——真的光标下面最上层还是这扇窗口就不算，
    /// 但之后真走了系统不一定再报，隔 0.2 s 看一眼。
    /// </summary>
    private void MovedAway(PointerRoutedEventArgs e)
    {
        if (_closed || IsInside(e))
        {
            return;
        }

        if (!KeyActivity.IsUnderPointer(_hwnd))
        {
            Left();
            return;
        }

        if (_leaveTimer is null)
        {
            _leaveTimer = WindowRelease.CreateTimer(this, () =>
            {
                if (_closed || KeyActivity.IsUnderPointer(_hwnd))
                {
                    return;
                }

                Left();
            });
            _leaveTimer.Interval = TimeSpan.FromMilliseconds(200);
        }

        _leaveTimer.Start();
    }

    /// <summary>真的离开了：还键盘、圆钮淡出。</summary>
    private void Left()
    {
        _leaveTimer?.Stop();
        _hovering = false;
        ReleaseKeys();
        _hoverTimer.Stop();
        UpdateEdge(false);
        _hoverFade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds);
        _hover.Opacity = 0;
        _hover.IsHitTestVisible = false;
    }

    private async Task LoadImageAsync()
    {
        try
        {
            if (_shadow > 0 && await WindowBodyAsync() is { } body)
            {
                _shown = body;
            }

            _image.Source = await ImageCodec.ToBitmapAsync(_shown);
        }
        catch (Exception ex)
        {
            Log.Error("pin.image-failed", ex);
        }
    }

    /// <summary>带阴影的窗口截图去掉四周 _shadow 像素的阴影边，剩中间的窗口本体（WindowShadowShot 把窗口画在 (margin, margin)）。</summary>
    private async Task<byte[]?> WindowBodyAsync()
    {
        if (await ImageCodec.PngToBgraAsync(_png) is not { } image)
        {
            return null;
        }

        var width = image.Width - 2 * _shadow;
        var height = image.Height - 2 * _shadow;
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var body = new byte[width * height * 4];
        for (var row = 0; row < height; row++)
        {
            System.Buffer.BlockCopy(image.Bgra, ((row + _shadow) * image.Width + _shadow) * 4, body, row * width * 4, width * 4);
        }

        return await ImageCodec.BgraToPngAsync(width, height, body);
    }

    /// <summary>
    /// 钉图右上角悬停出现的四颗圆钮（照 mac PinPanel d33f60f4）：缩小、放大、透明度、关闭；各自 22 × 22 的 HUD 圆钮——外圈 0.5 黑描边
    /// （HudOutline），里面 HUD 底 + 内描边（HudStroke / HudStrokeWidth，高对比度 1），间距 6、离右上各 6，符号 10 号白；
    /// 按下缩到 0.90、颜色不变（复查 C10）。停 0.3 s 后淡入 0.12、离开淡出 0.10；窄于 118 DIP 时缩小、放大收起。
    /// </summary>
    private StackPanel BuildHoverBar()
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = _hoverFade,
        };
        FrameworkElement Action(object content, string name, Action<Button> click)
        {
            var fill = new SolidColorBrush(Theme.Shot.HudFill);
            var label = new SolidColorBrush(Theme.Shot.HudLabel);
            var hover = new SolidColorBrush(Theme.Argb(229, 48, 48, 48));
            var button = new Button
            {
                Content = content,
                Width = 21,
                Height = 21,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                Background = fill,
                Foreground = label,
                BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
                CornerRadius = new CornerRadius(10.5),
            };
            // mac 的栏按钮：悬停圆里叠一层 white 0.10；按下只缩一点，不变灰（复查 C10）
            button.Resources["ButtonBackground"] = fill;
            button.Resources["ButtonBackgroundPointerOver"] = hover;
            button.Resources["ButtonBackgroundPressed"] = hover;
            button.Resources["ButtonForeground"] = label;
            button.Resources["ButtonForegroundPointerOver"] = label;
            button.Resources["ButtonForegroundPressed"] = label;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, _) =>
            {
                // 点了圆钮钉图就到前台了（按键归 KeyDown）：临时挂的键撤掉，不然透明度浮层开着时 Esc 关的是钉图
                ReleaseKeys();
                click(button);
            };
            // 外圈 0.5 黑描边（mac HUDBar 的 outerStroke；材质内缩 0.5 在里面）
            var shell = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
                BorderThickness = new Thickness(0.5),
                Child = button,
            };
            button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Motion.Zoom(shell, 0.9f)), true);
            button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => Motion.Zoom(shell, 1f)), true);
            button.PointerCaptureLost += (_, _) => Motion.Zoom(shell, 1f);
            button.PointerExited += (_, _) => Motion.Zoom(shell, 1f);
            row.Children.Add(shell);
            return shell;
        }

        FontIcon Symbol(string glyph) => new() { Glyph = glyph, FontSize = 10, FontWeight = Microsoft.UI.Text.FontWeights.Bold };
        // 缩小 / 放大以钉图右上角为锚（mac zoomAroundCorner：圆钮一直停在指针下面，能连着点）
        _zoomButtons = new[]
        {
            Action(Symbol(Glyphs.Remove), T("缩小"), _ => ZoomFromCorner(1 / ZoomStep)),
            Action(Symbol(Glyphs.Add), T("放大"), _ => ZoomFromCorner(ZoomStep)),
        };
        Action(HalfFilledCircle(), T("透明度"), button => ShowOpacityFlyout(button));
        Action(Symbol(Glyphs.Close), T("关闭"), _ => FadeOut());
        var bar = row;
        _hoverTimer = WindowRelease.CreateTimer(this, () =>
        {
            // 停够 0.3 s：试着拿键盘、第一次认字（mac takeKeyWhileHovering、startText 和圆钮同一刻）
            TryTakeKeys();
            _ = ReadWordsAsync();
            UpdateEdge(true);
            // 钉图太小（小于 64 × 34）不出圆钮（mac 同）
            if (_root.ActualWidth < 64 || _root.ActualHeight < 34)
            {
                return;
            }

            _hoverFade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
            bar.Opacity = 1;
            bar.IsHitTestVisible = true;
        });
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(300);
        _hoverTimer.IsRepeating = false;
        _root.PointerEntered += (_, _) =>
        {
            _leaveTimer?.Stop();
            if (!_hoverTimer.IsRunning && bar.Opacity == 0)
            {
                _hoverTimer.Start();
            }
        };
        return bar;
    }

    /// <summary>
    /// 透明度钮的符号：左半实心的圆（mac circle.lefthalf.filled）。不猜 Segoe 的码点，直接画：10 × 10 的圆圈 + 左半边填满。
    /// </summary>
    private static Grid HalfFilledCircle()
    {
        var ink = new SolidColorBrush(Theme.Shot.HudLabel);
        var half = new PathFigure { StartPoint = new Windows.Foundation.Point(5, 0.6), IsClosed = true, IsFilled = true };
        half.Segments.Add(new ArcSegment
        {
            Point = new Windows.Foundation.Point(5, 9.4),
            Size = new Windows.Foundation.Size(4.4, 4.4),
            SweepDirection = SweepDirection.Counterclockwise,
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(half);
        var grid = new Grid { Width = 10, Height = 10, IsHitTestVisible = false };
        grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 10, Height = 10, Stroke = ink, StrokeThickness = 1.2 });
        grid.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Data = geometry, Fill = ink });
        return grid;
    }

    /// <summary>缩小、放大两颗：钉图（DIP）窄于 4 × 22 + 3 × 6 + 12 = 118 时收起（mac placeControls）。</summary>
    private void UpdateZoomButtons(double widthDip)
    {
        var roomy = widthDip >= 4 * 22 + 3 * 6 + 12;
        foreach (var button in _zoomButtons)
        {
            button.Visibility = roomy ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // ---- 停在钉图上临时接键盘（复查 A4 / B8，mac PinView.takeKeyWhileHovering + HoverKeyPanel.takesKeyboard） ----

    /// <summary>拿着键盘的那张（同一时刻最多一张）。</summary>
    private static PinWindow? _holder;
    private static bool _hooked;

    /// <summary>
    /// 拿着时挂的键（按住不放只认第一下，MOD_NOREPEAT，mac 同；方向键除外，按住接着走）。和钉图当前台时的 KeyDown 走同一个 Perform。
    /// 编号 970–982、990–992；方向键四个共用一个编号（同一个窗口、同一个编号能挂几组键，系统都留着），按了哪个看消息里带的键（OnHiddenMessage）。
    /// </summary>
    private static readonly (int Id, uint Vk, bool Control, bool Shift, VirtualKey Key)[] HeldKeys =
    {
        (970, 0x1B, false, false, VirtualKey.Escape),
        (971, 0x43, true, false, VirtualKey.C),
        (972, 0x53, true, false, VirtualKey.S),
        (973, 0x53, true, true, VirtualKey.S),
        (974, 0x4F, false, false, VirtualKey.O),
        (975, 0x30, true, false, VirtualKey.Number0),
        (976, 0xBB, true, false, (VirtualKey)187),
        (977, 0xBB, true, true, (VirtualKey)187),
        (978, 0x6B, true, false, VirtualKey.Add),
        (979, 0xBD, true, false, (VirtualKey)189),
        (980, 0x6D, true, false, VirtualKey.Subtract),
        (981, 0x57, true, false, VirtualKey.W),
        (982, 0x41, true, false, VirtualKey.A),
        (990, 0x41, false, false, VirtualKey.A),
        (991, 0x25, false, false, VirtualKey.Left),
        (991, 0x26, false, false, VirtualKey.Up),
        (991, 0x27, false, false, VirtualKey.Right),
        (991, 0x28, false, false, VirtualKey.Down),
        (992, 0x25, false, true, VirtualKey.Left),
        (992, 0x26, false, true, VirtualKey.Up),
        (992, 0x27, false, true, VirtualKey.Right),
        (992, 0x28, false, true, VirtualKey.Down),
    };

    private static bool IsArrow(VirtualKey key) => key is VirtualKey.Left or VirtualKey.Up or VirtualKey.Right or VirtualKey.Down;

    /// <summary>
    /// 停够了试着拿：指针下面就是这张、最近 1 秒没按过键、前台不是本程序别的窗口（钉图自己不算）才拿；没拿成 0.4 s 后再看。
    /// 钉图自己在前台（点过它）时不挂：KeyDown 收得到。
    /// </summary>
    private void TryTakeKeys()
    {
        _keyTimer?.Stop();
        if (!_hovering || _closed || _holder == this || PInvoke.GetForegroundWindow() == _hwnd)
        {
            return;
        }

        if (!KeyActivity.MayTake(_hwnd, AppWindow.IsVisible, PinHost.Owns))
        {
            if (_keyTimer is null)
            {
                _keyTimer = WindowRelease.CreateTimer(this, TryTakeKeys);
                _keyTimer.Interval = TimeSpan.FromMilliseconds(HoverKeys.DwellMs);
                _keyTimer.IsRepeating = false;
            }

            _keyTimer.Start();
            return;
        }

        _holder?.ReleaseKeys();
        _holder = this;
        if (!_hooked)
        {
            _hooked = true;
            HiddenWindow.Message += OnHiddenMessage;
        }

        ModifierTapListener.RawKey += OnRawKey;
        foreach (var (id, vk, control, shift, key) in HeldKeys)
        {
            // Ctrl+A 全选文字、A 标注：用不上的不占着
            if (key == VirtualKey.A && !(control ? SettingsService.Current.PinSelectsText : Features.IsOn(Feature.Screenshot)))
            {
                continue;
            }

            var modifiers = IsArrow(key) ? default : HOT_KEY_MODIFIERS.MOD_NOREPEAT;
            if (control)
            {
                modifiers |= HOT_KEY_MODIFIERS.MOD_CONTROL;
            }

            if (shift)
            {
                modifiers |= HOT_KEY_MODIFIERS.MOD_SHIFT;
            }

            PInvoke.RegisterHotKey(HiddenWindow.Hwnd, id, modifiers, vk);
        }
    }

    /// <summary>另存为：停在上面时临时挂着的键先撤——存盘框里要打文件名，不撤的话 O 会去识字、Esc 会关掉钉图。</summary>
    private void SaveAs()
    {
        ReleaseKeys();
        _ = ScreenshotOutput.SavePngAsAsync(AppWindow, _png, DisplayScale);
    }

    /// <summary>撤掉临时挂的键（指针离开、点了钉图、按了别的键、关掉、划词发合成 Ctrl+C 之前）。没拿着就只停掉等待。</summary>
    private void ReleaseKeys()
    {
        _keyTimer?.Stop();
        if (_holder != this)
        {
            return;
        }

        _holder = null;
        ModifierTapListener.RawKey -= OnRawKey;
        // 方向键四个共用一个编号：有几条撤几次，不管系统一次撤一组还是全撤都干净
        foreach (var held in HeldKeys)
        {
            PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, held.Id);
        }
    }

    private static void OnHiddenMessage(uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg != PInvoke.WM_HOTKEY || (int)wParam.Value is not (>= 970 and <= 982 or >= 990 and <= 992) || _holder is not { } pin)
        {
            return;
        }

        if (!pin.AppWindow.IsVisible)
        {
            // 拿着的时候被藏起来了（隐藏全部钉图、长截图让开）：不替看不见的钉图做事
            pin.ReleaseKeys();
            return;
        }

        // lParam：低 16 位是修饰键（MOD_CONTROL 2、MOD_SHIFT 4），高 16 位是哪个键
        var pressed = (long)lParam.Value;
        var (vk, control, shift) = ((uint)((pressed >> 16) & 0xFFFF), (pressed & 2) != 0, (pressed & 4) != 0);
        foreach (var held in HeldKeys)
        {
            if (held.Vk == vk && held.Control == control && held.Shift == shift)
            {
                pin.Perform(held.Key, control, shift);
                return;
            }
        }
    }

    /// <summary>
    /// 拿着时按了钉图不认的键（真键盘）：人多半在别处打字，撤掉（mac 不认的那一下吞掉再还；这里不吞，那一下照常给前台程序）。
    /// ponytail: 打字快到前一个键的 WM_INPUT 还没处理、下一个正好是 O 时那一下会落到钉图上；真遇到再改成低级键盘钩子。
    /// </summary>
    private static void OnRawKey(uint key, bool up)
    {
        if (up || _holder is not { } pin || key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5))
        {
            return;
        }

        var control = (GetAsyncKeyState(0x11) & 0x8000) != 0;
        foreach (var held in HeldKeys)
        {
            if (held.Vk == key && held.Control == control)
            {
                return;
            }
        }

        pin.ReleaseKeys();
    }

    /// <summary>
    /// 在后台认一次钉图里的字、留下词框（S8）。设置关着、没装识字组件、图比识字引擎的上限还大（框的坐标要换算，ponytail：
    /// 长截图钉图常常超过，那时只能整张挪；要支持就让 OcrService 把缩放比例一起返回）都不认。认码不在这里：选字不拷码。
    /// </summary>
    private async Task ReadWordsAsync()
    {
        if (_read || _reading || !SettingsService.Current.PinSelectsText || !OcrService.HasEngine)
        {
            return;
        }

        _reading = true;
        try
        {
            // 认的是显示的那一张（带阴影的窗口截图是窗口本体，词框才对得上）
            await _loaded;
            var decoded = await ImageCodec.PngToBgraAsync(_shown);
            if (decoded is not { } image)
            {
                return;
            }

            if (Math.Max(image.Width, image.Height) > (int)Windows.Media.Ocr.OcrEngine.MaxImageDimension)
            {
                // 比上限大的认不了：记下来，别每次停上来都整张解一遍
                _read = true;
                return;
            }

            var (_, lines) = await OcrService.RecognizeAsync(image.Bgra, image.Width, image.Height, joined: false);
            _imageWidth = image.Width;
            _imageHeight = image.Height;
            _picker.Load(lines);
            _read = true;
            Log.Info($"pin.words count={_picker.WordCount}");
        }
        catch (Exception ex)
        {
            Log.Error("pin.words-failed", ex);
        }
        finally
        {
            _reading = false;
        }
    }

    private int _imageWidth = 1;
    private int _imageHeight = 1;

    /// <summary>指针在钉图上的位置换成原图的像素。</summary>
    private (double X, double Y) ImagePoint(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_root).Position;
        var width = Math.Max(1, _root.ActualWidth);
        var height = Math.Max(1, _root.ActualHeight);
        return (point.X * _imageWidth / width, point.Y * _imageHeight / height);
    }

    /// <summary>词框外扩多少原图像素也算点在字上（屏幕上约 3 DIP）。</summary>
    private double Slack => 3 * _imageWidth / Math.Max(1, _root.ActualWidth);

    private void ClearSelection()
    {
        _picker.Clear();
        DrawSelection();
    }

    private void SelectAll()
    {
        _picker.SelectAll();
        DrawSelection();
    }

    private void DrawSelection()
    {
        _marks.Children.Clear();
        if (!_picker.HasSelection)
        {
            return;
        }

        var scaleX = _root.ActualWidth / _imageWidth;
        var scaleY = _root.ActualHeight / _imageHeight;
        var brush = new SolidColorBrush(Theme.AccentColor) { Opacity = 0.35 };
        foreach (var box in _picker.SelectedBoxes)
        {
            var mark = new Microsoft.UI.Xaml.Shapes.Rectangle
            {
                Width = Math.Max(1, (box.Width + 2) * scaleX),
                Height = Math.Max(1, (box.Height + 2) * scaleY),
                Fill = brush,
                RadiusX = 2,
                RadiusY = 2,
            };
            Canvas.SetLeft(mark, (box.X - 1) * scaleX);
            Canvas.SetTop(mark, (box.Y - 1) * scaleY);
            _marks.Children.Add(mark);
        }
    }

    private static bool AltDown() => Microsoft.UI.Input.InputKeyboardSource
        .GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        // 点过就是人要用它（mac mouseDown → makeKey）：钉图到前台、按键归 KeyDown，临时挂的键撤掉
        ReleaseKeys();
        FinishPopIn();
        _root.Focus(FocusState.Pointer);
        var pointer = e.GetCurrentPoint(_root);
        if (!pointer.Properties.IsLeftButtonPressed)
        {
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        // 连着的第二下：记着按在哪，松手时没拖开 3 点才算双击关掉（mac second）；字上的第二下是选那个词
        var now = Environment.TickCount64;
        var again = now - _pressedAt <= SelectionOverlayWindow.GetDoubleClickTime() &&
                    Away(cursor.X, cursor.Y, _pressedOn) <= DoubleClickSlop;
        (_pressedAt, _pressedOn) = again ? (0, _pressedOn) : (now, (cursor.X, cursor.Y));

        // 边上、角上按下：改大小（按在边里面几点就一直差几点，拖起来不跳）
        if (HandleAt(pointer.Position) is { } handle)
        {
            var held = handle.PointIn(ExactFrame());
            _pull = (handle, held.X - cursor.X, held.Y - cursor.Y);
            _second = again ? (cursor.X, cursor.Y) : null;
            _dragging = true;
            _root.CapturePointer(e.Pointer);
            e.Handled = true;
            return;
        }

        // 字上按下：开始选，连点两下选那个词、接着拖按词扩（按住 Alt 照旧挪）；空白处按下：清掉选中的、挪钉图
        var (x, y) = ImagePoint(e);
        if (!AltDown() && _picker.Press(x, y, Slack, doubled: again, OcrService.WordAt))
        {
            _selecting = true;
            _root.CapturePointer(e.Pointer);
            DrawSelection();
            e.Handled = true;
            return;
        }

        if (_picker.HasSelection)
        {
            ClearSelection();
        }

        var frame = ExactFrame();
        _grip = new PointD(cursor.X - frame.X, cursor.Y - frame.Y);
        _second = again ? (cursor.X, cursor.Y) : null;
        _dragging = true;
        _root.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_selecting)
        {
            // 拖开 3 DIP（同 Slack 换成的原图像素）才开始选：单击一下不留一个字选着（mac 实况文本）
            var (x, y) = ImagePoint(e);
            if (_picker.Drag(x, y, Slack))
            {
                DrawSelection();
            }

            e.Handled = true;
            return;
        }

        if (!_dragging)
        {
            UpdateCursor(e);
            return;
        }

        e.Handled = true;
        PInvoke.GetCursorPos(out var cursor);
        if (_second is { } start)
        {
            if (Away(cursor.X, cursor.Y, start) < DoubleClickSlop)
            {
                return;
            }

            _second = null;
        }

        if (_pull is { } pull)
        {
            var (factor, anchorX, anchorY) = PinFrame.Resize(pull.Handle, ExactFrame(), new PointD(cursor.X + pull.X, cursor.Y + pull.Y));
            Zoom(factor, (anchorX, anchorY));
            return;
        }

        MoveTo(PinFrame.Dragged(ExactFrame(), _grip, new PointD(cursor.X, cursor.Y)));
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_selecting)
        {
            _selecting = false;
            _picker.Release();
            _root.ReleasePointerCaptures();
            e.Handled = true;
            return;
        }

        if (_dragging)
        {
            var twice = _second is not null;
            EndDrag();
            _root.ReleasePointerCaptures();
            e.Handled = true;
            if (twice)
            {
                FadeOut();
            }
        }
    }

    /// <summary>
    /// 一下滚轮（PLAN-v29 S6，Core PinWheel）：Alt 调透明度；认得出是触控板、没按 Ctrl 的两指滑不管；别的（滚轮、捏合）缩放。
    /// </summary>
    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(_root).Properties.MouseWheelDelta;
        var modifiers = e.KeyModifiers;
        var (use, value) = PinWheel.Use(
            delta,
            alt: modifiers.HasFlag(VirtualKeyModifiers.Menu),
            control: modifiers.HasFlag(VirtualKeyModifiers.Control),
            touchpad: e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touchpad);
        switch (use)
        {
            case PinWheelUse.Zoom:
                // 滚轮、捏合以鼠标为中心（mac；Ctrl+= / Ctrl+- 和菜单以钉图中心，圆钮以右上角，原始大小左上角不动）
                PInvoke.GetCursorPos(out var cursor);
                Zoom(value, (cursor.X, cursor.Y));
                if (_grip is not null)
                {
                    // 按着时缩放过：指针离左上角多远跟着变，不然一动、一松手就跳回去（mac grip）
                    var frame = ExactFrame();
                    _grip = new PointD(cursor.X - frame.X, cursor.Y - frame.Y);
                }

                break;
            case PinWheelUse.Opacity:
                SetOpacity(PinWheel.Opacity(_opacity, value));
                ShowBadge(T("透明度 {0}%", Math.Round(_opacity * 100)));
                break;
        }

        e.Handled = true;
    }

    /// <summary>钉图的不透明度（滑块和 Alt + 滚轮同一个，10%–100%）。</summary>
    private void SetOpacity(double opacity)
    {
        _opacity = Math.Clamp(opacity, 0.1, 1);
        _fade++;
        SetWindowAlpha(_opacity);
        UpdateAutomation();
    }

    private bool _layered;

    /// <summary>
    /// 整扇窗口的透明度（mac alphaValue：透得出底下的东西，圆钮、百分比跟着一起淡）。钉上那一下就要从 0 淡进来，所以每张都带
    /// WS_EX_LAYERED，加上以后不摘。系统不给就退回只把图调淡。
    /// </summary>
    private void SetWindowAlpha(double alpha)
    {
        _alpha = alpha;
        if (!_layered)
        {
            if (alpha >= 1)
            {
                return;
            }

            _layered = true;
            SetWindowLong(_hwnd, -20 /* GWL_EXSTYLE */, GetWindowLong(_hwnd, -20) | 0x00080000 /* WS_EX_LAYERED */);
        }

        if (!SetLayeredWindowAttributes(_hwnd, 0, (byte)Math.Round(alpha * 255), 0x2 /* LWA_ALPHA */))
        {
            _image.Opacity = alpha;
        }
    }

    /// <summary>按 100% 存时按哪块屏的缩放缩（PLAN-v29 S5）：钉图现在所在的那块屏。</summary>
    private double DisplayScale => Displays.AtWindow(_hwnd).Scale;

    /// <summary>右键「共享…」（PLAN-v29 S4）：按设置写一份临时文件，系统的共享面板挂在钉图上。</summary>
    private async Task ShareAsync()
    {
        if (await ScreenshotOutput.WriteTempFileAsync(_png, DisplayScale) is not { } path)
        {
            NoticeHost.Show(T("没能共享"), T("临时文件写不进去"), NoticeTone.Warning);
            return;
        }

        ShareSheet.Show(_hwnd, new[] { path });
    }

    /// <summary>Ctrl+= / Ctrl+- 一档（同长图标注、mac zoomStep）。</summary>
    private const double ZoomStep = 1.25;

    /// <summary>
    /// 缩放，保持宽高比（照 mac PinView.zoom）：最小到原大的 10%、且宽高都不小于 24 DIP（原图本来更小就是原大），最大 5 倍。
    /// 大小按 DIP 算（复查 B4）：_scale 是相对钉上时的 DIP 大小，换算成像素用窗口现在所在那块屏的缩放；拖到缩放不同的屏上后系统
    /// 没跟着改大小、或者改得不一样时，先按现在的客户区把 _scale 对回来，不跳。
    /// anchor：屏幕上不动的那一点（物理像素）：滚轮、捏合是鼠标，圆钮是右上角，拖边是对边，原始大小是左上角，不给是钉图中心。正中出「N%」。
    /// animated：按键改大小走 settle（mac keyAnimates）；菜单、圆钮、滚轮、捏合、拖边一下子到。
    /// </summary>
    private void Zoom(double factor, (double X, double Y)? anchor = null, bool animated = false)
    {
        FinishPopIn();
        _frames.Stop();
        var dip = DisplayScale;
        dip = dip <= 0 ? 1 : dip;
        Resync(dip);
        _inset = ClientInset();
        var minimum = Math.Max(
            Math.Min(1, Math.Max(0.1, 24 / Math.Max(1, _baseDip.Width))),
            Math.Min(1, 24 / Math.Max(1, _baseDip.Height)));
        _scale = Math.Clamp(_scale * factor, minimum, 5);
        // 从没取整的框接着算（mac exactFrame）：窗口只落在整像素上，每一步都从落下的框算会一路往一边漂
        var from = ExactFrame();
        var (anchorX, anchorY) = anchor ?? (from.MidX, from.MidY);
        var exact = PinFrame.Zoomed(from, _baseDip.Width * _scale * dip, _baseDip.Height * _scale * dip, anchorX, anchorY);
        UpdateZoomButtons(_baseDip.Width * _scale);
        if (animated && !Motion.Reduced && MotionCurves.Of(MotionCurve.Settle) is { } settle)
        {
            Glide(from, exact, settle);
        }
        else
        {
            Land(exact);
        }

        UpdateAutomation();
        ShowBadge($"{Math.Round(_scale * 100)}%");
    }

    /// <summary>上一次缩放算出来的框（客户区，没取整）和窗口落下的框（左上、宽高，整像素）。</summary>
    private (RectD Exact, (int X, int Y, int Width, int Height) Landed)? _zoomed;

    /// <summary>图（客户区）现在的框，物理像素：窗口还是上一次缩放落下的那个，就给没取整的那一份；拖动过、换了屏就照窗口重新算。</summary>
    private RectD ExactFrame()
    {
        var position = AppWindow.Position;
        var size = AppWindow.Size;
        if (_zoomed is { } zoomed && zoomed.Landed == (position.X, position.Y, size.Width, size.Height))
        {
            return zoomed.Exact;
        }

        return new RectD(position.X + _inset.Left, position.Y + _inset.Top,
            Math.Max(1, size.Width - _inset.Width), Math.Max(1, size.Height - _inset.Height));
    }

    /// <summary>
    /// 换大小之前先按新的宽高（DIP）把里面排好：窗口一下子就变，XAML 晚一帧才重排，圆钮贴着右边，那一帧会停在旧位置再跳过去
    /// （连点放大看着在抖）。窗口到了新大小以后放开，照常跟着窗口走。
    /// </summary>
    private void SettleLayout(double width, double height)
    {
        // 定了宽高的元素默认居中：窗口还是旧大小的那一下会往两边溢出，先贴着左上
        _root.HorizontalAlignment = HorizontalAlignment.Left;
        _root.VerticalAlignment = VerticalAlignment.Top;
        _root.Width = width;
        _root.Height = height;
        _root.UpdateLayout();
        _root.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _root.Width = double.NaN;
            _root.Height = double.NaN;
            _root.HorizontalAlignment = HorizontalAlignment.Stretch;
            _root.VerticalAlignment = VerticalAlignment.Stretch;
        });
    }

    /// <summary>客户区和 _scale 算出来的差两个像素以上（换了缩放不同的屏）：按现在的客户区把 _scale 对回来。</summary>
    private void Resync(double dip)
    {
        var client = AppWindow.ClientSize.Width;
        if (client > 0 && Math.Abs(client - _baseDip.Width * _scale * dip) > 2)
        {
            _scale = client / dip / Math.Max(1, _baseDip.Width);
        }
    }

    /// <summary>圆钮上的缩小 / 放大：以钉图右上角为锚（mac zoomAroundCorner）。</summary>
    private void ZoomFromCorner(double factor)
    {
        var frame = ExactFrame();
        Zoom(factor, (frame.Right, frame.Y));
    }

    /// <summary>回到钉上时的大小，左上角不动（mac actualSize）。</summary>
    private void ActualSize(bool animated = false)
    {
        var dip = DisplayScale;
        Resync(dip <= 0 ? 1 : dip);
        var frame = ExactFrame();
        Zoom(1 / _scale, (frame.X, frame.Y), animated);
    }

    private Border? _badge;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _badgeTimer;

    /// <summary>
    /// 正中的小 HUD（mac PinView.showBadge）：缩放时「N%」、Alt + 滚轮时「透明度 N%」；高 26、圆角 6、左右 12、等宽 12 号半粗
    /// （和遮罩的尺寸胶囊同一种字）、HUD 底 + 外圈 0.5 黑描边。一下子出来（mac alphaValue = 1），最后一次变化后 0.7 s 淡出 0.10。
    /// </summary>
    private void ShowBadge(string text)
    {
        if (_badge is null)
        {
            var label = new TextBlock
            {
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var badge = new Border
            {
                Height = 26,
                CornerRadius = new CornerRadius(6),
                BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Child = new Border
                {
                    Padding = new Thickness(11.5, 0, 11.5, 0),
                    CornerRadius = new CornerRadius(5.5),
                    Background = new SolidColorBrush(Theme.Shot.HudFill),
                    BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                    BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
                    Child = label,
                },
            };
            _badge = badge;
            _badgeLabel = label;
            _root.Children.Add(badge);
            _badgeTimer = WindowRelease.CreateTimer(this, () =>
            {
                badge.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds) };
                badge.Opacity = 0;
            });
            _badgeTimer.Interval = TimeSpan.FromSeconds(0.7);
            _badgeTimer.IsRepeating = false;
        }

        _badgeLabel!.Text = text;
        _badge.OpacityTransition = null;
        _badge.Opacity = 1;
        _badgeTimer!.Stop();
        _badgeTimer.Start();
    }

    private TextBlock? _badgeLabel;

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.KeyStatus.WasKeyDown && !IsArrow(e.Key))
        {
            // 按住不放只认第一下（mac isARepeat；不然按住 Ctrl+S 存出一串）；方向键按住接着走
            return;
        }

        var control = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        var shift = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        if (Perform(e.Key, control, shift))
        {
            e.Handled = true;
        }
    }

    /// <summary>一下按键（钉图在前台时的 KeyDown、停在上面临时挂的热键共用，A4）：认得的做掉、返回 true。</summary>
    private bool Perform(VirtualKey key, bool control, bool shift)
    {
        switch (key)
        {
            case VirtualKey.Escape:
                if (_picker.HasSelection)
                {
                    ClearSelection();
                }
                else
                {
                    FadeOut();
                }

                return true;
            case VirtualKey.C when control:
                if (_picker.HasSelection)
                {
                    CopySelected();
                }
                else
                {
                    _ = CopyAsync();
                }

                return true;
            case VirtualKey.A when control && SettingsService.Current.PinSelectsText:
                _ = SelectAllTextAsync();
                return true;
            case VirtualKey.A when !control && !shift && Features.IsOn(Feature.Screenshot):
                _ = AnnotateAsync();
                return true;
            case VirtualKey.Left or VirtualKey.Up or VirtualKey.Right or VirtualKey.Down when !control:
                Nudge(key, shift);
                return true;
            case VirtualKey.S when control:
                if (shift)
                {
                    SaveAs();
                }
                else
                {
                    // 走截图的存储（「截图 日期 时间.png」、重名加序号，同 mac ScreenshotOutput，REVIEW R97）
                    _ = ScreenshotOutput.QuickSavePngAsync(_png, scale: DisplayScale);
                }

                return true;
            case VirtualKey.O when !control:
                _ = RecognizeAsync();
                return true;
            // 原始大小 Ctrl+0、关闭 Ctrl+W（同 mac ⌘0、⌘W，REVIEW R97：原来是不带修饰键的 0）
            case VirtualKey.Number0 when control:
                ActualSize(animated: true);
                return true;
            // 放大 / 缩小一档 1.25（PLAN-v29 S6，mac ⌘+ / ⌘-；= / + 那个键带不带 Shift、小键盘 + / - 都认）
            case (VirtualKey)187 or VirtualKey.Add when control:
                Zoom(ZoomStep, animated: true);
                return true;
            case (VirtualKey)189 or VirtualKey.Subtract when control:
                Zoom(1 / ZoomStep, animated: true);
                return true;
            case VirtualKey.W when control:
                FadeOut();
                return true;
        }

        return false;
    }

    private async Task SelectAllTextAsync()
    {
        await ReadWordsAsync();
        SelectAll();
    }

    /// <summary>右键菜单；at 是右键点的地方，键盘叫出来的没有（贴着钉图弹）。</summary>
    private void ShowMenu(Windows.Foundation.Point? at)
    {
        // 同 mac PinPanel.commands 的叫法和先后（REVIEW R97）：拷贝 / 标注… / 识字并拷贝 / 翻译 / 存储到「X」/ 另存为… / 共享… / 上传并拷贝链接 ｜
        // 透明度 / 放大 / 缩小 / 原始大小 / 隐藏边框和阴影 ｜ 关闭（PLAN-v29 S4 S6，PLAN-v65）
        var menu = new MenuFlyout();
        // 认出了字、没选中时也有「全选文字」（复查 A25，mac 只看认没认出字）
        var canSelectAll = SettingsService.Current.PinSelectsText && _picker.HasWords;
        if (_picker.SelectedText is { Length: > 0 } selected)
        {
            // 选着字：先是对这段字的几样（S8，同 mac 19180341；PLAN-v42 照 mac 的叫法和先后：拷贝 / 翻译「…」/ 用 X 搜索 / 查询「…」/ 全选文字）
            var excerpt = selected.Replace('\n', ' ');
            excerpt = excerpt.Length > 12 ? excerpt[..12] + "…" : excerpt;
            Add(menu, T("拷贝"), CopySelected, "Ctrl+C");
            if (Features.IsOn(Feature.Translate))
            {
                Add(menu, T("翻译「{0}」", excerpt), () => TranslateHost.ShowRecognized(selected));
            }

            if (Features.IsOn(Feature.Launcher) &&
                WebSearch.Primary(SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults()) is { } engine)
            {
                Add(menu, T("用 {0} 搜索", WebSearch.Title(engine)),
                    () => LauncherOpeners.Start(WebSearch.OpenUrl(WebSearch.Url(engine, selected))));
            }

            // 查询：Windows 查的是翻译浮窗的查词（mac 是系统词典）
            if (Features.IsOn(Feature.Translate) && WordLookup.IsWord(selected))
            {
                Add(menu, T("查询「{0}」", excerpt), () => TranslateHost.ShowText(selected));
            }

            Add(menu, T("全选文字"), SelectAll, "Ctrl+A");
            menu.Items.Add(new MenuFlyoutSeparator());
        }
        else if (canSelectAll)
        {
            Add(menu, T("全选文字"), SelectAll, "Ctrl+A");
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        Add(menu, _picker.HasSelection ? T("拷贝图像") : T("拷贝"), () => _ = CopyAsync(), _picker.HasSelection ? null : "Ctrl+C");
        if (Features.IsOn(Feature.Screenshot))
        {
            Add(menu, T("标注…"), () => _ = AnnotateAsync(), "A");
        }

        Add(menu, T("识字并拷贝"), () => _ = RecognizeAsync(), "O");
        if (Features.IsOn(Feature.Translate))
        {
            Add(menu, T("翻译"), () => _ = TranslateAsync());
        }

        Add(menu, ScreenshotOutput.SaveTitle, () => _ = ScreenshotOutput.QuickSavePngAsync(_png, scale: DisplayScale), "Ctrl+S");
        Add(menu, T("另存为…"), SaveAs, "Ctrl+Shift+S");
        Add(menu, T("共享…"), () => _ = ShareAsync());
        if (Features.IsOn(Feature.Screenshot))
        {
            Add(menu, T("上传并拷贝链接"), () => _ = ShotUploader.RunAsync(_png, DisplayScale));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        // 滑块挂在右键点的地方（复查 A25：原来挂在钉图下边沿，大钉图上离点的地方很远）
        Add(menu, T("透明度 {0}%…", Math.Round(_opacity * 100)), () => ShowOpacityFlyout(_root, at));
        Add(menu, T("放大"), () => Zoom(ZoomStep), "Ctrl+=");
        Add(menu, T("缩小"), () => Zoom(1 / ZoomStep), "Ctrl+-");
        Add(menu, T("原始大小"), () => ActualSize(), "Ctrl+0");
        if (_shadow == 0)
        {
            // 所有钉图一起变，以后新钉的也照这样；带阴影的窗口截图没有这一项（mac shaped）
            Add(menu, HidesFrame ? T("显示边框和阴影") : T("隐藏边框和阴影"), () => PinHost.SetHidesFrame(!HidesFrame));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu, T("关闭"), () => FadeOut(), "Ctrl+W");
        menu.ShowAt(_root, new FlyoutShowOptions { Position = at });
    }

    /// <summary>
    /// 透明度滑块（S10，照 mac PinPanel 那一行 224 × 30，PLAN-v42）：左 14 起滑块、10–100 按 1% 走，右边 36 宽的「N%」（13 号次要色）；
    /// 圆钮点开的从它正下方左对齐弹出，右键菜单点开的挂在右键点的地方（at）。MenuFlyout 放不了滑块，另开一个小浮层（MAC-DIFF）。
    /// </summary>
    private void ShowOpacityFlyout(FrameworkElement anchor, Windows.Foundation.Point? at = null)
    {
        var percent = new TextBlock
        {
            Text = $"{Math.Round(_opacity * 100)}%",
            Width = 36,
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var slider = new Slider
        {
            Minimum = 10,
            Maximum = 100,
            StepFrequency = 1,
            SmallChange = 1,
            LargeChange = 10,
            Value = Math.Round(_opacity * 100),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(slider, T("钉图透明度"));
        slider.ValueChanged += (_, args) =>
        {
            SetOpacity(args.NewValue / 100);
            percent.Text = $"{Math.Round(args.NewValue)}%";
        };
        var row = new Grid { Width = 224, Height = 30, ColumnSpacing = 8, Padding = new Thickness(14, 0, 14, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(slider);
        Grid.SetColumn(percent, 1);
        row.Children.Add(percent);
        new Flyout { Content = row }.ShowAt(anchor, new FlyoutShowOptions
        {
            Position = at,
            Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
        });
    }

    private static void Add(MenuFlyout menu, string text, Action action, string? key = null)
    {
        var item = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = key ?? string.Empty };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    /// <summary>自检用（PinTextProbe）：认过的词有几个。</summary>
    public int ProbeWordCount => _read ? _picker.WordCount : -1;

    /// <summary>自检用：认字后全选（line 为 null）或只选那一行，返回选中的字。</summary>
    public async Task<string> ProbeSelectAsync(int? line)
    {
        await ReadWordsAsync();
        SelectAll();
        if (line is { } only)
        {
            _picker.SelectLine(only);
            DrawSelection();
        }

        return _picker.SelectedText;
    }

    /// <summary>拷贝选中的字（识出来的新文字，记进剪贴板历史）。</summary>
    private void CopySelected()
    {
        var text = _picker.SelectedText;
        if (text.Length == 0 || !ClipboardWriter.WriteText(text))
        {
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        var preview = text.Replace('\n', ' ').Trim();
        NoticeHost.Show(T("已复制选中的文字"), preview.Length > 30 ? preview[..30] + "…" : preview, NoticeTone.Success);
    }

    private async Task CopyAsync()
    {
        // 同框选后的拷贝（PLAN-v15）：设置里选了 PNG 文件时剪贴板里是文件；DIB 在那边后台转好再写（REVIEW R48）。
        // 尺寸按图本身的像素：长截图钉出来比选区长（同角落卡，PLAN-v11 M16）。
        var (width, height) = KittyTools.Core.PngInfo.Size(_png) ?? (_origin.Width, _origin.Height);
        await ScreenshotOutput.CopyPngAsync(_png, width, height, T("已复制钉图"), L10n.Id("shot.pin.name", "钉图"), showSize: false, scale: DisplayScale);
    }

    /// <summary>
    /// 认出钉图里的字：没有识字组件、一个字都没认出来时提示并返回 null。decoded 是已经解好的钉图像素（识字前先认过码的那一份），没有就现解。
    /// </summary>
    private async Task<string?> RecognizedTextAsync((byte[] Bgra, int Width, int Height)? decoded = null)
    {
        if (!OcrService.HasEngine)
        {
            NoticeHost.Show(T("没装中文识字组件"), string.Empty, NoticeTone.Warning,
                NoticeActions.SystemSettings("ms-settings:regionlanguage"));
            return null;
        }

        decoded ??= await ImageCodec.PngToBgraAsync(_png);
        if (decoded is not { } image)
        {
            return null;
        }

        var (text, _) = await OcrService.RecognizeAsync(
            image.Bgra, image.Width, image.Height, joined: SettingsService.Current.OcrJoinLines);
        if (string.IsNullOrWhiteSpace(text))
        {
            NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
            return null;
        }

        return text;
    }

    /// <summary>右键「翻译」：识字后照截图翻译那样开浮窗（原文按设置记进剪贴板历史）。</summary>
    private async Task TranslateAsync()
    {
        try
        {
            if (await RecognizedTextAsync() is { } text)
            {
                TranslateHost.ShowRecognized(text);
            }
        }
        catch (Exception ex)
        {
            Log.Error("pin.translate-failed", ex);
            NoticeHost.Show(T("识字失败"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    private async Task RecognizeAsync()
    {
        try
        {
            // 钉图里有二维码 / 条码就拷码的内容，不再识字（REVIEW R105，同 mac 钉图的识字）；右键「翻译」不认码，同 mac。
            // 解好的像素接着交给识字，不再解一遍
            var decoded = await ImageCodec.PngToBgraAsync(_png);
            if (decoded is { } image && await OcrService.CopyBarcodesAsync(image.Bgra, image.Width, image.Height))
            {
                return;
            }

            if (await RecognizedTextAsync(decoded) is not { } text)
            {
                return;
            }

            if (ClipboardWriter.WriteText(text))
            {
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(text);
            }

            var preview = text.Replace('\n', ' ').Trim();
            NoticeHost.Show(T("已复制识别的文字"), preview.Length > 30 ? preview[..30] + "…" : preview,
                NoticeTone.Success);
        }
        catch (Exception ex)
        {
            Log.Error("pin.ocr-failed", ex);
            NoticeHost.Show(T("识字失败"), ex.Message, NoticeTone.Error);
        }
    }

    [System.Runtime.InteropServices.LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
}

internal static partial class PinHost
{
    private static readonly List<PinWindow> Windows = new();

    /// <summary>
    /// 「关闭全部钉图」关掉的那一批：窗口藏着没关，提示上的「撤销」拿它们原样放回（mac PinBoard.Closed）。
    /// </summary>
    // ponytail: mac 提示一收就放掉；这边的提示没有「收了」的回调，留 60 秒（悬停把提示延长得再久，过了一分钟「撤销」也不灵了）。
    // 要跟着提示收，得给 NoticeHost 加一个收起时的回调。
    private static List<PinWindow> _undoable = new();

    private const int UndoSeconds = 60;

    /// <summary>最后钉上的那张（自检用）。</summary>
    public static PinWindow? Last => Windows.Count > 0 ? Windows[^1] : null;

    /// <summary>屏幕上有几张钉图（托盘、启动器里「隐藏 / 关闭全部钉图」只在有钉图时列出来）。</summary>
    public static int Count => Windows.Count;

    /// <summary>每张钉图的中心（物理像素、全局坐标）：Centered 让开已有的钉图用（mac PinBoard.clipboardFrame 的 pinned）。</summary>
    private static IReadOnlyList<(int X, int Y)> Centers
    {
        get
        {
            var centers = new List<(int X, int Y)>();
            foreach (var window in Windows)
            {
                try
                {
                    centers.Add(window.ImageCenter);
                }
                catch
                {
                    // 已经关掉的跳过。
                }
            }

            return centers;
        }
    }

    /// <summary>钉了一张、关了一张、全部藏起 / 显示回来（主界面开着时那两格跟着换，PLAN-v20 M1）。在界面线程上发。</summary>
    public static event Action? Changed;

    /// <summary>托盘「隐藏全部钉图」之后（PLAN-v9 G1、S10，同 mac 菜单栏）：再钉新的一张时先全部显示回来。</summary>
    public static bool AllHidden { get; private set; }

    /// <summary>长截图时让开的那几张（StepAside 藏起来的，StepBack 放回）。</summary>
    private static readonly List<PinWindow> SteppedAside = new();

    /// <summary>
    /// 长截图开始（REVIEW G3，mac PinPanel 体检 B40）：和选区（物理像素、全局坐标）相交的钉图让开，不然会被拍进长图、压在选区上还吃掉滚轮。
    /// mac 淡到 0.3、不接鼠标；Windows 直接藏起来：点穿要分层窗口，分层窗口再设「不进截图」在用户机器上整个看不见（2026-10-29 实测）。
    /// </summary>
    public static void StepAside(PixelBounds rect)
    {
        StepBack();
        foreach (var window in Windows.ToList())
        {
            try
            {
                var position = window.AppWindow.Position;
                var size = window.AppWindow.Size;
                if (window.AppWindow.IsVisible && position.X < rect.Right && rect.Left < position.X + size.Width &&
                    position.Y < rect.Bottom && rect.Top < position.Y + size.Height)
                {
                    window.Tuck();
                    SteppedAside.Add(window);
                }
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }
    }

    /// <summary>长截图结束（拼完、放弃）：让开的放回原处；这中间关掉的、「隐藏全部钉图」藏着的不管。</summary>
    public static void StepBack()
    {
        foreach (var window in SteppedAside)
        {
            try
            {
                if (Windows.Contains(window) && !AllHidden)
                {
                    window.ShowAgain(fades: true);
                }
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }

        SteppedAside.Clear();
    }

    /// <summary>显示 / 隐藏全部钉图（不关掉，位置、缩放、透明度都留着；一下子到，mac 同）。一张都没有时说一声（快捷键随时按得到）。</summary>
    public static void ToggleHidden()
    {
        if (Windows.Count == 0)
        {
            AllHidden = false;
            NoticeHost.Show(T("屏幕上没有钉图"), T("截图时点工具栏上的「钉到屏幕」"), NoticeTone.Normal);
            return;
        }

        SortByStacking();
        AllHidden = !AllHidden;
        Log.Info($"pin.all hidden={AllHidden} count={Windows.Count}");
        Changed?.Invoke();
        foreach (var window in Windows.ToList())
        {
            try
            {
                if (AllHidden)
                {
                    window.Tuck();
                }
                else
                {
                    window.ShowAgain();
                }
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }
    }

    /// <summary>右键「隐藏 / 显示边框和阴影」：记下来，开着的钉图一起变，以后新钉的也照这样（mac setHidesFrame）。</summary>
    public static void SetHidesFrame(bool hides)
    {
        SettingsService.Current.PinHidesFrame = hides;
        SettingsService.Save();
        Log.Info($"pin.frame hidden={hides}");
        foreach (var window in Windows.ToList())
        {
            window.HidesFrame = hides;
        }
    }

    /// <summary>钉图交给标注窗口的编号都带这个头（PinWindow.EditId），和历史里的编号（没有冒号）撞不上。</summary>
    public const string EditPrefix = "pin:";

    /// <summary>
    /// 标注窗口出图要回写的是不是钉图：是就把标好的换到那一张上（已经关掉的不管），交回 true（ShotHistory.UpdateAnnotations 先问它）。
    /// 不碰截图历史、不自动上传（mac 同）。
    /// </summary>
    public static bool TakesEdit(
        string id, IReadOnlyList<ShotAnnotationData> annotations, byte[] png, Task<byte[]?>? original, bool cropped)
    {
        if (!id.StartsWith(EditPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        if (Windows.Concat(_undoable).FirstOrDefault(window => window.EditId == id) is { } pin)
        {
            _ = SwapAsync();
            async Task SwapAsync()
            {
                try
                {
                    await pin.SwapAsync(annotations, png, original, cropped);
                    Log.Info($"pin.annotated marks={annotations.Count} cropped={cropped}");
                }
                catch (Exception ex)
                {
                    Log.Error("pin.annotate-failed", ex);
                }
            }
        }

        return true;
    }

    /// <summary>收走之前照屏幕上的叠放从后到前排好：放回来时依次摆到最前，还是原来那样叠着（mac sortByStacking）。对不齐就不动。</summary>
    private static void SortByStacking()
    {
        var front = new List<PinWindow>();
        for (var hwnd = GetTopWindow(IntPtr.Zero); hwnd != IntPtr.Zero && front.Count < Windows.Count; hwnd = GetWindow(hwnd, 2 /* GW_HWNDNEXT */))
        {
            if (Windows.Find(window => (IntPtr)window.Handle == hwnd) is { } pin && !front.Contains(pin))
            {
                front.Add(pin);
            }
        }

        if (front.Count == Windows.Count)
        {
            front.Reverse();
            Windows.Clear();
            Windows.AddRange(front);
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial IntPtr GetTopWindow(IntPtr parent);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    private static partial IntPtr GetWindow(IntPtr hwnd, uint command);

    /// <summary>hwnd 是不是一张钉图（停在钉图上拿键盘时：前台是钉图不算「键盘在本程序别的窗口里」，mac 同）。</summary>
    public static bool Owns(IntPtr hwnd) => Windows.Any(window => (IntPtr)window.Handle == hwnd);

    /// <summary>
    /// 钉一张。shadowMargin：带阴影的窗口截图四周各多少像素的阴影边（WindowShadowShot 的 32 DIP × 那块屏的缩放），钉上去只显示中间的
    /// 窗口本体（复查 B5）；bounds 是窗口本体在屏幕上的位置。别的图给 0。
    /// </summary>
    public static void Show(byte[] png, PixelBounds bounds, int shadowMargin = 0)
    {
        // 钉图归「截图」：关着时哪条路过来（剪贴板、角落卡…）都不钉，入口那边也藏了（mac PinBoard.pin）
        if (!Features.IsOn(Feature.Screenshot))
        {
            return;
        }

        if (AllHidden)
        {
            ToggleHidden();
        }

        var window = new PinWindow(png, bounds, shadowMargin);
        Windows.Add(window);
        WindowRelease.OnClosed(window, () =>
        {
            if (!Windows.Remove(window))
            {
                // 「关闭全部」那一批：名单早就清了
                return;
            }

            if (Windows.Count == 0)
            {
                AllHidden = false;
            }

            Log.Info($"pin.closed left={Windows.Count}");
            Changed?.Invoke();
        });
        Log.Info($"pin.show {bounds.Width}x{bounds.Height} count={Windows.Count}");
        Changed?.Invoke();
        window.ShowPin();
    }

    /// <summary>
    /// 鼠标那块屏工作区正中的一格（物理像素）：超过八成等比缩小；那一格已经有钉图就往右下错开 24 点（ExplorerMenuRules.PinFrame，同 mac
    /// PinBoard.clipboardFrame）。剪贴板内容、剪贴板历史、资源管理器右键、没地方可回的截图都钉在这里。
    /// </summary>
    public static PixelBounds Centered(int width, int height)
    {
        var display = Displays.AtCursor();
        var frame = ExplorerMenuRules.PinFrame(width, height, display.Work, display.Scale, Centers);
        return new PixelBounds(frame.Left, frame.Top, frame.Right, frame.Bottom);
    }

    /// <summary>
    /// 钉回当初框的那一块（角落卡、截图历史、晾衣绳；mac restoredFrame / historyFrame）：长截图按图的比例开（PinFrame.Restored）、带阴影的窗口截图
    /// 切掉四周的阴影边（PinFrame.ShadowMargin）；没记位置、那块屏已经拔掉了的钉在正中（第四轮体检 E3：以前钉到看不见的地方）。
    /// scale 是截的那块屏的缩放。
    /// </summary>
    public static void Restore(byte[] png, PixelBounds? frame, double scale)
    {
        var (width, height) = PngInfo.Size(png) ?? (1, 1);
        var margin = 0;
        if (frame is { } framed)
        {
            margin = PinFrame.ShadowMargin(width, height, framed.Width, framed.Height, WindowShadowShot.MarginPixels(scale));
            if (Displays.IsOnScreen((framed.Left + framed.Right) / 2, (framed.Top + framed.Bottom) / 2))
            {
                Show(png, framed, margin);
                return;
            }
        }

        Show(png, Centered(width - 2 * margin, height - 2 * margin), margin);
    }

    /// <summary>
    /// 「钉住剪贴板里的图或文字」（PLAN-v9 F3，同 mac AppDelegate.pinClipboard）：剪贴板里是图（或复制的是图片文件）就钉在鼠标那块屏正中；
    /// 没有图、是文字时把文字排成卡片钉上去（PLAN-v16 S3，issue #4）；都没有就提示。剪贴板只读、不记历史。
    /// </summary>
    public static async Task PinClipboardAsync()
    {
        if (ClipboardFormats.ReadImageForPin() is not { } source)
        {
            if (ClipboardFormats.ReadTextForPin() is { } text)
            {
                await PinTextAsync(text);
                return;
            }

            NoticeHost.Show(T("剪贴板里没有图片或文字"), string.Empty, NoticeTone.Warning);
            return;
        }

        try
        {
            var data = source.File is { } file ? await File.ReadAllBytesAsync(file) : source.Image!;
            var decoded = source.IsDib ? await ImageCodec.DibToPngAsync(data) : await ImageCodec.AnyToPngAsync(data);
            if (decoded is not { } image)
            {
                NoticeHost.Show(T("没能钉到屏幕"),
                    source.File is { } name ? T("读不出「{0}」", Path.GetFileName(name)) : T("读不出这张图片"), NoticeTone.Error);
                return;
            }

            Show(image.Png, Centered(image.Width, image.Height));
            Log.Info("pin.clipboard");
        }
        catch (Exception ex)
        {
            Log.Error("pin.clipboard-failed", ex);
            NoticeHost.Show(T("没能钉到屏幕"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    /// <summary>
    /// 把一段文字排成卡片钉到屏幕正中（「钉住剪贴板里的图或文字」、剪贴板历史里文字条目的「钉到屏幕」）：卡片最大宽 560、不超过可见区六成，
    /// 高到可见区八成；按鼠标所在屏的缩放出像素。
    /// </summary>
    public static async Task PinTextAsync(string text)
    {
        try
        {
            var display = Displays.AtCursor();
            var scale = display.Scale <= 0 ? 1 : display.Scale;
            var (limitWidth, limitHeight) = PinText.CardLimit(
                (display.Work.Right - display.Work.Left) / scale, (display.Work.Bottom - display.Work.Top) / scale);
            var card = await PinTextCard.RenderAsync(text, scale, limitWidth, limitHeight, Theme.EffectiveTheme == ElementTheme.Dark);
            if (card is not { } image)
            {
                NoticeHost.Show(T("没能钉到屏幕"), T("排不出这段文字"), NoticeTone.Error);
                return;
            }

            Show(image.Png, Centered(image.Width, image.Height));
            Log.Info("pin.text");
        }
        catch (Exception ex)
        {
            Log.Error("pin.text-failed", ex);
            NoticeHost.Show(T("没能钉到屏幕"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    /// <summary>全部关掉、不说话、放不回来（截图功能关掉时、自检）。</summary>
    public static void CloseAll()
    {
        DropUndoable();
        CloseAll(keep: false);
    }

    private static List<PinWindow> CloseAll(bool keep)
    {
        SortByStacking();
        // 名单先清空：各自淡出、关上时不再回来改它
        var closing = Windows.ToList();
        Windows.Clear();
        AllHidden = false;
        foreach (var window in closing)
        {
            try
            {
                window.FadeOut(keep);
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }

        if (closing.Count > 0)
        {
            Log.Info($"pin.close-all count={closing.Count}");
            Changed?.Invoke();
        }

        return closing;
    }

    /// <summary>
    /// 用户点的 / 按的「关闭全部钉图」：说一声关了几张，提示上能「撤销」（mac closeAllPins）。一张都没有时：刚关的那一批还能撤销就把那条
    /// 提示再给一遍（连按两下快捷键，第二下不把「撤销」顶掉），不然说「屏幕上没有钉图」。
    /// </summary>
    public static void CloseAllByUser()
    {
        if (Windows.Count > 0)
        {
            DropUndoable();
            var batch = CloseAll(keep: true);
            _undoable = batch;
            _ = DropLaterAsync();
            async Task DropLaterAsync()
            {
                await Task.Delay(TimeSpan.FromSeconds(UndoSeconds));
                if (ReferenceEquals(_undoable, batch))
                {
                    DropUndoable();
                }
            }
        }

        if (_undoable.Count == 0)
        {
            NoticeHost.Show(T("屏幕上没有钉图"), T("截图时点工具栏上的「钉到屏幕」"), NoticeTone.Normal);
            return;
        }

        NoticeHost.Show(T("已关闭全部钉图"), T("{0} 张", _undoable.Count), NoticeTone.Normal, new NoticeAction(T("撤销"), Undo));
    }

    /// <summary>原样放回：位置、大小、透明度、认出来的字、谁压着谁都在；别的钉图正藏着的话一起露出来（不然看不出放回来了）。</summary>
    internal static void Undo()
    {
        var batch = _undoable;
        _undoable = new();
        if (!Features.IsOn(Feature.Screenshot))
        {
            // 功能刚关掉：同 Show
            Discard(batch);
            return;
        }

        if (AllHidden)
        {
            ToggleHidden();
        }

        Windows.AddRange(batch);
        foreach (var window in batch)
        {
            window.Reappear();
        }

        Log.Info($"pin.reopened count={batch.Count}");
        Changed?.Invoke();
    }

    private static void DropUndoable()
    {
        var batch = _undoable;
        _undoable = new();
        Discard(batch);
    }

    private static void Discard(List<PinWindow> batch)
    {
        foreach (var window in batch)
        {
            window.Discard();
        }
    }
}
