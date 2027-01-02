// 顶部胶囊的活动（PLAN-v34 D3，mac 刘海岛挂在刘海两边的「活动」）：读数怎么写、几样同时有时露哪个、换下一个轮到谁，
// 正在播放的进度、上不上胶囊、封面的主色。纯函数，期望值照 mac 的单测（IslandActivityTests、NowPlayingTests）。
// 规格：mac Shell/IslandActivity.swift（e4e7ecaa、40895f7e、0b1a6184 一小时以上写「N小时」、拍板 C1 十分钟以上写「N分」、C4 最后 1 分钟强调色）、
// Shell/NowPlaying.swift（position / showsOnWings / seekTarget / holding / tint）、Shell/IslandMedia.swift（ArtworkTint、IslandScrubber、IslandMediaCard.clock）、
// Reminders/ReminderCenter.swift（一小时以内倒数、推后 5 分钟）。用在 Shell/NoticeActivities.cs、Shell/NowPlayingHost.cs、Reminders/ReminderCenter.Countdown.cs。
namespace KittyTools.Core;

/// <summary>
/// 活动的类别，也是先后：后面的先露（mac Island.Activity.Kind 里 Windows 做的这几样，先后同 mac：录制 &gt; 进行中 &gt; 压着的提醒 &gt;
/// 别的程序的 &gt; 保持唤醒 &gt; 提醒倒数 &gt; 正在播放；专注、日程 Windows 没有）；文件暂存排最后：mac 平时没有记号、点刘海看，Windows 没有那一张，挂在胶囊上但谁都比它要紧，PLAN-v57 §2）。
/// </summary>
public enum CapsuleActivityKind
{
    Shelf,
    Media,
    Reminder,

    /// <summary>保持唤醒（KeepAwake）：一挂几个小时，读数是倒数（无限期的没有读数）。</summary>
    Awake,

    /// <summary>
    /// 别的程序挂上来的（PLAN-v67，mac issue #112，PublicLinks）：排在自家等不得的几样（长任务、录制）后面，免得被外面的挤掉；
    /// 盖过提醒倒数和正在播放（mac 同）。
    /// </summary>
    External,

    /// <summary>开会、通话时到点先压着没弹的提醒：已经到点了，比倒数、保持唤醒、别的程序的都要紧（mac heldReminder）。</summary>
    HeldReminder,

    /// <summary>进行中的提示缩过来的（一圈进度 + 百分比），比录制低、比提醒高（mac 同）。</summary>
    Progress,
    Record,
}

public enum CapsuleReadingKind
{
    None,

    /// <summary>从 At 起往上数（录制）。</summary>
    Elapsed,

    /// <summary>倒数到 At（提醒）。</summary>
    Countdown,

    /// <summary>做到哪了 0–1。</summary>
    Fraction,

    /// <summary>定死的一小段字（暂停时的「0:42」）。</summary>
    Text,
}

/// <summary>胶囊右边的读数（mac Island.Activity.Trailing）。时刻一律 UTC。</summary>
public readonly record struct CapsuleReading(CapsuleReadingKind Kind, DateTime At = default, double Fraction = 0, string? Text = null)
{
    public static CapsuleReading Since(DateTime utc) => new(CapsuleReadingKind.Elapsed, utc);

    public static CapsuleReading Until(DateTime utc) => new(CapsuleReadingKind.Countdown, utc);

    public static CapsuleReading Of(double fraction) => new(CapsuleReadingKind.Fraction, Fraction: fraction);

    public static CapsuleReading Fixed(string text) => new(CapsuleReadingKind.Text, Text: text);

    /// <summary>读数每秒在变（胶囊露着时每秒推一次）。</summary>
    public bool Ticks => Kind is CapsuleReadingKind.Elapsed or CapsuleReadingKind.Countdown;
}

/// <summary>排先后用的那几样（Shell 那边的活动带着按钮、封面，这里只看这些）。</summary>
public readonly record struct CapsuleSlot(string Id, CapsuleActivityKind Kind, DateTime Started, bool OnWings = true);

/// <summary>第二件事的记号放在哪：不露 / 右边那一截 / 左边外面另占的一格。</summary>
public enum SecondPlace
{
    None,
    Right,
    Slot,
}

public static class CapsuleActivities
{
    /// <summary>胶囊上倒数最后这么多秒走秒（mac tickingSpan）。</summary>
    public const int TickingSpan = 10 * 60;

    /// <summary>一次性提醒还剩这么久以内挂倒数（mac ReminderCenter.countdownWindow）。</summary>
    public const int ReminderWindowSeconds = 60 * 60;

    /// <summary>倒数上的「推后 5 分钟」（mac postponeStep）。</summary>
    public const int PostponeSeconds = 5 * 60;

    /// <summary>计时同录制条：0:42、1:02:03（mac ScreenRecorder.clock）。</summary>
    public static string Clock(long seconds)
    {
        seconds = Math.Max(0, seconds);
        var (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60);
        return hours > 0 ? $"{hours}:{minutes:00}:{rest:00}" : $"{seconds / 60}:{rest:00}";
    }

    /// <summary>卡片、读屏用的精确读数：正计时往下取整，倒数往上取整、到 0 停住，百分比往下取整、夹在 0–100。</summary>
    public static string? Reading(CapsuleReading reading, DateTime now) => reading.Kind switch
    {
        CapsuleReadingKind.Elapsed => Clock((long)Math.Max((now - reading.At).TotalSeconds, 0)),
        CapsuleReadingKind.Countdown => Clock((long)Math.Max(Math.Ceiling((reading.At - now).TotalSeconds), 0)),
        CapsuleReadingKind.Fraction => $"{(int)Math.Floor(Math.Clamp(double.IsFinite(reading.Fraction) ? reading.Fraction : 0, 0, 1) * 100)}%",
        CapsuleReadingKind.Text => reading.Text,
        _ => null,
    };

    /// <summary>
    /// 进行中的那件缩到两边以后，展开成卡片时下面的小字：百分比标题旁边已经写着，说明里那一段「42%」去掉，别的留着
    /// （「42% · 1.2 GB / 2.9 GB」→「1.2 GB / 2.9 GB」）；说不出做到哪了的整句留着。
    /// </summary>
    public static string ProgressDetail(string detail, double fraction)
        => double.IsNaN(fraction)
            ? detail
            : string.Join(" · ", detail.Split(" · ").Where(part => !(part.Length > 1 && part[^1] == '%' && part[..^1].All(char.IsAsciiDigit))));

    /// <summary>
    /// 胶囊两边那一截上的字（mac wingReading）：倒数一小时以上写「4小时」（往下取整），10 分钟以上只写分钟「42分」（往上取整，每分钟才换一次），
    /// 最后 10 分钟走秒；正计时、百分比同 Reading。英文「4h」「42m」（mac 显式键 island.wingHours / wingMinutes）。
    /// </summary>
    public static string? WingReading(CapsuleReading reading, DateTime now)
    {
        if (reading.Kind == CapsuleReadingKind.Countdown)
        {
            var seconds = (long)Math.Ceiling((reading.At - now).TotalSeconds);
            if (seconds >= 3600)
            {
                return L10n.Id("island.wingHours", "{0}小时", seconds / 3600);
            }

            if (seconds > TickingSpan)
            {
                return L10n.Id("island.wingMinutes", "{0}分", (seconds + 59) / 60);
            }
        }

        return Reading(reading, now);
    }

    /// <summary>倒数到了最后 1 分钟（还没到 0）：读数换成强调色（mac 拍板 C4，不闪）。</summary>
    public static bool IsClosing(CapsuleReading reading, DateTime now)
    {
        if (reading.Kind != CapsuleReadingKind.Countdown)
        {
            return false;
        }

        var left = (reading.At - now).TotalSeconds;
        return left > 0 && left <= 60;
    }

    /// <summary>从要紧到不要紧：类别要紧的先，同一类后开始的先（刚开的那件事更可能是你在等的）。卡片轮换也照这个先后。</summary>
    public static List<CapsuleSlot> Ranked(IEnumerable<CapsuleSlot> slots)
        => slots.OrderByDescending(slot => slot.Kind).ThenByDescending(slot => slot.Started).ToList();

    /// <summary>胶囊上露哪一个（mac Activity.top）：上得了胶囊的里面最要紧的；一个都没有是 null。</summary>
    public static string? Top(IEnumerable<CapsuleSlot> slots)
        => Ranked(slots.Where(slot => slot.OnWings)).Select(slot => slot.Id).FirstOrDefault();

    /// <summary>
    /// 同时露的第二件（PLAN-v67，mac Activity.second）：剩下的里面最要紧的，只露它的记号；第三件起不露。没有是 null。
    /// </summary>
    public static string? Second(IEnumerable<CapsuleSlot> slots)
    {
        var all = slots.ToList();
        var top = Top(all);
        return top is null ? null : Top(all.Where(slot => slot.Id != top));
    }

    /// <summary>
    /// 第二件露在哪（mac IslandWings）：最要紧的那件右边是空的就放右边；右边有读数时在左边外面另占一格（Slot）；最要紧的是正在播放时
    /// 右边是跳动条、没地方也不占格，不露。
    /// </summary>
    public static SecondPlace PlaceSecond(CapsuleActivityKind top, bool hasReading, bool hasSecond)
        => !hasSecond || top == CapsuleActivityKind.Media ? SecondPlace.None : hasReading ? SecondPlace.Slot : SecondPlace.Right;

    /// <summary>
    /// 卡片开着时滚轮往下 / 点「下一个」：轮到下一个活动的卡片，轮完回到第一个（mac 两指下滑，轮完是「那一张」——Windows 没有那一张）。
    /// 现在这个已经不在了从第一个开始；只有一个（或没有）时返回 null（不用换）。
    /// </summary>
    public static string? Next(IEnumerable<CapsuleSlot> slots, string? current, int step = 1)
    {
        var order = Ranked(slots);
        if (order.Count == 0 || (order.Count == 1 && order[0].Id == current))
        {
            return null;
        }

        var index = order.FindIndex(slot => slot.Id == current);
        if (index < 0)
        {
            return order[0].Id;
        }

        var count = order.Count;
        return order[((index + step) % count + count) % count].Id;
    }
}

/// <summary>正在播放的一份快照（mac NowPlayingSnapshot 里 Windows 用得到的那些；时刻 UTC，秒）。</summary>
public sealed record MediaSnapshot
{
    public string Title { get; init; } = string.Empty;

    public string? Artist { get; init; }

    /// <summary>放歌的程序叫什么（MediaRules.AppLabel 收拾过的）。</summary>
    public string? App { get; init; }

    public double? Duration { get; init; }

    /// <summary>Timestamp 那一刻播到第几秒。</summary>
    public double? Elapsed { get; init; }

    public DateTime? Timestamp { get; init; }

    public double Rate { get; init; } = 1;

    public bool IsPlaying { get; init; }

    public bool CanPrevious { get; init; }

    public bool CanNext { get; init; }

    public bool CanSeek { get; init; }

    public bool CanToggle { get; init; } = true;

    /// <summary>专辑（只用来查歌词）。</summary>
    public string? Album { get; init; }

    /// <summary>放歌的是谁（系统媒体会话的 SourceAppUserModelId）：认这一首、认它的进程、认是不是浏览器用，不显示、不进日志。</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>随机开没开、循环是哪一档；null = 这个程序不支持（卡片上不画那个按钮）。</summary>
    public bool? Shuffle { get; init; }

    public MediaRepeat? Repeat { get; init; }
}

/// <summary>循环的档（和系统的 MediaPlaybackAutoRepeatMode 一样的先后）。</summary>
public enum MediaRepeat
{
    None,
    Track,
    List,
}

/// <summary>岛上的这一首（PLAN-v67，mac NowPlaying.Track）：认出它那一刻的歌名、艺人、时长；Number 每换一首加一（进度条按它认）。</summary>
public sealed record MediaTrackMark(int Number, string Source, string Title, string? Artist, double? Duration);

/// <summary>刚拖过进度条：At 那一刻把 Title 这一首跳到了 Position（mac NowPlaying.Hold）。</summary>
public readonly record struct MediaHold(double Position, DateTime At, string Title);

public static class MediaRules
{
    /// <summary>从在播变成暂停后胶囊上还留多久（mac pausedLinger：暂停接个电话再接着放，胶囊不来回跳）。</summary>
    public static readonly TimeSpan PausedLinger = TimeSpan.FromSeconds(30);

    /// <summary>拖过进度条后最多顶多久、播放器报的位置离跳到的位置多近算报回来了（mac holdTime / holdTolerance）。</summary>
    public const double HoldSeconds = 2;

    public const double HoldTolerance = 1.5;

    /// <summary>时长、进度最多信这么多秒（约 116 天；网页能报 1e20 这种），速率最多这么快（mac maxSeconds / maxRate）。</summary>
    public const double MaxSeconds = 10_000_000;

    public const double MaxRate = 100;

    /// <summary>标题、艺人最多这么多字（mac decode）。</summary>
    public const int MaxText = 200;

    /// <summary>跳动条、进度条的颜色（mac Island.MediaColor 的 rawValue，设置键 islandMediaColor）：封面的颜色 / 强调色 / 白色。</summary>
    public static readonly string[] Colors = { "artwork", "accent", "white" };

    /// <summary>
    /// 系统给的值收拾一遍（mac NowPlaying.decode 的那几条）：字截短；时长、进度不是有限数、是负的、超过上限的不要；速率夹住。
    /// 系统媒体会话是别的程序报的（网页能报离谱的数），换算成整数前先过这里。
    /// </summary>
    public static MediaSnapshot Sanitized(MediaSnapshot snapshot)
    {
        static double? Seconds(double? value) => value is { } seconds && double.IsFinite(seconds) && seconds >= 0 && seconds <= MaxSeconds ? seconds : null;
        static string? Cut(string? text) => text is null ? null : text.Length > MaxText ? text[..MaxText] : text;
        return snapshot with
        {
            Title = Cut(snapshot.Title) ?? string.Empty,
            Artist = Cut(snapshot.Artist),
            App = Cut(snapshot.App),
            Album = Cut(snapshot.Album),
            Duration = Seconds(snapshot.Duration),
            Elapsed = Seconds(snapshot.Elapsed),
            Rate = double.IsFinite(snapshot.Rate) ? Math.Clamp(snapshot.Rate, 0, MaxRate) : 1,
        };
    }

    /// <summary>此刻播到哪（秒）：Timestamp 那一刻在 Elapsed，在播且速率大于 0 才往前走；不超过时长、不小于 0。没有进度是 null（mac position）。</summary>
    public static double? Position(MediaSnapshot snapshot, DateTime now)
    {
        if (snapshot.Elapsed is not { } position)
        {
            return null;
        }

        if (snapshot.IsPlaying && snapshot.Rate > 0 && snapshot.Timestamp is { } timestamp)
        {
            position += (now - timestamp).TotalSeconds * snapshot.Rate;
        }

        if (snapshot.Duration is { } duration && duration > 0)
        {
            position = Math.Min(position, duration);
        }

        return Math.Max(position, 0);
    }

    /// <summary>上不上胶囊：在播；或者从在播变成暂停还不到 30 秒。一打开就是暂停着的（pausedFor 是 null）不上（mac showsOnWings）。</summary>
    public static bool ShowsOnWings(bool isPlaying, TimeSpan? pausedFor)
        => isPlaying || (pausedFor is { } paused && paused < PausedLinger);

    /// <summary>要跳到的秒数夹进这一首里；这个程序不支持跳、没有时长（直播）就跳不了（mac seekTarget）。</summary>
    public static double? SeekTarget(double seconds, MediaSnapshot snapshot)
        => snapshot.CanSeek && snapshot.Duration is { } duration && duration > 0 && double.IsFinite(seconds)
            ? Math.Clamp(seconds, 0, duration)
            : null;

    /// <summary>
    /// 刚拖过、还没过 2 秒、还是那一首，而播放器报的位置还不在跳到的位置附近：当它已经在跳到的位置（之后照常按速率往前走）。
    /// 一次操作来好几条通知，先到的可能是旧位置配新时间：照它画进度条就闪回去了（mac holding）。
    /// </summary>
    public static MediaSnapshot? Holding(MediaHold? hold, MediaSnapshot? reported, DateTime now)
    {
        if (hold is not { } held || reported is null || (now - held.At).TotalSeconds >= HoldSeconds || reported.Title != held.Title)
        {
            return reported;
        }

        var shown = reported with { Elapsed = held.Position, Timestamp = held.At };
        return Position(reported, now) is { } real && Position(shown, now) is { } expected && Math.Abs(real - expected) <= HoldTolerance
            ? reported
            : shown;
    }

    /// <summary>
    /// next 还是不是 track 那一首（old 是岛上的上一份）：是就还给它，不是就编一个新号（mac NowPlaying.track）。
    /// 光看歌名、艺人不行：有的播放器（开了「歌词写进标题」的）把歌词逐句写进歌名，一句一换——同一个程序、时长没变、进度接着走
    /// （或者歌名和上一份一样：自己跳了一下）就还是那一首。时长和认出它那一刻的比，不和上一份比：网页播放器换歌分几步报，先换时长后换歌名时，
    /// 上一份已经是新时长了。没有时长的（电台）照旧看歌名。
    /// </summary>
    public static MediaTrackMark Track(MediaTrackMark? track, MediaSnapshot? old, MediaSnapshot next, DateTime now)
    {
        if (track is null || old is null)
        {
            return new MediaTrackMark(track?.Number ?? 0, next.Source, next.Title, next.Artist, next.Duration);
        }

        if (next.Title == track.Title && next.Artist == track.Artist)
        {
            // 时长晚到的补上
            return track with { Duration = track.Duration ?? next.Duration };
        }

        if (next.Source == track.Source && next.Duration is { } duration && track.Duration == duration)
        {
            if (next.Title == old.Title && next.Artist == old.Artist)
            {
                return track;
            }

            if (Position(old, now) is { } was && Position(next, now) is { } here && Math.Abs(was - here) <= HoldTolerance)
            {
                return track;
            }
        }

        return new MediaTrackMark(track.Number + 1, next.Source, next.Title, next.Artist, next.Duration);
    }

    /// <summary>算不算换了歌（要不要垂下歌名）：原来就有一首、现在在播、不是那一首了。刚开始放（原来没有）、暂停着换的不算（mac changedTrack）。</summary>
    public static bool ChangedTrack(MediaTrackMark? old, MediaTrackMark? next, bool isPlaying)
        => old is not null && next is not null && isPlaying && old.Number != next.Number;

    /// <summary>
    /// 刚停下，报来的进度还是在播时的那一份（「停了」和「播到哪」分开报，后一样会晚到）：当它停在停下那一刻播到的地方，不闪回上次报的位置
    /// （mac NowPlaying.stopped）。last：在播时报的最后一份；at：第一次听说它停了的那一刻。
    /// ponytail: 一直不补的播放器再接着放时，照它上次报的往前推，会多算停着的那一段；真有人碰上再接着自己记
    /// </summary>
    public static MediaSnapshot Stopped(MediaSnapshot next, MediaSnapshot last, DateTime at)
        => next.Title == last.Title && next.Elapsed == last.Elapsed && next.Timestamp == last.Timestamp && Position(last, at) is { } position
            ? next with { Elapsed = position, Timestamp = at }
            : next;

    /// <summary>上一首 / 下一首都用不了、又能跳的源（网页里单个视频、播客）：那两个按钮换成后退 / 前进 15 秒（mac usesJumps）。</summary>
    public static bool UsesJumps(MediaSnapshot snapshot)
        => !snapshot.CanPrevious && !snapshot.CanNext && snapshot.Elapsed is not null && SeekTarget(0, snapshot) is not null;

    /// <summary>点一下循环换到哪一档：关 → 列表 → 单曲 → 关（mac nextRepeat）。</summary>
    public static MediaRepeat NextRepeat(MediaRepeat now) => now switch
    {
        MediaRepeat.None => MediaRepeat.List,
        MediaRepeat.List => MediaRepeat.Track,
        _ => MediaRepeat.None,
    };

    /// <summary>进度条上的位置 0–1。</summary>
    public static double Fraction(double position, double duration)
        => duration > 0 && double.IsFinite(position) ? Math.Clamp(position / duration, 0, 1) : 0;

    /// <summary>进度条右边：还剩多久，前面带负号（剩 0 也带，宽度不跳；mac IslandScrubber.remaining）。</summary>
    public static string Remaining(double position, double duration) => "-" + Clock(Math.Max(duration - position, 0));

    /// <summary>进度的时间：0:42、1:02:03；不是有限数、负的是 0:00，最多 99:59:59（mac IslandMediaCard.clock）。</summary>
    public static string Clock(double seconds)
        => CapsuleActivities.Clock((long)Math.Min(Math.Max(double.IsFinite(seconds) ? seconds : 0, 0), 359_999));

    /// <summary>
    /// 放歌的程序叫什么（系统媒体会话的 SourceAppUserModelId）：「Spotify.exe」→ Spotify，「Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic」→ ZuneMusic，
    /// 「chrome」→ chrome。认不出是 null（卡片第二行只写艺人）。
    /// ponytail: 只按字面拆，不查开始菜单里的显示名；要叫「媒体播放器」这种名字再按 AUMID 查快捷方式。
    /// </summary>
    public static string? AppLabel(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId))
        {
            return null;
        }

        var name = appUserModelId.Split('!')[0].Split('_')[0];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        var dot = name.LastIndexOf('.');
        name = dot >= 0 && dot < name.Length - 1 ? name[(dot + 1)..] : name;
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    /// <summary>卡片第二行：艺人 · 程序（缺哪个不写哪个；mac Island.Media.byline）。</summary>
    public static string Byline(MediaSnapshot snapshot)
        => string.Join(" · ", new[] { snapshot.Artist, snapshot.App }.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>
    /// 跳动条、进度条用什么颜色（mac NowPlaying.tint）：artwork 封面的主色（封面太灰时是 null，画的地方退成强调色）、accent 强调色（null）、white 白色。
    /// 颜色是 0xRRGGBB。认不出的按 artwork。
    /// </summary>
    public static uint? Tint(uint? artwork, string? style) => style switch
    {
        "accent" => null,
        "white" => 0xFFFFFF,
        _ => artwork,
    };

    /// <summary>
    /// 封面的主色（mac ArtworkTint.dominant）：一块 RGBA8 像素按色相分 12 桶，每个像素按「够不够鲜艳」（最大和最小分量的差）加权，
    /// 最重的那一桶里取加权平均，再收拾成黑底上看得清的：饱和度夹在 0.5–0.8、亮度至少 0.9（蓝到紫那一段 0.5–0.55、亮度 1）。
    /// 整张图太灰、太暗是 null。色相、饱和度、亮度都是 0–1。
    /// </summary>
    public static (double Hue, double Saturation, double Brightness)? Dominant(ReadOnlySpan<byte> rgba)
    {
        var weights = new double[12];
        var reds = new double[12];
        var greens = new double[12];
        var blues = new double[12];
        var pixels = 0.0;
        for (var index = 0; index < rgba.Length - 3; index += 4)
        {
            var red = rgba[index] / 255.0;
            var green = rgba[index + 1] / 255.0;
            var blue = rgba[index + 2] / 255.0;
            pixels += 1;
            var high = Math.Max(red, Math.Max(green, blue));
            var delta = high - Math.Min(red, Math.Min(green, blue));
            // 太暗、太灰的像素不算
            if (high <= 0.15 || delta / high <= 0.2)
            {
                continue;
            }

            // 桶的边界错开半格：红色在 0° 两边落进同一桶
            var bucket = (int)(Hue(red, green, blue, high, delta) * 12 + 0.5) % 12;
            weights[bucket] += delta;
            reds[bucket] += red * delta;
            greens[bucket] += green * delta;
            blues[bucket] += blue * delta;
        }

        var best = 0;
        for (var bucket = 1; bucket < 12; bucket++)
        {
            // 同 mac 的 max(by:)：一样重时取前面那一桶
            if (weights[bucket] > weights[best])
            {
                best = bucket;
            }
        }

        if (pixels <= 0 || weights[best] / pixels <= 0.02)
        {
            return null;
        }

        var (r, g, b) = (reds[best] / weights[best], greens[best] / weights[best], blues[best] / weights[best]);
        var top = Math.Max(r, Math.Max(g, b));
        var spread = top - Math.Min(r, Math.Min(g, b));
        if (top <= 0 || spread <= 0)
        {
            return null;
        }

        var main = Hue(r, g, b, top, spread);
        // 蓝到紫那一段本身就暗（纯蓝在黑底上对比度不到 3:1）：饱和度压到 0.55、亮度提满
        var dim = main is >= 0.58 and <= 0.8;
        return (main, Math.Min(Math.Max(spread / top, 0.5), dim ? 0.55 : 0.8), dim ? 1 : Math.Max(top, 0.9));
    }

    /// <summary>色相、饱和度、亮度（0–1）→ 0xRRGGBB。</summary>
    public static uint FromHsb(double hue, double saturation, double brightness)
    {
        var h = (hue - Math.Floor(hue)) * 6;
        var c = brightness * saturation;
        var x = c * (1 - Math.Abs(h % 2 - 1));
        var (r, g, b) = (int)h switch
        {
            0 => (c, x, 0.0),
            1 => (x, c, 0.0),
            2 => (0.0, c, x),
            3 => (0.0, x, c),
            4 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        var m = brightness - c;
        static uint Byte(double value) => (uint)Math.Clamp(Math.Round(value * 255), 0, 255);
        return (Byte(r + m) << 16) | (Byte(g + m) << 8) | Byte(b + m);
    }

    private static double Hue(double red, double green, double blue, double high, double delta)
    {
        double sixth;
        if (high == red)
        {
            sixth = (green - blue) / delta % 6;
        }
        else if (high == green)
        {
            sixth = (blue - red) / delta + 2;
        }
        else
        {
            sixth = (red - green) / delta + 4;
        }

        return (sixth < 0 ? sixth + 6 : sixth) / 6;
    }
}
