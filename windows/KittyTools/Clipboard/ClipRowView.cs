// 剪贴板列表的一行、分组标题、「＋ 新建片段」行（照 mac ClipRowView.swift / mac-whisker-clipboard「列表」）。
// 行 40：内边距 10、[勾选圈 15] 图标块 24、标题（14 号；代码 / JSON 等宽 13）、右侧「来源 · 多久前」或备注（最宽 220）、
// 标记（收藏夹胶囊、带格式、片段、黄色 ★）、按住 Ctrl 才出的数字键帽，间距都是 10。
// 图标块：颜色 = 色块 → 图片 = 缩略图 → 有来源程序 = 程序图标（代码 / JSON / 链接右下角加 11 的角标，链接取过预览后是网站图标）→ 网站图标 / 种类图标。
// 图片行（设置「列表里直接显示图片」，默认开）：64 高，图标块换成来源程序，标题那一格是一张 48 高、从顶上裁的图 + 宽×高；选中展开时这张图在
// 原地长到 108 高、整张放在棋盘格上（透镜只剩元信息行，同一张图不画两遍）。
// 都是代码建的，焦点不进来（焦点一直在搜索框）；事件由 ClipListView 接。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace KittyTools;

/// <summary>建一行时要知道的面板状态。</summary>
/// <param name="ImageRows">列表里直接显示图片（PLAN-v26 C2，设置 › 剪贴板「列表里直接显示图片」）。</param>
internal sealed record ClipRowContext(string Query, bool ShowsGroupPill, bool ShowsKeyHints, bool Multi, double Scale, bool ImageRows = false);

internal sealed partial class ClipRowView : Grid
{
    public const double Spacing = ClipLens.RowSpacing;

    private readonly Border _check;
    private readonly Border _keyCap;
    private readonly StackPanel _lead;

    /// <summary>标题那一格（图片行是图 + 宽×高）：勾选圈出来时它和图标块一起让开。</summary>
    private readonly FrameworkElement _middle;

    /// <summary>右侧那一格（备注 / 时间、标记、键帽）。留着引用：元素的 Parent 读出来可能是空的（2026-12-24 真机，列表一动就断）。</summary>
    private readonly StackPanel _right;
    private readonly double _scale;
    private bool _hovered;
    private bool _checked;
    private bool _selected;

    /// <summary>图片行（PLAN-v26 C2、PLAN-v48）：图那一格、里面裁着的那层、展开时整张的那层（第一次展开才建）；普通行都是 null。</summary>
    private readonly Grid? _picture;
    private readonly Border? _cropped;
    private FrameworkElement? _whole;

    /// <summary>图后面的「宽×高」；展开后元信息行里有、不画第二遍，靠图里的字搜到的照样留着（看得出为什么命中）。</summary>
    private readonly TextBlock? _caption;
    private readonly bool _keepsCaption;

    /// <summary>图片行里跟着展开挪的几格（图标块、「宽×高」、右侧，各 40 高）：平时在 64 的正中，展开时留在最上面那 40。</summary>
    private readonly FrameworkElement[] _cells = Array.Empty<FrameworkElement>();

    /// <summary>图片行展开到哪了：0 = 64 高的一行，1 = 图长到 108 高；这一段从哪儿走到哪儿。</summary>
    private double _expansion;
    private double _expandFrom;
    private double _expandTo;

    public ClipRowView(ClipEntry entry, int index, ClipRowContext context)
    {
        Entry = entry;
        Index = index;
        _scale = context.Scale;
        var picture = context.ImageRows && entry.Kind == ClipKind.Image;
        Height = ClipLens.Head;
        Padding = new Thickness(ClipLens.RowPadding, 0, ClipLens.RowPadding, 0);
        ColumnSpacing = Spacing;
        CornerRadius = new CornerRadius(ClipListLayout.HighlightRadius);
        Background = new SolidColorBrush(Colors.Transparent);
        // 三列：[勾选圈 + 图标块] 标题 [右侧文字 + 标记 + 键帽]。收起的东西不能占列，不然空列也吃一份间距
        // （标题会比透镜正文右移 10、右侧文字离右边线 20）；左右两组里各件自带左边距。
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _lead = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var right = _right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        // 多选时的勾选圈（15，品牌粉）。
        _check = new Border
        {
            Width = 15,
            Height = 15,
            CornerRadius = new CornerRadius(7.5),
            BorderThickness = new Thickness(1.2),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, Spacing, 0),
            Visibility = context.Multi ? Visibility.Visible : Visibility.Collapsed,
            Child = new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 9,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        _lead.Children.Add(_check);
        _lead.Children.Add(IconTile(entry, context.Scale, showsThumbnail: !picture));
        Children.Add(_lead);

        // 标题。和右侧文字之间至少空 28（mac：间距 10 + 弹性空白最窄 8 + 间距 10）
        var title = TitleBlock(entry, entry.Form, context.Query, picture, context.Multi);
        title.Margin = new Thickness(0, 0, 8 + Spacing, 0);
        if (picture)
        {
            _picture = PictureFrame(entry, context.Scale, out _cropped);
            _caption = title;
            _keepsCaption = context.Query.Length > 0 && ClipboardStore.OcrSnippet(entry, context.Query) is not null;
            var captionCell = new Border { Child = title };
            var middle = new Grid { ColumnSpacing = Spacing };
            middle.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            middle.Children.Add(_picture);
            SetColumn(captionCell, 1);
            middle.Children.Add(captionCell);
            SetColumn(middle, 1);
            Children.Add(middle);
            _middle = middle;
            _cells = new FrameworkElement[] { _lead, captionCell, right };
            foreach (var cell in _cells)
            {
                cell.Height = ClipLens.Head;
                cell.VerticalAlignment = VerticalAlignment.Top;
            }

            ApplyExpansion(0);
        }
        else
        {
            SetColumn(title, 1);
            Children.Add(title);
            _middle = title;
        }

        // 右侧：有备注写备注，没有就写「来源 · 多久前」
        var hasNote = !string.IsNullOrWhiteSpace(entry.Note);
        right.Children.Add(new TextBlock
        {
            Text = hasNote ? OneLine(entry.Note!) : Trailing(entry),
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = hasNote ? Theme.SecondaryText() : Tertiary(),
            MaxWidth = ClipLens.TrailingMax,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        });

        // 整行合着念的那一句：标题、备注（来源 · 多久前），后面跟着画出来的标记，顺序同右侧（mac accessibilityElement(children: .combine)）
        var spoken = new List<string> { TitleText(entry), hasNote ? entry.Note! : Trailing(entry) };

        // 标记（收藏夹胶囊、带格式、片段、星），各连它前面的间距；没收藏时星连间距都不占。
        if (context.ShowsGroupPill && ClipboardService.Instance?.Store.GroupName(entry.GroupId) is { } group)
        {
            spoken.Add(group);
            right.Children.Add(new Border
            {
                Margin = new Thickness(Spacing, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = Theme.Corner("Kitty.Corner.Control"),
                Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(20, 128, 128, 128)),
                Height = 16,
                Padding = new Thickness(6, 0, 6, 0),
                Child = new TextBlock { Text = group, FontSize = 11, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center },
            });
        }

        if (entry.Rich)
        {
            spoken.Add(T("带格式"));
            right.Children.Add(Marker(Glyphs.RichText, Tertiary(), T("带格式"), tip: true));
        }

        if (entry.Snippet)
        {
            spoken.Add(T("片段"));
            right.Children.Add(Marker(Glyphs.Snippet, Theme.SecondaryText(), T("片段"), tip: true));
        }

        if (entry.Favorite)
        {
            spoken.Add(T("已收藏"));
            right.Children.Add(Marker(Glyphs.StarFilled, Theme.Brush("Kitty.Favorite", Color.FromArgb(255, 255, 204, 0)), T("已收藏")));
        }

        // 按住 Ctrl 才出的数字键帽（前 9 行）：写全「Ctrl+1」（mac「⌘1」，PLAN-v39 对齐，原来只写数字）；多选时不出（mac）。
        _keyCap = KeyCap.Create(index < 9 ? $"Ctrl+{index + 1}" : string.Empty);
        _keyCap.VerticalAlignment = VerticalAlignment.Center;
        _keyCap.Margin = new Thickness(Spacing, 0, 0, 0);
        _keyHinted = context.ShowsKeyHints;
        _multi = context.Multi;
        ApplyKeyHint();
        right.Children.Add(_keyCap);
        SetColumn(right, 2);
        Children.Add(right);

        AutomationProperties.SetName(this, string.Join("，", spoken));
        BackgroundTransition = HoverFade();
        ApplyBackground();

        // 名字已经是整行合着念的一句：里面的字不再单独念一遍
        foreach (var child in Children)
        {
            SpokenGroup.Silence(child);
        }
    }

    private bool _keyHinted;
    private bool _multi;

    internal ClipEntry Entry { get; }

    internal int Index { get; }

    /// <summary>悬停的底 0.10 秒淡进淡出（mac Style.Curve.hover），行和卡片共用；关了动画效果时直接换。</summary>
    internal static BrushTransition? HoverFade()
        => Motion.Reduced ? null : new BrushTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds) };

    public void SetHovered(bool hovered)
    {
        _hovered = hovered;
        ApplyBackground();
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        ApplyBackground();
        AutomationProperties.SetItemStatus(this, selected ? T("已选中") : string.Empty);
    }

    /// <summary>
    /// 多选：null = 不在多选状态（勾选圈收起）。进出多选时勾选圈淡进淡出、图标块和标题沿 curve 让开 / 合拢（mac HStack 里的 if，跟着换选中那次 transaction）；
    /// 勾上、去掉时圈换个样子（mac symbolEffect(.replace)）。
    /// </summary>
    public void SetChecked(bool? isChecked, MotionCurve curve)
    {
        var multi = isChecked is not null;
        var modeChanged = multi != (_check.Visibility == Visibility.Visible);
        var swapped = multi && !modeChanged && (isChecked == true) != _checked;
        var moves = XamlRoot is not null && MotionCurves.Effective(curve, Motion.Reduced) is not null;
        _checked = isChecked == true;
        _multi = multi;
        if (modeChanged && moves)
        {
            Motion.FadeOnCollapse(_check, MotionCurves.Of(curve)!.Value.SettleSeconds);
        }
        else if (modeChanged)
        {
            Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetImplicitHideAnimation(_check, null);
        }

        _check.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
        if (modeChanged && multi)
        {
            Motion.Unfade(_check);
        }

        if (modeChanged && moves)
        {
            const double room = 15 + Spacing;
            var from = multi ? -room : room;
            Motion.SlideFrom((FrameworkElement)_lead.Children.Last(), from, 0, curve);
            Motion.SlideFrom(_middle, from, 0, curve);
            if (multi)
            {
                Motion.FadeUp(_check, curve);
            }
        }

        var accent = Theme.AccentColor;
        _check.Background = new SolidColorBrush(_checked ? accent : Colors.Transparent);
        _check.BorderBrush = _checked ? new SolidColorBrush(accent) : Theme.SecondaryText();
        _check.Child.Visibility = _checked ? Visibility.Visible : Visibility.Collapsed;
        if (swapped && XamlRoot is not null)
        {
            Motion.Grow(_check, 0.6f);
        }

        ApplyKeyHint();
        ApplyBackground();
    }

    public void SetKeyHint(bool show)
    {
        _keyHinted = show;
        ApplyKeyHint();
    }

    /// <summary>键帽从 0.9 长出来，每行错开 15 ms，它左边那几样同时让开 / 合拢（mac）。</summary>
    private void ApplyKeyHint()
    {
        var shown = _keyHinted && !_multi && Index < 9;
        if (shown == (_keyCap.Visibility == Visibility.Visible && _keyCap.IsHitTestVisible))
        {
            return;
        }

        // 缩回去的那一会儿不占地方：左边那几样当场就到位，从原处滑过去
        var width = _keyCap.ActualWidth;
        _keyCap.Margin = new Thickness(shown ? Spacing : -width, 0, 0, 0);
        Motion.Toggle(_keyCap, shown, 0.9f, spring: Motion.KeyCap, delayMs: Index * 15);
        if (XamlRoot is null)
        {
            return;
        }

        if (shown)
        {
            _keyCap.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            width = _keyCap.DesiredSize.Width - Spacing;
        }

        foreach (var neighbour in _right.Children.OfType<FrameworkElement>().TakeWhile(child => !ReferenceEquals(child, _keyCap)))
        {
            Motion.SlideFrom(neighbour, (shown ? 1 : -1) * (width + Spacing), Motion.KeyCap, Index * 15);
        }
    }

    /// <summary>链接的预览取到了（带网站图标）：图标块重画一次。</summary>
    public void RefreshIcon()
    {
        _lead.Children.RemoveAt(_lead.Children.Count - 1);
        _lead.Children.Add(IconTile(Entry, _scale, showsThumbnail: _picture is null));
    }

    /// <summary>勾中的行铺品牌粉 0.14；悬停（不是选中行）出 Fill.Hover；选中行的底是列表背后那块高亮。</summary>
    private void ApplyBackground()
    {
        if (_checked)
        {
            var accent = Theme.AccentColor;
            Background = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
        }
        else if (_hovered && !_selected)
        {
            Background = Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0));
        }
        else
        {
            Background = new SolidColorBrush(Colors.Transparent);
        }
    }

    // ---- 图片行的展开（mac RowPicture / ClipRowView.expanded）

    /// <summary>
    /// 图片行展开（选中、透镜开着）或收回；普通行什么都不做。animated：从此刻的样子走起，列表每帧按换选中那条曲线叫 StepExpansion；不带动画直接到位。
    /// </summary>
    public void SetExpanded(bool expanded, bool animated)
    {
        if (_picture is null)
        {
            return;
        }

        _expandFrom = _expansion;
        _expandTo = expanded ? 1 : 0;
        if (expanded && _whole is null)
        {
            _whole = ClipLensView.WholePicture(Entry, _scale);
            _picture.Children.Add(_whole);
        }

        ApplyExpansion(animated ? _expansion : _expandTo);
    }

    public void StepExpansion(double progress)
    {
        if (_picture is not null && _expansion != _expandTo)
        {
            ApplyExpansion(progress >= 1 ? _expandTo : _expandFrom + (_expandTo - _expandFrom) * progress);
        }
    }

    private void ApplyExpansion(double value)
    {
        _expansion = value;
        var small = ClipLens.PictureSize(Entry.Width, Entry.Height, expanded: false);
        var large = ClipLens.PictureSize(Entry.Width, Entry.Height, expanded: true);
        _picture!.Width = small.Width + (large.Width - small.Width) * value;
        _picture.Height = small.Height + (large.Height - small.Height) * value;
        Height = ClipLens.ImageRow + (ClipLens.HeadOf(ClipKind.Image, imageRows: true) - ClipLens.ImageRow) * value;
        var shown = Math.Clamp(value, 0, 1);
        var top = new Thickness(0, (ClipLens.ImageRow - ClipLens.Head) / 2 * (1 - shown), 0, 0);
        foreach (var cell in _cells)
        {
            cell.Margin = top;
        }

        // 两层交叉淡入淡出：裁着的（从顶上裁）↔ 棋盘格上的整张
        _cropped!.Opacity = 1 - shown;
        if (_whole is not null)
        {
            _whole.Opacity = shown;
        }

        _caption!.Opacity = _keepsCaption ? 1 : 1 - shown;
    }

    /// <summary>图片行标题那一格的图：按比例的框（Core PictureSize），平时填满、从顶上裁。解码到这张图自己的像素宽（最多 640）。</summary>
    private static Grid PictureFrame(ClipEntry entry, double scale, out Border cropped)
    {
        var frame = new Grid
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 128, 128, 128)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, ClipLens.ImagePadding, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var layer = new Border
        {
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(20, 128, 128, 128)),
            // 外框的圆角去掉 1 的描边
            CornerRadius = new CornerRadius(Math.Max(0, frame.CornerRadius.TopLeft - 1)),
        };
        void Show(ImageSource source) => layer.Background = new ImageBrush
        {
            ImageSource = source,
            Stretch = Stretch.UniformToFill,
            AlignmentY = AlignmentY.Top,
        };
        var pixels = (int)Math.Min(640, Math.Ceiling(ClipLens.PictureSize(entry.Width, entry.Height, expanded: false).Width * Math.Max(1, scale)));
        if (ClipIcons.Strip(entry.Id, Paths.ImagesFile(entry.Id), pixels, Show) is { } cached)
        {
            Show(cached);
        }

        frame.Children.Add(layer);
        cropped = layer;
        return frame;
    }

    private FontIcon? Star => _right.Children.OfType<FontIcon>().FirstOrDefault(icon => icon.Glyph == Glyphs.StarFilled);

    /// <summary>建这一行时收藏着没有（条目是仓库里那一份，之后会原地改，不能事后问它）。</summary>
    internal bool Starred => Star is not null;

    /// <summary>刚插进列表的（新复制进来、撤销删除）：图标块从 0.85 弹出来（mac IconPop）；淡入是整行的事。</summary>
    public void PopIcon() => Motion.Grow((FrameworkElement)_lead.Children.Last(), 0.85f, fades: false);

    /// <summary>刚收藏 / 取消收藏、重建出来的：星从 0.4 弹出来 / 缩回去，它左边那几样同时挤开 / 合拢（mac pop）。</summary>
    public void FlipStar()
    {
        var markers = _right.Children;
        var star = Star;
        if (star is null)
        {
            // 已经没有星了：临时放一颗不占地方的在它原来那儿，缩完拿掉
            var gone = Marker(Glyphs.StarFilled, Theme.Brush("Kitty.Favorite", Color.FromArgb(255, 255, 204, 0)), string.Empty);
            gone.Margin = new Thickness(-gone.FontSize, 0, 0, 0);
            markers.Insert(markers.IndexOf(_keyCap), gone);
            gone.Loaded += (_, _) => Motion.ShrinkOut(gone, 0.4f, () => markers.Remove(gone), 0.5, MotionCurves.Of(MotionCurve.Pop));
        }
        else
        {
            Motion.CheerIn(star, 0.4f);
        }

        foreach (var neighbour in markers.OfType<FrameworkElement>().TakeWhile(child => !ReferenceEquals(child, star) && !ReferenceEquals(child, _keyCap)))
        {
            if (neighbour is not FontIcon { Glyph: Glyphs.StarFilled })
            {
                Motion.SlideFrom(neighbour, star is null ? -StarRoom : StarRoom, 0, MotionCurve.Pop);
            }
        }
    }

    /// <summary>星连它前面的间距占多宽。</summary>
    private const double StarRoom = 11 + Spacing;

    /// <summary>行尾的一个标记，连它前面的间距。tip：指上去说是什么（mac .help：带格式、片段有，★ 没有）。</summary>
    private static FontIcon Marker(string glyph, Brush brush, string name, bool tip = false)
    {
        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 11,
            Foreground = brush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(Spacing, 0, 0, 0),
        };
        AutomationProperties.SetName(icon, name);
        if (tip)
        {
            ToolTipService.SetToolTip(icon, name);
        }

        return icon;
    }

    private static Brush Tertiary() => Theme.TertiaryText();

    /// <summary>路径的最后一段；盘根（D:\）没有最后一段，用整条路径。</summary>
    internal static string FileName(string path) => System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path;

    /// <summary>行标题（同 mac ClipItem.title）。</summary>
    public static string TitleText(ClipEntry entry) => entry.Kind switch
    {
        ClipKind.Image => entry.Width > 0 ? T("图片 {0}×{1}", entry.Width, entry.Height) : T("图片"),
        ClipKind.Files => L10n.List(entry.Files.Select(FileName)),
        _ => ClipLens.TextTitle(entry.Text) is { Length: > 0 } title ? title : T("（空白）"),
    };

    /// <summary>
    /// 标题（mac ClipRowView.title）：有搜索词且命中不在开头时从命中处摘录（前 12 字 + 「…」），命中词黄 0.35 底；标题本来就显示得全的文本不摘录
    /// （这时透镜没有正文区，摘录会把开头藏起来），多选时行首多一个勾选圈、标题列变窄，照旧摘录。图片靠识别文字搜到的，「图片 宽×高」后面接命中的那段
    /// （图片行里图已经在前面，只写次要字色的「宽×高」）。
    /// </summary>
    internal static TextBlock TitleBlock(ClipEntry entry, ContentForm? form, string query, bool picture, bool multi)
    {
        var code = form is ContentForm.Code or ContentForm.Json;
        var full = picture && entry.Width > 0 ? $"{entry.Width}×{entry.Height}" : TitleText(entry);
        var text = full;
        if (query.Length > 0)
        {
            text = entry.Kind switch
            {
                ClipKind.Text when multi || !ShowsWholeText(entry, form)
                    => Search.Excerpt(entry.Text is { Length: > 20_000 } body ? body[..20_000] : entry.Text ?? string.Empty, query, before: 12, after: 160) is { } excerpt
                        ? ClipLens.TextTitle(excerpt)
                        : full,
                ClipKind.Files => Search.Excerpt(full, query, before: 12, after: 160) ?? full,
                ClipKind.Image when ClipboardStore.OcrSnippet(entry, query) is { } hit => $"{full} · {hit}",
                _ => full,
            };
        }

        var block = new TextBlock
        {
            Text = text,
            FontSize = code ? 13 : Theme.FontSize("Kitty.FontSize.RowTitle"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (code)
        {
            block.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        }

        if (picture)
        {
            block.Foreground = Theme.SecondaryText();
        }

        if (query.Length > 0)
        {
            var highlighter = new TextHighlighter
            {
                Background = new SolidColorBrush(Color.FromArgb(89, 255, 204, 0)),
            };
            foreach (var (start, length) in Search.HitRanges(text, query))
            {
                highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
            }

            if (highlighter.Ranges.Count > 0)
            {
                block.TextHighlighters.Add(highlighter);
            }
        }

        return block;
    }

    /// <summary>
    /// 标题已经把整条文本原样显示出来了（mac showsWholeText）：透镜不再把同一句话画第二遍，有搜索词也不摘录。只看条目自己的数据；
    /// 量一次字宽要几十微秒，按条目缓存、正文和算宽用到的几样没变就接着用（有搜索词时每一行的标题都要问一次）。
    /// </summary>
    internal static bool ShowsWholeText(ClipEntry entry, ContentForm? form)
    {
        if (entry.Kind != ClipKind.Text)
        {
            return false;
        }

        var key = (entry.Text, entry.Rich, entry.Snippet, entry.Favorite);
        if (WholeTexts.TryGetValue(entry, out var cached) && cached.Key == key)
        {
            return cached.Shows;
        }

        var shows = ClipLens.ShowsWholeText(entry.Text, entry.Rich, entry.Snippet, entry.Favorite, MeasureTitle);
        WholeTexts.AddOrUpdate(entry, new WholeText(key, shows));
        return shows;
    }

    private sealed record WholeText((string? Text, bool Rich, bool Snippet, bool Favorite) Key, bool Shows);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ClipEntry, WholeText> WholeTexts = new();

    /// <summary>行标题 14 号的宽度（DirectWrite 排一次）。</summary>
    private static double MeasureTitle(string title)
    {
        _measure ??= new TextBlock { FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"), TextWrapping = TextWrapping.NoWrap };
        _measure.Text = title;
        _measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return _measure.DesiredSize.Width;
    }

    private static TextBlock? _measure;

    /// <summary>「来源 · 多久前」（没有来源只写时间）。</summary>
    private static string Trailing(ClipEntry entry)
        => string.IsNullOrEmpty(entry.SourceTitle) ? Relative(entry.CopiedAt) : $"{entry.SourceTitle} · {Relative(entry.CopiedAt)}";

    private static string OneLine(string text) => ClipLens.TextTitle(text);

    /// <summary>「3 分钟前」（行的右侧、卡片的右上角，读屏念的也是它）。</summary>
    internal static string Relative(long copiedAt)
    {
        var then = DateTimeOffset.FromUnixTimeMilliseconds(copiedAt).ToLocalTime();
        var span = DateTimeOffset.Now - then;
        if (span.TotalSeconds < 60)
        {
            return T("刚刚");
        }

        if (span.TotalMinutes < 60)
        {
            return T("{0} 分钟前", (int)span.TotalMinutes);
        }

        if (then.Date == DateTime.Today)
        {
            return T("{0} 小时前", (int)span.TotalHours);
        }

        if (then.Date == DateTime.Today.AddDays(-1))
        {
            return T("昨天");
        }

        var days = (DateTime.Today - then.Date).Days;
        return days < 7 ? T("{0} 天前", days) : then.Date.Year == DateTime.Today.Year ? T("{0:M月d日}", then.Date) : T("{0:yyyy年M月d日}", then.Date);
    }

    /// <summary>分组标题的日期（今天 / 昨天 / 10月26日，跨年带年份）。</summary>
    public static string DateLabel(long copiedAt)
    {
        var local = DateTimeOffset.FromUnixTimeMilliseconds(copiedAt).ToLocalTime().Date;
        var today = DateTime.Today;
        if (local == today)
        {
            return T("今天");
        }

        if (local == today.AddDays(-1))
        {
            return T("昨天");
        }

        return local.Year == today.Year ? T("{0:M月d日}", local) : T("{0:yyyy年M月d日}", local);
    }

    /// <summary>分组按的那一天（本地零点的 ticks）：过了午夜只改标题不换组。</summary>
    public static long DayKey(long copiedAt) => DateTimeOffset.FromUnixTimeMilliseconds(copiedAt).ToLocalTime().Date.Ticks;

    /// <summary>
    /// 行首 24 的图标块（mac IconTile）：颜色 = 色块（透明时垫棋盘格）；图片 = 缩略图；文本、文件 = 来源程序的图标，JSON / 代码 / 链接在右下角加
    /// 11 的角标（链接取过预览后是网站图标）；都没有时是网站图标或种类图标（中性的一块，不带家族色）。
    /// showsThumbnail：图片画缩略图；图片行里图另有一格，这里是来源程序（没有就是种类图标）。
    /// </summary>
    public static FrameworkElement IconTile(ClipEntry entry, double scale, bool showsThumbnail = true)
    {
        const double side = 24;
        var corner = new CornerRadius(side * 0.225);
        var form = entry.Form;

        // 颜色：色块（垫棋盘格，白 0.2 内描边）。
        if (form == ContentForm.Color && ContentForms.Color(entry.Text) is { } rgba)
        {
            var swatch = new Grid { Width = side, Height = side, CornerRadius = corner };
            if (rgba.Alpha < 1)
            {
                swatch.Children.Add(Checker(side, side));
            }

            swatch.Children.Add(new Border
            {
                CornerRadius = corner,
                Background = new SolidColorBrush(Color.FromArgb(
                    (byte)Math.Round(rgba.Alpha * 255), (byte)Math.Round(rgba.Red * 255),
                    (byte)Math.Round(rgba.Green * 255), (byte)Math.Round(rgba.Blue * 255))),
                BorderBrush = new SolidColorBrush(Color.FromArgb(51, 255, 255, 255)),
                BorderThickness = new Thickness(1),
            });
            swatch.VerticalAlignment = VerticalAlignment.Center;
            return swatch;
        }

        var hairline = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 128, 128, 128));
        var tile = new Border
        {
            Width = side,
            Height = side,
            CornerRadius = corner,
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(20, 128, 128, 128)),
            VerticalAlignment = VerticalAlignment.Center,
        };

        // 图片：缩略图铺满裁切。
        if (entry.Kind == ClipKind.Image && showsThumbnail)
        {
            tile.BorderBrush = hairline;
            tile.BorderThickness = new Thickness(1);
            void Show(ImageSource image) => tile.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
            if (ClipIcons.Thumbnail(entry.Id, Paths.ImagesFile(entry.Id), scale, Show) is { } cached)
            {
                Show(cached);
            }

            return tile;
        }

        // 种类图标：来源图标、网站图标都没有时露出来的那一块
        var glyph = KindGlyph(entry, form);
        tile.Child = new FontIcon { Glyph = glyph, FontSize = 14.2, Foreground = Theme.PrimaryText() };

        // 链接取过预览、网站有图标：有来源图标时当角标，没有时就是图标本身（mac favicon；设置里关了链接预览时不用）
        void WithFavicon(Action<ImageSource> show)
        {
            if (form == ContentForm.Link && LinkPreviewService.Enabled && LinkPreviewRules.SingleUrl(entry.Text) is { } link &&
                LinkPreviewService.Peek(link)?.IconBytes is { Length: > 0 } bytes &&
                ClipIcons.Favicon(link, bytes, show) is { } cached)
            {
                show(cached);
            }
        }

        if (!ClipIcons.HasAppIcon(entry.SourceExe))
        {
            WithFavicon(image =>
            {
                tile.Child = null;
                tile.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
                tile.BorderBrush = hairline;
                tile.BorderThickness = new Thickness(1);
            });
            return tile;
        }

        // 有来源程序：图标取到了就换成它；代码 / JSON / 链接右下角加 11 的角标（往外探 2）。
        var grid = new Grid { Width = side, Height = side, VerticalAlignment = VerticalAlignment.Center };
        grid.Children.Add(tile);
        var app = new Border { Width = side, Height = side };
        grid.Children.Add(app);
        Border? badge = null;
        if (form is ContentForm.Code or ContentForm.Json or ContentForm.Link)
        {
            badge = new Border
            {
                Width = 11,
                Height = 11,
                CornerRadius = new CornerRadius(11 * 0.225),
                Background = Theme.Brush("Kitty.CardSolid", Color.FromArgb(255, 251, 251, 251)),
                BorderBrush = hairline,
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -2, -2),
                Visibility = Visibility.Collapsed,
                Child = new FontIcon { Glyph = glyph, FontSize = 7.7, Foreground = Theme.PrimaryText() },
            };
            var mark = badge;
            WithFavicon(image => mark.Child = new Microsoft.UI.Xaml.Controls.Image { Source = image, Stretch = Stretch.Uniform, Margin = new Thickness(1) });
            grid.Children.Add(badge);
        }

        void ShowApp(ImageSource image)
        {
            app.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
            tile.Visibility = Visibility.Collapsed;
            if (badge is not null)
            {
                badge.Visibility = Visibility.Visible;
            }
        }

        if (ClipIcons.AppIcon(entry.SourceExe!, scale, ShowApp) is { } cachedApp)
        {
            ShowApp(cachedApp);
        }

        return grid;
    }

    /// <summary>种类 / 形态的符号（mac ContentForm.symbol、ClipItem.Kind.symbol：调色板、代码、链接、几行字、图片、文件）。</summary>
    public static string KindGlyph(ClipEntry entry, ContentForm? form) => entry.Kind switch
    {
        ClipKind.Image => Glyphs.Image,
        // 不在界面线程上看路径（PLAN-v40 R203，mac E8）：一个文件按名字猜，没有扩展名的当文件夹
        ClipKind.Files => entry.Files.Length == 1 && !ClipPreviewRules.LooksLikeFolder(entry.Files[0]) ? Glyphs.File : Glyphs.Folder,
        _ => FormGlyph(form),
    };

    public static string FormGlyph(ContentForm? form) => form switch
    {
        ContentForm.Color => Glyphs.Palette,
        ContentForm.Json => Glyphs.Braces,
        ContentForm.Code => Glyphs.Code,
        ContentForm.Link => Glyphs.Link,
        _ => Glyphs.Text,
    };

    /// <summary>
    /// 透明色块 / 图片后面的棋盘格（mac Checkerboard：主文字色 0.04 铺底，左上角起隔一格再盖 0.08；行图标 4 一格，别处 8）。
    /// 一整条路径，一行一根横线，虚线的一段正好是一格：一格一个方块的话，放大预览那么大一张要几万个。
    /// 别换回「重复的硬边渐变」（GradientSpreadMethod.Repeat）：WinUI 画它的时候会把同一个滚动区里先画的东西一起冲淡一半，列表里露出一条
    /// 带透明度的颜色，整列的字和高亮就都淡了（0.8.0 屏上逐帧自检量到的，--motion-screen-test 的 clip-04、05）。
    /// </summary>
    public static FrameworkElement Checker(double width, double height, double cell = 4)
    {
        var ink = Theme.Value(0x000000, 0xFFFFFF);
        var lines = new PathGeometry();
        for (var row = 0; row * cell < height; row++)
        {
            // 隔行错开一格；虚线从每根线的起点重新数
            var from = row % 2 * cell;
            if (from < width)
            {
                var y = (row + 0.5) * cell;
                lines.Figures.Add(new PathFigure
                {
                    StartPoint = new Windows.Foundation.Point(from, y),
                    Segments = { new LineSegment { Point = new Windows.Foundation.Point(width, y) } },
                });
            }
        }

        return new Canvas
        {
            Width = width,
            Height = height,
            Background = new SolidColorBrush(Color.FromArgb(10, ink.R, ink.G, ink.B)),
            Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, height) },
            Children =
            {
                new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = lines,
                    Stroke = new SolidColorBrush(Color.FromArgb(20, ink.R, ink.G, ink.B)),
                    StrokeThickness = cell,
                    StrokeDashArray = [1, 1],
                },
            },
        };
    }
}

/// <summary>分组标题 24：「今天 · 12」12 semibold tertiary + 一条发丝线延伸到右边。吸顶的那条另加材质底。</summary>
internal static class ClipHeaderView
{
    public static Grid Create(string day, int count, bool sticky)
    {
        var grid = new Grid
        {
            Height = ClipListLayout.HeaderHeight,
            Padding = new Thickness(ClipLens.RowPadding, 0, ClipLens.RowPadding, 0),
            ColumnSpacing = 8,
            Background = sticky ? Theme.Brush("Kitty.CardSolid", Color.FromArgb(255, 251, 251, 251)) : null,
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var label = new TextBlock
        {
            Text = $"{day} · {count}",
            FontSize = Theme.FontSize("Kitty.FontSize.GroupHeader"),
            FontWeight = FontWeights.SemiBold,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(label);
        var line = new Border
        {
            Height = 1,
            Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(line, 1);
        grid.Children.Add(line);
        if (sticky)
        {
            // 吸顶的那条不进读屏（列表里那条读得到），也不接点击。
            AutomationProperties.SetAccessibilityView(grid, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            grid.IsHitTestVisible = false;
            // 底下再往下 12 从实淡到透明（mac stickyHeaderFill，PLAN-v39 对齐：下面那行字不再从硬边下露出半截）；高对比度不淡
            if (!Theme.IsHighContrast)
            {
                var fill = Theme.Value(0xFBFBFB, 0x2B2B2B);
                var stack = new Grid { IsHitTestVisible = false };
                stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ClipListLayout.HeaderHeight) });
                stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
                stack.Children.Add(grid);
                var fade = new Border
                {
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new Windows.Foundation.Point(0, 0),
                        EndPoint = new Windows.Foundation.Point(0, 1),
                        GradientStops =
                        {
                            new GradientStop { Color = fill, Offset = 0 },
                            new GradientStop { Color = Color.FromArgb(0, fill.R, fill.G, fill.B), Offset = 1 },
                        },
                    },
                };
                Grid.SetRow(fade, 1);
                stack.Children.Add(fade);
                AutomationProperties.SetAccessibilityView(stack, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                return stack;
            }
        }

        return grid;
    }

    /// <summary>
    /// 片段范围第一行「＋ 新建片段　支持 {date} {time} {clipboard} {cursor} 等　Ctrl+N」（mac newSnippetRow）：虚线框，40 高的行里上下各让 2；
    /// 加号占图标块那 24，键帽在最右边（和行右侧共一条右边线）。
    /// </summary>
    public static Grid NewSnippetRow()
    {
        var grid = new Grid { Height = ClipListLayout.NewSnippetHeight, Background = new SolidColorBrush(Colors.Transparent) };
        grid.Children.Add(new Rectangle
        {
            Margin = new Thickness(0, 2, 0, 2),
            RadiusX = ClipListLayout.HighlightRadius,
            RadiusY = ClipListLayout.HighlightRadius,
            Stroke = Theme.TertiaryText(),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 3 },
        });
        var row = new Grid
        {
            ColumnSpacing = 10,
            Margin = new Thickness(ClipLens.RowPadding, 0, ClipLens.RowPadding, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new FontIcon { Glyph = Glyphs.Add, FontSize = 12, Foreground = Theme.SecondaryText() });
        void Put(FrameworkElement element, int column)
        {
            element.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(element, column);
            row.Children.Add(element);
        }

        Put(new TextBlock { Text = T("新建片段"), FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"), Foreground = Theme.SecondaryText() }, 1);
        Put(new TextBlock
        {
            Text = T("支持 {date} {time} {clipboard} {cursor} 等"),
            FontSize = 12,
            Foreground = Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        }, 2);
        Put(KeyCap.Create("Ctrl+N"), 3);
        grid.Children.Add(row);
        AutomationProperties.SetName(grid, T("新建片段"));
        return grid;
    }
}
