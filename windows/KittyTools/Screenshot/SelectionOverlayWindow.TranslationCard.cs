// 截图翻译盖回截图上之后挂在选区外的译文卡片（PLAN-v18 S7 S9、PLAN-v64，mac TranslationCard.swift 077501b7 73e3fb55、2026-12-30 那一批）。
// 翻完总挂着：全部排得下时只是一条窄栏——「译文 · 哪家翻的」｜语言和服务｜看原文（点一下图上换回原文、再点换回译文，不重新请求）｜
// 在浮窗里看｜拷贝全部译文｜✕；有到字号下限也放不下的段时，标题换成「放不下的 N 段译文」，下面每段一行原文（次要色、一行、末尾省略）+
// 译文全文（13，能选中），最高到屏幕高度的四成，再多在卡片里滚动。点了图上的一段时（_shownBlock）只放这一段，原文也是全文、能选中，
// 「拷贝译文」拷这一段。只在截图页上，不进出图（出的是当时看到的那张图）。
// 放哪：SelectionChrome.TranslationCard（工具栏另一侧、放不下挂栏外面、都放不下进选区左下角）；边距、标题、原文那行按住能拖开，
// 双击回到贴着选区（Drag.cs，PLAN-v50）。已经挂着的原地换内容：不重放长出来的动画，拖开过的左上角不动。
// 收起：选区一变（和换回原文同时）、✕、Esc（列着放不下的段、单独看着一段时 Esc 先收这些，只有窄栏时照常退出截图）、切到录屏。
// 收了以后图上的段还能点（_translation 留着）。
// 焦点在卡片的字上时：方向键、Home / End、翻页、Ctrl+A 归字，选中了字时 Ctrl+C 也归字（没选中照常拷截图），别的键交还遮罩；点进字之前先收下
// 输入中的标注和尺寸。样子同工具栏的一段（PLAN-v50，mac HUDBar）：HUD 材质、两圈描边、圆角 10，影子画在画布上（DrawBarShadows）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private Border? _card;
    /// <summary>卡片上列着字（放不下的段、单独看的那一段）：Esc 先收它。</summary>
    private int _cardLeftovers;
    /// <summary>卡片的位置和大小（DIP）：进了可视树以后 DesiredSize 要等下一轮排版，尺寸胶囊让位时用这份。</summary>
    private RectD _cardFrame;

    /// <summary>卡片的影子：跟着一起长出来（数同下面的 GrowFrom），收起时一起拿掉。</summary>
    private readonly BarShade _cardShade = new(0.94, 8, BarPop, 0);
    /// <summary>「拷贝译文」拷的：全部段的译文（段间空一行），单独看一段时只是那一段。</summary>
    private string _cardTranslation = string.Empty;
    private Button? _cardToggle;
    /// <summary>图上贴的译文和它贴在哪（看原文换回去时用）；这次一段都没画时 null。</summary>
    private byte[]? _translatedPatch;
    private PixelBounds _translatedRect;
    private bool _showingOriginal;

    /// <summary>
    /// 翻完挂的译文卡片（截图自检也直接调）：放在工具栏的另一侧，从靠选区的那条边长出来。译文和放不下的段都没有就什么都不做。
    /// toggles：图上画了译文、能换回原文看；service：哪家翻的；areas / blocks：图上每一段在屏幕上的哪、原文和译文。
    /// </summary>
    private void ShowTranslationCard(
        IReadOnlyList<(string Source, string Translation)> leftovers, string translation, bool toggles, string? service = null,
        IReadOnlyList<(RectD Area, string Source, string Translation)>? blocks = null)
    {
        var text = translation.Length == 0 ? string.Join("\n\n", leftovers.Select(item => item.Translation)) : translation;
        _shownBlock = null;
        if (text.Length == 0)
        {
            _translation = null;
            CloseTranslationCard();
            return;
        }

        _translation = new PageTranslation(
            leftovers, text, toggles, service,
            blocks ?? Array.Empty<(RectD Area, string Source, string Translation)>());
        PlaceTranslationCard();
    }

    /// <summary>
    /// 按 _translation、_shownBlock 挂卡片：宽同选区、夹在 280–420，高最多到屏幕的四成。已经挂着的原地换掉：不重放长出来的动画，
    /// 拖开过的左上角不动，在看原文的照旧。
    /// </summary>
    private void PlaceTranslationCard()
    {
        if (!_session.HasSelection || _session.SelectionScreen != _screen || _translation is not { } shown)
        {
            return;
        }

        var old = _card;
        var oldFrame = _cardFrame;
        // 旧卡片上的字拿着焦点就先还给遮罩，拖开过的位置要在拿掉它之前认（CardHome 按现在的工具栏算）
        PointD? dragged = null;
        if (old is not null)
        {
            var (homeX, homeY, _) = CardHome(oldFrame.Width, oldFrame.Height);
            dragged = homeX != oldFrame.X || homeY != oldFrame.Y ? new PointD(oldFrame.X, oldFrame.Y) : null;
            DropCard(old);
        }

        var block = _shownBlock is { } index ? shown.Blocks[index] : ((RectD Area, string Source, string Translation)?)null;
        var items = block is { } single ? new[] { (single.Source, single.Translation) } : shown.Leftovers;
        var screenWidth = _screen.Width / _scale;
        var screenHeight = _screen.Height / _scale;
        var dip = ToDip(_session.Selection);
        var width = Math.Min(Math.Min(Math.Max(dip.Width, OverlayPage.CardMinWidth), SelectionChrome.CardMaxWidth), screenWidth - 20);
        // 只有窄栏时四边留得少一点
        var pad = items.Count == 0 ? 8.0 : 12.0;
        var inner = width - 2 * pad;
        // 卡片的两圈描边算在 pad 里
        var edge = pad - 0.5 - Theme.Shot.HudStrokeWidth;
        var title = SelectionChrome.CardTitle(block is null ? items.Count : 0);

        var header = new Grid { Height = 24 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock
        {
            // 列着放不下的段时标题已经够长，不写哪家
            Text = shown.Service is { } service && (block is not null || items.Count == 0) ? title + " · " + service : title,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        // 右上角从右往左：关闭、拷贝、在浮窗里看、看原文、语言和服务，间隔 2
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var options = CardButton(Glyphs.Globe, T("语言和服务"));
        options.Click += (_, _) => ToggleCardOptions(options);
        buttons.Children.Add(options);
        _cardToggle = null;
        if (shown.Toggles)
        {
            _cardToggle = CardButton(Glyphs.View, T("看原文"));
            _cardToggle.Click += (_, _) => ToggleOriginal();
            PaintCardToggle();
            buttons.Children.Add(_cardToggle);
        }

        // 这一次改走翻译浮窗（能对比几个服务、收藏、朗读；PLAN-v49，mac f1cd7768）
        var panel = CardButton(Glyphs.OpenInNewWindow, T("在浮窗里看"));
        panel.Click += (_, _) => TranslateInPanelOnce();
        buttons.Children.Add(panel);
        var copy = CardButton(Glyphs.Copy, T("拷贝译文"));
        copy.Click += (_, _) => CopyTranslation();
        buttons.Children.Add(copy);
        var close = CardButton(Glyphs.Close, T("关闭"));
        close.Click += (_, _) => CloseTranslationCard();
        buttons.Children.Add(close);
        Grid.SetColumn(buttons, 1);
        header.Children.Add(buttons);

        var content = new StackPanel { Width = inner };
        content.Children.Add(header);
        if (items.Count > 0)
        {
            var document = new StackPanel { Spacing = 10 };
            foreach (var (source, translated) in items)
            {
                var item = new StackPanel { Spacing = block is null ? 2 : 8 };
                if (block is null)
                {
                    var line = OneLine(source);
                    var original = new TextBlock
                    {
                        Text = line,
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        TextWrapping = TextWrapping.NoWrap,
                        MaxLines = 1,
                    };
                    AutomationProperties.SetName(original, T("原文：{0}", line));
                    item.Children.Add(original);
                }
                else
                {
                    item.Children.Add(CardText(source, Theme.Shot.HudSecondaryLabel, L10n.Id("translate.card.source", "原文")));
                }

                item.Children.Add(CardText(translated, Theme.Shot.HudLabel, T("译文")));
                document.Children.Add(item);
            }

            // 滚动条撑到卡边上
            content.Children.Add(KittyTools.Ui.EdgeScroll.ToRightEdge(new ScrollViewer
            {
                Margin = new Thickness(0, 6, 0, 0),
                MaxHeight = Math.Max(40, screenHeight * 0.4 - 24 - 3 * pad),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = document,
            }, edge));
        }

        var card = new Border
        {
            Width = width,
            CornerRadius = new CornerRadius(10),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
            BorderThickness = new Thickness(0.5),
            Child = new Border
            {
                CornerRadius = new CornerRadius(9.5),
                Background = HudMaterial(),
                BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
                BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
                Child = DragSurface(content, new Thickness(edge)),
            },
        };
        AutomationProperties.SetName(card, title);
        Canvas.SetZIndex(card, 12);
        DragCard(card);
        card.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
        var (x, y, growsDown) = CardHome(width, card.DesiredSize.Height);
        if (dragged is { } at)
        {
            (x, y, _) = SelectionChrome.DraggedToolbar(
                at.X, at.Y, width, card.DesiredSize.Height, new RectD(dip.X, dip.Y, dip.Width, dip.Height), screenWidth, screenHeight);
        }

        Canvas.SetLeft(card, x);
        Canvas.SetTop(card, y);
        _cardFrame = new RectD(x, y, width, card.DesiredSize.Height);
        _root.Children.Add(card);
        _card = card;
        _cardLeftovers = items.Count;
        _cardTranslation = block?.Translation ?? shown.Text;
        if (old is null)
        {
            // 从选区横向正中那一点长出来（同工具栏）
            var root = Math.Clamp((dip.X + dip.Width / 2 - x) / width, 0, 1);
            GrowFrom(card, 0.94f, root, growsDown, away: 8, BarDelayMs);
            _cardShade.Grow(root, growsDown, BarDelayMs);
        }

        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    /// <summary>卡片里能选的一段字（译文；单独看一段时原文也是）。</summary>
    private TextBlock CardText(string text, Windows.UI.Color color, string name)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = new SolidColorBrush(color),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            // 右键、选完字都不出系统那条浅色的菜单（mac 卡片上右键没有菜单）
            ContextFlyout = null,
            SelectionFlyout = null,
        };
        AutomationProperties.SetName(block, name);
        block.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnCardTextPressed), handledEventsToo: true);
        block.KeyDown += OnCardTextKeyDown;
        return block;
    }

    /// <summary>卡片贴着选区时放哪（刚挂上、双击回去，mac cardHome）。</summary>
    private (double X, double Y, bool GrowsDown) CardHome(double width, double height)
    {
        var dip = ToDip(_session.Selection);
        RectD? toolbar = _toolbar.Visibility == Visibility.Visible
            ? new RectD(Canvas.GetLeft(_toolbar), Canvas.GetTop(_toolbar), _toolbar.DesiredSize.Width, _toolbar.DesiredSize.Height)
            : null;
        return SelectionChrome.TranslationCard(
            width, height, new RectD(dip.X, dip.Y, dip.Width, dip.Height), toolbar,
            _session.Mode == ScreenshotMode.Capture ? 6 + 34 : 0, _screen.Width / _scale, _screen.Height / _scale);
    }

    /// <summary>
    /// 收起译文卡片：正换回原文在看时图换回译文（开关跟着卡片走了）；图上的段还能点开（_translation 留着）。
    /// restoreTranslation false：图另有去处（选区变了、交给浮窗），不换回来。
    /// </summary>
    private void CloseTranslationCard(bool restoreTranslation = true)
    {
        _shownBlock = null;
        if (_card is not { } card)
        {
            return;
        }

        DropCard(card);
        if (_showingOriginal && restoreTranslation)
        {
            ToggleOriginal();
        }

        _showingOriginal = false;
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    /// <summary>拿掉一张卡片：焦点在它的字上就还给遮罩（不然按键没人接）。</summary>
    private void DropCard(Border card)
    {
        _card = null;
        _cardToggle = null;
        _cardLeftovers = 0;
        var focused = FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject element && IsInside(element, card);
        _root.Children.Remove(card);
        if (focused)
        {
            _canvas.Focus(FocusState.Programmatic);
        }
    }

    /// <summary>切去录屏：录的是屏幕，图上不留译文，也不再翻。</summary>
    private void ForgetTranslation()
    {
        CancelTranslation();
        _translation = null;
        DropTranslation();
        CloseTranslationCard(restoreTranslation: false);
    }

    /// <summary>卡片上的「拷贝译文」：全部段的译文（段间空一行），本 App 生成的新文字，记进剪贴板历史。</summary>
    private void CopyTranslation()
    {
        if (_card is null || _cardTranslation.Length == 0)
        {
            return;
        }

        if (ClipboardWriter.WriteText(_cardTranslation))
        {
            ClipboardService.Instance?.MarkOwnWrite();
            ClipboardService.Instance?.Store.RecordOwnText(_cardTranslation);
            Flash(T("已拷贝译文"), 1500);
            Announce(T("已拷贝译文"));
        }
        else
        {
            Flash(T("拷贝失败"), 1500);
        }
    }

    /// <summary>卡片上的「看原文」：图上换回原文 / 再换回译文，不重新请求；出图按当时看到的那张。</summary>
    internal void ToggleOriginal()
    {
        if (_translatedPatch is not { } translated || _untranslated.OriginalFor(_session.Selection) is not { } original)
        {
            return;
        }

        _showingOriginal = !_showingOriginal;
        Paste(_showingOriginal ? original : translated, _translatedRect);
        PaintCardToggle();
        if (_card is not null)
        {
            Flash(_showingOriginal ? T("正在看原文") : T("已换回译文"), 1500);
        }
    }

    /// <summary>看原文开关的样子跟着图走：看着原文时图标是强调色、不加底（mac 的眼睛另换成实心的，Fluent 没有实心的眼睛），提示和读屏名换成「看译文」。</summary>
    private void PaintCardToggle()
    {
        if (_cardToggle is not { } toggle)
        {
            return;
        }

        Tint(toggle, _showingOriginal);
        var name = _showingOriginal ? T("看译文") : T("看原文");
        ToolTipService.SetToolTip(toggle, name);
        AutomationProperties.SetName(toggle, name);
        AutomationProperties.SetItemStatus(toggle, _showingOriginal ? T("图上是原文") : T("图上是译文"));
    }

    /// <summary>点进卡片的字之前：先收下输入中的文字标注、尺寸（不然接着打的字会被当成截图的快捷键）。</summary>
    private void OnCardTextPressed(object sender, PointerRoutedEventArgs e)
    {
        CommitText();
        EndSizeEditing(commit: true);
    }

    /// <summary>
    /// 字拿着焦点时：挪选中范围的键、Ctrl+A、选中了字时的 Ctrl+C 归字，别的键交还给遮罩（Esc 收卡片、Enter 拷贝截图、工具键照常；没选中字时
    /// Ctrl+C 拷的是截图，mac performKeyEquivalent）。
    /// </summary>
    private void OnCardTextKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var control = IsDown(Windows.System.VirtualKey.Control);
        if (e.Key is Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right or Windows.System.VirtualKey.Up
                or Windows.System.VirtualKey.Down or Windows.System.VirtualKey.Home or Windows.System.VirtualKey.End
                or Windows.System.VirtualKey.PageUp or Windows.System.VirtualKey.PageDown
                or Windows.System.VirtualKey.Shift or Windows.System.VirtualKey.Control ||
            (control && (e.Key == Windows.System.VirtualKey.A ||
                (e.Key == Windows.System.VirtualKey.C && sender is TextBlock { SelectedText.Length: > 0 }))))
        {
            return;
        }

        _canvas.Focus(FocusState.Programmatic);
        OnKeyDown(_canvas, e);
        e.Handled = true;
    }

    private static Button CardButton(string glyph, string name)
    {
        var button = ToolbarButton(glyph, name, name, width: 24);
        button.Height = 24;
        button.CornerRadius = new CornerRadius(6);  // 12 在 24 的钮上画出来是个圆（mac dd4e9b07：小图标钮用 Radius.control）
        if (button.Content is FontIcon icon)
        {
            icon.FontSize = 12;
        }

        return button;
    }

    private static bool IsInside(DependencyObject element, DependencyObject container)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, container))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>原文那行：换行、连续空白并成一个空格（一行显示）。</summary>
    private static string OneLine(string text)
        => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>截图自检：照真的那条路挂一张卡片（leftovers：列两段放不下的；否则只有窄栏）。</summary>
    internal void ShowProbeTranslationCard(bool leftovers)
    {
        var items = leftovers
            ? new List<(string, string)>
            {
                ("识别元素的默认值改为关闭，保留原色以便验证", "Change the default value of the recognition element to off, and keep the original color for verification."),
                ("设置 › 截图 › 截图翻译时把译文直接盖回截图上", "Settings › Screenshot › Put the translation back onto the screenshot when translating a screenshot"),
            }
            : new List<(string, string)>();
        ShowTranslationCard(
            items, string.Join("\n\n", items.Select(item => item.Item2)) is { Length: > 0 } all ? all : "Usage steps", toggles: true, "DeepL");
    }

    internal void CloseProbeTranslationCard()
    {
        CloseTranslationCard();
        _translation = null;
    }
}
