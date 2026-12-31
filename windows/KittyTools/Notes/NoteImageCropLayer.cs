// 便签正文里图片的裁切层（mac Notes/NoteImageCrop.swift 的 NoteImageCropView）：右键图片「裁切…」→ 正文框那一格上原地盖这一层（不另开窗口、
// 不弹对话框；那叠、浮动便签、全部便签窗口、墙的编辑卡是同一个正文框，一处做完四处都有）：整张图按这块地方放下、框外压暗，四角四边的把手
// （整条边都能拖）+ 框里按住拖 = 挪；底下一排：比例（自由 / 原比例 / 1:1 / 4:3 / 3:4 / 16:9 / 9:16）、取消、完成。Enter 完成、Esc 取消、
// 方向键挪（Shift 一次 10）。它拿着键盘；键盘去了别处（点了标题框、Ctrl+T / Ctrl+F）就当取消、收起；滚轮吞掉，后面的正文不跟着滚。
// 几何在 Core 的 NoteImageCrop + RegionMath（转正之后的像素，左上角原点）。这一层只交一个结果，换图、撤销、认目标在 NoteEditor.Images。
// ponytail: 键盘只能挪框、选比例，不能拉大小（同 mac）。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Core.Notes;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed class NoteImageCropLayer
{
    /// <summary>图四周留多少、底下那一排多高、把手多大、边上多宽算拖得到（mac 同名的几个数）。</summary>
    private const double Margin = 14;
    private const double BarHeight = 40;
    private const double HandleSide = 8;
    private const double GrabTolerance = 8;

    private readonly CursorHost _view = new() { IsTabStop = true, UseSystemFocusVisuals = false, RequestedTheme = ElementTheme.Dark };
    private readonly Canvas _canvas = new();
    private readonly Image _picture = new() { Stretch = Stretch.Fill };
    private readonly Rectangle[] _dims;
    private readonly Rectangle[] _thirds;
    private readonly Rectangle _border;
    private readonly Dictionary<SelectionHandle, Rectangle> _knobs = new();
    private readonly ComboBox _ratios = new() { FontSize = 12, MinHeight = 0, Height = 28, Padding = new Thickness(10, 2, 0, 3), VerticalAlignment = VerticalAlignment.Center };
    private readonly int _width;
    private readonly int _height;
    private readonly TaskCompletionSource<(int X, int Y, int Width, int Height)?> _result 
        = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private RectD _crop;
    private double? _ratio;

    /// <summary>按下时：拖哪个把手（null = 挪整个框）、那时的框、按下的点（像素）。</summary>
    private (SelectionHandle? Handle, RectD Start, PointD Down)? _drag;

    /// <summary>width / height：转正之后的像素宽高。</summary>
    public NoteImageCropLayer(byte[] bytes, int width, int height)
    {
        (_width, _height) = (width, height);
        _crop = new RectD(0, 0, width, height);
        // 不透明：后面的正文一点都不透出来
        _view.Background = new SolidColorBrush(Color.FromArgb(255, 26, 26, 26));
        AutomationProperties.SetName(_view, T("裁切图片"));
        _view.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _view.RowDefinitions.Add(new RowDefinition { Height = new GridLength(BarHeight) });
        _view.Children.Add(_canvas);
        _ = LoadAsync(bytes);
        _canvas.Children.Add(_picture);

        // 框外压暗、三分线细白、框（强调色 2，贴着框外）、八个把手（强调色小方块、白边）
        var shade = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0));
        _dims = Enumerable.Range(0, 4).Select(_ => Add(new Rectangle { Fill = shade })).ToArray();
        var thin = new SolidColorBrush(Color.FromArgb(89, 255, 255, 255));
        _thirds = Enumerable.Range(0, 4).Select(_ => Add(new Rectangle { Fill = thin })).ToArray();
        var accent = new SolidColorBrush(Theme.AccentColor);
        _border = Add(new Rectangle { Stroke = accent, StrokeThickness = 2 });
        foreach (var handle in Enum.GetValues<SelectionHandle>())
        {
            _knobs[handle] = Add(new Rectangle
            {
                Width = HandleSide,
                Height = HandleSide,
                RadiusX = 2,
                RadiusY = 2,
                Fill = accent,
                Stroke = new SolidColorBrush(Colors.White),
                StrokeThickness = 1,
            });
        }

        BuildBar();
        _view.SizeChanged += (_, _) => Arrange();
        _view.PointerPressed += OnPressed;
        _view.PointerMoved += OnMoved;
        _view.PointerReleased += (_, e) =>
        {
            _drag = null;
            _view.ReleasePointerCapture(e.Pointer);
            ShowCursor(PixelAt(e));
        };
        _view.PointerCaptureLost += (_, _) => _drag = null;
        _view.PointerWheelChanged += (_, e) => e.Handled = true;
        _view.KeyDown += OnKeyDown;
        _view.LostFocus += (_, _) => _view.DispatcherQueue.TryEnqueue(CancelIfLeft);
    }

    public FrameworkElement View => _view;

    /// <summary>要留下的那一块（像素）；取消、没裁（框还是整张）是 null。</summary>
    public Task<(int X, int Y, int Width, int Height)?> Result => _result.Task;

    /// <summary>键盘在不在这一层里（它自己或它的控件；比例的下拉开着也算）。</summary>
    public bool HoldsKeyboard
    {
        get
        {
            if (_ratios.IsDropDownOpen || _view.XamlRoot is not { } root)
            {
                return _ratios.IsDropDownOpen;
            }

            for (var current = FocusManager.GetFocusedElement(root) as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
            {
                if (ReferenceEquals(current, _view))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public void Focus() => _view.Focus(FocusState.Programmatic);

    /// <summary>当取消：换了一条、便签收起了。</summary>
    public void Cancel() => _result.TrySetResult(null);

    private void Done() => _result.TrySetResult(NoteImageCrop.PixelRect(_crop, _width, _height));

    private async Task LoadAsync(byte[] bytes)
    {
        var bitmap = new BitmapImage();
        _picture.Source = bitmap;
        try
        {
            using var stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
            await bitmap.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Warn($"notes.crop-image-failed {ex.GetType().Name}");
        }
    }

    private Rectangle Add(Rectangle element)
    {
        element.IsHitTestVisible = false;
        _canvas.Children.Add(element);
        return element;
    }

    private void BuildBar()
    {
        var choices = NoteImageCrop.Ratios(_width, _height);
        foreach (var (title, _) in choices)
        {
            _ratios.Items.Add(title);
        }

        _ratios.SelectedIndex = 0;
        AutomationProperties.SetName(_ratios, T("比例"));
        _ratios.SelectionChanged += (_, _) =>
        {
            if (_ratios.SelectedIndex is var index and >= 0)
            {
                // 换成这个比例下最大的框；自由不动框
                _ratio = choices[index].Value;
                _crop = _ratio is { } ratio ? NoteImageCrop.Fitted(ratio, _crop, Whole) : _crop;
                Arrange();
            }
        };
        // 选完键盘还给裁切层（mac ratioChosen）；下拉关着时方向键换档也留在它上面
        _ratios.DropDownClosed += (_, _) => Focus();
        var cancel = new Button { Content = T("取消"), FontSize = 12, MinHeight = 0, Height = 28, Padding = new Thickness(12, 2, 12, 3), VerticalAlignment = VerticalAlignment.Center };
        cancel.Click += (_, _) => Cancel();
        var done = new Button { Content = T("完成"), FontSize = 12, MinHeight = 0, Height = 28, Padding = new Thickness(12, 2, 12, 3), VerticalAlignment = VerticalAlignment.Center };
        done.Style = Theme.Style("AccentButtonStyle");
        done.Click += (_, _) => Done();
        var bar = new Grid { Padding = new Thickness(Margin, 0, Margin, 0), ColumnSpacing = 8 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(cancel, 2);
        Grid.SetColumn(done, 3);
        bar.Children.Add(_ratios);
        bar.Children.Add(cancel);
        bar.Children.Add(done);
        Grid.SetRow(bar, 1);
        _view.Children.Add(bar);
    }

    // ---- 几何（这一层的坐标 ↔ 像素）----

    private RectD Whole => new(0, 0, _width, _height);

    /// <summary>整张图在这一层里的那一块：四周留白、底下让出那一排，按比例放下、居中。</summary>
    private RectD PictureRect
    {
        get
        {
            var (width, height) = (Math.Max(_view.ActualWidth - Margin * 2, 1), Math.Max(_view.ActualHeight - BarHeight - Margin, 1));
            var scale = Math.Min(width / _width, height / _height);
            return new RectD(Margin + (width - _width * scale) / 2, Margin + (height - _height * scale) / 2, _width * scale, _height * scale);
        }
    }

    private double Scale => PictureRect.Width / _width;

    private PointD PixelAt(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_canvas).Position;
        var picture = PictureRect;
        return new PointD((point.X - picture.X) / Scale, (point.Y - picture.Y) / Scale);
    }

    /// <summary>这一点（像素）上是哪个把手：边上的带在框很小时收窄，中间还能拖着挪。</summary>
    private SelectionHandle? HandleAt(PointD point)
    {
        var tolerance = GrabTolerance / Scale;
        return RegionMath.HandleAt(point, _crop, tolerance, Math.Min(tolerance, Math.Min(_crop.Width, _crop.Height) / 3));
    }

    private void Arrange()
    {
        var picture = PictureRect;
        var scale = Scale;
        var crop = new RectD(picture.X + _crop.X * scale, picture.Y + _crop.Y * scale, _crop.Width * scale, _crop.Height * scale);
        Place(_picture, picture);
        Place(_dims[0], new RectD(picture.X, picture.Y, picture.Width, crop.Y - picture.Y));
        Place(_dims[1], new RectD(picture.X, crop.Bottom, picture.Width, picture.Bottom - crop.Bottom));
        Place(_dims[2], new RectD(picture.X, crop.Y, crop.X - picture.X, crop.Height));
        Place(_dims[3], new RectD(crop.Right, crop.Y, picture.Right - crop.Right, crop.Height));
        for (var step = 0; step < 2; step++)
        {
            Place(_thirds[step], new RectD(crop.X + crop.Width * (step + 1) / 3 - 0.25, crop.Y, 0.5, crop.Height));
            Place(_thirds[step + 2], new RectD(crop.X, crop.Y + crop.Height * (step + 1) / 3 - 0.25, crop.Width, 0.5));
        }

        Place(_border, new RectD(crop.X - 2, crop.Y - 2, crop.Width + 4, crop.Height + 4));
        foreach (var (handle, knob) in _knobs)
        {
            var center = handle.PointIn(crop);
            Canvas.SetLeft(knob, center.X - HandleSide / 2);
            Canvas.SetTop(knob, center.Y - HandleSide / 2);
        }

        var size = NoteImageCrop.PixelRect(_crop, _width, _height) is { } rect ? (rect.Width, rect.Height) : (_width, _height);
        AutomationProperties.SetItemStatus(_view, T("{0} × {1} 像素", size.Item1, size.Item2));
    }

    private static void Place(FrameworkElement element, RectD rect)
    {
        Canvas.SetLeft(element, rect.X);
        Canvas.SetTop(element, rect.Y);
        element.Width = Math.Max(rect.Width, 0);
        element.Height = Math.Max(rect.Height, 0);
    }

    // ---- 鼠标、键盘 ----

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = PixelAt(e);
        Focus();
        e.Handled = true;
        if (!e.GetCurrentPoint(_canvas).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (HandleAt(point) is { } handle)
        {
            _drag = (handle, _crop, point);
        }
        else if (_crop.Contains(point))
        {
            _drag = (null, _crop, point);
        }
        else
        {
            return;
        }

        _view.CapturePointer(e.Pointer);
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = PixelAt(e);
        if (_drag is not { } drag)
        {
            ShowCursor(point);
            return;
        }

        if (drag.Handle is { } handle)
        {
            // 按下的地方离边差一点：边跟着鼠标走同样多，不往鼠标底下跳
            var edge = handle.PointIn(drag.Start);
            var target = new PointD(point.X + edge.X - drag.Down.X, point.Y + edge.Y - drag.Down.Y);
            _crop = NoteImageCrop.Resized(drag.Start, _crop, handle, target, Whole, _ratio);
        }
        else
        {
            _crop = RegionMath.Moved(drag.Start, point.X - drag.Down.X, point.Y - drag.Down.Y, Whole);
        }

        Arrange();
        e.Handled = true;
    }

    /// <summary>光标跟着指针下面是什么：边和角是对应方向的双箭头，框里是四向箭头（mac 是张开的手，Windows 没有这一种）。</summary>
    private void ShowCursor(PointD point) => _view.SetCursor(InputSystemCursor.Create(HandleAt(point) switch
    {
        SelectionHandle.TopLeft or SelectionHandle.BottomRight => InputSystemCursorShape.SizeNorthwestSoutheast,
        SelectionHandle.TopRight or SelectionHandle.BottomLeft => InputSystemCursorShape.SizeNortheastSouthwest,
        SelectionHandle.Top or SelectionHandle.Bottom => InputSystemCursorShape.SizeNorthSouth,
        SelectionHandle.Left or SelectionHandle.Right => InputSystemCursorShape.SizeWestEast,
        _ => _crop.Contains(point) ? InputSystemCursorShape.SizeAll : InputSystemCursorShape.Arrow,
    }));

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            Cancel();
            e.Handled = true;
            return;
        }

        // 键盘在比例、取消、完成上时别的键归它们
        if (!ReferenceEquals(e.OriginalSource, _view))
        {
            return;
        }

        var step = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down) ? 10 : 1;
        switch (e.Key)
        {
            case VirtualKey.Enter:
                Done();
                break;
            case VirtualKey.Left:
                Nudge(-step, 0);
                break;
            case VirtualKey.Right:
                Nudge(step, 0);
                break;
            case VirtualKey.Up:
                Nudge(0, -step);
                break;
            case VirtualKey.Down:
                Nudge(0, step);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    /// <summary>方向键：按屏上的点挪（不是按像素：大图上一下挪一个像素看不出来）。</summary>
    private void Nudge(double dx, double dy)
    {
        _crop = RegionMath.Moved(_crop, dx / Scale, dy / Scale, Whole);
        Arrange();
    }

    /// <summary>键盘去了别处（不在这一层里、也不在比例的下拉里）就当取消：不然层还盖着、字却打进后面的正文。</summary>
    private void CancelIfLeft()
    {
        if (!_result.Task.IsCompleted && _view.XamlRoot is not null && !HoldsKeyboard)
        {
            Cancel();
        }
    }
}
