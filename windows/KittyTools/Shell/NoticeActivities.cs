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
// - 胶囊放在出现那一刻指针所在的屏上，之后不跟着指针走；那块屏拔掉了挪到指针那块屏。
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
}

/// <summary>正在播放带的东西（NowPlayingHost 给）：快照、封面、跳动条和进度条的颜色（null = 强调色）、发命令、跳到第几秒。</summary>
internal sealed record CapsuleMedia(MediaSnapshot Snapshot, ImageSource? Cover, Color? Tint, Action<MediaCommand> Send, Action<double> Seek);

/// <summary>
/// 一个活动（mac Island.Activity 里 Windows 用得到的）：同一个 Id 再 SetActivity 一次 = 原地换，开始的时刻不变。
/// Glyph 是 Segoe 字形；Tint 是左边图标、最后一分钟读数的颜色（null = 强调色）；Actions 第一个最主要。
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

    /// <summary>进行中的（CapsuleActivityKind.Progress）做到几成：左边画一圈进度；NaN = 报不出来，圈一直转。</summary>
    public double Fraction { get; init; }

    public CapsuleSlot Slot => new(Id, Kind, Started, OnWings);
}

internal sealed unsafe partial class NoticeHost
{
    /// <summary>收着的胶囊多高（DIP；mac 刘海高，提示那一行是 46）。</summary>
    private const double WingsHeight = 32;

    private const double MediaCardWidth = 360;

    private const double MediaCardHeight = 190;

    /// <summary>卡片上滚轮换下一个：两次之间至少隔这么久（一下滚好几格不一口气跳过好几个；mac turnGuard 0.8 s，滚轮一格一格来，短一点）。</summary>
    private const long TurnGuardMs = 800;

    private const string ScreenRecordId = "screen-record";
    private const string AudioRecordId = "audio-record";

    // Segoe Fluent Icons / MDL2 都有的几个字形（Glyphs.cs 里没有的）
    private const string PreviousGlyph = "\uE892";
    private const string NextGlyph = "\uE893";
    internal const string MusicGlyph = "\uEC4F";
    internal const string AlarmGlyph = "\uEA8F";

    /// <summary>录制的红（mac 深色里的 systemRed：黑底上比提示出错的红亮）。</summary>
    private static readonly Color RecordRed = Color.FromArgb(255, 255, 69, 58);

    private static readonly List<CapsuleActivity> Activities = new();

    // 下面这些在 BuildActivityViews 里建（构造函数调），之后不换
    private UIElement _noticeLayout = null!;
    private Thickness _noticePadding;
    private Grid _wingsPanel = null!;
    private FontIcon _wingGlyph = null!;
    private MediaCover _wingCover = null!;
    private Grid _wingRight = null!;

    /// <summary>胶囊左边的表情（Emoji）和现在画的是哪个（换了才重建）。</summary>
    private Border _wingEmoji = null!;
    private string? _wingEmojiSymbol;
    /// <summary>
    /// 胶囊右边的读数（mac 耳朵上的倒数 / 计时：数字等宽、变的那几位滚，reminders.md「耳朵上的倒数」）：TickerText，数在变大的往上滚、倒数往下滚。
    /// 字色换了（最后 1 分钟换成活动的颜色）整个换一个新的（TickerText 的字色建的时候定、已经画好的位图不跟着变）。
    /// </summary>
    private TickerText _wingTicker = null!;
    private Viewbox _wingReading = null!;
    private Grid _wingLeft = null!;
    private ProgressRing _wingRing = null!;
    private Color _wingTickerColor;

    /// <summary>停在胶囊上多久自动展开（设置开着时，mac islandHoverExpands）；指针在正在播放右边那一截（播放 / 暂停钮）上不展开。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _hoverExpand;
    private bool _onWingRight;
    private StackPanel _wingBars = null!;
    private FontIcon _wingPlay = null!;

    /// <summary>右边现在画的是播放 / 暂停钮（true）还是跳动条（false）；null = 不是正在播放，下次直接摆好、不过渡。</summary>
    private bool? _playShown;
    private TextBlock _cardReading = null!;
    private Button _nextActivity = null!;
    private StackPanel _mediaPanel = null!;
    private MediaCover _mediaCover = null!;
    private MarqueeText _mediaTitle = null!;
    private MarqueeText _mediaByline = null!;
    private Slider _mediaSlider = null!;
    private MediaTrack _mediaTrack = null!;
    private StackPanel _mediaBars = null!;
    private bool? _mediaBarsMoving;
    private TextBlock _mediaElapsed = null!;
    private TextBlock _mediaRemaining = null!;
    private Button _mediaPrevious = null!;
    private Button _mediaToggle = null!;
    private Button _mediaNext = null!;
    private Button _mediaNextActivity = null!;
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

    /// <summary>跳动条现在在不在动（换了才去开 / 停动画）。</summary>
    private bool? _barsMoving;

    /// <summary>正在拖进度条：拖着时不往回写位置、不到点合回胶囊；程序自己改位置时 ValueChanged 不当成拖。</summary>
    private bool _scrubbing;
    private bool _settingSlider;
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
            if (_current is { _wings: true, _onScreen: true } host)
            {
                host.FollowFullScreen();
            }
        };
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
        if (activity.Media is not null && _current is { _wings: false } host)
        {
            // 卡片、提示正开着时换的歌：收起以后不再补说一遍（mac glance 只在两边露着、岛上没别的东西时出）
            host._glanceKey = GlanceKey(activity);
        }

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
            CapsuleActivityKind.Reminder => settings.CapsuleReminder,
            CapsuleActivityKind.Progress => true,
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

    /// <summary>活动、设置变了：胶囊 / 卡片跟上（提示露着时什么都不做，它收起时自己换回胶囊）。</summary>
    private static void RefreshActivities()
    {
        if (VisibleActivities().Count == 0 && !WantsIdle && _current?._cardId != ShelfId)
        {
            if (_current is { } host && (host._wings || host._cardId is not null))
            {
                host.Hide();
            }

            return;
        }

        _current ??= new NoticeHost();
        _current.UpdateActivityView();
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
        _noticeLayout = _content.Child;
        _noticePadding = _content.Padding;

        // 收着的胶囊：左 24 一个图标或封面，中间空 40（收着的那颗），右边读数或跳动条
        _wingGlyph = new FontIcon { FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _wingCover = new MediaCover(20, 4)
        {
            Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 表情 15（mac 左耳 StatusPresetIcon 15）
        _wingEmoji = new Border
        {
            Width = 15,
            Height = 15,
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        // 进行中的缩过来：一圈进度（mac 直径 14），圈里没有记号
        _wingRing = new ProgressRing
        {
            Width = 16,
            Height = 16,
            MinWidth = 0,
            MinHeight = 0,
            Maximum = 1,
            IsActive = false,
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var left = _wingLeft = new Grid();
        left.Children.Add(_wingRing);
        left.Children.Add(_wingGlyph);
        left.Children.Add(_wingCover);
        left.Children.Add(_wingEmoji);
        _wingTickerColor = WingInk;
        _wingTicker = NewWingTicker(_wingTickerColor);
        // 刘海形态右边只有 36：放不下的读数（录了一个多小时）整个缩小一点
        _wingReading = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = _wingTicker, VerticalAlignment = VerticalAlignment.Center };
        _wingBars = MakeBars();
        _wingBars.Visibility = Visibility.Collapsed;

        _wingPlay = new FontIcon
        {
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextMuted),
            Visibility = Visibility.Collapsed,
        };
        // 右对齐；读数是等宽数字（TickerText），每秒换字时各位不挪。多宽多高跟着形态（LayOutWings）
        _wingRight = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        _wingRight.Children.Add(_wingReading);
        _wingRight.Children.Add(_wingBars);
        _wingRight.Children.Add(_wingPlay);
        // 停在正在播放右边那一截（播放 / 暂停钮）上不自动展开，移开再算（mac hoverExpands(onMedia:)）
        _wingRight.PointerEntered += (_, _) =>
        {
            _onWingRight = true;
            if (FindVisible(_wingsId)?.Media is not null)
            {
                _hoverExpand?.Stop();
            }
        };
        _wingRight.PointerExited += (_, _) =>
        {
            _onWingRight = false;
            ArmHoverExpand(_peeking && _wings);
        };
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
        _wingsPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _wingsPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 40 });
        _wingsPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_wingRight, 2);
        _wingsPanel.Children.Add(left);
        _wingsPanel.Children.Add(_wingRight);
        BuildGlance();
        Grid.SetRow(_glanceRow, 1);
        Grid.SetColumnSpan(_glanceRow, 3);
        _wingsPanel.Children.Add(_glanceRow);

        // 活动的卡片（录制、提醒）用提示那一套排法：标题后面跟着读数，按钮前面一个「下一个」
        _cardReading = new TextBlock
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextSecondary),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        _titleRow.Children.Add(_cardReading);
        _nextActivity = MakeIconButton(Glyphs.ChevronDown, T("下一个活动"), () => TurnActivity(1));
        _nextActivity.Visibility = Visibility.Collapsed;
        _nextActivity.Margin = new Thickness(8, 0, 0, 0);
        // 第一行的第 4 列（按钮之后、× 之前）
        Grid.SetColumn(_nextActivity, 3);
        _row.Children.Add(_nextActivity);

        BuildMediaCard();

        _tick = _window.DispatcherQueue.CreateTimer();
        _tick.Interval = TimeSpan.FromSeconds(1);
        _tick.IsRepeating = true;
        _tick.Tick += (_, _) => OnActivityTick();
        _root.PointerWheelChanged += OnActivityWheel;
        // 空着的、「点刘海打开」又关着：停上去没有反应（mac）
        _root.PointerEntered += (_, _) => SetPeeking(_wings && (_wingsId is not null || SettingsService.Current.IslandNotchClicks));
        _root.PointerExited += (_, _) => SetPeeking(false);
    }

    /// <summary>两边那一样照形态排：刘海 28 高、每侧 36 里居中；胶囊 32 高、左 24、右最少 44 靠右。</summary>
    private void LayOutWings()
    {
        var height = _notch ? IslandRules.NotchHeight : WingsHeight;
        _wingLeft.Height = _wingRight.Height = height;
        _wingLeft.Width = _notch ? IslandRules.Wing : 24;
        _wingRight.Width = _notch ? IslandRules.Wing : double.NaN;
        _wingRight.MinWidth = _notch ? 0 : 44;
        _wingReading.MaxWidth = _notch ? IslandRules.Wing - 2 : double.PositiveInfinity;
        var align = _notch ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        _wingReading.HorizontalAlignment = _wingBars.HorizontalAlignment = _wingPlay.HorizontalAlignment = align;
        _wingTickerColor = default;
    }

    /// <summary>正在播放的卡片（mac IslandMediaCard）：封面 52、歌名和「艺人 · 程序」；进度条两边是已播和还剩；上一首 / 播放暂停 / 下一首。</summary>
    private void BuildMediaCard()
    {
        _mediaCover = new MediaCover(52, 8);
        // 放不下的来回滚（mac IslandMarquee）；艺人 · App 那一行 white 0.55
        _mediaTitle = new MarqueeText(Theme.FontSize("Kitty.FontSize.Body"), Microsoft.UI.Text.FontWeights.SemiBold, new SolidColorBrush(IslandTitle));
        _mediaByline = new MarqueeText(Theme.FontSize("Kitty.FontSize.Label"), Microsoft.UI.Text.FontWeights.Normal, new SolidColorBrush(IslandDetail));
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) };
        texts.Children.Add(_mediaTitle);
        texts.Children.Add(_mediaByline);
        _mediaNextActivity = MakeIconButton(Glyphs.ChevronDown, T("下一个活动"), () => TurnActivity(1));
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        // 右上角的跳动条（mac 卡片上也有一组）：在封面那么高的框里靠上、往下让 4
        _mediaBars = MakeBars();
        _mediaBars.VerticalAlignment = VerticalAlignment.Top;
        _mediaBars.Margin = new Thickness(4, 4, 0, 0);
        _mediaBars.Unloaded += (_, _) =>
        {
            if (!_mediaBars.IsLoaded)
            {
                MoveBars(_mediaBars, ref _mediaBarsMoving, false);
            }
        };
        Grid.SetColumn(texts, 1);
        Grid.SetColumn(_mediaBars, 2);
        Grid.SetColumn(_mediaNextActivity, 3);
        top.Children.Add(_mediaBars);
        top.Children.Add(_mediaCover);
        top.Children.Add(texts);
        top.Children.Add(_mediaNextActivity);

        _mediaElapsed = TimeLabel();
        _mediaRemaining = TimeLabel();
        _mediaSlider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            StepFrequency = 1,
            IsThumbToolTipEnabled = false,
        };
        // 画出来的是 MediaTrack，Slider 透明地盖在上面接鼠标、键盘和读屏
        _mediaTrack = new MediaTrack(_mediaSlider) { Margin = new Thickness(8, 0, 8, 0) };
        _mediaSlider.GotFocus += (_, _) => LiftTrack();
        _mediaSlider.LostFocus += (_, _) => LiftTrack();
        AutomationProperties.SetName(_mediaSlider, T("播放进度"));
        // 拖着时不往回写位置；松手才跳（拖的过程中不连着发）。键盘调（读屏）一步一跳
        _mediaSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            _scrubbing = true;
            LiftTrack();
        }), true);
        _mediaSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => EndScrub()), true);
        _mediaSlider.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => EndScrub()), true);
        _mediaSlider.ValueChanged += (_, args) =>
        {
            if (_settingSlider)
            {
                return;
            }

            _mediaTrack.Show(args.NewValue / _mediaSlider.Maximum, glides: false);
            if (_scrubbing)
            {
                ShowScrubTime(args.NewValue);
            }
            else
            {
                SeekCard(args.NewValue);
            }
        };
        var progress = new Grid();
        progress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        progress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        progress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_mediaTrack, 1);
        Grid.SetColumn(_mediaRemaining, 2);
        progress.Children.Add(_mediaElapsed);
        progress.Children.Add(_mediaTrack);
        progress.Children.Add(_mediaRemaining);

        _mediaPrevious = MakeIconButton(PreviousGlyph, T("上一首"), () => SendCard(MediaCommand.Previous), 40);
        _mediaToggle = MakeIconButton(Glyphs.Play, T("播放"), () => SendCard(MediaCommand.Toggle), 40);
        _mediaNext = MakeIconButton(NextGlyph, T("下一首"), () => SendCard(MediaCommand.Next), 40);
        ((FontIcon)_mediaToggle.Content).FontSize = 18;
        var transport = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center };
        transport.Children.Add(_mediaPrevious);
        transport.Children.Add(_mediaToggle);
        transport.Children.Add(_mediaNext);

        // 宽是卡片里面那一块（mac .frame(width: 360) 在内边距外面：减掉左右 20）；三段之间 12（mac VStack spacing 12）
        _mediaPanel = new StackPanel { Width = MediaCardWidth - 40, Spacing = 12 };
        _mediaPanel.Children.Add(top);
        _mediaPanel.Children.Add(progress);
        _mediaPanel.Children.Add(transport);

        static TextBlock TimeLabel() => new()
        {
            FontSize = 11,
            MinWidth = 36,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextFaint),
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
    }

    /// <summary>只有图标的透明按钮（卡片上的「下一个」、播放控制）：读屏名字是 name。</summary>
    private static Button MakeIconButton(string glyph, string name, Action click, double size = 28)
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
        var fresh = _wings && _wingsId != activity?.Id;
        _wings = true;
        _wingsId = activity?.Id;
        Breathe(false);
        SetContent(_wingsPanel, _notch ? default : new Thickness(10, 0, 10, 0));
        FillWings(activity, DateTime.UtcNow);
        if (fresh && activity is not null && _onScreen)
        {
            Arrive();
        }

        Glance(activity);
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
        _wingRing.IsActive = activity?.Kind == CapsuleActivityKind.Progress;
        _wingRing.Visibility = _wingRing.IsActive ? Visibility.Visible : Visibility.Collapsed;
        _wingLeft.Visibility = _wingRight.Visibility = activity is null ? Visibility.Collapsed : Visibility.Visible;
        if (activity is null)
        {
            SetBars(false);
            _playShown = null;
            AutomationProperties.SetName(_root, T("刘海岛"));
            return;
        }

        var tint = activity.Media?.Tint ?? activity.Tint ?? Theme.AccentColor;
        _wingEmoji.Visibility = Visibility.Collapsed;
        if (activity.Media is { } media)
        {
            _wingGlyph.Visibility = media.Cover is null ? Visibility.Visible : Visibility.Collapsed;
            _wingGlyph.Glyph = MusicGlyph;
            _wingGlyph.Foreground = new SolidColorBrush(tint);
            _wingCover.Visibility = media.Cover is null ? Visibility.Collapsed : Visibility.Visible;
            _wingCover.Show(media.Cover);
            _wingCover.Opacity = media.Snapshot.IsPlaying ? 1 : 0.5;
            _wingTicker.Visibility = Visibility.Collapsed;
            ShowPlay(_peeking, media.Snapshot.IsPlaying ? Glyphs.Pause : Glyphs.Play);
            foreach (var bar in _wingBars.Children.OfType<Rectangle>())
            {
                bar.Fill = new SolidColorBrush(tint);
            }

            SetBars(media.Snapshot.IsPlaying && media.Snapshot.Rate > 0);
        }
        else
        {
            // 设了图标的提醒：左边画它的表情（静止的那一帧，mac 拍板 C5）；没设是 Glyph（闹钟）
            var emoji = activity.Emoji is { Length: > 0 } symbol ? symbol : null;
            if (emoji is not null && emoji != _wingEmojiSymbol)
            {
                _wingEmoji.Child = StatusEmoji.Still(emoji, 15, dark: true);
            }

            _wingEmojiSymbol = emoji;
            _wingEmoji.Visibility = emoji is null ? Visibility.Collapsed : Visibility.Visible;
            _wingGlyph.Visibility = emoji is null && !_wingRing.IsActive ? Visibility.Visible : Visibility.Collapsed;
            if (_wingRing.IsActive)
            {
                _wingRing.IsIndeterminate = double.IsNaN(activity.Fraction);
                _wingRing.Value = double.IsNaN(activity.Fraction) ? 0 : Math.Clamp(activity.Fraction, 0, 1);
            }

            _wingGlyph.Glyph = activity.Glyph;
            _wingGlyph.Foreground = new SolidColorBrush(tint);
            _wingCover.Visibility = Visibility.Collapsed;
            _wingCover.Show(null);
            _playShown = null;
            _wingBars.Visibility = Visibility.Collapsed;
            _wingPlay.Visibility = Visibility.Collapsed;
            SetBars(false);
            _wingTicker.Visibility = Visibility.Visible;
            FillWingReading(activity, now);
        }

        AutomationProperties.SetName(_root, string.Join(L10n.Id("list.separator", "，"), new[]
        {
            activity.Title, activity.Media is null ? null : activity.Detail, CapsuleActivities.Reading(activity.Reading, now),
        }.Where(part => !string.IsNullOrEmpty(part))));
    }

    /// <summary>
    /// 右边的字：胶囊上的写法（倒数一小时以上「N小时」、十分钟以上「N分」）；最后 1 分钟用活动的颜色，别的白 85%。数字等宽、变的那几位滚
    /// （计时往上、倒数往下，mac 耳朵上的读数）。字数变了重新摆。
    /// </summary>
    private void FillWingReading(CapsuleActivity activity, DateTime now)
    {
        var text = CapsuleActivities.WingReading(activity.Reading, now) ?? string.Empty;
        var closing = CapsuleActivities.IsClosing(activity.Reading, now);
        var before = _wingTicker.Text;
        // 耳朵上的字白 85%（mac reminders.md「耳朵上的倒数」）；换了颜色换一个新的读数（旧的位图是旧颜色画的）
        var color = closing ? activity.Tint ?? Theme.AccentColor : WingInk;
        if (!color.Equals(_wingTickerColor))
        {
            var fresh = NewWingTicker(color);
            fresh.Visibility = _wingTicker.Visibility;
            _wingReading.Child = fresh;
            _wingTicker = fresh;
            _wingTickerColor = color;
        }

        _wingTicker.Direction = activity.Reading.Kind switch
        {
            CapsuleReadingKind.Elapsed => 1,
            CapsuleReadingKind.Countdown => -1,
            _ => 0,
        };
        _wingTicker.Text = text;
        if (before.Length != text.Length && _wings && !_notch)
        {
            Place(expanded: false);
        }
    }

    /// <summary>胶囊右边读数的字色：白 85%（mac 耳朵上的倒数）。</summary>
    private static Color WingInk => Color.FromArgb(217, 255, 255, 255);

    /// <summary>
    /// 胶囊右边的读数：12 号（mac 11 → 刻度 12）、数字等宽、变的那几位滚（TickerText，动画关着、减弱动态效果时整行直接换）。
    /// 字重中粗（mac `.semibold`，TickerText 的 fontWeight）。
    /// </summary>
    private TickerText NewWingTicker(Color color) => new(_notch ? 11 : 12, new SolidColorBrush(color), animated: true, direction: 1, Microsoft.UI.Text.FontWeights.SemiBold)
    {
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>停在胶囊上时排「停一下自动展开」（设置开着时，mac armHoverExpand）；on = false 或设置关着就取消。已经排着的不重排。</summary>
    private void ArmHoverExpand(bool on)
    {
        if (!on || !SettingsService.Current.IslandHoverExpands)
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

    /// <summary>到点：还鼓着、还是胶囊（没出提示）就展开最要紧的那个；停在正在播放的播放 / 暂停钮上不展开（mac armHoverExpand 的到点检查）。</summary>
    private void HoverExpand()
    {
        if (!_wings || !_peeking || FindVisible(_wingsId) is not { } activity || (activity.Media is not null && _onWingRight))
        {
            return;
        }

        ExpandActivity(activity);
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

    /// <summary>跳动条开 / 停（在播且速率 &gt; 0 才动；四根各自的快慢错开）。</summary>
    private void SetBars(bool moving) => MoveBars(_wingBars, ref _barsMoving, moving);

    private static StackPanel MakeBars()
    {
        var bars = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        for (var index = 0; index < 4; index++)
        {
            bars.Children.Add(new Rectangle { Width = 3, Height = 14, RadiusX = 1.5, RadiusY = 1.5 });
        }

        return bars;
    }

    private static void MoveBars(StackPanel bars, ref bool? was, bool moving)
    {
        if (was == moving)
        {
            return;
        }

        was = moving;
        var index = 0;
        foreach (var bar in bars.Children.OfType<Rectangle>())
        {
            if (moving)
            {
                Motion.Bounce(bar, 0.62 + index * 0.13, 0.3f);
            }
            else
            {
                Motion.Still(bar, 0.35f + index % 2 * 0.2f);
            }

            index++;
        }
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
        Place(expanded: _cardId is not null || (_hovered && !_wings), atCursor: lost);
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

        if (host._rehome is null)
        {
            host._rehome = host._window.DispatcherQueue.CreateTimer();
            host._rehome.IsRepeating = false;
            host._rehome.Tick += (timer, _) =>
            {
                host.Rehome();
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
        UnhideFromFullScreen();
        EndGlance();
        ReleaseKeyboard();
        ArmTuck(false);
        var shown = _visible || _wings;
        _wings = false;
        _peeking = false;
        _cardId = activity.Id;
        _turnedAt = Environment.TickCount64;
        _generation++;
        _pending = null;
        _progress = false;
        Breathe(false);
        _showingPin = false;
        _buttonsOut = false;
        _outside = false;
        _source = null;
        _origin = null;
        _mute = null;
        _visible = true;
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
            // mac：左右 20、上 12、下 14
            SetContent(_mediaPanel, new Thickness(20, 12, 20, 14));
            // 按钮跟着旧的那一块淡出，下次用到时重建（BuildButtons）
            _actions = Array.Empty<NoticeAction>();
            _mediaNextActivity.Visibility = more;
            FillMediaCard(media, activity.Title);
            AutomationProperties.SetName(_root, T("{0}，{1}", activity.Title, activity.Detail));
            return;
        }

        SetContent(_noticeLayout, _noticePadding);

        _actions = activity.Actions;
        BuildButtons();
        _title.Text = activity.Title;
        _detailLine = activity.Detail.ReplaceLineEndings(" ");
        _detail.Text = _detailLine;
        _detailFull.Text = activity.Detail;
        _detailFull.Foreground = DetailBrush;
        _progressBar.Visibility = Visibility.Collapsed;
        // 卡片前导：活动自己颜色的圆底 + 符号（mac Content.tint：亮的底上用深色，别的白）
        var plate = activity.Tint ?? Theme.AccentColor;
        var ink = AccentPalette.OnAccent(((uint)plate.R << 16) | ((uint)plate.G << 8) | plate.B) == 0xFFFFFFu
            ? Microsoft.UI.Colors.White
            : Color.FromArgb(217, 0, 0, 0);
        SetLeading(activity.Glyph, plate, ink, PlateGlyphSize);
        var reading = CapsuleActivities.Reading(activity.Reading, DateTime.UtcNow);
        _cardReading.Text = reading ?? string.Empty;
        _cardReading.Visibility = reading is null ? Visibility.Collapsed : Visibility.Visible;
        _nextActivity.Visibility = more;
        AutomationProperties.SetName(_root, activity.Title);
    }

    /// <summary>播放卡片：封面（没有就是音符）、歌名、第二行、进度（拖着时不动）、播放 / 暂停、上一首 / 下一首能不能按。</summary>
    private void FillMediaCard(CapsuleMedia media, string title)
    {
        var snapshot = media.Snapshot;
        var tint = media.Tint ?? Theme.AccentColor;
        _mediaCover.Show(
            media.Cover,
            new SolidColorBrush(Theme.Shot.HudStroke),
            media.Cover is null ? new FontIcon { Glyph = MusicGlyph, FontSize = 20, Foreground = new SolidColorBrush(tint) } : null);
        _mediaTitle.Text = title;
        _mediaByline.Text = MediaRules.Byline(snapshot);
        _mediaByline.Visibility = string.IsNullOrEmpty(_mediaByline.Text) ? Visibility.Collapsed : Visibility.Visible;
        Motion.SwapGlyph((FontIcon)_mediaToggle.Content, snapshot.IsPlaying ? Glyphs.Pause : Glyphs.Play);
        AutomationProperties.SetName(_mediaToggle, snapshot.IsPlaying ? T("暂停") : T("播放"));
        _mediaToggle.IsEnabled = snapshot.CanToggle;
        _mediaPrevious.IsEnabled = snapshot.CanPrevious;
        _mediaNext.IsEnabled = snapshot.CanNext;
        // 进度条填的颜色跟封面
        _mediaTrack.Paint(tint);
        foreach (var bar in _mediaBars.Children.OfType<Rectangle>())
        {
            bar.Fill = new SolidColorBrush(tint);
        }

        MoveBars(_mediaBars, ref _mediaBarsMoving, snapshot.IsPlaying && snapshot.Rate > 0);
        _mediaSlider.IsEnabled = MediaRules.SeekTarget(0, snapshot) is not null;
        LiftTrack();
        UpdateMediaProgress(snapshot, DateTime.UtcNow);
    }

    /// <summary>每秒推一次进度（拖着时不动）；没有进度的（直播）两边不写字。</summary>
    private void UpdateMediaProgress(MediaSnapshot snapshot, DateTime now)
    {
        if (_scrubbing)
        {
            return;
        }

        var duration = snapshot.Duration ?? 0;
        var position = MediaRules.Position(snapshot, now);
        _settingSlider = true;
        _mediaSlider.Maximum = Math.Max(duration, 1);
        _mediaSlider.Value = position is { } value && duration > 0 ? Math.Clamp(value, 0, duration) : 0;
        _settingSlider = false;
        _mediaTrack.Show(_mediaSlider.Value / _mediaSlider.Maximum, glides: true);
        _mediaElapsed.Text = position is { } at && duration > 0 ? MediaRules.Clock(at) : string.Empty;
        _mediaRemaining.Text = position is { } left && duration > 0 ? MediaRules.Remaining(left, duration) : string.Empty;
    }

    /// <summary>进度条变粗、露出圆点：能拖，而且指针在卡片上、正拖着或者键盘停在它上面（mac lifted）。</summary>
    private void LiftTrack() => _mediaTrack.Lift(
        _mediaSlider.IsEnabled && (_hovered || _scrubbing || _mediaSlider.FocusState == FocusState.Keyboard));

    private void ShowScrubTime(double seconds)
    {
        if (FindVisible(_cardId)?.Media?.Snapshot is { Duration: { } duration })
        {
            _mediaElapsed.Text = MediaRules.Clock(seconds);
            _mediaRemaining.Text = MediaRules.Remaining(seconds, duration);
        }
    }

    /// <summary>松开进度条：跳过去；指针已经不在卡片上了就照常开始计时合回胶囊。</summary>
    private void EndScrub()
    {
        if (!_scrubbing)
        {
            return;
        }

        _scrubbing = false;
        LiftTrack();
        SeekCard(_mediaSlider.Value);
        if (!_hovered && _cardId is not null)
        {
            StartHideTimer(1500);
        }
    }

    private void SeekCard(double seconds)
    {
        if (FindVisible(_cardId)?.Media is { } media)
        {
            media.Seek(seconds);
        }
    }

    private void SendCard(MediaCommand command)
    {
        _contentChangedAt = Environment.TickCount64;
        FindVisible(_cardId)?.Media?.Send(command);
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
        if (touchpad && !_scrubbing)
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
            if (delta < 0)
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
        _ = OpenFromRest(OnNotch(args.GetPosition(_root)));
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
        var top = _pin is null ? TopVisible() : null;
        var stays = top is not null || (_pin is null && WantsIdle);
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
        _pending = null;
        _actions = Array.Empty<NoticeAction>();
        _showingPin = false;
        _buttonsOut = false;
        _source = null;
        _origin = null;
        _mute = null;
        _cardId = null;
        _scrubbing = false;
        _wings = false;
        ShowWings(top, inPlace: shown);
        return true;
    }

    /// <summary>内容换回提示那一套（胶囊、卡片用过的东西收起）。</summary>
    private void RestoreNoticeView()
    {
        SetContent(_noticeLayout, _noticePadding);

        _cardReading.Visibility = Visibility.Collapsed;
        _nextActivity.Visibility = Visibility.Collapsed;
        SetBars(false);
        AutomationProperties.SetName(_root, T("{0} 提示", Paths.ProductName));
    }

    /// <summary>每秒一次：读数、进度往前走；胶囊上再看一眼全屏和屏幕在不在。</summary>
    private void OnActivityTick()
    {
        var now = DateTime.UtcNow;
        if (_wings)
        {
            if (FindVisible(_wingsId) is { Media: null } wings)
            {
                FillWingReading(wings, now);
            }

            FollowFullScreen();
            FollowLostScreen();
        }
        else if (_cardId is not null && FindVisible(_cardId) is { } card)
        {
            if (card.Media is { } media)
            {
                UpdateMediaProgress(media.Snapshot, now);
            }
            else if (CapsuleActivities.Reading(card.Reading, now) is { } reading)
            {
                _cardReading.Text = reading;
            }
        }
        else
        {
            _tick.Stop();
        }
    }

    /// <summary>收着的（空着、两边挂着东西）所在的屏上前台全屏就隐身，进行中的提示要「全屏时藏起来」开着；出了全屏再露（Core NoticeRules，同提示的口径）。</summary>
    private void FollowFullScreen()
    {
        var position = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        var hides = NoticeRules.HidesInFullScreen(_wings || SettingsService.Current.NoticeHidesInFullScreen, ForegroundBounds(),
            Displays.MonitorBoundsAt(position.X + size.Width / 2, position.Y + size.Height / 2), pinned: false);
        if (hides == _fullScreenHidden)
        {
            return;
        }

        _fullScreenHidden = hides;
        SetCloaked(hides);
    }

    private void UnhideFromFullScreen()
    {
        if (_fullScreenHidden)
        {
            _fullScreenHidden = false;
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
