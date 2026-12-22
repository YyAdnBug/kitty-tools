// 每块显示器一个全屏遮罩：画冻结帧、窗口高亮、框选、8 个手柄、尺寸胶囊和放大镜。
// 只让鼠标所在屏那个窗口拿键盘焦点；其它屏只负责显示同一份选区。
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
    private static readonly Color Dim = Theme.Shot.Dim;

    /// <summary>
    /// 框选时保持屏幕原色（设置 › 截图，PLAN-v16 S2）：每次建遮罩时读一次，开着时整屏和洞外都不压暗（悬停的窗口照旧只描边，
    /// 放大镜本来就只描中间那一格）。截图、截图翻译 / 识字、录屏的框选都走这里。
    /// </summary>
    private readonly bool _keepsColors = SettingsService.Current.ScreenshotKeepsColors;

    private Color Shade => _keepsColors ? Microsoft.UI.Colors.Transparent : Dim;
    private static readonly Color HandleFill = Theme.Shot.HandleFill;

    private readonly FrozenScreen _screen;
    private ScreenshotSession _session;
    private readonly CanvasControl _canvas;
    private readonly Canvas _root;
    /// <summary>包着画布、只管光标（CanvasControl 是 sealed，设不了 ProtectedCursor）；工具栏不在它里面，按钮上照旧是箭头。</summary>
    private readonly CursorHost _cursorHost = new();
    private InputSystemCursorShape? _cursorShape;
    private Border _toolbar;
    private readonly Border _styleTray;
    private readonly List<(AnnotationKind? Tool, Button Button)> _toolButtons = new();
    /// <summary>跨屏时不能用的钮（PLAN-v30 §4，X2：裁剪、长截图、录屏、开着盖回截图时的翻译；十种工具另在 _toolButtons），和它们原来的悬停提示。</summary>
    private readonly List<Button> _singleScreenButtons = new();
    private readonly Dictionary<Button, object?> _spanTips = new();
    private bool _spanChrome;
    private readonly List<PixelBounds> _windows = new();

    /// <summary>和 _windows 一一对应的窗口句柄（问元素用，PLAN-v20 E1）；本 App 自己的窗口是 0（不问）。</summary>
    private readonly List<IntPtr> _windowHandles = new();

    /// <summary>
    /// 悬停识别元素（PLAN-v20 E1，mac ElementFinder）：开着（设置、不是截图翻译 / 识字）、这次框选按了 Tab 只认窗口、指针下面的各层、
    /// 选的是第几层（0 = 最小）、是不是滚轮换过（换过的那层还包着指针就留着，不跟着最小的跑）、提示说过没有。
    /// </summary>
    private bool _elementsOn;
    private bool _windowsOnly;
    private List<(int Left, int Top, int Right, int Bottom)>? _layers;
    private int _elementLayer;
    private bool _layerPinned;
    private (IntPtr Window, PixelBounds Rect)? _layerChosen;
    private bool _layerHinted;
    private readonly AnnotationDocument _document = new();
    private readonly CanvasTextFormat _small = new() { FontFamily = "Segoe UI", FontSize = 11 };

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
    /// <summary>拖着挪的那条按下时的样子，和按下前整份标注（松手时记一步撤销，B1）。</summary>
    private Annotation? _dragOriginal;
    private IReadOnlyList<Annotation> _dragBefore = Array.Empty<Annotation>();
    /// <summary>调整中在选区外拖开重新框：太小作废时退回原来的选区（mac draw(restore:)）。</summary>
    private RectD? _restore;
    /// <summary>挡下会清掉标注的操作时，顶部提示临时换成这几句（mac refuseWipe / flashHint）。</summary>
    private string? _flash;
    private long _flashUntil;
    private TextBox? _textEditor;
    private PointD _textPoint;
    /// <summary>裁剪（PLAN-v11 F11）：开着时在选区里拖一个框，松手选区就换成它；_cropDraft 是正在拖的那个框。</summary>
    private bool _cropping;
    private RectD? _cropDraft;
    private Button? _cropButton;
    /// <summary>双击重新编辑的那条文字（编辑时画面上先不画它）；新写的是 null。</summary>
    private Annotation? _editingText;
    /// <summary>拖着的手柄、按下时手柄离光标多远（线类两端和弯曲手柄按偏了也不跳）。</summary>
    private AnnotationHandle _dragHandle;
    private VectorD _dragOffset;
    /// <summary>Alt 拖动复制时原来那条的 Id（单击没拖开就不留副本）。</summary>
    private Guid? _copyOf;
    /// <summary>上一下按在哪条的弯曲手柄上（双击拉直要两下都按在它上面）、上一下按下的时间和位置（认双击）。</summary>
    private Guid? _bendPressed;
    private long _lastPressAt;
    private PointD _lastPressPoint;
    private bool _cloaked;
    private int _framesUntilUncloak;
    private long _firstDrawAt;

    public SelectionOverlayWindow(FrozenScreen screen, ScreenshotSession session)
    {
        _screen = screen;
        _session = session;
        Title = T("{0} 截图", Paths.ProductName);
        _canvas = new CanvasControl
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Colors.Transparent),
        };
        _canvas.Draw += OnDraw;
        _canvas.PointerPressed += OnPointerPressed;
        _canvas.PointerMoved += OnPointerMoved;
        _canvas.PointerReleased += OnPointerReleased;
        _canvas.PointerExited += (_, _) =>
        {
            _hover = null;
            _canvas.Invalidate();
        };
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
        _styleTray = BuildStyleTray();
        _root.Children.Add(_styleTray);
        _sizeCapsule = BuildSizeCapsule();
        _root.Children.Add(_sizeCapsule);
        Content = _root;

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
            _session.Finish();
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
                _windowHandles.Add(ElementFinder.IsOwn(window.Hwnd) && !ElementFinder.AllowOwnForProbe ? IntPtr.Zero : window.Hwnd);
            }
        }

        // 截图翻译盖回截图（AutoTranslate）也认元素，单击就翻那一块（PLAN-v26 S7，同 mac 7736c944）
        _elementsOn = SettingsService.Current.ScreenshotFindsElements &&
                      session.Mode is not (ScreenshotMode.Ocr or ScreenshotMode.Translate);

        Activated += OnActivated;
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(20);
        _timer.IsRepeating = true;
        _timer.Tick += (_, _) => PollCursor();
        Closed += (_, _) => Release();
        UpdateToolbarChrome();
    }

    /// <summary>
    /// 关闭时把资源和事件都放掉：冻结帧的 CanvasBitmap 不 Dispose、Bgra 字节数组还在大对象堆里，
    /// 就是「截一次图多 32 MB、关掉不还」（第二版 §2 第 6 条）。
    /// </summary>
    public void Release()
    {
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        CancelTranslation();
        _pickingText = false;
        _pickGeneration++;
        CompositionTarget.Rendering -= OnTranslateFrame;
        _textMask?.Dispose();
        _textMask = null;
        _timer?.Stop();
        _timer = null;
        _canvas.Draw -= OnDraw;
        _canvas.PointerPressed -= OnPointerPressed;
        _canvas.PointerMoved -= OnPointerMoved;
        _canvas.PointerReleased -= OnPointerReleased;
        _canvas.PointerWheelChanged -= OnPointerWheel;
        _canvas.KeyDown -= OnKeyDown;
        _canvas.KeyUp -= OnKeyUp;
        _toolbarTimer?.Stop();
        _bitmap?.Dispose();
        _bitmap = null;
        _layer?.Dispose();
        _layer = null;
        _layerItems = null;
        _windows.Clear();
        _document.Reset();
        _draft = null;
        _canvas.RemoveFromVisualTree();
        Content = null;
        Log.Info("screenshot.overlay-released");
    }

    public PixelBounds ScreenBounds => _screen.Bounds;

    /// <summary>R33 截图自检用。</summary>
    internal IntPtr Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    /// <summary>截图历史「改标注」（PLAN-v8 第 3 批）：摆上当初的标注接着改。</summary>
    internal void LoadAnnotations(IEnumerable<Annotation> annotations)
    {
        _document.Load(annotations);
        _opened = _document.Items;
        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>截图历史（PLAN-v8）：现在画着的标注，坐标换成选区里的像素。</summary>
    /// <summary>存进截图历史的标注：马赛克不在里面，它直接打进存下的原图（OriginalForHistory，第四轮体检 E6）。</summary>
    internal List<ShotAnnotationData> AnnotationsForHistory()
    {
        var origin = _session.Selection;
        return _document.Items.Where(annotation => annotation.Kind != AnnotationKind.Mosaic)
            .Select(annotation => ShotAnnotations.ToData(annotation, origin.X, origin.Y)).ToList();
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
    /// --ui-snapshots（PLAN-v9 第 5b 批）：在选区里摆十种标注（弯箭头、实心椭圆、两个序号、聚光灯压暗、荧光笔、模糊马赛克），
    /// 选中 selected 那一种、托盘跟着它，顶部提示一句「有标注时右键不清空」。只在合成的冻结帧上用。
    /// </summary>
    internal void ShowProbeAnnotations(AnnotationKind selected)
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
        };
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
            _ = ShowTextAsync(default, texts[index], selectAll: false);
        }

        _canvas.Invalidate();
    }

    /// <summary>画了标注，或正在输入还没收下的字：会把它们清掉的操作都不做（mac hasAnnotations）。</summary>
    internal bool HasAnnotations
        => _document.Items.Count > 0 || !string.IsNullOrWhiteSpace(_textEditor?.Text);

    /// <summary>打开时就有的标注（截图历史「改标注」摆上的）：没动过它们就算没改过（PLAN-v29 S8，mac U7 opened）。</summary>
    private IReadOnlyList<Annotation> _opened = Array.Empty<Annotation>();

    /// <summary>改过没有：标注和打开时不一样、或正打着字（mac isChanged）。新截的就是 HasAnnotations。</summary>
    internal bool IsChanged
        => !string.IsNullOrWhiteSpace(_textEditor?.Text) || !_document.Items.SequenceEqual(_opened);

    public FrozenScreen Screen => _screen;

    /// <summary>--ui-snapshots 用：现在的选区（M4 取截图历史的原图）。</summary>
    internal RectD ProbeSelection => _session.Selection;

    /// <summary>上一次 ExportPngAsync 出的是带阴影的整扇窗口时，四周阴影边多宽（物理像素；钉图只显示窗口本体，块 4 复查 B5）。</summary>
    private int _exportedShadowMargin;

    /// <summary>选区 + 标注合成成 PNG（像素和冻结帧 1:1）。</summary>
    public async Task<byte[]?> ExportPngAsync()
    {
        if (_bitmap is null || _session.SelectionScreen != _screen || !_session.HasSelection)
        {
            return null;
        }

        // 打着字就点了拷贝 / 保存 / 钉图：先把字收下（mac output 先 endEditing）
        CommitText();
        _exportedShadowMargin = 0;
        // 跨屏的选区（PLAN-v30 §4）：各块屏的冻结帧拼起来（跨屏时没有标注）
        if (_session.Spans)
        {
            return await _session.SpanningPngAsync();
        }

        // 单击整扇窗口、没画标注、开着「窗口截图带阴影」：单独抓那一扇窗口（PLAN-v26 S3）；抓不到照旧裁
        if (SettingsService.Current.ScreenshotWindowShadow && _session.PickedWindow != IntPtr.Zero && _document.Items.Count == 0 &&
            await WindowShadowShot.CaptureAsync(_session.PickedWindow, _scale) is { } windowPng)
        {
            Log.Info("screenshot.window-shadow ok");
            _exportedShadowMargin = WindowShadowShot.MarginPixels(_scale);
            return windowPng;
        }

        // 抓窗口没成、照旧裁的那条路也按框的形状裁（框是窗口的圆角就裁窗口的，块 4 复查 A9）
        using var target = RenderSelection(_session.Selection, SelectionRadius * (float)_scale);
        if (target is null)
        {
            return null;
        }

        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await target.SaveAsync(stream, CanvasBitmapFileFormat.Png);
            stream.Seek(0);
            var size = (uint)stream.Size;
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync(size);
            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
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
    /// 文字原位输入（PLAN-v9-annotate T6–T8，mac beginEditing）：在点下的位置（文字左上角）叠一个没有底和边的 TextBox，字体、
    /// 字号、颜色和收下后一样，阴影 / 外描边 / 色块和焦点环由画布垫在它下面（DrawTextEditor），改样式立刻变。Enter 换行，
    /// Esc、Ctrl+Enter、点到外面、换工具、出图都收下（D6）。existing 是双击的已有文字（E12）：照它的位置、样式、原文打开、全选，
    /// 编辑时画面上先不画它，收下时换掉同一条。
    /// </summary>
    private async Task ShowTextAsync(PointD point, Annotation? existing = null, bool selectAll = true)
    {
        if (_session.SelectionScreen != _screen || !_session.HasSelection ||
            (existing is null && !_session.Selection.Contains(point)))
        {
            return;
        }

        CommitText();
        _textPoint = existing is null ? point : new PointD(existing.Rect.X, existing.Rect.Y);
        _editingText = existing;
        if (existing is not null)
        {
            _style = existing.Style;
        }

        var editor = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Foreground = _editorInk,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily(AnnotationRenderer.TextFontFamily),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            // 全选时选中底是品牌粉 0.4（截图家族不用系统强调色）
            SelectionHighlightColor = new SolidColorBrush(Theme.Argb(102, Accent.R, Accent.G, Accent.B)),
        };
        // TextBox 的模板在悬停 / 有焦点时换自己的底、边和字色：都换成透明 / 这段字的颜色（要在模板套上之前放进 Resources）
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var key in new[]
                 {
                     "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                     "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                 })
        {
            editor.Resources[key] = clear;
        }

        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
        {
            editor.Resources[key] = _editorInk;
        }

        editor.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
        // 原文在 AcceptsReturn 之后再放：单行时赋的 Text 会在第一个换行处截断
        editor.Text = existing?.Text ?? string.Empty;
        ScrollViewer.SetHorizontalScrollBarVisibility(editor, ScrollBarVisibility.Hidden);
        ScrollViewer.SetVerticalScrollBarVisibility(editor, ScrollBarVisibility.Hidden);
        editor.PreviewKeyDown += (_, e) =>
        {
            // 组字时 Esc 先给输入法取消组字（T11）；Enter 换行（AcceptsReturn），Ctrl+Enter 收下
            if ((e.Key == Windows.System.VirtualKey.Escape && !_composing) ||
                (e.Key == Windows.System.VirtualKey.Enter && IsDown(Windows.System.VirtualKey.Control)))
            {
                e.Handled = true;
                CommitText();
            }
            else if (IsDown(Windows.System.VirtualKey.Control) && !_composing &&
                     e.Key is (Windows.System.VirtualKey)187 or Windows.System.VirtualKey.Add or (Windows.System.VirtualKey)189 or Windows.System.VirtualKey.Subtract)
            {
                // 打字时 Ctrl+= / Ctrl+- 换字号（S15）
                e.Handled = true;
                StepStyle(e.Key is (Windows.System.VirtualKey)187 or Windows.System.VirtualKey.Add ? 1 : -1);
            }
        };
        editor.TextChanged += (_, _) => LayoutEditor();
        editor.Loaded += (_, _) => LayoutEditor(); // 套上模板、排好之后才量得到输入框的行距
        editor.TextCompositionStarted += (_, _) => _composing = true;
        editor.TextCompositionChanged += (_, _) => LayoutEditor();
        editor.TextCompositionEnded += (_, _) =>
        {
            _composing = false;
            LayoutEditor();
        };
        editor.LostFocus += (_, _) =>
        {
            // 拿掉的旧输入框的失焦是之后才到的：那时 _textEditor 已经是新开的那个，不能把它收下
            if (ReferenceEquals(_textEditor, editor))
            {
                CommitText();
            }
        };
        _textEditor = editor;
        _composing = false;
        ApplyEditorStyle();
        _root.Children.Add(editor);
        editor.Focus(FocusState.Programmatic);
        if (existing is not null && selectAll)
        {
            editor.SelectAll();
        }
        else
        {
            editor.Select(editor.Text.Length, 0);
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
        await Task.CompletedTask;
    }

    /// <summary>输入框的字色（底色样式是压在色块上的黑 / 白字）。同一个画刷，换样式时只改颜色：模板的状态里引用的也是它。</summary>
    private readonly SolidColorBrush _editorInk = new(Colors.White);

    /// <summary>输入法正在组字（这时 Esc 归输入法）。</summary>
    private bool _composing;

    /// <summary>打着的字现在的样子（框按现在的字量），画布照它垫阴影 / 描边 / 色块。</summary>
    private Annotation? _editingLive;

    /// <summary>输入框实际的行距（DIP），按字号记住：垫的那层照它排（AnnotationRenderer.DrawTextBacking）。</summary>
    private readonly Dictionary<double, double> _editorPitch = new();
    private double? _editingPitch;

    /// <summary>输入框的字体、字号、颜色跟上 _style，再重排。</summary>
    private void ApplyEditorStyle()
    {
        if (_textEditor is not { } editor)
        {
            return;
        }

        editor.FontSize = _style.FontSize;
        _editorInk.Color = AnnotationRenderer.FromArgb(_style.Option == 2 ? _style.InkArgb : _style.PaintArgb);
        LayoutEditor();
    }

    /// <summary>
    /// 输入框比文字框大一圈、字的位置不变（左上角不动，往右往下长，mac layoutEditor）：底色时这一圈是色块的留边（6 / 2），
    /// 其余留 3 给阴影和外描边。另外右边、下边多留一个字号的余量，输入框自己排出来的比量的宽一点也不会滚动。
    /// </summary>
    private void LayoutEditor()
    {
        if (_textEditor is not { } editor)
        {
            return;
        }

        _editingPitch = EditorPitch(editor);
        _editingLive = AnnotationRenderer.Measured(
            (_editingText ?? new Annotation { Kind = AnnotationKind.Text }) with
            {
                Rect = new RectD(_textPoint.X, _textPoint.Y, 0, 0),
                Text = EditorText(editor),
                Style = _style,
            },
            _scale,
            _editingPitch);
        var (padX, padY) = EditorPadding(_style);
        var frame = ToDip(_editingLive.Rect);
        editor.Padding = new Thickness(padX, padY, padX, padY);
        Canvas.SetLeft(editor, frame.X - padX);
        Canvas.SetTop(editor, frame.Y - padY);
        editor.Width = frame.Width + padX * 2 + _style.FontSize;
        editor.Height = frame.Height + padY * 2 + _style.FontSize * 1.5;
        _canvas.Invalidate();
    }

    /// <summary>输入框第二行比第一行低多少（有第二行时量一次，按字号记住）；还没量到时 null，按 DirectWrite 自己的行距。</summary>
    private double? EditorPitch(TextBox editor)
    {
        var size = _style.FontSize;
        var lineBreak = editor.Text.IndexOf('\r');
        if (lineBreak >= 0 && lineBreak + 1 < editor.Text.Length)
        {
            try
            {
                var pitch = editor.GetRectFromCharacterIndex(lineBreak + 1, false).Y - editor.GetRectFromCharacterIndex(0, false).Y;
                if (pitch > size && pitch < size * 2)
                {
                    _editorPitch[size] = pitch;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or COMException)
            {
                // 还没排好（刚放进去、模板还没套上）：等 Loaded 再量
            }
        }

        return _editorPitch.TryGetValue(size, out var known) ? known : null;
    }

    private static (double X, double Y) EditorPadding(AnnotationStyle style)
        => style.Option == 2 ? (Annotation.PlatePaddingX, Annotation.PlatePaddingY) : (3, 3);

    /// <summary>TextBox 的换行是 \r：存和量都按 \n。</summary>
    private static string EditorText(TextBox editor) => editor.Text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>
    /// 打着的字垫在输入框下面的那层（AnnotationRenderer.DrawTextBacking）和焦点环（Whisker §3：1 DIP 粉 0.55 + 粉 0.18 的 4 外发光，
    /// 圆角同色块：底色 6，否则 3）。环贴着文字框外一圈（和收下后的选中框不是一回事）。
    /// </summary>
    private void DrawTextEditor(Microsoft.Graphics.Canvas.CanvasDrawingSession ds)
    {
        if (_textEditor is null || _editingLive is not { } live)
        {
            return;
        }

        AnnotationRenderer.DrawTextBacking(ds, live, new PointD(0, 0), 1 / _scale, 1, _editingPitch);
        var (padX, padY) = EditorPadding(live.Style);
        var frame = ToDip(live.Rect);
        var ring = new Windows.Foundation.Rect(
            Math.Round(frame.X - padX) + 0.5, Math.Round(frame.Y - padY) + 0.5,
            Math.Round(frame.Width + padX * 2) - 1, Math.Round(frame.Height + padY * 2) - 1);
        var radius = live.Style.Option == 2 ? 6f : 3f;
        using (var list = new Microsoft.Graphics.Canvas.CanvasCommandList(ds))
        {
            using (var inner = list.CreateDrawingSession())
            {
                inner.DrawRoundedRectangle(ring, radius, radius, Accent, 1);
            }

            using var glow = new Microsoft.Graphics.Canvas.Effects.ShadowEffect
            {
                Source = list,
                BlurAmount = 2,
                ShadowColor = Theme.Argb(46, Accent.R, Accent.G, Accent.B),
            };
            ds.DrawImage(glow);
        }

        ds.DrawRoundedRectangle(ring, radius, radius, Theme.Argb(140, Accent.R, Accent.G, Accent.B), 1);
    }

    /// <summary>收下输入的文字：新的加在最上面并选中；重新编辑的换掉原来那条，清空了就删掉（都记一步撤销，没变不记）。</summary>
    private void CommitText()
    {
        if (_textEditor is not { } editor)
        {
            return;
        }

        _textEditor = null;
        _editingLive = null;
        _composing = false;
        var existing = _editingText;
        _editingText = null;
        // 照 mac：原样收下（多行、行首空格都留着），只是全是空白的不要
        var text = EditorText(editor);
        _root.Children.Remove(editor);
        var edited = AnnotationRenderer.Measured(
            (existing ?? new Annotation { Kind = AnnotationKind.Text }) with
            {
                Rect = new RectD(_textPoint.X, _textPoint.Y, 0, 0),
                Text = text,
                Style = _style,
            },
            _scale);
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

    /// <summary>点中的最上面那条（按画的层次，规则见 Core 的 Annotation.Topmost / Contains）。</summary>
    private Annotation? HitAnnotation(PointD point) => Annotation.Topmost(_document.Items, point, _scale);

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
    private bool IsDraggingAnnotation => _drag is DragKind.Annotate or DragKind.MoveAnnotation or DragKind.ResizeAnnotation;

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

        _document.Replace(original.Offset(dx, dy));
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
            _dragHandle, target, IsDown(Windows.System.VirtualKey.Shift), _scale, fromCenter: IsDown(Windows.System.VirtualKey.Menu)));
        _canvas.Invalidate();
    }

    /// <summary>Ctrl+D：选中的标注复制一份，往右下偏 12 DIP、放在最上面并选中（序号换成下一个号，E9）。</summary>
    private void DuplicateSelectedAnnotation()
    {
        if (IsDraggingAnnotation || _textEditor is not null || _document.Selected is not { } selected)
        {
            return;
        }

        var copy = Duplicate(selected, 12 * _scale);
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

    /// <summary>方向键：选中了标注就挪标注（每下记一步撤销），否则挪选区；1 DIP、Shift 10 DIP（E10，mac nudge）。</summary>
    private void Nudge(double dx, double dy)
    {
        if (IsDraggingAnnotation || _drag != DragKind.None || _session.SelectionScreen != _screen || !_session.HasSelection)
        {
            return;
        }

        var step = (IsDown(Windows.System.VirtualKey.Shift) ? 10 : 1) * _scale;
        if (_session.Mode == ScreenshotMode.Capture && _document.Selected is { } selected)
        {
            _document.Commit(_document.Items.Select(item => item.Id == selected.Id ? item.Offset(dx * step, dy * step) : item));
            UpdateToolbarChrome();
            _canvas.Invalidate();
            return;
        }

        _session.SetSelection(_screen, RegionMath.Moved(_session.Selection, dx * step, dy * step, DragBounds()));
    }

    private static readonly Microsoft.Graphics.Canvas.Geometry.CanvasStrokeStyle SelectionDash = new() { CustomDashStyle = new[] { 4f, 3f } };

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
            var bounds = ToDip(annotation.Bounds(_scale));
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
    }

    /// <summary>撤销 / 重做：先收下打着的字；拖着标注时不响应；栈空时提示音（mac NSSound.beep）。</summary>
    private void Undo() => StepHistory(redo: false);

    private void Redo() => StepHistory(redo: true);

    private void StepHistory(bool redo)
    {
        if (IsDraggingAnnotation)
        {
            return;
        }

        CommitText();
        if (!(redo ? _document.Redo() : _document.Undo()))
        {
            Beep();
            return;
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>挡下会清掉标注的操作：提示音 + 顶部提示 2 秒说怎么退出（mac refuseWipe）。</summary>
    private void RefuseWipe(string what)
    {
        Beep();
        _flash = what + " · " + T("Esc 退出");
        _flashUntil = Environment.TickCount64 + 2000;
        _canvas.Invalidate();
    }

    private static void Beep() => MessageBeep(0xFFFFFFFF);

    /// <summary>S / A 键、工具栏「长截图」：开始不了（选区太矮，REVIEW G4）时提示音 + 顶部提示 + 播报，同切录屏。</summary>
    private void StartScrolling(bool up = false, bool autoScroll = false)
    {
        if (_session.BeginScrolling(up, autoScroll) is { } reason)
        {
            RefuseWipe(reason);
            Announce(reason);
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
                var front = (IntPtr)PInvoke.GetForegroundWindow().Value;
                if (!_session.HasSelection && front != IntPtr.Zero && !ElementFinder.IsOwn(front))
                {
                    _session.Finish();
                }
            });
        }
    }

    /// <summary>
    /// 工具栏（mac EditorToolbar，PLAN-v9-annotate U1 / U2）：左段把手 ｜ 10 个工具 ｜ 撤销、重做；右段识字、翻译、长截图、录屏、钉图 ｜
    /// 存储 + ▾ ｜（从历史打开时「完成」）取消、拷贝（粉色实心圆钮）。翻译、录屏功能关着时没有它们的按钮。当前工具是一块在工具间滑动的底块（U3）。
    /// 把手、按钮之间、两头按住能拖开工具栏（PLAN-v29 S2，Chrome.cs 的 OnBarPressed）；按钮自己接点按。
    /// 录屏模式只有录制条：四个开关 ｜ 取消、开始（粉色实心圆钮 + 圆点），不能拖。
    /// </summary>
    private Border BuildToolbar()
    {
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var kind in AnnotationKinds.All)
        {
            var name = T(AnnotationKinds.Title(kind));
            var button = ShotButton(ToolGlyph(kind), name, name, ShotKeys.IdFor(kind));
            if (kind == AnnotationKind.Line && button.Content is FontIcon line)
            {
                // Fluent 没有斜线：横线转 −45°
                line.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                line.RenderTransform = new RotateTransform { Angle = -45 };
            }

            var chosen = kind;
            button.Click += (_, _) => SelectTool(chosen);
            _toolButtons.Add((kind, button));
            tools.Children.Add(button);
        }

        // 当前工具的底块（mac 32 × 32、圆角 12、截图强调色，PLAN-v42）
        _toolChip = new Border
        {
            Width = 32,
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
        // 裁剪（PLAN-v11 F11，mac X17）：十种工具之外单独一个，开着时在选区里拖框裁小。
        _cropButton = ShotButton(Glyphs.Crop, T("裁剪"), T("裁剪"), "crop");
        _cropButton.Click += (_, _) => ToggleCrop();
        _singleScreenButtons.Add(_cropButton);
        extras.Children.Add(_cropButton);
        _undoButton = ShotButton(Glyphs.Undo, T("撤销"), T("撤销"), "undo");
        _undoButton.Click += (_, _) => Undo();
        extras.Children.Add(_undoButton);
        _redoButton = ShotButton(Glyphs.Redo, T("重做"), T("重做"), "redo");
        _redoButton.Click += (_, _) => Redo();
        extras.Children.Add(_redoButton);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var actionItems = new List<(string Glyph, string Tip, string Name, string ShotId, Action Run)>();
        if (_session.Mode != ScreenshotMode.Record)
        {
            // 叫法同 mac 全家：拷贝 / 存储 / 另存为… / 识字并拷贝 / 钉到屏幕（REVIEW R97）
            actionItems.Add((Glyphs.Ocr, T("识字并拷贝"), T("识字并拷贝"), "recognize", RecognizeSelection));
            if (Features.IsOn(Feature.Translate))
            {
                actionItems.Add((Glyphs.Translate, T("翻译"), T("截图翻译"), "translate", () => _ = _session.TranslateSelectionAsync()));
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
            button.Click += (_, _) => run();
            // 识字、翻译右边各一颗 ▾（PLAN-v50，mac 0.12.0；在 .PickText.cs）：换这一次和以后的方式；翻译算不算「跨屏不能用」跟着方式走（RefreshModes）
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
                "recognize" when CanPickText => CaretPair(button, ToolbarButton(Glyphs.ChevronDown, T("识字的方式"), T("识字的方式")), ShowRecognizeMenu),
                "translate" => CaretPair(button, ToolbarButton(Glyphs.ChevronDown, T("翻译的方式"), T("翻译的方式")), ShowTranslateMenu),
                _ => button,
            });
            if (item.ShotId is "scroll" or "record")
            {
                _singleScreenButtons.Add(button);
            }
        }

        // 和 mac 一样（EditorToolbar）：保存 + 旁边的 ▾（保存到文件夹 / 另存为…），最右是 ✕ 取消、✓ 复制。
        // 以前只有一个快速保存、复制是两张纸的图标，用户找不到「保存」和「完成」（0.1.0 反馈）。
        if (_session.Mode != ScreenshotMode.Record)
        {
            actions.Children.Add(Separator());
            var save = ShotButton(Glyphs.Save, T("存储"), T("存储"), "save");
            save.Click += (_, _) => _ = _session.SaveSelectionAsync(saveAs: false);
            actions.Children.Add(CaretPair(save, ShotButton(Glyphs.ChevronDown, T("更多存储选项"), T("更多存储选项"), "saveAs"), ShowSaveMenu));
            actions.Children.Add(Separator());
        }

        if (_session.Mode != ScreenshotMode.Record && _session.IsEditingHistory)
        {
            // 从截图历史打开改标注：✕ 左边多一颗「完成」，只存回历史、不出图（PLAN-v29 S8，mac 0.10.1 U7）
            var finish = ToolbarButton(Glyphs.SaveToHistory, T("完成：标注存回截图历史，不出图"), T("完成"));
            finish.Click += (_, _) => _ = _session.SaveToHistoryAsync();
            actions.Children.Add(finish);
        }

        var close = ToolbarButton(Glyphs.Close, _session.Mode == ScreenshotMode.Record ? T("取消录屏（Esc）") : T("取消（Esc）"),
            T("取消截图"));
        close.Click += (_, _) => FinishOrArm();
        actions.Children.Add(close);
        if (_session.Mode != ScreenshotMode.Record)
        {
            var done = AccentCircleButton(
                // ✓ 13 号粗、onAccent（黄、橙、绿强调色上是黑的，mac）
                new FontIcon
                {
                    Glyph = Glyphs.Check, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(OnShotAccent),
                },
                T("拷贝（Enter · 双击选区）"), T("拷贝"));
            done.Click += (_, _) => CopySelection();
            AttachRebind(done, "copy", T("拷贝（Enter · 双击选区）"));
            // ✕ 和拷贝之间 4（mac setCustomSpacing(4, after: cancel)；栈的间距是 2）
            done.Margin = new Thickness(2, 0, 0, 0);
            actions.Children.Add(done);
        }
        else
        {
            var start = AccentCircleButton(
                new Microsoft.UI.Xaml.Shapes.Ellipse
                {
                    Width = 10, Height = 10, Fill = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
                // 倒数照设置（0 / 3 / 5 秒，REVIEW R97：原来写死 3 秒）
                SettingsService.Current.RecordCountdown > 0
                    ? T("开始录制（Enter · 双击选区，倒数 {0} 秒）", SettingsService.Current.RecordCountdown)
                    : T("开始录制（Enter · 双击选区）"),
                T("开始录制"));
            start.Click += (_, _) => _session.BeginRecordingSelection();
            // ✕ 和 ● 隔 4（间距 2 + 2，同 mac 录制条；录制 HUD 的 ✕ ■ 照这个对齐，PLAN-v43）
            start.Margin = new Thickness(2, 0, 0, 0);
            actions.Children.Add(start);
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (_session.Mode == ScreenshotMode.Record)
        {
            // 录屏时不需要标注工具，只留录制条。
            toolLayer.Visibility = Visibility.Collapsed;
            extras.Visibility = Visibility.Collapsed;
            // mac RecordBar：一段胶囊 [GIF] ｜ [四个开关] ｜ [取消][● 开始]
            // 右边 6（胶囊的 4 + 2，同 mac 录制条：右端是圆钮，多留一点）
            var record = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 0, 2, 0) };
            record.Children.Add(BuildRecordBar());
            record.Children.Add(Separator());
            record.Children.Add(actions);
            row.Children.Add(Capsule(record, right: 5.5));
        }
        else
        {
            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            left.Children.Add(BarGrip());
            left.Children.Add(toolLayer);
            left.Children.Add(Separator());
            left.Children.Add(extras);
            row.Children.Add(Capsule(left));
        }

        if (_session.Mode != ScreenshotMode.Record)
        {
            row.Children.Add(Capsule(actions, right: 5.5));
        }

        var toolbar = new Border
        {
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Child = row,
            Visibility = Visibility.Collapsed,
        };
        Canvas.SetZIndex(toolbar, 10);
        if (_session.Mode != ScreenshotMode.Record)
        {
            // 按钮把按下标成 Handled、冒不上来：只有把手、按钮之间、两头会拖（PLAN-v29 S2）
            toolbar.PointerPressed += OnBarPressed;
            toolbar.PointerMoved += OnBarMoved;
            toolbar.PointerReleased += OnBarReleased;
            toolbar.PointerCaptureLost += (_, _) => _barPress = null;
        }

        return toolbar;
    }

    private void ShowSaveMenu(FrameworkElement anchor)
    {
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        // 「存储到「文件夹名」」、键读截图时的键（mac ShotKey.save.label，REVIEW R97：原来写死 Ctrl+S / Ctrl+Shift+S）
        var keys = SettingsService.Current.ScreenshotKeys;
        var folder = Path.GetFileName(ScreenshotOutput.SaveFolder.TrimEnd(Path.DirectorySeparatorChar));
        var quick = new MenuFlyoutItem { Text = T("存储到「{0}」", folder), KeyboardAcceleratorTextOverride = ShotKeys.Current("save", keys)?.Display ?? string.Empty };
        quick.Click += (_, _) => _ = _session.SaveSelectionAsync(saveAs: false);
        menu.Items.Add(quick);
        var saveAs = new MenuFlyoutItem { Text = T("另存为…"), KeyboardAcceleratorTextOverride = ShotKeys.Current("saveAs", keys)?.Display ?? string.Empty };
        saveAs.Click += (_, _) => _ = _session.SaveSelectionAsync(saveAs: true);
        menu.Items.Add(saveAs);
        menu.ShowAt(anchor);
    }

    /// <summary>
    /// 工具栏的一段（mac HUDBar，PLAN-v42 样式对齐）：高 40、圆角 16（panel）、深色 HUD 材质（HudMaterial）、
    /// 外 0.5 black 0.5 + 内 0.5 white 0.14 两圈描边（材质内缩 0.5、圆角 15.5，同心）。按钮 32 高竖着居中，
    /// 左右离外沿 4.5（外圈 0.5 + 内圈 0.5 + 3.5 = mac 材质内缩 0.5 + 栈 4）；右段、录制条右边 6.5（mac edgeInsets.right = 6，块 4 复查 A27）。
    /// </summary>
    private static Border Capsule(UIElement child, double right = 3.5) => new()
    {
        Height = 40,
        CornerRadius = new CornerRadius(16),
        BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
        BorderThickness = new Thickness(0.5),
        Child = new Border
        {
            CornerRadius = new CornerRadius(15.5),
            Padding = new Thickness(3.5, 0, right, 0),
            Background = HudMaterial(),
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
    internal static Brush HudMaterial() => new AcrylicBrush
    {
        TintColor = Color.FromArgb(255, 28, 28, 28),
        TintOpacity = 0.72,
        TintLuminosityOpacity = 0.86,
        FallbackColor = Theme.Shot.HudFill,
    };

    /// <summary>分隔线（mac 1 × 18、white 0.14、两边各 4）。</summary>
    private static Border Separator() => new()
    {
        Width = 1,
        Height = 18,
        Background = new SolidColorBrush(Theme.Shot.HudSeparator),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(4, 0, 4, 0),
    };

    /// <summary>
    /// 样式托盘（mac StyleBar，PLAN-v9-annotate §4）：高 34、圆角 10，内容跟着工具换——有颜色的工具出 8 个色点 ｜ 三档
    /// （细 / 中 / 粗，文字小 / 中 / 大，聚光灯浅 / 中 / 深）｜ 选项分段（空心 / 实心 / 不透明、无底 / 描边 / 底色、模糊 / 像素 / 涂黑）。
    /// 选了工具或选中了标注时锚在那个工具按钮下方 6（栏在选区上方时在栏上方）。
    /// 换工具时位置和宽度 settle 滑过去、色点 / 粗细点选中时 pop 一下（PLAN-v11 C4，mac StyleBar）；减弱动态效果时直接换。
    /// </summary>
    private Border BuildStyleTray()
    {
        var tray = new Border
        {
            Height = 34,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(6, 0, 6, 0),
            Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Child = _trayRow,
            Visibility = Visibility.Collapsed,
        };
        Canvas.SetZIndex(tray, 11);
        return tray;
    }

    private readonly StackPanel _trayRow = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 2,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly List<(Border Ring, Border Dot, int Index)> _trayColors = new();
    private readonly List<(Button Button, Border Ring, Border Dot, int Index)> _trayWeights = new();
    private readonly List<(Button Button, int Index)> _trayOptions = new();
    private AnnotationKind? _trayKind;

    /// <summary>换了工具就重排托盘的内容（mac StyleBar.rebuild）。</summary>
    private void RebuildTray(AnnotationKind kind)
    {
        _trayKind = kind;
        _trayRow.Children.Clear();
        _trayCustom = null;
        _trayColors.Clear();
        _trayWeights.Clear();
        _trayOptions.Clear();
        if (AnnotationKinds.HasColor(kind))
        {
            for (var palette = 0; palette < AnnotationPalette.Argb.Length; palette++)
            {
                var index = palette;
                var title = T("{0}色", T(AnnotationPalette.Titles[index]));
                var (button, ring, dot) = Swatch(14, AnnotationRenderer.ColorOf(index), outlined: true, title);
                button.Click += (_, _) => Restyle(style => style with { Color = index, Custom = null });
                _trayColors.Add((ring, dot, index));
                _trayRow.Children.Add(button);
            }

            AddColorExtras();
            _trayRow.Children.Add(Separator());
        }

        _traySize = null;
        _trayNumberPanel = null;
        if (kind == AnnotationKind.Text)
        {
            // 文字：A− 字号 A+（PLAN-v18 S15）
            AddTextSize();
        }
        else
        {
            var weightTitles = AnnotationKinds.WeightTitles(kind).Select(title => T(title)).ToArray();
            for (var weight = 0; weight < 3; weight++)
            {
                var index = weight;
                var (button, ring, dot) = Swatch(new[] { 4.0, 7, 10 }[index], Theme.Shot.HudText, outlined: false, weightTitles[index]);
                // 点三档清掉拖角改过的序号直径（S19）
                button.Click += (_, _) => Restyle(style => style with { Weight = index, Diameter = null });
                button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Colors.Transparent);
                button.IsEnabledChanged += (_, _) => button.Opacity = button.IsEnabled ? 1 : 0.35;
                _trayWeights.Add((button, ring, dot, index));
                _trayRow.Children.Add(button);
            }
        }

        if (kind == AnnotationKind.Counter)
        {
            AddCounterNumber();
        }

        var options = AnnotationKinds.OptionTitles(kind).Select(title => T(title)).ToArray();
        if (options.Length == 0)
        {
            return;
        }

        _trayRow.Children.Add(Separator());
        var segment = new StackPanel { Orientation = Orientation.Horizontal };
        // 打码把模糊排前面（AnnotationKinds.OptionOrder，下标照旧）
        foreach (var index in AnnotationKinds.OptionOrder(kind))
        {
            var button = new Button
            {
                Content = new TextBlock { Text = options[index], FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium },
                Height = 22,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(8, 0, 8, 0),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                AllowFocusOnInteraction = false,
            };
            AutomationProperties.SetName(button, options[index]);
            button.Click += (_, _) => Restyle(style => style with { Option = index });
            _trayOptions.Add((button, index));
            segment.Children.Add(button);
        }

        _trayRow.Children.Add(new Border
        {
            Background = new SolidColorBrush(Theme.Shot.ChipFill),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = segment,
        });

        // 打码最后一个「自动」（PLAN-v18 S17）：识字找手机号、邮箱、卡号、身份证号盖上
        if (kind == AnnotationKind.Mosaic)
        {
            _trayRow.Children.Add(Separator());
            var auto = new Button
            {
                Content = new TextBlock { Text = T("自动"), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Medium, Foreground = new SolidColorBrush(Theme.Shot.HudText) },
                Height = 22,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(8, 0, 8, 0),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Theme.Shot.ChipFill),
                AllowFocusOnInteraction = false,
            };
            AutomationProperties.SetName(auto, T("自动打码：手机号、邮箱、卡号、身份证号"));
            ToolTipService.SetToolTip(auto, T("自动打码：手机号、邮箱、卡号、身份证号"));
            auto.Click += (_, _) => AutoRedact();
            _trayRow.Children.Add(auto);
        }
    }

    /// <summary>托盘里的色点 / 粗细点：选中时外圈 2 的品牌粉环（离点 2）、整体放大 1.1（mac Swatch）。</summary>
    private static (Button Button, Border Ring, Border Dot) Swatch(double diameter, Color fill, bool outlined, string name)
    {
        var dot = new Border
        {
            Width = diameter,
            Height = diameter,
            CornerRadius = new CornerRadius(diameter / 2),
            Background = new SolidColorBrush(fill),
            // 色点描边 0.5 white 0.35（mac swatchStroke，PLAN-v42）
            BorderBrush = new SolidColorBrush(Theme.Argb(89, 255, 255, 255)),
            BorderThickness = new Thickness(outlined ? 0.5 : 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
        };
        var ring = new Border
        {
            Width = diameter + 8,
            Height = diameter + 8,
            CornerRadius = new CornerRadius(diameter / 2 + 4),
            BorderBrush = new SolidColorBrush(Accent),
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        var grid = new Grid { Width = 26, Height = 26 };
        grid.Children.Add(ring);
        grid.Children.Add(dot);
        var button = new Button
        {
            Content = grid,
            Width = 26,
            Height = 26,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(13),
            // 不抢焦点：打着字时点托盘改样式，输入框接着打（点了就失焦会把字收下）
            AllowFocusOnInteraction = false,
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return (button, ring, dot);
    }

    /// <summary>选中 / 取消一个点；animate 时从没选中变成选中的那个 pop 一下（C4；托盘刚排出来时不 pop）。</summary>
    private static void MarkSwatch(Border ring, Border dot, bool chosen, bool animate)
    {
        var was = ring.Visibility == Visibility.Visible;
        ring.Visibility = chosen ? Visibility.Visible : Visibility.Collapsed;
        if (!chosen)
        {
            dot.RenderTransform = null;
        }
        else if (animate && !was)
        {
            Motion.PopScale(dot, 1.1);
        }
        else if (!was)
        {
            dot.RenderTransform = new ScaleTransform { ScaleX = 1.1, ScaleY = 1.1 };
        }
    }

    /// <summary>托盘跟上：该给谁看（打着的字 → 选中的标注 → 当前工具）、选中状态、位置。</summary>
    private void UpdateStyleTray()
    {
        AnnotationKind? kind = _textEditor is not null ? AnnotationKind.Text : _document.Selected?.Kind ?? _tool;
        if (kind is not { } owner || _toolbar.Visibility != Visibility.Visible || _session.Mode != ScreenshotMode.Capture)
        {
            _styleTray.Visibility = Visibility.Collapsed;
            return;
        }

        // 换工具前托盘露着：记下旧的位置和宽，排好新的以后从那里 settle 过去（C4）
        var wasShown = _styleTray.Visibility == Visibility.Visible;
        var oldLeft = Canvas.GetLeft(_styleTray);
        var oldTop = Canvas.GetTop(_styleTray);
        var oldWidth = _styleTray.ActualWidth;
        var rebuilt = owner != _trayKind;
        if (rebuilt)
        {
            RebuildTray(owner);
        }

        var style = ShownStyle;
        foreach (var (ring, dot, index) in _trayColors)
        {
            MarkSwatch(ring, dot, index == style.Color && style.Custom is null, animate: !rebuilt);
        }

        foreach (var (button, ring, dot, index) in _trayWeights)
        {
            // 拖角改过大小的序号三档都不亮（S19）
            MarkSwatch(ring, dot, index == style.Weight && !(owner == AnnotationKind.Counter && style.Diameter is not null), animate: !rebuilt);
            // 打码涂黑没有强弱：三档灰掉，不藏（托盘不变宽，选项不从鼠标下面跑开；mac 80a58550）
            button.IsEnabled = !AnnotationKinds.BlacksOut(owner, style);
        }

        UpdateTrayExtras(style, owner);

        foreach (var (button, index) in _trayOptions)
        {
            var on = index == style.Option;
            button.Background = new SolidColorBrush(on ? Theme.Shot.SelectedFill : Colors.Transparent);
            if (button.Content is TextBlock text)
            {
                text.Foreground = new SolidColorBrush(on ? Theme.Shot.HudText : Theme.Shot.HudTextMuted);
            }
        }

        _styleTray.Visibility = Visibility.Visible;
        _toolbar.UpdateLayout();
        _styleTray.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var anchor = _toolButtons.FirstOrDefault(entry => entry.Tool == owner).Button;
        var toolbarLeft = Canvas.GetLeft(_toolbar) is var left && double.IsNaN(left) ? 0 : left;
        var toolbarTop = Canvas.GetTop(_toolbar) is var top && double.IsNaN(top) ? 0 : top;
        var center = toolbarLeft + 16;
        if (anchor is not null)
        {
            var at = anchor.TransformToVisual(_toolbar).TransformPoint(new Windows.Foundation.Point(0, 0));
            center = toolbarLeft + at.X + anchor.ActualWidth / 2;
        }

        // 宽按里面那一排量（C4：宽度正在动画时托盘自己的 DesiredSize 是动画里的宽）：左右内边距 6 + 描边
        var size = new Windows.Foundation.Size(_trayRow.DesiredSize.Width + 13, _styleTray.DesiredSize.Height);
        // 托盘在栏外侧（选区下方的栏往下、上方的栏往上）；栏放进了选区、在选区旁边时翻到栏上方；叠不下换另一边（PLAN-v29 S2，同 mac）
        var above = _toolbarSide != ToolbarSide.Below;
        var barHeight = _toolbar.DesiredSize.Height;
        var y = above ? toolbarTop - size.Height - 6 : toolbarTop + barHeight + 6;
        if (y < 0 || y + size.Height > _screen.Height / _scale)
        {
            y = above ? toolbarTop + barHeight + 6 : toolbarTop - size.Height - 6;
        }

        // 栏在选区旁边：托盘夹在那一侧、不伸进选区（SelectionChrome.TrayLane）；否则夹在屏内 10（mac 10，PLAN-v42）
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
        if (rebuilt && wasShown && !double.IsNaN(oldLeft) && !double.IsNaN(oldTop))
        {
            Motion.SlideFrom(_styleTray, oldLeft - x, oldTop - trayTop, MotionCurve.Settle);
            Motion.WidthFrom(_styleTray, oldWidth, size.Width, MotionCurve.Settle);
        }
    }

    /// <summary>工具栏上的图标：Fluent 字形；序号没有合适的，写带圈的 1。</summary>
    internal static string ToolGlyph(AnnotationKind kind) => kind switch
    {
        AnnotationKind.Rectangle => Glyphs.ToolRectangle,
        AnnotationKind.Ellipse => Glyphs.ToolEllipse,
        AnnotationKind.Arrow => Glyphs.ToolArrow,
        AnnotationKind.Line => Glyphs.ToolLine,
        AnnotationKind.Pen => Glyphs.ToolPen,
        AnnotationKind.Highlighter => Glyphs.ToolHighlighter,
        AnnotationKind.Text => Glyphs.ToolText,
        AnnotationKind.Counter => "①",
        AnnotationKind.Mosaic => Glyphs.ToolMosaic,
        _ => Glyphs.ToolSpotlight,
    };

    internal static Button ToolbarButton(string label, string tooltip, string automationName, double width = 32)
    {
        var glyph = label.Length >= 1 && label[0] >= '\uE000' && label[0] <= '\uF8FF';
        var button = new Button
        {
            Content = glyph
                ? new FontIcon
                {
                    Glyph = label,
                    FontSize = 16,
                    Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                }
                : label.Length == 0
                    ? new FontIcon { Glyph = "\uE790", FontSize = 14 }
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
        if (label == ToolGlyph(AnnotationKind.Counter) && button.Content is TextBlock number)
        {
            // ① 是字不是图标：17 号才和旁边 16 号的图标一样大；按行高居中时落在基线附近，比旁边低 4（用户 2026-11-17）。
            // 行框收紧到字形再居中，圈的下沿还比基线低一点，下边距 4 再往上抬 2（屏外截图逐像素量过，和圆、A、网格同一条中线）。
            // 截图和长图标注的工具栏都走这里
            number.FontSize = 17;
            number.TextLineBounds = TextLineBounds.Tight;
            number.Margin = new Thickness(0, 0, 0, 4);
        }

        var hover = new SolidColorBrush(Theme.Argb(26, 255, 255, 255));
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = hover;
        button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Colors.Transparent);
        button.IsEnabledChanged += (_, _) => button.Opacity = button.IsEnabled ? 1 : 0.35;
        ToolTipService.SetToolTip(button, tooltip);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, automationName);
        return button;
    }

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
        AnnotationKind? owner;
        AnnotationStyle changed;
        if (_textEditor is null && !IsDraggingAnnotation && _document.Selected is { } selected &&
            _document.RestyleSelected(change, annotation => AnnotationRenderer.Measured(annotation, _scale)) is { } restyled)
        {
            owner = selected.Kind;
            changed = restyled;
        }
        else
        {
            owner = _textEditor is not null ? AnnotationKind.Text : _tool;
            changed = change(_style);
            if (owner is null)
            {
                return;
            }
        }

        var saved = SettingsService.Current.ScreenshotToolStyles ??= new Dictionary<string, string>();
        AnnotationStyle.Remember(saved, owner.Value, changed);
        SettingsService.Save();
        if (owner == _tool || _textEditor is not null)
        {
            _style = changed;
            ApplyEditorStyle(); // 打着字时改样式立刻变（T7）
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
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
        // 正在图上选字：识字钮染强调色（mac update(picking:)）
        if (_paintedPicking != _pickingText && _recognizeButton?.Content is FontIcon recognize)
        {
            _paintedPicking = _pickingText;
            recognize.Foreground = new SolidColorBrush(_pickingText ? Accent : Theme.Shot.HudLabel);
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
            }
        }

        UpdateToolChip();
        if (_undoButton is not null)
        {
            _undoButton.IsEnabled = _document.CanUndo;
        }

        if (_redoButton is not null)
        {
            _redoButton.IsEnabled = _document.CanRedo;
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

        // 跨屏的选区（PLAN-v30 §4 = PLAN-v24 C3）：别的屏也画落在自己身上那一段（压暗、描边、落在这块屏上的手柄），标注、参考线只在选区那块屏
        var owns = _session.SelectionScreen == _screen;
        var spans = _session.Spans;
        var selection = owns || spans ? _session.LocalTo(_screen) : (RectD?)null;
        var hoverHole = _hover is { } h ? new RectD(h.Left, h.Top, h.Width, h.Height) : (RectD?)null;
        var hole = selection ?? hoverHole;
        if (hole is { } area)
        {
            var top = Math.Max(0, area.Y) / _scale;
            var bottom = Math.Min(_screen.Height, area.Bottom) / _scale;
            var left = Math.Max(0, area.X) / _scale;
            var right = Math.Min(_screen.Width, area.Right) / _scale;
            ds.FillRectangle(0, 0, width, (float)top, Shade);
            ds.FillRectangle(0, (float)bottom, width, height - (float)bottom, Shade);
            ds.FillRectangle(0, (float)top, (float)left, (float)(bottom - top), Shade);
            ds.FillRectangle((float)right, (float)top, width - (float)right, (float)(bottom - top), Shade);
            var outline = new Windows.Foundation.Rect(
                left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
            // 洞、悬停框、选区框同一个圆角（块 4 复查 A9，mac cornerRadius(of:) / selectionRadius）：框的形状就是出图的形状；
            // 跨屏的图不切圆角（PLAN-v30 §4），这里也不压
            var radius = selection is null
                ? _hover is { } hovered ? RadiusFor(HoverWindow(hovered)) : 0
                : spans ? 0 : SelectionRadius;
            if (radius > 0)
            {
                // 截图圆角（PLAN-v26 S4）：四个角外面那一小块也压暗，看到的就是截出来的样子
                using var square = Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateRectangle(ds, outline);
                using var round = Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateRoundedRectangle(ds, outline, radius, radius);
                using var corners = square.CombineWith(round, System.Numerics.Matrix3x2.Identity,
                    Microsoft.Graphics.Canvas.Geometry.CanvasGeometryCombine.Exclude);
                ds.FillGeometry(corners, Shade);
            }

            if (selection is null)
            {
                if (radius > 0)
                {
                    ds.DrawRoundedRectangle(outline, radius, radius, Theme.Shot.Outline, 1.5f);
                }
                else
                {
                    ds.DrawRectangle(outline, Theme.Shot.Outline, 1.5f);
                }
            }
        }
        else
        {
            // 没有洞（还没框、没停在窗口上）时只压 0.18（mac SelectionView：有洞 0.45、没洞 0.18，PLAN-v42 样式对齐）
            ds.FillRectangle(0, 0, width, height, _keepsColors ? Microsoft.UI.Colors.Transparent : Theme.Argb(46, 0, 0, 0));
        }

        if (selection is { } own && owns)
        {
            DrawTranslating(ds, own);
            DrawAnnotations(sender, ds, own, width, height);
            DrawPickedText(ds);
            DrawTextEditor(ds);
            DrawSelection(ds, own);
            DrawGuides(ds, own, width, height);
            DrawAnnotationSelection(ds);
            DrawCrop(ds, own);
        }
        else if (selection is { } part)
        {
            DrawSelection(ds, part);
        }

        // 不拿键盘的屏也要看得见挡下操作的那句（RefuseWipe：别的屏有标注时在这块屏拖框）；
        // 设置里关了「框选时显示操作提示」（PLAN-v26 S1）只关平时那一条，挡下操作的那句照出
        var flashing = _flash is not null && Environment.TickCount64 < _flashUntil;
        if (flashing || (_key && SettingsService.Current.ScreenshotShowsHint))
        {
            DrawHint(ds, width, height);
        }

        // 放大镜、十字准线只在光标所在的屏上（以前光标到了别的屏，它们还卡在这块屏的边上）；拖着时照旧画
        if (_key && (CursorOnScreen || _drag != DragKind.None))
        {
            if (ShowsCrosshair)
            {
                DrawCrosshair(ds, width, height);
            }

            if (SettingsService.Current.ScreenshotLoupe != "off")
            {
                DrawMagnifier(ds, width, height);
            }
        }
    }

    /// <summary>
    /// 画好的标注缓存成一张透明位图（PLAN-v9-annotate §3 末尾）：阴影、聚光灯、马赛克每帧重算太贵，光标一动就整屏重画。
    /// 标注列表（不可变，换了就是新的数组）、选区、画布大小都没变就直接贴；拖着的那条（_draft）画在上面。
    /// 拖着的是聚光灯时整份连它一起现画：洞要和别的聚光灯合成一层压暗，分开画会压暗两遍。
    /// </summary>
    private void DrawAnnotations(CanvasControl sender, CanvasDrawingSession ds, RectD selection, float width, float height)
    {
        var items = _document.Items;
        // 双击重新编辑的那条文字由输入框显示，画面上先不画它（mac syncAnnotations）
        var hidden = _editingText?.Id;
        IReadOnlyList<Annotation> shown = hidden is { } id ? items.Where(item => item.Id != id).ToList() : items;
        if (_draft is { Kind: AnnotationKind.Spotlight } spotlight)
        {
            AnnotationRenderer.Draw(ds, shown.Append(spotlight).ToList(), _screen, _bitmap, new PointD(0, 0), 1 / _scale, 1, selection);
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
            _flash = T("在选区里拖出要留下的部分，松手就裁；Esc 取消");
            _flashUntil = Environment.TickCount64 + 4000;
        }
        else
        {
            _flashUntil = 0;
        }

        if (_cropButton is not null)
        {
            _cropButton.Background = new SolidColorBrush(on
                ? Theme.Argb(64, Theme.BrandPink.R, Theme.BrandPink.G, Theme.BrandPink.B)
                : Colors.Transparent);
        }

        UpdateToolbarChrome();
        _canvas.Invalidate();
    }

    /// <summary>
    /// 退出截图；改过标注时最后一下 Esc / 工具栏 ✕ 先上膛（PLAN-v26 S5，照 mac 0.10.1 E8）：顶上说「再按一次放弃这些标注」，
    /// 2 秒内再按一次才退出。上膛记在会话上（几块屏共用）。从历史打开、一笔没改的一下就关（PLAN-v29 S8，mac U7 isChanged）。
    /// </summary>
    private void FinishOrArm()
    {
        if (IsChanged && !_session.DiscardArmed)
        {
            _session.ArmDiscard();
            Flash(T("再按一次放弃这些标注"), 2000);
            return;
        }

        _session.Finish();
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
    /// 选区的圆角（mac selectionRadius）：单击选中的整扇窗口、选区没再动过、没画标注（同出图换成单独抓窗口的条件，ExportPngAsync）
    /// 按窗口的；拖出来的、改过的按「截图圆角」；录屏直角。
    /// </summary>
    private float SelectionRadius => RadiusFor(_document.Items.Count == 0 ? _session.PickedWindow : IntPtr.Zero);

    /// <summary>悬停的这一块是整扇窗口时它的句柄，元素那一层、桌面是 0。</summary>
    private IntPtr HoverWindow(PixelBounds hover)
    {
        var index = _windows.FindIndex(window => window == hover);
        return index >= 0 ? _windowHandles[index] : IntPtr.Zero;
    }

    private void DrawSelection(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, RectD selection)
    {
        var rect = ToDip(selection);
        // 跨屏的图不切圆角（PLAN-v30 §4），框也画直角
        var radius = _session.Spans ? 0 : SelectionRadius;
        if (radius > 0)
        {
            ds.DrawRoundedRectangle(rect, radius, radius, Accent, 2);
        }
        else
        {
            ds.DrawRectangle(rect, Accent, 2);
        }
        foreach (SelectionHandle handle in Enum.GetValues<SelectionHandle>())
        {
            var point = handle.PointIn(selection);
            var dip = new Windows.Foundation.Point(point.X / _scale, point.Y / _scale);
            ds.FillRectangle(
                new Windows.Foundation.Rect(dip.X - 4, dip.Y - 4, 8, 8), HandleFill);
            ds.DrawRectangle(
                new Windows.Foundation.Rect(dip.X - 4, dip.Y - 4, 8, 8), Accent, 1);
        }
    }

    private void DrawHint(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, float width, float height)
    {
        var flashing = _flash is not null && Environment.TickCount64 < _flashUntil;
        // 键读截图时的键；没有上次区域时不写 D；认元素时写「滚轮 换大小 · Tab 只认窗口」（同 mac hintParts，REVIEW R97）
        var keys = SettingsService.Current.ScreenshotKeys;
        string Key(string id) => ShotKeys.Current(id, keys)?.Display ?? string.Empty;
        // 英文界面（PLAN-v37 D）：一段一段查表再用「 · 」连起来（mac hintParts 同样分段），带键的那几段整段带参数
        var last = SettingsService.Current.ScreenshotLastWidth >= 8 && Key("lastRegion").Length > 0 ? " · " + T("{0} 上次区域", Key("lastRegion")) : string.Empty;
        var layers = !_elementsOn ? string.Empty : _windowsOnly ? " · " + T("Tab 认元素") : " · " + T("滚轮 换大小") + " · " + T("Tab 只认窗口");
        var cancel = " · " + T("Esc 取消");
        string Part(string id, Func<string, string> text) => Key(id) is { Length: > 0 } key ? " · " + text(key) : string.Empty;
        var hint = flashing ? _flash! : _session.Mode switch
        {
            ScreenshotMode.Ocr => T("拖动框选要识别的文字或二维码 · Esc 取消"),
            ScreenshotMode.Translate => T("拖动框选要翻译的区域") + cancel,
            _ when _session.AutoTranslate && !_session.HasSelection =>
                T("拖动框选要翻译的文字") + " · " + (_elementsOn && !_windowsOnly ? T("单击翻这一块") : T("单击翻整扇窗口")) + layers + cancel,
            ScreenshotMode.Record when _session.HasSelection => T("Enter / 双击选区开始录制") + last + cancel,
            ScreenshotMode.Record => T("拖动框选要录的区域") + " · " + (_elementsOn && !_windowsOnly ? T("单击选中") : T("单击窗口录这个窗口")) + layers + last + cancel,
            // 跨屏的选区只能出图（PLAN-v30 §4，X2）
            _ when _session.Spans => T("Enter 拷贝") + Part("save", key => T("{0} 存储", key)) + " · " + T("选区跨了两块屏：标注、长截图、录屏缩回一块屏里才能用") + cancel,
            _ when _session.HasSelection =>
                T("Enter 拷贝") + Part("save", key => T("{0} 存储", key)) + " · " + T("1–0 标注") + Part("scroll", key => T("{0} 长截图", key)) +
                (Features.IsOn(Feature.Recording) ? Part("record", key => T("{0} 录屏", key)) : string.Empty) + cancel,
            _ => T("拖动框选（按住空格平移）") + " · " + (_elementsOn && !_windowsOnly ? T("单击选中") : T("单击窗口截整窗")) + layers + " · " + T("双击直接拷贝") + last + cancel,
        };
        var textWidth = Math.Min(width - 32, 640);
        // 窄屏上按屏宽折行（PLAN-v26 S5，同 mac U3①）：「Esc 取消」那段不被裁掉
        using var layout = new Microsoft.Graphics.Canvas.Text.CanvasTextLayout(ds, hint, _small, textWidth - 20, 400)
        {
            WordWrapping = CanvasWordWrapping.Wrap,
        };
        var textHeight = (float)Math.Max(16, layout.LayoutBounds.Height);
        ds.FillRoundedRectangle(
            new Windows.Foundation.Rect((width - textWidth) / 2, 14, textWidth, textHeight + 10),
            6, 6, Theme.Shot.LabelBackground);
        ds.DrawTextLayout(layout, (width - textWidth) / 2 + 10, 19, Theme.Shot.HudText);
    }

    /// <summary>放大镜信息卡的两种字：色值（等宽 13 半粗）、坐标（等宽 10）。</summary>
    private readonly CanvasTextFormat _loupeHex = new()
    {
        FontFamily = "Consolas", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, WordWrapping = CanvasWordWrapping.NoWrap,
    };

    private readonly CanvasTextFormat _loupeSmall = new() { FontFamily = "Consolas", FontSize = 10, WordWrapping = CanvasWordWrapping.NoWrap };

    private readonly CanvasTextFormat _loupeKey = new()
    {
        FontFamily = "Segoe UI", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        HorizontalAlignment = CanvasHorizontalAlignment.Center, VerticalAlignment = CanvasVerticalAlignment.Center,
    };

    /// <summary>
    /// 放大镜（REVIEW G6，mac SelectionView.setUpMagnifier / updateMagnifier，规格 mac-whisker capture）：15 × 15 像素、每格 9 DIP（135），
    /// 圆角 10、2 DIP 白环 + 阴影，0.5 的像素网格，中间一行一列粉色条带（保持原色时只描边），中心格按亮度描黑或白；
    /// 截图、录屏下面隔 6 贴一张 40 高的信息卡（色块 + HEX + 坐标 + 取色的键），截图翻译和识字不出那张卡。放在光标右下，靠边翻到另一侧。
    /// </summary>
    private void DrawMagnifier(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, float width, float height)
    {
        const int pixels = 15;
        const int radius = pixels / 2;
        const float cell = 9;
        const float side = pixels * cell;
        const float corner = 10;
        const float infoHeight = 40;
        // 设置里选了「只显示放大镜」（PLAN-v26 S1）也不出色值卡
        var info = _session.Mode is not (ScreenshotMode.Ocr or ScreenshotMode.Translate) && SettingsService.Current.ScreenshotLoupe == "full";
        var total = side + (info ? 6 + infoHeight : 0);
        var cursorX = (float)(_cursor.X / _scale);
        var cursorY = (float)(_cursor.Y / _scale);
        var x = cursorX + 20 + side > width ? cursorX - 20 - side : cursorX + 20;
        var y = cursorY + 20 + total > height ? cursorY - 20 - total : cursorY + 20;
        // 对齐到屏幕像素：落在半像素上网格和字会糊
        x = (float)(Math.Round(x * _scale) / _scale);
        y = (float)(Math.Round(y * _scale) / _scale);

        var loupe = new Windows.Foundation.Rect(x, y, side, side);
        // 阴影（mac 0.45 黑、半径 6、往下 2）：Win2D 不起效果链，叠三层半透明圆角矩形近似
        for (var spread = 3; spread >= 1; spread--)
        {
            ds.FillRoundedRectangle(
                new Windows.Foundation.Rect(x - spread, y - spread + 2, side + spread * 2, side + spread * 2),
                corner + spread, corner + spread, Theme.Argb((byte)(30 + (3 - spread) * 15), 0, 0, 0));
        }

        using (var clip = Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateRoundedRectangle(ds, loupe, corner, corner))
        using (ds.CreateLayer(1, clip))
        {
            ds.FillRectangle(loupe, Colors.Black);
            for (var row = -radius; row <= radius; row++)
            {
                for (var column = -radius; column <= radius; column++)
                {
                    var pixelX = (int)_cursor.X + column;
                    var pixelY = (int)_cursor.Y + row;
                    if (pixelX < 0 || pixelY < 0 || pixelX >= _screen.Width || pixelY >= _screen.Height)
                    {
                        continue;
                    }

                    var index = (pixelY * _screen.Width + pixelX) * 4;
                    ds.FillRectangle(
                        x + (column + radius) * cell, y + (row + radius) * cell, cell, cell,
                        Theme.Argb(255, _screen.Bgra[index + 2], _screen.Bgra[index + 1], _screen.Bgra[index]));
                }
            }

            var grid = Theme.Argb(36, 0, 0, 0);
            for (var line = 1; line < pixels; line++)
            {
                ds.DrawLine(x + line * cell, y, x + line * cell, y + side, grid, 0.5f);
                ds.DrawLine(x, y + line * cell, x + side, y + line * cell, grid, 0.5f);
            }

            var middle = radius * cell;
            var row1 = new Windows.Foundation.Rect(x, y + middle, side, cell);
            var column1 = new Windows.Foundation.Rect(x + middle, y, cell, side);
            if (_keepsColors)
            {
                // 保持原色时十字带只描边：填上粉色，正中那个要取的像素也被染了
                ds.DrawRectangle(row1, Accent, 1);
                ds.DrawRectangle(column1, Accent, 1);
            }
            else
            {
                var band = Theme.Argb(46, Accent.R, Accent.G, Accent.B);
                ds.FillRectangle(row1, band);
                ds.FillRectangle(column1, band);
            }

            var center = _screen.ColorAt((int)_cursor.X, (int)_cursor.Y);
            var luminance = 0.299 * center.R + 0.587 * center.G + 0.114 * center.B;
            ds.DrawRectangle(new Windows.Foundation.Rect(x + middle, y + middle, cell, cell), luminance > 153 ? Colors.Black : Colors.White, 1);
        }

        ds.DrawRoundedRectangle(new Windows.Foundation.Rect(x + 1, y + 1, side - 2, side - 2), corner - 1, corner - 1, Colors.White, 2);
        if (!info)
        {
            return;
        }

        var card = new Windows.Foundation.Rect(x, y + side + 6, side, infoHeight);
        ds.FillRoundedRectangle(new Windows.Foundation.Rect(card.X, card.Y + 2, card.Width, card.Height), corner, corner, Theme.Argb(70, 0, 0, 0));
        ds.FillRoundedRectangle(card, corner, corner, Theme.Shot.HudBackground);
        ds.DrawRoundedRectangle(card, corner, corner, Theme.Shot.HudStroke, 1);
        var color = _screen.ColorAt((int)_cursor.X, (int)_cursor.Y);
        var swatch = new Windows.Foundation.Rect(card.X + 10, card.Y + 12, 16, 16);
        ds.FillRoundedRectangle(swatch, 4, 4, Theme.Argb(255, color.R, color.G, color.B));
        ds.DrawRoundedRectangle(swatch, 4, 4, Theme.Argb(64, 255, 255, 255), 0.5f);
        ds.DrawText(_screen.HexAt((int)_cursor.X, (int)_cursor.Y), (float)card.X + 34, (float)card.Y + 4, Theme.Shot.HudText, _loupeHex);
        ds.DrawText($"{(int)(_screen.Bounds.Left + _cursor.X)}, {(int)(_screen.Bounds.Top + _cursor.Y)}",
            (float)card.X + 34, (float)card.Y + 22, Theme.Shot.HudTextMuted, _loupeSmall);
        // 取色的键（截图时的键里改得了，默认 C）
        var key = ShotKeys.Current("pickColor", SettingsService.Current.ScreenshotKeys)?.Display ?? "C";
        var keyWidth = Math.Max(20f, key.Length * 7f + 8);
        var keyRect = new Windows.Foundation.Rect(card.X + side - 10 - keyWidth, card.Y + 11, keyWidth, 18);
        ds.FillRoundedRectangle(keyRect, 4, 4, Theme.Argb(40, 255, 255, 255));
        ds.DrawText(key, keyRect, Theme.Shot.HudText, _loupeKey);
    }
    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        ForgetInterruptedTranslation();
        // 打着字点了输入框外面：这一下只把字收下，不做别的（mac mouseDown；以前会接着开一个新输入框或开始画）
        if (_textEditor is not null)
        {
            CommitText();
            e.Handled = true;
            return;
        }

        // 输着宽高点了别处：按输入的提交（mac：点别处提交），这一下照常处理
        EndSizeEditing(commit: true);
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

        // 按下时谁优先（mac mouseDown）：选中标注的手柄 → 选区的边 / 角 → 标注本体 → 工具作画 → 平移选区 → 选区外。
        var handle = annotates ? AnnotationHandleAt(point) : null;
        if (handle is { } bend && bend.Handle == AnnotationHandle.Bend && doubleClick && bend.Annotation.Id == pressedBend)
        {
            // 双击弯曲手柄：拉直（记一步撤销，本来就直的不记）。第一下也得按在它上面（E6）
            var straight = bend.Annotation.Straightened;
            _document.Commit(_document.Items.Select(item => item.Id == straight.Id ? straight : item));
            _canvas.ReleasePointerCaptures();
            UpdateToolbarChrome();
            _canvas.Invalidate();
            e.Handled = true;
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
            _dragOffset = segment ? new VectorD(grip.Point.X - point.X, grip.Point.Y - point.Y) : VectorD.Zero;
            _dragHandle = grip.Handle;
            _dragOriginal = grip.Annotation;
            _dragBefore = _document.Items;
            _drag = DragKind.ResizeAnnotation;
            e.Handled = true;
            return;
        }

        if (own && RegionMath.HandleAt(point, area, 8 * _scale, 8 * _scale) is { } edge)
        {
            _drag = DragKind.Resize;
            _handle = edge;
            _original = area;
            e.Handled = true;
            return;
        }

        var inside = own && area.Contains(point);
        if (annotates && inside)
        {
            var hit = HitAnnotation(point);
            if (doubleClick && hit is { Kind: AnnotationKind.Text } text)
            {
                // 双击文字：重新编辑（E12）
                _canvas.ReleasePointerCaptures();
                _ = ShowTextAsync(point, text);
                e.Handled = true;
                return;
            }

            // 点中已画好的标注 → 选中、拖动，选着工具时也是（D1，不再有单独的「选择」工具）。撤销在松手时按按下前的样子记（B1）。
            // Alt：先复制一份（序号换下一个号）放在最上面，拖的是副本（E8）
            if (hit is not null)
            {
                var before = _document.Items;
                var target = hit;
                _copyOf = null;
                if (IsDown(Windows.System.VirtualKey.Menu))
                {
                    target = Duplicate(hit, 0);
                    _document.AppendLive(target);
                    _copyOf = hit.Id;
                }

                BeginMoveAnnotation(target, point, before);
                e.Handled = true;
                return;
            }

            if (_tool is { } tool)
            {
                _document.SelectedId = null;
                switch (tool)
                {
                    case AnnotationKind.Text:
                        _ = ShowTextAsync(point);
                        break;
                    case AnnotationKind.Counter:
                    {
                        // 单击放一个序号（编号 = 现有最大 + 1）并选中；按着拖就是挪它，松手一共记一步撤销
                        var before = _document.Items;
                        var counter = new Annotation
                        {
                            Kind = AnnotationKind.Counter, From = point, Number = Annotation.NextCounter(before), Style = _style,
                        };
                        _document.AppendLive(counter);
                        BeginMoveAnnotation(counter, point, before);
                        break;
                    }
                    default:
                        // 拖出来的那条先放在 _draft，松手够大才收进 _document（记一步撤销）
                        _annotationStart = point;
                        _draft = Annotation.Drawn(tool, point, point, false, _style);
                        _drag = DragKind.Annotate;
                        UpdateToolbarChrome();
                        _canvas.Invalidate();
                        break;
                }

                e.Handled = true;
                return;
            }
        }

        // U11：没选工具时双击选区里的空白 = 拷贝（录屏是开始录制）
        if (inside && doubleClick && _tool is null && _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record)
        {
            _canvas.ReleasePointerCaptures();
            e.Handled = true;
            if (_session.Mode == ScreenshotMode.Record)
            {
                _session.BeginRecordingSelection();
            }
            else
            {
                _ = _session.CopySelectionAsync();
            }

            return;
        }

        if (inside)
        {
            _document.SelectedId = null;
            _drag = DragKind.Move;
            _original = area;
            UpdateToolbarChrome();
            _canvas.Invalidate();
            e.Handled = true;
            return;
        }

        // B3：已经有选区（这块屏或别的屏）时，在选区外按下先记着，拖开 3 DIP 才算重新框；单击什么都不做
        // （以前按一下就清掉了全部标注和选区）。
        if (_session.HasSelection)
        {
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
    /// 右键：截图翻译 / 识字、还没有选区时退出；有选区时回到待选重新框，但画了标注（含正在输入的字，不管在哪块屏）
    /// 就不清，只提示（B3，mac rightMouseDown）。
    /// </summary>
    private void OnRightClick()
    {
        // 选字时选区里的右键出「拷贝 / 全选 / 退出选字」，不回到待选
        if (ShowPickedTextMenu(_cursor))
        {
            return;
        }

        if (!_session.HasSelection || _session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            _session.Finish();
            return;
        }

        CancelTranslation();

        if (HasAnnotations || _session.HasAnnotations(besides: this))
        {
            RefuseWipe(T("有标注时右键不清空"));
            return;
        }

        ResetAnnotations();
        _session.ClearSelection();
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e) => e.Handled = PointerMoved();

    /// <summary>指针挪了一下（PointerMoved 和自检共用）；返回 true = 拖着，事件算处理了。</summary>
    private bool PointerMoved()
    {
        ReadCursor();
        if (_drag == DragKind.None)
        {
            UpdateHover();
            UpdateCursor();
            _canvas.Invalidate();
            return false;
        }

        UpdateDrag();
        UpdateCursor();
        return true;
    }

    private void PollCursor()
    {
        var previousCursor = _cursor;
        var previousHover = _hover;
        ReadCursor();
        // 多屏：鼠标挪到这块屏，这块屏拿键盘（提示、放大镜、Esc / D / 数字键跟过来，mac mouseMoved 里 makeKey）。
        // 别的屏有选区、哪块屏正拖着时不换：单击不抢走那边的选区，拖开了才算在这块屏开始（拖开后选区在这块屏，下一轮就换过来）
        if (!_key && _session.Screens.Count > 1 && CursorOnScreen && !_session.IsDragging &&
            (!_session.HasSelection || _session.SelectionScreen == _screen))
        {
            _session.GiveKeyboard(this);
        }

        var crosshair = ShowsCrosshair;
        var crosshairChanged = crosshair != _crosshair;
        _crosshair = crosshair;
        if (_flash is not null && Environment.TickCount64 >= _flashUntil)
        {
            _flash = null;
            _canvas.Invalidate();
        }

        // 松手、按键换了状态（选中、换工具）光标也要跟上；形状没变时什么都不做
        UpdateCursor();

        if (_drag == DragKind.None)
        {
            UpdateHover();
            if (!Nullable.Equals(previousHover, _hover))
            {
                // 悬停的窗口换了：尺寸胶囊跟着写它的大小（REVIEW G6）
                UpdateSizeCapsule();
            }

            // 鼠标、悬停目标都没变就不重画：不动鼠标也按 50 帧 / 秒整屏重画是白烧 CPU（第二版 §2 第 6 条）。
            // 光标在别的屏上挪也不重画这块屏：放大镜、十字准线只画在光标所在、拿着键盘的那块屏上，这块屏画出来一模一样
            // （以前几块屏每块都跟着光标 50 帧 / 秒整屏重画，屏越多越卡，issue #80）。
            if (Nullable.Equals(previousHover, _hover) && !crosshairChanged &&
                (previousCursor == _cursor || (!DrawsCursorAt(previousCursor) && !DrawsCursorAt(_cursor))))
            {
                return;
            }
        }
        else
        {
            UpdateDrag();
        }

        _canvas.Invalidate();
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
            var delta = e.GetCurrentPoint(_canvas).Properties.MouseWheelDelta;
            if (delta != 0)
            {
                _elementLayer = ElementLayers.Step(_elementLayer, Math.Sign(delta), layers.Count);
                _layerPinned = _elementLayer > 0;
                ShowLayer(layers, current.Window);
                _canvas.Invalidate();
            }

            return;
        }

        if (_document.Selected is { } selected && !IsDraggingAnnotation && _textEditor is null && selected.Contains(_cursor, _scale))
        {
            var delta = e.GetCurrentPoint(_canvas).Properties.MouseWheelDelta;
            if (delta != 0)
            {
                StepStyle(Math.Sign(delta));
            }
        }
    }

    /// <summary>自检（PLAN-v20 E1）：当成指针停在这里（这块屏的像素），不挪真的光标。</summary>
    private PointD? _probeCursor;

    /// <summary>自检（REVIEW G6）：当成键盘在这块屏上、光标停在 point，画出放大镜和信息卡；null 换回去。</summary>
    internal void ProbeMagnifier(PointD? point)
    {
        _key = point is not null;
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
            _layerPinned = _elementLayer > 0;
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
        if (_drag == DragKind.Pending)
        {
            if (Math.Sqrt(Math.Pow(point.X - _pressed.X, 2) + Math.Pow(point.Y - _pressed.Y, 2)) < 3 * _scale)
            {
                return;
            }

            // 别的屏上画了标注：不在这块屏重新框（框出来那边的就没了），只提示（mac refuseWipe）
            if (_session.HasAnnotations(besides: this))
            {
                _drag = DragKind.None;
                _canvas.ReleasePointerCaptures();
                RefuseWipe(T("有标注时不能换屏重新框选"));
                return;
            }

            // 这块屏上重新框：标注存的是整屏坐标，换个选区照样在；太小作废时退回原来的选区
            _restore = _session.SelectionScreen == _screen ? _session.Selection : null;
            _document.SelectedId = null;
            _drag = DragKind.Draw;
            // 选区外拖开重新框：拖开的工具栏回到贴着选区（PLAN-v29 S2，mac isAdjusting = false）
            _toolbarOrigin = null;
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
            else if (Annotation.Drawn(draft.Kind, _annotationStart, point, IsDown(Windows.System.VirtualKey.Shift),
                         draft.Style, fromCenter: IsDown(Windows.System.VirtualKey.Menu)) is { } shaped)
            {
                // B7：Shift = 正方形 / 正圆 / 45° 线；拖动中按下、松开都立刻重算（PollCursor 20 ms 一次）
                _draft = shaped with { Id = draft.Id };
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

        _lastDrag = point;
        // 尺寸胶囊锁了比例就按它，否则 Shift 正方形
        var ratio = _session.LockedRatio ?? (shift ? 1 : (double?)null);
        var rect = _drag switch
        {
            DragKind.Draw => RegionMath.Drawn(
                _anchor, snapped, bounds, ratio, fromCenter),
            DragKind.Resize => RegionMath.Resized(
                _original, _handle, snapped, bounds, ratio, fromCenter),
            _ => RegionMath.Moved(_original, point.X - _pressed.X, point.Y - _pressed.Y, bounds),
        };
        _session.SetSelection(_screen, rect);
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_drag == DragKind.None)
        {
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
            // 单击选区外：什么都不做，免得误点丢掉选区和标注（mac mouseUp .pending）
            _drag = DragKind.None;
            _canvas.ReleasePointerCaptures();
            e.Handled = true;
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

        var wasDraw = _drag == DragKind.Draw;
        var restore = _restore;
        _restore = null;
        ReadCursor();
        var moved = Math.Abs(_cursor.X - _pressed.X) + Math.Abs(_cursor.Y - _pressed.Y);
        _canvas.ReleasePointerCaptures();
        _drag = DragKind.None;
        // 松手：工具栏从选区那条边长回来、尺寸胶囊能点了（下面改了选区的话 SetSelection 也会排一次）
        DispatcherQueue.TryEnqueue(Invalidate);
        // 跨屏拖完、选区归了别的屏（PLAN-v30 §4，X5）：键盘交给那块屏（工具栏在它上面，钉图、存储这些键对着它）
        if (_session.SelectionScreen is { } owner && owner != _screen && _session.HasSelection)
        {
            _session.KeyboardToOwner();
        }
        if (wasDraw && moved < 3 && restore is null && _hover is { } hover)
        {
            ResetAnnotations();
            // 悬停的就是整扇窗口（不是元素那一层）：记下句柄，出图时能单独抓它（PLAN-v26 S3）
            var whole = _windows.FindIndex(window => window == hover);
            var rect = new RectD(hover.Left, hover.Top, hover.Width, hover.Height);
            if (whole >= 0 && _windowHandles[whole] != IntPtr.Zero)
            {
                _session.SetWindowSelection(_screen, rect, _windowHandles[whole]);
            }
            else
            {
                _session.SetSelection(_screen, rect);
            }
        }
        else if (wasDraw &&
                 (!_session.HasSelection ||
                  _session.Selection.Width < RegionMath.MinimumSide * _scale ||
                  _session.Selection.Height < RegionMath.MinimumSide * _scale))
        {
            // 太小算误触：调整时退回原来的选区（想拖边差了几点不该把选区弄丢），否则回到待选
            if (restore is { } previous)
            {
                _session.SetSelection(_screen, previous);
                // 误拖打断了正在翻的那次、又退回翻的那个选区：截图翻译时接着翻（PLAN-v42 R220，mac E6 评审）
                ResumeInterruptedTranslation(previous);
            }
            else
            {
                _session.ClearSelection();
            }

            e.Handled = true;
            return;
        }

        if (_session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            _session.ConfirmQuick();
        }
        else if (wasDraw && _session.AutoTranslate && _session.Mode == ScreenshotMode.Capture)
        {
            // 截图翻译开着「把译文直接盖回截图上」：框完自动翻，省掉再点一下工具栏（mac autoTranslates）
            TranslateInPlace();
        }

        e.Handled = true;
    }

    /// <summary>
    /// 录制条的开关（mac RecordBar，顺序同 mac）：[GIF] ｜ 系统声音、麦克风、显示点按、显示按键。图标钮 32 × 32：开 = 品牌粉，
    /// 关 = 白色且换成关着的图形（声音 / 麦克风带斜杠、点按是普通鼠标、按键是线框键盘、GIF 是空心框），不只靠颜色分开；悬停提示和读屏
    /// 名字带当前状态，点了播报新状态。记在设置里，开录那一刻才读。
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
        FrameworkElement Toggle(string name, Func<bool> read, Action<bool> write, Func<bool, UIElement> mark, Func<string> detail, bool needsSound = false,
            Func<string?>? onState = null)
        {
            var button = new Button
            {
                Width = 32,
                Height = 32,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                AllowFocusOnInteraction = false,
            };
            // 禁用时别换成系统那块灰底
            button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Colors.Transparent);
            button.Resources["ButtonBorderBrushDisabled"] = new SolidColorBrush(Colors.Transparent);
            // GIF 开着时声音那两颗真的禁用（同 mac），提示挂在外面这一层上：禁用的钮自己不出悬停提示（PLAN-v43 C9）
            var host = new Border { Background = new SolidColorBrush(Colors.Transparent), Child = button };
            bool Muted() => needsSound && settings.RecordGif;
            string State() => Muted() ? T("GIF 没有声音") : read() ? onState?.Invoke() ?? T("{0}：开", name) : T("{0}：关", name);
            void Apply()
            {
                button.Content = mark(read());
                button.IsEnabled = !Muted();
                button.Opacity = Muted() ? 0.35 : 1;
                var more = Muted() || !read() ? string.Empty : detail();
                var tip = more.Length == 0 ? State() : State() + "\n" + more;
                ToolTipService.SetToolTip(button, tip);
                if (Muted())
                {
                    ToolTipService.SetToolTip(host, tip);
                }
                else
                {
                    host.ClearValue(ToolTipService.ToolTipProperty);
                }
                AutomationProperties.SetName(button, State());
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

                Announce(State());
            };
            applies.Add(Apply);
            Apply();
            return host;
        }

        UIElement Icon(bool on, string onGlyph, string offGlyph) => new FontIcon
        {
            Glyph = on ? onGlyph : offGlyph,
            FontSize = 16,
            Foreground = new SolidColorBrush(on ? Accent : Theme.Shot.HudTextMuted),
        };

        // 提示的话照 mac RecordBar.describe：开 / 关一行；只有 GIF、麦克风（蓝牙）、显示按键开着时有第二行
        bar.Children.Add(Toggle(
            T("录成 GIF"), () => settings.RecordGif, value => settings.RecordGif = value,
            GifBadge, () => T("不带声音，最长 1 分钟")));
        bar.Children.Add(Separator());
        bar.Children.Add(Toggle(
            T("系统声音"), () => settings.RecordSystemSound, value => settings.RecordSystemSound = value,
            on => Icon(on, Glyphs.Volume, Glyphs.VolumeOff), () => string.Empty, needsSound: true));
        bar.Children.Add(Toggle(
            T("麦克风"), () => settings.RecordMicrophone, value => settings.RecordMicrophone = value,
            on => Icon(on, Glyphs.Microphone, Glyphs.MicrophoneOff),
            () => input is { Bluetooth: true } ? T("蓝牙耳机麦克风会变成通话音质") : string.Empty, needsSound: true,
            onState: () => input is { } device ? T("麦克风：开（{0}）", device.Name) : null));
        bar.Children.Add(Toggle(
            T("显示点按"), () => settings.RecordClicks, value => settings.RecordClicks = value,
            on => Icon(on, Glyphs.TouchPointer, Glyphs.Mouse), () => string.Empty));
        bar.Children.Add(Toggle(
            T("显示按键"), () => settings.RecordKeys, value => settings.RecordKeys = value,
            on => Icon(on, Glyphs.Keyboard, Glyphs.KeyboardOutline),
            () => settings.RecordKeysShortcutsOnly ? T("只显示快捷键，打字不进画面") : T("按下的键会录进画面，要输密码先关掉")));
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
    /// 录制条现在在屏幕上的哪（物理像素）：录制 HUD 接在它原来的位置、右边线对齐（PLAN-v43，mac RecordingHUD 用录制条的摆法）；
    /// 不是录屏、录制条没露着是 null。
    /// </summary>
    internal PixelBounds? RecordBarBounds()
    {
        if (_session.Mode != ScreenshotMode.Record || _toolbar.Visibility != Visibility.Visible || _toolbar.ActualWidth <= 0)
        {
            return null;
        }

        var left = _screen.Bounds.Left + (int)Math.Round(Canvas.GetLeft(_toolbar) * _scale);
        var top = _screen.Bounds.Top + (int)Math.Round(Canvas.GetTop(_toolbar) * _scale);
        return new PixelBounds(left, top,
            left + (int)Math.Round(_toolbar.ActualWidth * _scale), top + (int)Math.Round(_toolbar.ActualHeight * _scale));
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
        BorderBrush = new SolidColorBrush(Theme.Shot.HudTextMuted),
        Background = new SolidColorBrush(on ? Accent : Colors.Transparent),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock
        {
            Text = "GIF",
            FontSize = 9,
            FontWeight = Microsoft.UI.Text.FontWeights.Black,
            Foreground = new SolidColorBrush(on ? Theme.Shot.HudBackground : Theme.Shot.HudTextMuted),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextLineBounds = TextLineBounds.Tight,
        },
    };

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = IsDown(Windows.System.VirtualKey.Control);
        var shift = IsDown(Windows.System.VirtualKey.Shift);
        var alt = IsDown(Windows.System.VirtualKey.Menu);
        // 工具栏右键「改…的快捷键」之后等新的键（PLAN-v18 S3）
        if (_rebinding is not null)
        {
            e.Handled = true;
            RebindKey(e.Key, control, alt, shift);
            return;
        }

        // 在图上选字：Ctrl+C / Ctrl+A 归字，方向键、Delete 这些不做事
        if (PickTextKey(e.Key, control, alt, shift))
        {
            e.Handled = true;
            return;
        }

        // 截图时的键（PLAN-v18 S3，设置 › 快捷键「截图时」能改）：十种工具、出图、长截图、录屏、裁剪、撤销重做、上次区域、取色
        var modifiers = (control ? HotKeyModifiers.Control : 0) | (alt ? HotKeyModifiers.Alt : 0) | (shift ? HotKeyModifiers.Shift : 0);
        if (!ShotKeys.IsReserved(new ShotKeyBinding((uint)e.Key, modifiers)) &&
            ShotKeys.Matching((uint)e.Key, modifiers, SettingsService.Current.ScreenshotKeys) is { } shot)
        {
            e.Handled = RunShotKey(shot.Id, shot.Up);
            return;
        }

        switch (e.Key)
        {
            // PLAN-v9 S4：Ctrl + 方向键把那条边往外推、Alt + 方向键往里收（Shift 10 DIP；mac ⌘ / ⌥）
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
                _windowsOnly = !_windowsOnly;
                Flash(_windowsOnly ? T("只认窗口（再按 Tab 认元素）") : T("认窗口里的元素"), 1500);
                UpdateHover();
                _canvas.Invalidate();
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
                // 照 mac：取色 → 选中的字 / 选字 → 列着放不下的段的译文卡片 → 打字中的文字 → 选中的标注 → 选中的工具 → 退出截图（免得一下把画好的标注全丢了）。
                // 有选区、没选工具时按一下就退出，不先清选区（0.1.0 用户反馈：以前要按两下）。只有一条译文窄栏时不拦 Esc。
                e.Handled = true;
                if (CancelPicking() || EscapePickingText())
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
                    _session.BeginRecordingSelection();
                }
                else
                {
                    CopySelection();
                }

                break;
            case Windows.System.VirtualKey.W when control:
                e.Handled = true;
                _session.Finish();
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
        if (!_session.HasSelection || _session.SelectionScreen is not { } screen)
        {
            return;
        }

        var selection = _session.Selection;
        var png = await ExportPngAsync();
        if (png is null)
        {
            return;
        }

        var global = new PixelBounds(
            screen.Bounds.Left + (int)Math.Round(selection.X),
            screen.Bounds.Top + (int)Math.Round(selection.Y),
            screen.Bounds.Left + (int)Math.Round(selection.Right),
            screen.Bounds.Top + (int)Math.Round(selection.Bottom));
        var margin = _exportedShadowMargin;
        _session.RecordHistory(screen, selection, png, pinned: true);
        _session.Finish();
        ShotFeedback.PlayShutter();
        PinHost.Show(png, global, margin);
    }

    /// <summary>
    /// 鼠标下面的窗口（挖洞用）。在窗口之间移动时洞直接跳过去，不滑（0.1.0 用户定：不学 mac S5）。
    /// 开着悬停识别元素时（PLAN-v20 E1）：那扇窗口的元素读好了，就是指针下面最小的那层元素；滚轮换过层的，那层还包着指针就留着。
    /// </summary>
    private void UpdateHover()
    {
        var index = _windows.FindIndex(window => window.Contains((int)_cursor.X, (int)_cursor.Y));
        _hover = index >= 0 ? _windows[index] : null;
        _layers = null;
        if (_hover is { Width: > 0, Height: > 0 } && _session.HasSelection)
        {
            _hover = null;
            return;
        }

        if (_hover is not { } window || !_elementsOn || _windowsOnly || _windowHandles[index] == IntPtr.Zero ||
            ElementFinder.Elements(_windowHandles[index], static () => { }) is not { } elements)
        {
            return;
        }

        var left = _screen.Bounds.Left;
        var top = _screen.Bounds.Top;
        var layers = ElementLayers.At((int)_cursor.X, (int)_cursor.Y, (window.Left, window.Top, window.Right, window.Bottom), scale: _scale, elements:
            elements.Select(element => (element.Left - left, element.Top - top, element.Right - left, element.Bottom - top)));
        var kept = _layerPinned && _layerChosen is { } chosen && chosen.Window == _windowHandles[index]
            ? layers.FindIndex(layer => layer == (chosen.Rect.Left, chosen.Rect.Top, chosen.Rect.Right, chosen.Rect.Bottom))
            : -1;
        _layerPinned = kept >= 0;
        _elementLayer = kept >= 0 ? kept : 0;
        ShowLayer(layers, _windowHandles[index]);
        if (!_layerHinted && layers.Count > 1)
        {
            _layerHinted = true;
            Flash(T("滚轮：大一层 / 小一层 · Tab：只认窗口"), 2500);
        }
    }

    /// <summary>悬停框换成第 _elementLayer 层。</summary>
    private void ShowLayer(List<(int Left, int Top, int Right, int Bottom)> layers, IntPtr window)
    {
        _layers = layers;
        var rect = layers[Math.Clamp(_elementLayer, 0, layers.Count - 1)];
        _hover = new PixelBounds(rect.Left, rect.Top, rect.Right, rect.Bottom);
        _layerChosen = (window, _hover.Value);
    }

    /// <summary>这一下拖动吸上的竖边 / 横边（物理像素；画参考线用，REVIEW G7）。</summary>
    private (double? X, double? Y) _snapEdges;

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
    /// 选区跨没跨屏变了（选区那块屏的工具栏）：跨屏时十种工具、裁剪、长截图、录屏（开着盖回截图时还有翻译）变淡，悬停说为什么（X2）；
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

        RefuseWipe(ScreenshotSession.SpanRefusal);
        Announce(ScreenshotSession.SpanRefusal);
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
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        // 收起遮罩的每条路都停掉就地翻译（还在排队的那几段别再往服务发请求）
        CancelTranslation();
        _cloaked = true;
        var value = 1;
        DwmSetWindowAttribute(_hwnd, 13 /* DWMWA_CLOAK */, &value, sizeof(int));
        Close();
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
            var fallback = DispatcherQueue.CreateTimer();
            fallback.Interval = TimeSpan.FromMilliseconds(300);
            fallback.IsRepeating = false;
            fallback.Tick += (_, _) =>
            {
                CompositionTarget.Rendering -= OnRenderingWhileCloaked;
                SetCloaked(false);
            };
            fallback.Start();
        }
    }

    private unsafe void DisableRoundCorners()
    {
        var preference = 1; // DWMWCP_DONOTROUND
        DwmSetWindowAttribute(_hwnd, 33, &preference, sizeof(int));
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

    /// <summary>光标跟上（mac refreshCursor，E15）：顺序同按下的优先级；状态没变不换。</summary>
    private void UpdateCursor()
    {
        var shape = CursorShape();
        if (shape == _cursorShape)
        {
            return;
        }

        _cursorShape = shape;
        _cursorHost.SetCursor(InputSystemCursor.Create(shape));
    }

    private InputSystemCursorShape CursorShape()
    {
        switch (_drag)
        {
            case DragKind.Move or DragKind.MoveAnnotation:
                return InputSystemCursorShape.SizeAll;
            case DragKind.ResizeAnnotation:
                return HandleCursor(_dragHandle);
            case DragKind.Resize:
                return EdgeCursor(_handle);
            case DragKind.PickText:
                return InputSystemCursorShape.IBeam;
            case DragKind.Draw or DragKind.Pending or DragKind.Annotate:
                return _tool == AnnotationKind.Text ? InputSystemCursorShape.IBeam : InputSystemCursorShape.Cross;
        }

        // 跨屏时别的屏上那一段也能拖边、挪（PLAN-v30 §4）
        if ((_session.SelectionScreen != _screen && !_session.Spans) || !_session.HasSelection || _textEditor is not null)
        {
            return _textEditor is not null ? InputSystemCursorShape.Arrow : InputSystemCursorShape.Cross;
        }

        if (_pickingText)
        {
            return OverPickedText ? InputSystemCursorShape.IBeam : InputSystemCursorShape.Arrow;
        }

        var point = _cursor;
        if (_session.Mode == ScreenshotMode.Capture && _session.SelectionScreen == _screen && AnnotationHandleAt(point) is { } grip)
        {
            return HandleCursor(grip.Handle);
        }

        var area = _session.LocalTo(_screen);
        if (RegionMath.HandleAt(point, area, 8 * _scale, 8 * _scale) is { } edge)
        {
            return EdgeCursor(edge);
        }

        var inside = area.Contains(point);
        if (_session.SelectionScreen != _screen || _session.Spans)
        {
            return inside ? InputSystemCursorShape.SizeAll : InputSystemCursorShape.Cross;
        }

        if (inside && _session.Mode == ScreenshotMode.Capture && HitAnnotation(point) is not null)
        {
            return InputSystemCursorShape.SizeAll;
        }

        if (inside && _session.Mode == ScreenshotMode.Capture && _tool is { } tool)
        {
            return tool == AnnotationKind.Text ? InputSystemCursorShape.IBeam : InputSystemCursorShape.Cross;
        }

        return inside ? InputSystemCursorShape.SizeAll : InputSystemCursorShape.Cross;
    }

    /// <summary>标注手柄：矩形类的角是斜向缩放、边中点是横 / 竖缩放，线类两端和弯曲手柄是手指（往哪儿拖都行）。</summary>
    internal static InputSystemCursorShape HandleCursor(AnnotationHandle handle) => handle switch
    {
        AnnotationHandle.TopLeft or AnnotationHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        AnnotationHandle.TopRight or AnnotationHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        AnnotationHandle.Top or AnnotationHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
        AnnotationHandle.Left or AnnotationHandle.Right => InputSystemCursorShape.SizeWestEast,
        _ => InputSystemCursorShape.Hand,
    };

    private static InputSystemCursorShape EdgeCursor(SelectionHandle handle) => handle switch
    {
        SelectionHandle.TopLeft or SelectionHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        SelectionHandle.TopRight or SelectionHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        SelectionHandle.Top or SelectionHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
        _ => InputSystemCursorShape.SizeWestEast,
    };

    private static bool IsDown(Windows.System.VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private enum DragKind
    {
        None,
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

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);

    [LibraryImport("user32.dll")]
    private static partial uint GetDoubleClickTime();
}

/// <summary>只为了能设光标的面板：UIElement.ProtectedCursor 是 protected，CanvasControl 又是 sealed。</summary>
internal sealed partial class CursorHost : Grid
{
    public void SetCursor(InputCursor cursor) => ProtectedCursor = cursor;
}
