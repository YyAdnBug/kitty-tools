// 轻提示（0.1.0 用户定：不学 mac 的刘海岛，用 Windows 自己的样子）：像 Win11 调音量 / 亮度时任务栏上方那块浮层，
// 鼠标所在屏的工作区底部居中、离任务栏 12；8 圆角、一圈灰发丝线，浅色 #F9F9F9、深色 #2C2C2C。
// 窗口是一块固定大小的透明「舞台」（放得下最大的卡片），露着的时候不挪、不改大小；卡片的底和发丝线由合成层画，出现、收起、
// 展开、合回、换内容都是卡片的形状在合成器里过渡、内容跟着滑（2026-12-08 用户「通知动画生硬」）。以前窗口就是卡片那么大、
// 每次变尺寸都挪真窗口：窗口改大小没法动画，也和内容不在同一帧——逐帧录到展开时旧内容贴在新窗口左上角闪两帧、合回时标题被
// 窗口上沿切掉一截、出现是一块空白先蹦出来字再淡入、收起一帧没了（--notice-screen-test）。系统亚克力不要了：提示窗口从不激活，
// 亚克力在不激活的窗口上一直是纯色兜底（量到的就是 #F9F9F9 / #2C2C2C，一点不透底），换成自己画看不出差别。
// 透明舞台不挡别处的点击：窗口区域（SetWindowRgn）平时只有卡片那一块，动画那几百毫秒放开成整块舞台。
// 按钮、进度条都是系统控件（主按钮 AccentButtonStyle）。
// 报得出百分比的（下载更新、转 GIF、压缩、上传）走 ShowProgress：标题后面一条细进度条，不重新出场、不播报；之后每走一格用 UpdateProgress：
// 还露着同一条才改字、进度条和宽度，按钮不重建（「取消」点得中），被别的提示顶掉、被 × 关掉了不再露面（mac Island.progress）。
// 能交互（PLAN-v8 第 5 批 H9–H14）：鼠标进来算悬停：停住计时、往上长成卡片（第一行 + 最多 4 行详情），
// 按钮全露出来、加 ×；离开合回一行、接着走剩下的时间（至少 1.5 s）。点卡片本身只执行「打开」类的按钮。
// 「离开」按屏幕上指针在不在这扇窗口上认（PointerOnWindow）：窗口自己改大小时 XAML 会报假的离开，信了就来回跳（2026-12-08）。
// 鼠标在上面时来的新提示先排着（只留最新的），进行中那条的结果原地换。
// 窗口不抢焦点：WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW，SW_SHOWNOACTIVATE。
// 设置 › 通用「提示」（PLAN-v29 G1，mac 0.10.5 a200851e，规则在 Core NoticeRules）：停多久（短 / 标准 / 长；出错 6 秒、带说明的警告 4 秒）、
// 全屏时藏起来（按提示要出的那块屏认，挂着的提醒照常）、截图录屏时藏起来（开着时 WDA_EXCLUDEFROMCAPTURE、谁截都不进；关着时提示和活动
// 都拍得进截图、录屏，Kitty Tools 自己长截图时照样不进，见 ExcludedFromCapture；PLAN-v50，mac 57c22b2d 用户「截图、录屏要拍得到」）。
// 灵动岛样式（PLAN-v27 I1–I5，设置 › 通用「提示显示在」屏幕顶部；默认还是底部）：同一扇窗口换位置和皮——
// 工作区顶部居中、离上沿 10，悬停往下长；黑底白字（深浅色都黑，同 mac 的岛），胶囊两头半圆（同一块舞台，卡片换黑底、圆角）。
// PLAN-v45 照 mac 没刘海的屏上那颗岛（IslandView 的 capsule 那一支）对齐：black 0.92 + white 0.12 发丝线，一行 36 高、最窄 120、左右 18，
// 前导 22 的语气色圆底 + 白符号，标题和详情排在同一行（详情 white 0.55、标题详情放不下时按 NoticeRules.RowRoom 截短），
// 按钮是岛上的胶囊按钮（主按钮白底黑字、在最右，其余 white 0.16 底），× 是 20 的圆钮；展开成卡片圆角 18，按钮和 × 靠右上角；
// 出现从 0.6 放大、收起缩回 0.6 并淡掉（顶边正中不动）。底部样式照旧（46 高、标题下面一行小字详情、系统按钮），要不要也换见 PLAN-v45 报告。
// 挂着的提醒（Pin，mac pinnedCard，两种样式一样）：按钮一弹出来就全露着（「稍后」和最右边的主按钮「知道了」），没有 ×；
// 停上去只往下长出完整说明，第一行一点不挪、卡片不变宽。
// Capsule 改成 false：顶部样式也画 8 圆角的黑卡片。
// 只换我们自己的提示，不碰系统通知（I5）；全屏不另做（I4）。设置改了 ApplyPosition 关掉重建。
// 挂着（Pin，PLAN-v12 N6 提醒的轻提醒，mac Island.pin）：不自己收，等点按钮（PLAN-v45 起没有 ×，主按钮「知道了」就是 dismiss，同 mac pinnedCard）；别处来的提示照常出，
// 它收起之后挂着的那条再露出来；Nudge = 再出一次、左右晃一下（催促）；Unpin 撤下。
// 挂着的那条跟着指针换屏（PLAN-v29 E3，mac Island.followPointer，issue #51）：边框亮在每块屏上，能关它的提示却只在到点那一刻指针所在的屏上；
// 露着时每秒看一眼指针在哪块屏，换了（或原来那块屏拔掉了）就挪过去，鼠标在提示上时不挪。全屏时本来就不藏（I4：置顶的小窗照常出）。
// 顶部样式上还挂「活动」（PLAN-v34：录制计时、一小时内的提醒倒数、正在播放）：没有提示时同一扇窗口收成一颗矮胶囊，提示来了原地让位，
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
// - 内容进出没有 mac 那层模糊（blur 8 → 0）：WinUI 给一块 XAML 加模糊要先把它抓成表面（CompositionVisualSurface）再套 Win2D 的高斯模糊画刷、
//   原件藏起来，每次换内容都要重抓；同状态屏标题那条（MAC-DIFF），这里只淡入淡出。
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
    Normal,
    Warning,
    Error,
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
            NoticeHost.Show(T("打不开"), ex.GetType().Name, NoticeTone.Error);
        }
    }
}

internal sealed unsafe partial class NoticeHost
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int SwShowNoActivate = 4;

    /// <summary>一行的高度（DIP）。</summary>
    private const double RowHeight = 46;

    /// <summary>内容最宽（DIP），再长就省略。</summary>
    private const double MaxCardWidth = 460;

    /// <summary>展开的卡片最高：第一行 46 + 4 行详情 + 底下 10。</summary>
    private const double MaxCardHeight = 134;

    /// <summary>卡片底边离工作区底边（任务栏上沿）的距离，Win11 音量浮层也是这么高。</summary>
    private const double BottomGap = 12;

    /// <summary>灵动岛样式：胶囊顶边离工作区顶边（PLAN-v27 I1；mac 窗口在菜单栏下 8、胶囊在窗口里再往下 2，共 10）。</summary>
    private const double TopGap = 10;

    /// <summary>灵动岛样式展开成卡片时的圆角（收着时是高的一半；mac 无刘海屏的卡片 18）。</summary>
    private const double IslandCardRadius = 18;

    /// <summary>灵动岛样式一行多高（mac Island.chin 36）、最窄多宽（mac 胶囊 120）。</summary>
    private const double IslandRowHeight = 36;

    private const double IslandMinWidth = 120;

    /// <summary>灵动岛样式前导那个圆底的直径（mac 22 的框里约 18.5 的圆）、圆底上普通符号的字号（mac 12 × 12 的框）。</summary>
    private const double PlateSize = 20;

    private const double PlateGlyphSize = 11;

    /// <summary>灵动岛样式的底和字（mac：black 0.92 + white 0.12 发丝线；标题 white 0.95、详情 white 0.55）。</summary>
    private static readonly Windows.UI.Color IslandFill = Windows.UI.Color.FromArgb(235, 0, 0, 0);

    private static readonly Windows.UI.Color IslandStroke = Windows.UI.Color.FromArgb(31, 255, 255, 255);

    private static readonly Windows.UI.Color IslandTitle = Windows.UI.Color.FromArgb(242, 255, 255, 255);

    private static readonly Windows.UI.Color IslandDetail = Windows.UI.Color.FromArgb(140, 255, 255, 255);

    /// <summary>底部样式卡片的圆角（同 DWM 给窗口的 8 圆角）。</summary>
    private const double CardRadius = 8;

    /// <summary>出现 / 收起时卡片走多远（DIP，底部样式往上升、顶部往下落）；舞台在卡片走的那一边多留这么多（不超过 BottomGap、TopGap）。</summary>
    private const double TravelDip = 8;

    /// <summary>舞台两边多留的（DIP）：晃一下（Nudge）左右各走 7；顶部胶囊开着时的阴影（模糊 14）也要画在这里面，不然被窗口切成直边。</summary>
    private const double SideRoomDip = 24;

    /// <summary>舞台下面多留的（DIP）：最高的卡片底下还画得下阴影（模糊 14 + 往下 6）。</summary>
    private const double ShadowRoomDip = 24;

    /// <summary>收起：淡出 + 往回走 TravelDip 的时长（底部样式；顶部胶囊走 retract 弹簧）。</summary>
    private const double ExitSeconds = 0.14;

    /// <summary>
    /// 形体的两根弹簧（mac Style.Curve，2026-12-09 设置焕新 B3 拆开的）：一行、胶囊长开 islandGrow（0.42 / 0.12：悬停、快捷键叫出来的
    /// 没有手势的动量，回弹大了显得晃），展开成卡片 islandBloom（0.38 / 0.39：冲过头约 7% 再落回，只给大面）。
    /// Core 的 island 那条（0.42 / 0.22）给点胶囊、滚轮打开（mac 91cbfa6e）和飞行卡片落地这些别处用。
    /// </summary>
    private static readonly SpringSpec IslandGrow = new(0.42, 0.12);

    private static readonly SpringSpec IslandBloom = new(0.38, 0.39);

    /// <summary>阴影（mac islandShadow：black 0.45 / 模糊 14 / 往下 6）：叠几圈、每圈每边大多少由模糊定（NoticeRules.ShadowRings）。</summary>
    private const double ShadowOpacity = 0.45;

    private const double ShadowBlurDip = 14;

    private const double ShadowDropDip = 6;

    private const int ShadowRingCount = 14;

    /// <summary>外来提示前导右下角的语气角标：圆的直径（mac 10 号符号 + 1.5 的黑圈）。</summary>
    private const double BadgeSize = 13;

    /// <summary>卡片最下面来源那一行的字号（mac 11 → 刻度 12，PLAN-v7 §2.1）。</summary>
    private const double OriginFontSize = 12;

    /// <summary>触控板两指往上滑攒够这么多滚轮单位算推回去（一格滚轮；mac 没刘海的屏推够 24 点当场收）。</summary>
    private const int SwipeThreshold = ScrollSmoothing.Notch;

    /// <summary>两下滚轮之间隔得比这久就从头攒（另一次手势）。</summary>
    private const long SwipeGapMs = 250;

    /// <summary>
    /// 灵动岛样式画真胶囊（两头半圆）；false 时顶部样式画 8 圆角的黑卡片。
    /// 不写成 const：false 那条分支编译器会报「到不了的代码」（警告当错误）。
    /// </summary>
    private static readonly bool Capsule = true;

    private const double ProgressWidth = 56;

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

    /// <summary>这一扇是顶部的灵动岛样式（建的时候按设置定）。</summary>
    private readonly bool _top;

    /// <summary>顶部样式、并且画的是真胶囊（透明背景）。</summary>
    private readonly bool _capsule;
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
    private readonly FontIcon _icon;

    /// <summary>前导：顶部胶囊是语气色 / 活动色的圆底（mac IslandLeading），底部样式是透明的、只放上了色的符号。</summary>
    private readonly Border _plate;

    /// <summary>外来提示的前导（和 _plate 同一格，二选一）：发送方的图标（_sourceImage）+ 右下角的语气角标（_badge）。</summary>
    private readonly Grid _sourceBox;
    private readonly Border _sourceImage;
    private readonly Border _badge;
    private readonly FontIcon _badgeIcon;

    /// <summary>展开的卡片最下面来源那一行（外来提示才有）：发丝线 + 「来自「X」」+「不再接收」。</summary>
    private readonly StackPanel _originRow;
    private readonly Border _originRule;
    private readonly TextBlock _originLabel;
    private readonly Button _originMute;

    /// <summary>顶部胶囊开着时的阴影（底部样式没有：null）：一叠圈（_shadowRings，里面那圈在前），整块淡进淡出。</summary>
    private readonly ShapeVisual? _shadow;
    private readonly CompositionRoundedRectangleGeometry[] _shadowRings = Array.Empty<CompositionRoundedRectangleGeometry>();
    private bool _shadowOn;

    /// <summary>发送方的图标（exe 路径 → 图），同一个程序只取一次（mac icons，最多 64 个）。</summary>
    private static readonly Dictionary<string, ImageSource> SourceIcons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>量标题、详情、按钮的字多宽（NoticeRules.RowRoom）。</summary>
    private readonly TextBlock _measureText = new();
    private readonly TextBlock _title;
    private readonly TextBlock _detail;
    private readonly TextBlock _detailFull;
    private readonly StackPanel _buttons;
    private readonly Button _close;
    private readonly ProgressBar _progressBar;

    /// <summary>标题那一排、整行（活动层往里加读数和「下一个」：没进可视树之前 Parent 是 null，直接留着）。</summary>
    private readonly StackPanel _titleRow;
    /// <summary>第一行：前导 | 标题和详情（占剩下的宽）| 按钮 | 「下一个」| ×。卡片比这一行宽时按钮和 × 靠右上角（mac Spacer）。</summary>
    private readonly Grid _row;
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

    /// <summary>前导正在呼吸（ShowProgress 给了符号的那种）：同一条再来时不从头开始。</summary>
    private bool _breathing;

    /// <summary>
    /// 出错的那条要整座抖一下、窗口还隐身着等出场（mac 出错时 shakes += 1）：出场动画和抖是同一个 Translation，一起放会互相顶掉，
    /// 等出场了再抖（Uncloak）；_shakeLater 是底部样式等出场动画走完的那一拍。
    /// </summary>
    private bool _shakeOnReveal;
    private DispatcherQueueTimer? _shakeLater;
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

    /// <summary>触控板两指往上滑攒了多少、上一下是什么时候（SwipedUp）。</summary>
    private int _swipeSum;
    private long _swipeAt;
    private bool _hovered;
    private long _contentChangedAt;
    private long _hideDeadline;
    private long _remainingMs;

    /// <summary>鼠标在上面时来的那一条（H13，只留最新一条）：离开时原样再出一次（停多久、外来的、来源、按钮的排法、前导的小图都带着）。</summary>
    private Func<bool>? _pending;

    /// <summary>
    /// 底部样式再往上让多少（DIP，PLAN-v43）：录音控制条照 mac 离底 24 时，提示出在它上面、不盖住它；控制条收起时归 0。
    /// </summary>
    public static double BottomRaise { get; set; }

    private NoticeHost()
    {
        _top = SettingsService.Current.NoticePosition == "top";
        _capsule = _top && Capsule;
        // 顶部胶囊照 mac 那颗岛（IslandView.row）：间距 10、按钮之间 8；底部样式照旧（间距 12、按钮之间 6）。
        // 第一行是 Grid（按钮、× 要能靠右）：列之间的空用各自的外边距给，收起来的那一列连空一起没了（Grid 的 ColumnSpacing 不管列空没空）
        var gap = _top ? 10.0 : 12.0;
        _icon = new FontIcon
        {
            FontSize = _top ? PlateGlyphSize : 16,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _plate = new Border
        {
            Child = _icon,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, gap, 0),
        };
        if (_top)
        {
            // 22 的框里一个 20 的圆
            _plate.Width = PlateSize;
            _plate.Height = PlateSize;
            _plate.CornerRadius = new CornerRadius(PlateSize / 2);
            _plate.Margin = new Thickness(1, 0, 1 + gap, 0);
        }

        // 外来提示的前导（mac IslandLeading .source）：22 的格子里是发送方程序的图标（命令行是圆角块上的命令提示符），
        // 成功 / 警告 / 出错在右下角挂一个语气色的小圆（往外挪 3、一圈卡片底色隔开；信息不挂）。读屏不念（mac accessibilityHidden）
        _sourceImage = new Border { Width = 22, Height = 22 };
        _badgeIcon = new FontIcon
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _badge = new Border
        {
            Width = BadgeSize,
            Height = BadgeSize,
            CornerRadius = new CornerRadius(BadgeSize / 2),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransform = new TranslateTransform { X = 3, Y = 3 },
            Child = _badgeIcon,
            Visibility = Visibility.Collapsed,
        };
        _sourceBox = new Grid
        {
            Width = 22,
            Height = 22,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, gap, 0),
            Visibility = Visibility.Collapsed,
        };
        _sourceBox.Children.Add(_sourceImage);
        _sourceBox.Children.Add(_badge);
        AutomationProperties.SetAccessibilityView(_sourceBox, AccessibilityView.Raw);

        _title = new TextBlock
        {
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (_top)
        {
            _title.Foreground = new SolidColorBrush(IslandTitle);
        }

        _progressBar = new ProgressBar
        {
            Width = ProgressWidth,
            Minimum = 0,
            Maximum = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        // 顶部胶囊：详情和标题同一行、同字号（mac 13）；底部样式：标题下面一行小字
        _detail = new TextBlock
        {
            FontSize = Theme.FontSize(_top ? "Kitty.FontSize.Body" : "Kitty.FontSize.Label"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 400,
        };
        var titleRow = _titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = _top ? gap : 8 };
        titleRow.Children.Add(_title);
        titleRow.Children.Add(_progressBar);
        var texts = new StackPanel
        {
            Orientation = _top ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = _top ? gap : 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        texts.Children.Add(titleRow);
        texts.Children.Add(_detail);
        _buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = _top ? 8 : 6,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(_top ? gap : gap + 6, 0, 0, 0),
        };
        _close = MakeCloseButton();
        _close.Margin = new Thickness(_top ? 8 : gap, 0, 0, 0);
        var row = _row = new Grid { Height = _top ? IslandRowHeight : RowHeight };
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        Grid.SetColumn(texts, 1);
        Grid.SetColumn(_buttons, 2);
        Grid.SetColumn(_close, 4);
        row.Children.Add(_plate);
        row.Children.Add(_sourceBox);
        row.Children.Add(texts);
        row.Children.Add(_buttons);
        row.Children.Add(_close);

        // 展开后的完整详情：和标题左对齐（底部：图标 16 + 间距 12；顶部胶囊：圆底 22 + 间距 10，下面留 12，mac foldedDetail），最多 4 行。
        _detailFull = new TextBlock
        {
            FontSize = _top ? Theme.FontSize("Kitty.FontSize.Body") : 13,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 4,
            MaxWidth = _top ? MaxCardWidth - 36 - 32 : MaxCardWidth - 32 - 28,
            Margin = _top ? new Thickness(32, 0, 0, 12) : new Thickness(28, 0, 0, 10),
            HorizontalAlignment = HorizontalAlignment.Left,
            Visibility = Visibility.Collapsed,
        };
        // 数字等宽：进度每走一格，宽度不跟着抖（mac 进行中的详情是 monospacedDigit）；量宽的那个一起换，不然量窄了
        foreach (var text in new[] { _detail, _detailFull, _measureText })
        {
            Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        }

        // 外来提示展开的卡片最下面（mac originRow）：一条左右撑满的发丝线（白 0.14），下面左边「来自「X」」（white 0.45）、
        // 右边「不再接收」（medium、white 0.75，键盘够不着），线和字之间 10、底下留 12。字色在 FillOrigin 里按样式给
        _originRule = new Border { Height = 1 };
        _originLabel = new TextBlock
        {
            FontSize = OriginFontSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _originMute = new Button
        {
            Content = T("不再接收"),
            FontSize = OriginFontSize,
            FontWeight = Microsoft.UI.Text.FontWeights.Medium,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        AutomationProperties.SetName(_originMute, T("不再接收"));
        IslandPress(_originMute);
        _originMute.Click += (_, _) =>
        {
            if (_mute is { } mute)
            {
                Run(new NoticeAction(T("不再接收"), mute));
            }
        };
        var originLabels = new Grid();
        originLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        originLabels.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_originMute, 1);
        originLabels.Children.Add(_originLabel);
        originLabels.Children.Add(_originMute);
        _originRow = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
        _originRow.Children.Add(_originRule);
        _originRow.Children.Add(originLabels);
        // 透明底：悬停、按下也不换底（mac 是一行小字，按下缩一点、淡一点）
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            _originMute.Resources["ButtonBackground" + state] = clear;
            _originMute.Resources["ButtonBorderBrush" + state] = clear;
        }

        _originMute.Background = clear;

        var layout = new StackPanel();
        layout.Children.Add(row);
        layout.Children.Add(_detailFull);
        layout.Children.Add(_originRow);

        // 位置（Margin）和大小由 Place 定；底是透明画刷：卡片上空着的地方也接得住指针（悬停、点卡片），舞台别处接不到
        _content = new Border
        {
            Padding = _top ? new Thickness(18, 0, 18, 0) : new Thickness(16, 0, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = layout,
        };
        _cardHost = new Grid();
        _cardHost.Children.Add(_content);
        var backdrop = new Grid();
        _stage = new Grid();
        _stage.Children.Add(backdrop);
        _stage.Children.Add(_cardHost);
        // 建窗口时就按设置里选的深浅色。以前到第一次 ShowCore 才设，App 外观和系统不同（系统浅色、App 深色）时
        // 第一条提示从浅色那套过渡约 300 ms 才到深色（0.1.2 用户反馈）。灵动岛样式一律按深色（黑底上的字、按钮）。
        _stage.RequestedTheme = _top ? ElementTheme.Dark : Theme.EffectiveTheme;
        _root = new Grid
        {
            // 窗口的根一律深色：根是浅色时整块透明舞台被涂成白的（逐帧录到的），主题只给里面的舞台（解析成浅 / 深，「跟随」会跟到根的深色上）。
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
        if (_capsule)
        {
            // 顶部胶囊开着时的阴影（mac islandShadow，挂在形体上、不挂在内容上）：形体下面一叠圈，Morph 让每圈跟形体走同一根弹簧，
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
            stack.Children.InsertAtTop(shapes);
            ElementCompositionPreview.SetElementChildVisual(backdrop, stack);
        }
        else
        {
            ElementCompositionPreview.SetElementChildVisual(backdrop, shapes);
        }

        ElementCompositionPreview.GetElementVisual(_cardHost).Clip = compositor.CreateGeometricClip(_clipGeometry);
        ApplySkin();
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
        Frameless.Apply((IntPtr)_hwnd.Value);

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
    }

    /// <summary>
    /// 指针在卡片上：指针下面最上面那扇窗口是这一扇（按屏幕上实际是谁，不信 XAML 的进出事件），并且落在卡片那一块里（不是透明舞台上）。
    /// 被别的窗口盖着的那一块不算：展开的卡片伸到录音条底下时，指针挪到录音条上就合上。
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
    /// 顶部胶囊（提示、活动）现在占着的左右（物理像素，全局坐标）；没露着、提示显示在屏幕底部时是 null。晾衣绳的触发条让着它（PLAN-v50）。
    /// </summary>
    internal static (int Left, int Right)? TopSpan
    {
        get
        {
            if (_current is not { _top: true, _onScreen: true } host)
            {
                return null;
            }

            var (left, _, right, _) = host.CardPixels();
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
        if (!_shadowOn)
        {
            return card;
        }

        var scale = _root.XamlRoot?.RasterizationScale ?? Displays.AtWindow(_hwnd).Scale;
        var spread = (int)Math.Ceiling(ShadowBlurDip * scale);
        var drop = (int)Math.Ceiling(ShadowDropDip * scale);
        return (Math.Max(0, card.Left - spread), Math.Max(0, card.Top - spread + drop), card.Right + spread, card.Bottom + spread + drop);
    }

    /// <summary>
    /// 窗口接点击的范围（SetWindowRgn）：平时只有卡片那一块（开着阴影时连阴影，HitPixels），舞台别处的点击落到下面的窗口；
    /// whole = 整块舞台（动画那几百毫秒，不然走动的卡片被窗口区域裁掉）。
    /// </summary>
    private void SetHitArea(bool whole)
    {
        var size = _window.AppWindow.Size;
        var (left, top, right, bottom) = whole ? (0, 0, size.Width, size.Height) : HitPixels();
        var region = CreateRectRgn(left, top, right, bottom);
        if (region != IntPtr.Zero && SetWindowRgn((IntPtr)_hwnd.Value, region, true) == 0)
        {
            DeleteObject(region);
        }
    }

    /// <summary>要动了：点击范围先放开成整块舞台，seconds 之后收回卡片那一块。</summary>
    private void Settle(double seconds)
    {
        SetHitArea(whole: true);
        _settle.Stop();
        _settle.Interval = TimeSpan.FromSeconds(seconds + 0.05);
        _settle.Start();
    }

    /// <summary>
    /// 卡片的底按样式、深浅色上色：底部样式浅色 #F9F9F9 / 深色 #2C2C2C、一圈约 40% 的灰发丝线（量的是以前系统给的样子），
    /// 高对比度用系统的窗口色和文字色；灵动岛 black 0.92、white 0.12 的发丝线（胶囊才有，同 mac 没刘海的屏）。
    /// </summary>
    private void ApplySkin()
    {
        Windows.UI.Color fill, stroke;
        if (_top)
        {
            (fill, stroke) = (_capsule ? IslandFill : Theme.Shot.IslandBackground, _capsule ? IslandStroke : Microsoft.UI.Colors.Transparent);
        }
        else if (Theme.IsHighContrast)
        {
            var system = new Windows.UI.ViewManagement.UISettings();
            (fill, stroke) = (system.UIElementColor(Windows.UI.ViewManagement.UIElementType.Window),
                system.UIElementColor(Windows.UI.ViewManagement.UIElementType.WindowText));
        }
        else
        {
            fill = Theme.EffectiveTheme == ElementTheme.Dark ? Theme.Argb(255, 44, 44, 44) : Theme.Argb(255, 249, 249, 249);
            stroke = Theme.Argb(102, 117, 117, 117);
        }

        var compositor = _cardShape.Compositor;
        _cardShape.FillBrush = compositor.CreateColorBrush(fill);
        _cardShape.StrokeBrush = compositor.CreateColorBrush(stroke);
        _cardShape.StrokeThickness = 1;
    }

    /// <summary>马上收起正露着的这一条（延时截图到点：提示不能进冻结帧）。挂着的那条（Pin）不动。</summary>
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
        if (_current is { _visible: true, _showingPin: false, _cardId: null } host && host._title.Text == title)
        {
            // 它自己的按钮叫收的：Run 看编号变了就不再收第二次，不然退场动画会被截断
            host._generation++;
            host.Hide();
        }
    }

    /// <summary>--notice-screen-test 用：每段之后记一下状态（露着、胶囊、卡片、隐身、窗口在不在、舞台和卡片在哪）。</summary>
    internal static string StateForProbe => _current is not { } host
        ? "none"
        : $"visible={host._visible} wings={host._wings} card={host._cardId} onScreen={host._onScreen} cloaked={host._cloaked} " +
          $"shown={host._window.AppWindow.IsVisible} fullScreenHidden={host._fullScreenHidden} stage={host._window.AppWindow.Position.X},{host._window.AppWindow.Position.Y} " +
          $"rect={host._cardRect.X:0},{host._cardRect.Y:0},{host._cardRect.Width:0},{host._cardRect.Height:0} " +
          $"outsideCard={host.HitOutsideCard()} onCard={host.HitOnCard()}";

    /// <summary>舞台里、点击范围外面一点（卡片、开着阴影时连阴影，再往外 6 像素）最上面是不是这扇窗口：不该是（透明舞台不挡点击）。</summary>
    private string HitOutsideCard()
    {
        var (left, top, right, bottom) = HitPixels();
        var origin = _window.AppWindow.Position;
        var y = _top ? origin.Y + bottom + 6 : origin.Y + top - 6;
        return WhoIsAt(origin.X + (left + right) / 2, y);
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
        if (_current is { } host)
        {
            SetWindowDisplayAffinity((IntPtr)host._hwnd.Value, ExcludedFromCapture ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u /* WDA_NONE */);
        }
    }

    /// <summary>这扇窗口是提示的舞台：进得了画面，但它比形状大得多，截图不给悬停、单击选中（框选就行，mac 同）。</summary>
    internal static bool IsStage(IntPtr hwnd) => _current is { } host && (IntPtr)host._hwnd.Value == hwnd;

    /// <summary>「全屏时藏起来」开着、提示要出的那块屏（露着就是窗口所在的那块，否则鼠标所在的那块）上前台窗口盖满整块屏（Core NoticeRules）。</summary>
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

        return NoticeRules.HidesInFullScreen(true, ForegroundBounds(), Displays.MonitorBoundsAt(x, y), pinned);
    }

    /// <summary>
    /// 前台窗口看得见的边框（物理像素，DWMWA_EXTENDED_FRAME_BOUNDS）；桌面、任务栏、我们自己的窗口给 null（同 NoteDeck 认全屏的口径）。
    /// 晾衣绳（PLAN-v35 D4）也用它认「别的程序全屏占着这块屏」。
    /// </summary>
    internal static WorkArea? ForegroundBounds()
    {
        var front = PInvoke.GetForegroundWindow();
        if (front == default || Foreground.IsOurs(front))
        {
            return null;
        }

        var buffer = stackalloc char[32];
        var length = PInvoke.GetClassName(front, buffer, 32);
        var name = new string(buffer, 0, Math.Max(0, length));
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd")
        {
            return null;
        }

        return DwmGetWindowBounds((IntPtr)front.Value, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out var frame, sizeof(FrameRect)) == 0 &&
               frame.Right > frame.Left
            ? new WorkArea(frame.Left, frame.Top, frame.Right, frame.Bottom)
            : null;
    }

    /// <summary>
    /// 设置里换了「提示显示在」（PLAN-v27 I1）：手上这扇按旧样子建的，关掉；挂着的那条挪到新样子上。下一条提示按新设置建。
    /// 每次出提示前也看一眼（设置同步、导入、恢复默认改了它时不用另外接线）。
    /// </summary>
    public static void ApplyPosition()
    {
        if (_current is not { } host || host._top == (SettingsService.Current.NoticePosition == "top"))
        {
            return;
        }

        var pin = host._pin;
        host._pin = null;
        host.Hide(animated: false);
        host._window.Close();
        _current = null;
        if (pin is { } kept)
        {
            Pin(kept.Title, kept.Detail, kept.Dismiss, kept.Actions);
        }
    }

    public static void Show(string title, string detail, NoticeTone tone, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions);
    }

    /// <summary>
    /// 同 Show，前导换成一张小图（修剪、转 GIF 的结果带封面，PLAN-v43，mac IslandLeading .thumbnail）：和外来提示的来源图标同一格，
    /// 见 SetThumbnailLeading。image 是 null 时同 Show。
    /// </summary>
    public static void ShowWithImage(string title, string detail, NoticeTone tone, ImageSource? image, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, tone, null, actions, image: image);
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
        ApplyPosition();
        _current ??= new NoticeHost();
        return _current.ShowCore(title, detail, tone, null, actions, seconds, outside: true, source: source, mute: mute);
    }

    /// <summary>
    /// 问「「X」想显示提示」（PublicLinks.Ask，mac PublicLinks.ask）：前导是 source 的图标，按钮一开始就并排露着（第一个是主按钮、在最右），
    /// 没有 ×，停 seconds 照常到点收（mac isPinned + dwell）。它不是外来的提示：露着时照旧算 HoldsOutside（别的外来的排着）。
    /// </summary>
    public static void ShowAsk(double seconds, string title, NoticeSource source, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, string.Empty, NoticeTone.Normal, null, actions, seconds, source: source, buttonsOut: true);
    }

    /// <summary>
    /// 正露着一条不该被外来的换掉的（mac Island.holdsOutside）：进行中的、带按钮的、挂着的提醒，或者鼠标正在上面。
    /// 外来的提示（PublicLinks）这时排着，空了再出。外来的提示自己不算（外来的不挡外来的）。
    /// </summary>
    public static bool HoldsOutside => _current is { _visible: true } host &&
                                       (host._progress || host._showingPin || host._hovered || (host._actions.Count > 0 && !host._outside));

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
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, NoticeTone.Normal, fraction, actions);
    }

    /// <summary>
    /// 同上，前导换成 glyph（强调色圆底 + 符号；底部样式没有圆底），一直轻轻呼吸，换成别的一条、收起了才停（mac IslandLeading 进行中的
    /// .breathe.pulse；系统关了动画效果时不动）。
    /// </summary>
    public static void ShowProgress(string title, string detail, double fraction, string glyph, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current.ShowCore(title, detail, NoticeTone.Normal, fraction, actions, glyph: glyph);
    }

    /// <summary>没有提示露着（收着的胶囊不算），或者露着的正是 title 那条进度：再挂一次「正在…」不会抢掉别的。</summary>
    public static bool IsFreeFor(string title)
        => _current is not { _visible: true } host || (host._progress && host._title.Text == title);

    /// <summary>
    /// 进度走了一格（mac Island.progress）：还露着同一个标题、还在进行中才改说明、进度条和宽度，60 s 兜底重新计时；
    /// 别的情形（被别的提示换掉了、被 × 关掉了、还在排着）什么都不做。不重建按钮、不淡入、不播报、不露面。第一下用 ShowProgress。只在 UI 线程调。
    /// </summary>
    public static void UpdateProgress(string title, string detail, double fraction)
    {
        if (_current is not { _visible: true, _progress: true } host || host._title.Text != title)
        {
            return;
        }

        host.SetDetail(detail);
        host.SetFraction(fraction);
        host.Place(host._hovered, snap: true);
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
    /// glyph：前导换成这个符号、一直呼吸（进行中的，ShowProgress）。
    /// </summary>
    private bool ShowCore(
        string title, string detail, NoticeTone tone, double? fraction, NoticeAction[] actions, double? seconds = null, bool outside = false,
        NoticeSource? source = null, Action? mute = null, bool buttonsOut = false, ImageSource? image = null, string? glyph = null)
    {
        var quiet = fraction is not null && _progress && _visible && _title.Text == title;
        // H13：鼠标在上面时来的新提示先排着（只留最新一条），离开时原样再出一次；进行中那条的进度和结果原地换。
        if (_hovered && !_progress)
        {
            _pending = () => ShowCore(title, detail, tone, fraction, actions, seconds, outside, source, mute, buttonsOut, image, glyph);
            return true;
        }

        // 「全屏时藏起来」（PLAN-v29 G1）：提示要出的那块屏上前台正全屏就不出；挂着的提醒照常（mac：到点的提醒照常出现）
        if (HidesForFullScreen(pinned: _pin is { } held && held.Title == title && held.Detail == detail))
        {
            Log.Info("notice.hidden-fullscreen");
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

        _generation++;
        _pending = null;
        _progress = fraction is not null;
        _actions = actions;
        _outside = outside;
        _source = source;
        _origin = outside ? source : null;
        _mute = outside ? mute : null;
        // 挂着的那条原样再出一次（同标题同说明、正露着）不晃闹钟；弹出来、换了内容才晃（mac 那张卡按标题 + 说明认，换了才是新的一张）
        var samePin = _showingPin && _visible && _title.Text == title && _detailFull.Text == detail;
        _showingPin = _pin is { } pin && pin.Title == title && pin.Detail == detail;
        _buttonsOut = _showingPin || buttonsOut;
        BuildButtons();
        _stage.RequestedTheme = _top ? ElementTheme.Dark : Theme.EffectiveTheme;
        _title.Text = title;
        SetDetail(detail);
        FillOrigin();
        var secondary = DetailBrush;
        _detail.Foreground = secondary;
        _detailFull.Foreground = secondary;
        _progressBar.Visibility = _progress ? Visibility.Visible : Visibility.Collapsed;
        if (fraction is { } value)
        {
            SetFraction(value);
        }

        ApplyTone(tone);
        if (source is not null)
        {
            SetSourceLeading(source, tone);
        }
        else if (image is not null)
        {
            SetThumbnailLeading(image);
        }
        else if (glyph is not null)
        {
            SetLeading(glyph, Theme.AccentColor, Theme.OnAccentColor, PlateGlyphSize);
        }

        Breathe(glyph is not null);
        if (_showingPin)
        {
            // 挂着的提醒：闹钟（mac alarm.fill），弹出来、换了内容、每次催促时晃两下（PLAN-v45 R244，mac 7ec614cc 手感 G4；
            // 只晃符号、圆底不动，关了动画效果时不晃）。晃在 Place 之后：符号刚换了字号，排过版中心才对
            SetLeading(AlarmGlyph, Theme.AccentColor, Theme.OnAccentColor, PlateGlyphSize);
        }

        var dwell = seconds ?? NoticeRules.Seconds(_progress, error: tone == NoticeTone.Error, warning: tone == NoticeTone.Warning,
            hasDetail: !string.IsNullOrEmpty(detail), hasActions: actions.Length > 0, length: SettingsService.Current.NoticeLength);
        _contentChangedAt = Environment.TickCount64;
        ApplySkin();
        // 露着的时候换内容（另一条提示、顶部胶囊上挂着的活动换成提示，PLAN-v34）：卡片的形状过渡到新大小（Place），新内容淡入；
        // 进度原地改（quiet）不淡，不然每一格进度闪一下
        var fromActivity = LeaveActivityView();
        if (_onScreen && !quiet)
        {
            Motion.FadeIn(_content, MotionCurves.FadeInSeconds);
        }

        Place(_hovered);
        if (_showingPin && !samePin)
        {
            Motion.Wiggle(_icon);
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
            if (!fromActivity)
            {
                Reveal();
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

    /// <summary>进度条走到哪（0–1；NaN = 报不出，来回走）。</summary>
    private void SetFraction(double value)
    {
        // 只在变了时改：IsIndeterminate 反复置同一个值会让动画重来
        var unknown = double.IsNaN(value);
        if (_progressBar.IsIndeterminate != unknown)
        {
            _progressBar.IsIndeterminate = unknown;
        }

        if (!unknown)
        {
            _progressBar.Value = Math.Clamp(value, 0, 1);
        }
    }

    /// <summary>前导呼吸 / 停（和录制条的红点同一套：只淡，不像 mac 那样还跟着缩放）。</summary>
    private void Breathe(bool on)
    {
        if (_breathing == on)
        {
            return;
        }

        _breathing = on;
        HudParts.Breathe(_plate, on);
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

    /// <summary>
    /// 舞台的高（DIP）：最高的卡片（正在播放的卡片、带来源行的外来提示 MediaCardHeight，比提示展开的 MaxCardHeight 高）+ 出现时走的那一截
    /// + 底下画阴影的那一截（底部样式这一截在卡片上面，空着）。
    /// </summary>
    private const double StageHeight = MediaCardHeight + TravelDip + ShadowRoomDip;

    /// <summary>
    /// 排好收着 / 展开的样子，定卡片的大小和在舞台里的位置：舞台在鼠标所在屏的工作区底部居中，卡片底边离任务栏 12，
    /// 展开时底边不动往上长（H10）。灵动岛样式：舞台在工作区顶部，卡片顶边离上沿 8、展开时往下长；真胶囊收着时圆角是高的一半，
    /// 展开成卡片是 20。收着的活动胶囊矮一点（CollapsedHeight 32），正在播放的卡片高一点（ExpandedMaxHeight），PLAN-v34。
    /// 卡片露着时从原来的大小过渡过去（curve；系统关了动画效果时直接到位），内容跟着卡片的左上角滑；舞台只在没露着或换了屏时挪。
    /// curve 不给 = 照 mac IslandView.curve：展开成卡片 bloom、一行 / 胶囊 grow（PLAN-v45 复查 A6）；缩回 retract、鼓开 pop 由调用方点名。
    /// snap：进度走了一格（UpdateProgress），宽度直接到位、不走弹簧（mac 平时只是数字在变，不动画）。
    /// </summary>
    private void Place(bool expanded, bool atCursor = false, MotionCurve? curve = null, bool snap = false)
    {
        // 量自然大小：先去掉上一次定的大小和位置（DesiredSize 里带着 Margin）
        _content.Width = double.NaN;
        _content.Height = double.NaN;
        _content.Margin = default;
        // 进度走了一格、指针正在上面（多半要点「取消」）：不先按收着的样子量——那一下展开时的按钮收起又露出来，按到一半的点击就丢了。
        // 卡片从现在的宽往上长，不缩
        var width = _cardRect.Width;
        if (!snap || !expanded)
        {
            // 量之前先排一遍版：刚建的按钮、刚露出来的东西这时才套上模板，不然量窄了——第一条提示收着时按钮被裁掉（逐帧录到的）
            ApplyLayout(expanded: false);
            _content.UpdateLayout();
            _content.Measure(new Windows.Foundation.Size(MaxCardWidth, double.PositiveInfinity));
            // 最窄：活动的矮胶囊是它的高；顶部提示 120（mac 胶囊 max(120, 内容)）
            width = Math.Clamp(_content.DesiredSize.Width, _top && !_wings ? IslandMinWidth : CollapsedHeight, MaxCardWidth);
        }

        var height = CollapsedHeight;
        if (!expanded && _wings && _peeking)
        {
            // 指针停在胶囊上：两边鼓开一圈、往下长一点（PLAN-v45 R246，mac wingPeekGrow）
            width = Math.Min(width + 2 * PeekGrowWidth, MaxCardWidth);
            height += PeekGrowHeight;
        }

        if (expanded)
        {
            ApplyLayout(expanded: true);
            _content.UpdateLayout();
            // 挂着的提醒、问「允许 / 不允许」那条：只按第一行定宽（mac CardLayout firstRowOnly），完整说明在这个宽里折行——展开前后按钮一点不挪
            _content.Measure(new Windows.Foundation.Size(_buttonsOut ? width : MaxCardWidth, double.PositiveInfinity));
            width = _buttonsOut ? width : Math.Clamp(Math.Max(width, _content.DesiredSize.Width), Row, MaxCardWidth);
            height = Math.Clamp(_content.DesiredSize.Height, Row, ExpandedMaxHeight);
        }

        var display = (_visible || _wings) && !atCursor ? Displays.AtWindow(_hwnd) : Displays.AtCursor();
        var stage = _top
            ? MonitorLayout.NoticeTop(display.Work, display.Scale, StageWidth, StageHeight, TopGap - TravelDip)
            : MonitorLayout.Notice(display.Work, display.Scale, StageWidth, StageHeight, BottomGap + BottomRaise - TravelDip);
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var moved = position.X != stage.X || position.Y != stage.Y || size.Width != stage.Width || size.Height != stage.Height;
        if (moved)
        {
            var target = new RectInt32(stage.X, stage.Y, stage.Width, stage.Height);
            _window.AppWindow.MoveAndResize(target);
            // 挪到缩放不同的屏上，第一次会碰上 WM_DPICHANGED，大小被按两块屏的缩放比改掉；这时已经在这块屏上了，
            // 再摆一次不再变（同 ClotheslineCard.PlaceAgain，PLAN-v57 R324：挂着的提醒换屏后错位）
            (position, size) = (_window.AppWindow.Position, _window.AppWindow.Size);
            if (position.X != stage.X || position.Y != stage.Y || size.Width != stage.Width || size.Height != stage.Height)
            {
                _window.AppWindow.MoveAndResize(target);
            }
        }

        var old = _cardRect;
        _cardRect = new Windows.Foundation.Rect(
            SideRoomDip + (MaxCardWidth - width) / 2, _top ? TravelDip : StageHeight - TravelDip - height, width, height);
        _content.Margin = new Thickness(_cardRect.X, _cardRect.Y, 0, 0);
        _content.Width = width;
        _content.Height = height;
        if (snap && !moved && _cardRect.Equals(old))
        {
            // 大小没变：正放着的出场、展开、合回接着走，点击范围也不用重设
            return;
        }

        // 收着是两头半圆（高的一半；停在活动胶囊上鼓开时高了 5，照样两头半圆）
        var radius = _capsule ? (expanded ? IslandCardRadius : height / 2) : CardRadius;
        // 形体的弹簧（mac 12-09 拆开）：大面 bloom、一行 grow；关了动画效果、没露着、换了屏直接到位
        SpringSpec? wanted = curve is { } named
            ? MotionCurves.Effective(named, Motion.Reduced)
            : Motion.Reduced ? null : expanded ? IslandBloom : IslandGrow;
        // snap 时别的动画还没走完就沿弹簧接过去：直接到位会跳一下，点击范围也收早了（底部样式还在升上来，会被裁掉一截）
        var spring = _onScreen && !moved && old.Width > 0 && (!snap || _settle.IsRunning) ? wanted : null;
        Morph(_cardRect, radius, spring);
        SlideContent(old.X - _cardRect.X, old.Y - _cardRect.Y, spring);
        // 阴影：顶部胶囊开着（提示那一行、卡片）时有，活动收着的那颗胶囊没有（mac 只在岛开着时有，耳朵不算）。
        // 先定阴影再定点击范围：停着时的范围要不要连阴影看它
        SetShadow(!_wings);
        if (spring is { } motion)
        {
            Settle(motion.Duration);
        }
        else if (moved && _onScreen)
        {
            // 露着换了屏：RasterizationScale 要等 XAML 收到新的缩放才变，这会儿按旧缩放算点击范围会裁歪（R324），晚一点再收
            Settle(0.1);
        }
        else
        {
            SetHitArea(whole: false);
        }
    }

    /// <summary>内容从旧的左上角滑到新的（同 Motion.SlideFrom，弹簧是现成的一根，不按曲线名取）；spring 是 null 时直接到位。</summary>
    private void SlideContent(double dx, double dy, SpringSpec? spring)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(_content, true);
        var visual = ElementCompositionPreview.GetElementVisual(_content);
        visual.StopAnimation("Translation");
        if (spring is not { } motion || (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5))
        {
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        visual.Properties.InsertVector3("Translation", new Vector3((float)dx, (float)dy, 0));
        visual.StartAnimation("Translation", Motion.CurveTo(visual.Compositor, Vector3.Zero, motion));
    }

    /// <summary>顶部胶囊的阴影淡进 / 淡出（露着时 0.2 s，没露着直接到位）；底部样式没有阴影。</summary>
    private void SetShadow(bool on)
    {
        if (_shadow is null || _shadowOn == on)
        {
            return;
        }

        _shadowOn = on;
        // 0.45 已经叠在各圈的透明度里，这里整块 0 ↔ 1
        var fade = _shadow.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1f, on ? 1f : 0f);
        fade.Duration = TimeSpan.FromSeconds(_onScreen ? 0.2 : 0.001);
        _shadow.StartAnimation("Opacity", fade);
    }

    /// <summary>
    /// 卡片的底、裁内容的形状和阴影的各圈变到 rect（舞台 DIP）、圆角 radius；spring 是 null 时直接到位，否则沿曲线从现在的样子过去（打断了接着走）。
    /// 阴影第 k 圈每边大 ShadowBlurDip × k / 圈数、往下 ShadowDropDip：同一根曲线从「同样差这么多」的起点走，一路都贴着形体。
    /// </summary>
    private void Morph(Windows.Foundation.Rect rect, double radius, SpringSpec? spring)
    {
        var offset = new Vector2((float)rect.X, (float)rect.Y);
        var size = new Vector2((float)rect.Width, (float)rect.Height);
        var corner = new Vector2((float)radius);
        Shape(_shapeGeometry, 0, 0);
        Shape(_clipGeometry, 0, 0);
        for (var ring = 0; ring < _shadowRings.Length; ring++)
        {
            Shape(_shadowRings[ring], (float)(ShadowBlurDip * (ring + 1) / _shadowRings.Length), (float)ShadowDropDip);
        }

        void Shape(CompositionRoundedRectangleGeometry geometry, float grow, float drop)
        {
            var to = (Offset: offset + new Vector2(-grow, drop - grow), Size: size + new Vector2(2 * grow), Corner: corner + new Vector2(grow));
            if (spring is not { } curve)
            {
                geometry.StopAnimation("Offset");
                geometry.StopAnimation("Size");
                geometry.StopAnimation("CornerRadius");
                geometry.Offset = to.Offset;
                geometry.Size = to.Size;
                geometry.CornerRadius = to.Corner;
                return;
            }

            geometry.StartAnimation("Offset", Motion.CurveTo(geometry.Compositor, to.Offset, curve));
            geometry.StartAnimation("Size", Motion.CurveTo(geometry.Compositor, to.Size, curve));
            geometry.StartAnimation("CornerRadius", Motion.CurveTo(geometry.Compositor, to.Corner, curve));
        }
    }

    /// <summary>提示那一行多高：顶部胶囊 36（mac chin），底部样式 46。</summary>
    private double Row => _top ? IslandRowHeight : RowHeight;

    /// <summary>详情的字色：顶部胶囊 white 0.55（mac），底部样式次要色。</summary>
    private Brush DetailBrush => _top ? new SolidColorBrush(IslandDetail) : Theme.SecondaryText();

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
        if (_top)
        {
            // 标题、详情、露着的按钮整行不超过 460，放不下先压详情、再截标题（mac Island.rowRoom）。标题在横排的 StackPanel 里，
            // 外面的 Grid 截不到它，展开的卡片也要给它一个最宽。详情放不下从中间截（mac inlineDetail .middle）
            var (title, detail) = RowRoom(expanded && !pinned);
            _title.MaxWidth = title ?? double.PositiveInfinity;
            _detail.MaxWidth = detail;
            _detail.Text = FitMiddle(_detailLine, detail, Theme.FontSize("Kitty.FontSize.Body"), semibold: false);
        }
        else
        {
            // 收着时字给按钮让地方：以前详情长了，右边的按钮被裁掉一半。
            var narrow = (!expanded || pinned) && _actions.Count > 0;
            _title.MaxWidth = narrow ? 230 : 400;
            _detail.MaxWidth = narrow ? 230 : 400;
        }

        // 收着时只露第一个（最主要的）；展开后露其余的和最右边强调色的那个（H11，顺序是 BuildButtons 排好的）。挂着的一直是展开的那一排。
        for (var index = 0; index < _buttons.Children.Count; index++)
        {
            var shown = expanded || pinned ? index > 0 : index == 0;
            _buttons.Children[index].Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// 顶部胶囊第一行的标题、详情最宽多少（NoticeRules.RowRoom）：量这一条的字和露着的按钮——收着时第一个，按钮全露着的那条、展开的卡片是全部；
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
        return NoticeRules.RowRoom(TextWidth(_title.Text, body, semibold: true), detail, buttons, _progress);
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
        // 顶部胶囊没有按钮时这一列连左边的空一起收掉（mac 那一行里没有这一块）；底部样式照旧留着
        _buttons.Visibility = _top && _actions.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (_actions.Count == 0)
        {
            return;
        }

        // 第 0 个是收着时露的、最后一个是展开时强调色的那个：都是第一个（以前「不再接收」收着时不露，没有「打开」时塞一个空的占位、
        // 胶囊平白宽出 10——它挪到了卡片最下面的来源那一行，PLAN-v45 复查 B3）
        var main = _actions[0];
        _buttons.Children.Add(MakeButton(main, primary: false));
        for (var index = 1; index < _actions.Count; index++)
        {
            _buttons.Children.Add(MakeButton(_actions[index], primary: false));
        }

        _buttons.Children.Add(MakeButton(main, primary: true));
    }

    /// <summary>系统按钮：主按钮是 AccentButtonStyle（强调色填满），其余是默认按钮。</summary>
    private Button MakeButton(NoticeAction action, bool primary)
    {
        var button = new Button
        {
            Content = action.Title,
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Padding = new Thickness(10, 3, 10, 4),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (_top)
        {
            IslandButton(button, primary);
        }
        else if (primary && Theme.Style("AccentButtonStyle") is { } accent)
        {
            button.Style = accent;
        }

        AutomationProperties.SetName(button, action.Title);
        button.Click += (_, _) => Run(action);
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
    private static void IslandPress(Button button)
    {
        void Press(bool down)
        {
            Motion.Zoom(button, down ? 0.96f : 1f, MotionCurve.Instant);
            button.Opacity = down ? 0.8 : 1;
        }

        void Release(object sender, PointerRoutedEventArgs args) => Press(false);
        button.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Press(true)), true);
        button.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(Release), true);
        button.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(Release), true);
    }

    /// <summary>
    /// 点胶囊展开（mac Press：点到岛本身时整座缩到 0.96 再弹回，顶边不动）：0.08 s 缩下去、0.26 s 弹回来。关了动画效果不缩。
    /// </summary>
    private void PressStage()
    {
        if (Motion.Reduced)
        {
            return;
        }

        var visual = ElementCompositionPreview.GetElementVisual(_stage);
        var compositor = visual.Compositor;
        var top = CardTop();
        visual.CenterPoint = new Vector3(top.X, top.Y, 0);
        var press = compositor.CreateVector3KeyFrameAnimation();
        press.InsertKeyFrame(0.08f / 0.34f, new Vector3(0.96f, 0.96f, 1f),
            compositor.CreateCubicBezierEasingFunction(new Vector2(0.33f, 0f), new Vector2(0.67f, 1f)));
        press.InsertKeyFrame(1f, Vector3.One, compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.9f), new Vector2(0.3f, 1f)));
        press.Duration = TimeSpan.FromSeconds(0.34);
        visual.StartAnimation("Scale", press);
    }

    private Button MakeCloseButton()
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
        if (_top)
        {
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
        }

        AutomationProperties.SetName(button, T("关闭提示"));
        button.Click += (_, _) => Dismiss();
        return button;
    }

    /// <summary>
    /// 点 ×、两指往上推（mac close / swipeAway）：收起这一条；挂着的提醒算「知道了」（dismiss 自己会 Unpin）；活动的卡片合回胶囊（Hide 里换回）。
    /// </summary>
    private void Dismiss()
    {
        if (_showingPin && _pin is { } pin)
        {
            Run(new NoticeAction(T("知道了"), pin.Dismiss));
            return;
        }

        Hide();
    }

    /// <summary>
    /// 一下触控板滚轮（往上为正）：往上攒够一格算推了一下（true，攒的清掉）；往下、隔得太久从头攒。
    /// </summary>
    private bool SwipedUp(int delta)
    {
        var now = Environment.TickCount64;
        if (delta <= 0 || now - _swipeAt > SwipeGapMs)
        {
            _swipeSum = 0;
        }

        _swipeAt = now;
        if (delta <= 0)
        {
            return false;
        }

        _swipeSum += delta;
        if (_swipeSum < SwipeThreshold)
        {
            return false;
        }

        _swipeSum = 0;
        return true;
    }

    /// <summary>点了按钮：执行，然后收起（按钮自己又弹了新提示的话不收，比如「撤销」之后的「已撤销」）。</summary>
    private void Run(NoticeAction action)
    {
        // 先当成不在悬停：按钮自己弹的新提示要马上换上，不能排队（H13 的队只给别处来的）。
        _hovered = false;
        _pending = null;
        var generation = _generation;
        try
        {
            action.Run();
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.action-failed {ex.GetType().Name}");
        }

        if (generation == _generation)
        {
            Hide();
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

        if (IsInsideButton(args.OriginalSource as DependencyObject) ||
            Environment.TickCount64 - _contentChangedAt < ClickGraceMs)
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

    /// <summary>悬停（H10）：停住计时，往上长成卡片，按钮全露出来、加 ×。</summary>
    private void HoverStart()
    {
        // 活动的卡片本来就展开着：只停住计时（PLAN-v34）
        if (CardHoverStart())
        {
            return;
        }

        _hovered = true;
        _hideTimer.Stop();
        _remainingMs = Math.Max(0, _hideDeadline - Environment.TickCount64);
        _contentChangedAt = Environment.TickCount64;
        // 卡片往上长成展开的样子（island），标题那一行跟着卡片的上沿走
        Place(expanded: true);
        // 往上长的卡片可能伸到录音 / 录屏控制条底下（控制条离底 70，提示离底 12）：提到最前面，悬停着的这张整张看得见
        PInvoke.SetWindowPos(_hwnd, (HWND)new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        // 展开才露出来的：完整详情、来源那一行、其余按钮、×，跟着淡入。
        Motion.Appear(_detailFull);
        if (_origin is not null)
        {
            Motion.Appear(_originRow);
        }

        if (_buttonsOut)
        {
            // 挂着的那张、问「允许 / 不允许」那条按钮本来就全露着、没有 ×：只长出完整说明
            return;
        }

        Motion.Appear(_close);
        for (var index = 1; index < _buttons.Children.Count; index++)
        {
            if (_buttons.Children[index] is FrameworkElement button)
            {
                Motion.Appear(button);
            }
        }
    }

    private void HoverEnd()
    {
        // 文件暂存正接着文件、菜单开着、正往外拖：不按指针算离开（PLAN-v57 R321）
        if (_shelfHeld)
        {
            return;
        }

        _hovered = false;
        // 鼠标在上面时排着的那条：现在原样换上（「全屏时藏起来」没换上的，手上这条照常合上、接着走时间）
        if (_pending is { } pending)
        {
            _pending = null;
            if (pending())
            {
                return;
            }
        }

        // 活动的卡片：照旧展开着，到点合回胶囊（PLAN-v34）
        if (CardHoverEnd())
        {
            return;
        }

        _contentChangedAt = Environment.TickCount64;
        Place(expanded: false, curve: MotionCurve.Retract);
        // 进行中的合回一行、继续挂着；别的接着走剩下的时间，至少 1.5 s。
        if (!_showingPin)
        {
            StartHideTimer(_progress ? 60_000 : Math.Max(1500, _remainingMs));
        }
    }

    /// <summary>
    /// 语气图标：信息 / 进行中用强调色，警告橙、错误红（Windows 的 InfoBar 也是这几种颜色）。顶部胶囊照 mac 画成语气色的圆底 + 符号：
    /// 警告、出错的符号是白的，信息的底是强调色、符号用强调色上的那个颜色（亮的强调色上是深色，mac IslandLeading）。
    /// </summary>
    private void ApplyTone(NoticeTone tone)
    {
        var (glyph, color) = (ToneGlyph(tone), ToneColor(tone));
        if (!_top)
        {
            SetLeading(glyph, color, color, 16);
            return;
        }

        // mac：警告 exclamationmark.triangle.fill、出错 exclamationmark.circle.fill、信息 info.circle.fill——这里都是圆底，警告和出错同一个「!」、靠颜色分
        var (symbol, size) = tone == NoticeTone.Normal
            ? PlateSymbol("InfoBarInformationalIconGlyph", glyph)
            : PlateSymbol("InfoBarWarningIconGlyph", glyph);
        SetLeading(symbol, color, tone == NoticeTone.Normal ? Theme.OnAccentColor : Microsoft.UI.Colors.White, size);
    }

    private static string ToneGlyph(NoticeTone tone) => tone switch
    {
        NoticeTone.Warning => Glyphs.Warning,
        NoticeTone.Error => Glyphs.Error,
        _ => Glyphs.Info,
    };

    private static Windows.UI.Color ToneColor(NoticeTone tone) => tone switch
    {
        NoticeTone.Warning => Theme.Argb(255, 255, 159, 10),
        NoticeTone.Error => Theme.Argb(255, 232, 17, 35),
        _ => Theme.AccentColor,
    };

    /// <summary>
    /// 外来提示的前导（mac IslandLeading .source）：发送方程序的图标（取到之前是一个通用程序字形；命令行是 white 0.16 圆角块上的
    /// 命令提示符），警告 / 出错在右下角挂语气色的小圆「!」（形状 + 颜色，信息不挂；Windows 没有「成功」这一种语气）。
    /// </summary>
    private void SetSourceLeading(NoticeSource source, NoticeTone tone)
    {
        _plate.Visibility = Visibility.Collapsed;
        _sourceBox.Visibility = Visibility.Visible;
        // 上一条是带小图的（SetThumbnailLeading 改过这一格的大小和描边）：换回 22 的方格
        _sourceBox.Width = 22;
        _sourceImage.Width = 22;
        _sourceImage.Height = 22;
        _sourceImage.BorderThickness = new Thickness(0);
        var ink = _top ? new SolidColorBrush(Windows.UI.Color.FromArgb(230, 255, 255, 255)) : Theme.SecondaryText();
        if (source.Path is { } path)
        {
            _sourceImage.CornerRadius = new CornerRadius(0);
            if (SourceIcons.TryGetValue(path, out var icon))
            {
                _sourceImage.Child = null;
                _sourceImage.Background = new ImageBrush { ImageSource = icon, Stretch = Stretch.Uniform };
            }
            else
            {
                _sourceImage.Background = null;
                _sourceImage.Child = new FontIcon { Glyph = Glyphs.App, FontSize = 16, Foreground = ink };
                _ = LoadSourceIconAsync(path, _generation);
            }
        }
        else
        {
            // 命令行（mac apple.terminal.fill 画在 white 0.16 的圆角块上）
            _sourceImage.CornerRadius = new CornerRadius(5);
            _sourceImage.Background = new SolidColorBrush(_top ? Windows.UI.Color.FromArgb(41, 255, 255, 255) : Windows.UI.Color.FromArgb(41, 128, 128, 128));
            _sourceImage.Child = new FontIcon
            {
                Glyph = Glyphs.CommandPrompt,
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = ink,
            };
        }

        _badge.Visibility = tone == NoticeTone.Normal ? Visibility.Collapsed : Visibility.Visible;
        if (tone != NoticeTone.Normal)
        {
            // 小圆的底是语气色、一圈卡片的底色把它和图标隔开（mac 黑圈）；上面白「!」，取得到 InfoBar 那组圆底符号就用它（和圆一样大）
            var (symbol, size) = PlateSymbol("InfoBarWarningIconGlyph", ToneGlyph(tone));
            _badge.Background = new SolidColorBrush(ToneColor(tone));
            _badge.BorderBrush = new SolidColorBrush(_top ? Microsoft.UI.Colors.Black
                : Theme.EffectiveTheme == ElementTheme.Dark ? Theme.Argb(255, 44, 44, 44) : Theme.Argb(255, 249, 249, 249));
            _badgeIcon.Glyph = symbol;
            _badgeIcon.FontSize = size == PlateSize ? BadgeSize - 3 : 7;
        }
    }

    /// <summary>
    /// 结果带封面的前导（修剪、转 GIF，PLAN-v43；mac IslandLeading .thumbnail：26 × 18、圆角 4、填满裁掉、一圈发丝线）：用外来提示来源图标的
    /// 那一格（并 PLAN-v38 时合成一套：前导只有一个图片位，外来的放来源图标 + 角标，结果放缩略图），不挂语气角标。读屏不念（那一格本来就藏着）。
    /// </summary>
    private void SetThumbnailLeading(ImageSource image)
    {
        _plate.Visibility = Visibility.Collapsed;
        _sourceBox.Visibility = Visibility.Visible;
        _sourceBox.Width = 26;
        _sourceImage.Width = 26;
        _sourceImage.Height = 18;
        _sourceImage.CornerRadius = new CornerRadius(4);
        _sourceImage.BorderThickness = new Thickness(0.5);
        _sourceImage.BorderBrush = _top ? new SolidColorBrush(Windows.UI.Color.FromArgb(64, 255, 255, 255)) : Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        _sourceImage.Child = null;
        // 长图、竖图只露开头那一截（mac FlyCard.visiblePart）
        _sourceImage.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top };
        _badge.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// 卡片最下面来源那一行（外来的提示）：「来自「X」」/「来自命令行」放不下从中间截（mac .middle），字色按样式给；不是外来的收起来。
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
        _originRule.Background = _top ? new SolidColorBrush(Windows.UI.Color.FromArgb(36, 255, 255, 255)) : Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        _originLabel.Foreground = _top ? new SolidColorBrush(Windows.UI.Color.FromArgb(115, 255, 255, 255)) : Theme.TertiaryText();
        var ink = _top ? new SolidColorBrush(Windows.UI.Color.FromArgb(191, 255, 255, 255)) : Theme.SecondaryText();
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            _originMute.Resources["ButtonForeground" + state] = ink;
        }

        _originMute.Foreground = ink;
    }

    /// <summary>
    /// 圆底上的语气符号：WinUI 的 InfoBar 那一组（StatusCircle…，本来就是画在实心圆上、和圆一样的字号）；取不到退回普通符号、小一号。
    /// </summary>
    private static (string Glyph, double Size) PlateSymbol(string key, string fallback)
        => Application.Current?.Resources.TryGetValue(key, out var value) == true && value is string glyph && glyph.Length > 0
            ? (glyph, PlateSize)
            : (fallback, PlateGlyphSize);

    /// <summary>
    /// 前导：顶部胶囊是 plate 色的圆底、上面 ink 色的符号（字号 size）；底部样式没有圆底，符号是 plate 色、16 号。
    /// </summary>
    private void SetLeading(string glyph, Windows.UI.Color plate, Windows.UI.Color ink, double size)
    {
        // 换回语气圆底（上一条是外来的、前导是来源图标的话收掉）
        _plate.Visibility = Visibility.Visible;
        _sourceBox.Visibility = Visibility.Collapsed;
        _icon.Glyph = glyph;
        if (_top)
        {
            _plate.Background = new SolidColorBrush(plate);
            _icon.Foreground = new SolidColorBrush(ink);
            _icon.FontSize = size;
        }
        else
        {
            _icon.Foreground = new SolidColorBrush(plate);
            _icon.FontSize = 16;
        }
    }

    /// <summary>
    /// 露面：先隐身（DWM cloak）再 ShowWindow，XAML 画上第一帧、再过 4 次合成且 ≥ 50 ms 才显形，内容跟一个淡入（同截图遮罩的 SetCloaked）。
    /// 直接露出来时 XAML 还没画上，先是一块空白：复制截图那一下 UI 线程还要关遮罩、建角落卡，忙 120–170 ms，
    /// 0.1.2 逐帧录到深色时黑一块、浅色时白一块。排到低优先级再露也不行：遮罩关掉后 UI 线程空了一拍，露出来以后才去建角落卡，
    /// 两种外观都成了白一块。隐身着 UI 线程忙的时候 Rendering 不来，就一直藏着。
    /// 显形之后整张卡片（底和字一起）淡入、从任务栏那边升上来 TravelDip（顶部样式从上沿落下来）；以前是底先蹦出来、字再淡入。
    /// </summary>
    private void Reveal()
    {
        // 上一条的收起动画还没走完：别再藏窗口了
        _exitTimer.Stop();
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
        if (_top)
        {
            // 上一次收起缩到了 0.6：先放回原大（关了动画效果时下面只淡入，不再缩放）
            var visual = ElementCompositionPreview.GetElementVisual(_stage);
            visual.StopAnimation("Scale");
            visual.Scale = Vector3.One;
        }

        if (_top && !Motion.Reduced)
        {
            // 顶部胶囊照 mac 没刘海的屏（IslandView Presence + curve）：从 0.6 放大、淡入，顶边正中不动；放大走 grow 弹簧
            // （0.42 / 0.12，一行长开那根，带一点点过冲），淡入用前一半
            var visual = ElementCompositionPreview.GetElementVisual(_stage);
            var top = CardTop();
            ElementCompositionPreview.SetIsTranslationEnabled(_stage, true);
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            visual.CenterPoint = new Vector3(top.X, top.Y, 0);
            visual.Scale = new Vector3(0.6f, 0.6f, 1f);
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, Vector3.One, IslandGrow));
            Motion.FadeIn(_stage, IslandGrow.Duration / 2);
            Settle(IslandGrow.Duration);
            // 出错的抖和放大一起（mac 同一拍：放大不动位移，抖接过去不打架）
            if (_shakeOnReveal)
            {
                _shakeOnReveal = false;
                ShakeStage();
            }

            return;
        }

        var glide = MotionCurves.Of(MotionCurve.Glide)?.Duration ?? MotionCurves.FadeInSeconds;
        Motion.Entrance(_stage, MotionCurve.Glide, rise: (float)(_top ? -TravelDip : TravelDip));
        Settle(glide);
        if (_shakeOnReveal)
        {
            // 底部样式升上来用的就是 Translation：落定了再抖
            _shakeOnReveal = false;
            if (_shakeLater is null)
            {
                _shakeLater = _window.DispatcherQueue.CreateTimer();
                _shakeLater.IsRepeating = false;
                _shakeLater.Tick += (_, _) =>
                {
                    if (_onScreen)
                    {
                        ShakeStage();
                    }
                };
            }

            _shakeLater.Interval = TimeSpan.FromSeconds(glide);
            _shakeLater.Start();
        }
    }

    /// <summary>整座左右抖一下（mac Shake：−7 / 6 / −4 / 2 / 0，0.4 s；出错的那条、催促）：露着就当场抖，还隐身着等出场了再抖。关了动画效果不抖。</summary>
    private void ShakeStage()
    {
        if (_onScreen && !_cloaked)
        {
            Motion.Shake(_stage);
            Settle(0.4);
        }
        else
        {
            _shakeOnReveal = true;
        }
    }

    /// <summary>卡片顶边的正中（舞台坐标）：顶部胶囊出现、收起时缩放的支点。</summary>
    private Vector2 CardTop() => new((float)(_cardRect.X + _cardRect.Width / 2), (float)_cardRect.Y);

    private void SetCloaked(bool cloaked)
    {
        _cloaked = cloaked;
        var value = cloaked ? 1 : 0;
        DwmSetWindowAttribute((IntPtr)_hwnd.Value, 13 /* DWMWA_CLOAK */, ref value, sizeof(int));
    }

    /// <summary>挂着的那条露着、指针换了屏（或那块屏拔掉了）：挪到指针那块屏上重新摆（E3）。鼠标在提示上时不挪。</summary>
    private void FollowPointer()
    {
        if (!_visible || !_showingPin || _hovered)
        {
            return;
        }

        // 那块屏拔掉了：系统不一定把这扇工具窗挪回来，中心点不在任何一块屏上就算丢了
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var lost = !Displays.IsOnScreen(position.X + size.Width / 2, position.Y + size.Height / 2);
        if (lost || Displays.AtCursor() != Displays.AtWindow(_hwnd))
        {
            Place(expanded: false, atCursor: true);
        }
    }

    /// <summary>
    /// 收起：卡片淡出、往任务栏那边退 TravelDip（ExitSeconds，以前一帧就没了），走完再藏窗口；系统关了动画效果时只淡出。
    /// animated = false 马上藏（延时截图到点、截图冻结前、换样式重建）。状态当场清掉：收起动画中途来了新提示照常出（Reveal 叫停收起）。
    /// </summary>
    private void Hide(bool animated = true)
    {
        _hideTimer.Stop();
        _follow.Stop();
        ForgetShelf();
        // 顶部胶囊上还有活动（PLAN-v34）：不收窗口，原地换回胶囊
        if (FallBackToWings())
        {
            return;
        }

        var exit = animated && _onScreen && !_cloaked;
        _onScreen = false;
        _exitTimer.Stop();
        if (exit && _top && !Motion.Reduced)
        {
            // 顶部胶囊照 mac（Presence + curve）：缩回 0.6、淡掉，顶边正中不动；走 retract 弹簧（0.34 s、不过冲），不是缓入
            var retract = MotionCurves.Of(MotionCurve.Retract)!.Value;
            var visual = ElementCompositionPreview.GetElementVisual(_stage);
            var top = CardTop();
            visual.CenterPoint = new Vector3(top.X, top.Y, 0);
            visual.StartAnimation("Scale", Motion.CurveTo(visual.Compositor, new Vector3(0.6f, 0.6f, 1f), retract));
            Motion.Fade(_stage, 0f, retract.Duration);
            Settle(retract.Duration);
            _exitTimer.Interval = TimeSpan.FromSeconds(retract.Duration);
            _exitTimer.Start();
        }
        else if (exit)
        {
            Motion.Exit(_stage, (float)(_top ? -TravelDip : TravelDip), ExitSeconds);
            Settle(ExitSeconds);
            _exitTimer.Interval = TimeSpan.FromSeconds(ExitSeconds);
            _exitTimer.Start();
        }
        else
        {
            HideWindow();
        }

        _visible = false;
        _progress = false;
        _hovered = false;
        _pending = null;
        _shakeOnReveal = false;
        _shakeLater?.Stop();
        _actions = Array.Empty<NoticeAction>();
        _buttons.Children.Clear();
        _buttonsOut = false;
        _source = null;
        _origin = null;
        _mute = null;
        // 别处来的提示收起了、还有挂着的：再露出来（挂着的那条自己被收起是 Unpin / 按钮处理过了，_pin 已经是 null）。
        var reshow = _pin is not null && !_showingPin;
        _showingPin = false;
        if (reshow)
        {
            _window.DispatcherQueue.TryEnqueue(ShowPin);
        }
    }

    /// <summary>真藏窗口；还隐身着等第一帧就收了：不再等帧，下次露面重新隐身。</summary>
    private void HideWindow()
    {
        _exitTimer.Stop();
        // 走完退场才停呼吸：一开始就停，前导会先亮一下再淡掉
        Breathe(false);
        _window.AppWindow.Hide();
        CompositionTarget.Rendering -= OnRenderingWhileCloaked;
        _cloakFallback?.Stop();
        _fullScreenHidden = false;
        if (_cloaked)
        {
            SetCloaked(false);
        }
    }

    /// <summary>
    /// 挂一条（提醒的轻提醒）：一直挂着，直到点了按钮或 ×（dismiss）。再挂一条换掉前一条。只在 UI 线程调。
    /// </summary>
    public static void Pin(string title, string detail, Action dismiss, params NoticeAction[] actions)
    {
        ApplyPosition();
        _current ??= new NoticeHost();
        _current._pin = (title, detail, actions, dismiss);
        _current.ShowPin();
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

        // 没露着：再出一次（会晃闹钟）；露着的是别处来的提示时 ShowPin 不换上来，等它收起（不晃别人那条）
        host.ShowPin();
    }

    private void ShowPin()
    {
        if (_pin is { } pin && !(_visible && !_showingPin))
        {
            ShowCore(pin.Title, pin.Detail, NoticeTone.Normal, null, pin.Actions);
        }
    }

    private void Announce(string title, string detail)
    {
        try
        {
            var text = string.IsNullOrWhiteSpace(detail) ? title : T("{0}，{1}", title, detail);
            if (_actions.Count > 0)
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

    /// <summary>RECT 的排法（LibraryImport 的源生成器认不出 CsWin32 生成的 RECT，同 RecordingFrame）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FrameRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
    private static partial int DwmGetWindowBounds(IntPtr hWnd, int attribute, out FrameRect value, int size);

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
    /// <summary>后台取发送方 exe 的图标（同设置 › 外部推送那一页的 LoadAppIconAsync），取到了记下来；这一条还露着就换上。</summary>
    private async Task LoadSourceIconAsync(string path, int generation)
    {
        try
        {
            var scale = _root.XamlRoot?.RasterizationScale ?? Displays.AtWindow(_hwnd).Scale;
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
            if (generation == _generation && _source?.Path == path)
            {
                _sourceImage.Child = null;
                _sourceImage.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.Uniform };
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"notice.source-icon-failed {ex.GetType().Name}");
        }
    }
}
