// 截图遮罩里浮着的几样按住能拖开（工具栏 PLAN-v29 S2；录制条、译文卡片、尺寸胶囊 PLAN-v50 规格 B3，照 mac b40d8215 的
// SelectionView+Mouse.swift、SizeField.swift）：
// - 工具栏、录屏的录制条：没按钮的地方（把手、钮之间、两头、分隔线）按住拖，双击回到贴着选区。两条共用拖到的位置：截图里先拖过工具栏
//   再按 R 切过来，录制条也在那里；开录后录制 HUD 接在它那里（RecordBarBounds）。
// - 译文卡片：边距、标题、原文那行按住拖，双击回到贴着选区；按钮、能选的译文、滚动条自己接。拖着时尺寸胶囊让着它。
// - 尺寸胶囊：调整选区时整块按住拖；没拖开就松手才算点——左半边改宽、右半边改高，比例钮（左边外扩 3）弹菜单。没有「双击回去」（双击是点数字）。
// 拖开 3 DIP 才算拖；都夹在屏内 10（SelectionChrome.DraggedToolbar）。拖到的位置只管这个选区：挪选区、改大小不跳；选区没了、重新框、
// 选上次区域作废。拖得动的地方光标是张开的手、按住握着（ShotCursors 自己画的，Windows 没有这两个系统光标）；尺寸胶囊上平时是普通箭头、
// 拖起来才握着（同 mac）。
using KittyTools.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>拖开的工具栏 / 录制条、尺寸胶囊的左上角（DIP）；null = 贴着选区。</summary>
    private PointD? _toolbarOrigin;
    private PointD? _sizeOrigin;

    /// <summary>正拖着上面几样里的一样：放大镜不出（mac magnifierMoment）。</summary>
    private bool _draggingChrome;

    /// <summary>--ui-snapshots：工具栏、尺寸胶囊拖到选区里面去（false：放回去）。</summary>
    internal void ShowProbeDragged(bool on)
    {
        var area = _session.Selection;
        _toolbarOrigin = on ? new PointD((area.X + (area.Width * 0.1)) / _scale, (area.Y + (area.Height * 0.6)) / _scale) : null;
        _sizeOrigin = on ? new PointD((area.X + (area.Width * 0.1)) / _scale, (area.Y + (area.Height * 0.3)) / _scale) : null;
        PositionToolbar();
        UpdateStyleTray();
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    /// <summary>选区没了、重新框：拖开的都回到贴着选区。</summary>
    private void ForgetDragged()
    {
        _toolbarOrigin = null;
        _sizeOrigin = null;
    }

    /// <summary>选区换成了上次区域、落在这块屏上（ScreenshotSession.SelectLastRegion）：拖开的回来，点过的那条边也不再粗着（mac select）。</summary>
    internal void SelectedAnew()
    {
        ForgetDragged();
        _activeHandle = null;
    }

    /// <summary>
    /// 让 element 按住能拖。move 收拖到的左上角（DIP，没夹）；dropped 拖完松手；home 双击（两下都没拖开）；click 没拖开就松手，收按下的
    /// 那一点（element 里的坐标）。ready 不成立时按下去什么都不接。按在按钮、能选的字、滚动条上不算（它们自己接）。
    /// </summary>
    private void DragBy(
        FrameworkElement element, Func<bool> ready, Action<PointD> move,
        Action? dropped = null, Action? home = null, Action<Windows.Foundation.Point>? click = null)
    {
        (Windows.Foundation.Point Start, PointD Origin, UIElement Held)? press = null;
        var dragging = false;
        long pressedAt = 0;
        long clickedAt = 0;
        // handledEventsToo：滚动框会把落在它里面空白处的按下标成处理过的
        element.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            var point = e.GetCurrentPoint(_root);
            if (!point.Properties.IsLeftButtonPressed || _drag != DragKind.None || !ready() || !IsBlank(e.OriginalSource, element))
            {
                return;
            }

            e.Handled = true;
            if (_sizeEditing)
            {
                // 输入着尺寸时点别处：按输入的改选区，这一下不做别的（mac）
                EndSizeEditing(commit: true);
                return;
            }

            // 捏在带光标的那一层上（事件照样冒到 element）：拖出去以后光标还是它的
            UIElement held = CursorLayer(e.OriginalSource, element) ?? (UIElement)element;
            press = (point.Position, new PointD(Canvas.GetLeft(element), Canvas.GetTop(element)), held);
            dragging = false;
            pressedAt = Environment.TickCount64;
            held.CapturePointer(e.Pointer);
        }), handledEventsToo: true);
        element.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler((_, e) =>
        {
            if (press is not { } pressed)
            {
                return;
            }

            var point = e.GetCurrentPoint(_root).Position;
            var (dx, dy) = (point.X - pressed.Start.X, point.Y - pressed.Start.Y);
            if (!dragging && Math.Sqrt(dx * dx + dy * dy) < 3)
            {
                return;
            }

            dragging = _draggingChrome = true;
            move(new PointD(pressed.Origin.X + dx, pressed.Origin.Y + dy));
            e.Handled = true;
        }), handledEventsToo: true);
        element.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) =>
        {
            if (press is not { } pressed)
            {
                return;
            }

            press = null;
            _draggingChrome = false;
            pressed.Held.ReleasePointerCaptures();
            e.Handled = true;
            if (dragging)
            {
                clickedAt = 0;
                dropped?.Invoke();
            }
            else if (click is not null)
            {
                click(e.GetCurrentPoint(element).Position);
            }
            else if (home is not null && pressedAt - clickedAt <= GetDoubleClickTime())
            {
                clickedAt = 0;
                home();
            }
            else
            {
                clickedAt = pressedAt;
            }
        }), handledEventsToo: true);
        element.PointerCaptureLost += (_, _) =>
        {
            press = null;
            _draggingChrome = false;
        };
    }

    /// <summary>
    /// 把 content 套进一层能设光标的面板（PointerMoved 从按钮上照样冒上来）：没按钮的地方是张开的手、按下去握着（mac HUDBar），按钮、
    /// 能选的字上是它们自己的。
    /// </summary>
    private static CursorHost DragSurface(UIElement content, Thickness padding = default)
    {
        var surface = new CursorHost { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Padding = padding };
        surface.Children.Add(content);
        InputCursor? shown = null;
        void Follow(PointerRoutedEventArgs e)
        {
            var cursor = !IsBlank(e.OriginalSource, surface) ? ShotCursors.System(InputSystemCursorShape.Arrow)
                : ShotCursors.Hand(e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed, surface.XamlRoot?.RasterizationScale ?? 1);
            if (!ReferenceEquals(cursor, shown))
            {
                shown = cursor;
                surface.SetCursor(cursor);
            }
        }

        surface.PointerMoved += (_, e) => Follow(e);
        surface.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) => Follow(e)), handledEventsToo: true);
        surface.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, e) => Follow(e)), handledEventsToo: true);
        return surface;
    }

    /// <summary>source 往上、container 以内最近的那一层能设光标的面板。</summary>
    private static CursorHost? CursorLayer(object source, DependencyObject container)
    {
        for (var node = source as DependencyObject; node is not null && !ReferenceEquals(node, container); node = VisualTreeHelper.GetParent(node))
        {
            if (node is CursorHost host)
            {
                return host;
            }
        }

        return null;
    }

    /// <summary>这一下落在 container 里没有控件的地方（mac isBlank）：按钮、滚动条、能选的字不算空白。</summary>
    private static bool IsBlank(object source, DependencyObject container)
    {
        for (var node = source as DependencyObject; node is not null && !ReferenceEquals(node, container); node = VisualTreeHelper.GetParent(node))
        {
            if (node is ButtonBase or ScrollBar or TextBox or TextBlock { IsTextSelectionEnabled: true })
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>工具栏 / 录制条接上拖（BuildToolbar 调）。开着菜单时按在空白处只收菜单（SelectionOverlayWindow.Menu.cs）。</summary>
    private void DragToolbar(Border toolbar)
        => DragBy(toolbar, () => _menu is null,
            at =>
            {
                _toolbarOrigin = at;
                PositionToolbar();
                UpdateStyleTray();
                _canvas.Invalidate();
            },
            dropped: () => Announce(T("已挪开工具栏")),
            home: () =>
            {
                if (_toolbarOrigin is null)
                {
                    return;
                }

                _toolbarOrigin = null;
                PositionToolbar();
                UpdateStyleTray();
                _canvas.Invalidate();
                Announce(T("工具栏回到选区旁"));
            });

    /// <summary>尺寸胶囊接上拖和点（BuildSizeCapsule 调）：数字、比例钮不接指针（读屏、键盘照常按得动），点在哪由位置分。</summary>
    private void DragSizeCapsule(Border capsule, CursorHost surface, FrameworkElement times)
        => DragBy(capsule, () => _sizeInteractive && !_sizeEditing,
            at =>
            {
                DismissMenu(); // 比例菜单挂在胶囊上，不跟着走
                surface.SetCursor(ShotCursors.Hand(true, _scale));
                _sizeOrigin = at;
                UpdateSizeCapsule();
            },
            dropped: () => surface.SetCursor(ShotCursors.System(InputSystemCursorShape.Arrow)),
            click: point =>
            {
                if (_ratioButton.Visibility == Visibility.Visible &&
                    point.X >= _ratioButton.TransformToVisual(capsule).TransformPoint(default).X - 3)
                {
                    ShowRatioMenu();
                    return;
                }

                BeginSizeEditing(height: point.X >= times.TransformToVisual(capsule).TransformPoint(default).X + times.ActualWidth / 2);
            });

    /// <summary>译文卡片接上拖（ShowTranslationCard 调）。</summary>
    private void DragCard(Border card)
        => DragBy(card, () => ReferenceEquals(_card, card) && _menu is null,
            at =>
            {
                var selection = ToDip(_session.Selection);
                var (x, y, _) = SelectionChrome.DraggedToolbar(
                    at.X, at.Y, _cardFrame.Width, _cardFrame.Height, new RectD(selection.X, selection.Y, selection.Width, selection.Height),
                    _screen.Width / _scale, _screen.Height / _scale);
                PlaceCard(card, x, y);
            },
            home: () =>
            {
                var (x, y, _) = CardHome(_cardFrame.Width, _cardFrame.Height);
                PlaceCard(card, x, y);
            });

    /// <summary>卡片挪到这里（DIP），尺寸胶囊让着它。</summary>
    private void PlaceCard(Border card, double x, double y)
    {
        Canvas.SetLeft(card, x);
        Canvas.SetTop(card, y);
        _cardFrame = _cardFrame with { X = x, Y = y };
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }
}
