// 便签正文里 RichEdit 自己画不了、叠在它上下画的那几样（PLAN-v45 复查 C §7.4 / §8.1，照 mac NoteLayoutManager / NoteTaskBox /
// NoteImageAttachment；长相在 mac-whisker/notes.md「正文里的 Markdown」「任务」「正文里的图片」）：
// - 下面一层（字的后面）：代码块整块一块圆角底（墨 8%、control 圆角，左右对齐正文那一栏，上下比开头、收尾两行各多出 3）；引用左边一条 3 宽、
//   圆头、色条色（增强对比度时墨色）的竖线，贴着正文的左边线，连着的几行是一条，上下各收 1。代码块的字不再逐字垫底（NoteEditor.StyleLine）。
// - 上面一层（字的前面）：任务方框自己画（mac NoteTaskBox：圆角方框，待办只描边、进行中左半边填实、紧急红底感叹号、完成色条色底对勾、
//   取消变淡加一道横线）——RichEdit 里那个字照旧占位、照旧能点（点方框在 NoteEditor.Input），上面先垫一块纸色挡住它再画方框；
//   选中的图一圈强调色（2 宽、贴着图往外 1.5），选中或鼠标停在图上时右下角一个 12 的把手（强调色圆角方块 + 两条白斜线），
//   按着把手拖改宽度（拖的时候画一个新大小的框，松手才换，一步撤销，最小 40、最宽这一行的可用宽）。
// 两层都和正文框同一格；位置按 RichEdit 给的字的框（ITextRange.GetRect，正文 ScrollViewer 内容的坐标）算，只排可见的那一段上下各多一屏；
// 滚动时合成器拿正文 ScrollViewer 的滚动量直接挪这两层（表达式动画），不在界面线程上重排，滚停了再按新的一段排一遍。
// 正文改了、选区变了、正文框改了大小、排完一段样式、图片换上来：排一遍（同一拍里只排一次）。
// ponytail: 只排可见的上下各一屏；一屏里方框、引用、代码块、图加起来最多 MaxDecor 个（再多的不画，字形照旧露着）。
// ponytail: 方框竖向对着基线上方大写字母高的一半，大写字母高按字号 × 0.7 估（Segoe UI Variable 约 0.7）；mac 量的是字体的 capHeight。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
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

    /// <summary>拖把手改宽度的那一下：第几张图、在正文里哪、按下时指针的横坐标、图原来多宽、宽高比、新大小的框。</summary>
    private sealed class ImageDrag(int index, int position, double startX, double startWidth, double ratio, Border preview)
    {
        public int Index { get; } = index;
        public int Position { get; } = position;
        public double StartX { get; } = startX;
        public double StartWidth { get; } = startWidth;
        public double Ratio { get; } = ratio;
        public Border Preview { get; } = preview;
        public double Width { get; set; } = startWidth;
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
        if (_under is null || _over is null || _underHost is null || _overHost is null || _imageDrag is not null)
        {
            return;
        }

        _under.Children.Clear();
        _over.Children.Clear();
        _handle = null;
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
        // 垫的那块左右各收 1：光标竖线在这一格的边上时不被挡住
        Put(_over!, new Border { Width = Math.Max(cell.Width - 2, 1), Height = cell.Height, Background = paper, IsHitTestVisible = false },
            cell.X + 1, cell.Y);
        var (view, _) = TaskBoxView(state, box);
        Put(_over!, view, box.Rect.X, box.Rect.Y);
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

    /// <summary>
    /// 画一个方框（mac NoteTaskBox.draw，box 是外沿、圆角、描边、记号的线宽）：待办、进行中只描边（墨 72%），进行中左半边填实；紧急红底
    /// 白（或墨）感叹号；完成色条色底对勾；取消变淡的墨描边加一道横线。返回整块和那个记号（点方框变完成时对勾从左往右画出来用）。
    /// </summary>
    private (FrameworkElement View, FrameworkElement? Mark) TaskBoxView(NoteTaskState state, NoteStyles.TaskBox box)
    {
        var side = box.Rect.Width;
        var color = new SolidColorBrush(state switch
        {
            NoteTaskState.Urgent => Shade(NotePaper.TextColor(NoteColor.Red, _dark, faded: false, _contrast)),
            NoteTaskState.Done => Shade(_paper.TaskDone(_dark, _contrast)),
            NoteTaskState.Cancelled => Shade(_paper.FadedInk(_dark, _contrast)),
            _ => Shade(_paper.TaskStroke(_dark, _contrast)),
        });
        var filled = state is NoteTaskState.Urgent or NoteTaskState.Done;
        var grid = new Grid { Width = side, Height = side, IsHitTestVisible = false };
        grid.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(box.Corner),
            Background = filled ? color : null,
            BorderBrush = filled ? null : color,
            BorderThickness = new Thickness(filled ? 0 : box.Stroke),
        });
        if (state == NoteTaskState.Doing)
        {
            // 左半边填实（连描边那一圈）
            grid.Children.Add(new Border
            {
                Width = side / 2,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(box.Corner, 0, 0, box.Corner),
                Background = color,
            });
        }

        Point At(double x, double y) => new(side * x, side * y);
        Polyline Stroke(Brush ink, params Point[] points)
        {
            var line = new Polyline
            {
                Stroke = ink,
                StrokeThickness = box.Mark,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Points = new PointCollection(),
            };
            foreach (var point in points)
            {
                line.Points.Add(point);
            }

            return line;
        }

        FrameworkElement? mark = null;
        switch (state)
        {
            case NoteTaskState.Done:
                mark = Stroke(new SolidColorBrush(Rgb(_paper.TaskDoneMark(_dark, _contrast))), At(0.27, 0.52), At(0.43, 0.68), At(0.74, 0.35));
                grid.Children.Add(mark);
                break;
            case NoteTaskState.Urgent:
                var ink = new SolidColorBrush(Rgb(_paper.TaskUrgentMark(_dark)));
                grid.Children.Add(Stroke(ink, At(0.5, 0.25), At(0.5, 0.55)));
                var dot = box.Mark * 1.1;
                var center = At(0.5, 0.75);
                grid.Children.Add(new Ellipse
                {
                    Width = dot,
                    Height = dot,
                    Fill = ink,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(center.X - dot / 2, center.Y - dot / 2, 0, 0),
                });
                break;
            case NoteTaskState.Cancelled:
                grid.Children.Add(Stroke(color, At(0.3, 0.5), At(0.7, 0.5)));
                break;
        }

        return (grid, mark);
    }

    // ---- 图片：选中的一圈、把手、拖把手改宽度 ----

    /// <summary>可见那一段里的图：选中的描一圈强调色；选中或鼠标停着的、能改的（不是只读）右下角一个把手。</summary>
    private void DecorateImages(int from, int to, ref int count)
    {
        if (_images.Count == 0)
        {
            return;
        }

        var selection = Selection;
        var index = _text.AsSpan(0, from).Count(ObjectChar);
        for (var position = from; position < Math.Min(to + 1, _text.Length) && count < MaxDecor; position++)
        {
            if (_text[position] != ObjectChar)
            {
                continue;
            }

            var at = index++;
            var selected = selection.Location <= position && position < selection.End;
            if (!selected && _hoveredImage != position)
            {
                continue;
            }

            if (ImageRect(at, position) is not { } image)
            {
                continue;
            }

            var accent = new SolidColorBrush(Theme.AccentColor);
            if (selected)
            {
                // 2 宽、贴着图往外 1.5
                Put(_over!, new Border
                {
                    Width = image.Width + 7,
                    Height = image.Height + 7,
                    BorderThickness = new Thickness(2),
                    BorderBrush = accent,
                    CornerRadius = new CornerRadius(4),
                    IsHitTestVisible = false,
                }, image.X - 3.5, image.Y - 3.5);
            }

            if (!_readOnly)
            {
                var handle = Handle(accent);
                var imageIndex = at;
                var imagePosition = position;
                var bounds = image;
                handle.PointerPressed += (_, e) => StartImageDrag(handle, e, imageIndex, imagePosition, bounds);
                handle.PointerMoved += (_, e) => MoveImageDrag(e);
                handle.PointerReleased += (_, e) => EndImageDrag(handle, e, apply: true);
                handle.PointerCaptureLost += (_, _) => EndImageDrag(handle, null, apply: false);
                // 右下角里侧 1
                Put(_over!, handle, image.X + image.Width - 13, image.Y + image.Height - 13);
                _handle = handle;
            }

            count++;
        }
    }

    /// <summary>第 index 张图（在 position）画在上面那层的哪：宽是那一格的宽，高按显示的大小，底边在基线下面 0.2 高（插图时 ascent = 0.8 高）。</summary>
    private Rect? ImageRect(int index, int position)
    {
        if (index >= _images.Count || CharRect(position) is not { } rect || rect.Width < 2 || Baseline(position) is not { } baseline)
        {
            return null;
        }

        var height = Images?.CachedSize(_images[index].Id) is { } size ? DisplaySize(_images[index], size).Height : rect.Height;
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
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(3),
            Background = accent,
            Children = { Slash(3), Slash(6) },
        };
        handle.Loaded += (_, _) => handle.SetCursor(Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeNorthwestSoutheast));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(handle, T("图片宽度"));
        return handle;
    }

    private void StartImageDrag(UIElement handle, PointerRoutedEventArgs e, int index, int position, Rect image)
    {
        if (_readOnly || _overHost is null || _over is null || !e.GetCurrentPoint(_overHost).Properties.IsLeftButtonPressed)
        {
            return;
        }

        // 拖的时候画一个新大小的框（2 宽的强调色描边），松手才换
        var preview = new Border
        {
            Width = image.Width,
            Height = image.Height,
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Theme.AccentColor),
            IsHitTestVisible = false,
        };
        Put(_over, preview, image.X, image.Y);
        _imageDrag = new ImageDrag(index, position, e.GetCurrentPoint(_overHost).Position.X, image.Width,
            image.Width / Math.Max(image.Height, 1), preview);
        handle.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void MoveImageDrag(PointerRoutedEventArgs e)
    {
        if (_imageDrag is not { } drag || _overHost is null)
        {
            return;
        }

        var width = Math.Clamp(drag.StartWidth + e.GetCurrentPoint(_overHost).Position.X - drag.StartX, ImageMinWidth, Math.Max(AvailableWidth, ImageMinWidth));
        drag.Width = width;
        drag.Preview.Width = width;
        drag.Preview.Height = width / drag.Ratio;
        e.Handled = true;
    }

    /// <summary>松手：按拖到的宽改这张图（令牌里的宽度，一步撤销）；被系统收回指针就当没拖。</summary>
    private void EndImageDrag(UIElement handle, PointerRoutedEventArgs? e, bool apply)
    {
        if (_imageDrag is not { } drag)
        {
            return;
        }

        _imageDrag = null;
        if (e is not null)
        {
            handle.ReleasePointerCapture(e.Pointer);
            e.Handled = true;
        }

        if (apply && Math.Abs(drag.Width - drag.StartWidth) >= 1)
        {
            SetImageWidth((int)Math.Round(drag.Width), new[] { (drag.Index, drag.Position) });
        }

        QueueDecor();
    }

    /// <summary>鼠标在正文上挪：停在哪张图上（停到把手上不算离开）。</summary>
    private void OnDecorPointerMoved(object sender, PointerRoutedEventArgs e)
    {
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

        if (hovered != _hoveredImage)
        {
            _hoveredImage = hovered;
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
