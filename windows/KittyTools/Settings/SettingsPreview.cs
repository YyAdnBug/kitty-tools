// 功能页钉在页头下面的实时预览（PLAN-v44，设置焕新 A2，照 mac Settings/SettingsPreview.swift、PagePreviews.swift）：一块 120 高的小桌面
// （壁纸渐变 + 底边一条任务栏），照现在的设置画截完的图 / 面板 / 浮窗 / 录制 / 便签那叠在哪、什么样；改一项当场从原来的样子过渡过去
// （面板换位置 glide、截完的图换去处 island、别的 settle），减弱动态效果时只淡入淡出（Motion 自己管）。功能关着时退淡（mac gatedPreview）。
// 都是线框：中性色块 + 一点强调色，不画真内容；读屏整块不读（装饰，行的说明已经说了效果）。
// 和 2026-12-06 拍板 D7 不做的「效果演示」（mac 0.10.1 S10：停在一行上演一段的小桌面）的区别见 PLAN-v44 §2：这里只画「现在设的是什么样」、
// 改了才过渡一次，停在行上不演。
using KittyTools.Core;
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
    }

    public const double StageHeight = 120;

    private const double Taskbar = 7;

    private readonly Scene _scene;
    private readonly Feature? _gate;
    private readonly Canvas _canvas;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;

    /// <summary>画出来的那几样（每种场景用到其中几个）和它们现在的中心点。</summary>
    private FrameworkElement? _panel;
    private Point _panelCenter;
    private FrameworkElement? _cursor;
    private FrameworkElement? _ghost;
    private FrameworkElement? _rope;
    private FrameworkElement? _shot;
    private string _drawnKey = string.Empty;

    /// <summary>晾衣绳这会儿挂着没有（换走时往上收）。</summary>
    private bool _ropeShown;

    public FrameworkElement View { get; }

    public SettingsPreview(Scene scene, Feature? gate)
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
        _timer = view.DispatcherQueue.CreateTimer();
        _timer.IsRepeating = false;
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

    /// <summary>换页时停下计时（倒数那一下）。</summary>
    public void Stop() => _timer.Stop();

    /// <summary>设置改了：从原来的样子过渡到新的样子（第一次画、量出宽之前不动画）。</summary>
    public void Refresh() => Draw(animate: true);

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

        View.Opacity = _gate is { } feature && !Features.IsOn(feature) ? SettingsUi.DisabledOpacity : 1;
        var settings = SettingsService.Current;
        switch (_scene)
        {
            case Scene.Placement:
                DrawPlacement(settings.ShotPlacement, animate);
                break;
            case Scene.Clipboard:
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
        }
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
    /// 面板那一块：内容变了（透镜、字号）整块换一份、淡入；位置变了从原来的位置滑过去（glide，同真的面板换位置）。
    /// 指针、虚线框跟着位置出没（淡入淡出）。
    /// </summary>
    private void DrawPanel(string position, FrameworkElement panel, string key, bool animate)
    {
        var size = new Size(panel.Width, panel.Height);
        var (center, cursor, ghost) = Spot(position, size);
        var oldCenter = _panelCenter;
        var contentChanged = key != _drawnKey;
        if (_panel is null || contentChanged)
        {
            _canvas.Children.Clear();
            DrawTaskbar();
            _ghost = Thumbnails.Ghost(size.Width, size.Height, 1);
            _canvas.Children.Add(_ghost);
            if (_panel is not null && animate)
            {
                Motion.Appear(panel);
            }

            _panel = panel;
            _canvas.Children.Add(panel);
            _cursor = Thumbnails.Cursor(1.6);
            _canvas.Children.Add(_cursor);
            oldCenter = center;
        }

        _drawnKey = key;
        Center(_panel, center);
        if (animate && (Math.Abs(oldCenter.X - center.X) > 0.5 || Math.Abs(oldCenter.Y - center.Y) > 0.5))
        {
            Motion.SlideFrom(_panel, oldCenter.X - center.X, oldCenter.Y - center.Y, MotionCurve.Glide);
        }

        _panelCenter = center;
        if (ghost is { } ghostAt)
        {
            Center(_ghost!, ghostAt);
        }

        // 刚新建的虚线框、指针还在画布左上角：直接摆成该有的透明度，不淡（不然在 (0,0) 闪一下）
        Show(_ghost!, ghost is not null, animate && !contentChanged);
        if (cursor is { } cursorAt)
        {
            Canvas.SetLeft(_cursor!, cursorAt.X);
            Canvas.SetTop(_cursor!, cursorAt.Y);
        }

        Show(_cursor!, cursor is not null, animate && !contentChanged);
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
        return Panel(rows, 120, height, radius: 6);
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

    /// <summary>一块缩小的浮层：面板的底（卡片色）+ 发丝线 + 圆角，内容从顶上排。</summary>
    private static Border Panel(UIElement content, double width, double height, double radius = 8)
        => new()
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(radius),
            Padding = new Thickness(6),
            Background = new SolidColorBrush(Theme.EffectiveTheme == ElementTheme.Dark ? Color.FromArgb(242, 44, 44, 46) : Color.FromArgb(245, 250, 250, 250)),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = content,
        };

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

    private void DrawPlacement(string placement, bool animate)
    {
        var key = "placement";
        var (center, scale, shown) = ShotSpot(placement);
        if (_shot is null || _drawnKey != key)
        {
            _canvas.Children.Clear();
            DrawTaskbar();
            _rope = Clothesline();
            _canvas.Children.Add(_rope);
            _ghost = Thumbnails.Ghost(30, 18, 1);
            _canvas.Children.Add(_ghost);
            _shot = Shot();
            _canvas.Children.Add(_shot);
            _panelCenter = center;
            animate = false;
        }

        _drawnKey = key;
        var old = _panelCenter;
        Center(_shot, center);
        if (animate)
        {
            Motion.SlideFrom(_shot, old.X - center.X, old.Y - center.Y, MotionCurve.Island);
        }

        ScaleTo(_shot, scale, animate);
        Show(_shot, shown, animate);
        _panelCenter = center;
        Center(_ghost!, Corner);
        Show(_ghost!, placement == "none", animate);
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
            Thumbnails.Place(group, new Rectangle { Width = 4, Height = 6, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(Theme.AccentColor) }, x - 2, 21);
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

    // ---- 录制（mac RecordingSketch：框住的区域、底下的录制条，照设置画指针和按键胶囊；倒数改了演一下那个数）

    private void DrawRecording(Settings settings, bool animate)
    {
        var key = $"record|{settings.RecordCursor}|{settings.RecordKeys}|{settings.RecordKeysShortcutsOnly}";
        var countdownChanged = _drawnKey.StartsWith("record|", StringComparison.Ordinal) && _lastCountdown != settings.RecordCountdown;
        _lastCountdown = settings.RecordCountdown;
        if (key == _drawnKey && !countdownChanged)
        {
            return;
        }

        _canvas.Children.Clear();
        DrawTaskbar();
        var region = new Rect(W / 2 - 90, 14, 180, 70);
        Thumbnails.Place(_canvas, Thumbnails.Block(120, 40, 4), region.X + 30, region.Y + 7);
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
            Thumbnails.Place(_canvas, capsule, region.X + region.Width / 2 - (settings.RecordKeysShortcutsOnly ? 22 : 30), region.Y + region.Height - 20);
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
        Thumbnails.Place(_canvas, new Border
        {
            Height = 18,
            Padding = new Thickness(8, 0, 8, 0),
            CornerRadius = new CornerRadius(9),
            Background = new SolidColorBrush(Color.FromArgb(191, 0, 0, 0)),
            Child = bar,
        }, region.X + region.Width / 2 - 30, region.Bottom + 5);

        if (countdownChanged && animate && settings.RecordCountdown > 0)
        {
            // 倒数改了：那个数在区域正中出来一下、0.9 秒后淡掉（mac 第 0 步是倒数）
            var number = Thumbnails.Place(_canvas, new TextBlock
            {
                Text = settings.RecordCountdown.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FontSize = 30,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Colors.White),
            }, region.X + region.Width / 2 - 9, region.Y + region.Height / 2 - 22);
            Motion.Appear(number);
            _timer.Stop();
            _timer.Interval = TimeSpan.FromMilliseconds(900);
            _timer.Tick += Fade;
            _timer.Start();

            void Fade(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
            {
                _timer.Tick -= Fade;
                Motion.Fade(number, 0f, MotionCurves.FadeOutSeconds * 2);
            }
        }

        _drawnKey = key;
    }

    private int _lastCountdown = -1;

    // ---- 便签那叠（mac NoteDeckSketch 的静止帧：屏幕边上一列标签，最上面那张打开着）

    private void DrawDeck(string edge, string style, string size, bool animate)
    {
        var key = $"deck|{edge}|{style}|{size}";
        if (key == _drawnKey)
        {
            return;
        }

        var oldEdge = _drawnKey.StartsWith("deck|left", StringComparison.Ordinal) ? "left" : "right";
        _canvas.Children.Clear();
        DrawTaskbar();
        var scale = size switch
        {
            "small" => 0.85,
            "large" => 1.2,
            _ => 1.0,
        };
        var left = edge == "left";
        var papers = new[] { Color.FromArgb(255, 255, 219, 107), Color.FromArgb(255, 255, 184, 199), Color.FromArgb(255, 168, 212, 255), Color.FromArgb(255, 184, 230, 168) };
        var group = new Canvas { Width = W, Height = StageHeight };
        var tabWidth = (style == "chips" ? 14 : 40) * scale;
        var tabHeight = 13 * scale;
        var total = papers.Length * tabHeight + (papers.Length - 1) * 4 * scale;
        var top = (StageHeight - Taskbar - total) / 2;
        for (var index = 0; index < papers.Length; index++)
        {
            var tab = new Grid { Width = tabWidth, Height = tabHeight, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(papers[index]) };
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

            Thumbnails.Place(group, tab, left ? 4 : W - 4 - tabWidth, top + index * (tabHeight + 4 * scale));
        }

        // 打开的那张便签：纸色、几行字，挨着那一列
        var note = new StackPanel { Spacing = 5, Padding = new Thickness(8) };
        note.Children.Add(new Border { Width = 50, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(102, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        note.Children.Add(new Border { Width = 70, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        note.Children.Add(new Border { Width = 58, Height = 3, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Left });
        var paper = new Border { Width = 96, Height = 70, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(papers[0]), Child = note };
        Thumbnails.Place(group, paper, left ? 10 + tabWidth : W - 10 - tabWidth - 96, (StageHeight - Taskbar - 70) / 2);
        _canvas.Children.Add(group);
        if (animate && oldEdge != edge)
        {
            // 换边：整叠从原来那边滑过去（mac 换边 glide）
            Motion.SlideFrom(group, left ? W / 2 : -W / 2, 0, MotionCurve.Glide);
        }
        else if (animate)
        {
            Motion.Appear(group);
        }

        _drawnKey = key;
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
    /// 按自己的中心缩放到 scale（截完的那一张换去处时变大变小，island）。中心按写死的宽高算（刚加进画布时还没排版，ActualWidth 是 0）。
    /// </summary>
    private static void ScaleTo(FrameworkElement element, float scale, bool animate)
    {
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(element);
        visual.CenterPoint = new System.Numerics.Vector3((float)element.Width / 2, (float)element.Height / 2, 0);
        var target = new System.Numerics.Vector3(scale, scale, 1);
        if (!animate || MotionCurves.Effective(MotionCurve.Island, Motion.Reduced) is not { } spring)
        {
            visual.StopAnimation("Scale");
            visual.Scale = target;
            return;
        }

        visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, target, spring));
    }

    /// <summary>出没：淡入淡出（第一次画直接摆好）。</summary>
    private static void Show(FrameworkElement element, bool shown, bool animate)
        => Motion.Fade(element, shown ? 1f : 0f, animate ? MotionCurves.FadeInSeconds : 0.001);
}
