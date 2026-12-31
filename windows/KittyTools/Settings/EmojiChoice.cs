// 图标格子最后一格「系统表情」（PLAN-v16 E1，mac 0aea7ec8 的 StatusPresetDetail 系统表情格；原来叫「其他表情」，R107 照 mac 7c203b88 改名，
// 倒数第二格是「动画表情」AnimatedEmojiPicker）：状态和提醒的详情共用。
// 点了弹一个小浮层，里面一个拿着焦点的输入框，顺手叫出系统的表情面板（Win + .，往前台发这两个键：Windows 没有给桌面程序叫面板的公开接口）；
// 面板插进来的、粘贴或直接打的，正好一个表情字才收（StatusEmojiCatalog.IsCustom），收了就关浮层、焦点交回格子。系统表情由
// Segoe UI Emoji 画（StatusEmoji 的 Fallback），静态、不占包。面板没出来也能粘贴一个，是退路。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace KittyTools;

internal static partial class EmojiChoice
{
    /// <summary>格子里这一格在 (值, 按钮) 表里的键（不会和表情 id、系统表情撞上）。</summary>
    public const string Key = "other-emoji:";

    /// <summary>
    /// 格子里这一格亮不亮：系统表情那一格在选着系统表情时亮，动画表情那一格在选着表情包里的（不是自带的）时亮，别的格子按 id
    /// （表情包里和自带的同一个动画的按自带的那一格亮，mac canonical）。
    /// </summary>
    public static bool Selected(string cell, string symbol)
        => cell switch
        {
            Key => StatusEmojiCatalog.IsCustom(symbol),
            AnimatedEmojiPicker.Key => AnimatedEmojiPicker.IsPack(symbol),
            _ => cell == StatusEmoji.Canonical(symbol),
        };

    /// <summary>格子里一格连选中那一圈多大（mac SymbolGrid：28 + 两边各 2）。</summary>
    public const double CellSize = 32;

    /// <summary>
    /// 格子里的一格（mac SymbolGrid.cell）：28 见方、浅灰底、圆角 6，外面留 2 给选中那一圈强调色；指上去不变样。
    /// fill：深色外观下颜色很深的那两个表情换成浅底。
    /// </summary>
    public static Button Cell(UIElement? content = null, Brush? fill = null)
    {
        var button = new Button
        {
            Width = CellSize,
            Height = CellSize,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Content = content,
        };
        Frame(button, fill ?? Theme.Brush("Kitty.Fill.Control", Theme.Argb(15, 0, 0, 0)));
        return button;
    }

    /// <summary>
    /// 一格的底和选中那一圈。圈是同一把画刷（<see cref="Ring"/> 换它的颜色）：指上去、按下去那两个状态用的是按钮资源里的颜色、不看 BorderBrush，
    /// 各放各的话指着选中的那一格时圈就没了。hover：指上去的底，不给就和平时一样。
    /// </summary>
    public static void Frame(Button button, Brush fill, Brush? hover = null)
    {
        // 圈的画刷一次放对：先放透明的、再拿同一个键换成它，资源字典会抛 0x800F0902（2026-12-24 真机，状态和提醒的详情一打开就断）
        var ring = new SolidColorBrush(Colors.Transparent);
        SettingsUi.Plain(button, hover ?? fill, border: ring);
        button.Background = fill;
        button.BorderBrush = ring;
    }

    /// <summary>这一格选没选中：外面一圈强调色，读屏念「已选」。换了的淡进淡出（mac Style.fadeIn，0.12 s）；刚建的、关了动画效果的直接换。</summary>
    public static void Ring(Button button, bool selected)
    {
        var ring = (SolidColorBrush)button.BorderBrush;
        var accent = Theme.AccentColor;
        var target = selected ? accent : Color.FromArgb(0, accent.R, accent.G, accent.B);
        if (button.XamlRoot is null || Motion.Reduced)
        {
            ring.Color = target;
        }
        else if (selected || ring.Color.A > 0)
        {
            // 从透明的强调色淡到强调色：透明的白 / 黑混在半路上会发灰
            if (ring.Color.A == 0)
            {
                ring.Color = Color.FromArgb(0, accent.R, accent.G, accent.B);
            }

            var fade = new ColorAnimationUsingKeyFrames { EnableDependentAnimation = true };
            fade.KeyFrames.Add(new DiscreteColorKeyFrame { KeyTime = TimeSpan.Zero, Value = ring.Color });
            fade.KeyFrames.Add(new SplineColorKeyFrame { KeyTime = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds), Value = target, KeySpline = Motion.OutSpline() });
            Storyboard.SetTarget(fade, ring);
            Storyboard.SetTargetProperty(fade, "Color");
            var storyboard = new Storyboard();
            storyboard.Children.Add(fade);
            storyboard.Begin();
        }

        AutomationProperties.SetItemStatus(button, selected ? Core.L10n.Id("statusEmoji.chosen", "已选") : string.Empty);
    }

    /// <summary>
    /// 格子里那一格：选着系统表情时画那个字，没选时一个笑脸图标；picked 收到挑好的那个字。Refresh：选中变了（挑了别的格子）时调，
    /// 这一格跟着换（同 mac customCell 跟着 selection 实时画，R107 审查）。
    /// </summary>
    public static (Button Button, Action Refresh) Create(Func<string> current, Action<string> picked)
    {
        var button = Cell();
        void Show()
        {
            var symbol = current();
            button.Content = StatusEmojiCatalog.IsCustom(symbol)
                ? StatusEmoji.Still(symbol, CellSize - 10, dark: false)
                : new FontIcon { Glyph = Glyphs.Emoji, FontSize = 16, Foreground = Theme.SecondaryText() };
            AutomationProperties.SetName(button, StatusEmojiCatalog.IsCustom(symbol) ? T("系统表情：{0}", symbol) : T("系统表情"));
        }

        Show();
        ToolTipService.SetToolTip(button, T("从系统表情里挑一个（按系统的样子画，不会动）"));
        var box = new TextBox { Width = 220, PlaceholderText = T("在弹出的面板里挑一个表情") };
        AutomationProperties.SetName(box, T("系统表情"));
        var hint = new TextBlock
        {
            Text = T("也可以粘贴一个表情。没弹出面板时按 Win + 句号。"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 220,
        };
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(box);
        panel.Children.Add(hint);
        var flyout = new Flyout { Content = panel, Placement = FlyoutPlacementMode.Bottom };
        box.TextChanged += (_, _) =>
        {
            var text = box.Text.Trim();
            if (text.Length == 0)
            {
                return;
            }

            if (StatusEmojiCatalog.IsCustom(text))
            {
                picked(text);
                Show();
                flyout.Hide();
                button.Focus(FocusState.Programmatic);
                return;
            }

            // 只认正好一个表情字：别的清掉、提示一句
            box.Text = string.Empty;
            hint.Text = T("只认一个表情，再挑一次。");
            hint.Foreground = Theme.Caution();
        };
        flyout.Opened += (_, _) =>
        {
            box.Text = string.Empty;
            box.Focus(FocusState.Programmatic);
            // 输入框拿到焦点之后再叫面板，面板插的字才落进它
            box.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                // 浮层已经关了、焦点没落进输入框（点得太快、被别处抢走）就不发：不然面板会开在别的程序上
                if (flyout.IsOpen && box.FocusState != FocusState.Unfocused)
                {
                    OpenEmojiPanel();
                }
            });
        };
        button.Click += (_, _) => flyout.ShowAt(button);
        return (button, new Action(Show));
    }

    /// <summary>叫出系统的表情面板（Win + .）。用户点了「系统表情」才发，只发这两个键。</summary>
    private static void OpenEmojiPanel()
    {
        const byte win = 0x5B;
        const byte period = 0xBE;
        const uint keyUp = 0x0002;
        KeybdEvent(win, 0, 0, 0);
        KeybdEvent(period, 0, 0, 0);
        KeybdEvent(period, 0, keyUp, 0);
        KeybdEvent(win, 0, keyUp, 0);
    }

    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void KeybdEvent(byte virtualKey, byte scanCode, uint flags, nuint extraInfo);
}
