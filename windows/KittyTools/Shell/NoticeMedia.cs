// 刘海岛上的正在播放（PLAN-v67，从 NoticeActivities.cs 挪出来；mac Shell/IslandMedia.swift、Island.swift 的 glance / endLyric / makeWay）：
// - 播放卡片：封面 52（点了切到放歌的程序）、歌名和「艺人 · 程序」、右上角的跳动条、歌词两行（设置里开了、这一首查到了才有）、进度条、
//   上一首 / 播放暂停 / 下一首（都用不了、又能跳的换成后退 / 前进 15 秒）、随机和循环靠两头（放歌的程序支持才有）。
// - 一瞥：换了歌从两边底下垂一行「♪ 歌名 · 艺人」，停一会儿自己收；停上去、点它都展开成播放卡片。
// - 歌词一直垂着（设置「歌词」选了「在刘海下面」）：同一条，一句换一句。它挡着刘海下面那一条，指针一碰到就收起让开，不展开卡片；
//   指针还在那一块时后面的几句也不出。什么时候换哪一句在 NowPlayingHost 里数。
// ponytail: mac 卡片上还有输出音量的滑杆和「音乐」的收藏按钮，没做（PLAN-v67 §2）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.Win32;

namespace KittyTools;

internal sealed unsafe partial class NoticeHost
{
    /// <summary>播放 / 暂停的符号多大、两边的多大（mac IslandTransport size 26、size − 5）。</summary>
    private const double PlaySize = 26;
    private const double SkipSize = 21;

    private const string ShuffleGlyph = "\uE8B1";
    private const string RepeatAllGlyph = "\uE8EE";
    private const string RepeatOneGlyph = "\uE8ED";

    private StackPanel _mediaPanel = null!;
    private Button _mediaOpen = null!;
    private MediaCover _mediaCover = null!;
    private MarqueeText _mediaTitle = null!;
    private MarqueeText _mediaByline = null!;
    private NoticeBars _mediaBars = null!;
    private Button _mediaNextActivity = null!;
    private StackPanel _mediaLyrics = null!;
    private NoticeLyricRow _mediaLine = null!;
    private NoticeLyricRow _mediaNextLine = null!;
    private Grid _mediaProgress = null!;
    private Slider _mediaSlider = null!;
    private MediaTrack _mediaTrack = null!;
    private TextBlock _mediaElapsed = null!;
    private TextBlock _mediaRemaining = null!;
    private MediaButton _mediaPrevious = null!;
    private MediaButton _mediaToggle = null!;
    private MediaButton _mediaNext = null!;
    private MediaMode _mediaShuffle = null!;
    private MediaMode _mediaRepeat = null!;

    /// <summary>卡片上现在是第几首：拖着进度条时换了歌，这一下作废（mac 按第几首认手势）。</summary>
    private int _mediaTrackNumber = -1;

    /// <summary>正在拖进度条：拖着时不往回写位置、不到点合回胶囊；程序自己改位置时 ValueChanged 不当成拖。</summary>
    private bool _scrubbing;
    private bool _settingSlider;

    /// <summary>卡片上的歌词什么时候换下一句。</summary>
    private DispatcherQueueTimer? _lyricTurn;

    /// <summary>中间三个里的一个：平时是符号，两边那两个在只能跳的源上换成后退 / 前进 15 秒。</summary>
    private sealed record MediaButton(Button Button, FontIcon Icon, FrameworkElement? Jump);

    /// <summary>随机 / 循环：符号，开着时底下一个小圆点。</summary>
    private sealed record MediaMode(Button Button, FontIcon Icon, Ellipse Dot);

    /// <summary>正在播放的卡片（mac IslandMediaCard，360 宽，左右 20、上 12、下 14，各段之间 12）。</summary>
    private void BuildMediaCard()
    {
        _mediaCover = new MediaCover(52);
        _mediaOpen = PlainButton(_mediaCover, string.Empty, 52, 52, () =>
        {
            if (FindVisible(_cardId)?.Media?.Open is { } open && IsSettled)
            {
                // 同岛上别的打开类按钮：先收卡片再切过去
                Run(new NoticeAction(string.Empty, open));
            }
        });
        // 放不下的来回滚（mac IslandMarquee）；艺人 · 程序那一行 white 0.55
        _mediaTitle = new MarqueeText(Theme.FontSize("Kitty.FontSize.Reading"), Microsoft.UI.Text.FontWeights.SemiBold, new SolidColorBrush(IslandTitle));
        _mediaByline = new MarqueeText(Theme.FontSize("Kitty.FontSize.Subtitle"), Microsoft.UI.Text.FontWeights.Normal, new SolidColorBrush(IslandDetail));
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
        texts.Children.Add(_mediaTitle);
        texts.Children.Add(_mediaByline);
        // 右上角的跳动条：在封面那么高的框里靠上、往下让 4
        _mediaBars = new NoticeBars { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        _mediaNextActivity = MakeIconButton(Glyphs.ChevronDown, T("下一个活动"), () => TurnActivity(1));
        _mediaNextActivity.Margin = new Thickness(4, 0, 0, 0);
        var top = new Grid();
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
        {
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        Grid.SetColumn(texts, 1);
        Grid.SetColumn(_mediaBars, 2);
        Grid.SetColumn(_mediaNextActivity, 3);
        top.Children.Add(_mediaOpen);
        top.Children.Add(texts);
        top.Children.Add(_mediaBars);
        top.Children.Add(_mediaNextActivity);

        // 歌词：正在唱的一句 + 下一句（暗着），高定死 36，换句时卡片不跳
        _mediaLine = new NoticeLyricRow(Theme.FontSize("Kitty.FontSize.Body"), Microsoft.UI.Text.FontWeights.SemiBold) { Height = 19 };
        _mediaNextLine = new NoticeLyricRow(Theme.FontSize("Kitty.FontSize.Subtitle"), Microsoft.UI.Text.FontWeights.Normal) { Height = 17 };
        AutomationProperties.SetAccessibilityView(_mediaNextLine, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        _mediaLyrics = new StackPanel { Height = 36, Visibility = Visibility.Collapsed, Children = { _mediaLine, _mediaNextLine } };
        AutomationProperties.SetName(_mediaLyrics, T("歌词"));

        BuildMediaProgress();

        _mediaPrevious = TransportButton(PreviousGlyph, T("上一首"), SkipSize, () => SkipCard(MediaCommand.Previous, -15), jump: -1);
        _mediaToggle = TransportButton(Glyphs.Play, T("播放"), PlaySize, () => SendCard(MediaCommand.Toggle));
        _mediaNext = TransportButton(NextGlyph, T("下一首"), SkipSize, () => SkipCard(MediaCommand.Next, 15), jump: 1);
        var transport = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = PlaySize,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { _mediaPrevious.Button, _mediaToggle.Button, _mediaNext.Button },
        };
        _mediaShuffle = ModeButton(ShuffleGlyph, T("随机播放"), HorizontalAlignment.Left, MediaCommand.Shuffle);
        _mediaRepeat = ModeButton(RepeatAllGlyph, T("循环播放"), HorizontalAlignment.Right, MediaCommand.Repeat);
        var controls = new Grid { Children = { transport, _mediaShuffle.Button, _mediaRepeat.Button } };

        // 宽是卡片里面那一块（mac .frame(width: 360) 在内边距外面：减掉左右 20）
        _mediaPanel = new StackPanel { Width = MediaCardWidth - 40, Spacing = 12, Children = { top, _mediaLyrics, _mediaProgress, controls } };
        _mediaPanel.Unloaded += (_, _) =>
        {
            if (!_mediaPanel.IsLoaded)
            {
                _lyricTurn?.Stop();
            }
        };
    }

    /// <summary>进度那一行：已播 · 细条 · 还剩多久。画出来的是 MediaTrack，Slider 透明地盖在上面接鼠标、键盘和读屏。</summary>
    private void BuildMediaProgress()
    {
        _mediaElapsed = TimeLabel();
        _mediaRemaining = TimeLabel();
        _mediaSlider = new Slider { Minimum = 0, Maximum = 1, StepFrequency = 1, IsThumbToolTipEnabled = false };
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
                if (IslandRules.HitsEnd(args.OldValue, args.NewValue, _mediaSlider.Maximum))
                {
                    Haptics.Tap(HapticWave.Collide);
                }

                ShowScrubTime(args.NewValue);
            }
            else
            {
                // 按下那一刻 Slider 自己先改值、我们才听到按下：晚一拍再看是不是拖着，免得按下跳一次、松手又跳一次。键盘、读屏调的照跳
                var seconds = args.NewValue;
                _ = _window.DispatcherQueue.TryEnqueue(() =>
                {
                    if (!_scrubbing)
                    {
                        SeekCard(seconds);
                    }
                });
            }
        };
        _mediaProgress = new Grid();
        _mediaProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _mediaProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _mediaProgress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_mediaTrack, 1);
        Grid.SetColumn(_mediaRemaining, 2);
        _mediaProgress.Children.Add(_mediaElapsed);
        _mediaProgress.Children.Add(_mediaTrack);
        _mediaProgress.Children.Add(_mediaRemaining);

        static TextBlock TimeLabel() => new()
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(White(128)),
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>岛上没有底的按钮（mac IslandButtonStyle）：悬停不变样，按下缩一点、淡一点；不能点的淡到三成。</summary>
    private static Button PlainButton(UIElement content, string name, double width, double height, Action click)
    {
        var button = new Button
        {
            Content = content,
            Width = width,
            Height = height,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
        };
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed", "Disabled" })
        {
            button.Resources["ButtonBackground" + state] = clear;
            button.Resources["ButtonBorderBrush" + state] = clear;
            button.Resources["ButtonForeground" + state] = new SolidColorBrush(White(state == "Disabled" ? (byte)76 : (byte)242));
        }

        AutomationProperties.SetName(button, name);
        IslandPress(button);
        button.Click += (_, _) => click();
        return button;
    }

    private static MediaButton TransportButton(string glyph, string name, double size, Action click, int jump = 0)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = size };
        FrameworkElement? turn = null;
        if (jump != 0)
        {
            // 后退 / 前进 15 秒：一圈箭头里面写着 15（系统图标字体里只有退 10、进 30 的）
            turn = new Grid
            {
                Visibility = Visibility.Collapsed,
                Children =
                {
                    new FontIcon
                    {
                        Glyph = Glyphs.Refresh,
                        FontSize = size + 3,
                        RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
                        RenderTransform = new ScaleTransform { ScaleX = jump },
                    },
                    new TextBlock
                    {
                        Text = "15",
                        FontSize = 8,
                        FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                        Foreground = new SolidColorBrush(White(242)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
        }

        var content = new Grid { Children = { icon } };
        if (turn is not null)
        {
            content.Children.Add(turn);
        }

        return new MediaButton(PlainButton(content, name, size + 14, size + 10, click), icon, turn);
    }

    /// <summary>随机 / 循环：14 号的符号贴着卡片内容的边，开着时底下一个 3 的圆点。点了不自己变：等放歌的程序报回来。</summary>
    private MediaMode ModeButton(string glyph, string name, HorizontalAlignment side, MediaCommand command)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = Theme.FontSize("Kitty.FontSize.Reading"), VerticalAlignment = VerticalAlignment.Center };
        var dot = new Ellipse { Width = 3, Height = 3, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 4) };
        var content = new Grid { HorizontalAlignment = side, Children = { icon, dot } };
        var button = PlainButton(content, name, 36, PlaySize + 10, () => SendCard(command));
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        button.HorizontalAlignment = side;
        button.Visibility = Visibility.Collapsed;
        return new MediaMode(button, icon, dot);
    }

    /// <summary>播放卡片上的东西跟上这一份：封面、歌名、第二行、歌词、进度（拖着时不动）、按钮能不能按。</summary>
    private void FillMediaCard(CapsuleMedia media)
    {
        var snapshot = media.Snapshot;
        var tint = media.Tint ?? Theme.AccentColor;
        if (_scrubbing && media.Track != _mediaTrackNumber)
        {
            // 拖到一半换了歌：这一下作废，不然松手会按新歌的时长把新歌跳到中间
            _scrubbing = false;
            _mediaSlider.ReleasePointerCaptures();
        }

        _mediaTrackNumber = media.Track;
        _mediaCover.Show(media);
        _mediaOpen.IsHitTestVisible = media.Open is not null;
        AutomationProperties.SetName(_mediaOpen, T("切到{0}", snapshot.App ?? string.Empty));
        _mediaTitle.Text = snapshot.Title;
        _mediaByline.Text = MediaRules.Byline(snapshot);
        _mediaByline.Visibility = string.IsNullOrEmpty(_mediaByline.Text) ? Visibility.Collapsed : Visibility.Visible;
        Motion.SwapGlyph(_mediaToggle.Icon, snapshot.IsPlaying ? Glyphs.Pause : Glyphs.Play);
        AutomationProperties.SetName(_mediaToggle.Button, snapshot.IsPlaying ? T("暂停") : T("播放"));
        _mediaToggle.Button.IsEnabled = snapshot.CanToggle;

        var jumps = MediaRules.UsesJumps(snapshot);
        ShowJump(_mediaPrevious, jumps, snapshot.CanPrevious, jumps ? T("后退 15 秒") : T("上一首"));
        ShowJump(_mediaNext, jumps, snapshot.CanNext, jumps ? T("前进 15 秒") : T("下一首"));
        ShowMode(_mediaShuffle, snapshot.Shuffle is not null, snapshot.Shuffle == true, ShuffleGlyph,
            snapshot.Shuffle == true ? T("开") : T("关"));
        ShowMode(_mediaRepeat, snapshot.Repeat is not null, snapshot.Repeat is MediaRepeat.List or MediaRepeat.Track,
            snapshot.Repeat == MediaRepeat.Track ? RepeatOneGlyph : RepeatAllGlyph, snapshot.Repeat switch
            {
                MediaRepeat.Track => T("单曲循环"),
                MediaRepeat.List => T("列表循环"),
                _ => T("关"),
            });

        // 进度条填的颜色、跳动条跟封面
        _mediaTrack.Paint(tint);
        _mediaBars.Show(snapshot.IsPlaying && snapshot.Rate > 0, shown: true, tint);
        _mediaSlider.IsEnabled = MediaRules.SeekTarget(0, snapshot) is not null;
        LiftTrack();
        ShowCardLyrics(media);
        UpdateMediaProgress(snapshot, DateTime.UtcNow);

        static void ShowJump(MediaButton button, bool jumps, bool enabled, string name)
        {
            button.Icon.Visibility = jumps ? Visibility.Collapsed : Visibility.Visible;
            button.Jump!.Visibility = jumps ? Visibility.Visible : Visibility.Collapsed;
            button.Button.IsEnabled = jumps || enabled;
            AutomationProperties.SetName(button.Button, name);
        }

        void ShowMode(MediaMode mode, bool shown, bool on, string glyph, string status)
        {
            mode.Button.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            Motion.SwapGlyph(mode.Icon, glyph);
            mode.Icon.Foreground = new SolidColorBrush(on ? tint : White(115));
            mode.Dot.Fill = new SolidColorBrush(tint);
            mode.Dot.Opacity = on ? 1 : 0;
            AutomationProperties.SetItemStatus(mode.Button, status);
        }
    }

    /// <summary>每秒推一次进度（拖着时不动）；没有时长、没有进度的（直播）整行不画。</summary>
    private void UpdateMediaProgress(MediaSnapshot snapshot, DateTime now)
    {
        var duration = snapshot.Duration ?? 0;
        _mediaProgress.Visibility = duration > 0 && snapshot.Elapsed is not null ? Visibility.Visible : Visibility.Collapsed;
        if (_scrubbing || duration <= 0 || MediaRules.Position(snapshot, now) is not { } position)
        {
            return;
        }

        _settingSlider = true;
        _mediaSlider.Maximum = Math.Max(duration, 1);
        // 键盘、读屏调一下：时长的 5%、至少 5 秒（mac seekStep）
        _mediaSlider.SmallChange = _mediaSlider.LargeChange = Math.Max(duration * 0.05, 5);
        _mediaSlider.Value = Math.Clamp(position, 0, duration);
        _settingSlider = false;
        _mediaTrack.Show(_mediaSlider.Value / _mediaSlider.Maximum, glides: true);
        _mediaElapsed.Text = MediaRules.Clock(position);
        _mediaRemaining.Text = MediaRules.Remaining(position, duration);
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

    private void SeekCard(double seconds) => FindVisible(_cardId)?.Media?.Seek(seconds);

    private void SendCard(MediaCommand command) => FindVisible(_cardId)?.Media?.Send(command);

    /// <summary>两边那两个：平时切歌，只能跳的源从此刻的位置挪几秒。</summary>
    private void SkipCard(MediaCommand command, double seconds)
    {
        if (FindVisible(_cardId)?.Media is not { } media)
        {
            return;
        }

        if (MediaRules.UsesJumps(media.Snapshot))
        {
            media.Seek((MediaRules.Position(media.Snapshot, DateTime.UtcNow) ?? 0) + seconds);
        }
        else
        {
            media.Send(command);
        }
    }

    /// <summary>卡片上的歌词：这一句和下一句，到下一句开始的那一刻再来一次。前奏、间奏是一个音符。</summary>
    private void ShowCardLyrics(CapsuleMedia media)
    {
        _lyricTurn?.Stop();
        var lines = media.Lyrics;
        _mediaLyrics.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (lines.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var index = IslandLyrics.Index(lines, MediaRules.Position(media.Snapshot, now) ?? 0);
        var line = index >= 0 ? lines[index].Text : string.Empty;
        _mediaLine.Show(line.Length == 0 ? "♪" : line, line.Length == 0 ? White(102) : IslandTitle);
        _mediaNextLine.Show(index + 1 < lines.Count ? lines[index + 1].Text : string.Empty, White(102));
        if (IslandLyrics.UntilNext(lines, media.Snapshot, now) is not { } rest)
        {
            return;
        }

        if (_lyricTurn is null)
        {
            _lyricTurn = _window.DispatcherQueue.CreateTimer();
            _lyricTurn.IsRepeating = false;
            _lyricTurn.Tick += (_, _) =>
            {
                if (ReferenceEquals(_content.Child, _mediaPanel) && FindVisible(_cardId)?.Media is { } playing)
                {
                    ShowCardLyrics(playing);
                }
            };
        }

        _lyricTurn.Interval = TimeSpan.FromSeconds(Math.Max(rest, 0.05));
        _lyricTurn.Start();
    }

    // ---- 一瞥：从两边底下垂一行（换了歌、歌词）

    private bool _glance;

    /// <summary>垂着的是一句歌词（指针一碰就让开），不是换歌时的歌名。</summary>
    private bool _glanceIsLyric;
    private string? _glanceText;

    /// <summary>歌词让开时它占着的那一块（屏幕像素）：指针还在里面就不再垂下一句。</summary>
    private Windows.Graphics.RectInt32? _givenWay;
    private DispatcherQueueTimer? _glanceTimer;
    private Grid _glanceRow = null!;

    private void BuildGlance() => _glanceRow = new Grid { Height = IslandRules.GlanceHeight, Visibility = Visibility.Collapsed };

    /// <summary>「♪ 歌名 · 艺人」：居中，放不下先截艺人、再截歌名。</summary>
    private StackPanel GlanceLine(string title, string? artist)
    {
        var size = Theme.FontSize("Kitty.FontSize.Subtitle");
        // 和两边那一条一样宽、左右各让 14；音符和两处间隔另算
        const double room = IslandRules.NotchWidth + IslandRules.GlanceExtraWidth - 28 - 16;
        var wide = Math.Min(TextWidth(title, size, semibold: true) + 1, room);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new FontIcon { Glyph = MusicGlyph, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new SolidColorBrush(IslandDetail) });
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = size,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(IslandTitle),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = room,
        });
        if (artist is { Length: > 0 } && room - wide - 5 >= 24)
        {
            row.Children.Add(new TextBlock
            {
                Text = "· " + artist,
                FontSize = size,
                Foreground = new SolidColorBrush(IslandDetail),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = room - wide - 5,
            });
        }

        return row;
    }

    /// <summary>
    /// 正在播放换了一首：它正露在两边、没停在上面、指针也在这块屏上时垂一行歌名（不念、不进最近的提示）。算不算换歌由 NowPlayingHost 认。
    /// </summary>
    internal static void PeekTrack(string title, string? artist)
    {
        if (_current is { } host && Displays.AtCursor() == Displays.AtWindow(host._hwnd))
        {
            var was = host._glance;
            if (host.ShowGlance(title, artist, stay: null) && !was)
            {
                host.Place(expanded: false);
            }
        }
    }

    /// <summary>垂一行；已经垂着就原地换（旧的退、新的来，形体不动）。stay：歌词停多久；null = 歌名，照提示停多久。</summary>
    private bool ShowGlance(string title, string? artist, double? stay)
    {
        if (!_notch || !_wings || !_onScreen || _peeking || _fullScreenHidden || _echo || FindVisible(_wingsId)?.Media is null)
        {
            return false;
        }

        var text = title + "\n" + artist;
        if (!_glance || text != _glanceText)
        {
            DropGlanceLine();
            // 只糊垂下来的那一条，两边的封面、跳动条不动
            _haze.Play(GlanceArea, leaves: _glance, Motion.IslandEmergeHaze, IslandHaze.Content);
            var line = GlanceLine(title, artist);
            _glanceRow.Children.Add(line);
            _glanceRow.Visibility = Visibility.Visible;
            // 顶边正中不动：这一行宽 252、中线就在它自己中间
            Motion.IslandEmerge(line, 0, 0);
            line.SizeChanged += (_, args) =>
                ElementCompositionPreview.GetElementVisual(line).CenterPoint = new System.Numerics.Vector3((float)(args.NewSize.Width / 2), 0, 0);
        }

        (_glance, _glanceIsLyric, _glanceText) = (true, stay is not null, text);
        PlaceSecond();
        if (_glanceTimer is null)
        {
            _glanceTimer = _window.DispatcherQueue.CreateTimer();
            _glanceTimer.IsRepeating = false;
            _glanceTimer.Tick += (_, _) => RetractGlance();
        }

        _glanceTimer.Stop();
        _glanceTimer.Interval = TimeSpan.FromSeconds(stay ?? NoticeRules.Seconds(false, false, false,
            hasDetail: !string.IsNullOrEmpty(artist), hasActions: false, length: SettingsService.Current.NoticeLength));
        _glanceTimer.Start();
        return true;
    }

    private Windows.Foundation.Rect GlanceArea => new(0, StageTop + IslandRules.NotchHeight, StageWidth, IslandRules.GlanceHeight);

    /// <summary>垂着的那一行退场：0.18 秒淡掉，之后拿走。</summary>
    private void DropGlanceLine()
    {
        foreach (var old in _glanceRow.Children.OfType<StackPanel>().Where(row => row.Tag is null).ToList())
        {
            // 正在退的记一下，别退两遍
            old.Tag = "leaving";
            Motion.IslandLeave(old, old.ActualWidth / 2, 0);
            var gone = _window.DispatcherQueue.CreateTimer();
            gone.IsRepeating = false;
            gone.Interval = TimeSpan.FromSeconds(Motion.IslandLeaveSeconds + 0.03);
            gone.Tick += (_, _) => _glanceRow.Children.Remove(old);
            gone.Start();
        }
    }

    /// <summary>不垂了（形体由调用方接着摆）。返回刚才垂没垂着。</summary>
    private bool EndGlance()
    {
        if (!_glance)
        {
            return false;
        }

        _glance = _glanceIsLyric = false;
        _glanceText = null;
        _glanceTimer?.Stop();
        DropGlanceLine();
        _haze.Play(GlanceArea, leaves: true, comes: null, IslandHaze.Content);
        PlaceSecond();
        return true;
    }

    /// <summary>收回两边那一条。</summary>
    private void RetractGlance()
    {
        if (EndGlance() && _wings)
        {
            Place(expanded: false, curve: MotionCurve.Retract);
        }
    }

    /// <summary>唱到这一句：垂着的换成它，还是这一句就只接着停。line 是 null / 空的（间奏、暂停、没词、锁屏了）：垂着的那一句收起。</summary>
    internal static void SingLine(string? line, double stay)
    {
        if (_current is not { } host)
        {
            return;
        }

        if (string.IsNullOrEmpty(line))
        {
            if (host._glanceIsLyric)
            {
                host.RetractGlance();
            }

            return;
        }

        if (host._givenWay is { } way)
        {
            PInvoke.GetCursorPos(out var cursor);
            if (cursor.X >= way.X && cursor.X < way.X + way.Width && cursor.Y >= way.Y && cursor.Y < way.Y + way.Height)
            {
                return;
            }

            host._givenWay = null;
        }

        var was = host._glance;
        if (host.ShowGlance(line, null, stay) && !was)
        {
            host.Place(expanded: false);
        }
    }

    /// <summary>指针碰到了垂着的歌词：收起让开（底下多半是浏览器的标签），停在刘海、两边上照旧鼓起、展开。是它才收，返回收没收。</summary>
    private bool MakeWay()
    {
        if (!_glance || !_glanceIsLyric)
        {
            return false;
        }

        var scale = _root.XamlRoot?.RasterizationScale ?? 1;
        var origin = _window.AppWindow.Position;
        _givenWay = new Windows.Graphics.RectInt32(
            origin.X + (int)(_form.X * scale), origin.Y + (int)(_form.Y * scale), (int)(_form.Width * scale), (int)(_form.Height * scale));
        RetractGlance();
        return true;
    }
}

/// <summary>一行字，换了就淡变（mac contentTransition(.opacity)，settle）；放不下先缩到八成、再截断。</summary>
internal sealed partial class NoticeLyricRow : Grid
{
    private readonly double _size;
    private readonly Windows.UI.Text.FontWeight _weight;
    private TextBlock? _line;
    private string _text = string.Empty;

    public NoticeLyricRow(double size, Windows.UI.Text.FontWeight weight)
    {
        (_size, _weight) = (size, weight);
        SizeChanged += (_, _) => Fit();
    }

    public void Show(string text, Color ink)
    {
        if (_line is not null && _text == text)
        {
            return;
        }

        _text = text;
        var seconds = MotionCurves.Of(MotionCurve.Settle)!.Value.Duration;
        var changes = IsLoaded && !Motion.Reduced;
        while (Children.Count > 1)
        {
            Children.RemoveAt(0);
        }

        if (changes && _line is { } old)
        {
            Motion.IslandDim(old, 0f, seconds);
        }
        else
        {
            Children.Clear();
        }

        _line = new TextBlock
        {
            Text = text,
            FontSize = _size,
            FontWeight = _weight,
            Foreground = new SolidColorBrush(ink),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Children.Add(_line);
        Fit();
        if (changes)
        {
            Motion.FadeIn(_line, seconds);
        }
    }

    private void Fit()
    {
        if (_line is not { } line || ActualWidth <= 0 || _text.Length == 0)
        {
            return;
        }

        line.FontSize = _size;
        line.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        if (line.DesiredSize.Width > ActualWidth)
        {
            line.FontSize = _size * Math.Max(ActualWidth / line.DesiredSize.Width, 0.8);
        }
    }
}
