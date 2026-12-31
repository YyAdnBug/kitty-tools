// 对照原图改字窗口（PLAN-v64，mac Screenshot/TextProofWindow.swift + TextProofView.swift，2026-12-30）：左边原图、右边认出来的字，
// 对着改错字，换排版（按段接好 / 照原图分行 / 表格），再拷贝或者翻译。从截图工具栏识字旁的 ▾「对照原图改字…」和识字拷贝完提示上的「对照着改」打开。
// 开几扇都行，一扇一张图；改过没拷就关掉的，关窗口时记进剪贴板历史，不白改。规则（三份草稿、对着哪一行）在 Core 的 OcrProof，图那一半在 TextProofPicture。
// 样子同截图历史窗口：不透明的底、分段在标题栏正中（mac 统一工具栏）；强调色只在标出来的那一行和「拷贝全部」上。
// 和 mac 不一样的：认表格是从行框推的，当场就出来，没有「正在认表格…」；查找条是自己的一行（RichEditBox 没有现成的）。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed class TextProofWindow : Window
{
    private const double TextSize = 15;

    /// <summary>行距 4（mac lineSpacing）加在一行字上；RichEdit 按「正好」排，单位是磅。</summary>
    private const float LineSpacingPoints = (float)((TextSize * 1.33 + 4) * PointsPerDip);
    private const double PointsPerDip = 72.0 / 96;

    /// <summary>两边各最窄多少。</summary>
    private const double MinSide = 260;

    /// <summary>CF_UNICODETEXT：粘贴只要字，不要格式和图。</summary>
    private const int UnicodeText = 13;

    private const int MaxTexture = 16384;

    private static readonly List<TextProofWindow> Open = new();

    private readonly OcrProof _proof;
    private readonly TextProofPicture _picture;
    private readonly RichEditBox _box;
    private readonly TextBox _find;
    private readonly Border _layouts = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status;
    private readonly Button _markdown;
    private readonly List<Button> _outputs = new();

    /// <summary>输入法还没确认的那几个字不算改（mac hasMarkedText）。</summary>
    private bool _composing;

    /// <summary>上一次读到的字：只换了格式时 RichEdit 也报「变了」，一样就不当成用户改的。</summary>
    private string _seen = string.Empty;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _closeTimer;
    private bool _closed;

    /// <summary>开一扇。png 是框里那块原图，lines 的框是它的像素。</summary>
    public static async Task ShowAsync(byte[] png, int width, int height, IReadOnlyList<OcrLine> lines)
    {
        // 一张纹理最高 16384：再长的图按这个高度解，看着差不多、不会解不出来
        var image = await ImageCodec.ToBitmapAsync(png, height > MaxTexture ? Math.Max(1, (int)((long)width * MaxTexture / height)) : 0);
        var proof = new OcrProof(lines, width, SettingsService.Current.OcrJoinLines);
        var window = new TextProofWindow(proof, image, width, height);
        // 几扇时错开摆，不正好叠在一起
        if (Open.LastOrDefault() is { } last)
        {
            var step = (int)Math.Round(24 * Displays.AtCursor().Scale);
            window.AppWindow.Move(new Windows.Graphics.PointInt32(last.AppWindow.Position.X + step, last.AppWindow.Position.Y + step));
        }

        Open.Add(window);
        WindowReveal.WhenDrawn(window, () =>
        {
            LongAnnotateWindow.StepBack();
            window.Activate();
            // 截图刚把前台还给原来的程序：光 Activate 会只在任务栏上闪
            Foreground.Restore((HWND)WinRT.Interop.WindowNative.GetWindowHandle(window));
        });
        Log.Info($"screenshot.proof-open lines={lines.Count}");
    }

    /// <summary>
    /// 识字拷贝完的那条提示（mac copyRecognizedText）：「已复制」+ 头几个字，按钮「对照着改」打开这个窗口（字已经认好了，不用再认一遍）。
    /// png 是认的那张图；长图还在编的时候也能先说，点了再等它。
    /// </summary>
    public static void NotifyCopied(string text, Task<byte[]?> png, int width, int height, IReadOnlyList<OcrLine> lines)
        => NoticeHost.Show(
            T("已复制"), OcrService.Excerpt(text.Replace('\n', ' ').Trim(), 30), NoticeTone.Success,
            new NoticeAction(T("对照着改"), () => _ = OpenAsync(png, width, height, lines)));

    private static async Task OpenAsync(Task<byte[]?> png, int width, int height, IReadOnlyList<OcrLine> lines)
    {
        try
        {
            await ShowAsync(await png ?? throw new InvalidOperationException("no image"), width, height, lines);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.proof-failed", ex);
            NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
        }
    }

    /// <summary>截图功能关掉时（mac applyFeatures）。</summary>
    public static void CloseAll()
    {
        foreach (var window in Open.ToList())
        {
            window.HideThenClose();
        }
    }

    private TextProofWindow(OcrProof proof, ImageSource image, int width, int height)
    {
        MemoryProbe.Watch(this);
        _proof = proof;
        var display = Displays.AtCursor();
        Title = T("对照原图改字");
        SystemBackdrop = null;
        _picture = new TextProofPicture(image, width, height, display.Scale, PickLine);
        _box = BuildText();
        _find = BuildFind();
        _status = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var hairline = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        var (bar, drag) = BuildTitleBar();
        var text = new Grid { BorderThickness = new Thickness(1, 0, 0, 0), BorderBrush = hairline };
        text.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        text.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        text.Children.Add(_find);
        Grid.SetRow(_box, 1);
        text.Children.Add(_box);

        // 左右两栏，中间那条线能拖（mac HSplitView），各最窄 260
        var columns = new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = MinSide });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = MinSide });
        columns.Children.Add(_picture.View);
        Grid.SetColumn(text, 1);
        columns.Children.Add(text);
        columns.Children.Add(BuildSplitter(columns));

        // 底下一行：字数在左，操作在右（高 44、左右 16、间距 10）
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        Button Output(string title, Action run)
        {
            var button = new Button { Content = title };
            button.Click += (_, _) => run();
            buttons.Children.Add(button);
            _outputs.Add(button);
            return button;
        }

        _markdown = Output(T("拷贝成 Markdown"), CopyMarkdown);
        if (Features.IsOn(Feature.Translate))
        {
            Output(T("翻译"), () => TranslateHost.ShowText(_proof.Text));
        }

        var copy = Output(T("拷贝全部"), CopyAll);
        copy.Style = Theme.Style("AccentButtonStyle");
        ToolTipService.SetToolTip(copy, "Ctrl+Enter");
        var bottom = new Grid { ColumnSpacing = 10 };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottom.Children.Add(_status);
        Grid.SetColumn(buttons, 1);
        bottom.Children.Add(buttons);
        var footer = new Border
        {
            Height = 45,
            Padding = new Thickness(16, 0, 16, 0),
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = hairline,
            Child = bottom,
        };

        var root = new Grid
        {
            RequestedTheme = Theme.ElementTheme,
            Background = Theme.Brush("Kitty.PageBackground", Theme.Argb(255, 243, 243, 243)),
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(bar);
        Grid.SetRow(columns, 1);
        root.Children.Add(columns);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        root.PreviewKeyDown += OnPreviewKeyDown;
        root.Loaded += (_, _) => _box.Focus(FocusState.Programmatic);
        Content = root;
        SetTitleBar(drag);

        // 900 × 560，摆在正中；最小 620 × 340
        var size = new Windows.Graphics.SizeInt32((int)Math.Round(900 * display.Scale), (int)Math.Round(560 * display.Scale));
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            display.Work.Left + (display.Work.Width - size.Width) / 2, display.Work.Top + (display.Work.Height - size.Height) / 2,
            size.Width, size.Height));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(620 * display.Scale);
            presenter.PreferredMinimumHeight = (int)Math.Round(340 * display.Scale);
        }

        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);
        // 先藏起来再关（同截图历史窗口）：直接关的话系统缩着淡掉的是一整块白底
        AppWindow.Closing += (_, args) =>
        {
            if (_closed)
            {
                return;
            }

            args.Cancel = true;
            HideThenClose();
        };
        WindowRelease.OnClosed(this, () =>
        {
            Open.Remove(this);
            _picture.Release();
            IdleReclaimer.Schedule();
        });
        Load();
    }

    private void HideThenClose()
    {
        if (_closeTimer is not null)
        {
            return;
        }

        // 改过没拷就关的：记进剪贴板历史，不白改
        if (_proof.HasUncopiedEdits && _proof.Text.Length > 0)
        {
            ClipboardService.Instance?.Store.RecordOwnText(_proof.Text);
            Log.Info($"screenshot.proof-kept chars={_proof.Text.Length}");
        }

        AppWindow.Hide();
        _closeTimer = WindowRelease.CreateTimer(this, () =>
        {
            _closed = true;
            Close();
        });
        _closeTimer.Interval = TimeSpan.FromMilliseconds(300);
        _closeTimer.IsRepeating = false;
        _closeTimer.Start();
    }

    // ---- 顶上：标题 + 排版 ----

    private (Grid Bar, Grid Drag) BuildTitleBar()
    {
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        var bar = new Grid { Height = 48, Padding = new Thickness(16, 0, 0, 0), ColumnSpacing = 12 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        // 标题那一块是拖得动的（同截图历史窗口）
        var drag = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        drag.Children.Add(new TextBlock
        {
            Text = T("对照原图改字"),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        bar.Children.Add(drag);
        Grid.SetColumn(_layouts, 1);
        bar.Children.Add(_layouts);
        // 右边那一列至少让出系统的三个钮；窗口挪到另一块屏、改了缩放时重算
        bar.SizeChanged += (_, _) =>
        {
            if (bar.XamlRoot is { } root)
            {
                bar.ColumnDefinitions[2].MinWidth = AppWindow.TitleBar.RightInset / root.RasterizationScale;
            }
        };
        return (bar, drag);
    }

    /// <summary>那排分段照现在的排版重画一份（图里没有表格时退回原来那一档）。</summary>
    private void ShowLayouts()
    {
        var control = SettingsUi.Segmented(
            new[] { T("按段接好"), T("照原图分行"), T("表格") }, (int)_proof.Layout, next => ChooseLayout((OcrProofLayout)next), T("排版"));
        // 整条最窄 280（mac）
        if (control is Border { Child: StackPanel row })
        {
            foreach (var button in row.Children.OfType<ToggleButton>())
            {
                button.MinWidth = 90;
            }
        }

        _layouts.Child = control;
    }

    private void ChooseLayout(OcrProofLayout next)
    {
        if (_proof.Choose(next))
        {
            Log.Info($"screenshot.proof-layout kind={next} rows={_proof.TableRows}");
            Load();
        }
        else if (_proof.HasNoTable)
        {
            Log.Info("screenshot.proof-no-table");
            ShowLayouts();
            ShowStatus();
        }
    }

    // ---- 中间：两栏的分隔 ----

    private static CursorHost BuildSplitter(Grid columns)
    {
        var splitter = new CursorHost
        {
            Width = 6,
            Margin = new Thickness(0, 0, -3, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        Canvas.SetZIndex(splitter, 5);
        AutomationProperties.SetAccessibilityView(splitter, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        splitter.Loaded += (_, _) => splitter.SetCursor(InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast));
        double? grabbed = null;
        splitter.PointerPressed += (_, args) =>
        {
            var point = args.GetCurrentPoint(columns);
            if (point.Properties.IsLeftButtonPressed && splitter.CapturePointer(args.Pointer))
            {
                grabbed = columns.ColumnDefinitions[0].ActualWidth - point.Position.X;
                args.Handled = true;
            }
        };
        splitter.PointerMoved += (_, args) =>
        {
            if (grabbed is { } offset && columns.ActualWidth > 2 * MinSide)
            {
                // 按比例记着：拉窗口时两边一起变
                var left = Math.Clamp(args.GetCurrentPoint(columns).Position.X + offset, MinSide, columns.ActualWidth - MinSide);
                columns.ColumnDefinitions[0].Width = new GridLength(left, GridUnitType.Star);
                columns.ColumnDefinitions[1].Width = new GridLength(columns.ActualWidth - left, GridUnitType.Star);
                args.Handled = true;
            }
        };
        splitter.PointerReleased += (_, args) => splitter.ReleasePointerCapture(args.Pointer);
        splitter.PointerCaptureLost += (_, _) => grabbed = null;
        return splitter;
    }

    // ---- 右边：能改的字 ----

    private RichEditBox BuildText()
    {
        var box = new RichEditBox
        {
            FontSize = TextSize,
            AcceptsReturn = true,
            IsSpellCheckEnabled = false,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Padding = new Thickness(12, 14, 12, 14),
            DisabledFormattingAccelerators = DisabledFormattingAccelerators.All,
            ClipboardCopyFormat = RichEditClipboardFormat.PlainText,
            VerticalAlignment = VerticalAlignment.Stretch,
            // 拖进来的会带格式、带图
            AllowDrop = false,
        };
        // 拿到焦点、悬停时不换底、不加下划线（同便签正文）
        foreach (var key in new[]
                 {
                     "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                     "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused",
                 })
        {
            box.Resources[key] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }

        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        AutomationProperties.SetName(box, T("识别出的文字"));
        box.TextCompositionStarted += (_, _) => _composing = true;
        box.TextCompositionEnded += (_, _) =>
        {
            _composing = false;
            OnTextChanged();
        };
        box.TextChanged += (_, _) => OnTextChanged();
        box.SelectionChanged += (_, _) => FollowCaret();
        box.Paste += (_, args) =>
        {
            args.Handled = true;
            if (box.Document.CanPaste())
            {
                box.Document.Selection.Paste(UnicodeText);
            }
        };
        return box;
    }

    private string ReadText()
    {
        _box.Document.GetText(TextGetOptions.None, out var raw);
        // RichEdit 总在末尾补一个段落符（同 NoteEditor.ReadText）
        return (raw.EndsWith('\r') ? raw[..^1] : raw).Replace('\r', '\n');
    }

    /// <summary>换成这种排版的字：光标回到开头，清掉撤销；表格不折行（折了就看不出列），横着滚，每一列按最宽的那一格排开。</summary>
    private void Load()
    {
        var isTable = _proof.Layout == OcrProofLayout.Table;
        _box.TextWrapping = isTable ? TextWrapping.NoWrap : TextWrapping.Wrap;
        ScrollViewer.SetHorizontalScrollBarVisibility(_box, isTable ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        var document = _box.Document;
        var format = document.GetDefaultParagraphFormat();
        format.SetLineSpacing(LineSpacingRule.Exactly, LineSpacingPoints);
        format.ClearAllTabs();
        if (isTable)
        {
            foreach (var stop in TabStops())
            {
                format.AddTab((float)(stop * PointsPerDip), TabAlignment.Left, TabLeader.Spaces);
            }
        }

        document.SetDefaultParagraphFormat(format);
        document.SetText(TextSetOptions.None, _proof.Text.Replace('\n', '\r'));
        document.GetRange(0, int.MaxValue).ParagraphFormat = format;
        document.Selection.SetRange(0, 0);
        document.ClearUndoRedoHistory();
        _seen = ReadText();
        ShowLayouts();
        ShowStatus();
        _markdown.Visibility = isTable ? Visibility.Visible : Visibility.Collapsed;
        _picture.Highlight(_proof.Highlighted);
    }

    /// <summary>制表位（DIP）：先量每一格多宽，位置在 Core 算。</summary>
    private IEnumerable<double> TabStops()
    {
        var ruler = new TextBlock { FontSize = TextSize };
        return TextProofLayout.TabStops(OcrTable.Parse(_proof.Text), cell =>
        {
            ruler.Text = cell;
            ruler.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return ruler.DesiredSize.Width;
        });
    }

    private void OnTextChanged()
    {
        if (_composing)
        {
            return;
        }

        var text = ReadText();
        if (text == _seen)
        {
            return;
        }

        _seen = text;
        _proof.Edit(text);
        ShowStatus();
        FollowCaret();
    }

    /// <summary>光标在第几行，图上就标哪几行。</summary>
    private void FollowCaret()
    {
        _proof.CaretLine = OcrProof.LineAt(_seen, _box.Document.Selection.StartPosition);
        _picture.Highlight(_proof.Highlighted);
    }

    /// <summary>在图上点了一行：右边选中对着的字、滚到、拿焦点。</summary>
    private void PickLine(double x, double y)
    {
        if (_proof.Pick(x, y) is not { } line)
        {
            return;
        }

        var (start, length) = _proof.LineRange(line);
        Select(start, length);
        _box.Focus(FocusState.Programmatic);
        _picture.Highlight(_proof.Highlighted);
    }

    private void Select(int start, int length)
    {
        // 查找时焦点留在查找框里：正文没焦点时的选区系统默认不画，找到了也看不见。每次现取：强调色、浅深可能刚换过
        var accent = Theme.AccentColor;
        _box.SelectionHighlightColorWhenNotFocused = new SolidColorBrush(Theme.Argb(102, accent.R, accent.G, accent.B));
        _box.Document.Selection.SetRange(start, start + length);
        _box.Document.Selection.ScrollIntoView(PointOptions.None);
    }

    // ---- 查找（mac 的查找条是系统的） ----

    private TextBox BuildFind()
    {
        var find = new TextBox { PlaceholderText = T("查找"), Margin = new Thickness(12, 8, 12, 0), Visibility = Visibility.Collapsed };
        find.TextChanged += (_, _) => FindNext(backwards: false, stays: true);
        find.KeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Enter)
            {
                args.Handled = true;
                FindNext(backwards: Down(VirtualKey.Shift), stays: false);
            }
            else if (args.Key == VirtualKey.Escape)
            {
                args.Handled = true;
                find.Visibility = Visibility.Collapsed;
                _box.Focus(FocusState.Programmatic);
            }
        };
        return find;
    }

    /// <summary>stays：还在打要找的词，从现在选中的那处起找（不往后跳）。找到头就从另一头接着找。</summary>
    private void FindNext(bool backwards, bool stays)
    {
        if (_find.Text.Length == 0)
        {
            return;
        }

        var selection = _box.Document.Selection;
        var at = TextProofLayout.Find(_seen, _find.Text, stays ? selection.StartPosition : selection.EndPosition, selection.StartPosition, backwards);
        if (at < 0)
        {
            SystemSound.Beep();
            return;
        }

        Select(at, _find.Text.Length);
    }

    // ---- 底下：字数、拷贝 ----

    private void ShowStatus()
    {
        _status.Text = _proof.HasNoTable
            ? T("这张图里没认出表格")
            : T("{0} 个字", _proof.Text.EnumerateRunes().Count(rune => !Rune.IsWhiteSpace(rune)));
        foreach (var button in _outputs)
        {
            button.IsEnabled = _proof.Text.Length > 0;
        }
    }

    /// <summary>拷贝全部：表格另带一份 HTML，粘进表格软件和文档是真的表格。</summary>
    private void CopyAll()
        => Copy(_proof.Text, _proof.Layout == OcrProofLayout.Table ? OcrTable.ClipboardHtml(OcrTable.Parse(_proof.Text)) : null);

    private void CopyMarkdown() => Copy(OcrTable.Markdown(OcrTable.Parse(_proof.Text)), null);

    private void Copy(string text, string? html)
    {
        if (!OcrService.CopyText(text, html))
        {
            return;
        }

        _proof.Copied();
        Log.Info($"screenshot.proof-copied chars={text.Length} table={html is not null}");
        NoticeHost.Show(T("已复制"), OcrService.Excerpt(_proof.Text.Replace('\n', ' ').Trim(), 30), NoticeTone.Success);
    }

    // ---- 键 ----

    private static bool Down(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        var control = Down(VirtualKey.Control);
        if (control && args.Key == VirtualKey.Enter)
        {
            args.Handled = true;
            if (_proof.Text.Length > 0)
            {
                CopyAll();
            }
        }
        else if (control && args.Key == VirtualKey.W)
        {
            args.Handled = true;
            HideThenClose();
        }
        else if (control && args.Key == VirtualKey.F)
        {
            args.Handled = true;
            _find.Visibility = Visibility.Visible;
            _find.Focus(FocusState.Programmatic);
            _find.SelectAll();
        }
        else if (args.Key == VirtualKey.Tab && !control && !Down(VirtualKey.Shift) && !_composing && _box.FocusState != FocusState.Unfocused)
        {
            // Tab 打一个制表符（表格靠它分格）；Shift+Tab 照旧往前走，出得去
            args.Handled = true;
            _box.Document.Selection.TypeText("\t");
        }
    }
}
