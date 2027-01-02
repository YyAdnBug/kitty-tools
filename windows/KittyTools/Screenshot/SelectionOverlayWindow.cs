// 每块显示器一个全屏遮罩：冻结帧、框选、标注、工具栏和样式托盘。
// 只让鼠标所在屏那个窗口拿键盘焦点；其它屏只负责显示同一份选区。
// 分在旁边几个文件里的：画面（压暗、框、手柄、提示、放大镜）和单击选中在 Frame.cs，尺寸胶囊和工具栏放哪在 Chrome.cs，按住拖开在 Drag.cs。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Graphics.DirectX;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow : Window
{
    private static Color Accent => Theme.Shot.Accent;

    /// <summary>
    /// 框选时保持屏幕原色（设置 › 截图，PLAN-v16 S2）：每次建遮罩时读一次，开着时整屏和洞外都不压暗，悬停的窗口、放大镜的十字带只描边
    /// （mac keepsColors）。截图、截图翻译 / 识字、录屏的框选都走这里。「取色」那个快捷键开的一律保持原色。
    /// </summary>
    private readonly bool _keepsColors;

    private static readonly Color HandleFill = Theme.Shot.HandleFill;

    private readonly FrozenScreen _screen;
    private ScreenshotSession _session;
    private readonly CanvasControl _canvas;
    private readonly Canvas _root;
    /// <summary>包着画布、只管光标（CanvasControl 是 sealed，设不了 ProtectedCursor）；工具栏不在它里面，按钮上照旧是箭头。</summary>
    private readonly CursorHost _cursorHost = new();
    private InputCursor? _cursorShown;
    private Border _toolbar;
    private readonly StyleTray _styleTray;
    private readonly List<(AnnotationKind? Tool, Button Button)> _toolButtons = new();
    /// <summary>跨屏时不能用的钮（PLAN-v30 §4，X2：裁剪、撤销、重做、长截图、录屏、开着盖回截图时的翻译；十一种工具另在 _toolButtons），和它们原来的悬停提示。</summary>
    private readonly List<Button> _singleScreenButtons = new();
    private readonly Dictionary<Button, object?> _spanTips = new();
    private bool _spanChrome;
    private readonly List<PixelBounds> _windows = new();

    /// <summary>和 _windows 一一对应的窗口句柄（问元素用，PLAN-v20 E1）；本 App 自己的窗口是 0（不问）。</summary>
    private readonly List<IntPtr> _windowHandles = new();

    /// <summary>
    /// 悬停识别元素（PLAN-v20 E1，mac ElementFinder）：能认（不是取色、识字；这会儿认不认看会话上的 WindowsOnly，Tab 换）、指针下面的
    /// 各层、停在第几层（0 = 最小；先停在整颗控件、整行、整段字上，ElementLayers.Home）、是不是滚轮换过（换过的那层还包着指针就留着）。
    /// </summary>
    private bool _elementsOn;
    private List<ElementLayer>? _layers;
    private int _elementLayer;
    private bool _layerPinned;
    private (IntPtr Window, PixelBounds Rect)? _layerChosen;
    private readonly AnnotationDocument _document = new();

    private CanvasBitmap? _bitmap;
    /// <summary>画好的标注缓存（DrawAnnotations）和它是按哪份标注、哪个选区画的。</summary>
    private CanvasRenderTarget? _layer;
    private IReadOnlyList<Annotation>? _layerItems;
    private RectD _layerSelection;
    private Guid? _layerHidden;
    private HWND _hwnd;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _timer;
    private double _scale = 1;
    private PointD _cursor;
    private PixelBounds? _hover;
    private DragKind _drag;
    private PointD _anchor;
    private PointD _pressed;
    private RectD _original;
    private SelectionHandle _handle;
    private bool _key;
    /// <summary>当前工具；null = 选择（点标注选中、拖动，点空白平移选区）。</summary>
    private AnnotationKind? _tool;
    /// <summary>新标注用的样式。第 5b 批起按工具记住（PLAN-v9-annotate Y8）。</summary>
    private AnnotationStyle _style = AnnotationStyle.Default;
    /// <summary>正在拖出来的那条（还不在 _document 里，松手够大才收下）。</summary>
    private Annotation? _draft;
    private PointD _annotationStart;
    /// <summary>荧光笔这一笔落在哪行字上（null = 没认出来，照三档的高画）。</summary>
    private TextRow? _textRow;
    /// <summary>拖着挪的那条按下时的样子，和按下前整份标注（松手时记一步撤销，B1）。</summary>
    private Annotation? _dragOriginal;
    private IReadOnlyList<Annotation> _dragBefore = Array.Empty<Annotation>();
    /// <summary>有选区时在外面拖开重新框：太小作废时退回原来的（mac draw(restore:)；在别的屏上的也退得回去，单击选中的窗口还记着）。</summary>
    private (FrozenScreen Screen, RectD Rect, IntPtr Window)? _restore;
    /// <summary>正在打的字；null = 没在打。</summary>
    private AnnotationTextBox? _textEditor;
    /// <summary>裁剪（PLAN-v11 F11）：开着时在选区里拖一个框，松手选区就换成它；_cropDraft 是正在拖的那个框。</summary>
    private bool _cropping;
    private RectD? _cropDraft;
    private Button? _cropButton;
    /// <summary>拖着的手柄、按下时手柄离光标多远（线类两端和弯曲手柄按偏了也不跳）。</summary>
    private AnnotationHandle _dragHandle;
    private VectorD _dragOffset;
    /// <summary>Alt 拖动复制时原来那条的 Id（单击没拖开就不留副本）。</summary>
    private Guid? _copyOf;
    /// <summary>上一下按在哪条的弯曲手柄上（双击拉直要两下都按在它上面）、上一下按下的时间和位置（认双击）。</summary>
    private Guid? _bendPressed;
    private long _lastPressAt;
    private PointD _lastPressPoint;
    /// <summary>连击的第二下还按着：没拖开就松手做 Click，拖开 3 DIP 变成平常的拖（Then）；Annotation = 那样拖的是标注。</summary>
    private (Action Click, Action Then, bool Annotation)? _double;
    /// <summary>
    /// 点了一下（没拖开）的选区边 / 角（mac activeHandle，issue #126）：一直加粗着，方向键只动它。按别处、选中标注、Esc、重新框都取消。
    /// </summary>
    private SelectionHandle? _activeHandle;
    /// <summary>点翻好的一段（ocr 块接：译文卡片那边设）：point 上有一段就交回松手时做什么，没有是 null。</summary>
    private readonly Func<PointD, Action?> _blockPress;
    private bool _cloaked;
    private int _framesUntilUncloak;
    private long _firstDrawAt;

    public SelectionOverlayWindow(FrozenScreen screen, ScreenshotSession session)
    {
        MemoryProbe.Watch(this);
        _screen = screen;
        _session = session;
        _blockPress = BlockPress;
        Title = T("{0} 截图", Paths.ProductName);
        _canvas = new CanvasControl
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Colors.Transparent),
        };
        _canvas.Draw += OnDraw;
        _canvas.PointerPressed += OnPointerPressed;
        _canvas.PointerMoved += OnPointerMoved;
        _canvas.PointerReleased += OnPointerReleased;
        _canvas.PointerExited += OnPointerExited;
        _canvas.PointerWheelChanged += OnPointerWheel;
        _canvas.IsTabStop = true;
        _canvas.KeyDown += OnKeyDown;
        _canvas.KeyUp += OnKeyUp;
        _root = new Canvas
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Colors.Transparent),
        };
        _cursorHost.Children.Add(_canvas);
        _root.Children.Add(_cursorHost);
        _toolbar = BuildToolbar();
        _root.Children.Add(_toolbar);
        _styleTray = new StyleTray(new StyleTray.Actions(Restyle, StepStyle, ShowFontMenu, Renumber, AutoRedact, BeginPicking, ShowStylePanel));
        Canvas.SetZIndex(_styleTray, 11);
        _root.Children.Add(_styleTray);
        Motion.FadeOnCollapse(_toolbar, BarFadeSeconds);
        Motion.FadeOnCollapse(_styleTray, BarFadeSeconds);
        RightTapsThrough(_styleTray);
        _sizeCapsule = BuildSizeCapsule();
        _root.Children.Add(_sizeCapsule);
        RightTapsThrough(_sizeCapsule);
        Content = _root;
        WatchMenu();

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        ExtendsContentIntoTitleBar = true;
        // REVIEW R64 A：Alt+F4 当成 Esc：走 Finish 收掉每块屏的遮罩、把截图期间注销的热键注册回来。
        // 以前只 Release 了这一块，会话不结束，热键全部失灵，多屏时别的屏上的遮罩还盖着。
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            _session.Cancel();
        };

        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        // 窗口 = 客户区 = 这块屏，不留系统的浅色框（多屏时它压到隔壁屏的边上，issue #38）
        Frameless.Apply(_hwnd);
        // 直接用冻结帧里这块屏自己的缩放比例：构造时窗口还没挪到那块屏上，GetDpiForWindow 拿到的是错的
        // （第二版 §2 第 5 条）。
        _scale = Math.Max(1, screen.Scale);
        _canvas.Width = screen.Bounds.Width / _scale;
        _canvas.Height = screen.Bounds.Height / _scale;

        var left = screen.Bounds.Left;
        var top = screen.Bounds.Top;
        foreach (var window in session.Windows)
        {
            var l = Math.Max(window.Bounds.Left, screen.Bounds.Left);
            var t = Math.Max(window.Bounds.Top, screen.Bounds.Top);
            var r = Math.Min(window.Bounds.Right, screen.Bounds.Right);
            var b = Math.Min(window.Bounds.Bottom, screen.Bounds.Bottom);
            if (r - l >= 2 && b - t >= 2)
            {
                _windows.Add(new PixelBounds(l - left, t - top, r - left, b - top));
                var owner = ElementFinder.OwnerOf(window.Hwnd);
                _windowHandles.Add(owner == (uint)Environment.ProcessId && !ElementFinder.AllowOwnForProbe ? IntPtr.Zero : window.Hwnd);
                _windowOwners.Add(owner);
                _windowWhole.Add(r - l == window.Bounds.Width && b - t == window.Bounds.Height);
            }
        }

        // 截图翻译盖回截图（AutoTranslate）也认元素，单击就翻那一块（PLAN-v26 S7，同 mac 7736c944）
        // 设置「悬停时识别」选着「整扇窗口」的也能认，只是一开始只认窗口（ScreenshotSession.WindowsOnly），按 Tab 这一次就认
        _elementsOn = !session.PicksColor && session.Mode is not (ScreenshotMode.Ocr or ScreenshotMode.Translate);
        _keepsColors = SettingsService.Current.ScreenshotKeepsColors || session.PicksColor;
        _picking = session.PicksColor;

        Activated += OnActivated;
        _timer = WindowRelease.CreateTimer(this, PollCursor);
        _timer.Interval = TimeSpan.FromMilliseconds(20);
        _timer.IsRepeating = true;
        WindowRelease.OnClosed(this, Release);
        UpdateToolbarChrome();
    }

    /// <summary>
    /// 关闭时把资源和事件都放掉：冻结帧的 CanvasBitmap 不 Dispose、Bgra 字节数组还在大对象堆里，
    /// 就是「截一次图多 32 MB、关掉不还」（第二版 §2 第 6 条）。
    /// </summary>
    public void Release()
    {
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        StopAnimating();
        CancelTranslation();
        _pickingText = false;
        _pickGeneration++;
        _menu = null;
        EndRebind();
        _rebindTip = null;
        CompositionTarget.Rendering -= OnTranslateFrame;
        _textMask?.Dispose();
        _textMask = null;
        _timer?.Stop();
        _timer = null;
        // 画布（Win2D）是 C++ 写的，它事件上挂的函数抓着窗口也成了认不出的环：一个都不能落下
        _canvas.Draw -= OnDraw;
        _canvas.Draw -= OnDrawnForCamera;
        _canvas.PointerPressed -= OnPointerPressed;
        _canvas.PointerExited -= OnPointerExited;
        _canvas.PointerMoved -= OnPointerMoved;
        _canvas.PointerReleased -= OnPointerReleased;
        _canvas.PointerWheelChanged -= OnPointerWheel;
        _canvas.KeyDown -= OnKeyDown;
        _canvas.KeyUp -= OnKeyUp;
        // 挂在窗口自己身上的都要摘：不摘的话关掉的遮罩一扇都放不掉（WindowRelease）
        Activated -= OnActivated;
        _toolbarTimer?.Stop();
        _toolbarTimer = null;
        _bitmap?.Dispose();
        _bitmap = null;
        _swapped?.Dispose();
        _swapped = null;
        _layer?.Dispose();
        _layer = null;
        _layerItems = null;
        _windows.Clear();
        _group.Clear();
        _grouped = null;
        _double = null;
        _document.Reset();
        _draft = null;
        _canvas.RemoveFromVisualTree();
        Content = null;
        Log.Info("screenshot.overlay-released");
    }

    public PixelBounds ScreenBounds => _screen.Bounds;

    /// <summary>R33 截图自检用。</summary>
    internal IntPtr Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    /// <summary>
    /// 存进截图历史的标注（PLAN-v8），坐标换成选区里的像素：马赛克不在里面，它直接打进存下的原图（OriginalForHistory，第四轮体检 E6）。
    /// </summary>
    internal List<ShotAnnotationData> AnnotationsForHistory()
    {
        // 按窗口的形状出的图四周多一圈阴影边：标注跟着挪进去（mac padded）
        var margin = Dressed?.Margin ?? 0;
        var origin = _session.Selection;
        return _document.Items.Where(annotation => annotation.Kind != AnnotationKind.Mosaic)
            .Select(annotation => ShotAnnotations.ToData(annotation, origin.X - margin, origin.Y - margin)).ToList();
    }

    /// <summary>画了马赛克：截图历史要存打过码的原图（第四轮体检 E6）。</summary>
    internal bool HasMosaics => _document.Items.Any(annotation => annotation.Kind == AnnotationKind.Mosaic);

    /// <summary>截图历史的原图：冻结帧里 rect 这一块，马赛克打进去（同出图的格子）。在 Finish 放掉冻结帧之前调。</summary>
    internal byte[] OriginalForHistory(PixelBounds rect)
    {
        var original = _screen.Crop(rect);
        AnnotationRenderer.BurnMosaics(
            _document.Items, _screen, _scale, original, rect.Width, rect.Height, rect.Left, rect.Top);
        return original;
    }

    /// <summary>
    /// --ui-snapshots（PLAN-v9 第 5b 批）：在选区里摆十一种标注（弯箭头、实心椭圆、两个序号、聚光灯压暗、荧光笔、模糊马赛克、放大马赛克边上那块的镜片），
    /// 选中 selected 那一种、托盘跟着它，顶部提示一句「有标注时右键不清空」。option：选中的那条换成第几档样式。只在合成的冻结帧上用。
    /// </summary>
    internal void ShowProbeAnnotations(AnnotationKind selected, int? option = null)
    {
        var area = _session.Selection;
        PointD At(double x, double y) => new(area.X + area.Width * x, area.Y + area.Height * y);
        RectD Box(double x, double y, double width, double height)
            => new(At(x, y).X, At(x, y).Y, area.Width * width, area.Height * height);
        var annotations = new[]
        {
            new Annotation { Kind = AnnotationKind.Mosaic, Rect = Box(0.72, 0.4, 0.24, 0.35), Style = new(1, 1, 1) },
            new Annotation { Kind = AnnotationKind.Spotlight, Rect = Box(0.4, 0.04, 0.27, 0.4), Style = new(1, 1, 0) },
            new Annotation { Kind = AnnotationKind.Rectangle, Rect = Box(0.04, 0.08, 0.22, 0.3), Style = new(AnnotationPalette.Pink, 1, 0) },
            new Annotation { Kind = AnnotationKind.Ellipse, Rect = Box(0.27, 0.55, 0.14, 0.3), Style = new(4, 1, 1) },
            new Annotation
            {
                Kind = AnnotationKind.Arrow, From = At(0.45, 0.62), To = At(0.68, 0.9), Bend = new VectorD(0, 0.3),
                Style = new(AnnotationPalette.Red, 1, 0),
            },
            new Annotation { Kind = AnnotationKind.Line, From = At(0.05, 0.5), To = At(0.22, 0.9), Style = new(5, 0, 0) },
            new Annotation
            {
                Kind = AnnotationKind.Pen, Style = new(2, 2, 0),
                Points = Enumerable.Range(0, 30).Select(step => At(0.04 + step * 0.012, 0.95 - Math.Abs(Math.Sin(step / 4.0)) * 0.05)).ToArray(),
            },
            new Annotation { Kind = AnnotationKind.Highlighter, From = At(0.43, 0.52), To = At(0.68, 0.52), Style = new(AnnotationPalette.Yellow, 1, 0) },
            AnnotationRenderer.Measured(
                new Annotation { Kind = AnnotationKind.Text, Rect = Box(0.44, 0.12, 0, 0), Text = "标注 5b" }, _scale) with
            {
                Style = new(AnnotationPalette.White, 1, 0),
            },
            new Annotation { Kind = AnnotationKind.Counter, From = At(0.3, 0.15), Number = 1, Style = new(AnnotationPalette.Red, 1, 0) },
            // PLAN-v18 S19：拖角改过大小的序号（直径 44）
            new Annotation { Kind = AnnotationKind.Counter, From = At(0.92, 0.18), Number = 12, Style = new AnnotationStyle(AnnotationPalette.Yellow, 2, 0) { Diameter = 44 } },
            // PLAN-v76-shot：镜片压着马赛克的左边，放大的那一块一半打了码（镜片里也得是码）
            new Annotation
            {
                Kind = AnnotationKind.Magnifier, From = At(0.72, 0.6), Rect = new(At(0.84, 0.7).X, At(0.84, 0.7).Y, area.Height * 0.28, area.Height * 0.28),
                Style = AnnotationStyle.DefaultFor(AnnotationKind.Magnifier),
            },
        };
        if (option is { } picked)
        {
            annotations = annotations
                .Select(annotation => annotation.Kind == selected ? annotation with { Style = annotation.Style with { Option = picked } } : annotation)
                .ToArray();
        }

        _document.Load(annotations);
        _document.SelectedId = annotations.First(annotation => annotation.Kind == selected).Id;
        PositionToolbar();
        UpdateToolbarChrome();
        _canvas.Invalidate();
        RefuseWipe(T("有标注时右键不清空"));
    }

    /// <summary>
    /// --ui-snapshots（第 5d 批）：选区里摆 3 × 3 条两行的文字（行 = 无底 / 描边 / 底色，列 = 小 / 中 / 大，中英文混排，
    /// 有白字黑描边、黄底黑字）。editing 是在第几条上打开输入框（不全选）：和收下后的那张逐像素比，只该差一圈焦点环和光标。
    /// </summary>
    internal void ShowProbeTexts(int? editing)
    {
        CommitText();
        var area = _session.Selection;
        var colors = new[,]
        {
            { AnnotationPalette.Red, AnnotationPalette.White, AnnotationPalette.Pink },
            { AnnotationPalette.Red, 5, AnnotationPalette.White },
            { AnnotationPalette.Yellow, AnnotationPalette.Red, AnnotationPalette.White },
        };
        var texts = new List<Annotation>();
        for (var option = 0; option < 3; option++)
        {
            for (var weight = 0; weight < 3; weight++)
            {
                var origin = new RectD(
                    area.X + area.Width * (0.04 + weight * 0.3), area.Y + area.Height * (0.06 + option * 0.32), 0, 0);
                texts.Add(AnnotationRenderer.Measured(
                    new Annotation
                    {
                        Kind = AnnotationKind.Text, Rect = origin, Text = "标注 Kitty\n第二行 gy",
                        Style = new AnnotationStyle(colors[option, weight], weight, option),
                    },
                    _scale));
            }
        }

        _document.Load(texts);
        PositionToolbar();
        UpdateToolbarChrome();
        if (editing is { } index)
        {
            ShowText(default, texts[index], selectAll: false);
        }

        _canvas.Invalidate();
    }

    /// <summary>画了标注，或正在输入还没收下的字：会把它们清掉的操作都不做（mac hasAnnotations）。</summary>
    internal bool HasAnnotations
        => _document.Items.Count > 0 || !string.IsNullOrWhiteSpace(_textEditor?.Text);

    public FrozenScreen Screen => _screen;

    /// <summary>--ui-snapshots 用：现在的选区（M4 取截图历史的原图）。</summary>
    internal RectD ProbeSelection => _session.Selection;

    /// <summary>选区 + 标注合成成 PNG（像素和冻结帧 1:1；按窗口的形状出的四周多一圈阴影边，见 Dressed）。</summary>
    public async Task<byte[]?> ExportPngAsync()
    {
        if (_bitmap is null || _session.SelectionScreen != _screen || !_session.HasSelection)
        {
            return null;
        }

        // 打着字就点了拷贝 / 保存 / 钉图：先把字收下（mac output 先 endEditing）
        CommitText();
        Dressed = null;
        try
        {
            // 跨屏的选区（PLAN-v30 §4）：各块屏的冻结帧拼起来（跨屏时没有标注）
            if (_session.Spans)
            {
                return await _session.SpanningPngAsync();
            }

            // 单击的整扇窗口（开着「窗口截图带阴影」）、按住 Ctrl 一起截的几扇：按窗口的形状出图；不成照旧裁
            if (DressedWindows() is { } windows && await ExportWindowsAsync(windows) is { } dressed)
            {
                return dressed;
            }

            // 照旧裁的那条路也按框的形状裁（框是窗口的圆角就裁窗口的，块 4 复查 A9）
            using var target = RenderSelection(_session.Selection, SelectionRadius * (float)_scale);
            return target is null ? null : await WindowShadowShot.PngAsync(target);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.export-failed", ex);
            return null;
        }
    }

    /// <summary>
    /// 冻结帧里选区那一块 + 标注，像素和冻结帧 1:1；corner 是四角裁多大的圆（像素，0 = 直角）。出图、在图上选字认字都用它。
    /// 冻结帧已经放掉时 null。
    /// </summary>
    private CanvasRenderTarget? RenderSelection(RectD selection, float corner)
    {
        if (_bitmap is null)
        {
            return null;
        }

        var width = Math.Max(1, (int)Math.Ceiling(selection.Width));
        var height = Math.Max(1, (int)Math.Ceiling(selection.Height));
        var target = new CanvasRenderTarget(_canvas, width, height, 96);
        using var ds = target.CreateDrawingSession();
        ds.Clear(Windows.UI.Color.FromArgb(0, 0, 0, 0));
        // 截图圆角（PLAN-v26 S4）：四角透明
        using var clip = corner > 0
            ? Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateRoundedRectangle(ds, 0, 0, width, height, corner, corner)
            : null;
        using (clip is null ? null : ds.CreateLayer(1, clip))
        {
            ds.DrawImage(
                _bitmap,
                new Windows.Foundation.Rect(0, 0, width, height),
                new Windows.Foundation.Rect(selection.X, selection.Y, width, height));
            AnnotationRenderer.Draw(
                ds, _document.Items, _screen, _bitmap,
                new PointD(selection.X, selection.Y), 1, _scale, selection);
        }

        return target;
    }

    /// <summary>
    /// 文字原位输入（PLAN-v9-annotate T6–T8，mac beginEditing；输入框是 AnnotationTextBox，和长图标注共用）：在点下的位置（文字左上角）打字。
    /// existing 是双击的已有文字（E12）：照它的位置、样式、原文打开、全选，编辑时画面上先不画它，收下时换掉同一条。
    /// </summary>
    private void ShowText(PointD point, Annotation? existing = null, bool selectAll = true)
    {
        if (_session.SelectionScreen != _screen || !_session.HasSelection ||
            (existing is null && !_session.Selection.Contains(point)))
        {
            return;
        }

        CommitText();
        if (existing is not null)
        {
            _style = existing.Style;
        }

        // 指针在打着的字上滚滚轮也换字号（mac wheelRestyle）
        _textEditor = new AnnotationTextBox(
            _root, existing is null ? point : new PointD(existing.Rect.X, existing.Rect.Y), existing, _style, _scale, 1 / _scale,
            new AnnotationTextBox.Actions(CommitText, StepStyle, _canvas.Invalidate, e => StepStyle(WheelStep(e)), () =>
            {
                // 开着菜单在输入框上按右键：按下时已经收了菜单，松手这一下不再往下走（mac rightMouseDown 收了菜单就返回）
                if (!_rightClosedMenu)
                {
                    RightClickWhileTyping();
                }
            }));
        _textEditor.Open(existing is not null && selectAll);
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>收下输入的文字：新的加在最上面并选中；重新编辑的换掉原来那条，清空了就删掉（都记一步撤销，没变不记）。</summary>
    private void CommitText()
    {
        if (_textEditor is not { } editor)
        {
            return;
        }

        _textEditor = null;
        var existing = editor.Existing;
        var edited = editor.Finished();
        editor.Close();
        // 全是空白的不要
        var keep = edited.IsMeaningful(_scale);
        var next = existing is null
            ? keep ? _document.Items.Append(edited) : _document.Items
            : _document.Items.Where(item => keep || item.Id != existing.Id)
                .Select(item => item.Id == edited.Id ? edited : item);
        _document.Commit(next);
        // 收下后选中这条（同画完自动选中）；清空后那条已经删了
        _document.SelectedId = keep ? edited.Id : null;
        if (existing is not null && _tool is { } tool)
        {
            _style = AnnotationStyle.Remembered(SettingsService.Current.ScreenshotToolStyles, tool);
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
        _canvas.Focus(FocusState.Programmatic);
    }

    /// <summary>点中的标注：选区里最上面那条，选区外只认选中的那条（规则见 Core 的 Annotation.Hit）。</summary>
    private Annotation? HitAnnotation(PointD point)
        => Annotation.Hit(_document.Items, point, _session.LocalTo(_screen), _document.SelectedId, _scale);

    /// <summary>按在选中标注的哪个手柄上（半径 7 DIP 内最近的）：按下时比选区的边优先，两者叠在一起时拖的是标注（mac）。</summary>
    private (Annotation Annotation, AnnotationHandle Handle, PointD Point)? AnnotationHandleAt(PointD point)
    {
        if (_textEditor is not null || _document.Selected is not { } selected)
        {
            return null;
        }

        (AnnotationHandle Handle, PointD Point)? best = null;
        var bestDistance = 7 * _scale;
        foreach (var grip in selected.Handles(_scale))
        {
            var distance = Math.Sqrt(Math.Pow(grip.Point.X - point.X, 2) + Math.Pow(grip.Point.Y - point.Y, 2));
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                best = grip;
            }
        }

        return best is { } found ? (selected, found.Handle, found.Point) : null;
    }

    /// <summary>正拖着标注（画、挪、改大小）：撤销 / 重做 / 删除 / 复制 / 方向键都不响应，不然松手时记的那一步和栈对不上（B8）。</summary>
    private bool IsDraggingAnnotation => _drag is DragKind.Annotate or DragKind.MoveAnnotation or DragKind.ResizeAnnotation ||
                                         (_drag == DragKind.DoublePress && _double is { Annotation: true });

    private void DeleteSelectedAnnotation()
    {
        if (IsDraggingAnnotation || !_document.DeleteSelected())
        {
            return;
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>拖本体挪动：Shift 锁在移动多的那个方向上（E7）。</summary>
    private void MoveSelectedAnnotation()
    {
        if (_dragOriginal is not { } original)
        {
            return;
        }

        var dx = _cursor.X - _annotationStart.X;
        var dy = _cursor.Y - _annotationStart.Y;
        if (IsDown(Windows.System.VirtualKey.Shift))
        {
            if (Math.Abs(dx) > Math.Abs(dy))
            {
                dy = 0;
            }
            else
            {
                dx = 0;
            }
        }

        // 至少留一截在选区里（mac kept）
        _document.Replace(original.Moved(dx, dy).Kept(_session.LocalTo(_screen), _scale));
        _canvas.Invalidate();
    }

    /// <summary>拖手柄（E4–E6）：手柄和光标保持按下时的距离；Shift 正方形 / 45° / 对称的弧（规则在 Core 的 Resized）。</summary>
    private void ResizeSelectedAnnotation()
    {
        if (_dragOriginal is not { } original)
        {
            return;
        }

        var target = new PointD(_cursor.X + _dragOffset.X, _cursor.Y + _dragOffset.Y);
        _document.Replace(original.Resized(
            _dragHandle, target, IsDown(Windows.System.VirtualKey.Shift), _scale, fromCenter: IsDown(Windows.System.VirtualKey.Menu),
            within: _session.LocalTo(_screen)));
        _canvas.Invalidate();
    }

    /// <summary>Ctrl+D：选中的标注复制一份，往右下偏 12 DIP、放在最上面并选中（序号换成下一个号，E9）。</summary>
    private void DuplicateSelectedAnnotation()
    {
        if (IsDraggingAnnotation || _textEditor is not null || _document.Selected is not { } selected)
        {
            return;
        }

        var copy = Duplicate(selected, 12 * _scale).Kept(_session.LocalTo(_screen), _scale);
        _document.Commit(_document.Items.Append(copy));
        _document.SelectedId = copy.Id;
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>复制一份（新 Id），序号换成下一个号。</summary>
    private Annotation Duplicate(Annotation original, double offset)
    {
        var copy = original.Duplicated(offset, offset);
        return copy.Kind == AnnotationKind.Counter ? copy with { Number = Annotation.NextCounter(_document.Items) } : copy;
    }

    /// <summary>
    /// 方向键：选中了标注就挪标注（接着挪的几下合成一步撤销，AnnotationDocument.Nudge），点过边 / 角就只动它，否则挪整个选区；
    /// 1、Shift 10（E10，mac nudge）。
    /// </summary>
    private void Nudge(double dx, double dy)
    {
        if (IsDraggingAnnotation || _drag != DragKind.None || _session.SelectionScreen != _screen || !_session.HasSelection)
        {
            return;
        }

        // 挪标注按 DIP，动选区按冻结帧的像素（和尺寸胶囊上的数一个单位，mac bd77cdb8）
        double step = IsDown(Windows.System.VirtualKey.Shift) ? 10 : 1;
        var selection = _session.Selection;
        if (_session.Mode == ScreenshotMode.Capture && _document.Selected is { } mark)
        {
            _document.Nudge(mark.Moved(dx * step * _scale, dy * step * _scale).Kept(selection, _scale), Environment.TickCount64);
            UpdateToolbarChrome();
            _canvas.Invalidate();
            return;
        }

        _session.SetSelection(_screen, _activeHandle is { } handle
            ? SelectionChrome.Nudged(selection, handle, dx * step, dy * step, DragBounds(), RegionMath.MinimumSide * _scale)
            : RegionMath.Moved(selection, dx * step, dy * step, DragBounds()));
    }

    internal static readonly Microsoft.Graphics.Canvas.Geometry.CanvasStrokeStyle SelectionDash = new() { CustomDashStyle = new[] { 4f, 3f } };

    /// <summary>
    /// 选中标注的样子（E2，mac updateAnnotationChrome）：1 DIP 粉色虚线框 [4, 3]，离外框 3、取整到整点，线类（箭头、直线、
    /// 荧光笔）不画框；手柄是白色 9 圆 + 1.5 粉环，弯曲手柄小一号 7。
    /// </summary>
    private void DrawAnnotationSelection(Microsoft.Graphics.Canvas.CanvasDrawingSession ds)
    {
        if (_textEditor is not null || _document.Selected is not { } annotation)
        {
            return;
        }

        if (annotation.Kind is not (AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter))
        {
            var bounds = ToDip(annotation.Outline(_session.LocalTo(_screen), _scale));
            var frame = new Windows.Foundation.Rect(
                Math.Floor(bounds.X - 3) + 0.5, Math.Floor(bounds.Y - 3) + 0.5,
                Math.Ceiling(bounds.Width + 6), Math.Ceiling(bounds.Height + 6));
            ds.DrawRectangle(frame, Accent, 1, SelectionDash);
        }

        foreach (var (handle, point) in annotation.Handles(_scale))
        {
            var center = new System.Numerics.Vector2((float)(point.X / _scale), (float)(point.Y / _scale));
            var radius = handle == AnnotationHandle.Bend ? 3.5f : 4.5f;
            ds.FillCircle(center, radius, HandleFill);
            ds.DrawCircle(center, radius, Accent, 1.5f);
        }
    }

    private void ResetAnnotations()
    {
        _document.Reset();
        _draft = null;
        _group.Clear();
        _grouped = null;
        _activeHandle = null;
    }

    /// <summary>撤销 / 重做：先收下打着的字；拖着标注时不响应；栈空时提示音（mac NSSound.beep）。</summary>
    private void Undo() => StepHistory(redo: false);

    private void Redo() => StepHistory(redo: true);

    private void StepHistory(bool redo)
    {
        // 跨屏时出的图不带标注：撤销、重做把打码放回来的话，屏上盖着、出去的图没盖（PLAN-v64 §8）
        if (IsDraggingAnnotation || RefusedBySpan())
        {
            return;
        }

        CommitText();
        // 选区已经挪到别的屏上去了：这块屏上画过的也不放回来
        if (_session.SelectionScreen != _screen || !(redo ? _document.Redo() : _document.Undo()))
        {
            Beep();
            return;
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>挡下会清掉标注的操作：提示音 + 顶部提示说怎么退出（mac refuseWipe）。</summary>
    private void RefuseWipe(string what)
    {
        Beep();
        Flash(what + " · " + T("Esc 退出"), 1500);
    }

    private static void Beep() => MessageBeep(0xFFFFFFFF);

    /// <summary>做不了的事：提示音 + 顶部说为什么 + 播报（mac startScroll / startRecording / switchToRecording 的那一套）。没有原因 = 做成了。</summary>
    private void Refuse(string? reason)
    {
        if (reason is null)
        {
            return;
        }

        Beep();
        Flash(reason, 1500);
        Announce(reason.Replace(HintDot, SelectionAnnouncement.Comma));
    }

    /// <summary>S / A 键、工具栏「长截图」：选区太矮（REVIEW G4）、跨屏时开始不了。</summary>
    private void StartScrolling(bool up = false, bool autoScroll = false) => Refuse(_session.BeginScrolling(up, autoScroll));

    /// <summary>录屏的 Enter、双击、●：选区太小时开始不了。</summary>
    private void StartRecording() => Refuse(_session.BeginRecordingSelection());

    /// <summary>选好了（松手、单击选中）：读屏说选中多大（mac isAdjusting 变成 true 的那一下）。</summary>
    private void AnnounceSelection()
    {
        if (_session.HasSelection && _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record)
        {
            Announce(T("已选中 {0}", $"{Math.Round(_session.Selection.Width)} × {Math.Round(_session.Selection.Height)}"));
        }
    }


    public void ShowOverlay(bool key)
    {
        _key = key;
        // 先隐身（DWM cloak）再露出来，冻结帧画上第一帧才去掉：窗口每次新建，Win2D 还没画时 WinUI 先合成
        // 一帧白底，整块屏闪一下白（0.1.0 用户反馈）。隐身的窗口照样能激活、照样合成，只是不上屏。
        SetCloaked(true);
        AppWindow.MoveAndResize(new RectInt32(
            _screen.Bounds.Left, _screen.Bounds.Top, _screen.Bounds.Width, _screen.Bounds.Height));
        DisableRoundCorners();
        PlaceAgain();
        // 不带参数的 AppWindow.Show() 会激活窗口：多屏时后露出来的那块屏把前台抢走，键盘落在排在最后的那块屏，不在光标那块屏
        AppWindow.Show(activateWindow: key);
        if (key)
        {
            Activate();
            DispatcherQueue.TryEnqueue(() =>
            {
                _canvas.Focus(FocusState.Programmatic);
            });
        }
        else
        {
            ShowWindow(_hwnd, 4); // SW_SHOWNOACTIVATE
        }

        PInvoke.GetCursorPos(out var cursor);
        _cursor = new PointD(cursor.X - _screen.Bounds.Left, cursor.Y - _screen.Bounds.Top);
        UpdateHover();
        _canvas.Invalidate();
        _timer?.Start();
    }

    public void AuditAccessibility() => AccessibilityAudit.Run(_root, "screenshot");

    public void Invalidate()
    {
        PositionToolbar();
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _hover = null;
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        // REVIEW R64 D：按键只挂在画布上。以前只有起始那块屏的遮罩在代码激活时给画布焦点；
        // 多屏时到另一块屏上框选（点一下就激活了那扇窗），焦点没落到画布上，Enter / Esc / 1–5 都没反应。
        if (args.WindowActivationState != WindowActivationState.Deactivated)
        {
            DispatcherQueue.TryEnqueue(() => _canvas.Focus(FocusState.Programmatic));
        }
        else if (_session.LeavesScreensLive)
        {
            // 只冻结了这一块屏（设置 › 截图「只冻结鼠标所在的屏幕」，同 mac）：还没框选时点到别的屏上的程序就收起这次框选
            // （那一下照常给了那个程序）；选了、画了的不收，点回遮罩接着来。前台换成自己的窗口（工具栏的弹层、另存为）不算
            DispatcherQueue.TryEnqueue(() =>
            {
                IntPtr front;
                unsafe
                {
                    front = (IntPtr)PInvoke.GetForegroundWindow().Value;
                }

                if (!_session.HasSelection && front != IntPtr.Zero && !ElementFinder.IsOwn(front))
                {
                    _session.Cancel();
                }
            });
        }
    }

    /// <summary>
    /// 工具栏（mac EditorToolbar，PLAN-v9-annotate U1 / U2）：左段把手 ｜ 10 个工具 ｜ 撤销、重做；右段识字、翻译、长截图、录屏、钉图 ｜
    /// 存储 + ▾ ｜（从历史打开时「完成」）取消、拷贝（粉色实心圆钮）。翻译、录屏功能关着时没有它们的按钮。当前工具是一块在工具间滑动的底块（U3）。
    /// 把手、按钮之间、两头按住能拖开工具栏，双击回去（Drag.cs）；按钮自己接点按。
    /// 录屏模式只有录制条：四个开关 ｜ 取消、开始（粉色实心圆钮 + 圆点），没有把手，同样能拖（PLAN-v50）。
    /// </summary>
    private Border BuildToolbar()
    {
        // ponytail: 全部的钮连两头的空约 915 宽。屏幕更窄时（竖屏 125%、1280 宽 150%）钮收成 28、共约 827，不然最右的 ✓ 在屏幕外面；
        // 再窄的（1280 宽 175%）还是放不下，要再收就藏掉几颗
        _barButton = _session.Mode != ScreenshotMode.Record && _screen.Width / Math.Max(1, _screen.Scale) < 915 ? 28 : 32;
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var kind in AnnotationKinds.All)
        {
            var name = T(AnnotationKinds.Title(kind));
            var button = ShotButton(ToolGlyph(kind), name, name, ShotKeys.IdFor(kind));
            var chosen = kind;
            button.Click += Act(() => SelectTool(chosen));
            _toolButtons.Add((kind, button));
            tools.Children.Add(button);
        }

        // 当前工具的底块（mac 32 × 32、圆角 12、截图强调色，PLAN-v42）
        _toolChip = new Border
        {
            Width = _barButton,
            Height = 32,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _chipTool = null;
        var toolLayer = new Grid();
        toolLayer.Children.Add(_toolChip);
        toolLayer.Children.Add(tools);

        var extras = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        // 裁剪（PLAN-v11 F11，mac X17）：十一种工具之外单独一个，开着时在选区里拖框裁小。
        _cropButton = ShotButton(Glyphs.Crop, T("裁剪"), T("裁剪"), "crop");
        _cropButton.Click += Act(ToggleCrop);
        _singleScreenButtons.Add(_cropButton);
        extras.Children.Add(_cropButton);
        _undoButton = ShotButton(Glyphs.Undo, T("撤销"), T("撤销"), "undo");
        _undoButton.Click += Act(Undo);
        _singleScreenButtons.Add(_undoButton);
        extras.Children.Add(_undoButton);
        _redoButton = ShotButton(Glyphs.Redo, T("重做"), T("重做"), "redo");
        _redoButton.Click += Act(Redo);
        _singleScreenButtons.Add(_redoButton);
        extras.Children.Add(_redoButton);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var actionItems = new List<(string Glyph, string Tip, string Name, string ShotId, Action Run)>();
        if (_session.Mode != ScreenshotMode.Record)
        {
            // 叫法同 mac 全家：拷贝 / 存储 / 另存为… / 识字并拷贝 / 钉到屏幕（REVIEW R97）
            actionItems.Add((Glyphs.Ocr, T("识字并拷贝"), T("识字并拷贝"), "recognize", RecognizeSelection));
            if (Features.IsOn(Feature.Translate))
            {
                actionItems.Add((Glyphs.Translate, T("翻译"), T("翻译"), "translate", TranslateSelection));
            }

            actionItems.Add((Glyphs.LongScreenshot, T("长截图"), T("长截图"), "scroll", () => StartScrolling()));
            if (Features.IsOn(Feature.Recording))
            {
                actionItems.Add((Glyphs.Record, T("录屏"), T("录屏"), "record", SwitchToRecording));
            }

            actionItems.Add((Glyphs.Pin, T("钉到屏幕"), T("钉到屏幕"), "pin", () => _ = PinSelectionAsync()));
        }

        foreach (var item in actionItems)
        {
            var button = ShotButton(item.Glyph, item.Tip, item.Name, item.ShotId);
            var run = item.Run;
            button.Click += Act(run);
            // 识字、翻译右边各一颗 ▾（PLAN-v50，mac 0.12.0；在 .PickText.cs）：换这一次的方式、译成什么语言和先用哪家服务（.Translate.cs）
            if (item.ShotId == "recognize")
            {
                _recognizeButton = button;
            }
            else if (item.ShotId == "translate")
            {
                _translateButton = button;
            }

            actions.Children.Add(item.ShotId switch
            {
                "recognize" when CanPickText => CaretPair(
                    button, ToolbarButton(Glyphs.ChevronDown, T("识字的方式"), T("识字的方式")), T("识字的方式"), RecognizeEntries),
                "translate" => CaretPair(
                    button, ToolbarButton(Glyphs.ChevronDown, T("翻译的方式"), T("翻译的方式")), T("翻译的方式"), TranslateEntries),
                _ => button,
            });
            if (item.ShotId is "scroll" or "record")
            {
                _singleScreenButtons.Add(button);
            }
        }

        if (_session.Mode != ScreenshotMode.Record)
        {
            actions.Children.Add(PastePair());
        }

        // 和 mac 一样（EditorToolbar）：保存 + 旁边的 ▾（保存到文件夹 / 另存为…），最右是 ✕ 取消、✓ 复制。
        // 以前只有一个快速保存、复制是两张纸的图标，用户找不到「保存」和「完成」（0.1.0 反馈）。
        if (_session.Mode != ScreenshotMode.Record)
        {
            actions.Children.Add(Separator());
            var save = ShotButton(Glyphs.Save, T("存储"), T("存储"), "save");
            save.Click += Act(() => _ = _session.SaveSelectionAsync(saveAs: false));
            actions.Children.Add(CaretPair(
                save, ShotButton(Glyphs.ChevronDown, T("更多存储选项"), T("更多存储选项"), "saveAs"), T("存储选项"), SaveEntries));
            actions.Children.Add(Separator());
        }

        var close = ToolbarButton(Glyphs.Close, T("取消（Esc）"), T("取消"), _barButton);
        close.Click += Act(FinishOrArm);
        actions.Children.Add(close);
        if (_session.Mode != ScreenshotMode.Record)
        {
            var done = AccentCircleButton(
                // ✓ 13 号粗、onAccent（黄、橙、绿强调色上是黑的，mac）
                new FontIcon
                {
                    Glyph = Glyphs.Check, FontSize = 16.8, FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(OnShotAccent),
                },
                T("拷贝（Enter）"), T("拷贝"));
            done.Click += Act(CopySelection);
            Motion.PressScale(done, 0.90f, MotionCurves.FadeInSeconds);
            AttachRebind(done, "copy", T("拷贝"));
            // ✕ 和拷贝之间 4（mac setCustomSpacing(4, after: cancel)；栈的间距是 2）
            done.Margin = new Thickness(2, 0, 0, 0);
            actions.Children.Add(done);
        }
        else
        {
            var start = AccentCircleButton(
                new Microsoft.UI.Xaml.Shapes.Ellipse
                {
                    Width = 10, Height = 10, Fill = new SolidColorBrush(OnShotAccent),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
                L10n.Id("shot.keyTip", "{0}（{1}）", T("开始录制"), "Enter"), T("开始录制"));
            start.Click += Act(StartRecording);
            Motion.PressScale(start, 0.90f, MotionCurves.FadeInSeconds);
            // ✕ 和 ● 隔 4（间距 2 + 2，同 mac 录制条；录制 HUD 的 ✕ ■ 照这个对齐，PLAN-v43）
            start.Margin = new Thickness(2, 0, 0, 0);
            actions.Children.Add(start);
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = BarGap };
        _capsules.Clear();
        void AddCapsule(Border capsule)
        {
            row.Children.Add(capsule);
            _capsules.Add(capsule);
        }

        if (_session.Mode == ScreenshotMode.Record)
        {
            // 录屏时不需要标注工具，只留录制条。
            toolLayer.Visibility = Visibility.Collapsed;
            extras.Visibility = Visibility.Collapsed;
            // mac RecordBar：一段胶囊 [GIF] ｜ [五个开关] ｜ [取消][● 开始]
            // 右边 6.5 由胶囊留（right: 5.5）；原来这里另加 2，● 比录制控制条的 ■ 靠左 2.5，开录那一下 ■ 落不到 ● 上（PLAN-v52）
            var record = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            record.Children.Add(BuildRecordBar());
            record.Children.Add(Separator());
            record.Children.Add(actions);
            AddCapsule(Capsule(record, right: 5.5));
        }
        else
        {
            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            left.Children.Add(BarGrip());
            left.Children.Add(toolLayer);
            left.Children.Add(Separator());
            left.Children.Add(extras);
            AddCapsule(Capsule(left));
        }

        if (_session.Mode != ScreenshotMode.Record)
        {
            AddCapsule(Capsule(actions, right: 5.5));
        }

        var toolbar = new Border
        {
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Child = DragSurface(row),
            Visibility = Visibility.Collapsed,
        };
        Canvas.SetZIndex(toolbar, 10);
        DragToolbar(toolbar);
        RebindOnRightTap(toolbar);
        return toolbar;
    }

    /// <summary>
    /// 工具栏的一段（mac HUDBar，PLAN-v42 样式对齐）：高 40、圆角 16（panel）、深色 HUD 材质（HudMaterial）、
    /// 外 0.5 black 0.5 + 内 0.5 white 0.14 两圈描边（材质内缩 0.5、圆角 15.5，同心）。按钮 32 高竖着居中，
    /// 左右离外沿 4.5（外圈 0.5 + 内圈 0.5 + 3.5 = mac 材质内缩 0.5 + 栈 4）；右段、录制条右边 6.5（mac edgeInsets.right = 6，块 4 复查 A27）。
    /// </summary>
    internal static Border Capsule(UIElement child, double right = 3.5) => new()
    {
        Height = 40,
        CornerRadius = new CornerRadius(16),
        BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
        BorderThickness = new Thickness(0.5),
        Child = new Border
        {
            CornerRadius = new CornerRadius(15.5),
            Padding = new Thickness(3.5, 0, right, 0),
            Background = HudMaterial(bar: true),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Child = child,
        },
    };

    /// <summary>
    /// 栏的深色 HUD 材质（块 4 复查 C6，mac HUDBar 的 .hudWindow + vibrantDark、withinWindow：模糊窗口里的冻结帧）：工具栏和冻结帧在
    /// 同一棵 XAML 树里，用窗口内的 AcrylicBrush 模糊下面的 Win2D 画布；系统「透明效果」关着、省电时它自己退成 FallbackColor
    /// （= HudFill，降低透明度时 0.97 不透明）。ponytail: 着色 / 亮度两档是照着 mac 深色 HUD 估的，没并排比过，真机看了再调。
    /// </summary>
    /// <param name="bar">
    /// 工具栏、录制条、样式托盘这几条窄栏浅一档（mac HUD.barFill：0.82 → 0.70，两档照这个比例减）：上面几乎都是主文字色的图标，压得住；
    /// 菜单、译文卡片字多，照旧。增强对比度时不调浅（降低透明度时材质自己就退成平的了）。
    /// </param>
    internal static Brush HudMaterial(bool bar = false)
    {
        var share = bar && !Theme.IncreaseContrast ? 0.70 / 0.82 : 1;
        return new AcrylicBrush
        {
            TintColor = Color.FromArgb(255, 28, 28, 28),
            TintOpacity = 0.72 * share,
            TintLuminosityOpacity = 0.86 * share,
            FallbackColor = Theme.Shot.HudFill,
        };
    }

    /// <summary>分隔线（mac 1 × 18、white 0.14、两边各 4）。</summary>
    internal static Border Separator() => new()
    {
        Width = 1,
        Height = 18,
        Background = new SolidColorBrush(Theme.Shot.HudSeparator),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(4, 0, 4, 0),
    };

    /// <summary>样式托盘摆在哪（DIP，露着时才算数）。</summary>
    private RectD _trayFrame;

    /// <summary>托盘跟上：该给谁看（打着的字 → 选中的标注 → 当前工具）、选中状态、位置。</summary>
    private void UpdateStyleTray()
    {
        AnnotationKind? kind = _textEditor is not null ? AnnotationKind.Text : _document.Selected?.Kind ?? _tool;
        if (kind is not { } owner || _toolbar.Visibility != Visibility.Visible || _session.Mode != ScreenshotMode.Capture)
        {
            _styleTray.Visibility = Visibility.Collapsed;
            UpdateSizeCapsule();
            return;
        }

        // 换工具前托盘露着：记下旧的位置和宽，排好新的以后从那里 settle 过去（C4）
        var wasShown = _styleTray.Visibility == Visibility.Visible;
        var oldLeft = Canvas.GetLeft(_styleTray);
        var oldTop = Canvas.GetTop(_styleTray);
        var oldWidth = _styleTray.ActualWidth;
        var rebuilt = _styleTray.Update(
            owner, ShownStyle,
            _textEditor is null && _document.Selected is { Kind: AnnotationKind.Counter } counter ? counter.Number : null);
        _styleTray.Visibility = Visibility.Visible;
        if (!wasShown)
        {
            Motion.Unfade(_styleTray);
        }

        _toolbar.UpdateLayout();
        var anchor = _toolButtons.FirstOrDefault(entry => entry.Tool == owner).Button;
        var toolbarLeft = Canvas.GetLeft(_toolbar) is var left && double.IsNaN(left) ? 0 : left;
        var toolbarTop = Canvas.GetTop(_toolbar) is var top && double.IsNaN(top) ? 0 : top;
        var center = toolbarLeft + 16;
        if (anchor is not null)
        {
            var at = anchor.TransformToVisual(_toolbar).TransformPoint(new Windows.Foundation.Point(0, 0));
            center = toolbarLeft + at.X + anchor.ActualWidth / 2;
        }

        var size = _styleTray.PreferredSize;
        // 托盘在栏外侧（选区下方的栏往下、上方的栏往上）；栏放进了选区、在选区旁边时翻到栏上方；叠不下换另一边（PLAN-v29 S2，同 mac）
        var above = _toolbarSide != ToolbarSide.Below;
        var barHeight = _toolbar.DesiredSize.Height;
        var y = above ? toolbarTop - size.Height - 6 : toolbarTop + barHeight + 6;
        if (y < 0 || y + size.Height > _screen.Height / _scale)
        {
            y = above ? toolbarTop + barHeight + 6 : toolbarTop - size.Height - 6;
        }

        // 栏在选区旁边：托盘夹在那一侧、不伸进选区；栏在选区里：夹在选区里离边 8（SelectionChrome.TrayLane）；否则夹在屏内 10（mac 10，PLAN-v42）
        var (laneMin, laneMax) = (10.0, _screen.Width / _scale - 10);
        var selectionDip = ToDip(VisiblePart(_session.Selection));
        if (_session.SelectionScreen == _screen &&
            SelectionChrome.TrayLane(new RectD(toolbarLeft, toolbarTop, _toolbar.DesiredSize.Width, barHeight),
                new RectD(selectionDip.X, selectionDip.Y, selectionDip.Width, selectionDip.Height), size.Width, _screen.Width / _scale) is { } lane)
        {
            (laneMin, laneMax) = lane;
        }

        var x = Math.Clamp(center - size.Width / 2, laneMin, Math.Max(laneMin, laneMax - size.Width));
        var trayTop = Math.Clamp(y, 0, Math.Max(0, _screen.Height / _scale - size.Height));
        Canvas.SetLeft(_styleTray, x);
        Canvas.SetTop(_styleTray, trayTop);
        // 尺寸胶囊让着托盘（mac barFrames 算上它）
        _trayFrame = new RectD(x, trayTop, size.Width, size.Height);
        UpdateSizeCapsule();
        if (rebuilt && wasShown && !double.IsNaN(oldLeft) && !double.IsNaN(oldTop))
        {
            var (dx, dy, speed) = _trayShade.Slide(new RectD(oldLeft, oldTop, oldWidth, size.Height), _trayFrame);
            Motion.SlideFrom(_styleTray, dx, dy, MotionCurve.Settle, speed);
            Motion.WidthFrom(_styleTray, oldWidth, size.Width, MotionCurve.Settle);
            _canvas.Invalidate();
        }

        _trayRoot = (Math.Clamp((center - x) / size.Width, 0, 1), trayTop > toolbarTop);
        if (!wasShown)
        {
            GrowTray(BarDelayMs);
        }
    }

    /// <summary>工具栏上的图标（mac Annotation.Tool.symbol）。</summary>
    internal static string ToolGlyph(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Rectangle => Glyphs.ToolRectangle,
        AnnotationKind.Ellipse => Glyphs.ToolEllipse,
        AnnotationKind.Arrow => Glyphs.ToolArrow,
        AnnotationKind.Line => Glyphs.ToolLine,
        AnnotationKind.Pen => Glyphs.ToolPen,
        AnnotationKind.Highlighter => Glyphs.ToolHighlighter,
        AnnotationKind.Text => Glyphs.ToolText,
        AnnotationKind.Counter => Glyphs.ToolCounter,
        AnnotationKind.Mosaic => Glyphs.ToolMosaic,
        AnnotationKind.Spotlight => Glyphs.ToolSpotlight,
        _ => Glyphs.ZoomIn,
    };

    /// <summary>深色栏上图标的字号：mac 15 点的符号 × 1.29（图标字体四周留边，字号要比点数大；PLAN-v75 §1）。</summary>
    internal const double BarGlyphSize = 19.4;

    internal static Button ToolbarButton(string label, string tooltip, string automationName, double width = 32)
    {
        var glyph = label.Length >= 1 && label[0] >= '\uE000' && label[0] <= '\uF8FF';
        var button = new Button
        {
            Content = glyph
                ? new FontIcon
                {
                    Glyph = label,
                    FontSize = BarGlyphSize,
                    Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                }
                : label.Length == 0
                    ? new FontIcon { Glyph = Glyphs.Palette, FontSize = 14 }
                    : new TextBlock
                    {
                        Text = label,
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                    },
            Width = width,
            Height = 32,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            // mac 的栏按钮：悬停圆角 12 的 white 0.10 底（和栏同心）、按下不换色、禁用整颗 0.35；HUD 一律深色（PLAN-v42）
            CornerRadius = new CornerRadius(12),
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            // 不抢焦点：按键都挂在画布上，按钮拿了焦点数字键、Esc 就没反应了，空格 / Enter 还会再点一下它
            AllowFocusOnInteraction = false,
        };
        Dress(button);
        ToolTipService.SetToolTip(button, tooltip);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, automationName);
        return button;
    }

    /// <summary>
    /// 深色栏上的钮共用的反应（mac BarButton）：悬停垫一块浅底，按下不换色、缩到 0.90，灰着整颗 0.35。hovers：色点、选项段、
    /// 当前工具那颗悬停不出底（以后变了用 SetHovers）。
    /// </summary>
    internal static void Dress(Button button, bool hovers = true)
    {
        var hover = new SolidColorBrush(hovers ? HoverFill : Colors.Transparent);
        var clear = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = hover;
        button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBorderBrushPointerOver"] = clear;
        button.Resources["ButtonBorderBrushPressed"] = clear;
        void Dim() => button.Opacity = button.IsEnabled ? 1 : 0.35;
        button.IsEnabledChanged += (_, _) => Dim();
        // 还没进窗口就禁用的（刚建好的撤销、GIF 开着时的声音）不一定有上面那个事件
        button.Loaded += (_, _) => Dim();
        HoverFade(button, MotionCurves.FadeOutSeconds);
        // 和 ▾ 拼成一颗的（CaretPair）缩整颗
        Motion.PressScale(
            button, 0.90f, MotionCurves.FadeInSeconds, () => button.Parent is StackPanel { Tag: PairTag } pair ? pair : button);
    }

    /// <summary>悬停底换过去用多久（mac Beat.hover 0.10；菜单里的行当场换 = 0）：系统的钮自带 0.083 秒的，模板套上以后改掉。</summary>
    internal static void HoverFade(Button button, double seconds)
        => button.Loaded += (_, _) =>
        {
            if (VisualTreeHelper.GetChildrenCount(button) > 0 && VisualTreeHelper.GetChild(button, 0) is ContentPresenter presenter)
            {
                presenter.BackgroundTransition = seconds > 0 ? new BrushTransition { Duration = TimeSpan.FromSeconds(seconds) } : null;
            }
        };

    internal static void SetHovers(Button button, bool on)
    {
        if (button.Resources["ButtonBackgroundPointerOver"] is SolidColorBrush hover)
        {
            hover.Color = on ? HoverFill : Colors.Transparent;
        }
    }

    /// <summary>开着的方式（裁剪、在图上选字、看原文）只把图标染成强调色，不加底（mac contentTintColor）。</summary>
    internal static void Tint(Button? button, bool on)
    {
        if (button?.Content is FontIcon icon)
        {
            icon.Foreground = new SolidColorBrush(on ? Accent : Theme.Shot.HudLabel);
        }
    }

    /// <summary>悬停的底（mac HUD.hoverFill：white 0.10，增强对比度 0.20）。</summary>
    internal static Color HoverFill => Theme.Argb((byte)(Theme.IncreaseContrast ? 51 : 26), 255, 255, 255);

    /// <summary>截图强调色上的符号色（mac Shot.onAccent，Theme 里按 onFill 的规矩算）。</summary>
    internal static Color OnShotAccent => Theme.Shot.OnAccent;

    private Button? _undoButton;
    private Button? _redoButton;

    /// <summary>
    /// 换工具：先收下打着的字、取消选中，读这个工具上次的样式；再按一次同一个工具就收起（mac choose，D1）。null = 收起。
    /// </summary>
    private void SelectTool(AnnotationKind? tool)
    {
        // 跨屏的选区不能标注（PLAN-v30 §4，X2）；放下工具照常
        if (tool is not null && tool != _tool && RefusedBySpan())
        {
            return;
        }

        CommitText();
        CancelPicking();
        var chosen = tool is not null && tool == _tool ? null : tool;
        if (chosen is { } kind)
        {
            _style = AnnotationStyle.Remembered(SettingsService.Current.ScreenshotToolStyles, kind);
        }

        if (chosen is not null)
        {
            // 选了工具：拖动是画标注了，退出选字
            StopPickingText();
        }

        _tool = chosen;
        _document.SelectedId = null;
        if (chosen is not null && _cropping)
        {
            // 选了标注工具：裁剪关掉（F11）
            SetCropping(false);
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
        Announce(chosen is { } picked ? T("{0}工具", T(AnnotationKinds.Title(picked))) : T("已收起工具"));
    }

    /// <summary>
    /// 改颜色 / 粗细 / 选项：作用于打着的字、选中的标注（记一步撤销，B6）或当前工具的新标注，并记成那个工具的样式
    /// （Y8，mac restyle / remember：是当前工具的话新标注也用它）。
    /// </summary>
    private void Restyle(Func<AnnotationStyle, AnnotationStyle> change)
    {
        // 点托盘也是点在菜单外面：先收菜单；输着尺寸点了托盘：点别处就提交（mac restyle）
        DismissMenu();
        EndSizeEditing(commit: true);
        ApplyStyle(live: false, change);
    }

    /// <summary>「更多样式」的滑杆开始拖之前的整份标注（松手时照它记一步撤销）；null = 没在拖。</summary>
    private IReadOnlyList<Annotation>? _styleBefore;

    /// <summary>
    /// live：「更多样式」的滑杆还拖着，只改样子；松手那一下（live 是 false）才按拖之前的样子记一步撤销、记成这个工具的样式（mac applyStyle）。
    /// </summary>
    private void ApplyStyle(bool live, Func<AnnotationStyle, AnnotationStyle> change)
    {
        if (_textEditor is { } editor)
        {
            _style = change(_style);
            editor.Apply(_style); // 打着字时改样式立刻变（T7）
            if (!live)
            {
                RememberStyle(AnnotationKind.Text, _style);
            }
        }
        else if (!IsDraggingAnnotation && _document.Selected is { } selected)
        {
            var before = _styleBefore ?? _document.Items;
            var restyled = AnnotationRenderer.Measured(selected with { Style = change(selected.Style) }, _scale);
            _document.Replace(restyled);
            _styleBefore = live ? before : null;
            if (!live)
            {
                _document.RecordUndo(before);
                var old = before.FirstOrDefault(item => item.Id == selected.Id)?.Style ?? restyled.Style;
                RememberStyle(restyled.Kind, restyled.Style.RememberedAfter(
                    old, AnnotationStyle.Remembered(SettingsService.Current.ScreenshotToolStyles, restyled.Kind)));
            }
        }
        else if (_tool is { } tool)
        {
            _style = change(_style);
            if (!live)
            {
                RememberStyle(tool, _style);
            }
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
        if (_menu is { } menu && menu.Label == T("更多样式") && _styleTray.MoreButton is { } more)
        {
            // 调出一个新颜色，托盘多一个色点，那颗钮挪了：再点它照样收得起来
            menu.Owner = FrameOf(more);
        }
    }

    /// <summary>记住这个工具的样式；是当前工具的话新标注也用它。</summary>
    private void RememberStyle(AnnotationKind owner, AnnotationStyle style)
    {
        AnnotationStyle.Remember(SettingsService.Current.ScreenshotToolStyles ??= new Dictionary<string, string>(), owner, style);
        SettingsService.Save();
        if (owner == _tool)
        {
            _style = style;
        }
    }

    /// <summary>样式托盘显示的：打着字时是这段字的，否则选中的标注的，否则新标注用的。</summary>
    private AnnotationStyle ShownStyle
        => _textEditor is null && _document.Selected is { } selected ? selected.Style : _style;

    /// <summary>工具钮的前景是按哪个工具上的色（重建工具栏时清掉 _toolPainted）。</summary>
    private bool _toolPainted;
    private AnnotationKind? _paintedTool;
    private bool? _paintedPicking;

    /// <summary>当前工具（品牌粉实心底）、样式托盘、撤销 / 重做可用状态。</summary>
    private void UpdateToolbarChrome()
    {
        StopPickingIfAnnotationsChanged();
        RefreshModes();
        RefreshPaste();
        // 正在图上选字：识字钮染强调色（mac update(picking:)）
        if (_paintedPicking != _pickingText)
        {
            _paintedPicking = _pickingText;
            Tint(_recognizeButton, _pickingText);
        }

        // 拖框时每挪一下都会来：工具没换就不换前景（每次 new 画刷会让整个工具栏重新合成一遍，issue #80）
        if (!_toolPainted || _paintedTool != _tool)
        {
            _toolPainted = true;
            _paintedTool = _tool;
            foreach (var (tool, button) in _toolButtons)
            {
                var selected = tool == _tool;
                // 没选中 white 0.95（mac HUD.text）、选中用截图强调色底块上的符号色（mac Shot.onAccent，块 4 复查 A16：原来 0.90 和按全 App 强调色挑的黑白）
                var foreground = new SolidColorBrush(selected ? OnShotAccent : Theme.Shot.HudLabel);
                if (button.Content is TextBlock text)
                {
                    text.Foreground = foreground;
                }
                else if (button.Content is FontIcon icon)
                {
                    icon.Foreground = foreground;
                }

                SetHovers(button, !selected);
            }
        }

        UpdateToolChip();
        if (_undoButton is not null)
        {
            _undoButton.IsEnabled = _document.CanUndo;
        }

        if (_redoButton is not null)
        {
            // 打着字时灰掉：点它会先收下文字（记一步、清空重做），什么也重做不了
            _redoButton.IsEnabled = _document.CanRedo && _textEditor is null;
        }

        UpdateStyleTray();
    }

    private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        Draw(sender, args);
        _drawCount++;
        _drawTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
    }

    private void Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        var width = (float)sender.ActualWidth;
        var height = (float)sender.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _bitmap ??= CanvasBitmap.CreateFromBytes(
            sender, _screen.Bgra, _screen.Width, _screen.Height,
            DirectXPixelFormat.B8G8R8A8UIntNormalized);
        var ds = args.DrawingSession;
        ds.DrawImage(_bitmap, new Windows.Foundation.Rect(0, 0, width, height));
        DrawSwap(ds);
        if (_cloaked && _firstDrawAt == 0)
        {
            // 画完这一帧还要等它真的上屏：至少再过 4 次合成、且至少 50 ms 才露出来。
            // 实测（0.1.0 用户反馈「还会闪一下白」）：只等 2 次合成，3 次里 3 次整屏闪白；4 次 3 次里 0 次。
            // 加上 50 ms 是给高刷新率屏留的（144 Hz 下 4 帧不到 30 ms）。
            _framesUntilUncloak = 4;
            _firstDrawAt = Environment.TickCount64;
            CompositionTarget.Rendering += OnRenderingWhileCloaked;
            // 多屏核对（2026-11-22）：每块屏的遮罩摆到哪、画布多大、XAML 按几倍缩放。window 和 bounds 一样、canvas × xaml ≈ 屏幕像素才对
            PInvoke.GetWindowRect(_hwnd, out var frame);
            var b = _screen.Bounds;
            Log.Info($"screenshot.overlay-frame screen={_screen.Index} key={_key} bounds={b.Left},{b.Top},{b.Right},{b.Bottom} " +
                     $"window={frame.left},{frame.top},{frame.right},{frame.bottom} canvas={width:0}x{height:0} " +
                     $"xaml={_canvas.XamlRoot?.RasterizationScale:0.##} scale={_scale:0.##}");
        }

        // 谁压着谁照 mac 的图层：标注、翻译的扫光 → 压暗（标注伸出选区的那段也压着）→ 框、参考线、指着的边 → 十字准线 → 手柄 →
        // 选中标注的框 → 顶部提示 → 放大镜。跨屏的选区（PLAN-v30 §4 = PLAN-v24 C3）：别的屏也画落在自己身上那一段（压暗、描边、手柄），
        // 标注、参考线只在选区那块屏
        var selection = SelectionHere ? _session.LocalTo(_screen) : (RectD?)null;
        var owns = selection is not null && _session.SelectionScreen == _screen;
        if (selection is { } own && owns)
        {
            DrawAnnotations(sender, ds, own, width, height);
            DrawTranslating(ds, own);
        }

        DrawShade(ds, selection, width, height);
        TrackHandles();
        if (selection is { } part)
        {
            if (owns)
            {
                DrawPickedText(ds);
                DrawShownBlock(ds);
                _textEditor?.Draw(ds);
            }

            DrawFrame(ds, part);
            if (owns)
            {
                DrawGuides(ds, part, width, height);
            }

            DrawHotEdge(ds, part);
        }

        if (ShowsCrosshair)
        {
            DrawCrosshair(ds, width, height);
        }

        if (selection is { } area)
        {
            DrawHandles(ds, area, width, height);
            if (owns)
            {
                DrawAnnotationSelection(ds);
                DrawCrop(ds, area);
            }
        }

        DrawBarShadows(ds);
        DrawHint(ds);
        DrawRebindTip(ds);
        DrawMagnifier(ds, width, height);
    }

    /// <summary>
    /// 画好的标注缓存成一张透明位图（PLAN-v9-annotate §3 末尾）：阴影、聚光灯、马赛克每帧重算太贵，光标一动就整屏重画。
    /// 标注列表（不可变，换了就是新的数组）、选区、画布大小都没变就直接贴；拖着的那条（_draft）画在上面。
    /// 拖着的是聚光灯时整份连它一起现画：洞要和别的聚光灯合成一层压暗，分开画会压暗两遍。拖着局部放大、或者图上有镜片又正在画打码和不透明的块时
    /// 也是：镜片里要看得到盖着的（不然刚打的码在镜片里还是明文，PLAN-v76-shot）。
    /// </summary>
    private void DrawAnnotations(CanvasControl sender, CanvasDrawingSession ds, RectD selection, float width, float height)
    {
        var items = _document.Items;
        // 双击重新编辑的那条文字由输入框显示，画面上先不画它（mac syncAnnotations）
        var hidden = _textEditor?.Existing?.Id;
        IReadOnlyList<Annotation> shown = hidden is { } id ? items.Where(item => item.Id != id).ToList() : items;
        if (shown.Count == 0 && _draft is null)
        {
            return;
        }

        // 只画选区里的、四角同选区的圆角：看到的就是出图的样子（mac updateAnnotationMask）
        using var clip = Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateRoundedRectangle(
            sender, ToDip(selection), SelectionRadius, SelectionRadius);
        using var inside = ds.CreateLayer(1, clip);
        if (_draft is { } live && (live.Kind is AnnotationKind.Spotlight or AnnotationKind.Magnifier ||
                                   (live.Cover is not null && shown.Any(item => item.Kind == AnnotationKind.Magnifier))))
        {
            AnnotationRenderer.Draw(ds, shown.Append(live).ToList(), _screen, _bitmap, new PointD(0, 0), 1 / _scale, 1, selection);
            return;
        }

        // 还没有标注（框选、拖边、挪选区时一直是）：不清、不贴那张整屏的缓存，只画拖着的那条。
        // 以前选区每变一下都要整屏清一遍、画一遍、贴一遍空的缓存（同 mac 标注层只重画变了的那块，issue #80）
        if (shown.Count == 0)
        {
            if (_draft is { } first)
            {
                AnnotationRenderer.Draw(ds, new[] { first }, _screen, _bitmap, new PointD(0, 0), 1 / _scale, 1, selection);
            }

            return;
        }

        if (_layer is null || !ReferenceEquals(_layerItems, items) || _layerHidden != hidden || _layerSelection != selection ||
            _layer.Size.Width != width || _layer.Size.Height != height)
        {
            if (_layer is null || _layer.Size.Width != width || _layer.Size.Height != height)
            {
                _layer?.Dispose();
                _layer = new CanvasRenderTarget(sender, width, height);
            }

            using (var layer = _layer.CreateDrawingSession())
            {
                layer.Clear(Colors.Transparent);
                AnnotationRenderer.Draw(layer, shown, _screen, _bitmap, new PointD(0, 0), 1 / _scale, 1, selection);
            }

            _layerItems = items;
            _layerHidden = hidden;
            _layerSelection = selection;
        }

        ds.DrawImage(_layer);
        if (_draft is { } draft)
        {
            AnnotationRenderer.Draw(ds, new[] { draft }, _screen, _bitmap, new PointD(0, 0), 1 / _scale, 1, selection);
        }
    }

    private static readonly Microsoft.Graphics.Canvas.Geometry.CanvasStrokeStyle CropDash =
        new() { CustomDashStyle = new[] { 4f, 3f } };

    /// <summary>裁剪框（F11）：框外的选区再压暗一层，框是强调色的虚线；还没拖时只沿选区画一圈虚线提示。</summary>
    private void DrawCrop(CanvasDrawingSession ds, RectD selection)
    {
        if (!_cropping)
        {
            return;
        }

        var outer = ToDip(selection);
        if (_cropDraft is not { } crop)
        {
            ds.DrawRectangle(outer, Accent, 1.5f, CropDash);
            return;
        }

        var inner = ToDip(crop);
        var shade = Theme.Argb(140, 0, 0, 0);
        ds.FillRectangle((float)outer.X, (float)outer.Y, (float)outer.Width, (float)(inner.Y - outer.Y), shade);
        ds.FillRectangle((float)outer.X, (float)(inner.Y + inner.Height), (float)outer.Width,
            (float)(outer.Y + outer.Height - inner.Y - inner.Height), shade);
        ds.FillRectangle((float)outer.X, (float)inner.Y, (float)(inner.X - outer.X), (float)inner.Height, shade);
        ds.FillRectangle((float)(inner.X + inner.Width), (float)inner.Y,
            (float)(outer.X + outer.Width - inner.X - inner.Width), (float)inner.Height, shade);
        ds.DrawRectangle(inner, Accent, 1.5f, CropDash);
    }

    /// <summary>自检（ToolbarAnimationProbe）：换到这个工具（同点工具栏的按钮）。</summary>
    internal void ProbeTool(AnnotationKind kind)
    {
        if (_tool != kind)
        {
            SelectTool(kind);
        }
    }

    /// <summary>自检（ToolbarAnimationProbe）：再点一次当前工具（托盘收起）；按 H 藏起、再叫回来。</summary>
    internal void ProbeNoTool() => SelectTool(_tool);

    internal void ProbeToggleBars() => ToggleBars();

    /// <summary>自检（ToolbarAnimationProbe）：当前工具换一个颜色（同点托盘的色点）。</summary>
    internal void ProbeColor(int color) => Restyle(style => style with { Color = color });

    /// <summary>--ui-snapshots：开着裁剪、拖着选区中间那一块的框（off：关掉）。只在合成的冻结帧上用。</summary>
    internal void ShowProbeCrop(bool off = false)
    {
        if (off)
        {
            SetCropping(false);
            return;
        }

        SetCropping(true);
        var area = _session.Selection;
        _cropDraft = new RectD(area.X + area.Width * 0.15, area.Y + area.Height * 0.2, area.Width * 0.6, area.Height * 0.55);
        _canvas.Invalidate();
    }

    /// <summary>工具栏「裁剪」/ X：开着时收起工具、取消选中，顶上提示怎么裁；再按一次（或 Esc）关掉。</summary>
    private void ToggleCrop()
    {
        if (_session.Mode != ScreenshotMode.Capture || !_session.HasSelection || (!_cropping && RefusedBySpan()))
        {
            return;
        }

        CommitText();
        SetCropping(!_cropping);
    }

    private void SetCropping(bool on)
    {
        var was = _cropping;
        _cropping = on;
        _cropDraft = null;
        if (on)
        {
            StopPickingText();
            if (_tool is not null)
            {
                SelectTool(null);
            }

            _document.SelectedId = null;
            // mac 的截图遮罩没有裁剪（长图标注才有），这句比别的多留一会儿
            Flash(T("在选区里拖出要留下的部分，松手就裁；Esc 取消"), 4000);
        }
        else if (was)
        {
            HideHint();
        }

        Tint(_cropButton, on);
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>
    /// 退出截图；画着标注时最后一下 Esc / 工具栏 ✕ 先上膛（PLAN-v26 S5，照 mac 0.10.1 E8）：顶上说「再按一次放弃这些标注」，
    /// 2 秒内再按一次才退出。上膛记在会话上（几块屏共用）。
    /// </summary>
    private void FinishOrArm()
    {
        if (HasAnnotations && !_session.DiscardArmed)
        {
            _session.ArmDiscard();
            Flash(T("再按一次放弃这些标注"), 1500);
            Announce(T("再按一次放弃这些标注"));
            return;
        }

        _session.Cancel();
    }

    /// <summary>截图圆角（DIP，设置 › 截图「截图圆角」，PLAN-v26 S4）。</summary>
    private static float ShotRadius => (float)Math.Clamp(SettingsService.Current.ScreenshotCornerRadius, 0, 24);

    /// <summary>窗口自己的圆角（DIP），按句柄记下（悬停时每一帧都要，DWM 一次问一扇）。</summary>
    private readonly Dictionary<IntPtr, float> _windowRadii = new();

    /// <summary>
    /// 这一块按多大的圆角画（DIP；洞、悬停框、选区框同一个，mac cornerRadius(of:)，块 4 复查 A9）：录屏录的是矩形，一律直角；
    /// 截图、开着「窗口截图带阴影」、这一块是整扇窗口（window 不是 0：出图会换成单独抓的那张，WindowShadowShot）时按窗口自己的圆角
    /// （Windows 11 默认 8、小圆角 4，最大化、说了不要的、Windows 10 是 0）；别的按「截图圆角」。
    /// </summary>
    private float RadiusFor(IntPtr window)
    {
        if (_session.Mode == ScreenshotMode.Record)
        {
            return 0;
        }

        if (window == IntPtr.Zero || _session.Mode != ScreenshotMode.Capture || !SettingsService.Current.ScreenshotWindowShadow)
        {
            return ShotRadius;
        }

        if (!_windowRadii.TryGetValue(window, out var radius))
        {
            radius = WindowShadowShot.CornerRadius(window);
            _windowRadii[window] = radius;
        }

        return radius;
    }

    /// <summary>
    /// 出图时按它的形状出的那扇窗口（mac windowShot 的条件）：单击选中的整扇窗口、选区没再动过、没贴译文（贴了译文按矩形裁，四角的字
    /// 不能切掉）；画了标注的也算（PLAN-v63，原来画了就按矩形）；别的是 0。
    /// </summary>
    private IntPtr ShotWindow => _untranslated.HasTranslation ? IntPtr.Zero : _session.PickedWindow;

    /// <summary>选区的圆角（mac selectionRadius）：出图按窗口形状的按窗口的；拖出来的、改过的按「截图圆角」；几扇一起截的、录屏直角。</summary>
    private float SelectionRadius => ShownGroup is null ? RadiusFor(ShotWindow) : 0;

    /// <summary>悬停的这一块是整扇窗口（整扇都在这块屏里）时它的句柄，元素那一层、桌面、伸出屏幕的是 0。</summary>
    private IntPtr HoverWindow(PixelBounds hover)
    {
        var index = _windows.FindIndex(window => window == hover);
        return index >= 0 && _windowWhole[index] ? _windowHandles[index] : IntPtr.Zero;
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var buttons = e.GetCurrentPoint(_canvas).Properties;
        if (!buttons.IsLeftButtonPressed && !buttons.IsRightButtonPressed)
        {
            // 中键、侧键什么都不做（mac 只收左右键；以前当成左键去框、去画）
            e.Handled = true;
            return;
        }

        _activeHandle = null; // 点过的那条边：又点在它上面的话，松手时再认
        if (_menu is not null && !(buttons.IsRightButtonPressed && _pickingText))
        {
            // 开着菜单点了外面：左键、右键都只收菜单，选区留着（mac mouseDown / rightMouseDown）；选字时的右键由 OnRightClick 看（换成选字的菜单）
            DismissMenu();
            e.Handled = true;
            return;
        }

        // 打着字点了输入框外面：这一下只把字收下，不做别的（mac mouseDown；以前会接着开一个新输入框或开始画）
        if (_textEditor is not null)
        {
            e.Handled = true;
            if (buttons.IsRightButtonPressed)
            {
                RightClickWhileTyping();
            }
            else
            {
                CommitText();
            }

            return;
        }

        if (_sizeEditing)
        {
            // 输着宽高点了别处：按输入的提交，这一下不做别的（mac；按在栏上时在 Drag.cs 里也这样）
            EndSizeEditing(commit: true);
            e.Handled = true;
            return;
        }

        _canvas.Focus(FocusState.Pointer);
        ReadCursor();
        var point = _cursor;
        if (_picking)
        {
            // 吸管（S18）：这一下只取色
            e.Handled = true;
            if (!e.GetCurrentPoint(_canvas).Properties.IsRightButtonPressed)
            {
                PickColor(point);
            }
            else
            {
                CancelPicking();
            }

            return;
        }

        _pressed = point;
        _anchor = point;
        _cursor = point;
        _lastDrag = point;
        _feltGuides = default;
        // 按下鼠标前就按着的空格不算平移（不然按着空格从选区外拖，会去平移旧选区而不是框新的）
        _spaceDown = false;

        if (e.GetCurrentPoint(_canvas).Properties.IsRightButtonPressed)
        {
            e.Handled = true;
            OnRightClick();
            return;
        }

        _canvas.CapturePointer(e.Pointer);
        // 双击：系统的双击间隔内、离上一下不到 4 DIP（WinUI 的按下事件不带点击次数）
        var now = Environment.TickCount64;
        var doubleClick = now - _lastPressAt <= GetDoubleClickTime() &&
                          Math.Abs(point.X - _lastPressPoint.X) + Math.Abs(point.Y - _lastPressPoint.Y) <= 4 * _scale;
        _lastPressAt = doubleClick ? 0 : now;
        _lastPressPoint = point;
        var pressedBend = _bendPressed;
        _bendPressed = null;
        if (_pickingText)
        {
            // 在图上选字：选区里只管选字；按到外面先退出选字，这一下照常（PLAN-v50）
            if (PressPickedText(point, doubleClick))
            {
                e.Handled = true;
                return;
            }

            StopPickingText();
        }

        // 跨屏的选区（PLAN-v30 §4 = PLAN-v24 C3）：别的屏上那一段也能拖边、挪选区；标注只在选区那块屏、而且不跨屏时（X2）
        var own = _session.HasSelection && (_session.SelectionScreen == _screen || _session.Spans);
        var area = _session.LocalTo(_screen);
        var annotates = own && _session.SelectionScreen == _screen && !_session.Spans && _session.Mode == ScreenshotMode.Capture;
        if (_cropping && own && area.Contains(point))
        {
            // 裁剪开着：在选区里拖的是裁剪框，标注、手柄都不接（F11）
            _drag = DragKind.Crop;
            _cropDraft = new RectD(point.X, point.Y, 0, 0);
            e.Handled = true;
            return;
        }

        // 按下时谁优先（mac mouseDown）：刚单击选中的第二下 → 选中标注的手柄 → 选区的边 / 角 → 标注本体 → 工具作画 → 平移选区 → 选区外。
        // 连击的第二下按在能双击的地方（弯曲手柄 = 拉直、文字 = 改字、没选工具的选区空白 = 拷贝 / 开始录）：先记着，松手时没拖开才做，
        // 拖开了照平常的拖（DragKind.DoublePress，mac .doublePress；以前第二下一按就做）
        var handle = annotates ? AnnotationHandleAt(point) : null;
        var inside = own && area.Contains(point);
        var hit = annotates ? HitAnnotation(point) : null;
        Action? twice = null;
        if (doubleClick)
        {
            if (handle is { Handle: AnnotationHandle.Bend } bend && bend.Annotation.Id == pressedBend)
            {
                // 拉直记一步撤销，本来就直的不记。第一下也得按在它上面（E6）
                var straight = bend.Annotation.Straightened;
                twice = () =>
                {
                    _document.Commit(_document.Items.Select(item => item.Id == straight.Id ? straight : item));
                    UpdateToolbarChrome();
                    _canvas.Invalidate();
                };
            }
            else if (hit is { Kind: AnnotationKind.Text } text)
            {
                twice = () => ShowText(point, text);
            }
            else if (inside && _tool is null && hit is null && _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record)
            {
                twice = () =>
                {
                    if (_session.Mode == ScreenshotMode.Record)
                    {
                        StartRecording();
                    }
                    else
                    {
                        _ = _session.CopySelectionAsync();
                    }
                };
            }
        }

        void Begin(Action then, bool annotation = false)
        {
            e.Handled = true;
            if (twice is null)
            {
                then();
                return;
            }

            _drag = DragKind.DoublePress;
            _double = (twice, then, annotation);
        }

        if (twice is not null && AwaitsSecondClick)
        {
            // 刚单击选中的窗口 / 整屏：第二下拖开了是从这里重新框
            Begin(() => _drag = DragKind.Pending);
            return;
        }

        if (handle is { } grip)
        {
            // 线类两端、弯曲手柄记住按下时离手柄多远（直箭头的弯曲手柄压在杆上，按偏几点一拖就弯出几点）；矩形类的角对到光标上
            if (grip.Handle == AnnotationHandle.Bend)
            {
                _bendPressed = grip.Annotation.Id;
            }

            var segment = grip.Handle is AnnotationHandle.Start or AnnotationHandle.End or AnnotationHandle.Bend;
            Begin(() =>
            {
                _dragOffset = segment ? new VectorD(grip.Point.X - point.X, grip.Point.Y - point.Y) : VectorD.Zero;
                _dragHandle = grip.Handle;
                _dragOriginal = grip.Annotation;
                _dragBefore = _document.Items;
                _drag = DragKind.ResizeAnnotation;
            }, annotation: true);
            return;
        }

        if (own && EdgeAt(point, area) is { } edge)
        {
            Begin(() =>
            {
                _drag = DragKind.Resize;
                _handle = edge;
                _original = area;
            });
            return;
        }

        // 点中已画好的标注 → 选中、拖动，选着工具时也是（D1，不再有单独的「选择」工具）。撤销在松手时按按下前的样子记（B1）。
        // Alt：先复制一份（序号换下一个号）放在最上面，拖的是副本（E8）；双击文字改字那一下不复制（mac 同）
        if (hit is not null)
        {
            var before = _document.Items;
            var target = hit;
            _copyOf = null;
            if (twice is null && IsDown(Windows.System.VirtualKey.Menu))
            {
                target = Duplicate(hit, 0);
                _document.AppendLive(target);
                _copyOf = hit.Id;
            }

            _document.SelectedId = target.Id;
            Begin(() => BeginMoveAnnotation(target, point, before), annotation: true);
            UpdateToolbarChrome();
            _canvas.Invalidate();
            return;
        }

        if (_document.SelectedId is not null)
        {
            // 按在别处（选区外也算）：不选着那条标注了
            _document.SelectedId = null;
            UpdateToolbarChrome();
            _canvas.Invalidate();
        }

        if (annotates && inside && _tool is { } tool)
        {
            switch (tool)
            {
                case AnnotationKind.Text:
                    ShowText(point);
                    break;
                case AnnotationKind.Counter:
                {
                    // 单击放一个序号（编号 = 现有最大 + 1）并选中；按着拖就是挪它，松手一共记一步撤销
                    var before = _document.Items;
                    var counter = Annotation.Counter(point, _style, before, area, _scale);
                    _document.AppendLive(counter);
                    BeginMoveAnnotation(counter, point, before);
                    break;
                }
                default:
                    // 拖出来的那条先放在 _draft，松手够大才收进 _document（记一步撤销）
                    _annotationStart = point;
                    _draft = Annotation.Drawn(
                        tool, point, point, false, _style, room: Annotation.Room(tool, _style, area, _scale), unit: _scale);
                    _textRow = tool == AnnotationKind.Highlighter ? TextRowAt(point) : null;
                    _drag = DragKind.Annotate;
                    UpdateToolbarChrome();
                    _canvas.Invalidate();
                    break;
            }

            e.Handled = true;
            return;
        }

        if (inside)
        {
            // 点翻好的一段：松手时单独看它（ocr 块接 _blockPress）；按住拖照旧是挪选区
            twice ??= _blockPress(point);
            Begin(() =>
            {
                _drag = DragKind.Move;
                _original = area;
            });
            return;
        }

        // 先记着，拖开 3 DIP 才算框（mac .pending）：已经有选区时单击选区外什么都不做（B3：以前按一下就清掉了全部标注和选区），
        // 没有选区时单击选中按下那一刻指着的那一块（PickHovered）。识字、截图翻译没有单击，按下就开始框
        if (_session.HasSelection || _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record)
        {
            UpdateHover();
            _pressedHover = _hover;
            _drag = DragKind.Pending;
            e.Handled = true;
            return;
        }

        _drag = DragKind.Draw;
        _restore = null;
        ResetAnnotations();
        _session.SetSelection(_screen, new RectD(point.X, point.Y, 0, 0));
        e.Handled = true;
    }

    /// <summary>开始拖一条标注：选中它，记下它按下时的样子和按下前整份标注（松手时 RecordUndo）。</summary>
    private void BeginMoveAnnotation(Annotation annotation, PointD point, IReadOnlyList<Annotation> before)
    {
        _document.SelectedId = annotation.Id;
        _dragOriginal = annotation;
        _dragBefore = before;
        _annotationStart = point;
        _drag = DragKind.MoveAnnotation;
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>
    /// 右键：开着 HUD 菜单（不管在哪块屏）的只收菜单；截图翻译 / 识字、还没有选区时退出；有选区时回到待选重新框，但画了标注
    /// （含正在输入的字，不管在哪块屏）就不清，只提示（B3，mac rightMouseDown）。
    /// </summary>
    private void OnRightClick()
    {
        // 选字时选区里的右键出「拷贝 / 全选 / 退出选字」，不回到待选
        if (ShowPickedTextMenu(_cursor) || _session.ClosesMenu())
        {
            return;
        }

        if (!_session.HasSelection || _session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            _session.Cancel();
            return;
        }

        if (HasAnnotations || _session.HasAnnotations(besides: this))
        {
            RefuseWipe(T("有标注时右键不清空"));
            return;
        }

        // 不清的时候正在翻的接着翻（mac 先看标注、再 reset）
        AbandonTranslation();
        ResetAnnotations();
        _session.ClearSelection();
    }

    /// <summary>
    /// 打着字时按右键（在字上、在字外面都是）：不收下——打了字的提示「有标注时右键不清空」，接着打；一个字没打、也没有别的标注的回到待选
    /// （mac rightMouseDown）。
    /// </summary>
    private void RightClickWhileTyping()
    {
        if (!HasAnnotations)
        {
            CommitText(); // 一个字没打的空输入框：收掉就没了，不留标注
        }

        OnRightClick();
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e) => e.Handled = PointerMoved();

    /// <summary>指针挪了一下（PointerMoved 和自检共用）；返回 true = 拖着，事件算处理了。</summary>
    private bool PointerMoved()
    {
        var previous = _cursor;
        ReadCursor();
        if (_drag == DragKind.None)
        {
            FollowCursor(previous);
            UpdateCursor();
            return false;
        }

        UpdateDrag();
        UpdateCursor();
        return true;
    }

    private void PollCursor()
    {
        var previous = _cursor;
        ReadCursor();
        // 多屏：鼠标挪到这块屏，这块屏拿键盘（提示、放大镜、Esc / D / 数字键跟过来，mac mouseMoved 里 makeKey）。
        // 别的屏有选区、哪块屏正拖着时不换：单击不抢走那边的选区，拖开了才算在这块屏开始（拖开后选区在这块屏，下一轮就换过来）
        if (!_key && _session.Screens.Count > 1 && CursorOnScreen && !_session.IsDragging &&
            (!_session.HasSelection || _session.SelectionScreen == _screen))
        {
            _session.GiveKeyboard(this);
        }

        FadeHint();
        if (_group.Count > 0 && _drag == DragKind.None && !IsDown(Windows.System.VirtualKey.Control))
        {
            FinishGroup();
        }

        if (_pickedAt != 0 && !AwaitsSecondClick)
        {
            // 单击选中之后没有第二下：栏接点了
            _pickedAt = 0;
            if (!_toolbarYielding && !_toolbarPending)
            {
                _toolbar.IsHitTestVisible = true;
                _styleTray.IsHitTestVisible = true;
            }

            UpdateSizeCapsule();
        }

        // 松手、按键换了状态（选中、换工具）光标也要跟上；形状没变时什么都不做
        UpdateCursor();
        if (_drag == DragKind.None)
        {
            // 鼠标、悬停目标都没变就不重画：不动鼠标也按 50 帧 / 秒整屏重画是白烧 CPU（第二版 §2 第 6 条）。
            // 光标在别的屏上挪也不重画这块屏：放大镜、十字准线只画在光标所在、拿着键盘的那块屏上，这块屏画出来一模一样
            // （以前几块屏每块都跟着光标 50 帧 / 秒整屏重画，屏越多越卡，issue #80）。
            FollowCursor(previous);
            return;
        }

        UpdateDrag();
        _canvas.Invalidate();
    }

    /// <summary>触控板攒着的滚动量（ElementLayers.Wheel）。</summary>
    private int _wheelPending;

    /// <summary>这一下滚轮算几步：1 往上、-1 往下、0 还没攒够。</summary>
    private int WheelStep(PointerRoutedEventArgs e)
    {
        (var step, _wheelPending) = ElementLayers.Wheel(e.GetCurrentPoint(_canvas).Properties.MouseWheelDelta, _wheelPending);
        return step;
    }

    /// <summary>选中的标注上滚轮换一档（PLAN-v18 S15，mac：文字换字号，别的换粗细 / 格子 / 深浅，拖角改过的序号按 1.25 倍）。</summary>
    private void OnPointerWheel(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        ReadCursor();
        // 还没框选、悬停在元素上：滚轮往上大一层、往下小一层（PLAN-v20 E1，mac 按物理方向）
        if (!_session.HasSelection && _drag == DragKind.None && _document.Selected is null && _layers is { Count: > 1 } layers &&
            _layerChosen is { } current)
        {
            var step = WheelStep(e);
            if (step != 0)
            {
                _elementLayer = ElementLayers.Step(_elementLayer, step, layers.Count);
                _layerPinned = _elementLayer != ElementLayers.Home(layers);
                ShowLayer(layers, current.Window);
                UpdateSizeCapsule();
                _canvas.Invalidate();
                // 换到的是哪一种、多大（「按钮 96 × 32」；最大那层是窗口）
                Announce($"{layers[_elementLayer].Name ?? T("窗口")} {_hover!.Value.Width} × {_hover!.Value.Height}");
            }

            return;
        }

        if (_document.Selected is { } selected && _drag == DragKind.None && !_sizeEditing && _textEditor is null && selected.Contains(_cursor, _scale))
        {
            WheelStyle(WheelStep(e));
        }
    }

    /// <summary>自检（PLAN-v20 E1）：当成指针停在这里（这块屏的像素），不挪真的光标。</summary>
    private PointD? _probeCursor;

    /// <summary>自检（REVIEW G6）：当成键盘在这块屏上、光标停在 point，画出放大镜和信息卡；null 换回去。</summary>
    internal void ProbeMagnifier(PointD? point)
    {
        _key = point is not null;
        _probeLoupe = point is not null;
        _probeCursor = point;
        ReadCursor();
        _canvas.Invalidate();
    }

    internal void ProbeHoverAt(PointD point)
    {
        _probeCursor = point;
        ReadCursor();
        UpdateHover();
        _canvas.Invalidate();
    }

    /// <summary>自检：滚轮往上（+1）/ 往下（-1）一格换层；返回现在是第几层、一共几层。</summary>
    internal (int Layer, int Count) ProbeWheel(int delta)
    {
        if (_layers is { Count: > 1 } layers && _layerChosen is { } current)
        {
            _elementLayer = ElementLayers.Step(_elementLayer, delta, layers.Count);
            _layerPinned = _elementLayer != ElementLayers.Home(layers);
            ShowLayer(layers, current.Window);
            _canvas.Invalidate();
        }

        return (_elementLayer, _layers?.Count ?? 0);
    }

    /// <summary>自检（ShotPerfProbe，issue #80）：当成指针在全局物理像素 (x, y)；moved = 这扇窗口收到一次 PointerMoved。</summary>
    internal void ProbePointer(int x, int y, bool moved)
    {
        _probeCursor = new PointD(x - _screen.Bounds.Left, y - _screen.Bounds.Top);
        if (moved)
        {
            PointerMoved();
        }
    }

    /// <summary>自检：在当前（假的）指针处按下开始框选（同 OnPointerPressed 没有选区时那条路）。</summary>
    internal void ProbePress()
    {
        ReadCursor();
        _pressed = _cursor;
        _anchor = _cursor;
        _drag = DragKind.Draw;
        _restore = null;
        _session.SetSelection(_screen, new RectD(_cursor.X, _cursor.Y, 0, 0));
    }

    /// <summary>自检：单击选中悬停着的那一块。</summary>
    internal void ProbePick() => PickHovered();

    /// <summary>自检：松手（只结束拖动、工具栏长回来；不出图）。</summary>
    internal void ProbeRelease()
    {
        _drag = DragKind.None;
        DispatcherQueue.TryEnqueue(Invalidate);
    }

    /// <summary>自检：画了几次、画的时候 UI 线程花了多少（Stopwatch 刻度）、什么时候露出来的（TickCount64，0 = 还隐身）。</summary>
    internal (int Draws, long DrawTicks, long ShownAt) ProbeStats => (_drawCount, _drawTicks, _shownAt);

    private int _drawCount;
    private long _drawTicks;
    private long _shownAt;

    private void ReadCursor()
    {
        if (_probeCursor is { } fake)
        {
            _cursor = fake;
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        _cursor = new PointD(cursor.X - _screen.Bounds.Left, cursor.Y - _screen.Bounds.Top);
    }

    private void UpdateDrag()
    {
        var point = _cursor;
        if (_drag == DragKind.DoublePress && _double is { } pressed)
        {
            if (!DraggedAway(point))
            {
                return;
            }

            _double = null;
            _drag = DragKind.None;
            pressed.Then();
        }

        if (_drag == DragKind.Pending)
        {
            if (!DraggedAway(point))
            {
                return;
            }

            _group.Clear(); // 点选着几扇窗口时改成拖框：不要了

            // 别的屏上画了标注：不在这块屏重新框（框出来那边的就没了），只提示（mac refuseWipe）
            if (_session.HasAnnotations(besides: this))
            {
                _drag = DragKind.None;
                _canvas.ReleasePointerCaptures();
                RefuseWipe(T("有标注时不能换屏重新框选"));
                return;
            }

            // 重新框：标注存的是整屏坐标，换个选区照样在；太小作废时退回原来的选区（在别的屏上的也退回去，mac 等新框够大了才清掉那边）
            _restore = _session.HasSelection && _session.SelectionScreen is { } owner
                ? (owner, _session.Selection, _session.PickedWindow)
                : null;
            if (_restore is null)
            {
                ResetAnnotations();
            }

            _document.SelectedId = null;
            _drag = DragKind.Draw;
            // 选区外拖开重新框：拖开的工具栏、尺寸胶囊回到贴着选区（PLAN-v29 S2，mac isAdjusting = false）
            ForgetDragged();
        }

        if (_drag is DragKind.Move or DragKind.Resize && point == _pressed && _session.LocalTo(_screen) == _original)
        {
            // 按下还没拖开：不动选区。PollCursor 每 20 毫秒走到这里，原来单击一下栏就闪一次、边跳到光标上，单击选中的窗口也不认了
            return;
        }

        if (_drag == DragKind.PickText)
        {
            DragPickedText();
            return;
        }

        if (_drag == DragKind.Crop)
        {
            _cropDraft = RegionMath.Drawn(_pressed, point, _session.Selection, null, false);
            _canvas.Invalidate();
            return;
        }

        if (_drag == DragKind.MoveAnnotation)
        {
            MoveSelectedAnnotation();
            return;
        }

        if (_drag == DragKind.ResizeAnnotation)
        {
            ResizeSelectedAnnotation();
            return;
        }

        if (_drag == DragKind.Annotate && _draft is { } draft)
        {
            if (draft.Kind == AnnotationKind.Pen)
            {
                // 画笔一路累点，离上一个点不到 1.5 DIP 的不要（mac）
                var last = draft.Points[^1];
                if (Math.Sqrt(Math.Pow(last.X - point.X, 2) + Math.Pow(last.Y - point.Y, 2)) >= 1.5 * _scale)
                {
                    _draft = draft with { Points = draft.Points.Append(point).ToArray() };
                }
            }
            else
            {
                // 荧光笔落在一行字上：横着贴住这行、高度跟着字；拖离这行、按住 Alt 照旧随手画（mac 14def841）。
                // B7：Shift = 正方形 / 正圆 / 45° 线；拖动中按下、松开都立刻重算（PollCursor 20 ms 一次）。画到选区边就停住
                var area = _session.LocalTo(_screen);
                var alt = IsDown(Windows.System.VirtualKey.Menu);
                var shaped = (alt ? null : _textRow?.Mark(_annotationStart, point, _style, area, _scale)) ??
                             Annotation.Drawn(draft.Kind, _annotationStart, point, IsDown(Windows.System.VirtualKey.Shift), _style,
                                 fromCenter: alt, room: Annotation.Room(draft.Kind, _style, area, _scale), unit: _scale);
                if (shaped is not null)
                {
                    _draft = shaped with { Id = draft.Id };
                }
            }

            _canvas.Invalidate();
            return;
        }

        var snapped = Snap(point);
        var shift = IsDown(Windows.System.VirtualKey.Shift);
        var fromCenter = IsDown(Windows.System.VirtualKey.Menu);
        var bounds = DragBounds();
        if (_drag == DragKind.Draw && _spaceDown && _session.SelectionScreen == _screen)
        {
            // 拖动框选途中按着空格：整块平移，锚点跟着走（PLAN-v9 S4，mac extend(pans:)）
            var current = _session.Selection;
            var panned = RegionMath.Moved(current, point.X - _lastDrag.X, point.Y - _lastDrag.Y, bounds);
            _anchor = new PointD(_anchor.X + panned.X - current.X, _anchor.Y + panned.Y - current.Y);
            _lastDrag = point;
            _session.SetSelection(_screen, panned);
            return;
        }

        var dragged = point != _lastDrag;
        _lastDrag = point;
        // 尺寸胶囊锁了比例就按它；否则按着 Shift：框选是正方形，拖边、拖角保持原来的比例（mac extend / resize）
        var ratio = _session.LockedRatio ??
                    (!shift ? (double?)null : _drag == DragKind.Resize && _original.Height > 0 ? _original.Width / _original.Height : 1);
        var rect = _drag switch
        {
            DragKind.Draw => RegionMath.Drawn(
                _anchor, snapped, bounds, ratio, fromCenter),
            DragKind.Resize => RegionMath.Resized(
                _original, _handle, snapped, bounds, ratio, fromCenter),
            _ => RegionMath.Moved(_original, point.X - _pressed.X, point.Y - _pressed.Y, bounds),
        };
        _session.SetSelection(_screen, rect);
        if (_drag is DragKind.Draw or DragKind.Resize)
        {
            FeelSnap(rect, dragged);
        }
    }

    /// <summary>吸到边上时触控板轻轻一下（mac feelSnap）。没拖动、只是按了修饰键重算的（dragged = false）不打。</summary>
    private void FeelSnap(RectD rect, bool dragged)
    {
        var guides = RegionMath.Guides(_snapEdges.X, _snapEdges.Y, rect);
        if (dragged && RegionMath.FeelsSnap(_feltGuides, guides, (Environment.TickCount64 - _feltAt) / 1000.0))
        {
            _feltAt = Environment.TickCount64;
            Haptics.Tap();
        }

        _feltGuides = guides;
    }

    /// <summary>离按下的地方够 3 DIP：算拖，不到是手抖。</summary>
    private bool DraggedAway(PointD point)
        => Math.Sqrt(Math.Pow(point.X - _pressed.X, 2) + Math.Pow(point.Y - _pressed.Y, 2)) >= 3 * _scale;

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_drag == DragKind.None)
        {
            return;
        }

        if (_drag == DragKind.DoublePress && _double is { } pressed)
        {
            _double = null;
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            // 光标先摆好再做：双击出图时遮罩当场就收
            UpdateCursor();
            e.Handled = true;
            pressed.Click();
            return;
        }

        if (_drag == DragKind.PickText)
        {
            _picker.Release();
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            UpdateCursor();
            e.Handled = true;
            return;
        }

        if (_drag == DragKind.Pending)
        {
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            e.Handled = true;
            // 没拖开 = 单击：还没有选区就选中指着的那一块；已经有了（这块屏或别的屏）什么都不做，免得误点丢掉选区和标注（mac mouseUp .pending）
            if (!_session.HasSelection && !ToggleGroup(_cursor))
            {
                FinishGroup(); // 松开 Ctrl 的那一下没看到：先合好，这一下不另选
                if (!_session.HasSelection)
                {
                    PickHovered();
                }

                AnnounceSelection();
                if (_session.HasSelection)
                {
                    AutoStart(); // 放最后：长截图一开始遮罩就收了
                }
            }

            return;
        }

        if (_drag is DragKind.MoveAnnotation or DragKind.ResizeAnnotation)
        {
            var resizing = _drag == DragKind.ResizeAnnotation;
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            var original = _dragOriginal;
            _dragOriginal = null;
            if (_copyOf is { } source && original is not null && _document.Find(original.Id) == original)
            {
                // Alt 单击没拖开：不留一份叠在原处、看不出来的副本
                _document.Restore(_dragBefore);
                _document.SelectedId = source;
            }
            else
            {
                // 对角 / 两端拖到叠在一起、看不出来了：算误操作，恢复原样（不然留下一条看不见却点得中的标注，B9）
                if (resizing && original is not null && _document.Find(original.Id) is { } current && !current.IsMeaningful(_scale))
                {
                    _document.Replace(original);
                }

                _document.RecordUndo(_dragBefore);
            }

            _copyOf = null;
            UpdateToolbarChrome();
            _canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_drag == DragKind.Crop)
        {
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            var crop = _cropDraft;
            _cropDraft = null;
            // 太小算误点（同框选的最小边），裁剪开着、接着拖
            if (crop is { } area && area.Width >= RegionMath.MinimumSide * _scale &&
                area.Height >= RegionMath.MinimumSide * _scale)
            {
                _session.SetSelection(_screen, area);
                SetCropping(false);
            }

            _canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_drag == DragKind.Annotate)
        {
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            var drawn = _draft;
            _draft = null;
            // B9：小到看不出来的（误点）不留；画完自动选中，工具保持
            if (drawn is not null && drawn.IsMeaningful(_scale) && _document.Commit(_document.Items.Append(drawn)))
            {
                _document.SelectedId = drawn.Id;
            }

            UpdateToolbarChrome();
            _canvas.Invalidate();
            e.Handled = true;
            return;
        }

        if (_drag == DragKind.Resize && _session.HasSelection && _session.LocalTo(_screen) is var now &&
            Math.Abs(now.Width - _original.Width) < 3 * _scale && Math.Abs(now.Height - _original.Height) < 3 * _scale)
        {
            // 点了一下边 / 角、没拖开（手抖的那一两点不算拖）：之后方向键只动它（mac bd77cdb8）
            _document.SelectedId = null;
            _activeHandle = _handle;
            UpdateToolbarChrome();
        }

        var wasDraw = _drag == DragKind.Draw;
        var restore = _restore;
        _restore = null;
        _canvas.ReleasePointerCaptures();
        _drag = DragKind.None;
        // 松手：工具栏从选区那条边长回来、尺寸胶囊能点了（下面改了选区的话 SetSelection 也会排一次）
        DispatcherQueue.TryEnqueue(Invalidate);
        // 跨屏拖完、选区归了别的屏（PLAN-v30 §4，X5）：键盘交给那块屏（工具栏在它上面，钉图、存储这些键对着它）
        if (_session.SelectionScreen is { } owner && owner != _screen && _session.HasSelection)
        {
            _session.KeyboardToOwner();
        }

        if (wasDraw &&
            (!_session.HasSelection ||
             _session.Selection.Width < RegionMath.MinimumSide * _scale ||
             _session.Selection.Height < RegionMath.MinimumSide * _scale))
        {
            // 太小算误触：调整时退回原来的选区（想拖边差了几点不该把选区弄丢），否则回到待选
            if (restore is { } previous)
            {
                _session.SetWindowSelection(previous.Screen, previous.Rect, previous.Window);
                if (previous.Screen == _screen)
                {
                    // 误拖打断了正在翻的那次、又退回翻的那个选区：接着翻（PLAN-v42 R220，mac E6 评审）
                    ResumeInterruptedTranslation();
                }
                else
                {
                    // ponytail: 在别的屏上误拖打断了那边正在翻的，不接着翻（再按一次翻译）；要接就让会话去叫那块屏的遮罩
                    _session.KeyboardToOwner();
                }
            }
            else
            {
                _session.ClearSelection();
            }

            e.Handled = true;
            return;
        }

        if (wasDraw)
        {
            // 另框了一个新的：不接着翻（截图翻译的下面照常自动翻）
            StopRetranslation();
            _session.LogSelected();
            AnnounceSelection();
        }

        if (_session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            _session.ConfirmQuick();
        }
        else if (wasDraw)
        {
            // 截图翻译开着「把译文直接盖回截图上」：框完自动翻，省掉再点一下工具栏（mac autoTranslates）；长截图的快捷键：直接开始滚
            AutoStart();
        }

        e.Handled = true;
    }

    /// <summary>
    /// 录制条的开关（mac RecordBar，顺序同 mac）：[GIF] ｜ 系统声音、麦克风、显示点按、显示按键、摄像头。钮同工具栏（32 × 32、悬停圆角 12、按下 0.90）：
    /// 开 = 强调色，关 = 主文字色且换成关着的图形（声音 / 麦克风带斜杠、点按是普通鼠标、按键是线框键盘、GIF 是空心框），不只靠颜色分开；
    /// 悬停提示和读屏名字带当前状态，点了播报新状态。记在设置里，开录那一刻才读。
    /// GIF（PLAN-v43 R224，mac 0.11.0 issue #73）开着时系统声音、麦克风禁用、变淡（0.35），提示只说「GIF 没有声音」（挂在外面一层上），
    /// 它们自己记的值不动。
    /// </summary>
    private StackPanel BuildRecordBar()
    {
        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var settings = SettingsService.Current;
        var applies = new List<Action>();
        // 麦克风开着时提示写这一次会用的那个（mac N8 RecordBar.currentInput：设置 › 录制 选的，没选、不在了是系统默认的输入），
        // 蓝牙的再加一句「蓝牙耳机麦克风会变成通话音质」；列设备要几十毫秒，后补
        (string Name, bool Bluetooth)? input = null;
        // detail 开着时的第二行；always 开着、关着都有的第二行
        FrameworkElement Toggle(string name, Func<bool> read, Action<bool> write, Func<bool, UIElement> mark, Func<string> detail, bool needsSound = false,
            Func<string?>? onState = null, Func<string>? always = null)
        {
            var button = ToolbarButton(string.Empty, name, name);
            // GIF 开着时声音那两颗真的禁用（同 mac），提示挂在外面这一层上：禁用的钮自己不出悬停提示（PLAN-v43 C9）
            var host = new Border { Background = new SolidColorBrush(Colors.Transparent), Child = button };
            bool Muted() => needsSound && settings.RecordGif;
            // device: false 不带设备名和蓝牙那一句（点了播报的，mac tip(for:device:)）
            string Tip(bool device = true)
            {
                if (Muted())
                {
                    return T("GIF 没有声音");
                }

                var state = read() ? (device ? onState?.Invoke() : null) ?? T("{0}：开", name) : T("{0}：关", name);
                var more = (device ? always?.Invoke() : null) ?? (read() ? detail() : string.Empty);
                return more.Length == 0 ? state : state + "\n" + more;
            }

            bool? shown = null;
            void Apply()
            {
                // 图只在这颗自己变了时换：点别的颗、补上麦克风名也会走到这里，没变的也淡一下就是闪
                var on = read();
                if (shown != on)
                {
                    var icon = mark(on);
                    button.Content = icon;
                    // 换上的图从 0.6 弹出来（mac 符号的 .replace，同 Motion.SwapGlyph；摄像头那颗是 Path）；GIF 小标两态直接换（mac 同：画好的图没有过渡）
                    if (shown is not null && icon is FrameworkElement fresh and not Border)
                    {
                        Motion.Grow(fresh, 0.6f);
                    }

                    shown = on;
                }

                button.IsEnabled = !Muted();
                var tip = Tip();
                ToolTipService.SetToolTip(button, tip);
                if (Muted())
                {
                    ToolTipService.SetToolTip(host, tip);
                }
                else
                {
                    host.ClearValue(ToolTipService.ToolTipProperty);
                }
                AutomationProperties.SetName(button, tip);
            }

            button.Click += (_, _) =>
            {
                write(!read());
                SettingsService.Save();
                // GIF 换了：声音那两颗跟着禁用 / 恢复
                foreach (var apply in applies)
                {
                    apply();
                }

                Announce(Tip(device: false));
            };
            applies.Add(Apply);
            Apply();
            return host;
        }

        UIElement Icon(bool on, string onGlyph, string offGlyph) => new FontIcon
        {
            Glyph = on ? onGlyph : offGlyph,
            FontSize = BarGlyphSize,
            Foreground = new SolidColorBrush(on ? Accent : Theme.Shot.HudLabel),
        };

        // 提示的话照 mac RecordBar.describe：开 / 关一行；GIF、显示按键开着时有第二行，麦克风是蓝牙的开着关着都有
        bar.Children.Add(Toggle(
            T("录成 GIF"), () => settings.RecordGif, value => settings.RecordGif = value,
            GifBadge, () => T("不带声音，最长 1 分钟")));
        bar.Children.Add(Separator());
        bar.Children.Add(Toggle(
            T("系统声音"), () => settings.RecordSystemSound, value => settings.RecordSystemSound = value,
            on => Icon(on, Glyphs.Volume, Glyphs.VolumeOff), () => string.Empty, needsSound: true));
        bar.Children.Add(Toggle(
            T("麦克风"), () => settings.RecordMicrophone, value => settings.RecordMicrophone = value,
            on => Icon(on, Glyphs.Microphone, Glyphs.MicrophoneOff), () => string.Empty, needsSound: true,
            onState: () => input is { } device ? T("麦克风：开（{0}）", device.Name) : null,
            always: () => input is { Bluetooth: true } ? T("蓝牙耳机麦克风会变成通话音质") : string.Empty));
        bar.Children.Add(Toggle(
            T("显示点按"), () => settings.RecordClicks, value => settings.RecordClicks = value,
            on => Icon(on, Glyphs.TouchPointer, Glyphs.Cursor), () => string.Empty));
        bar.Children.Add(Toggle(
            T("显示按键"), () => settings.RecordKeys, value => settings.RecordKeys = value,
            on => Icon(on, Glyphs.KeyboardFilled, Glyphs.Keyboard),
            () => settings.RecordKeysShortcutsOnly ? T("只显示快捷键，打字不进画面") : T("按下的键会录进画面，要输密码先关掉")));
        // 摄像头小窗（PLAN-v52）：GIF 开着时照常能开（GIF 只是没有声音）；开、关之后重画一次，小窗跟着出来、收掉
        bar.Children.Add(Toggle(
            T("摄像头"), () => settings.RecordCamera, value =>
            {
                settings.RecordCamera = value;
                _canvas.Invalidate();
            },
            CameraMark, () => T("小窗能拖动，在录制区域里的部分会录进画面")));
        HookCamera(applies);
        _ = FillMicrophoneAsync();
        return bar;

        async Task FillMicrophoneAsync()
        {
            input = await AudioDevices.InUseAsync(settings.RecordMicrophoneDevice);
            foreach (var apply in applies)
            {
                apply();
            }
        }
    }

    /// <summary>
    /// 录制条现在在屏幕上的哪（物理像素）、是不是人拖开的：录制 HUD 接在它原来的位置、右边线对齐（PLAN-v43，mac RecordingHUD 用录制条的摆法）；
    /// 不是录屏、录制条没露着是 null。
    /// </summary>
    internal (PixelBounds Bar, bool Dragged)? RecordBarBounds()
    {
        if (_session.Mode != ScreenshotMode.Record || _toolbar.Visibility != Visibility.Visible || _toolbar.ActualWidth <= 0)
        {
            return null;
        }

        var left = _screen.Bounds.Left + (int)Math.Round(Canvas.GetLeft(_toolbar) * _scale);
        var top = _screen.Bounds.Top + (int)Math.Round(Canvas.GetTop(_toolbar) * _scale);
        return (new PixelBounds(left, top,
            left + (int)Math.Round(_toolbar.ActualWidth * _scale), top + (int)Math.Round(_toolbar.ActualHeight * _scale)), _toolbarOrigin is not null);
    }

    /// <summary>
    /// 「GIF」的小标（mac RecordBar.gifBadge）：24 × 16、圆角 4 的框里 9 号粗体「GIF」；关 = 1.5 的空心框、开 = 品牌粉实心块、字是
    /// 栏的底色（镂出来）——两态换形状，不只换颜色。录制条的开关和录制 HUD 的只读小标共用。
    /// </summary>
    internal static UIElement GifBadge(bool on) => new Border
    {
        Width = 24,
        Height = 16,
        CornerRadius = new CornerRadius(4),
        BorderThickness = new Thickness(on ? 0 : 1.5),
        BorderBrush = new SolidColorBrush(Theme.Shot.HudLabel),
        Background = new SolidColorBrush(on ? Accent : Colors.Transparent),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = "GIF",
            FontSize = 9,
            FontWeight = Microsoft.UI.Text.FontWeights.Black,
            Foreground = new SolidColorBrush(on ? Theme.Shot.HudBackground : Theme.Shot.HudLabel),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextLineBounds = TextLineBounds.Tight,
        },
    };

    /// <summary>
    /// 上一次在遮罩上松开左键（TickCount64；很久以前 = 还没有；.Menu.cs 的 WatchMenu 记，按钮上松的也算）。几块屏的遮罩共用一份：
    /// 从一块屏拖到另一块屏松手，键盘跟着选区换了遮罩，Ctrl+C 落在没收到松手的那扇上（mac 问的是整个系统上一次松左键）。
    /// </summary>
    private static long _releasedAt = long.MinValue / 2;

    /// <summary>
    /// 松开鼠标就来的 Ctrl+C（PLAN-v63，mac isStrayCopy；多久算、为什么在 Core ShotKeys.IsStrayCopy）。是不是别的程序发的问系统，
    /// 问不出来按键盘算。
    /// </summary>
    internal static bool IsStrayCopy(long releasedAt)
    {
        var injected = GetCurrentInputMessageSource(out var source) && source.Origin == 2 /* IMO_INJECTED */;
        var stray = ShotKeys.IsStrayCopy((Environment.TickCount64 - releasedAt) / 1000.0, injected);
        if (stray)
        {
            Log.Info($"screenshot.stray-copy injected={injected}");
        }

        return stray;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputMessageSource
    {
        public int Device;
        public int Origin;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCurrentInputMessageSource(out InputMessageSource source);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = IsDown(Windows.System.VirtualKey.Control);
        var shift = IsDown(Windows.System.VirtualKey.Shift);
        var alt = IsDown(Windows.System.VirtualKey.Menu);
        if (e.Key == Windows.System.VirtualKey.C && control && !shift && !alt && IsStrayCopy(_releasedAt))
        {
            e.Handled = true;
            return;
        }

        // 工具栏右键「改…的快捷键」之后等新的键（PLAN-v18 S3）
        if (_rebinding is not null)
        {
            e.Handled = true;
            RebindKey(e.Key, control, alt, shift);
            return;
        }

        if (_session.PicksColor)
        {
            // 「取色」快捷键开的：Esc 取消、截图里取色的键（C）取指着的那一点，别的键不做事
            e.Handled = true;
            var held = (control ? HotKeyModifiers.Control : 0) | (alt ? HotKeyModifiers.Alt : 0) | (shift ? HotKeyModifiers.Shift : 0);
            if (e.Key == Windows.System.VirtualKey.Escape)
            {
                CancelPicking();
            }
            else if (ShotKeys.Matching((uint)e.Key, held, SettingsService.Current.ScreenshotKeys)?.Id == "pickColor")
            {
                PickColor(_cursor);
            }

            return;
        }

        // 在图上选字：Ctrl+C / Ctrl+A 归字，方向键、Delete 这些不做事
        if (PickTextKey(e.Key, control, alt, shift))
        {
            e.Handled = true;
            return;
        }

        // 截图时的键（PLAN-v18 S3，设置 › 快捷键「截图时」能改）：十一种工具、出图、长截图、录屏、裁剪、撤销重做、上次区域、取色
        var modifiers = (control ? HotKeyModifiers.Control : 0) | (alt ? HotKeyModifiers.Alt : 0) | (shift ? HotKeyModifiers.Shift : 0);
        if (!ShotKeys.IsReserved(new ShotKeyBinding((uint)e.Key, modifiers)) &&
            ShotKeys.Matching((uint)e.Key, modifiers, SettingsService.Current.ScreenshotKeys) is { } shot)
        {
            e.Handled = RunShotKey(shot.Id, shot.Up);
            return;
        }

        switch (e.Key)
        {
            // PLAN-v9 S4：Ctrl + 方向键把那条边往外推、Alt + 方向键往里收（Shift 10 像素；mac ⌘ / ⌥）
            case Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right or Windows.System.VirtualKey.Up
                or Windows.System.VirtualKey.Down when control != alt:
                e.Handled = true;
                PushEdge(e.Key, outward: control);
                break;
            // Ctrl+= / Ctrl+-（主键盘和小键盘）：选中的标注或当前工具换一档（S15，mac ⌘+ / ⌘−）
            case (Windows.System.VirtualKey)187 or Windows.System.VirtualKey.Add when control && !alt:
                e.Handled = true;
                StepStyle(1);
                break;
            case (Windows.System.VirtualKey)189 or Windows.System.VirtualKey.Subtract when control && !alt:
                e.Handled = true;
                StepStyle(-1);
                break;
            case Windows.System.VirtualKey.Tab when _elementsOn && !_session.HasSelection && _drag == DragKind.None:
                // 这一次框选只认窗口 / 再按认元素（PLAN-v20 E1，mac Tab）
                e.Handled = true;
                _session.ToggleWindowsOnly();
                Announce(_session.WindowsOnly ? T("只认窗口") : T("认窗口里的元素"));
                break;
            case Windows.System.VirtualKey.Space:
                // 拖动框选途中按着空格整块平移；按住不放的自动重复不算新按下
                e.Handled = true;
                if (!e.KeyStatus.WasKeyDown)
                {
                    _spaceDown = true;
                }

                break;
            case Windows.System.VirtualKey.Escape:
                // 照 mac：取色 → 选中的字 / 选字 → 单独看着的一段 → 列着放不下的段的译文卡片 → 打字中的文字 → 选中的标注 → 选中的工具 → 退出截图（免得一下把画好的标注全丢了）。
                // 有选区、没选工具时按一下就退出，不先清选区（0.1.0 用户反馈：以前要按两下）。只有一条译文窄栏时不拦 Esc。
                e.Handled = true;
                if (CancelPicking() || EscapePickingText() || EscapeShownBlock())
                {
                }
                else if (_card is not null && _cardLeftovers > 0)
                {
                    CloseTranslationCard();
                }
                else if (_textEditor is not null)
                {
                    CommitText();
                }
                else if (_cropping)
                {
                    SetCropping(false);
                }
                else if (_document.SelectedId is not null)
                {
                    _document.SelectedId = null;
                    UpdateToolbarChrome();
                    _canvas.Invalidate();
                }
                else if (_activeHandle is not null)
                {
                    _activeHandle = null;
                    _canvas.Invalidate();
                }
                else if (_tool is not null)
                {
                    SelectTool(null);
                }
                else
                {
                    FinishOrArm();
                }

                break;
            case Windows.System.VirtualKey.Delete:
            case Windows.System.VirtualKey.Back:
                e.Handled = true;
                DeleteSelectedAnnotation();
                break;
            case Windows.System.VirtualKey.D when control:
                // E9：复制选中的标注
                e.Handled = true;
                DuplicateSelectedAnnotation();
                break;
            case Windows.System.VirtualKey.Left when !control:
                e.Handled = true;
                Nudge(-1, 0);
                break;
            case Windows.System.VirtualKey.Right when !control:
                e.Handled = true;
                Nudge(1, 0);
                break;
            case Windows.System.VirtualKey.Up when !control:
                e.Handled = true;
                Nudge(0, -1);
                break;
            case Windows.System.VirtualKey.Down when !control:
                e.Handled = true;
                Nudge(0, 1);
                break;
            case Windows.System.VirtualKey.Z when control && shift:
                // D5：重做 Ctrl+Y 和 Ctrl+Shift+Z 都认
                e.Handled = true;
                Redo();
                break;
            case Windows.System.VirtualKey.Enter:
                e.Handled = true;
                if (_session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
                {
                    _session.ConfirmQuick();
                }
                else if (_session.Mode == ScreenshotMode.Record)
                {
                    StartRecording();
                }
                else
                {
                    CopySelection();
                }

                break;
            case Windows.System.VirtualKey.W when control:
                e.Handled = true;
                _session.Cancel();
                break;
        }
    }

    private void OnKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Space)
        {
            _spaceDown = false;
            e.Handled = true;
        }
    }

    private async Task PinSelectionAsync()
    {
        if (!_session.HasSelection || _session.SelectionScreen is not { } screen || RefusedByRedaction() || !_session.TryBeginOutput())
        {
            return;
        }

        var selection = _session.Selection;
        var png = await ExportPngAsync();
        if (_session.IsFinished)
        {
            return;
        }

        if (png is null)
        {
            // 遮罩留着，能再点一次
            _session.EndOutput();
            ScreenshotSession.SayNotEncoded();
            return;
        }

        _session.Outcome = "pin";
        _session.RememberRegion();
        var global = new PixelBounds(
            screen.Bounds.Left + (int)Math.Round(selection.X),
            screen.Bounds.Top + (int)Math.Round(selection.Y),
            screen.Bounds.Left + (int)Math.Round(selection.Right),
            screen.Bounds.Top + (int)Math.Round(selection.Bottom));
        var margin = Dressed?.Margin ?? 0;
        _ = _session.RecordHistory(screen, selection, png, pinned: true);
        _session.Finish();
        ShotFeedback.PlayShutter();
        PinHost.Show(png, global, margin);
    }

    /// <summary>
    /// 鼠标下面的窗口（挖洞用）。换了一块时洞滑过去（DrawShade 的 HoleAt）。按着 Ctrl 点选几扇时一律认整扇窗口。
    /// 开着悬停识别元素时（PLAN-v20 E1）：那扇窗口的元素读好了，就停在整颗控件、整行、整段字上（ElementLayers.Home，PLAN-v63）；
    /// 滚轮换过层的，那层还包着指针就留着。
    /// </summary>
    private void UpdateHover()
    {
        _hover = null;
        _layers = null;
        // 有选区了、识字和截图翻译（只有拖着框）、只取色时没有悬停的窗口（mac hoverRect 的 guard）
        if (_session.HasSelection || _session.PicksColor || _session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            return;
        }

        var index = _windows.FindIndex(window => window.Contains((int)_cursor.X, (int)_cursor.Y));
        if (index < 0)
        {
            // 停在桌面上没有洞；再回来从先停的那层认起（mac hoverRect）
            _layerPinned = false;
            return;
        }

        var window = _windows[index];
        _hover = window;
        if (!_elementsOn || _session.WindowsOnly || _windowHandles[index] == IntPtr.Zero || PicksGroup ||
            ElementFinder.Elements(_windowHandles[index], static () => { }) is not { } elements)
        {
            return;
        }

        var left = _screen.Bounds.Left;
        var top = _screen.Bounds.Top;
        var layers = ElementLayers.Layers(
            (int)_cursor.X, (int)_cursor.Y, (window.Left, window.Top, window.Right, window.Bottom),
            elements.Select(element => element with
            {
                Left = element.Left - left, Top = element.Top - top, Right = element.Right - left, Bottom = element.Bottom - top,
            }).ToList(), _scale);
        var kept = _layerPinned && _layerChosen is { } chosen && chosen.Window == _windowHandles[index]
            ? layers.FindIndex(layer => layer.Frame == (chosen.Rect.Left, chosen.Rect.Top, chosen.Rect.Right, chosen.Rect.Bottom))
            : -1;
        _layerPinned = kept >= 0;
        _elementLayer = kept >= 0 ? kept : ElementLayers.Home(layers);
        ShowLayer(layers, _windowHandles[index]);
    }

    /// <summary>悬停框换成第 _elementLayer 层。</summary>
    private void ShowLayer(List<ElementLayer> layers, IntPtr window)
    {
        _layers = layers;
        var rect = layers[Math.Clamp(_elementLayer, 0, layers.Count - 1)];
        _hover = new PixelBounds(rect.Left, rect.Top, rect.Right, rect.Bottom);
        _layerChosen = (window, _hover.Value);
    }

    /// <summary>这一下拖动吸上的竖边 / 横边（物理像素；画参考线用，REVIEW G7）。</summary>
    private (double? X, double? Y) _snapEdges;

    /// <summary>上一刻的参考线、上一次让触控板震是什么时候（FeelSnap）。</summary>
    private (double? X, double? Y) _feltGuides;
    private long _feltAt;

    private PointD Snap(PointD point)
    {
        // 竖边吸 x、横边吸 y（REVIEW R87：原来按下标奇偶分，横竖弄反了）
        // 能跨屏时（PLAN-v30 §4 = PLAN-v24 X6）：所有屏的窗口边、每块屏的四条边都吸（两块屏的接缝也是一条边），换成这块屏的屏内坐标
        var (left, top) = (_screen.Bounds.Left, _screen.Bounds.Top);
        var edges = RegionMath.SnapEdges(_screen.Width, _screen.Height, _session.CanSpan
            ? _session.Screens.Select(screen => screen.Bounds).Concat(_session.Windows.Select(window => window.Bounds))
                .Select(box => ((double)(box.Left - left), (double)(box.Top - top), (double)(box.Right - left), (double)(box.Bottom - top)))
            : _windows.Select(window => ((double)window.Left, (double)window.Top, (double)window.Right, (double)window.Bottom)));
        var (x, y, edgeX, edgeY) = RegionMath.SnapPointWithEdges(point.X, point.Y, edges, 6 * _scale);
        _snapEdges = (edgeX, edgeY);
        return new PointD(x, y);
    }

    /// <summary>
    /// 拖框、拖边、挪选区、方向键挪 / 推边夹在哪（屏内坐标）：能跨屏（PLAN-v30 §4 = PLAN-v24 C2，X2：几块屏、没画标注、不是录屏 / 就地翻）
    /// 而且没在裁剪时，夹在所有屏的外接矩形里；否则夹在这块屏里。
    /// </summary>
    private RectD DragBounds()
        => _session.CanSpan && !_cropping ? _session.SpanBounds(_screen) : new RectD(0, 0, _screen.Width, _screen.Height);

    /// <summary>选区落在这块屏上的那一段（跨屏时工具栏、尺寸胶囊、托盘围着它摆）；不跨屏就是选区本身。</summary>
    private RectD VisiblePart(RectD selection)
        => _session.Spans
            ? RectD.FromLtrb(Math.Max(0, selection.X), Math.Max(0, selection.Y), Math.Min(_screen.Width, selection.Right), Math.Min(_screen.Height, selection.Bottom))
            : selection;

    /// <summary>
    /// 选区跨没跨屏变了（选区那块屏的工具栏）：跨屏时十一种工具、裁剪、长截图、录屏（开着盖回截图时还有翻译）变淡，悬停说为什么（X2）；
    /// 钮照样能点，点了 / 按了键由 RefusedBySpan、会话挡下（灰掉的钮在 WinUI 上不出悬停提示）。
    /// </summary>
    private void UpdateSpanChrome()
    {
        var spans = _session.Spans && _session.SelectionScreen == _screen;
        if (spans == _spanChrome)
        {
            return;
        }

        _spanChrome = spans;
        if (spans && _tool is not null)
        {
            // 选着工具拖边拖到了别的屏：放下工具（跨屏不能标注）
            SelectTool(null);
        }

        foreach (var button in _toolButtons.Select(entry => entry.Button).Concat(_singleScreenButtons))
        {
            DimForSpan(button, spans);
        }
    }

    /// <summary>一颗钮跨屏时变淡、悬停说为什么；不跨了换回原来的提示。</summary>
    private void DimForSpan(Button button, bool dim)
    {
        button.Opacity = dim ? 0.4 : 1;
        if (dim)
        {
            _spanTips[button] = ToolTipService.GetToolTip(button);
            ToolTipService.SetToolTip(button, ScreenshotSession.SpanRefusal);
        }
        else if (_spanTips.Remove(button, out var tip))
        {
            ToolTipService.SetToolTip(button, tip);
        }
    }

    /// <summary>
    /// 跨屏时不能做的（X2：标注工具、裁剪、就地翻译；长截图、录屏在会话里挡）：提示音 + 顶部那句 + 播报，返回 true = 挡下了。
    /// </summary>
    private bool RefusedBySpan()
    {
        if (!_session.Spans)
        {
            return false;
        }

        Refuse(ScreenshotSession.SpanRefusal);
        return true;
    }

    /// <summary>
    /// 吸附的参考线（REVIEW G7，mac guideLayer）：框选、拖边时吸上的边真落在选区边上，就沿那条边画一条贯穿整屏的 1 DIP 粉色虚线（4 / 3）。
    /// mac 按住 ⌃ 暂停吸附；这里 Ctrl 是十字准线，不跟（MAC-DIFF）。
    /// </summary>
    private void DrawGuides(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, RectD selection, float width, float height)
    {
        if (_drag is not (DragKind.Draw or DragKind.Resize))
        {
            return;
        }

        var (x, y) = RegionMath.Guides(_snapEdges.X, _snapEdges.Y, selection);
        if (x is null && y is null)
        {
            return;
        }

        using var dash = new Microsoft.Graphics.Canvas.Geometry.CanvasStrokeStyle { CustomDashStyle = new[] { 4f, 3f } };
        if (x is { } column)
        {
            var dip = (float)(Math.Round(column) / _scale);
            ds.DrawLine(dip, 0, dip, height, Accent, 1, dash);
        }

        if (y is { } row)
        {
            var dip = (float)(Math.Round(row) / _scale);
            ds.DrawLine(0, dip, width, dip, Accent, 1, dash);
        }
    }

    private PointD ToPhysical(Windows.Foundation.Point point)
        => new(point.X * _scale, point.Y * _scale);

    private Windows.Foundation.Rect ToDip(RectD rect)
        => new(
            rect.X / _scale, rect.Y / _scale,
            Math.Max(0, rect.Width) / _scale, Math.Max(0, rect.Height) / _scale);

    private void OnRenderingWhileCloaked(object? sender, object args)
    {
        if (--_framesUntilUncloak > 0 || Environment.TickCount64 - _firstDrawAt < 50)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        SetCloaked(false);
        _shownAt = Environment.TickCount64;
        // issue #80（多屏卡顿）：每块屏从开始截图到露出来用了多久，反馈时看日志就知道慢在哪一步
        Log.Info($"screenshot.overlay-shown screen={_screen.Index} ms={_shownAt - _session.BeganAt}");
    }

    /// <summary>
    /// 收起：先隐身（DWM cloak）再关。关窗口时 Closed 里的 Release 先把内容拆掉（Content = null），HWND 销毁前合成出来的那一帧
    /// 是空白底，在用户机器上是白的，整块屏闪一下白（2026-10-29 用户反馈「录屏开始时整个屏幕闪一下白屏」；
    /// 出现时的同一个坑见 ShowOverlay）。隐身的窗口不上屏，拆内容那一帧就看不见了。
    /// </summary>
    public unsafe void CloseCloaked()
    {
        if (Leaving.Remove(this))
        {
            CompositionTarget.Rendering -= OnLeaveFrame;
            _screen.ReleasePixels();
        }

        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        // 收起遮罩的每条路都停掉就地翻译（还在排队的那几段别再往服务发请求）
        CancelTranslation();
        _cloaked = true;
        var value = 1;
        DwmSetWindowAttribute(_hwnd, 13 /* DWMWA_CLOAK */, &value, sizeof(int));
        Close();
    }

    /// <summary>取消时整扇淡掉要多久（mac 是系统的 utilityWindow 退场：在 macOS 27 上量的，0.15 秒、匀速）。</summary>
    private const double LeaveSeconds = 0.15;
    private static readonly List<SelectionOverlayWindow> Leaving = new();
    private long _leavingAt;

    /// <summary>又要截图了：还在淡的当场收掉，不拍进冻结帧。</summary>
    public static void EndLeaving()
    {
        foreach (var overlay in Leaving.ToList())
        {
            overlay.CloseCloaked();
        }
    }

    /// <summary>
    /// 取消时的收起：停在最后一帧整扇淡掉（窗口的透明度，同 PinWindow.SetWindowAlpha），点按从这一刻起就漏给底下的程序。
    /// 键盘由会话先还回去（ScreenshotSession.Finish）。
    /// </summary>
    public void CloseFading()
    {
        if (_cloaked)
        {
            CloseCloaked();
            return;
        }

        CancelTranslation();
        StopAnimating();
        _timer?.Stop();
        _toolbarTimer?.Stop();
        _canvas.PointerExited -= OnPointerExited;
        SetWindowLong(_hwnd, -20 /* GWL_EXSTYLE */, GetWindowLong(_hwnd, -20) | 0x00080000 /* WS_EX_LAYERED */ | 0x00000020 /* WS_EX_TRANSPARENT */);
        if (!SetLayeredWindowAttributes(_hwnd, 0, 255, 0x2 /* LWA_ALPHA */))
        {
            CloseCloaked();
            return;
        }

        Leaving.Add(this);
        _leavingAt = System.Diagnostics.Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += OnLeaveFrame;
    }

    private void OnLeaveFrame(object? sender, object args)
    {
        var alpha = Math.Max(0, 1 - Since(_leavingAt) / LeaveSeconds);
        SetLayeredWindowAttributes(_hwnd, 0, (byte)Math.Round(alpha * 255), 0x2 /* LWA_ALPHA */);
        if (alpha > 0)
        {
            return;
        }

        CompositionTarget.Rendering -= OnLeaveFrame;
        // 别在画这一帧的回调里拆窗口（同 PinWindow）；等着的时候又开始截图，EndLeaving 已经收了
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Leaving.Contains(this))
            {
                CloseCloaked();
            }
        });
    }

    private unsafe void SetCloaked(bool cloaked)
    {
        if (_cloaked == cloaked)
        {
            return;
        }

        _cloaked = cloaked;
        var value = cloaked ? 1 : 0;
        DwmSetWindowAttribute(_hwnd, 13 /* DWMWA_CLOAK */, &value, sizeof(int));
        if (cloaked)
        {
            // 万一第一帧一直不来（设备丢失之类），最多藏 300 ms，不能让遮罩隐身着吞掉输入。
            OneShotTimer.Run(DispatcherQueue, TimeSpan.FromMilliseconds(300), () =>
            {
                CompositionTarget.Rendering -= OnRenderingWhileCloaked;
                SetCloaked(false);
            });
        }
        else if (_timer is not null)
        {
            // 露出来了（没被收起）：压暗淡入、顶上说 3 秒能怎么按（每块屏都说，同 mac viewDidMoveToWindow）
            _uncloakedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            Animate(0.15);
            if (SettingsService.Current.ScreenshotShowsHint)
            {
                ShowHint(HintParts(), 3, flashing: false);
            }
        }
    }

    private void DisableRoundCorners() => DisableRoundCorners(_hwnd);

    internal static unsafe void DisableRoundCorners(IntPtr hwnd)
    {
        var preference = 1; // DWMWCP_DONOTROUND
        DwmSetWindowAttribute(hwnd, 33, &preference, sizeof(int));
    }

    /// <summary>
    /// 到了这块屏上再按屏幕范围摆一次（同 StatusScreenPanel.PlaceAgain：窗口没有系统边框，窗口 = 客户区；
    /// 两块屏缩放不同时第一次挪过来大小可能被改掉，第二次不跨屏、不再变）。以前按客户区比窗口小多少往外扩一圈，
    /// 那圈系统的浅色框多屏时压在隔壁屏的边上（issue #38）。
    /// </summary>
    private void PlaceAgain()
        => SetWindowPos(
            _hwnd, new IntPtr(-1), _screen.Bounds.Left, _screen.Bounds.Top, _screen.Bounds.Width, _screen.Bounds.Height,
            0x0010 | 0x0040); // SWP_NOACTIVATE | SWP_SHOWWINDOW

    /// <summary>光标跟上（mac refreshCursor，E15）：顺序同按下的优先级；状态没变不换（同一种光标是同一个对象，ShotCursors）。</summary>
    private void UpdateCursor()
    {
        var cursor = CursorNow();
        if (ReferenceEquals(cursor, _cursorShown))
        {
            return;
        }

        _cursorShown = cursor;
        _cursorHost.SetCursor(cursor);
    }

    private InputCursor CursorNow()
    {
        var cross = ShotCursors.System(InputSystemCursorShape.Cross);
        var arrow = ShotCursors.System(InputSystemCursorShape.Arrow);
        var beam = ShotCursors.System(InputSystemCursorShape.IBeam);
        switch (_drag)
        {
            // 按着标注、选区就是握着的手，不等拖开；按住 Alt 拖副本是带加号的箭头
            case DragKind.MoveAnnotation:
            case DragKind.DoublePress when _double is { Annotation: true }:
                return _copyOf is null ? ShotCursors.Hand(closed: true, _scale) : ShotCursors.Copy(_scale);
            case DragKind.Move:
                return ShotCursors.Hand(closed: true, _scale);
            case DragKind.ResizeAnnotation:
                return ShotCursors.System(HandleCursor(_dragHandle));
            case DragKind.Resize:
                return ShotCursors.System(EdgeCursor(_handle));
            case DragKind.PickText:
                return beam;
            case DragKind.Annotate when _tool == AnnotationKind.Highlighter:
                return BarCursor(_textRow);
            case DragKind.Draw or DragKind.Pending or DragKind.Annotate:
                return _tool == AnnotationKind.Text ? beam : cross;
        }

        // 跨屏时别的屏上那一段也能拖边、挪（PLAN-v30 §4）
        if ((_session.SelectionScreen != _screen && !_session.Spans) || !_session.HasSelection || _textEditor is not null)
        {
            return _textEditor is not null ? arrow : cross;
        }

        if (_pickingText)
        {
            return OverPickedText ? beam : arrow;
        }

        if (_picking)
        {
            return cross;
        }

        var point = _cursor;
        if (_session.Mode == ScreenshotMode.Capture && _session.SelectionScreen == _screen && AnnotationHandleAt(point) is { } grip)
        {
            return ShotCursors.System(HandleCursor(grip.Handle));
        }

        var area = _session.LocalTo(_screen);
        if (EdgeAt(point, area) is { } edge)
        {
            return ShotCursors.System(EdgeCursor(edge));
        }

        if (!area.Contains(point))
        {
            return cross;
        }

        if (_session.SelectionScreen == _screen && !_session.Spans && _session.Mode == ScreenshotMode.Capture && HitAnnotation(point) is null)
        {
            if (_tool is { } tool)
            {
                return tool switch
                {
                    AnnotationKind.Highlighter => BarCursor(RowUnder(point)),
                    AnnotationKind.Text => beam,
                    _ => cross,
                };
            }

            if (_blockPress(point) is not null)
            {
                return ShotCursors.System(InputSystemCursorShape.Hand); // 翻好的一段，点了单独看它
            }
        }

        return ShotCursors.Hand(closed: false, _scale);
    }

    /// <summary>荧光笔落笔前光标就是这一笔的高：在一行字上时跟着字。</summary>
    private InputCursor BarCursor(TextRow? row) => ShotCursors.Bar(row?.Height ?? _style.HighlighterHeight, _style.PaintArgb, _scale);

    /// <summary>指针下的那一行字；指针没动不重看（PollCursor 每 20 ms 问一次光标）。</summary>
    private TextRow? RowUnder(PointD point)
    {
        if (_rowUnder is not { } last || last.Point != point)
        {
            _rowUnder = last = (point, TextRowAt(point));
        }

        return last.Row;
    }

    private (PointD Point, TextRow? Row)? _rowUnder;

    /// <summary>标注手柄：矩形类的角是斜向缩放、边中点是横 / 竖缩放，线类两端和弯曲手柄是手指（往哪儿拖都行）。</summary>
    internal static InputSystemCursorShape HandleCursor(AnnotationHandle handle) => handle switch
    {
        AnnotationHandle.TopLeft or AnnotationHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        AnnotationHandle.TopRight or AnnotationHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        AnnotationHandle.Top or AnnotationHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
        AnnotationHandle.Left or AnnotationHandle.Right => InputSystemCursorShape.SizeWestEast,
        _ => InputSystemCursorShape.Hand,
    };

    internal static InputSystemCursorShape EdgeCursor(SelectionHandle handle) => handle switch
    {
        SelectionHandle.TopLeft or SelectionHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        SelectionHandle.TopRight or SelectionHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        SelectionHandle.Top or SelectionHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
        _ => InputSystemCursorShape.SizeWestEast,
    };

    internal static bool IsDown(Windows.System.VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private enum DragKind
    {
        None,
        /// <summary>连击的第二下按着、还没拖开（_double）。</summary>
        DoublePress,
        /// <summary>有选区时在选区外按下：拖开 3 DIP 才变成 Draw（B3）。</summary>
        Pending,
        Draw,
        Resize,
        Move,
        Annotate,
        MoveAnnotation,
        ResizeAnnotation,
        /// <summary>裁剪开着时在选区里拖框（F11）。</summary>
        Crop,
        /// <summary>在图上选字时按在字上拖着选（PLAN-v50）。</summary>
        PickText,
    }

    [LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);

    [LibraryImport("user32.dll")]
    internal static partial uint GetDoubleClickTime();
}

/// <summary>只为了能设光标的面板：UIElement.ProtectedCursor 是 protected，CanvasControl 又是 sealed。</summary>
internal sealed partial class CursorHost : Grid
{
    public void SetCursor(InputCursor cursor) => ProtectedCursor = cursor;

    /// <summary>
    /// 窗口关掉、内容拆掉之前，把里面设过的光标都清掉（issue #127）。不管给哪个元素设光标，WinUI 都会去读「鼠标最后停在的
    /// 那个元素」往上一路的光标，那个元素可能还在已经关掉的窗口里；它的光标对象被回收以后读到空指针，整个程序就崩
    /// （CUIElement::GetProtectedCursor+0xa2）。没能复现，是照崩溃转储和 WinUI 源码推的；关窗时已经不在树里的元素清不到。
    /// </summary>
    public static void ClearAll(DependencyObject? node)
    {
        if (node is null)
        {
            return;
        }

        if (node is CursorHost host)
        {
            host.ProtectedCursor = null;
        }

        var count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (var index = 0; index < count; index++)
        {
            ClearAll(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index));
        }
    }

    /// <summary>起了名字的（钉图）进读屏树：Grid 自己没有这一份，名字、状态设了也念不到。</summary>
    protected override Microsoft.UI.Xaml.Automation.Peers.AutomationPeer OnCreateAutomationPeer()
        => AutomationProperties.GetName(this) is { Length: > 0 }
            ? new Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer(this)
            : base.OnCreateAutomationPeer();
}
