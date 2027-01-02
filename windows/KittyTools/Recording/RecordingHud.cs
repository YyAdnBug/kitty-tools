// 录屏的控制条（第四版第 2 批；PLAN-v9 R6 R7；PLAN-v43 R230 照 mac RecordingHUD 整体对齐）：深色 HUD，高 40、按钮 32 × 32、分隔线，
// 可以拖动。摆在哪的先后同 mac（PLAN-v52，HudPlacement.Anchor）：这一次拖过的录制条那里 → 这块屏上拖过控制条的地方 → 整屏录制在底部居中 →
// 录制条原来的位置（右边线对着它的右边线）。
// 倒数态：[3 秒后开始] ｜ [✕]：数字 22 号半粗、每跳一个数 pop，「秒后开始」12 号次要色；点数字马上开始，✕ / Esc 取消。
//   栏收在 ✕ 后面、右边线比录制态短一个 ■（mac 00d6e777「不留空位」）：数到 0 换成录制态时往右长出 ■，✕ 不动、■ 落在录制条的 ● 上。
// 录制态：[● 0:12][声音图标 / GIF] ｜ [画笔][箭头][矩形][摄像头][⏸] ｜ [✕][■]：红点 8 呼吸（暂停时换成暂停记号）；计时 13 号半粗等宽数字，每秒变了的那几位往上滚
//   （TickerText，暂停时变灰停住；录成 GIF 的最后 10 秒变橙、写「0:52 / 1:00」）；平时只有画笔一颗，画着的时候三颗都在、正用的那颗强调色（PLAN-v66，RecordPen）；
//   两个只读的声音图标（录 = 强调色，不录 = 灰的带斜杠，中途断了 = 橙色带斜杠）、录成 GIF 时换成只读的
//   「GIF」小标（PLAN-v43 R224）；摄像头 = 录制条那颗同样的图，录制中途开 / 关小窗（PLAN-v52，RecordCamera.ToggleAsync）；⏸ / ▶ 暂停继续；✕ 放弃点两下（第一下变危险色，2 s 不点恢复，双击不算两下；移到回收站，提示上能放回）；■ 停止 = 28 的强调色实心圆。
//   没有文字按钮、没有橙字备注（mac 没有）：断了的那一路图标变橙、读屏念一句；选的麦克风没连着开录时出一条提示。
// 宽度跟着内容走（同 mac）：第一次按那一态的宽摆位置，之后换态、计时多一位、画笔展开时右边线不动、走弹簧（HudWidth）。
// 延时截图的倒数也是这一条的倒数态（mac ShotCountdown，DelayedShot.cs）：自己另开一条（_shot），录着屏时也能按；在鼠标那块屏的底部正中，
// 那里已经有录屏、录音的控制条就停在它上面。
// 设 WDA_EXCLUDEFROMCAPTURE，尽量不录进画面（GDI 抓屏对它不一定生效，报告里会说明）。
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed partial class RecordingHud
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    /// <summary>
    /// ■ 那一格（钮 28 + 间距 2 + 和 ✕ 多隔的 2）：倒数的栏比录制态短这么多。块 4 复查 A27 把 AccentCircleButton 从「32 的按钮里一个 28 的圆」
    /// 改成按钮本身就是 28，并 PLAN-v38 时跟着从 36 改成 32。
    /// </summary>
    private const double StopSlot = 32;

    private static RecordingHud? _instance;

    /// <summary>延时截图的倒数：和录屏的那一条各是各的（录着屏时也能延时截图）。</summary>
    private static RecordingHud? _shot;

    /// <summary>这一条数的是延时截图：读屏的话、点了去哪和录屏的不一样，也不接录制条、不用掉它记下的位置。</summary>
    private readonly bool _shoots;

    /// <summary>
    /// 录制条在屏幕上的位置（遮罩关之前 ScreenshotSession 记下来的，物理像素）：HUD 接在这里、右边线对着它（PLAN-v43，mac 用录制条的摆法，
    /// 靠右、居中都对得上）。用一次就清掉；没有（录制条没露着）时按 HudPlacement 摆。
    /// Dragged：录制条是拖到那里的，控制条一定接在它那里，压过这块屏记着的位置，也不记成这块屏的（录制条拖开只管那一个选区）。
    /// </summary>
    internal static (PixelBounds Bar, bool Dragged)? Anchor { get; set; }

    /// <summary>录制条的宽（DIP）不知道时（自检、调试直接开录）按它估控制条占多宽（录制条现在 301）。</summary>
    private const double EstimatedWidthDip = 301;

    /// <summary>HUD 高 40（同录制条和 mac）。</summary>
    private const double HeightDip = 40;

    /// <summary>整屏录制时离可见区底边（mac 24）。</summary>
    private const double BottomDip = 24;

    /// <summary>拖过的位置（mac：按屏记在内存里、这次运行有效，和录音条分开记）：按那块屏的工作区认，记录制态的右边线和底边（物理像素）。</summary>
    private static readonly Dictionary<string, PointInt32> Dragged = new();

    /// <summary>R33 截图自检（WindowShot）用：当前这扇窗口的 HWND，没开就是 0。</summary>
    internal static IntPtr HandleForProbe =>
        _instance is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(_instance._window);

    private readonly Window _window;
    private readonly Border _root;

    /// <summary>栏里的内容：贴右边（宽度缓动时 ✕ ■ 留在原地、不被窗口边裁掉）。</summary>
    private readonly Grid _content = new() { HorizontalAlignment = HorizontalAlignment.Right };

    /// <summary>还没露面：第一次进倒数 / 录制态时按那一态的宽摆在这个选区旁边（Fit）。</summary>
    private PixelBounds? _region;
    private bool _counting;
    private readonly StackPanel _countdownPanel;
    private readonly Button _countdownButton;
    private readonly TextBlock _countdownNumber;
    private readonly StackPanel _recordingPanel;
    private readonly HudParts.Dot _dot = new();
    private readonly TickerText _timer;
    private readonly SolidColorBrush _timerBrush = new(HudParts.Text);
    private readonly HudWidth _width;
    private readonly StackPanel _sources;
    private readonly FontIcon _systemIcon;
    private readonly FontIcon _microphoneIcon;
    private readonly FrameworkElement _gifTag;
    private readonly Button _abandon;
    private readonly Button _camera;
    private readonly HudParts.PauseButton _pause;

    /// <summary>在画面上画：画笔、箭头、矩形（RecordPenRules.Tools 的先后）。</summary>
    private readonly Button[] _pens;

    /// <summary>「快到 1 分钟了」念过了（一段只念一次）。</summary>
    private bool _saidClosing;

    /// <summary>计时上一次画成的是不是暂停着（变淡只在换的那一下做）。</summary>
    private bool _dimmed;

    /// <summary>摄像头那颗上一次画的是开还是关（换了才换图、淡入）。</summary>
    private bool? _cameraOn;
    private DispatcherQueueTimer? _tick;
    /// <summary>✕ 什么时候点的第一下（还红着）；2 秒没再点由 _disarm 恢复成 null。</summary>
    private long? _armedAt;
    private DispatcherQueueTimer? _disarm;
    private string? _lastNote;
    /// <summary>不倒数时 HUD 一出来 ■ 就落在刚点过的 ● 上：这一刻之前不认 ■（mac ignoresStop；快捷键、托盘照常停）。</summary>
    private long _ignoreStopUntil;

    private RecordingHud(PixelBounds region, bool shoots)
    {
        MemoryProbe.Watch(this);
        _region = region;
        _shoots = shoots;
        _window = new Window { Title = shoots ? T("延时截图") : L10n.Id("record.noun.screen", "录屏") };
        HudFrame.Apply(_window);

        // ---- 倒数态：[3 秒后开始] ｜ [✕]
        _countdownNumber = new TextBlock
        {
            Foreground = new SolidColorBrush(HudParts.Text),
            FontSize = 22,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        var countdownLabel = new TextBlock
        {
            Text = T("秒后开始"),
            Foreground = new SolidColorBrush(HudParts.Secondary),
            FontSize = 12,
            // 和数字对齐基线（mac firstTextBaseline）：都贴底，小字再抬起两种字号基线以下差的那一截（约字号的四分之一）
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, (22 - 12) * 0.25),
        };
        _countdownButton = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children = { _countdownNumber, countdownLabel },
            },
            Height = 32,
            MinHeight = 0,
            Padding = new Thickness(8, 0, 8, 0),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            AllowFocusOnInteraction = false,
        };
        HudParts.Skin(_countdownButton);
        ToolTipService.SetToolTip(_countdownButton, T("马上开始"));
        Action start = shoots ? DelayedShot.Now : RecordingCountdown.StartNow;
        _countdownButton.Click += (_, _) => start();
        // 提示「取消（Esc）」只在 Esc 挂上了时写（同 mac：挂不上就只写「取消」）
        var cancel = HudParts.Icon(Glyphs.Close, HoldsEscape ? T("取消（Esc）") : T("取消"), T("取消"));
        Action stopCounting = shoots ? DelayedShot.Cancel : RecordingCountdown.Cancel;
        cancel.Click += (_, _) => stopCounting();
        _countdownPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Children = { _countdownButton, HudParts.Separator(), cancel },
        };

        // ---- 录制态：[● 0:12][声音图标 / GIF] ｜ [摄像头][⏸] ｜ [✕][■]
        _timer = new TickerText(13, _timerBrush, animated: !Motion.Reduced, direction: 1, fontWeight: Microsoft.UI.Text.FontWeights.SemiBold)
        {
            VerticalAlignment = VerticalAlignment.Center,
            Text = "0:00",
        };
        // 红点离栏边 12、和计时隔 6、计时右边留 6（mac makeClock）；红点那一格 10 宽、点 8，两边各多出来的 1 从边距里扣掉
        var clock = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(7, 0, 6, 0),
            Children = { _dot.View, _timer },
        };
        _systemIcon = SourceIcon();
        _microphoneIcon = SourceIcon();
        // 两个声音图标各占 20、隔 2，右边留 4（mac makeSound）
        _sources = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
            Children =
            {
                new Grid { Width = 20, Children = { _systemIcon } },
                new Grid { Width = 20, Children = { _microphoneIcon } },
            },
        };
        // 录成 GIF 的只读小标（mac makeGIFTag：28 × 32 + 右边 4，强调色实心）
        _gifTag = new Grid
        {
            Width = 28,
            Height = 32,
            Margin = new Thickness(0, 0, 4, 0),
            Visibility = Visibility.Collapsed,
            Children = { SelectionOverlayWindow.GifBadge(true) },
        };
        HudParts.Describe(_gifTag, T("录成 GIF：不带声音，最长 1 分钟"), T("录成 GIF"));
        _camera = HudParts.Icon(string.Empty, string.Empty, string.Empty);
        _camera.Click += (_, _) => _ = RecordCamera.ToggleAsync();
        RefreshCamera();
        RecordCamera.Changed += RefreshCamera;
        _pens = RecordPenRules.Tools.Select(tool =>
        {
            var button = HudParts.Icon(SelectionOverlayWindow.ToolGlyph(tool), string.Empty, string.Empty);
            button.Click += (_, _) => RecordPen.Toggle(tool);
            return button;
        }).ToArray();
        ShowPens();
        RecordPen.Changed += RefreshPens;
        _pause = new HudParts.PauseButton(RecordingHost.TogglePause);
        _pause.Show(paused: false, T("暂停录屏"));
        _abandon = HudParts.Icon(Glyphs.Close, RecordingHost.DiscardTip(audio: false, armed: false), T("放弃录制"));
        _abandon.Click += (_, _) => Abandon();
        var stopKey = HotKeyManager.FormatFor(HotKeyActions.Record);
        var stop = HudParts.Stop(
            stopKey == "未设置" ? T("停止并保存") : T("停止并保存（{0}）", stopKey), T("停止并保存"));
        // ✕ 和 ■ 隔 4（栏的间距 2 + 2，同 mac setCustomSpacing(4, after: closeButton)）
        stop.Margin = new Thickness(2, 0, 0, 0);
        stop.Click += (_, _) =>
        {
            if (Environment.TickCount64 >= _ignoreStopUntil)
            {
                RecordingHost.Stop();
            }
        };
        _recordingPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Children =
            {
                clock, _sources, _gifTag, HudParts.Separator(), _pens[0], _pens[1], _pens[2], _camera, _pause.View, HudParts.Separator(), _abandon, stop,
            },
        };
        // 倒数 → 录制：两排交叉淡变（mac crossfade(stack)）。旧的收起时系统替它淡出，新的在 EnterRecording 里淡入
        Motion.FadeOnCollapse(_countdownPanel, MotionCurves.CrossfadeSeconds);

        _content.Children.Add(_countdownPanel);
        _content.Children.Add(_recordingPanel);

        // 铺满整扇窗口：圆角、阴影、发丝线由 DWM 画（HudFrame）。HUD 永远深色（悬停提示、焦点框跟着深色，同 mac）
        _root = new Border
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            // 左 4、右 6（mac 栏的 edgeInsets：右端是圆钮，多留一点）；计时、倒数的字各自再留 8
            Padding = new Thickness(4, 4, 6, 4),
            Child = _content,
        };
        // 读屏：整条是「录屏控制」（延时截图的叫「延时截图」），读数「3 秒后开始」「已录 12 秒」（mac RecordingHUD 的组名和值）
        AutomationProperties.SetName(_root, shoots ? T("延时截图") : T("录屏控制"));
        _width = new HudWidth(_window, _root);
        HudFrame.EnableDrag(_window, _root, at =>
        {
            // 倒数的栏比右边线短一个 ■：记的是录制态的右边线
            var display = HudFrame.DisplayOf(_window);
            var extra = _counting ? (int)Math.Round(StopSlot * display.Scale) : 0;
            Dragged[display.Work.ToString()] = new PointInt32(at.X + extra, at.Y);
        });
        _window.Content = _root;
    }

    /// <summary>临时 Esc 挂上了没有：各问各的倒数。</summary>
    private bool HoldsEscape => _shoots ? DelayedShot.HoldsEscape : RecordingCountdown.HoldsEscape;

    /// <summary>
    /// 第一次（进了倒数或录制态之后）：按这一态内容的宽放在选区旁边（HudPlacement），露面；之后内容变了只改宽、右边线不动。
    /// 倒数态按「再加一个 ■」摆、再把 ■ 那一截让出来：右边线对着录制态（= 录制条）的右边线往左一个 ■。
    /// </summary>
    private void Fit(double growRightDip = 0)
    {
        if (_region is not { } region)
        {
            _width.Fit(growRightDip);
            return;
        }

        _region = null;
        var display = Displays.AtPoint(
            region.Left + region.Width / 2, region.Top + region.Height / 2);
        var client = Place(region, display, HudFrame.ContentWidth(_root), _counting ? StopSlot : 0, takesBar: !_shoots);
        if (_shoots)
        {
            client = ClearOfOthers(client, display);
        }
        else
        {
            Anchor = null;
        }

        _window.AppWindow.MoveAndResize(HudFrame.WithFrame(_window, client));
        var hwnd = (IntPtr)WinRT.Interop.WindowNative.GetWindowHandle(_window);
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") != "1")
        {
            // 录制时不把自己录进去；截图自检时用 KITTY_HUD_CAPTURE=1 关掉，才能在截图里看到它。
            SetWindowDisplayAffinity(hwnd, 0x11);
        }

        // 接在录制条原来的位置淡入（mac settle 淡入，不再「长出」一次）。画上第一帧再露面（WindowReveal：不然第一次打开时先是一块黑）。
        // 倒数时出来的连底板一起淡（PanelStandIn）；已经在录的不盖那张照片：它不在「不录进去」里，会录进视频
        HudParts.Hide(_content);
        _width.Prepare();
        WindowReveal.WhenDrawn(_window, () => _window.AppWindow.Show(false), () => HudParts.Appear(_content), fades: _counting);
        Log.Info(_shoots ? "screenshot.delayed-hud-shown" : "record.hud-shown");
    }

    /// <summary>
    /// 延时截图的倒数让着录屏、录音的控制条：要摆的地方已经有一条，就停在它上面隔 8（上面没地方就在下面），两条都点得到
    /// （mac 后出来的盖住先出来的）。
    /// ponytail: 只在出来的那一下看；倒数那几秒里才打开的录音条会盖上来，要躲就在 AudioHud 摆位置时也看一眼。
    /// </summary>
    private static RectInt32 ClearOfOthers(RectInt32 client, Displays.Display display)
    {
        var gap = (int)Math.Round(HudPlacement.GapDip * display.Scale);
        foreach (var other in new[] { HandleForProbe, AudioHud.HandleForProbe })
        {
            if (other == IntPtr.Zero || WindowReveal.FrameOf(new HWND(other)) is not { IsEmpty: false } taken ||
                client.X >= taken.Right || taken.X >= client.X + client.Width || client.Y >= taken.Bottom || taken.Y >= client.Y + client.Height)
            {
                continue;
            }

            var above = taken.Y - gap - client.Height;
            client.Y = above >= display.Work.Top ? above : taken.Bottom + gap;
        }

        return client;
    }

    /// <summary>
    /// 第一次摆在哪（客户区，物理像素；先后在 HudPlacement.Anchor）。widthDip 是内容的宽；reserveDip：倒数态比录制态短的那个 ■，
    /// 右边线往左让这么多，换成录制态时往右长回来。byDefault：不看录制条、也不看拖到过哪；takesBar：false 只是不看录制条（延时截图的倒数）。
    /// </summary>
    private static RectInt32 Place(
        PixelBounds region, Displays.Display display, double widthDip, double reserveDip, bool byDefault = false, bool takesBar = true)
    {
        var dock = takesBar && !byDefault ? Anchor : null;
        var work = display.Work;
        var reserve = (int)Math.Round(reserveDip * display.Scale);
        var height = (int)Math.Round(HeightDip * display.Scale);
        var width = Math.Max(1, (int)Math.Ceiling(widthDip * display.Scale));
        var lowest = Math.Max(work.Top, work.Bottom - height);
        var remembered = Dragged.TryGetValue(work.ToString(), out var at) && !byDefault;
        // 整屏录制：选区铺满整块屏才算（同 mac 的 region == screen.frame）；盖住工作区、没盖任务栏的是选区录制，接在录制条那里
        var screen = Displays.MonitorBoundsAt(region.Left + region.Width / 2, region.Top + region.Height / 2);
        var fullScreen = region.Left <= screen.Left && region.Top <= screen.Top && region.Right >= screen.Right && region.Bottom >= screen.Bottom;
        switch (HudPlacement.Anchor(dock is not null, dock?.Dragged == true, remembered, fullScreen))
        {
            case HudAnchor.RecordBar:
                // 右边线对着录制条的，竖着对齐它的中线
                var bar = dock!.Value.Bar;
                return new RectInt32(
                    HudPlacement.RightAnchoredX(bar.Right - reserve, width, work.Left, work.Right),
                    Math.Clamp(bar.Top + (bar.Height - height) / 2, work.Top, lowest), width, height);
            case HudAnchor.Dragged:
                // 放回拖到的地方（记的是录制态的右边线、底边），夹在工作区里
                return new RectInt32(
                    HudPlacement.RightAnchoredX(at.X - reserve, width, work.Left, work.Right),
                    Math.Clamp(at.Y - height, work.Top, lowest), width, height);
            case HudAnchor.BottomCenter:
                // 按这一态自己的宽居中（同 mac，不给 ■ 留位置）：换成录制态时往右长出 ■
                return new RectInt32(
                    work.Left + (work.Width - width) / 2,
                    work.Bottom - height - (int)Math.Round(BottomDip * display.Scale), width, height);
            default:
                var placement = HudPlacement.Compute(
                    region.Left, region.Top, region.Right, region.Bottom,
                    work.Left, work.Top, work.Right, work.Bottom,
                    display.Scale, widthDip + reserveDip, alignRight: SettingsService.Current.ScreenshotToolbarAlign != "center");
                return new RectInt32(placement.X, placement.Y + (placement.Height - height) / 2, width, height);
        }
    }

    /// <summary>
    /// 控制条占的那一块（屏幕物理像素），摄像头小窗让开它：出来了就是此刻的位置；还没出来（倒数前）按录制条那么宽估——
    /// 控制条接在录制条那里、不比它宽（mac cameraAvoid）。
    /// </summary>
    internal static PixelRect Occupies(PixelBounds region)
    {
        if (_instance is { _region: null } hud)
        {
            var (position, size) = (hud._window.AppWindow.Position, hud._window.AppWindow.Size);
            return new PixelRect(position.X, position.Y, size.Width, size.Height);
        }

        var display = Displays.AtPoint(region.Left + region.Width / 2, region.Top + region.Height / 2);
        var place = Place(region, display, Anchor is { } anchor ? anchor.Bar.Width / display.Scale : EstimatedWidthDip, 0);
        return new PixelRect(place.X, place.Y, place.Width, place.Height);
    }

    /// <summary>
    /// 控制条默认摆在哪（屏幕物理像素）：按键胶囊放在它上面（RecordingOverlay.KeysBottom）。宽按 200 估，只影响水平位置。
    /// ponytail: 拖过的不跟（同 mac），拖到胶囊那里会叠着；要让开就在拖完时告诉 InputOverlay。
    /// </summary>
    internal static PixelRect DefaultFrame(PixelBounds region)
    {
        var display = Displays.AtPoint(region.Left + region.Width / 2, region.Top + region.Height / 2);
        var place = Place(region, display, 200, 0, byDefault: true);
        return new PixelRect(place.X, place.Y, place.Width, place.Height);
    }

    /// <summary>
    /// 摄像头那颗跟着小窗走（mac RecordingHUD.setCamera）：图、提示同录制条那颗；正在开（还没画面、小窗没露）时按开着画、淡一半。
    /// </summary>
    private void RefreshCamera()
    {
        var on = RecordCamera.IsShown || RecordCamera.IsOpening;
        _camera.Opacity = RecordCamera.IsOpening ? 0.5 : 1;
        if (_cameraOn == on)
        {
            return;
        }

        var mark = SelectionOverlayWindow.CameraMark(on);
        _camera.Content = mark;
        if (_cameraOn is not null)
        {
            // 开关换图（mac .replace，同 Motion.SwapGlyph）
            Motion.Grow(mark, 0.6f);
        }

        _cameraOn = on;
        var state = on ? T("摄像头：开") + "\n" + T("小窗能拖动，在录制区域里的部分会录进画面") : T("摄像头：关");
        HudParts.Describe(_camera, state, state);
    }

    /// <summary>开始画、换了一样、不画了：展开成三颗 / 收回一颗，栏跟着变宽（mac setDrawing：三颗当场换，动的只有栏宽）。</summary>
    private void RefreshPens()
    {
        ShowPens();
        if (_recordingPanel.Visibility == Visibility.Visible)
        {
            Fit();
        }
    }

    private void ShowPens()
    {
        for (var index = 0; index < _pens.Length; index++)
        {
            var tool = RecordPenRules.Tools[index];
            var on = RecordPen.Tool == tool;
            _pens[index].Visibility = RecordPen.Tool is null && tool != AnnotationKind.Pen ? Visibility.Collapsed : Visibility.Visible;
            HudParts.SetIcon(_pens[index], SelectionOverlayWindow.ToolGlyph(tool), on ? Theme.Shot.Accent : HudParts.Text);
            var title = on ? T("不画了（Esc）") : RecordPen.Tool is null ? T("在画面上画，几秒后自己淡掉") : T(AnnotationKinds.Title(tool));
            HudParts.Describe(_pens[index], title, title);
        }
    }

    /// <summary>提到最前面（画布盖上来之后：控制条在被录的区域里也要一直点得到，mac 把 HUD 抬高一层）。</summary>
    public static void Raise()
    {
        if (_instance is { _region: null } hud)
        {
            SetWindowPos(
                WinRT.Interop.WindowNative.GetWindowHandle(hud._window), -1 /* HWND_TOPMOST */, 0, 0, 0, 0,
                0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
        }
    }

    /// <summary>倒数开始时就出控制条（R6，同 mac：倒数时录制条已经在了）。</summary>
    public static void ShowCountdown(PixelBounds region, int seconds)
    {
        _instance ??= Create(region);
        _instance?.EnterCountdown(seconds);
    }

    /// <summary>倒数走了一秒：换数字。</summary>
    public static void Countdown(int remaining) => _instance?.EnterCountdown(remaining);

    /// <summary>延时截图开始倒数：鼠标那块屏底部正中（这块屏上拖过控制条的放在拖到的地方，和录屏共用一份，同 mac）。</summary>
    public static void ShowShotCountdown(int seconds)
    {
        HideShotCountdown();
        PInvoke.GetCursorPos(out var cursor);
        var screen = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
        _shot = Create(new PixelBounds(screen.Left, screen.Top, screen.Right, screen.Bottom), shoots: true);
        _shot?.EnterCountdown(seconds);
    }

    /// <summary>延时截图又走了一秒。</summary>
    public static void ShotCountdown(int remaining) => _shot?.EnterCountdown(remaining);

    /// <summary>延时截图数完、取消了：当场收掉。</summary>
    public static void HideShotCountdown()
    {
        if (_shot is { } hud)
        {
            _shot = null;
            hud.Close();
        }
    }

    /// <summary>开录：倒数时出来的那一条原地换成录制态；没倒数就新开一条。</summary>
    public static void Show(PixelBounds region)
    {
        _instance ??= Create(region);
        _instance?.EnterRecording();
    }

    private static RecordingHud? Create(PixelBounds region, bool shoots = false)
    {
        try
        {
            return new RecordingHud(region, shoots);
        }
        catch (Exception ex)
        {
            Log.Warn($"record.hud-failed {ex.GetType().Name}");
            return null;
        }
    }

    private void EnterCountdown(int remaining)
    {
        _countdownNumber.Text = remaining.ToString(System.Globalization.CultureInfo.InvariantCulture);
        AutomationProperties.SetName(_countdownButton, _shoots ? T("马上开始") : T("{0} 秒后开始录屏，点一下马上开始", remaining));
        AutomationProperties.SetHelpText(_root, T("{0} 秒后开始", remaining));
        var next = _counting;
        if (!_counting)
        {
            _counting = true;
            _countdownPanel.Visibility = Visibility.Visible;
            _recordingPanel.Visibility = Visibility.Collapsed;
            HudParts.Announce(_root, _shoots
                ? HoldsEscape ? T("{0} 秒后截图，按 Esc 取消", remaining) : T("{0} 秒后截图", remaining)
                : HoldsEscape ? T("{0} 秒后开始录屏，按 Esc 取消", remaining) : T("{0} 秒后开始录屏", remaining));
        }

        if (next)
        {
            // 每跳一个数只缩放 0.85 → 1（mac pop，不淡）；第一个数不跳
            HudParts.Pop(_countdownNumber);
        }

        Fit();
        // 宽按第一个数定下来（mac 倒数钮的宽是建的时候量的）：延时截图从 10 数到 9 时栏不缩、✕ 不挪
        _countdownButton.MinWidth = Math.Max(_countdownButton.MinWidth, _countdownButton.DesiredSize.Width);
    }

    private void EnterRecording()
    {
        if (_tick is not null)
        {
            return;
        }

        // 倒数过（第一次摆位置已经做了）：往右长出 ■；没倒数：头一小段（系统的双击间隔）不认 ■
        var grow = _counting && _region is null ? StopSlot : 0;
        var fromCountdown = _counting;
        if (!_counting)
        {
            _ignoreStopUntil = Environment.TickCount64 + Math.Min(1000, GetDoubleClickTime());
        }

        _counting = false;
        if (fromCountdown)
        {
            HudParts.LeaveInPlace(_countdownPanel, _content);
        }

        _countdownPanel.Visibility = Visibility.Collapsed;
        _recordingPanel.Visibility = Visibility.Visible;
        _gifTag.Visibility = RecordingHost.AsGif ? Visibility.Visible : Visibility.Collapsed;
        _dot.Show(paused: false);
        // 从倒数换过来的整排淡入，倒数那一排同时淡出（mac 换形态淡变）
        if (fromCountdown)
        {
            Motion.FadeIn(_recordingPanel, MotionCurves.CrossfadeSeconds);
        }

        ShowClock();
        Refresh(grow);
        _tick = WindowRelease.CreateTimer(_window, () =>
        {
            // 计时跟录屏走（暂停的时间不算，PLAN-v26 V1）
            ShowClock();
            Refresh();
        });
        _tick.Interval = TimeSpan.FromSeconds(1);
        _tick.Start();
        HudParts.Announce(_root, T("开始录屏"));
    }

    /// <summary>暂停 / 继续了：⏸ ↔ ▶、红点换暂停记号、计时变灰停住（mac：暂停时计时 HUD.secondaryText）。</summary>
    public static void RefreshPause()
    {
        if (_instance is not { } hud)
        {
            return;
        }

        var paused = RecordingHost.IsPaused;
        var title = paused ? T("继续录屏") : T("暂停录屏");
        hud._pause.Show(paused, title);
        hud._dot.Show(paused);
        hud.ShowClock();
        HudParts.Announce(hud._root, paused ? T("已暂停") : T("已继续"));
        hud.Fit();
    }

    /// <summary>
    /// 计时那一行和读屏读的值（mac applyClock）：录成 GIF 的最后 10 秒变橙、后面带上「/ 1:00」，念一句快到了；暂停着是次要的灰、停住。
    /// 换颜色是整行换、不滚。
    /// </summary>
    private void ShowClock()
    {
        var paused = RecordingHost.IsPaused;
        var (text, closing) = GifRules.Clock(RecordingHost.ElapsedMs / 1000, RecordingHost.AsGif);
        var color = closing && !paused ? HudParts.Caution : HudParts.Text;
        if (!_timerBrush.Color.Equals(color))
        {
            // 字没变时 TickerText 不重画：先清掉，这一帧里按新颜色整行排一遍
            _timerBrush.Color = color;
            _timer.Text = string.Empty;
        }

        _timer.Text = text;
        if (paused != _dimmed)
        {
            _dimmed = paused;
            Motion.Fade(_timer, paused ? (float)HudParts.PausedOpacity : 1f, MotionCurves.CrossfadeSeconds);
        }

        if (closing && !_saidClosing)
        {
            _saidClosing = true;
            HudParts.Announce(_root, T("GIF 最长 1 分钟，快到了"));
        }

        Speak();
    }

    private static FontIcon SourceIcon() => new()
    {
        FontSize = 16.8,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>两个只读的声音图标（R7）：录不录跟着开录时的设置，备注里说哪一路断了就把那个图标换成橙色带斜杠的。</summary>
    private void Refresh(double growRightDip = 0)
    {
        var note = RecordingHost.LiveNote;
        if (note != _lastNote)
        {
            _lastNote = note;
            if (note == AudioCaptureSet.MicrophoneFallbackText)
            {
                // 选的麦克风没连着、用了系统默认的（F12，mac 开录时岛上「选的麦克风不在」）：照样在录，图标不染橙
                NoticeHost.ShowWith(T("选的麦克风不在"), note, NoticeTone.Warning, Glyphs.MicrophoneOff, null);
            }
            else if (!string.IsNullOrEmpty(note))
            {
                HudParts.Announce(_root, AudioCaptureSet.Full(note));
            }
        }

        var problem = string.IsNullOrEmpty(note) || note == AudioCaptureSet.MicrophoneFallbackText ? null : AudioCaptureSet.Full(note);
        // 备注是 AudioCaptureSet 按界面语言写的（「系统声音断了」System audio disconnected……），认哪一路照同一种语言的词认、不分大小写。
        // ponytail: 拿显示的字认；备注要是改成别的说法（不带「系统声音」「麦克风」这两个词）就认不出来，到时候给 AudioCaptureSet 加两个标记
        var system = T("系统声音");
        var microphone = T("麦克风");
        _sources.Visibility = !RecordingHost.AsGif && (RecordingHost.WithSystemAudio || RecordingHost.WithMicrophone)
            ? Visibility.Visible
            : Visibility.Collapsed;
        ShowSource(_systemIcon, RecordingHost.WithSystemAudio, problem?.Contains(system, StringComparison.OrdinalIgnoreCase) == true,
            Glyphs.Volume, Glyphs.VolumeOff, system, problem);
        ShowSource(_microphoneIcon, RecordingHost.WithMicrophone, problem?.Contains(microphone, StringComparison.OrdinalIgnoreCase) == true,
            Glyphs.Microphone, Glyphs.MicrophoneOff, microphone, problem);
        Fit(growRightDip);
    }

    /// <summary>
    /// 一个声音图标（mac 录制 HUD 的只读声音图标）：录 = 强调色；不录 = 灰的带斜杠；中途断了 = 橙色带斜杠（斜杠 + 橙，不只靠颜色）。
    /// 提示「录制中不能开关声音」，断了的写原因。录到一半换成带斜杠的那一下弹出来（mac .replace）。
    /// </summary>
    private static void ShowSource(FontIcon icon, bool on, bool lost, string glyph, string offGlyph, string name, string? problem)
    {
        var shown = on && !lost ? glyph : offGlyph;
        Motion.SwapGlyph(icon, shown);

        icon.Foreground = new SolidColorBrush(lost ? HudParts.Caution : on ? Theme.Shot.Accent : HudParts.Faint);
        // 读屏名字同 mac「系统声音：开 / 关」，断了的「麦克风断开了，后面没有麦克风声音」
        AutomationProperties.SetName(icon, lost ? (problem ?? T("{0}：断了", name)) : on ? T("{0}：开", name) : T("{0}：关", name));
        ToolTipService.SetToolTip(icon, lost && problem is not null ? problem : T("录制中不能开关声音"));
    }

    /// <summary>读屏念一句（收起之前：倒数取消的「已取消」）。</summary>
    public static void Say(string text)
    {
        if (_instance is { } hud)
        {
            HudParts.Announce(hud._root, text);
        }
    }

    public static void Hide()
    {
        if (_instance is not { } hud)
        {
            return;
        }

        _instance = null;
        hud.Close();
        Log.Info("record.hud-hidden");
    }

    private void Close()
    {
        RecordCamera.Changed -= RefreshCamera;
        RecordPen.Changed -= RefreshPens;
        _width.Stop();
        _tick?.Stop();
        _disarm?.Stop();
        try
        {
            HudFrame.Close(_window);
        }
        catch
        {
            // 已经关了。
        }
    }

    /// <summary>✕ 放弃：第一下上膛（图标变危险色、提示「再点一次放弃，会移到回收站」），2 秒里（就是红着的时候）再点才放弃，双击的第二下不算，过了恢复。</summary>
    private void Abandon()
    {
        var now = Environment.TickCount64;
        switch (RecorderRules.PressDiscard(_armedAt, now, GetDoubleClickTime()))
        {
            case DiscardPress.Discard:
                RecordingHost.Abandon();
                return;
            case DiscardPress.Ignore:
                return;
        }

        _armedAt = now;
        _disarm ??= WindowRelease.CreateTimer(_window, Disarm);
        _disarm.Interval = TimeSpan.FromMilliseconds(RecorderRules.DiscardWindowMs);
        _disarm.IsRepeating = false;
        _disarm.Start();
        HudParts.SetIcon(_abandon, Glyphs.Close, HudParts.Danger);
        HudParts.Describe(_abandon, RecordingHost.DiscardTip(audio: false, armed: true), T("再点一次放弃"));
        HudParts.Announce(_root, RecordingHost.DiscardTip(audio: false, armed: true));
    }

    private void Disarm()
    {
        _armedAt = null;
        HudParts.SetIcon(_abandon, Glyphs.Close, HudParts.Text);
        HudParts.Describe(_abandon, RecordingHost.DiscardTip(audio: false, armed: false), T("放弃录制"));
    }

    /// <summary>整条的读数（mac RecordingHUD 的 accessibilityValue）：「已录 12 秒」，暂停时「已暂停，已录 12 秒」（写成「0:12」会念成时刻）。</summary>
    private void Speak()
    {
        var spoken = ShelfCardRules.Spoken((int)(RecordingHost.ElapsedMs / 1000));
        AutomationProperties.SetHelpText(_root, RecordingHost.IsPaused ? T("已暂停，已录 {0}", spoken) : T("已录 {0}", spoken));
    }
}
