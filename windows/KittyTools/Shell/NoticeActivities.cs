// 顶部胶囊的活动（PLAN-v34 D3，2026-12-06 用户「全部按推荐」）：mac 刘海岛挂在刘海两边的「活动」在 Windows 顶部胶囊上的样子。
// 规格：mac Shell/IslandActivity.swift、Island+Activity.swift、IslandMedia.swift（e4e7ecaa 活动、40895f7e 录制计时和提醒倒数、700f046f 正在播放的耳朵和卡片、
// c6af22d6 耳朵上播放暂停、efda705d 停上去不展开点了才展开）。读数、先后的规则在 Core CapsuleActivities，期望值照 mac 的单测。
// - 三样各一个开关（设置 › 通用「顶部胶囊」）：录屏 / 录音的计时（这里听 RecordingHost /
//   AudioHost 的变化）、一小时以内的一次性提醒倒数（Reminders/ReminderCenter.Countdown.cs）、正在播放（Shell/NowPlayingHost.cs，系统媒体会话）。
//   第四样是文件暂存（PLAN-v57，Shell/NoticeShelf.cs）：架子上有东西时排在最后面挂着。
// - 收着：同一扇提示窗口变成一颗矮胶囊（32 高）——左边图标 / 封面，中间空一截（收着的胶囊），右边计时 / 倒数 / 跳动条（mac 刘海两边的「耳朵」）。
//   几样同时有时只露最要紧的（录制 > 提醒 > 正在播放，同一类后开始的先）。
// - 让位：有提示要出时同一扇窗口原地换成提示（ShowCore 里 LeaveActivityView），提示收起时换回胶囊（Hide 里 FallBackToWings），同 mac 提示从刘海长出来盖住耳朵。
//   挂着的提醒（Pin）在胶囊前面。
// - 点一下（或滚轮往下）展开成它的卡片：录制「停止」「暂停 / 继续」，提醒「提前结束」「推后 5 分钟」，正在播放是封面、歌名、能拖的进度条、上一首 / 播放暂停 / 下一首。
//   停在上面默认不展开（mac efda705d）；设置开了「停在胶囊上自动展开」（mac islandHoverExpands，PLAN-v45 复查 C §7.5）停够那么久展开。
//   正在播放停上去时右边的跳动条换成播放 / 暂停，点它直接切换（停在它上面不自动展开）。卡片开着时滚轮、或卡片上的「下一个」换到下一个活动
//   （mac 两指下滑；Windows 没有「那一张」，轮完回到第一个）；触控板两指往上滑合回胶囊（mac 两指上滑）。离开以后照提示停多久合回胶囊
//   （至少 1.5 秒）。点按钮先合回胶囊再执行（同 mac）。
// - 右边的读数等宽、变的那几位滚（TickerText，PLAN-v45 复查）；点胶囊时整座缩一下再弹回（mac Press）。
// - 胶囊和卡片进不进截图、录屏同提示（ExcludedFromCapture，PLAN-v50，mac 57c22b2d）：平时拍得到，「截图、录屏时藏起来」开着、长截图时不拍。
// - 读数每秒推一次（只在胶囊或卡片露着时转）；「全屏时藏起来」开着、前台全屏时胶囊先藏起（DWM cloak），出了全屏再露。
// - 收着时放在主显示器上（「所有显示器」时每块屏一座，见 NoticeEcho.cs）；那块屏拔掉了挪到指针那块屏。
// - PLAN-v67：两边同时露两件（第二件在左边外面另占一格、或者占着空的右边）；播放卡片、换歌垂的那一行、歌词在 NoticeMedia.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace KittyTools;

internal enum MediaCommand
{
    Toggle,
    Previous,
    Next,
    Shuffle,
    Repeat,
}

/// <summary>正在播放带的东西（NowPlayingHost 给）：快照、封面、跳动条和进度条的颜色（null = 强调色）、发命令、跳到第几秒。</summary>
/// <remarks>AppIcon：没有封面时画放歌那个程序的图标；Track：第几首（换了歌才变，歌词逐句写进歌名时不变）；Lyrics：这一首带时间的歌词，没开、没查到是空的；
/// Open：切到放歌的那个程序，认不出是哪个时 null。</remarks>
internal sealed record CapsuleMedia(MediaSnapshot Snapshot, ImageSource? Cover, Color? Tint, Action<MediaCommand> Send, Action<double> Seek)
{
    public ImageSource? AppIcon { get; init; }

    public int Track { get; init; }

    public IReadOnlyList<LyricLine> Lyrics { get; init; } = Array.Empty<LyricLine>();

    public Action? Open { get; init; }
}

/// <summary>
/// 一个活动（mac Island.Activity 里 Windows 用得到的）：同一个 Id 再 SetActivity 一次 = 原地换，开始的时刻不变。
/// Glyph 是 Glyphs 里的字形；Tint 是左边图标、最后一分钟读数的颜色（null = 强调色）；Actions 第一个最主要。
/// </summary>
internal sealed record CapsuleActivity(string Id, CapsuleActivityKind Kind, string Title, string Glyph)
{
    public string Detail { get; init; } = string.Empty;

    public Color? Tint { get; init; }

    public CapsuleReading Reading { get; init; }

    public NoticeAction[] Actions { get; init; } = Array.Empty<NoticeAction>();

    public DateTime Started { get; init; } = DateTime.UtcNow;

    public CapsuleMedia? Media { get; init; }

    /// <summary>
    /// 胶囊左边画这个表情、不画 Glyph（提醒自己的图标，状态屏表情的 id，mac Island.Activity.emoji，拍板 C5）；卡片前导照旧用 Glyph。
    /// 空 = 画 Glyph。
    /// </summary>
    public string? Emoji { get; init; }

    /// <summary>上不上胶囊：正在播放暂停 30 秒后 false，卡片照样轮得到。</summary>
    public bool OnWings { get; init; } = true;

    /// <summary>进行中的（Progress、External）做到几成：左边画一圈进度、卡片上一条细条；NaN = 报不出来，左边画符号。</summary>
    public double Fraction { get; init; } = double.NaN;

    /// <summary>别的程序挂上来的（External）：谁发的——左边和卡片前面画它的图标（命令行没有图标），卡片最下面一行「来自「X」」。</summary>
    public NoticeSource? Source { get; init; }

    /// <summary>点了「不再接收」做什么（External）。</summary>
    public Action? Mute { get; init; }

    public CapsuleSlot Slot => new(Id, Kind, Started, OnWings);
}

internal sealed unsafe partial class NoticeHost
{
    /// <summary>收着的胶囊多高（DIP；mac 刘海高，提示那一行是 46）。</summary>
    private const double WingsHeight = 32;

    private const double MediaCardWidth = 360;

    /// <summary>带歌词时最高：12 + 52 + 12 + 36 + 12 + 进度 18 + 12 + 36 + 14（mac 跟着内容走）。</summary>
    private const double MediaCardHeight = 210;

    /// <summary>卡片上滚轮换下一个：两次之间至少隔这么久（一下滚好几格不一口气跳过好几个；mac turnGuard 0.8 s，滚轮一格一格来，短一点）。</summary>
    private const long TurnGuardMs = 800;

    private const string ScreenRecordId = "screen-record";
    private const string AudioRecordId = "audio-record";

    // mac backward.fill / forward.fill / music.note / alarm.fill
    private const string PreviousGlyph = "\uE892";
    private const string NextGlyph = "\uE893";
    internal const string MusicGlyph = Glyphs.Music;
    internal const string AlarmGlyph = Glyphs.AlarmFilled;

    /// <summary>录制的红（mac 深色里的 systemRed：黑底上比提示出错的红亮）。</summary>
    private static readonly Color RecordRed = Color.FromArgb(255, 255, 69, 58);

    private static readonly List<CapsuleActivity> Activities = new();

    // 下面这些在 BuildActivityViews 里建（构造函数调），之后不换
    private Thickness _noticePadding;
    private Grid _wingsPanel = null!;
    private NoticeMark _wingLeft = null!;
    private NoticeSpot _wingRight = null!;

    /// <summary>同时露的第二件（mac second）：只有记号，点它、停在它上面打开的是它自己的卡片。在左边外面另占一格，或者占着空的右边。</summary>
    private Button _wingSecond = null!;
    private NoticeMark _secondMark = null!;
    private string? _secondId;
    private SecondPlace _secondPlace;

    /// <summary>
    /// 右边的读数（mac 耳朵上的倒数 / 计时：数字等宽、变的那几位滚，reminders.md「耳朵上的倒数」）：TickerText，数在变大的往上滚、倒数往下滚。
    /// 字色换了（最后 1 分钟换成活动的颜色）整个换一个新的（TickerText 的字色建的时候定、已经画好的位图不跟着变）。
    /// </summary>
    private TickerText _wingTicker = null!;
    private Viewbox _wingReading = null!;
    private Color _wingTickerColor;
    private string? _wingTickerId;

    private MediaCover _wingCover => _wingLeft.Cover;

    private MediaCover _secondCover => _secondMark.Cover;

    /// <summary>第二件在左边外面占着一格时那一格多宽，不占是 0（底下垂着一行时那一格先收起，mac 同）。</summary>
    private double SlotWidth => _secondPlace == SecondPlace.Slot && !_glance ? IslandRules.SlotWidth : 0;

    /// <summary>停在胶囊上多久自动展开（设置开着时，mac islandHoverExpands）；指针在正在播放右边那一截（播放 / 暂停钮）上不展开。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _hoverExpand;
    private NoticeBars _wingBars = null!;
    private FontIcon _wingPlay = null!;

    /// <summary>右边现在画的是播放 / 暂停钮（true）还是跳动条（false）；null = 不是正在播放，下次直接摆好、不过渡。</summary>
    private bool? _playShown;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer _tick = null!;

    /// <summary>现在是收着的胶囊（不是提示、不是卡片）；露的是哪个活动。</summary>
    private bool _wings;
    private string? _wingsId;

    /// <summary>卡片开着时是哪个活动的（_visible 也是 true）。</summary>
    private string? _cardId;

    /// <summary>指针停在胶囊上（正在播放的右边换成播放 / 暂停）。</summary>
    private bool _peeking;

    /// <summary>前台全屏、「全屏时藏起来」开着：胶囊（或进行中的提示）隐身着。</summary>
    private bool _fullScreenHidden;

    private long _turnedAt;

    /// <summary>
    /// 开始听录屏、录音、设置的变化，按设置起正在播放（启动时调一次，ShellRuntime）。提醒倒数由 ReminderCenter 自己挂。
    /// </summary>
    public static void StartActivities()
    {
        RecordingHost.Changed += OnRecordingChanged;
        AudioHost.Changed += OnRecordingChanged;
        SettingsService.Changed += OnActivitySettingsChanged;
        ShelfStore.Checked += OnShelfChecked;
        // 前台一换就看是不是全屏了，不等下一秒那一跳
        HotKeyBlocker.ForegroundChanged += _ =>
        {
            foreach (var host in Everywhere.Where(host => host is { _wings: true, _onScreen: true }))
            {
                host.FollowFullScreen();
            }
        };
        ScreenWake.Listen();
        NowPlayingHost.Apply();
        OnRecordingChanged();
        // 文件暂存（PLAN-v57 R321）：上次放着的读回来、有就挂上；开始认有没有人拖着文件过来
        ShelfStore.Load();
        ShelfCatcher.Apply();
        RefreshActivities();
    }

    /// <summary>开始 / 更新一个活动（同一个 Id 再来一次 = 原地换，开始的时刻不变）。只在 UI 线程调。</summary>
    public static void SetActivity(CapsuleActivity activity)
    {
        Upsert(activity);
        RefreshActivities();
    }

    /// <summary>只换数据，不刷新。</summary>
    private static void Upsert(CapsuleActivity activity)
    {
        var index = Activities.FindIndex(item => item.Id == activity.Id);
        if (index >= 0)
        {
            Activities[index] = activity with { Started = Activities[index].Started };
        }
        else
        {
            Activities.Add(activity);
        }
    }

    /// <summary>活动结束：它的卡片开着就收起；没有活动了胶囊收掉。</summary>
    public static void EndActivity(string id)
    {
        if (Activities.RemoveAll(item => item.Id == id) > 0)
        {
            RefreshActivities();
        }
    }

    /// <summary>--ui-snapshots 用：不用鼠标，直接展开这个活动的卡片。</summary>
    internal static void ExpandActivityForProbe(string id)
    {
        if (_current is { } host && FindVisible(id) is { } activity)
        {
            host.ExpandActivity(activity);
        }
    }

    /// <summary>逐帧自检用：形态、一直显示改了，当场跟上。</summary>
    internal static void ActivitySettingsChangedForProbe()
    {
        OnShapeSettingsChanged();
        RefreshActivities();
    }

    /// <summary>--notice-screen-test 用：不用鼠标，摆出指针停在胶囊上 / 离开的样子（鼓开一圈 / 缩回）。</summary>
    internal static void PeekForProbe(bool peeking) => _current?.SetPeeking(peeking);

    /// <summary>--notice-screen-test 用：指针停到卡片上 / 离开。</summary>
    internal static void HoverCardForProbe(bool inside)
    {
        if (_current is { } host)
        {
            if (inside)
            {
                host.HoverStart();
            }
            else
            {
                host.HoverEnd();
            }
        }
    }

    /// <summary>挂得出来的活动：插件添加着、这一样的开关开着。暂存的文件不挂在两边，在那一张上（mac 同）。</summary>
    private static List<CapsuleActivity> VisibleActivities()
    {
        var settings = SettingsService.Current;
        return !IslandOn ? new List<CapsuleActivity>() : Activities.Where(activity => activity.Kind switch
        {
            CapsuleActivityKind.Record => settings.CapsuleRecording,
            CapsuleActivityKind.Reminder or CapsuleActivityKind.HeldReminder => settings.CapsuleReminder,
            CapsuleActivityKind.Progress or CapsuleActivityKind.External or CapsuleActivityKind.Awake => true,
            _ => settings.CapsuleNowPlaying,
        }).ToList();
    }

    private static CapsuleActivity? FindVisible(string? id)
        => id is null ? null : id == ShelfId ? (IslandOn ? ShelfActivity() : null) : VisibleActivities().FirstOrDefault(activity => activity.Id == id);

    private static CapsuleActivity? TopVisible()
    {
        var visible = VisibleActivities();
        var id = CapsuleActivities.Top(visible.Select(activity => activity.Slot));
        return visible.FirstOrDefault(activity => activity.Id == id);
    }

    /// <summary>同时露的第二件（PLAN-v67，mac second）。</summary>
    private static CapsuleActivity? SecondVisible()
    {
        var visible = VisibleActivities();
        var id = CapsuleActivities.Second(visible.Select(activity => activity.Slot));
        return visible.FirstOrDefault(activity => activity.Id == id);
    }

    /// <summary>这个活动在岛上（插件没添加时 PublicLinks 先不放，添加了补）。</summary>
    internal static bool HasActivity(string id) => Activities.Any(activity => activity.Id == id);

    /// <summary>活动、设置变了：胶囊 / 卡片跟上（提示露着时什么都不做，它收起时自己换回胶囊）。</summary>
    private static void RefreshActivities()
    {
        if (VisibleActivities().Count == 0 && !WantsIdle && _current?._cardId != ShelfId)
        {
            if (_current is { } host && (host._wings || host._cardId is not null))
            {
                host.Hide();
            }

            SyncEchoes();
            return;
        }

        _current ??= new NoticeHost();
        _current.UpdateActivityView();
        SyncEchoes();
    }

    private static void OnActivitySettingsChanged()
    {
        NowPlayingHost.Apply();
        ShelfCatcher.Apply();
        OnShapeSettingsChanged();
        RefreshActivities();
    }

    /// <summary>录屏、录音开始 / 暂停 / 继续 / 停了（mac ScreenRecorder.islandState、AudioRecorder.islandState）：待录的录音不算。</summary>
    private static void OnRecordingChanged()
    {
        if (RecordingHost.IsRecording)
        {
            SetActivity(RecordActivity(screen: true));
        }
        else
        {
            EndActivity(ScreenRecordId);
        }

        if (AudioHost.IsRecording && !AudioHost.IsArmed)
        {
            SetActivity(RecordActivity(screen: false));
        }
        else
        {
            EndActivity(AudioRecordId);
        }
    }

    /// <summary>
    /// 录制的活动：只有左边红色的录制记号（暂停时换成暂停记号），不走秒——计时只在录制条上（PLAN-v43 R228，mac 00d6e777：
    /// 用户「三处计时太重复」选了只留一个）；按钮「停止」「暂停 / 继续」。
    /// </summary>
    private static CapsuleActivity RecordActivity(bool screen)
    {
        var paused = screen ? RecordingHost.IsPaused : AudioHost.IsPaused;
        var title = screen ? (paused ? T("录屏已暂停") : T("录屏中")) : (paused ? T("录音已暂停") : T("录音中"));
        var glyph = paused ? Glyphs.Pause : screen ? Glyphs.Record : Glyphs.Microphone;
        return new CapsuleActivity(screen ? ScreenRecordId : AudioRecordId, CapsuleActivityKind.Record, title, glyph)
        {
            Tint = RecordRed,
            Actions = new[]
            {
                new NoticeAction(T("停止"), screen ? new Action(RecordingHost.Stop) : AudioHost.Stop),
                new NoticeAction(paused ? L10n.Id("record.resume", "继续") : T("暂停"), screen ? new Action(RecordingHost.TogglePause) : ToggleAudioPause),
            },
        };
    }

    private static void ToggleAudioPause()
    {
        if (AudioHost.IsPaused)
        {
            AudioHost.Resume();
        }
        else
        {
            AudioHost.Pause();
        }

        AudioHud.RefreshPause();
    }

    /// <summary>建胶囊、卡片上的东西（构造函数在内容挂上之后调）。</summary>
    private void BuildActivityViews()
    {
        _noticePadding = _content.Padding;

        // 收着的胶囊：左 24 一个图标或封面，中间空 40（收着的那颗），右边读数或跳动条；第二件在左边外面另占一格，或者占着空的右边
        _wingLeft = new NoticeMark { Invoked = () => OpenFromRest(fromNotch: false) };
        _secondMark = new NoticeMark { IsHitTestVisible = false };
        _wingSecond = new Button
        {
            Content = _secondMark,
            Padding = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Visibility = Visibility.Collapsed,
            IsTabStop = false,
        };
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            _wingSecond.Resources["ButtonBackground" + state] = clear;
            _wingSecond.Resources["ButtonBorderBrush" + state] = clear;
        }

        _wingSecond.Background = clear;
        IslandPress(_wingSecond);
        _wingSecond.Click += (_, _) =>
        {
            if (_wings && FindVisible(_secondId) is { } second)
            {
                ExpandActivity(second);
            }
        };
        _wingTickerColor = WingInk;
        _wingTicker = NewWingTicker(_wingTickerColor);
        // 刘海形态右边只有 36：放不下的读数（录了一个多小时）整个缩小一点
        _wingReading = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = _wingTicker, VerticalAlignment = VerticalAlignment.Center };
        _wingBars = new NoticeBars { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

        _wingPlay = new FontIcon
        {
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(White(235)),
            Visibility = Visibility.Collapsed,
        };
        // 右对齐；读数是等宽数字（TickerText），每秒换字时各位不挪。多宽多高跟着形态（LayOutWings）
        _wingRight = new NoticeSpot { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        IslandPress(_wingRight, () => _wings && FindVisible(_wingsId)?.Media is not null);
        _wingRight.Children.Add(_wingReading);
        _wingRight.Children.Add(_wingBars);
        _wingRight.Children.Add(_wingPlay);
        // 正在播放：点右边那一截直接播放 / 暂停（mac 右耳是一个按钮），别处点了展开
        _wingRight.Tapped += (_, args) =>
        {
            if (_wings && FindVisible(_wingsId)?.Media is { } media)
            {
                args.Handled = true;
                media.Send(MediaCommand.Toggle);
            }
        };
        _wingsPanel = new Grid();
        _wingsPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _wingsPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            _wingsPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = width, MinWidth = width.IsStar ? 40 : 0 });
        }

        Grid.SetColumn(_wingLeft, 1);
        Grid.SetColumn(_wingRight, 3);
        _wingsPanel.Children.Add(_wingLeft);
        _wingsPanel.Children.Add(_wingRight);
        _wingsPanel.Children.Add(_wingSecond);
        BuildGlance();
        Grid.SetRow(_glanceRow, 1);
        Grid.SetColumnSpan(_glanceRow, 4);
        _wingsPanel.Children.Add(_glanceRow);

        BuildMediaCard();

        _tick = _window.DispatcherQueue.CreateTimer();
        _tick.Interval = TimeSpan.FromSeconds(1);
        _tick.IsRepeating = true;
        _tick.Tick += (_, _) => OnActivityTick();
        _root.PointerWheelChanged += OnActivityWheel;
        _root.PointerEntered += (_, args) => PointAt(args.GetCurrentPoint(_root).Position);
        _root.PointerMoved += (_, args) => PointAt(args.GetCurrentPoint(_root).Position);
        _root.PointerExited += (_, _) => SetPeeking(false);
    }

    /// <summary>
    /// 指针到了收着的岛上、在上面挪：垂着歌词就让开、垂着歌名就展开它的卡片，别的鼓起来；鼓着时停在正在播放右边那一截（播放 / 暂停钮）上
    /// 不自动展开，移开再算（mac hoverExpands(onMedia:)）。空着的、「点刘海打开」又关着：没有反应。
    /// </summary>
    private void PointAt(Windows.Foundation.Point at)
    {
        if (_echo)
        {
            // 进了别的屏上的副本：真的那座换过来，压在它上面
            FollowHome();
            return;
        }

        if (!_wings)
        {
            return;
        }

        if (_glance)
        {
            if (!MakeWay() && FindVisible(_wingsId) is { } playing)
            {
                ExpandActivity(playing);
            }

            return;
        }

        _peekAt = at.X;
        if (_peeking)
        {
            ArmHoverExpand(true);
        }
        else if (at.X >= _form.X && at.X < _form.X + _form.Width && at.Y < _form.Y + _form.Height)
        {
            // 窗口在动着时占的地方比形体大一圈（歌词刚让开、正在缩回）：真碰到形体才鼓
            SetPeeking(_wingsId is not null || SettingsService.Current.IslandNotchClicks);
        }
    }

    /// <summary>两边那一样照形态排：刘海 28 高、每侧 36 里居中；胶囊 32 高、左 24、右最少 44 靠右。</summary>
    private void LayOutWings()
    {
        var height = _notch ? IslandRules.NotchHeight : WingsHeight;
        _wingLeft.Height = _wingRight.Height = _wingSecond.Height = height;
        _wingLeft.Width = _notch ? IslandRules.Wing : 24;
        _wingRight.Width = _notch ? IslandRules.Wing : double.NaN;
        _wingRight.MinWidth = _notch ? 0 : 44;
        // 刘海形态：两边的宽定死、整排居中——鼓起来时它们不动，只是形体往外宽一圈（mac IslandWings 的排法）
        _wingsPanel.HorizontalAlignment = _notch ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        PlaceSecond();
        _wingReading.MaxWidth = _notch ? IslandRules.Wing - 2 : double.PositiveInfinity;
        var align = _notch ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        _wingReading.HorizontalAlignment = _wingBars.HorizontalAlignment = _wingPlay.HorizontalAlignment = align;
        _wingTickerColor = default;
    }

    /// <summary>第二件放在哪：左边外面那一格、空着的右边，或者不露。刘海形态整排的宽跟着变。</summary>
    private void PlaceSecond()
    {
        var right = _secondPlace == SecondPlace.Right;
        var hidden = _secondPlace == SecondPlace.None || (_glance && !right);
        Grid.SetColumn(_wingSecond, right ? 3 : 0);
        _wingSecond.Width = right ? _wingRight.Width : IslandRules.SlotWidth;
        _wingSecond.MinWidth = right && !_notch ? 44 : 0;
        _wingSecond.Visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
        _wingsPanel.Width = _notch ? IslandRules.NotchWidth + 2 * IslandRules.Wing + SlotWidth : double.NaN;
    }

    /// <summary>只有图标的透明按钮（卡片上的「下一个」、播放控制）：读屏名字是 name。</summary>
    internal static Button MakeIconButton(string glyph, string name, Action click, double size = 28)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 },
            Width = size,
            Height = size,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>提示那一行 36（Place 用）；收着的那几样在 Place、RestSize 里定。</summary>
    private static double CollapsedHeight => RowHeight;

    /// <summary>展开时最高多少（正在播放的卡片、最下面多一行来源的外来提示比普通提示高）。</summary>
    private double ExpandedMaxHeight => _cardId == ShelfId ? BoardRoom : ReferenceEquals(_content.Child, _mediaPanel) || _origin is not null ? MediaCardHeight : MaxCardHeight;

    /// <summary>活动、设置变了时胶囊 / 卡片跟上。</summary>
    private void UpdateActivityView()
    {
        if (_cardId is { } id)
        {
            if (FindVisible(id) is { } card)
            {
                FillCard(card);
                Place(expanded: true);
            }
            else
            {
                Hide();
            }

            return;
        }

        // 提示露着：等它收起再换回胶囊（Hide → FallBackToWings）
        if (_visible)
        {
            return;
        }

        var top = TopVisible();
        if (top is not null || WantsIdle)
        {
            ShowWings(top, inPlace: _wings);
        }
        else if (_wings)
        {
            Hide();
        }
    }

    /// <summary>
    /// 换成收着的胶囊。inPlace：窗口本来就露着（提示、卡片收起，或者胶囊换了内容），原地换、滑过去；否则从藏着出场（同提示的 Reveal）。
    /// </summary>
    /// <remarks>activity 是 null：两边什么都没挂，空着也露着（WantsIdle）。</remarks>
    private void ShowWings(CapsuleActivity? activity, bool inPlace)
    {
        if (!inPlace && !_echo)
        {
            FollowHome();
            // 上一条正收到一半：两边挂的从眼下的形体接着长出来
            inPlace = Resume(atHome: true);
        }

        var second = activity is null ? null : SecondVisible();
        var place = activity is null ? SecondPlace.None
            : CapsuleActivities.PlaceSecond(activity.Kind, activity.Reading.Kind != CapsuleReadingKind.None, second is not null);
        var swaps = _wings && _onScreen;
        var fresh = swaps && _wingsId != activity?.Id && activity is not null;
        var freshSecond = swaps && place != SecondPlace.None && (_secondId != second?.Id || _secondPlace != place);
        _wings = true;
        _wingsId = activity?.Id;
        _secondId = place == SecondPlace.None ? null : second?.Id;
        if (_secondPlace != place)
        {
            _secondPlace = place;
            PlaceSecond();
        }

        Breathe(false);
        SetContent(_wingsPanel, _notch ? default : new Thickness(10, 0, 10, 0));
        FillWings(activity, DateTime.UtcNow);
        if (fresh)
        {
            Arrive();
        }
        else if (freshSecond)
        {
            // 换了一件、刚露出来：淡进来（mac .transition(.opacity)），占着的那一格跟着形体的边出去（RideWings）
            Motion.IslandFollow(Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(_wingSecond), 1f, MotionCurves.Of(MotionCurve.Retract)!.Value, from: 0f);
        }

        if (activity?.Media is null)
        {
            EndGlance();
        }

        // 原地换（提示、卡片合回胶囊）：形状沿 retract 收成胶囊（Place 自己过渡）；没露着就从藏着出场
        Place(expanded: false, atCursor: !inPlace);
        RefreshCapture();
        if (!inPlace)
        {
            Reveal();
        }

        StartTick();
    }

    /// <summary>胶囊上的两边：左边图标或封面（暂停时暗一半），右边读数（最后 1 分钟强调色）、跳动条或播放 / 暂停。</summary>
    private void FillWings(CapsuleActivity? activity, DateTime now)
    {
        _wingLeft.Visibility = _wingRight.Visibility = activity is null ? Visibility.Collapsed : Visibility.Visible;
        if (activity is null)
        {
            _wingBars.Show(moving: false, shown: false, Theme.AccentColor);
            _playShown = null;
            AutomationProperties.SetName(_root, T("刘海岛"));
            return;
        }

        var height = _notch ? IslandRules.NotchHeight : WingsHeight;
        _wingLeft.Show(activity, height);
        AutomationProperties.SetName(_wingLeft, Spoken(activity, now));
        _wingRight.Invoked = activity.Media is { } playing ? () => playing.Send(MediaCommand.Toggle) : null;
        AutomationProperties.SetName(_wingRight, activity.Media is null ? CapsuleActivities.Reading(activity.Reading, now) ?? string.Empty
            : activity.Media.Snapshot.IsPlaying ? T("暂停") : T("播放"));
        var second = FindVisible(_secondId);
        if (second is not null)
        {
            _secondMark.Show(second, height);
            AutomationProperties.SetName(_wingSecond, second.Title);
        }

        // 右边空着时那一截归第二件：读数、跳动条的格子让开
        _wingRight.Visibility = _secondPlace == SecondPlace.Right ? Visibility.Collapsed : Visibility.Visible;
        if (activity.Media is { } media)
        {
            _wingTicker.Visibility = Visibility.Collapsed;
            ShowPlay(_peeking, media.Snapshot.IsPlaying ? Glyphs.Pause : Glyphs.Play);
            _wingBars.Show(media.Snapshot.IsPlaying && media.Snapshot.Rate > 0, shown: true, media.Tint ?? Theme.AccentColor);
        }
        else
        {
            _playShown = null;
            _wingBars.Visibility = _wingPlay.Visibility = Visibility.Collapsed;
            _wingBars.Show(moving: false, shown: false, Theme.AccentColor);
            _wingTicker.Visibility = Visibility.Visible;
            FillWingReading(activity, now);
        }

        AutomationProperties.SetName(_root, string.Join(L10n.Id("list.separator", "，"), new[]
        {
            Spoken(activity, now), second is null ? null : Spoken(second, now),
        }.Where(part => !string.IsNullOrEmpty(part))));
    }

    /// <summary>念给读屏听的一件：在做什么、读数；别的程序挂上来的最后说来自谁（图标看不见，卡片上也有这句）。</summary>
    private static string Spoken(CapsuleActivity activity, DateTime now)
        => string.Join(L10n.Id("list.separator", "，"), new[]
        {
            activity.Title, activity.Media is null ? null : activity.Detail, CapsuleActivities.Reading(activity.Reading, now),
            activity.Source is not { } source ? null : source.Name is { } name ? T("来自「{0}」", name) : T("来自命令行"),
        }.Where(part => !string.IsNullOrEmpty(part)));

    /// <summary>
    /// 右边的字：胶囊上的写法（倒数一小时以上「N小时」、十分钟以上「N分」）；最后 1 分钟、压着的提醒用活动的颜色，别的白 85%。数字等宽、变的那几位滚
    /// （倒数往下，别的往上，mac 耳朵上的读数）。字数变了重新摆。
    /// </summary>
    private void FillWingReading(CapsuleActivity activity, DateTime now)
    {
        var text = CapsuleActivities.WingReading(activity.Reading, now) ?? string.Empty;
        var closing = CapsuleActivities.IsClosing(activity.Reading, now);
        var before = _wingTicker.Text;
        // 耳朵上的字白 85%（mac reminders.md「耳朵上的倒数」），压着的提醒那个「几条」用活动的颜色（mac tintsReading）；
        // 换了颜色换一个新的读数（旧的位图是旧颜色画的）；换了一件也换新的，不从上一件的数字滚过来（mac .id(activity.id)）
        var color = closing || activity.Kind == CapsuleActivityKind.HeldReminder ? activity.Tint ?? Theme.AccentColor : WingInk;
        if (!color.Equals(_wingTickerColor) || _wingTickerId != activity.Id)
        {
            var fresh = NewWingTicker(color);
            fresh.Visibility = _wingTicker.Visibility;
            _wingReading.Child = fresh;
            _wingTicker = fresh;
            (_wingTickerColor, _wingTickerId) = (color, activity.Id);
        }

        // 倒数往下滚，别的（计时、百分比、几条）都往上滚（mac Ticker direction）
        _wingTicker.Direction = activity.Reading.Kind == CapsuleReadingKind.Countdown ? -1 : 1;
        _wingTicker.Text = text;
        if (before.Length != text.Length && _wings && !_notch)
        {
            Place(expanded: false);
        }
    }

    /// <summary>胶囊右边读数的字色：白 85%（mac 耳朵上的倒数）。</summary>
    private static Color WingInk => Color.FromArgb(217, 255, 255, 255);

    /// <summary>
    /// 右边的读数：12 号（mac 11 → 刻度 12，放不下的由外面的 Viewbox 缩）、数字等宽、变的那几位滚（TickerText，动画关着、减弱动态效果时整行直接换）。
    /// 字重 medium（mac 拍板 C3：粗体五个字把那一截塞满、比左边的图标重）。
    /// </summary>
    private TickerText NewWingTicker(Color color) => new(12, new SolidColorBrush(color), animated: true, direction: 1, Microsoft.UI.Text.FontWeights.Medium)
    {
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>停在胶囊上时排「停一下自动展开」（设置开着时，mac armHoverExpand）；on = false 或设置关着就取消。已经排着的不重排。</summary>
    private void ArmHoverExpand(bool on)
    {
        if (!on || !SettingsService.Current.IslandHoverExpands || !HoverCounts())
        {
            _hoverExpand?.Stop();
            return;
        }

        if (_hoverExpand is null)
        {
            _hoverExpand = _window.DispatcherQueue.CreateTimer();
            _hoverExpand.IsRepeating = false;
            _hoverExpand.Tick += (_, _) => HoverExpand();
        }
        else if (_hoverExpand.IsRunning)
        {
            return;
        }

        _hoverExpand.Interval = TimeSpan.FromSeconds(Math.Clamp(SettingsService.Current.IslandHoverDelay, 0.1, 3));
        _hoverExpand.Start();
    }

    /// <summary>指针在舞台上的横坐标（停在两边时）：归哪一件、算不算要展开看它。</summary>
    private double _peekAt;

    /// <summary>停在这儿算不算要展开：正在播放右边那一截是播放 / 暂停钮，不算；中间的刘海看「点刘海打开」开没开（mac hoverExpands）。</summary>
    private bool HoverCounts()
        => FindVisible(_wingsId) is { } activity &&
           IslandRules.HoverExpands(_peekAt, _cardRect.X, _cardRect.X + _cardRect.Width, activity.Media is not null, SlotWidth, SettingsService.Current.IslandNotchClicks);

    /// <summary>指针在这个横坐标上归哪一件（mac activity(at:in:)）：第二件的那一格（或者它占着的右边）归它，别处归最要紧的。</summary>
    private CapsuleActivity? ActivityAt(double x)
        => FindVisible(IslandRules.OnSecond(x, _cardRect.X, _cardRect.X + _cardRect.Width, _secondPlace, _peeking) ? _secondId : _wingsId);

    /// <summary>到点：还鼓着、还是收着的样子（没出提示）就展开指针那一件。</summary>
    private void HoverExpand()
    {
        if (_wings && _peeking && HoverCounts() && ActivityAt(_peekAt) is { } activity)
        {
            ExpandActivity(activity);
        }
    }

    /// <summary>
    /// 停上去时右边的跳动条换成播放 / 暂停钮，移开换回来（mac MediaWing：条淡出，钮从 0.6 长到 1、淡入，走 snap）。两样都一直在那儿、只动透明度和大小；
    /// 刚摆上来的（刚开始放歌、从别的活动换过来）直接摆好。
    /// </summary>
    private void ShowPlay(bool on, string glyph)
    {
        if (on && _playShown == true)
        {
            // 停着的时候点了暂停 / 继续：图标自己弹着换
            Motion.SwapGlyph(_wingPlay, glyph);
        }
        else
        {
            _wingPlay.Glyph = glyph;
        }

        _wingPlay.Visibility = _wingBars.Visibility = Visibility.Visible;
        if (_playShown == on)
        {
            return;
        }

        var moves = _playShown is not null;
        _playShown = on;
        Motion.Trade(_wingPlay, on, 0.6f, moves);
        Motion.Trade(_wingBars, !on, 1f, moves);
    }

    /// <summary>指针进出胶囊：正在播放的右边换成播放 / 暂停（mac 指针停在刘海上时鼓起、右耳换成播放 / 暂停）。</summary>
    private void SetPeeking(bool peeking)
    {
        if (_peeking == peeking)
        {
            return;
        }

        _peeking = peeking;
        if (peeking)
        {
            EndGlance();
        }

        if (_wings && FindVisible(_wingsId) is { Media: not null } activity)
        {
            FillWings(activity, DateTime.UtcNow);
        }

        // 停上去两边鼓开一圈、离开缩回（mac 45675a40）：同一块卡片的形状在合成器里过渡（Place）；鼓开走 pop（小东西出现，带一点弹）、
        // 缩回走 retract（不过冲），同 mac IslandView.curve
        if (_wings)
        {
            Place(expanded: false, curve: peeking ? MotionCurve.Pop : MotionCurve.Retract);
        }

        // 设置里开了「停在胶囊上自动展开」（mac islandHoverExpands，默认关）：停够那么久展开成卡片
        ArmHoverExpand(peeking && _wings);
    }

    /// <summary>
    /// 接拔显示器、改分辨率之后（PLAN-v45 R246，mac c3572e3d issue #84）：系统挪这扇工具窗不一定挪对（摆在别的屏顶上、半截在屏外），
    /// 1 秒、3 秒后各按它现在所在的屏重摆一次；那块屏没了挪到指针那块屏。
    /// </summary>
    private void Rehome()
    {
        if (!_visible && !_wings)
        {
            return;
        }

        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var lost = !Displays.IsOnScreen(position.X + size.Width / 2, position.Y + size.Height / 2);
        Place(expanded: _expanded && !_wings, atCursor: lost);
        Log.Info($"notice.rehome lost={lost}");
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _rehome;
    private int _rehomeLeft;

    /// <summary>WM_DISPLAYCHANGE（ShellRuntime 转来）：1 秒、3 秒各对一遍（同 mac settleAfterScreenChange）。</summary>
    public static void DisplaysChanged()
    {
        if (_current is not { } host)
        {
            return;
        }

        // 拔掉的屏上的副本当场扔，新接上的补一座
        SyncEchoes();
        if (host._rehome is null)
        {
            host._rehome = host._window.DispatcherQueue.CreateTimer();
            host._rehome.IsRepeating = false;
            host._rehome.Tick += (timer, _) =>
            {
                foreach (var item in Everywhere.ToList())
                {
                    item.Rehome();
                }

                if (--host._rehomeLeft > 0)
                {
                    timer.Interval = TimeSpan.FromSeconds(2);
                    timer.Start();
                }
            };
        }

        host._rehomeLeft = 2;
        host._rehome.Stop();
        host._rehome.Interval = TimeSpan.FromSeconds(1);
        host._rehome.Start();
    }

    /// <summary>
    /// 展开成这个活动的卡片（点胶囊、滚轮、「下一个」）。指针就在上面：当它停着，离开以后照提示停多久合回胶囊。
    /// </summary>
    /// <remarks>summoned：不是从胶囊点开的（启动器叫出来、拖着文件开出来）——摆到指针那块屏，不当成指针在上面，没露着就出场（PLAN-v57 R321）。
    /// curve：点胶囊、滚轮往下打开的走 Island（mac 91cbfa6e 换回最早的节奏）；停在上面自动展开、叫出来的不给，照大面的弹簧。</remarks>
    private void ExpandActivity(CapsuleActivity activity, bool summoned = false, MotionCurve? curve = null)
    {
        if (_echo)
        {
            return;
        }

        if (_visible && _progress && _running is { } showing)
        {
            // 占着的那件长活露着时开了别的卡片：先挪开（mac expand 的 park）
            Park(showing);
        }

        if (summoned)
        {
            FollowHome();
        }

        if (activity.Kind != CapsuleActivityKind.Shelf)
        {
            // 那一张自己开出来的不打，轮到它、拖着文件开出来的在 RotateCard、ReceiveShelf 里打（mac expand / openBoard）
            Haptics.Tap();
        }

        UnhideFromFullScreen();
        EndGlance();
        ReleaseKeyboard();
        ArmTuck(false);
        // 点刘海、往下滑打开：内容跟形体同一条弹簧亮起来（只在刘海形态、露着的时候）
        _openWith = curve == MotionCurve.Island && _notch && _onScreen ? MotionCurves.Of(MotionCurve.Island) : null;
        if (activity.Media is null && activity.Kind != CapsuleActivityKind.Shelf)
        {
            // 从别的活动的卡片、提示换过来：旧的那一套留在原地退场
            SwapFace(quiet: false);
        }

        var shown = _visible || _wings || Resume(atHome: IslandOn && !_shelfOnly);
        _wings = false;
        _peeking = false;
        _cardId = activity.Id;
        _turnedAt = Environment.TickCount64;
        _generation++;
        Left();
        // 排着的那条留着：这张收起时换上它（mac）
        _progress = false;
        Breathe(false);
        _showingPin = false;
        _buttonsOut = false;
        _outside = false;
        _question = null;
        _askToken = null;
        _source = null;
        // 别的程序挂上来的：卡片最下面也有来源那一行（mac Activity.content.origin）
        _origin = activity.Source;
        _mute = activity.Mute;
        _visible = true;
        _expanded = true;
        _hovered = !summoned;
        _hideTimer.Stop();
        _follow.Stop();
        if (shown && _onScreen && DisplayFor(atCursor: summoned) != Displays.AtWindow(_hwnd))
        {
            // 换到别的屏上开（提示在这块、那一张在主显示器）：从头出场，不拖着过去
            shown = _onScreen = false;
        }

        FillCard(activity);
        var shelf = activity.Kind == CapsuleActivityKind.Shelf;
        // 卡片、那一张离开 1.5 秒就收，不跟「提示停多久」（mac）
        _remainingMs = 0;
        _contentChangedAt = Environment.TickCount64;
        Place(expanded: true, atCursor: summoned || !shown, curve: curve);
        RefreshCapture();
        if (!shown)
        {
            Reveal();
        }

        StartTick();
        WatchOutside(true);
        if (_shelfReceiving)
        {
            // 正接着文件：ReceiveShelf 自己念、不计时
            return;
        }

        if (shelf)
        {
            // 念什么由 OpenBoard 说
            ShelfStore.Refresh();
        }
        else
        {
            Announce(activity.Title, activity.Media is null
                ? CapsuleActivities.Reading(activity.Reading, DateTime.UtcNow) ?? activity.Detail
                : activity.Detail);
        }

        if (summoned)
        {
            StartHideTimer((long)(IslandRules.KeyboardSeconds * 1000));
        }
    }

    /// <summary>卡片上现在填着的是哪个活动（原地更新时按钮不用重建）。</summary>
    private string? _filledCard;

    /// <summary>卡片的内容：正在播放换成播放卡片，别的用提示那一套（图标、标题、读数、说明、按钮）。原地换内容时也走这里。</summary>
    private void FillCard(CapsuleActivity activity)
    {
        // 刘海形态点刘海、往下滑轮到下一张；胶囊形态没有刘海可点，留着这个箭头
        var more = !_notch && VisibleActivities().Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (activity.Kind == CapsuleActivityKind.Shelf)
        {
            FillShelfCard(more);
            return;
        }

        if (activity.Media is { } media)
        {
            _origin = null;
            // mac：左右 20、上 12、下 14
            SetContent(_mediaPanel, new Thickness(20, 12, 20, 14));
            // 按钮跟着旧的那一块淡出，下次用到时重建（BuildButtons）
            _actions = Array.Empty<NoticeAction>();
            _mediaNextActivity.Visibility = more;
            FillMediaCard(media);
            AutomationProperties.SetName(_root, T("{0}，{1}", activity.Title, activity.Detail));
            return;
        }

        SetContent(_face.Layout, _noticePadding);

        // 原地更新（别的程序一秒来一次）：按钮没换就不重建，不然正按着的那一下会丢；换了的话正要点下去的那一下不算（mac changedAt）
        var titles = activity.Actions.Select(action => action.Title).ToList();
        var known = _actions.Count > 0 && _filledCard == activity.Id && _actions.Select(action => action.Title).SequenceEqual(titles) && _buttons.Children.Count > 0;
        _actions = activity.Actions;
        if (!known)
        {
            if (_filledCard == activity.Id)
            {
                _contentChangedAt = Environment.TickCount64;
            }

            BuildButtons();
        }

        _filledCard = activity.Id;
        _title.Text = activity.Title;
        _detailLine = activity.Detail.ReplaceLineEndings(" ");
        _detail.Text = _detailLine;
        _detailFull.Text = activity.Detail;
        _detailFull.Foreground = DetailBrush;
        // 说得出做到哪了：读数后面一条细条（mac card 的 fractionBar）
        _ = SetFraction(activity.Fraction, animate: known);
        FillOrigin();
        // 卡片前导：活动自己颜色的圆底 + 符号（mac Content.tint：亮的底上用深色，别的白）
        var plate = activity.Tint ?? Theme.AccentColor;
        var ink = AccentPalette.OnAccent(((uint)plate.R << 16) | ((uint)plate.G << 8) | plate.B) == 0xFFFFFFu
            ? Microsoft.UI.Colors.White
            : Color.FromArgb(217, 0, 0, 0);
        if (activity.Source is { } from)
        {
            // 卡片前面是来源的图标；进行中的右下角挂「…」（mac Leading.source + tone .info 不挂，这里同 .info）
            SetSourceLeading(from, NoticeTone.Normal);
        }
        else
        {
            SetLeading(activity.Glyph, plate, ink, PlateGlyphSize);
        }

        var reading = CapsuleActivities.Reading(activity.Reading, DateTime.UtcNow);
        _cardReading.Text = reading ?? string.Empty;
        _cardReading.Visibility = reading is null ? Visibility.Collapsed : Visibility.Visible;
        _nextActivity.Visibility = more;
        AutomationProperties.SetName(_root, activity.Title);
    }

    /// <summary>卡片上的「下一个」箭头、滚轮。</summary>
    private void TurnActivity(int step) => RotateCard(step);

    /// <summary>
    /// 滚轮：胶囊上往下滚 = 点它；卡片上往下 / 往上换下一个 / 上一个活动。触控板两指往上滑（报的不是 120 的整数倍，或者指明是触控板）
    /// 在提示、卡片上 = 推回去（mac 两指上滑 swipeAway：同 ×，挂着的提醒算「知道了」，卡片合回胶囊）。
    /// </summary>
    private void OnActivityWheel(object sender, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(_root);
        var delta = point.Properties.MouseWheelDelta;
        var horizontal = point.Properties.IsHorizontalMouseWheel;
        var touchpad = args.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touchpad || !new WheelInput(delta).Notched;
        if (touchpad && !_scrubbing && !_echo)
        {
            args.Handled = true;
            // 暂存那一排放不下：横着滑是滚它
            if (horizontal && _cardId == ShelfId)
            {
                _ = ScrollShelf(-delta);
                return;
            }

            OnTouchpad(delta, horizontal);
            return;
        }

        if (_wings)
        {
            args.Handled = true;
            if (delta < 0 && !_echo)
            {
                _ = OpenFromRest(fromNotch: true);
            }

            return;
        }

        if (_cardId is null || _scrubbing)
        {
            return;
        }

        args.Handled = true;
        // 暂存那一排放不下：滚轮横着滚它（换下一个活动用行尾的箭头）
        if (_cardId == ShelfId && ScrollShelf(delta))
        {
            return;
        }

        if (Environment.TickCount64 - _turnedAt >= TurnGuardMs && delta != 0)
        {
            TurnActivity(delta < 0 ? 1 : -1);
        }
    }

    /// <summary>点胶囊（OnTapped 先问这里）：展开最要紧的那个。返回 true = 这一下是胶囊的。</summary>
    private bool TapActivity(TappedRoutedEventArgs args)
    {
        if (!_wings)
        {
            return false;
        }

        args.Handled = true;
        if (_echo)
        {
            TapEcho(OnNotch(args.GetPosition(_root)));
        }
        else if (!IsInsideButton(args.OriginalSource as DependencyObject))
        {
            _ = OpenFromRest(OnNotch(args.GetPosition(_root)));
        }

        return true;
    }

    /// <summary>卡片上指针回来（HoverStart 先问这里）：停住计时，别的不动（卡片本来就展开着）。</summary>
    private bool CardHoverStart()
    {
        if (_cardId is null)
        {
            return false;
        }

        _hovered = true;
        LiftTrack();
        _hideTimer.Stop();
        _remainingMs = Math.Max(0, _hideDeadline - Environment.TickCount64);
        return true;
    }

    /// <summary>卡片上指针离开（HoverEnd 先换上排着的提示，再问这里）：卡片照旧展开着，照提示停多久（至少 1.5 秒）合回胶囊；拖进度条时不算。</summary>
    private bool CardHoverEnd()
    {
        if (_cardId is null)
        {
            return false;
        }

        LiftTrack();
        if (!_scrubbing && !_keyboard && _pull is null)
        {
            StartHideTimer(1500);
        }

        return true;
    }

    /// <summary>
    /// 要出提示了（ShowCore 先调）：胶囊、卡片原地换回提示那一套。返回 true = 窗口本来就露着（胶囊或卡片），不用重新出场、从原来的位置滑过去。
    /// </summary>
    private bool LeaveActivityView()
    {
        // 进行中的提示也会在全屏时隐身（UpdateProgress）
        UnhideFromFullScreen();
        if (!_wings && _cardId is null)
        {
            RestoreNoticeView();
            return false;
        }

        WatchOutside(false);
        _wings = false;
        _cardId = null;
        _filledCard = null;
        _peeking = false;
        _scrubbing = false;
        ForgetShelf();
        RestoreNoticeView();
        _tick.Stop();
        return true;
    }

    /// <summary>
    /// 提示、卡片收起（Hide 先调）：还有挂得出来的活动、没有挂着的提醒，就原地换回胶囊，返回 true（窗口不收）。
    /// 不换的话把活动那一套状态清掉，让 Hide 照常收窗口。
    /// </summary>
    private bool FallBackToWings()
    {
        var pinned = _pin is not null || _pinnedQuestion is not null;
        var top = pinned ? null : TopVisible();
        var stays = top is not null || (!pinned && WantsIdle);
        var away = stays && (_visible || _wings) && _onScreen && !AtHome;
        if (!stays || away)
        {
            // 提示出在别的屏上：先在那里退场，再回主显示器露出来（HideWindow）
            _goHome = away;
            if (!_wings && _cardId is null)
            {
                return false;
            }

            _wings = false;
            _cardId = null;
            _peeking = false;
            _scrubbing = false;
            _tick.Stop();
            return false;
        }

        var shown = _visible || _wings;
        _visible = false;
        _progress = false;
        _hovered = false;
        _actions = Array.Empty<NoticeAction>();
        _showingPin = false;
        _buttonsOut = false;
        _expanded = false;
        _question = null;
        _askToken = null;
        _source = null;
        _origin = null;
        _mute = null;
        _cardId = null;
        _filledCard = null;
        _scrubbing = false;
        _wings = false;
        ShowWings(top, inPlace: shown);
        return true;
    }

    /// <summary>内容换回提示那一套（胶囊、卡片用过的东西收起）。</summary>
    private void RestoreNoticeView()
    {
        SetContent(_face.Layout, _noticePadding);

        _cardReading.Visibility = Visibility.Collapsed;
        _nextActivity.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(_root, T("{0} 提示", Paths.ProductName));
    }

    /// <summary>每秒一次：读数、进度往前走；胶囊上再看一眼全屏和屏幕在不在。</summary>
    private void OnActivityTick()
    {
        var now = DateTime.UtcNow;
        // 锁屏、解锁：跳动条停 / 接着听
        NoticeAudio.Refresh();
        if (_wings)
        {
            if (!_echo)
            {
                FollowHome();
            }

            if (FindVisible(_wingsId) is { Media: null } wings)
            {
                FillWingReading(wings, now);
            }

            FollowFullScreen();
            if (!_echo)
            {
                FollowLostScreen();
            }
        }
        else if (_cardId is not null && FindVisible(_cardId) is { } card)
        {
            if (card.Media is { } media)
            {
                UpdateMediaProgress(media.Snapshot, now);
            }
            else if (card.Reading.Ticks && CapsuleActivities.Reading(card.Reading, now) is { } reading)
            {
                _cardReading.Text = reading;
            }
        }
        else
        {
            _tick.Stop();
        }
    }

    /// <summary>收着的（空着、两边挂着东西）所在的那块屏上全屏就隐身，进行中的提示要「全屏时藏起来」开着；出了全屏再露。</summary>
    private void FollowFullScreen()
    {
        var hides = EchoCovered || ((_wings || SettingsService.Current.NoticeHidesInFullScreen) && NoticeFullScreen.Covers(StageScreen));
        if (hides == _fullScreenHidden)
        {
            return;
        }

        _fullScreenHidden = hides;
        SetCloaked(hides);
        // 看不见的跳动条不听声音
        _wingBars.Covered = hides;
    }

    private void UnhideFromFullScreen()
    {
        if (_fullScreenHidden)
        {
            _fullScreenHidden = false;
            _wingBars.Covered = false;
            SetCloaked(false);
        }
    }

    /// <summary>胶囊所在的那块屏拔掉了：挪到指针那块屏上（同挂着的提醒，E3）。</summary>
    private void FollowLostScreen()
    {
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        if (!Displays.IsOnScreen(position.X + size.Width / 2, position.Y + size.Height / 2))
        {
            Place(expanded: false, atCursor: true);
        }
    }

    /// <summary>每秒一跳（已经在转就不重起：活动一秒变好几次时重起会一直跳不到）。</summary>
    private void StartTick()
    {
        if (!_tick.IsRunning)
        {
            _tick.Start();
        }
    }
}
