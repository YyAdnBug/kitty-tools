// 设置里的手势演示（PLAN-v38，照 mac 0.11.0 的 Settings/DemoStage.swift、SmoothScrollDemo / AppShortcutsDemo / SnippetExpandDemo.swift，
// 拍板页 https://claude.ai/artifact/GRNL5yZVeeSVgzHZDJZ36R N1–N3；规矩在 mac-whisker/settings.md「设置里的手势演示」）。
// 插件设置页里一块 120 高的舞台：左边手上的东西（鼠标、一排修饰键、小键盘）+ 下面一行「手势 → 做什么」，右边一小块屏幕
// （壁纸、底边任务栏、一扇窗口）演结果。三块：
// - 平滑滚动：往下拨三格，先演系统原来（一格一跳）、再演平滑之后（每格滑出去、先快后慢，3τ 滑完九成五）；屏幕边上拨滚轮：
//   指针挪到边上、边亮、亮度 / 音量条一格格涨。一格多远 = 一行 40 × 滚动距离 × 缩放 0.3（同 mac）；Windows 没有自然滚动：
//   往下拨内容往上走，上下反向时反过来。平滑程度拉到最左时第二段也是一格一跳、字是灰的「· 关着」。
// - App 快捷键：一排 Ctrl / Alt / Shift / Win，设的那个按下去、外圈走满「按住多久」，屏幕上浮出快捷键面板，停一会儿松手收起。
// - 片段：小键盘打 ;addr，文档里一个字一个字打出来，打完最后一个字整段换成一行地址、淡淡闪一下（例子是摆出来的，不读存的片段）。
// 演哪一段（mac DemoFocus）：指针停着的行一直轮着演，离开 0.3 s 回静止帧（期间进了别的行不回）；打开这一页演一遍；改了一项演一遍
// （正停在那一段上就照新设置从头演）；离开这一页、视图卸下时停；设置窗退到后面、藏起来、锁屏时摆静止帧，回到前台接着演（mac appearsActive，
// 读 PeekingCat.Active，设置窗 Activated 时调 ActiveChanged）。节奏是 UI 线程上的 async 循环 + Task.Delay，换一轮就取消上一轮，
// 不起每帧的定时器；位移、淡变、条的涨落、外圈都在合成器里动。系统关了动画效果时只摆静止帧。读屏整块藏起来（行上另有说明）；
// 舞台里的一切是摆出来的——不读鼠标键盘、不发键、不写设置。
// 和 mac 不一样的：不做「从小放到大」（Motion.cs：全 App 不要），快捷键面板和亮度条只淡入淡出；屏幕底边是任务栏；
// 键帽写 Ctrl / Alt / Shift / Win，面板里的组合写成 Ctrl+T。小桌面、窗口块、指针用 Thumbnails 的（同设置里的缩略图、页头预览）。
// 下面那行字放不下时截中间（mac；WinUI 的 TextTrimming 只截末尾，自己量着拼「前半…后半」）；片段小键盘上正打的那个键换色走 0.1 s 过渡（mac hover）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Point = Windows.Foundation.Point;

namespace KittyTools;

/// <summary>设置页里的一块演示舞台（平滑滚动、App 快捷键、片段三块共用）：Scene 是字符串（"scroll"、"edge:left" … / "hold" / "expand"）。</summary>
internal sealed class SettingsDemo
{
    private readonly Stage _stage;
    private string? _hovered;
    private string[]? _request;
    private CancellationTokenSource? _run;
    private CancellationTokenSource? _leaving;

    /// <summary>上一次看的时候设置窗在不在前台（mac appearsActive）。</summary>
    private bool _live = Live;

    /// <summary>设置窗在前台、显示着、没锁屏（同探头猫：PeekingCat.Active）。</summary>
    private static bool Live => PeekingCat.Active?.Invoke() ?? true;

    private SettingsDemo(Stage stage)
    {
        _stage = stage;
        AutomationProperties.SetAccessibilityView(stage.View, AccessibilityView.Raw);
        // 进可视树之前合成器那一半不摆（Ready）：Loaded 时照现在的样子整个重摆一遍
        stage.View.Loaded += (_, _) => _stage.Redraw();
        stage.View.Unloaded += (_, _) => Stop();
        stage.Still(stage.Rest);
    }

    public static SettingsDemo SmoothScroll() => new(new ScrollStage());

    public static SettingsDemo AppShortcuts() => new(new HoldStage());

    public static SettingsDemo SnippetExpand() => new(new ExpandStage());

    /// <summary>120 高、横向撑满。</summary>
    public FrameworkElement View => _stage.View;

    /// <summary>打开这一页时演一遍（平滑滚动：滚动 + 设了的几条边；另两块演一遍那一段）。</summary>
    public void PlayTour() => Play(_stage.Tour());

    /// <summary>指针停在相关的那一行上：一直轮着演这一段。</summary>
    public void Hover(string scene)
    {
        _leaving?.Cancel();
        // 自己去停一行了：打开时那一轮不用再演完
        _request = null;
        if (_hovered == scene)
        {
            // 离开不到 0.3 s 又回来：接着演，不从头来
            return;
        }

        _hovered = scene;
        Restart();
    }

    /// <summary>离开那一行：0.3 s 后回静止帧（期间进了别的行就不回）。</summary>
    public async void Leave(string scene)
    {
        _leaving?.Cancel();
        var leaving = new CancellationTokenSource();
        _leaving = leaving;
        try
        {
            await Task.Delay(300, leaving.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_hovered != scene)
        {
            return;
        }

        _hovered = null;
        Restart();
    }

    /// <summary>改了一项：照新设置演一遍；正停在这一段上就从头演。</summary>
    public void Changed(string scene)
    {
        if (_hovered == scene)
        {
            Restart();
            return;
        }

        Play([scene]);
    }

    /// <summary>设置窗进出前台：退到后面摆静止帧（停在哪一段就摆哪一段的），回来接着演停着的那一行 / 没演完的那一轮。</summary>
    public void ActiveChanged()
    {
        if (Live == _live)
        {
            return;
        }

        Restart();
    }

    /// <summary>离开这一页：停下所有计时、回静止帧。</summary>
    public void Stop()
    {
        _run?.Cancel();
        _run = null;
        _leaving?.Cancel();
        _leaving = null;
        _hovered = null;
        _request = null;
        _stage.Still(_stage.Rest);
    }

    private void Play(string[] scenes)
    {
        _request = scenes;
        Restart();
    }

    private void Restart()
    {
        _live = Live;
        _run?.Cancel();
        var run = new CancellationTokenSource();
        _run = run;
        _ = Run(run.Token);
    }

    /// <summary>停着的行一直轮着演，要演的那一轮演完回静止帧；都没有、或系统关了动画效果，摆（第一段的）静止帧。</summary>
    private async Task Run(CancellationToken token)
    {
        var scenes = _hovered is { } hovered ? new[] { hovered } : _request ?? Array.Empty<string>();
        var loops = _hovered is not null;
        // 设置窗在后台：先摆静止帧，要演的那一轮留着（_request 不清），回到前台 ActiveChanged 再演
        if (scenes.Length == 0 || Motion.Reduced || !_live)
        {
            _stage.Still(scenes.Length > 0 ? scenes[0] : _stage.Rest);
            return;
        }

        try
        {
            do
            {
                foreach (var scene in scenes)
                {
                    await _stage.Cycle(scene, token);
                }
            }
            while (loops);
        }
        catch (OperationCanceledException)
        {
            // 换了一轮（停到别的行、改了设置、离开了这一页）：画面交给新的那一轮，这里一下都别再动
            return;
        }

        _request = null;
        _stage.Still(_stage.Rest);
    }

    // ---- 三块舞台共用的

    /// <summary>
    /// 一块舞台：外框（左边 Device + 下面一行字，右边 Desk 一小块屏幕）在这里搭好，子类往 Device、Desk 里摆自己的东西；
    /// Still 摆某一段的静止帧，Cycle 演那一段一轮（被取消时 Task.Delay 抛 OperationCanceledException，后面的一步都不做）。
    /// </summary>
    private abstract class Stage
    {
        /// <summary>下面那行字最宽多少（mac 可用宽 220）。</summary>
        private const double CaptionWidth = 220;

        protected readonly TextBlock Caption = Hide(new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            MaxLines = 1,
            TextWrapping = TextWrapping.NoWrap,
            // 放不下时 Say 自己截中间；这里截末尾只是兜底（量出来的宽和排版差一点点时）
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = CaptionWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        /// <summary>量字宽用的（和 Caption 一样的字号，不进可视树）。</summary>
        private readonly TextBlock _measure = new() { FontSize = Theme.FontSize("Kitty.FontSize.Label"), TextWrapping = TextWrapping.NoWrap };

        protected Stage()
        {
            Device = new Grid { Height = 88, HorizontalAlignment = HorizontalAlignment.Center };

            // 一小块屏幕：壁纸（同设置里的缩略图、页头预览）、底边 7 高的任务栏、一扇摆着的窗口；圆角 7 裁掉
            var dark = Theme.EffectiveTheme == ElementTheme.Dark;
            var (top, bottom) = Thumbnails.Wallpaper(dark);
            var wallpaper = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            wallpaper.GradientStops.Add(new GradientStop { Offset = 0, Color = top });
            wallpaper.GradientStops.Add(new GradientStop { Offset = 1, Color = bottom });
            Desk = new Grid { Background = wallpaper, Margin = new Thickness(0, 8, 8, 8) };
            Grid.SetColumn(Desk, 1);
            Desk.Children.Add(new Border
            {
                Height = 7,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = new SolidColorBrush(dark ? Theme.Argb(89, 0, 0, 0) : Theme.Argb(89, 255, 255, 255)),
            });
            Window = Thumbnails.Block(150, 58, 4);
            Window.HorizontalAlignment = HorizontalAlignment.Left;
            Window.VerticalAlignment = VerticalAlignment.Top;
            Window.Margin = new Thickness(16, 18, 0, 0);
            Desk.Children.Add(Window);
            // Border / Grid 不裁子元素：合成层按圆角裁（同 ServiceTile）
            Desk.SizeChanged += (_, args) =>
            {
                var visual = ElementCompositionPreview.GetElementVisual(Desk);
                var geometry = visual.Compositor.CreateRoundedRectangleGeometry();
                geometry.Size = new Vector2((float)args.NewSize.Width, (float)args.NewSize.Height);
                geometry.CornerRadius = new Vector2(7, 7);
                visual.Clip = visual.Compositor.CreateGeometricClip(geometry);
            };

            var left = new StackPanel
            {
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { Device, Caption },
            };
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            columns.Children.Add(left);
            columns.Children.Add(Desk);
            View = new Border
            {
                Height = 120,
                CornerRadius = Theme.Corner("Kitty.Corner.Card"),
                Background = Theme.CardBackground(),
                BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Child = columns,
            };
        }

        public FrameworkElement View { get; }

        /// <summary>没停在行上、演完一轮时摆的那一段。</summary>
        public abstract string Rest { get; }

        /// <summary>打开这一页演的几段。</summary>
        public virtual string[] Tour() => [Rest];

        public abstract void Still(string scene);

        /// <summary>照现在这一帧一下子重摆（舞台进可视树时）。</summary>
        public abstract void Redraw();

        public abstract Task Cycle(string scene, CancellationToken token);

        /// <summary>左边手上的东西（88 高）。</summary>
        protected Grid Device { get; }

        /// <summary>右边那一小块屏幕。</summary>
        protected Grid Desk { get; }

        /// <summary>屏幕上摆着的那扇窗口（用不着的舞台自己藏）。</summary>
        protected Border Window { get; }

        /// <summary>「手势 → 做什么」；关着的写成灰字「手势 · 关着」。</summary>
        protected void Say(string title, string? result)
        {
            Caption.Text = TrimMiddle(result is null ? T("{0} · 关着", title) : $"{title} → {result}");
            Caption.Foreground = result is null ? Theme.SecondaryText() : Theme.PrimaryText();
        }

        /// <summary>放不下 220 时截中间（mac .truncationMode(.middle)，L584）：二分出最多能留几个字，前半 + 「…」+ 后半。</summary>
        private string TrimMiddle(string text)
        {
            if (Fits(text))
            {
                return text;
            }

            var low = 0;
            var high = text.Length - 1;
            while (low < high)
            {
                var keep = (low + high + 1) / 2;
                if (Fits(Join(keep)))
                {
                    low = keep;
                }
                else
                {
                    high = keep - 1;
                }
            }

            return Join(low);

            string Join(int keep)
            {
                var head = (keep + 1) / 2;
                return string.Concat(text.AsSpan(0, head), "…", text.AsSpan(text.Length - (keep - head)));
            }

            bool Fits(string candidate)
            {
                _measure.Text = candidate;
                _measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
                return _measure.DesiredSize.Width <= CaptionWidth;
            }
        }
    }

    /// <summary>主要文字色压到 alpha（mac 的 Color.primary.opacity）：浅色是黑、深色是白。</summary>
    private static SolidColorBrush Ink(byte alpha)
        => new(Theme.EffectiveTheme == ElementTheme.Dark ? Theme.Argb(alpha, 255, 255, 255) : Theme.Argb(alpha, 0, 0, 0));

    /// <summary>键帽的面（mac controlColor）。</summary>
    private static SolidColorBrush KeyFace() => new(Theme.Value(0xFFFFFF, 0x48484A));

    private static SolidColorBrush Accent() => new(Theme.AccentColor);

    /// <summary>读屏整块藏起来：外框设了 Raw 里面的字照样会被读到，有字的一样一样也设上。</summary>
    private static TElement Hide<TElement>(TElement element) where TElement : UIElement
    {
        AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);
        return element;
    }

    private static Task Wait(int milliseconds, CancellationToken token) => Task.Delay(milliseconds, token);

    // ---- 合成器上的几样动（照 Motion 的写法；ease 是 null 时一下子摆好、停掉还在跑的那一段：静止帧、每一轮开头）

    /// <summary>一段贝塞尔缓动（SwiftUI 的 easeOut / easeInOut）。</summary>
    private readonly record struct Ease(double Seconds, Vector2 First, Vector2 Second)
    {
        public static Ease Out(double seconds) => new(seconds, Vector2.Zero, new Vector2(0.58f, 1));

        public static Ease InOut(double seconds) => new(seconds, new Vector2(0.42f, 0), new Vector2(0.58f, 1));

        public TimeSpan Span => TimeSpan.FromSeconds(Math.Max(0.001, Seconds));

        public CompositionEasingFunction Function(Compositor compositor) => compositor.CreateCubicBezierEasingFunction(First, Second);
    }

    /// <summary>mac Curve.fadeIn：东西出现。</summary>
    private static Ease FadeIn => Ease.Out(MotionCurves.FadeInSeconds);

    /// <summary>mac Curve.hover：收起、按下变暗。</summary>
    private static Ease FadeOut => Ease.Out(MotionCurves.FadeOutSeconds);

    private static readonly SpringSpec Snap = MotionCurves.Of(MotionCurve.Snap) ?? new SpringSpec(0.16, 0.15);

    private static readonly SpringSpec Settle = MotionCurves.Of(MotionCurve.Settle) ?? new SpringSpec(0.24, 0);

    /// <summary>显出来 / 藏起来（透明度 1 / 0）。</summary>
    private static void Fade(FrameworkElement element, bool shown, Ease? ease) => Ready(element, visual =>
    {
        var to = shown ? 1f : 0f;
        if (ease is not { } curve)
        {
            visual.StopAnimation("Opacity");
            visual.Opacity = to;
            return;
        }

        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, to, curve.Function(visual.Compositor));
        fade.Duration = curve.Span;
        visual.StartAnimation("Opacity", fade);
    });

    /// <summary>挪到 to（Translation，DIP）：ease 缓动 / spring 弹簧（照 Motion.CurveTo），都没给时一下子摆好。</summary>
    private static void Shift(FrameworkElement element, Vector2 to, Ease? ease = null, SpringSpec? spring = null) => Ready(element, visual =>
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var target = new Vector3(to, 0);
        if (spring is { } curve)
        {
            visual.StartAnimation("Translation", Motion.CurveTo(visual.Compositor, target, curve));
        }
        else if (ease is { } glide)
        {
            var move = visual.Compositor.CreateVector3KeyFrameAnimation();
            move.InsertKeyFrame(1f, target, glide.Function(visual.Compositor));
            move.Duration = glide.Span;
            visual.StartAnimation("Translation", move);
        }
        else
        {
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", target);
        }
    });

    /// <summary>
    /// 从左边涨到 level 那么长（横向缩放，左边不动）；spring 是 null 时直接摆好。
    /// ponytail: 缩放会把两头的圆角也压扁一点，4 高的条看不出；要讲究就改成动宽度。
    /// </summary>
    private static void Stretch(FrameworkElement element, float level, SpringSpec? spring) => Ready(element, visual =>
    {
        visual.CenterPoint = Vector3.Zero;
        var target = new Vector3(level, 1, 1);
        if (spring is not { } curve)
        {
            visual.StopAnimation("Scale");
            visual.Scale = target;
            return;
        }

        visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, target, curve));
    });

    /// <summary>
    /// 合成器上摆一样东西。还没进可视树（XamlRoot 是 null）时不做：舞台 Loaded 时 Redraw 照现在这一帧整个重摆。
    /// 不像 Motion.WhenReady 那样排到各自的 Loaded：SizeChanged 比 Loaded 先到，排着的旧值会盖掉刚摆好的新值（指针回到左上角）。
    /// </summary>
    private static void Ready(FrameworkElement element, Action<Visual> apply)
    {
        if (element.XamlRoot is null)
        {
            return;
        }

        try
        {
            apply(ElementCompositionPreview.GetElementVisual(element));
        }
        catch (Exception ex)
        {
            Log.Warn($"demo.motion-failed {ex.GetType().Name}");
        }
    }

    // ---- 平滑滚动

    /// <summary>
    /// 两段：滚动（一只鼠标往下拨三格，右边一扇窗口里一列内容先一格一跳、再滑过去），和屏幕边上拨滚轮（指针推到那条边上、边亮、
    /// 亮度 / 音量条一格一档地涨；关着的边灰字）。
    /// </summary>
    private sealed class ScrollStage : Stage
    {
        /// <summary>内容画多少行（最远一格 300% × 三格也滚不到头）。</summary>
        private const int Rows = 36;

        /// <summary>真的一行 40 DIP，缩到小窗口里按这个比例。</summary>
        private const double Scale = 0.3;

        private static readonly double[] RowWidths = [150, 120, 160, 100, 140];

        private static readonly (string Scene, ScreenEdge Edge)[] Edges =
        [
            ("edge:left", ScreenEdge.Left), ("edge:right", ScreenEdge.Right), ("edge:top", ScreenEdge.Top), ("edge:bottom", ScreenEdge.Bottom),
        ];

        /// <summary>屏幕边那一段指针从哪儿出发（归一化）。</summary>
        private static readonly Vector2 Start = new(0.6f, 0.6f);

        private readonly StackPanel _stripes;
        private readonly FontIcon _chevron;
        private readonly Grid _scrollArea;
        private readonly StackPanel _rows;
        private readonly Border _glow;
        private readonly Border _level;
        private readonly FontIcon _levelIcon;
        private readonly Border _fill;
        private readonly FrameworkElement _pointer;
        private string _shown = "scroll";
        private ScrollFrame _frame;
        private Vector2 _pointerAt;

        public ScrollStage()
        {
            // 鼠标：左右两键之间一道缝，滚轮上三道纹按拨了几格挪，拨着的时候一个强调色的箭头指着拨的方向
            var mouse = new Grid { Width = 48, Height = 76, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            mouse.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(22),
                Background = Ink(10),
                BorderBrush = Theme.TertiaryText(),
                BorderThickness = new Thickness(1.5),
            });
            mouse.Children.Add(new Rectangle
            {
                Width = 1,
                Height = 26,
                Fill = Theme.TertiaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
            });
            var fingerLine = new SolidColorBrush(Theme.Value(0x8C919C, 0xC4C7CF));
            _stripes = new StackPanel { Spacing = 2.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (var stripe = 0; stripe < 3; stripe++)
            {
                _stripes.Children.Add(new Rectangle { Width = 3, Height = 1, Fill = fingerLine, Opacity = 0.7 });
            }

            mouse.Children.Add(new Grid
            {
                Width = 7,
                Height = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 9, 0, 0),
                Children =
                {
                    new Border
                    {
                        CornerRadius = new CornerRadius(3.5),
                        Background = new SolidColorBrush(Theme.Value(0xD4D6DB, 0x8C8F99)),
                        BorderBrush = fingerLine,
                        BorderThickness = new Thickness(1),
                    },
                    _stripes,
                },
            });
            _chevron = Hide(new FontIcon
            {
                FontSize = 9,
                Foreground = Accent(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
            });
            mouse.Children.Add(_chevron);
            Device.Children.Add(mouse);

            // 滚动那一段：一扇窗口（横向占 72%、上下让出任务栏）里一列内容；内容放在 Canvas 里不受窗口高度限制，Canvas 按自己的边裁
            _rows = new StackPanel { Spacing = 6, Padding = new Thickness(10) };
            for (var row = 0; row < Rows; row++)
            {
                _rows.Children.Add(new Border
                {
                    Width = RowWidths[row % RowWidths.Length],
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = new SolidColorBrush(Theme.Argb((byte)(row % 5 == 0 ? 56 : 31), 0, 0, 0)),
                });
            }

            var rowsHost = new Canvas { Children = { _rows } };
            var rowsVisual = ElementCompositionPreview.GetElementVisual(rowsHost);
            rowsVisual.Clip = rowsVisual.Compositor.CreateInsetClip();
            var window = Thumbnails.Block(double.NaN, double.NaN, 5);
            window.Margin = new Thickness(0, 12, 0, 14);
            window.Child = rowsHost;
            Grid.SetColumn(window, 1);
            _scrollArea = new Grid();
            foreach (var share in new[] { 14, 72, 14 })
            {
                _scrollArea.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            }

            _scrollArea.Children.Add(window);
            Desk.Children.Add(_scrollArea);

            // 屏幕边那一段：那条边亮起来，顶上一条亮度 / 音量（黑底胶囊，左边符号、右边一格格涨的条）
            _glow = new Border { Background = new SolidColorBrush(Theme.AccentColor) { Opacity = 0.7 } };
            Desk.Children.Add(_glow);
            var white = new SolidColorBrush(Theme.ToColor(0xFFFFFF));
            _levelIcon = Hide(new FontIcon { FontSize = 9, Width = 14, Foreground = white });
            _fill = new Border { CornerRadius = new CornerRadius(2), Background = white };
            _level = new Border
            {
                Width = 150,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 0, 10, 0),
                Background = new SolidColorBrush(Theme.ToColor(0x000000)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 9, 0, 0),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        _levelIcon,
                        new Grid
                        {
                            Width = 109,
                            Height = 4,
                            VerticalAlignment = VerticalAlignment.Center,
                            Children =
                            {
                                new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Theme.Argb(64, 255, 255, 255)) },
                                _fill,
                            },
                        },
                    },
                },
            };
            Desk.Children.Add(_level);

            _pointer = Hide(Thumbnails.Cursor(1.5));
            _pointer.HorizontalAlignment = HorizontalAlignment.Left;
            _pointer.VerticalAlignment = VerticalAlignment.Top;
            Desk.Children.Add(_pointer);
            // 指针的位置按屏幕大小算：大小定下来（第一次排版、窗口拉宽）时重新摆
            Desk.SizeChanged += (_, _) => PlacePointer(_pointerAt, null);
        }

        public override string Rest => "scroll";

        /// <summary>滚动，再演设了的几条边。</summary>
        public override string[] Tour()
            => [Rest, .. Edges.Where(each => EffectOf(each.Edge) != EdgeEffect.Off).Select(each => each.Scene)];

        /// <summary>滚动拨完三格（平滑之后）；指针顶在边上、条涨上去。</summary>
        public override void Still(string scene)
        {
            Show(scene);
            Render(EdgeOf(scene) is null
                ? new ScrollFrame { Notches = 3, Smoothed = true }
                : new ScrollFrame { Notches = 4, Travel = true, Glow = true, Result = true }, animate: false);
        }

        public override void Redraw()
        {
            Show(_shown);
            Render(_frame, animate: false);
        }

        /// <summary>
        /// 一轮。滚动：系统原来一格一跳拨三格 → 停一下、回到顶 → 平滑之后再拨三格 → 停一会儿。
        /// 屏幕边：指针挪到边上 → 边亮 → 滚轮往前拨几格、条一格一档地涨 → 停一会儿收掉。
        /// </summary>
        public override async Task Cycle(string scene, CancellationToken token)
        {
            Show(scene);
            Render(default, animate: false);
            await Wait(300, token);
            if (EdgeOf(scene) is null)
            {
                foreach (var smoothed in new[] { false, true })
                {
                    Render(new ScrollFrame { Smoothed = smoothed }, animate: false);
                    await Wait(400, token);
                    for (var notch = 1; notch <= 3; notch++)
                    {
                        Render(_frame with { Notches = notch }, animate: true);
                        // 拨一格隔多久（手指一下一下拨的节奏）
                        await Wait(260, token);
                    }

                    await Wait(1200, token);
                }
            }
            else
            {
                Render(_frame with { Travel = true }, animate: true);
                await Wait(800, token);
                Render(_frame with { Glow = true }, animate: true);
                await Wait(250, token);
                for (var notch = 1; notch <= 4; notch++)
                {
                    Render(_frame with { Notches = notch, Result = true }, animate: true);
                    await Wait(320, token);
                }

                await Wait(1400, token);
                Render(_frame with { Result = false, Glow = false }, animate: true);
            }

            await Wait(600, token);
        }

        private static ScreenEdge? EdgeOf(string scene)
        {
            foreach (var (name, edge) in Edges)
            {
                if (name == scene)
                {
                    return edge;
                }
            }

            return null;
        }

        /// <summary>换一段：滚动摆窗口里那一列，屏幕边摆那扇窗口、那条边、亮度 / 音量条。</summary>
        private void Show(string scene)
        {
            _shown = scene;
            var edge = EdgeOf(scene);
            _scrollArea.Visibility = edge is null ? Visibility.Visible : Visibility.Collapsed;
            Window.Visibility = edge is null ? Visibility.Collapsed : Visibility.Visible;
            // 拨的方向：滚动往下拨，屏幕边往前拨
            _chevron.Glyph = edge is null ? Glyphs.ChevronDown : Glyphs.ChevronUp;
            _chevron.Margin = new Thickness(0, edge is null ? 28 : -12, 0, 0);
            if (edge is not { } side)
            {
                _glow.Visibility = Visibility.Collapsed;
                _level.Visibility = Visibility.Collapsed;
                PlacePointer(new Vector2(0.5f, 0.58f), null);
                return;
            }

            var vertical = side is ScreenEdge.Left or ScreenEdge.Right;
            _glow.Visibility = Visibility.Visible;
            _glow.Width = vertical ? 3 : double.NaN;
            _glow.Height = vertical ? double.NaN : 3;
            _glow.HorizontalAlignment = side switch
            {
                ScreenEdge.Left => HorizontalAlignment.Left,
                ScreenEdge.Right => HorizontalAlignment.Right,
                _ => HorizontalAlignment.Stretch,
            };
            _glow.VerticalAlignment = side switch
            {
                ScreenEdge.Top => VerticalAlignment.Top,
                ScreenEdge.Bottom => VerticalAlignment.Bottom,
                _ => VerticalAlignment.Stretch,
            };
            var effect = EffectOf(side);
            _level.Visibility = effect == EdgeEffect.Off ? Visibility.Collapsed : Visibility.Visible;
            _levelIcon.Glyph = effect == EdgeEffect.Brightness ? Glyphs.Brightness : Glyphs.Volume;
        }

        /// <summary>摆成 next：animate 时只动变了的几样、各用各的曲线（mac 挂在各部件上的 .animation），否则全部一下子摆好。</summary>
        private void Render(ScrollFrame next, bool animate)
        {
            var last = _frame;
            _frame = next;
            var settings = SmoothScrollHost.ReadSettings(SettingsService.Current);
            var edge = EdgeOf(_shown);
            var down = edge is null;

            // 「往下拨三格 → 平滑之后」「右边拨滚轮 → 音量」；关着的灰字
            if (edge is { } side)
            {
                Say(EdgeTitle(side), EffectOf(side) switch
                {
                    EdgeEffect.Brightness => T("亮度"),
                    EdgeEffect.Volume => T("音量"),
                    _ => null,
                });
            }
            else
            {
                Say(T("往下拨三格"), !next.Smoothed ? T("系统原来") : settings.Smooths ? T("平滑之后") : null);
            }

            // 鼠标：纹按拨了几格挪，拨着的时候箭头亮着
            if (!animate || next.Notches != last.Notches)
            {
                Shift(_stripes, new Vector2(0, next.Notches % 2 * (down ? 1.75f : -1.75f)), spring: animate ? Snap : null);
            }

            bool Rolling(ScrollFrame frame) => frame.Notches > 0 && (frame.Result || down);
            if (!animate || Rolling(next) != Rolling(last))
            {
                Fade(_chevron, Rolling(next), animate ? FadeIn : null);
            }

            if (edge is not { } target)
            {
                // 系统原来一下子跳过去，平滑之后滑过去（3τ 滑完九成五，先快后慢）
                if (!animate || next.Notches != last.Notches)
                {
                    var y = (float)RowsY(next.Notches, settings);
                    Shift(_rows, new Vector2(0, y), ease: animate && next.Smoothed && settings.Smooths ? Ease.Out(settings.Tau * 3) : null);
                }

                return;
            }

            if (!animate || next.Travel != last.Travel)
            {
                PlacePointer(next.Travel ? Target(target) : Start, animate ? Ease.InOut(0.8) : null);
            }

            if (!animate || next.Glow != last.Glow)
            {
                Fade(_glow, next.Glow, animate ? FadeIn : null);
            }

            if (!animate || next.Notches != last.Notches)
            {
                Stretch(_fill, 0.35f + 0.12f * next.Notches, animate ? Settle : null);
            }

            if (!animate || next.Result != last.Result)
            {
                Fade(_level, next.Result, animate ? next.Result ? FadeIn : FadeOut : null);
            }
        }

        /// <summary>
        /// 内容往上 / 往下走了多远：拨一格走「滚动距离」那么远（一行 40 × 百分比，缩到小窗口里）；往下拨内容往上走，上下反向时反过来。
        /// 往上翻时内容从中间开始，两边都有得走。
        /// </summary>
        private static double RowsY(int notches, ScrollSettings settings)
        {
            var step = settings.UnitsPerNotch / ScrollSmoothing.Notch * 40 * Scale;
            return notches * step * (settings.ReverseVertical ? 1 : -1) - Rows * 6;
        }

        /// <summary>指针摆到 at（归一化的屏幕位置）；ease 是 null、屏幕还没排版时一下子摆好。</summary>
        private void PlacePointer(Vector2 at, Ease? ease)
        {
            _pointerAt = at;
            // 指针的中心摆到落点上（mac .position；指针 9 × 13.5）：落点 Target 是照中心定的
            var to = at * new Vector2((float)Desk.ActualWidth, (float)Desk.ActualHeight) - new Vector2(4.5f, 6.75f);
            Shift(_pointer, to, ease: Desk.ActualWidth > 0 ? ease : null);
        }

        /// <summary>
        /// 那条边设的什么（同设置页的下拉：这台电脑一块能调亮度的屏都没有时，存着的「亮度」算关，钩子也不认它）。
        /// </summary>
        private static EdgeEffect EffectOf(ScreenEdge edge)
        {
            var effect = SmoothScrollHost.Effect(edge);
            return effect == EdgeEffect.Brightness && Brightness.Supported == false ? EdgeEffect.Off : effect;
        }

        /// <summary>指针顶到那条边上的位置（归一化；箭头的尖在左上，往里让一点）。</summary>
        private static Vector2 Target(ScreenEdge edge) => edge switch
        {
            ScreenEdge.Left => new Vector2(0.02f, 0.62f),
            ScreenEdge.Right => new Vector2(0.985f, 0.62f),
            ScreenEdge.Top => new Vector2(0.84f, 0.06f),
            _ => new Vector2(0.62f, 0.95f),
        };

        private static string EdgeTitle(ScreenEdge edge) => edge switch
        {
            ScreenEdge.Left => T("左边拨滚轮"),
            ScreenEdge.Right => T("右边拨滚轮"),
            ScreenEdge.Top => T("上边拨滚轮"),
            _ => T("下边拨滚轮"),
        };

        /// <summary>舞台上此刻的样子（mac SmoothScrollDemoFrame）。</summary>
        private readonly record struct ScrollFrame
        {
            /// <summary>滚轮拨了几格（滚动：内容跟着走几格；屏幕边：条涨几格）。</summary>
            public int Notches { get; init; }

            /// <summary>滚动的第二段：平滑之后。</summary>
            public bool Smoothed { get; init; }

            /// <summary>屏幕边：指针挪到边上了、那条边亮着、条出来了。</summary>
            public bool Travel { get; init; }

            public bool Glow { get; init; }

            public bool Result { get; init; }
        }
    }

    // ---- App 快捷键

    /// <summary>
    /// 一段：一排修饰键，设的那个按下去、外面一圈走满「按住多久」，右边那扇窗口上浮出它的菜单快捷键面板（按菜单分组的几行，
    /// 名字画成灰条、键照写）；停一会儿松手，面板收起。关着「按住一个键叫出来」时照样演，字是灰的「· 关着」。
    /// </summary>
    private sealed class HoldStage : Stage
    {
        private const double KeyWidth = 44;

        /// <summary>键的先后同设置页的下拉。</summary>
        private static readonly HoldKey[] Keys = HoldKeys.All.ToArray();

        private readonly (Border Face, Border Dim)[] _keys;
        private readonly ShapeVisual _ring;
        private readonly CompositionRoundedRectangleGeometry _ringGeometry;
        private readonly Border _panel;
        private HoldFrame _frame;

        public HoldStage()
        {
            // 一排键帽：底下垫一条影子，按下去面沉 1.5、盖住影子、变暗
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _keys = new (Border, Border)[Keys.Length];
            for (var index = 0; index < Keys.Length; index++)
            {
                var dim = new Border { CornerRadius = new CornerRadius(6), Background = Ink(28) };
                var face = new Border
                {
                    Height = 28,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = new CornerRadius(6),
                    Background = KeyFace(),
                    BorderBrush = Theme.TertiaryText(),
                    BorderThickness = new Thickness(0.5),
                    Child = new Grid
                    {
                        Children =
                        {
                            dim,
                            Hide(new TextBlock
                            {
                                Text = HoldKeys.Name(Keys[index]),
                                FontSize = 12,
                                Foreground = Theme.PrimaryText(),
                                HorizontalAlignment = HorizontalAlignment.Center,
                                VerticalAlignment = VerticalAlignment.Center,
                            }),
                        },
                    },
                };
                row.Children.Add(new Grid
                {
                    Width = KeyWidth,
                    Height = 30,
                    Children =
                    {
                        new Border
                        {
                            Height = 28,
                            VerticalAlignment = VerticalAlignment.Top,
                            Margin = new Thickness(0, 1.5, 0, 0),
                            CornerRadius = new CornerRadius(6),
                            Background = new SolidColorBrush(Theme.Argb(64, 0, 0, 0)),
                        },
                        face,
                    },
                });
                _keys[index] = (face, dim);
            }

            Device.Children.Add(row);

            // 外面一圈：键帽往外 4、圆角 9、强调色 2 粗、圆头；挂在这一排上，按设的是哪个键挪过去，走多少用 TrimEnd
            var compositor = ElementCompositionPreview.GetElementVisual(row).Compositor;
            _ringGeometry = compositor.CreateRoundedRectangleGeometry();
            _ringGeometry.Size = new Vector2((float)KeyWidth + 8, 36);
            _ringGeometry.Offset = Vector2.One;
            _ringGeometry.CornerRadius = new Vector2(9, 9);
            var stroke = compositor.CreateSpriteShape(_ringGeometry);
            stroke.StrokeBrush = compositor.CreateColorBrush(Theme.AccentColor);
            stroke.StrokeThickness = 2;
            stroke.StrokeStartCap = CompositionStrokeCap.Round;
            stroke.StrokeEndCap = CompositionStrokeCap.Round;
            _ring = compositor.CreateShapeVisual();
            _ring.Size = new Vector2((float)KeyWidth + 10, 38);
            _ring.Shapes.Add(stroke);
            ElementCompositionPreview.SetElementChildVisual(row, _ring);

            // 快捷键面板：按菜单分两组，每行一个灰条（名字）+ 照写的键；往上让一点，别压着任务栏
            var lines = new StackPanel { Spacing = 4 };
            // 名字条的宽同 mac：[62, 48, 56][组合字数 % 3]，四行算出来是 56、62 / 56、56
            double[] widths = [56, 62, 56, 56];
            var line = 0;
            foreach (var group in new[] { new[] { "Ctrl+T", "Ctrl+Shift+W" }, new[] { "Ctrl+F", "Ctrl+G" } })
            {
                lines.Children.Add(new Border
                {
                    Width = 26,
                    Height = 4,
                    CornerRadius = new CornerRadius(2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Background = new SolidColorBrush(Theme.Argb(64, 0, 0, 0)),
                });
                foreach (var combo in group)
                {
                    lines.Children.Add(new Grid
                    {
                        Children =
                        {
                            new Border
                            {
                                Width = widths[line++ % widths.Length],
                                Height = 4,
                                CornerRadius = new CornerRadius(2),
                                HorizontalAlignment = HorizontalAlignment.Left,
                                VerticalAlignment = VerticalAlignment.Center,
                                Background = new SolidColorBrush(Theme.Argb(36, 0, 0, 0)),
                            },
                            Hide(new TextBlock
                            {
                                Text = combo,
                                FontSize = 8,
                                FontWeight = FontWeights.Medium,
                                Foreground = new SolidColorBrush(Theme.Argb(153, 0, 0, 0)),
                                HorizontalAlignment = HorizontalAlignment.Right,
                            }),
                        },
                    });
                }
            }

            _panel = Thumbnails.Block(150, double.NaN, 7);
            _panel.Padding = new Thickness(8);
            _panel.HorizontalAlignment = HorizontalAlignment.Center;
            _panel.VerticalAlignment = VerticalAlignment.Center;
            _panel.Margin = new Thickness(20, 0, 0, 6);
            _panel.Child = lines;
            Desk.Children.Add(_panel);
        }

        public override string Rest => "hold";

        /// <summary>键按着、圈走满、面板在。</summary>
        public override void Still(string scene) => Render(new HoldFrame { Pressed = true, Ring = true, Panel = true }, animate: false);

        public override void Redraw() => Render(_frame, animate: false);

        /// <summary>一轮：键按下、圈走满「按住多久」→ 面板浮出来 → 停一会儿松手、面板收起。</summary>
        public override async Task Cycle(string scene, CancellationToken token)
        {
            var delay = HoldKeys.Delay(SettingsService.Current.AppShortcutsDelay);
            Render(default, animate: false);
            await Wait(500, token);
            Render(_frame with { Pressed = true, Ring = true }, animate: true);
            await Wait(delay, token);
            Render(_frame with { Panel = true }, animate: true);
            await Wait(1600, token);
            Render(default, animate: true);
            await Wait(800, token);
        }

        private void Render(HoldFrame next, bool animate)
        {
            var last = _frame;
            _frame = next;
            var settings = SettingsService.Current;
            var key = HoldKeys.Parse(settings.AppShortcutsHoldKey);
            var delay = HoldKeys.Delay(settings.AppShortcutsDelay);
            // 「按住 Ctrl 1 秒 → 这个程序的快捷键」；关着的灰字
            Say(T("按住 {0} {1}", HoldKeys.Name(key), Seconds(delay)), settings.AppShortcutsHold ? T("这个程序的快捷键") : null);

            for (var index = 0; index < _keys.Length; index++)
            {
                var held = next.Pressed && Keys[index] == key;
                var wasHeld = last.Pressed && Keys[index] == key;
                if (!animate || held != wasHeld)
                {
                    Shift(_keys[index].Face, new Vector2(0, held ? 1.5f : 0), spring: animate ? Snap : null);
                    // 变暗和沉下去同一拍（mac 底色、影子、下沉都走 snap 0.16 s）
                    Fade(_keys[index].Dim, held, animate ? Ease.Out(0.16) : null);
                }
            }

            _ring.Offset = new Vector3((float)(Math.Max(0, Array.IndexOf(Keys, key)) * (KeyWidth + 6) - 5), -5, 0);
            if (!animate || next.Ring != last.Ring)
            {
                Ring(next.Ring, animate ? delay / 1000.0 : 0);
            }

            if (!animate || next.Panel != last.Panel)
            {
                Fade(_panel, next.Panel, animate ? next.Panel ? FadeIn : FadeOut : null);
            }
        }

        /// <summary>圈：full 时走满（seconds 秒、线性，同按住多久；0 = 一下子满），否则一下子收回去。</summary>
        private void Ring(bool full, double seconds)
        {
            _ringGeometry.StopAnimation("TrimEnd");
            _ring.IsVisible = full;
            if (!full || seconds <= 0)
            {
                _ringGeometry.TrimEnd = full ? 1 : 0;
                return;
            }

            var compositor = _ring.Compositor;
            var sweep = compositor.CreateScalarKeyFrameAnimation();
            sweep.InsertKeyFrame(0f, 0f);
            sweep.InsertKeyFrame(1f, 1f, compositor.CreateLinearEasingFunction());
            sweep.Duration = TimeSpan.FromSeconds(seconds);
            _ringGeometry.StartAnimation("TrimEnd", sweep);
        }

        /// <summary>「0.6 秒」「1 秒」「2 秒」（同设置页的「按住多久」）。</summary>
        private static string Seconds(int milliseconds)
            => milliseconds % 1000 == 0 ? T("{0} 秒", milliseconds / 1000) : T("{0:0.#} 秒", milliseconds / 1000.0);

        /// <summary>舞台上此刻的样子（mac AppShortcutsDemoFrame）：那个键按着、那一圈走着 / 满了、面板出来了。</summary>
        private readonly record struct HoldFrame
        {
            public bool Pressed { get; init; }

            public bool Ring { get; init; }

            public bool Panel { get; init; }
        }
    }

    // ---- 片段

    /// <summary>
    /// 一段：左边一小块键盘，打的那个键亮一下；右边一扇文档窗口里一个字一个字打出关键词，打完最后一个字那一下整段换成片段的内容、
    /// 淡淡闪一下（同真的：打完关键词的最后一个字就展开）。开关关着时照样演到打完，不换，字是灰的「· 关着」。
    /// </summary>
    private sealed class ExpandStage : Stage
    {
        /// <summary>摆出来的关键词（不翻：关键词就是打的字）。</summary>
        private const string Keyword = ";addr";

        /// <summary>键盘上摆哪几个键（关键词的几个字在里面）。</summary>
        private static readonly char[] Keys = [';', 'q', 'w', 'e', 'r', 'a', 's', 'd', 'f', 'g'];

        private readonly (char Key, Border Cap, TextBlock Label)[] _caps;
        private readonly TextBlock _typed;
        private readonly Border _flash;
        private readonly SolidColorBrush _accent = Accent();
        private readonly SolidColorBrush _onAccent = new(Theme.OnAccentColor);
        private readonly SolidColorBrush _face = KeyFace();
        private readonly Brush _secondary = Theme.SecondaryText();
        private ExpandFrame _frame;

        public ExpandStage()
        {
            // 两排小键帽，正打的那个变强调色（换色走 0.1 s，mac hover 曲线，L687）
            var keyboard = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _caps = new (char, Border, TextBlock)[Keys.Length];
            for (var row = 0; row < 2; row++)
            {
                var keyRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                for (var column = 0; column < 5; column++)
                {
                    var index = row * 5 + column;
                    var label = Hide(new TextBlock
                    {
                        Text = Keys[index].ToString(),
                        FontSize = 10,
                        FontWeight = FontWeights.Medium,
                        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                    var cap = new Border
                    {
                        Width = 20,
                        Height = 18,
                        CornerRadius = new CornerRadius(4),
                        BorderBrush = Theme.TertiaryText(),
                        BorderThickness = new Thickness(0.5),
                        Background = _face,
                        BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds) },
                        Child = label,
                    };
                    keyRow.Children.Add(cap);
                    _caps[index] = (Keys[index], cap, label);
                }

                keyboard.Children.Add(keyRow);
            }

            Device.Children.Add(keyboard);

            // 一扇文档窗口：「寄到：」后面打的关键词和光标（不闪：一直闪是常驻动画，这里用不着），下面两行灰条
            Window.Visibility = Visibility.Collapsed;
            var ink = new SolidColorBrush(Theme.Argb(217, 0, 0, 0));
            _typed = Hide(new TextBlock { FontSize = 11, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
            _flash = new Border { CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Theme.AccentColor) { Opacity = 0.25 } };
            var address = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    Hide(new TextBlock { Text = T("寄到："), FontSize = 11, Foreground = ink, VerticalAlignment = VerticalAlignment.Center }),
                    new Grid { Children = { _flash, _typed } },
                    new Rectangle { Width = 1, Height = 12, Fill = Accent(), Margin = new Thickness(1, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                },
            };
            var document = Thumbnails.Block(double.NaN, double.NaN, 5);
            document.Margin = new Thickness(14, 12, 14, 16);
            document.Padding = new Thickness(10);
            document.Child = new StackPanel { Spacing = 6, Children = { address, GrayBar(120), GrayBar(90) } };
            Desk.Children.Add(document);
        }

        public override string Rest => "expand";

        /// <summary>已经换成片段。</summary>
        public override void Still(string scene) => Render(new ExpandFrame { Typed = Keyword.Length, Expanded = true }, animate: false);

        public override void Redraw() => Render(_frame, animate: false);

        /// <summary>一轮：一个字一个字打出关键词（打的那个键亮一下）→ 打完最后一个字整段换成片段、闪一下 → 停一会儿从头来。</summary>
        public override async Task Cycle(string scene, CancellationToken token)
        {
            Render(default, animate: false);
            await Wait(500, token);
            foreach (var character in Keyword)
            {
                Render(_frame with { Key = character, Typed = _frame.Typed + 1 }, animate: true);
                await Wait(130, token);
                Render(_frame with { Key = null }, animate: true);
                await Wait(150, token);
            }

            if (SettingsService.Current.ClipboardSnippetExpand)
            {
                Render(_frame with { Expanded = true, Flash = true }, animate: true);
                await Wait(200, token);
                Render(_frame with { Flash = false }, animate: true);
            }

            await Wait(2200, token);
        }

        private void Render(ExpandFrame next, bool animate)
        {
            var last = _frame;
            _frame = next;
            // 「打 ;addr → 换成片段」；关着的灰字
            Say(T("打 {0}", Keyword), SettingsService.Current.ClipboardSnippetExpand ? T("换成片段") : null);
            foreach (var (key, cap, label) in _caps)
            {
                var hit = next.Key == key;
                cap.Background = hit ? _accent : _face;
                label.Foreground = hit ? _onAccent : _secondary;
            }

            _typed.Text = next.Expanded ? T("北京市朝阳区建国路 1 号") : Keyword[..Math.Clamp(next.Typed, 0, Keyword.Length)];
            _typed.Padding = next.Expanded ? new Thickness(2, 0, 2, 0) : new Thickness(0);
            // 换上那一下底色一下子亮起来，再慢慢淡掉（mac Curve.highlightOut）
            if (!animate || next.Flash != last.Flash)
            {
                Fade(_flash, next.Flash, animate && !next.Flash ? Ease.Out(0.3) : null);
            }
        }

        private static Border GrayBar(double width) => new()
        {
            Width = width,
            Height = 5,
            CornerRadius = new CornerRadius(2.5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = new SolidColorBrush(Theme.Argb(31, 0, 0, 0)),
        };

        /// <summary>舞台上此刻的样子（mac SnippetExpandDemoFrame）：关键词打了几个字、正按着的键、换成片段了、换上那一下的底色。</summary>
        private readonly record struct ExpandFrame
        {
            public int Typed { get; init; }

            public char? Key { get; init; }

            public bool Expanded { get; init; }

            public bool Flash { get; init; }
        }
    }
}
