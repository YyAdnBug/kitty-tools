// 录屏的修剪窗口（PLAN-v43 R225，mac 第七轮体检 N5 fcbd7975 Screenshot/VideoTrimWindow.swift + AVPlayerView 自带的修剪条）：视频卡、晾衣绳、截图历史里录屏的
// 「修剪…」打开。普通窗口（同截图历史窗口，任务栏有按钮），标题「修剪「文件名」」（不带扩展名）；深色，上面是播放器（MediaPlayerElement，按画面比例
// 缩进 800 × 500、不放大，能拉大，画面最小 520 × 260，TrimRules.PreviewSize），下面是修剪条：[▶] [胶片条：两头黄色的把手、中间是留下的一段、
// 外面压暗，白色的播放头] [开头 – 结尾] [取消] [修剪]。拖两头选首尾（画面跟着跳到那一帧），在条上点 / 拖是挪播放头；▶ 只在留下的那一段里放，
// 放到结尾停回开头；空格放 / 停，← → 一帧一帧挪播放头，Enter 修剪，Esc 取消。放着的时候播放头跟着屏幕刷新走（PLAN-v66；以前每 50 毫秒跳一下）。两头都没动、剩下的不到一帧时「修剪」是灰的（TrimRules.Kept，不导出一份一样的）。
// 修剪交给 TrimService（原文件旁边另存「… 修剪版」）。同一个文件再点只把开着的那扇拿到前面；开之前先读：文件不在了「文件已经不在了」，
// 打不开、没画面、时长 0「这段录屏打不开」，正在转 GIF / 压缩 / 修剪的那一段「这一段还没做完」，都不开窗口。
// 和 mac 不一样：修剪条是自己画的（Windows 没有系统的修剪控件），颜色照 mac 系统修剪条的黄。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.Media.Core;
using Windows.Media.Editing;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System;
using Windows.UI;

namespace KittyTools;

internal sealed class VideoTrimWindow : Window
{
    /// <summary>开着的修剪窗口，按文件认（同一个文件再点只拿到前面）。</summary>
    private static readonly Dictionary<string, VideoTrimWindow> Opened = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>藏起来以后、等系统收完窗口再真关的那一下（HideThenClose）。</summary>
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _closeTimer;

    /// <summary>内存探针：这一段正开着的那一扇。</summary>
    internal static Window? OpenedForProbe(string source) => Opened.GetValueOrDefault(source);

    /// <summary>修剪条那一排多高、胶片条多高、两头的把手多宽（DIP）。</summary>
    private const double BarHeight = 64;
    private const double StripHeight = 44;
    private const double HandleWidth = 12;

    /// <summary>胶片条上几张缩略图。</summary>
    private const int Frames = 10;

    /// <summary>修剪条两头和边框的黄（mac 系统修剪条）。</summary>
    private static readonly Color HandleColor = Color.FromArgb(255, 255, 204, 0);

    private readonly string _source;
    private readonly bool _showCard;
    private readonly MediaComposition _composition;
    private readonly double _duration;
    private readonly int _videoWidth;
    private readonly int _videoHeight;
    private readonly MediaPlayer _player = new() { AutoPlay = false, IsLoopingEnabled = false };
    private readonly Grid _frames = new() { IsHitTestVisible = false };
    private readonly Canvas _marks = new() { Background = new SolidColorBrush(Colors.Transparent) };
    private readonly Rectangle _shadeLeft = Shade();
    private readonly Rectangle _shadeRight = Shade();
    private readonly Border _frame;
    private readonly Border _handleLeft;
    private readonly Border _handleRight;
    private readonly Rectangle _playhead = new() { Width = 2, Height = StripHeight + 6, Fill = new SolidColorBrush(Colors.White), IsHitTestVisible = false };
    private readonly TextBlock _times = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(HudParts.Secondary) };
    private readonly Button _play;
    private readonly Button _trim;
    private readonly Button _cancel;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _tick;
    private double _start;
    private double _end;
    private Drag _drag;

    /// <summary>按下去的那一点离把手的线多远（拖着时一直保持）。</summary>
    private double _grab;

    /// <summary>正放着：播放头挂在屏幕刷新上。</summary>
    private bool _rolling;

    /// <summary>← → 一次挪多少（30 帧的录屏一帧；60 帧的是两帧）。</summary>
    private const double FrameSeconds = 1.0 / 30;

    private enum Drag
    {
        None,
        Start,
        End,
        Playhead,
    }

    private VideoTrimWindow(StorageFile file, string source, bool showCard, MediaComposition composition, double duration, int width, int height)
    {
        MemoryProbe.Watch(this);
        _source = source;
        _showCard = showCard;
        _composition = composition;
        _duration = duration;
        _videoWidth = width;
        _videoHeight = height;
        _end = duration;
        // 标题写不带扩展名的文件名（同 mac deletingPathExtension）
        Title = T("修剪「{0}」", System.IO.Path.GetFileNameWithoutExtension(source));
        SystemBackdrop = null;

        // ---- 播放器
        _player.Source = MediaSource.CreateFromStorageFile(file);
        var view = new MediaPlayerElement
        {
            AreTransportControlsEnabled = false,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        view.SetMediaPlayer(_player);
        AutomationProperties.SetName(view, T("画面"));

        // ---- 修剪条：[▶] [胶片条] [时间] [取消] [修剪]
        _play = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Play, FontSize = 14 },
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        HudParts.Describe(_play, T("播放"), T("播放"));
        _play.Click += (_, _) => TogglePlay();

        _frame = new Border
        {
            BorderBrush = new SolidColorBrush(HandleColor),
            BorderThickness = new Thickness(0, 3, 0, 3),
            Height = StripHeight,
            IsHitTestVisible = false,
        };
        _handleLeft = HandleBar(left: true);
        _handleRight = HandleBar(left: false);
        _marks.Children.Add(_shadeLeft);
        _marks.Children.Add(_shadeRight);
        _marks.Children.Add(_frame);
        _marks.Children.Add(_handleLeft);
        _marks.Children.Add(_handleRight);
        _marks.Children.Add(_playhead);
        _frames.Margin = new Thickness(HandleWidth, 3, HandleWidth, 3);
        for (var index = 0; index < Frames; index++)
        {
            _frames.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var strip = new Grid
        {
            Height = StripHeight,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(255, 40, 40, 40)),
            CornerRadius = new CornerRadius(6),
            Children = { _frames, _marks },
        };
        AutomationProperties.SetName(strip, T("修剪条：拖两头选留下的一段"));
        _marks.SizeChanged += (_, _) => Arrange();
        _marks.PointerPressed += OnPressed;
        _marks.PointerMoved += OnMoved;
        _marks.PointerReleased += (_, _) => _drag = Drag.None;
        _marks.PointerCaptureLost += (_, _) => _drag = Drag.None;

        _cancel = new Button { Content = T("取消"), MinWidth = 72, VerticalAlignment = VerticalAlignment.Center };
        _cancel.Click += (_, _) => HideThenClose();
        _trim = new Button
        {
            Content = T("修剪"),
            MinWidth = 72,
            Style = Theme.Style("AccentButtonStyle"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _trim.Click += (_, _) => Trim();
        var bar = new Grid { Height = BarHeight, Padding = new Thickness(12, 0, 12, 0), ColumnSpacing = 10 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Place(bar, _play, 0);
        Place(bar, strip, 1);
        Place(bar, _times, 2);
        Place(bar, _cancel, 3);
        Place(bar, _trim, 4);

        var root = new Grid
        {
            // 播放器的窗口一律深色（同 mac 的 AVPlayerView）
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Colors.Black),
        };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(view);
        var barBack = new Border { Background = new SolidColorBrush(Color.FromArgb(255, 30, 30, 30)), Child = bar };
        Grid.SetRow(barBack, 1);
        root.Children.Add(barBack);
        // 先于按钮收（复查 8）：窗口一打开焦点就在 ▶ 上，Enter、空格会被按钮自己吃掉——Enter 成了播放、不是修剪
        root.PreviewKeyDown += OnKeyDown;
        Content = root;

        // 窗口内容 = 画面（按比例缩进 800 × 500、不放大、不小于 520 × 260）+ 修剪条；能拉大，最小同 mac
        var (previewWidth, previewHeight) = TrimRules.PreviewSize(width, height);
        var scale = Displays.SystemScale;
        AppWindow.ResizeClient(new Windows.Graphics.SizeInt32(
            (int)Math.Round(previewWidth * scale), (int)Math.Round((previewHeight + BarHeight) * scale)));
        if (AppWindow.Presenter is OverlappedPresenter overlapped)
        {
            overlapped.PreferredMinimumWidth = (int)Math.Round(TrimRules.MinWidth * scale);
            overlapped.PreferredMinimumHeight = (int)Math.Round((TrimRules.MinHeight + BarHeight + 32) * scale);
        }

        // 摆在鼠标那块屏的正中（mac window.center()）：不摆的话每次在系统随手给的位置
        var work = Displays.AtCursor().Work;
        AppWindow.Move(new Windows.Graphics.PointInt32(
            work.Left + (work.Width - AppWindow.Size.Width) / 2, work.Top + (work.Height - AppWindow.Size.Height) / 2));

        AppWindow.SetIcon(Paths.AppIconFile);
        Theme.ApplyTitleBar(AppWindow);

        // 点 × / Alt+F4 也先藏起来再关（同截图历史窗口）：直接关时内容先拆掉，系统收窗口的那一下淡掉的是一整块白底
        _closeTimer = WindowRelease.CreateTimer(this, Close);
        _closeTimer.Interval = TimeSpan.FromMilliseconds(300);
        _closeTimer.IsRepeating = false;
        AppWindow.Closing += (_, args) =>
        {
            if (AppWindow.IsVisible)
            {
                args.Cancel = true;
                HideThenClose();
            }
        };
        _tick = WindowRelease.CreateTimer(this, Follow);
        _tick.Interval = TimeSpan.FromMilliseconds(50);
        _tick.IsRepeating = true;
        _tick.Start();
        WindowRelease.OnClosed(this, () =>
        {
            Forget();
            Roll(false);
            // 播放器先和画面分开再关：连着关的话两边互相拿着，窗口和播放器用的显存都放不掉
            view.SetMediaPlayer(null);
            _player.Source = null;
            _player.Dispose();
            _frames.Children.Clear();
            IdleReclaimer.Schedule();
        });
        Update();
        _ = FillFramesAsync();
    }

    private void HideThenClose()
    {
        // 藏着等关的这一会儿不算开着：又点一次「修剪」开一扇新的
        Forget();
        _player.Pause();
        AppWindow.Hide();
        _closeTimer.Start();
    }

    private void Forget()
    {
        if (Opened.GetValueOrDefault(_source) == this)
        {
            Opened.Remove(_source);
        }
    }

    /// <summary>拿到前面；最小化着的先还原（Activate 只在任务栏上闪一下）。</summary>
    private void Raise()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
    }

    /// <summary>
    /// 打开一段录屏的修剪窗口（已经开着就拿到前面）；读不出来的不开、说一声；正在转 GIF / 压缩 / 修剪的那一段说「这一段还没做完」、不开（同 mac）。
    /// showCard：从角落的视频卡、晾衣绳上打开的（修剪好了照「截完图放哪」多一张修剪版的卡）。
    /// </summary>
    public static async Task ShowAsync(string source, bool showCard = false)
    {
        if (Opened.TryGetValue(source, out var open))
        {
            open.Raise();
            return;
        }

        if (!File.Exists(source))
        {
            NoticeHost.ShowWith(T("文件已经不在了"), System.IO.Path.GetFileName(source), NoticeTone.Warning, Glyphs.MissingFolder, null);
            return;
        }

        if (VideoJobs.IsBusy(source))
        {
            NoticeHost.Show(T("这一段还没做完"), System.IO.Path.GetFileName(source), NoticeTone.Warning);
            return;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(source);
            var clip = await MediaClip.CreateFromFileAsync(file);
            var properties = clip.GetVideoEncodingProperties();
            var seconds = clip.OriginalDuration.TotalSeconds;
            if (!(seconds > 0) || properties.Width == 0 || properties.Height == 0)
            {
                throw new InvalidDataException();
            }

            // 读的这一会儿又点了一次：已经开出来的那扇拿到前面，不另开（同 mac VideoTrimWindow.open 读完再查一次）
            if (Opened.TryGetValue(source, out open))
            {
                open.Raise();
                return;
            }

            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var window = new VideoTrimWindow(file, source, showCard, composition, seconds, (int)properties.Width, (int)properties.Height);
            Opened[source] = window;
            window.Activate();
            Log.Info("video.trim-window");
        }
        catch (Exception ex)
        {
            Log.Warn($"video.trim-open-failed {ex.GetType().Name}");
            NoticeHost.Show(T("这段录屏打不开"), System.IO.Path.GetFileName(source), NoticeTone.Warning);
        }
    }

    /// <summary>
    /// 自检（测试档 `--trim-window=<文件>|<PNG>`）：真打开一次修剪窗口，等播放器和胶片条就位后抓这一扇窗口、记一行
    /// `video.trim-probe`（胶片条几张、播放器读到的画面多大），再关掉。查 Release AOT 下播放器和缩略图在不在。
    /// </summary>
    public static async Task ProbeAsync(string source, string png)
    {
        await ShowAsync(source);
        if (!Opened.TryGetValue(source, out var window))
        {
            Log.Warn("video.trim-probe not-opened");
            return;
        }

        await Task.Delay(4000);
        var session = window._player.PlaybackSession;
        Log.Info($"video.trim-probe frames={window._frames.Children.Count} state={session.PlaybackState} " +
                 $"natural={session.NaturalVideoWidth}x{session.NaturalVideoHeight} duration={session.NaturalDuration.TotalSeconds:0.00}");
        var saved = await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), png);
        Log.Info($"video.trim-probe shot={saved}");
        try
        {
            // 播放器和控件没先分开时，直接 Close 会抛 COMException；现在关掉时先分开（SetMediaPlayer(null)），不抛了，再抛就记一行
            window.Close();
        }
        catch (Exception ex)
        {
            Log.Warn($"video.trim-probe close-failed 0x{ex.HResult:X8}");
        }
    }

    private static Rectangle Shade() => new()
    {
        Height = StripHeight,
        Fill = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)),
        IsHitTestVisible = false,
    };

    /// <summary>一头的把手：黄色、外侧圆角，中间一道深色的竖线当抓手。</summary>
    private static Border HandleBar(bool left) => new()
    {
        Width = HandleWidth,
        Height = StripHeight,
        Background = new SolidColorBrush(HandleColor),
        CornerRadius = left ? new CornerRadius(6, 0, 0, 6) : new CornerRadius(0, 6, 6, 0),
        IsHitTestVisible = false,
        Child = new Rectangle
        {
            Width = 2,
            Height = 14,
            RadiusX = 1,
            RadiusY = 1,
            Fill = new SolidColorBrush(Color.FromArgb(200, 60, 45, 0)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    private static void Place(Grid grid, FrameworkElement element, int column)
    {
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }

    /// <summary>时刻 → 胶片条上的横坐标（两头留出把手的宽）。</summary>
    private double X(double seconds)
    {
        var inner = Math.Max(1, _marks.ActualWidth - 2 * HandleWidth);
        return HandleWidth + inner * Math.Clamp(seconds / _duration, 0, 1);
    }

    /// <summary>横坐标 → 时刻（夹进整段）。</summary>
    private double Seconds(double x)
    {
        var inner = Math.Max(1, _marks.ActualWidth - 2 * HandleWidth);
        return Math.Clamp((x - HandleWidth) / inner * _duration, 0, _duration);
    }

    /// <summary>按现在的首尾和播放头摆两头、边框、压暗、播放头。</summary>
    private void Arrange()
    {
        var width = _marks.ActualWidth;
        if (width <= 0)
        {
            return;
        }

        var left = X(_start);
        var right = X(_end);
        Canvas.SetLeft(_handleLeft, left - HandleWidth);
        Canvas.SetLeft(_handleRight, right);
        Canvas.SetLeft(_frame, left);
        _frame.Width = Math.Max(0, right - left);
        Canvas.SetLeft(_shadeLeft, 0);
        _shadeLeft.Width = Math.Max(0, left - HandleWidth);
        Canvas.SetLeft(_shadeRight, right + HandleWidth);
        _shadeRight.Width = Math.Max(0, width - right - HandleWidth);
        PlacePlayhead();
        Canvas.SetTop(_playhead, -3);
    }

    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        var x = e.GetCurrentPoint(_marks).Position.X;
        var left = X(_start) - HandleWidth / 2;
        var right = X(_end) + HandleWidth / 2;
        // 离哪头近抓哪头（两头挨在一起时按在左半边抓开头）；都不近就是挪播放头
        _drag = Math.Abs(x - left) <= HandleWidth && Math.Abs(x - left) <= Math.Abs(x - right) ? Drag.Start
            : Math.Abs(x - right) <= HandleWidth ? Drag.End
            : Drag.Playhead;
        // 按在把手的哪儿就一直是那儿：按住不动首尾不跳（系统的修剪条也是），拖多少挪多少
        _grab = _drag switch { Drag.Start => x - X(_start), Drag.End => x - X(_end), _ => 0 };
        _marks.CapturePointer(e.Pointer);
        Move(x);
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag != Drag.None)
        {
            Move(e.GetCurrentPoint(_marks).Position.X);
        }
    }

    /// <summary>拖着：开头不越过结尾（反过来也一样），画面跳到拖到的那一帧；挪播放头只在留下的那一段里。</summary>
    private void Move(double x)
    {
        var at = Seconds(x - _grab);
        switch (_drag)
        {
            case Drag.Start:
                _player.Pause();
                _start = Math.Min(at, _end);
                Seek(_start);
                break;
            case Drag.End:
                _player.Pause();
                _end = Math.Max(at, _start);
                Seek(_end);
                break;
            case Drag.Playhead:
                Seek(Math.Clamp(at, _start, _end));
                break;
        }

        Update();
    }

    private void Seek(double seconds) => _player.PlaybackSession.Position = TimeSpan.FromSeconds(seconds);

    /// <summary>▶ / ⏸：只在留下的那一段里放；在结尾（或段外）按 ▶ 从开头放。</summary>
    private void TogglePlay()
    {
        var session = _player.PlaybackSession;
        if (session.PlaybackState == MediaPlaybackState.Playing)
        {
            _player.Pause();
            return;
        }

        var at = session.Position.TotalSeconds;
        if (at < _start || at >= _end - 0.05)
        {
            Seek(_start);
        }

        _player.Play();
    }

    /// <summary>每 50 ms：播放头跟上；放到结尾停回开头；▶ / ⏸ 的样子。</summary>
    private void Follow()
    {
        var session = _player.PlaybackSession;
        var playing = session.PlaybackState == MediaPlaybackState.Playing;
        if (playing && session.Position.TotalSeconds >= _end)
        {
            _player.Pause();
            Seek(_start);
            playing = false;
        }

        Roll(playing);
        if (_play.Content is FontIcon icon)
        {
            var glyph = playing ? Glyphs.Pause : Glyphs.Play;
            if (icon.Glyph != glyph)
            {
                Motion.SwapGlyph(icon, glyph);
                HudParts.Describe(_play, playing ? T("暂停") : T("播放"), playing ? T("暂停") : T("播放"));
            }
        }

        Arrange();
    }

    /// <summary>放着的时候每一帧挪播放头，停下就不挂着。</summary>
    private void Roll(bool on)
    {
        if (on == _rolling)
        {
            return;
        }

        _rolling = on;
        if (on)
        {
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, object e) => PlacePlayhead();

    private void PlacePlayhead() => Canvas.SetLeft(_playhead, X(_player.PlaybackSession.Position.TotalSeconds) - 1);

    /// <summary>← →：停下来，播放头往前 / 往后挪一帧，不出留下的那一段。</summary>
    private void Step(int frames)
    {
        _player.Pause();
        Seek(Math.Clamp(_player.PlaybackSession.Position.TotalSeconds + frames * FrameSeconds, _start, _end));
        Arrange();
    }

    /// <summary>两边的时间、「修剪」能不能点。</summary>
    private void Update()
    {
        var kept = TrimRules.Kept(_start, _end, _duration);
        _trim.IsEnabled = kept is not null;
        _times.Text = $"{CapsuleActivities.Clock((long)Math.Floor(_start))} – {CapsuleActivities.Clock((long)Math.Ceiling(_end))}";
        AutomationProperties.SetName(_times, kept is { } range
            ? T("留下 {0}，存成「{1}」", CapsuleActivities.Clock((long)Math.Round(range.End - range.Start)), System.IO.Path.GetFileName(TrimRules.OutputPath(_source)))
            : T("拖黄色的两头选要留下的一段"));
        Arrange();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Tab 走到「取消」上按的：照按钮的来
        if (e.Key is VirtualKey.Enter or VirtualKey.Space && _cancel.FocusState == FocusState.Keyboard)
        {
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                HideThenClose();
                break;
            case VirtualKey.Enter:
                e.Handled = true;
                Trim();
                break;
            case VirtualKey.Space:
                e.Handled = true;
                TogglePlay();
                break;
            case VirtualKey.Left or VirtualKey.Right:
                e.Handled = true;
                Step(e.Key == VirtualKey.Left ? -1 : 1);
                break;
        }
    }

    /// <summary>胶片条：整段均匀取几张缩略图，按画面的比例取（不拉变形），一格里 UniformToFill。</summary>
    private async Task FillFramesAsync()
    {
        var scale = Displays.SystemScale;
        var height = Math.Max(1, (int)Math.Round((StripHeight - 6) * scale));
        var width = Math.Max(1, (int)Math.Round(height * (double)_videoWidth / _videoHeight));
        for (var index = 0; index < Frames; index++)
        {
            try
            {
                var at = TimeSpan.FromSeconds(_duration * (index + 0.5) / Frames);
                using var stream = await _composition.GetThumbnailAsync(at, width, height, VideoFramePrecision.NearestKeyFrame);
                var bitmap = new BitmapImage();
                await bitmap.SetSourceAsync(stream);
                var image = new Image { Source = bitmap, Stretch = Stretch.UniformToFill };
                Grid.SetColumn(image, index);
                _frames.Children.Add(image);
            }
            catch (Exception ex)
            {
                Log.Warn($"video.trim-frame {ex.GetType().Name}");
                return;
            }
        }
    }

    private void Trim()
    {
        if (TrimRules.Kept(_start, _end, _duration) is not { } range)
        {
            return;
        }

        HideThenClose();
        _ = TrimService.TrimAsync(_source, range.Start, range.End, _showCard);
    }
}
