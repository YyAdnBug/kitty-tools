// 状态屏的一个「状态」（PLAN-v12 N5，照 mac StatusScreen/StatusPreset.swift）：标题、说明、图标、样式、电源、自动结束六项，加一个不变的 id。
// 自带四个：清洁屏幕、请勿触碰、马上回来、清洁键盘（R123）；用户改过的整张列表存在设置里（Settings.StatusScreenPresets，null = 自带的四个），
// 读出来和导入的都过 Sanitized：文件、设置里的值按不可信输入对待。图标是动画表情 id（清单在 StatusEmojiCatalog），
// 字段叫 Symbol、JSON 里的键 symbol 同 mac（mac 第 5 批之前存的是系统符号名，Emoji 里换过来）。
// 样式、电源存字符串（blackout / sign / dim、normal / awake / displayOn），和 mac 的 JSON 一字不差：设置导出文件、同步文件夹两边互读。
// 设置 › 状态屏改列表用的几个纯函数（加、删、挪、恢复自带的、详情改一个）和列表行的摘要也在这里。
// PLAN-v16 E1（mac 0aea7ec8 / 7c203b88）：图标还能是任意一个系统表情（那个字，由系统表情字体画）。JSON 里自带的 16 个照旧放 symbol 键，
// 别的（系统表情、mac 后来加的 12 个、动画表情包的「pack:编号」）放新的 emoji 键、symbol 写空——mac 0.7.x / Windows 旧版收拾 symbol 时会把
// 认不得的置空再同步回来；放在它们不认识的键里，它们的同步认出是更新版本写的、这一类先停。没挑的编出来和以前逐字一样。
// PLAN-v29 R123（mac 0.10.5 efca5e46 issue #61、ab0614f7… issue #60 的 B 线）：第四种样式「不遮屏」（clear：屏幕照常显示、只拦键盘，可选连鼠标），
// 另有「鼠标和触控板也拦」（BlocksPointer，只有不遮屏分）、「显示时间」（ShowsTime，只有告示、透出分）；自带的多一个「清洁键盘」（keys）。
// JSON 照 mac：不遮屏写成 style "dim" + clear:true + pointer（旧版本读成透出照样能用）；不显示时间才写 time:false。别的编出来和以前逐字一样。
// 设置里（settings.json）存的是内存里的样子（Style 就是 "clear"）。
using System.Globalization;
using System.Text;
using System.Text.Json;
using KittyTools.Core.Sync;

namespace KittyTools.Core;

public sealed class StatusPreset
{
    /// <summary>启动器使用记录按它认（改了会丢记录）：自带的固定 clean / busy / back。</summary>
    public string Id { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string? Detail { get; set; }

    /// <summary>表情 id（StatusEmojiCatalog.Ids 里的一个）、动画表情包里的（「pack:编号」）或系统表情（那个字）（IsStorable）；空 = 不要图标。</summary>
    public string Symbol { get; set; } = string.Empty;

    /// <summary>blackout 熄屏（纯黑，什么都不显示）/ sign 告示（黑底大字）/ dim 透出（屏幕压暗 + 大字）。</summary>
    public string Style { get; set; } = StatusPresets.Sign;

    /// <summary>normal 照常 / awake 不睡眠（显示器照常熄）/ displayOn 屏幕常亮（电脑也不睡眠）。</summary>
    public string Power { get; set; } = StatusPresets.Awake;

    /// <summary>几分钟后自动结束（AutoEndChoices 里的一个）；0 = 不结束。</summary>
    public int AutoEndMinutes { get; set; }

    /// <summary>鼠标和触控板也拦（R123，mac blocksPointer）：只在不遮屏样式里有得选，别的样式一直拦（Sanitized 收拾成 true）；键盘一直拦。</summary>
    public bool BlocksPointer { get; set; } = true;

    /// <summary>
    /// 告示下面那一行「几点开始 · 已经多久 / 还剩多久」显示不显示（R123，mac showsTime，issue #61）：只在告示、透出里有得选，
    /// 别的样式收拾成 true。不显示时定了自动结束的也不倒数，到点照样结束。
    /// </summary>
    public bool ShowsTime { get; set; } = true;

    public StatusPreset Copy() => (StatusPreset)MemberwiseClone();

    /// <summary>六项加 id、拦不拦鼠标、显不显示时间都一样（mac 的 Hashable 相等）。</summary>
    public bool SameAs(StatusPreset other)
        => Id == other.Id && Title == other.Title && Detail == other.Detail && Symbol == other.Symbol &&
           Style == other.Style && Power == other.Power && AutoEndMinutes == other.AutoEndMinutes &&
           BlocksPointer == other.BlocksPointer && ShowsTime == other.ShowsTime;
}

public static class StatusPresets
{
    public const string Blackout = "blackout";
    public const string Sign = "sign";
    public const string Dim = "dim";

    /// <summary>不遮屏（R123）：屏幕照常显示、只拦键盘（可选连鼠标），顶上一枚小胶囊说怎么退出。JSON 里写成 dim + clear 键。</summary>
    public const string Clear = "clear";

    public const string Normal = "normal";
    public const string Awake = "awake";
    public const string DisplayOn = "displayOn";

    /// <summary>四种样式，设置里的先后同 mac Look（熄屏、告示、透出、不遮屏）。</summary>
    public static readonly string[] Styles = { Blackout, Sign, Dim, Clear };
    public static readonly string[] Powers = { Normal, Awake, DisplayOn };
    public static readonly int[] AutoEndChoices = { 0, 5, 15, 30, 60 };

    public const int MaxCount = 20;
    public const int MaxTitle = 30;
    public const int MaxDetail = 60;

    /// <summary>id 的长度上限（它会进启动器的使用记录）。</summary>
    public const int MaxId = 64;

    /// <summary>mac 第 5 批之前图标是系统符号：意思对得上的换成对应的表情，对不上的就是没选（hourglass、zzz 正好是现在的 id）。</summary>
    private static readonly Dictionary<string, string> LegacySymbols = new(StringComparer.Ordinal)
    {
        ["sparkles"] = "glowing-star",
        ["hand.raised.fill"] = "raised-hand",
        ["clock.fill"] = "alarm-clock",
        ["moon.fill"] = "sleeping-face",
        ["cup.and.saucer.fill"] = "hot-beverage",
        ["phone.fill"] = "telephone",
        ["person.2.fill"] = "busts",
        ["terminal.fill"] = "robot",
        ["bolt.fill"] = "high-voltage",
    };

    public static IReadOnlyList<StatusPreset> BuiltIn() => new[]
    {
        new StatusPreset
        {
            Id = "clean", Title = "清洁屏幕", Symbol = "glowing-star", Style = Blackout, Power = Normal, AutoEndMinutes = 5,
        },
        new StatusPreset
        {
            Id = "busy", Title = "请勿触碰", Detail = "电脑正在跑任务，别动键盘和鼠标", Symbol = "raised-hand", Style = Dim,
            Power = DisplayOn, AutoEndMinutes = 0,
        },
        new StatusPreset
        {
            Id = "back", Title = "马上回来", Symbol = "alarm-clock", Style = Sign, Power = Awake, AutoEndMinutes = 0,
        },
        // R123（mac issue #60）：擦键盘时屏幕照常显示、只拦键盘，5 分钟兜底自动结束；鼠标留着，按住胶囊两秒就能退出
        new StatusPreset
        {
            Id = "keys", Title = "清洁键盘", Symbol = "glowing-star", Style = Clear, Power = Normal, AutoEndMinutes = 5,
            BlocksPointer = false,
        },
    };

    public static string StyleTitle(string style) => style switch
    {
        Blackout => T("熄屏"),
        Dim => T("透出"),
        Clear => T("不遮屏"),
        _ => T("告示"),
    };

    /// <summary>设置里选中这一种样式时下面的一句话。</summary>
    public static string StyleExplanation(string style) => style switch
    {
        Blackout => T("纯黑，什么都不显示，适合擦屏幕"),
        Dim => T("屏幕压暗，还看得见后面的窗口"),
        Clear => T("屏幕照常显示，只拦键盘"),
        _ => T("黑底大字，看不到屏幕内容"),
    };

    /// <summary>样式下面那一句（mac styleExplanation）：不遮屏按拦不拦鼠标分两种说法。</summary>
    public static string StyleExplanation(StatusPreset preset)
        => preset.Style == Clear && preset.BlocksPointer ? T("屏幕照常显示，拦住键盘、鼠标和触控板") : StyleExplanation(preset.Style);

    /// <summary>这种样式的告示下面有没有那一行时间（mac Look.hasClock）：只有告示、透出有；熄屏什么都不显示，不遮屏的胶囊上没有。</summary>
    public static bool HasClock(string style) => style is Sign or Dim;

    /// <summary>这一次告示下面有没有那一行时间（mac showsClock）。</summary>
    public static bool ShowsClock(StatusPreset preset) => HasClock(preset.Style) && preset.ShowsTime;

    /// <summary>这一次拦不拦鼠标和触控板（mac stopsPointer）：不遮屏看开关，别的样式一直拦。</summary>
    public static bool StopsPointer(StatusPreset preset) => preset.Style != Clear || preset.BlocksPointer;

    public static string PowerTitle(string power) => power switch
    {
        Normal => T("照常"),
        DisplayOn => T("屏幕常亮"),
        _ => T("不睡眠"),
    };

    /// <summary>
    /// 存着的图标值 → 现在的写法（mac emoji(for:)）：能存的（自带的、系统表情、mac 后来加的、动画表情包的）原样留着，旧的系统符号名换成
    /// 对应的表情，其余不认识的置空。
    /// </summary>
    public static string Emoji(string? symbol)
        => symbol is null ? string.Empty
            : StatusEmojiCatalog.IsStorable(symbol) ? symbol
            : LegacySymbols.GetValueOrDefault(symbol, string.Empty);

    /// <summary>JSON 里放在 emoji 键的图标（mac encode：不是 0.7.1 认得的那 16 个、也不是空的；后加的 12 个也在 emoji 键）。</summary>
    public static bool UsesEmojiKey(string symbol) => symbol.Length > 0 && !StatusEmojiCatalog.LegacyIds.Contains(symbol);

    /// <summary>
    /// 把一张列表收拾成能用的：标题去首尾空白、换行当空格，空的整条丢掉、超过 30 个字截断；说明同样收拾、最多 60 个字、空了就是没有；
    /// 图标换成现在的表情 id；样式、电源认不出来的整条丢掉（mac 解不出的同样不要）；自动结束不是可选值的当「不结束」；
    /// id 为空、太长、重复的丢掉（留先出现的）；最多 20 个。结果可能是空的——用的地方（Load）退回自带的。不改传进来的。
    /// </summary>
    public static List<StatusPreset> Sanitized(IEnumerable<StatusPreset?> presets)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<StatusPreset>();
        foreach (var source in presets)
        {
            if (source is null)
            {
                continue;
            }

            var preset = source.Copy();
            preset.Title = Prefix(OneLine(preset.Title), MaxTitle);
            if (preset.Title.Length == 0 || string.IsNullOrEmpty(preset.Id) || preset.Id.Length > MaxId ||
                !Styles.Contains(preset.Style) || !Powers.Contains(preset.Power) || !seen.Add(preset.Id))
            {
                continue;
            }

            var detail = Prefix(OneLine(preset.Detail), MaxDetail);
            preset.Detail = detail.Length == 0 ? null : detail;
            preset.Symbol = Emoji(preset.Symbol);
            if (!AutoEndChoices.Contains(preset.AutoEndMinutes))
            {
                preset.AutoEndMinutes = 0;
            }

            // 只有不遮屏才分拦不拦鼠标、只有告示和透出才分显不显示时间：别的收拾成默认值，内存里的和存下来再读回来的一样（同 mac）
            if (preset.Style != Clear)
            {
                preset.BlocksPointer = true;
            }

            if (!HasClock(preset.Style))
            {
                preset.ShowsTime = true;
            }

            result.Add(preset);
            if (result.Count == MaxCount)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>设置里存的 → 列表：没存过、收拾完一个不剩，都用自带的。</summary>
    public static List<StatusPreset> Load(IEnumerable<StatusPreset?>? stored)
    {
        var presets = stored is null ? new List<StatusPreset>() : Sanitized(stored);
        return presets.Count == 0 ? BuiltIn().Select(preset => preset.Copy()).ToList() : presets;
    }

    /// <summary>
    /// 导入时并进本机的列表（mac merged）：按 id 更新和添加，顺序先照文件里的，本机独有的接在后面（不删：那是用户自己写的东西）；
    /// 超过 MaxCount 的由 Sanitized 截掉后面的。
    /// </summary>
    public static List<StatusPreset> Merged(IReadOnlyList<StatusPreset> incoming, IReadOnlyList<StatusPreset> local)
        => Sanitized(incoming.Concat(local.Where(kept => incoming.All(item => item.Id != kept.Id))));

    /// <summary>「几分钟后自动结束」的叫法：「不结束」「5 分钟」「1 小时」。</summary>
    public static string AutoEndTitle(int minutes)
        => minutes == 0 ? T("不结束") : minutes % 60 == 0 ? T("{0} 小时", minutes / 60) : T("{0} 分钟", minutes);

    /// <summary>
    /// 列表行的一行小字：样式 · 时间 · 电源 · 自动结束，显示时间、照常、不结束的那一段不写（「透出 · 屏幕常亮」「熄屏 · 5 分钟后结束」
    /// 「告示 · 不显示时间 · 不睡眠」）。
    /// </summary>
    public static string Summary(StatusPreset preset)
    {
        var parts = new List<string> { StyleTitle(preset.Style) };
        if (HasClock(preset.Style) && !preset.ShowsTime)
        {
            parts.Add(T("不显示时间"));
        }

        if (preset.Power != Normal)
        {
            parts.Add(PowerTitle(preset.Power));
        }

        if (preset.AutoEndMinutes != 0)
        {
            parts.Add(L10n.Id("statusScreen.endsAfter", "{0}后结束", AutoEndTitle(preset.AutoEndMinutes)));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>新加的状态：标题「新状态」、告示样式、不睡眠、不自动结束、不带图标。</summary>
    public static StatusPreset New(string? id = null) => new()
    {
        Id = id ?? Guid.NewGuid().ToString().ToUpperInvariant(),
        Title = T("新状态"),  // 加的那一刻的界面语言写进去，之后就是用户的（同 mac）
        Style = Sign,
        Power = Awake,
    };

    /// <summary>加到末尾；已经有 MaxCount 个就不加。</summary>
    public static List<StatusPreset> Adding(StatusPreset preset, IReadOnlyList<StatusPreset> list)
        => list.Count < MaxCount ? list.Append(preset).ToList() : list.ToList();

    /// <summary>删掉一个；至少留一个（只剩一个时不删）。</summary>
    public static List<StatusPreset> Removing(string id, IReadOnlyList<StatusPreset> list)
        => list.Count > 1 ? list.Where(preset => preset.Id != id).ToList() : list.ToList();

    /// <summary>上移（-1）/ 下移（+1）一格；到头了、找不到都原样返回。</summary>
    public static List<StatusPreset> Moving(string id, int offset, IReadOnlyList<StatusPreset> list)
    {
        var result = list.ToList();
        var index = result.FindIndex(preset => preset.Id == id);
        if (index < 0 || index + offset < 0 || index + offset >= result.Count)
        {
            return result;
        }

        (result[index], result[index + offset]) = (result[index + offset], result[index]);
        return result;
    }

    /// <summary>列表里缺的自带状态（按 id 认：改过标题的也算还在）。</summary>
    public static List<StatusPreset> MissingBuiltIns(IReadOnlyList<StatusPreset> list)
        => BuiltIn().Where(preset => list.All(item => item.Id != preset.Id)).ToList();

    /// <summary>恢复自带的状态：缺的补到末尾，已有的不动；补到 MaxCount 为止。</summary>
    public static List<StatusPreset> RestoringBuiltIns(IReadOnlyList<StatusPreset> list)
        => list.Concat(MissingBuiltIns(list)).Take(MaxCount).ToList();

    /// <summary>
    /// 删之前要不要确认：和自带的一模一样的不用（「恢复自带的状态」能原样加回来），自己加的、改过的要。
    /// 标题、说明是自带那段话的中文或英文写法都算没改过（英文界面里把标题改成 Clean Screen 也还是原样；mac isPristine）。
    /// </summary>
    public static bool IsPristine(StatusPreset preset)
    {
        var normalized = preset.Copy();
        if (BuiltInTitle(preset.Id) is { } title && Spellings(title).Contains(preset.Title))
        {
            normalized.Title = title;
        }

        if (preset.Detail is { } detail && BuiltInDetail(preset.Id) is { } text && Spellings(text).Contains(detail))
        {
            normalized.Detail = text;
        }

        return BuiltIn().Any(builtIn => builtIn.SameAs(normalized));
    }

    // ---- 自带的四个显示时翻（存进设置、同步、导出的照旧是中文原文；PLAN-v37 E，mac builtInTitle / displayTitle）

    /// <summary>自带的标题（中文原文就是 BuiltIn 里存的）；不是自带的给 null。</summary>
    public static string? BuiltInTitle(string id) => id switch
    {
        "clean" => "清洁屏幕",
        "busy" => "请勿触碰",
        "back" => "马上回来",
        "keys" => "清洁键盘",
        _ => null,
    };

    /// <summary>自带的说明。</summary>
    public static string? BuiltInDetail(string id) => id == "busy" ? "电脑正在跑任务，别动键盘和鼠标" : null;

    /// <summary>一段自带的话有哪几种写法（中文原文、英文）：存着的是其中一种就算没改过（mac spellings；提醒的示例也用它）。</summary>
    // ponytail: 中文界面只认中文写法（不为这几句去建英文表，PLAN-v37「中文界面一次都不建表」）：英文界面改成 Clean Screen 再换回中文界面的，
    //   显示的是存的 Clean Screen、删时要确认。真碰上再把这几句的英文写死在这里。
    public static string[] Spellings(string chinese) => L10n.IsEnglish ? new[] { chinese, L10n.InEnglish(chinese) } : new[] { chinese };

    /// <summary>显示的标题：没改过的自带标题按界面语言翻（「清洁屏幕」在英文界面是 Clean Screen），别的照存的写。</summary>
    public static string DisplayTitle(StatusPreset preset)
        => BuiltInTitle(preset.Id) is { } title && Spellings(title).Contains(preset.Title) ? T(title) : preset.Title;

    /// <summary>显示的说明（同 DisplayTitle）。</summary>
    public static string? DisplayDetail(StatusPreset preset)
        => preset.Detail is { } detail && BuiltInDetail(preset.Id) is { } text && Spellings(text).Contains(detail) ? T(text) : preset.Detail;

    /// <summary>拿去显示的一份（标题、说明换成 DisplayTitle / DisplayDetail，别的不变）：状态屏、选状态的面板、托盘、预览用它，存的不动。</summary>
    public static StatusPreset Displayed(StatusPreset preset)
    {
        var copy = preset.Copy();
        copy.Title = DisplayTitle(preset);
        copy.Detail = DisplayDetail(preset);
        return copy;
    }

    /// <summary>详情改了一个：按 id 换掉。标题只有空白时留着原来的标题（空标题存不下，输入框里删光了重打是常事）。</summary>
    public static List<StatusPreset> Updating(IReadOnlyList<StatusPreset> list, StatusPreset draft)
        => list.Select(stored =>
        {
            if (stored.Id != draft.Id)
            {
                return stored;
            }

            var next = draft.Copy();
            if (OneLine(draft.Title).Length == 0)
            {
                next.Title = stored.Title;
            }

            return next;
        }).ToList();

    /// <summary>详情里正在改的这一份有什么问题（橙字；null = 没问题）。不拦着改：存进去的是收拾过的。</summary>
    public static string? Problem(StatusPreset draft)
    {
        var title = OneLine(draft.Title);
        if (title.Length == 0)
        {
            return T("还没填标题");
        }

        if (Length(title) > MaxTitle)
        {
            return T("标题最多 {0} 个字，后面的不会保存", MaxTitle);
        }

        return Length(OneLine(draft.Detail)) > MaxDetail ? T("说明最多 {0} 个字，后面的不会保存", MaxDetail) : null;
    }

    // ---- JSON（设置导出文件、同步文件夹；键名和 mac 的 Codable 一样，没有说明时不写 detail）

    /// <summary>
    /// 同步文件夹里的一行（PLAN-v12 第 7 批，mac SyncRecords.encoder：键排好序、不转义斜杠，字符串转义同 Swift 的 JSONEncoder），
    /// 和 mac 编出来的一字不差（单测 StatusPresetSyncTests 的 golden 是在 Mac 上真编的）。
    /// </summary>
    public static string Canonical(StatusPreset preset)
    {
        var builder = new StringBuilder(160);
        var clear = preset.Style == Clear;
        builder.Append("{\"autoEndMinutes\":").Append(preset.AutoEndMinutes.ToString(CultureInfo.InvariantCulture));
        if (clear)
        {
            builder.Append(",\"clear\":true");
        }

        if (preset.Detail is { } detail)
        {
            builder.Append(",\"detail\":");
            CanonicalJson.WriteString(detail, builder);
        }

        var custom = UsesEmojiKey(preset.Symbol);
        if (custom)
        {
            builder.Append(",\"emoji\":");
            CanonicalJson.WriteString(preset.Symbol, builder);
        }

        builder.Append(",\"id\":");
        CanonicalJson.WriteString(preset.Id, builder);
        if (clear)
        {
            builder.Append(",\"pointer\":").Append(preset.BlocksPointer ? "true" : "false");
        }

        builder.Append(",\"power\":");
        CanonicalJson.WriteString(preset.Power, builder);
        builder.Append(",\"style\":");
        CanonicalJson.WriteString(WireStyle(preset.Style), builder);
        builder.Append(",\"symbol\":");
        CanonicalJson.WriteString(custom ? string.Empty : preset.Symbol, builder);
        if (!preset.ShowsTime)
        {
            builder.Append(",\"time\":false");
        }

        builder.Append(",\"title\":");
        CanonicalJson.WriteString(preset.Title, builder);
        builder.Append('}');
        return builder.ToString();
    }

    public static void Write(Utf8JsonWriter writer, StatusPreset preset)
    {
        writer.WriteStartObject();
        writer.WriteString("id", preset.Id);
        writer.WriteString("title", preset.Title);
        if (preset.Detail is { } detail)
        {
            writer.WriteString("detail", detail);
        }

        var custom = UsesEmojiKey(preset.Symbol);
        writer.WriteString("symbol", custom ? string.Empty : preset.Symbol);
        writer.WriteString("style", WireStyle(preset.Style));
        writer.WriteString("power", preset.Power);
        writer.WriteNumber("autoEndMinutes", preset.AutoEndMinutes);
        if (custom)
        {
            writer.WriteString("emoji", preset.Symbol);
        }

        if (preset.Style == Clear)
        {
            writer.WriteBoolean("clear", true);
            writer.WriteBoolean("pointer", preset.BlocksPointer);
        }

        if (!preset.ShowsTime)
        {
            writer.WriteBoolean("time", false);
        }

        writer.WriteEndObject();
    }

    /// <summary>JSON 里 style 键写的：不遮屏写成透出（给旧版本看，mac encode），别的原样。</summary>
    private static string WireStyle(string style) => style == Clear ? Dim : style;

    /// <summary>
    /// 读一个（同 mac 的 Codable：除 detail、emoji、clear、pointer、time 外每个键都要有、类型要对；样式、电源认不出来也算解不出）。
    /// 不遮屏在文件里写成 dim + clear:true（style 直接写 clear 的也认，同 mac 的枚举；同步里编回去不一样、照旧算读不懂）；
    /// clear、pointer、time 有就得是 true / false（null 当没有）。
    /// </summary>
    public static StatusPreset? Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !TryString(element, "id", out var id) || !TryString(element, "title", out var title) ||
            !TryString(element, "symbol", out var symbol) || !TryString(element, "style", out var style) ||
            !TryString(element, "power", out var power) || !Styles.Contains(style) || !Powers.Contains(power) ||
            !element.TryGetProperty("autoEndMinutes", out var minutes) || minutes.ValueKind != JsonValueKind.Number ||
            !minutes.TryGetInt32(out var autoEnd))
        {
            return null;
        }

        string? detail = null;
        if (element.TryGetProperty("detail", out var detailElement))
        {
            if (detailElement.ValueKind == JsonValueKind.String)
            {
                detail = detailElement.GetString();
            }
            else if (detailElement.ValueKind != JsonValueKind.Null)
            {
                return null;
            }
        }

        // emoji 键（PLAN-v16 E1）：有就是它（系统表情、mac 后来加的、动画表情包的）
        if (element.TryGetProperty("emoji", out var emojiElement))
        {
            if (emojiElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            symbol = emojiElement.GetString() ?? string.Empty;
        }

        // 不遮屏：style 里写的是透出（给旧版本看的），clear 键说它其实是不遮屏（mac decode）
        if (!TryFlag(element, "clear", out var clear) || !TryFlag(element, "pointer", out var pointer) ||
            !TryFlag(element, "time", out var time))
        {
            return null;
        }

        return new StatusPreset
        {
            Id = id, Title = title, Detail = detail, Symbol = symbol, Style = clear == true ? Clear : style, Power = power,
            AutoEndMinutes = autoEnd, BlocksPointer = pointer ?? true, ShowsTime = time ?? true,
        };
    }

    /// <summary>可有可无的布尔键：没有 = null（返回 true），是 true / false 就是它，别的类型算解不出（返回 false，同 mac decodeIfPresent）。</summary>
    private static bool TryFlag(JsonElement element, string name, out bool? value)
    {
        value = null;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (property.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = property.GetBoolean();
            return true;
        }

        return false;
    }

    /// <summary>一组（设置导出文件里的 statusScreenPresets）：有一个解不出整组算解不出（同 mac：不连累整个文件，只是这组不导）。</summary>
    public static List<StatusPreset>? ReadList(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var list = new List<StatusPreset>();
        foreach (var item in element.EnumerateArray())
        {
            if (Read(item) is not { } preset)
            {
                return null;
            }

            list.Add(preset);
        }

        return list;
    }

    private static bool TryString(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    // ---- 文字

    /// <summary>
    /// 换行当空格、去首尾空白（mac oneLine：components(separatedBy: .newlines) 按每个换行字符切，\r\n 是两个空格）。
    /// U+2028 / U+2029 只能写成转义：原字符在 C# 里算换行，写在字符字面量里编不过。
    /// </summary>
    public static string OneLine(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(c is '\n' or '\v' or '\f' or '\r' or '\u0085' or '\u2028' or '\u2029' ? ' ' : c);
        }

        return builder.ToString().Trim();
    }

    /// <summary>按「字」（字形簇，emoji 和带声调的字母算一个）数长度，同 mac 的 String.count。</summary>
    public static int Length(string text) => new StringInfo(text).LengthInTextElements;

    private static string Prefix(string text, int count)
    {
        var info = new StringInfo(text);
        return info.LengthInTextElements <= count ? text : info.SubstringByTextElements(0, count);
    }
}

/// <summary>状态屏的动画表情清单（mac StatusEmoji 的 choices / legacyIDs / eyes / dim / plated；素材在 App 的 Resources\StatusEmoji）。</summary>
public static class StatusEmojiCatalog
{
    /// <summary>
    /// 可选的 28 个（设置里的图标格子按这个顺序；后 12 个是 mac 2026-11-04 加的，R107 起 Windows 也带素材）；Name 是读屏读的中文名。
    /// id 只能往后加、不能改（存在状态和提醒里）。
    /// </summary>
    public static readonly (string Id, string Name)[] Choices =
    {
        ("raised-hand", "举手"), ("waving-hand", "挥手"), ("glowing-star", "发光的星"), ("alarm-clock", "闹钟"),
        ("hourglass", "沙漏"), ("hot-beverage", "热饮"), ("zzz", "Zzz"), ("sleeping-face", "睡觉"),
        ("shushing-face", "嘘"), ("busts", "开会"), ("telephone", "电话"), ("rocket", "火箭"), ("robot", "机器人"),
        ("fire", "火"), ("high-voltage", "闪电"), ("black-cat", "黑猫"),
        ("cook", "厨师"), ("person-running", "跑步"), ("automobile", "汽车"), ("health-worker", "医护"), ("droplet", "水滴"),
        ("student", "学生"), ("lotus-position", "打坐"), ("party-popper", "礼花"), ("office-worker", "上班"),
        ("person-walking", "走路"), ("birthday-cake", "生日蛋糕"), ("thumbs-up", "点赞"),
    };

    public static readonly HashSet<string> Ids = new(Choices.Select(choice => choice.Id), StringComparer.Ordinal);

    /// <summary>
    /// mac 0.7.1 认得的那 16 个（前 16 个，mac legacyIDs）：状态的 JSON 里只有它们放在 symbol 键，别的（后加的 12 个、动画表情包里的、
    /// 系统表情）放在 emoji 键——0.7.x 收拾 symbol 时会把认不得的置空再同步回来。
    /// </summary>
    public static readonly HashSet<string> LegacyIds = new(Choices.Take(16).Select(choice => choice.Id), StringComparer.Ordinal);

    /// <summary>动画表情包里挑的存成「pack:编号」。</summary>
    public const string PackPrefix = "pack:";

    /// <summary>
    /// 提醒的图标能存的值（mac StatusEmoji.isValid）：空、自带的、动画表情包（只看写法）、系统表情。
    /// 同步、导入来的按不可信输入认；这一版画不出的不置空，不然收拾掉再同步回去会把 mac 上挑的抹掉。
    /// </summary>
    public static bool IsStorable(string symbol)
        => symbol.Length == 0 || Ids.Contains(symbol) || IsPackSymbol(symbol) || IsCustom(symbol);

    /// <summary>「pack:」后面 1…64 个 [a-z0-9-]（mac isPackSymbol：不看这一版有没有这个编号）。</summary>
    public static bool IsPackSymbol(string symbol)
        => symbol.StartsWith(PackPrefix, StringComparison.Ordinal) && IsPackId(symbol[PackPrefix.Length..]);

    /// <summary>表情包里的编号的写法：1…64 个 [a-z0-9-]（下载地址、缓存文件名都拿它拼，不能带别的字）。</summary>
    public static bool IsPackId(string id)
        => id.Length is >= 1 and <= 64 && id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>
    /// mac 挑的系统表情（存的就是那个字，mac StatusEmoji.isCustom）：正好一个字、UTF-8 不超过 64 字节、是表情——一个码位的要「默认就画成表情」
    /// （Emoji_Presentation），多个码位的（变体、组合、肤色、旗子、键帽）首字是表情（Emoji）。表情码段 U+1F000–1FAFF 里的都算（含还没收进表的，
    /// 同 mac 对没分配的码位的处理）。REVIEW R86 的观察（2026-11-16）：原来 U+2000 以上的符号（So）都算，★ 这种 mac 不认的字同步到 Mac 被置空、
    /// 再当本机改动传回来，用户选的图标没了；现在照 mac 收。
    /// ponytail: .NET 读不到 Unicode 的 Emoji 属性，BMP 里那两张表照 Unicode 15 的 emoji-data.txt 抄成码段（下面 EmojiPresentation / EmojiBmp）；
    /// 以后 Unicode 在 BMP 加了表情再补，表情码段外的新码位最坏是这边不认（mac 认的这边置空）。
    /// </summary>
    public static bool IsCustom(string symbol)
    {
        if (symbol.Length == 0 || Encoding.UTF8.GetByteCount(symbol) > 64 || StatusPresets.Length(symbol) != 1 ||
            !Rune.TryGetRuneAt(symbol, 0, out var first))
        {
            return false;
        }

        var plane = first.Value is >= 0x1F000 and <= 0x1FAFF;
        return first.Utf16SequenceLength == symbol.Length
            ? plane || InRanges(first.Value, EmojiPresentation)
            : plane || InRanges(first.Value, EmojiPresentation) || InRanges(first.Value, EmojiBmp);
    }

    private static bool InRanges(int value, (int From, int To)[] ranges) => ranges.Any(range => value >= range.From && value <= range.To);

    /// <summary>BMP 里默认画成表情的（Emoji_Presentation=Yes，emoji-data.txt）。</summary>
    private static readonly (int From, int To)[] EmojiPresentation =
    {
        (0x231A, 0x231B), (0x23E9, 0x23EC), (0x23F0, 0x23F0), (0x23F3, 0x23F3), (0x25FD, 0x25FE), (0x2614, 0x2615), (0x2648, 0x2653),
        (0x267F, 0x267F), (0x2693, 0x2693), (0x26A1, 0x26A1), (0x26AA, 0x26AB), (0x26BD, 0x26BE), (0x26C4, 0x26C5), (0x26CE, 0x26CE),
        (0x26D4, 0x26D4), (0x26EA, 0x26EA), (0x26F2, 0x26F3), (0x26F5, 0x26F5), (0x26FA, 0x26FA), (0x26FD, 0x26FD), (0x2705, 0x2705),
        (0x270A, 0x270B), (0x2728, 0x2728), (0x274C, 0x274C), (0x274E, 0x274E), (0x2753, 0x2755), (0x2757, 0x2757), (0x2795, 0x2797),
        (0x27B0, 0x27B0), (0x27BF, 0x27BF), (0x2B1B, 0x2B1C), (0x2B50, 0x2B50), (0x2B55, 0x2B55),
    };

    /// <summary>BMP 里是表情、但默认画成文字的（Emoji=Yes 而 Emoji_Presentation=No）：要带 U+FE0F / 键帽才算；数字、#、* 只在组合里算。</summary>
    private static readonly (int From, int To)[] EmojiBmp =
    {
        (0x0023, 0x0023), (0x002A, 0x002A), (0x0030, 0x0039), (0x00A9, 0x00A9), (0x00AE, 0x00AE), (0x203C, 0x203C), (0x2049, 0x2049),
        (0x2122, 0x2122), (0x2139, 0x2139), (0x2194, 0x2199), (0x21A9, 0x21AA), (0x2328, 0x2328), (0x23CF, 0x23CF), (0x23ED, 0x23EF),
        (0x23F1, 0x23F2), (0x23F8, 0x23FA), (0x24C2, 0x24C2), (0x25AA, 0x25AB), (0x25B6, 0x25B6), (0x25C0, 0x25C0), (0x25FB, 0x25FC),
        (0x2600, 0x2604), (0x260E, 0x260E), (0x2611, 0x2611), (0x2618, 0x2618), (0x261D, 0x261D), (0x2620, 0x2620), (0x2622, 0x2623),
        (0x2626, 0x2626), (0x262A, 0x262A), (0x262E, 0x262F), (0x2638, 0x263A), (0x2640, 0x2640), (0x2642, 0x2642), (0x265F, 0x2660),
        (0x2663, 0x2663), (0x2665, 0x2666), (0x2668, 0x2668), (0x267B, 0x267B), (0x267E, 0x267E), (0x2692, 0x2692), (0x2694, 0x2697),
        (0x2699, 0x2699), (0x269B, 0x269C), (0x26A0, 0x26A0), (0x26A7, 0x26A7), (0x26B0, 0x26B1), (0x26C8, 0x26C8), (0x26CF, 0x26CF),
        (0x26D1, 0x26D1), (0x26D3, 0x26D3), (0x26E9, 0x26E9), (0x26F0, 0x26F1), (0x26F4, 0x26F4), (0x26F7, 0x26F9), (0x2702, 0x2702),
        (0x2708, 0x2709), (0x270C, 0x270D), (0x270F, 0x270F), (0x2712, 0x2712), (0x2714, 0x2714), (0x2716, 0x2716), (0x271D, 0x271D),
        (0x2721, 0x2721), (0x2733, 0x2734), (0x2744, 0x2744), (0x2747, 0x2747), (0x2763, 0x2764), (0x27A1, 0x27A1), (0x2934, 0x2935),
        (0x2B05, 0x2B07), (0x3030, 0x3030), (0x303D, 0x303D), (0x3297, 0x3297), (0x3299, 0x3299),
    };

    /// <summary>有人碰键盘鼠标时从屏幕边冒出来的那双眼睛：不在可选的里面。</summary>
    public const string Eyes = "eyes";

    /// <summary>颜色很深、在黑底上几乎看不见的（「开会」的剪影）：告示上垫一团柔和的亮光。</summary>
    public static readonly HashSet<string> Dim = new(StringComparer.Ordinal) { "busts" };

    /// <summary>当小图标用时深色外观下几乎看不见的：垫一块浅底（白 0.88，表情缩到 84%）。</summary>
    public static readonly HashSet<string> Plated = new(StringComparer.Ordinal) { "busts", "black-cat" };

    /// <summary>读屏读的名字（表里存中文、显示时 T）。</summary>
    public static string? Name(string id) => Choices.FirstOrDefault(choice => choice.Id == id).Name is { } name ? T(name) : null;

    public static bool NeedsPlate(string id, bool dark) => dark && Plated.Contains(id);
}
