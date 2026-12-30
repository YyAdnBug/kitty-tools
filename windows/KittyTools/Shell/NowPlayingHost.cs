// 顶部胶囊上的「正在播放」（PLAN-v34 D3，mac 刘海岛的正在播放：Shell/NowPlaying.swift，35a5d184 / 700f046f / c6af22d6 / 27a1bdfa）。
// 读系统的媒体会话：Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager（音量浮层里那块「正在播放」用的同一套，桌面程序直接能用，
// 不要包身份、不弹授权）。只认「当前会话」（系统挑的那一个，同音量浮层）。
// - 开着（设置 › 通用「顶部胶囊」的「正在播放」，默认关同 mac）才连；关掉就退订、活动收掉。
// - 系统的事件在别的线程来：一律投回 UI 线程再读（读的过程中又来了就读完再读一遍，不叠着读）。
// - 快照 → 一个活动（Core CapsuleActivityKind.Media，类别最低）：在播时上胶囊（封面 + 跳动条）；从在播变成暂停后胶囊上再留 30 秒，之后只在卡片里轮得到；
//   会话没了（程序关了）活动结束。歌名、艺人不进日志。
// - 封面：会话的缩略图流读成字节（最多 4 MB），一份解成 104 宽给胶囊和卡片用，一份缩成 24 × 24 数主色（Core MediaRules.Dominant，同 mac ArtworkTint）；
//   同一首（标题 + 艺人 + 专辑）不重复解。颜色跟 设置「跳动条和进度条的颜色」（封面 / 强调色 / 白，mac islandMediaColor）。
// - 按钮和进度条：TryTogglePlayPauseAsync / TrySkipPreviousAsync / TrySkipNextAsync / TryChangePlaybackPositionAsync；跳过之后 2 秒内先顶着跳到的位置
//   （Core MediaRules.Holding，同 mac：播放器报回来之前进度条不闪回去）。
// ponytail: 不做 mac 的换歌时垂下一小条歌名、±15 秒、随机 / 循环、收藏、「正在用放歌的程序时不显示」；有人要再加。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class NowPlayingHost
{
    public const string ActivityId = "nowPlaying";

    /// <summary>封面最多读这么大（mac 的服务也是 1 MB 上下就不要；系统给的缩略图一般几十 KB）。</summary>
    private const ulong MaxCoverBytes = 4 << 20;

    private static GlobalSystemMediaTransportControlsSessionManager? _manager;
    private static GlobalSystemMediaTransportControlsSession? _session;
    private static DispatcherQueue? _queue;
    private static bool _on;
    private static int _generation;
    private static bool _reading;
    private static bool _again;

    /// <summary>会话报的最近一份（收拾过的）；没有在播的是 null。</summary>
    private static MediaSnapshot? _snapshot;

    /// <summary>这一首的时间轴从哪开始（跳的时候加回去；一般是 0）。</summary>
    private static TimeSpan _startTime;

    private static MediaHold? _hold;
    private static DispatcherQueueTimer? _holdExpiry;

    /// <summary>从在播变成暂停的那一刻（一打开就暂停着的是 null：不上胶囊）。</summary>
    private static DateTime? _pausedSince;
    private static DispatcherQueueTimer? _linger;

    /// <summary>解好的封面和主色（0xRRGGBB），按这一首认。</summary>
    private static (string Key, ImageSource? Image, uint? Tint)? _cover;
    private static string? _coverKey;

    /// <summary>照设置起 / 停（启动时、设置变了时）；开着没变就按新颜色重画一次。</summary>
    public static void Apply()
    {
        var settings = SettingsService.Current;
        var wanted = settings.CapsuleNowPlaying && Features.IsOn(Feature.Island);
        if (wanted == _on)
        {
            if (_on)
            {
                Render();
            }

            return;
        }

        if (wanted)
        {
            _ = StartAsync();
        }
        else
        {
            Stop();
        }
    }

    private static async Task StartAsync()
    {
        _on = true;
        var generation = ++_generation;
        _queue = DispatcherQueue.GetForCurrentThread();
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (generation != _generation)
            {
                return;
            }

            _manager = manager;
            manager.CurrentSessionChanged += OnCurrentSessionChanged;
            Attach(manager.GetCurrentSession());
            Refresh();
            Log.Info("nowplaying.started");
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.start-failed {ex.GetType().Name}");
        }
    }

    private static void Stop()
    {
        _on = false;
        _generation++;
        if (_manager is { } manager)
        {
            manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }

        _manager = null;
        Attach(null);
        _snapshot = null;
        _cover = null;
        _coverKey = null;
        _hold = null;
        _pausedSince = null;
        _linger?.Stop();
        _holdExpiry?.Stop();
        NoticeHost.EndActivity(ActivityId);
    }

    /// <summary>换会话：旧的退订、新的订上三样变化。</summary>
    private static void Attach(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_session is { } old)
        {
            old.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            old.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            old.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }

        _session = session;
        _hold = null;
        if (session is not null)
        {
            session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            session.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
        }
    }

    // 系统的事件在别的线程：投回 UI 线程
    private static void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        => _queue?.TryEnqueue(() =>
        {
            if (_on && ReferenceEquals(sender, _manager))
            {
                Attach(sender.GetCurrentSession());
                Refresh();
            }
        });

    private static void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        => _queue?.TryEnqueue(Refresh);

    private static void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        => _queue?.TryEnqueue(Refresh);

    private static void OnTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        => _queue?.TryEnqueue(Refresh);

    /// <summary>读一遍（读着又来了就读完再读一遍）。只在 UI 线程调。</summary>
    private static void Refresh()
    {
        if (!_on)
        {
            return;
        }

        if (_reading)
        {
            _again = true;
            return;
        }

        _ = ReadLoopAsync();
    }

    private static async Task ReadLoopAsync()
    {
        _reading = true;
        try
        {
            do
            {
                _again = false;
                await ReadAsync();
            }
            while (_again && _on);
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.read-failed {ex.GetType().Name}");
        }
        finally
        {
            _reading = false;
        }
    }

    private static async Task ReadAsync()
    {
        var generation = _generation;
        var session = _session;
        if (session is null)
        {
            _snapshot = null;
            Render();
            return;
        }

        var properties = await session.TryGetMediaPropertiesAsync();
        if (generation != _generation || !ReferenceEquals(session, _session))
        {
            return;
        }

        var playback = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();
        var duration = (timeline.EndTime - timeline.StartTime).TotalSeconds;
        var controls = playback?.Controls;
        // 有的程序不报时间轴的更新时刻（0001 年）：当成刚读到的
        var stamp = timeline.LastUpdatedTime.Year > 2000 ? timeline.LastUpdatedTime.UtcDateTime : DateTime.UtcNow;
        var next = MediaRules.Sanitized(new MediaSnapshot
        {
            Title = properties?.Title ?? string.Empty,
            Artist = string.IsNullOrWhiteSpace(properties?.Artist) ? null : properties?.Artist,
            App = MediaRules.AppLabel(session.SourceAppUserModelId),
            Duration = duration > 0 ? duration : null,
            Elapsed = duration > 0 ? (timeline.Position - timeline.StartTime).TotalSeconds : null,
            Timestamp = stamp,
            Rate = playback?.PlaybackRate ?? 1,
            IsPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            CanPrevious = controls?.IsPreviousEnabled == true,
            CanNext = controls?.IsNextEnabled == true,
            CanSeek = controls?.IsPlaybackPositionEnabled == true,
            CanToggle = controls?.IsPlayPauseToggleEnabled != false,
        });
        _startTime = timeline.StartTime;
        if (string.IsNullOrWhiteSpace(next.Title))
        {
            // 没有歌名的会话（刚打开、什么都没放）不算在播
            _snapshot = null;
            Render();
            return;
        }

        // 从在播变成暂停：记下那一刻，30 秒后再画一次（胶囊收起）；又在播了清掉
        if (_snapshot?.IsPlaying == true && !next.IsPlaying)
        {
            _pausedSince = DateTime.UtcNow;
            LingerLater();
        }
        else if (next.IsPlaying)
        {
            _pausedSince = null;
            _linger?.Stop();
        }

        _snapshot = next;
        var key = string.Join('\u001F', next.Title, next.Artist, properties?.AlbumTitle);
        if (_coverKey != key)
        {
            _coverKey = key;
            // 新封面解好之前先留着上一首的（一般几十毫秒）：换歌时封面才有得翻（mac 歌名和封面是一起到的）。没有封面、解不出来的清掉
            if (properties?.Thumbnail is { } thumbnail)
            {
                Render();
                await LoadCoverAsync(thumbnail, key, generation);
            }

            if (_coverKey == key && _cover?.Key != key)
            {
                _cover = null;
            }
        }

        Render();
    }

    /// <summary>读封面：一份给界面（104 宽，52 的卡片在 200% 屏上也清楚），一份缩成 24 × 24 数主色。解不出来就没有封面（画音符）。</summary>
    private static async Task LoadCoverAsync(IRandomAccessStreamReference thumbnail, string key, int generation)
    {
        try
        {
            byte[] bytes;
            using (var stream = await thumbnail.OpenReadAsync())
            {
                if (stream.Size == 0 || stream.Size > MaxCoverBytes)
                {
                    return;
                }

                bytes = new byte[stream.Size];
                using var reader = new DataReader(stream.GetInputStreamAt(0));
                await reader.LoadAsync((uint)stream.Size);
                reader.ReadBytes(bytes);
            }

            if (generation != _generation || _coverKey != key)
            {
                return;
            }

            var image = new BitmapImage { DecodePixelWidth = 104 };
            using (var stream = await ToStreamAsync(bytes))
            {
                await image.SetSourceAsync(stream);
            }

            uint? tint = null;
            using (var stream = await ToStreamAsync(bytes))
            {
                var decoder = await BitmapDecoder.CreateAsync(stream);
                var pixels = await decoder.GetPixelDataAsync(
                    BitmapPixelFormat.Rgba8,
                    BitmapAlphaMode.Premultiplied,
                    new BitmapTransform { ScaledWidth = 24, ScaledHeight = 24, InterpolationMode = BitmapInterpolationMode.Linear },
                    ExifOrientationMode.IgnoreExifOrientation,
                    ColorManagementMode.DoNotColorManage);
                if (MediaRules.Dominant(pixels.DetachPixelData()) is { } main)
                {
                    tint = MediaRules.FromHsb(main.Hue, main.Saturation, main.Brightness);
                }
            }

            if (generation == _generation && _coverKey == key)
            {
                _cover = (key, image, tint);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.cover-failed {ex.GetType().Name}");
        }
    }

    private static async Task<InMemoryRandomAccessStream> ToStreamAsync(byte[] bytes)
    {
        var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        return stream;
    }

    /// <summary>暂停满 30 秒时再画一次（胶囊上收起，卡片里还轮得到）。</summary>
    private static void LingerLater()
    {
        _linger ??= CreateTimer(MediaRules.PausedLinger, Render);
        _linger.Stop();
        _linger.Start();
    }

    private static DispatcherQueueTimer CreateTimer(TimeSpan interval, Action tick)
    {
        var timer = (_queue ?? DispatcherQueue.GetForCurrentThread()).CreateTimer();
        timer.Interval = interval;
        timer.IsRepeating = false;
        timer.Tick += (_, _) => tick();
        return timer;
    }

    /// <summary>快照 → 胶囊上的活动（拖过进度条的先顶着；暂停久了不上胶囊）。</summary>
    private static void Render()
    {
        if (!_on)
        {
            return;
        }

        if (_snapshot is null)
        {
            NoticeHost.EndActivity(ActivityId);
            return;
        }

        var now = DateTime.UtcNow;
        var shown = MediaRules.Holding(_hold, _snapshot, now) ?? _snapshot;
        // 刚换歌、新封面还没解好时这里还是上一首的（ReadAsync）
        var cover = _cover;
        var tint = MediaRules.Tint(cover?.Tint, SettingsService.Current.CapsuleMediaColor);
        NoticeHost.SetActivity(new CapsuleActivity(ActivityId, CapsuleActivityKind.Media, shown.Title, NoticeHost.MusicGlyph)
        {
            Detail = MediaRules.Byline(shown),
            Media = new CapsuleMedia(shown, cover?.Image, tint is { } rgb ? Theme.ToColor(rgb) : null, Send, Seek),
            OnWings = MediaRules.ShowsOnWings(shown.IsPlaying, _pausedSince is { } since ? now - since : null),
        });
    }

    private static void Send(MediaCommand command) => _ = SendAsync(command);

    private static async Task SendAsync(MediaCommand command)
    {
        if (_session is not { } session)
        {
            return;
        }

        try
        {
            if (command == MediaCommand.Previous)
            {
                await session.TrySkipPreviousAsync();
            }
            else if (command == MediaCommand.Next)
            {
                await session.TrySkipNextAsync();
            }
            else
            {
                await session.TryTogglePlayPauseAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.command-failed {ex.GetType().Name}");
        }
    }

    /// <summary>跳到这一首的第几秒（进度条）：先顶着跳到的位置画（2 秒），再交给系统。</summary>
    private static void Seek(double seconds)
    {
        if (_snapshot is not { } snapshot || MediaRules.SeekTarget(seconds, snapshot) is not { } target || _session is not { } session)
        {
            return;
        }

        _hold = new MediaHold(target, DateTime.UtcNow, snapshot.Title);
        _holdExpiry ??= CreateTimer(TimeSpan.FromSeconds(MediaRules.HoldSeconds), Render);
        _holdExpiry.Stop();
        _holdExpiry.Start();
        Render();
        _ = SeekAsync(session, (_startTime + TimeSpan.FromSeconds(target)).Ticks);
    }

    private static async Task SeekAsync(GlobalSystemMediaTransportControlsSession session, long ticks)
    {
        try
        {
            await session.TryChangePlaybackPositionAsync(ticks);
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.seek-failed {ex.GetType().Name}");
        }
    }
}
