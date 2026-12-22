// 截图遮罩里贴着选区的控件（PLAN-v9-annotate §7、PLAN-v9 S4 / S5，第 5e 批；主体在 SelectionOverlayWindow.cs）：
// - 尺寸胶囊（U7，mac SizeField）：像素宽高，调整选区时点数字就地变成两个输入框（Tab 切、Enter 生效、Esc 放弃、点别处提交），
//   右边「自由 ▾」比例菜单（自由 / 1:1 / 4:3 / 3:2 / 16:9 / 9:16），选了立刻套用并锁住；
// - 工具栏放哪（U5）、松手 40 ms 后长出来 / 拖动选区时淡出让位（U4）；当前工具的底块在工具间滑动（U3）；
// - 读屏播报（U10）、切到录屏（S5）。
// - 工具栏拖开、按 H 藏起（PLAN-v29 S2，mac c507bb96 issue #65）：最左头一个把手，把手、按钮之间、两头按住拖（拖开 3 DIP 才算），
//   拖到的位置只管这个选区（选区没了、选区外拖开重新框、D 选上次区域时作废），双击回到贴着选区；H 藏起工具栏、样式托盘和调整阶段的
//   尺寸胶囊（框选、悬停时照常），快捷键照常，再按一次从选区那条边长回来。录屏的录制条不能拖、H 不管。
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
    private readonly TextBlock _ratioText = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private bool _sizeEditing;
    private bool _sizeInteractive;

    /// <summary>工具栏在选区哪一侧（样式托盘跟着翻）、是不是正在让位（拖动 / 缩放 / 平移选区时淡出）。</summary>
    private ToolbarSide _toolbarSide;
    private bool _toolbarYielding;
    /// <summary>松手后等那 40 ms 的工具栏：藏着的就先别露出来（不然整亮一下再淡入）。</summary>
    private bool _toolbarPending;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _toolbarTimer;

    /// <summary>拖开的工具栏左上角（DIP，PLAN-v29 S2）：这个选区里一直按它摆（SelectionChrome.DraggedToolbar 夹在屏内）；null = 贴着选区。</summary>
    private PointD? _toolbarOrigin;

    /// <summary>按在工具栏空白处时：按下的点、栏当时的左上角；拖开了没有；上一下没拖开的单击是什么时候按的（认双击）。</summary>
    private (Windows.Foundation.Point Start, PointD Origin)? _barPress;
    private bool _barDragging;
    private long _barPressedAt;
    private long _barClickedAt;

    /// <summary>藏着工具栏（会话上记的，H 键）：只在截图里算。</summary>
    private bool BarsHidden => _session.BarsHidden && _session.Mode == ScreenshotMode.Capture;

    /// <summary>当前工具的粉色底块和它现在停在哪个工具上（null = 收着）。</summary>
    private Border? _toolChip;
    private AnnotationKind? _chipTool;

    /// <summary>拖动框选途中按着空格：整块平移（按下鼠标前就按着的不算）；上一次拖到哪（平移按增量走）。</summary>
    private bool _spaceDown;
    private PointD _lastDrag;

    /// <summary>按着 Ctrl 时的十字准线（PLAN-v9 S4，mac 是 ⌘）。</summary>
    private bool _crosshair;

    private static TextBlock SizeText() => new()
    {
        FontFamily = SizeFont,
        FontSize = 12,
        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        Foreground = new SolidColorBrush(Theme.Shot.HudText),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>尺寸胶囊：HUD 底、圆角 6、高 26；[宽] × [高] | 比例 ▾。</summary>
    private Border BuildSizeCapsule()
    {
        _widthLabel = SizeLabel(_widthText, T("宽度（像素），点一下输入"), height: false);
        _heightLabel = SizeLabel(_heightText, T("高度（像素），点一下输入"), height: true);
        _widthBox = SizeBox(T("宽度（像素）"));
        _heightBox = SizeBox(T("高度（像素）"));
        var widthCell = new Grid { VerticalAlignment = VerticalAlignment.Center };
        widthCell.Children.Add(_widthLabel);
        widthCell.Children.Add(_widthBox);
        var heightCell = new Grid { VerticalAlignment = VerticalAlignment.Center };
        heightCell.Children.Add(_heightLabel);
        heightCell.Children.Add(_heightBox);
        var times = new TextBlock
        {
            Text = "×",
            FontFamily = SizeFont,
            FontSize = 12,
            Foreground = new SolidColorBrush(Theme.Argb(153, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 2, 0),
        };
        AutomationProperties.SetAccessibilityView(times, AccessibilityView.Raw);

        _ratioText.Foreground = new SolidColorBrush(Theme.Shot.HudText);
        var ratioContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
        ratioContent.Children.Add(_ratioText);
        ratioContent.Children.Add(new FontIcon
        {
            Glyph = Glyphs.ChevronDown,
            FontSize = 8,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextMuted),
            VerticalAlignment = VerticalAlignment.Center,
        });
        _ratioButton = new Button
        {
            Content = ratioContent,
            Height = 20,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(6, 0, 6, 0),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
            AllowFocusOnInteraction = false,
        };
        AutomationProperties.SetName(_ratioButton, T("选区比例"));
        ToolTipService.SetToolTip(_ratioButton, T("锁住选区比例"));
        _ratioButton.Click += (_, _) => ShowRatioMenu();

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(widthCell);
        row.Children.Add(times);
        row.Children.Add(heightCell);
        row.Children.Add(_ratioButton);
        var capsule = new Border
        {
            Height = 26,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4, 0, 3, 0),
            Background = new SolidColorBrush(Theme.Shot.LabelBackground),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            Child = row,
            Visibility = Visibility.Collapsed,
        };
        Canvas.SetZIndex(capsule, 10);
        return capsule;
    }

    private Button SizeLabel(TextBlock text, string name, bool height)
    {
        var button = new Button
        {
            Content = text,
            Height = 20,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(3, 0, 3, 0),
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            AllowFocusOnInteraction = false,
        };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => BeginSizeEditing(height);
        return button;
    }

    /// <summary>就地输入的框：等宽 12、白 0.10 底，有焦点时 1 DIP 粉 0.75 的边（mac 焦点环）。</summary>
    private TextBox SizeBox(string name)
    {
        var box = new TextBox
        {
            Width = 54,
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
        };
        var fill = new SolidColorBrush(Theme.Argb(26, 255, 255, 255));
        var white = new SolidColorBrush(Theme.Shot.HudText);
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

    /// <summary>比例菜单：选了立刻套用（宽不变、高按比例，顶边和水平中心不动）并锁住，之后框选、拖手柄都按它；「自由」解锁。</summary>
    private void ShowRatioMenu()
    {
        EndSizeEditing(commit: true);
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.Bottom };
        foreach (var (title, value) in SelectionChrome.Ratios)
        {
            var item = new ToggleMenuFlyoutItem { Text = T(title), IsChecked = _session.LockedRatio == value };
            var ratio = value;
            item.Click += (_, _) =>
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

                Announce(ratio is null ? T("比例自由") : T("比例锁定 {0}", title));
            };
            menu.Items.Add(item);
        }

        menu.ShowAt(_ratioButton);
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

        // 藏着工具栏（H）：调整阶段的尺寸胶囊也藏，框选 / 拖边 / 平移时、悬停窗口时照常（PLAN-v29 S2）
        if (BarsHidden && hovered is null && !_sizeEditing && _drag is not (DragKind.Draw or DragKind.Resize or DragKind.Move))
        {
            _sizeCapsule.Visibility = Visibility.Collapsed;
            return;
        }

        var selection = hovered ?? _session.Selection;
        _widthText.Text = Math.Round(selection.Width).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _heightText.Text = Math.Round(selection.Height).ToString(System.Globalization.CultureInfo.InvariantCulture);
        _ratioText.Text = SelectionChrome.RatioTitle(_session.LockedRatio);
        var locked = _session.LockedRatio is not null;
        _ratioButton.Background = new SolidColorBrush(locked ? Accent : Colors.Transparent);
        _ratioButton.Visibility = hovered is not null || _session.Mode is ScreenshotMode.Ocr or ScreenshotMode.Translate
            ? Visibility.Collapsed
            : Visibility.Visible;
        _sizeCapsule.Visibility = Visibility.Visible;
        _sizeCapsule.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _sizeCapsule.DesiredSize;
        var screenWidth = _screen.Width / _scale;
        var screenHeight = _screen.Height / _scale;
        var avoid = new List<RectD>();
        if (_key)
        {
            var hintWidth = Math.Min(screenWidth - 32, 640);
            avoid.Add(new RectD((screenWidth - hintWidth) / 2, 10, hintWidth, 34));
        }

        if (_toolbar.Visibility == Visibility.Visible)
        {
            avoid.Add(new RectD(Canvas.GetLeft(_toolbar), Canvas.GetTop(_toolbar), _toolbar.DesiredSize.Width, _toolbar.DesiredSize.Height));
        }

        // 译文卡片（PLAN-v18 S9）挂在选区外，常和尺寸胶囊在同一边：胶囊让开
        if (_card is not null)
        {
            avoid.Add(_cardFrame);
        }

        // 数字写整个选区的物理像素（X5），位置围着落在这块屏上的那一段（PLAN-v30 §4）
        var dip = ToDip(hovered is null ? VisiblePart(selection) : selection);
        var (x, y, interactive) = SelectionChrome.SizeCapsule(
            new RectD(dip.X, dip.Y, dip.Width, dip.Height), size.Width, size.Height, screenWidth, screenHeight, avoid);
        Canvas.SetLeft(_sizeCapsule, x);
        Canvas.SetTop(_sizeCapsule, y);
        // 框选、拖边时只读、不接点（不挡拖动）；放不下只能压在选区里时也只读
        _sizeInteractive = interactive && _drag == DragKind.None && hovered is null;
        _sizeCapsule.IsHitTestVisible = _sizeInteractive || _sizeEditing;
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
        if (_session.Mode is not (ScreenshotMode.Capture or ScreenshotMode.Record) || _session.SelectionScreen != _screen ||
            !_session.HasSelection)
        {
            _toolbar.Visibility = Visibility.Collapsed;
            _toolbarYielding = false;
            _toolbarPending = false;
            // 选区没了（右键清掉、换到别的屏）：拖开的位置作废
            _toolbarOrigin = null;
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

        var yielding = _drag is DragKind.Draw or DragKind.Resize or DragKind.Move;
        // 本来藏着的（第一次框选、刚切过来）在让位和等长出来期间接着藏：先露出来再淡出会闪一下
        if (_toolbar.Visibility == Visibility.Visible || !(yielding || _toolbarYielding || _toolbarPending))
        {
            _toolbar.Visibility = Visibility.Visible;
        }

        _toolbar.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _toolbar.DesiredSize;
        // 跨屏时围着落在这块屏上的那一段摆（PLAN-v30 §4，X5：工具栏在相交最大的那块屏）
        var dip = ToDip(VisiblePart(_session.Selection));
        var tray = _session.Mode == ScreenshotMode.Capture ? 6 + 34 : 0;
        var selection = new RectD(dip.X, dip.Y, dip.Width, dip.Height);
        var (x, y, side) = _toolbarOrigin is { } dragged && _session.Mode == ScreenshotMode.Capture
            ? SelectionChrome.DraggedToolbar(dragged.X, dragged.Y, size.Width, size.Height, selection, _screen.Width / _scale, _screen.Height / _scale)
            : SelectionChrome.Toolbar(
                selection, size.Width, size.Height, tray, _screen.Width / _scale, _screen.Height / _scale,
                alignRight: SettingsService.Current.ScreenshotToolbarAlign != "center");
        _toolbarSide = side;
        Canvas.SetLeft(_toolbar, x);
        Canvas.SetTop(_toolbar, y);

        if (yielding && !_toolbarYielding)
        {
            _toolbarYielding = true;
            _toolbarPending = false;
            _toolbarTimer?.Stop();
            _toolbar.IsHitTestVisible = false;
            _styleTray.IsHitTestVisible = false;
            Motion.Fade(_toolbar, 0f, 0.10);
            Motion.Fade(_styleTray, 0f, 0.10);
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

        UpdateSizeCapsule();
    }

    /// <summary>贴着选区的几条栏长出来的弹簧（mac PopView：pop，回弹收到 0.18）。</summary>
    private static readonly SpringSpec BarPop = new(0.32, 0.18);

    /// <summary>mac 每次露出来都晚这么久；松手那一次已经由 OnToolbarTimer 等过了。</summary>
    private const int BarDelayMs = 40;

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
    }

    /// <summary>样式托盘从工具按钮那儿长出来（mac StyleBar.setShown）：0.9 倍、另偏 6。没露着时不动。</summary>
    private void GrowTray(int delayMs = 0)
    {
        if (_styleTray.Visibility == Visibility.Visible)
        {
            GrowFrom(_styleTray, 0.9f, _trayRoot.X, _trayRoot.Below, away: 6, delayMs);
        }
    }

    /// <summary>从顶边（below：挂在靠着的东西下面）或底边长出来，起点往那条边外面再偏 away。</summary>
    private static void GrowFrom(FrameworkElement bar, float scale, double x, bool below, float away, int delayMs)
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

        _toolbar.IsHitTestVisible = true;
        _styleTray.IsHitTestVisible = true;
        GrowToolbar();
        GrowTray();
    }

    /// <summary>
    /// 当前工具的底块（U3，mac moveHighlight）：在工具间 glide 滑过去；从无到有在那个工具上从 0.6 弹出来，收起时缩回 0.6、淡出。
    /// 工具按钮 32 宽、间距 2。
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
            Motion.ShrinkOut(_toolChip, 0.6f, () => { }, 0.5, Motion.KeyCap);
            return;
        }

        var x = Array.IndexOf(AnnotationKinds.All, tool) * 34.0;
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
        CommitText();
        EndSizeEditing(commit: false);
        CloseTranslationCard();
        _tool = null;
        _chipTool = null;
        _document.SelectedId = null;
        _root.Children.Remove(_toolbar);
        _toolButtons.Clear();
        _singleScreenButtons.Clear();
        _spanTips.Clear();
        _spanChrome = false;
        EndRebind();
        _shotButtons.Clear();
        _undoButton = null;
        _redoButton = null;
        _toolChip = null;
        _trayKind = null;
        _toolPainted = false;
        _styleTray.Visibility = Visibility.Collapsed;
        _toolbar = BuildToolbar();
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
        if (_session.SwitchToRecording() is { } reason)
        {
            RefuseWipe(reason);
            Announce(reason);
        }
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
                // 选上次区域：拖开的工具栏回到贴着选区（PLAN-v29 S2）
                _toolbarOrigin = null;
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

    /// <summary>键盘换到了别的屏：这块屏不再画提示、放大镜、十字准线。</summary>
    internal void DropKeyboard()
    {
        if (_key)
        {
            _key = false;
            _canvas.Invalidate();
        }
    }

    internal bool IsDragging => _drag != DragKind.None;

    /// <summary>光标在不在这块屏上（_cursor 是这块屏里的物理像素，在别的屏上时是负数或超出宽高）。</summary>
    private bool CursorOnScreen => _cursor.X >= 0 && _cursor.Y >= 0 && _cursor.X < _screen.Width && _cursor.Y < _screen.Height;

    /// <summary>光标在 cursor 时这块屏画不画跟着光标的东西（放大镜、十字准线：拿着键盘、光标在这块屏上或正拖着，同 OnDraw）。</summary>
    private bool DrawsCursorAt(PointD cursor)
        => _key && (_drag != DragKind.None || (cursor.X >= 0 && cursor.Y >= 0 && cursor.X < _screen.Width && cursor.Y < _screen.Height));

    /// <summary>Ctrl + 方向键把那条边往外推、Alt + 方向键往里收（Shift 10 DIP，短边不小于 8 DIP；mac ⌘ / ⌥ + 方向键）。</summary>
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
        var step = (IsDown(Windows.System.VirtualKey.Shift) ? 10 : 1) * _scale;
        _session.SetSelection(_screen, SelectionChrome.Pushed(
            _session.Selection, edge, outward ? step : -step, DragBounds(), RegionMath.MinimumSide * _scale));
    }

    /// <summary>十字准线：按着 Ctrl、在拿键盘的这块屏上，待选 / 框选 / 拖边时（跟放大镜同时出现，mac updateCrosshair）。</summary>
    private bool ShowsCrosshair
        => _key && IsDown(Windows.System.VirtualKey.Control) &&
           (!_session.HasSelection || _drag is DragKind.Draw or DragKind.Resize or DragKind.Pending);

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
    /// 工具栏最左头的把手（PLAN-v29 S2，mac BarGrip）：竖排小圆点，光标四向箭头；本身不接点按，按下冒到工具栏上拖。读屏不读（拖不是读屏能做的事）。
    /// </summary>
    private CursorHost BarGrip()
    {
        var grip = new CursorHost
        {
            Width = 12,
            Height = 32,
            Background = new SolidColorBrush(Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
        };
        grip.Children.Add(new FontIcon
        {
            Glyph = Glyphs.Gripper,
            FontSize = 12,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextMuted),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        grip.SetCursor(Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.SizeAll));
        var key = ShotKeys.Current("hideBars", SettingsService.Current.ScreenshotKeys)?.Display;
        ToolTipService.SetToolTip(grip, key is null ? T("拖动挪开，双击回到原位") : T("拖动挪开，双击回到原位（{0} 隐藏）", key));
        AutomationProperties.SetAccessibilityView(grip, AccessibilityView.Raw);
        return grip;
    }

    /// <summary>按在工具栏空白处（把手、按钮之间、两头）：记下来，拖开 3 DIP 才算拖（PLAN-v29 S2）。</summary>
    private void OnBarPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_root);
        if (!point.Properties.IsLeftButtonPressed || _drag != DragKind.None)
        {
            return;
        }

        _barPress = (point.Position, new PointD(Canvas.GetLeft(_toolbar), Canvas.GetTop(_toolbar)));
        _barDragging = false;
        _barPressedAt = Environment.TickCount64;
        _toolbar.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnBarMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_barPress is not { } press)
        {
            return;
        }

        var point = e.GetCurrentPoint(_root).Position;
        var (dx, dy) = (point.X - press.Start.X, point.Y - press.Start.Y);
        if (!_barDragging && Math.Abs(dx) + Math.Abs(dy) < 3)
        {
            return;
        }

        _barDragging = true;
        _toolbarOrigin = new PointD(press.Origin.X + dx, press.Origin.Y + dy);
        PositionToolbar();
        UpdateStyleTray();
        e.Handled = true;
    }

    /// <summary>松手：拖过的就留在那儿；没拖开的单击和上一下没拖开的单击在系统双击间隔里 = 双击，回到贴着选区。</summary>
    private void OnBarReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_barPress is null)
        {
            return;
        }

        _barPress = null;
        _toolbar.ReleasePointerCaptures();
        e.Handled = true;
        if (_barDragging)
        {
            _barClickedAt = 0;
            Announce(T("已挪开工具栏"));
            return;
        }

        if (_toolbarOrigin is not null && _barPressedAt - _barClickedAt <= GetDoubleClickTime())
        {
            _barClickedAt = 0;
            _toolbarOrigin = null;
            PositionToolbar();
            UpdateStyleTray();
            Announce(T("工具栏回到选区旁"));
            return;
        }

        _barClickedAt = _barPressedAt;
    }

    /// <summary>
    /// H（PLAN-v29 S2，mac toggleBars）：藏起 / 叫回工具栏、样式托盘和尺寸胶囊，选区的框和手柄留着；藏的那一下顶上说一句怎么叫回来
    /// （键清除了就不说键）。几块屏共用（会话上记），再按一次从选区那条边长出来。
    /// </summary>
    private void ToggleBars()
    {
        EndSizeEditing(commit: true);
        _session.BarsHidden = !_session.BarsHidden;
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
        Flash(back, 2000);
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
    private void Announce(string text)
    {
        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(_root) ??
                       FrameworkElementAutomationPeer.CreatePeerForElement(_root);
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
