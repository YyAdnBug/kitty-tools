// 启动器算时区和日期（PLAN-v41 R208，照 mac Launcher/TimeQuery.swift 第七轮体检 N3 搬的，纯函数配单测 TimeQueryTests，期望值照 mac）：
// 结果和计算器是同一行（Calculator.ResultFor 在算式之后问这里），Enter 粘贴、Ctrl+Enter 复制、记进剪贴板历史都照计算器；
// Enter / 复制时按那一刻再算（LauncherModel.Refreshed），不给 Tab 补全（写回去「明天 00:30」这一行就没了）。
// 认的说法（中英都认，中文口语为主；城市的中文名、说法里的词是解析输入用的，不翻）：
//   时区：「东京时间」「东京几点」「time in Tokyo」「Tokyo time」→ 那边现在几点（和本机不是同一天时写「明天」「昨天」，
//        右边小字是那边的日期和星期）；「伦敦 3pm 是北京几点」「伦敦下午3点 北京」「3pm London in Beijing」「3pm London to Tokyo」
//        → 换算（那边今天的那个钟点；「明天」「昨天」相对那边的今天）；没写目标城市时换算成本机时间。
//   日期：「今天 + 30 天」「30 天后」「today + 30 days」「in 30 days」（也认 -、前、ago，周、个月、年）→ 那一天（带星期）；
//        「2027-01-01 还有几天」「距离 2027-01-01」「days until 2027-01-01」→ 天数（过去了的写「已过去 N 天」）；
//        「12月25日 星期几」「2026-12-25 是星期几」「what day is Dec 25」→ 星期几。
//   不写年份的日期取今天或以后最近的那一个（今年的已经过了就是明年的）。
// 只在说法对得上时出一行：认出来的城市、钟点、日期和几个虚词之外不能剩别的字（「罗马尼亚」不是罗马、「chrome」不是 Rome）；
// 启动器每打一个字都问，没数字、也没有「时间 / 几点 / time」的直接 null。
// 时区用 Windows 的时区 id（TimeZoneInfo 认 IANA 名要 ICU，这里不靠它；工程没开 InvariantGlobalization，但时区表写 Windows 的名字
// 两种情况都能用、本机时区 TimeZoneInfo.Local.Id 也是这种名字，直接比得上）。Windows 的一个时区管好几座城（柏林、罗马、阿姆斯特丹
// 都是 W. Europe Standard Time），规则和 IANA 那几座一样；本机时区写名字时先按 IANA 名认（每行另记 mac 的那个名字），认不出取第一座。
// ponytail: 钟点只认阿拉伯数字（「三点」不认），不写年份的「12/25」不认（月 / 日的先后各地不一样）；城市是一张几十个的表，
// 缺了往表里加一行。
using System.Text.RegularExpressions;

namespace KittyTools.Core;

public static partial class TimeQuery
{
    /// <summary>城市（和只有一个时区的几个国家）：中文名、英文名（各自第一个是显示的名字）→ Windows 的时区 id。顺序同 mac。</summary>
    private static readonly (string[] Zh, string[] En, string Zone, string Iana)[] Places =
    {
        (new[] { "北京", "中国", "上海", "广州", "深圳" }, new[] { "Beijing", "China", "Shanghai", "Guangzhou", "Shenzhen" }, "China Standard Time", "Asia/Shanghai"),
        (new[] { "香港" }, new[] { "Hong Kong" }, "China Standard Time", "Asia/Hong_Kong"),
        (new[] { "台北", "台湾" }, new[] { "Taipei", "Taiwan" }, "Taipei Standard Time", "Asia/Taipei"),
        (new[] { "东京", "日本", "大阪" }, new[] { "Tokyo", "Japan", "Osaka" }, "Tokyo Standard Time", "Asia/Tokyo"),
        (new[] { "首尔", "韩国" }, new[] { "Seoul", "Korea" }, "Korea Standard Time", "Asia/Seoul"),
        (new[] { "新加坡" }, new[] { "Singapore" }, "Singapore Standard Time", "Asia/Singapore"),
        (new[] { "吉隆坡", "马来西亚" }, new[] { "Kuala Lumpur", "Malaysia" }, "Singapore Standard Time", "Asia/Kuala_Lumpur"),
        (new[] { "曼谷", "泰国" }, new[] { "Bangkok", "Thailand" }, "SE Asia Standard Time", "Asia/Bangkok"),
        (new[] { "河内", "胡志明市", "越南" }, new[] { "Hanoi", "Ho Chi Minh City", "Vietnam" }, "SE Asia Standard Time", "Asia/Ho_Chi_Minh"),
        (new[] { "雅加达" }, new[] { "Jakarta" }, "SE Asia Standard Time", "Asia/Jakarta"),
        (new[] { "马尼拉", "菲律宾" }, new[] { "Manila", "Philippines" }, "Singapore Standard Time", "Asia/Manila"),
        (new[] { "孟买", "新德里", "印度" }, new[] { "Mumbai", "New Delhi", "India" }, "India Standard Time", "Asia/Kolkata"),
        (new[] { "迪拜", "阿联酋" }, new[] { "Dubai", "UAE" }, "Arabian Standard Time", "Asia/Dubai"),
        (new[] { "莫斯科" }, new[] { "Moscow" }, "Russian Standard Time", "Europe/Moscow"),
        (new[] { "伊斯坦布尔", "土耳其" }, new[] { "Istanbul", "Turkey" }, "Turkey Standard Time", "Europe/Istanbul"),
        (new[] { "伦敦", "英国" }, new[] { "London", "UK" }, "GMT Standard Time", "Europe/London"),
        (new[] { "巴黎", "法国" }, new[] { "Paris", "France" }, "Romance Standard Time", "Europe/Paris"),
        (new[] { "柏林", "德国" }, new[] { "Berlin", "Germany" }, "W. Europe Standard Time", "Europe/Berlin"),
        (new[] { "罗马", "意大利" }, new[] { "Rome", "Italy" }, "W. Europe Standard Time", "Europe/Rome"),
        (new[] { "马德里", "西班牙" }, new[] { "Madrid", "Spain" }, "Romance Standard Time", "Europe/Madrid"),
        (new[] { "阿姆斯特丹", "荷兰" }, new[] { "Amsterdam", "Netherlands" }, "W. Europe Standard Time", "Europe/Amsterdam"),
        (new[] { "苏黎世", "瑞士" }, new[] { "Zurich", "Switzerland" }, "W. Europe Standard Time", "Europe/Zurich"),
        (new[] { "开罗", "埃及" }, new[] { "Cairo", "Egypt" }, "Egypt Standard Time", "Africa/Cairo"),
        (new[] { "约翰内斯堡", "南非" }, new[] { "Johannesburg", "South Africa" }, "South Africa Standard Time", "Africa/Johannesburg"),
        (new[] { "纽约", "华盛顿", "波士顿" }, new[] { "New York", "NYC", "Washington", "Boston" }, "Eastern Standard Time", "America/New_York"),
        (new[] { "芝加哥" }, new[] { "Chicago" }, "Central Standard Time", "America/Chicago"),
        (new[] { "丹佛" }, new[] { "Denver" }, "Mountain Standard Time", "America/Denver"),
        (new[] { "洛杉矶" }, new[] { "Los Angeles" }, "Pacific Standard Time", "America/Los_Angeles"),
        (new[] { "旧金山", "硅谷" }, new[] { "San Francisco", "Silicon Valley" }, "Pacific Standard Time", "America/Los_Angeles"),
        (new[] { "西雅图" }, new[] { "Seattle" }, "Pacific Standard Time", "America/Los_Angeles"),
        (new[] { "多伦多" }, new[] { "Toronto" }, "Eastern Standard Time", "America/Toronto"),
        (new[] { "温哥华" }, new[] { "Vancouver" }, "Pacific Standard Time", "America/Vancouver"),
        (new[] { "墨西哥城" }, new[] { "Mexico City" }, "Central Standard Time (Mexico)", "America/Mexico_City"),
        (new[] { "圣保罗", "巴西" }, new[] { "São Paulo", "Sao Paulo", "Brazil" }, "E. South America Standard Time", "America/Sao_Paulo"),
        (new[] { "悉尼" }, new[] { "Sydney" }, "AUS Eastern Standard Time", "Australia/Sydney"),
        (new[] { "墨尔本" }, new[] { "Melbourne" }, "AUS Eastern Standard Time", "Australia/Melbourne"),
        (new[] { "奥克兰", "新西兰" }, new[] { "Auckland", "New Zealand" }, "New Zealand Standard Time", "Pacific/Auckland"),
        (new[] { "檀香山", "夏威夷" }, new[] { "Honolulu", "Hawaii" }, "Hawaiian Standard Time", "Pacific/Honolulu"),
        (new[] { "UTC", "协调世界时" }, new[] { "UTC" }, "UTC", "Etc/UTC"),
        // mac 是 IANA 的 GMT（固定 +0、没有夏令时）；Windows 的「GMT Standard Time」是伦敦（有夏令时），所以写 UTC
        (new[] { "GMT", "格林尼治时间" }, new[] { "GMT" }, "UTC", "Etc/GMT"),
    };

    /// <summary>认城市用的名字（小写；Shown 是表里的写法，右边小字写用户打的那个名字），长的在前：同一处先认「胡志明市」不认别的短名。</summary>
    private static readonly (string Name, string Shown, int Place)[] Names = Places
        .SelectMany((place, index) => place.Zh.Concat(place.En).Select(name => (Name: name.ToLowerInvariant(), Shown: name, Place: index)))
        .OrderByDescending(entry => entry.Name.Length)
        .ToArray();

    /// <summary>认出城市、钟点之后还可以剩下的字（中文按子串去掉，长的在前；英文按词）。</summary>
    private static readonly string[] ChineseFillers =
    {
        "转换成", "换算成", "现在是", "几点钟", "几点了", "现在", "几点", "时间", "时区", "转成", "换成", "对应", "等于", "当地",
        "那边", "多少", "的", "是", "在", "转", "到", "钟",
    };

    private static readonly HashSet<string> EnglishFillers = new(StringComparer.Ordinal)
    {
        "what", "what's", "what’s", "whats", "time", "is", "it", "in", "to", "at", "now", "the", "current", "convert", "local",
    };

    private static readonly string[] Months = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };

    // 正则都是源生成的（AOT、不用每次编译；启动器每打一个字都问）。只认阿拉伯数字 [0-9]，全角的先换成半角。

    [GeneratedRegex(@"^(?:今天|今日|today|now)\s*([+-])\s*([0-9]{1,6})\s*(天|日|周|个?星期|个?礼拜|个?月|年|days?|weeks?|months?|years?)\z")]
    private static partial Regex TodayOffset();

    [GeneratedRegex(@"^([0-9]{1,6})\s*(天|日|周|个?星期|个?礼拜|个?月|年)\s*(后|以后|之后|前|以前|之前)\z")]
    private static partial Regex LaterOffset();

    [GeneratedRegex(@"^in\s+([0-9]{1,6})\s*(days?|weeks?|months?|years?)\z")]
    private static partial Regex InOffset();

    [GeneratedRegex(@"^([0-9]{1,6})\s*(days?|weeks?|months?|years?)\s+(ago|later|from\s+now|from\s+today)\z")]
    private static partial Regex AgoOffset();

    [GeneratedRegex(@"([0-9]{4})\s*[-/.]\s*([0-9]{1,2})\s*[-/.]\s*([0-9]{1,2})")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"(?:([0-9]{4})\s*年\s*)?([0-9]{1,2})\s*月\s*([0-9]{1,2})\s*[日号]?")]
    private static partial Regex ChineseDate();

    [GeneratedRegex(@"([0-9]{1,2})(?:st|nd|rd|th)?\s+(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?(?:\s*,?\s*([0-9]{4}))?")]
    private static partial Regex DayFirstDate();

    [GeneratedRegex(@"(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?\s*([0-9]{1,2})(?![0-9])(?:st|nd|rd|th)?(?:\s*,?\s*([0-9]{4}))?")]
    private static partial Regex MonthFirstDate();

    /// <summary>日期换成 # 以后：问还有几天的（三种说法）。</summary>
    [GeneratedRegex(@"^(?:(?:距离?|离)\s*#\s*(?:还有|还剩)?\s*(?:多少天|几天)?|#\s*(?:还有|还剩|距今)?\s*(?:多少天|几天)|(?:how\s+many\s+)?days?\s+(?:until|till|to|before|since|from)\s+#)\z")]
    private static partial Regex AsksDays();

    /// <summary>日期换成 # 以后：问星期几的（三种说法）。</summary>
    [GeneratedRegex(@"^(?:#\s*(?:是)?\s*(?:星期几|周几|礼拜几)|what\s+day(?:\s+of\s+the\s+week)?\s+is\s+#|#\s+is\s+what\s+day)\z")]
    private static partial Regex AsksWeekday();

    /// <summary>钟点；结尾的「.」被去掉了的「9 a.m」也认。</summary>
    [GeneratedRegex(@"(凌晨|早上|早晨|上午|中午|下午|傍晚|晚上)?\s*([0-9]{1,2})(?:\s*(:|点|时)\s*(半|[0-9]{1,2})?\s*分?)?\s*(am|pm|a\.m\.?|p\.m\.?)?")]
    private static partial Regex ClockPattern();

    // 不用 \b：.NET 里汉字也算词里的字，「东京time」两边就没有词界了（mac 的 \b 按 Unicode 词界，汉字和字母之间算）
    [GeneratedRegex(@"(?<![a-z0-9_])time(?![a-z0-9_])")]
    private static partial Regex TimeWord();

    /// <summary>
    /// 认得出就是一条计算结果（Display = Payload，Note 是右边小字，不写回）；认不出 null。
    /// nowUtc、zone（本机时区）是注入的（单测固定）；english：本机时区写名字时用英文名（null = 看界面语言）。
    /// 日期、钟点按界面语言的 Culture 写（T 的格式项）。
    /// </summary>
    /// region：认本机时区在表里是哪一座用的国家 / 地区（null = 系统的区域设置；单测固定）。
    public static Calculator.Result? Result(string query, DateTime nowUtc, TimeZoneInfo zone, bool? english = null, string? region = null)
    {
        var text = Fold(query).Trim();
        while (text.Length > 0 && "?。.".Contains(text[^1]))
        {
            text = text[..^1];
        }

        var digits = text.Any(character => character is >= '0' and <= '9');
        // 启动器每打一个字都问：没数字、也没问时间的直接走
        if (!digits && !text.Contains("时间", StringComparison.Ordinal) && !text.Contains("几点", StringComparison.Ordinal) &&
            !text.Contains("time", StringComparison.Ordinal))
        {
            return null;
        }

        nowUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
        if (digits && DateResult(text, nowUtc, zone) is { } date)
        {
            return date;
        }

        return ZoneResult(text, nowUtc, zone, english ?? L10n.IsEnglish, region);
    }

    /// <summary>同 mac 的 widthInsensitive + caseInsensitive：全角 ！–～ 换半角、全角空格换空格，再小写。</summary>
    private static string Fold(string text)
    {
        var characters = text.ToCharArray();
        for (var i = 0; i < characters.Length; i++)
        {
            characters[i] = characters[i] switch
            {
                >= '！' and <= '～' => (char)(characters[i] - 0xFEE0),
                '　' => ' ',
                var other => other,
            };
        }

        return new string(characters).ToLowerInvariant();
    }

    /// <summary>正则只认 [0-9]、最多 6 位，不会溢出。</summary>
    private static int Int(string digits) => int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture);

    private static DateTime Today(DateTime nowUtc, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone).Date;

    // MARK: 日期

    private static Calculator.Result? DateResult(string text, DateTime nowUtc, TimeZoneInfo zone)
    {
        var today = Today(nowUtc, zone);
        if (Offset(text) is { } offset)
        {
            DateTime moved;
            try
            {
                moved = offset.Unit switch
                {
                    'm' => today.AddMonths(offset.Amount),
                    'y' => today.AddYears(offset.Amount),
                    _ => today.AddDays(offset.Amount),
                };
            }
            catch (ArgumentOutOfRangeException)
            {
                // 「今天 + 999999 年」：出了 1–9999 年不出一行
                return null;
            }

            var shown = FullDate(moved);
            return new Calculator.Result(shown, shown, Array.Empty<CalcCopy>(), T("日期"), WritesBack: false);
        }

        if (FindDate(text) is not { } found)
        {
            return null;
        }

        var rest = text[..found.Index] + "#" + text[(found.Index + found.Length)..];
        var asksDays = AsksDays().IsMatch(rest);
        var asksWeekday = AsksWeekday().IsMatch(rest);
        if (!(asksDays || asksWeekday) || Resolve(found.Year, found.Month, found.Day, today) is not { } date)
        {
            return null;
        }

        if (asksWeekday)
        {
            var weekday = T("{0:dddd}", date);
            return new Calculator.Result(weekday, weekday, Array.Empty<CalcCopy>(), T("{0:yyyy年M月d日}", date), WritesBack: false);
        }

        var days = (date - today).Days;
        var answer = days > 0 ? T("还有 {0} 天", days) : days < 0 ? T("已过去 {0} 天", -days) : T("今天");
        return new Calculator.Result(answer, answer, Array.Empty<CalcCopy>(), FullDate(date), WritesBack: false);
    }

    /// <summary>年月日和星期：「2027年1月6日 星期三」/ Wednesday, Jan 6, 2027。</summary>
    private static string FullDate(DateTime date) => T("{0:yyyy年M月d日 dddd}", date);

    /// <summary>「今天 + 30 天」「30 天后」「in 30 days」「3 weeks ago」：（几个，哪种单位 d / m / y）；往前是负的。</summary>
    private static (int Amount, char Unit)? Offset(string text)
    {
        int sign;
        string count;
        string unit;
        if (TodayOffset().Match(text) is { Success: true } today)
        {
            (sign, count, unit) = (today.Groups[1].Value == "-" ? -1 : 1, today.Groups[2].Value, today.Groups[3].Value);
        }
        else if (LaterOffset().Match(text) is { Success: true } later)
        {
            (sign, count, unit) = (later.Groups[3].Value.EndsWith('前') ? -1 : 1, later.Groups[1].Value, later.Groups[2].Value);
        }
        else if (InOffset().Match(text) is { Success: true } within)
        {
            (sign, count, unit) = (1, within.Groups[1].Value, within.Groups[2].Value);
        }
        else if (AgoOffset().Match(text) is { Success: true } ago)
        {
            (sign, count, unit) = (ago.Groups[3].Value == "ago" ? -1 : 1, ago.Groups[1].Value, ago.Groups[2].Value);
        }
        else
        {
            return null;
        }

        var amount = sign * Int(count);
        if (new[] { "周", "星期", "礼拜", "week" }.Any(unit.Contains))
        {
            return (amount * 7, 'd');
        }

        if (unit.EndsWith('月') || unit.StartsWith("month", StringComparison.Ordinal))
        {
            return (amount, 'm');
        }

        return unit == "年" || unit.StartsWith("year", StringComparison.Ordinal) ? (amount, 'y') : (amount, 'd');
    }

    /// <summary>
    /// 文字里的一个日期：「2027-01-01」「2027/1/1」「2027年1月1日」「12月25日」「Dec 25」「25 December 2026」；年份没写是 null。
    /// Index / Length 是它在文字里的位置。
    /// </summary>
    private static (int? Year, int Month, int Day, int Index, int Length)? FindDate(string text)
    {
        static int Number(Group group) => Int(group.Value);
        static int? Optional(Group group) => group.Success ? Number(group) : null;

        if (IsoDate().Match(text) is { Success: true } iso)
        {
            return (Number(iso.Groups[1]), Number(iso.Groups[2]), Number(iso.Groups[3]), iso.Index, iso.Length);
        }

        if (ChineseDate().Match(text) is { Success: true } chinese)
        {
            return (Optional(chinese.Groups[1]), Number(chinese.Groups[2]), Number(chinese.Groups[3]), chinese.Index, chinese.Length);
        }

        // 先认日在前的（「25 December 2026」）：月在前的那条会把它认成「December 20」
        if (DayFirstDate().Match(text) is { Success: true } dayFirst)
        {
            return (Optional(dayFirst.Groups[3]), Array.IndexOf(Months, dayFirst.Groups[2].Value) + 1, Number(dayFirst.Groups[1]),
                dayFirst.Index, dayFirst.Length);
        }

        if (MonthFirstDate().Match(text) is { Success: true } monthFirst)
        {
            return (Optional(monthFirst.Groups[3]), Array.IndexOf(Months, monthFirst.Groups[1].Value) + 1, Number(monthFirst.Groups[2]),
                monthFirst.Index, monthFirst.Length);
        }

        return null;
    }

    /// <summary>年月日 → 那一天；2 月 30 日这类不存在的是 null。没写年份的取今天或以后最近的那一个（「2月29日」往后找到下一个闰年）。</summary>
    private static DateTime? Resolve(int? year, int month, int day, DateTime today)
    {
        static DateTime? Make(int year, int month, int day)
            => year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
                ? new DateTime(year, month, day)
                : null;

        if (year is { } given)
        {
            return Make(given, month, day);
        }

        for (var candidate = today.Year; candidate <= today.Year + 8; candidate++)
        {
            if (Make(candidate, month, day) is { } date && date >= today)
            {
                return date;
            }
        }

        return null;
    }

    // MARK: 时区

    private static Calculator.Result? ZoneResult(string text, DateTime nowUtc, TimeZoneInfo zone, bool english, string? region)
    {
        var rest = text;
        (int Hour, int Minute)? clock = null;
        if (ClockPattern().Match(rest) is { Success: true } match &&
            Clock(match.Groups[1], match.Groups[2], match.Groups[3], match.Groups[4], match.Groups[5]) is { } parsed)
        {
            clock = parsed;
            rest = rest[..match.Index] + " " + rest[(match.Index + match.Length)..];
        }

        // 城市从左往右最多两个：第一个是那边（换算时是从哪边），第二个是换成哪边
        var found = new List<(int Place, string Name)>();
        while (found.Count < 2 && FirstPlace(rest) is { } place)
        {
            found.Add((place.Place, place.Shown));
            rest = rest[..place.Index] + " " + rest[(place.Index + place.Length)..];
        }

        if (found.Count == 0 || !OnlyFillers(rest) || Zone(Places[found[0].Place].Zone) is not { } source)
        {
            return null;
        }

        if (clock is not { } at)
        {
            // 那边现在几点：只认一个城市，而且得问的是时间（「东京」两个字不出一行）
            if (found.Count != 1 ||
                !(text.Contains("时间", StringComparison.Ordinal) || text.Contains("几点", StringComparison.Ordinal) || TimeWord().IsMatch(text)))
            {
                return null;
            }

            return Show(nowUtc, source, found[0].Name, nowUtc, zone);
        }

        // 那边今天的那个钟点，换成第二个城市（没写就是本机）的
        var there = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, source);
        var wall = new DateTime(there.Year, there.Month, there.Day, at.Hour, at.Minute, 0, DateTimeKind.Unspecified);
        // 夏令时跳过去的那一小时没有这个钟点：往后挪一小时（同 Foundation 的 Calendar.date(from:)）
        if (source.IsInvalidTime(wall))
        {
            wall = wall.AddHours(1);
        }

        var instant = TimeZoneInfo.ConvertTimeToUtc(wall, source);
        if (found.Count > 1)
        {
            return Zone(Places[found[1].Place].Zone) is { } target ? Show(instant, target, found[1].Name, instant, source) : null;
        }

        // 没写目标城市：本机时区在表里就写表里的名字（按界面语言），不在就写「GMT+8」这种
        var index = LocalPlace(zone, region);
        var local = index >= 0 ? (english ? Places[index].En[0] : Places[index].Zh[0]) : Gmt(zone.GetUtcOffset(instant));
        return Show(instant, zone, local, instant, source);
    }

    /// <summary>
    /// 本机时区是表里的哪一行：先按 Windows id + 国家 / 地区换成 IANA 名认（香港的人 China Standard Time → Asia/Hong_Kong →「香港」，
    /// 同 mac 按 IANA 认），换不出（没有 ICU、不是表里的）再按 Windows id 取第一座。认不出 -1。
    /// </summary>
    private static int LocalPlace(TimeZoneInfo zone, string? region)
    {
        region ??= RegionOrNull();
        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, region, out var iana) &&
            Array.FindIndex(Places, place => place.Iana == iana) is var byIana and >= 0)
        {
            return byIana;
        }

        return Array.FindIndex(Places, place => place.Zone == zone.Id);
    }

    private static string? RegionOrNull()
    {
        try
        {
            return System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// 表里没有的本机时区写「GMT+8」「GMT-3」「GMT+5:30」（mac 的 localizedName(.shortGeneric) 认不出时最后也退成这种；
    /// Windows 的 StandardName 跟系统显示语言、只有标准时间那个名字，不跟界面语言）。
    /// ponytail: 不写「巴西时间」这种地名（要 ICU 的本地化时区名，.NET 没有接口），缺的城市往表里加一行。
    /// </summary>
    private static string Gmt(TimeSpan offset)
    {
        if (offset == TimeSpan.Zero)
        {
            return "GMT";
        }

        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var abs = offset.Duration();
        return abs.Minutes == 0
            ? $"GMT{sign}{abs.Hours}"
            : $"GMT{sign}{abs.Hours}:{abs.Minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    private static TimeZoneInfo? Zone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }

    /// <summary>大字是那边的钟点（和参照的那天不是同一天时前面写「明天」「昨天」），右边小字「城市 · 日期 星期」。</summary>
    private static Calculator.Result Show(DateTime instantUtc, TimeZoneInfo zone, string name, DateTime referenceUtc, TimeZoneInfo referenceZone)
    {
        var there = TimeZoneInfo.ConvertTimeFromUtc(instantUtc, zone);
        var time = T("{0:HH:mm}", there);
        var shown = (there.Date - TimeZoneInfo.ConvertTimeFromUtc(referenceUtc, referenceZone).Date).Days switch
        {
            1 => L10n.Id("launcher.time.tomorrow", "明天 {0}", time),
            -1 => L10n.Id("launcher.time.yesterday", "昨天 {0}", time),
            _ => time,
        };
        return new Calculator.Result(shown, shown, Array.Empty<CalcCopy>(), name + " · " + T("{0:M月d日 dddd}", there), WritesBack: false);
    }

    /// <summary>钟点：「3pm」「3:30 pm」「15:00」「下午3点」「3点半」「晚上8点15分」；光一个数（「15」）不算。</summary>
    private static (int Hour, int Minute)? Clock(Group period, Group hour, Group separator, Group minute, Group meridiem)
    {
        if (!hour.Success || !(period.Success || separator.Success || meridiem.Success) ||
            (separator.Value == ":" && (!minute.Success || minute.Value == "半")))
        {
            return null;
        }

        var h = Int(hour.Value);
        var m = minute.Value == "半" ? 30 : minute.Success ? Int(minute.Value) : 0;
        if (m is < 0 or > 59)
        {
            return null;
        }

        if (meridiem.Success)
        {
            if (h is < 1 or > 12)
            {
                return null;
            }

            h = h % 12 + (meridiem.Value.StartsWith('p') ? 12 : 0);
        }
        else if (period.Success)
        {
            switch (period.Value)
            {
                case "下午" when h < 12:
                    h += 12;
                    break;
                // 「晚上12点」是半夜，不是中午
                case "傍晚" or "晚上":
                    h = h == 12 ? 0 : h < 12 ? h + 12 : h;
                    break;
                case "中午" when h is >= 1 and <= 10:
                    h += 12;
                    break;
                case "凌晨" when h == 12:
                    h = 0;
                    break;
            }
        }

        return h is >= 0 and <= 23 ? (h, m) : null;
    }

    /// <summary>最靠前的城市名（同一处取最长的）：在文字里的位置、长度、哪个城市、表里的写法。头一个字都不在文字里的名字不去找。</summary>
    private static (int Index, int Length, int Place, string Shown)? FirstPlace(string text)
    {
        (int Index, int Length, int Place, string Shown)? best = null;
        foreach (var (name, shown, place) in Names)
        {
            if (text.IndexOf(name[0]) < 0)
            {
                continue;
            }

            var index = text.IndexOf(name, StringComparison.Ordinal);
            if (index >= 0 && (best is null || index < best.Value.Index))
            {
                best = (index, name.Length, place, shown);
            }
        }

        return best;
    }

    private static bool OnlyFillers(string text)
    {
        var rest = text;
        foreach (var word in ChineseFillers)
        {
            rest = rest.Replace(word, " ", StringComparison.Ordinal);
        }

        return rest.Split(new[] { ' ', '\t', ',', '，', '=', '→', '>', '-' }, StringSplitOptions.RemoveEmptyEntries)
            .All(EnglishFillers.Contains);
    }
}
