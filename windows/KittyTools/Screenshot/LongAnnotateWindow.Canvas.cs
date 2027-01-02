// 长图标注窗口的图（PLAN-v50，mac ScrollCanvas.swift）：画、鼠标、裁剪框、打字、样式、一键打码、自动滚；窗口和栏在 LongAnnotateWindow.cs。
// 坐标都是图的像素，1 个像素 = _unit DIP；标注的粗细、字号按 _scale（截图那块屏的缩放）从 DIP 换成像素，所以缩放着看不影响画好的标注。
// 选中框、手柄、裁剪框按屏幕上的 DIP 画，缩小了看也一样大、一样好点。
// 按下时谁优先（同 mac mouseDown）：开着的菜单 → 打着的字（这一下只收下）→ 按住空格平移 → 裁剪 → 取色 → 选中那条的手柄 →
// 点中的标注（Alt 复制一份）→ 当前工具 → 取消选中。双击弯曲手柄拉直、双击文字重新编辑：第二下松手时没拖开才算（mac doubleClick），拖开了就是普通的拖。
// 收下裁剪以后框外的标注不画、点不中，也不在框外起笔（mac area）；正调着框时照旧全画，好对着它们挑范围。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics.DirectX;
using Windows.System;

namespace KittyTools;

internal sealed partial class LongAnnotateWindow
{
    /// <summary>离滚动框的边这么近（DIP）就自动滚。</summary>
    private const double EdgeBand = 32;

    private readonly AnnotationDocument _document = new();
    private readonly Dictionary<int, CanvasBitmap> _bands = new();

    /// <summary>画面上 1 个图像素是几个 DIP。</summary>
    private double _unit = 1;

    private AnnotationKind? _tool;
    private AnnotationStyle _style = AnnotationStyle.Default;
    private AnnotationTextBox? _textEditor;

    /// <summary>吸管取色中：下一次单击取图上那一点的颜色。</summary>
    private bool _picking;

    /// <summary>一键打码正在识字：出图之前等它。</summary>
    private Task? _redaction;

    // ---- 拖着的

    private enum Drag
    {
        None,
        Draw,
        Move,
        Resize,
        Crop,
        Pan,
    }

    private Drag _drag;
    private PointD _start;

    /// <summary>正在画的那条；拖着的那条按下时的样子、按下前整份标注（松手一共记一步撤销）；Alt 复制时原来那条。</summary>
    private Annotation? _draft;
    private Annotation? _grabbed;
    private IReadOnlyList<Annotation> _before = Array.Empty<Annotation>();
    private Guid? _copyOf;

    /// <summary>拖着的手柄、按下时手柄离指针多远（线类按偏了也不跳）、上一下按在哪条的弯曲手柄上。</summary>
    private AnnotationHandle _handle;
    private VectorD _grabOffset;
    private Guid? _bendPressed;

    /// <summary>双击的第二下还按着：松手时没拖开就做它（拉直、改字）。</summary>
    private Action? _secondClick;

    /// <summary>上一下按下的时间和位置（认双击）、最近一次指针在图上的位置（DIP）。</summary>
    private long _clickedAt;
    private Windows.Foundation.Point _clickedPoint;
    private Windows.Foundation.Point _lastViewPoint;

    /// <summary>按住空格；平移开始时的指针（相对滚动框）和滚动位置。</summary>
    private bool _spaceDown;
    private Windows.Foundation.Point _panFrom;
    private (double X, double Y) _panOffset;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _edgeTimer;
    private (double X, double Y) _edgeSpeed;
    private InputCursor? _cursorShown;

    /// <summary>荧光笔这一笔落在哪行字上（null = 没认出来，照三档的高画）。</summary>
    private TextRow? _textRow;

    // ---- 裁剪：框只是记着，不动原图；随时能再拉开，出图时才裁

    /// <summary>留下的那一块（null = 没裁）；正在拉框；开始拉之前的框（Esc 退回它）。</summary>
    private RectD? _crop;
    private bool _cropping;
    private RectD? _cropBefore;

    /// <summary>按下时的框、按在哪条边上（null = 整个挪）、是不是从框外重新拉一个。</summary>
    private RectD _cropAtPress;
    private SelectionHandle? _cropHandle;
    private bool _cropFresh;

    /// <summary>出图的那一块（整数像素）。</summary>
    private CropRect Area => _crop is { } crop ? ImageCrop.Clamp(crop, _width, _height) : new CropRect(0, 0, _width, _height);

    /// <summary>标注待在哪一块里（mac area）：收下的裁剪框，没裁、正调着框时是整张图。</summary>
    private RectD Kept => _cropping || _crop is null ? new RectD(0, 0, _width, _height) : new RectD(Area.Left, Area.Top, Area.Width, Area.Height);

    /// <summary>点中的标注：框里最上面那条，框外只认选中的那条画着选中框的地方（同截图遮罩）。</summary>
    private Annotation? HitAt(PointD point) => Annotation.Hit(_document.Items, point, Kept, _document.SelectedId, _scale);

    /// <summary>荧光笔：point 落在哪行字上（mac TextRow.at）。</summary>
    private TextRow? TextRowAt(PointD point) => TextRow.At(point, _bgra, _width, _height, _scale);

    private PointD ToImage(Windows.Foundation.Point point) => new(point.X / _unit, point.Y / _unit);

    private PointD Clamped(PointD point) => new(Math.Clamp(point.X, 0, _width), Math.Clamp(point.Y, 0, _height));

    // ---- 画

    private void OnRegions(CanvasVirtualControl sender, CanvasRegionsInvalidatedEventArgs args)
    {
        // 重新编辑的那条由输入框画着
        var editing = _textEditor?.Existing?.Id;
        var items = _document.Items.Where(item => item.Id != editing).ToList();
        if (_draft is { } draft)
        {
            items.Add(draft);
        }

        foreach (var region in args.InvalidatedRegions)
        {
            using var ds = sender.CreateDrawingSession(region);
            var top = Math.Max(0, (int)Math.Floor(region.Y / _unit));
            var bottom = Math.Min(_height, (int)Math.Ceiling((region.Y + region.Height) / _unit));
            for (var index = top / BandRows; index * BandRows < bottom; index++)
            {
                DrawBand(ds, Band(sender, index, cache: true), index * BandRows, items, new PointD(0, 0), _unit, _scale * _unit);
            }

            _textEditor?.Draw(ds);
            DrawChrome(ds);
            DrawCrop(ds);
        }
    }

    /// <summary>
    /// 画一条：这一条的原图 + 裁在这一条里（收下裁剪以后还裁在框里）的标注（荧光笔垫的就是这一条的位图）。一条一条拼起来就是整张。
    /// origin / unit / strokeScale 同 AnnotationRenderer.Draw。
    /// </summary>
    private void DrawBand(
        CanvasDrawingSession ds, CanvasBitmap band, int bandTop, IReadOnlyList<Annotation> items,
        PointD origin, double unit, double strokeScale)
    {
        var rows = (int)band.SizeInPixels.Height;
        var destination = new Windows.Foundation.Rect(
            -origin.X * unit, (bandTop - origin.Y) * unit, _width * unit, rows * unit);
        var kept = Kept;
        using (ds.CreateLayer(1, destination))
        {
            ds.DrawImage(band, destination);
            using var inside = ds.CreateLayer(1, new Windows.Foundation.Rect(
                (kept.X - origin.X) * unit, (kept.Y - origin.Y) * unit, kept.Width * unit, kept.Height * unit));
            // 聚光灯只压暗、局部放大只放大 kept 里的（收下裁剪以后框外的像素不进镜片，存回历史的原图里没有它们）
            AnnotationRenderer.Draw(ds, items, _source, band, origin, unit, strokeScale, kept, new PointD(0, bandTop));
        }
    }

    /// <summary>第 index 条的位图；cache 时留着下次用（画面），不留时调用方用完放掉（出图）。</summary>
    private CanvasBitmap Band(ICanvasResourceCreator creator, int index, bool cache)
    {
        if (cache && _bands.TryGetValue(index, out var cached))
        {
            return cached;
        }

        var top = index * BandRows;
        var rows = Math.Min(BandRows, _height - top);
        var bytes = new byte[_width * rows * 4];
        Buffer.BlockCopy(_bgra, top * _width * 4, bytes, 0, bytes.Length);
        var bitmap = CanvasBitmap.CreateFromBytes(
            creator, bytes, _width, rows, DirectXPixelFormat.B8G8R8A8UIntNormalized, 96, CanvasAlphaMode.Ignore);
        if (cache)
        {
            _bands[index] = bitmap;
        }

        return bitmap;
    }

    /// <summary>选中那条的虚线框（离外框 3、取整到整点；线类不画框）和手柄，同截图遮罩。</summary>
    private void DrawChrome(CanvasDrawingSession ds)
    {
        if (_textEditor is not null || _document.Selected is not { } annotation)
        {
            return;
        }

        var accent = Theme.Shot.Accent;
        if (annotation.Kind is not (AnnotationKind.Arrow or AnnotationKind.Line or AnnotationKind.Highlighter))
        {
            var bounds = annotation.Outline(Kept, _scale);
            ds.DrawRectangle(
                new Windows.Foundation.Rect(
                    Math.Floor(bounds.X * _unit - 3) + 0.5, Math.Floor(bounds.Y * _unit - 3) + 0.5,
                    Math.Ceiling(bounds.Width * _unit + 6), Math.Ceiling(bounds.Height * _unit + 6)),
                accent, 1, SelectionOverlayWindow.SelectionDash);
        }

        foreach (var (handle, point) in annotation.Handles(_scale, _scale * _unit))
        {
            var center = new System.Numerics.Vector2((float)(point.X * _unit), (float)(point.Y * _unit));
            var radius = handle == AnnotationHandle.Bend ? 3.5f : 4.5f;
            ds.FillCircle(center, radius, Theme.Shot.HandleFill);
            ds.DrawCircle(center, radius, accent, 1.5f);
        }
    }

    /// <summary>裁剪框（mac drawCrop）：外面压黑，拉着的时候 0.5、白框和八个白方块；收下以后只剩外面那圈 0.65。</summary>
    private void DrawCrop(CanvasDrawingSession ds)
    {
        if (_crop is not { } crop)
        {
            return;
        }

        var (width, height) = (_width * _unit, _height * _unit);
        var box = new RectD(crop.X * _unit, crop.Y * _unit, crop.Width * _unit, crop.Height * _unit);
        var shade = Theme.Argb(_cropping ? (byte)128 : (byte)166, 0, 0, 0);
        // 四块拼的，边上不抗锯齿：不然接缝处叠出一条线
        ds.Antialiasing = CanvasAntialiasing.Aliased;
        foreach (var part in new[]
                 {
                     RectD.FromLtrb(0, 0, width, box.Y), RectD.FromLtrb(0, box.Bottom, width, height),
                     RectD.FromLtrb(0, box.Y, box.X, box.Bottom), RectD.FromLtrb(box.Right, box.Y, width, box.Bottom),
                 })
        {
            ds.FillRectangle(SelectionOverlayWindow.ToRect(part), shade);
        }

        ds.Antialiasing = CanvasAntialiasing.Antialiased;
        if (!_cropping)
        {
            return;
        }

        ds.DrawRectangle(SelectionOverlayWindow.ToRect(SelectionOverlayWindow.Grown(box, -0.75)), Colors.White, 1.5f);
        foreach (var handle in Enum.GetValues<SelectionHandle>())
        {
            var at = RegionMath.PointIn(handle, box);
            ds.FillRectangle(new Windows.Foundation.Rect(at.X - 4, at.Y - 4, 8, 8), Colors.White);
        }
    }

    // ---- 鼠标

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        if (_menu is { } menu)
        {
            // 开着菜单点了图：只收菜单
            menu.Dismiss();
            return;
        }

        var current = e.GetCurrentPoint(_view);
        if (!current.Properties.IsLeftButtonPressed || _busy || _drag != Drag.None)
        {
            return;
        }

        // 点了图：Esc 的上膛解除
        _escapeArmedAt = 0;
        _lastViewPoint = current.Position;
        var twice = SecondClick(current.Position);
        if (_textEditor is not null)
        {
            CommitText();
            return;
        }

        _scroller.Focus(FocusState.Pointer);
        var point = ToImage(current.Position);
        if (_spaceDown)
        {
            _drag = Drag.Pan;
            _panFrom = e.GetCurrentPoint(_scroller).Position;
            _panOffset = (_scroller.HorizontalOffset, _scroller.VerticalOffset);
        }
        else if (_cropping)
        {
            BeginCropDrag(point);
        }
        else if (_picking)
        {
            PickColor(point);
            return;
        }
        else
        {
            BeginDrag(point, twice);
        }

        if (_drag != Drag.None)
        {
            _view?.CapturePointer(e.Pointer);
        }

        if (_textEditor is null)
        {
            Changed();
        }
    }

    /// <summary>这一下是不是双击的第二下：系统的双击间隔内、离上一下不到 4 DIP。</summary>
    private bool SecondClick(Windows.Foundation.Point at)
    {
        var now = Environment.TickCount64;
        var twice = now - _clickedAt <= SelectionOverlayWindow.GetDoubleClickTime() &&
                    Math.Abs(at.X - _clickedPoint.X) <= 4 && Math.Abs(at.Y - _clickedPoint.Y) <= 4;
        (_clickedAt, _clickedPoint) = (twice ? 0 : now, at);
        return twice;
    }

    private void BeginDrag(PointD point, bool twice)
    {
        _start = point;
        _before = _document.Items;
        var pressedBend = _bendPressed;
        _bendPressed = null;
        _secondClick = null;
        var grip = HandleAt(point);
        var hit = HitAt(point);
        if (twice && grip is { } bend && bend.Handle == AnnotationHandle.Bend && bend.Annotation.Id == pressedBend)
        {
            // 双击弯曲手柄：拉直（第一下也得按在它上面；本来就直的不记撤销）
            var straight = bend.Annotation.Straightened;
            _secondClick = () => _document.Commit(_document.Items.Select(item => item.Id == straight.Id ? straight : item));
        }
        else if (twice && hit is { Kind: AnnotationKind.Text } text)
        {
            _secondClick = () => ShowText(new PointD(text.Rect.X, text.Rect.Y), text);
        }

        if (grip is { } held)
        {
            if (held.Handle == AnnotationHandle.Bend)
            {
                _bendPressed = held.Annotation.Id;
            }

            // 线类记住按下时离手柄多远（直箭头的弯曲手柄压在杆上，按偏几点一拖就弯出几点）；矩形类的角对到指针上
            _grabOffset = held.Handle is AnnotationHandle.Start or AnnotationHandle.End or AnnotationHandle.Bend
                ? new VectorD(held.Point.X - point.X, held.Point.Y - point.Y)
                : VectorD.Zero;
            _handle = held.Handle;
            _grabbed = held.Annotation;
            _drag = Drag.Resize;
            return;
        }

        if (hit is not null)
        {
            var target = hit;
            if (_secondClick is null && SelectionOverlayWindow.IsDown(VirtualKey.Menu))
            {
                // Alt：拖的是复制出来的那份，原件不动
                target = Duplicate(hit, 0);
                _document.AppendLive(target);
                _copyOf = hit.Id;
            }

            Grab(target);
            return;
        }

        _document.SelectedId = null;
        switch (_tool)
        {
            case null:
            case not null when !Kept.Contains(point):
                // 没选工具，或者按在裁掉的那一片上：只取消选中
                break;
            case AnnotationKind.Text:
                ShowText(point);
                break;
            case AnnotationKind.Counter:
                // 单击放一个序号（现有最大 + 1），接着就能拖，松手一共记一步撤销
                var counter = Annotation.Counter(point, _style, _document.Items, Kept, _scale);
                _document.AppendLive(counter);
                Grab(counter);
                break;
            case { } tool:
                _draft = Annotation.Drawn(
                    tool, point, point, false, _style, room: Annotation.Room(tool, _style, Kept, _scale), unit: _scale);
                _textRow = tool == AnnotationKind.Highlighter ? TextRowAt(point) : null;
                _drag = _draft is null ? Drag.None : Drag.Draw;
                break;
        }
    }

    private void Grab(Annotation annotation)
    {
        _document.SelectedId = annotation.Id;
        _grabbed = annotation;
        _drag = Drag.Move;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag == Drag.Pan)
        {
            var now = e.GetCurrentPoint(_scroller).Position;
            _scroller.ChangeView(_panOffset.X - (now.X - _panFrom.X), _panOffset.Y - (now.Y - _panFrom.Y), null, true);
            return;
        }

        _lastViewPoint = e.GetCurrentPoint(_view).Position;
        if (_drag == Drag.None)
        {
            UpdateCursor();
            return;
        }

        UpdateEdgeScroll(e.GetCurrentPoint(_scroller).Position);
        DragTo(ToImage(_lastViewPoint));
    }

    /// <summary>拖着的时候指针挪到了图上的 point（指针动、自动滚每一拍、按下 / 松开 Shift 和 Alt 都走这里）。</summary>
    private void DragTo(PointD point)
    {
        if (_secondClick is not null)
        {
            // 双击的第二下：屏幕上拖开 3 才算拖
            if (Distance(point, _start) * _unit < 3)
            {
                return;
            }

            _secondClick = null;
        }

        var shift = SelectionOverlayWindow.IsDown(VirtualKey.Shift);
        var alt = SelectionOverlayWindow.IsDown(VirtualKey.Menu);
        switch (_drag)
        {
            case Drag.Crop:
                _crop = _cropFresh
                    ? RegionMath.Drawn(_start, Clamped(point), new RectD(0, 0, _width, _height))
                    : ImageCrop.Drag(
                        _cropAtPress, _cropHandle, point.X - _start.X, point.Y - _start.Y, _width, _height,
                        ImageCrop.MinimumSide * _scale);
                break;
            case Drag.Draw when _draft is { Kind: AnnotationKind.Pen } pen:
                // 离上一点不到 1.5 DIP 的不要
                if (Distance(pen.Points[^1], point) >= 1.5 * _scale)
                {
                    _draft = pen with { Points = pen.Points.Append(point).ToArray() };
                }

                break;
            case Drag.Draw when _draft is { } draft:
                // 荧光笔落在一行字上：横着贴住这行、高度跟着字；拖离这行、按住 Alt 照旧随手画。画到框边、图边就停住
                var next = (alt ? null : _textRow?.Mark(_start, point, _style, Kept, _scale)) ??
                           Annotation.Drawn(
                               draft.Kind, _start, point, shift, _style, fromCenter: alt,
                               room: Annotation.Room(draft.Kind, _style, Kept, _scale), unit: _scale);
                if (next is not null)
                {
                    _draft = next with { Id = draft.Id };
                }

                break;
            case Drag.Move when _grabbed is { } grabbed:
                var (dx, dy) = (point.X - _start.X, point.Y - _start.Y);
                if (shift)
                {
                    // Shift：锁在移动多的那个方向上
                    (dx, dy) = Math.Abs(dx) > Math.Abs(dy) ? (dx, 0.0) : (0.0, dy);
                }

                // 至少留一截在框里（mac kept）
                _document.Replace(grabbed.Moved(dx, dy).Kept(Kept, _scale));
                break;
            case Drag.Resize when _grabbed is { } grabbed:
                _document.Replace(grabbed.Resized(
                    _handle, new PointD(point.X + _grabOffset.X, point.Y + _grabOffset.Y), shift, _scale, fromCenter: alt,
                    within: Kept));
                break;
        }

        _view?.Invalidate();
    }

    private void EndDrag()
    {
        _edgeTimer?.Stop();
        var drag = _drag;
        if (drag == Drag.None)
        {
            return;
        }

        _drag = Drag.None;
        _view?.ReleasePointerCaptures();
        if (_secondClick is { } second)
        {
            // 双击，没拖开：标注没动过，做双击的那件事
            _secondClick = null;
            _grabbed = null;
            second();
            Changed();
            return;
        }

        switch (drag)
        {
            case Drag.Crop when _cropFresh && _crop is { } drawn && Math.Min(drawn.Width, drawn.Height) < ImageCrop.MinimumSide * _scale:
                // 重新拉的框太小：算误点，退回按下前的
                _crop = _cropAtPress;
                break;
            case Drag.Draw when _draft is { } draft:
                _draft = null;
                // 小到看不出来的不留；画完自动选中，工具保持
                if (draft.IsMeaningful(_scale) && _document.Commit(_document.Items.Append(draft)))
                {
                    _document.SelectedId = draft.Id;
                }

                break;
            case Drag.Move or Drag.Resize when _grabbed is { } grabbed:
                var current = _document.Find(grabbed.Id);
                if (_copyOf is { } source && current == grabbed)
                {
                    // Alt 单击没拖开：不留一份叠在原处、看不出来的副本
                    _document.Restore(_before);
                    _document.SelectedId = source;
                    break;
                }

                if (drag == Drag.Resize && current is not null && !current.IsMeaningful(_scale))
                {
                    // 两角 / 两端拖到叠在一起、看不出来了：恢复原样
                    _document.Replace(grabbed);
                }

                _document.RecordUndo(_before);
                break;
        }

        _grabbed = null;
        _copyOf = null;
        Changed();
    }

    /// <summary>按在选中那条的哪个手柄上（屏幕上 7 DIP 内最近的）。</summary>
    private (Annotation Annotation, AnnotationHandle Handle, PointD Point)? HandleAt(PointD point)
    {
        if (_textEditor is not null || _document.Selected is not { } selected)
        {
            return null;
        }

        (Annotation, AnnotationHandle, PointD)? best = null;
        var nearest = 7 / _unit;
        foreach (var (handle, at) in selected.Handles(_scale, _scale * _unit))
        {
            if (Distance(at, point) is var distance && distance <= nearest)
            {
                nearest = distance;
                best = (selected, handle, at);
            }
        }

        return best;
    }

    private static double Distance(PointD a, PointD b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    /// <summary>光标跟上：顺序同按下的优先级。</summary>
    private void UpdateCursor()
    {
        var cursor = CursorNow();
        if (!ReferenceEquals(cursor, _cursorShown))
        {
            _cursorShown = cursor;
            _page.SetCursor(cursor);
        }
    }

    private InputCursor CursorNow()
    {
        var point = ToImage(_lastViewPoint);
        switch (_drag)
        {
            // 按着就是握着的手，不等拖开；按住 Alt 拖副本是带加号的箭头
            case Drag.Pan:
                return ShotCursors.Hand(closed: true, _display);
            case Drag.Move:
                return _copyOf is null ? ShotCursors.Hand(closed: true, _display) : ShotCursors.Copy(_display);
            case Drag.Draw when _draft?.Kind == AnnotationKind.Highlighter:
                return BarCursor(_textRow);
        }

        if (_spaceDown)
        {
            return ShotCursors.Hand(closed: false, _display);
        }

        if (_cropping)
        {
            var dragging = _drag == Drag.Crop;
            var crop = _crop ?? new RectD(0, 0, _width, _height);
            if ((dragging ? _cropHandle : RegionMath.HandleAt(point, crop, 8 / _unit)) is { } edge)
            {
                return ShotCursors.System(SelectionOverlayWindow.EdgeCursor(edge));
            }

            return (dragging ? !_cropFresh : crop.Contains(point))
                ? ShotCursors.Hand(closed: false, _display) : ShotCursors.System(InputSystemCursorShape.Cross);
        }

        if (_picking || _drag == Drag.Draw)
        {
            return ShotCursors.System(InputSystemCursorShape.Cross);
        }

        if (_textEditor is not null)
        {
            return ShotCursors.System(InputSystemCursorShape.Arrow);
        }

        if ((_drag == Drag.Resize ? _handle : HandleAt(point)?.Handle) is { } grip)
        {
            return ShotCursors.System(SelectionOverlayWindow.HandleCursor(grip));
        }

        return HitAt(point) is not null ? ShotCursors.Hand(closed: false, _display) : _tool switch
        {
            null => ShotCursors.System(InputSystemCursorShape.Arrow),
            AnnotationKind.Text => ShotCursors.System(InputSystemCursorShape.IBeam),
            AnnotationKind.Highlighter => BarCursor(TextRowAt(point)),
            _ => ShotCursors.System(InputSystemCursorShape.Cross),
        };
    }

    /// <summary>荧光笔落笔前光标就是这一笔在屏幕上的高：在一行字上时跟着字，跟着缩放。</summary>
    private InputCursor BarCursor(TextRow? row)
        => ShotCursors.Bar((row?.Height ?? _style.HighlighterHeight) * _scale * _unit, _style.PaintArgb, _display);

    // ---- 拖到边上自动滚

    /// <summary>拖着画 / 挪 / 裁的时候指针到了滚动框边上：往那边滚，越靠边越快；离开边停。pointer 相对滚动框。</summary>
    private void UpdateEdgeScroll(Windows.Foundation.Point pointer)
    {
        static double Speed(double at, double length)
            => at < EdgeBand ? Math.Max(0, at) - EdgeBand : at > length - EdgeBand ? EdgeBand - Math.Max(0, length - at) : 0;

        _edgeSpeed = (Speed(pointer.X, _scroller.ViewportWidth), Speed(pointer.Y, _scroller.ViewportHeight));
        if (_edgeSpeed == (0, 0))
        {
            _edgeTimer?.Stop();
            return;
        }

        if (_edgeTimer is null)
        {
            _edgeTimer = WindowRelease.CreateTimer(_window, EdgeTick);
            _edgeTimer.Interval = TimeSpan.FromMilliseconds(16);
        }

        if (!_edgeTimer.IsRunning)
        {
            _edgeTimer.Start();
        }
    }

    /// <summary>自动滚一拍：滚多少，指针在图上的位置就跟着挪多少，接着当成一次拖动。</summary>
    private void EdgeTick()
    {
        if (_drag is Drag.None or Drag.Pan)
        {
            _edgeTimer?.Stop();
            return;
        }

        var (x, y) = (_scroller.HorizontalOffset, _scroller.VerticalOffset);
        var toX = Math.Clamp(x + _edgeSpeed.X, 0, _scroller.ScrollableWidth);
        var toY = Math.Clamp(y + _edgeSpeed.Y, 0, _scroller.ScrollableHeight);
        if (Math.Abs(toX - x) < 0.5 && Math.Abs(toY - y) < 0.5)
        {
            return;
        }

        _scroller.ChangeView(toX, toY, null, true);
        _lastViewPoint = new Windows.Foundation.Point(_lastViewPoint.X + toX - x, _lastViewPoint.Y + toY - y);
        DragTo(ToImage(_lastViewPoint));
    }

    // ---- 裁剪（X17）

    /// <summary>工具栏「裁剪」/ X：放下工具、取消选中，亮出裁剪框（没裁过从整张起）；再点一次收下。</summary>
    private void ToggleCropping()
    {
        if (_cropping)
        {
            FinishCropping(apply: true);
            return;
        }

        if (_drag != Drag.None)
        {
            return;
        }

        CommitText();
        _picking = false;
        _tool = null;
        _document.SelectedId = null;
        _cropBefore = _crop;
        _crop ??= new RectD(0, 0, _width, _height);
        _cropping = true;
        Changed();
        ShowHint(T("裁剪：拖边框或手柄调整，Enter 完成，Esc 取消"));
    }

    /// <summary>收起裁剪框：apply 收下（拉满整张等于没裁），否则退回开始拉之前的。没在裁就什么都不做。</summary>
    private void FinishCropping(bool apply)
    {
        if (!_cropping)
        {
            return;
        }

        EndDrag();
        if (!apply)
        {
            _crop = _cropBefore;
        }

        if (_crop is { } crop && crop.Width >= _width - 0.5 && crop.Height >= _height - 0.5)
        {
            _crop = null;
        }

        _cropping = false;
        Changed();
    }

    /// <summary>按在边 / 手柄上改那几条边，框里整个挪，框外重新拉一个。</summary>
    private void BeginCropDrag(PointD point)
    {
        _start = Clamped(point);
        _cropAtPress = _crop ?? new RectD(0, 0, _width, _height);
        _cropHandle = RegionMath.HandleAt(point, _cropAtPress, 8 / _unit);
        _cropFresh = _cropHandle is null && !_cropAtPress.Contains(point);
        _drag = Drag.Crop;
    }

    // ---- 打字

    /// <summary>在 point（字的左上角）打字；existing 是双击重新编辑的那条：照它的样式、原文打开、全选。</summary>
    private void ShowText(PointD point, Annotation? existing = null)
    {
        _document.SelectedId = existing?.Id;
        _textEditor = new AnnotationTextBox(
            _editorLayer, point, existing, existing?.Style ?? _style, _scale, _unit,
            new AnnotationTextBox.Actions(CommitText, StepStyle, () => _view?.Invalidate()));
        _textEditor.Open(selectAll: existing is not null);
        Changed();
    }

    /// <summary>收下打着的字：新的加在最上面并选中，重新编辑的换掉原来那条，全是空白就删掉（都记一步撤销，没变不记）。</summary>
    private void CommitText()
    {
        if (_textEditor is not { } editor || _closed)
        {
            return;
        }

        _textEditor = null;
        var existing = editor.Existing;
        var edited = editor.Finished();
        editor.Close();
        var keep = edited.IsMeaningful(_scale);
        _document.Commit(existing is null
            ? keep ? _document.Items.Append(edited) : _document.Items
            : _document.Items.Where(item => keep || item.Id != existing.Id).Select(item => item.Id == edited.Id ? edited : item));
        _document.SelectedId = keep ? edited.Id : null;
        Changed();
        _scroller.Focus(FocusState.Programmatic);
    }

    // ---- 工具、样式

    /// <summary>样式托盘给谁看：打着的字、选中的那条、当前工具。</summary>
    private AnnotationKind? StyleOwner => _textEditor is not null ? AnnotationKind.Text : _document.Selected?.Kind ?? _tool;

    private AnnotationStyle ShownStyle => _textEditor?.Style ?? _document.Selected?.Style ?? _style;

    /// <summary>换工具：收下裁剪框和打着的字、取消选中，读这个工具上次的样式；再按一次同一个就收起。</summary>
    private void SelectTool(AnnotationKind? tool)
    {
        if (_drag is not (Drag.None or Drag.Crop))
        {
            return;
        }

        FinishCropping(apply: true);
        CommitText();
        _picking = false;
        _tool = tool == _tool ? null : tool;
        _document.SelectedId = null;
        if (_tool is { } kind)
        {
            _style = AnnotationStyle.Remembered(SettingsService.Current.ScreenshotToolStyles, kind);
        }

        Changed();
        Announce(_tool is { } picked ? T("{0}工具", T(AnnotationKinds.Title(picked))) : T("已收起工具"));
    }

    /// <summary>改样式：打着的字、选中的那条（记一步撤销）或当前工具，都记成那个工具的样式。</summary>
    private void Restyle(Func<AnnotationStyle, AnnotationStyle> change)
    {
        _menu?.Dismiss();
        ApplyStyle(live: false, change);
    }

    /// <summary>「更多样式」的滑杆开始拖之前的整份标注（松手时照它记一步撤销）；null = 没在拖。</summary>
    private IReadOnlyList<Annotation>? _styleBefore;

    /// <summary>
    /// live：「更多样式」的滑杆还拖着，只改样子；松手那一下（live 是 false）才按拖之前的样子记一步撤销、记成这个工具的样式
    /// （同截图遮罩的 ApplyStyle）。
    /// </summary>
    private void ApplyStyle(bool live, Func<AnnotationStyle, AnnotationStyle> change)
    {
        if (_drag != Drag.None)
        {
            return;
        }

        if (_textEditor is { } editor)
        {
            var typed = change(editor.Style);
            editor.Apply(typed);
            if (!live)
            {
                RememberStyle(AnnotationKind.Text, typed);
            }
        }
        else if (_document.Selected is { } selected)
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

        Changed();
        if (_menu is { } menu && menu.Label == T("更多样式") && _tray.MoreButton is { } more)
        {
            // 调出一个新颜色，托盘多一个色点，那颗钮挪了：再点它照样收得起来
            menu.Owner = SelectionOverlayWindow.FrameOf(_root, more);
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

    /// <summary>A− / A+（打字时还有 Ctrl+= / Ctrl+-）：字号换一档。</summary>
    private void StepStyle(int step)
    {
        if (StyleOwner is { } owner)
        {
            Restyle(style => style.Stepped(step, owner));
        }
    }

    /// <summary>选中的序号改编号（1–99），记一步撤销。</summary>
    private void Renumber(int delta)
    {
        _menu?.Dismiss();
        if (_document.Selected is not { Kind: AnnotationKind.Counter } counter || _drag != Drag.None)
        {
            return;
        }

        var next = Math.Clamp(counter.Number + delta, 1, 99);
        if (_document.Commit(_document.Items.Select(item => item.Id == counter.Id ? item with { Number = next } : item)))
        {
            Changed();
            Announce(T("编号 {0}", next));
        }
    }

    /// <summary>吸管：先收下打着的字（收下就选中了它，取的颜色给它），再单击图上一点取色。</summary>
    private void BeginPicking()
    {
        _menu?.Dismiss();
        CommitText();
        _picking = true;
        UpdateCursor();
        ShowHint(T("单击取色，Esc 取消"));
    }

    /// <summary>取图上 point 的颜色给样式（取的是原图，不含标注）。</summary>
    private void PickColor(PointD point)
    {
        _picking = false;
        var x = Math.Clamp((int)point.X, 0, _width - 1);
        var y = Math.Clamp((int)point.Y, 0, _height - 1);
        var index = (y * _width + x) * 4;
        var rgb = (_bgra[index + 2] << 16) | (_bgra[index + 1] << 8) | _bgra[index];
        Restyle(style => style with { Custom = rgb });
        UpdateCursor();
        Announce(T("已取色 {0}", $"#{rgb:X6}"));
    }

    private void DeleteSelected()
    {
        if (_drag == Drag.None && _document.DeleteSelected())
        {
            Changed();
        }
    }

    /// <summary>Ctrl+D：选中的复制一份，往右下偏 12 DIP、放在最上面并选中。</summary>
    private void DuplicateSelected()
    {
        if (_drag != Drag.None || _document.Selected is not { } selected)
        {
            return;
        }

        var copy = Duplicate(selected, 12 * _scale).Kept(Kept, _scale);
        _document.Commit(_document.Items.Append(copy));
        _document.SelectedId = copy.Id;
        Changed();
    }

    /// <summary>复制一份（新 Id），序号换成下一个号。</summary>
    private Annotation Duplicate(Annotation original, double offset)
    {
        var copy = original.Duplicated(offset, offset);
        return copy.Kind == AnnotationKind.Counter ? copy with { Number = Annotation.NextCounter(_document.Items) } : copy;
    }

    /// <summary>方向键：选中的挪 1 DIP，按住 Shift 挪 10（接着挪的几下合成一步撤销，AnnotationDocument.Nudge）。</summary>
    private void Nudge(int dx, int dy)
    {
        if (_drag != Drag.None || _document.Selected is not { } selected)
        {
            return;
        }

        var step = (SelectionOverlayWindow.IsDown(VirtualKey.Shift) ? 10 : 1) * _scale;
        _document.Nudge(selected.Moved(dx * step, dy * step).Kept(Kept, _scale), Environment.TickCount64);
        Changed();
    }

    // ---- 一键打码

    private void AutoRedact()
    {
        _menu?.Dismiss();
        if (_busy || _cropping || _drag != Drag.None || _redaction is { IsCompleted: false })
        {
            return;
        }

        _redaction = RedactAsync();
    }

    /// <summary>
    /// 整张图认一遍（长的由 OcrService 切段），手机号、邮箱、银行卡号、身份证号、密钥各加一块打码（折行的密钥、私钥块要看整张图的行，
    /// 所以接好了再找，PLAN-v64），一起记一步撤销。识着的时候照样能标，拖着标注就等松手再落。
    /// </summary>
    private async Task RedactAsync()
    {
        CommitText();
        var style = ShownStyle;
        Announce(T("正在找要打码的内容"));
        string reason;
        try
        {
            var (_, lines) = await OcrService.RecognizeAsync(_bgra, _width, _height, joined: false);
            var found = Redaction.Boxes(lines);

            // 正拖着标注就等松手再落：中途改了列表，松手记的那一步撤销会把打码一起撤掉
            while (_drag != Drag.None)
            {
                await Task.Delay(50);
            }

            if (_closed)
            {
                return;
            }

            var existing = _document.Items.Where(item => item.Kind == AnnotationKind.Mosaic).Select(item => item.Rect);
            var areas = Redaction.Areas(found, new RectD(0, 0, _width, _height), existing, 3 * _scale, 2 * _scale);
            Log.Info($"screenshot.long-auto-redact count={areas.Count} lines={lines.Count}");
            if (areas.Count > 0)
            {
                _document.Commit(_document.Items.Concat(
                    areas.Select(box => new Annotation { Kind = AnnotationKind.Mosaic, Rect = box, Style = style }).ToList()));
                _document.SelectedId = null;
                Changed();
                Announce(T("已打码 {0} 处", areas.Count));
                return;
            }

            reason = T("没找到要打码的内容");
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.long-auto-redact-failed {ex.GetType().Name}");
            reason = T("识字失败，没有打码");
        }

        SystemSound.Beep();
        ShowHint(reason);
    }
}
