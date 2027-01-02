// 截图后的角落缩略图（PLAN-v2 §3.8 / D5，mac 的常驻缩略图；PLAN-v9 S9 R1 R12 照 mac ShotShelf）：
// 复制或快速保存之后，选区那张图飞到屏幕右下角缩成这张卡（用户 2026-12-15 定 PLAN-v42 Q1 照 mac 飞，推翻 0.1.0 的「不飞」；ShotToss.GlideAsync，
// 卡片先隐身着露面、落到了显形）；长截图飞开头那一屏，录屏飞最后一帧、录音的波形图从控制条那里飞（LandAsync，mac landRecording，PLAN-v50）。
// 转出来的 GIF、压缩版、剪出来的一段没有起点，整张在角落里从 0.85 弹出来（ShotToss.PopAsync，mac popsIn）。
// 关了动画效果、录屏开着时照旧直接在右下角淡入（0.2 s）。「截完图放哪」选了「都不要」的照样飞过来，弹完角标停 0.9 秒自己滑走（_brief，mac 不给 linger）。
// 卡片就是截图本身（按选区缩进 200 × 140、不放大，ShelfCardRules.Size，圆角和阴影是系统的）；悬停时盖一层 black 0.35 的蒙层，
// 中间「复制」「保存」两个 HUD 胶囊，左上关闭、右上钉图两个圆钮（PLAN-v7 §3.6）。
// 每块屏各叠各的、最多三张（S9；块 4 复查 A15，mac maxPerScreen）：最新的贴那块屏右下角，旧的往上叠，第四张来时那块屏上最旧那张收掉；
// 每张停 6 秒、悬停时不消失、移开后再等 2.5 秒（同 mac ShotShelf，REVIEW R97）；转 GIF / 压缩的时候、读屏开着时不自己走（复查 A11 A13）。
// 「截完图放哪」选了晾衣绳（PLAN-v35 D4）时不出这张卡，挂到 Clothesline 上。
// 双击打开（存过的打开那个文件，没存的先快速保存、角标换成文件夹再打开——临时文件在看图程序里改了会丢，复查 A14）；
// 右键：复制、存储、钉在屏幕上、在资源管理器中显示（存过以后）、在历史里看、关闭。可以拖到别的程序（拖出去的是 PNG 文件，设置里选了存成 JPG 时是 JPG）。
// 读屏（复查 A11，mac accessibilityName / accessibilityActions）：整张一个元素「截图缩略图」「录屏，1 分 5 秒」，下面是和右键同一份的动作按钮
// （UIA 没有自定义动作，用看不见的按钮代替；悬停层的按钮对读屏藏着，免得念两遍）。
// 不抢前台（复查 B1）：露出不激活；窗口被关掉（Alt+F4 之类）时逐帧那条路跟着停。
// 录屏、录音、GIF 录完也出一张（R1，同一叠；PLAN-v43 R231 照 mac 视频卡 / 录音卡 / GIF 卡对齐）：录屏是封面、GIF 是它自己、录音是波形图
// （画不出来时是麦克风图标 + 文件名）；常显左下角的时长胶囊（GIF 卡写「GIF」）、录屏中间一个播放记号，悬停时让出来；悬停中间「拷贝」（录屏另有
// 「转成 GIF」）、左上关闭、左下在资源管理器中显示、右下「修剪…」「压缩」两颗（录屏；压缩出来的那段没有压缩）；右键「拷贝 / 共享… / 上传并拷贝链接 / 转成 GIF ▸ / 压缩 / 打开 / 修剪… /
// 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」（同 mac 的顺序）；拖出去的是那个文件。
// 设 WDA_EXCLUDEFROMCAPTURE（R12）：录屏时不录进去（截图自检用 KITTY_HUD_CAPTURE=1 放开，同录制条）。
// 右键「共享…」（PLAN-v29 S4，mac 10921d2b）：截图在「存储」后、录制卡在「拷贝」后，给的一律是文件（ShareSheet）；
// 存成 JPG / 按 100% 存（S5）：存储、拷贝成文件、拖出去、双击打开的那一份按 ScreenshotOutput.Format，缩放用卡所在那块屏的。
// 手感（PLAN-v42 R219，mac 31d0ceca / 1d07ba73 手感 F2）：触控板往右扫卡片跟手（往左有阻力），松手时扫得够远或够快就接着手速滑走，
// 否则带着手速弹回；新卡落下时上面的从下往上一张接一张被撞上去（晚 40 ms），收走一张时一张接一张落回；关闭、到点、被挤走往右滑出屏
// （0.28 s easeIn）。都是逐帧挪窗口（只挪不改大小，同一块屏最多 3 扇、不到半秒），纯函数和参数在 Core 的 ShelfSwipe / ShelfCardRules；
// 系统关了动画效果时直接到位，收起时内容 0.2 s 淡掉再关窗口。横扫只认触控板（复查 B12）、方向跟系统的触控板滚动方向；
// 一开始横扫就挂一个 WH_MOUSE_LL 接住后面的横向滚动（卡片挪开、指针底下不是它了也接得住，mac swipeMonitors，复查 A12），松手就摘。
// 样子对齐 mac（PLAN-v42）：HUD 底 #D11C1C1C、字 0.95、内描边 + 外圈 0.5 黑描边（外面套一层 Border）、悬停不变色、按下缩到 0.97（mac PressScale）；
// 录屏卡中间是「拷贝 + 转成 GIF」、录音和 GIF 只有「拷贝」；
// 四角：左上关闭、右下钉图（截图）/ 修剪和压缩（录屏）、左下在资源管理器中显示（存过的截图、录制卡）、右上是强调色的结果角标（拷贝 ✓ / 存过的文件夹名，
// 资源管理器里显示的名字），出现时 0.4 → 1 弹出、带 black 0.25 半径 3 的投影（mac FlyCardBadge）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Streams;

namespace KittyTools;

internal sealed partial class ScreenshotCard : Window
{
    private const double MarginDip = 16;
    private const double GapDip = 10;
    private const double CapsuleHeightDip = 26;
    private const double RoundButtonDip = 22;

    /// <summary>最多叠几张（S9，同 mac ShotShelf）。</summary>
    private const int MaxCards = 3;

    /// <summary>屏幕上的卡，旧的在前。</summary>
    private static readonly List<ScreenshotCard> Stack = new();

    private readonly byte[]? _png;
    private readonly string? _file;
    private readonly ShotKind _kind;
    private readonly PixelBounds _origin;

    /// <summary>边飞边做的拷贝 / 存储（ShotFeedback）：成了是 ""（拷贝）或存到的路径，没成是 null；早做完的、录制的没有。</summary>
    private readonly Task<string?>? _storing;
    private readonly int? _seconds;
    private readonly Displays.Display _display;
    private readonly Image _image;
    private readonly Grid _hoverLayer;
    /// <summary>录制卡常显的那几样（时长 / GIF 胶囊、播放记号），悬停时让给操作；截图卡是 null。</summary>
    private readonly Grid? _marks;
    private readonly Grid _root;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _hideTimer;
    private readonly double _scale;
    private readonly SizeInt32 _size;

    /// <summary>客户区（卡片）的大小，DIP。</summary>
    private readonly double _cardWidth;
    private readonly double _cardHeight;

    /// <summary>「都不要」的那张：不接鼠标，弹完角标停 0.9 秒自己滑走。</summary>
    private readonly bool _brief;

    /// <summary>悬停层中间那排胶囊和忙的时候盖在上面的小转圈（卡片太小放不下时没有）。</summary>
    private StackPanel? _pills;
    private ProgressRing? _busyRing;
    private string? _savedPath;
    private FrameworkElement? _resultBadge;
    private Grid? _hoverGrid;
    private bool _cornersShown;
    private FrameworkElement? _folderButton;
    private bool _hovering;

    /// <summary>这张卡开始的转 GIF / 压缩（mac export）：做的时候不自己滑走，卡片被关掉就取消。</summary>
    private Task? _export;
    private Action? _cancelExport;

    /// <summary>窗口已经关了（Closed）：逐帧、计时器、键都不再碰它。</summary>
    private bool _closed;

    /// <summary>正在拷贝 / 存储 / 存了再打开（mac isBusy）：一次只做一件，胶囊变淡、点不动、中间转圈。</summary>
    private bool _busy;

    /// <summary>读屏用的动作按钮（和右键同一份，看不见；复查 A11）。</summary>
    private StackPanel? _actions;

    /// <summary>点了「共享…」之后的这一刻往后 60 秒：指针移开不按 2.5 秒收走（系统面板开着时卡片没了，面板也跟着没）。</summary>
    private long _sharedUntil;

    /// <summary>图本身的像素宽高（长截图比选区长）；录完的卡没有图时是选区的。</summary>
    private readonly (int Width, int Height) _pixelSize;

    /// <param name="png">截图（图片卡）；录制的卡是封面，可以没有。</param>
    /// <param name="file">录制的那个文件（录制卡）；截图卡是 null。</param>
    /// <param name="origin">选区（屏幕物理像素）：录制的是录的那一块，转出来的没有那一块、是封面的大小。</param>
    /// <param name="display">摆在哪块屏的角落。</param>
    /// <param name="seconds">录屏 / 录音的时长（读屏念「录屏，1 分 5 秒」；取不到是 null）。</param>
    private ScreenshotCard(
        byte[]? png, string? file, ShotKind kind, PixelBounds origin, Displays.Display display, string? savedPath,
        int? seconds = null, bool flying = false, bool brief = false, Task<string?>? storing = null)
    {
        MemoryProbe.Watch(this);
        _flying = flying;
        _brief = brief;
        _png = png;
        _file = file;
        _kind = kind;
        _origin = origin;
        _storing = storing;
        // 不飞的，出卡片时已经存好了（ShotFeedback 等它做完才来）
        _savedPath = savedPath ?? (storing is { IsCompletedSuccessfully: true } done && done.Result is { Length: > 0 } path ? path : null);
        _seconds = seconds;
        _display = display;
        _scale = _display.Scale <= 0 ? 1 : _display.Scale;

        _hideTimer = WindowRelease.CreateTimer(this, () =>
        {
            // 转 GIF / 压缩的时候不走（做完再等 2.5 s）；读屏开着时不自己走（mac A3，WCAG 2.2.1：读屏用户跟不上 6 秒），留到被挤走或自己关
            if (!_hovering && !_held && _export is null && (_brief || !ScreenReader.IsOn))
            {
                CloseCard();
            }
        });
        _hideTimer.Interval = TimeSpan.FromSeconds(brief ? 0.9 : 6);
        _hideTimer.IsRepeating = false;
        _keysTimer = WindowRelease.CreateTimer(this, TakeKeys);
        _keysTimer.Interval = TimeSpan.FromMilliseconds(HoverKeys.DwellMs);
        _keysTimer.IsRepeating = false;

        _pixelSize = png is not null && PngInfo.Size(png) is { } size ? size : (origin.Width, origin.Height);
        // 带阴影边的窗口截图按整张图（连边）的比例排
        var shown = kind == ShotKind.Shot && png is not null ? WindowShadowShot.Framed(png, origin, _scale) : origin;
        var (cardWidth, cardHeight) = kind == ShotKind.Audio
            ? ShelfCardRules.AudioSize
            : ShelfCardRules.Size(shown.Width / _scale, shown.Height / _scale);
        _cardWidth = cardWidth;
        _cardHeight = cardHeight;

        // 靠上：比选区长的（长截图）露开头那一屏（mac topCrop）
        _image = new Image
        {
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
        };
        _image.CanDrag = true;
        _image.DragStarting += OnDragStarting;
        _image.DropCompleted += (_, _) => Unhold();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(_image, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

        _hoverLayer = BuildHoverLayer(cardWidth, cardHeight);

        // CursorHost：起了名字的 Grid 才念得到（普通 Grid 不进读屏树）
        _root = new CursorHost
        {
            // HUD 一律深色：按钮的悬停提示、焦点框跟着深色走。
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            CanDrag = file is not null,
            IsHitTestVisible = !brief,
        };
        // 读屏：整张一个元素（mac accessibilityElement(children: .contain) + accessibilityLabel）
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_root, ShelfCardRules.AccessibilityName(kind, seconds));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(_root, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Content);
        if (file is not null)
        {
            // 录制卡整张都能拖（录音没有图，拖的是空白处）。
            _root.DragStarting += OnDragStarting;
            _root.DropCompleted += (_, _) => Unhold();
        }

        _root.Children.Add(_image);
        if (file is not null)
        {
            _marks = BuildRecordingMarks(kind, compact: cardHeight < 90 || cardWidth < 150);
            // 飞过来的第一帧要和录的那一块一模一样：播放记号和时长落到了才淡进来（mac 和角标同时）
            _marks.Opacity = flying ? 0 : 1;
            _root.Children.Add(_marks);
        }

        _root.Children.Add(_hoverLayer);
        RebuildActions();
        // 右上角的结果角标（mac 落地交接的 ✓ / 存到的文件夹名，录制卡同样有）：一出来就有，飞过来的落到了才弹
        if (!flying)
        {
            ShowResultBadge(cheers: false);
        }

        // 触控板横扫（PLAN-v42 R219）
        _root.PointerWheelChanged += OnWheel;

        _root.PointerEntered += (_, _) =>
        {
            _hovering = true;
            _hideTimer.Stop();
            SetHover(true);
            _keysTimer.Start();
        };
        _root.PointerExited += (_, _) =>
        {
            _hovering = false;
            SetHover(false);
            _keysTimer.Stop();
            ReleaseKeys();
            // ponytail: 系统不告诉共享面板什么时候关，点了共享后 60 秒内移开都等 60 秒
            _hideTimer.Interval = TimeSpan.FromSeconds(Environment.TickCount64 < _sharedUntil ? 60 : 2.5);
            _hideTimer.Start();
        };
        _root.DoubleTapped += (_, _) => _ = OpenAsync();
        _root.RightTapped += OnRightTapped;
        Content = _root;
        WindowRelease.OnClosed(this, OnClosed);

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        // 放开系统给顶层窗口的最小尺寸（宽约 136 像素），细边框和圆角留着：窄的卡会被撑宽、往右多出一截、对不齐上面那几张，图也被拉宽
        // （2026-12-15 --overlay-screen-test 量到；同晾衣绳卡片多一圈框那一类）
        NoteDeckTiny.Allow(WinRT.Interop.WindowNative.GetWindowHandle(this), frameless: false);
        Title = file is null ? T("{0} 截图", Paths.ProductName) : T("{0} 录制", Paths.ProductName);

        // 窗口留着系统的细边框（圆角和阴影靠它），客户区比窗口小一圈：按客户区算卡片，
        // 再把边框加回窗口尺寸。原来直接按窗口尺寸排，图和按钮被挤出底边一截。
        var frameX = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
        var frameY = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        _size = new SizeInt32(
            MonitorLayout.Pixels(cardWidth, _scale) + frameX,
            MonitorLayout.Pixels(cardHeight, _scale) + frameY);

        if (png is not null)
        {
            _ = LoadImageAsync();
        }
    }

    /// <summary>截图自检用（`--ui-snapshots` 的 shot-card / shot-card-hover）。</summary>
    internal static IntPtr HandleForProbe =>
        Stack.Count == 0 ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(Stack[^1]);

    internal static void HoverForProbe()
    {
        if (Stack.Count > 0 && Stack[^1] is var card)
        {
            card._hovering = true;
            card._hideTimer.Stop();
            card.SetHover(true);
        }
    }

    /// <summary>屏上逐帧自检（--overlay-screen-test）：最上面那张照到点时那样滑走。</summary>
    internal static void DismissForProbe()
    {
        if (Stack.Count > 0)
        {
            Stack[^1].Dismiss();
        }
    }

    internal static void CloseForProbe()
    {
        foreach (var card in Stack.ToList())
        {
            card.CloseNow();
        }
    }

    /// <summary>
    /// 长截图、录屏开始：压在那一块上的收走（mac dismiss(covering:)）——卡片在最上层，会挡住滚轮和自动滚动。
    /// 收走一张，上面的会落下来，落下来的也可能压着，收到没有相交的为止。
    /// </summary>
    public static void DismissCovering(PixelBounds region)
    {
        while (Stack.FirstOrDefault(card => !card._leaving && card._placed &&
                   card._baseX < region.Right && card._baseX + card._size.Width > region.Left &&
                   card._yTarget < region.Bottom && card._yTarget + card._size.Height > region.Top) is { } covering)
        {
            covering.Dismiss();
        }
    }

    /// <param name="brief">「都不要」：弹完角标停 0.9 秒自己滑走。</param>
    /// <param name="storing">边飞边做的拷贝 / 存储（见 _storing）。</param>
    public static void Show(byte[] png, PixelBounds origin, string? savedPath = null, bool brief = false, Task<string?>? storing = null)
    {
        try
        {
            // 截完从选区飞过来（用户 2026-12-15 拍板 PLAN-v42 Q1「照 mac 飞过去」，推翻 0.1.0 的「不飞」）：卡片先建好、隐身着，
            // 飞行卡片（ShotToss.GlideAsync）落到它上图的那一块再显形；关了动画效果、录屏开着时照旧直接出来
            var flies = !Motion.Reduced && !RecordingHost.IsRecording && origin.Width > 0 && origin.Height > 0;
            var card = new ScreenshotCard(
                png, null, ShotKind.Shot, origin, DisplayOf(origin), savedPath, flying: flies, brief: brief, storing: storing);
            Add(card);
            if (flies)
            {
                _ = card.FlyInAsync(png);
            }

            Log.Info($"screenshot.card {origin.Width}x{origin.Height}");
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-failed", ex);
        }
    }

    /// <summary>选区在哪块屏上（按中点，mac 同）。</summary>
    private static Displays.Display DisplayOf(PixelBounds region)
        => Displays.AtPoint((region.Left + region.Right) / 2, (region.Top + region.Bottom) / 2);

    /// <summary>转出来、压出来、剪出来的（R1）：没有录的那一块，不飞，在鼠标那块屏的角落里弹出来（或者挂上晾衣绳）。</summary>
    public static void ShowFile(string path, ShotKind kind) => _ = PlaceFileAsync(path, kind, null, null, null);

    /// <summary>
    /// 刚录完存好的那一段（mac landRecording）：记进截图历史，最后一帧（录音是波形图）从录的那一块飞到角落停成卡片，或者飞上晾衣绳；
    /// 「都不要」的弹完角标停 0.9 秒滑走。系统关了动画效果、没取到图时不飞，卡片直接在角落出现（「都不要」就什么都不出）。
    /// 交回飞没飞：飞了的、正常录完的不用再出提示，结果写在角标上（同截图），读屏念一句。
    /// </summary>
    /// <param name="from">从哪儿飞（屏幕物理像素）：录屏是录的那一块，录音是控制条那里；不知道是 null。</param>
    /// <param name="poster">录音的波形图；录屏自己取最后一帧。</param>
    public static async Task<bool> LandAsync(string path, ShotKind kind, PixelBounds? from, byte[]? poster = null)
    {
        var source = ScreenshotSession.ForegroundAppName();
        if (kind == ShotKind.Video)
        {
            try
            {
                // 起飞时铺满录的那一块，比历史里的封面取得大（mac posterMaxSide）
                poster = await ShotHistory.VideoPosterAsync(path, 1600);
            }
            catch (Exception ex)
            {
                Log.Warn($"screenshot.card-poster-failed {ex.GetType().Name}");
            }
        }

        // 编号先定好：飞上晾衣绳那一刻历史多半还没记好
        var id = ShotHistory.NewId();
        _ = ShotHistory.RecordFileAsync(path, kind, poster, id, source);
        return await PlaceFileAsync(path, kind, from, poster, id);
    }

    private static async Task<bool> PlaceFileAsync(string path, ShotKind kind, PixelBounds? from, byte[]? poster, string? id)
    {
        var placement = SettingsService.Current.ShotPlacement;
        if (!File.Exists(path))
        {
            return false;
        }

        // 挂到晾衣绳上（PLAN-v35 D4）；挂不上（历史关着）同「都不要」
        if (placement == "clothesline" && Clothesline.CanPegFile(from))
        {
            return Clothesline.PegFile(path, from, poster, id);
        }

        var brief = placement is "none" or "clothesline";
        var flies = from is not null && poster is not null && !Motion.Reduced;
        if (brief && !flies)
        {
            return false;
        }

        try
        {
            poster ??= kind switch
            {
                ShotKind.Video => await ShotHistory.VideoPosterAsync(path),
                ShotKind.Gif => await File.ReadAllBytesAsync(path),
                _ => null,
            };
            // 弹出来的那扇小窗是分层窗口、录得进去：录着的时候直接淡入（同 Show）
            var pops = !flies && poster is not null && !Motion.Reduced && !RecordingHost.IsRecording;
            var origin = from ?? (poster is not null && await ImageCodec.ReadPngAsync(poster) is { } decoded
                ? new PixelBounds(0, 0, decoded.Width, decoded.Height)
                : default);
            var card = new ScreenshotCard(
                poster, path, kind, origin, from is { } region ? DisplayOf(region) : Displays.AtCursor(), null,
                await SecondsAsync(path, kind), flying: flies || pops, brief: brief);
            Add(card);
            if (flies || pops)
            {
                _ = card.FlyInAsync(poster!, pops);
            }

            Log.Info($"screenshot.file-card {kind} flies={flies} pops={pops}");
            return flies;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.file-card-failed {ex.GetType().Name}");
            return false;
        }
    }

    /// <summary>录屏 / 录音的时长（读屏念「录屏，1 分 5 秒」）：读文件属性，取不到是 null。</summary>
    private static async Task<int?> SecondsAsync(string path, ShotKind kind)
    {
        if (kind is not (ShotKind.Video or ShotKind.Audio))
        {
            return null;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var duration = kind == ShotKind.Video
                ? (await file.Properties.GetVideoPropertiesAsync()).Duration
                : (await file.Properties.GetMusicPropertiesAsync()).Duration;
            return duration > TimeSpan.Zero ? (int)Math.Round(duration.TotalSeconds) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-duration-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static bool _releaseHooked;

    /// <summary>
    /// 放进那一叠：那块屏上满了先收它最旧的（每块屏各叠各的、最多 3 张，复查 A15，mac insert），再排好位置，然后露出来（不激活，复查 B1）、开始计时。
    /// </summary>
    private static void Add(ScreenshotCard card)
    {
        while (Stack.Where(other => !other._leaving && other._display == card._display).ToList() is { Count: >= MaxCards } same)
        {
            same[0].Dismiss();
        }

        if (!_releaseHooked)
        {
            // 划词取词发合成 Ctrl+C 之前：临时挂着的键先撤（复查 B8，mac HoverKeyPanel.releaseAll）
            _releaseHooked = true;
            KeyActivity.Released += () => _keyed?.ReleaseKeys();
        }

        Stack.Add(card);
        Layout();
        // 先摆好位置再露出来；不抢前台（复查 B1：默认的 Show() 会激活）。飞过来的那张隐身着露（照样画、读图），落到了再显形（FlyInAsync）；
        // 不飞的照旧在右下角淡入
        if (card._flying)
        {
            SetCloaked(card.Handle, true);
        }

        card.AppWindow.Show(activateWindow: false);
        card.ExcludeFromCapture();
        KeyActivity.Watch(card, true);
        if (!card._flying)
        {
            // mac 没有飞行卡片交接时窗口淡入 0.2 s（cardFadeIn）
            Motion.FadeIn(card._image, MotionCurves.ReducedFadeSeconds);
            card._hideTimer.Start();
        }
    }

    /// <summary>飞过来（mac FlyCardView）：飞行卡片落到这张卡上图的那一块（窗口左上、客户区那么大），弹簧静下来那一帧显形、弹角标、开始计时。
    /// pops：没有起点的，在那儿从 0.85 弹出来（mac popsIn）。</summary>
    private async Task FlyInAsync(byte[] png, bool pops = false)
    {
        _pops = pops;
        var flight = !pops
            ? await ShotToss.GlideAsync(
                png, _kind == ShotKind.Shot ? WindowShadowShot.Framed(png, _origin, _scale) : _origin, _scale, FlightTarget, Landed)
            : FlightTarget() is { } at
                ? await ShotToss.PopAsync(
                    png, new PixelBounds((int)at.X, (int)at.Y, (int)at.X + at.Width, (int)at.Y + at.Height), _scale, FlightTarget, Landed)
                : null;
        if (flight is null)
        {
            // 飞不起来（图解不出、显卡不给）：当场显形
            Landed();
            return;
        }

        _flight = flight;
        if (!_flying)
        {
            flight.Release();
        }
    }

    /// <summary>
    /// 飞行卡片这一刻落在哪（这张卡上图的那一块 = 客户区：窗口留着系统的细边框，客户区在窗口里左右居中、贴着上沿，
    /// 按窗口左上算会差半圈边框，逐帧量到交接时横着跳 7 像素）；卡片被挤走、关掉了交回 null（不飞了）。
    /// </summary>
    private ShotToss.Landing? FlightTarget()
    {
        if (_closed || _leaving)
        {
            return null;
        }

        var origin = new System.Drawing.Point(0, 0);
        Windows.Win32.PInvoke.ClientToScreen((Windows.Win32.Foundation.HWND)Handle, ref origin);
        return new ShotToss.Landing(origin.X, origin.Y, AppWindow.ClientSize.Width, AppWindow.ClientSize.Height, 0);
    }

    private void Landed()
    {
        if (!_flying)
        {
            return;
        }

        _flying = false;
        if (!_closed)
        {
            SetCloaked(Handle, false);
            if (_marks is not null && !_hovering)
            {
                _marks.Opacity = 1;
            }

            _ = ShowOutcomeAsync();
        }

        _flight?.Release();
        _flight = null;
    }

    /// <summary>
    /// 落到了、也拷好 / 存好了（先到的等后到的，mac Landing.badge）：弹角标、托盘图标弹一下、念一句、开始计时。
    /// 没成的（为什么另有提示）停 0.9 秒滑走，不留下（mac 同）。
    /// </summary>
    private async Task ShowOutcomeAsync()
    {
        if (_storing is not null)
        {
            var stored = await _storing;
            if (stored is null)
            {
                await Task.Delay(900);
                if (!_closed)
                {
                    CloseCard();
                }

                return;
            }

            if (_closed || _leaving)
            {
                return;
            }

            if (stored.Length > 0 && _savedPath is null)
            {
                _savedPath = stored;
                AddFolderButton();
                RebuildActions();
            }
        }

        ShowResultBadge(cheers: !_pops);
        if (!_pops)
        {
            // 转出来的那几样结果在提示里说过了
            Tray.Pop();
            AnnounceResult();
        }

        _hideTimer.Start();
    }

    /// <summary>飞过来的不再出提示，结果念给读屏（mac：截图念角标的意思，录制的念存到哪、多长）。</summary>
    private void AnnounceResult()
    {
        var folder = (_file ?? _savedPath) is { } path && Path.GetDirectoryName(path) is { Length: > 0 } directory
            ? ShellIcons.DisplayName(directory)
            : string.Empty;
        SelectionOverlayWindow.Announce(_root, _kind switch
        {
            ShotKind.Video => T("录屏已保存到「{0}」，{1}", folder, ShelfCardRules.Spoken(_seconds ?? 0)),
            ShotKind.Audio => T("录音已保存到「{0}」，{1}", folder, ShelfCardRules.Spoken(_seconds ?? 0)),
            _ => _savedPath is null ? T("已复制截图") : T("已保存到「{0}」", folder),
        });
    }

    private IntPtr Handle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    /// <summary>飞过来的这张还在路上（隐身着）；飞行卡片（落到了显形时放掉）。</summary>
    private bool _flying;

    /// <summary>不是飞过来的，在角落里弹出来的（转出来、压出来、剪出来的）。</summary>
    private bool _pops;

    private ShotToss? _flight;

    private static unsafe void SetCloaked(IntPtr hwnd, bool cloaked)
    {
        var value = cloaked ? 1 : 0;
        DwmSetWindowAttribute(hwnd, 13 /* DWMWA_CLOAK */, &value, sizeof(int));
    }

    [LibraryImport("dwmapi.dll")]
    private static unsafe partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, int* value, int size);

    /// <summary>
    /// 每块屏各叠各的（复查 A15，mac 按 screen 分）：那块屏上最新的贴右下角，旧的一张张往上叠。新来的那张直接摆好，别的按弹簧挪过去：
    /// 从下往上一张接一张、晚 40 ms（离新卡最近的先动，PLAN-v42 R219）；换了大小的直接摆。
    /// </summary>
    private static void Layout()
    {
        foreach (var display in Stack.Select(card => card._display).Distinct().ToList())
        {
            var scale = display.Scale <= 0 ? 1 : display.Scale;
            var margin = MonitorLayout.Pixels(MarginDip, scale);
            var gap = MonitorLayout.Pixels(GapDip, scale);
            var bottom = display.Work.Bottom - margin;
            var order = 0;
            for (var index = Stack.Count - 1; index >= 0; index--)
            {
                var card = Stack[index];
                if (card._display != display || card._closed)
                {
                    continue;
                }

                var top = Math.Max(display.Work.Top, bottom - card._size.Height);
                var left = display.Work.Right - card._size.Width - margin;
                if (!card._placed || card._baseX != left || card.AppWindow.Size.Width != card._size.Width)
                {
                    NoteDeckTiny.MoveAndResize(
                        WinRT.Interop.WindowNative.GetWindowHandle(card), new RectInt32(left, top, card._size.Width, card._size.Height));
                    card.PlaceAt(left, top);
                }
                else if (Math.Abs(card._yTarget - top) > 0.5)
                {
                    card.MoveY(top, order * ShelfSwipe.Stagger);
                    order++;
                }

                bottom = top - gap;
            }
        }
    }

    /// <summary>R12：录屏时不把角落卡录进去（同录制条）。</summary>
    private void ExcludeFromCapture()
    {
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") == "1")
        {
            return;
        }

        if (!SetWindowDisplayAffinity(WinRT.Interop.WindowNative.GetWindowHandle(this), 0x11))
        {
            Log.Warn($"screenshot.card-affinity-failed {Marshal.GetLastWin32Error()}");
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    /// <summary>
    /// 悬停层（照 mac ShotShelf 的卡片，PLAN-v42 样式对齐）：蒙层 + 中间的胶囊 + 角上的圆钮。平时透明、不接点击。
    /// 中间：截图「拷贝 / 存储 /（历史开着）改标注」，录屏「拷贝 / 转成 GIF」，录音、GIF 只「拷贝」（打开在双击和右键里）。
    /// 四角（卡片小于 120 × 84 不画）：左上关闭；右下钉图（截图）/「修剪…」和「压缩」（录屏，压过的没有压缩）；左下在资源管理器中显示（存过的截图、录制卡）；
    /// 右上留给结果角标。
    /// </summary>
    private Grid BuildHoverLayer(double width, double height)
    {
        // 淡入淡出走 XAML 自己的透明度过渡：XAML 的 Opacity 和合成层那份是相乘的，
        // 先设 0 再用 Motion.Fade 动合成层，悬停层永远出不来。
        var layer = new Grid
        {
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        layer.Children.Add(new Border
        {
            Background = new SolidColorBrush(Theme.Shot.CardScrim),
            IsHitTestVisible = false,
        });

        // 卡片窄了、矮了（mac compact：高 < 90 或宽 < 150）就只留图标的圆（复查 A24：原来按图标字体的字宽留了 196 / 168）。
        var withText = height >= 90 && width >= 150;
        var center = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        if (_file is null)
        {
            center.Children.Add(HudButton(Glyphs.Copy, T("拷贝"), withText, () => _ = CopyAsync()));
            center.Children.Add(HudButton(Glyphs.Save, T("存储"), withText, () => _ = SaveAsync()));
            // 截完马上想补个箭头（PLAN-v11 F4，mac X7）：历史里有这一条就接着改它，没有（历史关着、还没记成）就对着这张图开（复查 C7）。
            // 截图这个功能关掉之后还留在角落的没有这个钮（mac Feature.screenshot）
            if (Features.IsOn(Feature.Screenshot))
            {
                center.Children.Add(HudButton(Glyphs.Annotate, T("改标注"), false, EditAnnotations));
            }
        }
        else if (_file is { } recording)
        {
            // 录制卡（R1；PLAN-v43 照 mac 视频卡）：中间只有「拷贝」（拷的是文件），录屏另有「转成 GIF」；打开是双击，别的在右键里。
            center.Children.Add(HudButton(Glyphs.Copy, T("拷贝"), withText, CopyFile));
            if (_kind == ShotKind.Video)
            {
                center.Children.Add(HudButton(Glyphs.Gif, T("转成 GIF"), withText, () => ConvertToGif(recording)));
            }
        }

        // mac：比 76 × 34 还小的什么钮都不画，只剩右键
        if (width >= 76 && height >= 34)
        {
            _pills = center;
            layer.Children.Add(center);
        }

        // mac：卡片小于 120 × 84 时不画角上的圆钮，免得和胶囊挤在一起。
        _hoverGrid = layer;
        _cornersShown = width >= 120 && height >= 84;
        if (_cornersShown)
        {
            var close = RoundButton(Glyphs.Close, T("关闭"), () => Dismiss());
            close.HorizontalAlignment = HorizontalAlignment.Left;
            close.VerticalAlignment = VerticalAlignment.Top;
            layer.Children.Add(close);

            // 截图卡右下钉图（截图功能开着）；录屏同 mac：右下「修剪…」「压缩」两颗、隔 4（压缩出来的那段没有压缩）
            FrameworkElement? corner = null;
            if (_file is null && Features.IsOn(Feature.Screenshot))
            {
                corner = RoundButton(Glyphs.Pin, L10n.Id("shot.command.pin", "钉图"), Pin);
            }
            else if (_kind == ShotKind.Video && _file is { } video)
            {
                var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(6) };
                pair.Children.Add(RoundButton(Glyphs.Cut, T("修剪…"), () => Trim(video)));
                if (!CompressionRules.IsCompressed(video))
                {
                    pair.Children.Add(RoundButton(Glyphs.Compress, T("压缩"), () => Compress(video)));
                }

                foreach (var button in pair.Children.OfType<FrameworkElement>())
                {
                    button.Margin = new Thickness(0);
                }

                corner = pair;
            }

            if (corner is not null)
            {
                corner.HorizontalAlignment = HorizontalAlignment.Right;
                corner.VerticalAlignment = VerticalAlignment.Bottom;
                layer.Children.Add(corner);
            }

            if (_file is not null || _savedPath is not null)
            {
                AddFolderButton();
            }
        }

        return layer;
    }

    /// <summary>左下角「在资源管理器中显示」（录制卡一直有，截图卡存过之后才有）。</summary>
    private void AddFolderButton()
    {
        if (_folderButton is not null || !_cornersShown || _hoverGrid is null || (_file ?? _savedPath) is not { } path)
        {
            return;
        }

        _folderButton = RoundButton(Glyphs.Folder, T("在资源管理器中显示"), () => Reveal(_file ?? _savedPath ?? path));
        _folderButton.HorizontalAlignment = HorizontalAlignment.Left;
        _folderButton.VerticalAlignment = VerticalAlignment.Bottom;
        _hoverGrid.Children.Add(_folderButton);
    }

    private static void Reveal(string path)
    {
        if (Exists(path))
        {
            NoticeActions.RevealInExplorer(path);
        }
    }

    /// <summary>文件还在不在：被移走、删掉了说一声、交回 false（mac exists；不说的话资源管理器打开一个不相干的文件夹、打开也没反应）。</summary>
    private static bool Exists(string path)
    {
        if (File.Exists(path))
        {
            return true;
        }

        NoticeHost.ShowWith(T("文件已不存在"), Path.GetFileName(path), NoticeTone.Warning, Glyphs.MissingFolder, null);
        return false;
    }

    /// <summary>开始一件（拷贝、存储、存了再打开）：正忙着就不接（mac isBusy）。胶囊变淡 0.5、点不动、中间转圈。</summary>
    private bool BeginWork()
    {
        if (_busy)
        {
            return false;
        }

        _busy = true;
        ShowBusy();
        return true;
    }

    private void EndWork()
    {
        _busy = false;
        if (!_closed)
        {
            ShowBusy();
        }
    }

    private void ShowBusy()
    {
        if (_pills is not { } pills || _hoverGrid is null)
        {
            return;
        }

        pills.Opacity = _busy ? 0.5 : 1;
        pills.IsHitTestVisible = !_busy;
        if (_busy && _busyRing is null)
        {
            _busyRing = new ProgressRing
            {
                Width = 16,
                Height = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
                IsHitTestVisible = false,
            };
            _hoverGrid.Children.Add(_busyRing);
        }

        if (_busyRing is { } ring)
        {
            ring.IsActive = _busy;
        }
    }

    private void SetHover(bool on)
    {
        _hoverLayer.IsHitTestVisible = on;
        _hoverLayer.Opacity = on ? 1 : 0;
        if (_marks is not null)
        {
            _marks.Opacity = on ? 0 : 1;
        }
    }

    /// <summary>
    /// 录制卡常显的（mac VideoMarks）：左下一枚胶囊（11 号半粗、高 18、离角 6）写时长，GIF 卡写「GIF」；录屏中间一个播放记号（点它不会播：
    /// 双击才打开），录音左上一个波形记号。没取到封面、波形时卡片上就只有这几样。底是 HUD 填充 + 一圈内描边、字主文字色（mac hudMark）。
    /// 不接点击，悬停时淡掉。
    /// </summary>
    /// <param name="compact">矮卡（高不到 90 或宽不到 150，和悬停的胶囊只留图标同一个门槛）：播放记号小一号。</param>
    private Grid BuildRecordingMarks(ShotKind kind, bool compact)
    {
        var marks = new Grid
        {
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        // 尺寸同 mac FlyCard：播放圆 28（矮卡 22）、图标 12（矮卡 9）
        var fill = new SolidColorBrush(Theme.Shot.HudFill);
        var text = new SolidColorBrush(Theme.Shot.HudLabel);
        var hairline = new SolidColorBrush(Theme.Shot.HudStroke);
        var thin = new Thickness(Theme.Shot.HudStrokeWidth);
        if (kind == ShotKind.Video)
        {
            var side = compact ? 22 : 28;
            marks.Children.Add(new Border
            {
                Width = side,
                Height = side,
                CornerRadius = new CornerRadius(side / 2.0),
                Background = fill,
                BorderBrush = hairline,
                BorderThickness = thin,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new FontIcon { Glyph = Glyphs.Play, FontSize = compact ? 11.6 : 15.5, Foreground = text },
            });
        }

        // 录音卡左上 18 的波形记号（mac waveform 标记，HUD 底圆）
        if (kind == ShotKind.Audio)
        {
            marks.Children.Add(new Border
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(6),
                CornerRadius = new CornerRadius(9),
                Background = fill,
                BorderBrush = hairline,
                BorderThickness = thin,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Child = new FontIcon
                {
                    Glyph = Glyphs.Waveform,
                    FontSize = 11.6,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = text,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }

        var label = new TextBlock
        {
            Text = kind == ShotKind.Gif ? "GIF" : string.Empty,
            FontSize = 11,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 时长的数字等宽（mac monospacedDigit）
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(label, Microsoft.UI.Xaml.FontNumeralAlignment.Tabular);
        var chip = new Border
        {
            Height = 18,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(9),
            Background = fill,
            BorderBrush = hairline,
            BorderThickness = thin,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = label,
            Visibility = kind == ShotKind.Gif ? Visibility.Visible : Visibility.Collapsed,
        };
        marks.Children.Add(chip);
        if (kind != ShotKind.Gif && _file is { } file)
        {
            _ = FillDurationAsync(file, kind, label, chip);
        }

        return marks;
    }

    /// <summary>时长胶囊：读文件的时长（录屏读视频属性、录音读音频属性），读不到就不出。</summary>
    private static async Task FillDurationAsync(string path, ShotKind kind, TextBlock label, Border chip)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var duration = kind == ShotKind.Audio
                ? (await file.Properties.GetMusicPropertiesAsync()).Duration
                : (await file.Properties.GetVideoPropertiesAsync()).Duration;
            if (duration <= TimeSpan.Zero)
            {
                return;
            }

            label.Text = CapsuleActivities.Clock((long)duration.TotalSeconds);
            chip.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-duration {ex.GetType().Name}");
        }
    }

    /// <summary>HUD 胶囊：深色底 + white 0.14 内描边，外面套一圈 0.5 黑描边（复查 C10），高 26、12 号字、图标和字间距 6。</summary>
    private static Border HudButton(string glyph, string label, bool withText, Action action)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = 15.5 };
        object content = icon;
        if (withText)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
            });
            content = row;
        }

        var button = new Button
        {
            Content = content,
            Height = CapsuleHeightDip,
            MinWidth = 0,
            MinHeight = 0,
            Width = withText ? double.NaN : CapsuleHeightDip,
            Padding = withText ? new Thickness(10, 0, 10, 0) : new Thickness(0),
            CornerRadius = new CornerRadius(CapsuleHeightDip / 2),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        return Finish(button, label, action, CapsuleHeightDip / 2);
    }

    /// <summary>角上的 22 圆钮（离两边各 6），外面同样套一圈 0.5 黑描边。</summary>
    private static Border RoundButton(string glyph, string label, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12.9 },
            Width = RoundButtonDip,
            Height = RoundButtonDip,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(RoundButtonDip / 2),
            BorderThickness = new Thickness(Theme.Shot.HudStrokeWidth),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        var outlined = Finish(button, label, action, RoundButtonDip / 2);
        outlined.Margin = new Thickness(6);
        return outlined;
    }

    /// <summary>
    /// 胶囊和圆钮的共同收尾：HUD 皮肤、名字和提示、外圈 0.5 黑描边（mac HUD 的外描边，外面套一层 Border，复查 C10）、
    /// 按下整个缩到 0.97（mac PressScale，合成层 Scale 绕中心，不再变灰）。悬停层的按钮对读屏藏着：读屏走整张卡下面那一排动作（复查 A11）。
    /// </summary>
    private static Border Finish(Button button, string label, Action action, double radius)
    {
        ApplyHudSkin(button);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(button, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        ToolTipService.SetToolTip(button, label);
        button.Click += (_, _) => action();
        // 连点两下钮不算双击这张卡（双击卡片是打开文件）
        button.DoubleTapped += (_, e) => e.Handled = true;
        var outlined = new Border
        {
            Child = button,
            BorderThickness = new Thickness(0.5),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
            CornerRadius = new CornerRadius(radius + 0.5),
        };
        void Press(bool down) => Motion.Zoom(outlined, down ? 0.97f : 1f, MotionCurve.Snap);
        button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Press(true)), true);
        button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => Press(false)), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => Press(false)), true);
        button.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((_, _) => Press(false)), true);
        button.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler((_, _) => Press(false)), true);
        return outlined;
    }

    /// <summary>
    /// 按钮的几种状态都换成 HUD 的颜色（轻量样式）：只设 Background 的话，悬停时模板换回主题的浅灰底。
    /// mac 的胶囊和圆钮悬停不变色、按下也不变色（只缩一点，复查 C10：原来按下字变 0.60 灰）。
    /// </summary>
    private static void ApplyHudSkin(Button button)
    {
        var fill = new SolidColorBrush(Theme.Shot.HudFill);
        var text = new SolidColorBrush(Theme.Shot.HudLabel);
        var stroke = new SolidColorBrush(Theme.Shot.HudStroke);
        button.Resources["ButtonBackground"] = fill;
        button.Resources["ButtonBackgroundPointerOver"] = fill;
        button.Resources["ButtonBackgroundPressed"] = fill;
        button.Resources["ButtonForeground"] = text;
        button.Resources["ButtonForegroundPointerOver"] = text;
        button.Resources["ButtonForegroundPressed"] = text;
        button.Resources["ButtonBorderBrush"] = stroke;
        button.Resources["ButtonBorderBrushPointerOver"] = stroke;
        button.Resources["ButtonBorderBrushPressed"] = stroke;
        button.Background = fill;
        button.Foreground = text;
        button.BorderBrush = stroke;
    }

    /// <summary>
    /// 右上角的结果角标（mac FlyCardBadge）：强调色（深色那一档）底、Shot.OnAccent 的符号；拷贝的是 22 的圆 + ✓，
    /// 存过的是高 22 的胶囊：文件夹 + 存到的文件夹在资源管理器里的名字（中文系统「桌面」不是「Desktop」，复查 A20）。离右上各 6（mac 伸出卡片 10，不透明窗口画不出去）。
    /// 出现时从 0.4 弹到 1（mac pop；系统关了动画效果时只淡入）；投影 black 0.25、半径 3、往下 1（mac .shadow）：DropShadowPanel 的做法，
    /// 角标后面垫一块同形状的黑色圆角矩形，拿它的 alpha 当投影的形状（角标是实心的，垫着的那块看不见）。
    /// </summary>
    /// <param name="cheers">刚落地：里面的 ✓ / 文件夹再弹一下（mac drawsOn；再存一次、换了文件夹的不弹）。</param>
    private void ShowResultBadge(bool cheers)
    {
        if (_resultBadge is not null)
        {
            _root.Children.Remove(_resultBadge);
        }

        // 比角标还小的卡片放不下（mac 伸在卡片外面，不透明的窗口画不出去）
        if (Math.Min(_cardWidth, _cardHeight) < 22)
        {
            return;
        }

        var on = new SolidColorBrush(Theme.Shot.OnAccent);
        var where = _savedPath ?? _file;
        // 卡片窄了名字跟着收：左右各留 6，胶囊两头各 8，文件夹和间隔 18；连几个字都放不下就只剩文件夹
        var room = Math.Min(120, _cardWidth - 46);
        UIElement content;
        if (where is { } saved)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            row.Children.Add(new FontIcon { Glyph = Glyphs.OpenFolder, FontSize = 14.2, Foreground = on });
            var directory = Path.GetDirectoryName(saved);
            // ponytail: SHGetFileInfo 在界面线程上同步调，存到的是本机的快速保存文件夹；放到卡住的网络盘上时这一下会等，要挪就挪到 SaveAsync 里先取好
            var folder = string.IsNullOrEmpty(directory) ? string.Empty : ShellIcons.DisplayName(directory);
            if (folder.Length > 0 && room >= 24)
            {
                row.Children.Add(new TextBlock
                {
                    Text = folder,
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = on,
                    MaxWidth = room,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            content = row;
        }
        else
        {
            content = new FontIcon { Glyph = Glyphs.Check, FontSize = 14.2, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = on };
        }

        if (content is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Center;
        }

        var badge = new Border
        {
            Height = 22,
            MinWidth = 22,
            Padding = where is null || room < 24 ? new Thickness(0) : new Thickness(8, 0, 8, 0),
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(Theme.Shot.Accent),
            Child = content,
        };
        var shape = new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            RadiusX = 11,
            RadiusY = 11,
            Fill = new SolidColorBrush(Colors.Black),
        };
        var holder = new Grid
        {
            Margin = new Thickness(Math.Min(6, (Math.Min(_cardWidth, _cardHeight) - 22) / 2)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(holder, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        holder.Children.Add(shape);
        holder.Children.Add(badge);
        AddShadow(shape);
        _resultBadge = holder;
        _root.Children.Add(holder);
        Motion.Grow(holder, 0.4f);
        if (cheers)
        {
            CheerBadge(content);
        }
    }

    /// <summary>角标里的 ✓ / 文件夹弹一下（mac FlyCardBadge 的 symbolEffect(.bounce)；晾衣绳的角标也用）。</summary>
    internal static void CheerBadge(UIElement content)
    {
        if ((content as Panel)?.Children[0] is FontIcon folder)
        {
            Motion.Cheer(folder, 0);
        }
        else if (content is FontIcon check)
        {
            Motion.Cheer(check, 0);
        }
    }

    /// <summary>角标的投影（mac black 0.25、半径 3、往下 1）：形状取垫着的那块圆角矩形的 alpha，跟着它的大小走。</summary>
    internal static void AddShadow(Microsoft.UI.Xaml.Shapes.Rectangle shape)
    {
        try
        {
            var compositor = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(shape).Compositor;
            var shadow = compositor.CreateDropShadow();
            shadow.BlurRadius = 3;
            shadow.Color = Colors.Black;
            shadow.Opacity = 0.25f;
            shadow.Offset = new System.Numerics.Vector3(0, 1, 0);
            shadow.Mask = shape.GetAlphaMask();
            var sprite = compositor.CreateSpriteVisual();
            sprite.Shadow = shadow;
            Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetElementChildVisual(shape, sprite);
            shape.SizeChanged += (_, e) => sprite.Size = new System.Numerics.Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
        }
        catch (Exception ex)
        {
            // 画不出投影就不要投影，角标照样出
            Log.Warn($"screenshot.card-badge-shadow-failed {ex.GetType().Name}");
        }
    }

    private async Task LoadImageAsync()
    {
        if (_png is null)
        {
            return;
        }

        try
        {
            // 按卡片大小解码（REVIEW R52）：一张 4K 截图整张解码约 23 MB，卡片上只露两三百像素宽；
            // 三张 4K 卡实测 +69.5 MB → +5.6 MB。UniformToFill 裁掉一边，所以按「高度也铺满」时要的宽来解。
            // 飞过来的那张自己解一份整的（ShotToss），这里按卡片像素解码不会糊。
            var width = MonitorLayout.Pixels(_cardWidth, _scale);
            var height = MonitorLayout.Pixels(_cardHeight, _scale);
            var decodeWidth = Math.Max(width, (int)Math.Ceiling(height * (double)_pixelSize.Width / Math.Max(1, _pixelSize.Height)));
            _image.Source = await ImageCodec.ToBitmapAsync(_png, decodeWidth);
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-image-failed {ex.GetType().Name}");
        }
    }

    private async Task CopyAsync()
    {
        if (_png is null || !BeginWork())
        {
            return;
        }

        try
        {
            // 同框选后的拷贝（PLAN-v15）：设置里选了 PNG 文件时剪贴板里是文件；占着剪贴板的提示也在那里。
            await ScreenshotOutput.CopyPngAsync(_png, _pixelSize.Width, _pixelSize.Height, scale: _scale);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-copy-failed", ex);
            NoticeHost.Show(T("没能复制"), ErrorText.For(ex), NoticeTone.Error);
        }
        finally
        {
            EndWork();
        }
    }

    private async Task SaveAsync()
    {
        if (_png is null || !BeginWork())
        {
            return;
        }

        try
        {
            var path = await ScreenshotOutput.QuickSavePngAsync(_png, quiet: true, scale: _scale);
            if (path is not null)
            {
                // 结果看角标（文件夹 + 名字）；已经存过同一个文件夹时角标不变、看不出又存了一份，用提示说（mac）
                if (string.Equals(Path.GetDirectoryName(_savedPath), Path.GetDirectoryName(path), StringComparison.OrdinalIgnoreCase))
                {
                    ScreenshotOutput.ShowSaved(_png, path, T("已保存"));
                }

                Saved(path);
            }
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.card-save-failed", ex);
        }
        finally
        {
            EndWork();
        }
    }

    /// <summary>存好了（存储、双击打开前的快速保存）：角标换成文件夹、左下多「在资源管理器中显示」，读屏的动作跟着换。</summary>
    private void Saved(string path)
    {
        if (_closed)
        {
            return;
        }

        // 存在同一个文件夹里的：角标不变，不再弹一遍（mac 按文件夹名换）
        var moved = _savedPath is null || !string.Equals(Path.GetDirectoryName(_savedPath), Path.GetDirectoryName(path), StringComparison.OrdinalIgnoreCase);
        _savedPath = path;
        if (moved)
        {
            ShowResultBadge(cheers: false);
        }

        AddFolderButton();
        RebuildActions();
    }

    /// <summary>
    /// 改标注（PLAN-v11 F4，mac X7）：开标注窗口。截图历史里有这一条就照历史里双击的那条路，改完存回同一条；
    /// 没有（历史关着、还没记成）就对着这张图开、不回写（复查 C7，原来只说「还没记进截图历史」）。
    /// 开成了卡片收起（免得被拍进底下那帧画面）；正在改的那张改过了不开、卡片留着（mac E11，被拒时它负责提示并提到前面）。
    /// </summary>
    private async void EditAnnotations()
    {
        if (_png is not { } png || ScreenshotSession.RefusesEdit())
        {
            return;
        }

        if (ShotHistory.IdFor(png) is { } id && ShotHistory.Instance?.Find(id) is { } item)
        {
            CloseNow();
            ScreenshotSession.StartEditing(item);
            return;
        }

        if (await ImageCodec.PngToBgraAsync(png) is not { } image || _closed)
        {
            return;
        }

        if (LongAnnotateWindow.Open(image.Bgra, image.Width, image.Height, _scale, Array.Empty<Annotation>(), null, png) == true)
        {
            CloseNow();
        }
    }

    private void Pin()
    {
        if (_png is null)
        {
            return;
        }

        PinHost.Restore(_png, _origin, _scale);
        Dismiss();
    }

    /// <summary>
    /// 双击打开：录制卡打开那个文件；截图存过的打开存的那个，没存的先快速保存、角标换成文件夹再打开（复查 A14，mac open：
    /// 临时文件下次启动会清掉，在看图程序里改了也会丢）。
    /// </summary>
    private async Task OpenAsync()
    {
        var path = _file ?? _savedPath;
        if ((path is not null && !Exists(path)) || !BeginWork())
        {
            return;
        }

        try
        {
            if (path is null && _png is not null && await ScreenshotOutput.QuickSavePngAsync(_png, quiet: true, scale: _scale) is { } saved)
            {
                Saved(saved);
                path = saved;
            }

            if (path is not null && LauncherOpeners.Start(path) is { } error)
            {
                NoticeHost.Show(T("没能打开"), error, NoticeTone.Error);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-open-failed {ex.GetType().Name}");
        }
        finally
        {
            EndWork();
        }
    }

    /// <summary>
    /// 转成 GIF / 压缩（mac convertToGIF / compress → run）：这张卡开始的那一件做的时候卡片不自己滑走、卡片被关掉就取消（复查 A13）。
    /// 服务不肯做的（这一段正在做别的，VideoJobs「这一段还没做完」）在第一个 await 之前就交回了，RunExport 看它已经完成、
    /// 这张卡手上不记它。不同的段能同时做（PLAN-v43、PLAN-v66），卡被关掉时只取消这一段。
    /// </summary>
    private void ConvertToGif(string video)
    {
        if (Exists(video))
        {
            RunExport(GifService.ConvertAsync(video), () => GifService.Cancel(video));
        }
    }

    private void Compress(string video)
    {
        if (Exists(video))
        {
            RunExport(CompressionService.CompressAsync(video), () => CompressionService.Cancel(video));
        }
    }

    private async void RunExport(Task task, Action cancel)
    {
        if (task.IsCompleted || _closed)
        {
            return;
        }

        _export = task;
        _cancelExport = cancel;
        _hideTimer.Stop();
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-export-failed {ex.GetType().Name}");
        }

        if (_export != task)
        {
            return;
        }

        _export = null;
        _cancelExport = null;
        // 做完了：指针不在上面就再等 2.5 s 走（mac finishExport）
        if (!_hovering && !_leaving)
        {
            _hideTimer.Interval = TimeSpan.FromSeconds(2.5);
            _hideTimer.Start();
        }
    }

    /// <summary>卡片走了（关闭、横扫、被挤走、窗口被关掉）：它开始的那一件不做了（mac slideOut 里 export?.cancel()）。</summary>
    private void CancelExport()
    {
        if (_export is { IsCompleted: false })
        {
            _cancelExport?.Invoke();
        }

        _export = null;
        _cancelExport = null;
    }

    /// <summary>录制卡的「拷贝」：把文件本身放进剪贴板（在资源管理器、聊天软件里能直接粘贴）。</summary>
    private void CopyFile()
    {
        if (_file is null || !Exists(_file))
        {
            return;
        }

        // 不标成自己写的：和在资源管理器里拷贝文件一样进剪贴板历史（mac recordFiles）
        if (ClipboardWriter.WriteFiles(new[] { _file }))
        {
            NoticeHost.ShowWithImage(
                _kind switch { ShotKind.Audio => T("已复制录音"), ShotKind.Gif => T("已复制 GIF"), _ => T("已复制录屏") },
                string.Empty, NoticeTone.Success, _png is null ? null : ScreenshotOutput.NoticeImage(_png));
        }
        else
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
        }
    }

    /// <summary>
    /// 右键菜单和读屏动作的同一份（S9 R1，照 mac ShelfCard.menu，PLAN-v42 对过顺序和名字）：一节一组，节间分隔线。
    /// 截图「拷贝 / 存储 / 共享… / 上传并拷贝链接 / 改标注 / 钉图 /（存过才有）在资源管理器中显示 / 在历史里看 ｜ 关闭」（截图功能关着时没有
    /// 上传、改标注、钉图；上传没配好也在，点了打开设置，PLAN-v51）；
    /// 录制「拷贝 / 共享… / 上传并拷贝链接（截图功能关着时没有）/（录屏）转成 GIF ▸、压缩（压过的不再压）/ 打开 / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭」。
    /// </summary>
    private List<List<(string Title, bool Enabled, Action Run, bool Danger)>> Commands()
    {
        var sections = new List<List<(string Title, bool Enabled, Action Run, bool Danger)>>();
        var main = new List<(string Title, bool Enabled, Action Run, bool Danger)>();
        sections.Add(main);
        if (_file is not { } file)
        {
            main.Add((T("拷贝"), true, () => _ = CopyAsync(), false));
            main.Add((T("存储"), true, () => _ = SaveAsync(), false));
            main.Add((T("共享…"), true, () => _ = ShareAsync(), false));
            if (Features.IsOn(Feature.Screenshot))
            {
                if (_png is { } png)
                {
                    main.Add((T("上传并拷贝链接"), true, () => _ = ShotUploader.RunAsync(png, _scale), false));
                }

                main.Add((T("改标注"), true, EditAnnotations, false));
                main.Add((L10n.Id("shot.command.pin", "钉图"), true, Pin, false));
            }

            if (_savedPath is { } saved)
            {
                main.Add((T("在资源管理器中显示"), true, () => Reveal(saved), false));
            }

            if (ShotHistory.IsOn)
            {
                main.Add((T("在历史里看"), true, ShotHistoryWindow.ShowWindow, false));
            }
        }
        else
        {
            // 同 mac 视频卡的顺序（PLAN-v43、v76）：拷贝 / 共享… / 上传并拷贝链接 / 转成 GIF / 压缩 / 打开 / 修剪… / 在资源管理器中显示 / 在历史里看 ｜ 移到回收站 ｜ 关闭
            main.Add((T("拷贝"), true, CopyFile, false));
            main.Add((T("共享…"), true, () => _ = ShareAsync(), false));
            if (Features.IsOn(Feature.Screenshot))
            {
                main.Add((T("上传并拷贝链接"), true, () => UploadFile(file), false));
            }

            if (_kind == ShotKind.Video)
            {
                // 名字同 mac「转成 GIF」「压缩」；不置灰（同一段正忙时点了说「这一段还没做完」，VideoJobs）；压缩出来的那段不再压（PLAN-v42）
                main.Add((T("转成 GIF"), true, () => ConvertToGif(file), false));
                if (!CompressionRules.IsCompressed(file))
                {
                    main.Add((T("压缩"), true, () => Compress(file), false));
                }
            }

            main.Add((T("打开"), true, () => _ = OpenAsync(), false));
            if (_kind == ShotKind.Video)
            {
                // 修剪首尾（PLAN-v43 R225，mac 第七轮体检 N5）
                main.Add((T("修剪…"), true, () => Trim(file), false));
            }

            main.Add((T("在资源管理器中显示"), true, () => Reveal(file), false));
            if (ShotHistory.IsOn)
            {
                main.Add((T("在历史里看"), true, ShotHistoryWindow.ShowWindow, false));
            }

            sections.Add(new() { (T("移到回收站"), true, () => Recycle(file), true) });
        }

        sections.Add(new() { (T("关闭"), true, () => Dismiss(), false) });
        return sections;
    }

    private void UploadFile(string file)
    {
        if (Exists(file))
        {
            _ = ShotUploader.RunFileAsync(file, _png is null ? null : ScreenshotOutput.NoticeImage(_png));
        }
    }

    private static void Trim(string file)
    {
        if (Exists(file))
        {
            _ = VideoTrimWindow.ShowAsync(file, showCard: true);
        }
    }

    private void Recycle(string file)
    {
        if (!Exists(file))
        {
            return;
        }

        if (LauncherOpeners.Recycle(file) is { } problem)
        {
            NoticeHost.Show(T("没能移到回收站"), problem, NoticeTone.Error);
            return;
        }

        Dismiss();
        NoticeHost.ShowWith(T("已移到回收站"), Path.GetFileName(file), NoticeTone.Success, Glyphs.Delete, null);
    }

    /// <summary>右键菜单开着、正被拖着：不自己走（卡片一走菜单跟着没，拖着的那一下也断了）。</summary>
    private bool _held;

    /// <summary>菜单收了、放下了：指针不在上面就再等 2.5 秒走。</summary>
    private void Unhold()
    {
        _held = false;
        if (!_closed && !_leaving && !_hovering)
        {
            _hideTimer.Interval = TimeSpan.FromSeconds(Environment.TickCount64 < _sharedUntil ? 60 : 2.5);
            _hideTimer.Start();
        }
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        foreach (var section in Commands())
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            foreach (var command in section)
            {
                if (command.Title == T("转成 GIF"))
                {
                    // 菜单里是三档的子菜单；读屏那一排、悬停的胶囊直接按上次那档转（PLAN-v76，同 mac）
                    menu.Items.Add(GifService.Menu(command.Run));
                    continue;
                }

                var item = new MenuFlyoutItem { Text = command.Title, IsEnabled = command.Enabled };
                var run = command.Run;
                item.Click += (_, _) => run();
                if (command.Danger)
                {
                    item.Foreground = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
                }

                menu.Items.Add(item);
            }
        }

        menu.Opened += (_, _) => _held = true;
        menu.Closed += (_, _) => Unhold();
        menu.ShowAt(_root, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = e.GetPosition(_root) });
        e.Handled = true;
    }

    /// <summary>
    /// 读屏用的动作（复查 A11，mac accessibilityActions = 右键那一份）：UIA 没有自定义动作，整张卡下面挂一排看不见、点不到的按钮，
    /// 讲述人在卡片里能一个个走到、按下。状态变了（存过）重排。
    /// </summary>
    private void RebuildActions()
    {
        if (_actions is not null)
        {
            _root.Children.Remove(_actions);
        }

        _actions = new StackPanel
        {
            Opacity = 0,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        foreach (var command in Commands().SelectMany(section => section))
        {
            var button = new Button { Content = command.Title, IsEnabled = command.Enabled, IsTabStop = false };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, command.Title);
            var run = command.Run;
            button.Click += (_, _) => run();
            _actions.Children.Add(button);
        }

        // 放在最底下一层：不挡图、不挡悬停层
        _root.Children.Insert(0, _actions);
    }

    /// <summary>
    /// 没存过的截图：在临时文件夹写一份（拖出去、共享用；双击打开改成先快速保存，复查 A14；PLAN-v29 S5 起按 Format 存成 PNG / JPG，放进 kitty-shots\copy\&lt;编号&gt;\，
    /// 以前放在 kitty-shots 根上、只清 *.png）。
    /// </summary>
    private Task<string?> TemporaryPngAsync()
        => _png is null ? Task.FromResult<string?>(null) : ScreenshotOutput.WriteTempFileAsync(_png, _scale);

    /// <summary>
    /// 「共享…」（PLAN-v29 S4）：系统的共享面板挂在这张卡上，给文件——录制的就是那个文件，截图存过的给存的那个，没存过写一份临时的。
    /// 之后 60 秒里指针移开不急着收走（_sharedUntil）。
    /// </summary>
    private async Task ShareAsync()
    {
        if (_file is not null && !Exists(_file))
        {
            return;
        }

        _sharedUntil = Environment.TickCount64 + 60_000;
        _hideTimer.Stop();
        var path = _file ?? (_savedPath is { } saved && File.Exists(saved) ? saved : await TemporaryPngAsync());
        if (path is null)
        {
            NoticeHost.Show(T("没能共享"), T("临时文件写不进去"), NoticeTone.Warning);
            return;
        }

        ShareSheet.Show(WinRT.Interop.WindowNative.GetWindowHandle(this), new[] { path });
        if (!_hovering)
        {
            _hideTimer.Interval = TimeSpan.FromSeconds(60);
            _hideTimer.Start();
        }
    }

    private async void OnDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        // REVIEW R11：不要在 UI 线程上同步等异步（第二版第 1 批这样卡死过一次），用 deferral + await。
        var deferral = args.GetDeferral();
        _held = true;
        try
        {
            // 录制卡拖的是那个文件本身；截图存过的拖存的那个（同共享），没存过拖一份临时 PNG。
            var path = _file ?? (_savedPath is { } saved && File.Exists(saved) ? saved : await TemporaryPngAsync());
            if (path is null)
            {
                args.Cancel = true;
                Unhold();
                return;
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new[] { file });
            args.Data.RequestedOperation = DataPackageOperation.Copy;
            args.Data.Properties.Title = Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.card-drag-failed {ex.GetType().Name}");
            args.Cancel = true;
            Unhold();
        }
        finally
        {
            deferral.Complete();
        }
    }

    // ---- 指针停在卡上时的键盘（PLAN-v26 S5，照 mac 0.10.1 A3 HoverKeyPanel）：停 0.4 秒后临时挂 Ctrl+C 拷贝、Ctrl+S 存储、Esc 关，
    // 移开 / 关掉就撤。卡片不抢前台（不当 key），所以是临时的全局热键。Esc 挂进全 App 那一摞（EscapeKey，PLAN-v43 R229）：
    // 和录屏倒数、延时截图倒数、录音待录条谁后挂谁收，撤的时候只拿掉自己的（原来自己注册 934，别人先挂着时注册不上）。
    // 拿之前看（复查 C12，mac mayTake，Core HoverKeys）：指针下面真是这张卡、最近 1 秒没在别处按过键（只看真键盘，鼠标移动不算）、
    // 键盘不在本程序别的窗口里；不行就隔 0.4 s 再看，指针离开为止。划词发合成 Ctrl+C 之前撤（KeyActivity.Released，复查 B8）。

    public const int CopyKeyId = 932;
    public const int SaveKeyId = 933;

    private static ScreenshotCard? _keyed;

    /// <summary>挂在 EscapeKey 那一摞里的标识（没挂上是 null）。</summary>
    private static int? _escape;

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _keysTimer;

    private void TakeKeys()
    {
        if (!_hovering || _closed || _keyed == this)
        {
            return;
        }

        if (!KeyActivity.MayTake(WinRT.Interop.WindowNative.GetWindowHandle(this), allowed: !_leaving, own: IsCardWindow))
        {
            _keysTimer.Start();
            return;
        }

        _keyed?.ReleaseKeys();
        _keyed = this;
        var hwnd = HiddenWindow.Hwnd;
        Windows.Win32.PInvoke.RegisterHotKey(hwnd, CopyKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x43);
        if (_file is null)
        {
            // 录制的早就在保存的文件夹里了，没有「存储」（mac：菜单里没有的键不认）
            Windows.Win32.PInvoke.RegisterHotKey(hwnd, SaveKeyId, Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS.MOD_CONTROL, 0x53);
        }

        _escape = EscapeKey.Push(() => Dismiss());
    }

    /// <summary>前台这扇是不是另一张角落卡（不算「键盘在本程序别的窗口里」）。</summary>
    private static bool IsCardWindow(IntPtr hwnd)
        => Stack.Any(card => !card._closed && WinRT.Interop.WindowNative.GetWindowHandle(card) == hwnd);

    private void ReleaseKeys()
    {
        if (_keyed != this)
        {
            return;
        }

        _keyed = null;
        var hwnd = HiddenWindow.Hwnd;
        Windows.Win32.PInvoke.UnregisterHotKey(hwnd, CopyKeyId);
        Windows.Win32.PInvoke.UnregisterHotKey(hwnd, SaveKeyId);
        EscapeKey.Pop(_escape);
        _escape = null;
    }

    /// <summary>ShellRuntime 的 WM_HOTKEY：是卡片临时挂的 Ctrl+C / Ctrl+S 就交给它，返回 true（Esc 走 EscapeKey.Handle）。</summary>
    public static bool HandleKey(int id)
    {
        if (_keyed is not { } card || id is not (CopyKeyId or SaveKeyId))
        {
            return false;
        }

        if (card._file is not null)
        {
            // 录制的拷的是那个文件，不是封面
            if (id == CopyKeyId)
            {
                card.CopyFile();
            }
        }
        else if (id == CopyKeyId)
        {
            _ = card.CopyAsync();
        }
        else
        {
            _ = card.SaveAsync();
        }

        return true;
    }

    /// <summary>到点、关闭钮、被挤走、Esc：往右滑出屏（0.28 s 缓入），横扫甩走的接着松手的手速走（mac 手感 F2）；收走的这张先离开那一叠，上面的落回来。</summary>
    private void CloseCard() => Dismiss();

    private void Dismiss(double? velocity = null)
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        _hideTimer.Stop();
        _keysTimer.Stop();
        _swipeEnd?.Stop();
        ReleaseKeys();
        if (_hooked == this)
        {
            UnhookSwipe();
        }

        CancelExport();
        // 收掉一张，剩下的往下落（S9）
        if (Stack.Remove(this))
        {
            Layout();
        }

        if (_closed || !_placed)
        {
            CloseNow();
            return;
        }

        if (Motion.Reduced)
        {
            // 系统关了动画效果：不滑，内容 0.2 s 淡掉再关窗口（mac 原地淡出；窗口自己淡不了，系统的细边框和阴影到关的那一刻才走，复查 C10）
            Motion.Fade(_root, 0, 0.2);
            OneShotTimer.Run(DispatcherQueue, TimeSpan.FromSeconds(0.2), CloseNow);
            return;
        }

        // 甩走的卡片左边到了屏幕右边就算走了（mac 1d07ba73：整扇窗口出了屏，逐帧可能就不来了，停在那儿到不了终点）；
        // 滑走的再多走 34（mac 阴影边 24 + 10）：0.28 s 里走多远定了它走多快，左边那圈系统阴影也跟着出屏
        var right = Displays.MonitorBoundsAt(_baseX, (int)Math.Round(_y)).Right;
        _exit = (right - _baseX) / _scale + (velocity is null ? 34 : 0);
        // 兜底：1.5 s 还没走完（帧不来了、屏幕睡了）照样关掉，卡片不会卡在屏外不关（mac 同）
        OneShotTimer.Run(DispatcherQueue, TimeSpan.FromSeconds(1.5), () =>
        {
            if (Moving.Contains(this))
            {
                CloseNow();
            }
        });
        if (velocity is { } speed)
        {
            _offsetVelocity = Math.Max(speed, ShelfSwipe.MinFling);
            _horizontal = Horizontal.Flinging;
            _slideStart = Now;
        }
        else
        {
            _slideFrom = _offset;
            _slideStart = Now;
            _horizontal = Horizontal.Sliding;
        }

        Run();
    }

    /// <summary>当场关掉（改标注要开遮罩、截图自检、滑出屏之后）。</summary>
    private void CloseNow()
    {
        if (_closed)
        {
            return;
        }

        Forget();
        try
        {
            AppWindow.Hide();
            Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }
    }

    /// <summary>窗口被关掉（自己关、Alt+F4 之类，复查 B1）：逐帧、计时器、热键、钩子都停，不再碰这扇窗口。</summary>
    private void OnClosed()
    {
        if (!_closed)
        {
            Forget();
        }
    }

    private void Forget()
    {
        _closed = true;
        _leaving = true;
        _hideTimer.Stop();
        _keysTimer.Stop();
        _swipeEnd?.Stop();
        ReleaseKeys();
        if (_hooked == this)
        {
            UnhookSwipe();
        }

        CancelExport();
        KeyActivity.Watch(this, false);
        Moving.Remove(this);
        if (Stack.Remove(this))
        {
            Layout();
        }
    }

    // ---- 窗口位置的弹簧（PLAN-v42 R219，照 mac ShelfMover）：横扫松手后带着手速弹回、甩走接着手速出屏、关闭时滑出、叠放让位
    // 被一张张撞上去，都是逐帧挪窗口原点（不改大小）。全部停了就摘掉 CompositionTarget.Rendering。

    private enum Horizontal
    {
        Resting,
        Following,
        Returning,
        Flinging,
        Sliding,
    }

    /// <summary>横扫一格（WHEEL_DELTA 120）算多少 DIP。ponytail: 精确式触控板的横向滚动一下几到几十，按 120 ≈ 100 DIP 换算；方向待真机核（HANDTEST）。</summary>
    private const double WheelDip = 100.0 / 120;

    /// <summary>这一次横扫的方向号（开始时读一次系统的触控板滚动方向，WheelSign）。</summary>
    private double _wheelSign = 1;

    /// <summary>关闭、到点、被挤走往右滑出多久（mac 0.28 s easeIn）。</summary>
    private const double SlideSeconds = 0.28;

    private static readonly List<ScreenshotCard> Moving = new();
    private static bool _ticking;
    private static double _lastFrame;

    /// <summary>逐帧用的时刻（秒，Stopwatch；TickCount64 粒度约 15.6 ms，弹簧会一顿一顿）。</summary>
    private static double Now => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    private bool _placed;
    private bool _leaving;
    private int _baseX;
    private double _offset;
    private double _offsetVelocity;
    private Horizontal _horizontal;
    private double _exit;
    private double _slideFrom;
    private double _slideStart;
    private double _y;
    private double _yVelocity;
    private double _yTarget;
    private double _yFrom;
    private double _swipe;
    private readonly List<(double Time, double Distance)> _samples = new();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _swipeEnd;

    /// <summary>摆好（卡片出现、换了屏）：之前的动画都不要了。</summary>
    private void PlaceAt(int x, int y)
    {
        _baseX = x;
        _y = y;
        _yTarget = y;
        _yVelocity = 0;
        _offset = 0;
        _offsetVelocity = 0;
        _horizontal = Horizontal.Resting;
        _placed = true;
    }

    /// <summary>叠放让位：弹簧挪到 target（窗口顶边，物理像素），delay 秒后才动（一张接一张）；系统关了动画效果时直接到。</summary>
    private void MoveY(int target, double delay)
    {
        _yTarget = target;
        if (Motion.Reduced)
        {
            _y = target;
            _yVelocity = 0;
            ApplyPosition();
            return;
        }

        _yFrom = Now + delay;
        Run();
    }

    private void ApplyPosition()
    {
        if (!_closed)
        {
            AppWindow.Move(new PointInt32(_baseX + (int)Math.Round(_offset * _scale), (int)Math.Round(_y)));
        }
    }

    private void Run()
    {
        if (!Moving.Contains(this))
        {
            Moving.Add(this);
        }

        if (!_ticking)
        {
            _ticking = true;
            _lastFrame = Now;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private static void OnFrame(object? sender, object args)
    {
        var now = Now;
        var dt = Math.Clamp(now - _lastFrame, 0, 1.0 / 30);
        _lastFrame = now;
        foreach (var card in Moving.ToList())
        {
            if (!card.Step(now, dt))
            {
                Moving.Remove(card);
            }
        }

        if (Moving.Count == 0)
        {
            _ticking = false;
            CompositionTarget.Rendering -= OnFrame;
        }
    }

    /// <summary>走一帧；还在动交回 true。now 是秒。</summary>
    private bool Step(double now, double dt)
    {
        if (_closed)
        {
            return false;
        }

        var moving = false;
        switch (_horizontal)
        {
            case Horizontal.Returning:
                var back = new ClotheslineMotion.Spring(_offset, _offsetVelocity);
                Integrate(ref back, dt, 0, ShelfSwipe.BackPeriod, ShelfSwipe.BackDamping);
                (_offset, _offsetVelocity) = (back.Value, back.Velocity);
                if (Math.Abs(_offset) < 0.3 && Math.Abs(_offsetVelocity) < 5)
                {
                    (_offset, _offsetVelocity, _horizontal) = (0, 0, Horizontal.Resting);
                }
                else
                {
                    moving = true;
                }

                break;
            case Horizontal.Flinging:
                _offsetVelocity += ShelfSwipe.FlingAcceleration * dt;
                _offset += _offsetVelocity * dt;
                if (_offset >= _exit)
                {
                    CloseNow();
                    return false;
                }

                moving = true;
                break;
            case Horizontal.Sliding:
                var t = (now - _slideStart) / SlideSeconds;
                if (t >= 1)
                {
                    CloseNow();
                    return false;
                }

                // mac 0.28 s easeIn（复查 A24：原来是 t²）
                _offset = _slideFrom + (_exit - _slideFrom) * ShelfCardRules.EaseIn(t);
                moving = true;
                break;
        }

        if (_y != _yTarget || _yVelocity != 0)
        {
            if (now >= _yFrom)
            {
                var stack = new ClotheslineMotion.Spring(_y, _yVelocity);
                Integrate(ref stack, dt, _yTarget, ShelfSwipe.StackPeriod, ShelfSwipe.StackDamping);
                (_y, _yVelocity) = (stack.Value, stack.Velocity);
                if (Math.Abs(_y - _yTarget) < 0.3 && Math.Abs(_yVelocity) < 5)
                {
                    (_y, _yVelocity) = (_yTarget, 0);
                }
            }

            moving |= _y != _yTarget || _yVelocity != 0;
        }

        ApplyPosition();
        return moving;
    }

    /// <summary>弹簧按 1/240 s 一小步走完 dt（同 ClotheslineMotion）。</summary>
    private static void Integrate(ref ClotheslineMotion.Spring spring, double dt, double target, double period, double damping)
    {
        var left = dt;
        while (left > 1e-9)
        {
            var h = Math.Min(ClotheslineMotion.Step, left);
            left -= h;
            spring.Advance(h, target, period, damping);
        }
    }

    // ---- 触控板横扫（mac swiped）：跟手往右 1:1、往左越拉越沉；Windows 的横向滚动没有「松手」那一下，停 120 ms 没有新的就算松手
    // ponytail: 「停 120 ms 算松手」和最后一下的手速是估的；换成 DirectManipulation（InteractionTracker 接触控板）能拿到真正的松手和手速，
    // 要在真机上试（复查 C13，PLAN-v42 交接）

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(_root);
        // 只认触控板的横向滚动（复查 B12）：鼠标的倾斜滚轮、拇指滚轮不算横扫
        if (!point.Properties.IsHorizontalMouseWheel || _leaving ||
            e.Pointer.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Touchpad)
        {
            return;
        }

        e.Handled = true;
        // 钩子已经接着这一次横扫了（指针还在卡上时两边都收得到同一下）：交给钩子那边，这里不再算一遍
        if (_hooked == this && _hookSeen)
        {
            return;
        }

        if (_samples.Count == 0)
        {
            _wheelSign = WheelSign();
        }

        Swiped(point.Properties.MouseWheelDelta);
        HookSwipe();
    }

    /// <summary>横扫的一下（WM_MOUSEHWHEEL 的 delta，往右为正）：跟手、记手速、重新等「停了算松手」。</summary>
    private void Swiped(int delta)
    {
        if (_leaving)
        {
            return;
        }

        var now = Now;
        // 一次新的横扫：卡片可能还在弹回的半路上，从它现在的位置接着跟
        if (_samples.Count == 0)
        {
            _swipe = ShelfSwipe.Unfollowed(_offset);
        }

        var before = _swipe;
        _swipe += delta * WheelDip * _wheelSign;
        // 拉过甩走的门槛（这时松手一定走）、退回来：触控板轻轻一下（PLAN-v63 §8，mac 手感 G1）
        if ((before > ShelfSwipe.FlingDistance) != (_swipe > ShelfSwipe.FlingDistance))
        {
            Haptics.Tap();
        }

        _samples.Add((now, _swipe));
        _samples.RemoveAll(sample => now - sample.Time > 0.1);
        _horizontal = Horizontal.Following;
        _offset = ShelfSwipe.Followed(_swipe);
        _offsetVelocity = 0;
        ApplyPosition();
        if (_swipeEnd is null)
        {
            _swipeEnd = WindowRelease.CreateTimer(this, EndSwipe);
            _swipeEnd.Interval = TimeSpan.FromSeconds(ShelfSwipe.EndAfter);
            _swipeEnd.IsRepeating = false;
        }

        _swipeEnd.Stop();
        _swipeEnd.Start();
    }

    /// <summary>
    /// 系统设置 › 触控板 › 滚动方向（HKCU\…\PrecisionTouchPad 的 ScrollDirection，复查 B12）：默认「向下滑动内容往上」（0）照现在的号，
    /// 改成另一种时反过来（应用收到的横向滚动跟着反了，卡片要跟手指）。ponytail: 值的含义按系统设置页推的、没在真机上核过（HANDTEST），读不到按默认。
    /// </summary>
    private static double WheelSign()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad");
            return key?.GetValue("ScrollDirection") is int value && value != 0 ? -1 : 1;
        }
        catch
        {
            return 1;
        }
    }

    // ---- 横扫一半指针离开卡片也接得住（复查 A12，mac swipeMonitors）：卡片跟着手指一挪开，指针底下就不是它了，后面的横向滚动
    // （包括「停了算松手」前的最后几下）会发给底下别的窗口，卡片卡在半路。所以横扫一开始就挂一个 WH_MOUSE_LL 只旁听横向滚动
    // （不吞，底下的窗口照样收到），喂给这张卡，松手 / 卡片走了就摘。钩子回调在装它的界面线程上跑，只记一下、丢回队列，不在里面挪窗口。
    // 钩子看到过一下之后 XAML 那边的同一下不再算（_hookSeen）；钩子要是看不到触控板的滚动（只认 XAML 那一路），照旧跟 XAML 走。

    private const int WhMouseLowLevel = 14;
    private const int WmMouseHWheel = 0x020E;

    private static ScreenshotCard? _hooked;
    private static IntPtr _wheelHook;
    private static bool _hookSeen;
    private static Microsoft.UI.Dispatching.DispatcherQueue? _hookQueue;

    private unsafe void HookSwipe()
    {
        if (_hooked != this)
        {
            UnhookSwipe();
            _hooked = this;
            _hookSeen = false;
        }

        if (_wheelHook != IntPtr.Zero)
        {
            return;
        }

        _hookQueue = DispatcherQueue;
        _wheelHook = SetWindowsHookExW(WhMouseLowLevel, &WheelProc, IntPtr.Zero, 0);
        if (_wheelHook == IntPtr.Zero)
        {
            Log.Warn($"screenshot.card-swipe-hook-failed {Marshal.GetLastWin32Error()}");
        }
    }

    private static void UnhookSwipe()
    {
        if (_wheelHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_wheelHook);
            _wheelHook = IntPtr.Zero;
        }

        _hooked = null;
        _hookSeen = false;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvStdcall) })]
    private static unsafe IntPtr WheelProc(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && wParam == WmMouseHWheel && _hooked is { } card)
            {
                // MSLLHOOKSTRUCT：pt（8 字节）之后是 mouseData，高 16 位是滚动量
                var delta = (short)(*(uint*)((byte*)lParam + 8) >> 16);
                _hookSeen = true;
                _hookQueue?.TryEnqueue(() =>
                {
                    if (_hooked == card)
                    {
                        card.Swiped(delta);
                    }
                });
            }
        }
        catch
        {
            // 钩子回调里不能抛。
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial IntPtr SetWindowsHookExW(int hook, delegate* unmanaged[Stdcall]<int, IntPtr, IntPtr, IntPtr> callback, IntPtr module, uint threadId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hook);

    [LibraryImport("user32.dll")]
    private static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    /// <summary>松手：拖过 50、或过 16 且手速到 500/秒就接着这个手速滑走，否则带着手速弹回（手速按最后一下往前 80 ms 算）。</summary>
    private void EndSwipe()
    {
        if (_hooked == this)
        {
            UnhookSwipe();
        }

        if (_samples.Count == 0 || _leaving)
        {
            return;
        }

        var velocity = ShelfSwipe.Velocity(_samples, _samples[^1].Time);
        var flung = ShelfSwipe.Flings(_swipe, velocity);
        _swipe = 0;
        _samples.Clear();
        if (flung)
        {
            Dismiss(velocity);
            return;
        }

        _horizontal = Horizontal.Returning;
        if (Motion.Reduced)
        {
            (_offset, _offsetVelocity, _horizontal) = (0, 0, Horizontal.Resting);
            ApplyPosition();
            return;
        }

        _offsetVelocity = velocity;
        Run();
    }
}
