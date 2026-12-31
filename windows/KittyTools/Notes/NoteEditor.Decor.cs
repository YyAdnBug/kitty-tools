// 便签正文里 RichEdit 自己画不了、叠在它上下画的那几样（PLAN-v45 复查 C §7.4 / §8.1，照 mac NoteLayoutManager / NoteTaskBox /
// NoteImageAttachment；长相在 mac-whisker/notes.md「正文里的 Markdown」「任务」「正文里的图片」）：
// - 下面一层（字的后面）：代码块整块一块圆角底（墨 8%、control 圆角，左右对齐正文那一栏，上下比开头、收尾两行各多出 3）；引用左边一条 3 宽、
//   圆头、色条色（增强对比度时墨色）的竖线，贴着正文的左边线，连着的几行是一条，上下各收 1。代码块的字不再逐字垫底（NoteEditor.StyleLine）。
// - 上面一层（字的前面）：任务方框自己画（mac NoteTaskBox：圆角方框，待办只描边、进行中左半边填实、紧急红底感叹号、完成色条色底对勾、
//   取消变淡加一道横线）——RichEdit 里那个字照旧占位、照旧能点（点方框在 NoteEditor.Input），上面先垫一块纸色挡住它再画方框；
//   图片四角圆角 6（RichEdit 切不了角：拿纸色盖住四个角）；选中的那张一圈强调色（2 宽、中线在图往外 1.5），选中或鼠标停在图上时右下角
//   一个 12 的把手（强调色圆角方块 + 两条白斜线），按着把手拖改宽度（图跟着手变大小、下面的字和这几样跟着挪，松手才写进正文，一步撤销；
//   Esc 回到原来的大小；最小 40、最宽这一行的可用宽）。
//   方框、按着 Ctrl 时的链接上光标换成手，图片上换成箭头（mac setsCursor）：RichEdit 自己的光标换不了，在那儿盖一小块带光标的，点它等于点
//   下面的字；图片那块只在鼠标停着时有（手指在图上照样能滚）。
// 两层都和正文框同一格；位置按 RichEdit 给的字的框（ITextRange.GetRect，正文 ScrollViewer 内容的坐标）算，只排可见的那一段上下各多一屏；
// 滚动时合成器拿正文 ScrollViewer 的滚动量直接挪这两层（表达式动画），不在界面线程上重排，滚停了再按新的一段排一遍。
// 正文改了、选区变了、正文框改了大小、排完一段样式、图片换上来：排一遍（同一拍里只排一次）。
// ponytail: 只排可见的上下各一屏；一屏里方框、引用、代码块、图加起来最多 MaxDecor 个（再多的不画，字形照旧露着）。
// ponytail: 方框竖向对着基线上方大写字母高的一半，大写字母高按字号 × 0.7 估（Segoe UI Variable 约 0.7）；mac 量的是字体的 capHeight。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal sealed partial class NoteEditor
{
    private const int MaxDecor = 400;
    private const double CapHeightRatio = 0.7;
    private const double ImageMinWidth = 40;

    /// <summary>图片四角的圆角（mac NoteImageLayout.corner）。</summary>
    private const double ImageCorner = 6;
    private const double HandleSide = 12;

    private Grid? _underHost;
    private Canvas? _under;
    private Grid? _overHost;
    private Canvas? _over;
    private bool _decorQueued;
    private bool _scrollHooked;

    /// <summary>鼠标停着的那张图（它那个 U+FFFC 的位置）；把手（拖的时候认指针在不在它上面）；正在拖的那一下。</summary>
    private int? _hoveredImage;
    private FrameworkElement? _handle;
    private ImageDrag? _imageDrag;

    /// <summary>停在图上的是手指（按着划过）：不盖那块带光标的，它挡住滚动。</summary>
    private bool _hoveredByTouch;

    /// <summary>按着 Ctrl 停在链接上时垫在指针下面的那一小块（光标是手，点它打开链接）。</summary>
    private CursorHost? _linkPad;

    /// <summary>拖把手改宽度的那一下：第几张图、在正文里哪、按下时指针的横坐标、图原来多宽、宽高比、跟着手变大小的那张图。</summary>
    private sealed class ImageDrag(int index, int position, double startX, double startWidth, double ratio, Grid preview)
    {
        public int Index { get; } = index;
        public int Position { get; } = position;
        public double StartX { get; } = startX;
        public double StartWidth { get; } = startWidth;
        public double Ratio { get; } = ratio;
        public Grid Preview { get; } = preview;
        public double Width { get; set; } = startWidth;

        /// <summary>正文里那张图现在按多宽放着、上次放的时刻和花了多久（放一次要解一遍图，隔够了再放）。</summary>
        public double Placed { get; set; } = startWidth;
        public long PlacedAt { get; set; }
        public double Cost { get; set; }
    }

    /// <summary>建上下两层（构造时调，正文框已经放进 _root 那一格）。</summary>
    private void BuildDecor()
    {
        var under = new Canvas();
        var underHost = new Grid { IsHitTestVisible = false, Children = { under } };
        var over = new Canvas();
        // 上面那层不垫底：空的地方点穿到正文框，只有把手接鼠标
        var overHost = new Grid { Children = { over } };
        (_under, _underHost, _over, _overHost) = (under, underHost, over, overHost);
        foreach (var host in new[] { underHost, overHost })
        {
            Grid.SetRow(host, 1);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(host, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            // 裁在正文框那一格里（里面那层跟着滚动挪，裁切挂在不动的外层上）
            var clipped = host;
            clipped.SizeChanged += (_, _) =>
            {
                clipped.Clip = new RectangleGeometry { Rect = new Rect(0, 0, clipped.ActualWidth, clipped.ActualHeight) };
                QueueDecor();
            };
        }

        _root.Children.Insert(_root.Children.IndexOf(_box), underHost);
        _root.Children.Add(overHost);
        _box.Loaded += (_, _) =>
        {
            HookScroll();
            QueueDecor();
        };
        _box.TextChanged += (_, _) => QueueDecor();
        _box.SelectionChanged += (_, _) => QueueDecor();
        _root.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnDecorPointerMoved), handledEventsToo: true);
        _root.PointerExited += (_, _) =>
        {
            HideLinkPad();
            if (_imageDrag is null && _hoveredImage is not null)
            {
                _hoveredImage = null;
                QueueDecor();
            }
        };
    }

    /// <summary>滚停了按新的那一段排一遍（滚的过程中合成器挪这两层，见 FollowScroll）。</summary>
    private void HookScroll()
    {
        _scroller ??= FindScroller(_box);
        if (_scroller is not { } scroller || _scrollHooked)
        {
            return;
        }

        _scrollHooked = true;
        scroller.ViewChanged += (_, args) =>
        {
            if (!args.IsIntermediate)
            {
                QueueDecor();
            }
        };
    }

    /// <summary>排一遍（同一拍里来几次只排一次）。</summary>
    private void QueueDecor()
    {
        if (_decorQueued)
        {
            return;
        }

        _decorQueued = true;
        DispatcherQueueSafe(() =>
        {
            _decorQueued = false;
            Decorate();
        });
    }

    /// <summary>这一层跟着正文滚：排的那一刻滚到 offset，之后滚了多少、合成器把这一层挪多少（滚动量的属性集，表达式动画）。</summary>
    private void FollowScroll(UIElement layer, double offset)
    {
        if (_scroller is not { } scroller)
        {
            return;
        }

        var scroll = ElementCompositionPreview.GetScrollViewerManipulationPropertySet(scroller);
        ElementCompositionPreview.SetIsTranslationEnabled(layer, true);
        var visual = ElementCompositionPreview.GetElementVisual(layer);
        var follow = visual.Compositor.CreateExpressionAnimation("Vector3(0, scroll.Translation.Y + start, 0)");
        follow.SetReferenceParameter("scroll", scroll);
        follow.SetScalarParameter("start", (float)offset);
        visual.StartAnimation("Translation", follow);
    }

    private void Decorate()
    {
        if (_under is null || _over is null || _underHost is null || _overHost is null)
        {
            return;
        }

        _under.Children.Clear();
        if (_imageDrag is { } dragging)
        {
            // 正拖着把手：跟着手的那张和把手留着（按着它呢），别的按图现在的大小重排
            for (var index = _over.Children.Count - 1; index >= 0; index--)
            {
                if (!ReferenceEquals(_over.Children[index], _handle) && !ReferenceEquals(_over.Children[index], dragging.Preview))
                {
                    _over.Children.RemoveAt(index);
                }
            }
        }
        else
        {
            _over.Children.Clear();
            _handle = null;
        }

        if (_text.Length == 0 || _box.XamlRoot is not { } root)
        {
            return;
        }

        try
        {
            HookScroll();
            var offset = _scroller?.VerticalOffset ?? 0;
            FollowScroll(_under, offset);
            FollowScroll(_over, offset);
            var viewport = _scroller is { ViewportHeight: > 0 } scroller ? scroller.ViewportHeight : _box.ActualHeight;
            var textWidth = Math.Max((_scroller is { ViewportWidth: > 0 } wide ? wide.ViewportWidth : _box.ActualWidth)
                                     - _box.Padding.Left - _box.Padding.Right, 0);
            // 只排可见的那一段，上下各多一屏（正文 ScrollViewer 内容的坐标：第一个字的 y 是 0）
            var from = Position(new Point(0, Math.Max(offset - viewport, 0)));
            var to = Position(new Point(textWidth, offset + 2 * viewport));
            var count = 0;
            if (_markdown)
            {
                count += DecorateCodeBlocks(from, to, textWidth);
            }

            DecorateLines(from, to, root.RasterizationScale, ref count);
            DecorateImages(from, to, ref count);
            if (_imageDrag is { } drag && ImageRect(drag.Index, drag.Position) is { } live)
            {
                // 图上面的字折行变了、滚了：左上角跟着
                Canvas.SetLeft(drag.Preview, live.X);
                Canvas.SetTop(drag.Preview, live.Y);
                PlaceHandle(drag);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.decor-failed {ex.GetType().Name}");
        }
    }

    private int Position(Point point)
        => Math.Clamp(_box.Document.GetRangeFromPoint(point, PointOptions.ClientCoordinates).StartPosition, 0, _text.Length);

    /// <summary>第 position 个字的框（正文 ScrollViewer 内容的坐标）；不在屏上也给（AllowOffClient）；拿不到给 null。</summary>
    private Rect? CharRect(int position)
    {
        if (position < 0 || position >= _text.Length)
        {
            return null;
        }

        try
        {
            _box.Document.GetRange(position, position + 1).GetRect(PointOptions.ClientCoordinates | PointOptions.AllowOffClient, out var rect, out _);
            return rect.Height > 0 ? rect : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>第 position 个字所在那一行的基线（内容坐标的 y）。</summary>
    private double? Baseline(int position)
    {
        try
        {
            _box.Document.GetRange(position, position + 1).GetPoint(
                HorizontalCharacterAlignment.Left, VerticalCharacterAlignment.Baseline, PointOptions.ClientCoordinates | PointOptions.AllowOffClient,
                out var point);
            return point.Y;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>内容坐标的框 → layer 里的框（只差平移）。</summary>
    private Rect ToLayer(UIElement host, Rect rect)
    {
        var origin = FromText(host, new Point(rect.X, rect.Y));
        return new Rect(origin.X, origin.Y, rect.Width, rect.Height);
    }

    private static void Put(Canvas layer, FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        layer.Children.Add(element);
    }

    /// <summary>代码块：整块一块圆角底（墨 8%，control 圆角），左右对齐正文那一栏，上下比开头、收尾两行各多出 CodePadding。</summary>
    private int DecorateCodeBlocks(int from, int to, double textWidth)
    {
        var count = 0;
        foreach (var block in _blocks)
        {
            if (block.Range.End < from || block.Range.Location > to || count >= MaxDecor)
            {
                continue;
            }

            if (CharRect(block.Open.Length > 0 ? block.Open.Location : block.Range.Location) is not { } first
                || CharRect(Math.Min(block.Close.Location, _text.Length - 1)) is not { } last)
            {
                continue;
            }

            var top = ToLayer(_underHost!, new Rect(0, first.Y - NoteStyles.CodePadding, textWidth, 1));
            var height = last.Y + last.Height - first.Y + 2 * NoteStyles.CodePadding;
            Put(_under!, new Border
            {
                Width = textWidth,
                Height = Math.Max(height, 1),
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                Background = new SolidColorBrush(Shade(_paper.CodeFill(_dark))),
            }, top.X, top.Y);
            count++;
        }

        return count;
    }

    /// <summary>一行行看：连着的引用行画一条竖线，任务行画方框。</summary>
    private void DecorateLines(int from, int to, double scale, ref int count)
    {
        var location = NoteText.Line(_text, from).Start;
        // 连着的引用：第一行、最后一行（行首到这一行的字的末尾）
        NoteRange? quoteFirst = null;
        var quoteLast = default(NoteRange);
        var paper = new SolidColorBrush(Rgb(_paper.Tone(_dark).Paper));
        while (count < MaxDecor)
        {
            var (start, end, contentsEnd) = NoteText.Line(_text, location);
            var role = NoteMarkdown.RoleAt(start, _blocks);
            var line = _text[start..contentsEnd];
            var quote = role is null && NoteStyles.ShapeOf(line, _markdown, role).Kind == NoteStyles.ShapeKind.Quote;
            if (quote)
            {
                quoteFirst ??= NoteRange.Of(start, contentsEnd);
                quoteLast = NoteRange.Of(start, contentsEnd);
            }

            var last = end <= location || end >= _text.Length || start > to;
            if (quoteFirst is { } first && (!quote || last))
            {
                QuoteBar(first, quoteLast);
                quoteFirst = null;
                count++;
            }

            if (role is null && NoteTasks.Box(line) is { } box && NoteTasks.StateOf(_text[start + box]) is { } state)
            {
                DrawBox(start + box, state, paper, scale);
                count++;
            }

            if (last)
            {
                break;
            }

            location = end;
        }
    }

    /// <summary>引用左边那条竖线：3 宽、圆头、色条色（增强对比度时墨色），贴着正文的左边线，从第一行字的顶到最后一行字的底、上下各收 1。
    /// 行的框按整行那一段字取（行首的「>」藏着时那一个字没有框）；最后一行再看它最后一个字（折了几行时整段的框不一定连着下面几行）。</summary>
    private void QuoteBar(NoteRange first, NoteRange last)
    {
        if (LineRect(first) is not { } top)
        {
            return;
        }

        var bottom = Math.Max(LineRect(last) is { } whole ? whole.Y + whole.Height : top.Y + top.Height,
            CharRect(Math.Max(last.End - 1, last.Location)) is { } tail ? tail.Y + tail.Height : 0);
        var at = ToLayer(_underHost!, new Rect(0, top.Y + 1, NoteStyles.QuoteBarWidth, 1));
        Put(_under!, new Border
        {
            Width = NoteStyles.QuoteBarWidth,
            Height = Math.Max(bottom - top.Y - 2, 1),
            CornerRadius = new CornerRadius(NoteStyles.QuoteBarWidth / 2),
            Background = new SolidColorBrush(Shade(_paper.QuoteBar(_dark, _contrast))),
        }, at.X, at.Y);
    }

    /// <summary>一行字（range）的框；空行取那个换行符的。</summary>
    private Rect? LineRect(NoteRange range)
    {
        if (range.Length == 0)
        {
            return CharRect(range.Location);
        }

        try
        {
            _box.Document.GetRange(range.Location, range.End).GetRect(PointOptions.ClientCoordinates | PointOptions.AllowOffClient, out var rect, out _);
            return rect.Height > 0 ? rect : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>一个任务方框：先垫一块纸色挡住 RichEdit 里那个字（它照旧占位、照旧能点），上面画方框。</summary>
    private void DrawBox(int position, NoteTaskState state, Brush paper, double scale)
    {
        if (TaskBoxAt(position, scale) is not { } placed)
        {
            return;
        }

        var (cell, box) = placed;
        // 垫的那块左右各收 1：光标竖线在这一格的边上时不被挡住。它带着手的光标，点它、右键它、在它上面滚都等于在下面的正文上
        var pad = Pad(e =>
        {
            if (!_composing && BoxAt(position) == position)
            {
                FlipBox(position);
                e.Handled = true;
            }
        }, Microsoft.UI.Input.InputSystemCursorShape.Hand);
        pad.IsHitTestVisible = !_readOnly;
        pad.Width = Math.Max(cell.Width - 2, 1);
        pad.Height = cell.Height;
        pad.Background = paper;
        pad.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            if (e.GetCurrentPoint(pad).Properties.IsRightButtonPressed)
            {
                _menuAt = (position, null, null);
            }
        }), handledEventsToo: true);
        pad.ContextFlyout = _box.ContextFlyout;
        Put(_over!, pad, cell.X + 1, cell.Y);
        var (view, _) = NoteTaskBox.Create(state, box, _paper, _dark, _contrast);
        Put(_over!, view, box.Rect.X, box.Rect.Y);
    }

    /// <summary>盖在正文上的一小块：光标是 shape，左键按下做 press，滚轮还给正文。光标用一直留着的那几个（ShotCursors）：
    /// 这几块排一遍就换一批，各建各的话鼠标正停着的那个可能被回收（issue #127）。</summary>
    private CursorHost Pad(Action<PointerRoutedEventArgs> press, Microsoft.UI.Input.InputSystemCursorShape shape)
    {
        var pad = new CursorHost();
        pad.Loaded += (_, _) => pad.SetCursor(ShotCursors.System(shape));
        pad.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(pad).Properties.IsLeftButtonPressed)
            {
                press(e);
            }
        };
        pad.PointerWheelChanged += ForwardWheel;
        return pad;
    }

    /// <summary>滚轮落在盖着的小块上（方框、链接、把手）：还给正文滚。</summary>
    private void ForwardWheel(object sender, PointerRoutedEventArgs e)
    {
        if (_scroller is { } scroller)
        {
            scroller.ChangeView(null, scroller.VerticalOffset - e.GetCurrentPoint(scroller).Properties.MouseWheelDelta, null);
            e.Handled = true;
        }
    }

    /// <summary>按着 Ctrl 停在链接上：指针下面垫一小块带手的光标的，点它打开链接（mac 按着 ⌘）；不是了就拿掉。</summary>
    private void ShowLinkPad(PointerRoutedEventArgs e)
    {
        if (_overHost is null)
        {
            return;
        }

        var at = e.GetCurrentPoint(_overHost).Position;
        var over = false;
        try
        {
            over = Down(Windows.System.VirtualKey.Control) && LinkAtPointer(e) is not null;
        }
        catch (Exception)
        {
            // 字正在换（还没排好）：当不在链接上
        }

        if (!over)
        {
            HideLinkPad();
            return;
        }

        if (_linkPad is null)
        {
            _linkPad = Pad(press =>
            {
                if (LinkAtPointer(press) is { } url)
                {
                    _ = Windows.System.Launcher.LaunchUriAsync(url);
                    press.Handled = true;
                }
            }, Microsoft.UI.Input.InputSystemCursorShape.Hand);
            (_linkPad.Width, _linkPad.Height) = (24, 24);
            (_linkPad.HorizontalAlignment, _linkPad.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
            _linkPad.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            _overHost.Children.Add(_linkPad);
        }

        _linkPad.Margin = new Thickness(at.X - 12, at.Y - 12, 0, 0);
    }

    private Uri? LinkAtPointer(PointerRoutedEventArgs e)
    {
        var at = TextPoint(e.GetCurrentPoint(_box).Position);
        return LinkAt(Position(at), at);
    }

    private void HideLinkPad()
    {
        if (_linkPad is not null)
        {
            _overHost?.Children.Remove(_linkPad);
            _linkPad = null;
        }
    }

    /// <summary>position 那个方框字的那一格和方框（上面那层的坐标）；拿不到给 null。点方框弹一下也用它（NoteEditor.TaskPop，传它自己那层）。</summary>
    private (Rect Cell, NoteStyles.TaskBox Box)? TaskBoxAt(int position, double scale, UIElement? host = null)
    {
        if (CharRect(position) is not { } rect || rect.Width <= 0 || Baseline(position) is not { } baseline)
        {
            return null;
        }

        var target = host ?? _overHost!;
        var cell = ToLayer(target, rect);
        var shift = cell.Y - rect.Y;
        var box = NoteStyles.TaskBoxGeometry(_fontSize, cell.X, cell.Width, baseline + shift, _fontSize * CapHeightRatio, scale);
        return (cell, box);
    }

    // ---- 图片：选中的一圈、把手、拖把手改宽度 ----

    /// <summary>可见那一段里的图：四角盖成圆的；鼠标停着的盖一块箭头光标的（点它 = 选中这张图）；正好选中这一张时描一圈强调色；
    /// 选中或鼠标停着的、能改的（不是只读）右下角一个把手。</summary>
    private void DecorateImages(int from, int to, ref int count)
    {
        if (_images.Count == 0)
        {
            return;
        }

        var selection = Selection;
        var paper = new SolidColorBrush(Rgb(_paper.Tone(_dark).Paper));
        var index = _text.AsSpan(0, from).Count(ObjectChar);
        for (var position = from; position < Math.Min(to + 1, _text.Length) && count < MaxDecor; position++)
        {
            if (_text[position] != ObjectChar)
            {
                continue;
            }

            var at = index++;
            // 正拖着的那张由跟着手的那一份画
            if (_imageDrag?.Position == position || ImageRect(at, position) is not { } image)
            {
                continue;
            }

            count++;
            var missing = _missing.Contains(_images[at].Id);
            Put(_over!, missing ? MissingView(image.Width, image.Height) : Corners(image.Width, image.Height, paper), image.X, image.Y);
            // 选区正好是这一张（mac selectedImageChar）；拖着时别的图上只有圆角
            var selected = selection.Length == 1 && selection.Location == position;
            var hovered = _hoveredImage == position;
            if (_imageDrag is not null || (!selected && !hovered))
            {
                continue;
            }

            if (hovered && !_hoveredByTouch)
            {
                Put(_over!, ImagePad(position, image), image.X, image.Y);
            }

            var accent = new SolidColorBrush(Theme.AccentColor);
            if (selected)
            {
                var ring = Ring(accent);
                (ring.Width, ring.Height) = (image.Width + 2 * RingReach, image.Height + 2 * RingReach);
                Put(_over!, ring, image.X - RingReach, image.Y - RingReach);
            }

            // 比把手还小的图不放把手（mac handleRect）
            if (!_readOnly && !missing && image.Width > HandleSide + 2 && image.Height > HandleSide + 2)
            {
                var handle = Handle(accent);
                var imageIndex = at;
                var imagePosition = position;
                var bounds = image;
                handle.PointerPressed += (_, e) => StartImageDrag(handle, e, imageIndex, imagePosition, bounds);
                handle.PointerMoved += (_, e) => MoveImageDrag(e);
                handle.PointerReleased += (_, _) => EndImageDrag(apply: true);
                handle.PointerCaptureLost += (_, _) => EndImageDrag(apply: false);
                handle.PointerWheelChanged += ForwardWheel;
                // 右下角里侧 1
                Put(_over!, handle, image.X + image.Width - HandleSide - 1, image.Y + image.Height - HandleSide - 1);
                (_handle, HandleImageForProbe) = (handle, image);
            }
        }
    }

    /// <summary>选中那一圈画到图外面多远：2 宽，中线在图往外 1.5（mac drawImageChrome）。</summary>
    private const double RingReach = 2.5;

    /// <summary>选中那一圈：中线的圆角 = 图的圆角 + 1.5（Border 的 CornerRadius 说的就是中线）。</summary>
    private static Border Ring(Brush accent) => new()
    {
        BorderThickness = new Thickness(2),
        BorderBrush = accent,
        CornerRadius = new CornerRadius(ImageCorner + 1.5),
        IsHitTestVisible = false,
    };

    /// <summary>图片上那块箭头光标的（mac setsCursor）：左键选中这张图（不进拖选；组字没确认时不抢，同 mac），右键出图片的菜单。</summary>
    private CursorHost ImagePad(int position, Rect image)
    {
        var pad = Pad(e =>
        {
            if (!_composing && position < _text.Length && _text[position] == ObjectChar)
            {
                Focus();
                SetSelection(new NoteRange(position, 1));
                e.Handled = true;
            }
        }, Microsoft.UI.Input.InputSystemCursorShape.Arrow);
        (pad.Width, pad.Height) = (image.Width, image.Height);
        pad.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        pad.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, e) =>
        {
            if (e.GetCurrentPoint(pad).Properties.IsRightButtonPressed)
            {
                _menuAt = (null, position, null);
            }
        }), handledEventsToo: true);
        pad.ContextFlyout = _box.ContextFlyout;
        return pad;
    }

    /// <summary>文件找不到的那张：纸上的虚线圆角框 + 图标 +「图片找不到了」（mac drawPlaceholder；令牌原样留着，图到了自己换上）。</summary>
    private Grid MissingView(double width, double height)
    {
        var ink = new SolidColorBrush(Ink(0.6));
        return new Grid
        {
            Width = width,
            Height = height,
            IsHitTestVisible = false,
            Children =
            {
                new Rectangle
                {
                    RadiusX = ImageCorner,
                    RadiusY = ImageCorner,
                    Stroke = new SolidColorBrush(Ink(0.35)),
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 4, 3 },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new FontIcon { Glyph = Glyphs.Image, FontSize = 15, Foreground = ink },
                        new TextBlock { Text = T("图片找不到了"), FontSize = 11, Foreground = ink, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            },
        };
    }

    /// <summary>四个纸色的角，盖在图上就是圆角 6。每个角往外多盖 1：图的边不一定落在整像素上，不露出一条细边。</summary>
    private static Microsoft.UI.Xaml.Shapes.Path Corners(double width, double height, Brush paper)
    {
        var radius = Math.Min(ImageCorner, Math.Min(width, height) / 2);
        var geometry = new PathGeometry();
        foreach (var (x, y, dx, dy) in new[] { (0d, 0d, 1, 1), (width, 0d, -1, 1), (width, height, -1, -1), (0d, height, 1, -1) })
        {
            var figure = new PathFigure { StartPoint = new Point(x - dx, y - dy), IsClosed = true };
            figure.Segments.Add(new LineSegment { Point = new Point(x + dx * radius, y - dy) });
            figure.Segments.Add(new LineSegment { Point = new Point(x + dx * radius, y) });
            figure.Segments.Add(new ArcSegment
            {
                Point = new Point(x, y + dy * radius),
                Size = new Size(radius, radius),
                SweepDirection = dx * dy > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise,
            });
            figure.Segments.Add(new LineSegment { Point = new Point(x - dx, y + dy * radius) });
            geometry.Figures.Add(figure);
        }

        return new Microsoft.UI.Xaml.Shapes.Path { Data = geometry, Fill = paper, IsHitTestVisible = false };
    }

    /// <summary>第 index 张图（在 position）画在上面那层的哪：宽是那一格的宽，高按显示的大小，底边在基线下面 0.2 高（插图时 ascent = 0.8 高）。</summary>
    private Rect? ImageRect(int index, int position)
    {
        if (index >= _images.Count || CharRect(position) is not { } rect || rect.Width < 2 || Baseline(position) is not { } baseline)
        {
            return null;
        }

        double height = _imageDrag is { } drag && drag.Index == index ? Math.Max(Math.Round(drag.Placed / drag.Ratio), 1)
            : _missing.Contains(_images[index].Id) ? MissingHeight
            : Images?.CachedSize(_images[index].Id) is { } size ? DisplaySize(_images[index], size).Height : rect.Height;
        var cell = ToLayer(_overHost!, rect);
        var shift = cell.Y - rect.Y;
        return new Rect(cell.X, baseline + shift - (int)(height * 0.8), cell.Width, height);
    }

    /// <summary>把手：12 的强调色圆角方块（圆角 3）+ 两条白斜线；光标是斜向拉伸。</summary>
    private static CursorHost Handle(Brush accent)
    {
        var white = new SolidColorBrush(Microsoft.UI.Colors.White);
        Line Slash(double inset) => new()
        {
            X1 = 12 - inset,
            Y1 = 3,
            X2 = 3,
            Y2 = 12 - inset,
            Stroke = white,
            StrokeThickness = 1.2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };

        var handle = new CursorHost
        {
            Width = HandleSide,
            Height = HandleSide,
            CornerRadius = new CornerRadius(3),
            Background = accent,
            Children = { Slash(3), Slash(6) },
        };
        handle.Loaded += (_, _) => handle.SetCursor(ShotCursors.System(Microsoft.UI.Input.InputSystemCursorShape.SizeNorthwestSoutheast));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(handle, T("图片宽度"));
        return handle;
    }

    private void StartImageDrag(FrameworkElement handle, PointerRoutedEventArgs e, int index, int position, Rect image)
    {
        if (_readOnly || _overHost is null || !e.GetCurrentPoint(_overHost).Properties.IsLeftButtonPressed ||
            !BeginImageDrag(handle, index, position, image, e.GetCurrentPoint(_overHost).Position.X))
        {
            return;
        }

        handle.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private bool BeginImageDrag(FrameworkElement handle, int index, int position, Rect image, double x)
    {
        if (_over is null || index >= _images.Count || !_imageBytes.TryGetValue(_images[index].Id, out var bytes))
        {
            return false;
        }

        // 选中它（mac setSelectedRange）；盖一张跟着手变大小的，外面一圈选中的描边
        SetSelection(new NoteRange(position, 1));
        Focus();
        var picture = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        _ = picture.SetSourceAsync(new MemoryStream(bytes, writable: false).AsRandomAccessStream());
        var ring = Ring(new SolidColorBrush(Theme.AccentColor));
        ring.Margin = new Thickness(-RingReach);
        var preview = new Grid
        {
            Width = image.Width,
            Height = image.Height,
            IsHitTestVisible = false,
            Children =
            {
                new Border
                {
                    CornerRadius = new CornerRadius(ImageCorner),
                    Background = new ImageBrush { ImageSource = picture, Stretch = Stretch.Fill },
                },
                ring,
            },
        };
        Put(_over, preview, image.X, image.Y);
        // 跟着手的那张盖在别的上面，把手再上面；别的几样等 Decorate 按图现在的大小重排（SetSelection、PlaceImage 都会叫它）
        Canvas.SetZIndex(preview, 1);
        Canvas.SetZIndex(handle, 2);
        _handle = handle;
        _imageDrag = new ImageDrag(index, position, x, image.Width, image.Width / Math.Max(image.Height, 1), preview);
        QueueDecor();
        return true;
    }

    private void MoveImageDrag(PointerRoutedEventArgs e)
    {
        if (_imageDrag is { } drag && _overHost is not null)
        {
            e.Handled = true;
            DragImageTo(drag, e.GetCurrentPoint(_overHost).Position.X);
        }
    }

    private void DragImageTo(ImageDrag drag, double x)
    {
        var width = Math.Clamp(Math.Round(drag.StartWidth + x - drag.StartX, MidpointRounding.AwayFromZero),
            ImageMinWidth, Math.Max(AvailableWidth, ImageMinWidth));
        if (width.Equals(drag.Width))
        {
            return;
        }

        drag.Width = width;
        drag.Preview.Width = width;
        drag.Preview.Height = width / drag.Ratio;
        PlaceHandle(drag);

        // 下面的字跟着挪：正文里那张也按新的宽放。放一次 RichEdit 要解一遍图：歇够它花的三倍、至少 50 ms 再放下一次
        if (System.Diagnostics.Stopwatch.GetElapsedTime(drag.PlacedAt).TotalMilliseconds >= Math.Max(50, drag.Cost * 3))
        {
            PlaceDragged(drag, (int)width);
        }
    }

    /// <summary>拖着时把手贴着跟手那张的右下角。</summary>
    private void PlaceHandle(ImageDrag drag)
    {
        if (_handle is { } handle)
        {
            Canvas.SetLeft(handle, Canvas.GetLeft(drag.Preview) + drag.Preview.Width - HandleSide - 1);
            Canvas.SetTop(handle, Canvas.GetTop(drag.Preview) + drag.Preview.Height - HandleSide - 1);
        }
    }

    /// <summary>拖着时正文里那张图按 width 放（null = 原来那样）：只改显示，图片表、正文都不动。</summary>
    private void PlaceDragged(ImageDrag drag, int? width)
    {
        if (drag.Index >= _images.Count || drag.Position >= _text.Length || _text[drag.Position] != ObjectChar)
        {
            return;
        }

        var image = _images[drag.Index];
        if (Images?.CachedSize(image.Id) is not { } size || !_imageBytes.TryGetValue(image.Id, out var bytes))
        {
            return;
        }

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        PlaceImage(drag.Position, width is { } live ? image with { Width = live } : image, size, bytes);
        drag.Placed = width ?? drag.StartWidth;
        drag.PlacedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        drag.Cost = System.Diagnostics.Stopwatch.GetElapsedTime(started, drag.PlacedAt).TotalMilliseconds;
    }

    /// <summary>自检：第一张图选中着时，拿它的把手开始拖 / 拖到比原来宽 delta / 松手；走的就是上面那几个，只是不经过指针。</summary>
    internal bool StartImageDragForProbe(int position)
        => _handle is { } handle && BeginImageDrag(handle, 0, position, HandleImageForProbe, 0);

    /// <summary>自检：把手挂在哪张图上（图那一块，把手在它右下角里侧）。</summary>
    internal Rect HandleImageForProbe { get; private set; }

    internal double DragImageForProbe(double delta)
    {
        if (_imageDrag is { } drag)
        {
            DragImageTo(drag, delta);
            return drag.Cost;
        }

        return -1;
    }

    internal void EndImageDragForProbe(bool apply) => EndImageDrag(apply);

    /// <summary>松手：按拖到的宽改这张图（令牌里的宽度，一步撤销）；被系统收回指针、按了 Esc 就回到原来的大小。</summary>
    private void EndImageDrag(bool apply)
    {
        if (_imageDrag is not { } drag)
        {
            return;
        }

        // 先清掉再放开指针：放开时同步来的「丢了指针」不再当成取消
        _imageDrag = null;
        _handle?.ReleasePointerCaptures();
        if (apply && Math.Abs(drag.Width - drag.StartWidth) >= 1)
        {
            SetImageWidth((int)drag.Width, new[] { (drag.Index, drag.Position) });
        }
        else if (!drag.Placed.Equals(drag.StartWidth))
        {
            PlaceDragged(drag, null);
        }

        QueueDecor();
    }

    /// <summary>Esc、换了一条、便签收起。</summary>
    private void CancelImageDrag() => EndImageDrag(apply: false);

    /// <summary>鼠标在正文上挪：停在哪张图上（停到把手上不算离开）。</summary>
    private void OnDecorPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        ShowLinkPad(e);
        if (_images.Count == 0 || _imageDrag is not null)
        {
            return;
        }

        if (_handle is not null && e.OriginalSource is DependencyObject source && Within(source, _handle))
        {
            return;
        }

        int? hovered;
        try
        {
            hovered = ImageAt(TextPoint(e.GetCurrentPoint(_box).Position));
        }
        catch
        {
            return;
        }

        var touch = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch;
        if (hovered != _hoveredImage || touch != _hoveredByTouch)
        {
            (_hoveredImage, _hoveredByTouch) = (hovered, touch);
            QueueDecor();
        }
    }

    /// <summary>这一点（内容坐标，TextPoint 给的）落在哪张图上（它那个 U+FFFC 的位置）；不在图上是 null。</summary>
    private int? ImageAt(Point point)
    {
        var position = Position(point);
        foreach (var at in new[] { position, position - 1 })
        {
            if (at >= 0 && at < _text.Length && _text[at] == ObjectChar && CharRect(at) is { } rect
                && point.X >= rect.X && point.X <= rect.X + rect.Width && point.Y >= rect.Y && point.Y <= rect.Y + rect.Height)
            {
                return at;
            }
        }

        return null;
    }

    private static bool Within(DependencyObject element, DependencyObject ancestor)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
