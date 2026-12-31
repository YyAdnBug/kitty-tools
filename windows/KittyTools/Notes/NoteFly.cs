// 快速记一条存好后，一张纸条从面板的正文处飞进屏幕边那叠的药丸（mac 0.11.0 手感 F3，Notes/NoteFly.swift；长相在 mac-whisker/notes.md
// 「快速记一条」）。一路怎么飞在 Core 的 NoteDeckLayout.Flight（x spring(0.42, 0.10)、y spring(0.50, 0.10) 两轴时长不同走出一道弧线，
// 尺寸 spring(0.45, 0) 缩成药丸里一道色条那么大；纸色、圆角 0.4 s 换成色条的样子；字、顶上那道色带、阴影头 0.2 s 淡掉），0.65 s 落进去；
// 落点和落进去的那一下在 NoteDeck.Landing / NoteDeckPillWindow.Arrive。不出声、没有角标。
// 做法（PLAN-v45 复查 C §7.4，照 Notice 的透明舞台）：一扇全透明的 WinUI 窗口（TransparentBackdrop + 去掉系统框 + 「玻璃框」扩到整个客户区），
// 大小是起终点的并集外扩一圈（同 mac），纸条是里面一块自己画的纸（纸色、圆角、标题 15 半粗、一行摘要 13、顶上 4 的色带、ThemeShadow 的阴影）；
// 窗口不挪，每帧（CompositionTarget.Rendering）改纸的位置、大小、圆角、颜色和字的透明度。不抢焦点、不进 Alt+Tab、置顶；
// 窗口区域（SetWindowRgn）每帧只留纸条那一块（连阴影），舞台别处的点击落到下面的窗口（mac ignoresMouseEvents）。
// 露面同 Notice：先隐身（DWM cloak）、XAML 画上两帧再显形，不然头一帧是白的；飞完藏起来留着下次用（连记两条时第二张另开一扇）。
// 系统关了动画效果时调用方不飞，照旧出提示（NoteCaptureWindow.FlyAway）；读屏开着照样飞，落进去时药丸念一句（NoteDeckBay.Landing）。
// ponytail: 每帧在界面线程上改一块纸的布局（只有这 0.65 s，面板刚收起、主线程闲着）；要更省就换成合成器里的形状动画。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace KittyTools;

internal static partial class NoteFly
{
    private const int GwlExStyle = -20;
    private const int WsExFlags = 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ | 0x00000020 /* TRANSPARENT */;

    /// <summary>舞台比起终点的并集外扩多少（DIP，同 mac 的 40）：阴影、弹簧冲过头的那一点都在里面。</summary>
    private const double StageMargin = 40;

    /// <summary>窗口区域在纸条四周多留多少（DIP）：阴影画在这一圈里。</summary>
    private const double ShadowRoom = 24;

    private static readonly List<Stage> Idle = new();

    /// <summary>纸条从 start 飞到 end（物理像素：面板的正文那一块、药丸里那一道）。title / excerpt 是纸条上的两行，color 是纸色（Note.Color），
    /// scale 是那块屏的缩放。露出来开始飞时调 begun（面板留着的样子这时拿掉），落进去时调 land；舞台建不成时当场调（那一道照样弹出来）。</summary>
    public static void Fly(string title, string excerpt, int color, RectD start, RectD end, double scale, Action begun, Action land)
    {
        try
        {
            var stage = Idle.Count > 0 ? Idle[^1] : new Stage();
            Idle.Remove(stage);
            stage.Fly(title, excerpt, color, start, end, scale, begun, () =>
            {
                Idle.Add(stage);
                Land(land);
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.fly-failed {ex.GetType().Name}");
            begun();
            Land(land);
        }
    }

    private static void Land(Action land)
    {
        try
        {
            land();
        }
        catch (Exception ex)
        {
            Log.Warn($"notes.fly-land-failed {ex.GetType().Name}");
        }
    }

    /// <summary>一扇透明舞台和里面那张纸条。</summary>
    private sealed class Stage
    {
        private readonly Window _window;
        private readonly IntPtr _hwnd;
        private readonly Canvas _canvas;
        private readonly Border _caster;
        private readonly Border _paper;
        private readonly RectangleGeometry _clip = new();
        private readonly Border _band;
        private readonly StackPanel _words;
        private readonly TextBlock _title;
        private readonly TextBlock _excerpt;

        // 这一趟：起终点（舞台里的 DIP）、纸的颜色、那块屏的缩放、显形开始飞的时刻、落进去之后做什么
        private RectD _start;
        private RectD _end;
        private NoteTone _tone;
        private double _scale = 1;
        private Stopwatch? _clock;
        private int _frames;
        private long _shownAt;
        private Action? _begun;
        private Action? _landed;
        private DispatcherQueueTimer? _fallback;

        public Stage()
        {
            // 根元素一直是深色：透明窗口（TransparentBackdrop + 玻璃框）的根元素是浅色主题时整块舞台画成白的——浅色下纸条外面一块白方框
            // （2026-12-12 --overlay-screen-test 量到；同 Notice 的透明舞台）。主题放在纸和阴影上（Fly 里设）
            _canvas = new Canvas { Background = new SolidColorBrush(Colors.Transparent), RequestedTheme = ElementTheme.Dark };
            // 阴影：一块和纸一样大的底（ThemeShadow 跟着 z 投下去），头 0.2 s 和字一起淡掉；纸本身不带阴影，颜色每帧换
            _caster = new Border
            {
                Translation = new System.Numerics.Vector3(0, 0, 24),
                Shadow = new ThemeShadow(),
                IsHitTestVisible = false,
            };
            _band = new Border { Height = 4, VerticalAlignment = VerticalAlignment.Top };
            _title = new TextBlock
            {
                FontSize = 15,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            };
            _excerpt = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 };
            // 字按起点的宽排好（左右 18、顶上 16、两行隔 4），跟着纸缩、被裁掉（mac NoteFlyView）
            _words = new StackPanel
            {
                Spacing = 4,
                Padding = new Thickness(18, 16, 18, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Children = { _title, _excerpt },
            };
            var inside = new Grid { Children = { _words, _band }, Clip = _clip };
            _paper = new Border { Child = inside, IsHitTestVisible = false };
            _canvas.Children.Add(_caster);
            _canvas.Children.Add(_paper);
            // 读屏不进（mac accessibilityHidden）：落进去时药丸念一句
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(_canvas, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

            _window = new Window
            {
                Title = Paths.ProductName,
                Content = _canvas,
                SystemBackdrop = new TransparentBackdrop(),
            };
            var presenter = OverlappedPresenter.Create();
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
            _window.AppWindow.SetPresenter(presenter);
            _window.AppWindow.IsShownInSwitchers = false;
            _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(_window);
            Frameless.Apply(_hwnd, transparent: true);
            SetWindowLong(_hwnd, GwlExStyle, GetWindowLong(_hwnd, GwlExStyle) | WsExFlags);
            var round = 1; // DWMWCP_DONOTROUND：形状自己画
            DwmSetWindowAttribute(_hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
            // 透明处透出下面（同 Notice R116：不然 DWM 在窗口后面垫着重定向表面，外面是黑的）
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(_hwnd, ref margins);
        }

        public void Fly(string title, string excerpt, int color, RectD start, RectD end, double scale, Action begun, Action landed)
        {
            _tone = NotePaper.Of(color).Tone(Theme.EffectiveTheme == ElementTheme.Dark);
            _scale = scale > 0 ? scale : 1;
            _begun = begun;
            _landed = landed;
            _paper.RequestedTheme = Theme.ElementTheme;
            _caster.RequestedTheme = Theme.ElementTheme;
            // 舞台：起终点的并集外扩一圈（物理像素）；纸条的坐标换成舞台里的 DIP
            var margin = StageMargin * _scale;
            var left = Math.Floor(Math.Min(start.X, end.X) - margin);
            var top = Math.Floor(Math.Min(start.Y, end.Y) - margin);
            var right = Math.Ceiling(Math.Max(start.Right, end.Right) + margin);
            var bottom = Math.Ceiling(Math.Max(start.Bottom, end.Bottom) + margin);
            _window.AppWindow.MoveAndResize(new RectInt32((int)left, (int)top, (int)(right - left), (int)(bottom - top)));
            var unit = _scale;
            RectD Local(RectD rect) => new((rect.X - left) / unit, (rect.Y - top) / unit, rect.Width / unit, rect.Height / unit);
            _start = Local(start);
            _end = Local(end);

            _title.Text = title;
            _title.Foreground = new SolidColorBrush(NoteDeckUi.Rgb(_tone.Ink));
            _excerpt.Text = excerpt;
            _excerpt.Foreground = new SolidColorBrush(NoteDeckUi.Rgb(NotePaper.Mix(_tone.Ink, _tone.Paper, NotePaper.SecondaryOpacity)));
            _excerpt.Visibility = excerpt.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _words.Width = _start.Width;
            _band.Background = new SolidColorBrush(NoteDeckUi.Rgb(_tone.Strip));
            _caster.Background = new SolidColorBrush(NoteDeckUi.Rgb(_tone.Paper));
            Frame(0);

            // 先隐身再露面，XAML 画上两帧再显形、开始计时（同 Notice.Reveal）；一直不来帧最多等 300 ms
            _clock = null;
            _frames = 0;
            _shownAt = Environment.TickCount64;
            Cloak(true);
            CompositionTarget.Rendering += OnRendering;
            ShowWindow(_hwnd, 4 /* SW_SHOWNOACTIVATE */);
            if (_fallback is null)
            {
                _fallback = _window.DispatcherQueue.CreateTimer();
                _fallback.Interval = TimeSpan.FromMilliseconds(300);
                _fallback.IsRepeating = false;
                _fallback.Tick += (_, _) => Begin();
            }

            _fallback.Start();
        }

        private void Begin()
        {
            _fallback?.Stop();
            if (_clock is not null || _landed is null)
            {
                return;
            }

            Cloak(false);
            _frames = 0;
            _clock = Stopwatch.StartNew();
        }

        private void OnRendering(object? sender, object args)
        {
            try
            {
                if (_clock is null)
                {
                    if (++_frames >= 2 && Environment.TickCount64 - _shownAt >= 30)
                    {
                        Begin();
                    }

                    return;
                }

                // 显形要到下一次合成才看得见：晚两帧再拿掉面板留着的样子，不然中间空一帧
                if (_begun is not null && ++_frames >= 2)
                {
                    Began();
                }

                var seconds = _clock.Elapsed.TotalSeconds;
                if (seconds >= NoteDeckLayout.FlightSeconds)
                {
                    Finish();
                    return;
                }

                Frame(seconds);
            }
            catch (Exception ex)
            {
                Log.Warn($"notes.fly-step-failed {ex.GetType().Name}");
                Finish();
            }
        }

        /// <summary>飞到 seconds 秒时的样子：纸的位置、大小、圆角（卡片的 8 收到色条的半高）、颜色（纸色换成色条色），字、色带、阴影淡到哪；
        /// 窗口区域跟着纸条那一块。</summary>
        private void Frame(double seconds)
        {
            var (frame, tint, fade) = NoteDeckLayout.Flight(_start, _end, seconds);
            var card = Theme.Corner("Kitty.Corner.Card").TopLeft;
            var radius = card + (Math.Min(_end.Width, _end.Height) / 2 - card) * tint;
            var width = Math.Max(frame.Width, 1);
            var height = Math.Max(frame.Height, 1);
            foreach (var element in new FrameworkElement[] { _paper, _caster })
            {
                Canvas.SetLeft(element, frame.X);
                Canvas.SetTop(element, frame.Y);
                element.Width = width;
                element.Height = height;
            }

            _paper.CornerRadius = new CornerRadius(radius);
            _caster.CornerRadius = _paper.CornerRadius;
            _paper.Background = new SolidColorBrush(NoteDeckUi.Rgb(NotePaper.Mix(_tone.Strip, _tone.Paper, tint)));
            _clip.Rect = new Windows.Foundation.Rect(0, 0, width, height);
            var shown = 1 - fade;
            _words.Opacity = shown;
            _band.Opacity = shown;
            _caster.Opacity = shown;
            var region = CreateRectRgn(
                (int)Math.Floor((frame.X - ShadowRoom) * _scale), (int)Math.Floor((frame.Y - ShadowRoom) * _scale),
                (int)Math.Ceiling((frame.Right + ShadowRoom) * _scale), (int)Math.Ceiling((frame.Bottom + ShadowRoom) * _scale));
            if (region != IntPtr.Zero && SetWindowRgn(_hwnd, region, true) == 0)
            {
                DeleteObject(region);
            }
        }

        private void Began()
        {
            var begun = _begun;
            _begun = null;
            begun?.Invoke();
        }

        /// <summary>落进去：藏起舞台（留着下次用），调落地。只做一次。</summary>
        private void Finish()
        {
            CompositionTarget.Rendering -= OnRendering;
            _fallback?.Stop();
            Began();
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
            _clock = null;
            var landed = _landed;
            _landed = null;
            landed?.Invoke();
        }

        private void Cloak(bool cloaked)
        {
            var value = cloaked ? 1 : 0;
            DwmSetWindowAttribute(_hwnd, 13 /* DWMWA_CLOAK */, ref value, sizeof(int));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hWnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hWnd, int index, int value);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmExtendFrameIntoClientArea")]
    private static partial int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    /// <summary>成功后区域归系统管，不能再删；失败（返回 0）时自己删。</summary>
    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr hWnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);
}
