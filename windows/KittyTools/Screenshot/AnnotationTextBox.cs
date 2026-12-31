// 在图上打字的输入框（PLAN-v9-annotate T6–T8，mac beginEditing / layoutEditor）：截图遮罩和长图标注窗口共用（PLAN-v50 从遮罩里抽出来）。
// 没有底和边的 TextBox，字体、字号、颜色和收下后一样；阴影 / 外描边 / 色块和焦点环由窗口的画布垫在它下面（Draw），改样式立刻变。
// Enter 换行，Esc、Ctrl+Enter、点到外面、换工具、出图都收下（D6）；收下以后往哪放归开它的窗口。
// 坐标：字的位置是图的像素，框摆在 host 里（1 个像素 = unit DIP），字号按 scale（1 DIP 几个像素）× unit 放大——遮罩里正好是 1，
// 长图缩小着看就跟着小。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed class AnnotationTextBox
{
    /// <summary>
    /// 该收下了（Esc、Ctrl+Enter、失焦），Ctrl+= / Ctrl+- 换一档字号，画布要重画，指针在字上滚滚轮（遮罩里换字号；没给就让它滚外面的图），
    /// 在字上按右键（遮罩里和在图上按一样；长图标注没有右键，没给就什么都不做）。
    /// </summary>
    internal sealed record Actions(
        Action Done, Action<int> Step, Action Changed, Action<PointerRoutedEventArgs>? Wheel = null, Action? RightClick = null);

    /// <summary>
    /// 输入框实际的行距（DIP），按屏上的字号和那块屏的缩放记住：TextBox 的行距取整到整像素，垫的那层照它排
    /// （AnnotationRenderer.DrawTextBacking）。
    /// </summary>
    private static readonly Dictionary<(double Size, double Raster), double> Pitches = new();

    private readonly Canvas _host;
    private readonly TextBox _box;
    private readonly Actions _actions;
    private readonly PointD _origin;
    private readonly double _scale;

    /// <summary>字色（底色样式是压在色块上的黑 / 白字）。同一个画刷，换样式时只改颜色：模板的状态里引用的也是它。</summary>
    private readonly SolidColorBrush _ink = new(Colors.White);

    private AnnotationStyle _style;
    private double _unit;

    /// <summary>打着的字现在的样子（框按现在的字量），画布照它垫阴影 / 描边 / 色块。</summary>
    private Annotation _live;
    private double? _pitch;

    /// <summary>输入法正在组字（这时 Esc 归输入法）。</summary>
    private bool _composing;

    /// <summary>收下了：拿掉的输入框失焦是之后才到的，不能再收一次。</summary>
    private bool _closed;

    /// <summary>origin：字的左上角（图的像素）；existing：双击重新编辑的那条，照它的原文打开。</summary>
    public AnnotationTextBox(
        Canvas host, PointD origin, Annotation? existing, AnnotationStyle style, double scale, double unit, Actions actions)
    {
        _host = host;
        _origin = origin;
        Existing = existing;
        _style = style;
        _scale = scale;
        _unit = unit;
        _actions = actions;
        _live = existing ?? new Annotation { Kind = AnnotationKind.Text };
        var accent = Theme.Shot.Accent;
        _box = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            Foreground = _ink,
            FontFamily = new FontFamily(AnnotationRenderer.TextFontFamily),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            // 全选时选中底是品牌粉 0.4（截图家族不用系统强调色）
            SelectionHighlightColor = new SolidColorBrush(Theme.Argb(102, accent.R, accent.G, accent.B)),
            // 右键、选完字都不出系统那条浅色的菜单（mac EditorField 的 menu 是 nil）：它一出来就把键盘拿走，正打着的字当场被收下
            ContextFlyout = null,
            SelectionFlyout = null,
        };
        // TextBox 的模板在悬停 / 有焦点时换自己的底、边和字色：都换成透明 / 这段字的颜色（要在模板套上之前放进 Resources）
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var key in new[]
                 {
                     "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                     "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                 })
        {
            _box.Resources[key] = clear;
        }

        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
        {
            _box.Resources[key] = _ink;
        }

        _box.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(0);
        // 原文在 AcceptsReturn 之后再放：单行时赋的 Text 会在第一个换行处截断
        _box.Text = existing?.Text ?? string.Empty;
        ScrollViewer.SetHorizontalScrollBarVisibility(_box, ScrollBarVisibility.Hidden);
        ScrollViewer.SetVerticalScrollBarVisibility(_box, ScrollBarVisibility.Hidden);
        _box.PreviewKeyDown += (_, e) => e.Handled = Takes(e.Key);
        if (actions.Wheel is { } wheel)
        {
            // 输入框里的滚动框会先把滚轮标成处理过
            _box.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
            {
                e.Handled = true;
                wheel(e);
            }), handledEventsToo: true);
        }

        if (actions.RightClick is { } rightClick)
        {
            // 右键输入框自己会先标成处理过
            _box.AddHandler(UIElement.RightTappedEvent, new RightTappedEventHandler((_, e) =>
            {
                e.Handled = true;
                rightClick();
            }), handledEventsToo: true);
        }

        _box.TextChanged += (_, _) => Layout();
        _box.Loaded += (_, _) => Layout(); // 套上模板、排好之后才量得到输入框的行距
        _box.TextCompositionStarted += (_, _) => _composing = true;
        _box.TextCompositionChanged += (_, _) => Layout();
        _box.TextCompositionEnded += (_, _) =>
        {
            _composing = false;
            Layout();
        };
        _box.LostFocus += (_, _) =>
        {
            if (!_closed)
            {
                _actions.Done();
            }
        };
        Apply(style);
    }

    /// <summary>双击重新编辑的那条（编辑时画面上先不画它）；新写的是 null。</summary>
    public Annotation? Existing { get; }

    /// <summary>TextBox 的换行是 \r：存和量都按 \n。</summary>
    public string Text
    {
        get => _box.Text.Replace("\r\n", "\n").Replace('\r', '\n');
        set => _box.Text = value;
    }

    /// <summary>打着的字现在的样式（Apply 换）。</summary>
    public AnnotationStyle Style => _style;

    /// <summary>1 个像素现在是几 DIP（长图换了缩放时跟上）。</summary>
    public double Unit
    {
        get => _unit;
        set
        {
            _unit = value;
            Apply(_style);
        }
    }

    /// <summary>占着的地方（host 里的 DIP，含留边）。</summary>
    public RectD Frame
    {
        get
        {
            var (padX, padY) = Pads;
            return new RectD(
                _live.Rect.X * _unit - padX, _live.Rect.Y * _unit - padY,
                _live.Rect.Width * _unit + padX * 2, _live.Rect.Height * _unit + padY * 2);
        }
    }

    /// <summary>底色时是色块的留边（6 / 2），其余留 3 给阴影和外描边。</summary>
    private (double X, double Y) Pads
        => _style.Option == 2 ? (Annotation.PlatePaddingX * Zoom, Annotation.PlatePaddingY * Zoom) : (3 * Zoom, 3 * Zoom);

    private double Zoom => _scale * _unit;

    /// <summary>摆上、拿键盘。selectAll：全选（双击重新编辑），不然光标在最后。</summary>
    public void Open(bool selectAll)
    {
        _host.Children.Add(_box);
        _box.Focus(FocusState.Programmatic);
        if (selectAll)
        {
            _box.SelectAll();
        }
        else
        {
            _box.Select(_box.Text.Length, 0);
        }
    }

    /// <summary>字体、字号、颜色跟上，再重排。</summary>
    public void Apply(AnnotationStyle style)
    {
        _style = style;
        _box.FontSize = Math.Max(1, style.FontSize * Zoom);
        _ink.Color = AnnotationRenderer.FromArgb(style.Option == 2 ? style.InkArgb : style.PaintArgb);
        _box.Opacity = AnnotationRenderer.TypingAlpha(style);
        Layout();
    }

    /// <summary>收下的样子：照 mac 原样（多行、行首空格都留着），框按 DirectWrite 自己的行距量。</summary>
    public Annotation Finished()
        => AnnotationRenderer.Measured(_live with { Rect = new RectD(_origin.X, _origin.Y, 0, 0), Text = Text, Style = _style }, _scale);

    public void Close()
    {
        _closed = true;
        _host.Children.Remove(_box);
    }

    /// <summary>
    /// 垫在输入框下面的那层（AnnotationRenderer.DrawTextBacking）和焦点环（Whisker §3：1 DIP 粉 0.55 + 粉 0.18 的 4 外发光，
    /// 圆角同色块：底色 6，否则 3）。环贴着文字框外一圈（和收下后的选中框不是一回事）。
    /// </summary>
    public void Draw(CanvasDrawingSession ds)
    {
        AnnotationRenderer.DrawTextBacking(ds, _live, new PointD(0, 0), _unit, Zoom, _pitch / Zoom);
        var frame = Frame;
        var ring = new Windows.Foundation.Rect(
            Math.Round(frame.X) + 0.5, Math.Round(frame.Y) + 0.5,
            Math.Max(0, Math.Round(frame.Width) - 1), Math.Max(0, Math.Round(frame.Height) - 1));
        var radius = (float)((_style.Option == 2 ? 6 : 3) * Zoom);
        var accent = Theme.Shot.Accent;
        using (var list = new CanvasCommandList(ds))
        {
            using (var inner = list.CreateDrawingSession())
            {
                inner.DrawRoundedRectangle(ring, radius, radius, accent, 1);
            }

            using var glow = new ShadowEffect
            {
                Source = list,
                BlurAmount = 2,
                ShadowColor = Theme.Argb(46, accent.R, accent.G, accent.B),
            };
            ds.DrawImage(glow);
        }

        ds.DrawRoundedRectangle(ring, radius, radius, Theme.Argb(140, accent.R, accent.G, accent.B), 1);
    }

    private bool Takes(VirtualKey key)
    {
        var control = SelectionOverlayWindow.IsDown(VirtualKey.Control);
        // 组字时 Esc 先给输入法取消组字（T11）；Enter 换行（AcceptsReturn），Ctrl+Enter 收下
        if ((key == VirtualKey.Escape && !_composing) || (key == VirtualKey.Enter && control))
        {
            _actions.Done();
            return true;
        }

        // 打字时 Ctrl+= / Ctrl+-（主键盘和小键盘）换字号（S15）
        if (control && !_composing && key is (VirtualKey)187 or VirtualKey.Add or (VirtualKey)189 or VirtualKey.Subtract)
        {
            _actions.Step(key is (VirtualKey)187 or VirtualKey.Add ? 1 : -1);
            return true;
        }

        return false;
    }

    /// <summary>
    /// 输入框比文字框大一圈、字的位置不变（左上角不动，往右往下长，mac layoutEditor）。另外右边、下边多留一个字号的余量，
    /// 输入框自己排出来的比量的宽一点也不会滚动。
    /// </summary>
    private void Layout()
    {
        _pitch = Pitch();
        _live = AnnotationRenderer.Measured(
            _live with { Rect = new RectD(_origin.X, _origin.Y, 0, 0), Text = Text, Style = _style }, _scale, _pitch / Zoom);
        var (padX, padY) = Pads;
        var frame = Frame;
        _box.Padding = new Thickness(padX, padY, padX, padY);
        Canvas.SetLeft(_box, frame.X);
        Canvas.SetTop(_box, frame.Y);
        _box.Width = frame.Width + _box.FontSize;
        _box.Height = frame.Height + _box.FontSize * 1.5;
        _actions.Changed();
    }

    /// <summary>输入框第二行比第一行低多少（有第二行时量一次，记住）；还没量到时 null，按 DirectWrite 自己的行距。</summary>
    private double? Pitch()
    {
        var size = _box.FontSize;
        var key = (size, _box.XamlRoot?.RasterizationScale ?? 0);
        var lineBreak = _box.Text.IndexOf('\r');
        if (lineBreak >= 0 && lineBreak + 1 < _box.Text.Length)
        {
            try
            {
                var pitch = _box.GetRectFromCharacterIndex(lineBreak + 1, false).Y - _box.GetRectFromCharacterIndex(0, false).Y;
                if (pitch > size && pitch < size * 2)
                {
                    Pitches[key] = pitch;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or COMException)
            {
                // 还没排好（刚放进去、模板还没套上）：等 Loaded 再量
            }
        }

        return Pitches.TryGetValue(key, out var known) ? known : null;
    }
}
