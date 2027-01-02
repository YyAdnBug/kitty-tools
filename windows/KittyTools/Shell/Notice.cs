// 轻提示：屏幕顶部正中的一颗黑胶囊（Windows 上的刘海岛，照 mac 没刘海的屏）。0.1.0–0.7.3 还有一种底部样式（任务栏上方的灰卡片，
// 原来能在 设置 › 通用「提示显示在」里换），2026-12-30 用户定：一律用顶部的，底部那种连同那个设置都删了。
// 窗口是一块固定大小的透明「舞台」（放得下最大的卡片），露着的时候不挪、不改大小；卡片的底和发丝线由合成层画，出现、收起、
// 展开、合回、换内容都是卡片的形状在合成器里过渡、内容跟着滑（2026-12-08 用户「通知动画生硬」）。以前窗口就是卡片那么大、
// 每次变尺寸都挪真窗口：窗口改大小没法动画，也和内容不在同一帧——逐帧录到展开时旧内容贴在新窗口左上角闪两帧、合回时标题被
// 窗口上沿切掉一截、出现是一块空白先蹦出来字再淡入、收起一帧没了（--notice-screen-test）。系统亚克力不要了：提示窗口从不激活，
// 亚克力在不激活的窗口上一直是纯色兜底（量到的就是 #F9F9F9 / #2C2C2C，一点不透底），换成自己画看不出差别。
// 透明舞台不挡别处的点击：窗口区域（SetWindowRgn）平时只有卡片那一块，动画那几百毫秒放开成整块舞台。
// 按钮、进度条都是系统控件（按钮换成岛上的样子，见 IslandButton）。
// 报得出百分比的（下载更新、转 GIF、压缩、上传）走 ShowProgress：标题后面一条细进度条，不重新出场、不播报；之后每走一格用 UpdateProgress：
// 还露着同一条才改字、进度条和宽度，按钮不重建（「取消」点得中），被别的提示顶掉、被 × 关掉了不再露面（mac Island.progress）。
// 能交互（PLAN-v8 第 5 批 H9–H14）：鼠标进来算悬停：停住计时、往下长成卡片（第一行 + 最多 4 行详情），
// 按钮全露出来、加 ×；离开合回一行、接着走剩下的时间（至少 1.5 s）。点卡片本身只执行「打开」类的按钮。
// 「离开」按屏幕上指针在不在这扇窗口上认（PointerOnWindow）：窗口自己改大小时 XAML 会报假的离开，信了就来回跳（2026-12-08）。
// 鼠标在上面时来的新提示先排着（只留最新的），进行中那条的结果原地换。
// 窗口不抢焦点：WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW，SW_SHOWNOACTIVATE。
// 设置 › 通用「提示」（PLAN-v29 G1，mac 0.10.5 a200851e，规则在 Core NoticeRules）：停多久（短 / 标准 / 长；出错 6 秒、带说明的警告 4 秒）、
// 全屏时藏起来（按提示要出的那块屏认，挂着的提醒照常）、截图录屏时藏起来（开着时 WDA_EXCLUDEFROMCAPTURE、谁截都不进；关着时提示和活动
// 都拍得进截图、录屏，Kitty Tools 自己长截图时照样不进，见 ExcludedFromCapture；PLAN-v50，mac 57c22b2d 用户「截图、录屏要拍得到」）。
// 样子（PLAN-v27 I1–I5）：工作区顶部居中、离上沿 10，悬停往下长；黑底白字（深浅色都黑，同 mac 的岛），胶囊两头半圆（同一块舞台，卡片换黑底、圆角）。
// PLAN-v45 照 mac 没刘海的屏上那颗岛（IslandView 的 capsule 那一支）对齐：black 0.92 + white 0.12 发丝线，一行 36 高、最窄 120、左右 18，
// 前导 22 的语气色圆底 + 白符号，标题和详情排在同一行（详情 white 0.55、标题详情放不下时按 NoticeRules.RowRoom 截短），
// 按钮是岛上的胶囊按钮（主按钮白底黑字、在最右，其余 white 0.16 底），× 是 20 的圆钮；展开成卡片圆角 18，按钮和 × 靠右上角；
// 出现从 0.6 放大、收起缩回 0.6 并淡掉（顶边正中不动）。
// 挂着的提醒（Pin，mac pinnedCard）：按钮一弹出来就全露着（「稍后」和最右边的主按钮「知道了」），没有 ×；
// 停上去只往下长出完整说明，第一行一点不挪、卡片不变宽。
// 只换我们自己的提示，不碰系统通知（I5）；全屏不另做（I4）。
// 挂着（Pin，PLAN-v12 N6 提醒的轻提醒，mac Island.pin）：不自己收，等点按钮（PLAN-v45 起没有 ×，主按钮「知道了」就是 dismiss，同 mac pinnedCard）；别处来的提示照常出，
// 它收起之后挂着的那条再露出来；Nudge = 再出一次、左右晃一下（催促）；Unpin 撤下。
// 挂着的那条跟着指针换屏（PLAN-v29 E3，mac Island.followPointer，issue #51）：边框亮在每块屏上，能关它的提示却只在到点那一刻指针所在的屏上；
// 露着时每秒看一眼指针在哪块屏，换了（或原来那块屏拔掉了）就挪过去，鼠标在提示上时不挪。全屏时本来就不藏（I4：置顶的小窗照常出）。
// 上面还挂「活动」（PLAN-v34：录制计时、一小时内的提醒倒数、正在播放）：没有提示时同一扇窗口收成一颗矮胶囊，提示来了原地让位，
// 点它展开成卡片。都在 NoticeActivities.cs（这里只在 ShowCore / Hide / Place / 点按 / 悬停各问它一句）。
// PLAN-v45 复查（块 7 顶部胶囊）照 mac 又补的：
// - 形体的弹簧照 mac 12-09 拆开：一行、胶囊长开 grow（0.42 / 0.12），展开成卡片 bloom（0.38 / 0.39）；收起缩回 0.6 走 retract 弹簧；
//   出现从 0.6 放大走 grow（mac Presence + IslandView.curve）。
// - 顶部胶囊开着（提示那一行、卡片）时有阴影（mac islandShadow：black 0.45 / 模糊 14 / 往下 6），舞台两边、下面各多留 24 给它；
//   活动收着的那颗胶囊没有（mac 耳朵不算开着）。阴影是形体下面一叠 14 圈逐圈变大的淡黑圆角矩形（NoticeRules.ShadowRings），跟形体走同一根弹簧：
//   原来照复查写的「形体放进 LayerVisual 挂 DropShadow」在这扇透明窗口里把整块舞台涂成黑的（2026-12-12 用户录到：胶囊外面一块黑方块，
//   停上去黑块变成整块舞台那么大；--notice-screen-test 逐帧量到舞台全黑，LayerVisual 不挂阴影也一样黑）。阴影开着时点击范围连阴影一起算，
//   不然动画一停就被窗口区域切掉（mac 上阴影那一圈本来也接点击）。
// - 外来的提示（PublicLinks）前面是发送方程序的图标（命令行是命令提示符），成功以外的语气挂在右下角（mac IslandLeading .source）；
//   展开的卡片最下面另起一行「来自「X」」+「不再接收」，上面一条发丝线（mac originRow / IslandRule）。来源这一行是 Kitty 自己写的，
//   说明里写什么都冒充不了它（说明最多 4 行，来源不在说明里）。问「允许 / 不允许」那条两个按钮一开始就并排露着、没有 ×（mac isPinned）。
// - 收着那一行的详情放不下时中间截断（mac truncationMode(.middle)）；岛上的按钮按下缩到 0.96、淡到 0.8，点胶囊展开时整座缩一下（mac Press）。
// - 触控板两指往上滑（滚轮报的不是 120 的整数倍、或者指明是触控板）= 推回去：同 ×，挂着的提醒算「知道了」（mac 两指上滑 swipeAway）。
// - 内容进出带一层模糊（mac blur 8 ↔ 0）：上面盖一个精灵把身后的糊一下，内容自己不动（Motion.Island.cs IslandHazeLayer）。
using System.Numerics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal enum NoticeTone
{
    /// <summary>信息、进行中（mac .info / .progress）：强调色的 ⓘ。</summary>
    Normal,
    Warning,
    Error,

    /// <summary>做成了（mac .success）：绿色的对勾，露出来以后弹一下。</summary>
    Success,
}

/// <summary>
/// 提示上的一个按钮（PLAN-v8 H11）。第一个是最主要的（收着时只露它）。
/// Opens：「打开」类的（在资源管理器中显示、打开设置……）——点浮层本身也执行第一个这种；撤销、取消、重试不算。
/// </summary>
internal sealed record NoticeAction(string Title, Action Run, bool Opens = false);

/// <summary>
/// 外来提示的发送方（PublicLinks 认出来的，不是网址里写的）：名字和 exe 路径，命令行两个都是 null。前导画它的图标，
/// 卡片最下面写「来自「名字」」（mac Island.Origin + Leading.source）。
/// </summary>
internal sealed record NoticeSource(string? Name, string? Path);

/// <summary>几种常用的按钮（PLAN-v8 H14）。按钮名跟着界面语言（PLAN-v37）；调用方给的 title 自己先 T 好。</summary>
internal static class NoticeActions
{
    public static NoticeAction Reveal(string path) => new(T("在资源管理器中显示"), () => RevealInExplorer(path), Opens: true);

    public static NoticeAction Open(string path) => new(T("打开"), () => Launch(path), Opens: true);

    /// <summary>打开系统设置的某一页（ms-settings:…）。</summary>
    public static NoticeAction SystemSettings(string uri) => new(T("打开设置"), () => Launch(uri), Opens: true);

    /// <summary>跳到本 App 设置的某一页。</summary>
    public static NoticeAction AppSettings(string page, string? title = null)
        => new(title ?? T("打开设置"), () => ShellRuntime.Instance?.ShowSettings(welcome: false, page), Opens: true);

    /// <summary>打开设置里推进去的一个子页（PLAN-v28 X9：「打开同步设置」→ 通用 › 同步）。</summary>
    public static NoticeAction AppSettingsSubpage(string page, string sub, string? title = null)
        => new(title ?? T("打开设置"), () => ShellRuntime.Instance?.ShowSettingsSubpage(page, sub), Opens: true);

    public static void RevealInExplorer(string path)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "/select,\"" + path + "\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.reveal-failed {ex.GetType().Name}");
        }
    }

    private static void Launch(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.open-failed {ex.GetType().Name}");
            NoticeHost.Show(T("打不开"), ErrorText.For(ex), NoticeTone.Error);
        }
    }
}

internal sealed unsafe partial class NoticeHost
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int SwShowNoActivate = 4;

    /// <summary>内容最宽（DIP），再长就省略。</summary>
    internal const double MaxCardWidth = 460;

    /// <summary>展开的卡片最高：第一行 + 4 行详情 + 底下的空。</summary>
    private const double MaxCardHeight = 134;

    /// <summary>胶囊顶边离工作区顶边（PLAN-v27 I1；mac 窗口在菜单栏下 8、胶囊在窗口里再往下 2，共 10）。</summary>
    private const double TopGap = 10;

    /// <summary>展开成卡片时的圆角（收着时是高的一半；mac 无刘海屏的卡片 18）。</summary>
    private const double IslandCardRadius = 18;

    /// <summary>提示那一行多高（mac Island.chin 36）、最窄多宽（mac 胶囊 120）。</summary>
    internal const double RowHeight = 36;

    private const double IslandMinWidth = 120;

    /// <summary>前导那个圆底的直径（mac 22 的框里约 18.5 的圆）、圆底上普通符号的字号（mac 12 × 12 的框，图标字体要 × 1.29 才一样大）。</summary>
    internal const double PlateSize = 20;

    internal const double PlateGlyphSize = 15.5;

    /// <summary>底和字（mac：black 0.92 + white 0.12 发丝线；标题 white 0.95、详情 white 0.55）。</summary>
    private static readonly Windows.UI.Color IslandFill = Windows.UI.Color.FromArgb(235, 0, 0, 0);

    private static readonly Windows.UI.Color IslandStroke = Windows.UI.Color.FromArgb(31, 255, 255, 255);

    internal static readonly Windows.UI.Color IslandTitle = Windows.UI.Color.FromArgb(242, 255, 255, 255);

    private static readonly Windows.UI.Color IslandDetail = Windows.UI.Color.FromArgb(140, 255, 255, 255);

    /// <summary>舞台在卡片上面多留的（DIP，不超过 TopGap）：弹簧冲过头、阴影的上沿画得下。</summary>
    private const double TopRoomDip = 8;

    /// <summary>舞台两边多留的（DIP）：晃一下（Nudge）左右各走 7；顶部胶囊开着时的阴影（模糊 14）也要画在这里面，不然被窗口切成直边。</summary>
    private const double SideRoomDip = 48;

    /// <summary>舞台下面多留的（DIP）：最高的卡片底下还画得下阴影（模糊 14 + 往下 6）。</summary>
    private const double ShadowRoomDip = 24;

    /// <summary>阴影（mac islandShadow：black 0.45 / 模糊 14 / 往下 6）：叠几圈、每圈每边大多少由模糊定（NoticeRules.ShadowRings）。</summary>
    private const double ShadowOpacity = 0.45;

    private const double ShadowBlurDip = 14;

    private const double ShadowDropDip = 6;

    private const int ShadowRingCount = 14;

    /// <summary>外来提示前导右下角的语气角标：圆的直径（mac 10 号符号 + 1.5 的黑圈）。</summary>
    internal const double BadgeSize = 13;

    /// <summary>卡片最下面来源那一行的字号（mac 11 → 刻度 12，PLAN-v7 §2.1）。</summary>
    internal const double OriginFontSize = 12;

    /// <summary>内容刚换 / 刚展开这么久之内点卡片不算（mac 0.3 s）。</summary>
    private const long ClickGraceMs = 300;

    private static NoticeHost? _current;

    /// <summary>R33 截图自检（WindowShot）用：当前这扇窗口的 HWND，没开就是 0。</summary>
    internal static IntPtr HandleForProbe =>
        _current is null ? IntPtr.Zero : WinRT.Interop.WindowNative.GetWindowHandle(_current._window);

    /// <summary>--ui-snapshots 用：不用鼠标，直接摆出悬停展开的样子（PLAN-v8 第 5 批）。</summary>
    internal static void ExpandForProbe() => _current?.HoverStart();

    /// <summary>--notice-screen-test 用：不用鼠标，合回一行（同指针离开）。</summary>
    internal static void CollapseForProbe() => _current?.HoverEnd();

    /// <summary>--notice-anim-test 用：XAML 一共排了几次版。</summary>
    internal static int LayoutPassesForProbe { get; private set; }

    private readonly Window _window;

    private readonly Grid _root;

    /// <summary>卡片的底和内容（出现、收起、晃一下动它）：铺满舞台。</summary>
    private readonly Grid _stage;

    /// <summary>内容外面那层：裁成卡片的形状（_clipGeometry，和底一起变）。</summary>
    private readonly Grid _cardHost;

    /// <summary>卡片的底（填色 + 发丝线）和裁内容用的形状：舞台坐标（DIP），偏移、大小、圆角一起在合成器里过渡。</summary>
    private readonly CompositionRoundedRectangleGeometry _shapeGeometry;
    private readonly CompositionRoundedRectangleGeometry _clipGeometry;
    private readonly CompositionSpriteShape _cardShape;

    /// <summary>卡片现在（过渡的终点）在舞台里的位置和大小（DIP）。</summary>
    private Windows.Foundation.Rect _cardRect;

    /// <summary>卡片露在屏上（出场之后、收起之前）：这时尺寸、内容变了都做过渡；没露着时直接摆好。</summary>
    private bool _onScreen;

    /// <summary>动画走完把窗口的点击范围收回卡片那一块（动画时放开成整块舞台，不然走动的卡片被窗口区域裁掉）。</summary>
    private readonly DispatcherQueueTimer _settle;

    /// <summary>收起动画走完才真藏窗口；这之间又露面就叫停（Reveal）。</summary>
    private readonly DispatcherQueueTimer _exitTimer;
    private readonly Border _content;

    /// <summary>开着时的阴影：一叠圈（_shadowRings，里面那圈在前），整块淡进淡出。</summary>
    private readonly ShapeVisual _shadow;
    private readonly CompositionRoundedRectangleGeometry[] _shadowRings;
    private bool _shadowOn;

    /// <summary>发送方的图标（exe 路径 → 图），同一个程序只取一次（mac icons，最多 64 个）。</summary>
    private static readonly Dictionary<string, ImageSource> SourceIcons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>量标题、详情、按钮的字多宽（NoticeRules.RowRoom）。</summary>
    private readonly TextBlock _measureText = new();

    /// <summary>提示那一行 / 卡片的控件，两套轮着用（NoticeFace）：_face 是眼下这一套，换一条新的时换到另一套，旧的整块留在原地退场。</summary>
    private readonly NoticeFace[] _faces;
    private NoticeFace _face;

    private FontIcon _icon => _face.Icon;

    private Border _plate => _face.Plate;

    private Grid _sourceBox => _face.SourceBox;

    private Border _sourceImage => _face.SourceImage;

    private Border _badge => _face.Badge;

    private FontIcon _badgeIcon => _face.BadgeIcon;

    private StackPanel _originRow => _face.OriginRow;

    private Border _originRule => _face.OriginRule;

    private TextBlock _originLabel => _face.OriginLabel;

    private TextBlock _title => _face.Title;

    private TextBlock _detail => _face.Detail;

    private TextBlock _detailFull => _face.DetailFull;

    private StackPanel _buttons => _face.Buttons;

    private Button _close => _face.Close;

    private TextBlock _cardReading => _face.Reading;

    private Button _nextActivity => _face.Next;

    private NoticeFace MakeFace() => new(CloseClicked, () =>
    {
        if (_mute is { } mute)
        {
            Run(new NoticeAction(T("不再接收"), mute));
        }
    }, () => TurnActivity(1));

    private readonly IslandHazeLayer _haze;

    private readonly HWND _hwnd;
    private readonly DispatcherQueueTimer _hideTimer;

    /// <summary>挂着的那条露着时每秒看一眼指针换没换屏（E3）。</summary>
    private readonly DispatcherQueueTimer _follow;

    /// <summary>悬停着、XAML 报了「离开」可指针还在窗口上（自己改大小时的假离开）：盯着指针，真离开了再合上。</summary>
    private readonly DispatcherQueueTimer _hoverWatch;

    private bool _visible;

    /// <summary>挂着的那一条（Pin）：标题、详情、按钮、点 × 时做什么。</summary>
    private (string Title, string Detail, NoticeAction[] Actions, Action Dismiss)? _pin;

    /// <summary>现在露着的就是挂着的那一条（不自己收）。</summary>
    private bool _showingPin;

    /// <summary>隐身（DWM cloak）着等 XAML 画上：露面时先隐身再 ShowWindow，画好几帧才显形（见 Reveal）。</summary>
    private bool _cloaked;
    private long _firstFrameAt;
    private int _framesUntilUncloak;
    private DispatcherQueueTimer? _cloakFallback;
    private bool _progress;

    /// <summary>正在呼吸的前导（进行中的那条）：同一条再来时不从头开始。</summary>
    private Border? _breathing;

    /// <summary>
    /// 出错的那条要整座抖一下、窗口还隐身着等出场（mac 出错时 shakes += 1）：出场动画和抖是同一个 Translation，一起放会互相顶掉，
    /// 等出场了再抖（Uncloak）。
    /// </summary>
    private bool _shakeOnReveal;
    private int _generation;
    private IReadOnlyList<NoticeAction> _actions = Array.Empty<NoticeAction>();

    /// <summary>露着的是外来的提示（ShowOutside）：它带的按钮不算 HoldsOutside，下一条外来的直接换上。</summary>
    private bool _outside;

    /// <summary>露着的这一条前导画谁的图标（外来的提示、问「允许 / 不允许」那条）；null = 语气圆底。</summary>
    private NoticeSource? _source;

    /// <summary>卡片最下面来源那一行写谁（只有外来的提示有）、「不再接收」做什么。</summary>
    private NoticeSource? _origin;
    private Action? _mute;

    /// <summary>
    /// 按钮一开始就全露着、主按钮在最右、没有 ×，展开只往下长出说明、宽度只按第一行定（mac Content.isPinned）：挂着的提醒，
    /// 和问「允许 / 不允许」那条（它照常到点收）。
    /// </summary>
    private bool _buttonsOut;

    /// <summary>收着那一行的详情原文（换行换成了空格）：放不下时从它中间截。</summary>
    private string _detailLine = string.Empty;

    private bool _hovered;

    /// <summary>
    /// 提示长成了卡片：悬停时展开，离开后照旧开着直到收起（mac isExpanded）；进行中的、挂着的提醒离开就合回一行。
    /// </summary>
    private bool _expanded;

    /// <summary>正露着的是 Kitty 自己问「允许 / 不允许」的哪一条（ShowAsk 给的记号）；不是就是 null。</summary>
    private object? _askToken;

    private long _contentChangedAt;
    private long _hideDeadline;
    private long _remainingMs;

    /// <summary>
    /// 鼠标、键盘在上面时，或者那一张开着时来的那一条（H13，只留最新一条）：离开、收起、点了按钮时原样换上（停多久、外来的、来源、按钮的排法、
    /// 前导的小图都带着）。Token：哪一次问的（ShowAsk），没有就是 null。
    /// </summary>
    private Waiting? _pending;

    /// <summary>排着的一条。Progress：进行中的那种，排着的时候照样往前走（UpdateProgress），占着的被顶掉时要挪开（Park）；别的是 null。</summary>
    private sealed record Waiting(object? Token, string Title, Action? Gone)
    {
        public Func<bool> Show { get; set; } = static () => false;

        public Running? Progress { get; set; }
    }

    /// <summary>露着的这一条不再露着时叫一次（ShowWith）。</summary>
    private Action? _gone;

    /// <summary>正跑着按钮的动作：它弹的提示不排队（Run）。</summary>
    private bool _performing;

    /// <summary>露着的这一条的全部内容：卡片和一行交叉淡变时另填一套控件（CrossFade）。</summary>
    private Shown? _shown;

    private sealed record Shown(
        string Title, string Detail, NoticeTone Tone, double? Fraction, NoticeSource? Source, ImageSource? Image, string? Glyph);

    private NoticeHost()
    {
        _faces = new[] { MakeFace(), MakeFace() };
        _face = _faces[0];
        // 数字等宽：量宽的那个和画的那两个一样，不然量窄了
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(_measureText, FontNumeralAlignment.Tabular);

        // 位置（Margin）和大小由 Place 定；底是透明画刷：卡片上空着的地方也接得住指针（悬停、点卡片），舞台别处接不到
        _content = new Border
        {
            Padding = new Thickness(18, 0, 18, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = _face.Layout,
        };
        _cardHost = new Grid();
        _cardHost.Children.Add(_ghost);
        _cardHost.Children.Add(_content);
        var backdrop = new Grid();
        _stage = new Grid();
        _stage.Children.Add(backdrop);
        _stage.Children.Add(_cardHost);
        // 换内容时盖在上面的那层模糊（IslandHazeLayer）
        var haze = new Grid { IsHitTestVisible = false };
        _stage.Children.Add(haze);
        // 黑底上的字、按钮：不管 App 深浅色一律按深色
        _stage.RequestedTheme = ElementTheme.Dark;
        _root = new Grid
        {
            // 窗口的根一律深色：根是浅色时整块透明舞台被涂成白的（逐帧录到的），舞台也一律深色。
            // 不给背景：舞台空着的地方不接指针，悬停、点卡片只认卡片
            RequestedTheme = ElementTheme.Dark,
        };
        _root.Children.Add(_stage);

        // 卡片的底：一个圆角矩形（填色 + 发丝线），挂在内容后面那层；内容那层按同样的形状裁（两份几何一起动）
        var compositor = ElementCompositionPreview.GetElementVisual(_root).Compositor;
        _shapeGeometry = compositor.CreateRoundedRectangleGeometry();
        _clipGeometry = compositor.CreateRoundedRectangleGeometry();
        _cardShape = compositor.CreateSpriteShape(_shapeGeometry);
        var shapes = compositor.CreateShapeVisual();
        shapes.RelativeSizeAdjustment = Vector2.One;
        shapes.Shapes.Add(_cardShape);
        // 开着时的阴影（mac islandShadow，挂在形体上、不挂在内容上）：形体下面一叠圈，Morph 让每圈跟形体走同一根弹簧，
        // 形体怎么变阴影跟着变。平时透明，SetShadow 淡进淡出。不用 LayerVisual + DropShadow：这扇透明窗口里它把整块舞台涂黑（文件头）
        _shadow = compositor.CreateShapeVisual();
        _shadow.RelativeSizeAdjustment = Vector2.One;
        _shadow.Opacity = 0;
        var alphas = NoticeRules.ShadowRings(ShadowRingCount, ShadowBlurDip, ShadowOpacity);
        _shadowRings = new CompositionRoundedRectangleGeometry[alphas.Length];
        for (var ring = 0; ring < alphas.Length; ring++)
        {
            _shadowRings[ring] = compositor.CreateRoundedRectangleGeometry();
            var shape = compositor.CreateSpriteShape(_shadowRings[ring]);
            shape.FillBrush = compositor.CreateColorBrush(Windows.UI.Color.FromArgb((byte)Math.Round(alphas[ring] * 255), 0, 0, 0));
            _shadow.Shapes.Add(shape);
        }

        var stack = compositor.CreateContainerVisual();
        stack.RelativeSizeAdjustment = Vector2.One;
        stack.Children.InsertAtTop(_shadow);
        BuildEars(compositor, stack);
        stack.Children.InsertAtTop(shapes);
        ElementCompositionPreview.SetElementChildVisual(backdrop, stack);
        ElementCompositionPreview.GetElementVisual(_cardHost).Clip = compositor.CreateGeometricClip(_clipGeometry);
        _haze = new IslandHazeLayer(haze, _clipGeometry);
        _hoverWatch = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _hoverWatch.Interval = TimeSpan.FromMilliseconds(120);
        _hoverWatch.IsRepeating = true;
        _hoverWatch.Tick += (_, _) =>
        {
            if (!_visible || !_hovered)
            {
                _hoverWatch.Stop();
            }
            else if (!PointerOnCard())
            {
                _hoverWatch.Stop();
                HoverEnd();
            }
        };
        _settle = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _settle.IsRepeating = false;
        _settle.Tick += (_, _) => SetHitArea(whole: false);
        _exitTimer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _exitTimer.IsRepeating = false;
        _exitTimer.Tick += (_, _) => HideWindow();
        _root.Tapped += OnTapped;
        _root.PointerEntered += (_, _) =>
        {
            if (_visible && !_hovered)
            {
                HoverStart();
            }
        };
        _root.PointerExited += (_, _) =>
        {
            if (!_visible || !_hovered)
            {
                return;
            }

            // 以前展开 / 合上要改窗口大小，XAML 跟上之前的一两帧里指针明明还在卡片上也会报「离开」，当真合上就来回跳
            // （2026-12-08 用户录屏）。现在窗口不动了，照样留着这道保险：指针还在卡片上就不算离开，改成盯着、真离开了再合上。
            if (PointerOnCard())
            {
                _hoverWatch.Start();
                return;
            }

            HoverEnd();
        };
        _root.LayoutUpdated += (_, _) => LayoutPassesForProbe++;
        // 读屏：轻提示是活区，出现时用 UIA 通知播报（讲述人 / NVDA 都认这一条）。
        AutomationProperties.SetLiveSetting(_root, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(_root, T("{0} 提示", Paths.ProductName));

        _window = new Window
        {
            Title = T("{0} 提示", Paths.ProductName),
            Content = _root,
            // 舞台全透明，卡片自己画
            SystemBackdrop = new TransparentBackdrop(),
        };
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        // 不要系统的边框：透明舞台外面会是一圈方形的阴影
        presenter.SetBorderAndTitleBar(false, false);
        _window.AppWindow.SetPresenter(presenter);
        _window.AppWindow.IsShownInSwitchers = false;
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(_window);
        // WinUI 还留着四边各 3 像素的系统框（舞台四周录到一圈白线、露面那一帧整块白）：客户区 = 整扇窗
        Frameless.Apply((IntPtr)_hwnd.Value, transparent: true);

        // 建好就把「不抢焦点」的样式挂上：第一次显示也不能激活，
        // 否则会在浮层里复制 / 删除之后把浮层抢掉（浮层失去激活就会收起）。
        var style = GetWindowLong((IntPtr)_hwnd.Value, GwlExStyle);
        SetWindowLong((IntPtr)_hwnd.Value, GwlExStyle, style | WsExNoActivate | WsExToolWindow);
        var round = 1; // DWMWCP_DONOTROUND：形状自己画
        DwmSetWindowAttribute((IntPtr)_hwnd.Value, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        // R116 先核对第 1 条 ②：透明画刷接上了、外面还是黑的——DWM 还在窗口后面垫着重定向表面；把「玻璃框」扩到整个客户区，透明处才透出下面
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea((IntPtr)_hwnd.Value, ref margins);

        _hideTimer = _window.DispatcherQueue.CreateTimer();
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) => Hide();
        // ponytail: 每秒轮询一次指针（只在挂着的那条露着时转）；要更跟手就挂鼠标钩子，不值得
        _follow = _window.DispatcherQueue.CreateTimer();
        _follow.Interval = TimeSpan.FromSeconds(1);
        _follow.IsRepeating = true;
        _follow.Tick += (_, _) => FollowPointer();
        BuildActivityViews();
        SyncShape(force: true);
        _root.PreviewKeyDown += OnIslandKey;
        _window.Activated += OnIslandActivated;
    }

    /// <summary>
    /// 指针在卡片上：指针下面最上面那扇窗口是这一扇（按屏幕上实际是谁，不信 XAML 的进出事件），并且落在卡片那一块里（不是透明舞台上）。
    /// 被别的窗口盖着的那一块不算：指针挪到盖着它的窗口上就合上。
    /// </summary>
    private bool PointerOnCard()
    {
        if (!PInvoke.GetCursorPos(out var cursor))
        {
            return false;
        }

        var hit = PInvoke.WindowFromPoint(cursor);
        if (hit == default || PInvoke.GetAncestor(hit, GET_ANCESTOR_FLAGS.GA_ROOT) != _hwnd)
        {
            return false;
        }

        var (left, top, right, bottom) = CardPixels();
        var origin = _window.AppWindow.Position;
        return cursor.X >= origin.X + left && cursor.X < origin.X + right && cursor.Y >= origin.Y + top && cursor.Y < origin.Y + bottom;
    }

    /// <summary>
    /// 顶部胶囊（提示、活动）现在占着的左右（物理像素，全局坐标）；没露着时是 null。晾衣绳的触发条让着它（PLAN-v50）。
    /// </summary>
    internal static (int Left, int Right)? TopSpan
    {
        get
        {
            if (_current is not { _onScreen: true } host)
            {
                return null;
            }

            var (left, _, right, _) = host.HitPixels();
            var origin = host._window.AppWindow.Position.X;
            return (origin + left, origin + right);
        }
    }

    /// <summary>舞台里卡片那一块的物理像素（窗口坐标，向外取整）。</summary>
    private (int Left, int Top, int Right, int Bottom) CardPixels()
    {
        var scale = _root.XamlRoot?.RasterizationScale ?? Displays.AtWindow(_hwnd).Scale;
        return ((int)Math.Floor(_cardRect.X * scale), (int)Math.Floor(_cardRect.Y * scale),
            (int)Math.Ceiling((_cardRect.X + _cardRect.Width) * scale), (int)Math.Ceiling((_cardRect.Y + _cardRect.Height) * scale));
    }

    /// <summary>
    /// 停着时窗口区域（物理像素，窗口坐标）：卡片那一块；阴影开着时连阴影（每边 ShadowBlurDip、往下多 ShadowDropDip），不然被区域切掉。
    /// </summary>
    private (int Left, int Top, int Right, int Bottom) HitPixels()
    {
        var card = CardPixels();
        var scale = _root.XamlRoot?.RasterizationScale ?? Displays.AtWindow(_hwnd).Scale;
        // 刘海顶边往外弯的两个角也在形体里，不算进去就被窗口区域切掉
        var ear = (int)Math.Ceiling(_form.Ear * scale);
        if (!_shadowOn)
        {
            return (Math.Max(0, card.Left - ear), card.Top, card.Right + ear, card.Bottom);
        }

        var spread = (int)Math.Ceiling(ShadowBlurDip * scale);
        var drop = (int)Math.Ceiling(ShadowDropDip * scale);
        var side = Math.Max(spread, ear);
        return (Math.Max(0, card.Left - side), Math.Max(0, card.Top - spread + drop), card.Right + side, card.Bottom + spread + drop);
    }

    /// <summary>
    /// 窗口接点击的范围（SetWindowRgn）：平时只有卡片那一块（开着阴影时连阴影，HitPixels），舞台别处的点击落到下面的窗口；
    /// whole = 正动着：走过的地方都算上（不然走动的卡片被窗口区域裁掉）。
    /// </summary>
    private void SetHitArea(bool whole)
    {
        var size = _window.AppWindow.Size;
        var (left, top, right, bottom) = HitPixels();
        if (whole)
        {
            // 动着：从哪来、到哪去两块一起，四边多留一圈（弹过头、抖、伸出去切歌）——空着的刘海停一下就鼓，不能每次都占住整块舞台
            var room = (int)Math.Ceiling(MovingRoomDip * (_root.XamlRoot?.RasterizationScale ?? 1));
            var still = _still ?? (left, top, right, bottom);
            _still = (left, top, right, bottom) = (Math.Min(left, still.Left), Math.Min(top, still.Top), Math.Max(right, still.Right), Math.Max(bottom, still.Bottom));
            (left, top, right, bottom) = (Math.Max(0, left - room), Math.Max(0, top - room), Math.Min(size.Width, right + room), Math.Min(size.Height, bottom + room));
        }
        else
        {
            _still = (left, top, right, bottom);
        }

        var region = CreateRectRgn(left, top, right, bottom);
        if (region != IntPtr.Zero && SetWindowRgn((IntPtr)_hwnd.Value, region, true) == 0)
        {
            DeleteObject(region);
        }
    }

    /// <summary>动着时点击范围四边多留多少（DIP）。</summary>
    private const double MovingRoomDip = 30;

    /// <summary>要动了：点击范围先放开成走过的那一片，seconds 之后收回卡片那一块。</summary>
    private void Settle(double seconds)
    {
        SetHitArea(whole: true);
        _settle.Stop();
        _settle.Interval = TimeSpan.FromSeconds(seconds + 0.05);
        _settle.Start();
    }

    /// <summary>底：胶囊是 black 0.92 + white 0.12 的发丝线（同 mac 没刘海的屏），刘海是纯黑、不描边；深浅色、高对比度都一样。</summary>
    private void ApplySkin()
    {
        var compositor = _cardShape.Compositor;
        _cardShape.FillBrush = compositor.CreateColorBrush(_notch ? Microsoft.UI.Colors.Black : IslandFill);
        _cardShape.StrokeBrush = _notch ? null : compositor.CreateColorBrush(IslandStroke);
        _cardShape.StrokeThickness = _notch ? 0 : 1;
    }

    /// <summary>马上收起正露着的这一条（自检拍图前用）。挂着的那条（Pin）不动。</summary>
    public static void HideNow()
    {
        if (_current is { _visible: true, _showingPin: false } host)
        {
            host.Hide(animated: false);
        }
    }

    /// <summary>正露着的还是标题为 title 的那一条就收起（取消更新、跳过这个版本之后，mac island.dismiss(ifShowing:)）；别的不动。</summary>
    public static void HideIfShowing(string title)
    {
        Unhold(title);
        if (_current is { _visible: true, _showingPin: false, _cardId: null } host && host._title.Text == title)
        {
            // 它自己的按钮叫收的：Run 看编号变了就不再收第二次，不然退场动画会被截断
            host._generation++;
            host.Hide();
        }
        else if (_current is { _pending: { } queued } waiting && queued.Title == title)
        {
            // 还排着没露面的：不出了（mac dismiss(ifShowing:)）
            waiting._pending = null;
            queued.Gone?.Invoke();
        }

        EndProgress(title);
    }

    /// <summary>--notice-screen-test 用：每段之后记一下状态（露着、胶囊、卡片、隐身、窗口在不在、舞台和卡片在哪）。</summary>
    internal static string StateForProbe => _current is not { } host
        ? "none"
        : $"visible={host._visible} wings={host._wings} card={host._cardId} onScreen={host._onScreen} cloaked={host._cloaked} " +
          $"shown={host._window.AppWindow.IsVisible} fullScreenHidden={host._fullScreenHidden} stage={host._window.AppWindow.Position.X},{host._window.AppWindow.Position.Y} " +
          $"rect={host._cardRect.X:0},{host._cardRect.Y:0},{host._cardRect.Width:0},{host._cardRect.Height:0} " +
          $"outsideCard={host.HitOutsideCard()} onCard={host.HitOnCard()}";

    /// <summary>
    /// --notice-screen-test 用：眼下露着哪一条，进行中的缩到刘海两边也算（Tucked），被别的窗口盖住的是 Covered；什么都没有时标题是空的。
    /// 盖住它的是自检自己的底板 ground（点到了底板、前台换了都会把它提上来）就放回提示下面，不算。
    /// </summary>
    internal static (string Title, bool Tucked, bool Covered) ShowingForProbe(IntPtr ground)
    {
        var (title, tucked) = _current is { _visible: true } shown ? (shown._title.Text, false)
            : Activities.FindLast(item => item.Kind == CapsuleActivityKind.Progress) is { } last ? (last.Title, true) : (string.Empty, false);
        if (title.Length == 0 || _current is not { _onScreen: true } host || host.HitOnCard() == "notice")
        {
            return (title, tucked, false);
        }

        PInvoke.SetWindowPos((HWND)ground, host._hwnd, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        return (title, tucked, host.HitOnCard() != "notice");
    }

    /// <summary>舞台里、点击范围外面一点（卡片、开着阴影时连阴影，再往外 6 像素）最上面是不是这扇窗口：不该是（透明舞台不挡点击）。</summary>
    private string HitOutsideCard()
    {
        var (left, _, right, bottom) = HitPixels();
        var origin = _window.AppWindow.Position;
        return WhoIsAt(origin.X + (left + right) / 2, origin.Y + bottom + 6);
    }

    /// <summary>卡片正中最上面是不是这扇窗口：该是。</summary>
    private string HitOnCard()
    {
        var (left, top, right, bottom) = CardPixels();
        var origin = _window.AppWindow.Position;
        return WhoIsAt(origin.X + (left + right) / 2, origin.Y + (top + bottom) / 2);
    }

    private string WhoIsAt(int x, int y)
    {
        var hit = PInvoke.WindowFromPoint(new System.Drawing.Point(x, y));
        return hit != default && PInvoke.GetAncestor(hit, GET_ANCESTOR_FLAGS.GA_ROOT) == _hwnd ? "notice" : "other";
    }

    /// <summary>--settings-probe 用：现在露着的提示写的什么（标题 + 说明）；没有露着的是空。</summary>
    internal static string TextForProbe => _current is { _visible: true } host ? $"{host._title.Text} · {host._detailFull.Text}" : string.Empty;

    /// <summary>--video-cancel-probe 用：点露着的提示上叫这个名字的按钮；没有这颗是 false。</summary>
    internal static bool PressForProbe(string title)
    {
        var button = _current is { _visible: true } host
            ? host._buttons.Children.OfType<Button>().FirstOrDefault(item => item.Visibility == Visibility.Visible && AutomationProperties.GetName(item) == title)
            : null;
        if (button is null ||
            Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(button)
                .GetPattern(Microsoft.UI.Xaml.Automation.Peers.PatternInterface.Invoke) is not Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider invoke)
        {
            return false;
        }

        invoke.Invoke();
        return true;
    }

    /// <summary>--notice-screen-test 用：照到点那样收起（带收起动画）。</summary>
    internal static void HideForProbe() => _current?.Hide();

    /// <summary>
    /// 提示和活动进不进截图、录屏（PLAN-v29 G1、PLAN-v50，mac 57c22b2d）：「截图、录屏时藏起来」开着时谁截都不进；关着时（默认）和别的窗口
    /// 一样拍得到、录得到，自己截图录屏也是。长截图时不进：一帧帧拼，上面的东西一变就被拼进好几段。
    /// Windows 只有 WDA 这一个开关、管所有截屏，所以长截图那几秒里别的程序也拍不到。截图自检（KITTY_HUD_CAPTURE=1，同录制条）放开。
    /// </summary>
    private static bool ExcludedFromCapture
        => Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") != "1" &&
           (SettingsService.Current.NoticeHidesFromCapture || ScrollingCapture.Active);

    /// <summary>长截图开始 / 结束时（ScrollingCapture）：正露着的那一扇按现在的状态重设一遍。</summary>
    internal static void RefreshCapture()
    {
        foreach (var host in Everywhere)
        {
            SetWindowDisplayAffinity((IntPtr)host._hwnd.Value, ExcludedFromCapture ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u /* WDA_NONE */);
        }
    }

    /// <summary>这扇窗口是提示的舞台：进得了画面，但它比形状大得多，截图不给悬停、单击选中（框选就行，mac 同）。</summary>
    internal static bool IsStage(IntPtr hwnd) => Everywhere.Any(host => (IntPtr)host._hwnd.Value == hwnd);

    /// <summary>「全屏时藏起来」开着、提示要出的那块屏（露着就是窗口所在的那块，否则鼠标所在的那块）正被全屏的程序占着（NoticeFullScreen）。</summary>
    private bool HidesForFullScreen(bool pinned)
    {
        if (!SettingsService.Current.NoticeHidesInFullScreen || pinned)
        {
            return false;
        }

        int x, y;
        if (_visible)
        {
            var position = _window.AppWindow.Position;
            var size = _window.AppWindow.Size;
            (x, y) = (position.X + size.Width / 2, position.Y + size.Height / 2);
        }
        else
        {
            PInvoke.GetCursorPos(out var cursor);
            (x, y) = (cursor.X, cursor.Y);
        }

        return NoticeFullScreen.Covers(Displays.MonitorBoundsAt(x, y));
    }

    public static void Show(string title, string detail, NoticeTone tone, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions);
    }

    /// <summary>
    /// 同 Show，前导换成一张小图（修剪、转 GIF 的结果带封面，PLAN-v43，mac IslandLeading .thumbnail）：和外来提示的来源图标同一格，
    /// 见 SetThumbnailLeading。image 是 null 时同 Show。
    /// </summary>
    public static void ShowWithImage(string title, string detail, NoticeTone tone, ImageSource? image, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions, image: image);
    }

    /// <summary>同 Show，前导是 source 的图标、右下角挂语气角标：Kitty 说某个程序的事（发得太频繁，PublicLinks）。不是它发来的，卡片上没有来源那一行。</summary>
    public static void ShowFrom(string title, NoticeTone tone, NoticeSource source)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, string.Empty, tone, null, Array.Empty<NoticeAction>(), source: source);
    }

    /// <summary>
    /// 同 Show，前导换成 glyph（语气色的圆底不变；mac symbol:，删除是垃圾桶这种），gone 在这一条不再露着时叫一次（到点、点了 ×、点了按钮、
    /// 被别的换掉、排着没轮到就被顶掉都算）：撤销留多久可以跟着提示走（钉图，PLAN-v65 §3.9）。
    /// </summary>
    public static void ShowWith(string title, string detail, NoticeTone tone, string? glyph, Action? gone, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions, glyph: glyph, gone: gone);
    }

    /// <summary>
    /// 外来的提示（PublicLinks，PLAN-v45 R241）：同 ShowFor，只是露着时不算 HoldsOutside——下一条外来的直接换上（mac Island.holdsOutside
    /// 不算 origin 不空的）；自家的进行中 / 带按钮 / 挂着的照旧挡外来的。前导是 source 的图标（成功以外的语气挂角标），
    /// 展开的卡片最下面是来源那一行，「不再接收」做 mute（PLAN-v45 复查，mac originRow）；actions 里只放「打开」类的。
    /// 返回出没出来：false = 「全屏时藏起来」藏掉了（悬停着排队的算出了），调用方这时别响提示音（mac 只在真出来那一刻响）。
    /// </summary>
    public static bool ShowOutside(
        double seconds, string title, string detail, NoticeTone tone, NoticeSource source, Action mute, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        return _current.ShowCore(title, detail, tone, null, actions, seconds, outside: true, source: source, mute: mute);
    }

    /// <summary>
    /// 问「「X」想显示提示」（PublicLinks.Ask，mac PublicLinks.ask）：前导是 source 的图标，按钮一开始就并排露着（第一个是主按钮、在最右），
    /// 没有 ×，停 seconds 照常到点收（mac isPinned + dwell）。它不是外来的提示：露着时照旧算 HoldsOutside（别的外来的排着）。
    /// </summary>
    public static void ShowAsk(double seconds, string title, NoticeSource source, object token, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, string.Empty, NoticeTone.Normal, null, actions, seconds, source: source, buttonsOut: true, token: token);
    }

    /// <summary>那一次问的（ShowAsk 的 token）还露着，或者还排着（鼠标在别的提示上）。</summary>
    public static bool IsAsking(object token)
        => _current is { } host && ((host._visible && ReferenceEquals(host._askToken, token)) || (host._pending is { } queued && ReferenceEquals(queued.Token, token)));

    /// <summary>岛上正开着东西（提示、卡片、那一张；收着的两边不算）。</summary>
    public static bool IsBusy => _current is { _visible: true };

    /// <summary>
    /// 正露着一条不该被外来的换掉的（mac Island.holdsOutside）：那一张开着、进行中的（缩进刘海两边的也算：外来的换上来会把它收掉）、带按钮的、
    /// 挂着的提醒和提问、你自己点开的卡片，或者鼠标正在上面。外来的提示（PublicLinks）这时排着，空了再出。外来的提示自己不算（外来的不挡外来的）。
    /// </summary>
    public static bool HoldsOutside => IsTucked ||
                                       (_current is { _visible: true } host &&
                                        (host._cardId == ShelfId || host._progress || host._showingPin || host._hovered || (host._actions.Count > 0 && !host._outside)));

    /// <summary>
    /// 同 HoldsOutside，外来的提示带按钮（「打开 …」）时也算（mac 5e563b04 U5「只要带按钮就等」）：「上次意外退出了」（CrashLog）这种自家的
    /// 用它等，免得把别人推来、正等着点的那条换掉。来源那一行的「不再接收」不算按钮。
    /// </summary>
    public static bool HoldsAny => _current is { _visible: true } host &&
                                   (host._progress || host._showingPin || host._hovered || host._actions.Count > 0);

    /// <summary>
    /// 进行中、报得出百分比（<paramref name="fraction"/> 0–1）：标题后面一条 56 宽的系统进度条，详情照旧写百分比。
    /// 同一个标题再调就原地改（只动进度条和宽度），不重新出场、不播报；一直挂着，60 s 兜底。只在 UI 线程调。
    /// 报不出百分比（mac island.showIfSlow 那种「正在…」）给 double.NaN：进度条来回走（IsIndeterminate）。
    /// 每走一格别再调它，用 UpdateProgress：它会顶掉别的提示、被 × 关掉了又弹出来，按钮也每次重建。
    /// </summary>
    public static void ShowProgress(string title, string detail, double fraction, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, NoticeTone.Normal, fraction, actions);
    }

    /// <summary>
    /// 同上，前导换成 glyph（强调色圆底 + 符号），一直轻轻呼吸，换成别的一条、收起了才停（mac IslandLeading 进行中的
    /// .breathe.pulse；系统关了动画效果时不动）。
    /// </summary>
    public static void ShowProgress(string title, string detail, double fraction, string glyph, params NoticeAction[] actions)
    {
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, NoticeTone.Normal, fraction, actions, glyph: glyph);
    }

    /// <summary>没有提示露着（收着的胶囊不算），或者露着的正是 title 那条进度：再挂一次「正在…」不会抢掉别的。</summary>
    public static bool IsFreeFor(string title)
        => _current is not { _visible: true } host || (host._progress && host._title.Text == title);

    /// <summary>
    /// 进度走了一格（mac Island.progress）：还露着同一个标题、还在进行中才改说明、进度条和宽度，60 s 兜底重新计时；
    /// 缩着的、排着的、放在一边的各改各的（AdvanceAway），被 × 关掉了的什么都不做。不重建按钮、不淡入、不播报。第一下用 ShowProgress。只在 UI 线程调。
    /// </summary>
    public static void UpdateProgress(string title, string detail, double fraction)
    {
        if (_current is not { _visible: true, _progress: true } host || host._title.Text != title)
        {
            AdvanceAway(title, detail, fraction);
            return;
        }

        _running = _running is null ? null : _running with { Detail = detail, Fraction = fraction };
        host._shown = host._shown is null ? null : host._shown with { Detail = detail, Fraction = fraction };
        host.SetDetail(detail);
        _ = host.SetFraction(fraction, animate: true);
        host.Place(host._expanded, snap: true);
        // 露着的时候那块屏进了全屏（「全屏时藏起来」开着）：先隐身，出来再露（mac 把岛变透明、计时照走）；不然会在全屏上一直挂到做完
        host.FollowFullScreen();
        // 指针在上面时计时本来就停着，离开了从 60 s 走（HoverEnd）
        if (!host._hovered)
        {
            host.StartHideTimer((long)(NoticeRules.ProgressSeconds * 1000));
        }
    }

    /// <summary>
    /// 换上这一条；false = 「全屏时藏起来」没出（悬停着排队的算出了）。source：前导画它的图标；outside 的另在卡片最下面写来源、mute 是「不再接收」；
    /// buttonsOut：按钮一开始就全露着（问「允许 / 不允许」那条；挂着的提醒自己就是）；image：前导换成这张小图（修剪、转 GIF 的结果带封面，PLAN-v43）；
    /// glyph：前导换成这个符号（进行中的一直呼吸，ShowProgress）；gone：不再露着时叫一次（ShowWith）；queued：排过队、现在换上来的（已经记过，也不再排）。
    /// </summary>
    private bool ShowCore(
        string title, string detail, NoticeTone tone, double? fraction, NoticeAction[] actions, double? seconds = null, bool outside = false,
        NoticeSource? source = null, Action? mute = null, bool buttonsOut = false, ImageSource? image = null, string? glyph = null, object? token = null,
        bool queued = false, Action? gone = null)
    {
        var quiet = fraction is not null && _progress && _visible && _title.Text == title;
        if (fraction is { } step && !quiet && AdvanceTucked(title, detail, step, actions))
        {
            // 同一件缩在刘海两边：接着走，不重新弹
            return true;
        }

        // 挂着的提醒（要不要等由 ShowPinned 看，记进最近的提示由 Pin 做）
        var isPin = _pin is { } held && held.Title == title && held.Detail == detail;
        if (fraction is null && !queued && !isPin)
        {
            // 结果来了：缩着的那件让开，它再走一格时自己回来（mac endProgress）；占着的（Hold）留着，来的是别的事。
            // 先记进最近的提示，再看排不排（排着的可能到最后也没露过面）
            _ = Activities.RemoveAll(item => item.Kind == CapsuleActivityKind.Progress && !Held.Contains(item.Title));
            Remember(title, detail, tone, actions, source, image, glyph);
        }

        // H13：鼠标、键盘正在上面、那一张开着时来的新提示先排着（只留最新一条），离开、收起时原样换上；进行中那条的进度和结果原地换，
        // 占着的（Hold）又不例外：来的不是它的结果。按钮自己弹的结果当场换（mac perform 先收起再跑）
        if (!queued && !isPin && !_performing && NoticeRules.Waits(
                board: _visible && _cardId == ShelfId, engaged: _hovered || _keyboard, progress: _progress,
                heldByOther: _progress && _running is { } working && working.Title != title && Held.Contains(working.Title)))
        {
            if (_pending is { Progress: { } displaced } && displaced.Title != title)
            {
                Park(displaced);
            }

            _pending?.Gone?.Invoke();
            var waiting = new Waiting(token, title, gone)
            {
                Progress = fraction is { } queuedAt ? new Running(title, detail, queuedAt, glyph, actions) : null,
            };
            waiting.Show = () => ShowCore(title, waiting.Progress?.Detail ?? detail, tone, waiting.Progress?.Fraction ?? fraction, actions,
                seconds, outside, source, mute, buttonsOut, image, glyph, token, queued: true, gone: gone);
            _pending = waiting;
            return true;
        }

        // 「全屏时藏起来」（PLAN-v29 G1）：提示要出的那块屏上前台正全屏就不出；挂着的提醒照常（mac：到点的提醒照常出现）
        if (HidesForFullScreen(pinned: isPin))
        {
            Log.Info("notice.hidden-fullscreen");
            gone?.Invoke();
            return false;
        }

        // 每条提示记一行它的原句（PLAN-v58 L5，mac Island.show）：填进去的名字、数字不记，进度只记第一次；外来的 PublicLinks 自己记来源
        if (!quiet && !outside)
        {
            var what = $"tone={tone} buttons={actions.Length} key={L10n.SourceOf(title)}";
            if (tone == NoticeTone.Error)
            {
                Log.Error($"notice.show {what}");
            }
            else if (tone == NoticeTone.Warning)
            {
                Log.Warn($"notice.show {what}");
            }
            else
            {
                Log.Info($"notice.show {what}");
            }
        }

        if (_visible && _progress && _running is { } showing && showing.Title != title)
        {
            // 露着的是占着的那件长活、来的是别的：先挪开，做完之前还回得来
            Park(showing);
        }

        if (_parked?.Title == title)
        {
            _parked = null;
        }

        if (fraction is { } started)
        {
            _running = quiet && _running is { } same ? same with { Detail = detail, Fraction = started, Glyph = glyph, Actions = actions } : new Running(title, detail, started, glyph, actions);
        }

        if (!quiet)
        {
            // 换了一条：键盘还回去（mac apply）
            ReleaseKeyboard();
            // 「所有显示器」：先把家挪到指针那块屏，提示从那块屏的刘海长出来
            FollowHome();
            // 空闲时也露着的那一条一直在屏上，后来建的置顶窗口（截图遮罩、钉图）会压住它：换上新的一条就提到最前面，不然看不见。
            // 状态屏要盖住一切，它开着时不提
            if (!StatusScreenHost.Active)
            {
                PInvoke.SetWindowPos(_hwnd, (HWND)new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0,
                    SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
            }
        }

        // 上一条正收到一半：接着用这扇窗口，形体从眼下的大小弹过去
        var resumed = Resume();
        // 露在主显示器的刘海上、鼠标在别的屏：提示出在鼠标那块，从头出场
        var jump = _wings && _onScreen && Displays.AtCursor() != Displays.AtWindow(_hwnd);
        if (jump)
        {
            _onScreen = false;
        }

        EndGlance();
        if (!quiet)
        {
            Left();
            _gone = gone;
        }

        SwapFace(quiet);
        _generation++;
        _question = null;
        _askToken = token;
        _progress = fraction is not null;
        _actions = actions;
        _outside = outside;
        _source = source;
        _origin = outside ? source : null;
        _mute = outside ? mute : null;
        // 挂着的那条原样再出一次（同标题同说明、正露着）不晃闹钟；弹出来、换了内容才晃（mac 那张卡按标题 + 说明认，换了才是新的一张）
        var samePin = _showingPin && _visible && _title.Text == title && _detailFull.Text == detail;
        _showingPin = isPin;
        _buttonsOut = _showingPin || buttonsOut;
        _shown = new Shown(title, detail, tone, fraction, source, image, glyph);
        FillFace(_shown, quiet);
        var dwell = seconds ?? NoticeRules.Seconds(_progress, error: tone == NoticeTone.Error, warning: tone == NoticeTone.Warning,
            hasDetail: !string.IsNullOrEmpty(detail), hasActions: actions.Length > 0, length: SettingsService.Current.NoticeLength);
        _contentChangedAt = Environment.TickCount64;
        // 露着的时候换内容（另一条提示、顶部胶囊上挂着的活动换成提示，PLAN-v34）：卡片的形状过渡到新大小（Place），新内容淡入；
        // 进度原地改（quiet）不淡，不然每一格进度闪一下
        var fromActivity = LeaveActivityView();
        if (_onScreen && !quiet && !_swapped)
        {
            Arrive();
        }

        _expanded = _hovered;
        Place(_expanded, atCursor: jump);
        if (_showingPin && !samePin)
        {
            Motion.Wiggle(_icon);
        }

        // 做成了的那条：对勾弹一下（mac symbolEffect(.bounce)，内容晚 60 ms 淡入，等看得见了再弹）
        if (tone == NoticeTone.Success && !quiet && _plate.Visibility == Visibility.Visible)
        {
            Motion.Cheer(_plate, 180);
        }

        // 出错的那条整座左右抖一下（mac Island.show：error 且不是进度原地换）
        if (tone == NoticeTone.Error && !quiet)
        {
            ShakeStage();
        }

        // 进不进截图和录屏每条按当时的设置和状态设（ExcludedFromCapture）：以前一律不进——开录那条「正在录屏」会录进每段视频的开头。
        RefreshCapture();
        if (!_visible)
        {
            _visible = true;
            if ((!fromActivity && !resumed) || jump)
            {
                Reveal();
            }
        }

        if (!quiet)
        {
            ArmTuck(_progress);
            // 托盘图标跟着：进行中一直呼吸，做成了弹一下（mac StatusItem.reflect）
            Tray.Working(_progress);
            if (tone == NoticeTone.Success && !_progress)
            {
                Tray.Pop();
            }
        }

        if (_showingPin)
        {
            _follow.Start();
        }
        else
        {
            _follow.Stop();
        }

        if (_hovered)
        {
            // 悬停着（进行中那条原地换了结果）：计时停着，离开时再走。
            _remainingMs = (long)(dwell * 1000);
        }
        else if (!_showingPin)
        {
            StartHideTimer((long)(dwell * 1000));
        }
        else
        {
            _hideTimer.Stop();
        }

        if (!quiet)
        {
            Announce(title, detail);
        }

        return true;
    }

    /// <summary>露着的那一条走了：告诉挂它的那一头。</summary>
    private void Left()
    {
        var gone = _gone;
        _gone = null;
        gone?.Invoke();
    }

    /// <summary>把这一条填进眼下这一套控件：按钮、标题、说明、来源那一行、进度条、前导。quiet：进度原地走一格。</summary>
    private void FillFace(Shown shown, bool quiet)
    {
        BuildButtons();
        _title.Text = shown.Title;
        SetDetail(shown.Detail);
        FillOrigin();
        var secondary = DetailBrush;
        _detail.Foreground = secondary;
        _detailFull.Foreground = secondary;
        if (shown.Fraction is { } value)
        {
            SetFraction(value, animate: quiet);
        }
        else
        {
            _face.Bar.Visibility = Visibility.Collapsed;
        }

        ApplyTone(shown.Tone, _progress ? null : shown.Glyph);
        if (shown.Source is not null)
        {
            SetSourceLeading(shown.Source, shown.Tone);
        }
        else if (shown.Image is not null)
        {
            SetThumbnailLeading(shown.Image);
        }
        else if (_progress)
        {
            // 进行中的：「…」（mac ellipsis.circle.fill），调用方给了符号就用它的；一直轻轻呼吸
            SetLeading(shown.Glyph ?? Glyphs.More, Theme.AccentColor, Theme.OnAccentColor, PlateGlyphSize);
        }

        Breathe(_progress && shown.Image is null && shown.Source is null);
        if (_showingPin)
        {
            // 挂着的提醒：闹钟（mac alarm.fill），弹出来、换了内容、每次催促时晃两下（PLAN-v45 R244，mac 7ec614cc 手感 G4；
            // 只晃符号、圆底不动，关了动画效果时不晃）。晃在 Place 之后：符号刚换了字号，排过版中心才对
            SetLeading(AlarmGlyph, Theme.AccentColor, Theme.OnAccentColor, PlateGlyphSize);
        }
    }

    /// <summary>
    /// 说明。收着那一行不折行：换行换成空格（外来的提示说明带几行，PLAN-v45 R241）；展开的 _detailFull 照旧分行。
    /// 放不下时 ApplyLayout 从 _detailLine 中间截。
    /// </summary>
    private void SetDetail(string detail)
    {
        _detailLine = detail.ReplaceLineEndings(" ");
        _detail.Text = _detailLine;
        _detailFull.Text = detail;
    }

    /// <summary>进度条走到哪（0–1）；NaN = 报不出百分比：不画条，只有前导在呼吸（mac fraction == nil）。返回条是不是刚露出来 / 刚收掉。</summary>
    private bool SetFraction(double value, bool animate)
    {
        var bar = _face.Bar;
        var shown = !double.IsNaN(value);
        var changed = shown != (bar.Visibility == Visibility.Visible);
        bar.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (shown)
        {
            _face.SetFraction(value, animate && !changed);
        }

        return changed;
    }

    /// <summary>前导呼吸 / 停（mac IslandLeading 进行中的 .breathe.pulse）。</summary>
    private void Breathe(bool on)
    {
        if (_breathing == (on ? _plate : null))
        {
            return;
        }

        if (_breathing is { } old)
        {
            Motion.IslandBreathe(old, on: false);
        }

        _breathing = on ? _plate : null;
        if (on)
        {
            Motion.IslandBreathe(_plate, on: true);
        }
    }

    private void StartHideTimer(long milliseconds)
    {
        _hideTimer.Stop();
        _hideTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, milliseconds));
        _hideDeadline = Environment.TickCount64 + milliseconds;
        _hideTimer.Start();
    }

    /// <summary>舞台的宽（DIP）：最宽的卡片两边各留 SideRoomDip。</summary>
    private const double StageWidth = MaxCardWidth + 2 * SideRoomDip;

    /// <summary>阴影淡进 / 淡出：跟形体同一条弹簧（mac 阴影挂在形体上，.animation(curve, value: shape)）；没露着、spring 是 null 时直接到位。</summary>
    private void SetShadow(bool on, SpringSpec? spring = null, int delayMs = 0)
    {
        if (_shadowOn == on)
        {
            return;
        }

        _shadowOn = on;
        // 0.45 已经叠在各圈的透明度里，这里整块 0 ↔ 1
        if (spring is { } curve && _onScreen)
        {
            Motion.IslandFollow(_shadow, on ? 1f : 0f, curve, delayMs: delayMs);
            return;
        }

        _shadow.StopAnimation("Opacity");
        _shadow.Opacity = on ? 1f : 0f;
    }

    /// <summary>
    /// 换上新的一条之前：正露着另一条提示 / 活动的卡片，就换到另一套控件上填新的，旧的那一套原样留在原地淡掉（mac 换内容时新旧各是一个视图）。
    /// 进度只走一格的（quiet）、还没露面的不换。
    /// </summary>
    private void SwapFace(bool quiet)
    {
        if (quiet || !_onScreen || _cloaked || !ReferenceEquals(_content.Child, _face.Layout))
        {
            return;
        }

        _face = ReferenceEquals(_face, _faces[0]) ? _faces[1] : _faces[0];
        // 另一套可能还在淡着（连着来两条）：当场拿走
        DropGhost();
        SetContent(_face.Layout, _noticePadding);
    }

    /// <summary>详情的字色：white 0.55（mac）。</summary>
    private static Brush DetailBrush => new SolidColorBrush(IslandDetail);

    private void ApplyLayout(bool expanded)
    {
        var hasDetail = !string.IsNullOrEmpty(_detailLine);
        // 挂着的提醒、问「允许 / 不允许」那条（mac pinnedCard / isPinned）：收着、展开是同一行——按钮一开始就全露着（主按钮在最右）、
        // 没有 ×；展开只往下长出完整说明，行里的详情原地淡掉、位置空着，第一行一点不挪
        var pinned = _buttonsOut;
        _detail.Visibility = hasDetail && (!expanded || pinned) ? Visibility.Visible : Visibility.Collapsed;
        _detail.Opacity = pinned && expanded ? 0 : 1;
        _detailFull.Visibility = hasDetail && expanded ? Visibility.Visible : Visibility.Collapsed;
        _close.Visibility = expanded && !pinned ? Visibility.Visible : Visibility.Collapsed;
        // 外来的提示：展开的卡片最下面来源那一行（mac originRow 只在卡片里）
        _originRow.Visibility = expanded && _origin is not null ? Visibility.Visible : Visibility.Collapsed;
        // 标题、详情、露着的按钮整行不超过 460，放不下先压详情、再截标题（mac Island.rowRoom）。标题在横排的 StackPanel 里，
        // 外面的 Grid 截不到它，展开的卡片也要给它一个最宽。详情放不下从中间截（mac inlineDetail .middle）
        var (title, detail) = RowRoom(expanded && !pinned);
        _title.MaxWidth = title ?? double.PositiveInfinity;
        _detail.MaxWidth = detail;
        _detail.Text = FitMiddle(_detailLine, detail, Theme.FontSize("Kitty.FontSize.Body"), semibold: false);

        // 收着时只露第一个（最主要的）；展开后露其余的和最右边强调色的那个（H11，顺序是 BuildButtons 排好的）。挂着的一直是展开的那一排。
        for (var index = 0; index < _buttons.Children.Count; index++)
        {
            var shown = expanded || pinned ? index > 0 : index == 0;
            _buttons.Children[index].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 第一行的标题、详情最宽多少（NoticeRules.RowRoom）：量这一条的字和露着的按钮——收着时第一个，按钮全露着的那条、展开的卡片是全部；
    /// 展开的卡片详情折在下面（不在这一行），× 当成一个没字的按钮（20 宽、前面空 8），活动的「下一个」同理（28 宽）。
    /// </summary>
    private (double? Title, double Detail) RowRoom(bool card)
    {
        var body = Theme.FontSize("Kitty.FontSize.Body");
        var label = Theme.FontSize("Kitty.FontSize.Label");
        var buttons = (_buttonsOut || card ? _actions : _actions.Take(1)).Select(action => TextWidth(action.Title, label, semibold: true)).ToList();
        if (card)
        {
            buttons.Add(0);
            if (_nextActivity.Visibility == Visibility.Visible)
            {
                buttons.Add(8);
            }
        }

        double? detail = card || string.IsNullOrEmpty(_detailLine) ? null : TextWidth(_detailLine, body, semibold: false);
        return NoticeRules.RowRoom(TextWidth(_title.Text, body, semibold: true), detail, buttons, _face.Bar.Visibility == Visibility.Visible);
    }

    /// <summary>一段字一行多宽；量不出（还没排过版）是 0，当放得下（同 AppShortcutsWindow.Measure 的退路）。</summary>
    private double TextWidth(string text, double size, bool semibold)
    {
        _measureText.Text = text;
        _measureText.FontSize = size;
        _measureText.FontWeight = semibold ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        _measureText.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        return _measureText.DesiredSize.Width;
    }

    /// <summary>
    /// 一行放不下 width 时从中间截（mac truncationMode(.middle)：开头和结尾都还在）：按字数二分（LauncherText.MiddleEllipsis），
    /// 每一档量一次宽，最多量十来次。放得下、量不出（0）原样给；TextBlock 自己的尾部省略号兜底。
    /// </summary>
    private string FitMiddle(string text, double width, double size, bool semibold)
    {
        if (text.Length < 6 || double.IsInfinity(width) || TextWidth(text, size, semibold) <= width)
        {
            return text;
        }

        var (low, high) = (5, text.Length - 1);
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (TextWidth(LauncherText.MiddleEllipsis(text, mid), size, semibold) <= width)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return LauncherText.MiddleEllipsis(text, low);
    }

    /// <summary>
    /// 出提示时就把两种样子的按钮都建好：收着时第一个（普通样式）；展开时其余的 + 第一个（强调色、放最右）。
    /// 悬停只切显示（以前每次悬停都现建一遍按钮，鼠标一进来先卡一下）。
    /// </summary>
    private void BuildButtons()
    {
        _buttons.Children.Clear();
        // 没有按钮时这一列连左边的空一起收掉（mac 那一行里没有这一块）
        _buttons.Visibility = _actions.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_actions.Count == 0)
        {
            return;
        }

        // 第 0 个是收着时露的、最后一个是展开时强调色的那个：都是第一个（以前「不再接收」收着时不露，没有「打开」时塞一个空的占位、
        // 胶囊平白宽出 10——它挪到了卡片最下面的来源那一行，PLAN-v45 复查 B3）
        var main = _actions[0];
        _buttons.Children.Add(MakeButton(main, primary: false));
        // 从右往左排（mac actionButtons 倒着来）：主按钮在最右，挨着它的是第二个
        for (var index = _actions.Count - 1; index > 0; index--)
        {
            _buttons.Children.Add(MakeButton(_actions[index], primary: false));
        }

        _buttons.Children.Add(MakeButton(main, primary: true));
    }

    /// <summary>
    /// 内容刚换过 / 刚展开（按钮挪了位置）的那 0.3 秒里，按钮和 × 点了不算；别的程序问的更严，刚出来 1 秒之内点的、按的都不算（mac isSettled）。
    /// </summary>
    private bool IsSettled => Environment.TickCount64 - _contentChangedAt >= (_question is null ? ClickGraceMs : QuestionGuardMs);

    /// <summary>一颗按钮（样子见 IslandButton）。</summary>
    private Button MakeButton(NoticeAction action, bool primary)
    {
        var button = new Button
        {
            Content = action.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        IslandButton(button, primary);
        AutomationProperties.SetName(button, action.Title);
        button.Click += (_, _) =>
        {
            if (IsSettled)
            {
                Run(action);
            }
        };
        return button;
    }

    /// <summary>
    /// 岛上的胶囊按钮（mac IslandButton）：12 semibold、左右 10 上下 4、两头半圆；主按钮白 0.92 底黑字，其余 white 0.16 底白字；
    /// 悬停不换底（mac 不当 key 的窗口里不做悬停底），按下缩到 0.96、淡到 0.8（mac IslandButtonStyle）。
    /// </summary>
    private static void IslandButton(Button button, bool primary)
    {
        var fill = new SolidColorBrush(primary ? Windows.UI.Color.FromArgb(235, 255, 255, 255) : Windows.UI.Color.FromArgb(41, 255, 255, 255));
        var ink = new SolidColorBrush(primary ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);
        var none = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = fill;
            button.Resources["ButtonForeground" + state] = ink;
            button.Resources["ButtonBorderBrush" + state] = none;
        }

        button.Background = fill;
        button.Foreground = ink;
        button.BorderThickness = new Thickness(0);
        button.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        button.Padding = new Thickness(10, 4, 10, 4);
        button.CornerRadius = new CornerRadius(12);
        IslandPress(button);
    }

    /// <summary>
    /// 岛上的按钮按下（mac IslandButtonStyle）：缩到 0.96、淡到 0.8，松开 / 移开回原样。按钮自己吃掉按下，所以连已处理的也听（同 HomePanel.PressScale）。
    /// 淡用 XAML 的 Opacity（和合成层上出现时的淡入相乘，互不顶掉）。
    /// </summary>
    /// <remarks>when：这会儿算不算一颗按钮（两边右边那一截只有放歌时才是）；不给 = 一直是。</remarks>
    internal static void IslandPress(FrameworkElement button, Func<bool>? when = null)
    {
        void Press(bool down)
        {
            if (down && when?.Invoke() == false)
            {
                return;
            }

            Motion.Zoom(button, down ? 0.96f : 1f, MotionCurve.Instant);
            button.Opacity = down ? 0.8 : 1;
        }

        void Release(object sender, PointerRoutedEventArgs args) => Press(false);
        button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Press(true)), true);
        button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(Release), true);
    }

    internal static Button MakeCloseButton()
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Width = 28,
            Height = 28,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        // mac 卡片右上角的 ×：20 的圆钮，white 0.16 底、9 号符号 white 0.8，按下缩到 0.96
        var fill = new SolidColorBrush(Windows.UI.Color.FromArgb(41, 255, 255, 255));
        var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(204, 255, 255, 255));
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = fill;
            button.Resources["ButtonForeground" + state] = ink;
        }

        button.Background = fill;
        button.Foreground = ink;
        button.Width = button.Height = 20;
        button.CornerRadius = new CornerRadius(10);
        ((FontIcon)button.Content).FontSize = 9;
        IslandPress(button);
        AutomationProperties.SetName(button, T("关闭提示"));
        return button;
    }

    /// <summary>
    /// 点 ×、两指往上推（mac close / swipeAway）：收起这一条；挂着的提醒算「知道了」（dismiss 自己会 Unpin）；活动的卡片合回胶囊（Hide 里换回）。
    /// </summary>
    private void Dismiss()
    {
        if (_question is { } question)
        {
            // 别的程序问的：算没有选择
            question.Close();
            return;
        }

        if (_showingPin && _pin is { } pin)
        {
            Run(new NoticeAction(T("知道了"), pin.Dismiss));
            return;
        }

        if (_progress)
        {
            // 自己关掉的进行中：下一格进度不再把它叫回刘海两边（mac 同；活照做，结果照出）
            _running = null;
        }

        Hide();
    }

    private void CloseClicked()
    {
        if (Environment.TickCount64 - _contentChangedAt >= ClickGraceMs)
        {
            Dismiss();
        }
    }

    /// <summary>点了按钮：执行，然后收起（按钮自己又弹了新提示的话不收，比如「撤销」之后的「已撤销」）。</summary>
    private void Run(NoticeAction action)
    {
        // 先当成不在悬停：按钮自己弹的新提示要马上换上，不能排队（H13 的队只给别处来的）。排着的那条先拿在手里，让给按钮自己的结果（mac perform）。
        _hovered = false;
        var queued = _pending;
        _pending = null;
        var generation = _generation;
        _performing = true;
        try
        {
            action.Run();
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.action-failed {ex.GetType().Name}");
        }
        finally
        {
            _performing = false;
        }

        if (generation == _generation && _visible)
        {
            // 按钮没出新的：收起，有排着的就直接换上它
            _pending = queued;
            Hide();
        }
        else if (queued is { } waiting)
        {
            // 按钮自己收掉了：换上排着的；出了新的：等它收起再出
            if (_visible)
            {
                _pending ??= waiting;
            }
            else
            {
                _ = waiting.Show();
            }
        }
    }

    /// <summary>点卡片本身（不在按钮上）：只执行第一个「打开」类的按钮（H12）；刚换内容 / 刚展开 0.3 s 内不算。</summary>
    private void OnTapped(object sender, TappedRoutedEventArgs args)
    {
        // 收着的活动胶囊：点了展开成卡片（PLAN-v34）
        if (TapActivity(args))
        {
            return;
        }

        if (IsInsideButton(args.OriginalSource as DependencyObject))
        {
            return;
        }

        if (OnNotch(args.GetPosition(_root)))
        {
            args.Handled = true;
            TapNotch();
            return;
        }

        if (Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
        {
            return;
        }

        if (_actions.FirstOrDefault(action => action.Opens) is { } open)
        {
            args.Handled = true;
            Run(open);
        }
    }

    private static bool IsInsideButton(DependencyObject? element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is Button)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>悬停（H10）：停住计时，往下长成卡片，按钮全露出来、加 ×。</summary>
    private void HoverStart()
    {
        // 活动的卡片本来就展开着：只停住计时（PLAN-v34）
        if (CardHoverStart())
        {
            return;
        }

        _hovered = true;
        _hideTimer.Stop();
        _tuck?.Stop();
        _remainingMs = Math.Max(0, _hideDeadline - Environment.TickCount64);
        if (_question is null && !_expanded)
        {
            Expand();
        }

        // 别的程序问的那张一出来就是整张；离开过又回来的还展开着：只停住计时
    }

    /// <summary>一行长成卡片：停上去、键盘接过来时。</summary>
    private void Expand()
    {
        _expanded = true;
        if (!_buttonsOut)
        {
            // 挂着的那条展开时按钮不挪：不用防「刚展开」的那一下，快点也算（mac）
            _contentChangedAt = Environment.TickCount64;
        }

        // 一行 → 卡片：两份交叉淡变（mac .transition(.opacity)）；挂着的那条第一行一直不动，只往下长
        CrossFade(Motion.IslandBloom);
        Place(expanded: true);
        // 往下长的卡片可能伸到别的置顶窗口（晾衣绳、拖到顶上的控制条）底下：提到最前面，悬停着的这张整张看得见
        PInvoke.SetWindowPos(_hwnd, (HWND)new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        if (_buttonsOut)
        {
            // 挂着的那张、问「允许 / 不允许」那条按钮本来就全露着、没有 ×：只长出完整说明
            Appear(_detailFull, Motion.IslandBloom);
        }
    }

    private static void Appear(FrameworkElement element, SpringSpec spring)
        => Motion.IslandFollow(ElementCompositionPreview.GetElementVisual(element), 1f, spring, from: 0f);

    /// <summary>展开着的合回一行（进行中的、挂着的提醒，指针离开、键盘放开时）：形体缩回去，多出来的那些原地淡掉。</summary>
    private void Collapse()
    {
        _expanded = false;
        _contentChangedAt = Environment.TickCount64;
        CrossFade(MotionCurves.Of(MotionCurve.Retract)!.Value);
        Place(expanded: false);
        if (_buttonsOut && _detail.Visibility == Visibility.Visible)
        {
            Appear(_detail, MotionCurves.Of(MotionCurve.Retract)!.Value);
        }
    }

    /// <summary>
    /// 卡片 ↔ 一行（mac 两个视图、.transition(.opacity)，跟着形体那条弹簧）：另一套控件填上同样的内容淡进来，眼下这一套留在原地淡掉。
    /// 挂着的那条在 mac 是同一个视图、第一行一直不动：不换控件，只把收走的那段说明抄一份留在原地淡掉。
    /// </summary>
    private void CrossFade(SpringSpec spring)
    {
        if (_shown is not { } shown || !_onScreen || _cloaked || !ReferenceEquals(_content.Child, _face.Layout))
        {
            return;
        }

        void Fade(FrameworkElement ghost) => Motion.IslandFollow(ElementCompositionPreview.GetElementVisual(ghost), 0f, spring);
        if (_buttonsOut)
        {
            // 收走的只有那段说明：展开时行里的那句，合回时下面的整段
            if (CopyOf(_expanded ? _detail : _detailFull) is { } copy)
            {
                LeaveGhost(copy, Fade, spring.SettleSeconds);
            }

            return;
        }

        var old = _face.Layout;
        _face = ReferenceEquals(_face, _faces[0]) ? _faces[1] : _faces[0];
        LeaveGhost(old, Fade, spring.SettleSeconds);
        // 先记下换过了：填的时候图标不再单独弹一下
        _swapped = true;
        FillFace(shown, quiet: false);
        _content.Child = _face.Layout;
        Still(_content);
        Appear(_content, spring);
    }

    /// <summary>一段字原样抄一份，摆在它现在的位置（内容的坐标）；没露着是 null。</summary>
    private Canvas? CopyOf(TextBlock text)
    {
        if (text.Visibility != Visibility.Visible || text.ActualWidth <= 0 || _content.Child is null)
        {
            return null;
        }

        var at = text.TransformToVisual(_content).TransformPoint(default);
        var copy = new TextBlock
        {
            Text = text.Text,
            FontSize = text.FontSize,
            FontWeight = text.FontWeight,
            Foreground = text.Foreground,
            TextWrapping = text.TextWrapping,
            TextTrimming = text.TextTrimming,
            MaxLines = text.MaxLines,
            Width = text.ActualWidth,
        };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(copy, FontNumeralAlignment.Tabular);
        AutomationProperties.SetAccessibilityView(copy, AccessibilityView.Raw);
        // 那一层的内边距跟着内容（LeaveGhost），先减掉
        Canvas.SetLeft(copy, at.X - _content.Padding.Left);
        Canvas.SetTop(copy, at.Y - _content.Padding.Top);
        return new Canvas { Children = { copy } };
    }

    private void HoverEnd()
    {
        // 文件暂存正接着文件、菜单开着、正往外拖：不按指针算离开（PLAN-v57 R321）
        if (_shelfHeld)
        {
            return;
        }

        // 拿着键盘：指针来去不管，等 6 秒没按键（LetGo）
        if (_keyboard)
        {
            _hovered = false;
            return;
        }

        _hovered = false;
        // 鼠标在上面时排着的那条：现在原样换上（「全屏时藏起来」没换上的，手上这条照常合上、接着走时间）
        // 那一张开着时不换：它收起时自己换上（mac）
        if (_pending is { } pending && _cardId != ShelfId)
        {
            _pending = null;
            if (pending.Show())
            {
                return;
            }
        }

        // 活动的卡片：照旧展开着，到点合回胶囊（PLAN-v34）
        if (CardHoverEnd())
        {
            return;
        }

        // 进行中的、挂着的提醒合回一行、继续挂着；别的照旧展开着直到收起（mac：离开后照旧开着），接着走剩下的时间，至少 1.5 s
        if ((_progress || _showingPin) && _question is null && _expanded)
        {
            Collapse();
        }

        if (!_showingPin)
        {
            StartHideTimer(_progress ? 60_000 : Math.Max(1500, _remainingMs));
            ArmTuck(_progress);
        }
    }

    /// <summary>
    /// 语气图标：信息 / 进行中用强调色，做成了绿、警告橙、错误红（Windows 的 InfoBar 也是这几种颜色）。照 mac 画成语气色的圆底 + 符号：
    /// 做成了、警告、出错的符号是白的，信息的底是强调色、符号用强调色上的那个颜色（亮的强调色上是深色，mac IslandLeading）。
    /// </summary>
    private void ApplyTone(NoticeTone tone, string? glyph = null)
    {
        var (symbol, size) = glyph is null ? ToneSymbol(tone) : (glyph, PlateGlyphSize);
        SetLeading(symbol, ToneColor(tone), tone == NoticeTone.Normal ? Theme.OnAccentColor : Microsoft.UI.Colors.White, size);
    }

    private static (string Symbol, double Size) ToneSymbol(NoticeTone tone)
    {
        // mac：做成了 checkmark.circle.fill、警告 exclamationmark.triangle.fill、出错 exclamationmark.circle.fill、信息 info.circle.fill——这里都是圆底，警告和出错同一个「!」、靠颜色分
        return PlateSymbol(
            tone switch
            {
                NoticeTone.Normal => "InfoBarInformationalIconGlyph",
                NoticeTone.Success => "InfoBarSuccessIconGlyph",
                _ => "InfoBarWarningIconGlyph",
            },
            ToneGlyph(tone));
    }

    private static string ToneGlyph(NoticeTone tone) => tone switch
    {
        NoticeTone.Warning => Glyphs.WarningFilled,
        NoticeTone.Error => Glyphs.Error,
        NoticeTone.Success => Glyphs.Check,
        _ => Glyphs.InfoFilled,
    };

    private static Windows.UI.Color ToneColor(NoticeTone tone) => tone switch
    {
        NoticeTone.Warning => Theme.Argb(255, 255, 159, 10),
        NoticeTone.Error => Theme.Argb(255, 232, 17, 35),
        NoticeTone.Success => Theme.Argb(255, 48, 209, 88),
        _ => Theme.AccentColor,
    };

    /// <summary>
    /// 外来提示的前导（mac IslandLeading .source）：发送方程序的图标（取到之前是一个通用程序字形；命令行是 white 0.16 圆角块上的
    /// 命令提示符），成功 / 警告 / 出错在右下角挂语气色的小圆「✓」「!」（形状 + 颜色，信息不挂）。
    /// </summary>
    private void SetSourceLeading(NoticeSource source, NoticeTone tone)
    {
        _plate.Visibility = Visibility.Collapsed;
        _sourceBox.Visibility = Visibility.Visible;
        PaintSourceLeading(_sourceBox, _sourceImage, _badge, _badgeIcon, source, tone);
    }

    private static void PaintSourceLeading(Grid box, Border image, Border badge, FontIcon badgeIcon, NoticeSource source, NoticeTone tone)
    {
        // 上一条是带小图的（PaintThumbnailLeading 改过这一格的大小和描边）：换回 22 的方格
        box.Width = 22;
        image.Width = 22;
        image.Height = 22;
        image.BorderThickness = new Thickness(0);
        PaintSource(image, source);

        badge.Visibility = tone == NoticeTone.Normal ? Visibility.Collapsed : Visibility.Visible;
        if (tone != NoticeTone.Normal)
        {
            // 小圆的底是语气色、一圈卡片的底色把它和图标隔开（mac 黑圈）；上面白「!」，取得到 InfoBar 那组圆底符号就用它（和圆一样大）
            var (symbol, size) = ToneSymbol(tone);
            badge.Background = new SolidColorBrush(ToneColor(tone));
            badge.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Black);
            badgeIcon.Glyph = symbol;
            badgeIcon.FontSize = size == PlateSize ? BadgeSize - 3 : 7;
        }
    }

    /// <summary>
    /// 发送方的图标画进 22 的那一格：取到之前是一个通用程序字形；命令行是 white 0.16 圆角块上的命令提示符（mac apple.terminal.fill）。
    /// </summary>
    private static void PaintSource(Border image, NoticeSource source)
    {
        var ink = new SolidColorBrush(Windows.UI.Color.FromArgb(230, 255, 255, 255));
        if (source.Path is not { } path)
        {
            image.CornerRadius = new CornerRadius(5);
            image.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(41, 255, 255, 255));
            image.Child = new FontIcon
            {
                Glyph = Glyphs.TerminalFilled,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = ink,
            };
            image.Tag = null;
            return;
        }

        image.CornerRadius = new CornerRadius(0);
        image.Tag = path;
        void Paint(ImageSource icon)
        {
            image.Child = null;
            image.Background = new ImageBrush { ImageSource = icon, Stretch = Stretch.Uniform };
        }

        if (SourceIcon(path, icon =>
            {
                // 取的这一会儿这一格可能已经换成别的来源了
                if (image.Tag as string == path)
                {
                    Paint(icon);
                }
            }) is { } known)
        {
            Paint(known);
            return;
        }

        image.Background = null;
        image.Child = new FontIcon { Glyph = Glyphs.AppPlaceholder, FontSize = 16, Foreground = ink };
    }

    /// <summary>一个程序的图标：取过的当场给；没取过的给 null、在后台取，取到了叫 later（同一个程序只取一次）。</summary>
    internal static ImageSource? SourceIcon(string path, Action<ImageSource> later)
    {
        if (SourceIcons.TryGetValue(path, out var icon))
        {
            return icon;
        }

        _ = LoadSourceIconAsync(path, later);
        return null;
    }

    /// <summary>
    /// 结果带封面的前导（修剪、转 GIF，PLAN-v43；mac IslandLeading .thumbnail：26 × 18、圆角 4、填满裁掉、一圈发丝线）：用外来提示来源图标的
    /// 那一格（并 PLAN-v38 时合成一套：前导只有一个图片位，外来的放来源图标 + 角标，结果放缩略图），不挂语气角标。读屏不念（那一格本来就藏着）。
    /// </summary>
    private void SetThumbnailLeading(ImageSource image)
    {
        _plate.Visibility = Visibility.Collapsed;
        _sourceBox.Visibility = Visibility.Visible;
        PaintThumbnailLeading(_sourceBox, _sourceImage, _badge, image);
    }

    private static void PaintThumbnailLeading(Grid box, Border image, Border badge, ImageSource picture)
    {
        box.Width = 26;
        image.Width = 26;
        image.Height = 18;
        image.CornerRadius = new CornerRadius(4);
        image.BorderThickness = new Thickness(0.5);
        image.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(64, 255, 255, 255));
        image.Child = null;
        // 长图、竖图只露开头那一截（mac FlyCard.visiblePart）
        image.Background = new ImageBrush { ImageSource = picture, Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
        badge.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// 卡片最下面来源那一行（外来的提示）：「来自「X」」/「来自命令行」放不下从中间截（mac .middle）；不是外来的收起来。
    /// </summary>
    private void FillOrigin()
    {
        if (_origin is not { } origin)
        {
            _originRow.Visibility = Visibility.Collapsed;
            return;
        }

        var label = origin.Name is { } name ? T("来自「{0}」", name) : T("来自命令行");
        var room = MaxCardWidth - 36 - 12 - TextWidth(T("不再接收"), OriginFontSize, semibold: true);
        _originLabel.Text = FitMiddle(label, room, OriginFontSize, semibold: false);
        AutomationProperties.SetName(_originLabel, label);
        _originRule.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(36, 255, 255, 255));
        _originLabel.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(115, 255, 255, 255));
    }

    /// <summary>
    /// 圆底上的语气符号：WinUI 的 InfoBar 那一组（StatusCircle…，本来就是画在实心圆上、和圆一样的字号）；取不到退回普通符号、小一号。
    /// </summary>
    private static (string Glyph, double Size) PlateSymbol(string key, string fallback)
        => Application.Current?.Resources.TryGetValue(key, out var value) == true && value is string glyph && glyph.Length > 0
            ? (glyph, PlateSize)
            : (fallback, PlateGlyphSize);

    /// <summary>前导：plate 色的圆底、上面 ink 色的符号（字号 size）。</summary>
    private void SetLeading(string glyph, Windows.UI.Color plate, Windows.UI.Color ink, double size)
    {
        // 换回语气圆底（上一条是外来的、前导是来源图标的话收掉）
        _plate.Visibility = Visibility.Visible;
        _sourceBox.Visibility = Visibility.Collapsed;
        if (_onScreen && !_swapped)
        {
            // 同一条原地换（进行中的换了符号）：图标自己弹着换（mac symbolEffect(.replace)）；整条换掉的跟着内容一起来
            Motion.SwapGlyph(_icon, glyph);
        }
        else
        {
            _icon.Glyph = glyph;
        }

        _plate.Background = new SolidColorBrush(plate);
        _icon.Foreground = new SolidColorBrush(ink);
        _icon.FontSize = size;
    }

    /// <summary>
    /// 露面：先隐身（DWM cloak）再 ShowWindow，XAML 画上第一帧、再过 4 次合成且 ≥ 50 ms 才显形，内容跟一个淡入（同截图遮罩的 SetCloaked）。
    /// 直接露出来时 XAML 还没画上，先是一块空白：复制截图那一下 UI 线程还要关遮罩、建角落卡，忙 120–170 ms，
    /// 0.1.2 逐帧录到深色时黑一块、浅色时白一块。排到低优先级再露也不行：遮罩关掉后 UI 线程空了一拍，露出来以后才去建角落卡，
    /// 两种外观都成了白一块。隐身着 UI 线程忙的时候 Rendering 不来，就一直藏着。
    /// 显形之后整张卡片（底和字一起）从 0.6 放大、淡入；以前是底先蹦出来、字再淡入。
    /// </summary>
    private void Reveal()
    {
        // 上一条的收起动画还没走完：别再藏窗口了
        _exitTimer.Stop();
        _goHome = false;
        _fullScreenHidden = false;
        _cardHost.IsHitTestVisible = true;
        SetCloaked(true);
        // 藏着的时候整张卡片先透明，显形以后再入场（不然先满着闪一帧、再从 0 淡入）
        Motion.Fade(_stage, 0f, 0.001);
        _firstFrameAt = 0;
        _framesUntilUncloak = 4;
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        CompositionTarget.Rendering += OnRenderingWhileCloaked;
        PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)SwShowNoActivate);
        // 万一一直不来帧（设备丢失之类），最多藏 300 ms。
        if (_cloakFallback is null)
        {
            _cloakFallback = _window.DispatcherQueue.CreateTimer();
            _cloakFallback.Interval = TimeSpan.FromMilliseconds(300);
            _cloakFallback.IsRepeating = false;
            _cloakFallback.Tick += (_, _) => Uncloak();
        }

        _cloakFallback.Start();
    }

    private void OnRenderingWhileCloaked(object? sender, object args)
    {
        if (_firstFrameAt == 0)
        {
            _firstFrameAt = Environment.TickCount64;
            return;
        }

        if (--_framesUntilUncloak > 0 || Environment.TickCount64 - _firstFrameAt < 50)
        {
            return;
        }

        Uncloak();
    }

    private void Uncloak()
    {
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        _cloakFallback?.Stop();
        if (!_cloaked)
        {
            return;
        }

        SetCloaked(false);
        _onScreen = true;
        var visual = ElementCompositionPreview.GetElementVisual(_stage);
        // 上一次收起缩到了 0.6：先放回原大（关了动画效果时下面只淡入，不再缩放）
        visual.StopAnimation("Scale");
        visual.Scale = Vector3.One;
        Still(_content);
        SlideContent(0, 0, null);
        if (!Motion.Reduced && _notch)
        {
            // 刘海形态：从顶边一条线长出来，整座不缩放
            Motion.Fade(_stage, 1f, 0.001);
            GrowOut();
            if (_shakeOnReveal)
            {
                _shakeOnReveal = false;
                ShakeStage();
            }

            HideIfFullScreen();
            return;
        }

        if (!Motion.Reduced)
        {
            // 照 mac 没刘海的屏（IslandView Presence）：从 0.6 放大、淡入，顶边正中不动，两样都走 grow 弹簧；里面的内容照样晚一拍亮起来
            var top = CardTop();
            ElementCompositionPreview.SetIsTranslationEnabled(_stage, true);
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            visual.CenterPoint = new Vector3(top.X, top.Y, 0);
            visual.Scale = new Vector3(0.6f, 0.6f, 1f);
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, Vector3.One, Motion.IslandGrow));
            Motion.IslandFollow(visual, 1f, Motion.IslandGrow, from: 0f);
            Arrive();
            Settle(Motion.IslandGrow.SettleSeconds);
            // 出错的抖和放大一起（mac 同一拍：放大不动位移，抖接过去不打架）
            if (_shakeOnReveal)
            {
                _shakeOnReveal = false;
                ShakeStage();
            }

            HideIfFullScreen();
            return;
        }

        // 关了动画效果：只淡入（Motion.Entrance 自己不位移），也不抖
        _shakeOnReveal = false;
        Motion.IslandFollow(visual, 1f, Motion.IslandGrow, from: 0f);
        Settle(MotionCurves.ReducedFadeSeconds);
        HideIfFullScreen();
    }

    /// <summary>收着的那一样（空着、两边挂着东西）刚露面，前台正全屏：当场隐身。</summary>
    private void HideIfFullScreen()
    {
        if (_wings)
        {
            FollowFullScreen();
        }
    }

    /// <summary>整座左右抖一下（mac Shake：−7 / 6 / −4 / 2 / 0，0.4 s；出错的那条、催促）：露着就当场抖，还隐身着等出场了再抖。关了动画效果不抖。</summary>
    private void ShakeStage()
    {
        if (_onScreen && !_cloaked)
        {
            Motion.Jolt(_stage);
            Settle(0.4);
        }
        else
        {
            _shakeOnReveal = true;
        }
    }

    /// <summary>卡片顶边的正中（舞台坐标）：出现、收起时缩放的支点。</summary>
    private Vector2 CardTop() => new((float)(_cardRect.X + _cardRect.Width / 2), (float)_cardRect.Y);

    private void SetCloaked(bool cloaked)
    {
        _cloaked = cloaked;
        var value = cloaked ? 1 : 0;
        DwmSetWindowAttribute((IntPtr)_hwnd.Value, 13 /* DWMWA_CLOAK */, ref value, sizeof(int));
    }

    /// <summary>挂着的那条露着、指针换了屏（或那块屏拔掉了）：挪到指针那块屏上重新摆（E3）。鼠标、键盘在提示上时不挪。</summary>
    private void FollowPointer()
    {
        if (!_visible || !_showingPin || _hovered || _keyboard)
        {
            return;
        }

        // 那块屏拔掉了：系统不一定把这扇工具窗挪回来，中心点不在任何一块屏上就算丢了
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var lost = !Displays.IsOnScreen(position.X + size.Width / 2, position.Y + size.Height / 2);
        if (lost || Displays.AtCursor() != Displays.AtWindow(_hwnd))
        {
            Place(_question is not null, atCursor: true);
        }
    }

    /// <summary>
    /// 收起：有排着的直接换上它，有挂着的（提醒、提问）换回它，让过位的长活（Park）换回来，还有活动就合回两边，都没有才真退场（mac dismiss）。退场：缩回 0.6、淡掉，
    /// 走完再藏窗口；系统关了动画效果时只淡出（ExitSeconds）。
    /// animated = false 马上藏（HideNow）。状态当场清掉：收起动画中途来了新提示，从眼下的样子接着来（Resume）。
    /// </summary>
    private void Hide(bool animated = true)
    {
        _hideTimer.Stop();
        _follow.Stop();
        _tuck?.Stop();
        _dip?.Stop();
        _pull = null;
        _release?.Stop();
        WatchOutside(false);
        ReleaseKeyboard();
        ForgetShelf();
        // 收掉的这一条不再算正进行着的：换上来的（排着的、挂着的）别又把它挪到一边（mac dismiss 走 apply、不走 swap）
        _progress = false;
        var queued = _pending;
        _pending = null;
        if (animated)
        {
            _hovered = false;
            if (queued is { } waiting && waiting.Show())
            {
                return;
            }

            if (_visible && _onScreen && !_showingPin && (_pin is not null || _pinnedQuestion is not null))
            {
                ShowPinned(closing: true);
                return;
            }

            // 让过位的长活换回来（有挂着的提醒时它先等着，mac）
            if (_pin is null && _pinnedQuestion is null && Unpark())
            {
                return;
            }

            if (!_visible && !_wings && _exitTimer.IsRunning)
            {
                // 已经在退场了：别把它截断
                return;
            }
        }
        else
        {
            queued?.Gone?.Invoke();
        }

        if (!_echo)
        {
            // 托盘图标不再跟着呼吸
            Tray.Working(false);
        }

        Left();

        // 还有活动（PLAN-v34）：不收窗口，原地换回胶囊
        if (FallBackToWings())
        {
            return;
        }

        var exit = animated && _onScreen && !_cloaked;
        // 退场那几百毫秒：按钮还画着，但点不到
        _cardHost.IsHitTestVisible = !exit;
        if (exit && _notch && !Motion.Reduced)
        {
            var seconds = TuckIn();
            Settle(seconds);
            _exitTimer.Interval = TimeSpan.FromSeconds(seconds);
        }

        _onScreen = false;
        _exitTimer.Stop();
        if (exit && _notch && !Motion.Reduced)
        {
            _exitTimer.Start();
        }
        else if (exit && !Motion.Reduced)
        {
            // 照 mac（Presence + curve）：内容当场开始退，30 毫秒以后整座缩回 0.6、淡掉，顶边正中不动，走 retract 弹簧
            var retract = MotionCurves.Of(MotionCurve.Retract)!.Value;
            LeaveContent();
            var visual = ElementCompositionPreview.GetElementVisual(_stage);
            var top = CardTop();
            visual.CenterPoint = new Vector3(top.X, top.Y, 0);
            var shrink = Motion.CurveTo(visual.Compositor, new Vector3(0.6f, 0.6f, 1f), retract);
            shrink.DelayTime = TimeSpan.FromMilliseconds(Motion.IslandRetractLag);
            visual.StartAnimation("Scale", shrink);
            Motion.IslandFollow(visual, 0f, retract, delayMs: Motion.IslandRetractLag);
            var seconds = retract.SettleSeconds + Motion.IslandRetractLag / 1000.0;
            Settle(seconds);
            _exitTimer.Interval = TimeSpan.FromSeconds(seconds);
            _exitTimer.Start();
        }
        else if (exit)
        {
            Motion.IslandFollow(ElementCompositionPreview.GetElementVisual(_stage), 0f, Motion.IslandGrow);
            Settle(MotionCurves.ReducedFadeSeconds);
            _exitTimer.Interval = TimeSpan.FromSeconds(MotionCurves.ReducedFadeSeconds);
            _exitTimer.Start();
        }
        else
        {
            HideWindow();
        }

        _visible = false;
        _progress = false;
        _hovered = false;
        _expanded = false;
        _question = null;
        _askToken = null;
        _shakeOnReveal = false;
        _stance = Stance.None;
        // 按钮留着跟整条一起退场，下一条自己重建（BuildButtons）
        _actions = Array.Empty<NoticeAction>();
        _buttonsOut = false;
        _source = null;
        _origin = null;
        _mute = null;
        // 别处来的提示收起了、还有挂着的：再露出来（挂着的那条自己被收起是 Unpin / 按钮处理过了，_pin 已经是 null）。
        var reshow = (_pin is not null || _pinnedQuestion is not null) && !_showingPin;
        _showingPin = false;
        if (reshow)
        {
            // 当场藏的（截图要冻结画面）：下一拍再出来
            _window.DispatcherQueue.TryEnqueue(ShowPin);
        }
    }

    /// <summary>
    /// 正收到一半（退场动画还在走）、要出的又在这块屏上：叫停，窗口接着用，形体、内容从眼下的样子接着来（mac：同一个视图，弹簧接着弹）。
    /// 返回接没接上；没接上的照常从藏着出场（Reveal）。
    /// </summary>
    private bool Resume(bool atHome = false)
    {
        if (_visible || _wings || !_exitTimer.IsRunning || _cloaked || (atHome ? !AtHome : Displays.AtCursor() != Displays.AtWindow(_hwnd)))
        {
            return false;
        }

        _exitTimer.Stop();
        _goHome = false;
        _onScreen = _resumed = true;
        _cardHost.IsHitTestVisible = true;
        // 胶囊形态、关了动画效果时整座在缩、在淡：弹回来
        var visual = ElementCompositionPreview.GetElementVisual(_stage);
        Motion.IslandFollow(visual, 1f, Motion.IslandGrow);
        if (!Motion.Reduced)
        {
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, Vector3.One, Motion.IslandGrow));
        }

        return true;
    }

    /// <summary>真藏窗口；还隐身着等第一帧就收了：不再等帧，下次露面重新隐身。</summary>
    private void HideWindow()
    {
        _exitTimer.Stop();
        // 走完退场才停呼吸：一开始就停，前导会先亮一下再淡掉
        Breathe(false);
        _window.AppWindow.Hide();
        _haze.Hide();
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        _cloakFallback?.Stop();
        _fullScreenHidden = false;
        if (_cloaked)
        {
            SetCloaked(false);
        }

        DropGhost();
        if (_goHome)
        {
            // 提示是在别的屏上出的：收完了，刘海回主显示器上露出来
            _goHome = false;
            _window.DispatcherQueue.TryEnqueue(RefreshActivities);
        }
    }

    /// <summary>
    /// 挂一条（提醒的轻提醒）：一直挂着，直到点了按钮或 ×（dismiss）。再挂一条换掉前一条。只在 UI 线程调。
    /// </summary>
    public static void Pin(string title, string detail, Action dismiss, params NoticeAction[] actions)
    {
        var host = _current ??= new NoticeHost();
        var same = host._pin is { } old && old.Title == title && old.Detail == detail;
        host._pin = (title, detail, actions, dismiss);
        // 只有一个位置：别的程序问的那句让出去，处理完提醒它自己再挂上来（PublicLinks.Tend）
        host._pinnedQuestion = null;
        if (same && host._showingPin && host._visible)
        {
            // 内容一样、正露着：只换按钮（mac pin）
            host._actions = actions;
            host.BuildButtons();
            host.Place(host._expanded);
            return;
        }

        if (!same)
        {
            Remember(title, detail, NoticeTone.Normal, actions, glyph: AlarmGlyph);
        }

        host.ShowPin();
    }

    /// <summary>撤下挂着的那一条（处理过了、功能关了）；正露着就收起。</summary>
    public static void Unpin()
    {
        if (_current is not { } host || host._pin is null)
        {
            return;
        }

        host._pin = null;
        if (host._showingPin && host._visible)
        {
            host.Hide();
        }
    }

    /// <summary>催一下：挂着的那条再出一次（播报），卡片左右晃。</summary>
    public static void Nudge()
    {
        if (_current is not { _pin: { } pin } host)
        {
            return;
        }

        if (host._showingPin && host._visible)
        {
            // 正露着：再播报一遍；指针不在上面时整座抖一下、闹钟晃两下（mac Island.nudge：指针在岛上时不抖、闹钟也不晃——
            // 人已经在看了，抖起来按钮会从指针底下跑开，2026-11-18 用户点错过）。悬停着也照样播报（以前这时排进队里，移开才念）
            host.Announce(pin.Title, pin.Detail);
            if (!host._hovered)
            {
                host.ShakeStage();
                Motion.Wiggle(host._icon);
            }

            return;
        }

        // 正露着别的提示：不顶掉它（mac nudge 只管正显示着的那条），它收起时挂着的自己回来（ShowPinned closing）；什么都没露着才再出一次
        if (!host._visible)
        {
            host.ShowPin();
        }
    }

    private void ShowPin() => ShowPinned(closing: false);

    /// <summary>
    /// 把挂着的那条（提醒，没有就是别的程序问的那一问）换上来。那一张开着、指针或键盘正在别的那条上时先不换，它收起时自己换上来
    /// （closing = true：就是它在收）；别的当场换掉（mac pin）。
    /// </summary>
    private void ShowPinned(bool closing)
    {
        if (!closing && _visible && !_showingPin && (_cardId == ShelfId || _hovered || _keyboard))
        {
            return;
        }

        if (_pin is { } pin)
        {
            ShowCore(pin.Title, pin.Detail, NoticeTone.Normal, null, pin.Actions);
        }
        else
        {
            ShowQuestion();
        }
    }

    /// <remarks>bare：说的就是这一句，不接「可以…」（自己已经说了有哪些按钮、怎么按）。</remarks>
    private void Announce(string title, string detail, bool bare = false)
    {
        try
        {
            var text = string.IsNullOrWhiteSpace(detail) ? title : T("{0}，{1}", title, detail);
            if (_actions.Count > 0 && !bare)
            {
                text = T("{0}。可以{1}", text, L10n.List(_actions.Select(action => action.Title)));
            }

            var peer = FrameworkElementAutomationPeer.FromElement(_root) ??
                       FrameworkElementAutomationPeer.CreatePeerForElement(_root);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-notice");
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.announce-failed {ex.GetType().Name}");
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hWnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hWnd, int index, int value);

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmExtendFrameIntoClientArea")]
    private static partial int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    /// <summary>成功后区域归系统管，不能再删；失败（返回 0）时自己删。</summary>
    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(IntPtr hWnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr handle);
}

/// <summary>提示卡上发送方的图标在后台取（这一部分不带 unsafe：unsafe 的那一部分里不能 await）。</summary>
internal sealed partial class NoticeHost
{
    /// <summary>后台取一个 exe 的图标（同设置 › 外部推送那一页的 LoadAppIconAsync），取到了记下来、叫 done。</summary>
    private static async Task LoadSourceIconAsync(string path, Action<ImageSource> done)
    {
        try
        {
            var scale = _current?._root.XamlRoot?.RasterizationScale ?? Displays.AtCursor().Scale;
            var png = await Task.Run(() => ShellIcons.LoadPng(path, scale, 22));
            if (png is null)
            {
                return;
            }

            var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            using (var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                using (var writer = new Windows.Storage.Streams.DataWriter(stream))
                {
                    writer.WriteBytes(png);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                    writer.DetachStream();
                }

                stream.Seek(0);
                await image.SetSourceAsync(stream);
            }

            if (SourceIcons.Count >= 64)
            {
                SourceIcons.Clear();
            }

            SourceIcons[path] = image;
            done(image);
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.source-icon-failed {ex.GetType().Name}");
        }
    }
}
