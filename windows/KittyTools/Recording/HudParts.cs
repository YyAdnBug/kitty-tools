// 录制 HUD 和录音控制条共用的小件（PLAN-v43 R230，照 mac RecordingHUD 整体对齐）：HUD 皮肤里 32 × 32 的图标钮（悬停底圆角 12、
// 和栏同心）、28 的强调色实心圆钮（■ 停止 / ● 开始，同录制条的 ● 和截图工具栏的 ✓）、分隔线、8 的红点（录制中呼吸：透明度 1 ↔ 0.45，
// 1.2 s 一个来回；暂停时换成暂停记号）、数字跳一下的 pop（0.85 → 1）。颜色同截图 HUD（Theme.Shot）。
using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using KittyTools.Core;
using Windows.UI;

namespace KittyTools;

internal static class HudParts
{
    /// <summary>录制的红（mac systemRed，深色那一档）。</summary>
    public static readonly Color RecordRed = Color.FromArgb(255, 255, 69, 58);

    /// <summary>出问题的橙（mac systemOrange）：「没听到声音」「麦克风断开了」、断了的那一路声音图标。</summary>
    public static readonly Color Caution = Color.FromArgb(255, 255, 159, 10);

    /// <summary>不在用的声音图标（mac HUD.tertiaryText）。</summary>
    public static readonly Color Faint = Theme.Shot.HudTextFaint;

    /// <summary>次要的字、暂停着的计时（mac HUD.secondaryText，white 0.7）。</summary>
    public static readonly Color Secondary = Theme.Shot.HudTextSecondary;

    /// <summary>图标钮：32 × 32、16 号 Segoe Fluent 图标、白色；不抢焦点（HUD 本来就不激活）。</summary>
    public static Button Icon(string glyph, string tooltip, string name)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = new SolidColorBrush(Theme.Shot.HudText) },
            Width = 32,
            Height = 32,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            AllowFocusOnInteraction = false,
        };
        Describe(button, tooltip, name);
        return button;
    }

    /// <summary>换图标钮的图形和颜色（⏸ ↔ ▶、✕ 上膛变危险色）。</summary>
    public static void SetIcon(Button button, string glyph, Color color)
    {
        if (button.Content is FontIcon icon)
        {
            icon.Glyph = glyph;
            icon.Foreground = new SolidColorBrush(color);
        }
    }

    public static void Describe(FrameworkElement element, string tooltip, string name)
    {
        ToolTipService.SetToolTip(element, tooltip);
        AutomationProperties.SetName(element, name);
    }

    /// <summary>■ 停止：28 的强调色实心圆 + 白色圆角方块（mac stop.fill）。</summary>
    public static Button Stop(string tooltip, string name)
        => SelectionOverlayWindow.AccentCircleButton(
            new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            tooltip, name);

    /// <summary>● 开始：同录制条的开始钮。</summary>
    public static Button Start(string tooltip, string name)
        => SelectionOverlayWindow.AccentCircleButton(
            new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            tooltip, name);

    public static Border Separator() => new()
    {
        Width = 1,
        Height = 18,
        Margin = new Thickness(2, 0, 2, 0),
        Background = new SolidColorBrush(Theme.Shot.ToolbarSeparator),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>
    /// 红点那一格（10 宽，暂停记号同宽、不跳）：录制中是 8 的红点，暂停时换成次要色的暂停记号。
    /// </summary>
    public sealed class Dot
    {
        private readonly Ellipse _dot = new()
        {
            Width = 8,
            Height = 8,
            Fill = new SolidColorBrush(RecordRed),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        private readonly FontIcon _paused = new()
        {
            Glyph = Glyphs.Pause,
            FontSize = 10,
            Foreground = new SolidColorBrush(Secondary),
            Visibility = Visibility.Collapsed,
        };

        public Dot()
        {
            View = new Grid { Width = 10, VerticalAlignment = VerticalAlignment.Center, Children = { _dot, _paused } };
            AutomationProperties.SetAccessibilityView(View, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        }

        public Grid View { get; }

        /// <summary>录着（红点呼吸）还是暂停着（暂停记号、不动）。</summary>
        public void Show(bool paused)
        {
            _dot.Visibility = paused ? Visibility.Collapsed : Visibility.Visible;
            _paused.Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
            Breathe(_dot, !paused);
        }
    }

    /// <summary>
    /// 呼吸（mac 红点的 ambient）：透明度 1 ↔ 0.45、1.2 s 一个来回，一直走到停；系统关了动画效果时不动。只在合成器里跑。
    /// </summary>
    public static void Breathe(FrameworkElement element, bool on)
        => WhenLoaded(element, () =>
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);
            visual.StopAnimation("Opacity");
            visual.Opacity = 1f;
            if (!on || Motion.Reduced)
            {
                return;
            }

            var breathe = visual.Compositor.CreateScalarKeyFrameAnimation();
            breathe.InsertKeyFrame(0f, 1f);
            breathe.InsertKeyFrame(0.5f, 0.45f);
            breathe.InsertKeyFrame(1f, 1f);
            breathe.Duration = TimeSpan.FromSeconds(1.2);
            breathe.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation("Opacity", breathe);
        });

    /// <summary>跳一下（mac pop：0.85 → 1，倒数的数字每跳一个数、录制态的红点出现）；减弱动态效果时只淡入。</summary>
    public static void Pop(FrameworkElement element)
        => WhenLoaded(element, () =>
        {
            Motion.Appear(element);
            if (Motion.Reduced)
            {
                return;
            }

            var visual = ElementCompositionPreview.GetElementVisual(element);
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            visual.Scale = new Vector3(0.85f, 0.85f, 1);
            Motion.Zoom(element, 1, MotionCurve.Pop);
        });

    /// <summary>读屏念一句（开始、暂停、断了一路声音……；读屏没开时系统不念）。</summary>
    public static void Announce(UIElement source, string text)
    {
        try
        {
            var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(source) ??
                       Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(source);
            peer?.RaiseNotificationEvent(
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-record");
        }
        catch (Exception ex)
        {
            KittyTools.Infrastructure.Log.Warn($"record.announce-failed {ex.GetType().Name}");
        }
    }

    private static void WhenLoaded(FrameworkElement element, Action run)
    {
        if (element.IsLoaded)
        {
            run();
            return;
        }

        RoutedEventHandler? loaded = null;
        loaded = (_, _) =>
        {
            element.Loaded -= loaded;
            run();
        };
        element.Loaded += loaded;
    }
}
