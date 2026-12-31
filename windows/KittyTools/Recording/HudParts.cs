// 录制 HUD 和录音控制条共用的小件（PLAN-v43 R230，照 mac RecordingHUD 整体对齐）：HUD 皮肤里 32 × 32 的图标钮（悬停底圆角 12、
// 和栏同心）、28 的强调色实心圆钮（■ 停止 / ● 开始，同录制条的 ● 和截图工具栏的 ✓）、分隔线、8 的红点（录制中呼吸：透明度 1 ↔ 0.45，
// 1.2 s 一个来回；暂停时换成暂停记号）、⏸ / ▶ 钮、数字跳一下的 pop（0.85 → 1）、窗口出现的那一下。颜色同截图 HUD（Theme.Shot）。
// 每一处怎么动的准数在 reference/mac-0.12.1/rec.md §7（PLAN-v66）；栏变宽变窄在 HudWidth。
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

    /// <summary>图标钮：32 × 32、图标和截图工具栏一样大、白色；不抢焦点（HUD 本来就不激活）。</summary>
    public static Button Icon(string glyph, string tooltip, string name)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = SelectionOverlayWindow.BarGlyphSize, Foreground = new SolidColorBrush(Text) },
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
    /// 字白色；按下 0.12 秒缩到 0.90，系统关了动画效果时不缩（mac BarButton）。圆钮（● ■）也套这一层。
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
        Motion.PressScale(button, 0.90f, MotionCurves.FadeInSeconds);
        // 悬停底 0.10 秒淡进淡出（mac BarButton.setHover）：系统按钮的模板写死 0.083 秒，模板套上后改
        button.Loaded += (_, _) =>
        {
            if (VisualTreeHelper.GetChildrenCount(button) > 0 && VisualTreeHelper.GetChild(button, 0) is ContentPresenter presenter)
            {
                presenter.BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds) };
            }
        };
    }

    /// <summary>换图标钮的图形和颜色（来源开关、✕ 上膛变危险色、正用的画笔染强调色）；图形换了的弹出来（mac .replace 过渡），颜色当场换。</summary>
    public static void SetIcon(Button button, string glyph, Color color)
    {
        if (button.Content is FontIcon icon)
        {
            Motion.SwapGlyph(icon, glyph);
            if (icon.Foreground is not SolidColorBrush brush || !brush.Color.Equals(color))
            {
                icon.Foreground = new SolidColorBrush(color);
            }
        }
    }

    /// <summary>
    /// 换形态（待录 → 录着、倒数 → 录制）：收起的那一排在原位淡掉（右边对齐着，mac 整排的淡变转场）。收起以后系统按它最后的
    /// 左边线画，里面跟着新的一排变宽、左边线往左挪，不补回来它会整排跳到左边。收起之前叫。
    /// </summary>
    public static void LeaveInPlace(FrameworkElement leaving, FrameworkElement content)
    {
        var width = content.ActualWidth;
        ElementCompositionPreview.SetIsTranslationEnabled(leaving, true);
        content.SizeChanged += Shift;

        void Shift(object sender, SizeChangedEventArgs e)
        {
            content.SizeChanged -= Shift;
            ElementCompositionPreview.GetElementVisual(leaving).Properties
                .InsertVector3("Translation", new Vector3((float)(e.NewSize.Width - width), 0f, 0f));
        }
    }

    /// <summary>
    /// 两样东西叠在同一处换着露（⏸ ↔ ▶、红点 ↔ 暂停记号）：交叉淡变 0.18 秒（mac crossfade 的 CATransition，不是 .replace）。
    /// 收起来的那样当场不占地方，淡是系统的隐式动画替它画的。
    /// </summary>
    private static void Trade(FrameworkElement shown, FrameworkElement hidden, bool animated)
    {
        hidden.Visibility = Visibility.Collapsed;
        shown.Visibility = Visibility.Visible;
        if (animated)
        {
            Motion.FadeIn(shown, MotionCurves.CrossfadeSeconds);
        }
        else
        {
            Motion.Unfade(shown);
        }
    }

    /// <summary>暂停钮：录着是 ⏸，暂停着是 ▶（录屏、录音两条控制条共用）。</summary>
    public sealed class PauseButton
    {
        private readonly FontIcon _pause = new() { Glyph = Glyphs.Pause, FontSize = SelectionOverlayWindow.BarGlyphSize, Foreground = new SolidColorBrush(Text) };

        // ▶ 的重心偏左，整个往右挪 1（mac opticalOffset）；图标是居中的，只加左边距的话只挪一半
        private readonly FontIcon _play = new()
        {
            Glyph = Glyphs.Play, FontSize = SelectionOverlayWindow.BarGlyphSize, Foreground = new SolidColorBrush(Text), Margin = new Thickness(1, 0, -1, 0),
            Visibility = Visibility.Collapsed,
        };

        private bool _paused;

        public PauseButton(Action click)
        {
            View = Icon(string.Empty, string.Empty, string.Empty);
            View.Content = new Grid { Children = { _pause, _play } };
            View.Click += (_, _) => click();
            Motion.FadeOnCollapse(_pause, MotionCurves.CrossfadeSeconds);
            Motion.FadeOnCollapse(_play, MotionCurves.CrossfadeSeconds);
        }

        public Button View { get; }

        /// <summary>title：「暂停录屏 / 继续录屏」这一类，提示和读屏名字。</summary>
        public void Show(bool paused, string title)
        {
            Describe(View, title, title);
            if (paused != _paused)
            {
                _paused = paused;
                Trade(paused ? _play : _pause, paused ? _pause : _play, animated: true);
            }
        }
    }

    /// <summary>悬停提示和读屏名字；名字带第二行的（摄像头、蓝牙麦克风）念成一句。</summary>
    public static void Describe(FrameworkElement element, string tooltip, string name)
    {
        ToolTipService.SetToolTip(element, tooltip);
        AutomationProperties.SetName(element, name.Replace("\n", SelectionAnnouncement.Comma, StringComparison.Ordinal));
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
        /// <summary>弹完再开始呼吸（pop 停稳约 0.5 秒，mac breathe(after: pop.duration)）。</summary>
        private static readonly double PopSeconds = MotionCurves.Of(MotionCurve.Pop)!.Value.SettleSeconds;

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
            FontSize = 11.6,
            Foreground = new SolidColorBrush(Secondary),
            Visibility = Visibility.Collapsed,
        };

        /// <summary>红点外面一层：换的时候淡的是它，红点自己的透明度归呼吸管。</summary>
        private readonly Grid _red;

        public Dot()
        {
            _red = new Grid { Children = { _dot } };
            View = new Grid { Width = 10, VerticalAlignment = VerticalAlignment.Center, Children = { _red, _paused } };
            Motion.FadeOnCollapse(_red, MotionCurves.CrossfadeSeconds);
            Motion.FadeOnCollapse(_paused, MotionCurves.CrossfadeSeconds);
            AutomationProperties.SetAccessibilityView(View, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        }

        public Grid View { get; }

        /// <summary>上一次摆成的样子（null = 还没摆过）：状态没变不重开呼吸（录音条每 125 ms 刷一次）。</summary>
        private bool? _shownPaused;

        /// <summary>
        /// 录着还是暂停着（暂停记号、不动）：换的时候交叉淡变。红点出来、继续录时都从 0.3 弹到 1，弹完开始呼吸（mac Dot.start）。
        /// </summary>
        public void Show(bool paused)
        {
            if (_shownPaused == paused)
            {
                return;
            }

            Trade(paused ? _paused : _red, paused ? _red : _paused, animated: _shownPaused is not null);
            _shownPaused = paused;
            if (!paused)
            {
                Pop(_dot, 0.3f);
            }

            Breathe(_dot, !paused, PopSeconds);
        }
    }

    /// <summary>
    /// 呼吸（mac 红点的 ambient）：透明度 1 ↔ 0.45、1.2 s 一个来回（两头慢、中间快），晚 delay 秒开始，一直走到停；
    /// 系统关了动画效果时不动。只在合成器里跑。
    /// </summary>
    public static void Breathe(FrameworkElement element, bool on, double delay = 0)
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
            var ease = visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(0.58f, 1f));
            breathe.InsertKeyFrame(0f, 1f);
            breathe.InsertKeyFrame(0.5f, 0.45f, ease);
            breathe.InsertKeyFrame(1f, 1f, ease);
            breathe.Duration = TimeSpan.FromSeconds(1.2);
            breathe.DelayTime = TimeSpan.FromSeconds(delay);
            breathe.IterationBehavior = AnimationIterationBehavior.Forever;
            visual.StartAnimation("Opacity", breathe);
        });

    /// <summary>
    /// 跳一下（mac pop：从 from 弹到 1，只缩放、不淡；倒数的数字每跳一个数 0.85、录制态的红点出现 0.3）；减弱动态效果时不动。
    /// </summary>
    public static void Pop(FrameworkElement element, float from = 0.85f) => Motion.Grow(element, from, fades: false);

    /// <summary>露面前先把要淡入的内容藏起来（合成层透明度 0）：隐身着画上的那一帧就是空条，显形之后 Appear 再淡入。</summary>
    public static void Hide(FrameworkElement content)
        => ElementCompositionPreview.GetElementVisual(content).Opacity = 0f;

    /// <summary>录音控制条长出来的那根弹簧（mac PopView.grow：pop 的时长、回弹 0.18）和晚多少毫秒。</summary>
    private static readonly SpringSpec Rise = new(0.32, 0.18);

    private const int RiseDelayMs = 40;

    private const double RiseDip = 8;

    /// <summary>录屏控制条出现：接在录制条原来的位置，只淡入、不长出来（mac present 的 settle 淡入）。</summary>
    public static void Appear(FrameworkElement content) => Motion.SettleIn(content);

    /// <summary>
    /// 录音控制条出现：从底边长出来（mac grow(from: .bottom)）——晚 0.04 秒，窗口从下面 8 处升上来，里面的东西绕底边中点从 0.94 放到 1；
    /// 整扇淡入 0.12 秒由露面那头做（WhenDrawn(fades: true)），减弱动态效果时只有它。窗口的底和边框是 DWM 画的，跟着升、跟着淡、不跟着缩放。
    /// </summary>
    public static void AppearFromBottom(Window window, FrameworkElement content)
    {
        Motion.Grow(content, 0.94f, anchorX: 0.5, anchorY: 1, delayMs: RiseDelayMs, fades: false, spring: Rise);
        if (Motion.Reduced)
        {
            return;
        }

        // 只管上下：同时变着宽的话左右归 HudWidth
        var appWindow = window.AppWindow;
        var target = appWindow.Position.Y;
        var offset = RiseDip * HudFrame.DisplayOf(window).Scale;
        var y = target + (int)Math.Round(offset);
        appWindow.Move(new Windows.Graphics.PointInt32(appWindow.Position.X, y));
        FrameSpring? spring = null;
        spring = new FrameSpring(below =>
        {
            try
            {
                if (Math.Abs(appWindow.Position.Y - y) > 2)
                {
                    // 这一小会儿里被拖走了：留在手里那儿
                    spring?.Stop();
                    return;
                }

                y = target + (int)Math.Round(below);
                appWindow.Move(new Windows.Graphics.PointInt32(appWindow.Position.X, y));
            }
            catch
            {
                // 刚出来就收了
                spring?.Stop();
            }
        });
        OneShotTimer.Run(window.DispatcherQueue, TimeSpan.FromMilliseconds(RiseDelayMs), () => spring?.Start(offset, 0, Rise));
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
