// 钉图：截完的图钉在屏幕上（无边框、置顶、可拖、滚轮 10%–500%、双击 / Esc 关闭）。
// Ctrl+C 拷贝、Ctrl+S 存储、Ctrl+Shift+S 另存为、O 识字并拷贝、Ctrl+0 原始大小、Ctrl+W 关闭；右键菜单同这些（同 mac PinPanel，REVIEW R97）。
// 钉图上的字能直接拖选（PLAN-v26 S8，设置 › 截图「钉图上的字可以直接选」）：指针第一次进来时在后台识字，字上按下拖选、Ctrl+C 拷选中的、
// Ctrl+A 全选、右键翻译 / 搜索 / 查词；空白处照旧拖着挪，按住 Alt 在哪都能挪。
// 缩放（PLAN-v29 S6，mac 8ce1d977，换成 Windows 的手势）：滚轮、触控板捏合（到这里是 Ctrl + 滚轮）以钉图中心缩放，触控板两指滑不缩放；
// Alt + 滚轮调透明度（一格 10%，Core PinWheel）；Ctrl+= / Ctrl+-（含小键盘）放大 / 缩小一档 1.25，右键菜单里也有。
// 右键「共享…」（S4）给一张图（按设置存成 PNG / JPG）；存储、另存为、拷贝、共享按 100% 存时用钉图所在那块屏的缩放（S5）。
// 样子对齐 mac（PLAN-v42）：窗口圆角（DWM 的 8）、右上两颗分开的 22 圆钮（HUD 底、间距 6、离角 6，钉图小于 64 × 34 不出）、
// 缩放 / 调透明度时正中一枚「N%」「透明度 N%」的 HUD（0.7 s 后淡出）；滚轮一格 ×1.083、Alt + 滚轮一格 5%，滚轮缩放以鼠标为中心，
// 宽高都不小于 24 DIP；选着字时右键是「拷贝 / 翻译「…」/ 用 X 搜索 / 查询「…」/ 全选文字 ｜ 拷贝图像 …」。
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

namespace KittyTools;

internal sealed partial class PinWindow : Window
{
    private readonly byte[] _png;
    private readonly PixelBounds _origin;
    private readonly CursorHost _root;
    private readonly Image _image;
    /// <summary>选中的字的高亮（一行一块，PinTextSelection.Boxes）。</summary>
    private readonly Canvas _marks = new() { IsHitTestVisible = false };
    /// <summary>识字给的词（原图像素）；null = 还没认（或认不了）。</summary>
    private List<(int Line, OcrWord Word)>? _words;
    private bool _reading;
    private int? _anchor;
    private int? _focus;
    private bool _selecting;
    private bool _onText;
    private readonly StackPanel _hover;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer _hoverTimer = null!;
    /// <summary>图的不透明度 0.1–1（PLAN-v9 S10：滑块 10–100%，同 mac PinPanel；以前四档循环）。</summary>
    private double _opacity = 1;
    private readonly HWND _hwnd;
    private double _scale = 1;
    private bool _dragging;
    private int _dragX;
    private int _dragY;
    private int _windowX;
    private int _windowY;
    private (int Left, int Top, int Width, int Height) _inset;

    public PinWindow(byte[] png, PixelBounds origin)
    {
        _png = png;
        _origin = origin;
        _root = new CursorHost
        {
            Background = new SolidColorBrush(Colors.Black),
            IsTabStop = true,
            RequestedTheme = Theme.ElementTheme,
        };
        _image = new Image { IsHitTestVisible = false, Stretch = Stretch.Fill };
        _root.Children.Add(_image);
        _root.Children.Add(_marks);
        _root.SizeChanged += (_, _) => DrawSelection();
        _hover = BuildHoverBar();
        _root.Children.Add(_hover);
        Content = _root;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        // 保留系统的细边框：有边框 DWM 才给阴影（PLAN-v2 §3.8「钉图保留边框、拿到圆角和阴影」）。
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Title = T("{0} 钉图", Paths.ProductName);
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);

        _root.PointerPressed += OnPressed;
        _root.PointerMoved += OnMoved;
        _root.PointerReleased += OnReleased;
        _root.PointerWheelChanged += OnWheel;
        _root.PointerEntered += (_, _) => _ = ReadWordsAsync();
        _root.DoubleTapped += (_, _) => Close();
        _root.KeyDown += OnKeyDown;
        _root.RightTapped += OnRightTapped;

        _ = LoadImageAsync();
        // 窗口留着系统的细边框（阴影靠它），客户区比窗口小一圈：先摆一次量出边框，再把它加回窗口，
        // 让客户区（图）正好落在 origin、一像素对一像素。以前图被压进小一圈的客户区：普通钉图糊一点、偏几个像素，
        // 细长的长截图钉图横向压了约 8%（左右的边框比上下多，PLAN-v11 M1 真屏上量的）。
        AppWindow.MoveAndResize(new RectInt32(origin.Left, origin.Top, origin.Width, origin.Height));
        _inset = ClientInset();
        AppWindow.MoveAndResize(new RectInt32(
            origin.Left - _inset.Left, origin.Top - _inset.Top, origin.Width + _inset.Width, origin.Height + _inset.Height));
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

    public void ShowPin()
    {
        AppWindow.Show();
        Activate();
        _root.Focus(FocusState.Programmatic);
        unsafe
        {
            // DWMWCP_ROUND（PLAN-v42 对齐 mac 的圆角；原来设成 1 = 不要圆角）。mac 是 10 + 发丝线，DWM 只给 8（MAC-DIFF）。
            var pref = 2;
            DwmSetWindowAttribute(_hwnd, 33, &pref, sizeof(int));
        }

        // 钉上时淡入（mac 从 1.04 弹回原大小：逐帧改窗口大小 DWM 跟不上，只淡入，MAC-DIFF）。
        Motion.Appear(_root);
    }

    private async Task LoadImageAsync()
    {
        try
        {
            _image.Source = await ImageCodec.ToBitmapAsync(_png);
        }
        catch (Exception ex)
        {
            Log.Error("pin.image-failed", ex);
        }
    }

    /// <summary>
    /// 钉图右上角悬停出现的两颗圆钮（照 mac PinPanel，PLAN-v42）：透明度、关闭；各自 22 × 22 的 HUD 圆钮（底 #D11C1C1C、0.5 内描边），
    /// 间距 6、离右上各 6，符号 10 号白 0.95；进 0.12 淡入、出 0.10。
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
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        Button Action(string glyph, string name, Action click)
        {
            var fill = new SolidColorBrush(Theme.Shot.HudFill);
            var label = new SolidColorBrush(Theme.Shot.HudLabel);
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 10, FontWeight = Microsoft.UI.Text.FontWeights.Bold },
                Width = 22,
                Height = 22,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                Background = fill,
                Foreground = label,
                BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                BorderThickness = new Thickness(0.5),
                CornerRadius = new CornerRadius(11),
            };
            // mac 的栏按钮：悬停圆里叠一层 white 0.10，按下 0.90（缩放省了，颜色照 mac）
            button.Resources["ButtonBackground"] = fill;
            button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Theme.Argb(229, 48, 48, 48));
            button.Resources["ButtonBackgroundPressed"] = fill;
            button.Resources["ButtonForeground"] = label;
            button.Resources["ButtonForegroundPointerOver"] = label;
            button.Resources["ButtonForegroundPressed"] = new SolidColorBrush(Theme.Shot.HudSecondaryLabel);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, _) => click();
            row.Children.Add(button);
            return button;
        }

        Button? opacityButton = null;
        opacityButton = Action("\uE7B3", T("透明度"), () => ShowOpacityFlyout(opacityButton!));
        Action(Glyphs.Close, T("关闭"), Close);
        var bar = row;
        _hoverTimer = _root.DispatcherQueue.CreateTimer();
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(300);
        _hoverTimer.IsRepeating = false;
        _hoverTimer.Tick += (_, _) =>
        {
            // 钉图太小（小于 64 × 34）不出圆钮（mac 同）
            if (_root.ActualWidth < 64 || _root.ActualHeight < 34)
            {
                return;
            }

            bar.Opacity = 1;
            bar.IsHitTestVisible = true;
        };
        _root.PointerEntered += (_, _) =>
        {
            if (!_hoverTimer.IsRunning && bar.Opacity == 0)
            {
                _hoverTimer.Start();
            }
        };
        _root.PointerExited += (_, _) =>
        {
            _hoverTimer.Stop();
            bar.Opacity = 0;
            bar.IsHitTestVisible = false;
        };
        bar.PointerEntered += (_, _) =>
        {
            _hoverTimer.Stop();
            bar.Opacity = 1;
            bar.IsHitTestVisible = true;
        };
        return bar;
    }

    /// <summary>
    /// 在后台认一次钉图里的字、留下词框（S8）。设置关着、没装识字组件、图比识字引擎的上限还大（框的坐标要换算，ponytail：
    /// 长截图钉图常常超过，那时只能整张挪；要支持就让 OcrService 把缩放比例一起返回）都不认。认码不在这里：选字不拷码。
    /// </summary>
    private async Task ReadWordsAsync()
    {
        if (_words is not null || _reading || !SettingsService.Current.PinSelectsText || !OcrService.HasEngine)
        {
            return;
        }

        _reading = true;
        try
        {
            var decoded = await ImageCodec.PngToBgraAsync(_png);
            if (decoded is not { } image || Math.Max(image.Width, image.Height) > (int)Windows.Media.Ocr.OcrEngine.MaxImageDimension)
            {
                return;
            }

            var (_, lines) = await OcrService.RecognizeAsync(image.Bgra, image.Width, image.Height, joined: false);
            _imageWidth = image.Width;
            _imageHeight = image.Height;
            _words = PinTextSelection.Flatten(lines);
            Log.Info($"pin.words count={_words.Count}");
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

    private bool HasSelection => _words is { Count: > 0 } && _anchor is not null && _focus is not null;

    private string SelectedText => HasSelection ? PinTextSelection.Text(_words!, _anchor!.Value, _focus!.Value) : string.Empty;

    private void ClearSelection()
    {
        _anchor = _focus = null;
        DrawSelection();
    }

    private void SelectAll()
    {
        if (_words is { Count: > 0 } words)
        {
            _anchor = 0;
            _focus = words.Count - 1;
            DrawSelection();
        }
    }

    private void DrawSelection()
    {
        _marks.Children.Clear();
        if (!HasSelection)
        {
            return;
        }

        var scaleX = _root.ActualWidth / _imageWidth;
        var scaleY = _root.ActualHeight / _imageHeight;
        var brush = new SolidColorBrush(Theme.AccentColor) { Opacity = 0.35 };
        foreach (var box in PinTextSelection.Boxes(_words!, _anchor!.Value, _focus!.Value))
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
        if (e.GetCurrentPoint(_root).Properties.IsRightButtonPressed)
        {
            return;
        }

        // 字上按下：开始选（按住 Alt 照旧挪）；空白处按下：清掉选区、挪钉图
        var (x, y) = ImagePoint(e);
        if (!AltDown() && _words is { } words && PinTextSelection.Hit(words, x, y, Slack) is { } hit)
        {
            _selecting = true;
            _anchor = _focus = hit;
            _root.CapturePointer(e.Pointer);
            DrawSelection();
            e.Handled = true;
            return;
        }

        if (HasSelection)
        {
            ClearSelection();
        }

        _dragging = true;
        _root.CapturePointer(e.Pointer);
        PInvoke.GetCursorPos(out var cursor);
        _dragX = cursor.X;
        _dragY = cursor.Y;
        var position = AppWindow.Position;
        _windowX = position.X;
        _windowY = position.Y;
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_selecting && _words is { } selecting)
        {
            var (x, y) = ImagePoint(e);
            if (PinTextSelection.Nearest(selecting, x, y) is { } focus && focus != _focus)
            {
                _focus = focus;
                DrawSelection();
            }

            e.Handled = true;
            return;
        }

        if (!_dragging)
        {
            // 停在字上是 I 形光标、按住 Alt 或在空白处是箭头（按下就挪）
            var (x, y) = ImagePoint(e);
            var onText = !AltDown() && _words is { } words && PinTextSelection.Hit(words, x, y, Slack) is not null;
            if (onText != _onText)
            {
                _onText = onText;
                _root.SetCursor(Microsoft.UI.Input.InputSystemCursor.Create(
                    onText ? Microsoft.UI.Input.InputSystemCursorShape.IBeam : Microsoft.UI.Input.InputSystemCursorShape.Arrow));
            }

            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        AppWindow.Move(new PointInt32(
            _windowX + cursor.X - _dragX,
            _windowY + cursor.Y - _dragY));
        e.Handled = true;
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_selecting)
        {
            _selecting = false;
            _root.ReleasePointerCaptures();
            e.Handled = true;
            return;
        }

        if (_dragging)
        {
            _dragging = false;
            _root.ReleasePointerCaptures();
            e.Handled = true;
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
                // 滚轮、捏合以鼠标为中心（mac；Ctrl+= / Ctrl+- / Ctrl+0 和菜单照旧以钉图中心）
                Zoom(value, atPointer: true);
                break;
            case PinWheelUse.Opacity:
                SetOpacity(PinWheel.Opacity(_opacity, value));
                ShowBadge(T("透明度 {0}%", Math.Round(_opacity * 100)));
                break;
        }

        e.Handled = true;
    }

    /// <summary>图的不透明度（滑块和 Alt + 滚轮同一个，10%–100%）。</summary>
    private void SetOpacity(double opacity)
    {
        _opacity = Math.Clamp(opacity, 0.1, 1);
        _image.Opacity = _opacity;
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
    /// 缩放，保持宽高比（照 mac PinView.zoom）：最小到原大的 10%、且宽高都不小于 24 DIP（原图本来更小就是原大），最大 5 倍；
    /// atPointer：以鼠标为中心（滚轮、捏合），不然以钉图中心。正中出「N%」。
    /// </summary>
    private void Zoom(double factor, bool atPointer = false)
    {
        var dip = Displays.AtWindow(_hwnd).Scale;
        dip = dip <= 0 ? 1 : dip;
        var minimum = Math.Max(
            Math.Min(1, Math.Max(0.1, 24 * dip / Math.Max(1, _origin.Width))),
            Math.Min(1, 24 * dip / Math.Max(1, _origin.Height)));
        _scale = Math.Clamp(_scale * factor, minimum, 5);
        var width = Math.Max(1, (int)Math.Round(_origin.Width * _scale)) + _inset.Width;
        var height = Math.Max(1, (int)Math.Round(_origin.Height * _scale)) + _inset.Height;
        var position = AppWindow.Position;
        var size = AppWindow.Size;
        double anchorX = position.X + size.Width / 2.0;
        double anchorY = position.Y + size.Height / 2.0;
        if (atPointer)
        {
            PInvoke.GetCursorPos(out var cursor);
            anchorX = cursor.X;
            anchorY = cursor.Y;
        }

        var left = anchorX - (anchorX - position.X) * width / Math.Max(1, size.Width);
        var top = anchorY - (anchorY - position.Y) * height / Math.Max(1, size.Height);
        AppWindow.MoveAndResize(new RectInt32((int)Math.Round(left), (int)Math.Round(top), width, height));
        ShowBadge($"{Math.Round(_scale * 100)}%");
    }

    private Border? _badge;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _badgeTimer;

    /// <summary>
    /// 正中的小 HUD（mac PinView.showBadge）：缩放时「N%」、Alt + 滚轮时「透明度 N%」；高 26、圆角 6、左右 12、等宽 12 号半粗、HUD 底；
    /// 最后一次变化后 0.7 s 淡出。
    /// </summary>
    private void ShowBadge(string text)
    {
        if (_badge is null)
        {
            _badge = new Border
            {
                Height = 26,
                Padding = new Thickness(12, 0, 12, 0),
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Theme.Shot.HudFill),
                BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(0.1) },
                Child = new TextBlock
                {
                    FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            _root.Children.Add(_badge);
            _badgeTimer = _root.DispatcherQueue.CreateTimer();
            _badgeTimer.Interval = TimeSpan.FromSeconds(0.7);
            _badgeTimer.IsRepeating = false;
            _badgeTimer.Tick += (_, _) => _badge.Opacity = 0;
        }

        ((TextBlock)_badge.Child).Text = text;
        _badge.Opacity = 1;
        _badgeTimer!.Stop();
        _badgeTimer.Start();
    }

    private async void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        var shift = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                if (HasSelection)
                {
                    ClearSelection();
                }
                else
                {
                    Close();
                }

                break;
            case VirtualKey.C when control:
                e.Handled = true;
                if (HasSelection)
                {
                    CopySelected();
                }
                else
                {
                    _ = CopyAsync();
                }

                break;
            case VirtualKey.A when control && SettingsService.Current.PinSelectsText:
                e.Handled = true;
                await ReadWordsAsync();
                SelectAll();
                break;
            case VirtualKey.S when control:
                e.Handled = true;
                if (shift)
                {
                    await ScreenshotOutput.SavePngAsAsync(AppWindow, _png, DisplayScale);
                }
                else
                {
                    // 走截图的存储（「截图 日期 时间.png」、重名加序号，同 mac ScreenshotOutput，REVIEW R97）
                    await ScreenshotOutput.QuickSavePngAsync(_png, scale: DisplayScale);
                }

                break;
            case VirtualKey.O when !control:
                e.Handled = true;
                await RecognizeAsync();
                break;
            // 原始大小 Ctrl+0、关闭 Ctrl+W（同 mac ⌘0、⌘W，REVIEW R97：原来是不带修饰键的 0）
            case VirtualKey.Number0 when control:
                e.Handled = true;
                Zoom(1 / _scale);
                break;
            // 放大 / 缩小一档 1.25（PLAN-v29 S6，mac ⌘+ / ⌘-；= / + 那个键带不带 Shift、小键盘 + / - 都认）
            case (VirtualKey)187 or VirtualKey.Add when control:
                e.Handled = true;
                Zoom(ZoomStep);
                break;
            case (VirtualKey)189 or VirtualKey.Subtract when control:
                e.Handled = true;
                Zoom(1 / ZoomStep);
                break;
            case VirtualKey.W when control:
                e.Handled = true;
                Close();
                break;
        }
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        // 同 mac PinPanel.commands 的叫法和先后（REVIEW R97）：拷贝 / 识字并拷贝 / 翻译 / 存储到「X」/ 另存为… / 共享… ｜
        // 透明度 / 放大 / 缩小 / 原始大小 ｜ 关闭（PLAN-v29 S4 S6）
        var menu = new MenuFlyout();
        if (HasSelection && SelectedText is { Length: > 0 } selected)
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

        Add(menu, HasSelection ? T("拷贝图像") : T("拷贝"), () => _ = CopyAsync(), HasSelection ? null : "Ctrl+C");
        Add(menu, T("识字并拷贝"), () => _ = RecognizeAsync(), "O");
        if (Features.IsOn(Feature.Translate))
        {
            Add(menu, T("翻译"), () => _ = TranslateAsync());
        }

        var folder = Path.GetFileName(ScreenshotOutput.SaveFolder.TrimEnd(Path.DirectorySeparatorChar));
        Add(menu, T("存储到「{0}」", folder), () => _ = ScreenshotOutput.QuickSavePngAsync(_png, scale: DisplayScale), "Ctrl+S");
        Add(menu, T("另存为…"), () => _ = ScreenshotOutput.SavePngAsAsync(AppWindow, _png, DisplayScale), "Ctrl+Shift+S");
        Add(menu, T("共享…"), () => _ = ShareAsync());
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu, T("透明度 {0}%…", Math.Round(_opacity * 100)), () => ShowOpacityFlyout(_root), T("Alt+滚轮"));
        Add(menu, T("放大"), () => Zoom(ZoomStep), "Ctrl+=");
        Add(menu, T("缩小"), () => Zoom(1 / ZoomStep), "Ctrl+-");
        Add(menu, T("原始大小"), () => Zoom(1 / _scale), "Ctrl+0");
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu, T("关闭"), Close, "Ctrl+W");
        menu.ShowAt(_root, new FlyoutShowOptions { Position = e.GetPosition(_root) });
        e.Handled = true;
    }

    /// <summary>
    /// 透明度滑块（S10，照 mac PinPanel 那一行 224 × 30，PLAN-v42）：左 14 起滑块、10–100 按 1% 走，右边 36 宽的「N%」（13 号次要色）；
    /// 从圆钮正下方左对齐弹出。MenuFlyout 放不了滑块，另开一个小浮层（MAC-DIFF）。
    /// </summary>
    private void ShowOpacityFlyout(FrameworkElement anchor)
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
        new Flyout { Content = row, Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft }.ShowAt(anchor);
    }

    private static void Add(MenuFlyout menu, string text, Action action, string? key = null)
    {
        var item = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = key ?? string.Empty };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    /// <summary>自检用（PinTextProbe）：认过的词有几个。</summary>
    public int ProbeWordCount => _words?.Count ?? -1;

    /// <summary>自检用：认字后全选（line 为 null）或只选那一行，返回选中的字。</summary>
    public async Task<string> ProbeSelectAsync(int? line)
    {
        await ReadWordsAsync();
        if (_words is not { Count: > 0 } words)
        {
            return string.Empty;
        }

        if (line is { } only && words.FindIndex(word => word.Line == only) is var first and >= 0)
        {
            _anchor = first;
            _focus = words.FindLastIndex(word => word.Line == only);
            DrawSelection();
        }
        else
        {
            SelectAll();
        }

        return SelectedText;
    }

    /// <summary>拷贝选中的字（识出来的新文字，记进剪贴板历史）。</summary>
    private void CopySelected()
    {
        var text = SelectedText;
        if (text.Length == 0 || !ClipboardWriter.WriteText(text))
        {
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        var preview = text.Replace('\n', ' ').Trim();
        NoticeHost.Show(T("已复制选中的文字"), preview.Length > 30 ? preview[..30] + "…" : preview, NoticeTone.Normal);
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
                NoticeTone.Normal);
        }
        catch (Exception ex)
        {
            Log.Error("pin.ocr-failed", ex);
            NoticeHost.Show(T("识字失败"), ex.Message, NoticeTone.Error);
        }
    }

    [System.Runtime.InteropServices.LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);
}

internal static class PinHost
{
    private static readonly List<PinWindow> Windows = new();

    /// <summary>最后钉上的那张（自检用）。</summary>
    public static PinWindow? Last => Windows.Count > 0 ? Windows[^1] : null;

    /// <summary>屏幕上有几张钉图（托盘、启动器里「隐藏 / 关闭全部钉图」只在有钉图时列出来）。</summary>
    public static int Count => Windows.Count;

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
                    window.AppWindow.Hide();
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
                    window.AppWindow.Show(false);
                }
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }

        SteppedAside.Clear();
    }

    /// <summary>显示 / 隐藏全部钉图（不关掉，位置、缩放、透明度都留着）。</summary>
    public static void ToggleHidden()
    {
        AllHidden = !AllHidden && Windows.Count > 0;
        Changed?.Invoke();
        foreach (var window in Windows.ToList())
        {
            try
            {
                if (AllHidden)
                {
                    window.AppWindow.Hide();
                }
                else
                {
                    window.AppWindow.Show(false);
                }
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }
    }

    public static void Show(byte[] png, PixelBounds bounds)
    {
        if (AllHidden)
        {
            ToggleHidden();
        }

        var window = new PinWindow(png, bounds);
        Windows.Add(window);
        window.Closed += (_, _) =>
        {
            Windows.Remove(window);
            Changed?.Invoke();
        };
        Changed?.Invoke();
        window.ShowPin();
    }

    /// <summary>
    /// 钉到鼠标所在屏、以鼠标为中心（剪贴板面板的钉图、「钉住剪贴板内容」共用）：最大占可见区 80%，夹在可见区里。
    /// offset 是连钉几张时往右下错开的量；那个位置已经有一张钉图时再错开 24（连按几下快捷键不叠成一张，同 mac clipboardFrame）。
    /// </summary>
    public static void ShowNearCursor(byte[] png, int imageWidth, int imageHeight, int offset = 0)
    {
        PInvoke.GetCursorPos(out var cursor);
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromPoint(
            new PointInt32(cursor.X, cursor.Y), Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        var scale = Math.Min(1, Math.Min(area.Width * 0.8 / imageWidth, area.Height * 0.8 / imageHeight));
        var width = Math.Max(1, (int)(imageWidth * scale));
        var height = Math.Max(1, (int)(imageHeight * scale));
        for (var tries = 0; ; tries++)
        {
            var left = Math.Clamp(cursor.X - width / 2 + offset, area.X, area.X + area.Width - width);
            var top = Math.Clamp(cursor.Y - height / 2 + offset, area.Y, area.Y + area.Height - height);
            if (tries < 20 && Windows.Any(window =>
                    Math.Abs(window.AppWindow.Position.X - left) <= 2 && Math.Abs(window.AppWindow.Position.Y - top) <= 2))
            {
                offset += 24;
                continue;
            }

            Show(png, new PixelBounds(left, top, left + width, top + height));
            return;
        }
    }

    /// <summary>
    /// 「钉住剪贴板内容」（PLAN-v9 F3，同 mac AppDelegate.pinClipboard）：剪贴板里是图（或复制的是图片文件）就钉到鼠标旁边；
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

            ShowNearCursor(image.Png, image.Width, image.Height);
            Log.Info("pin.clipboard");
        }
        catch (Exception ex)
        {
            Log.Error("pin.clipboard-failed", ex);
            NoticeHost.Show(T("没能钉到屏幕"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    /// <summary>
    /// 把一段文字排成卡片钉到鼠标旁边（「钉住剪贴板内容」、剪贴板历史里文字条目的「钉到屏幕」）：卡片最大宽 560、不超过可见区六成，
    /// 高到可见区八成；按鼠标所在屏的缩放出像素。offset 同 ShowNearCursor（连钉几条依次错开）。
    /// </summary>
    public static async Task PinTextAsync(string text, int offset = 0)
    {
        try
        {
            PInvoke.GetCursorPos(out var cursor);
            var display = Displays.AtPoint(cursor.X, cursor.Y);
            var scale = display.Scale <= 0 ? 1 : display.Scale;
            var (limitWidth, limitHeight) = PinText.CardLimit(
                (display.Work.Right - display.Work.Left) / scale, (display.Work.Bottom - display.Work.Top) / scale);
            var card = await PinTextCard.RenderAsync(text, scale, limitWidth, limitHeight, Theme.EffectiveTheme == ElementTheme.Dark);
            if (card is not { } image)
            {
                NoticeHost.Show(T("没能钉到屏幕"), T("排不出这段文字"), NoticeTone.Error);
                return;
            }

            ShowNearCursor(image.Png, image.Width, image.Height, offset);
            Log.Info("pin.text");
        }
        catch (Exception ex)
        {
            Log.Error("pin.text-failed", ex);
            NoticeHost.Show(T("没能钉到屏幕"), ex.GetType().Name, NoticeTone.Error);
        }
    }

    /// <summary>全部关掉（内存探针、退出时用）。</summary>
    public static void CloseAll()
    {
        foreach (var window in Windows.ToList())
        {
            try
            {
                window.Close();
            }
            catch
            {
                // 已经关掉的跳过。
            }
        }

        Windows.Clear();
        AllHidden = false;
    }
}
