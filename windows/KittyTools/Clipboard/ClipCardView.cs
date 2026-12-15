// 剪贴板卡片样式（PLAN-v39，mac issue #88 ClipCard）里的一张卡：236 × 248，顶上 54 高的色带（来源程序图标的平均色压低饱和度，
// 同放大卡页眉那一套取色和对比度；写类型、多久前，右上 40 的程序图标，收藏的带 ★），中间按类型的预览（文字前 400 字、代码 / JSON 着色、
// 颜色整块填色、图片、文件图标和名字、链接头图），底下 26 高一行「N 字 / 宽×高 · 大小 / N 个文件」（有备注时写备注），按住 Ctrl 时前 9 张
// 左边出 Ctrl+1–9。选中：外面一圈强调色 3、离卡 2（ClipShelfView 摆）；悬停淡淡一层底；多选时左上一个勾选圈、勾中的铺粉 0.14。
// 焦点一直在面板的搜索框：卡不进 Tab 顺序，点、双击、右键、拖出去都由 ClipShelfView 转成事件交给面板。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System.Numerics;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace KittyTools;

internal sealed partial class ClipCardView : Grid
{
    private const double Width0 = ClipShelfLayout.CardWidth;
    private const double Height0 = ClipShelfLayout.CardHeight;
    private const double BodyHeight = ClipShelfLayout.CardHeight - ClipShelfLayout.CardBand - ClipShelfLayout.CardFooter;

    private readonly Border _ring;
    private readonly Border _hover;
    private readonly Border _tint;
    private readonly Border _check;
    private readonly StackPanel _titles;
    private readonly Border _keyCap;
    private readonly TextBlock _footer;
    private readonly FontIcon _symbol;
    /// <summary>色带上字的颜色（没来源是主文字色；取到程序色以后是白或 0.85 黑）：没勾的勾选圈、种类符号也用它（mac ink）。</summary>
    private Brush _ink = Theme.PrimaryText();
    private bool _hovered;
    private bool _selected;

    public ClipCardView(ClipEntry entry, int index, ClipRowContext context)
    {
        Entry = entry;
        Index = index;
        Width = Width0;
        Height = Height0;
        IsTabStop = false;
        var corner = Theme.Corner("Kitty.Corner.Card");

        // 选中圈：外扩 5、粗 3（mac 离卡 2）；不接点击
        _ring = new Border
        {
            Margin = new Thickness(-5),
            CornerRadius = new CornerRadius(corner.TopLeft + 2),
            BorderThickness = new Thickness(3),
            BorderBrush = new SolidColorBrush(Theme.AccentColor),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        Children.Add(_ring);

        // 纸：浅色近白、深色近黑，平时透 0.92 让面板的材质透上来；关了透明效果、高对比度时不透（mac 降低透明度时纸不透）
        var paper = Theme.Value(0xFFFFFF, 0x1E1E1E);
        var opaque = Theme.IsHighContrast || !Effects.AdvancedEffectsEnabled;
        var card = new Grid
        {
            CornerRadius = corner,
            Background = new SolidColorBrush(opaque ? paper : Color.FromArgb(235, paper.R, paper.G, paper.B)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ClipShelfLayout.CardBand) });
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(BodyHeight) });
        card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ClipShelfLayout.CardFooter) });
        Children.Add(card);

        // ---- 色带
        var form = entry.Form;
        var hasSource = !string.IsNullOrEmpty(entry.SourceExe) && Path.IsPathRooted(entry.SourceExe);
        _tint = new Border
        {
            CornerRadius = new CornerRadius(corner.TopLeft, corner.TopRight, 0, 0),
            Background = Theme.Brush("Kitty.Fill.Control", Color.FromArgb(20, 128, 128, 128)),
            Padding = new Thickness(12, 7, 12, 0),
        };
        var band = new Grid { ColumnSpacing = 8 };
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _titles = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Top };
        var kind = new TextBlock
        {
            Text = ClipLensView.TypeTitle(entry, form),
            // mac 15 / 11 → Windows 16 / 12（PLAN-v7 §2.1 换算：Segoe 同号看着小一圈，最小 12）
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        var when = new TextBlock
        {
            Text = ClipRowView.Relative(entry.CopiedAt),
            FontSize = 12,
            Opacity = 0.85,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        _titles.Children.Add(kind);
        _titles.Children.Add(when);
        band.Children.Add(_titles);
        if (entry.Favorite)
        {
            var star = new FontIcon
            {
                Glyph = Glyphs.StarFilled,
                FontSize = 12,
                Foreground = Theme.Brush("Kitty.Favorite", Color.FromArgb(255, 255, 204, 0)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 0, 0),
            };
            AutomationProperties.SetName(star, T("已收藏"));
            SetColumn(star, 1);
            band.Children.Add(star);
        }

        // 右上 40：先放种类符号（22 号，mac text.alignleft / photo / doc），有来源程序、图标取到了再换成图标（带一点阴影）；
        // 取不到的照旧是符号（mac 退回种类符号）
        var icon = new Grid { Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Top };
        var shadowHost = new Canvas { Width = 40, Height = 40, IsHitTestVisible = false };
        icon.Children.Add(shadowHost);
        _symbol = new FontIcon
        {
            Glyph = entry.Kind switch { ClipKind.Image => Glyphs.Image, ClipKind.Files => Glyphs.File, _ => Glyphs.Text },
            FontSize = 22,
            Foreground = _ink,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        icon.Children.Add(_symbol);
        if (hasSource)
        {
            var image = new Microsoft.UI.Xaml.Controls.Image { Width = 40, Height = 40, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
            icon.Children.Add(image);
            void ShowIcon(ImageSource source)
            {
                image.Source = source;
                image.Visibility = Visibility.Visible;
                _symbol.Visibility = Visibility.Collapsed;
                IconShadow(shadowHost, image);
            }

            if (ClipIcons.AppIcon(entry.SourceExe!, context.Scale, 40, ShowIcon) is { } cached)
            {
                ShowIcon(cached);
            }
        }

        AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        SetColumn(icon, 2);
        band.Children.Add(icon);
        _tint.Child = band;
        card.Children.Add(_tint);

        // 多选时左上的勾选圈（18，品牌粉）；色带里的字往右让 24
        _check = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(9, 9, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 10,
                Foreground = new SolidColorBrush(Theme.OnAccentColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        card.Children.Add(_check);

        // ---- 内容（定高再裁：文字、代码排满整段，超出的裁掉、底下渐隐）
        var body = new Grid
        {
            Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, Width0, BodyHeight) },
        };
        body.Children.Add(Content(entry, form, context));
        if (entry.Kind == ClipKind.Text && form is not (ContentForm.Color or ContentForm.Link))
        {
            // 底下 28 渐隐：盖一条从透明到纸色的渐变（WinUI 3 没有不透明度蒙版；同便签墙的做法）
            var fadeTo = opaque ? paper : Color.FromArgb(235, paper.R, paper.G, paper.B);
            body.Children.Add(new Border
            {
                Height = 28,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Background = new LinearGradientBrush
                {
                    StartPoint = new Windows.Foundation.Point(0, 0),
                    EndPoint = new Windows.Foundation.Point(0, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = Color.FromArgb(0, paper.R, paper.G, paper.B), Offset = 0 },
                        new GradientStop { Color = fadeTo, Offset = 1 },
                    },
                },
            });
        }

        SetRow(body, 1);
        card.Children.Add(body);

        // ---- 底行
        var hasNote = !string.IsNullOrWhiteSpace(entry.Note);
        _footer = new TextBlock
        {
            Text = hasNote ? ClipLens.TextTitle(entry.Note) : Detail(entry),
            FontSize = 12,
            Foreground = hasNote ? Theme.SecondaryText() : Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            // mac 底行在 ZStack 里居中
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 12, 0),
        };
        SetRow(_footer, 2);
        card.Children.Add(_footer);
        _keyCap = KeyCap.Create(index < 9 ? $"Ctrl+{index + 1}" : string.Empty);
        _keyCap.HorizontalAlignment = HorizontalAlignment.Left;
        _keyCap.Margin = new Thickness(8, 0, 0, 0);
        SetRow(_keyCap, 2);
        card.Children.Add(_keyCap);
        SetKeyHint(context.ShowsKeyHints);

        // 悬停 / 勾中的那层底（盖在纸上、不接点击）
        _hover = new Border { CornerRadius = corner, IsHitTestVisible = false };
        SetRowSpan(_hover, 3);
        card.Children.Add(_hover);

        AutomationProperties.SetName(this, $"{ClipRowView.TitleText(entry)}，{(hasNote ? entry.Note : Detail(entry))}");
        SetChecked(context.Multi ? false : null);

        // 色带取色放在最后：同一个程序算过的平均色是同步给回来的，TintAsync 当场就走到 SetChecked，那时勾选圈、悬停层得已经建好
        // （0.6.0 真机：放在建勾选圈之前，第二次打开面板起每张有来源的卡都抛一次空引用）
        if (hasSource)
        {
            _ = TintAsync(entry.SourceExe!, context.Scale, kind, when);
        }
    }

    /// <summary>系统「透明效果」开没开（设置 › 个性化 › 颜色，= mac 的降低透明度反过来）。</summary>
    private static readonly Windows.UI.ViewManagement.UISettings Effects = new();

    internal ClipEntry Entry { get; }

    internal int Index { get; }

    private bool? _checked;

    public void SetHovered(bool hovered)
    {
        _hovered = hovered;
        ApplyOverlay();
    }

    /// <summary>
    /// 选中 / 不选中。curve 是换卡的那条（键盘 snap、点选 glide）：选中圈跟着它淡入、旧的那张淡出（mac 选中圈是卡上的 if，
    /// 换卡时在 selectionMotion 下默认透明度过渡）；连发、换列表、关了动画效果时直接换。
    /// </summary>
    public void SetSelected(bool selected, MotionCurve curve = MotionCurve.Instant)
    {
        var changed = _selected != selected;
        _selected = selected;
        _ring.BorderBrush = new SolidColorBrush(Theme.AccentColor);
        if (changed && MotionCurves.Effective(curve, Motion.Reduced) is { } spring)
        {
            // 淡出的那张留着、透明度停在 0（不接点击，不碍事）；下次选中时从 0 淡入
            _ring.Visibility = Visibility.Visible;
            if (selected)
            {
                Motion.FadeIn(_ring, spring.Duration);
            }
            else
            {
                Motion.Fade(_ring, 0f, spring.Duration);
            }
        }
        else
        {
            _ring.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            if (selected)
            {
                Motion.Fade(_ring, 1f, 0.001);
            }
        }

        AutomationProperties.SetItemStatus(this, selected ? T("已选中") : string.Empty);
        ApplyOverlay();
    }

    /// <summary>多选：null = 不在多选状态（勾选圈收起）。</summary>
    public void SetChecked(bool? isChecked)
    {
        _checked = isChecked;
        _check.Visibility = isChecked is null ? Visibility.Collapsed : Visibility.Visible;
        _titles.Margin = new Thickness(isChecked is null ? 0 : 24, 0, 0, 0);
        var accent = Theme.AccentColor;
        _check.Background = new SolidColorBrush(isChecked == true ? accent : Colors.Transparent);
        // 没勾的圈用色带上字的颜色（深色色带上是白的，mac ink）
        _check.BorderBrush = isChecked == true ? new SolidColorBrush(accent) : _ink;
        _check.Child.Visibility = isChecked == true ? Visibility.Visible : Visibility.Collapsed;
        ApplyOverlay();
    }

    /// <summary>按住 Ctrl：前 9 张左下出键帽，底行的字往里让（mac 键帽不吃底行字的边距）。</summary>
    public void SetKeyHint(bool show)
    {
        var shows = show && Index < 9;
        _keyCap.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;
        _footer.Margin = new Thickness(shows ? 60 : 12, 0, 12, 0);
    }

    private void ApplyOverlay()
    {
        if (_checked == true)
        {
            var accent = Theme.AccentColor;
            _hover.Background = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B));
        }
        else if (_hovered && !_selected)
        {
            _hover.Background = Theme.Brush("Kitty.Fill.Hover", Color.FromArgb(10, 0, 0, 0));
        }
        else
        {
            _hover.Background = null;
        }
    }

    /// <summary>色带的颜色：来源程序图标的平均色，压低饱和度（Core BandStyle），白字不够 4.5 : 1 压暗、太亮换黑字。</summary>
    private async Task TintAsync(string exe, double scale, TextBlock kind, TextBlock when)
    {
        if (await ClipQuickLook.IconColorAsync(exe, scale) is not { } average)
        {
            return;
        }

        var style = ClipPreviewRules.BandStyle(average.R, average.G, average.B);
        _tint.Background = new SolidColorBrush(Color.FromArgb(255, style.R, style.G, style.B));
        var ink = new SolidColorBrush(style.DarkText ? Color.FromArgb(217, 0, 0, 0) : Colors.White);
        kind.Foreground = ink;
        when.Foreground = ink;
        _ink = ink;
        _symbol.Foreground = ink;
        SetChecked(_checked);
    }

    /// <summary>
    /// 程序图标底下一点阴影（mac .shadow(black 0.2, radius 2, y 1)）：Composition 的 DropShadow 挂在图标后面那块画布上、按图标的透明度画，
    /// 不参与命中测试（没有 ThemeShadow 的点击穿透）。取不到时就没有阴影。
    /// </summary>
    private static void IconShadow(Canvas host, Microsoft.UI.Xaml.Controls.Image image)
    {
        try
        {
            var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
            var shadow = compositor.CreateDropShadow();
            shadow.BlurRadius = 4;
            shadow.Offset = new Vector3(0, 1, 0);
            shadow.Color = Color.FromArgb(51, 0, 0, 0);
            shadow.Mask = image.GetAlphaMask();
            var sprite = compositor.CreateSpriteVisual();
            sprite.Size = new Vector2(40, 40);
            sprite.Shadow = shadow;
            ElementCompositionPreview.SetElementChildVisual(host, sprite);
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.card-icon-shadow-failed {ex.GetType().Name}");
        }
    }

    /// <summary>「70 字」/「1200×800 · 120 KB」/「2 个文件」（同透镜的元信息）。</summary>
    private static string Detail(ClipEntry entry) => entry.Kind switch
    {
        ClipKind.Image => entry.Width > 0 ? $"{entry.Width}×{entry.Height} · {Size(entry.ImageBytes)}" : T("图片"),
        ClipKind.Files => T("{0} 个文件", entry.Files.Length),
        _ => T("{0} 字", new System.Globalization.StringInfo(entry.Text ?? string.Empty).LengthInTextElements),
    };

    private static string Size(int bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F0} KB",
        _ => $"{bytes / 1_048_576.0:F1} MB",
    };

    // ---- 各类型的预览

    private static FrameworkElement Content(ClipEntry entry, ContentForm? form, ClipRowContext context)
    {
        switch (entry.Kind)
        {
            case ClipKind.Image:
                return Picture(entry, context.Scale);
            case ClipKind.Files:
                return FileList(entry.Files, context.Scale);
        }

        var text = entry.Text ?? string.Empty;
        if (form == ContentForm.Color && ContentForms.Color(text) is { } rgba)
        {
            var swatch = new Grid();
            if (rgba.Alpha < 1)
            {
                swatch.Children.Add(ClipRowView.Checker(Width0, BodyHeight, 8));
            }

            swatch.Children.Add(new Border
            {
                Background = new SolidColorBrush(ClipLensView.ToColor(rgba)),
                Child = new TextBlock
                {
                    Text = text.Trim(),
                    FontSize = 20,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(ClipPreviewRules.IsLight(rgba) ? Color.FromArgb(217, 0, 0, 0) : Colors.White),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 1,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 12, 0),
                },
            });
            return swatch;
        }

        if (form == ContentForm.Link && ContentForms.FirstLink(text) is { } uri)
        {
            return Link(uri, text);
        }

        if (form is ContentForm.Code or ContentForm.Json)
        {
            return Code(text, form == ContentForm.Json);
        }

        var shown = text.Length > 400 ? text[..400] : text;
        var block = new TextBlock
        {
            Text = shown,
            // mac 13、行距 3 → Windows 14、行高 20
            FontSize = 14,
            LineHeight = 20,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(ClipLensView.Ink),
            Margin = new Thickness(12),
        };
        if (context.Query.Length > 0)
        {
            var highlighter = new TextHighlighter { Background = new SolidColorBrush(Color.FromArgb(89, 255, 204, 0)) };
            foreach (var (start, length) in Search.HitRanges(shown, context.Query))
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
    /// 代码 / JSON（mac ClipCard）：JSON 先美化（同透镜的默认），取前 600 字，等宽 11、行距 2、着色，排满整段再裁（不补「…」、不带行号），底下渐隐。
    /// </summary>
    private static FrameworkElement Code(string text, bool json)
    {
        var source = json ? ClipPreviewRules.PrettyJson(text) ?? text : text;
        source = source.Length > 600 ? source[..600] : source;
        var block = new TextBlock
        {
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            // mac SF Mono 11、行距 2 → Cascadia 12（PLAN-v7 §2.1 代码 12，Windows 最小 12）
            FontSize = 12,
            LineHeight = 16,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(12),
        };
        foreach (var (start, length, kind) in ClipPreviewRules.Highlight(source, json))
        {
            var run = new Run { Text = source.Substring(start, length), Foreground = new SolidColorBrush(ClipLensView.SyntaxColor(kind)) };
            if (kind == SyntaxKind.Keyword)
            {
                run.FontWeight = FontWeights.SemiBold;
            }
            else if (kind == SyntaxKind.Comment)
            {
                run.FontStyle = Windows.UI.Text.FontStyle.Italic;
            }

            block.Inlines.Add(run);
        }

        return block;
    }

    /// <summary>图片：8 一格的棋盘格上、四周留 8、按比例放下（解码到卡宽的像素，进列表图片行那个缓存）。</summary>
    private static FrameworkElement Picture(ClipEntry entry, double scale)
    {
        var grid = new Grid();
        grid.Children.Add(ClipRowView.Checker(Width0, BodyHeight, 8));
        var image = new Microsoft.UI.Xaml.Controls.Image { Stretch = Stretch.Uniform, Margin = new Thickness(8) };
        grid.Children.Add(image);
        void Show(ImageSource source) => image.Source = source;
        var pixels = (int)Math.Min(640, Math.Ceiling((Width0 - 16) * Math.Max(1, scale)));
        if (ClipIcons.Strip(entry.Id, Paths.ImagesFile(entry.Id), pixels, Show) is { } cached)
        {
            Show(cached);
        }

        return grid;
    }

    /// <summary>
    /// 文件（mac ClipCard）：前 3 个 72 的缩略图叠 18 + 名字（12 号，一个一行）。先按「在」画出系统的文件符号，在不在、是不是文件夹、
    /// 缩略图都在线程池上查（透镜的 CheckFileAsync：网络盘断了不卡界面），不在了的变淡、悬停写「找不到了」。
    /// </summary>
    private static FrameworkElement FileList(IReadOnlyList<string> paths, double scale)
    {
        var panel = new StackPanel { Spacing = 10, Margin = new Thickness(12) };
        var thumbs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = -18 };
        var names = new StackPanel();
        foreach (var path in paths.Take(3))
        {
            var thumb = new Grid { Width = 72, Height = 72 };
            var icon = new FontIcon { Glyph = Glyphs.File, FontSize = 48, Foreground = Theme.SecondaryText() };
            thumb.Children.Add(icon);
            thumbs.Children.Add(thumb);
            var name = new TextBlock
            {
                Text = Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } fileName ? fileName : path,
                FontSize = 12,
                Foreground = new SolidColorBrush(ClipLensView.Ink),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            };
            names.Children.Add(name);
            ToolTipService.SetToolTip(thumb, path);
            _ = ClipLensView.CheckFileAsync(path, icon, name, thumb, thumb, (uint)Math.Round(72 * Math.Max(1, scale)));
        }

        panel.Children.Add(thumbs);
        panel.Children.Add(names);
        return panel;
    }

    /// <summary>
    /// 链接（mac LinkCard(shelf:)）：透镜那块链接卡的竖排版（渐变 + 网站色块、取的时候扫光、取到了淡入）；取过的直接显示，没取过的
    /// 这张卡出现 0.25 s 后自己去取（同透镜的拦截规则，最多同时 2 个），取到了原地换上。
    /// </summary>
    private static FrameworkElement Link(Uri uri, string text)
    {
        var lens = new ClipLinkLens(uri, shelf: true);
        if (!LinkPreviewService.Enabled)
        {
            return lens;
        }

        if (LinkPreviewService.Peek(uri) is { } cached)
        {
            lens.Update(cached, animate: false);
        }
        else if (LinkPreviewRules.CanFetch(uri) && !SensitiveText.LooksSensitive(text))
        {
            lens.Loaded += async (_, _) => await FetchAsync(lens);
        }

        return lens;
    }

    /// <summary>卡片样式里同时取的链接最多 2 个（一排十几张链接卡一起出来时不一下子开十几个请求）。</summary>
    private static readonly SemaphoreSlim LinkFetches = new(2);

    private static async Task FetchAsync(ClipLinkLens lens)
    {
        await Task.Delay(250);
        if (lens.XamlRoot is null || !LinkPreviewService.Enabled)
        {
            return;
        }

        if (LinkPreviewService.Peek(lens.Uri) is { } already)
        {
            lens.Update(already, animate: false);
            return;
        }

        await LinkFetches.WaitAsync();
        try
        {
            // 卡已经滚出去、被拆了（XamlRoot 没了）就不取
            if (lens.XamlRoot is null)
            {
                return;
            }

            lens.SetLoading(true);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var cached = await LinkPreviewService.FetchAsync(lens.Uri, timeout.Token);
            if (cached is not null && LinkPreviewService.Enabled)
            {
                lens.Update(cached, animate: true);
            }
            else
            {
                lens.SetLoading(false);
            }
        }
        catch (Exception ex)
        {
            lens.SetLoading(false);
            Log.Warn($"clipboard.card-link-failed {ex.GetType().Name}");
        }
        finally
        {
            LinkFetches.Release();
        }
    }
}
