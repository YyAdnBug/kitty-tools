// 剪贴板面板的卡片样式（PLAN-v39，mac issue #88 ClipShelfView）：设置 › 剪贴板「面板样式」选「卡片」时，同一块面板换个摆法——
// 窗口贴着鼠标所在屏的工作区底边横跨（OverlayWindow），从上到下三行：对话框长出来的那块（平时 0 高）｜ 顶栏 52（就是列表的底栏挪上来：
// 左边条数 / 提示 / 多选动词，右边 粘贴 · 操作 ｜ 齿轮 图钉；正中是胶囊搜索框 + 范围和收藏夹的标签）｜ 一排卡（ClipShelfView）。
// 状态、菜单、对话框、键盘和列表是同一套（ClipboardPanel.xaml.cs），这里只放卡片样式自己的：换摆法、顶栏的标签和中间那组怎么分、
// ←→ 这些键、菜单摆在哪、开对话框时压暗下面那排卡。
using KittyTools.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

public sealed partial class ClipboardPanel
{
    private ClipShelfView? _shelf;
    /// <summary>这一次呼出是不是卡片样式（OnShown 时按设置定）。</summary>
    private bool _cards;
    /// <summary>顶栏正中那一组：搜索框 + 标签。</summary>
    private StackPanel? _shelfMiddle;
    /// <summary>开对话框时压暗下面那排卡（点一下 = 取消）。</summary>
    private Border? _shelfScrim;

    /// <summary>浮层窗口按它摆（底部横跨、不能拖、不能拖边）。</summary>
    internal bool IsCards => _cards;

    private double CardsHeightDip => ClipShelfLayout.Height + (_dialogs.IsOpen ? _dialogs.CardHeight : 0);

    /// <summary>换摆法（列表 ↔ 卡片）：只动这块面板里几样东西摆在哪，状态不动。</summary>
    private void ApplyStyle(bool cards)
    {
        if (cards == _cards)
        {
            return;
        }

        _cards = cards;
        _palette.Close();
        _dialogs.Close();
        _quickLook?.Hide(animated: false);
        if (cards)
        {
            EnterCards();
        }
        else
        {
            LeaveCards();
        }

        _footerActions = string.Empty;
    }

    private void EnterCards()
    {
        if (_shelf is null)
        {
            _shelf = new ClipShelfView();
            _shelf.ItemTapped += OnItemTapped;
            _shelf.ItemDoubleTapped += OnItemDoubleTapped;
            _shelf.ItemRightTapped += OnItemRightTapped;
            _shelf.ItemDragStarting += OnItemDragStarting;
            _shelf.ItemDropCompleted += result =>
            {
                if (result != Windows.ApplicationModel.DataTransfer.DataPackageOperation.None)
                {
                    CloseUnlessPinned();
                }
            };
            _shelfScrim = new Border
            {
                Background = ClipDialogHost.Dim(),
                Visibility = Visibility.Collapsed,
                Child = _dialogs.Scrim(),
            };
            _shelfMiddle = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = ClipShelfLayout.MiddleGap,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = new TranslateTransform(),
            };
            Root.SizeChanged += (_, _) => LayoutShelfBar();
            // 顶栏两边实际多宽一变（条数、多选动词、就地提示出来 / 退了）就重分中间那一组（mac onGeometryChange 一直量），
            // 按 ←→ 换卡这种两边不变的不重排
            Footer.Left.SizeChanged += (_, _) => LayoutShelfBar();
            Footer.Right.SizeChanged += (_, _) => LayoutShelfBar();
        }

        // 三行：对话框长出来的那块（*）/ 顶栏 52 / 一排卡 266
        Root.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
        Root.RowDefinitions[1].Height = new GridLength(ClipShelfLayout.BarHeight);
        Root.RowDefinitions[2].Height = new GridLength(ClipShelfLayout.CardHeight + 2 * ClipShelfLayout.StripPadding);
        Root.Children.Remove(SearchLineControl);
        SearchLineControl.SetCapsule(true);
        // 列表样式里摆在搜索线右边的那组标签拿出来（两种样式同一组，ClipboardPanel.Tabs.cs）
        SearchLineControl.SetTrailing(null);
        _shelfMiddle!.Children.Clear();
        _shelfMiddle.Children.Add(SearchLineControl);
        _shelfMiddle.Children.Add(TabSegment);
        Root.Children.Add(_shelfMiddle);
        Grid.SetRow(_shelfMiddle, 1);
        Grid.SetRow(Footer, 1);
        Footer.SetTopBar(true);
        // 左边设了最宽以后要靠左（mac .frame(maxWidth:, alignment: .leading)），不然被居中、往右偏
        Footer.Left.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetRow(ListHost, 2);
        ListHost.Children.Remove(_list);
        ListHost.Children.Insert(0, _shelf);
        ListHost.Children.Insert(1, _shelfScrim!);
        // 对话框贴着顶栏上沿往上长（mac DialogOverlay above）：这一层铺满三行、卡顶对齐；压暗的只是下面那排卡
        ListHost.Children.Remove(_dialogs);
        Root.Children.Add(_dialogs);
        Grid.SetRow(_dialogs, 0);
        Grid.SetRowSpan(_dialogs, 3);
        _dialogs.SetCards(true);
    }

    private void LeaveCards()
    {
        Root.RowDefinitions[0].Height = GridLength.Auto;
        Root.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);
        Root.RowDefinitions[2].Height = new GridLength(36);
        _shelfMiddle!.Children.Clear();
        Root.Children.Remove(_shelfMiddle);
        SearchLineControl.SetCapsule(false);
        SearchLineControl.Width = double.NaN;
        Root.Children.Insert(0, SearchLineControl);
        Grid.SetRow(SearchLineControl, 0);
        Grid.SetRow(Footer, 2);
        Footer.SetTopBar(false);
        Footer.Left.MaxWidth = double.PositiveInfinity;
        Footer.Left.HorizontalAlignment = HorizontalAlignment.Stretch;
        _shelfLayoutKey = string.Empty;
        Grid.SetRow(ListHost, 1);
        ListHost.Children.Remove(_shelf!);
        ListHost.Children.Remove(_shelfScrim!);
        ListHost.Children.Insert(0, _list);
        Root.Children.Remove(_dialogs);
        ListHost.Children.Add(_dialogs);
        _dialogs.SetCards(false);
    }

    /// <summary>
    /// ←→ 换卡（到头不绕，第一张按 ← 不动、勾着的也不清）、Shift+←→ 扩展多选、↑↓ 吞掉、Home / End 第一张 / 最后一张（不带动画），
    /// Ctrl+←→、Shift+Tab 换顶栏的标签（mac D1 D2 + S1：⌘↑ ⌘↓ / ⌘← ⌘→ 换成 Windows 的 Home / End、Ctrl+←→）。
    /// 搜索框里挪光标只剩鼠标（同 mac：←→ 归卡）。返回 true = 处理了。
    /// </summary>
    private bool HandleCardKey(KeyRoutedEventArgs e, bool control, bool shift)
    {
        // 换标签的键和列表样式摆着标签时同一套；带 Alt 的 ←→ 是在搜索词里挪光标，归下面
        if (!IsDown(VirtualKey.Menu) && HandleTabKey(e, control, shift))
        {
            return true;
        }

        switch (e.Key)
        {
            case VirtualKey.Left or VirtualKey.Right when IsDown(VirtualKey.Menu):
            {
                // 搜索词里挪光标（←→ 归卡了）：Alt+←→ 按词跳（mac 卡片样式里是 ⌥←→），带 Shift 连选中一起
                e.Handled = true;
                var text = SearchBox.Text;
                var caret = SearchBox.SelectionStart + (e.Key == VirtualKey.Right ? SearchBox.SelectionLength : 0);
                var target = SearchWordBoundary(text, caret, e.Key == VirtualKey.Right);
                if (shift)
                {
                    var anchor = e.Key == VirtualKey.Right ? SearchBox.SelectionStart : SearchBox.SelectionStart + SearchBox.SelectionLength;
                    SearchBox.Select(Math.Min(anchor, target), Math.Abs(target - anchor));
                }
                else
                {
                    SearchBox.Select(target, 0);
                }

                return true;
            }

            case VirtualKey.Left:
                e.Handled = true;
                MoveSelection(-1, shift, e.KeyStatus.WasKeyDown, wraps: false);
                return true;
            case VirtualKey.Right:
                e.Handled = true;
                MoveSelection(1, shift, e.KeyStatus.WasKeyDown, wraps: false);
                return true;
            case VirtualKey.Up or VirtualKey.Down:
                e.Handled = true;
                return true;
            case VirtualKey.Home or VirtualKey.End when _visible.Count > 0:
            {
                e.Handled = true;
                // 一下跳几千张：不带动画，多选取消
                var index = e.Key == VirtualKey.End ? _visible.Count - 1 : 0;
                _browsing = true;
                _checked.Clear();
                SetViewChecked(null);
                Select(index, MotionCurve.Instant);
                var entry = _visible[index];
                ScreenReader.AnnounceSettled(this, () => ClipRowView.TitleText(entry),
                    () => entry.Kind switch { ClipKind.Image => null, ClipKind.Files => T("文件"), _ => T("文本") });
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>从 caret 往前 / 往后跳到下一个词的边上（空白隔开的词；中文没有空白时一下跳到头）。</summary>
    internal static int SearchWordBoundary(string text, int caret, bool forward)
    {
        var at = Math.Clamp(caret, 0, text.Length);
        if (forward)
        {
            while (at < text.Length && char.IsWhiteSpace(text[at]))
            {
                at++;
            }

            while (at < text.Length && !char.IsWhiteSpace(text[at]))
            {
                at++;
            }
        }
        else
        {
            while (at > 0 && char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }

            while (at > 0 && !char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }
        }

        return at;
    }

    /// <summary>多选勾选变了：两种样子里建好的那几行 / 几张跟着换。curve 同接下来的 Select（列表里高亮、勾选圈一起动；卡片当场换，同 mac）。</summary>
    private void SetViewChecked(IReadOnlySet<long>? checkedIds, MotionCurve curve = MotionCurve.Instant)
    {
        if (_cards)
        {
            _shelf?.SetChecked(checkedIds);
        }
        else
        {
            _list.SetChecked(checkedIds, curve);
        }

        CloseGroupsIfUnchecked();
    }

    /// <summary>开着对话框时压暗下面那排卡（列表样式是对话框那一层自己压暗）；进出都是 settle（mac DialogOverlay）。</summary>
    private void SetShelfScrim(bool shows)
    {
        if (_shelfScrim is not { } scrim || (shows && !_cards) || shows == (scrim.Visibility == Visibility.Visible && scrim.IsHitTestVisible))
        {
            return;
        }

        scrim.IsHitTestVisible = shows;
        if (shows)
        {
            scrim.Visibility = Visibility.Visible;
            Motion.FadeUp(scrim, MotionCurve.Settle);
            return;
        }

        Motion.FadeTo(scrim, 0f, MotionCurve.Settle, () =>
        {
            if (!scrim.IsHitTestVisible)
            {
                scrim.Visibility = Visibility.Collapsed;
            }
        });
    }

    // ---- 顶栏中间那一组（标签自己在 ClipboardPanel.Tabs.cs，和列表样式共用）

    /// <summary>
    /// 顶栏中间那一组怎么分、摆在哪（mac ClipShelfView.middle / middleShift）：量左右两边实际多宽，标签先全摆，放不下从后往前把收藏夹收进「更多 ▾」，
    /// 还放不下整组收成写着当前标签的一个按钮；剩下的给搜索框（160–440）；正中会压到两边时往空的那边挪。
    /// </summary>
    private void LayoutShelfBar()
    {
        if (!_cards || _shelfMiddle is null || _tabSegment is null)
        {
            return;
        }

        var panel = Root.ActualWidth > 0 ? Root.ActualWidth : 1454;
        var infinite = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        Footer.Right.Measure(infinite);
        var right = Footer.Right.DesiredSize.Width;
        // 左边最多让到中间那一组剩最窄（再放不下截「已选 N 条」那一排）
        Footer.Left.MaxWidth = Math.Max(0, panel - 2 * ClipShelfLayout.BarPadding - right - 2 * ClipShelfLayout.Gutter - ClipShelfLayout.MiddleMin);
        Footer.Left.Measure(infinite);
        var left = Math.Min(Footer.Left.DesiredSize.Width, Footer.Left.MaxWidth);
        // 宽度、标签、停着的那个都没变：不重排（不拆「更多 ▾」，开着的菜单不被关掉）
        var key = $"{panel:F0}|{left:F0}|{right:F0}|{_tabsKey}";
        if (key == _shelfLayoutKey)
        {
            return;
        }

        _shelfLayoutKey = key;
        SearchLineControl.Width = ArrangeTabs(panel - 2 * ClipShelfLayout.BarPadding - left - right - 2 * ClipShelfLayout.Gutter);
        _shelfMiddle.Measure(infinite);
        var middle = _shelfMiddle.DesiredSize.Width;
        if (_shelfMiddle.RenderTransform is TranslateTransform shift)
        {
            shift.X = ClipShelfLayout.MiddleShift(panel, left, right, middle);
        }
    }

    /// <summary>上一次排顶栏中间那一组时的宽度和标签（LayoutShelfBar 看它跳过没变的）。</summary>
    private string _shelfLayoutKey = string.Empty;

    /// <summary>
    /// 三个菜单在卡片样式里摆在哪（mac ClipShelfView.menus）：都从顶栏往下落在卡上（8.5 行放得下，不用长高）；
    /// 筛选面板左缘对着搜索框，Ctrl+K 右缘对着「操作 Ctrl+K」的键帽，收藏夹列表对着多选的「收藏夹…」。
    /// </summary>
    private void AnchorShelfPalette(string kind)
    {
        // 上沿在顶栏底边往上 6（mac top = barHeight − 6）：菜单在下面那排卡那一行里，往上伸 6
        _palette.VerticalAlignment = VerticalAlignment.Top;
        if (kind == "actions")
        {
            _palette.HorizontalAlignment = HorizontalAlignment.Right;
            _palette.Margin = new Thickness(0, -6, ActionsRightInset(), 0);
            return;
        }

        FrameworkElement? anchor = kind == "groups" ? (_groupsVerb is { } button ? Ui.BarButton.Label(button) : null) : SearchLineControl;
        var x = anchor is null ? 12 : anchor.TransformToVisual(ListHost).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        _palette.HorizontalAlignment = HorizontalAlignment.Left;
        _palette.Margin = new Thickness(Math.Max(12, x - (kind == "groups" ? 12 : 0)), -6, 0, 0);
    }

    /// <summary>
    /// Ctrl+K 菜单的右缘对着「操作 Ctrl+K」键帽的右缘（mac：⌘K 右缘对着键帽）：量按钮里那排字和键帽（按钮自己左右各多出去一截），换算成离 ListHost 右边多远。
    /// 量不到（还没排版）时按 86（mac 的常数）。列表样式同样用它。
    /// </summary>
    private double ActionsRightInset()
    {
        if (_actionsVerb is not { } button || Ui.BarButton.Label(button) is not { ActualWidth: > 0 } verb || ListHost.ActualWidth <= 0)
        {
            return 86;
        }

        var left = verb.TransformToVisual(ListHost).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        return Math.Max(0, ListHost.ActualWidth - (left + verb.ActualWidth));
    }
}
