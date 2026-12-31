// 对照原图改字窗口的左半边（PLAN-v64，mac Screenshot/TextProofView.swift 的 ProofImage / FittingScrollView / ProofPicture）：
// 图进来时按宽放好（小图不放大），拉窗口时跟着；Ctrl + 滚轮、双指捏合放大，放大以后就不再跟着窗口变；最大 4 倍、最小就是正好放下。
// 光标所在的那几行标出来（强调色 0.18 的底 + 1.5 的边），不在眼前就滚过去；点图上一行，交给右边选中对着的字。
using KittyTools.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed class TextProofPicture
{
    private const double MaxZoom = 4;

    /// <summary>图最宽按这么多 DIP 摆：缩放的下限（正好放下）不低于 260 / 2400，ScrollViewer 的倍数不能小于 0.1。</summary>
    private const double WidestLayout = 2400;

    private readonly ScrollViewer _scroll;
    private readonly Canvas _marks = new() { IsHitTestVisible = false };
    private readonly Image _image;

    /// <summary>一个像素摆成多少 DIP。</summary>
    private readonly double _unit;
    private double _fit;

    /// <summary>用户自己缩放过（Ctrl + 滚轮、捏合）：没有就一直跟着窗口。只比倍数不行——系统还没照上一次的 ChangeView 改完、又变宽一次，会当成放大过。</summary>
    private bool _zoomed;
    private IReadOnlyList<RectD> _highlighted = Array.Empty<RectD>();

    /// <summary>pick：在图上点了这里（图的像素）。</summary>
    public TextProofPicture(ImageSource source, int width, int height, double scale, Action<double, double> pick)
    {
        _unit = Math.Min(1 / Math.Max(1, scale), WidestLayout / width);
        // ponytail: 缩到一半以下时 XAML 是双线性缩小，小字会有点毛；要更干净就换 Win2D 画（同长图标注），那时缩放得自己管
        _image = new Image { Source = source, Stretch = Stretch.Fill };
        var page = new Grid
        {
            Width = width * _unit,
            Height = height * _unit,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            // 透明的底也要能点
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        page.Children.Add(_image);
        page.Children.Add(_marks);
        AutomationProperties.SetName(_image, T("原图"));
        void Pick(Windows.Foundation.Point point) => pick(point.X / _unit, point.Y / _unit);
        page.PointerPressed += (_, args) =>
        {
            var point = args.GetCurrentPoint(page);
            if (args.Pointer.PointerDeviceType != PointerDeviceType.Touch && point.Properties.IsLeftButtonPressed)
            {
                // 不往上交：滚动区拿到会抢走焦点
                args.Handled = true;
                Pick(point.Position);
            }
        };
        // 手指按下多半是要拖、要捏，点一下才算
        page.Tapped += (_, args) =>
        {
            if (args.PointerDeviceType == PointerDeviceType.Touch)
            {
                Pick(args.GetPosition(page));
            }
        };
        _scroll = new ScrollViewer
        {
            Content = page,
            IsTabStop = false,
            ZoomMode = ZoomMode.Enabled,
            MaxZoomFactor = (float)MaxZoom,
            HorizontalScrollMode = ScrollMode.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _scroll.SizeChanged += (_, _) => Fit(width * _unit);
        _scroll.AddHandler(
            UIElement.PointerWheelChangedEvent,
            new PointerEventHandler((_, args) => _zoomed |= args.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control)),
            handledEventsToo: true);
        _scroll.DirectManipulationStarted += (_, _) => _zoomed = true;
    }

    public FrameworkElement View => _scroll;

    /// <summary>按宽放下；放大过的不跟着窗口变，只换下限。</summary>
    private void Fit(double pageWidth)
    {
        var next = Math.Min(1, _scroll.ActualWidth / pageWidth);
        if (next <= 0 || Math.Abs(next - _fit) < 0.0001)
        {
            return;
        }

        var follows = !_zoomed || _scroll.ZoomFactor <= _fit * 1.001;
        _fit = next;
        _scroll.MinZoomFactor = (float)next;
        if (!follows)
        {
            return;
        }

        _zoomed = false;
        if (!_scroll.ChangeView(null, null, (float)next, disableAnimation: true))
        {
            // 图还没排好，系统不理（交回 false）：下一拍再来一次
            _ = _scroll.DispatcherQueue.TryEnqueue(() => _scroll.ChangeView(null, null, (float)_fit, disableAnimation: true));
        }
    }

    /// <summary>标出这几行（图的像素）；换了才重画，不在眼前就滚过去（mac scrollToVisible：当场到位，只挪够露出来的那么多）。</summary>
    public void Highlight(IReadOnlyList<RectD> boxes)
    {
        if (boxes.SequenceEqual(_highlighted))
        {
            return;
        }

        _highlighted = boxes;
        _marks.Children.Clear();
        if (boxes.Count == 0)
        {
            return;
        }

        var accent = Theme.AccentColor;
        var (left, top, right, bottom) = (double.MaxValue, double.MaxValue, 0.0, 0.0);
        foreach (var box in boxes)
        {
            // 横着外扩 4、竖着 2；边画在框线正中，所以外面那圈再让半个边宽
            var place = new RectD(box.X * _unit - 4, box.Y * _unit - 2, box.Width * _unit + 8, box.Height * _unit + 4);
            var mark = new Border
            {
                Width = place.Width + 1.5,
                Height = place.Height + 1.5,
                CornerRadius = new CornerRadius(4.75),
                BorderThickness = new Thickness(1.5),
                BorderBrush = new SolidColorBrush(accent),
                Background = new SolidColorBrush(accent) { Opacity = 0.18 },
            };
            Canvas.SetLeft(mark, place.X - 0.75);
            Canvas.SetTop(mark, place.Y - 0.75);
            _marks.Children.Add(mark);
            (left, top) = (Math.Min(left, place.X), Math.Min(top, place.Y));
            (right, bottom) = (Math.Max(right, place.Right), Math.Max(bottom, place.Bottom));
        }

        var zoom = _scroll.ZoomFactor;
        var x = TextProofLayout.Reveal(_scroll.HorizontalOffset, _scroll.ViewportWidth, left * zoom, right * zoom);
        var y = TextProofLayout.Reveal(_scroll.VerticalOffset, _scroll.ViewportHeight, top * zoom, bottom * zoom);
        if (_scroll.ViewportHeight > 0 && (x != _scroll.HorizontalOffset || y != _scroll.VerticalOffset))
        {
            _scroll.ChangeView(x, y, null, disableAnimation: true);
        }
    }

    /// <summary>关窗时放掉图。</summary>
    public void Release() => _image.Source = null;
}
