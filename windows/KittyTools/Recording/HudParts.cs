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

    /// <summary>主文字、图标（mac HUD.text，white 0.95）。字色三档 PLAN-v52 复查时换成 mac 的刻度（原来 1 / 0.7 / 0.35）。</summary>
    public static readonly Color Text = Theme.Shot.HudLabel;

    /// <summary>不在用的声音图标（mac HUD.tertiaryText，white 0.40）。</summary>
    public static readonly Color Faint = Theme.Shot.HudTertiaryLabel;

    /// <summary>次要的字、暂停着的计时（mac HUD.secondaryText，white 0.60）。</summary>
    public static readonly Color Secondary = Theme.Shot.HudSecondaryLabel;

    /// <summary>计时是一整行图层排的，换不了颜色：暂停时整行变淡，淡到和 Secondary 一样（0.60 / 0.95）。</summary>
    public const double PausedOpacity = 0.63;

    /// <summary>放弃上膛后的 ✕（mac HUD.danger = systemRed，深色那一档，和红点同一个红）。</summary>
    public static readonly Color Danger = RecordRed;

    /// <summary>不透明的 HUD 深色（mac HUD.solidFill，white 0.11）：录音的波形图、摄像头小窗的底。</summary>
    public static readonly Color Solid = Color.FromArgb(255, 28, 28, 28);

    /// <summary>图标钮：32 × 32、16 号 Segoe Fluent 图标、白色；不抢焦点（HUD 本来就不激活）。</summary>
    public static Button Icon(string glyph, string tooltip, string name)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = new SolidColorBrush(Text) },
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
        Skin(button);
        return button;
    }

    /// <summary>
    /// HUD 钮的皮（PLAN-v43，mac HUD 皮肤：浅色主题下也是深色的悬停底）：平时透明，悬停、按着 white 0.10（高对比度 0.20，mac HUD.hoverFill），
    /// 字白色；按下缩到 0.90（mac 按下 0.90）。圆钮（● ■）也套这一层。
    /// </summary>
    public static void Skin(Button button)
    {
        var clear = new SolidColorBrush(Colors.Transparent);
        var hover = new SolidColorBrush(Color.FromArgb((byte)(Theme.IncreaseContrast ? 51 : 26), 255, 255, 255));
        var text = new SolidColorBrush(Text);
        button.Resources["ButtonBackground"] = clear;
        button.Resources["ButtonBackgroundPointerOver"] = hover;
        button.Resources["ButtonBackgroundPressed"] = hover;
        button.Resources["ButtonBackgroundDisabled"] = clear;
        button.Resources["ButtonForeground"] = text;
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = text;
        button.Resources["ButtonBorderBrush"] = clear;
        button.Resources["ButtonBorderBrushPointerOver"] = clear;
        button.Resources["ButtonBorderBrushPressed"] = clear;
        var scale = new ScaleTransform { ScaleX = 1, ScaleY = 1 };
        button.RenderTransform = scale;
        button.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        // 按钮自己吃掉按下：要连已经处理过的一起听
        button.AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => scale.ScaleX = scale.ScaleY = 0.9), true);
        button.AddHandler(UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => scale.ScaleX = scale.ScaleY = 1), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => scale.ScaleX = scale.ScaleY = 1), true);
        button.PointerExited += (_, _) => scale.ScaleX = scale.ScaleY = 1;
    }

    /// <summary>换图标钮的图形和颜色（⏸ ↔ ▶、✕ 上膛变危险色）；图形换了的淡入（mac .replace 过渡）。</summary>
    public static void SetIcon(Button button, string glyph, Color color)
    {
        if (button.Content is FontIcon icon)
        {
            if (icon.Glyph != glyph)
            {
                icon.Glyph = glyph;
                Motion.FadeIn(icon, MotionCurves.FadeInSeconds);
            }

            icon.Foreground = new SolidColorBrush(color);
        }
    }

    public static void Describe(FrameworkElement element, string tooltip, string name)
    {
        ToolTipService.SetToolTip(element, tooltip);
        AutomationProperties.SetName(element, name);
    }

    /// <summary>■ 停止：28 的强调色实心圆 + 圆角方块（mac stop.fill；颜色是 Shot.onAccent：黄、橙、绿的强调色上是黑的）。</summary>
    public static Button Stop(string tooltip, string name)
        => Skinned(SelectionOverlayWindow.AccentCircleButton(
            new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(Theme.Shot.OnAccent),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            tooltip, name));

    /// <summary>● 开始：同录制条的开始钮。</summary>
    public static Button Start(string tooltip, string name)
        => Skinned(SelectionOverlayWindow.AccentCircleButton(
            new Ellipse
            {
                Width = 10,
                Height = 10,
                Fill = new SolidColorBrush(Theme.Shot.OnAccent),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
            tooltip, name));

    private static Button Skinned(Button button)
    {
        Skin(button);
        return button;
    }

    /// <summary>分隔线 1 × 18、两边各 4（mac barSeparator；栏的间距另算），white 0.14（同录制条的）。</summary>
    public static Border Separator() => new()
    {
        Width = 1,
        Height = 18,
        Margin = new Thickness(4, 0, 4, 0),
        Background = new SolidColorBrush(Theme.Shot.HudSeparator),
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

        /// <summary>上一次摆成的样子（null = 还没摆过）：状态没变不重开呼吸（录音条每 125 ms 刷一次）。</summary>
        private bool? _shownPaused;

        /// <summary>录着（红点呼吸）还是暂停着（暂停记号、不动）；换的时候换上来的那个淡入（mac 换符号淡变）。</summary>
        public void Show(bool paused)
        {
            if (_shownPaused == paused)
            {
                return;
            }

            var first = _shownPaused is null;
            _shownPaused = paused;
            _dot.Visibility = paused ? Visibility.Collapsed : Visibility.Visible;
            _paused.Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
            if (!first)
            {
                Motion.FadeIn(paused ? _paused : _dot, MotionCurves.FadeInSeconds);
            }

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

    /// <summary>
    /// 跳一下（mac pop：从 from 弹到 1，只缩放、不淡；倒数的数字每跳一个数 0.85、录制态的红点出现 0.3）；减弱动态效果时不动。
    /// </summary>
    public static void Pop(FrameworkElement element, float from = 0.85f)
        => WhenLoaded(element, () =>
        {
            if (Motion.Reduced)
            {
                return;
            }

            var visual = ElementCompositionPreview.GetElementVisual(element);
            visual.CenterPoint = new Vector3((float)(element.ActualWidth / 2), (float)(element.ActualHeight / 2), 0);
            visual.Scale = new Vector3(from, from, 1);
            Motion.Zoom(element, 1, MotionCurve.Pop);
        });

    /// <summary>露面前先把要淡入的内容藏起来（合成层透明度 0）：隐身着画上的那一帧就是空条，显形之后 Appear 再淡入。</summary>
    public static void Hide(FrameworkElement content)
        => ElementCompositionPreview.GetElementVisual(content).Opacity = 0f;

    /// <summary>
    /// 窗口出现：从下面 <paramref name="rise"/> DIP 处升上来、内容淡入（mac 录音条「从底边长出来」rise −8；录制条接在录制条的位置只淡入，rise 0）。
    /// 不透明的 DWM 窗口整窗淡不了（透明窗口在用户机器上是白的），淡的是里面的内容；减弱动态效果时只淡入。
    /// </summary>
    public static void Appear(Window window, FrameworkElement content, double rise)
    {
        Motion.FadeIn(content, 0.18);
        if (rise <= 0 || Motion.Reduced)
        {
            return;
        }

        var appWindow = window.AppWindow;
        var scale = HudFrame.DisplayOf(window).Scale;
        var target = appWindow.Position;
        var offset = (int)Math.Round(rise * scale);
        appWindow.Move(new Windows.Graphics.PointInt32(target.X, target.Y + offset));
        var started = Environment.TickCount64;
        var timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(15);
        timer.IsRepeating = true;
        timer.Tick += (_, _) =>
        {
            // ease-out（同 pop 的前半段，0.25 s 落定）；中途被拖、被收起就停
            var t = Math.Min(1, (Environment.TickCount64 - started) / 250.0);
            var eased = 1 - Math.Pow(1 - t, 3);
            try
            {
                appWindow.Move(new Windows.Graphics.PointInt32(target.X, target.Y + (int)Math.Round(offset * (1 - eased))));
            }
            catch
            {
                timer.Stop();
                return;
            }

            if (t >= 1)
            {
                timer.Stop();
            }
        };
        timer.Start();
    }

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
