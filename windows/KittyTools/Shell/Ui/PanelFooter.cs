// 面板底栏（PLAN-v7 §2.2）：高 36、顶上一条 hairline、左右 16、12 号字。
// 左边是状态（启动器前面多一个 16 的种类色块）；有就地提示（BarNotice）时换成提示，过一会儿提示淡掉、状态同时淡回来，
// 出现时发 UIA 通知让读屏软件播报。右边是「动词 + 键帽」和图标按钮：状态一变，面板 ClearActions 后整排重加。
// 面板贴着窗口左右边，XAML 里用负的左右外边距把它撑到整宽（hairline 要通栏）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools.Ui;

public sealed partial class PanelFooter : Grid
{
    /// <summary>就地提示停留多久（mac BarNotice）：普通的 1.6 秒，带动作的（「撤销」）5 秒；ShowNotice 的 seconds 另给。</summary>
    private const double NoticeSeconds = 1.6;
    private const double ActionNoticeSeconds = 5;

    /// <summary>底栏各组之间的间距（mac HStack(spacing: 12)）。</summary>
    private const double BarSpacing = 12;

    private readonly Border _hairline;
    private readonly Border _leading;

    /// <summary>状态字后面的一样东西（启动器有新版本时的「更新到 x」，mac 放在种类名后面）；就地提示出来时让开。</summary>
    private readonly Border _extra = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status;
    private readonly DispatcherQueueTimer _noticeTimer;
    private FrameworkElement? _notice;

    /// <summary>正在淡掉的那条提示：已经不占左半的位置，叠在换回来的状态字上面。</summary>
    private FrameworkElement? _leaving;

    /// <summary>换页时正在淡掉的旧的那一排（Swap）。</summary>
    private Grid? _swapped;

    public PanelFooter()
    {
        Height = 36;
        Padding = new Thickness(16, 0, 16, 0);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // 左边几样的间距：默认 6（便签快速记一条那一排按键提示、剪贴板的状态字）；启动器把它改成 10、色块自己包一个 24 宽的格子
        // （PLAN-v41 复查 B1：mac 只在启动器底栏 `.frame(width: 24)`、种类名间距 10）
        Left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _leading = new Border { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
        _status = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        Left.Children.Add(_leading);
        Left.Children.Add(_status);
        Left.Children.Add(_extra);
        SetColumn(Left, 0);
        Children.Add(Left);

        Right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            // 字和字之间 12（mac HStack(spacing: 12)）：按钮能点的那一块左右各多出去 6，用负外边距收着、不占间距（BarButton）
            Spacing = BarSpacing,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SetColumn(Right, 1);
        Children.Add(Right);

        // Grid 的 Padding 对所有子元素都生效：hairline 用负外边距抵掉，才是通栏的一条。
        _hairline = new Border
        {
            Height = 1,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(-16, 0, -16, 0),
        };
        SetColumnSpan(_hairline, 2);
        Children.Add(_hairline);

        _noticeTimer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _noticeTimer.IsRepeating = false;
        _noticeTimer.Tick += (_, _) => OnNoticeTimer();

        ApplyBrushes();
        // 运行中换外观：浮层每次打开会重设 RequestedTheme，常驻的这几样跟着重取一次颜色；右边的按钮每次刷新都会重建。
        ActualThemeChanged += (_, _) => ApplyBrushes();
    }

    public StackPanel Left { get; }

    /// <summary>剪贴板卡片样式（PLAN-v39）：底栏当顶栏用，高 52、左右 20、不要顶上那条发丝线；false 换回 36 / 16 / 有线。</summary>
    public void SetTopBar(bool top)
    {
        Height = top ? 52 : 36;
        Padding = top ? new Thickness(20, 0, 20, 0) : new Thickness(16, 0, 16, 0);
        _hairline.Margin = top ? new Thickness(-20, 0, -20, 0) : new Thickness(-16, 0, -16, 0);
        _hairline.Visibility = top ? Visibility.Collapsed : Visibility.Visible;
    }

    public StackPanel Right { get; }

    /// <summary>有没有就地提示挂着（挂着时状态字先不显示）。</summary>
    public bool HasNotice => _notice is not null;

    /// <summary>左边的状态字；有就地提示时先记着，提示退了再露出来。空着时整个收起：不占后面那一样前面的间距（启动器没有选中项时）。</summary>
    public string Status
    {
        get => _status.Text;
        set
        {
            _status.Text = value;
            ShowStatus();
        }
    }

    private void ShowStatus()
    {
        _status.Visibility = HasNotice || _status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        // 状态字和后面那一样（「更新到 x」、多选的动词）隔 12（mac HStack(spacing: 12)），前面几样按 Left.Spacing；没有状态字时贴着左边线
        _extra.Margin = _leftGroup.Margin = new Thickness(_status.Text.Length == 0 ? 0 : BarSpacing - Left.Spacing, 0, 0, 0);
    }

    /// <summary>状态字前面的东西（启动器的 16 种类色块）；null 就不占位置。</summary>
    public void SetLeading(UIElement? element)
    {
        _leading.Child = element;
        _leading.Visibility = element is null || HasNotice ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>状态字后面那一样（PLAN-v41，mac 启动器底栏的「更新到 x」）；null 就不占位置。</summary>
    public void SetExtra(UIElement? element)
    {
        _extra.Child = element;
        _extra.Visibility = element is null || HasNotice ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// 底栏左边的就地提示（「✓ 已复制」「已删除 3 条 · 撤销 Ctrl+Z」）：换掉状态字，过一会儿淡出换回。
    /// 新提示直接顶掉旧的；同时发 UIA 通知：spoken 是念的那一句（空的不念），不给就念显示的字。actionKey：动作后面的键帽（BarNotice）。
    /// </summary>
    public void ShowNotice(
        string text, string? actionText = null, Action? action = null, bool success = true, bool warning = false,
        double? seconds = null, string? actionKey = null, string? spoken = null)
    {
        var last = _notice;
        RemoveNotice();
        if (last is not null)
        {
            Leave(last);
        }

        var notice = BarNotice.Create(text, actionText, action, success, warning, actionKey);
        _notice = notice;
        _status.Visibility = Visibility.Collapsed;
        _leading.Visibility = Visibility.Collapsed;
        _extra.Visibility = Visibility.Collapsed;
        Left.Children.Add(notice);
        Motion.Unfade(Left);
        BarNotice.Arrive(notice);
        // 提示顶掉整个左半（mac ClipBarStatus：有 toast 时只画它），左边那一组先藏着
        _leftGroup.Visibility = Visibility.Collapsed;

        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromSeconds(seconds ?? (action is null ? NoticeSeconds : ActionNoticeSeconds));
        _noticeTimer.Start();
        Announce(spoken ?? (string.IsNullOrWhiteSpace(actionText) ? text : $"{text}，{actionText}"));
    }

    /// <summary>状态字换了数字：沿 snap 淡进来（mac 条数的 contentTransition(.opacity) + snap；关了动画效果时当场换）。</summary>
    public void FadeStatus() => Motion.FadeUp(_status, MotionCurve.Snap);

    /// <summary>马上收掉就地提示（撤销了、面板收起时）。</summary>
    public void HideNotice()
    {
        _noticeTimer.Stop();
        RemoveNotice();
        DropLeaving();
        DropSwapped();
    }

    /// <summary>
    /// 对话框开着时（mac ClipBarControls / ClipBarStatus / UpdateBarHint .disabled(dialog != nil)，PLAN-v39）：右边、左边那一组动词、
    /// 状态字后面的「更新到 x」点不动、变淡（0.35）；就地提示（「撤销」）照常能点。
    /// </summary>
    public void SetActionsEnabled(bool enabled)
    {
        foreach (var element in new UIElement[] { Right, _leftGroup, _extra })
        {
            element.IsHitTestVisible = enabled;
            element.Opacity = enabled ? 1 : 0.35;
        }
    }

    /// <summary>
    /// 左边那一组（剪贴板多选的动词、按住修饰键的替代动作和提示字，PLAN-v39 照 mac ClipBarStatus）：自己一排、字和字之间 12（同 mac，不看 Left 的间距）；
    /// 第一次用时接在状态字后面，有就地提示时整组藏起来（mac 提示顶掉整个左半）。
    /// </summary>
    private readonly StackPanel _leftGroup = new() { Orientation = Orientation.Horizontal, Spacing = BarSpacing, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>往左边那一组放一样只提示、不能点的东西（「·」「Ctrl+1–9」键帽「直接粘贴」）；ClearActions 一起清。</summary>
    public void AddLeft(UIElement element)
    {
        AttachLeftGroup();
        _leftGroup.Children.Add(element);
    }

    private void AttachLeftGroup()
    {
        if (!Left.Children.Contains(_leftGroup))
        {
            Left.Children.Add(_leftGroup);
            _leftGroup.Visibility = HasNotice ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public void ClearActions()
    {
        Right.Children.Clear();
        _leftGroup.Children.Clear();
    }

    /// <summary>
    /// 换页（mac 启动器 pagePhase 的 settle 交叉淡变）：眼下这一排搬到叠在上面的一份里淡掉，rebuild 摆的新一排同时淡进来。
    /// 同一页里换选中不走这里、当场换。挂着就地提示时左半不动（提示顶掉整个左半）；_leftGroup（剪贴板多选的动词）不搬，只有启动器用它。
    /// </summary>
    public void Swap(Action rebuild)
    {
        DropSwapped();
        var ghost = new Grid { IsHitTestVisible = false };
        SetColumnSpan(ghost, 2);
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Right.Spacing,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var button in Right.Children.ToList())
        {
            Right.Children.Remove(button);
            right.Children.Add(button);
        }

        ghost.Children.Add(right);
        var swapsLeft = !HasNotice;
        if (swapsLeft)
        {
            var left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = Left.Spacing,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            MoveChild(_leading, left);
            if (_status.Text.Length > 0)
            {
                left.Children.Add(new TextBlock
                {
                    Text = _status.Text,
                    FontSize = _status.FontSize,
                    Foreground = _status.Foreground,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            MoveChild(_extra, left);
            ghost.Children.Add(left);
        }

        _swapped = ghost;
        Children.Add(ghost);
        rebuild();
        Motion.Crossfade(Right, show: true, fromZero: true, animate: true);
        if (swapsLeft)
        {
            Motion.Crossfade(Left, show: true, fromZero: true, animate: true);
        }

        Motion.Crossfade(ghost, show: false, fromZero: false, animate: true, () =>
        {
            if (ReferenceEquals(_swapped, ghost))
            {
                DropSwapped();
            }
        });

        static void MoveChild(Border from, StackPanel to)
        {
            if (from.Child is { } child)
            {
                from.Child = null;
                to.Children.Add(new Border { Margin = from.Margin, Child = child });
            }
        }
    }

    private void DropSwapped()
    {
        if (_swapped is { } swapped)
        {
            _swapped = null;
            Children.Remove(swapped);
        }
    }

    /// <summary>
    /// 「动词 + 键帽」（mac ClipBar.hint）：动词是普通的主文字色（mac .primary，不加粗、不上色），primary 的键帽是强调色实心（粘贴 ↩）；
    /// 指上去、按下去有底，能点的是整条 36 高、左右各多 6 的一块（BarButton，PLAN-v76）；
    /// danger 的字用危险色（多选的「删除」），primary 又 danger 时键帽也换成危险色实心（启动器上膛的「确认… ↩」）。
    /// left：放在左边状态字后面（mac 多选动词在左半）；leadingKey：键帽在前（按住修饰键时的替代动作「Shift+Enter 粘贴为纯文本」）。
    /// </summary>
    public Button AddVerb(string verb, string? key, bool primary, Action action, bool danger = false, bool left = false, bool leadingKey = false)
    {
        var button = Verb(verb, key, primary, action, danger, leadingKey);
        if (left)
        {
            AttachLeftGroup();
            _leftGroup.Children.Add(button);
        }
        else
        {
            Right.Children.Add(button);
        }

        return button;
    }

    /// <summary>同 AddVerb，但不放进右边（启动器多选时左边「已选 N 个」后面的「取消 Esc」，mac resultBar）。</summary>
    public static Button Verb(string verb, string? key, bool primary, Action action, bool danger = false, bool leadingKey = false)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 动词 12 regular、主色字（主动作只靠强调色键帽认），危险的用危险色（PLAN-v41 样式对齐，mac PanelFooter 的动词按钮）
        content.Children.Add(new TextBlock
        {
            Text = verb,
            FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
            Foreground = danger ? Theme.Brush("Kitty.Danger", Color.FromArgb(255, 196, 43, 28)) : Theme.PrimaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!string.IsNullOrEmpty(key))
        {
            content.Children.Add(KeyCap.Create(key, primary && !danger, primary && danger));
        }

        // 键帽在前（按住修饰键的替代动作「[Shift+Enter] 粘贴为纯文本」，mac ClipBar.hint leadingKey；调用方不会同时给 primary）
        if (leadingKey && content.Children.Count == 2)
        {
            var cap = content.Children[1];
            content.Children.RemoveAt(1);
            content.Children.Insert(0, cap);
        }

        var button = new Button
        {
            Content = content,
        };
        BarButton.Dress(button);
        // 读屏念「粘贴 Enter」，不念箭头符号。
        var spoken = key == "↩" ? "Enter" : key;
        AutomationProperties.SetName(button, string.IsNullOrEmpty(spoken) ? verb : $"{verb} {spoken}");
        button.Click += (_, _) => action();
        return button;
    }

    /// <summary>只有图标的按钮（齿轮、图钉）：读屏名字和悬停提示都要给。图标在 BarButton.Label 里。</summary>
    public Button AddIconButton(string glyph, string name, string tooltip, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon
            {
                Glyph = glyph,
                FontSize = 14,
                Foreground = Theme.SecondaryText(),
            },
        };
        BarButton.Dress(button);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, tooltip);
        button.Click += (_, _) => action();
        Right.Children.Add(button);
        return button;
    }

    /// <summary>竖 hairline（剪贴板：动词和图标按钮之间）。</summary>
    public void AddSeparator()
    {
        Right.Children.Add(new Border
        {
            Width = 1,
            Height = 16,
            Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
        });
    }

    private void OnNoticeTimer()
    {
        if (_notice is not { } notice)
        {
            return;
        }

        // 一出一进是同一下（mac blurReplace + settle）
        RemoveNotice();
        Leave(notice);
        Motion.FadeUp(Left, MotionCurve.Settle);
    }

    /// <summary>从左半拿下来的提示：叠在原处淡掉。</summary>
    private void Leave(FrameworkElement notice)
    {
        DropLeaving();
        _leaving = notice;
        notice.HorizontalAlignment = HorizontalAlignment.Left;
        notice.Margin = Left.Margin;
        notice.IsHitTestVisible = false;
        Children.Add(notice);
        BarNotice.Leave(notice, () =>
        {
            if (ReferenceEquals(_leaving, notice))
            {
                DropLeaving();
            }
        });
    }

    private void DropLeaving()
    {
        if (_leaving is { } leaving)
        {
            _leaving = null;
            Children.Remove(leaving);
        }
    }

    private void RemoveNotice()
    {
        if (_notice is not null)
        {
            Left.Children.Remove(_notice);
            _notice = null;
        }

        _leftGroup.Visibility = Visibility.Visible;
        ShowStatus();
        _leading.Visibility = _leading.Child is null ? Visibility.Collapsed : Visibility.Visible;
        _extra.Visibility = _extra.Child is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Announce(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        try
        {
            var peer = FrameworkElementAutomationPeer.FromElement(this) ??
                       FrameworkElementAutomationPeer.CreatePeerForElement(this);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-bar-notice");
        }
        catch (Exception ex)
        {
            Log.Warn($"footer.announce-failed {ex.GetType().Name}");
        }
    }

    private void ApplyBrushes()
    {
        _hairline.Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
        _status.Foreground = Theme.SecondaryText();
    }
}
