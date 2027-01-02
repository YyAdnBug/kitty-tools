// 设置里能点的行和蓝字的按下反馈（PLAN-v76，照 mac Settings/SettingsPress.swift，2027-01-01 用户反馈「点击粗糙」）：按下整行的底当场加深、
// 松开 0.12 秒淡掉，整行（蓝字是字外面一圈）都能点。原来按住时只有字淡一点，底不动，像没点到。指针停着不铺底。
// - PressRow：整行是一颗按钮的（推进行、插件行、片段那几行、「更多例子」、更新日志一版的标题行）；
// - PressText：行里、页脚里的蓝字（去打开、停止同步、恢复默认、关于页那两排……）；
// - PressList：有序列表里点一下就推进的行（提醒、翻译服务、网页搜索、状态屏的状态），Card 给了 onClick 就带上；
// - CopyButton：「拷贝」点了换成「已拷贝」，1.2 秒后换回（mac Shell/CopyButton.swift）。
// 系统自己画按下样子的（开关、选单、带边框的按钮）和侧栏的行不套。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;

namespace KittyTools;

internal static partial class SettingsUi
{
    /// <summary>按下那层底（插在行里 Grid 的最底下，第一次按下才建）：行变灰时不跟着淡（Dim）。</summary>
    public const string PressName = "KittyRowPress";

    /// <summary>行：比行里的东西四周大 6（和搜索描的那一圈一样大），圆角 card。</summary>
    private const double RowReach = 6;

    /// <summary>蓝字：往外 4，圆角 control。</summary>
    private const double TextReach = 4;

    private const double TextCorner = 6;

    /// <summary>有序列表的行上下只往外 4（行的上下内边距就是 4）。</summary>
    private const double ListReachDown = 4;

    /// <summary>「已拷贝」停多久（mac Style.copiedHold）。</summary>
    private static readonly TimeSpan CopiedHold = TimeSpan.FromSeconds(1.2);

    /// <summary>整行是一颗按钮的：按下时 row（行里那张 Grid）的底深一下，字不再跟着淡。</summary>
    public static void PressRow(ButtonBase button, Grid row)
    {
        button.Resources["ButtonForegroundPressed"] = Theme.PrimaryText();
        WatchPress(button, () => PressPlate(row, new Thickness(-RowReach), Theme.Corner("Kitty.Corner.Card")));
    }

    /// <summary>
    /// 行里、页脚里的蓝字：按下时那几个字的底深一下，能点的也大这一圈。外面看着没有内边距（mac .plain）：大出来的 4 用负的外边距收回去，
    /// 所以 Padding 不用给，Margin 照常给；在放进界面之前调，之后别再换 Content。
    /// </summary>
    public static void PressText(HyperlinkButton link)
    {
        UIElement inner;
        if (link.Content is string text)
        {
            // 内容换成了一张 Grid，读屏名要自己给
            if (string.IsNullOrEmpty(AutomationProperties.GetName(link)))
            {
                AutomationProperties.SetName(link, text);
            }

            var label = new TextBlock { Text = text };
            if (Theme.IsHighContrast)
            {
                // 系统只给「内容就是一句话」的链接画高对比度的下划线
                label.TextDecorations = Windows.UI.Text.TextDecorations.Underline;
            }

            inner = label;
        }
        else
        {
            inner = (UIElement)link.Content;
            link.Content = null;
        }

        var box = new Grid { Children = { inner } };
        link.Content = box;
        link.Padding = new Thickness(TextReach);
        var margin = link.Margin;
        link.Margin = new Thickness(margin.Left - TextReach, margin.Top - TextReach, margin.Right - TextReach, margin.Bottom - TextReach);
        link.MinWidth = 0;
        link.MinHeight = 0;
        // 指上去、按下去都不换字色、不铺系统的底（手形光标还在）
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        link.Resources["HyperlinkButtonBackgroundPointerOver"] = clear;
        link.Resources["HyperlinkButtonBackgroundPressed"] = clear;
        if (!Theme.IsHighContrast)
        {
            var ink = new SolidColorBrush(Theme.AccentTextColor);
            link.Foreground = ink;
            link.Resources["HyperlinkButtonForegroundPointerOver"] = ink;
            link.Resources["HyperlinkButtonForegroundPressed"] = ink;
        }

        WatchPress(link, () => PressPlate(box, new Thickness(-TextReach), new CornerRadius(TextCorner)));
    }

    /// <summary>跟着按钮自己的「按着」走：指针按着拖出去会回来，键盘按着空格也算。</summary>
    private static void WatchPress(ButtonBase button, Func<Border> plate)
    {
        Border? shown = null;
        button.RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, (_, _) =>
        {
            if (button.IsPressed)
            {
                shown = plate();
                ShowPress(shown, true);
            }
            else if (shown is not null)
            {
                ShowPress(shown, false);
                shown = null;
            }
        });
    }

    // ---- 有序列表的行

    /// <summary>正按着的那一行的底；松开没有由计时器看：ListViewItem 按下后把指针抓走，行上听不到抬起。</summary>
    private static Border? _pressedPlate;

    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _pressTimer;

    /// <summary>
    /// 能点进去的卡：按在卡上（不是卡里的开关、按钮上）时底深一下。
    /// ponytail: 松没松开看的是鼠标键，手指按着时下一拍（16 毫秒）就开始淡；要一直深到抬手，得从 ListViewItem 那里听指针。
    /// </summary>
    private static void PressList(Border card)
    {
        card.PointerPressed += (_, e) =>
        {
            if (IsOff(card) || card.Child is not Grid row || OnControl(e.OriginalSource as DependencyObject, card) ||
                !e.GetCurrentPoint(card).Properties.IsLeftButtonPressed)
            {
                return;
            }

            ReleaseList();
            _pressedPlate = PressPlate(row, new Thickness(-RowReach, -ListReachDown, -RowReach, -ListReachDown), Theme.Corner("Kitty.Corner.Card"));
            ShowPress(_pressedPlate, true);
            if (_pressTimer is null)
            {
                _pressTimer = card.DispatcherQueue.CreateTimer();
                _pressTimer.Interval = TimeSpan.FromMilliseconds(16);
                _pressTimer.Tick += (_, _) =>
                {
                    if (!IsMouseDown())
                    {
                        ReleaseList();
                    }
                };
            }

            _pressTimer.Start();
        };
    }

    private static void ReleaseList()
    {
        _pressTimer?.Stop();
        if (_pressedPlate is { } plate)
        {
            _pressedPlate = null;
            ShowPress(plate, false);
        }
    }

    /// <summary>左键还按着没有（看的是实际的键：左右键对调过的电脑上主键是右边那颗，所以两颗都看）。</summary>
    public static bool IsMouseDown() => (PInvoke.GetAsyncKeyState(0x01) & 0x8000) != 0 || (PInvoke.GetAsyncKeyState(0x02) & 0x8000) != 0;

    /// <summary>点的是不是 card 里的一个控件（开关、按钮）：那不算点这张卡。</summary>
    private static bool OnControl(DependencyObject? node, Border card)
    {
        for (; node is not null && !ReferenceEquals(node, card); node = VisualTreeHelper.GetParent(node))
        {
            if (node is Control)
            {
                return true;
            }
        }

        return false;
    }

    // ---- 那层底

    private static Border PressPlate(Grid row, Thickness margin, CornerRadius corner)
    {
        if (row.Children.OfType<Border>().FirstOrDefault(child => child.Name == PressName) is { } old)
        {
            return old;
        }

        var plate = new Border
        {
            Name = PressName,
            Margin = margin,
            CornerRadius = corner,
            Background = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(plate, AccessibilityView.Raw);
        Grid.SetColumnSpan(plate, Math.Max(1, row.ColumnDefinitions.Count));
        Grid.SetRowSpan(plate, Math.Max(1, row.RowDefinitions.Count));
        row.Children.Insert(0, plate);
        return plate;
    }

    /// <summary>按下当场出来（点得快时按下只有几十毫秒，淡入的话还没看见就松开了）；松开淡掉，easeOut 0.12 s（mac Style.Curve.fadeIn）。</summary>
    private static void ShowPress(Border plate, bool down)
    {
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(plate);
            visual.StopAnimation("Opacity");
            visual.Opacity = 1f;
            if (down)
            {
                return;
            }

            var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(1f, 0f, visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0.58f, 1f)));
            fade.Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
            visual.StartAnimation("Opacity", fade);
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.press {ex.GetType().Name}");
        }
    }

    // ---- 「拷贝」

    /// <summary>
    /// 「拷贝」：拷成了（copy 返回 true）换成「已拷贝」、读屏也说一声，1.2 秒后换回；还显示着时又点，从头计时。
    /// </summary>
    public static Button CopyButton(Func<bool> copy)
    {
        var button = new Button { Content = T("拷贝"), VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Dispatching.DispatcherQueueTimer? back = null;
        button.Click += (_, _) =>
        {
            if (!copy())
            {
                return;
            }

            button.Content = T("已拷贝");
            SelectionOverlayWindow.Announce(button, T("已拷贝"));
            if (back is null)
            {
                back = button.DispatcherQueue.CreateTimer();
                back.Interval = CopiedHold;
                back.IsRepeating = false;
                back.Tick += (_, _) => button.Content = T("拷贝");
            }

            back.Stop();
            back.Start();
        };
        return button;
    }
}
