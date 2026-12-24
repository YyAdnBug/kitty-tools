// 定时提醒的一条（PLAN-v12 N6，照 mac Reminders/Reminder.swift）：标题、说明、图标（状态屏那套动画表情）、开没开、什么时候响（Schedule）、
// 怎么提醒（alert：light 轻提醒 / glow 边框 / full 全屏 / status 进入状态屏）、全屏多久自己收、声音、催促，加一个不变的 id。
// 整张列表存在设置里（Settings.Reminders，null = 三条示例，默认都关着）。读出来、导入的、同步来的都过 Sanitized。
// 种类、方式、声音存字符串，和 mac 的 JSON 一字不差（同步文件夹两边互读）：时刻是 mac 的 Date——2001-01-01 UTC 起的秒数（double），
// 同步里写成数字（Swift JSONEncoder 默认、最短往返），设置导出文件里写成 ISO 8601 字符串（mac 导出用 .iso8601，到秒）。
// 设置 › 提醒改列表的纯函数、列表行的摘要也在这里；什么时候响在 ReminderSchedule.cs，一句话建提醒在 ReminderPhrase.cs。
using System.Globalization;
using System.Text;
using System.Text.Json;
using KittyTools.Core.Sync;

namespace KittyTools.Core;

/// <summary>mac 的 Date：2001-01-01 UTC 起的秒数。</summary>
public static class ReminderTime
{
    public static readonly DateTime Epoch = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>mac 的 Date.distantPast（0001-01-01）。</summary>
    public const double DistantPast = -63114076800;

    public static DateTime ToUtc(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= DistantPast)
        {
            return DateTime.MinValue;
        }

        var max = (DateTime.MaxValue - Epoch).TotalSeconds;
        return seconds >= max ? DateTime.MaxValue : Epoch.AddSeconds(seconds);
    }

    /// <summary>UTC 时刻 → 秒数（Kind 是 Local 的先换成 UTC；Unspecified 当成 UTC，DateTime.MinValue 就是很久以前）。</summary>
    public static double FromUtc(DateTime utc) => ((utc.Kind == DateTimeKind.Local ? utc.ToUniversalTime() : utc) - Epoch).TotalSeconds;

    /// <summary>同步里的写法（Swift JSONEncoder 的 Double：最短往返，整数不带 .0）。</summary>
    public static string Number(double seconds) => seconds.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>导出文件里的写法（mac .iso8601：UTC、到秒）。</summary>
    public static string Iso(double seconds) => ToUtc(seconds).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}

public sealed class ReminderSchedule
{
    public const string Once = "once";
    public const string Weekly = "weekly";
    public const string Monthly = "monthly";
    public const string Interval = "interval";

    public static readonly string[] Kinds = { Once, Weekly, Monthly, Interval };

    /// <summary>星期几（mac Calendar 的 weekday：1 = 周日 … 7 = 周六）。</summary>
    public static readonly int[] AllDays = { 1, 2, 3, 4, 5, 6, 7 };

    /// <summary>工作日 = 周一到周五，不认调休。</summary>
    public static readonly int[] Workdays = { 2, 3, 4, 5, 6 };

    public static readonly int[] EveryChoices = { 15, 20, 30, 45, 60, 90, 120 };

    public string Kind { get; set; } = Weekly;

    /// <summary>一次：哪一刻（mac Date，ReminderTime）。</summary>
    public double Date { get; set; } = ReminderTime.DistantPast;

    /// <summary>一天里的第几分钟：每周 / 每月的时刻、间隔的时段开始。</summary>
    public int Time { get; set; } = 9 * 60;

    /// <summary>间隔的时段结束（不含；1440 = 到半夜）。</summary>
    public int Until { get; set; } = 18 * 60;

    public List<int> Days { get; set; } = AllDays.ToList();

    /// <summary>每月几号（1…31；没有这一天的月份在最后一天）。</summary>
    public int Day { get; set; } = 1;

    /// <summary>间隔几分钟。</summary>
    public int Every { get; set; } = 60;

    public ReminderSchedule Copy()
    {
        var copy = (ReminderSchedule)MemberwiseClone();
        copy.Days = Days.ToList();
        return copy;
    }

    public bool SameAs(ReminderSchedule other)
        => Kind == other.Kind && Date.Equals(other.Date) && Time == other.Time && Until == other.Until &&
           Days.SequenceEqual(other.Days) && Day == other.Day && Every == other.Every;

    /// <summary>间隔的时段跨过半夜（22:00–6:00，mac 0.10.1 U10）。是方法不是属性：设置的 JSON 会把只读属性也写进去。</summary>
    public bool IsOvernight() => Kind == Interval && Until < Time;

    /// <summary>间隔类的时段有多长（分钟）：跨过半夜的算到第二天（22:00–6:00 = 480）。</summary>
    public int WindowMinutes() => Until > Time ? Until - Time : Until + 1440 - Time;

    /// <summary>
    /// 收拾成能用的（mac sanitized）：时刻夹进一天里，时段的结束不晚于开始就到半夜——间隔类的结束早于开始（1 起）是跨过半夜，留着
    /// （mac 0.10.1 U10；别的种类没有时段，照旧到半夜）；星期去重排序、一天都没勾当七天都勾，
    /// 几号夹进 1…31，间隔夹进 5 分钟…12 小时，时刻不是有限数的换成很久以前；不认识的种类当很久以前的一次（不会响）。
    /// </summary>
    public ReminderSchedule Sanitized()
    {
        var next = Copy();
        if (!Kinds.Contains(next.Kind))
        {
            next.Kind = Once;
            next.Date = ReminderTime.DistantPast;
        }

        next.Time = Math.Clamp(Time, 0, 1439);
        var overnight = next.Kind == Interval && Until >= 1 && Until < next.Time;
        next.Until = (Until > next.Time && Until <= 1440) || overnight ? Until : 1440;
        var days = Days.Where(day => day is >= 1 and <= 7).Distinct().Order().ToList();
        next.Days = days.Count == 0 ? AllDays.ToList() : days;
        next.Day = Math.Clamp(Day, 1, 31);
        next.Every = Math.Clamp(Every, 5, 720);
        if (!double.IsFinite(next.Date))
        {
            next.Date = ReminderTime.DistantPast;
        }

        return next;
    }
}

public sealed class Reminder
{
    public const string Light = "light";
    public const string Glow = "glow";
    public const string Full = "full";
    public const string Status = "status";
    public const string SoundNone = "none";
    public const string SoundChime = "chime";
    public const string SoundSpeak = "speak";

    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Detail { get; set; }

    /// <summary>表情 id（StatusEmojiCatalog.Ids 里的一个）；空 = 不要图标。</summary>
    public string Symbol { get; set; } = string.Empty;

    public bool IsOn { get; set; } = true;

    public ReminderSchedule Schedule { get; set; } = new();

    public string Alert { get; set; } = Light;

    /// <summary>进入哪个状态（Alert 是 status 时；状态屏的状态 id，找不到时用排在最前面的那个）。</summary>
    public string StatusID { get; set; } = string.Empty;

    /// <summary>全屏多久自己收（秒，FullChoices 里的一个；0 = 点了才收）。</summary>
    public int FullSeconds { get; set; }

    public string Sound { get; set; } = SoundChime;

    /// <summary>mac 的提示音名（Reminders.Chimes 里的一个）：Windows 上放 Reminders.WindowsChimes 里对应的那个声音，名字照存（同步不丢）。</summary>
    public string Chime { get; set; } = Reminders.DefaultChime;

    /// <summary>没理会时每隔几分钟再催一次（NagChoices 里的一个；0 = 不催）。</summary>
    public int NagMinutes { get; set; }

    /// <summary>
    /// 专注模式时也照常提醒（mac 0.10.0，默认关）。Windows 不认专注模式（PLAN-v26 E4），但认开会、通话（PLAN-v45 块 7 复查，
    /// mac 6e454d02 N6：开会时照专注模式那一档出）：开着的这一条开会时照常提醒（详情页「开会、通话时也照常提醒」）。同步、导出照旧。
    /// </summary>
    public bool DuringFocus { get; set; }

    public Reminder Copy()
    {
        var copy = (Reminder)MemberwiseClone();
        copy.Schedule = Schedule.Copy();
        return copy;
    }

    public bool SameAs(Reminder other)
        => Id == other.Id && Title == other.Title && Detail == other.Detail && Symbol == other.Symbol && IsOn == other.IsOn &&
           Schedule.SameAs(other.Schedule) && Alert == other.Alert && StatusID == other.StatusID &&
           FullSeconds == other.FullSeconds && Sound == other.Sound && Chime == other.Chime && NagMinutes == other.NagMinutes &&
           DuringFocus == other.DuringFocus;
}

public static class Reminders
{
    public const int MaxCount = 50;
    public const int MaxTitle = 30;
    public const int MaxDetail = 60;
    public const int MaxId = 64;
    public static readonly int[] FullChoices = { 0, 20, 60, 300 };
    /// <summary>「没理会时再催」菜单里的几档（同 mac nagChoices）；mac 另能「自定义…」填 1…MaxNag，同步来的这种值留着。</summary>
    public static readonly int[] NagChoices = { 0, 1, 5, 10, 15, 30, 60 };

    public const int MaxNag = 120;

    /// <summary>「稍后」推多久（设置 › 提醒）。</summary>
    public static readonly int[] SnoozeChoices = { 5, 10, 15, 30 };

    public static readonly string[] Alerts = { Reminder.Light, Reminder.Glow, Reminder.Full, Reminder.Status };
    /// <summary>
    /// 编辑框「提醒方式」里列哪几种（mac ReminderDetail.swift:127-132，REVIEW R102）：状态屏关着时不列「进入状态屏」，
    /// 已经选了的照旧列着（不替用户改掉）。
    /// </summary>
    public static string[] AlertChoices(string current, bool statusScreenOn)
        => statusScreenOn || current == Reminder.Status ? Alerts : Alerts.Where(alert => alert != Reminder.Status).ToArray();

    public static readonly string[] Sounds = { Reminder.SoundNone, Reminder.SoundChime, Reminder.SoundSpeak };

    /// <summary>mac 的提示音（/System/Library/Sounds 里的文件名）：同步、导入时认这几个名字。</summary>
    public static readonly string[] Chimes =
    {
        "Glass", "Ping", "Tink", "Pop", "Purr", "Hero", "Submarine", "Bottle", "Funk", "Frog", "Morse", "Blow", "Basso", "Sosumi",
    };

    public const string DefaultChime = "Glass";

    /// <summary>mac 上自己选的音频文件存成「file:文件名」（mac ReminderSound.filePrefix）。</summary>
    public const string ChimeFilePrefix = "file:";

    private static readonly string[] ChimeExtensions = { "aiff", "aif", "aifc", "wav", "caf", "mp3", "m4a", "aac" };

    /// <summary>
    /// 提示音的编号认不认（mac ReminderSound.isValid）：声音名是一段不带 / : NUL、不以点开头、不超过 100 个字的字；「file:文件名」另要扩展名是认得的音频。
    /// mac 个人「声音」文件夹里的、自己选的文件这台没有也留着（到点放默认的）：收拾掉的话下一轮当本机改动同步回去，把 mac 上选的抹掉。
    /// </summary>
    public static bool IsValidChime(string? id)
    {
        if (id is null)
        {
            return false;
        }

        var file = id.StartsWith(ChimeFilePrefix, StringComparison.Ordinal);
        var name = file ? id[ChimeFilePrefix.Length..] : id;
        if (name.Length == 0 || StatusPresets.Length(name) > 100 || name.StartsWith('.') || name.Contains('/') || name.Contains(':') ||
            name.Contains('\0'))
        {
            return false;
        }

        var dot = name.LastIndexOf('.');
        return !file || (dot >= 0 && ChimeExtensions.Contains(name[(dot + 1)..].ToLowerInvariant()));
    }

    /// <summary>
    /// 自己选的提示音文件（PLAN-v16 E2，mac ReminderSound）：拷进数据目录的 reminder-sounds\，20 MB 以内，最多放 30 秒；编号「file:文件名」
    /// 跟着提醒导出、同步，文件不跟（别的电脑上没有时放默认的）。
    /// </summary>
    public const string ChimeFolder = "reminder-sounds";

    public const long MaxChimeBytes = 20L * 1024 * 1024;

    public const int MaxChimeSeconds = 30;

    public static IReadOnlyList<string> ChimeFileExtensions => ChimeExtensions;

    /// <summary>
    /// 编号是自己选的文件时的文件名（只认一段、扩展名认得的）；别的 null。mac 认的名字里能有反斜杠、星号这类 Windows 文件名不许的字（编号照存、
    /// 同步不丢），这里不认：这台不会有那样的文件，也绝不拼成目录外的路径。
    /// </summary>
    public static string? ChimeFileName(string id)
    {
        if (!id.StartsWith(ChimeFilePrefix, StringComparison.Ordinal) || !IsValidChime(id))
        {
            return null;
        }

        var name = id[ChimeFilePrefix.Length..];
        return name.Contains('\\') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' ') ? null : name;
    }

    /// <summary>
    /// 拷进来时用的名字的主干（mac importFile）：冒号换成空格、去掉首尾的点和空格、最多 60 个字；空了叫「提示音」。
    /// 斜杠、反斜杠这类路径字符也换成空格（Windows 的文件名不能带，编号里也不认）。
    /// </summary>
    public static string ChimeStem(string stem)
    {
        var cleaned = new string(stem.Select(ch => ch is ':' or '/' or '\\' or '\0' || Path.GetInvalidFileNameChars().Contains(ch) ? ' ' : ch).ToArray())
            .Trim('.', ' ');
        if (cleaned.Length > 60)
        {
            cleaned = cleaned[..60].Trim('.', ' ');
        }

        return cleaned.Length == 0 ? T("提示音") : cleaned;
    }

    /// <summary>第 index 个候选名（1 = 原名；同名不同内容时 2、3…，mac「下课铃 2.mp3」）。</summary>
    public static string ChimeCandidate(string stem, string extension, int index)
        => (index == 1 ? stem : $"{stem} {index}") + "." + extension.ToLowerInvariant();

    /// <summary>「没理会时再催」能存的值：0 = 不催，或者 1–120（菜单里那几档以外是「自定义…」填的）。</summary>
    public static bool IsValidNag(int minutes) => minutes == 0 || minutes is >= 1 and <= MaxNag;

    /// <summary>编辑框里的叫法；available：自己选的文件这台电脑上有（就只写文件名，不注明放默认的）。</summary>
    public static string ChimeTitle(string id, bool available)
    {
        if (available && ChimeFileName(id) is { } file)
        {
            var dot = file.LastIndexOf('.');
            return dot > 0 ? file[..dot] : file;
        }

        return ChimeTitle(id);
    }

    /// <summary>编辑框里的叫法：Windows 对得上的用 WindowsChimes 的名字，别的（mac 上的个人声音、文件）用文件名，注明这台放默认的。</summary>
    public static string ChimeTitle(string id)
    {
        if (WindowsChimes.FirstOrDefault(chime => chime.Name == id) is { Title: { } title })
        {
            // 同字不同义（「提示」「日历」别处另有英文），按提示音名的显式键取：reminders.chime.glass…
            return L10n.Id(ChimeKey(id), title);
        }

        var name = id.StartsWith(ChimeFilePrefix, StringComparison.Ordinal) ? id[ChimeFilePrefix.Length..] : id;
        var dot = name.LastIndexOf('.');
        return T("{0}（这台电脑放通知声）", dot > 0 ? name[..dot] : name);
    }

    /// <summary>
    /// Windows 上每个提示音名放哪个声音、界面上叫什么（PLAN-v12 第 7 批）：存的照旧是 mac 的名字（同步、导入两边认得），
    /// 放的是 %WINDIR%\Media 里意思最接近的那个，叫法按 Windows 的声音起；文件不在（精简过的系统）就放系统的通知声。
    /// Title 存中文、显示时按 reminders.chime.<名> 翻（ChimeTitle；PLAN-v37 E）。
    /// </summary>
    public static readonly (string Name, string Title, string File)[] WindowsChimes =
    {
        ("Glass", "通知（默认）", "Windows Notify System Generic.wav"),
        ("Ping", "叮", "Windows Ding.wav"),
        ("Tink", "叮当", "ding.wav"),
        ("Pop", "消息", "Windows Notify Messaging.wav"),
        ("Purr", "轻响", "Windows Background.wav"),
        ("Hero", "喝彩", "tada.wav"),
        ("Submarine", "靠近", "Windows Proximity Notification.wav"),
        ("Bottle", "邮件", "Windows Notify Email.wav"),
        ("Funk", "和弦", "chord.wav"),
        ("Frog", "轻推", "Windows Message Nudge.wav"),
        ("Morse", "日历", "Windows Notify Calendar.wav"),
        ("Blow", "提示", "notify.wav"),
        ("Basso", "低音", "Windows Critical Stop.wav"),
        ("Sosumi", "风铃", "chimes.wav"),
    };

    private static string ChimeKey(string name) => "reminders.chime." + name.ToLowerInvariant();

    /// <summary>提示音名 → Windows 的声音文件名（不认识的按默认的那个）。</summary>
    public static string ChimeFile(string name)
        => WindowsChimes.FirstOrDefault(chime => chime.Name == name) is { File: { } file } ? file : WindowsChimes[0].File;

    public static string AlertTitle(string alert) => alert switch
    {
        Reminder.Glow => L10n.Id("reminders.glow", "边框"),
        Reminder.Full => L10n.Id("reminders.full", "全屏"),
        Reminder.Status => L10n.Id("reminders.statusAlert", "进入状态屏"),
        _ => T("轻提醒"),
    };

    /// <summary>详情里选中这一种时下面的一句话（Windows 的说法：轻提醒挂在提示上；提示在屏幕顶部还是底部看「提示显示在」，这里不写死，PLAN-v53）。</summary>
    public static string AlertExplanation(string alert) => alert switch
    {
        Reminder.Glow => T("屏幕四边一圈光，鼠标点得穿，提示同时挂着"),
        // 说法改准（PLAN-v26 E2，mac 0.10.1 U10）：压暗层接住点击、前台在底板上，后面的窗口点不到、打不了字
        Reminder.Full => T("盖住所有屏幕，点不到后面的窗口、也打不了字；点按钮或按 Enter / Esc 收起"),
        Reminder.Status => T("到点进入一个状态，拦住键盘鼠标"),
        _ => T("提示一直挂着，点了「知道了」或「稍后」才收"),
    };

    public static string SoundTitle(string sound) => sound switch
    {
        Reminder.SoundNone => L10n.Id("reminders.noSound", "无"),
        Reminder.SoundSpeak => T("朗读标题"),
        _ => T("提示音"),
    };

    /// <summary>示例：默认都关着，打开才响。id 固定，「恢复示例提醒」按它认。</summary>
    public static IReadOnlyList<Reminder> Examples() => new[]
    {
        new Reminder
        {
            Id = "water", Title = "喝水", Symbol = "hot-beverage", IsOn = false,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.Workdays.ToList(), Every = 60 },
        },
        new Reminder
        {
            Id = "eyes", Title = "休息眼睛", Detail = "看看 6 米外的地方，20 秒", Symbol = "sleeping-face", IsOn = false,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Time = 0, Until = 1440, Every = 20 },
            Alert = Reminder.Full, FullSeconds = 20,
        },
        new Reminder
        {
            Id = "walk", Title = "起来走走", Symbol = "waving-hand", IsOn = false,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Interval, Days = ReminderSchedule.Workdays.ToList(), Every = 45 },
            Alert = Reminder.Glow,
        },
    };

    /// <summary>
    /// 收拾一张列表（mac sanitized）：标题去首尾空白、换行当空格，空的整条丢掉、超过 30 个字截断；说明同样、最多 60 个字、空了就是没有；
    /// 图标不在表情清单里的置空；时间规则收拾一遍；方式、声音认不出的换成默认，几个选项不是可选值的换成默认；
    /// id 为空、太长、重复的丢掉（留先出现的）；最多 50 条。结果可以是空的（用户删光了）。不改传进来的。
    /// </summary>
    public static List<Reminder> Sanitized(IEnumerable<Reminder?> reminders)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<Reminder>();
        foreach (var source in reminders)
        {
            if (source is null)
            {
                continue;
            }

            var reminder = source.Copy();
            reminder.Title = Prefix(StatusPresets.OneLine(reminder.Title), MaxTitle);
            if (reminder.Title.Length == 0 || string.IsNullOrEmpty(reminder.Id) || reminder.Id.Length > MaxId || !seen.Add(reminder.Id))
            {
                continue;
            }

            var detail = Prefix(StatusPresets.OneLine(reminder.Detail), MaxDetail);
            reminder.Detail = detail.Length == 0 ? null : detail;
            // 认 mac 能存的全部（新加的 12 个、动画表情包、系统表情）：这一版画不出的不画，但不能置空再同步回去。
            if (!StatusEmojiCatalog.IsStorable(reminder.Symbol))
            {
                reminder.Symbol = string.Empty;
            }

            reminder.Schedule = (reminder.Schedule ?? new ReminderSchedule()).Sanitized();
            reminder.StatusID ??= string.Empty;
            if (reminder.StatusID.Length > MaxId)
            {
                reminder.StatusID = string.Empty;
            }

            if (!Alerts.Contains(reminder.Alert))
            {
                reminder.Alert = Reminder.Light;
            }

            if (!Sounds.Contains(reminder.Sound))
            {
                reminder.Sound = Reminder.SoundChime;
            }

            if (!FullChoices.Contains(reminder.FullSeconds))
            {
                reminder.FullSeconds = 0;
            }

            if (!IsValidChime(reminder.Chime))
            {
                reminder.Chime = DefaultChime;
            }

            if (reminder.NagMinutes is < 0 or > MaxNag)
            {
                reminder.NagMinutes = 0;
            }

            result.Add(reminder);
            if (result.Count == MaxCount)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>设置里存的 → 列表：没存过（null）是示例；存过的照收拾过的用（可以是空的）。</summary>
    public static List<Reminder> Load(IEnumerable<Reminder?>? stored)
        => stored is null ? Examples().Select(reminder => reminder.Copy()).ToList() : Sanitized(stored);

    /// <summary>
    /// 导入时并进本机的列表（mac merged）：按 id 更新和添加、顺序先照文件里的，本机独有的接在后面（不删）；超过上限时少加文件里新的，
    /// 不挤掉本机的；文件里本机没有、时间已经过了的一次性提醒不加（旧备份里早就点过「知道了」的）。
    /// </summary>
    public static List<Reminder> Merged(IReadOnlyList<Reminder> incoming, IReadOnlyList<Reminder> local, DateTime nowUtc)
    {
        var now = ReminderTime.FromUtc(nowUtc);
        var localIds = local.Select(reminder => reminder.Id).ToHashSet(StringComparer.Ordinal);
        var fresh = incoming.Where(reminder =>
            !localIds.Contains(reminder.Id) && !(reminder.Schedule.Kind == ReminderSchedule.Once && reminder.Schedule.Date <= now));
        var room = Math.Max(0, MaxCount - Sanitized(local).Count);
        var added = Sanitized(fresh).Take(room).Select(reminder => reminder.Id).ToHashSet(StringComparer.Ordinal);
        var kept = incoming.Where(reminder => localIds.Contains(reminder.Id) || added.Contains(reminder.Id));
        return Sanitized(kept.Concat(local.Where(mine => incoming.All(item => item.Id != mine.Id))));
    }

    /// <summary>新加的一条：标题「新提醒」、一次、下一个整点（离现在不到 10 分钟就再下一个）、轻提醒、提示音。</summary>
    public static Reminder New(DateTime nowUtc, TimeZoneInfo zone, string? id = null)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(nowUtc.AddMinutes(10), zone);
        var hour = new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0, DateTimeKind.Unspecified).AddHours(1);
        return new Reminder
        {
            Id = id ?? Guid.NewGuid().ToString().ToUpperInvariant(),
            Title = T("新提醒"),  // 新建那一刻的界面语言写进去，之后就是用户自己的标题（同 mac）
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(ReminderMath.LocalToUtc(hour, zone)) },
        };
    }

    public static List<Reminder> Adding(Reminder reminder, IReadOnlyList<Reminder> list)
        => list.Count < MaxCount ? list.Append(reminder).ToList() : list.ToList();

    /// <summary>
    /// 撤销「知道了」（PLAN-v29 E2，mac Reminder.restoring，4322f41d）：拿掉的那几条按原来的位置放回（从前往后插，位置超出就接在末尾）；
    /// 同一个编号已经在了的、满 MaxCount 之后的不放。
    /// </summary>
    public static List<Reminder> Restoring(IEnumerable<(int Index, Reminder Reminder)> removed, IReadOnlyList<Reminder> list)
    {
        var result = list.ToList();
        foreach (var (index, reminder) in removed.OrderBy(item => item.Index))
        {
            if (result.Count < MaxCount && result.All(item => item.Id != reminder.Id))
            {
                result.Insert(Math.Clamp(index, 0, result.Count), reminder);
            }
        }

        return result;
    }

    public static List<Reminder> Removing(string id, IReadOnlyList<Reminder> list)
        => list.Where(reminder => reminder.Id != id).ToList();

    public static List<Reminder> Moving(string id, int offset, IReadOnlyList<Reminder> list)
    {
        var result = list.ToList();
        var index = result.FindIndex(reminder => reminder.Id == id);
        if (index < 0 || index + offset < 0 || index + offset >= result.Count)
        {
            return result;
        }

        (result[index], result[index + offset]) = (result[index + offset], result[index]);
        return result;
    }

    public static List<Reminder> MissingExamples(IReadOnlyList<Reminder> list)
        => Examples().Where(example => list.All(item => item.Id != example.Id)).ToList();

    public static List<Reminder> RestoringExamples(IReadOnlyList<Reminder> list)
        => list.Concat(MissingExamples(list)).Take(MaxCount).ToList();

    /// <summary>删之前要不要确认：和示例一模一样的不用（开没开不算），自己加的、改过的要。标题、说明是示例的中文或英文写法都算没改过（mac isPristine）。</summary>
    public static bool IsPristine(Reminder reminder)
    {
        var off = reminder.Copy();
        off.IsOn = false;
        if (ExampleTitle(off.Id) is { } title && StatusPresets.Spellings(title).Contains(off.Title))
        {
            off.Title = title;
        }

        if (off.Detail is { } detail && ExampleDetail(off.Id) is { } text && StatusPresets.Spellings(text).Contains(detail))
        {
            off.Detail = text;
        }

        return Examples().Any(example => example.SameAs(off));
    }

    // ---- 示例显示时翻（存的照旧是中文；PLAN-v37 E，mac Reminder.exampleTitle / displayTitle）

    /// <summary>示例的标题（中文原文就是 Examples 里存的）；不是示例给 null。</summary>
    public static string? ExampleTitle(string id) => id switch
    {
        "water" => "喝水",
        "eyes" => "休息眼睛",
        "walk" => "起来走走",
        _ => null,
    };

    /// <summary>示例的说明。</summary>
    public static string? ExampleDetail(string id) => id == "eyes" ? "看看 6 米外的地方，20 秒" : null;

    /// <summary>显示的标题：没改过的示例（存的是中文或英文写法）按界面语言翻（「喝水」在英文界面是 Drink Water），别的照存的写。</summary>
    public static string DisplayTitle(Reminder reminder)
        => ExampleTitle(reminder.Id) is { } title && StatusPresets.Spellings(title).Contains(reminder.Title) ? T(title) : reminder.Title;

    /// <summary>显示的说明（同 DisplayTitle）。</summary>
    public static string? DisplayDetail(Reminder reminder)
        => reminder.Detail is { } detail && ExampleDetail(reminder.Id) is { } text && StatusPresets.Spellings(text).Contains(detail) ? T(text) : reminder.Detail;

    /// <summary>详情改了一条：按 id 换掉。标题只有空白时留着原来的标题。</summary>
    public static List<Reminder> Updating(IReadOnlyList<Reminder> list, Reminder draft)
        => list.Select(stored =>
        {
            if (stored.Id != draft.Id)
            {
                return stored;
            }

            var next = draft.Copy();
            if (StatusPresets.OneLine(draft.Title).Length == 0)
            {
                next.Title = stored.Title;
            }

            return next;
        }).ToList();

    /// <summary>详情里正在改的这一条有什么问题（橙字；null = 没问题）。不拦着改：存进去的是收拾过的。</summary>
    public static string? Problem(Reminder draft, DateTime nowUtc)
    {
        var title = StatusPresets.OneLine(draft.Title);
        if (title.Length == 0)
        {
            return T("还没填标题");
        }

        if (StatusPresets.Length(title) > MaxTitle)
        {
            return T("标题最多 {0} 个字，后面的不会保存", MaxTitle);
        }

        if (StatusPresets.Length(StatusPresets.OneLine(draft.Detail)) > MaxDetail)
        {
            return T("说明最多 {0} 个字，后面的不会保存", MaxDetail);
        }

        if (draft.Schedule.Kind == ReminderSchedule.Once && draft.Schedule.Date <= ReminderTime.FromUtc(nowUtc))
        {
            return T("这个时间已经过了，不会再提醒");
        }

        return draft.Schedule.Kind == ReminderSchedule.Interval && draft.Schedule.WindowMinutes() < draft.Schedule.Every
            ? T("这段时间比间隔还短，可能一次都不提醒")
            : null;
    }

    // ---- 摘要

    /// <summary>列表行的一行小字：什么时候 · 怎么提醒（「工作日 9:00–18:00 每 60 分钟 · 轻提醒」「明天 9:00 · 全屏 20 秒」）。</summary>
    public static string Summary(Reminder reminder, DateTime nowUtc, TimeZoneInfo zone, string? statusTitle = null)
    {
        var how = reminder.Alert switch
        {
            Reminder.Full => reminder.FullSeconds == 0 ? AlertTitle(reminder.Alert) : T("全屏 {0}", DurationTitle(reminder.FullSeconds)),
            Reminder.Status => statusTitle is null ? AlertTitle(reminder.Alert) : T("进入「{0}」", statusTitle),
            _ => AlertTitle(reminder.Alert),
        };
        return ScheduleSummary(reminder.Schedule, nowUtc, zone) + " · " + how;
    }

    /// <summary>「20 秒」「1 分钟」「5 分钟」。</summary>
    public static string DurationTitle(int seconds) => seconds < 60 ? T("{0} 秒", seconds) : T("{0} 分钟", seconds / 60);

    /// <summary>一天里的第几分钟 → 「9:00」「18:30」「24:00」。英文界面按当地的 12 / 24 小时（9:00 AM），1440 是 midnight（同 mac clock）。</summary>
    public static string Clock(int minutes)
        => minutes >= 1440 ? L10n.Id("reminders.midnight", "24:00")
            : L10n.IsEnglish ? DateTime.MinValue.AddMinutes(Math.Max(minutes, 0)).ToString("t", L10n.Culture)
            : $"{minutes / 60}:{minutes % 60:00}";

    /// <summary>「每天」「工作日」「周末」「每周一、三、五」（周一排在前面、周日排最后）。</summary>
    public static string DaysTitle(IReadOnlyList<int> days)
    {
        if (days.SequenceEqual(ReminderSchedule.AllDays))
        {
            return T("每天");
        }

        if (days.SequenceEqual(ReminderSchedule.Workdays))
        {
            return T("工作日");
        }

        if (days.SequenceEqual(new[] { 1, 7 }))
        {
            return T("周末");
        }

        // 星期几的名字跟界面语言：中文「一」「三」，英文「Mon」「Wed」（mac weekdayNames）
        string[] names = L10n.IsEnglish ? L10n.Culture.DateTimeFormat.AbbreviatedDayNames : new[] { "日", "一", "二", "三", "四", "五", "六" };
        var ordered = days.Where(day => day != 1).Concat(days.Contains(1) ? new[] { 1 } : Array.Empty<int>());
        return L10n.Id("reminders.everyWeekdays", "每周{0}", L10n.List(ordered.Select(day => names[day - 1])));
    }

    /// <summary>摘要里「什么时候」那一段。一次的写「今天 9:00」「明天 9:00」「11月5日 9:00」（不是今年的带年份）。</summary>
    public static string ScheduleSummary(ReminderSchedule schedule, DateTime nowUtc, TimeZoneInfo zone)
    {
        switch (schedule.Kind)
        {
            case ReminderSchedule.Once:
            {
                var date = ReminderMath.Local(ReminderTime.ToUtc(schedule.Date), zone);
                var now = ReminderMath.Local(nowUtc, zone);
                var time = L10n.IsEnglish ? date.ToString("t", L10n.Culture) : date.ToString("H:mm", CultureInfo.InvariantCulture);
                if (date.Date == now.Date)
                {
                    return L10n.Id("reminders.today", "今天 {0}", time);
                }

                if (date.Date == now.Date.AddDays(1))
                {
                    return L10n.Id("reminders.tomorrow", "明天 {0}", time);
                }

                var day = date.Year == now.Year ? T("{0:M月d日}", date) : T("{0:yyyy年M月d日}", date);
                return L10n.Id("reminders.dateTime", "{0} {1}", day, time);
            }

            case ReminderSchedule.Weekly:
                return L10n.Id("reminders.weeklyAt", "{0} {1}", DaysTitle(schedule.Days), Clock(schedule.Time));
            case ReminderSchedule.Monthly:
                return T("每月 {0} 号 {1}", schedule.Day, Clock(schedule.Time));
            default:
            {
                // 「工作日 9:00–18:00 每 60 分钟」：哪几天、哪一段时间是前缀（mac intervalWithin），都没有就只写「每 60 分钟」
                var parts = new List<string>(2);
                if (!schedule.Days.SequenceEqual(ReminderSchedule.AllDays))
                {
                    parts.Add(DaysTitle(schedule.Days));
                }

                if (schedule.Time != 0 || schedule.Until != 1440)
                {
                    parts.Add(Clock(schedule.Time) + "–" + Clock(schedule.Until));
                }

                return parts.Count == 0
                    ? T("每 {0} 分钟", schedule.Every)
                    : L10n.Id("reminders.intervalWithin", "{0} 每 {1} 分钟", string.Join(" ", parts), schedule.Every);
            }
        }
    }

    // ---- JSON

    /// <summary>
    /// 同步里的一条（mac SyncRecords.encoder：键排好序、不转义斜杠和非 ASCII，时刻是数字），也是 decodeExact 的比较基准。
    /// 没有说明时不写 detail（Swift 的 Codable 不写 nil）；duringFocus 一定写（mac 0.10.0 起是非可选的 Bool，合成的 Codable 一定写）。
    /// </summary>
    public static string Canonical(Reminder reminder)
    {
        var builder = new StringBuilder(256);
        builder.Append("{\"alert\":");
        CanonicalJson.WriteString(reminder.Alert, builder);
        builder.Append(",\"chime\":");
        CanonicalJson.WriteString(reminder.Chime, builder);
        if (reminder.Detail is { } detail)
        {
            builder.Append(",\"detail\":");
            CanonicalJson.WriteString(detail, builder);
        }

        builder.Append(",\"duringFocus\":").Append(reminder.DuringFocus ? "true" : "false");
        builder.Append(",\"fullSeconds\":").Append(reminder.FullSeconds.ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"id\":");
        CanonicalJson.WriteString(reminder.Id, builder);
        builder.Append(",\"isOn\":").Append(reminder.IsOn ? "true" : "false");
        builder.Append(",\"nagMinutes\":").Append(reminder.NagMinutes.ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"schedule\":").Append(CanonicalSchedule(reminder.Schedule));
        builder.Append(",\"sound\":");
        CanonicalJson.WriteString(reminder.Sound, builder);
        builder.Append(",\"statusID\":");
        CanonicalJson.WriteString(reminder.StatusID, builder);
        builder.Append(",\"symbol\":");
        CanonicalJson.WriteString(reminder.Symbol, builder);
        builder.Append(",\"title\":");
        CanonicalJson.WriteString(reminder.Title, builder);
        builder.Append('}');
        return builder.ToString();
    }

    /// <summary>时间规则那一段；跨过半夜的间隔多一个 overnight（mac 只在跨时写，键排在 kind 后面），别的编出来和以前一样。</summary>
    public static string CanonicalSchedule(ReminderSchedule schedule)
        => $"{{\"date\":{ReminderTime.Number(schedule.Date)},\"day\":{schedule.Day.ToString(CultureInfo.InvariantCulture)}," +
           $"\"days\":[{string.Join(',', schedule.Days.Select(day => day.ToString(CultureInfo.InvariantCulture)))}]," +
           $"\"every\":{schedule.Every.ToString(CultureInfo.InvariantCulture)},\"kind\":\"{schedule.Kind}\"," +
           (schedule.IsOvernight() ? "\"overnight\":true," : string.Empty) +
           $"\"time\":{schedule.Time.ToString(CultureInfo.InvariantCulture)},\"until\":{schedule.Until.ToString(CultureInfo.InvariantCulture)}}}";

    /// <summary>设置导出文件里的一条（键名同 mac，时刻写 ISO 8601 字符串；键的顺序无所谓）。</summary>
    public static void WriteArchive(Utf8JsonWriter writer, Reminder reminder)
    {
        writer.WriteStartObject();
        writer.WriteString("id", reminder.Id);
        writer.WriteString("title", reminder.Title);
        if (reminder.Detail is { } detail)
        {
            writer.WriteString("detail", detail);
        }

        writer.WriteString("symbol", reminder.Symbol);
        writer.WriteBoolean("isOn", reminder.IsOn);
        writer.WriteStartObject("schedule");
        writer.WriteString("kind", reminder.Schedule.Kind);
        writer.WriteString("date", ReminderTime.Iso(reminder.Schedule.Date));
        writer.WriteNumber("time", reminder.Schedule.Time);
        writer.WriteNumber("until", reminder.Schedule.Until);
        writer.WriteStartArray("days");
        foreach (var day in reminder.Schedule.Days)
        {
            writer.WriteNumberValue(day);
        }

        writer.WriteEndArray();
        writer.WriteNumber("day", reminder.Schedule.Day);
        writer.WriteNumber("every", reminder.Schedule.Every);
        if (reminder.Schedule.IsOvernight())
        {
            writer.WriteBoolean("overnight", true);
        }

        writer.WriteEndObject();
        writer.WriteString("alert", reminder.Alert);
        writer.WriteString("statusID", reminder.StatusID);
        writer.WriteNumber("fullSeconds", reminder.FullSeconds);
        writer.WriteString("sound", reminder.Sound);
        writer.WriteString("chime", reminder.Chime);
        writer.WriteNumber("nagMinutes", reminder.NagMinutes);
        writer.WriteBoolean("duringFocus", reminder.DuringFocus);
        writer.WriteEndObject();
    }

    /// <summary>
    /// 读一条（mac 的逐个字段兜底：只有 id 和标题是必须的，别的缺了、类型不对就用默认值；种类不认识的当很久以前的一次）。
    /// 时刻认数字（同步）和 ISO 8601 字符串（导出文件）。之后再过 Sanitized。
    /// </summary>
    public static Reminder? Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || Text(element, "id") is not { } id || Text(element, "title") is not { } title)
        {
            return null;
        }

        var reminder = new Reminder
        {
            Id = id,
            Title = title,
            Detail = Text(element, "detail"),
            Symbol = Text(element, "symbol") ?? string.Empty,
            IsOn = element.TryGetProperty("isOn", out var on) && on.ValueKind is JsonValueKind.True,
            Schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.DistantPast },
            Alert = Text(element, "alert") is { } alert && Alerts.Contains(alert) ? alert : Reminder.Light,
            StatusID = Text(element, "statusID") ?? string.Empty,
            FullSeconds = Integer(element, "fullSeconds") ?? 0,
            Sound = Text(element, "sound") is { } sound && Sounds.Contains(sound) ? sound : Reminder.SoundChime,
            Chime = Text(element, "chime") ?? DefaultChime,
            NagMinutes = Integer(element, "nagMinutes") ?? 0,
            DuringFocus = element.TryGetProperty("duringFocus", out var focus) && focus.ValueKind is JsonValueKind.True,
        };
        if (element.TryGetProperty("schedule", out var schedule) && schedule.ValueKind == JsonValueKind.Object)
        {
            var fallback = new ReminderSchedule();
            var next = new ReminderSchedule
            {
                Time = Integer(schedule, "time") ?? fallback.Time,
                Until = Integer(schedule, "until") ?? fallback.Until,
                Days = schedule.TryGetProperty("days", out var days) && days.ValueKind == JsonValueKind.Array &&
                       days.EnumerateArray().All(day => day.ValueKind == JsonValueKind.Number && day.TryGetInt32(out _))
                    ? days.EnumerateArray().Select(day => day.GetInt32()).ToList()
                    : fallback.Days,
                Day = Integer(schedule, "day") ?? fallback.Day,
                Every = Integer(schedule, "every") ?? fallback.Every,
            };
            if (Text(schedule, "kind") is { } kind && ReminderSchedule.Kinds.Contains(kind))
            {
                next.Kind = kind;
                next.Date = Moment(schedule) ?? fallback.Date;
            }
            else
            {
                next.Kind = ReminderSchedule.Once;
                next.Date = ReminderTime.DistantPast;
            }

            reminder.Schedule = next;
        }

        return reminder;
    }

    /// <summary>一组：一条解不出（缺 id、标题）只丢这一条，不连累整张；不是数组给 null。</summary>
    public static List<Reminder>? ReadList(JsonElement element)
        => element.ValueKind == JsonValueKind.Array
            ? element.EnumerateArray().Select(Read).Where(reminder => reminder is not null).Select(reminder => reminder!).ToList()
            : null;

    private static double? Moment(JsonElement schedule)
    {
        if (!schedule.TryGetProperty("date", out var date))
        {
            return null;
        }

        if (date.ValueKind == JsonValueKind.Number && date.TryGetDouble(out var seconds))
        {
            return seconds;
        }

        // 「0001-01-01T00:00:00Z」是 mac 的 distantPast（mac 的公历在 1582 年之前按儒略历算，比 .NET 的 0001-01-01 早两天），
        // 也是这边 Iso(DistantPast) 写出去的：读回 DistantPast，不然导入一次，间隔 / 每周的提醒在同步里个个都像改过。
        return date.ValueKind == JsonValueKind.String &&
               DateTime.TryParse(date.GetString(), CultureInfo.InvariantCulture,
                   DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed == DateTime.MinValue ? ReminderTime.DistantPast : ReminderTime.FromUtc(DateTime.SpecifyKind(parsed, DateTimeKind.Utc))
            : null;
    }

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Integer(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    private static string Prefix(string text, int count)
    {
        var info = new StringInfo(text);
        return info.LengthInTextElements <= count ? text : info.SubstringByTextElements(0, count);
    }
}
