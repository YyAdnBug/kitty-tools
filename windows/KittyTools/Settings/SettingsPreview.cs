// 功能页钉在页头下面的实时预览（PLAN-v44，设置焕新 A2，照 mac Settings/SettingsPreview.swift、PagePreviews.swift）：一块 120 高的小桌面
// （壁纸渐变 + 底边一条任务栏），照现在的设置画截完的图 / 面板 / 浮窗 / 录制 / 便签那叠在哪、什么样；改一项当场从原来的样子过渡过去
// （面板换位置 glide、截完的图换去处 island、面板换了内容高度 settle、便签标签 settle 变宽变窄），减弱动态效果时只淡入淡出（Motion 自己管）。
// 功能关着时退淡、去色（mac PreviewGate：opacity + saturation(0)；拨了总开关整页重画时从原来的透明度 settle 过去）。
// 小面板、浮窗、便签、缩略图里的块底下一片淡影子（数照 mac）；整块按圆角裁掉，动画画不到预览外面（PLAN-v44 复查）。
// 都是线框：中性色块 + 一点强调色，不画真内容；读屏整块不读（装饰，行的说明已经说了效果）。
// 停在行上演（mac 0.10.1 S10 悬停小桌面，PreviewFocus / .previews / PreviewStage.run；2026-12-11 用户推翻 D7）：指针停在挂了 PreviewHover 的行上，
// 舞台从第 0 步一轮一轮地演到静止帧（面板弹出来、截下来的那张飞去它的去处、倒数完开录、那叠扇出再打开一张、挤压弹开），一轮
// 0.4 s + 每步 1.6 s + 0.6 s；离开 0.3 s 后 settle 滑回静止帧（期间进了同一块预览的别的行不回）；演着时改了一项先看过渡、0.7 s 后从头演；
// 设置窗不在前台（PeekingCat.Active）、系统关了动画效果时不演、只摆静止帧。节奏同演示舞台（DemoStage）：UI 线程上的 async 循环 + Task.Delay。
// ponytail: 同 mac 只认指针；键盘焦点落在行上不演（mac 同一条 ponytail，要演再给行挂 GotFocus / LostFocus）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal sealed class SettingsPreview
{
    public enum Scene
    {
        /// <summary>截图：截完图放哪</summary>
        Placement,
        /// <summary>剪贴板面板出现在哪、透镜、图片行、链接预览</summary>
        Clipboard,
        /// <summary>启动器面板出现在哪</summary>
        Launcher,
        /// <summary>翻译浮窗出现在哪、译文字号</summary>
        Translate,
        /// <summary>录制：倒数、光标、按键胶囊</summary>
        Recording,
        /// <summary>便签 › 屏幕边缘：那叠在哪边、样子、大小</summary>
        Deck,
        /// <summary>通用 › 高级「呼出面板时挤压弹开」组顶上那块（跟着表单滚，不钉在页头）：上方正中一块剪贴板面板</summary>
        Squeeze,
    }

    public const double StageHeight = 120;

    private const double Taskbar = 7;

    private readonly Scene _scene;
    private readonly Feature? _gate;
    private readonly Canvas _canvas;

    /// <summary>画出来的那几样（每种场景用到其中几个）和它们现在的中心点。</summary>
    private FrameworkElement? _panel;
    private Point _panelCenter;
    private FrameworkElement? _cursor;
    private FrameworkElement? _ghost;
    private FrameworkElement? _rope;
    private FrameworkElement? _shot;
    private string _drawnKey = string.Empty;

    /// <summary>只在停在行上演的头一步露出来的几样（静止帧里藏着；Draw 新建时摆好）：选区、晾衣绳第三个夹子、倒数的数、那叠的药丸。</summary>
    private FrameworkElement? _selection;
    private FrameworkElement? _clip;
    private FrameworkElement? _number;
    private FrameworkElement? _deckPill;

    /// <summary>头一步藏着、演到才出来的：录制的按键胶囊（没开显示按键时没有）和录制条、那叠的一列标签和打开的那张便签。</summary>
    private FrameworkElement? _capsule;
    private FrameworkElement? _bar;
    private FrameworkElement? _deckColumn;
    private FrameworkElement? _deckPaper;
    private bool _deckLeft;

    /// <summary>打开的那张便签这会儿收着（再出来时从边上滑出来）。</summary>
    private bool _deckPaperOut;

    /// <summary>晾衣绳这会儿挂着没有（换走时往上收）。</summary>
    private bool _ropeShown;

    /// <summary>便签那叠上一次画的几张标签（换样式 / 大小时从原来的宽高 settle 过去）。</summary>
    private readonly List<FrameworkElement> _deckTabs = new();

    /// <summary>拨了总开关、整页重画：还没过渡到新的透明度之前先摆着的那个（null = 不用过渡）。</summary>
    private double? _fromOpacity;

    public FrameworkElement View { get; }

    /// <summary>功能关着（预览退淡、去色）。</summary>
    private bool Gated => _gate is { } feature && !Features.IsOn(feature);

    /// <param name="wasOn">拨了页头的总开关、整页重画时，原来那块预览的功能开没开（新的这块先摆原来的样子再过渡）；null = 不过渡。</param>
    public SettingsPreview(Scene scene, Feature? gate, bool? wasOn = null)
    {
        _scene = scene;
        _gate = gate;
        var (top, bottom) = Thumbnails.Wallpaper(Theme.EffectiveTheme == ElementTheme.Dark);
        _canvas = new Canvas
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops =
                {
                    new GradientStop { Color = top, Offset = 0 },
                    new GradientStop { Color = bottom, Offset = 1 },
                },
            },
        };
        var view = new Border
        {
            Height = StageHeight,
            // 圆角同卡片（mac Style.Radius.card 10）
            CornerRadius = new CornerRadius(10),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = _canvas,
            IsHitTestVisible = false,
        };
        AutomationProperties.SetAccessibilityView(view, AccessibilityView.Raw);
        View = view;
        // Border 不裁子元素：画布按圆角裁（外框圆角 10 减描边 1），换位置、飞上晾衣绳的那几下画不到预览外面（B1）
        Thumbnails.ClipRounded(_canvas, 9f);
        if (wasOn is { } was && was == Gated)
        {
            wasOn = null;
        }

        if (wasOn is { } before)
        {
            // 退灰 / 回来带 settle 过渡（mac .animation(settle, value: isOn)，L266）：先摆原来的透明度，进了可视树再换成新的
            _fromOpacity = before ? 1 : SettingsUi.DisabledOpacity;
            view.Opacity = _fromOpacity.Value;
            void Arrived(object sender, RoutedEventArgs args)
            {
                view.Loaded -= Arrived;
                view.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                {
                    view.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(0.24) };
                    _fromOpacity = null;
                    view.Opacity = Gated ? SettingsUi.DisabledOpacity : 1;
                });
            }

            view.Loaded += Arrived;
        }

        // 宽跟着窗口变：量好了照现在的设置重新摆（不动画）
        _canvas.SizeChanged += (_, args) =>
        {
            if (Math.Abs(args.NewSize.Width - args.PreviousSize.Width) > 0.5)
            {
                // 按新的宽整块重画（绳子、区域都是按宽算的）
                _drawnKey = string.Empty;
                _panel = null;
                _shot = null;
                Draw(animate: false);
            }
        };
        view.Unloaded += (_, _) => Stop();
    }

    /// <summary>换页、视图卸下时：停下在演的那一轮（画面留着，这块预览不再用）。</summary>
    public void Stop()
    {
        _run?.Cancel();
        _run = null;
        _leaving?.Cancel();
        _leaving = null;
        _hovered = false;
        _played = false;
    }

    /// <summary>
    /// 设置改了：从原来的样子过渡到新的样子（第一次画、量出宽之前不动画）；正停在行上演着时，看完过渡 0.7 s 后从头演
    /// （mac：马上从头演的话第 0 步把过渡一下子盖掉）。
    /// </summary>
    public void Refresh()
    {
        Draw(animate: true);
        if (_hovered && _played)
        {
            Restart(wait: true);
        }
    }

    // ---- 停在行上演（mac PreviewFocus、PreviewStage.run）

    /// <summary>指针停在这块预览的某一行上（同一块预览的几行算同一个场景）。</summary>
    private bool _hovered;

    /// <summary>上一轮在演（离开时要滑回静止帧；演着时改了设置要先等过渡）。</summary>
    private bool _played;

    /// <summary>上一次看的时候设置窗在不在前台（mac appearsActive）。</summary>
    private bool _live = Live;

    private CancellationTokenSource? _run;
    private CancellationTokenSource? _leaving;

    /// <summary>设置窗在前台、显示着、没锁屏（同探头猫、演示舞台：PeekingCat.Active）。</summary>
    private static bool Live => PeekingCat.Active?.Invoke() ?? true;

    /// <summary>这个场景一共几步（最后一步 = 静止帧，mac last(_:)）：那叠是药丸 → 扇出 → 打开一张，别的是开头 → 结果。</summary>
    private int Last => _scene == Scene.Deck ? 2 : 1;

    /// <summary>指针停到有演示的一行上：一轮一轮地演（离开不到 0.3 s 又回来、换到同一块预览的另一行：接着演，不从头来）。</summary>
    public void Hover()
    {
        _leaving?.Cancel();
        if (_hovered)
        {
            return;
        }

        _hovered = true;
        Restart(wait: false);
    }

    /// <summary>离开那一行：0.3 s 后滑回静止帧（期间又停到同一块预览的哪一行上就不回，mac PreviewFocus.leave）。</summary>
    public async void Leave()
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

        _hovered = false;
        Restart(wait: false);
    }

    /// <summary>设置窗进出前台：退到后面滑回静止帧，回来接着演停着的那一行（设置窗 Activated 时调）。</summary>
    public void ActiveChanged()
    {
        if (Live != _live)
        {
            Restart(wait: false);
        }
    }

    private void Restart(bool wait)
    {
        _live = Live;
        _run?.Cancel();
        var run = new CancellationTokenSource();
        _run = run;
        _ = Run(wait, run.Token);
    }

    /// <summary>停着一行时一轮一轮地演（被取消就停在那儿，画面交给新的那一轮）；不演了：刚才在演就 settle 滑回静止帧。</summary>
    private async Task Run(bool wait, CancellationToken token)
    {
        if (!_hovered || !_live || Motion.Reduced)
        {
            if (_played)
            {
                Pose(Last, back: true);
            }

            _played = false;
            return;
        }

        try
        {
            if (wait)
            {
                await Task.Delay(700, token);
            }

            _played = true;
            while (true)
            {
                Pose(0);
                await Task.Delay(400, token);
                for (var step = 1; step <= Last; step++)
                {
                    Pose(step);
                    await Task.Delay(1600, token);
                }

                if (_scene == Scene.Squeeze && SettingsService.Current.PanelSqueezeEntrance)
                {
                    SqueezeBack();
                }

                await Task.Delay(600, token);
            }
        }
        catch (OperationCanceledException)
        {
            // 停到别的行、改了设置、离开了这一页：画面交给新的那一轮，这里一下都别再动
        }
    }

    /// <summary>
    /// 摆到第 step 步：第 0 步直接摆好（不动画），之后按这一步的曲线走过去；back = 离开时从哪一步都 settle 滑回静止帧（最后一步）。
    /// 动的都是合成器那一层（透明度、位移、缩放），Draw 摆的位置不动；还没画出来（量出宽之前）时什么都不做。
    /// </summary>
    private void Pose(int step, bool back = false)
    {
        var animate = step > 0 || back;
        switch (_scene)
        {
            case Scene.Placement:
                PosePlacement(step > 0, back ? MotionCurve.Settle : step > 0 ? MotionCurve.Island : (MotionCurve?)null);
                break;
            case Scene.Clipboard or Scene.Launcher or Scene.Translate:
                // 面板出现（mac pop：0.94 → 1 + 淡入）：只淡入，不从小放大（Motion.cs：全 App 不要）
                Show(_panel, step > 0, animate);
                break;
            case Scene.Squeeze:
                PoseSqueeze(step, back);
                break;
            case Scene.Recording:
                // 第 0 步是倒数（不倒数时什么都不出），之后倒数淡掉、按键胶囊和录制条淡入（mac Style.Curve.fadeIn）
                Show(_number, step == 0, animate);
                Show(_capsule, step > 0, animate);
                Show(_bar, step > 0, animate);
                break;
            case Scene.Deck:
                PoseDeck(step, back);
                break;
        }
    }

    private double W => Math.Max(240, _canvas.ActualWidth);

    private void Draw(bool animate)
    {
        if (_canvas.ActualWidth <= 0)
        {
            return;
        }

        animate &= _drawnKey.Length > 0;
        // 减弱动态效果时不挪不落，整块换成新的样子、淡入（mac 按设置换 id + .transition(.opacity)）
        if (animate && Motion.Reduced)
        {
            Motion.FadeIn(_canvas, MotionCurves.ReducedFadeSeconds);
        }

        if (_fromOpacity is null)
        {
            View.Opacity = Gated ? SettingsUi.DisabledOpacity : 1;
        }

        var settings = SettingsService.Current;
        switch (_scene)
        {
            case Scene.Placement:
                DrawPlacement(settings.ShotPlacement, animate);
                break;
            case Scene.Clipboard when settings.ClipboardStyle == "cards":
                DrawShelf(animate);
                break;
            case Scene.Clipboard:
                if (_drawnKey == ShelfKey)
                {
                    // 从卡片换回列表：整块换一份（不把列表的内容塞进那一条里）
                    _panel = null;
                }

                DrawPanel(settings.ClipboardPanelPosition, ClipboardPanel(settings.ClipboardShowLens, settings.ClipboardImageRows, settings.LinkPreviews),
                    $"clip|{settings.ClipboardShowLens}|{settings.ClipboardImageRows}|{settings.LinkPreviews}", animate);
                break;
            case Scene.Launcher:
                DrawPanel(settings.LauncherPanelPosition, LauncherPanel(), "launcher", animate);
                break;
            case Scene.Translate:
                DrawPanel(settings.TranslateWindowPosition, TranslatePanel(settings.TranslateFontScale), $"translate|{settings.TranslateFontScale:0.00}", animate);
                break;
            case Scene.Recording:
                DrawRecording(settings, animate);
                break;
            case Scene.Deck:
                DrawDeck(settings.NotesDeckEdge, settings.NotesDeckStyle, settings.NotesDeckSize, animate);
                break;
            case Scene.Squeeze:
                DrawSqueeze();
                break;
        }

        if (Gated)
        {
            Desaturate(_canvas);
        }
    }

    /// <summary>
    /// 功能关着：预览去色（mac PreviewGate saturation(0)，PLAN-v44 复查外壳 13）。都是自己画的线框：画好之后把画布上每一样的
    /// 纯色 / 渐变换成同亮度的灰（换新画刷，不动共用的主题画刷）；再画一遍也还是灰的。
    /// </summary>
    private static void Desaturate(DependencyObject? node)
    {
        switch (node)
        {
            case Shape shape:
                shape.Fill = Gray(shape.Fill);
                shape.Stroke = Gray(shape.Stroke);
                break;
            case Border border:
                border.Background = Gray(border.Background);
                border.BorderBrush = Gray(border.BorderBrush);
                Desaturate(border.Child);
                break;
            // 写全名：这个类里有个叫 Panel 的方法
            case Microsoft.UI.Xaml.Controls.Panel panel:
                panel.Background = Gray(panel.Background);
                foreach (var child in panel.Children)
                {
                    Desaturate(child);
                }

                break;
            case TextBlock text:
                text.Foreground = Gray(text.Foreground);
                break;
            case IconElement icon:
                icon.Foreground = Gray(icon.Foreground);
                break;
        }
    }

    private static Brush? Gray(Brush? brush)
    {
        switch (brush)
        {
            case SolidColorBrush solid:
                return new SolidColorBrush(Gray(solid.Color)) { Opacity = solid.Opacity };
            case LinearGradientBrush gradient:
                var gray = new LinearGradientBrush { StartPoint = gradient.StartPoint, EndPoint = gradient.EndPoint, Opacity = gradient.Opacity };
                foreach (var stop in gradient.GradientStops)
                {
                    gray.GradientStops.Add(new GradientStop { Color = Gray(stop.Color), Offset = stop.Offset });
                }

                return gray;
            default:
                return brush;
        }
    }

    /// <summary>同亮度的灰（Rec. 709 的亮度权重），透明度不变。</summary>
    private static Color Gray(Color color)
    {
        var luma = (byte)Math.Clamp(Math.Round(0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B), 0, 255);
        return Color.FromArgb(color.A, luma, luma, luma);
    }

    // ---- 面板 / 浮窗出现在哪（mac PanelSpot：屏幕上方正中、指针旁边、上次拖到的地方，虚线是原来的位置）

    private (Point Center, Point? Cursor, Point? Ghost) Spot(string position, Size panel)
    {
        var top = new Point(W / 2, 14 + panel.Height / 2);
        switch (position)
        {
            case "mouse":
                var cursor = new Point(W * 0.58, 40);
                var center = new Point(
                    Math.Min(cursor.X + 10 + panel.Width / 2, W - panel.Width / 2 - 8),
                    Math.Min(cursor.Y + 6 + panel.Height / 2, StageHeight - Taskbar - panel.Height / 2 - 6));
                return (center, cursor, null);
            case "last":
                return (new Point(18 + panel.Width / 2, StageHeight - Taskbar - 8 - panel.Height / 2), null, top);
            default:
                return (top, null, null);
        }
    }

    /// <summary>
    /// 面板那一块：位置变了从原来的位置滑过去（glide，同真的面板换位置）；内容变了（透镜、图片行、链接预览、字号）原地换内容、
    /// 高度 settle 走过去（mac 面板高度 .animation(settle)，L332），不整块换。指针、虚线框跟着位置出没（淡入淡出）。
    /// </summary>
    private void DrawPanel(string position, FrameworkElement panel, string key, bool animate)
    {
        var size = new Size(panel.Width, panel.Height);
        var (center, cursor, ghost) = Spot(position, size);
        // 原来左上角在哪（换内容时高度变了，按左上角比才不会把高度的变化当成挪了位置）
        var oldOrigin = _panel is null ? (Point?)null : new Point(_panelCenter.X - _panel.Width / 2, _panelCenter.Y - _panel.Height / 2);
        var contentChanged = key != _drawnKey;
        var fresh = false;
        if (_panel is Grid shown && panel is Grid next && contentChanged && animate &&
            shown.Children.Count > 1 && shown.Children[1] is Border box && next.Children.Count > 1 && next.Children[1] is Border nextBox)
        {
            // 原地换：新的内容挪进原来那块面板，淡进来；面板的高从原来的 settle 到新的
            var content = nextBox.Child;
            nextBox.Child = null;
            box.Child = content;
            if (content is FrameworkElement arriving)
            {
                Motion.Appear(arriving);
            }

            var oldHeight = shown.Height;
            shown.Width = size.Width;
            shown.Height = size.Height;
            Motion.HeightFrom(shown, oldHeight, size.Height, MotionCurve.Settle, keep: true);
            _ghost!.Width = size.Width;
            _ghost!.Height = size.Height;
        }
        else if (_panel is null || contentChanged)
        {
            _canvas.Children.Clear();
            DrawTaskbar();
            _ghost = Thumbnails.Ghost(size.Width, size.Height, 1);
            _canvas.Children.Add(_ghost);
            _panel = panel;
            _canvas.Children.Add(panel);
            _cursor = Thumbnails.Cursor(1.6);
            _canvas.Children.Add(_cursor);
            fresh = true;
        }

        _drawnKey = key;
        var target = _panel!;
        Center(target, center);
        // 停在行上演着、面板还藏着（第 0 步）时改了一项：先露出来，看得见它挪过去
        Show(target, true, animate && !fresh);
        var origin = new Point(center.X - size.Width / 2, center.Y - size.Height / 2);
        if (animate && !fresh && oldOrigin is { } from && (Math.Abs(from.X - origin.X) > 0.5 || Math.Abs(from.Y - origin.Y) > 0.5))
        {
            Motion.SlideFrom(target, from.X - origin.X, from.Y - origin.Y, MotionCurve.Glide);
        }

        _panelCenter = center;
        if (ghost is { } ghostAt)
        {
            Center(_ghost!, ghostAt);
        }

        // 刚新建的虚线框、指针还在画布左上角：直接摆成该有的透明度，不淡（不然在 (0,0) 闪一下）
        Show(_ghost!, ghost is not null, animate && !fresh);
        if (cursor is { } cursorAt)
        {
            Canvas.SetLeft(_cursor!, cursorAt.X);
            Canvas.SetTop(_cursor!, cursorAt.Y);
        }

        Show(_cursor!, cursor is not null, animate && !fresh);
    }

    /// <summary>剪贴板面板（mac ClipboardPanelSketch 缩到一半）：搜索条 + 几行，选中那一行照「选中时原地展开预览」展开；图片行、链接预览照设置画。</summary>
    private static FrameworkElement ClipboardPanel(bool lens, bool imageRows, bool linkPreview)
    {
        var rows = new StackPanel { Spacing = 3 };
        rows.Children.Add(SearchBar(tag: true));
        rows.Children.Add(Row(Theme.Family.Clipboard, 0.55, selected: true));
        if (lens)
        {
            var body = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(14, 0, 0, 2) };
            if (linkPreview)
            {
                body.Children.Add(new Border { Width = 18, Height = 11, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Theme.Family.Url), Opacity = 0.7 });
            }

            var lines = new StackPanel { Spacing = 3 };
            lines.Children.Add(Bar(60, 2, 0.18));
            lines.Children.Add(Bar(44, 2, 0.18));
            body.Children.Add(lines);
            rows.Children.Add(body);
        }

        if (imageRows)
        {
            rows.Children.Add(new Border
            {
                Width = 30,
                Height = 12,
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3, 0, 0, 0),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops =
                    {
                        new GradientStop { Color = Theme.Family.Capture, Offset = 0 },
                        new GradientStop { Color = Theme.Family.Shortcut, Offset = 1 },
                    },
                },
            });
        }

        rows.Children.Add(Row(Theme.Family.Clipboard, 0.4));
        if (!lens)
        {
            // 关着透镜一屏多露出一行（mac ClipboardPanelSketch）
            rows.Children.Add(Row(Theme.Family.Clipboard, 0.48));
        }

        rows.Children.Add(Footer());
        // 高按内容算（搜索条 10 + 两行 24 + 底栏 9 + 间距、内边距和描边），不再写死：默认三项都开着时原来最后一行被裁掉
        var height = 14 + 10 + 3 + 12 + 3 + 12 + 3 + 10
            + (lens ? 3 + (linkPreview ? 13 : 9) : 3 + 12)
            + (imageRows ? 3 + 12 : 0);
        // 影子照 mac ClipboardPanelSketch（黑 0.08、模糊 6、往下 2）缩一半
        return Panel(rows, 120, height, radius: 6, shadow: 0.08, blur: 3, drop: 1);
    }

    private const string ShelfKey = "shelf";

    /// <summary>
    /// 剪贴板卡片样式（PLAN-v39，mac ClipShelfSketch）：任务栏上面横跨的一条——顶栏（灰的搜索框 + 强调色的「全部」+ 一枚灰标签）+ 一排带色带的小卡，
    /// 第一张选中。换样式、宽度变了整块换一份（换样式时淡进来）；停在行上演时同面板淡入（Pose 认 _panel）。
    /// ponytail: mac 还从底边升起 12、选中圈在卡外 1.5，这里只淡、圈画在卡自己的描边上。
    /// </summary>
    private void DrawShelf(bool animate)
    {
        var fresh = _drawnKey != ShelfKey;
        _canvas.Children.Clear();
        DrawTaskbar();
        var accent = Theme.AccentColor;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Height = 5, HorizontalAlignment = HorizontalAlignment.Center };
        bar.Children.Add(Bar(34, 5, 0.12));
        bar.Children.Add(new Border { Width = 10, Height = 5, CornerRadius = new CornerRadius(2.5), Background = new SolidColorBrush(Theme.Argb(89, accent.R, accent.G, accent.B)) });
        bar.Children.Add(Bar(10, 5, 0.08));
        var width = W - 8;
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Height = 18, Margin = new Thickness(0, 3, 0, 0) };
        // 色带同「面板样式」那张缩略图（Thumbnails.PanelStyle）；纸是窗口底色（深色里是深的，同真的卡）
        var bands = new[] { Theme.Family.Clipboard, Theme.Family.Translate, Theme.Family.Shortcut, Theme.Family.Launcher };
        var paper = Theme.EffectiveTheme == ElementTheme.Dark ? Color.FromArgb(255, 30, 30, 30) : Colors.White;
        var count = Math.Max(1, (int)((width - 12) / 21));
        for (var index = 0; index < count; index++)
        {
            var card = new Grid
            {
                Width = 18,
                CornerRadius = new CornerRadius(2),
                BorderThickness = new Thickness(1),
                BorderBrush = index == 0 ? new SolidColorBrush(accent) : Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            };
            card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
            card.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            card.Children.Add(new Border { Background = new SolidColorBrush(bands[index % bands.Length]), Opacity = 0.7 });
            var sheet = new Border { Background = new SolidColorBrush(paper) };
            Grid.SetRow(sheet, 1);
            card.Children.Add(sheet);
            cards.Children.Add(card);
        }

        var content = new StackPanel();
        content.Children.Add(bar);
        content.Children.Add(cards);
        // 影子照 mac（黑 0.08、模糊 6、往下 2）缩一半，同剪贴板面板
        var shelf = Panel(content, width, 40, radius: 6, shadow: 0.08, blur: 3, drop: 1);
        _canvas.Children.Add(shelf);
        _panel = shelf;
        _panelCenter = new Point(W / 2, StageHeight - Taskbar - 4 - 20);
        Center(shelf, _panelCenter);
        _drawnKey = ShelfKey;
        if (animate && fresh)
        {
            Motion.Appear(shelf);
        }
    }

    /// <summary>启动器面板（mac MiniPanel launcher）：搜索条 + 三行，行首是色块，第一行选中。</summary>
    private static FrameworkElement LauncherPanel()
    {
        var rows = new StackPanel { Spacing = 3 };
        rows.Children.Add(SearchBar());
        rows.Children.Add(Row(Theme.Family.Launcher, 0.55, selected: true));
        rows.Children.Add(Row(Theme.Family.Clipboard, 0.4));
        rows.Children.Add(Row(Theme.Family.Translate, 0.48));
        return Panel(rows, 140, 72);
    }

    /// <summary>翻译浮窗（mac MiniPanel translate）：两张卡片，字号跟着「译文字号」变粗变高。</summary>
    private static FrameworkElement TranslatePanel(double fontScale)
    {
        var scale = Math.Clamp(fontScale, 0.8, 1.6);
        var cards = new StackPanel { Spacing = 4 };
        foreach (var (lines, tint) in new[] { (new[] { 0.7, 0.45 }, Theme.Argb(15, 128, 128, 128)), (new[] { 0.8, 0.55 }, Theme.Argb(26, Theme.AccentColor.R, Theme.AccentColor.G, Theme.AccentColor.B)) })
        {
            var stack = new StackPanel { Spacing = 4 };
            for (var index = 0; index < lines.Length; index++)
            {
                stack.Children.Add(Bar(110 * lines[index], 3 * scale, index == 0 ? 0.3 : 0.18));
            }

            cards.Children.Add(new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(6), Background = new SolidColorBrush(tint), Child = stack });
        }

        // 两张卡：内边距 6 × 2 + 两行字（3 × scale）+ 行距；100% 时 62（mac MiniPanel translate）
        return Panel(cards, 132, 50 + 12 * scale);
    }

    /// <summary>
    /// 一块缩小的浮层：面板的底（卡片色）+ 发丝线 + 圆角，内容从顶上排；底下一片淡影子（mac MiniPanel：黑 0.22、模糊 6、往下 3，L330 / L334）。
    /// 返回的 Grid 第 0 个是影子、第 1 个是面板（DrawPanel 原地换内容时找它）。
    /// </summary>
    private static Grid Panel(UIElement content, double width, double height, double radius = 8, double shadow = 0.22, double blur = 6, double drop = 3)
    {
        var fill = Theme.EffectiveTheme == ElementTheme.Dark ? Color.FromArgb(242, 44, 44, 46) : Color.FromArgb(245, 250, 250, 250);
        var box = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Padding = new Thickness(6),
            Background = new SolidColorBrush(fill),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = content,
        };
        var panel = Thumbnails.Shadowed(box, radius, Color.FromArgb(255, fill.R, fill.G, fill.B), shadow, blur, drop);
        panel.Width = width;
        panel.Height = height;
        return panel;
    }

    /// <summary>搜索条：放大镜 + 一道灰条；tag 时中间一枚强调色的筛选标签（剪贴板面板的「文字」那种胶囊）。</summary>
    private static FrameworkElement SearchBar(bool tag = false)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Height = 10 };
        bar.Children.Add(new FontIcon { Glyph = Glyphs.Search, FontSize = 6, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center });
        if (tag)
        {
            var accent = Theme.AccentColor;
            bar.Children.Add(new Border { Width = 14, Height = 6, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Theme.Argb(64, accent.R, accent.G, accent.B)) });
        }

        bar.Children.Add(Bar(tag ? 36 : 50, 3, 0.14));
        return bar;
    }

    /// <summary>剪贴板面板的底栏：左边条数、右边「粘贴」+ 强调色键帽、「⋯」（灰条示意，mac ClipboardPanelSketch 的底栏）。</summary>
    private static FrameworkElement Footer()
    {
        var accent = Theme.AccentColor;
        var footer = new Grid { Height = 9, Margin = new Thickness(0, 1, 0, 0) };
        footer.Children.Add(new Border { Width = 18, Height = 2, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left,
            Background = Theme.PrimaryText(), Opacity = 0.18 });
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(Bar(12, 2, 0.22));
        right.Children.Add(new Border { Width = 7, Height = 6, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(accent) });
        right.Children.Add(Bar(8, 2, 0.18));
        footer.Children.Add(right);
        return footer;
    }

    private static FrameworkElement Row(Color tile, double width, bool selected = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Height = 12, Padding = new Thickness(3, 0, 3, 0) };
        row.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(tile), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(Bar(100 * width, 3, 0.22));
        return new Border
        {
            CornerRadius = new CornerRadius(3),
            Background = selected ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)) : null,
            Child = row,
        };
    }

    /// <summary>一道灰条（字的示意）：正文色的 opacity。</summary>
    private static Border Bar(double width, double height, double opacity)
        => new()
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(height / 2),
            Background = Theme.PrimaryText(),
            Opacity = opacity,
            VerticalAlignment = VerticalAlignment.Center,
        };

    // ---- 截完图放哪（mac placementStage：同一张卡换去处——滑进右下角、飞上晾衣绳、都不要时往右滑出淡掉，留一圈虚线）

    private Point Corner => new(W - 26, StageHeight - Taskbar - 16);

    private (Point Center, float Scale, bool Shown) ShotSpot(string placement) => placement switch
    {
        "clothesline" => (new Point(W / 2 + 30, 35), 0.4f, true),
        "none" => (new Point(Corner.X + 44, Corner.Y), 0.45f, false),
        _ => (Corner, 0.45f, true),
    };

    /// <summary>选区（停在行上演的第 0 步）：桌面正中（任务栏以上），截下来的那一张原大摆在里面。</summary>
    private Point SelectionCenter => new(W / 2, (StageHeight - Taskbar) / 2);

    private void DrawPlacement(string placement, bool animate)
    {
        var key = "placement";
        if (_shot is null || _drawnKey != key)
        {
            _canvas.Children.Clear();
            DrawTaskbar();
            _rope = Clothesline();
            _canvas.Children.Add(_rope);
            _ghost = Thumbnails.Ghost(30, 18, 1);
            _canvas.Children.Add(_ghost);
            // 选区：强调色 1 像素的框（mac 品牌粉 70 × 44），静止帧里藏着
            _selection = new Rectangle { Width = 70, Height = 44, Stroke = new SolidColorBrush(Theme.AccentColor), StrokeThickness = 1 };
            _canvas.Children.Add(_selection);
            Center(_selection, SelectionCenter);
            _shot = Shot();
            _canvas.Children.Add(_shot);
            _panelCenter = ShotSpot(placement).Center;
            Center(_shot, _panelCenter);
            animate = false;
        }

        _drawnKey = key;
        Center(_ghost!, Corner);
        PosePlacement(done: true, animate ? MotionCurve.Island : (MotionCurve?)null);
        var hanging = placement == "clothesline";
        Show(_rope!, hanging, animate);
        if (hanging && animate)
        {
            // 绳子从屏幕顶上落下来（同真的晾衣绳出来，island）
            Motion.SlideFrom(_rope!, 0, -40, MotionCurve.Island);
        }
        else if (animate && _ropeShown)
        {
            // 换走时绳子往上收回去（mac .move(edge: .top)）
            Motion.SlideTo(_rope!, 0, -40, MotionCurve.Retract);
        }

        _ropeShown = hanging;
    }

    /// <summary>
    /// 截下来的那一张摆到哪：没 done = 第 0 步，原大摆在选区里、选区亮着；done = 它的去处（同一张卡换去处：滑过去、缩放、都不要时淡掉），
    /// 选区淡掉、晾衣绳第三个夹子出来、都不要时右下角一圈虚线。curve = null 直接摆好；位置没变时不打断还在走的那一段。
    /// </summary>
    private void PosePlacement(bool done, MotionCurve? curve)
    {
        if (_shot is null)
        {
            return;
        }

        var placement = SettingsService.Current.ShotPlacement;
        var (center, scale, shown) = done ? ShotSpot(placement) : (SelectionCenter, 1f, true);
        var animate = curve is not null;
        var old = _panelCenter;
        if (Math.Abs(old.X - center.X) > 0.5 || Math.Abs(old.Y - center.Y) > 0.5)
        {
            Center(_shot, center);
            // Instant：停掉还在走的那一段、直接摆在新位置
            Motion.SlideFrom(_shot, old.X - center.X, old.Y - center.Y, curve ?? MotionCurve.Instant);
        }

        _panelCenter = center;
        ScaleTo(_shot, scale, curve);
        Show(_shot, shown, animate);
        Show(_selection, !done, animate);
        Show(_ghost, done && placement == "none", animate);
        Show(_clip, done, animate);
    }

    /// <summary>截下来的那一张：一块粉到橙的渐变当截图，圆角 3、发丝线（66 × 40，按去处缩放）。</summary>
    private static Border Shot() => new()
    {
        Width = 66,
        Height = 40,
        CornerRadius = new CornerRadius(3),
        BorderBrush = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        Background = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop { Color = Color.FromArgb(255, 255, 45, 85), Offset = 0 },
                new GradientStop { Color = Color.FromArgb(255, 255, 149, 0), Offset = 1 },
            },
        },
    };

    /// <summary>晾衣绳：屏幕顶上一根静止的悬链线、两张已经挂着的卡片、三个强调色的夹子（第三个等截下来的那一张）。</summary>
    private Canvas Clothesline()
    {
        var group = new Canvas { Width = W, Height = StageHeight };
        var figure = new PathFigure { StartPoint = new Point(12, 16) };
        figure.Segments.Add(new QuadraticBezierSegment { Point1 = new Point(W / 2, 30), Point2 = new Point(W - 12, 16) });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        group.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geometry,
            Stroke = new SolidColorBrush(dark ? Color.FromArgb(255, 217, 217, 217) : Color.FromArgb(255, 89, 89, 89)),
            StrokeThickness = 1,
        });
        for (var index = 0; index < 3; index++)
        {
            var x = W / 2 - 70 + index * 50;
            var clip = Thumbnails.Place(group, new Rectangle { Width = 4, Height = 6, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(Theme.AccentColor) }, x - 2, 21);
            if (index == 2)
            {
                // 第三个夹子等截下来的那一张：停在行上演的第 0 步藏着
                _clip = clip;
            }

            if (index < 2)
            {
                var card = Shot();
                card.Width = 26;
                card.Height = 16;
                Thumbnails.Place(group, card, x - 13, 27);
            }
        }

        return group;
    }

    // ---- 录制（mac RecordingSketch：框住的区域、底下的录制条，照设置画指针和按键胶囊；倒数的数只在停在行上演的头一步出来）

    private void DrawRecording(Settings settings, bool animate)
    {
        var key = $"record|{settings.RecordCursor}|{settings.RecordKeys}|{settings.RecordKeysShortcutsOnly}";
        if (key == _drawnKey && _lastCountdown == settings.RecordCountdown)
        {
            return;
        }

        _lastCountdown = settings.RecordCountdown;

        _canvas.Children.Clear();
        DrawTaskbar();
        var region = new Rect(W / 2 - 90, 14, 180, 70);
        Thumbnails.Place(_canvas, Thumbnails.ShadowBlock(120, 40, 4), region.X + 30, region.Y + 7);
        Thumbnails.Place(_canvas, new Rectangle
        {
            Width = region.Width,
            Height = region.Height,
            Stroke = new SolidColorBrush(Theme.AccentColor),
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 3 },
        }, region.X, region.Y);
        if (settings.RecordCursor)
        {
            var cursor = Thumbnails.Place(_canvas, Thumbnails.Cursor(1.6), region.X + region.Width / 2 + 30, region.Y + region.Height / 2 - 10);
            if (animate && key != _drawnKey)
            {
                Motion.Appear(cursor);
            }
        }

        _capsule = null;
        if (settings.RecordKeys)
        {
            // 按键胶囊（录制区域底下正中）：只显示快捷键时只有组合键
            var capsule = new Border
            {
                Height = 16,
                Padding = new Thickness(7, 0, 7, 0),
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(178, 0, 0, 0)),
                Child = new TextBlock
                {
                    Text = settings.RecordKeysShortcutsOnly ? "Ctrl C" : "a b Ctrl C",
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Colors.White),
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            _capsule = Thumbnails.Place(_canvas, capsule, region.X + region.Width / 2 - (settings.RecordKeysShortcutsOnly ? 22 : 30), region.Y + region.Height - 20);
            if (animate && key != _drawnKey)
            {
                Motion.Appear(capsule);
            }
        }

        // 录制条：红点 + 计时 + 停止
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromArgb(255, 255, 59, 48)), VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(new TextBlock { Text = "0:07", FontSize = 9, Foreground = new SolidColorBrush(Colors.White), VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(217, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center });
        _bar = Thumbnails.Place(_canvas, new Border
        {
            Height = 18,
            Padding = new Thickness(8, 0, 8, 0),
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(Color.FromArgb(191, 0, 0, 0)),
            Child = bar,
        }, region.X + region.Width / 2 - 30, region.Bottom + 5);

        // 倒数的数（mac 第 0 步）：在区域正中，静止帧里藏着，停在行上演时头一步露出来、开录时淡掉
        _number = null;
        if (settings.RecordCountdown > 0)
        {
            _number = Thumbnails.Place(_canvas, new TextBlock
            {
                Text = settings.RecordCountdown.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FontSize = 30,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Colors.White),
            }, region.X + region.Width / 2 - 9, region.Y + region.Height / 2 - 22);
            Show(_number, false, false);
        }

        _drawnKey = key;
    }

    private int _lastCountdown = -1;

    // ---- 便签那叠（mac NoteDeckSketch：屏幕边上一列标签，最上面那张打开着；停在行上演时从药丸扇出一列、再打开一张）

    private void DrawDeck(string edge, string style, string size, bool animate)
    {
        var key = $"deck|{edge}|{style}|{size}";
        if (key == _drawnKey)
        {
            return;
        }

        var oldEdge = _drawnKey.StartsWith("deck|left", StringComparison.Ordinal) ? "left" : "right";
        var oldTabs = _deckTabs.Select(tab => new Size(tab.Width, tab.Height)).ToList();
        _deckTabs.Clear();
        _canvas.Children.Clear();
        DrawTaskbar();
        var scale = size switch
        {
            "small" => 0.85,
            "large" => 1.2,
            _ => 1.0,
        };
        var left = edge == "left";
        var side = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        var papers = new[] { Color.FromArgb(255, 255, 219, 107), Color.FromArgb(255, 255, 184, 199), Color.FromArgb(255, 168, 212, 255), Color.FromArgb(255, 184, 230, 168) };
        var tabWidth = (style == "chips" ? 14 : 40) * scale;
        var tabHeight = 13 * scale;
        // 一列标签贴着屏幕边、竖着居中；打开的那张挨着这一列（隔 6）。排成两层 StackPanel：标签变宽变窄时那张便签跟着让
        var column = new StackPanel { Spacing = 4 * scale, VerticalAlignment = VerticalAlignment.Center };
        for (var index = 0; index < papers.Length; index++)
        {
            var tab = new Grid { CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(papers[index]) };
            if (style != "chips")
            {
                tab.Children.Add(new Rectangle
                {
                    Width = 26 * scale * (index == 0 ? 0.7 : 0.45),
                    Height = 2,
                    RadiusX = 1,
                    RadiusY = 1,
                    Fill = new SolidColorBrush(Color.FromArgb(89, 0, 0, 0)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(5, 0, 0, 0),
                });
            }

            // 标签的影子（mac 黑 0.18、模糊 1.5、往下 1）
            var shadowed = Thumbnails.Shadowed(tab, 3, papers[index], 0.18, 1.5, 1);
            shadowed.Width = tabWidth;
            shadowed.Height = tabHeight;
            shadowed.HorizontalAlignment = side;
            column.Children.Add(shadowed);
            _deckTabs.Add(shadowed);
        }

        // 打开的那张便签：纸色、几行字（影子 mac 黑 0.22、模糊 5、往下 2）
        var note = new StackPanel { Spacing = 5, Padding = new Thickness(8) };
        note.Children.Add(new Border { Width = 50, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(102, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        note.Children.Add(new Border { Width = 70, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        note.Children.Add(new Border { Width = 58, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        var paper = Thumbnails.Shadowed(new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(papers[0]), Child = note }, 5, papers[0], 0.22, 5, 2);
        paper.Width = 96;
        paper.Height = 70;
        paper.VerticalAlignment = VerticalAlignment.Center;
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = side,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = left ? new Thickness(4, 0, 0, 0) : new Thickness(0, 0, 4, 0),
        };
        // 药丸（mac 白 0.85、4 × 26，贴着屏幕边、和那一列叠在一起）：静止帧里藏着，停在行上演的头一步只有它
        var pill = new Border
        {
            Width = 4,
            Height = 26,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromArgb(217, 255, 255, 255)),
            HorizontalAlignment = side,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var edgeStack = new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { column, pill } };
        row.Children.Add(left ? edgeStack : paper);
        row.Children.Add(left ? paper : edgeStack);
        Show(pill, false, false);
        _deckPill = pill;
        _deckColumn = column;
        _deckPaper = paper;
        _deckLeft = left;
        _deckPaperOut = false;
        var group = new Grid { Width = W, Height = StageHeight - Taskbar, Children = { row } };
        _canvas.Children.Add(group);
        if (animate && oldEdge != edge)
        {
            // 换边：整叠从原来那边滑过去（mac 换边 glide）
            Motion.SlideFrom(group, left ? W / 2 : -W / 2, 0, MotionCurve.Glide);
        }
        else if (animate && oldTabs.Count == _deckTabs.Count)
        {
            // 换样式 / 大小：每张标签从原来的宽高 settle 过去（mac NoteDeckSketch .animation(settle)，L349），便签跟着让
            for (var index = 0; index < _deckTabs.Count; index++)
            {
                Motion.WidthFrom(_deckTabs[index], oldTabs[index].Width, tabWidth, MotionCurve.Settle, keep: true);
                Motion.HeightFrom(_deckTabs[index], oldTabs[index].Height, tabHeight, MotionCurve.Settle, keep: true);
            }
        }
        else if (animate)
        {
            Motion.Appear(group);
        }

        _drawnKey = key;
    }

    /// <summary>
    /// 那叠演到第 step 步（mac NoteDeckSketch step）：0 = 只有药丸；1 = 一列标签从边上扇出来（glide）；2 = 打开最上面那张，从边上滑出来（island）。
    /// back = 离开时 settle 滑回静止帧（第 2 步）。
    /// </summary>
    private void PoseDeck(int step, bool back)
    {
        if (_deckColumn is null || _deckPaper is null)
        {
            return;
        }

        var animate = step > 0 || back;
        MotionCurve curve = back ? MotionCurve.Settle : step == 1 ? MotionCurve.Glide : MotionCurve.Island;
        Show(_deckPill, step == 0, animate);
        Show(_deckColumn, step > 0, animate);
        Motion.SlideTo(_deckColumn, step == 0 ? (_deckLeft ? -20 : 20) : 0, 0, animate ? curve : MotionCurve.Instant);
        var paperOut = step < 2;
        if (!paperOut && _deckPaperOut && animate)
        {
            Motion.SlideFrom(_deckPaper, _deckLeft ? -40 : 40, 0, curve);
        }

        Show(_deckPaper, !paperOut, animate);
        _deckPaperOut = paperOut;
    }

    // ---- 挤压弹开（mac squeezeStage：上方正中一块缩小的剪贴板面板；演的时候照「呼出面板时挤压弹开」用真面板的那两种出场）

    private void DrawSqueeze()
    {
        const string key = "squeeze";
        if (_panel is not null && _drawnKey == key)
        {
            return;
        }

        _canvas.Children.Clear();
        DrawTaskbar();
        // 同 mac：开着透镜、不读链接，列表里不放图（ClipboardPanelSketch 的默认）；顶边离舞台顶 12
        _panel = ClipboardPanel(lens: true, imageRows: false, linkPreview: false);
        _canvas.Children.Add(_panel);
        Center(_panel, new Point(W / 2, 12 + _panel.Height / 2));
        _drawnKey = key;
    }

    /// <summary>
    /// 第 0 步藏起来（缩放回 1，上一轮缩回去的不留着）；第 1 步开着挤压弹开时 Motion.SqueezeIn、关着时 Motion.Entrance（真面板就是这两种出场，
    /// mac 开着 island、关着淡入 + 落下 6）；back = 离开时 settle 回原大、露出来。
    /// </summary>
    private void PoseSqueeze(int step, bool back)
    {
        if (_panel is not { } panel)
        {
            return;
        }

        if (back)
        {
            Show(panel, true, true);
            ScaleTo(panel, 1, MotionCurve.Settle, top: true);
            Motion.SlideTo(panel, 0, 0, MotionCurve.Settle);
        }
        else if (step == 0)
        {
            ScaleTo(panel, 1, null, top: true);
            Show(panel, false, false);
        }
        else if (SettingsService.Current.PanelSqueezeEntrance)
        {
            Motion.SqueezeIn(panel);
        }
        else
        {
            Motion.Entrance(panel);
        }
    }

    /// <summary>挤压弹开那一轮演完：缩回 0.9 × 0.75（顶边不动）、淡掉（mac Style.Curve.squeezeBack：easeIn 0.15 s）。</summary>
    private void SqueezeBack()
    {
        if (_panel is not { } panel)
        {
            return;
        }

        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(panel);
        var compositor = visual.Compositor;
        visual.CenterPoint = new Vector3((float)panel.Width / 2, 0, 0);
        var shrink = compositor.CreateVector3KeyFrameAnimation();
        shrink.InsertKeyFrame(1f, new Vector3(0.9f, 0.75f, 1), compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0f), new Vector2(1f, 1f)));
        shrink.Duration = TimeSpan.FromSeconds(0.15);
        visual.StartAnimation("Scale", shrink);
        Motion.Fade(panel, 0f, 0.15);
    }

    // ---- 共用

    private void DrawTaskbar()
        => Thumbnails.Place(_canvas, new Rectangle
        {
            Width = W,
            Height = Taskbar,
            Fill = new SolidColorBrush(Theme.EffectiveTheme == ElementTheme.Dark ? Color.FromArgb(89, 0, 0, 0) : Color.FromArgb(89, 255, 255, 255)),
        }, 0, StageHeight - Taskbar);

    /// <summary>把一块的中心摆到 point（按它自己的宽高）。</summary>
    private static void Center(FrameworkElement element, Point point)
    {
        Canvas.SetLeft(element, point.X - element.Width / 2);
        Canvas.SetTop(element, point.Y - element.Height / 2);
    }

    /// <summary>
    /// 按自己的中心（top：顶边中点）缩放到 scale（截完的那一张换去处时变大变小，island；挤压弹开那块回原大）。中心按写死的宽高算
    /// （刚加进画布时还没排版，ActualWidth 是 0）。curve = null 直接设。
    /// </summary>
    private static void ScaleTo(FrameworkElement element, float scale, MotionCurve? curve, bool top = false)
    {
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
        visual.CenterPoint = new Vector3((float)element.Width / 2, top ? 0 : (float)element.Height / 2, 0);
        var target = new Vector3(scale, scale, 1);
        if (curve is not { } wanted || MotionCurves.Effective(wanted, Motion.Reduced) is not { } spring)
        {
            visual.StopAnimation("Scale");
            visual.Scale = target;
            return;
        }

        visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, target, spring));
    }

    /// <summary>出没：淡入淡出（第一次画直接摆好；没有这一样时什么都不做）。</summary>
    private static void Show(FrameworkElement? element, bool shown, bool animate)
        => Motion.Fade(element, shown ? 1f : 0f, animate ? MotionCurves.FadeInSeconds : 0.001);
}
