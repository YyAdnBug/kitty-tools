// 剪贴板透镜的正文区和元信息行（照 mac LensView.swift、mac-whisker-clipboard「透镜」）。正文区按类型查表定高（Core 的 ClipLens），
// 放进固定高度里裁掉；左边和行标题对齐（x = 44）、右边留 10。正文不能选中（焦点一直在搜索框，要选字按 Ctrl+Y）。
//   文本：14 号行高 20，短文本最多两行；长文本有搜索词时从命中处截取；会超出的底部 12 渐隐（字的颜色渐变到透明）。
//   代码 / JSON：等宽 12、语法着色、tertiary 行号；JSON 默认美化（元信息行右边「原文 / 美化」）。
//   颜色：左 120×72 色块（HEX 20 居中、黑白字按亮度），右边两列四枚值胶囊，点一下复制、图标换对勾。
//   链接：左头图 160×90（取的时候扫光；没头图时渐变 + 网站图标），右标题 ≤ 2 行 + 网站 + 网址。
//   图片：高 108、保持比例、左对齐，垫 8 的棋盘格（开着「列表里直接显示图片」时没有正文区：行里那张图自己长到 108 高，ClipRowView）。
//   文件：一排最多 6 个 48 的缩略图 + 文件名，多的写「+N」。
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
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.UI;

namespace KittyTools;

internal static class ClipLensView
{
    /// <summary>正文区左边：行的内边距 10 + 图标块 24 + 间距 10（和行标题对齐）。</summary>
    public const double Left = ClipLens.RowPadding + 24 + ClipLens.RowSpacing;

    private const double FadeHeight = 12;

    /// <summary>正文的字色（具体颜色，渐隐要从它渐变到透明）。</summary>
    public static Color Ink => Theme.EffectiveTheme == ElementTheme.Dark
        ? Color.FromArgb(255, 255, 255, 255)
        : Color.FromArgb(228, 0, 0, 0);

    private static Color TertiaryInk => Theme.EffectiveTheme == ElementTheme.Dark
        ? Color.FromArgb(114, 255, 255, 255)
        : Color.FromArgb(114, 0, 0, 0);

    /// <summary>从 height − 12 往下渐变到透明的字色（Absolute：坐标按这段文字自己的左上角算）；height ≤ 0 = 不渐隐（放大卡）。</summary>
    private static Brush Fading(Color color, double height) => height <= 0 ? new SolidColorBrush(color) : new LinearGradientBrush
    {
        MappingMode = BrushMappingMode.Absolute,
        StartPoint = new Windows.Foundation.Point(0, Math.Max(0, height - FadeHeight)),
        EndPoint = new Windows.Foundation.Point(0, height),
        GradientStops =
        {
            new GradientStop { Color = color, Offset = 0 },
            new GradientStop { Color = Color.FromArgb(0, color.R, color.G, color.B), Offset = 1 },
        },
    };

    /// <summary>文本：短的最多两行，长的截取（有搜索词时从命中处）、底部渐隐。</summary>
    public static FrameworkElement Text(string text, string query, double height)
    {
        var shortText = ClipLens.IsShort(text);
        string shown;
        if (shortText)
        {
            shown = text.Trim();
        }
        else
        {
            var source = text.Length > 20_000 ? text[..20_000] : text;
            shown = Search.Excerpt(source, query, before: 40, after: 600) ?? (source.Length > 640 ? source[..640] : source);
        }

        var block = new TextBlock
        {
            Text = shown,
            FontSize = Theme.FontSize("Kitty.FontSize.RowTitle"),
            LineHeight = 20,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = shortText ? 2 : 0,
            TextTrimming = shortText ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            Foreground = shortText ? new SolidColorBrush(Ink) : Fading(Ink, height),
        };
        Highlight(block, shown, query);
        return block;
    }

    /// <summary>
    /// 代码 / JSON：从第一个命中那一行的上一行开始，最多 10 行、每行前 300 字。一行一格：长的折行，行号对着它的第一行（mac CodeLens）——
    /// 一行压成的 JSON 折着往下看，不是只看得到开头一截。
    /// </summary>
    public static FrameworkElement Code(string text, bool json, string query, double height)
    {
        var source = text.Length > 20_000 ? text[..20_000] : text;
        var lines = source.Replace("\r\n", "\n").Split('\n');
        var first = 0;
        if (Search.HitRanges(source, query) is { Count: > 0 } hits)
        {
            first = Math.Max(0, source[..hits[0].Start].Count(ch => ch == '\n') - 1);
        }

        var shown = lines.Skip(first).Take(10).Select(line => line.Length > 300 ? line[..300] : line).ToList();
        var digits = (first + shown.Count).ToString().Length;
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(digits * Math.Ceiling(12 * 0.6) + 2) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        // 每一段字的颜色：底部渐隐要照排好以后的位置重新算
        var inks = new List<(FrameworkElement Row, Color Color, Action<Brush> Paint)>();
        var rows = new List<TextBlock>();
        foreach (var line in shown)
        {
            var row = rows.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var number = CodeLine(11);
            number.Text = (first + row + 1).ToString();
            number.TextAlignment = TextAlignment.Right;
            number.Foreground = new SolidColorBrush(TertiaryInk);
            inks.Add((number, TertiaryInk, brush => number.Foreground = brush));
            var code = CodeLine(12);
            code.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(number, row);
            Grid.SetRow(code, row);
            Grid.SetColumn(code, 1);
            grid.Children.Add(number);
            grid.Children.Add(code);
            rows.Add(code);
        }

        // 整段一起着色（跨行的注释、字符串才认得出），再按换行分到各行
        var joined = string.Join('\n', shown);
        var at = 0;
        foreach (var (start, length, kind) in ClipPreviewRules.Highlight(joined, json))
        {
            var parts = joined.Substring(start, length).Split('\n');
            for (var part = 0; part < parts.Length; part++)
            {
                at += part > 0 ? 1 : 0;
                if (parts[part].Length > 0)
                {
                    var run = SyntaxRun(parts[part], kind, new SolidColorBrush(SyntaxColor(kind)));
                    rows[at].Inlines.Add(run);
                    inks.Add((rows[at], SyntaxColor(kind), brush => run.Foreground = brush));
                }
            }
        }

        for (var row = 0; row < rows.Count; row++)
        {
            Highlight(rows[row], shown[row], query);
        }

        // 折成几行要排完才知道：落进底下 12 里的那几行换成渐隐的字色，坐标按每行自己的左上角算；拖宽了重新折也重新算
        grid.SizeChanged += (_, _) =>
        {
            foreach (var (row, color, paint) in inks)
            {
                var top = row.ActualOffset.Y;
                paint(top < height && top + row.ActualHeight > height - FadeHeight ? Fading(color, height - top) : new SolidColorBrush(color));
            }
        };
        return grid;
    }

    /// <summary>代码里的一行（行号或正文）：等宽、行高 16、贴着格子的顶。</summary>
    private static TextBlock CodeLine(double fontSize) => new()
    {
        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        FontSize = fontSize,
        LineHeight = 16,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        VerticalAlignment = VerticalAlignment.Top,
    };

    /// <summary>
    /// 把一整段代码 / JSON 换成一段段带颜色的字（放大预览、卡片样式的卡，mac SyntaxHighlight）：只着前 2 万字，后面的照原色。字一个不差，
    /// 已经挂上的搜索词黄底（按字的位置）照样对得上。
    /// </summary>
    internal static void Colorize(TextBlock block, string text, bool json)
    {
        var head = text.Length > 20_000 ? text[..20_000] : text;
        block.Inlines.Clear();
        foreach (var (start, length, kind) in ClipPreviewRules.Highlight(head, json))
        {
            block.Inlines.Add(SyntaxRun(head.Substring(start, length), kind, new SolidColorBrush(SyntaxColor(kind))));
        }

        if (head.Length < text.Length)
        {
            block.Inlines.Add(new Run { Text = text[head.Length..] });
        }
    }

    /// <summary>一段着了色的字：关键字 semibold、注释斜体。</summary>
    private static Run SyntaxRun(string text, SyntaxKind kind, Brush brush)
    {
        var run = new Run { Text = text, Foreground = brush };
        if (kind == SyntaxKind.Keyword)
        {
            run.FontWeight = FontWeights.SemiBold;
        }
        else if (kind == SyntaxKind.Comment)
        {
            run.FontStyle = Windows.UI.Text.FontStyle.Italic;
        }

        return run;
    }

    /// <summary>着色的颜色（照 mac：数字紫、关键字粉、字符串红、JSON 的键蓝、注释灰斜体），深浅色各一套系统色。</summary>
    internal static Color SyntaxColor(SyntaxKind kind) => kind switch
    {
        SyntaxKind.Number => Theme.Value(0xAF52DE, 0xBF5AF2),
        SyntaxKind.Keyword => Theme.Value(0xFF2D55, 0xFF375F),
        SyntaxKind.String => Theme.Value(0xFF3B30, 0xFF453A),
        SyntaxKind.Key => Theme.Value(0x007AFF, 0x0A84FF),
        SyntaxKind.Comment => TertiaryInk,
        _ => Ink,
    };

    /// <summary>搜索词黄 0.35 底（同行标题）。</summary>
    private static void Highlight(TextBlock block, string text, string query)
    {
        if (query.Length == 0)
        {
            return;
        }

        var highlighter = new TextHighlighter { Background = new SolidColorBrush(Color.FromArgb(89, 255, 204, 0)) };
        foreach (var (start, length) in Search.HitRanges(text, query))
        {
            highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
        }

        if (highlighter.Ranges.Count > 0)
        {
            block.TextHighlighters.Add(highlighter);
        }
    }

    /// <summary>颜色：色块 + 四枚值胶囊，点一下复制（CopyColor）。</summary>
    public static FrameworkElement ColorSwatch(Rgba color)
    {
        var values = ClipPreviewRules.ColorValues(color);
        // 右边两列占剩下的宽、最宽 440（mac maxWidth 440：面板拖窄时跟着窄，不往外冒）
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 440 });
        var corner = Theme.Corner("Kitty.Corner.Control");
        var swatch = new Grid { Width = 120, Height = 72, CornerRadius = corner };
        if (color.Alpha < 1)
        {
            swatch.Children.Add(ClipRowView.Checker(120, 72, 8));
        }

        var light = ClipPreviewRules.IsLight(color);
        swatch.Children.Add(new Border
        {
            CornerRadius = corner,
            Background = new SolidColorBrush(ToColor(color)),
            BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(51, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = new Viewbox
            {
                StretchDirection = StretchDirection.DownOnly,
                Margin = new Thickness(6, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = values[0],
                    FontSize = 22,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(light ? Windows.UI.Color.FromArgb(204, 0, 0, 0) : Colors.White),
                },
            },
        });
        row.Children.Add(swatch);

        var chips = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        chips.ColumnDefinitions.Add(new ColumnDefinition());
        chips.ColumnDefinitions.Add(new ColumnDefinition());
        chips.RowDefinitions.Add(new RowDefinition());
        chips.RowDefinitions.Add(new RowDefinition());
        for (var index = 0; index < 4; index++)
        {
            var value = values[index];
            var icon = new FontIcon { Glyph = Glyphs.Copy, FontSize = 10, Foreground = Theme.SecondaryText() };
            var content = new Grid { ColumnSpacing = 6 };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.Children.Add(MiddleTrim.Attach(new TextBlock
            {
                Text = value,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            }));
            Grid.SetColumn(icon, 1);
            content.Children.Add(icon);
            var chip = new Button
            {
                Content = content,
                Height = 32,
                Padding = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(0),
                Background = Theme.Brush("Kitty.Fill.Control", Windows.UI.Color.FromArgb(20, 128, 128, 128)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                IsTabStop = false,
            };
            ToolTipService.SetToolTip(chip, T("复制 {0}", value));
            AutomationProperties.SetName(chip, T("复制 {0}", value));
            Motion.PressScale(chip);
            KeepTaps(chip);
            chip.Click += (_, _) => CopyColor(chip, icon, value);
            Grid.SetColumn(chip, index % 2);
            Grid.SetRow(chip, index / 2);
            chips.Children.Add(chip);
        }

        Grid.SetColumn(chips, 1);
        row.Children.Add(chips);
        return row;
    }

    /// <summary>
    /// 点色值复制（透镜的值胶囊、放大预览那四行）：只写剪贴板、不记历史（记了新条目会把选中跳走，mac）。写成了复制图标换成绿色的对勾、1.2 秒后换回来
    /// （mac copiedHold），不出提示，焦点在搜索框、读屏另念一句「已复制 …」（mac Island.announce）；剪贴板被别的程序占着、没写成的说一声。
    /// </summary>
    internal static void CopyColor(FrameworkElement source, FontIcon icon, string value)
    {
        if (!ClipboardWriter.WriteText(value))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        // 同一时刻只有一个对勾（mac copied 只记一格）：1.2 秒里点了别的，上一个当场换回来
        if (_copied is { } last)
        {
            last.Timer.Stop();
            if (last.Icon != icon)
            {
                RestoreCopy(last.Icon);
            }
        }

        Motion.SwapGlyph(icon, Glyphs.Check);
        icon.Foreground = new SolidColorBrush(Theme.Value(0x34C759, 0x30D158));
        ScreenReader.AnnounceSettled(source, () => T("已复制 {0}", value));
        var timer = source.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1.2);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            _copied = null;
            RestoreCopy(icon);
        };
        timer.Start();
        _copied = (icon, timer);
    }

    /// <summary>正显示着对勾的那一格和换回来的计时；没有是 null。</summary>
    private static (FontIcon Icon, Microsoft.UI.Dispatching.DispatcherQueueTimer Timer)? _copied;

    private static void RestoreCopy(FontIcon icon)
    {
        Motion.SwapGlyph(icon, Glyphs.Copy);
        icon.Foreground = Theme.SecondaryText();
    }

    public static Color ToColor(Rgba color) => Windows.UI.Color.FromArgb(
        (byte)Math.Round(color.Alpha * 255), (byte)Math.Round(color.Red * 255),
        (byte)Math.Round(color.Green * 255), (byte)Math.Round(color.Blue * 255));

    /// <summary>图片（「列表里直接显示图片」关着时的正文区）：高 108、宽按比例夹在 60–360，左对齐，棋盘格上放整张。</summary>
    public static FrameworkElement Picture(ClipEntry entry, double scale)
    {
        var (width, height) = ClipLens.PictureSize(entry.Width, entry.Height, expanded: true);
        return new Grid
        {
            Width = width,
            Height = height,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            HorizontalAlignment = HorizontalAlignment.Left,
            BorderBrush = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Children = { WholePicture(entry, scale) },
        };
    }

    /// <summary>8 一格的棋盘格上按比例放下整张图（透镜的正文区、图片行展开时的那一层，ClipRowView.SetExpanded）：铺满外面那一框，框长大时跟着放大。</summary>
    public static Grid WholePicture(ClipEntry entry, double scale)
    {
        var (width, height) = ClipLens.PictureSize(entry.Width, entry.Height, expanded: true);
        var layer = new Grid();
        var checker = ClipRowView.Checker(width, height, 8);
        checker.HorizontalAlignment = HorizontalAlignment.Left;
        checker.VerticalAlignment = VerticalAlignment.Top;
        layer.Children.Add(checker);
        var path = Paths.ImagesFile(entry.Id);
        if (!File.Exists(path))
        {
            // 取不到就是一块灰底、不写字（mac 的缩略图占位同一块底）
            layer.Children.Add(new Border { Background = Theme.Brush("Kitty.Fill.Control", Windows.UI.Color.FromArgb(20, 0, 0, 0)) });
            return layer;
        }

        var image = new Microsoft.UI.Xaml.Controls.Image { Stretch = Stretch.Uniform };
        layer.Children.Add(image);
        _ = LoadAsync(image, path, (int)Math.Round(height * Math.Max(1, scale)));
        return layer;
    }

    /// <summary>
    /// 上一次解出来的那张（REVIEW R48）：选中的还是同一条时，列表刷新（搜索每敲一下、识字、同步带来的 Changed）重建透镜
    /// 不再从盘上重新解码。images\&lt;id&gt;.png 的内容不会变，按路径 + 高认就行；只留一张、108 高，占不了多少。
    /// </summary>
    private static (string Path, int Height, BitmapImage Bitmap)? _lastImage;

    /// <summary>空闲回收时放掉记着的那张。</summary>
    public static void ReleaseCache() => _lastImage = null;

    private static async Task LoadAsync(Microsoft.UI.Xaml.Controls.Image image, string path, int height)
    {
        if (_lastImage is { } last && last.Path == path && last.Height == height)
        {
            image.Source = last.Bitmap;
            return;
        }

        try
        {
            using var stream = await Windows.Storage.Streams.FileRandomAccessStream.OpenAsync(path, FileAccessMode.Read);
            var bitmap = new BitmapImage { DecodePixelHeight = height, DecodePixelType = DecodePixelType.Physical };
            await bitmap.SetSourceAsync(stream);
            image.Source = bitmap;
            _lastImage = (path, height, bitmap);
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.lens-image-failed {ex.GetType().Name}");
        }
    }

    /// <summary>文件：一排最多 6 个，每格 72 宽：48 的系统缩略图 + 11 号文件名，都靠左；多的写「+N」。</summary>
    public static FrameworkElement Files(IReadOnlyList<string> paths, double scale)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        foreach (var path in paths.Take(6))
        {
            var cell = new StackPanel { Width = 72, Spacing = 4 };
            var thumb = new Grid { Width = 48, Height = 48, HorizontalAlignment = HorizontalAlignment.Left };
            var icon = new FontIcon { Glyph = Glyphs.File, FontSize = 32, Foreground = Theme.SecondaryText() };
            thumb.Children.Add(icon);
            cell.Children.Add(thumb);
            var name = MiddleTrim.Attach(new TextBlock
            {
                Text = ClipRowView.FileName(path),
                FontSize = 11,
                Foreground = new SolidColorBrush(Ink),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
            cell.Children.Add(name);
            ToolTipService.SetToolTip(cell, path);
            row.Children.Add(cell);
            _ = CheckFileAsync(path, icon, name, cell, thumb, (uint)Math.Round(48 * Math.Max(1, scale)));
        }

        if (paths.Count > 6)
        {
            row.Children.Add(new TextBlock
            {
                Text = $"+{paths.Count - 6}",
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = Theme.SecondaryText(),
                Height = 48,
                VerticalAlignment = VerticalAlignment.Top,
                Padding = new Thickness(0, 15, 0, 0),
            });
        }

        return row;
    }

    /// <summary>
    /// 在不在、是不是文件夹放到线程池上查（REVIEW R51：路径在断开的网络位置上时每个都能卡好几秒）；先按「在」画出来，
    /// 查完回来改图标、变淡、加「找不到了」，在的再取系统缩略图。
    /// </summary>
    internal static async Task CheckFileAsync(string path, FontIcon icon, TextBlock name, FrameworkElement cell, Grid thumb, uint size)
    {
        var (exists, folder) = await Task.Run(() =>
        {
            var isFolder = Directory.Exists(path);
            return (isFolder || File.Exists(path), isFolder);
        });
        icon.Glyph = folder ? Glyphs.Folder : Glyphs.File;
        if (!exists)
        {
            icon.Opacity = 0.4;
            name.Opacity = 0.5;
            ToolTipService.SetToolTip(cell, T("{0}（找不到了）", path));
            return;
        }

        await LoadThumbnailAsync(thumb, path, size, folder);
    }

    private static async Task LoadThumbnailAsync(Grid host, string path, uint size, bool folder)
    {
        try
        {
            IStorageItemProperties item = folder
                ? await StorageFolder.GetFolderFromPathAsync(path)
                : await StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await item.GetThumbnailAsync(ThumbnailMode.SingleItem, size, ThumbnailOptions.ResizeThumbnail);
            if (thumbnail is null || thumbnail.Size == 0)
            {
                return;
            }

            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(thumbnail);
            host.Children.Clear();
            host.Children.Add(new Microsoft.UI.Xaml.Controls.Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Left,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.file-thumbnail-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 元信息行 22（mac LensView.meta）：「类型 · 字数 / 尺寸 / 个数 · 精确时间 · [16 的程序图标] 程序名」（取不到图标的只写名字），
    /// JSON 右边「原文 / 美化」（默认美化，按钮写「原文」）。
    /// </summary>
    public static FrameworkElement Meta(ClipEntry entry, ContentForm? form, double scale, bool? prettyJson, Action? togglePretty)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var hasSource = !string.IsNullOrEmpty(entry.SourceTitle);
        var fontSize = Theme.FontSize("Kitty.FontSize.Meta");
        grid.Children.Add(new TextBlock
        {
            Text = hasSource ? MetaText(entry, form) + " ·" : MetaText(entry, form),
            FontSize = fontSize,
            Foreground = Theme.SecondaryText(),
            // 末尾的空格 TextBlock 不算宽，用边距让出来
            Margin = new Thickness(0, 0, hasSource ? 4 : 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (hasSource)
        {
            if (ClipIcons.HasAppIcon(entry.SourceExe))
            {
                // 取到了才露出来：取不到时（程序删了）不空一块
                var icon = new Border
                {
                    Width = 16,
                    Height = 16,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Collapsed,
                };
                void Show(ImageSource image)
                {
                    icon.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
                    icon.Visibility = Visibility.Visible;
                }

                if (ClipIcons.AppIcon(entry.SourceExe, scale, Show) is { } cached)
                {
                    Show(cached);
                }

                Grid.SetColumn(icon, 1);
                grid.Children.Add(icon);
            }

            var name = new TextBlock
            {
                Text = entry.SourceTitle,
                FontSize = fontSize,
                Foreground = Theme.SecondaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(name, 2);
            grid.Children.Add(name);
        }

        if (prettyJson is { } pretty && togglePretty is not null)
        {
            var button = new HyperlinkButton
            {
                Content = pretty ? T("原文") : T("美化"),
                FontSize = fontSize,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(0),
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                IsTabStop = false,
                VerticalAlignment = VerticalAlignment.Center,
            };
            ToolTipService.SetToolTip(button, pretty ? T("显示原文（这次呼出里一直有效）") : T("美化 JSON"));
            button.Click += (_, _) => togglePretty();
            KeepTaps(button);
            Grid.SetColumn(button, 3);
            grid.Children.Add(button);
        }

        return grid;
    }

    /// <summary>透镜里自己有事做的按钮：点它不算点那一条（Tapped 会冒泡到透镜，开着「单击条目直接粘贴」时点一下色值就粘出去了）。</summary>
    private static void KeepTaps(UIElement element)
    {
        element.Tapped += (_, args) => args.Handled = true;
        element.DoubleTapped += (_, args) => args.Handled = true;
    }

    /// <summary>「文本 · 70 字 · 14:02」（今天写 14:02，更早写 9月25日 14:02，跨年带年份）。</summary>
    public static string MetaText(ClipEntry entry, ContentForm? form)
    {
        string? detail = entry.Kind switch
        {
            ClipKind.Image => entry.Width > 0 ? $"{entry.Width}×{entry.Height} · {Size(entry.ImageBytes)}" : null,
            ClipKind.Files => T("{0} 个", entry.Files.Length),
            _ => CharacterCount(entry.Text),
        };
        return string.Join(" · ", new[] { TypeTitle(entry, form), detail, ExactTime(entry.CopiedAt) }
            .Where(part => !string.IsNullOrEmpty(part)));
    }

    /// <summary>「70 字」（透镜、放大预览、卡片底行同一个）。</summary>
    internal static string CharacterCount(string? text)
        => T("{0} 字", new System.Globalization.StringInfo(text ?? string.Empty).LengthInTextElements);

    public static string TypeTitle(ClipEntry entry, ContentForm? form) => entry.Kind switch
    {
        ClipKind.Image => T("图片"),
        ClipKind.Files => T("文件"),
        _ => form is { } kind ? ContentForms.Title(kind) : entry.Rich ? T("富文本") : T("文本"),
    };

    public static string ExactTime(long copiedAt)
    {
        var copied = DateTimeOffset.FromUnixTimeMilliseconds(copiedAt).ToLocalTime();
        var now = DateTimeOffset.Now;
        // 日期写成格式项（PLAN-v37 §3）：中文和以前一样，英文按当地的 12 / 24 小时
        return copied.Date == now.Date ? L10n.Id("clipboard.time", "{0:HH:mm}", copied)
            : copied.Year == now.Year ? T("{0:M月d日 HH:mm}", copied)
            : T("{0:yyyy年M月d日 HH:mm}", copied);
    }

    internal static string Size(int bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F0} KB",
        _ => $"{bytes / 1_048_576.0:F1} MB",
    };
}

/// <summary>链接卡的三种摆法（mac LinkCard：compact / shelf / 都不是）。</summary>
internal enum LinkCardStyle
{
    /// <summary>透镜：横排，左头图 160 × 90，右边标题 ≤ 2 行 + 网站 + 网址。</summary>
    Lens,

    /// <summary>卡片样式的一张卡（PLAN-v39）：竖排，头图 96 铺满卡宽（不圆角，卡自己的角裁），下面标题、网站、网址，左右 12。</summary>
    Shelf,

    /// <summary>Ctrl+Y 放大预览（PLAN-v48）：竖排，头图 300，网址能选中、最多两行。</summary>
    Large,
}

/// <summary>
/// 链接卡（mac LinkCard）：头图（取的时候扫光，到了淡入；没头图时网站图标主色的渐变 + 44 的网站图标，都没有是青到靛的渐变 + 地球）、标题 ≤ 2 行
/// （没取到时是主机名）、网站图标和「站名 · 主机」、等宽的网址。取到预览后由面板调 <see cref="Update"/>。
/// </summary>
internal sealed partial class ClipLinkLens : Grid
{
    private readonly LinkCardStyle _style;
    private readonly Grid _hero;
    private readonly GradientStop _tintFrom;
    private readonly GradientStop _tintTo;
    private readonly Border _heroIcon;
    private readonly Border _shimmer;
    private readonly TextBlock _title;
    private readonly Border _siteIcon;
    private readonly TextBlock _site;

    public ClipLinkLens(Uri uri, LinkCardStyle style = LinkCardStyle.Lens)
    {
        Uri = uri;
        _style = style;
        var lens = style == LinkCardStyle.Lens;
        var shelf = style == LinkCardStyle.Shelf;
        if (lens)
        {
            ColumnSpacing = 12;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
        else
        {
            RowSpacing = 8;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        // 没头图时从网址的青到搜索的靛（mac LinkHero：0.45 → 0.25），取到网站图标后两头都换成它的主色
        var url = Theme.Family.For("url");
        var search = Theme.Family.For("search");
        _tintFrom = new GradientStop { Color = Color.FromArgb(115, url.R, url.G, url.B), Offset = 0 };
        _tintTo = new GradientStop { Color = Color.FromArgb(64, search.R, search.G, search.B), Offset = 1 };
        _hero = new Grid
        {
            Width = lens ? 160 : double.NaN,
            Height = lens ? 90 : shelf ? 96 : 300,
            CornerRadius = lens ? Theme.Corner("Kitty.Corner.Control") : shelf ? new CornerRadius(0) : Theme.Corner("Kitty.Corner.Card"),
            BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            BorderThickness = shelf ? new Thickness(0, 0, 0, 1) : new Thickness(1),
            Background = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0),
                EndPoint = new Windows.Foundation.Point(1, 1),
                GradientStops = { _tintFrom, _tintTo },
            },
        };
        // 扫光那条带子从框外扫进来，要裁在框里
        _hero.SizeChanged += (_, args) => _hero.Clip = new RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(0, 0, args.NewSize.Width, args.NewSize.Height),
        };
        _heroIcon = KindTile.Create("url", Glyphs.Globe, 44);
        _heroIcon.HorizontalAlignment = HorizontalAlignment.Center;
        _heroIcon.VerticalAlignment = VerticalAlignment.Center;
        _hero.Children.Add(_heroIcon);
        _shimmer = new Border { Background = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        AutomationProperties.SetName(_shimmer, T("正在读取网页"));
        _hero.Children.Add(_shimmer);
        Children.Add(_hero);

        var details = new StackPanel
        {
            Spacing = lens || shelf ? 6 : 8,
            Padding = shelf ? new Thickness(12, 0, 12, 0) : new Thickness(0, 2, 0, 0),
        };
        _title = new TextBlock
        {
            Text = uri.Host,
            // 卡上 mac 13 → Windows 14（PLAN-v7 §2.1）；透镜和放大预览里 15
            FontSize = shelf ? 14 : 15,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(ClipLensView.Ink),
        };
        details.Children.Add(_title);
        var siteRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        _siteIcon = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(3),
            Child = new FontIcon { Glyph = Glyphs.Globe, FontSize = 11, Foreground = Theme.SecondaryText() },
            VerticalAlignment = VerticalAlignment.Center,
        };
        siteRow.Children.Add(_siteIcon);
        _site = new TextBlock
        {
            Text = uri.Host,
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        siteRow.Children.Add(_site);
        details.Children.Add(siteRow);
        Address = new TextBlock
        {
            Text = uri.ToString(),
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = shelf ? 12 : 11,
            Foreground = Theme.TertiaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = style == LinkCardStyle.Large ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLines = style == LinkCardStyle.Large ? 2 : 1,
            IsTextSelectionEnabled = style == LinkCardStyle.Large,
        };
        // 一行放不下从中间截（mac truncationMode(.middle)）；放大预览里能选中、Ctrl+C 拷的就是它，照原样最多两行
        details.Children.Add(style == LinkCardStyle.Large ? Address : MiddleTrim.Attach(Address));
        if (lens)
        {
            SetColumn(details, 1);
        }
        else
        {
            SetRow(details, 1);
        }

        Children.Add(details);
        AutomationProperties.SetName(this, uri.Host);
    }

    public Uri Uri { get; }

    /// <summary>网址那一行（放大预览里能选中，Ctrl+C 只拷选中的那段）。</summary>
    public TextBlock Address { get; }

    /// <summary>
    /// 正在取：头图区扫光（mac SweepHighlight：一条和头图一样宽、正中白 0.28 两头透明的带子，1.3 s 一趟从左边外面扫到右边外面）；
    /// 系统关了动画效果时是一层静止的淡白 0.14。
    /// </summary>
    public void SetLoading(bool loading)
    {
        if (loading == _loading)
        {
            return;
        }

        // 扫光那层自己也是 settle 淡进、淡出（mac .animation(settle, value: isLoading) + .transition(.opacity)）；淡完了才停、才收
        _loading = loading;
        if (!loading)
        {
            Motion.FadeTo(_shimmer, 0f, MotionCurve.Settle, () =>
            {
                if (!_loading)
                {
                    Sweep(false);
                    _shimmer.Visibility = Visibility.Collapsed;
                }
            });
            return;
        }

        _shimmer.Visibility = Visibility.Visible;
        Motion.FadeUp(_shimmer, MotionCurve.Settle);
        Sweep(true);
    }

    private bool _loading;

    private void Sweep(bool runs)
    {
        if (Motion.Reduced)
        {
            return;
        }

        // 没打开过 Translation 就停它会抛异常：先打开
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetIsTranslationEnabled(_shimmer, true);
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(_shimmer);
        if (!runs)
        {
            visual.StopAnimation("Translation.X");
            return;
        }

        _shimmer.Background = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0, 0.3),
            EndPoint = new Windows.Foundation.Point(1, 0.7),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 0 },
                new GradientStop { Color = Color.FromArgb(71, 255, 255, 255), Offset = 0.5 },
                new GradientStop { Color = Color.FromArgb(0, 255, 255, 255), Offset = 1 },
            },
        };
        var width = (float)(_hero.ActualWidth > 0 ? _hero.ActualWidth : 236);
        var sweep = visual.Compositor.CreateScalarKeyFrameAnimation();
        sweep.InsertKeyFrame(0f, -2 * width);
        sweep.InsertKeyFrame(1f, width, visual.Compositor.CreateLinearEasingFunction());
        sweep.Duration = TimeSpan.FromSeconds(1.3);
        sweep.IterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior.Forever;
        visual.StartAnimation("Translation.X", sweep);
    }

    public void Update(LinkPreviewService.CachedPreview cached, bool animate)
    {
        SetLoading(false);
        var preview = cached.Preview;
        if (!string.IsNullOrWhiteSpace(preview.Title) && preview.Title != _title.Text)
        {
            _title.Text = preview.Title;
            if (animate)
            {
                // 标题换字 settle 淡过去（mac contentTransition(.opacity)）
                Motion.SettleIn(_title);
            }
        }

        _site.Text = string.IsNullOrWhiteSpace(preview.Site) || preview.Site == Uri.Host ? Uri.Host : $"{preview.Site} · {Uri.Host}";
        if (cached.IconBytes is { Length: > 0 } iconBytes)
        {
            _ = SetImageAsync(iconBytes, 88, image =>
            {
                _siteIcon.Child = null;
                _siteIcon.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
                _heroIcon.Child = null;
                _heroIcon.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
                if (animate)
                {
                    Motion.SettleIn(_siteIcon);
                    Motion.SettleIn(_heroIcon);
                }
            });
            _ = TintAsync(iconBytes);
        }

        if (cached.ImageBytes is { Length: > 0 } heroBytes)
        {
            _ = SetImageAsync(heroBytes, _style == LinkCardStyle.Large ? LinkPreviewRules.MaxImageEdge : 480, image =>
            {
                var hero = new Microsoft.UI.Xaml.Controls.Image { Source = image, Stretch = Stretch.UniformToFill };
                _hero.Children.Insert(_hero.Children.Count - 1, hero);
                if (animate)
                {
                    Motion.SettleIn(hero);
                }
            });
        }
    }

    /// <summary>没头图时那块渐变换成网站图标的主色（mac LinkHero.tint）。</summary>
    private async Task TintAsync(byte[] icon)
    {
        if (await ClipQuickLook.AccentAsync(icon) is { } accent)
        {
            _tintFrom.Color = Color.FromArgb(115, accent.R, accent.G, accent.B);
            _tintTo.Color = Color.FromArgb(64, accent.R, accent.G, accent.B);
        }
    }

    private static async Task SetImageAsync(byte[] bytes, int decodeWidth, Action<ImageSource> show)
    {
        try
        {
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
            }

            var bitmap = new BitmapImage { DecodePixelWidth = decodeWidth };
            await bitmap.SetSourceAsync(stream);
            show(bitmap);
        }
        catch (Exception ex)
        {
            Log.Warn($"linkpreview.image-show-failed {ex.GetType().Name}");
        }
    }
}
