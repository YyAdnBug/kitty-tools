// 剪贴板卡片样式（PLAN-v39，mac issue #88 ClipCard）里的一张卡：236 × 248，顶上 54 高的色带（来源程序图标的平均色压低饱和度，
// 同放大卡页眉那一套取色和对比度；写类型、多久前，右上 40 的程序图标，收藏的带 ★），中间按类型的预览（文字前 400 字、代码 / JSON 着色、
// 颜色整块填色、图片、文件图标和名字、链接头图），底下 26 高一行「N 字 / 宽×高 · 大小 / N 个文件」（有备注时写备注），按住 Ctrl 时前 9 张
// 左边出 Ctrl+1–9。选中：外面一圈强调色 3、离卡 2（ClipShelfView 摆）；悬停淡淡一层底；多选时左上一个勾选圈、勾中的铺粉 0.14。
// 焦点一直在面板的搜索框：卡不进 Tab 顺序，点、双击、右键、拖出去都由 ClipShelfView 转成事件交给面板。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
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
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        var when = new TextBlock
        {
            Text = ClipRowView.Relative(entry.CopiedAt),
            FontSize = 11,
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

        var icon = new Border { Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Top };
        if (hasSource)
        {
            void ShowIcon(ImageSource image) => icon.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
            if (ClipIcons.AppIcon(entry.SourceExe!, context.Scale, 40, ShowIcon) is { } cached)
            {
                ShowIcon(cached);
            }

            _ = TintAsync(entry.SourceExe!, context.Scale, kind, when);
        }
        else
        {
            // 没有来源程序（自己新建的片段）：一个 22 号的种类符号（mac text.alignleft / photo / doc），不是色块
            icon.Child = new FontIcon
            {
                Glyph = entry.Kind switch { ClipKind.Image => Glyphs.Image, ClipKind.Files => Glyphs.File, _ => Glyphs.Text },
                FontSize = 22,
                Foreground = Theme.PrimaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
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
            FontSize = 11,
            Foreground = hasNote ? Theme.SecondaryText() : Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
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

    public void SetSelected(bool selected)
    {
        _selected = selected;
        _ring.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        _ring.BorderBrush = new SolidColorBrush(Theme.AccentColor);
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
        _check.BorderBrush = isChecked == true ? new SolidColorBrush(accent) : Theme.SecondaryText();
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
            return Link(uri);
        }

        if (form is ContentForm.Code or ContentForm.Json)
        {
            return Code(text, form == ContentForm.Json);
        }

        var shown = text.Length > 400 ? text[..400] : text;
        var block = new TextBlock
        {
            Text = shown,
            FontSize = 13,
            LineHeight = 19,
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
            FontSize = 11,
            LineHeight = 15,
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

    /// <summary>文件（mac ClipCard）：前 3 个 72 的系统图标（错开叠 18）+ 名字（12 号，最多 3 行）。</summary>
    private static FrameworkElement FileList(IReadOnlyList<string> paths, double scale)
    {
        var panel = new StackPanel { Spacing = 10, Margin = new Thickness(12) };
        var icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = -18 };
        foreach (var path in paths.Take(3))
        {
            var cell = new Border
            {
                Width = 72,
                Height = 72,
                Child = new FontIcon { Glyph = Directory.Exists(path) ? Glyphs.Folder : Glyphs.File, FontSize = 48, Foreground = Theme.SecondaryText() },
            };
            void Show(ImageSource image)
            {
                cell.Child = null;
                cell.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
            }

            if (ClipIcons.AppIcon(path, scale, 72, Show) is { } cached)
            {
                Show(cached);
            }

            icons.Children.Add(cell);
        }

        panel.Children.Add(icons);
        panel.Children.Add(new TextBlock
        {
            Text = string.Join('\n', paths.Take(3).Select(path => Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path)),
            FontSize = 12,
            Foreground = new SolidColorBrush(ClipLensView.Ink),
            MaxLines = 3,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        return panel;
    }

    /// <summary>
    /// 链接（mac LinkCard shelf）：头图 96 铺满卡宽（取过预览才有，没有时网址家族色 + 大地球），下面标题（取到的或主机名，最多 2 行）、
    /// 网站和主机、等宽 11 的网址。没取过的在选中时由面板取（同列表的透镜），取到后整张卡重建。
    /// </summary>
    private static FrameworkElement Link(Uri uri)
    {
        var cached = LinkPreviewService.Enabled ? LinkPreviewService.Peek(uri) : null;
        var host = uri.Host is { Length: > 0 } name ? name : uri.ToString();
        var panel = new StackPanel { Spacing = 8 };
        var hero = new Grid { Height = 96, Background = Theme.Family.Tint(Theme.Family.Url, 60) };
        if (cached?.ImageBytes is { Length: > 0 } bytes)
        {
            var image = new Microsoft.UI.Xaml.Controls.Image { Stretch = Stretch.UniformToFill };
            hero.Children.Add(image);
            _ = DecodeAsync(image, bytes);
        }
        else
        {
            hero.Children.Add(new FontIcon { Glyph = Glyphs.Globe, FontSize = 36, Foreground = new SolidColorBrush(Theme.Family.Url) });
        }

        panel.Children.Add(hero);
        var details = new StackPanel { Spacing = 6, Margin = new Thickness(12, 0, 12, 0) };
        details.Children.Add(new TextBlock
        {
            Text = cached?.Preview.Title is { Length: > 0 } title ? title : host,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        // 网站那一行：取到的网站图标 14（没有就是 11 号地球）+「站名 · 主机」12 次要色
        var site = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (cached?.IconBytes is { Length: > 0 } iconBytes)
        {
            var favicon = new Microsoft.UI.Xaml.Controls.Image { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center };
            _ = DecodeAsync(favicon, iconBytes);
            site.Children.Add(favicon);
        }
        else
        {
            site.Children.Add(new FontIcon { Glyph = Glyphs.Globe, FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        }

        site.Children.Add(new TextBlock
        {
            Text = cached?.Preview.Site is { Length: > 0 } siteName && siteName != host ? $"{siteName} · {host}" : host,
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        });
        details.Children.Add(site);
        details.Children.Add(new TextBlock
        {
            Text = uri.ToString(),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 11,
            Foreground = Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        });
        panel.Children.Add(details);
        return panel;
    }

    private static async Task DecodeAsync(Microsoft.UI.Xaml.Controls.Image image, byte[] bytes)
    {
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
            }

            var bitmap = new BitmapImage { DecodePixelWidth = 480 };
            await bitmap.SetSourceAsync(stream);
            image.Source = bitmap;
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.card-hero-failed {ex.GetType().Name}");
        }
    }
}
