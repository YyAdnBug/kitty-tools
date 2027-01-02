// 选状态的面板（PLAN-v12 N5，照 mac StatusScreen/StatusPicker.swift）：按状态屏的全局快捷键先出它（这时键盘鼠标还没被拦）。
// 外壳同主界面 / 剪贴板面板：亚克力、DWM 圆角阴影、置顶、不进 Alt+Tab，鼠标所在屏中央，失去激活就收起。整扇淡入；用户关掉的（Esc、Ctrl+W、
// 点别处）整扇淡出 0.10 s，选了状态、被别的面板收起的当场没（PanelStandIn，mac dismiss / hide）。
// 尺寸照 mac（PLAN-v38 块 7 样式对齐，数在 StatusScreenRules.Picker*）：一行最多 4 张卡片、多了折行，面板宽至少两格、四周内缩 16，
// 格子横向间距 8、行间 12；卡片 = 缩小的真画面（StatusScreenView.Preview，200 × 125）四周留 4 给选中那一圈 + 下面 6 一行（18 高、居中）
// 数字键帽（前 9 张）和标题（13 号，选中的主文字色、别的次要色）。
// 选中 = 画面外一圈强调色（2，和画面之间空 2）、圈连画面一起放大到 1.04（snap 曲线，标题不跟着放大；打开面板、按住方向键连发时直接到位，R107 同 mac）；
// 圈淡进淡出、标题换字色也跟着那条 snap（PLAN-v72）。没选中的悬停时整格（圈 + 那行字）铺一层淡底，0.10 秒淡进淡出。默认选中上次进入的那个。
// 键盘：←→ 挨个走、到头回绕，↑↓ 换行（StatusScreenRules.PickerMoved，同 mac）、1–9 直接进入那一张、Enter 进入、Esc / Ctrl+W 收起；
// 多到要滚时（矮屏、十几张）选中的那一行被挡住才滚（mac RevealsSelection，StatusScreenRules.PickerReveal：顶上让出、底下留内缩），
// 换选中带动画、打开和连发时直接到位；刚呼出时先滚到选中的那一行（PickerInitialScroll）。
// 开着时再按一次快捷键 = 选中下一张。点卡片直接进入。
// 底栏照启动器：左边三条只提示键位、不能点的「选择 ←→」「直接进入 1–N」「取消 Esc」（次要色字 + 键帽，组间距 12），右边能点的「进入 ↩」；
// 左右比别的面板多缩 4（= 选中圈），和卡片共用左右边线。
// 设置里开了「按快捷键直接进入排在最前面的状态」时不出面板（ToggleOrEnterFirst）。
// 和剪贴板面板、启动器、主界面互斥：打开它收起那几块。
// 进入：面板当场收起，选中那张卡片里缩小的画面从它在屏幕上的位置长到整屏（StatusScreenHost.Enter 的 growFrom，R107 同 mac Z14a）；
// 快捷键直接进入、托盘 / 启动器进入照旧整屏直接出来。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.UI.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed class StatusPicker : Window
{
    private static StatusPicker? _instance;

    private readonly UserControl _keys;
    private readonly Grid _grid;
    private readonly ScrollViewer _scroll;
    private readonly FrameSpring _scrollSpring;
    private readonly HWND _hwnd;
    private readonly StackPanel _hints;
    private readonly List<Border> _cards = new();
    private readonly List<Grid> _pictures = new();
    private readonly List<Border> _rings = new();
    private readonly List<Border> _hovers = new();
    private readonly List<TextBlock> _labels = new();
    private readonly List<FrameworkElement> _previews = new();
    private List<StatusPreset> _presets = new();
    private int _selection;

    /// <summary>指针停在哪张上（-1 = 没有）：选中的不铺悬停底，选中挪走了、指针还停着就再铺上。</summary>
    private int _hovered = -1;

    /// <summary>还没滚到的目标（带动画滚的途中又换了选中，按目标算看不看得见，同 mac viewport.destination）；滚停了清掉。</summary>
    private double? _scrollTarget;
    private bool _visible;
    private bool _hiding;
    private HWND _previous;

    private StatusPicker()
    {
        Title = T("{0} 状态屏", Paths.ProductName);
        _grid = new Grid
        {
            ColumnSpacing = StatusScreenRules.PickerGap,
            RowSpacing = StatusScreenRules.PickerRowGap,
            Margin = new Thickness(StatusScreenRules.PickerInset),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        _scroll = new ScrollViewer { Content = _grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _scrollSpring = new FrameSpring(offset => _scroll.ChangeView(null, offset, null, disableAnimation: true));
        _scroll.ViewChanged += (_, args) =>
        {
            // 弹簧每一帧都摆一次位置，每次都报「滚停了」
            if (!args.IsIntermediate && !_scrollSpring.IsRunning)
            {
                _scrollTarget = null;
            }
        };
        var footer = new PanelFooter();
        // 左边三条按键提示（Build 里按张数填「1–N」）；左右多缩 4，和卡片的选中圈对齐（mac 底栏左右 20 = 内缩 16 + 圈 4）
        _hints = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(StatusScreenRules.PickerRing, 0, 0, 0),
        };
        footer.SetLeading(_hints);
        footer.AddVerb(T("进入"), "↩", primary: true, EnterSelected);
        footer.Right.Margin = new Thickness(0, 0, StatusScreenRules.PickerRing, 0);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(footer, 1);
        layout.Children.Add(_scroll);
        layout.Children.Add(footer);
        _keys = new UserControl
        {
            Content = layout,
            IsTabStop = true,
            UseSystemFocusVisuals = false,
            RequestedTheme = Theme.ElementTheme,
        };
        _keys.KeyDown += OnKeyDown;
        AutomationProperties.SetName(_keys, T("选一个状态进入"));
        Content = _keys;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            HideSelf(restoreForeground: true, fades: true);
        };
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _visible && !_hiding)
            {
                HideSelf(restoreForeground: false, fades: true);
            }
        };
    }

    public static bool IsVisible => _instance?._visible == true;

    /// <summary>
    /// 全局快捷键：设置里开了「直接进入」就进排在最前面的状态；否则开着时选中下一张、没开就打开（默认选中上次进入的）。
    /// </summary>
    public static void ToggleOrEnterFirst()
    {
        if (SettingsService.Current.StatusScreenHotKeyEntersFirst)
        {
            Hide();
            StatusScreenHost.Enter(StatusScreenHost.Presets[0]);
            return;
        }

        if (_instance is { _visible: true } open)
        {
            open.Select(StatusScreenRules.NextIndex(open._selection, open._presets.Count));
            return;
        }

        try
        {
            _instance ??= new StatusPicker();
            _instance.ShowSelf();
        }
        catch (Exception ex)
        {
            Log.Error("status.picker-failed", ex);
        }
    }

    public static void Hide() => _instance?.HideSelf(restoreForeground: false);

    private void ShowSelf()
    {
        OverlayHost.Hide(restoreForeground: false);
        HomePanel.Hide(restoreForeground: false);
        var before = Foreground.Get();
        _previous = before != default && !Foreground.IsOurs(before) ? before : default;
        _keys.RequestedTheme = Theme.ElementTheme;
        _presets = StatusScreenHost.Presets;
        Build();

        // 鼠标所在屏中央；高超过可见区九成时里面滚（StatusScreenRules.PickerLayout，同 mac）。
        var display = Displays.AtCursor();
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var layout = StatusScreenRules.PickerLayout(_presets.Count, display.Work.Height / scale * 0.9);
        var width = MonitorLayout.Pixels(layout.Width, scale);
        var height = MonitorLayout.Pixels(layout.Height, scale);
        // 客户区正好是排出来的大小（系统边框另加，HudFrame.WithFrame）：少一两个像素卡片那一块就会冒出滚动条
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, new RectInt32(
            display.Work.Left + (display.Work.Width - width) / 2, display.Work.Top + (display.Work.Height - height) / 2, width, height)));
        _visible = true;
        // 隐身着拿前台、画上之后整扇淡进来（mac 面板入场；WindowReveal）
        WindowReveal.WhenDrawn(this, () =>
        {
            Activate();
            Foreground.Restore(_hwnd);
        }, fades: !PanelStandIn.JustDismissed(this));
        // 刚呼出：先滚到选中的那一行（看得见就在顶上），按排出来的大小算、不等量
        var selection = StatusScreenRules.DefaultIndex(_presets, SettingsService.Current.StatusScreenLastPreset);
        var initial = layout.Scrolls ? StatusScreenRules.PickerInitialScroll(selection, layout.Height) : 0;
        ScrollHome.Reset(_scroll);
        if (initial > 0)
        {
            _scroll.ChangeView(null, initial, null, disableAnimation: true);
        }

        // 滚动位置要到下一拍才换上：先按要滚到的算，Select 就不会再滚一次
        _scrollTarget = initial;
        Select(selection, MotionCurve.Instant);
        DispatcherQueue.TryEnqueue(() => _keys.Focus(FocusState.Programmatic));
        Log.Info($"status.picker-show count={_presets.Count}");
    }

    /// <param name="fades">用户关掉的：整扇淡出（盖一张它此刻的样子淡掉，窗口自己当场收走）。</param>
    private void HideSelf(bool restoreForeground, bool fades = false)
    {
        if (!_visible)
        {
            return;
        }

        _hiding = true;
        try
        {
            _visible = false;
            _scrollSpring.Stop();
            PanelStandIn.Hide(this, fades);
            // 卡片里的预览放掉（下次打开按那时的列表重建）。
            _grid.Children.Clear();
            _cards.Clear();
            _pictures.Clear();
            _rings.Clear();
            _hovers.Clear();
            _labels.Clear();
            _previews.Clear();
            if (restoreForeground && _previous != default)
            {
                Foreground.Restore(_previous);
            }
        }
        finally
        {
            _hiding = false;
        }
    }

    private void Build()
    {
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        _hovered = -1;
        _cards.Clear();
        _pictures.Clear();
        _rings.Clear();
        _hovers.Clear();
        _labels.Clear();
        _previews.Clear();
        const int perRow = StatusScreenRules.PickerColumns;
        var columns = Math.Min(perRow, _presets.Count);
        for (var column = 0; column < columns; column++)
        {
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(StatusScreenRules.PickerCell.Width) });
        }

        for (var index = 0; index < _presets.Count; index++)
        {
            if (index % perRow == 0)
            {
                _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var card = Card(_presets[index], index);
            Grid.SetRow(card, index / perRow);
            Grid.SetColumn(card, index % perRow);
            _grid.Children.Add(card);
            _cards.Add(card);
        }

        _hints.Children.Clear();
        _hints.Children.Add(Hint(T("选择"), "←→"));
        _hints.Children.Add(Hint(T("直接进入"), StatusScreenRules.PickerDigitsCap(_presets.Count)));
        _hints.Children.Add(Hint(T("取消"), "Esc"));
    }

    /// <summary>底栏左边一条只提示键位的（不能点）：次要色的字 + 键帽，间距 6（mac StatusPickerView.hint）。</summary>
    private static StackPanel Hint(string text, string key)
    {
        var hint = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        hint.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        hint.Children.Add(KeyCap.Create(key));
        return hint;
    }

    /// <summary>
    /// 一张卡片（mac PickerCard）：缩小的真画面（200 × 125）外面一圈选中描边（2，和画面之间空 2；没选中是透明的）+ 下面 6 一行
    /// （数字键帽 + 标题，200 宽、18 高、居中）。悬停时（没选中的）整格铺一层淡底，圆角 = 卡片圆角 + 4（同心）。
    /// </summary>
    private Border Card(StatusPreset preset, int index)
    {
        var preview = StatusScreenView.Preview(preset, StatusScreenRules.PickerCardWidth, StatusScreenRules.PickerCardHeight);
        _previews.Add(preview);
        // 圈一直画着、没选中时透明：选中换了跟着 snap 淡进淡出（mac overlay 的 .transition(.opacity)）
        var ring = new Border
        {
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(StatusScreenRules.CardRadius + StatusScreenRules.PickerRing),
            BorderBrush = new SolidColorBrush(Theme.AccentColor),
            IsHitTestVisible = false,
        };
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(ring).Opacity = 0f;
        _rings.Add(ring);
        preview.Margin = new Thickness(StatusScreenRules.PickerRing);
        var picture = new Grid();
        picture.Children.Add(preview);
        picture.Children.Add(ring);
        _pictures.Add(picture);
        // 两列（键帽 ｜ 标题）的格子：短的缩到内容那么宽、居中，长的到 200 为止、标题截掉（StackPanel 横排时不给子元素限宽，截不了）
        var line = new Grid
        {
            ColumnSpacing = 6,
            Height = StatusScreenRules.PickerLabelHeight,
            MaxWidth = StatusScreenRules.PickerCardWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, StatusScreenRules.PickerLabelGap, 0, 0),
        };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (index < 9)
        {
            line.Children.Add(KeyCap.Create((index + 1).ToString()));
        }
        else
        {
            // 第 10 张起没有键帽：空着的那一列不留间距，标题居中
            line.ColumnSpacing = 0;
        }

        // 13 号（mac 13；PLAN-v7 的 13 → 14 在这里不换：这一行只有 18 高）
        var label = new TextBlock
        {
            Text = StatusPresets.DisplayTitle(preset),
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        _labels.Add(label);
        Grid.SetColumn(label, 1);
        line.Children.Add(label);
        var stack = new StackPanel();
        stack.Children.Add(picture);
        stack.Children.Add(line);
        // 悬停底一直铺着、平时透明，动的是透明度（不用画刷过渡：那是匀速的，关了系统动画时还得跳）
        var hover = new Border
        {
            CornerRadius = new CornerRadius(StatusScreenRules.CardRadius + StatusScreenRules.PickerRing),
            Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 128, 128, 128)),
            IsHitTestVisible = false,
        };
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(hover).Opacity = 0f;
        _hovers.Add(hover);
        var layers = new Grid();
        layers.Children.Add(hover);
        layers.Children.Add(stack);
        // 透明的底：整格都算指针停在上面、都能点
        var card = new Border { Background = new SolidColorBrush(Colors.Transparent), Child = layers };
        AutomationProperties.SetName(card, T("{0}，{1}", StatusPresets.DisplayTitle(preset), StatusPresets.Summary(preset)));
        card.PointerEntered += (_, _) => Hover(index);
        card.PointerExited += (_, _) =>
        {
            if (_hovered == index)
            {
                Hover(-1);
            }
        };
        card.Tapped += (_, _) => EnterAt(index);
        return card;
    }

    /// <summary>
    /// 指针停到第 index 张上（-1 = 走了）：整格的淡底 easeOut 0.10 淡进淡出，关了系统动画也照样淡（mac withAnimation(Curve.hover)）；
    /// 选中的不铺（mac：hovered == index &amp;&amp; !selected）。
    /// </summary>
    private void Hover(int index)
    {
        var previous = _hovered;
        _hovered = index;
        for (var i = 0; i < _hovers.Count; i++)
        {
            if (i == previous || i == index)
            {
                Motion.Hover(_hovers[i], i == index && i != _selection);
            }
        }
    }

    /// <param name="curve">选中那张放大的曲线：键盘换选中是 snap；打开面板、方向键连发是 Instant（mac motion）。</param>
    private void Select(int index, MotionCurve curve = MotionCurve.Snap)
    {
        if (_cards.Count == 0)
        {
            return;
        }

        var previous = _selection;
        _selection = Math.Clamp(index, 0, _cards.Count - 1);
        for (var i = 0; i < _cards.Count; i++)
        {
            // 键盘换选中时只有两张在变（打开时全摆一遍）
            if (curve != MotionCurve.Instant && i != previous && i != _selection)
            {
                continue;
            }

            var selected = i == _selection;
            Motion.FadeAlong(_rings[i], selected ? 1f : 0f, curve);
            Motion.Zoom(_pictures[i], selected ? (float)StatusScreenRules.PickerSelectedScale : 1f, curve);
            Motion.InkTo(_labels[i], selected ? Theme.PrimaryText() : Theme.SecondaryText(), curve);
            // 指针底下的这张被选中 / 选走：淡底跟着同一条走（mac .animation(motion, value: selected) 也管着它）
            Motion.FadeAlong(_hovers[i], i == _hovered && !selected ? 1f : 0f, curve);
        }

        // 选中的那一行被挡住才滚（mac RevealsSelection）：键盘换选中跟着同一条 snap，打开、连发直接到位，减弱动态效果时不动画
        var offset = _scrollTarget ?? _scroll.VerticalOffset;
        if (StatusScreenRules.PickerReveal(_selection, offset, _scroll.ViewportHeight) is { } target && Math.Abs(target - offset) >= 1)
        {
            _scrollTarget = target;
            if (MotionCurves.Effective(curve, Motion.Reduced) is { } spring)
            {
                _scrollSpring.Start(_scroll.VerticalOffset, target, spring);
            }
            else
            {
                _scrollSpring.Stop();
                _scroll.ChangeView(null, target, null, disableAnimation: true);
            }
        }

        AutomationProperties.SetName(_keys, T("选一个状态进入：{0}", StatusPresets.DisplayTitle(_presets[_selection])));
    }

    private void EnterSelected() => EnterAt(_selection);

    /// <summary>进入第 index 张：面板先收起（不还前台：状态屏马上盖上来），再进。</summary>
    private void EnterAt(int index)
    {
        if (index < 0 || index >= _presets.Count)
        {
            return;
        }

        var preset = _presets[index];
        var card = CardRect(index);
        HideSelf(restoreForeground: false);
        StatusScreenHost.Enter(preset, growFrom: card, previous: _previous);
    }

    /// <summary>
    /// 第 index 张卡片里缩小的画面在屏幕上的位置（物理像素，R107）：画面从这里长到整屏。选中的那张是放大了 1.04 的样子
    /// （放大的是外面那一圈，绕它的中心——和画面的中心是同一点）。
    /// 量不出来（还没排好、窗口没了）是 null，进入时就不长。
    /// </summary>
    private unsafe PixelRect? CardRect(int index)
    {
        if (index < 0 || index >= _previews.Count || _previews[index] is not { XamlRoot: { } root } preview ||
            preview.ActualWidth <= 0 || preview.ActualHeight <= 0)
        {
            return null;
        }

        try
        {
            var scale = root.RasterizationScale;
            var bounds = preview.TransformToVisual(null).TransformBounds(new Windows.Foundation.Rect(0, 0, preview.ActualWidth, preview.ActualHeight));
            var zoom = index == _selection ? StatusScreenRules.PickerSelectedScale : 1;
            var origin = new System.Drawing.Point(0, 0);
            PInvoke.ClientToScreen(_hwnd, &origin);
            var width = bounds.Width * zoom;
            var height = bounds.Height * zoom;
            var x = bounds.X - (width - bounds.Width) / 2;
            var y = bounds.Y - (height - bounds.Height) / 2;
            return new PixelRect(
                origin.X + (int)Math.Round(x * scale), origin.Y + (int)Math.Round(y * scale),
                Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        }
        catch (Exception ex)
        {
            Log.Warn($"status.picker-card-rect-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static bool IsDown(VirtualKey key)
        => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // 带 Ctrl / Alt 的不管（mac key(code:modifiers:)：带 ⌘⌃⌥ 的交还给系统），只留 Ctrl+W
        if ((IsDown(VirtualKey.Control) && e.Key != VirtualKey.W) || IsDown(VirtualKey.Menu))
        {
            return;
        }

        var count = _presets.Count;
        // 按住方向键连发时直接到位（mac Style.isKeyRepeat → instant）
        var curve = e.KeyStatus.WasKeyDown ? MotionCurve.Instant : MotionCurve.Snap;
        e.Handled = true;
        switch (e.Key)
        {
            case VirtualKey.Left:
                Select(StatusScreenRules.PickerMoved(_selection, -1, 0, count), curve);
                break;
            case VirtualKey.Right:
                Select(StatusScreenRules.PickerMoved(_selection, 1, 0, count), curve);
                break;
            // Tab = →、Shift+Tab = ←（mac StatusPicker.swift:125，REVIEW R102）
            case VirtualKey.Tab:
                Select(StatusScreenRules.PickerMoved(_selection, IsDown(VirtualKey.Shift) ? -1 : 1, 0, count), curve);
                break;
            case VirtualKey.Up:
                Select(StatusScreenRules.PickerMoved(_selection, 0, -1, count), curve);
                break;
            case VirtualKey.Down:
                Select(StatusScreenRules.PickerMoved(_selection, 0, 1, count), curve);
                break;
            // 空格同 Enter（PLAN-v76 R523，和主界面一致；这块面板没有输入框）
            case VirtualKey.Enter or VirtualKey.Space:
                EnterSelected();
                break;
            case VirtualKey.Escape:
                HideSelf(restoreForeground: true, fades: true);
                break;
            case VirtualKey.W when IsDown(VirtualKey.Control):
                HideSelf(restoreForeground: true, fades: true);
                break;
            case >= VirtualKey.Number1 and <= VirtualKey.Number9:
                EnterAt(e.Key - VirtualKey.Number1);
                break;
            case >= VirtualKey.NumberPad1 and <= VirtualKey.NumberPad9:
                EnterAt(e.Key - VirtualKey.NumberPad1);
                break;
            default:
                e.Handled = false;
                break;
        }
    }
}
