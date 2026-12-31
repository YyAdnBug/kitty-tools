// 启动器列表的一行（PLAN-v9-launcher V4–V10，照 mac LauncherPanelView.LauncherRow）：40 高、左右 10；图标 24（应用 / 文件 / 网站图标，
// 没有就是种类色块）；标题 14 medium 后面同一行跟副标题（secondary；上了膛是危险色，按住修饰键时换成替代动作、primary）；
// 右边是种类 12 tertiary，按住 Ctrl 150 ms 后换成「Ctrl+1」…键帽（每行错开 15 ms 淡入）；选中的内置动作种类前面多一组它的
// 全局快捷键键帽。计算卡 64 高、一行：算式（等宽 13 secondary）→ 结果（28 semibold，放不下先缩、最多缩到一半再截，换字淡变）。
// 没选中的行悬停铺 Fill.Hover（0.10 s，圆角 10）。多选时行首一格勾选圆（15 号；勾上的是强调色实心对勾、底铺强调色 0.14），
// 不能勾的行留同样宽的空位（PLAN-v41 复查 L18，mac LauncherRow.check）。
// 路径模式（PLAN-v69，mac pathRole）：第一行是面包屑（LauncherCrumbs）、行尾一只眼睛；文件夹行尾是进去的箭头，文件行尾空着；隐藏的项图标 0.5、
// 名字次要色。文件、文件夹的行能按住拖出去（CanDrag，列表那边接）；拖起来时去掉悬停底。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

/// <summary>画一行要的东西（面板按模型算好交进来）。</summary>
internal sealed record LauncherRowContext(
    string Subtitle,
    bool SubtitleIsAlternate,
    bool Armed,
    string KindName,
    string? HotKey,
    ImageSource? Icon,
    LauncherCheck? Check = null);

/// <summary>多选时行首那一格（mac LauncherRow.CheckMark）：不能勾的留空位；不在多选时整格没有（null）。</summary>
internal enum LauncherCheck
{
    Blank,
    Unchecked,
    Checked,
}

internal sealed partial class LauncherRowView : Grid
{
    private readonly Border _hover;
    private readonly TextBlock _kind;
    private Border _shortcut;
    private readonly Grid _kindHost;
    /// <summary>键帽上现在写的是 Ctrl+几（从看得见的第一行数起，PLAN-v26 L6）。</summary>
    private int _shortcutSlot;
    private bool _shortcutShown;
    /// <summary>多选勾上了（PLAN-v26 L3）：底铺强调色 0.14、一直亮着（PLAN-v41 复查 L18，mac brand.opacity(0.14)）。</summary>
    private bool _marked;
    private readonly FontIcon _check;
    private TextBlock? _result;
    private Grid? _resultStack;
    private readonly StackPanel _trailing;
    private TextBlock? _subtitle;
    private FrameworkElement? _hotKey;
    private bool _hovered;
    private bool _selected;
    private LauncherPathButton? _eye;

    public LauncherRowView(
        LauncherItem item, int index, LauncherRowContext context, Action<string>? go = null, Action? toggleHidden = null)
    {
        Item = item;
        Index = index;
        Height = LauncherListLayout.HeightOf(item.Kind);
        IsTabStop = false;
        Background = new SolidColorBrush(Colors.Transparent);

        _hover = new Border
        {
            // 圆角 10，同选中高亮（PLAN-v41 复查 C7）
            CornerRadius = new CornerRadius(LauncherListLayout.HighlightRadius),
            Background = Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        HideVisual(_hover);
        Children.Add(_hover);

        var content = new Grid { Padding = new Thickness(10, 0, 10, 0), ColumnSpacing = 10 };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Children.Add(content);

        // 图标前面是多选的勾选圆（隔 10；不在多选时收起、不占位置，图标还是一条竖线。放在同一格里：Grid 的列间距收起的列也算）
        _check = new FontIcon
        {
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            Visibility = Visibility.Collapsed,
        };
        AutomationProperties.SetAccessibilityView(_check, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var icon = Icon(item, context.Icon);
        icon.VerticalAlignment = VerticalAlignment.Center;
        if (item.IsHiddenEntry)
        {
            icon.Opacity = 0.5;
        }

        var lead = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        lead.Children.Add(_check);
        lead.Children.Add(icon);
        content.Children.Add(lead);

        var middle = item.Kind == LauncherKind.Calculation ? Calculation(item, context)
            : item.Crumbs is { Count: > 0 } crumbs ? PathLine(crumbs, context, go ?? (_ => { }))
            : Line(item, context);
        SetColumn(middle, 1);
        content.Children.Add(middle);

        _kind = new TextBlock
        {
            Text = context.KindName,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _shortcutSlot = index;
        _shortcut = ShortcutCap(index);
        var kindHost = _kindHost = new Grid { VerticalAlignment = VerticalAlignment.Center };
        kindHost.Children.Add(_kind);
        // 路径模式里右边是能点的（mac typeLabel），文件的行尾空着（图标已经说了）：种类那几个字收起
        if (item.IsPathEntry || item.Crumbs is not null)
        {
            _kind.Visibility = Visibility.Collapsed;
        }

        if (PathTrailing(item, go, toggleHidden) is { } button)
        {
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.Margin = new Thickness(0, 0, -6, 0);
            kindHost.Children.Add(button);
            _trailingButton = button;
        }

        kindHost.Children.Add(_shortcut);
        // 一行里所有元素间距 10（PLAN-v41 样式对齐，mac LauncherRow HStack(spacing: 10)）
        _trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _trailing.Children.Add(kindHost);
        SetColumn(_trailing, 2);
        content.Children.Add(_trailing);
        SetHotKey(context.HotKey);
        SetCheck(context.Check);

        AutomationProperties.SetName(this, string.IsNullOrEmpty(context.Subtitle)
            ? $"{item.Title}，{context.KindName}"
            : $"{item.Title}，{context.Subtitle}，{context.KindName}");

        // 名字已经是整行合着念的一句：里面的字不再单独念一遍（路径模式的行里有能点的，留着）
        if (item.Crumbs is null && _trailingButton is null)
        {
            foreach (var child in Children)
            {
                SpokenGroup.Silence(child);
            }
        }
    }

    /// <summary>行尾能点的（眼睛、进去的箭头）；没有是 null。</summary>
    private readonly LauncherPathButton? _trailingButton;

    private LauncherPathButton? PathTrailing(LauncherItem item, Action<string>? go, Action? toggleHidden)
    {
        if (item.ShowsHidden is { } shows)
        {
            return _eye = new LauncherPathButton(EyeGlyph(shows), 13, bold: false, EyeHelp(shows), () => toggleHidden?.Invoke());
        }

        return item is { IsPathEntry: true, IsFolder: true, Completion: { } inside }
            ? new LauncherPathButton(Glyphs.ChevronRight, 11, bold: true, T("进入（Tab）"), () => go?.Invoke(inside))
            : null;
    }

    private static string EyeGlyph(bool shows) => shows ? Glyphs.View : Glyphs.Hide;

    private static string EyeHelp(bool shows) => shows ? T("不列隐藏的项目（Ctrl+Shift+.）") : T("列出隐藏的项目（Ctrl+Shift+.）");

    /// <summary>拨了眼睛、整行重建了：从原来那只换过来（mac contentTransition(.symbolEffect(.replace))）。</summary>
    public void SwapEyeFrom(LauncherItem before)
    {
        if (_eye is { } eye && before.ShowsHidden is { } was && Item.ShowsHidden is { } now && was != now)
        {
            eye.ShowGlyph(EyeGlyph(was));
            eye.SwapGlyph(EyeGlyph(now));
        }
    }

    public LauncherItem Item { get; }

    public int Index { get; }

    public bool Hovered => _hovered;

    public void SetHovered(bool hovered)
    {
        _hovered = hovered;
        ApplyHover();
    }

    /// <summary>
    /// 换了一批结果、整行是新建的，而指针一直停在这个位置：悬停底一出来就在，不从头淡一遍（mac 行按 id 认、跨更新是同一行）。
    /// 要在 SetSelected 之前调：还没进可视树时排着的淡入淡出都按这个状态走。
    /// </summary>
    public void KeepHovered(bool selected)
    {
        _hovered = true;
        if (!selected)
        {
            ElementCompositionPreview.GetElementVisual(_hover).Opacity = 1f;
        }
    }

    public void SetMarked(bool marked)
    {
        if (_marked == marked)
        {
            return;
        }

        _marked = marked;
        AutomationProperties.SetItemStatus(this, marked ? T("已勾选") : _selected ? T("已选中") : string.Empty);
        ApplyHover();
    }

    /// <summary>
    /// 多选时行首那一格（mac LauncherRow.check）：勾上的是强调色实心对勾，没勾的是次要色空心圆，不能勾的留同样宽的空位；
    /// null = 不在多选，整格收起。
    /// </summary>
    public void SetCheck(LauncherCheck? check)
    {
        _check.Visibility = check is null ? Visibility.Collapsed : Visibility.Visible;
        _check.Opacity = check == LauncherCheck.Blank ? 0 : 1;
        Motion.SwapGlyph(_check, check == LauncherCheck.Checked ? Glyphs.CheckCircle : Glyphs.Circle);
        _check.Foreground = check == LauncherCheck.Checked ? new SolidColorBrush(Theme.AccentColor) : Theme.SecondaryText();
    }

    /// <summary>
    /// 计算卡的结果换了字（打字时每次重建整行）：旧字叠在上面淡出、新字淡入，snap 的时长（mac contentTransition(.opacity)
    /// + Style.Motion.snap）；关了系统动画照样淡 0.2 s（mac Curve.reduced）。
    /// </summary>
    public void FadeResultFrom(string previous)
    {
        if (_result is null || _resultStack is not { } stack)
        {
            return;
        }

        var old = ResultText(previous);
        old.MaxWidth = _result.MaxWidth;
        stack.Children.Add(old);
        Motion.SpringFade(old, 1, 0, MotionCurve.Snap, () => stack.Children.Remove(old));
        Motion.SpringFade(_result, 0, 1, MotionCurve.Snap);
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        AutomationProperties.SetItemStatus(this, selected ? T("已选中") : string.Empty);
        ApplyHover();
    }

    private static Border ShortcutCap(int slot, bool hidden = true)
    {
        var cap = KeyCap.Create("Ctrl+" + (slot + 1));
        if (hidden)
        {
            HideVisual(cap);
        }

        cap.HorizontalAlignment = HorizontalAlignment.Right;
        cap.VerticalAlignment = VerticalAlignment.Center;
        return cap;
    }

    /// <summary>
    /// 按住 Ctrl 150 ms：种类换成「Ctrl+N」键帽（看得见的前九行，每行错开 15 ms；slot 是从看得见的第一行数起第几行，PLAN-v26 L6）；松开换回。
    /// 露着的时候列表滚了，只换编号、不再淡一遍。
    /// </summary>
    /// <param name="animate">false = 露着的时候新建出来的行（换了结果、滚进来的）：直接是键帽，不再淡一遍（mac 新行一出来就是那个样子）。</param>
    public void SetShortcutShown(bool shown, int slot, bool animate = true)
    {
        if (slot is < 0 or >= 9)
        {
            shown = false;
        }
        else if (slot != _shortcutSlot)
        {
            _kindHost.Children.Remove(_shortcut);
            _shortcut = ShortcutCap(slot, hidden: !_shortcutShown);
            _kindHost.Children.Add(_shortcut);
            _shortcutSlot = slot;
        }

        if (shown == _shortcutShown)
        {
            return;
        }

        _shortcutShown = shown;

        // 种类淡出，键帽从 0.9 长出来（mac KeyCap .scaleEffect(0.9)）；来回都是 easeOut 0.12（mac Curve.fadeIn）
        var delay = Motion.Reduced ? 0 : Math.Max(0, slot) * 15;
        var label = (FrameworkElement?)_trailingButton ?? _kind;
        if (animate)
        {
            Motion.EaseOut(label, shown ? 0 : 1, MotionCurves.FadeInSeconds, delay);
            Motion.KeyHint(_shortcut, shown, delay);
        }
        else
        {
            ElementCompositionPreview.GetElementVisual(label).Opacity = shown ? 0f : 1f;
            ElementCompositionPreview.GetElementVisual(_shortcut).Opacity = shown ? 1f : 0f;
        }

        label.IsHitTestVisible = !shown;

        if (_hotKey is not null)
        {
            _hotKey.Visibility = shown ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>选中行换副标题（按住修饰键的替代动作、上膛的确认提示），不重建整行。</summary>
    public void SetSubtitle(string text, bool alternate, bool armed)
    {
        if (_subtitle is null)
        {
            return;
        }

        if (Item.Kind == LauncherKind.Calculation)
        {
            // 计算卡平时那一格是算式（等宽，同 Calculation 建行时）；面板传进来的是 item.Subtitle（「计算结果 · Enter 粘贴…」），
            // 不换回来的话换一次选中 / 松开 Ctrl 算式就没了。
            text = alternate || armed ? text : Item.Target.Trim();
            _subtitle.FontFamily = alternate ? FontFamily.XamlAutoFontFamily : new FontFamily("Cascadia Mono, Consolas");
        }

        _subtitle.Text = text;
        _subtitle.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _subtitle.Foreground = SubtitleBrush(alternate, armed);
    }

    /// <summary>选中的内置动作：种类前面一组它的全局快捷键键帽（没设不显示）。</summary>
    public void SetHotKey(string? hotKey)
    {
        if (_hotKey is not null)
        {
            _trailing.Children.Remove(_hotKey);
            _hotKey = null;
        }

        if (string.IsNullOrEmpty(hotKey))
        {
            return;
        }

        // 一个键一个键帽、间距 3（PLAN-v41 样式对齐，mac KeyCombo）；「Ctrl++」这种结尾是加号的整串放一个
        _hotKey = KeyCap.Combo(hotKey.Length > 1 && hotKey.Contains('+') && !hotKey.EndsWith("++", StringComparison.Ordinal)
            ? hotKey.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            : new[] { hotKey });
        AutomationProperties.SetName(_hotKey, T("快捷键 {0}", hotKey));
        _trailing.Children.Insert(0, _hotKey);
    }

    private void ApplyHover()
    {
        // 勾上的铺强调色 0.14（选中着也铺），没勾的悬停铺 Fill.Hover（mac LauncherRow 的 background）
        _hover.Background = _marked ? MarkedFill() : Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0));
        // 进出同一条 easeOut 0.10（mac Style.Curve.hover）
        Motion.Hover(_hover, (_hovered && !_selected) || _marked);
    }

    private static SolidColorBrush MarkedFill()
    {
        var accent = Theme.AccentColor;
        return new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
    }

    /// <summary>
    /// 一开始透明的那几样（悬停底、Ctrl 键帽）把透明度放在合成层上：Motion.Fade 动的是合成层，
    /// XAML 的 Opacity = 0 会一直压着，淡入了也看不见。
    /// </summary>
    private static void HideVisual(UIElement element) => ElementCompositionPreview.GetElementVisual(element).Opacity = 0f;

    private static Brush SubtitleBrush(bool alternate, bool armed)
        => armed
            ? Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28))
            : alternate
                ? Theme.PrimaryText()
                : Theme.SecondaryText();

    /// <summary>图标：解码好的图（应用 / 文件 / 网站图标，网站图标垫白底方块）或种类色块。</summary>
    private static FrameworkElement Icon(LauncherItem item, ImageSource? image)
    {
        // 状态屏的状态、提醒：它的表情（静止画面，深色下「开会」「黑猫」垫浅底；挑的系统表情用 Segoe UI Emoji 画，PLAN-v16 E1）；
        // 没选表情的照旧是家族色块（mac presetEmoji）。动画表情包里的（R107）先画系统样子、下好了换成它的第一帧。
        if (item.Emoji is { } emoji && (StatusEmojiCatalog.Ids.Contains(emoji) || StatusEmojiCatalog.IsCustom(emoji) ||
                                         (StatusEmojiCatalog.IsPackSymbol(emoji) && EmojiPack.Catalog?.PackId(emoji) is not null)))
        {
            return StatusEmoji.Still(emoji, 24, Theme.EffectiveTheme == ElementTheme.Dark);
        }

        // sn 那一行（PLAN-v29 C1）：片段的图标（种类同 cb，按种类会画成剪贴板的）
        if (LauncherCommands.IsSnippetsClip(item))
        {
            return KindTile.Create("clipboard", FeatureIcons.Snippets, 24);
        }

        if (image is null)
        {
            return KindTile.Create(KindTile.FamilyOf(item.Kind, item.Target), KindTile.GlyphOf(item.Kind, item.Target), 24);
        }

        var picture = new Image { Source = image, Width = 24, Height = 24, Stretch = Stretch.Uniform };
        if (item.Kind is not (LauncherKind.Url or LauncherKind.Search))
        {
            return picture;
        }

        // 网站图标（mac 同翻译的 ServiceTile）：24 的白底方块、发丝线描边、图标四周留 14%。
        picture.Width = picture.Height = 17;
        return new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(5.5),
            Background = new SolidColorBrush(Colors.White),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(0.5),
            Child = picture,
        };
    }

    /// <summary>普通行：标题（放得下就全放，太长才截）+ 副标题（同一行、截掉的是中间，Core 已截好）。</summary>
    private FrameworkElement Line(LauncherItem item, LauncherRowContext context)
    {
        var line = new Grid { VerticalAlignment = VerticalAlignment.Center, ColumnSpacing = 10 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"),
            FontWeight = FontWeights.Medium,
            Foreground = item.IsHiddenEntry ? Theme.SecondaryText() : Theme.PrimaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            MaxLines = 1,
            MaxWidth = 440,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 标题优先、副标题至少留 44（mac layoutPriority(1) + 副标题 minWidth 44）：面板拖宽了标题跟着能放更长；440 只是第一帧的初值
        line.SizeChanged += (_, args) => title.MaxWidth = Math.Max(
            0, args.NewSize.Width - (_subtitle?.Visibility == Visibility.Visible ? 44 + line.ColumnSpacing : 0));
        if ((item.Kind == LauncherKind.Process && item.Title.StartsWith(':')) ||
            (item.Kind == LauncherKind.Ip && item.Title.Length > 0 && char.IsAsciiDigit(item.Title[0])))
        {
            // port 的标题是端口号、ip 的是地址：界面字体的等宽数字（mac monospacedDigit），后面的副标题才成一列。
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(title, FontNumeralAlignment.Tabular);
        }

        line.Children.Add(title);
        _subtitle = new TextBlock
        {
            Text = context.Subtitle,
            // mac 副标题 13（PLAN-v41）
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            Foreground = SubtitleBrush(context.SubtitleIsAlternate, context.Armed),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = context.Subtitle.Length == 0 ? Visibility.Collapsed : Visibility.Visible,
        };
        SetColumn(_subtitle, 1);
        line.Children.Add(_subtitle);
        return line;
    }

    /// <summary>路径模式第一行：面包屑；按住修饰键时后面接替代动作的字（mac LauncherRow 的 .current）。</summary>
    private FrameworkElement PathLine(IReadOnlyList<PathBrowse.Crumb> crumbs, LauncherRowContext context, Action<string> go)
    {
        var line = new Grid { VerticalAlignment = VerticalAlignment.Center, ColumnSpacing = 10 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(new LauncherCrumbs(crumbs, go));
        _subtitle = new TextBlock
        {
            Text = context.Subtitle,
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            Foreground = SubtitleBrush(context.SubtitleIsAlternate, context.Armed),
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = context.Subtitle.Length == 0 ? Visibility.Collapsed : Visibility.Visible,
        };
        SetColumn(_subtitle, 1);
        line.Children.Add(_subtitle);
        return line;
    }

    /// <summary>计算卡：算式 → 结果（大字千分位分组、单位换算带单位；粘贴的是不分组的原值）。按住 Ctrl 时算式换成替代动作。</summary>
    private FrameworkElement Calculation(LauncherItem item, LauncherRowContext context)
    {
        // 算式 → 结果：结果放不下先缩小（mac minimumScaleFactor 0.5）——放在占满剩下宽度的那一列里、Viewbox 只缩不放；
        // 字最宽到那一列的两倍、再长截成省略号，缩到一半就不再缩（PLAN-v41 复查 L16）。等宽数字：Segoe UI Variable 的数字默认就是等宽的
        var row = new Grid { ColumnSpacing = 10, VerticalAlignment = VerticalAlignment.Center };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _subtitle = new TextBlock
        {
            Text = context.SubtitleIsAlternate || context.Armed ? context.Subtitle : item.Target.Trim(),
            // mac 算式 13 secondary（PLAN-v41）
            FontSize = Theme.FontSize("Kitty.FontSize.Subtitle"),
            FontFamily = context.SubtitleIsAlternate ? FontFamily.XamlAutoFontFamily : new FontFamily("Cascadia Mono, Consolas"),
            Foreground = SubtitleBrush(context.SubtitleIsAlternate, context.Armed),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 260,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(_subtitle);
        var arrow = new FontIcon
        {
            Glyph = "\uE72A",
            FontSize = 11,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        SetColumn(arrow, 1);
        row.Children.Add(arrow);
        _result = ResultText(item.Title);
        Grid stack = new();
        _resultStack = stack;
        stack.Children.Add(_result);
        var result = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = stack,
        };
        var column = new Grid();
        column.Children.Add(result);
        column.SizeChanged += (_, args) =>
        {
            foreach (var text in stack.Children.OfType<TextBlock>())
            {
                text.MaxWidth = Math.Max(1, args.NewSize.Width * 2);
            }
        };
        SetColumn(column, 2);
        row.Children.Add(column);
        return row;
    }

    private static TextBlock ResultText(string text) => new()
    {
        Text = text,
        FontSize = Theme.FontSize("Kitty.FontSize.Result"),
        FontWeight = FontWeights.SemiBold,
        FontFamily = new FontFamily(WindowsVersions.FontFor("Segoe UI Variable Display")),
        MaxLines = 1,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };
}
