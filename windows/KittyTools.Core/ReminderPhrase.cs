// 启动器里一句话建提醒（PLAN-v12 N6，照 mac Reminders/ReminderPhrase.swift 到 4322f41d（0.10.5 产品体检第 6 批 C4），纯函数，单测锁住）：
// 「提醒 10分钟 喝水」「tx 明天9点 交周报」「提醒 下午3点半 开会」「remind me in 10 min to stretch」。关键词「提醒」「tx」「remind」后面要有空格
// （这三个词也不能再当网页搜索的关键词，WebSearch.ReservedKeywords）；remind 后面可带 me（mac f6a3f7e8）。
// 认的写法：
// - 多久之后：10分钟 / 10分 / 10m / 半小时 / 一刻钟 / 1小时 / 1.5小时 / 1个半小时 / 1小时20分 / 2h，后面可带「后 / 以后 / 之后」；
//   英文（mac f6a3f7e8，0.10.0）：10 min / 10 minutes / 2 h / 1.5 hours / half an hour / an hour，前面可带 in、后面可带 later / from now；
//   an hour 这类词前后紧挨着英文字母的不算（「clean hourglass」「plan hour-long」，mac 1df3d20b）；
// - 哪天：今天 / 明天 / 后天 / 大后天、今晚 / 明晚 / 今早 / 明早、周五 / 星期五 / 礼拜五（今天就是周五而时间还没过就是今天，否则下一个）、
//   下周一、12月25日（过了就是明年）；
// - 几点：9点 / 9点半 / 9点15 / 9点5分 / 9:30，前面可带 早上 / 上午 / 中午 / 下午 / 傍晚 / 晚上 / 凌晨；「点」和分钟之间不许有空格、
//   不带「分」时分钟要两位；只写「9点」没说上午下午时取最近的那个将来时刻（只有 1–11 点两可）；只写哪天没写几点 = 那天 9:00，
//   写了「中午 / 下午 / 晚上」没写几点 = 12 / 15 / 20 点。
// - 英文的哪天几点（mac 4322f41d）：today / tonight / tomorrow（tmrw、tmr）、monday…sunday（mon tue wed thu fri 也认）、next monday，
//   几点是 at 3、3pm、9:30、10:30am（12 小时制：12am = 0 点、12pm = 12 点）；没写哪天也没写 am / pm 的 1–11 点同中文取最近的将来时刻，
//   没写几点 = 9:00（tonight 20:00），「tonight 8」= 20:00。光写一个数（「tomorrow 3 things」）不算几点，没写哪天时要带 at、am / pm 或分钟才算。
//   中文、英文各认一遍，都认出来时取先出现的、同一处取长的。ponytail: sat / sun 是常用词，不当星期的缩写（要写 saturday / sunday）。
// - 两样都有时按先出现的那个。
// - 上面这些位置上的数字也能写汉字（PLAN-v76 R520，mac 0fe8ecc0：「明天下午五点」原来认成 15:00）：「五点」「八点二十五分」「三点一刻」「两个半小时」
//   「十一小时」「十二月二十五日」，先换成阿拉伯数字的一份（Digits）再照上面认，认出来的范围换回原文——标题里的字不改写。
//   「买一点水果」「三点水」「十分重要」「一会儿」里的不算。
// 不认：年份、农历、一百以上的汉字数字。全角数字和冒号先换成半角。
// - 重复的（mac 4322f41d）：「每天 / 每晚 / 天天 / 工作日 / 周末 / 每周五 / 每周一三五 / 每月1号 / 每隔45分钟 / 每半小时 / 每小时」
//   「every day / daily / weekdays / every monday / every evening / weekly / monthly / every 30 min / hourly」：Parse 不建（给 null），
//   Repeating 认成详情页的一份草稿（时间规则 + 标题），调用方推进 设置 › 提醒、用户看一眼再添加；认不出是哪种的（「每隔一天」「every other day」）
//   只有 IsRepeating 是 true，照旧提示去设置里建。「每」后面要跟着时间单位才算（「检查每一项」不算），英文的 daily / weekly… 只在开头或挨着钟点时算。
// 时间去掉之后剩下的就是标题（开头的 to 去掉），没剩下就是「时间到了」。
// ponytail: .NET 的 \b 把汉字也当单词字符（mac 一部分是 Swift 正则，按 UAX#29 分词）：英文紧贴着汉字写（「every day喝水」）时可能认不出，
// 中间有空格就一样；真有人这么写再把 \b 换成只看 ASCII 字母的前后断言。
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class ReminderPhrase
{
    /// <summary>启动器的关键词（不分大小写；后面要有空格）。</summary>
    public static readonly string[] Keywords = { "提醒", "tx", "remind" };

    /// <summary>没写内容时的标题（建的那一刻的界面语言写进去，同 mac）。</summary>
    public static string DefaultTitle => T("时间到了");

    /// <summary>「提醒 …」后面的部分；只输关键词（没空格）、不是这几个关键词开头的给 null。「remind me …」的 me 不算内容。</summary>
    public static string? Query(string text)
    {
        foreach (var keyword in Keywords)
        {
            if (text.StartsWith(keyword + " ", StringComparison.OrdinalIgnoreCase))
            {
                var rest = text[keyword.Length..].Trim();
                return keyword == "remind" && RemindMe().Match(rest) is { Success: true } me ? rest[me.Length..] : rest;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^me(?:\s+|$)", RegexOptions.IgnoreCase)]
    private static partial Regex RemindMe();

    /// <summary>只输了关键词：出补全提示。</summary>
    public static bool IsKeyword(string text) => Keywords.Contains(text.Trim().ToLowerInvariant());

    /// <summary>
    /// 写的是重复的提醒（「每天9点 吃药」「每隔一小时」「每45分钟」）：启动器不直接建——认得出的（Repeating）推进详情页，认不出的提示去设置里建。
    /// 「每」后面要跟着时间单位才算（「检查每一项」「把每一份合同签了」不算）；天天、工作日只在开头算（「工作日报」不算）；
    /// 英文的 daily / weekly / weekdays… 只在开头、或紧挨着钟点时算（「send the weekly report」「in 30 min weekly sync」不算）。
    /// </summary>
    public static bool IsRepeating(string raw) => RepeatPattern().IsMatch(new Digits(raw).Text);

    // mac 是四段（三段 Swift 正则 + standaloneRepeat）各 contains 一次，这里并成一条：
    // 每…单位 | 开头的天天 / 工作日 | every + 单位或星期 | 开头的 daily… | daily… + 钟点 | 钟点 + daily…
    [GeneratedRegex(
        @"每\s*(?:隔\s*)?(?:个\s*)?(?:[0-9]+(?:\.[0-9]+)?|半|几|[一二两三四五六七八九十]+)?\s*(?:个\s*)?(?:半\s*)?(?:分钟|分(?!钱)|小时|钟头|刻钟|天|日|周|星期|礼拜|月|晚|早|工作日)" +
        @"|^\s*(?:天天|工作日)" +
        @"|\bevery\s+(?:day|week|month|hour|half|morning|evening|night|weekday|weekend|other|mon|tue|wed|thu|fri|sat|sun|[0-9])" +
        @"|^\s*(?:daily|hourly|everyday|weekdays|weekends|weekly|monthly)\b" +
        @"|\b(?:daily|hourly|everyday|weekdays|weekends|weekly|monthly)\s+(?:at\s+)?(?:[0-9]{1,2}(?::[0-9]{2})?\s*[ap]\.?m\.?|[0-9]{1,2}:[0-9]{2})(?![a-z0-9])" +
        @"|(?:[0-9]{1,2}(?::[0-9]{2})?\s*[ap]\.?m\.?|[0-9]{1,2}:[0-9]{2})\s+(?:on\s+)?(?:daily|hourly|everyday|weekdays|weekends|weekly|monthly)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex RepeatPattern();

    /// <summary>解析一句话（关键词后面的部分）：认不出时间、写的是重复的给 null。算出来的时刻可能已经过了，调用方自己看。</summary>
    public static (DateTime At, string Title)? Parse(string raw, DateTime nowUtc, TimeZoneInfo zone)
    {
        var text = HalfWidth(raw);
        if (IsRepeating(text))
        {
            return null;
        }

        var span = Duration(text);
        var point = Moment(text, nowUtc, zone);
        if (span is { } duration && (point is null || duration.Start < point.Value.Start))
        {
            return (nowUtc.AddMinutes(duration.Minutes), Title(text, duration.Start, duration.Length));
        }

        return point is { } moment ? (moment.At, Title(text, moment.Start, moment.Length)) : null;
    }

    /// <summary>全角数字和冒号换成半角（别的全角标点不动：标题里的「，」照旧）。</summary>
    public static string HalfWidth(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            builder.Append(ch switch
            {
                >= '０' and <= '９' => (char)(ch - 0xFF10 + '0'),
                '：' => ':',
                _ => ch,
            });
        }

        return builder.ToString();
    }

    // ---- 汉字数字（mac 0fe8ecc0，2027-01-01）

    /// <summary>
    /// 汉字写的钟点、时长、几月几日换成阿拉伯数字的一份（「明天下午五点半」→「明天下午5点半」），只拿来认时间；认出来的范围用 Original 换回原文的，
    /// 标题里的字不动。只换时间位置上的：后面跟着 点 / 小时 / 分钟 / 刻 / 月…日 的那一串，而且整串是一个 0–99 的数（「三四点」「一两个小时」照旧不认）。
    /// 星期几的一二三不换（「周三三点」= 周三 + 三点）。已经是阿拉伯数字的原样，所以换过的再换一遍还是它。
    /// mac 的占有量词（++、*+）.NET 没有，写成一样意思的原子组 (?&gt;…)。
    /// </summary>
    private sealed partial class Digits
    {
        private const string Han = "零〇一二两三四五六七八九十";

        /// <summary>钟点前面的时间词的最后一个字：今天 / 每天、下午、早上 / 晚上 / 晚（八点）、凌晨 / 早晨、周末、25日 / 5号，到 / 至 / 在 / 于 / 约（八点）。</summary>
        private const string TimeWords = "天午上早晚晨末日号到至在于约";

        /// <summary>Text 的每个字（连末尾）在原文的哪个位置。</summary>
        private readonly List<int> _origins = new();

        public Digits(string source)
        {
            var text = new StringBuilder(source.Length);
            var end = 0;
            foreach (var (start, length, digits) in Replacements(source))
            {
                // 同一处几样都认出来时排在前面的那样算
                if (start < end)
                {
                    continue;
                }

                text.Append(source, end, start - end).Append(digits);
                _origins.AddRange(Enumerable.Range(end, start - end));
                _origins.AddRange(Enumerable.Repeat(start, digits.Length));
                end = start + length;
            }

            Text = text.Append(source, end, source.Length - end).ToString();
            _origins.AddRange(Enumerable.Range(end, source.Length - end + 1));
        }

        public string Text { get; }

        /// <summary>在 Text 里认出来的一段，在原文的哪一段。</summary>
        public (int Start, int Length) Original(int start, int length) => (_origins[start], _origins[start + length] - _origins[start]);

        /// <summary>几点几分。组：1 汉字的钟点  2 钟 / 半 / 整  3 几分的几  4 一刻 / 三刻  5 不带「分」的两位分钟（后面不能是「二十个人」「十二号」这类）。</summary>
        [GeneratedRegex(
            "(?<![" + Han + "0-9])(?:((?>[" + Han + @"]+))|[0-9]{1,2})(?>\s*)点(?:(钟|半|整(?=\s|$))|((?>[" + Han +
            @"]+))(?=分)|([一三])刻|(零[一二三四五六七八九]|[二三四五]?十[一二三四五六七八九]|[二三四五]十)(?![" + Han + "个号楼人]))?")]
        private static partial Regex ClockPattern();

        /// <summary>「一点五小时」：点后面的是小数。</summary>
        [GeneratedRegex(
            "(?<![" + Han + "0-9])((?>[" + Han + @"]+))点([一二三四五六七八九])(?=(?>\s*)(?:个(?>\s*))?(?:小时|钟头))")]
        private static partial Regex DecimalPattern();

        /// <summary>
        /// 多久：小时、分钟、「十分后」、「两小时二十分」的后一半、几刻钟（组 2 的「刻」一起换掉）。「几十分钟」「第三小时」「一百二十分钟」不算。
        /// </summary>
        [GeneratedRegex(
            "(?<![" + Han + "0-9.几第数百千万])((?>[" + Han +
            @"]+))(?:(?=(?>\s*)(?:个(?>\s*))?(?:半(?>\s*))?(?:小时|钟头)|(?>\s*)分钟|(?>\s*)分(?:以后|之后|后))|(?<=(?:小时|钟头)[" + Han +
            @"]{1,3})(?=(?>\s*)分)|(刻)(?=钟))")]
        private static partial Regex SpanPattern();

        /// <summary>几月几日、每月几号。</summary>
        [GeneratedRegex(
            "(?<![" + Han + "0-9])(?:((?>[" + Han + @"]+))|[0-9]{1,2}|每(?>\s*)(?:个(?>\s*))?)(?>\s*)月(?>\s*)(?:((?>[" + Han +
            @"]+))|[0-9]{1,2})(?>\s*)[日号]")]
        private static partial Regex DatePattern();

        /// <summary>「早一点睡」「晚一点出门」不是几点；「今晚一点」「明早一点」才是。</summary>
        [GeneratedRegex("(?:^|[^今明后每当])[早晚]$")]
        private static partial Regex RatherPattern();

        /// <summary>前面（不一定紧挨着）是星期几：「每周一三五三点」。</summary>
        [GeneratedRegex(@"(?:周|星期|礼拜)[一二三四五六日天、,，和及\s]*$")]
        private static partial Regex AfterWeekPattern();

        /// <summary>「一点点」「一点儿」「一点也不」「一点一滴」。</summary>
        [GeneratedRegex("^(?:[点都也]|儿(?!子)|一滴)")]
        private static partial Regex OneIdiomPattern();

        /// <summary>「两点一线」「三点水」。</summary>
        [GeneratedRegex(@"^(?:一线|水(?=$|\s|旁|部))")]
        private static partial Regex FewIdiomPattern();

        /// <summary>要换的几处（原文的范围 → 数字），按先后；同一处几样都认出来时排在前面的那样算（小数、钟点、时长、日期；OrderBy 是稳定的）。</summary>
        private static IEnumerable<(int Start, int Length, string Digits)> Replacements(string source)
        {
            var found = new List<(int Start, int Length, string Digits)>();
            bool Add(int start, int length, int limit, bool twoDigits = false)
            {
                if (Number(source.Substring(start, length)) is not { } value || value > limit)
                {
                    return false;
                }

                found.Add((start, length, value.ToString(twoDigits ? "00" : "0", CultureInfo.InvariantCulture)));
                return true;
            }

            foreach (Match match in DecimalPattern().Matches(source))
            {
                var whole = match.Groups[1];
                var tenths = match.Groups[2];
                if (Number(whole.Value) is { } value && Number(tenths.Value) is { } part)
                {
                    found.Add((whole.Index, tenths.Index + tenths.Length - whole.Index, string.Create(CultureInfo.InvariantCulture, $"{value}.{part}")));
                }
            }

            foreach (Match match in ClockPattern().Matches(source))
            {
                var hour = match.Groups[1];
                if (hour.Success &&
                    (HourRange(source, hour.Index, hour.Length, match.Index + match.Length) is not { } taken || !Add(taken.Start, taken.Length, 99)))
                {
                    continue;
                }

                if (match.Groups[3] is { Success: true } minutes)
                {
                    Add(minutes.Index, minutes.Length, 99);
                }

                if (match.Groups[5] is { Success: true } bare)
                {
                    Add(bare.Index, bare.Length, 59, twoDigits: true);
                }

                if (match.Groups[4] is { Success: true } quarter)
                {
                    found.Add((quarter.Index, 2, quarter.Value == "一" ? "15" : "45"));
                }
            }

            foreach (Match match in SpanPattern().Matches(source))
            {
                var count = match.Groups[1];
                if (!match.Groups[2].Success)
                {
                    Add(count.Index, count.Length, 99);
                }
                else if (Number(count.Value) is { } value)
                {
                    found.Add((count.Index, count.Length + 1, string.Create(CultureInfo.InvariantCulture, $"{value * 15}分")));
                }
            }

            foreach (Match match in DatePattern().Matches(source))
            {
                if (match.Groups[1] is { Success: true } month)
                {
                    Add(month.Index, month.Length, 12);
                }

                if (match.Groups[2] is { Success: true } day)
                {
                    Add(day.Index, day.Length, 31);
                }
            }

            return found.OrderBy(item => item.Start).ToList();
        }

        /// <summary>「点」前面那一串汉字数字里算钟点的那几个字；不是在说几点的给 null。end：点和后面的分钟到哪儿为止。</summary>
        private static (int Start, int Length)? HourRange(string source, int start, int length, int end)
        {
            var before = source[..start];
            var word = source.Substring(start, length);
            if (before.EndsWith('第') || (word == "一" && RatherPattern().IsMatch(before)))
            {
                return null;
            }

            // 紧跟着「周 / 星期 / 礼拜」的头一个字是星期几：「周二十点」= 周二 + 十点；「每周一三五三点」取最后能当钟点的那几个字
            var weekday = new[] { "周", "星期", "礼拜" }.Any(name => before.EndsWith(name, StringComparison.Ordinal));
            if (weekday || Number(word) is null)
            {
                if (!weekday && !AfterWeekPattern().IsMatch(before[Math.Max(0, before.Length - 20)..]))
                {
                    return null;
                }

                for (var skipped = Math.Max(length - 3, 1); skipped < length; skipped++)
                {
                    if (Number(word[skipped..]) is < 24)
                    {
                        return (start + skipped, length - skipped);
                    }
                }

                return null;
            }

            // 点后面写了「钟 / 半 / 整 / 几分 / 一刻」，或者前面是时间词（明天、下午、周末、25日、到、在）：一定是几点
            var after = source[end..];
            if (source[end - 1] != '点' || (before.Length > 0 && TimeWords.Contains(before[^1])))
            {
                return (start, length);
            }

            // 前面紧挨着别的汉字：「开会三点」算，「买一点」「提三点意见」不算
            if (before.Length > 0 && Pinyin.IsHan(before[^1]))
            {
                return word != "一" && (after.Length == 0 || !Pinyin.IsHan(after[0])) ? (start, length) : null;
            }

            // 打头的（或前面是空格、标点）：除了几个固定的词都算
            var isIdiom = word switch
            {
                "一" => OneIdiomPattern().IsMatch(after),
                "两" or "三" => FewIdiomPattern().IsMatch(after),
                _ => false,
            };
            return isIdiom ? null : (start, length);
        }

        /// <summary>「五」「零五」「十一」「二十五」→ 5、5、11、25；不是一个 0–99 的数（「三四」）给 null。</summary>
        private static int? Number(string word)
        {
            static int? Digit(string part)
            {
                if (part.Length != 1)
                {
                    return null;
                }

                var value = part == "〇" ? 0 : part == "两" ? 2 : "零一二三四五六七八九".IndexOf(part[0]);
                return value < 0 ? null : value;
            }

            var parts = word.Split('十');
            if (parts.Length == 1)
            {
                return Digit(word.Length == 2 && Digit(word[..1]) == 0 ? word[1..] : word);
            }

            if (parts.Length != 2)
            {
                return null;
            }

            var tens = parts[0].Length == 0 ? 1 : Digit(parts[0]);
            var ones = parts[1].Length == 0 ? 0 : Digit(parts[1]);
            return tens > 0 ? tens * 10 + ones : null;
        }
    }

    // ---- 多久之后

    /// <summary>写法固定的几个（带数字的走下面两条正则）。英文的不分大小写。</summary>
    private static readonly (string Word, double Minutes)[] FixedSpans =
    {
        ("半个小时", 30), ("半小时", 30), ("half an hour", 30), ("half hour", 30), ("an hour", 60),
    };

    /// <summary>「1个半小时」：数字后面的「半」算半小时；「1小时半」同。</summary>
    [GeneratedRegex(
        @"(?:\bin\s+)?([0-9]+(?:\.[0-9]+)?)\s*(?:个\s*)?(半\s*)?(?:小时|钟头|(?:hours?|hrs?|h)(?![a-z]))(?:\s*([0-9]+)\s*(?:分钟|分|minutes?|mins?|m)(?![a-z])|(半)(?=\s|$|以后|之后|后))?(?:\s*(?:以后|之后|后)|\s+later\b|\s+from\s+now\b)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex HoursPattern();

    /// <summary>前面紧挨着「点」的不算（「3点15分」是钟点，不是 15 分钟后）。</summary>
    [GeneratedRegex(
        @"(?<![0-9.点])(?<!点\s)(?:\bin\s+)?([0-9]+)\s*(?:分钟|分|minutes?|mins?|m)(?![a-z])(?:\s*(?:以后|之后|后)|\s+later\b|\s+from\s+now\b)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex MinutesPattern();

    /// <summary>「half an hour later」「an hour from now」：从给的位置起（\G）。</summary>
    [GeneratedRegex(@"\G\s+(?:later|from\s+now)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LaterPattern();

    /// <summary>「in an hour」的 in：只认紧挨在末尾的。</summary>
    [GeneratedRegex(@"\bin\s+$", RegexOptions.IgnoreCase)]
    private static partial Regex InPattern();

    /// <summary>「多久之后」有几分钟、在原文的哪一段（夹在 1 分钟…7 天）。</summary>
    public static (double Minutes, int Start, int Length)? Duration(string source)
    {
        var digits = new Digits(source);
        if (Span(digits.Text) is not { } span)
        {
            return null;
        }

        var (start, length) = digits.Original(span.Start, span.Length);
        return (span.Minutes, start, length);
    }

    /// <summary>同上，汉字数字已经换过了。</summary>
    private static (double Minutes, int Start, int Length)? Span(string text)
    {
        var found = new List<(double Minutes, int Start, int Length)>();
        var hours = HoursPattern().Match(text);
        if (hours.Success && double.TryParse(hours.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var count))
        {
            var half = hours.Groups[2].Success || hours.Groups[4].Success ? 30.0 : 0;
            var extra = hours.Groups[3].Success && double.TryParse(hours.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var more)
                ? more
                : 0;
            if (Clamp(count * 60 + half + extra) is { } minutes)
            {
                found.Add((minutes, hours.Index, hours.Length));
            }
        }

        foreach (var (word, minutes) in FixedSpans)
        {
            if (WordIndex(text, word) is { } index)
            {
                var start = Prefix(text, index);
                found.Add((minutes, start, Suffix(text, index + word.Length) - start));
                break;
            }
        }

        var plain = MinutesPattern().Match(text);
        if (plain.Success && double.TryParse(plain.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            Clamp(value) is { } clamped)
        {
            found.Add((clamped, plain.Index, plain.Length));
        }

        // 几样都认出来时：最先出现的、同一处的取最长的。
        return found.Count == 0 ? null : found.OrderBy(item => item.Start).ThenByDescending(item => item.Length).First();
    }

    /// <summary>一个固定的时长词在哪：英文的前后不能紧挨着英文字母（「plan hour-long」「clean hourglass」里的 an hour 不算），中文的照原样找。</summary>
    private static int? WordIndex(string text, string word)
    {
        var latin = word.All(char.IsAscii);
        for (var index = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
             index >= 0;
             index = text.IndexOf(word, index + 1, StringComparison.OrdinalIgnoreCase))
        {
            if (!latin || (!IsLetterAt(index - 1) && !IsLetterAt(index + word.Length)))
            {
                return index;
            }
        }

        return null;

        bool IsLetterAt(int at) => at >= 0 && at < text.Length && char.IsAsciiLetter(text[at]);
    }

    /// <summary>「半小时后」的「后」、「an hour later」的 later 也算进时间那一段。</summary>
    private static int Suffix(string text, int index)
    {
        foreach (var word in new[] { "以后", "之后", "后" })
        {
            if (string.CompareOrdinal(text, index, word, 0, word.Length) == 0)
            {
                return index + word.Length;
            }
        }

        var later = LaterPattern().Match(text, index);
        return later.Success ? later.Index + later.Length : index;
    }

    /// <summary>「in an hour」的 in 也算进时间那一段。</summary>
    private static int Prefix(string text, int index)
        => InPattern().Match(text[..index]) is { Success: true } match ? match.Index : index;

    private static double? Clamp(double minutes) => minutes is >= 1 and <= 7 * 24 * 60 ? minutes : null;

    // ---- 哪天几点

    // 组：1 今天…明早  2 下  3 星期几  4 月  5 日  6 早上…凌晨  7–8 时:分  9 点  10 半  11 N分  12 两位分钟
    [GeneratedRegex(
        @"(?:(大后天|后天|明天|今天|今晚|明晚|今早|明早)|(下\s*)?(?:周|星期|礼拜)([一二三四五六日天1-7])|([0-9]{1,2})\s*月\s*([0-9]{1,2})\s*[日号])?\s*(早上|上午|中午|下午|傍晚|晚上|凌晨)?\s*(?:([0-9]{1,2})\s*:\s*([0-9]{2})|([0-9]{1,2})\s*点(?:钟|整(?=\s|$)|(半)|([0-9]{1,2})分|([0-9]{2})(?![0-9]))?)?")]
    private static partial Regex MomentPattern();

    // 组：1 today / tonight / tomorrow  2 next  3 星期几  4 at  5 时  6 分  7 a / p
    [GeneratedRegex(
        @"(?<![a-z0-9])(?:(today|tonight|tomorrow|tmrw|tmr)|(next\s+)?(monday|tuesday|wednesday|thursday|friday|saturday|sunday|mon|tues|tue|wed|thurs|thur|thu|fri))?(?:\s*(?:(at|@)\s*)?([0-9]{1,2})(?::([0-9]{2}))?(?:\s*([ap])\.?m\.?)?)?(?![a-z0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex EnglishPattern();

    /// <summary>星期几（mac Calendar 的 weekday：1 = 周日）。</summary>
    private static readonly Dictionary<char, int> Weekdays = new()
    {
        ['日'] = 1, ['天'] = 1, ['一'] = 2, ['二'] = 3, ['三'] = 4, ['四'] = 5, ['五'] = 6, ['六'] = 7,
        ['1'] = 2, ['2'] = 3, ['3'] = 4, ['4'] = 5, ['5'] = 6, ['6'] = 7, ['7'] = 1,
    };

    private static readonly Dictionary<string, int> EnglishWeekdays = new(StringComparer.Ordinal)
    {
        ["sun"] = 1, ["mon"] = 2, ["tue"] = 3, ["wed"] = 4, ["thu"] = 5, ["fri"] = 6, ["sat"] = 7,
    };

    private static readonly Dictionary<string, (int Days, string? Period)> RelativeDays = new(StringComparer.Ordinal)
    {
        ["今天"] = (0, null), ["明天"] = (1, null), ["后天"] = (2, null), ["大后天"] = (3, null),
        ["今晚"] = (0, "晚上"), ["明晚"] = (1, "晚上"), ["今早"] = (0, "早上"), ["明早"] = (1, "早上"),
    };

    private static readonly Dictionary<string, int> PeriodHours = new(StringComparer.Ordinal)
    {
        ["早上"] = 8, ["上午"] = 9, ["中午"] = 12, ["下午"] = 15, ["傍晚"] = 18, ["晚上"] = 20, ["凌晨"] = 1,
    };

    /// <summary>「哪天几点」认出来的几样（mac ReminderPhrase.Moment）：中文、英文各一套写法，算成哪一刻都走 DateOf。</summary>
    private sealed class MomentParts
    {
        public int Start;
        public int Length;
        /// <summary>今天 0、明天 1…</summary>
        public int? Offset;
        public bool NextWeek;
        /// <summary>1 = 周日。</summary>
        public int? Weekday;
        public int? Month;
        public int? DayOfMonth;
        /// <summary>早上…凌晨（英文的 am / pm 记成上午 / 下午、tonight 记成晚上）。</summary>
        public string? Period;
        /// <summary>写了的钟点（原样，没按上午下午换算）。</summary>
        public int? Hour;
        public int Minute;
    }

    /// <summary>
    /// 「哪天几点」是哪一刻、在原文的哪一段；没写哪天也没写几点、写错了（25 点、2 月 30 号、13pm）给 null。
    /// 中文、英文的写法各认一遍，都认出来时取先出现的、同一处取长的。
    /// </summary>
    public static (DateTime At, int Start, int Length)? Moment(string text, DateTime nowUtc, TimeZoneInfo zone)
        => FirstMoment(text) is { } found && DateOf(found, nowUtc, zone) is { } at ? (at, found.Start, found.Length) : null;

    /// <summary>第一处「哪天几点」（Start / Length 是 source 里的）：汉字数字换过再认，中文、英文的写法各认一遍。</summary>
    private static MomentParts? FirstMoment(string source)
    {
        var digits = new Digits(source);
        var found = Earliest(ChineseMoment(digits.Text), EnglishMoment(digits.Text));
        if (found is not null)
        {
            (found.Start, found.Length) = digits.Original(found.Start, found.Length);
        }

        return found;
    }

    private static MomentParts? Earliest(MomentParts? chinese, MomentParts? english)
        => new[] { chinese, english }.OfType<MomentParts>().OrderBy(item => item.Start).ThenByDescending(item => item.Length).FirstOrDefault();

    /// <summary>认出来的几样算成哪一刻：写了哪段时间没写几点取那段的钟点（没写是 9 点）；没说上午下午的 1–11 点两可（0 点、12 点不）。</summary>
    private static DateTime? DateOf(MomentParts moment, DateTime nowUtc, TimeZoneInfo zone)
    {
        var hour = moment.Period is { } period && PeriodHours.TryGetValue(period, out var periodHour) ? periodHour : 9;
        if (moment.Hour is { } written)
        {
            hour = Adjusted(written, moment.Period);
        }

        if (hour is < 0 or > 23 || moment.Minute is < 0 or > 59)
        {
            return null;
        }

        var ambiguous = moment.Hour is not null && moment.Period is null && hour is >= 1 and <= 11;
        return ResolveDay(
            moment.Offset, moment.NextWeek, moment.Weekday, moment.Month, moment.DayOfMonth, hour, moment.Minute, ambiguous, nowUtc, zone);
    }

    /// <summary>中文的「哪天几点」：第一处写了哪天或几点的（只有「下午」这类词的不算）。</summary>
    private static MomentParts? ChineseMoment(string text)
    {
        var location = 0;
        while (location < text.Length)
        {
            var match = MomentPattern().Match(text, location);
            if (!match.Success)
            {
                return null;
            }

            // 空匹配（这个位置什么都没有）：往后挪一个字再找。
            if (match.Length == 0)
            {
                location = match.Index + 1;
                continue;
            }

            string? Group(int index) => match.Groups[index].Success ? match.Groups[index].Value : null;
            (int Days, string? Period)? relative = Group(1) is { } word && RelativeDays.TryGetValue(word, out var value) ? value : null;
            var hasDay = relative is not null || Group(3) is not null || Group(4) is not null;
            var hasTime = Group(7) is not null || Group(9) is not null;
            // 只有「下午」这类词、没有日期也没有钟点：不算。
            if (!hasDay && !hasTime)
            {
                location = match.Index + match.Length;
                continue;
            }

            var moment = new MomentParts
            {
                Start = match.Index,
                Length = match.Length,
                Offset = relative?.Days,
                NextWeek = Group(2) is not null,
                Weekday = Group(3) is { } name ? Weekdays[name[0]] : null,
                Month = Group(4) is { } month ? int.Parse(month, CultureInfo.InvariantCulture) : null,
                DayOfMonth = Group(5) is { } date ? int.Parse(date, CultureInfo.InvariantCulture) : null,
                Period = Group(6) ?? relative?.Period,
            };
            if (Group(7) is { } h && Group(8) is { } m)
            {
                moment.Hour = int.Parse(h, CultureInfo.InvariantCulture);
                moment.Minute = int.Parse(m, CultureInfo.InvariantCulture);
            }
            else if (Group(9) is { } clock)
            {
                moment.Hour = int.Parse(clock, CultureInfo.InvariantCulture);
                moment.Minute = Group(10) is not null ? 30
                    : (Group(11) ?? Group(12)) is { } minuteText ? int.Parse(minuteText, CultureInfo.InvariantCulture)
                    : 0;
            }

            return moment;
        }

        return null;
    }

    /// <summary>
    /// 英文的「哪天几点」：第一处写了哪天、或者带 at / am pm / 分钟写了几点的。写了哪天、后面跟着光一个数的，
    /// 只有 tonight 后面的算几点（「tonight 8」），别的那个数留在标题里。
    /// </summary>
    private static MomentParts? EnglishMoment(string text)
    {
        var location = 0;
        while (location < text.Length)
        {
            // 只在 location 之后找、前面的字看不见（同 mac 的 NSRegularExpression 只给一段 range）
            var match = EnglishPattern().Match(text, location, text.Length - location);
            if (!match.Success)
            {
                return null;
            }

            if (match.Length == 0)
            {
                location = match.Index + 1;
                continue;
            }

            string? Group(int index) => match.Groups[index].Success ? match.Groups[index].Value.ToLowerInvariant() : null;
            var day = Group(1);
            var hasDay = day is not null || Group(3) is not null;
            var marked = Group(4) is not null || Group(6) is not null || Group(7) is not null;
            if (!hasDay && !(Group(5) is not null && marked))
            {
                location = match.Index + match.Length;
                continue;
            }

            // 「tomorrow 3 things」：那个数不算几点，时间那一段只到 tomorrow
            var keepsNumber = Group(5) is not null && !marked && day != "tonight";
            var dayGroup = match.Groups[1].Success ? match.Groups[1] : match.Groups[3];
            var end = keepsNumber && dayGroup.Success ? dayGroup.Index + dayGroup.Length : match.Index + match.Length;
            var moment = new MomentParts { Start = match.Index, Length = end - match.Index, NextWeek = Group(2) is not null };
            if (day == "today")
            {
                moment.Offset = 0;
            }
            else if (day == "tonight")
            {
                moment.Offset = 0;
                moment.Period = "晚上";
            }
            else if (day is not null)
            {
                moment.Offset = 1;
            }

            moment.Weekday = Group(3) is { } name ? EnglishWeekdays[name[..3]] : null;
            if (!keepsNumber && Group(5) is { } written)
            {
                var hour = int.Parse(written, CultureInfo.InvariantCulture);
                moment.Hour = hour;
                moment.Minute = Group(6) is { } minute ? int.Parse(minute, CultureInfo.InvariantCulture) : 0;
                if (Group(7) is { } half)
                {
                    // 12 小时制：1–12 才对（「13pm」写错了；记成 99，按下午换算也出不了 0–23）
                    moment.Hour = hour is >= 1 and <= 12 ? hour : 99;
                    moment.Period = half == "a" ? "上午" : "下午";
                }
            }

            return moment;
        }

        return null;
    }

    /// <summary>按「下午 / 晚上」改成 24 小时制：下午 3 点 = 15 点；中午 1 点 = 13 点；晚上 / 凌晨 / 早上 12 点 = 0 点。</summary>
    private static int Adjusted(int hour, string? period) => period switch
    {
        "下午" or "傍晚" => hour < 12 ? hour + 12 : hour,
        "晚上" => hour == 12 ? 0 : hour < 12 ? hour + 12 : hour,
        "中午" => hour < 11 ? hour + 12 : hour,
        "凌晨" or "早上" or "上午" => hour == 12 ? 0 : hour,
        _ => hour,
    };

    private static DateTime? ResolveDay(
        int? offset, bool nextWeek, int? weekday, int? month, int? dayOfMonth, int hour, int minute, bool ambiguous,
        DateTime nowUtc, TimeZoneInfo zone)
    {
        var today = ReminderMath.Local(nowUtc, zone).Date;
        DateTime At(DateTime day, int h) => ReminderMath.LocalToUtc(day.AddHours(h).AddMinutes(minute), zone);
        DateTime Plus(int days) => today.AddDays(days);
        if (offset is { } days)
        {
            return At(Plus(days), hour);
        }

        if (weekday is { } target)
        {
            var current = ReminderMath.Weekday(today);
            if (nextWeek)
            {
                // 下周 = 从下周一起的那一周（周一算一周的开始）。
                var toMonday = (9 - current) % 7 == 0 ? 7 : (9 - current) % 7;
                var fromMonday = (target + 5) % 7;
                return At(Plus(toMonday + fromMonday), hour);
            }

            var ahead = (target - current + 7) % 7;
            if (ahead == 0 && At(today, hour) <= nowUtc)
            {
                ahead = 7;
            }

            return At(Plus(ahead), hour);
        }

        if (month is { } m && dayOfMonth is { } d)
        {
            var year = today.Year;
            foreach (var candidate in new[] { year, year + 1 })
            {
                if (m is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(candidate, m))
                {
                    return null;
                }

                var date = At(new DateTime(candidate, m, d), hour);
                if (date > nowUtc)
                {
                    return date;
                }
            }

            return null;
        }

        // 没写哪天：今天里最近的那个将来时刻（只写「9点」时 9 点、21 点都算），都过了就是明天。
        var hours = ambiguous ? new[] { hour, hour + 12 } : new[] { hour };
        var soonest = hours.Select(h => At(today, h)).Where(at => at > nowUtc).OrderBy(at => at).Cast<DateTime?>().FirstOrDefault();
        return soonest ?? At(Plus(1), hour);
    }

    // ---- 重复的（mac 4322f41d，产品体检 C4）

    /// <summary>
    /// 写的是重复的提醒时认出来的部分（mac ReminderPhrase.repeating）：哪种重复、哪几天、几点、标题——详情页的一份草稿，调用方让用户看一眼再添加。
    /// 几点没写的 9:00（「每晚」20:00、「每早」8:00），写了的不按「最近的将来」挑上午下午（「每天9点」是早上 9 点）；间隔的时段用详情页的
    /// 默认（9:00–18:00）、间隔取详情页有的那几档（EveryChoices）里最近的；「每周」没写星期几的是今天那一天、「每月」没写几号的是今天这个号。
    /// 不是重复的、认不出是哪种的（「每隔一天」）、钟点写错的（「每天25点」）给 null。
    /// </summary>
    public static (ReminderSchedule Schedule, string Title)? Repeating(string raw, DateTime nowUtc, TimeZoneInfo zone)
    {
        var text = HalfWidth(raw);
        var digits = new Digits(text);
        if (!IsRepeating(text) || RepeatRule(digits.Text, nowUtc, zone) is not { } rule)
        {
            return null;
        }

        var (start, length) = digits.Original(rule.Start, rule.Length);
        var rest = text.Remove(start, length);
        var schedule = rule.Schedule;
        if (schedule.Kind != ReminderSchedule.Interval)
        {
            // 只认几点：认出来的只有哪天的（「每周五 明天」）不算
            var clock = FirstMoment(rest);
            if (clock is { Hour: null, Period: null })
            {
                clock = null;
            }

            var period = clock?.Period ?? rule.Period;
            // 只写了哪段时间、没写几点（「每周五下午 开会」）：那段的钟点，同一次性的（PeriodHours）；时段词不留在标题里
            if (clock is null && PeriodWord().Match(rest) is { Success: true } word)
            {
                period = word.Value;
                rest = rest.Remove(word.Index, word.Length);
            }

            if (clock is not null)
            {
                var hour = period is not null && PeriodHours.TryGetValue(period, out var periodHour) ? periodHour : 9;
                if (clock.Hour is { } written)
                {
                    hour = Adjusted(written, period);
                }

                if (hour is < 0 or > 23 || clock.Minute is < 0 or > 59)
                {
                    return null;
                }

                schedule.Time = hour * 60 + clock.Minute;
                rest = rest.Remove(clock.Start, clock.Length);
            }
            else if (period is not null && PeriodHours.TryGetValue(period, out var only))
            {
                schedule.Time = only * 60;
            }
        }

        return (schedule, Title(rest));
    }

    [GeneratedRegex("早上|上午|中午|下午|傍晚|晚上|凌晨")]
    private static partial Regex PeriodWord();

    /// <summary>每隔 45 分钟 / 每半小时 / every 30 min：「每 / every」后面紧跟着一段「多久」。</summary>
    [GeneratedRegex(@"每\s*隔?\s*|\bevery\s+", RegexOptions.IgnoreCase)]
    private static partial Regex EveryPattern();

    [GeneratedRegex(@"每\s*[个一]?\s*小时|\bhourly\b|\bevery\s+hour\b", RegexOptions.IgnoreCase)]
    private static partial Regex HourlyPattern();

    [GeneratedRegex(@"(?:每\s*个?\s*)?工作日|\bevery\s+weekday\b|\bweekdays\b", RegexOptions.IgnoreCase)]
    private static partial Regex WorkdayPattern();

    [GeneratedRegex(@"每\s*个?\s*周末|\bevery\s+weekend\b|\bweekends\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeekendPattern();

    /// <summary>每周五 / 每周一三五 / 每个星期二、四：组 1 是那几个星期几（可以没有）。</summary>
    [GeneratedRegex(@"每\s*个?\s*(?:周|星期|礼拜)((?:\s*[、,，和及]?\s*[一二三四五六日天])*)")]
    private static partial Regex WeekPattern();

    [GeneratedRegex(
        @"\bevery\s+(monday|tuesday|wednesday|thursday|friday|saturday|sunday|mon|tues|tue|wed|thurs|thur|thu|fri)s?\b", RegexOptions.IgnoreCase)]
    private static partial Regex EveryWeekdayPattern();

    /// <summary>组 1 晚 / 早，组 2 morning / evening / night。</summary>
    [GeneratedRegex(@"每\s*(?:天|日)|天天|每\s*(晚|早)上?|\bevery\s*day\b|\bdaily\b|\bevery\s+(morning|evening|night)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DailyPattern();

    /// <summary>组 1 中文写的几号，组 2 英文 on the 5th 的几号。</summary>
    [GeneratedRegex(
        @"每\s*个?\s*月\s*(?:([0-9]{1,2})\s*[号日])?|\b(?:monthly|every\s+month)\b(?:\s+on\s+the\s+([0-9]{1,2})(?:st|nd|rd|th)?\b)?",
        RegexOptions.IgnoreCase)]
    private static partial Regex MonthlyPattern();

    [GeneratedRegex(@"\b(?:weekly|every\s+week)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyPattern();

    /// <summary>哪种重复、在这句话（汉字数字换过的）的哪一段，自带哪段时间（「每晚」= 晚上）。先后照 mac repeatRule：间隔、每小时、工作日、周末、每周几、每天、每月、每周。</summary>
    private static (ReminderSchedule Schedule, int Start, int Length, string? Period)? RepeatRule(string text, DateTime nowUtc, TimeZoneInfo zone)
    {
        foreach (Match every in EveryPattern().Matches(text))
        {
            var after = every.Index + every.Length;
            if (Duration(text[after..]) is { } span && span.Start == 0)
            {
                return (Interval(span.Minutes), every.Index, every.Length + span.Length, null);
            }
        }

        if (HourlyPattern().Match(text) is { Success: true } hourly)
        {
            return (Interval(60), hourly.Index, hourly.Length, null);
        }

        if (WorkdayPattern().Match(text) is { Success: true } workday)
        {
            return (Weekly(ReminderSchedule.Workdays), workday.Index, workday.Length, null);
        }

        if (WeekendPattern().Match(text) is { Success: true } weekend)
        {
            return (Weekly(new[] { 1, 7 }), weekend.Index, weekend.Length, null);
        }

        var local = ReminderMath.Local(nowUtc, zone);
        var today = ReminderMath.Weekday(local);
        if (WeekPattern().Match(text) is { Success: true } week)
        {
            var days = week.Groups[1].Value.Where(Weekdays.ContainsKey).Select(name => Weekdays[name]).Distinct().Order().ToList();
            if (days.Count == 0)
            {
                days.Add(today);
            }

            return (Weekly(days), week.Index, week.Length, null);
        }

        if (EveryWeekdayPattern().Match(text) is { Success: true } named)
        {
            var day = EnglishWeekdays.TryGetValue(named.Groups[1].Value[..3].ToLowerInvariant(), out var value) ? value : today;
            return (Weekly(new[] { day }), named.Index, named.Length, null);
        }

        if (DailyPattern().Match(text) is { Success: true } daily)
        {
            var word = daily.Groups[1].Success ? daily.Groups[1].Value
                : daily.Groups[2].Success ? daily.Groups[2].Value.ToLowerInvariant()
                : null;
            string? period = word switch
            {
                "晚" or "evening" or "night" => "晚上",
                "早" or "morning" => "早上",
                _ => null,
            };
            return (Weekly(ReminderSchedule.AllDays), daily.Index, daily.Length, period);
        }

        if (MonthlyPattern().Match(text) is { Success: true } monthly)
        {
            var written = monthly.Groups[1].Success ? monthly.Groups[1] : monthly.Groups[2];
            int? day = written.Success ? int.Parse(written.Value, CultureInfo.InvariantCulture) : null;
            if (day is < 1 or > 31)
            {
                return null;
            }

            return (new ReminderSchedule { Kind = ReminderSchedule.Monthly, Day = day ?? local.Day }, monthly.Index, monthly.Length, null);
        }

        if (WeeklyPattern().Match(text) is { Success: true } weekly)
        {
            return (Weekly(new[] { today }), weekly.Index, weekly.Length, null);
        }

        return null;
    }

    /// <summary>每周勾这几天（时刻、时段等照默认：9:00）。</summary>
    private static ReminderSchedule Weekly(IEnumerable<int> days) => new() { Kind = ReminderSchedule.Weekly, Days = days.ToList() };

    /// <summary>间隔几分钟：详情页「每隔」那几档里最近的一档（一样近取小的）。</summary>
    private static ReminderSchedule Interval(double minutes)
        => new() { Kind = ReminderSchedule.Interval, Every = ReminderSchedule.EveryChoices.MinBy(choice => Math.Abs(choice - minutes)) };

    // ---- 标题

    /// <summary>去掉时间那一段，剩下的收拾一下当标题；没剩下就是「时间到了」。</summary>
    private static string Title(string text, int start, int length) => Title(text.Remove(start, length));

    [GeneratedRegex(@"^to\s+", RegexOptions.IgnoreCase)]
    private static partial Regex ToPrefix();

    private static string Title(string rest)
    {
        // 首尾一次去掉「空白 ∪ ，,、。:：」（mac trimmingCharacters(in: .whitespaces ∪ 这几个标点)：两种交错着也去干净）。
        static bool Junk(char c) => char.IsWhiteSpace(c) || "，,、。:：".Contains(c);
        int begin = 0, end = rest.Length;
        while (begin < end && Junk(rest[begin]))
        {
            begin++;
        }

        while (end > begin && Junk(rest[end - 1]))
        {
            end--;
        }

        var trimmed = rest[begin..end];
        // 「remind me in 10 min to stretch」：开头的 to 不算标题
        if (ToPrefix().Match(trimmed) is { Success: true } to)
        {
            trimmed = trimmed[to.Length..];
        }

        var title = StatusPresets.OneLine(trimmed);
        if (title.Length == 0)
        {
            return DefaultTitle;
        }

        var info = new StringInfo(title);
        return info.LengthInTextElements <= Reminders.MaxTitle ? title : info.SubstringByTextElements(0, Reminders.MaxTitle);
    }
}

/// <summary>
/// 启动器里「提醒 …」那几行（PLAN-v12 N6，mac LauncherModel.reminderItems / reminderPrompts，纯函数）：认出了时间的先是「建一条」，再是已有的提醒——
/// 没写别的时全列，写了的只列标题里带着这些字的；认不出、已经过了、认不出是哪种重复的给一行提示，排在已有的后面。单输关键词出补全提示。
/// 认出是重复的（「每天9点 吃药」，PLAN-v29 E1，mac 4322f41d C4）先是「新建提醒：吃药…」（补全提示的种类，目标 RepeatTarget）：
/// Enter 推进 设置 › 提醒 里预填好的一条，用户点「添加」才存。
/// 行都借现成的种类：「建一条」和已有的是内置动作（目标 reminder:new / reminder:&lt;id&gt;，右侧小字「提醒」），提示是补全提示。
/// </summary>
public static class ReminderLauncher
{
    public const string Prefix = "reminder:";
    public const string NewTarget = "reminder:new";
    public const string HintTarget = "reminder-hint";
    public const string KeywordTarget = "reminder-new";

    /// <summary>「提醒 每天9点 吃药」那一行（PLAN-v29 E1，mac reminderRepeat）：Payload 是「提醒 」后面那一句，Enter 的这一刻再认一遍。</summary>
    public const string RepeatTarget = "reminder-repeat";

    public static string EmptyText => T("还没有提醒：在「提醒 」后面接着写时间和内容，如「10分钟 喝水」");

    public static bool IsReminder(string target) => target.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>已有的那一条的 id（不是「建一条」）；别的目标给 null。</summary>
    public static string? IdOf(string target)
        => IsReminder(target) && target != NewTarget ? target[Prefix.Length..] : null;

    /// <summary>单输「提醒」「tx」「remind」：Enter / Tab 补全关键词的提示。</summary>
    public static IReadOnlyList<LauncherItem> Prompts(string query)
        => ReminderPhrase.IsKeyword(query)
            ? new[]
            {
                new LauncherItem
                {
                    Kind = LauncherKind.Prompt,
                    Target = KeywordTarget,
                    Title = T("新建提醒…"),
                    // 提示里写用户打的那个词，和补进框的一致（mac 15bcac45：打 tx 时以前写的是「提醒 空格」）
                    Subtitle = T("输入「{0} 空格 时间 内容」，如「{0} 10分钟 喝水」；Enter 或 Tab 补全关键词", query.Trim()),
                    Completion = query.Trim() + " ",
                    Note = T("提醒"),
                },
            }
            : Array.Empty<LauncherItem>();

    /// <summary>pausedUntilUtc：提醒全暂停到什么时候（null = 没暂停）——到不了点的那条在副标题里说一声。</summary>
    public static List<LauncherItem> Items(
        string rest, IReadOnlyList<Reminder> list, DateTime nowUtc, TimeZoneInfo zone, DateTime? pausedUntilUtc = null)
    {
        var create = new List<LauncherItem>();
        var hint = new List<LauncherItem>();
        if (rest.Length > 0)
        {
            var parsed = ReminderPhrase.Parse(rest, nowUtc, zone);
            if (parsed is { } value && value.At > nowUtc)
            {
                var schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(value.At) };
                var when = Reminders.ScheduleSummary(schedule, nowUtc, zone);
                if (ReminderCheck.WaitsForPause(schedule, pausedUntilUtc))
                {
                    when = T("{0} · 提醒暂停着，恢复后才响", when);
                }

                create.Add(new LauncherItem
                {
                    Kind = LauncherKind.Action, Target = NewTarget, Title = T("提醒我：{0}", value.Title), Subtitle = when, Payload = rest, Note = T("提醒"),
                });
            }
            else if (ReminderPhrase.Repeating(rest, nowUtc, zone) is { } draft)
            {
                // 重复的（PLAN-v29 E1）：不直接建，Enter 带着认出来的推进详情页、点「添加」才存
                create.Add(new LauncherItem
                {
                    Kind = LauncherKind.Prompt,
                    Target = RepeatTarget,
                    Title = T("新建提醒：{0}…", draft.Title),
                    Subtitle = Reminders.ScheduleSummary(draft.Schedule, nowUtc, zone),
                    Payload = rest,
                    Note = T("提醒"),
                });
            }
            else
            {
                var repeating = ReminderPhrase.IsRepeating(ReminderPhrase.HalfWidth(rest));
                hint.Add(new LauncherItem
                {
                    Kind = LauncherKind.Prompt,
                    Target = HintTarget,
                    Title = repeating ? T("重复的提醒到设置里建") : parsed is null ? T("认不出时间") : T("这个时间已经过了"),
                    Subtitle = repeating
                        ? T("这里只建一次的；每天、每周、每隔一阵的到 设置 › 提醒 里加")
                        : T("试试「10分钟 喝水」「明天9点 交周报」「下午3点半 开会」"),
                    Note = T("提醒"),
                });
            }
        }

        var folded = LauncherMatch.Fold(rest);
        var existing = list
            // 示例提醒没改过的显示翻过的标题；搜的时候存的那份、显示的那份都认，英文界面里打中文原文也搜得到（PLAN-v37 E）
            .Where(reminder => rest.Length == 0 || LauncherMatch.Fold(reminder.Title).Contains(folded, StringComparison.Ordinal) ||
                               LauncherMatch.Fold(Reminders.DisplayTitle(reminder)).Contains(folded, StringComparison.Ordinal))
            .Select(reminder => new LauncherItem
            {
                Kind = LauncherKind.Action,
                Target = Prefix + reminder.Id,
                Title = Reminders.DisplayTitle(reminder),
                Subtitle = reminder.IsOn ? Reminders.Summary(reminder, nowUtc, zone) : T("{0} · 已暂停", Reminders.Summary(reminder, nowUtc, zone)),
                Payload = reminder.IsOn ? "on" : "off",
                Note = T("提醒"),
                Emoji = reminder.Symbol.Length > 0 ? reminder.Symbol : null,
            });
        return create.Concat(existing).Concat(hint).ToList();
    }
}
