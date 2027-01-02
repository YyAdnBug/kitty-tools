// 截图遮罩里贴着选区的控件（PLAN-v9-annotate §7、PLAN-v9 S4 / S5，第 5e 批；主体在 SelectionOverlayWindow.cs）：
// - 尺寸胶囊（U7，mac SizeField）：像素宽高，调整选区时点数字就地变成两个输入框（Tab 切、Enter 生效、Esc 放弃、点别处提交），
//   右边「自由 ▾」比例菜单（自由 / 1:1 / 4:3 / 3:2 / 16:9 / 9:16），选了立刻套用并锁住；按住拖开在 Drag.cs；
// - 工具栏放哪（U5）、松手 40 ms 后长出来 / 拖动选区时淡出让位（U4）；当前工具的底块在工具间滑动（U3）；
// - 读屏播报（U10）、切到录屏（S5）。
// - 工具栏拖开（最左头一个把手；录制条、译文卡片、尺寸胶囊也能拖，见 Drag.cs）、按 H 藏起（PLAN-v29 S2，mac c507bb96 issue #65）：H 藏起
//   工具栏、样式托盘和调整阶段的尺寸胶囊（框选、悬停时照常），快捷键照常，再按一次从选区那条边长回来。录屏的录制条 H 不管。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>尺寸胶囊和输入框的字（等宽，数字不跳）。</summary>
    private static readonly FontFamily SizeFont = new("Cascadia Mono, Consolas");

    private Border _sizeCapsule = null!;
    private readonly TextBlock _widthText = SizeText();
    private readonly TextBlock _heightText = SizeText();
    private Button _widthLabel = null!;
    private Button _heightLabel = null!;
    private TextBox _widthBox = null!;
    private TextBox _heightBox = null!;
    private Button _ratioButton = null!;
    private readonly TextBlock _ratioText = new() { FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
    private readonly FontIcon _ratioChevron = new() { Glyph = Glyphs.ChevronDown, FontSize = 8, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>胶囊里面那一层（底、内圈描边）：右边留多少跟着有没有比例钮换。</summary>
    private Border _sizeInner = null!;
    private bool _sizeEditing;
    private bool _sizeInteractive;

    /// <summary>工具栏在选区哪一侧（样式托盘跟着翻）、是不是正在让位（拖动 / 缩放 / 平移选区时淡出）。</summary>
    private ToolbarSide _toolbarSide;
    private bool _toolbarYielding;
    /// <summary>松手后等那 40 ms 的工具栏：藏着的就先别露出来（不然整亮一下再淡入）。</summary>
    private bool _toolbarPending;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _toolbarTimer;

    /// <summary>藏着工具栏（会话上记的，H 键）：只在截图里算。</summary>
    private bool BarsHidden => _session.BarsHidden && _session.Mode == ScreenshotMode.Capture;

    /// <summary>当前工具的粉色底块和它现在停在哪个工具上（null = 收着）。</summary>
    private Border? _toolChip;
    private AnnotationKind? _chipTool;

    /// <summary>截图工具栏一颗钮多宽：32，屏幕窄得放不下整条时 28（BuildToolbar）。</summary>
    private double _barButton = 32;

    /// <summary>拖动框选途中按着空格：整块平移（按下鼠标前就按着的不算）；上一次拖到哪（平移按增量走）。</summary>
    private bool _spaceDown;
    private PointD _lastDrag;

    /// <summary>按着 Ctrl 时的十字准线（PLAN-v9 S4，mac 是 ⌘）。</summary>
    private bool _crosshair;

    /// <summary>上一次记进日志的工具栏位置（x、y、宽、高）；拖开着的 x、y 记 -1。</summary>
    private (double X, double Y, double Width, double Height) _loggedToolbar;

    private static TextBlock SizeText() => new()
    {
        FontFamily = SizeFont,
        FontSize = 12,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>
    /// 尺寸胶囊（mac SizeField）：HUD 底、内外两圈描边、圆角 6、高 26；左边 8 ｜ 宽 × 高（件间 2）｜ 6 ｜ 比例钮（高 18、圆角 4、左右 5）｜ 4，
    /// 没有比例钮时右边 8。数字和比例钮自己不接指针：整块按住能拖，没拖开的松手才按位置算点了哪个（Drag.cs）；读屏、键盘照常按得动它们。
    /// </summary>
    private Border BuildSizeCapsule()
    {
        _widthLabel = SizeLabel(_widthText, height: false);
        _heightLabel = SizeLabel(_heightText, height: true);
        _widthBox = SizeBox(T("宽（像素）"));
        _heightBox = SizeBox(T("高（像素）"));
        var widthCell = new Grid { VerticalAlignment = VerticalAlignment.Center };
        widthCell.Children.Add(_widthLabel);
        widthCell.Children.Add(FocusGlow(_widthBox));
        widthCell.Children.Add(_widthBox);
        var heightCell = new Grid { VerticalAlignment = VerticalAlignment.Center };
        heightCell.Children.Add(_heightLabel);
        heightCell.Children.Add(FocusGlow(_heightBox));
        heightCell.Children.Add(_heightBox);
        var times = new TextBlock
        {
            Text = "×",
            FontFamily = SizeFont,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0),
        };
        AutomationProperties.SetAccessibilityView(times, AccessibilityView.Raw);

        var ratioContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        ratioContent.Children.Add(_ratioText);
        ratioContent.Children.Add(_ratioChevron);
        _ratioButton = new Button
        {
            Content = ratioContent,
            Height = 18,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(5, 0, 5, 0),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            AllowFocusOnInteraction = false,
            IsHitTestVisible = false,
        };
        _ratioButton.Click += (_, _) => ShowRatioMenu();

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(widthCell);
        row.Children.Add(times);
        row.Children.Add(heightCell);
        row.Children.Add(_ratioButton);
        var surface = new CursorHost { Background = new SolidColorBrush(Colors.Transparent) };
        surface.Children.Add(row);
        _sizeInner = new Border
        {
            CornerRadius = new CornerRadius(5.5),
            Background = new SolidColorBrush(Theme.Shot.HudFill),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Child = surface,
        };
        var capsule = new Border
        {
            Height = 26,
            CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
            BorderThickness = new Thickness(0.5),
            Child = _sizeInner,
            Visibility = Visibility.Collapsed,
        };
        Canvas.SetZIndex(capsule, 10);
        DragSizeCapsule(capsule, surface, times);
        return capsule;
    }

    private Button SizeLabel(TextBlock text, bool height)
    {
        var button = new Button
        {
            Content = text,
            Height = 20,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            AllowFocusOnInteraction = false,
            IsHitTestVisible = false,
        };
        button.Click += (_, _) => BeginSizeEditing(height);
        return button;
    }

    /// <summary>
    /// 有焦点的那个框外面一圈淡光（mac 焦点环的影子：强调色 0.22、模糊 3）：和框自己的那圈边叠在一起，胶囊里就这么点地方，不起模糊效果。
    /// </summary>
    private static Border FocusGlow(TextBox box)
    {
        var glow = new Border
        {
            Margin = new Thickness(-2),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(2),
            BorderBrush = new SolidColorBrush(Theme.Argb(28, Accent.R, Accent.G, Accent.B)),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        box.GotFocus += (_, _) => glow.Visibility = Visibility.Visible;
        box.LostFocus += (_, _) => glow.Visibility = Visibility.Collapsed;
        return glow;
    }

    /// <summary>就地输入的框：等宽 12、没有底色、放得下 5 位数，有焦点时 1 DIP 强调色 0.75 的边（mac 焦点环）。</summary>
    private TextBox SizeBox(string name)
    {
        var box = new TextBox
        {
            Width = 48,
            Height = 20,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(4, 1, 4, 0),
            FontFamily = SizeFont,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Visibility = Visibility.Collapsed,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            MaxLength = 5,
            SelectionHighlightColor = new SolidColorBrush(Theme.Argb(102, Accent.R, Accent.G, Accent.B)),
            // 右键不出系统的文本菜单（mac SizeField）：它把键盘拿走，输到一半的宽高会当场提交
            ContextFlyout = null,
            SelectionFlyout = null,
        };
        var fill = new SolidColorBrush(Colors.Transparent);
        var white = new SolidColorBrush(Theme.Shot.HudLabel);
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
        {
            box.Resources[key] = fill;
        }

        foreach (var key in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
        {
            box.Resources[key] = white;
        }

        box.Resources["TextControlBorderBrush"] = new SolidColorBrush(Colors.Transparent);
        box.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Colors.Transparent);
        box.Resources["TextControlBorderBrushFocused"] = new SolidColorBrush(Theme.Argb(191, Accent.R, Accent.G, Accent.B));
        box.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(1);
        AutomationProperties.SetName(box, name);
        box.PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Windows.System.VirtualKey.Enter:
                    e.Handled = true;
                    EndSizeEditing(commit: true);
                    break;
                case Windows.System.VirtualKey.Escape:
                    // 尺寸输入在 Esc 的顺序里排最前（U8）：放弃输入，不退截图
                    e.Handled = true;
                    EndSizeEditing(commit: false);
                    break;
                case Windows.System.VirtualKey.Tab:
                    // Tab / Shift+Tab 只在宽、高之间切
                    e.Handled = true;
                    var other = ReferenceEquals(box, _widthBox) ? _heightBox : _widthBox;
                    other.Focus(FocusState.Keyboard);
                    other.SelectAll();
                    break;
            }
        };
        box.LostFocus += (_, _) =>
            DispatcherQueue.TryEnqueue(() =>
            {
                // 焦点在宽、高之间切不算；点到别处就按输入的提交（mac：点别处提交）
                var focused = FocusManager.GetFocusedElement(_root.XamlRoot);
                if (_sizeEditing && !ReferenceEquals(focused, _widthBox) && !ReferenceEquals(focused, _heightBox))
                {
                    EndSizeEditing(commit: true);
                }
            });
        return box;
    }

    /// <summary>点了宽 / 高的数字：两个都变成输入框，点的那个全选（先收下打着的字）。</summary>
    private void BeginSizeEditing(bool height)
    {
        if (!_sizeInteractive || _drag != DragKind.None || !_session.HasSelection || _session.SelectionScreen != _screen)
        {
            return;
        }

        CommitText();
        _sizeEditing = true;
        _widthBox.Text = Math.Round(_session.Selection.Width).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _heightBox.Text = Math.Round(_session.Selection.Height).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _widthLabel.Visibility = Visibility.Collapsed;
        _heightLabel.Visibility = Visibility.Collapsed;
        _widthBox.Visibility = Visibility.Visible;
        _heightBox.Visibility = Visibility.Visible;
        var target = height ? _heightBox : _widthBox;
        target.Focus(FocusState.Keyboard);
        target.SelectAll();
        UpdateSizeCapsule();
    }

    /// <summary>收起输入框：commit 时按输入的像素改选区（左上角不动，SelectionChrome.Sized），读不懂的那一项不改。</summary>
    private void EndSizeEditing(bool commit)
    {
        if (!_sizeEditing)
        {
            return;
        }

        _sizeEditing = false;
        _widthBox.Visibility = Visibility.Collapsed;
        _heightBox.Visibility = Visibility.Collapsed;
        _widthLabel.Visibility = Visibility.Visible;
        _heightLabel.Visibility = Visibility.Visible;
        if (commit && _session.HasSelection && _session.SelectionScreen == _screen)
        {
            var selection = _session.Selection;
            var width = int.TryParse(_widthBox.Text, out var w) && w > 0 ? w : selection.Width;
            var height = int.TryParse(_heightBox.Text, out var h) && h > 0 ? h : selection.Height;
            var sized = SelectionChrome.Sized(selection, width, height, DragBounds());
            if (sized != selection)
            {
                _session.SetSelection(_screen, sized);
                Announce(T("选区 {0} × {1}", Math.Round(sized.Width), Math.Round(sized.Height)));
            }
        }

        UpdateSizeCapsule();
        _canvas.Focus(FocusState.Programmatic);
    }

    /// <summary>比例菜单，勾着锁住的那个；开着时再点一下收起（mac toggleRatioMenu）。</summary>
    private void ShowRatioMenu()
    {
        EndSizeEditing(commit: true);
        if (ClosesMenu(T("比例")))
        {
            return;
        }

        CommitText();
        var chip = FrameOf(_ratioButton);
        var capsule = FrameOf(_sizeCapsule);
        PresentMenu(
            T("比例"),
            SelectionChrome.Ratios.Select(ratio => new HudMenu.Entry(
                T(ratio.Title), () => LockRatio(ratio.Title, ratio.Value), Checked: _session.LockedRatio == ratio.Value)).ToList(),
            chip,
            // 点得中比例钮的是它左边外扩 3 到胶囊右边、整个胶囊高（Drag.cs）
            RectD.FromLtrb(chip.X - 3, capsule.Y, capsule.Right, capsule.Bottom));
    }

    /// <summary>选了比例：立刻套用（宽不变、高按比例，顶边和水平中心不动）并锁住，之后框选、拖手柄都按它；「自由」解锁。</summary>
    private void LockRatio(string title, double? ratio)
    {
        _session.LockedRatio = ratio;
        if (ratio is { } locked && _session.HasSelection && _session.SelectionScreen == _screen)
        {
            _session.SetSelection(_screen, RegionMath.ApplyingRatio(locked, _session.Selection, DragBounds()));
        }
        else
        {
            _session.InvalidateAll();
        }

        Announce(ratio is null ? T("已解锁比例") : T("已锁定比例 {0}", title));
    }

    /// <summary>尺寸胶囊跟上选区：数字、比例按钮（锁着时粉底）、位置（SelectionChrome.SizeCapsule 避开工具栏和顶部提示）。</summary>
    private void UpdateSizeCapsule()
    {
        // 还没有选区、悬停着一扇窗口：胶囊写那扇窗口的大小，只读（REVIEW G6，mac updateSizeField(for: selection ?? hovered)）
        var hovered = _session.HasSelection || !_key || _hover is not { } hover
            ? (RectD?)null
            : new RectD(hover.Left, hover.Top, hover.Width, hover.Height);
        if (hovered is null && (_session.SelectionScreen != _screen || !_session.HasSelection))
        {
            EndSizeEditing(commit: false);
            _sizeCapsule.Visibility = Visibility.Collapsed;
            return;
        }

        // 调整选区时（正框着的不算）：数字能点、整块能拖、出比例钮
        var adjusting = hovered is null && _drag != DragKind.Draw && _session.Mode is ScreenshotMode.Capture or ScreenshotMode.Record;
        // 藏着工具栏（H）：调整时尺寸胶囊也藏，框选、悬停窗口时照常（PLAN-v29 S2）
        if (BarsHidden && adjusting && !_sizeEditing)
        {
            _sizeCapsule.Visibility = Visibility.Collapsed;
            return;
        }

        var selection = hovered ?? _session.Selection;
        _widthText.Text = Math.Round(selection.Width).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _heightText.Text = Math.Round(selection.Height).ToString(System.Globalization.CultureInfo.InvariantCulture);
        // 读屏念「宽（像素） 1200」：钮的名字会盖掉里面的字，数字写进去
        AutomationProperties.SetName(_widthLabel, T("宽（像素）") + " " + _widthText.Text);
        AutomationProperties.SetName(_heightLabel, T("高（像素）") + " " + _heightText.Text);
        // 比例钮：没锁时一块淡底，锁着是强调色 0.9 + 压在上面的字色（mac SizeField.show）
        var ratio = SelectionChrome.RatioTitle(_session.LockedRatio);
        var locked = _session.LockedRatio is not null;
        _ratioText.Text = ratio;
        _ratioText.Foreground = _ratioChevron.Foreground = new SolidColorBrush(locked ? OnShotAccent : Theme.Shot.HudLabel);
        _ratioButton.Background = new SolidColorBrush(locked ? Theme.Argb(230, Accent.R, Accent.G, Accent.B) : Theme.Shot.ChipFill);
        AutomationProperties.SetName(_ratioButton, T("比例：{0}", ratio));
        Windows.Foundation.Size Fit(bool chip)
        {
            _ratioButton.Visibility = chip ? Visibility.Visible : Visibility.Collapsed;
            _sizeInner.Padding = new Thickness(7, 0, chip ? 3 : 7, 0);
            _sizeCapsule.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            return _sizeCapsule.DesiredSize;
        }

        _sizeCapsule.Visibility = Visibility.Visible;
        var size = Fit(adjusting && !_sizeEditing);
        var screenWidth = _screen.Width / _scale;
        var screenHeight = _screen.Height / _scale;
        var avoid = new List<RectD>();
        if (HintShows)
        {
            avoid.Add(_hint!.Frame);
        }

        // 拖选区时淡出让位的栏不占地方（mac 只算露着的）
        if (_toolbar.Visibility == Visibility.Visible && !_toolbarYielding)
        {
            avoid.Add(new RectD(Canvas.GetLeft(_toolbar), Canvas.GetTop(_toolbar), _toolbar.DesiredSize.Width, _toolbar.DesiredSize.Height));
            if (_styleTray.Visibility == Visibility.Visible)
            {
                avoid.Add(_trayFrame);
            }
        }

        // 译文卡片（PLAN-v18 S9）挂在选区外，常和尺寸胶囊在同一边：胶囊让开；开着的菜单同样（比例菜单挂在胶囊下面，挨不着）
        if (_card is not null)
        {
            avoid.Add(_cardFrame);
        }

        if (_menu is not null)
        {
            avoid.Add(_menu.Frame);
        }

        // 数字写整个选区的物理像素（X5），位置围着落在这块屏上的那一段（PLAN-v30 §4）
        var dip = ToDip(hovered is null ? VisiblePart(selection) : selection);
        var area = new RectD(dip.X, dip.Y, dip.Width, dip.Height);
        double x, y;
        var interactive = true;
        if (adjusting && _sizeOrigin is { } dragged)
        {
            // 拖过：这个选区里一直按拖到的地方（夹在屏内 10，同拖过的工具栏）
            (x, y, _) = SelectionChrome.DraggedToolbar(dragged.X, dragged.Y, size.Width, size.Height, area, screenWidth, screenHeight);
        }
        else
        {
            (x, y, interactive) = SelectionChrome.SizeCapsule(
                area, size.Width, size.Height, screenWidth, screenHeight, avoid, sidesFirst: _card is not null);
            if (!interactive && !_sizeEditing)
            {
                // 哪儿都放不下、压在选区里：只读，不出比例钮
                Fit(chip: false);
            }
        }

        Canvas.SetLeft(_sizeCapsule, x);
        Canvas.SetTop(_sizeCapsule, y);
        // 影子在画布上（DrawBarShadows）：挪了、变宽了就重画
        var frame = new RectD(x, y, _sizeCapsule.DesiredSize.Width, _sizeCapsule.DesiredSize.Height);
        if (frame != _sizeFrame)
        {
            _sizeFrame = frame;
            _canvas.Invalidate();
        }

        // 框选、拖边时只读、不接点（不挡拖动）；放不下只能压在选区里时也只读；单击选中之后等着第二下时也不接点
        _sizeInteractive = interactive && adjusting && _drag == DragKind.None;
        _sizeCapsule.IsHitTestVisible = (_sizeInteractive && !AwaitsSecondClick) || _sizeEditing;
    }

    /// <summary>
    /// 工具栏放哪（U5）：选区下方 10、水平按设置 › 截图「工具栏位置」靠右（默认，PLAN-v12 N4）或居中，下面连样式托盘放不下放上方，
    /// 都放不下放进选区底部（SelectionChrome.Toolbar）。
    /// 拖动 / 缩放 / 平移选区时 0.10 s 淡出让位，松手 40 ms 后从靠选区那条边长出来（U4；画标注、拖标注时不动）。
    /// 上下都放不下、旁边放得下时放选区旁边（PLAN-v29 S2）；拖开过就按拖到的地方（DraggedToolbar），按 H 藏着就不出。
    /// 截图和录屏（录制条）都有；识字、截图翻译没有。
    /// </summary>
    private void PositionToolbar()
    {
        if (_menu is not null && (!_session.HasSelection || BarsHidden || _session.Selection != _menuSelection))
        {
            DismissMenu();
        }

        if (_session.Mode is not (ScreenshotMode.Capture or ScreenshotMode.Record) || _session.SelectionScreen != _screen ||
            !_session.HasSelection)
        {
            _toolbar.Visibility = Visibility.Collapsed;
            _toolbarYielding = false;
            _toolbarPending = false;
            // 选区没了（右键清掉、换到别的屏）：拖开的位置作废
            ForgetDragged();
            UpdateSizeCapsule();
            return;
        }

        if (BarsHidden)
        {
            _toolbar.Visibility = Visibility.Collapsed;
            _toolbarYielding = false;
            _toolbarPending = false;
            UpdateSizeCapsule();
            return;
        }

        // 按在选区里 / 边上还没拖开不算，不然单击一下栏就闪一下（mac movesSelection）
        var yielding = _drag == DragKind.Draw || (_drag is DragKind.Resize or DragKind.Move && _session.LocalTo(_screen) != _original);
        // 本来藏着的（第一次框选、刚切过来）在让位和等长出来期间接着藏：先露出来再淡出会闪一下
        if (_toolbar.Visibility != Visibility.Visible && !(yielding || _toolbarYielding || _toolbarPending))
        {
            _toolbar.Visibility = Visibility.Visible;
            Motion.Unfade(_toolbar);
        }

        _toolbar.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _toolbar.DesiredSize;
        // 跨屏时围着落在这块屏上的那一段摆（PLAN-v30 §4，X5：工具栏在相交最大的那块屏）
        var dip = ToDip(VisiblePart(_session.Selection));
        var tray = _session.Mode == ScreenshotMode.Capture ? 6 + 34 : 0;
        var selection = new RectD(dip.X, dip.Y, dip.Width, dip.Height);
        var (x, y, side) = _toolbarOrigin is { } dragged
            ? SelectionChrome.DraggedToolbar(dragged.X, dragged.Y, size.Width, size.Height, selection, _screen.Width / _scale, _screen.Height / _scale)
            : SelectionChrome.Toolbar(
                selection, size.Width, size.Height, tray, _screen.Width / _scale, _screen.Height / _scale,
                alignRight: SettingsService.Current.ScreenshotToolbarAlign != "center");
        if (!yielding)
        {
            // 让位时在原地淡掉，不跟着正拖着的选区跑（mac placeBars：收起时不挪）
            _toolbarSide = side;
            Canvas.SetLeft(_toolbar, x);
            Canvas.SetTop(_toolbar, y);
        }

        if (yielding && !_toolbarYielding)
        {
            _toolbarYielding = true;
            _toolbarPending = false;
            _toolbarTimer?.Stop();
            _toolbar.IsHitTestVisible = false;
            _styleTray.IsHitTestVisible = false;
            Motion.Fade(_toolbar, 0f, BarFadeSeconds);
            Motion.Fade(_styleTray, 0f, BarFadeSeconds);
        }
        else if (!yielding && _toolbarYielding)
        {
            _toolbarYielding = false;
            _toolbarPending = true;
            _toolbarTimer ??= DispatcherQueue.CreateTimer();
            _toolbarTimer.Interval = TimeSpan.FromMilliseconds(40);
            _toolbarTimer.IsRepeating = false;
            _toolbarTimer.Tick -= OnToolbarTimer;
            _toolbarTimer.Tick += OnToolbarTimer;
            _toolbarTimer.Start();
        }

        // 露出来、挪了、大小变了各记一行（「截图不出工具栏」这类反馈要看它摆到了哪、在不在屏里，mac 同）；让位时、拖着挪时不逐个记
        var spot = _toolbarOrigin is null ? (x, y, size.Width, size.Height) : (-1d, -1d, size.Width, size.Height);
        if (!_toolbarYielding && !_toolbarPending && _loggedToolbar != spot)
        {
            _loggedToolbar = spot;
            var (screenWidth, screenHeight) = (_screen.Width / _scale, _screen.Height / _scale);
            var off = x < 0 || y < 0 || x + size.Width > screenWidth || y + size.Height > screenHeight;
            Log.Info($"screenshot.toolbar place={(_toolbarOrigin is null ? side.ToString() : "Dragged")} at={x:F0},{y:F0} " +
                     $"{size.Width:F0}x{size.Height:F0} screen={screenWidth:F0}x{screenHeight:F0} off-screen={off}");
        }

        UpdateSizeCapsule();
    }

    /// <summary>贴着选区的几条栏长出来的弹簧（mac PopView：pop，回弹收到 0.18）。</summary>
    private static readonly SpringSpec BarPop = new(0.32, 0.18);

    /// <summary>mac 每次露出来都晚这么久；松手那一次已经由 OnToolbarTimer 等过了。</summary>
    private const int BarDelayMs = 40;

    /// <summary>工具栏、样式托盘收起时淡出多久（mac EditorToolbar 的 removal 0.10），影子跟着（BarShade）。</summary>
    private const double BarFadeSeconds = 0.10;

    /// <summary>样式托盘从哪儿长出来（UpdateStyleTray 定）：横着是当前工具按钮的中线（占托盘宽的比例），竖着是靠工具栏的那条边。</summary>
    private (double X, bool Below) _trayRoot;

    /// <summary>
    /// 工具栏、录制条从靠选区那条边长出来（mac PopView.grow）：0.94 倍、另偏 8——在选区下方往下落，在上方 / 旁边 / 选区里往上升。
    /// </summary>
    private void GrowToolbar(int delayMs = 0)
    {
        var dip = ToDip(VisiblePart(_session.Selection));
        var x = SelectionChrome.ToolbarAnchor(
            Canvas.GetLeft(_toolbar), _toolbar.DesiredSize.Width, new RectD(dip.X, dip.Y, dip.Width, dip.Height), _toolbarSide,
            alignRight: _toolbarOrigin is null && SettingsService.Current.ScreenshotToolbarAlign != "center");
        GrowFrom(_toolbar, 0.94f, x, below: _toolbarSide == ToolbarSide.Below, away: 8, delayMs);
        _toolbarShade.Grow(x, _toolbarSide == ToolbarSide.Below, delayMs);
        _canvas.Invalidate();
    }

    /// <summary>样式托盘从工具按钮那儿长出来（mac StyleBar.setShown）：0.9 倍、另偏 6。没露着时不动。</summary>
    private void GrowTray(int delayMs = 0)
    {
        if (_styleTray.Visibility == Visibility.Visible)
        {
            GrowFrom(_styleTray, 0.9f, _trayRoot.X, _trayRoot.Below, away: 6, delayMs);
            _trayShade.Grow(_trayRoot.X, _trayRoot.Below, delayMs);
            _canvas.Invalidate();
        }
    }

    /// <summary>从顶边（below：挂在靠着的东西下面）或底边长出来，起点往那条边外面再偏 away。</summary>
    internal static void GrowFrom(FrameworkElement bar, float scale, double x, bool below, float away, int delayMs)
        => Motion.Grow(bar, scale, anchorX: x, anchorY: below ? 0 : 1, rise: below ? -away : away, delayMs: delayMs, spring: BarPop);

    /// <summary>松手 40 ms 后：工具栏从靠选区那条边、样式托盘从工具按钮那儿长出来。</summary>
    private void OnToolbarTimer(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        _toolbarPending = false;
        if (_toolbarYielding)
        {
            return;
        }

        PositionToolbar();
        UpdateToolbarChrome();
        if (_toolbar.Visibility != Visibility.Visible)
        {
            return;
        }

        // 单击选中、栏正好长在鼠标底下：双击间隔里先不接点，第二下归遮罩（过了由 PollCursor 放开）
        var open = !(AwaitsSecondClick && OverBars(_pressed));
        _toolbar.IsHitTestVisible = open;
        _styleTray.IsHitTestVisible = open;
        GrowToolbar();
        GrowTray();
        // 影子在画布上
        _canvas.Invalidate();
    }

    /// <summary>
    /// 当前工具的底块（U3，mac moveHighlight）：在工具间 glide 滑过去；从无到有在那个工具上从 0.6 弹出来，收起时缩回 0.6、淡出。
    /// 工具按钮宽 _barButton、间距 2。
    /// </summary>
    private void UpdateToolChip()
    {
        if (_toolChip is null || _chipTool == _tool)
        {
            return;
        }

        var previous = _chipTool;
        _chipTool = _tool;
        if (_tool is not { } tool)
        {
            ShrinkChip(_toolChip);
            return;
        }

        var x = Array.IndexOf(AnnotationKinds.All, tool) * (_barButton + 2);
        if (previous is null)
        {
            _toolChip.Visibility = Visibility.Visible;
            Motion.SlideTo(_toolChip, x, 0, MotionCurve.Instant);
            Motion.Grow(_toolChip, 0.6f);
        }
        else
        {
            Motion.SlideTo(_toolChip, x, 0);
        }
    }

    /// <summary>底块收起：0.12 秒缓入，从眼下的样子缩到 0.6 倍、淡掉；系统关了动画效果时同样 0.12 秒、只淡（mac moveHighlight）。</summary>
    internal static void ShrinkChip(FrameworkElement chip)
    {
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(chip);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), Vector2.One);
        var small = new Vector3(0.6f, 0.6f, 1);
        visual.CenterPoint = new Vector3((float)chip.ActualWidth / 2, (float)chip.ActualHeight / 2, 0);
        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1, 0, ease);
        fade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
        visual.StartAnimation("Opacity", fade);
        if (Motion.Reduced)
        {
            visual.StopAnimation("Scale");
            visual.Scale = small;
            return;
        }

        var shrink = compositor.CreateVector3KeyFrameAnimation();
        shrink.InsertKeyFrame(1, small, ease);
        shrink.Duration = fade.Duration;
        visual.StartAnimation("Scale", shrink);
    }

    /// <summary>
    /// 粉色实心圆钮（拷贝、开始录制，mac 28 pt Shot.accent、showsHover = false）：按钮本身就是 28 的圆，悬停、按下不叠系统的底
    /// （块 4 复查 A27：原来 32 的按钮里一个 28 的圆，悬停时外面多一圈系统的灰底）。离左边的 ✕ 4 由调用方给 Margin。
    /// </summary>
    internal static Button AccentCircleButton(UIElement mark, string tooltip, string name)
    {
        var circle = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Accent),
            Child = mark,
        };
        var button = new Button
        {
            Content = circle,
            Width = 28,
            Height = 28,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            AllowFocusOnInteraction = false,
        };
        var clear = new SolidColorBrush(Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = clear;
        button.Resources["ButtonBackgroundPressed"] = clear;
        button.Resources["ButtonBorderBrushPointerOver"] = clear;
        button.Resources["ButtonBorderBrushPressed"] = clear;
        ToolTipService.SetToolTip(button, tooltip);
        AutomationProperties.SetName(button, name);
        return button;
    }

    /// <summary>
    /// 会话切成录屏之后（ScreenshotSession.SwitchToRecording，mac becomeRecorder）：收下打着的字、收起尺寸输入和工具，
    /// 工具栏换成录制条（选区、尺寸胶囊、比例照旧），从选区那条边长出来。
    /// </summary>
    internal void BecomeRecorder()
    {
        // 吸管正取着色：录制条上没有它，不收的话下一下点击还是取色
        CancelPicking();
        StopPickingText();
        CommitText();
        EndSizeEditing(commit: false);
        ForgetTranslation();
        _tool = null;
        _chipTool = null;
        _document.SelectedId = null;
        _root.Children.Remove(_toolbar);
        _toolButtons.Clear();
        _singleScreenButtons.Clear();
        _spanTips.Clear();
        _spanChrome = false;
        StopRebind();
        DismissMenu();
        _shotButtons.Clear();
        _undoButton = null;
        _redoButton = null;
        _recognizeButton = null;
        _translateButton = null;
        _pasteButton = null;
        _pastePair = null;
        _modes = null;
        _paintedPicking = null;
        _toolChip = null;
        _toolPainted = false;
        _styleTray.Visibility = Visibility.Collapsed;
        _toolbar = BuildToolbar();
        Motion.FadeOnCollapse(_toolbar, BarFadeSeconds);
        _root.Children.Add(_toolbar);
        PositionToolbar();
        UpdateToolbarChrome();
        if (_toolbar.Visibility == Visibility.Visible)
        {
            GrowToolbar(BarDelayMs);
            Announce(T("已切到录屏，Enter 开始录制"));
        }

        _canvas.Invalidate();
    }

    /// <summary>R 键 / 工具栏「录屏」：切不了时提示音 + 顶部提示 + 播报原因。</summary>
    private void SwitchToRecording()
    {
        Refuse(_session.SwitchToRecording());
    }

    /// <summary>D 键：选中上次截的区域（PLAN-v9 S5）。</summary>
    private void SelectLastRegion()
    {
        switch (_session.SelectLastRegion())
        {
            case null:
                Beep();
                break;
            case false:
                RefuseWipe(T("有标注时不跳到别的屏"));
                break;
            default:
                Invalidate();
                Announce(T("已选中上次的区域"));
                break;
        }
    }

    /// <summary>这扇遮罩拿键盘（提示、放大镜跟过来）：鼠标挪到这块屏、上次区域落在这块屏。走 ScreenshotSession.GiveKeyboard。</summary>
    internal void TakeKeyboard()
    {
        _key = true;
        Activate();
        DispatcherQueue.TryEnqueue(() => _canvas.Focus(FocusState.Programmatic));
        _canvas.Invalidate();
    }

    /// <summary>键盘换到了别的屏：这块屏不再画悬停框、放大镜、十字准线。</summary>
    internal void DropKeyboard()
    {
        if (_key)
        {
            _key = false;
            _hover = null;
            UpdateSizeCapsule();
            _canvas.Invalidate();
        }
    }

    internal bool IsDragging => _drag != DragKind.None;

    internal bool IsFraming => _drag == DragKind.Draw;

    /// <summary>光标在不在这块屏上（是这块屏里的物理像素，在别的屏上时是负数或超出宽高）。</summary>
    private bool CursorOnScreen => OnScreen(_cursor);

    private bool OnScreen(PointD cursor) => cursor.X >= 0 && cursor.Y >= 0 && cursor.X < _screen.Width && cursor.Y < _screen.Height;

    /// <summary>Ctrl + 方向键把那条边往外推、Alt + 方向键往里收（1 个冻结帧像素、Shift 10 个，短边不小于 8 DIP；mac ⌘ / ⌥ + 方向键）。</summary>
    private void PushEdge(Windows.System.VirtualKey key, bool outward)
    {
        if (_drag != DragKind.None || _session.SelectionScreen != _screen || !_session.HasSelection)
        {
            return;
        }

        var edge = key switch
        {
            Windows.System.VirtualKey.Left => SelectionHandle.Left,
            Windows.System.VirtualKey.Right => SelectionHandle.Right,
            Windows.System.VirtualKey.Up => SelectionHandle.Top,
            _ => SelectionHandle.Bottom,
        };
        double step = IsDown(Windows.System.VirtualKey.Shift) ? 10 : 1;
        _session.SetSelection(_screen, SelectionChrome.Pushed(
            _session.Selection, edge, outward ? step : -step, DragBounds(), RegionMath.MinimumSide * _scale));
    }

    /// <summary>十字准线：按着 Ctrl，放大镜该在的时候（mac updateCrosshair；设置里关了放大镜也有）；已经点选了几扇窗口时不画。</summary>
    private bool ShowsCrosshair => IsDown(Windows.System.VirtualKey.Control) && MagnifierMoment(_cursor) && _group.Count == 0;

    /// <summary>横竖两条贯穿整屏的线，对齐到整 DIP：白线压在光标那一点上，旁边一条深色的（白底上也看得见）。</summary>
    private void DrawCrosshair(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, float width, float height)
    {
        var x = (float)Math.Floor(_cursor.X / _scale);
        var y = (float)Math.Floor(_cursor.Y / _scale);
        // mac 白 0.6 + 黑 0.25（PLAN-v42）
        var light = Theme.Argb(153, 255, 255, 255);
        var dark = Theme.Argb(64, 0, 0, 0);
        ds.DrawLine(x + 1.5f, 0, x + 1.5f, height, dark, 1);
        ds.DrawLine(0, y + 1.5f, width, y + 1.5f, dark, 1);
        ds.DrawLine(x + 0.5f, 0, x + 0.5f, height, light, 1);
        ds.DrawLine(0, y + 0.5f, width, y + 0.5f, light, 1);
    }

    /// <summary>
    /// 工具栏最左头的把手（PLAN-v29 S2，mac BarGrip）：10 × 32 里两列三行 2 × 2 的小圆点（white 0.40，圆心隔 4），光标同栏上别的空白处
    /// （张开的手，DragSurface）；本身不接点按，按下冒到工具栏上拖。读屏不读（拖不是读屏能做的事）。
    /// </summary>
    private Grid BarGrip()
    {
        var grip = new Grid
        {
            Width = 10,
            Height = 32,
            Background = new SolidColorBrush(Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
        };
        for (var dot = 0; dot < 6; dot++)
        {
            grip.Children.Add(new Border
            {
                Width = 2,
                Height = 2,
                CornerRadius = new CornerRadius(1),
                Background = new SolidColorBrush(Theme.Shot.HudTertiaryLabel),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(2 + dot % 2 * 4, 11 + dot / 2 * 4, 0, 0),
            });
        }


        var key = ShotKeys.Current("hideBars", SettingsService.Current.ScreenshotKeys)?.Display;
        ToolTipService.SetToolTip(grip, key is null ? T("拖动挪开，双击回到原位") : T("拖动挪开，双击回到原位（{0} 隐藏）", key));
        AutomationProperties.SetAccessibilityView(grip, AccessibilityView.Raw);
        return grip;
    }

    /// <summary>
    /// H（PLAN-v29 S2，mac toggleBars）：藏起 / 叫回工具栏、样式托盘和尺寸胶囊，选区的框和手柄留着；藏的那一下顶上说一句怎么叫回来
    /// （键清除了就不说键）。几块屏共用（会话上记），再按一次从选区那条边长出来。
    /// </summary>
    private void ToggleBars()
    {
        EndSizeEditing(commit: true);
        DismissMenu();
        _session.BarsHidden = !_session.BarsHidden;
        Log.Info($"screenshot.bars hidden={_session.BarsHidden}");
        _session.InvalidateAll();
        if (!_session.BarsHidden)
        {
            if (_toolbar.Visibility == Visibility.Visible)
            {
                _toolbar.IsHitTestVisible = true;
                _styleTray.IsHitTestVisible = true;
                GrowToolbar(BarDelayMs);
                GrowTray(BarDelayMs);
            }

            Announce(T("工具栏已显示"));
            return;
        }

        var key = ShotKeys.Current("hideBars", SettingsService.Current.ScreenshotKeys)?.Display;
        var back = key is null ? T("工具栏已隐藏") : T("按 {0} 显示工具栏", key);
        Flash(back, 1500);
        Announce(back);
    }

    /// <summary>
    /// --ui-snapshots（第 5e 批）。step 0：清掉标注、选矩形工具（底块停在它上面）、比例锁 16:9、点开宽度输入；
    /// step 1：收起输入、切到录屏（录屏功能默认关着也切，看录制条）。只在合成的冻结帧上用。
    /// </summary>
    internal void ShowProbeChrome(int step)
    {
        if (step == 0)
        {
            CommitText();
            _document.Reset();
            SelectTool(AnnotationKind.Rectangle);
            _session.LockedRatio = 16.0 / 9;
            _session.SetSelection(
                _screen, RegionMath.ApplyingRatio(16.0 / 9, _session.Selection, new RectD(0, 0, _screen.Width, _screen.Height)));
            BeginSizeEditing(height: false);
            return;
        }

        EndSizeEditing(commit: false);
        SelectTool(null);
        _session.LockedRatio = null;
        _session.SwitchToRecording(force: true);
    }

    /// <summary>读屏播报（U10）：换工具、切到录屏、比例、尺寸。</summary>
    private void Announce(string text) => Announce(_root, text);

    /// <summary>从 element 播报一句（长图标注窗口也用）。</summary>
    internal static void Announce(FrameworkElement element, string text)
    {
        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(element) ??
                       FrameworkElementAutomationPeer.CreatePeerForElement(element);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-screenshot");
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.announce-failed {ex.GetType().Name}");
        }
    }
}
