// 别的程序推到屏幕上的一条提示（PLAN-v45 R241，mac 0.11.0 issue #78：b2d2301d a1f0d600 afc26c64 4d5b5bd5，Shell/NotifyLink.swift）：
// 公开网址 kittytools://notify?title=…&body=…&level=…&duration=…&openUrl=…&sound=…（Dev 版 kittytools-dev://；字段名和 mac 一样，
// 同一段脚本两边都能用；mac 的 bundleId 在 Windows 上认不出是哪个程序，不认）。这里只放纯函数，配单测（NotifyLinkTests，期望值照 mac）：
// 拆网址、收拾字、点了能打开什么、限频、名单，和认发送方用的几样（PE 头里的子系统、浏览器、系统的中转进程）。
// 谁发来的、问不问、出不出提示在 App 的 Shell/PublicLinks.cs。网址和字段发布后只加不改（别人的脚本、AI 工具的钩子写死了它）。
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

/// <summary>一条外来的提示（拆好、收拾好的）。</summary>
public sealed record NotifyLink(string Title, string? Body, NotifyLink.Kind Level, double? Duration, Uri? OpenUrl, NotifyLink.Chime? Sound)
{
    /// <summary>语气（level）：决定停多久、图标。不认识的当 info。</summary>
    public enum Kind
    {
        Info,
        Success,
        Warning,
        Error,
    }

    /// <summary>要不要响一声（sound）：Named 是网址里写的声音名（这台电脑上没有时响设置里那一声）；Preferred 响设置里选的。</summary>
    public sealed record Chime(string? Named)
    {
        public static readonly Chime Preferred = new((string?)null);
    }

    public const string Host = "notify";

    /// <summary>整条网址最长多少字节（再长的不认）。</summary>
    public const int MaxLength = 8192;

    public const int TitleLimit = 80;
    public const int BodyLimit = 400;
    public const double MinDuration = 2;
    public const double MaxDuration = 30;

    /// <summary>
    /// 拆网址（同 mac init?(_ url:)）：方案是 scheme、主机名是 notify、标题收拾完不空才算；整条超过 MaxLength、认不出的字段不管。
    /// </summary>
    public static NotifyLink? Parse(string url, string scheme)
        => NotifyFields.Parse(url, scheme, Host) is { } fields && From(fields) is { Title.Length: > 0 } notice ? notice : null;

    /// <summary>拆好的字段 → 一条（activity 也用它）；标题没写（收拾完是空的）时是空串，要不要由调用方定。</summary>
    internal static NotifyLink From(NotifyFields fields)
    {
        var title = Clean(fields.Value("title") ?? string.Empty, TitleLimit, keepsLines: false);
        var body = fields.Value("body") is { } rawBody ? Clean(rawBody, BodyLimit, keepsLines: true) : null;
        var level = (fields.Value("level") ?? string.Empty).ToLowerInvariant() switch
        {
            "success" => Kind.Success,
            "warning" => Kind.Warning,
            "error" => Kind.Error,
            _ => Kind.Info,
        };
        double? duration = double.TryParse(fields.Value("duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && double.IsFinite(seconds)
            ? Math.Clamp(seconds, MinDuration, MaxDuration)
            : null;
        var open = fields.Value("openUrl", plusIsSpace: false) is { } link && Uri.TryCreate(link, UriKind.Absolute, out var uri) ? uri : null;
        return new NotifyLink(title, string.IsNullOrEmpty(body) ? null : body, level, duration, open, fields.Value("sound") is { } sound ? ParseSound(sound) : null);
    }

    /// <summary>sound 字段（同 mac sound(_:)）：1 / true / yes / default 响设置里的；不写、0 / false / no / none 不响；一段声音名就响它（file: 不认）。</summary>
    public static Chime? ParseSound(string text)
    {
        var word = text.Trim();
        switch (word.ToLowerInvariant())
        {
            case "1" or "true" or "yes" or "default":
                return Chime.Preferred;
            case "" or "0" or "false" or "no" or "none":
                return null;
        }

        // 自己选的文件（file:…）是设置里的事，网址里不认
        return !word.StartsWith(Reminders.ChimeFilePrefix, StringComparison.Ordinal) && Reminders.IsValidChime(word) ? new Chime(word) : null;
    }

    /// <summary>
    /// 收拾要画到屏幕上、念给读屏的字（同 mac clean）：去掉控制字符和格式字符（改文字方向的、零宽的；留着连接 emoji 的 U+200D），
    /// tab 和（不留行时的）换行变空格，行分隔符当换行；首尾空白去掉；超过 limit 个字（按用户看到的字算）截断加「…」。
    /// </summary>
    public static string Clean(string text, int limit, bool keepsLines)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            switch (Rune.GetUnicodeCategory(rune))
            {
                case UnicodeCategory.Control:
                    // \r 和别的控制字符都丢（\r\n 只留 \n）
                    if (rune.Value == '\n')
                    {
                        builder.Append(keepsLines ? '\n' : ' ');
                    }
                    else if (rune.Value == '\t')
                    {
                        builder.Append(' ');
                    }

                    break;
                case UnicodeCategory.Format:
                    if (rune.Value == 0x200D)
                    {
                        builder.Append(rune.ToString());
                    }

                    break;
                case UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator:
                    builder.Append(keepsLines ? '\n' : ' ');
                    break;
                case UnicodeCategory.Surrogate:
                    // 落单的代理项（坏的 UTF-16）不要
                    break;
                default:
                    builder.Append(rune.ToString());
                    break;
            }
        }

        var trimmed = builder.ToString().Trim();
        var info = new StringInfo(trimmed);
        if (info.LengthInTextElements <= limit)
        {
            return trimmed;
        }

        return info.SubstringByTextElements(0, limit - 1).Trim() + "…";
    }

    /// <summary>
    /// openUrl 能不能打开（同 mac opens）：https / http（有主机）能；file:、本 App 自己的网址（绕一圈）、系统的协议（IsSystemScheme）一律不行。
    /// 别的方案看是谁发的（handler：注册表里登记的那个 exe）：
    /// - 某个程序发的（sender）：默认打开方式就是它自己时能——那是它自己的链接；
    /// - 命令行发的（sender 是 null，mac issue #113）：handler 装在装程序的地方（folders：Program Files、%LOCALAPPDATA%\Programs……）时能，
    ///   下载文件夹、临时目录里的不行（点一下别变成第一次运行它）。按钮上写着会打开哪个程序，多一步你点一下。
    /// 两种都不开系统自带程序认领的（systemClaims：这个协议在本机的登记指到 Windows 目录里，ssh、telnet 常被换成别的终端，只看 handler 挡不住）。
    /// </summary>
    /// <remarks>
    /// windowsDirectory：发送方在 Windows 目录里（系统自带的程序：替别人转手的 explorer、rundll32 已经不认，这里兜别的）只开 https / http——
    /// search-ms:、ms-settings: 这类的默认打开方式就是它们自己，「发送方自己的链接」会成立（复查 A2：search-ms 能开远程 WebDAV 搜索，已知的钓鱼手法）。
    /// </remarks>
    public static bool Opens(
        Uri url, string? handler, string? sender, IReadOnlySet<string> ownSchemes, string? windowsDirectory = null,
        IReadOnlyList<string>? folders = null, bool systemClaims = false)
    {
        var scheme = url.Scheme.ToLowerInvariant();
        if (ownSchemes.Contains(scheme) || scheme == "file")
        {
            return false;
        }

        if (scheme is "https" or "http")
        {
            return url.Host.Length > 0;
        }

        if (handler is null || (windowsDirectory is { Length: > 0 } && Inside(handler, windowsDirectory)))
        {
            return false;
        }

        if (sender is not null)
        {
            return SamePath(handler, sender);
        }

        return !systemClaims && !IsSystemScheme(scheme) && folders?.Any(folder => folder.Length > 0 && Inside(handler, folder)) == true;
    }

    /// <summary>一打开就动手、或者交给系统的协议（mac 按「有没有系统自带 App 认领」挡，Windows 上大半没登记成那样，写成名单）：命令行发来的不开。</summary>
    private static bool IsSystemScheme(string scheme)
        => scheme.StartsWith("ms-", StringComparison.Ordinal) || scheme.StartsWith("microsoft.", StringComparison.Ordinal) ||
           scheme is "ssh" or "sftp" or "telnet" or "rlogin" or "tn3270" or "ftp" or "ftps" or "smb" or "nfs" or "vnc" or "rdp" or "mailto" or "tel" or
               "sms" or "callto" or "search" or "search-ms" or "ldap" or "shell" or "javascript" or "vbscript" or "data" or "about" or "res" or "mk" or "its";

    private static string Plain(string path)
    {
        try
        {
            return Path.GetFullPath(path.Trim('"')).TrimEnd('\\');
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }

    private static bool Inside(string path, string folder)
        => Plain(path).StartsWith(Plain(folder) + "\\", StringComparison.OrdinalIgnoreCase);

    private static bool SamePath(string a, string b) => string.Equals(Plain(a), Plain(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 限频（同 mac Throttle，拍板第 9 项）：每个来源 Window 毫秒内最多 Burst 条，超了停 Pause 毫秒（这一下回 Mute，说一次）；
    /// 同一个来源同样的字 Echo 毫秒内只出一次。时刻用毫秒（单测好给）。
    /// </summary>
    public sealed class Throttle
    {
        public enum Verdict
        {
            Show,
            Drop,
            Mute,
        }

        public const int Burst = 5;
        public const long Window = 10_000;
        public const long Pause = 60_000;
        public const long Echo = 3_000;

        private readonly Dictionary<string, List<long>> _recent = new(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _mutedUntil = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (string Text, long At)> _last = new(StringComparer.Ordinal);

        public Verdict Admit(string source, string text, long now)
        {
            if (_mutedUntil.TryGetValue(source, out var until) && now < until)
            {
                return Verdict.Drop;
            }

            if (_last.TryGetValue(source, out var previous) && previous.Text == text && now - previous.At < Echo)
            {
                return Verdict.Drop;
            }

            var stamps = (_recent.GetValueOrDefault(source) ?? new List<long>()).Where(at => now - at < Window).ToList();
            if (stamps.Count >= Burst)
            {
                _mutedUntil[source] = now + Pause;
                _recent.Remove(source);
                return Verdict.Mute;
            }

            stamps.Add(now);
            _recent[source] = stamps;
            _last[source] = (text, now);
            return Verdict.Show;
        }
    }
}

/// <summary>名单里的一个来源（设置页列它；存在这台电脑的设置里，不导出、不同步，同 mac 不注册默认值）。</summary>
public sealed class ExternalSource
{
    /// <summary>认来源用的：签名有效的程序「pub:&lt;发行商&gt;:&lt;exe 名&gt;」、别的程序「app:&lt;exe 完整路径&gt;」（都是小写）、命令行「cli」。</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>程序的名字（收拾过）；null = 命令行。</summary>
    public string? Name { get; set; }

    /// <summary>exe 的位置（画图标、设置页列出来）；null = 命令行。</summary>
    public string? Path { get; set; }

    public bool Allowed { get; set; }

    /// <summary>能不能带按钮问你（PLAN-v67，mac Source.asks）：单独问过才有，null = 还没问过。Allowed 关着时不算数。</summary>
    public bool? Asks { get; set; }

    /// <summary>上次发来（问过、允许过、显示过、被挡下）的时刻（Unix 毫秒）。</summary>
    public long LastSeen { get; set; }
}

/// <summary>认发送方、管名单的纯函数（同 mac PublicLinks 里不碰系统的那几样）。</summary>
public static class PublicLinkRules
{
    public const string CliKey = "cli";

    /// <summary>登记的命令「"exe" --link "%1"」里的那个参数。</summary>
    public const string CommandFlag = "--link";

    /// <summary>
    /// 这次启动是不是网址起的（参数里有 --link，不管在第几个）。是的话 Program.Main 只认 LinkArgument，别的开关一律不看——
    /// 网址里没转义的引号会进命令行（微软文档写明），「a" --uninstall-cleanup --remove-data "」这样能多塞参数（复查 A1）。
    /// </summary>
    public static bool IsLinkLaunch(IReadOnlyList<string> args)
        => args.Any(arg => string.Equals(arg, CommandFlag, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 网址起的那次启动里的网址：参数必须正好是「--link 网址」两个，网址是本 App 的方案开头、不超过 maxLength、不带换行和 NUL；
    /// 多了一个参数（引号塞进来的）、少了、别的方案，一律 null（不理，也不起来）。
    /// </summary>
    public static string? LinkArgument(IReadOnlyList<string> args, string scheme, int maxLength)
    {
        if (args.Count != 2 || !string.Equals(args[0], CommandFlag, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var url = args[1];
        return url.StartsWith(scheme + ":", StringComparison.OrdinalIgnoreCase) && url.Length <= maxLength &&
               url.IndexOfAny(new[] { '\n', '\r', '\0' }) < 0
            ? url
            : null;
    }

    /// <summary>名单最多记多少个（按上次发来的先后，旧的挤掉）。</summary>
    public const int MaxSources = 50;

    /// <summary>问「允许 / 不允许」那条挂多久（秒）。</summary>
    public const double AskSeconds = 30;

    /// <summary>忙着时最多排几条、排多久（毫秒）。</summary>
    public const int HoldLimit = 5;

    public const long HoldMilliseconds = 60_000;

    /// <summary>提示音：两声之间至少隔几毫秒。</summary>
    public const long SoundGap = 5_000;

    /// <summary>提示音一声最多放几秒（同 mac soundLimit；自己选的长文件到点停）。</summary>
    public const double SoundSeconds = 5;

    /// <summary>没签名（或签名验不过）的程序的来源编号：按 exe 的完整路径（不分大小写，同 mac 没团队的按 bundle id + 位置）。</summary>
    public static string AppKey(string exePath) => "app:" + exePath.ToLowerInvariant();

    /// <summary>
    /// 签名有效的程序的来源编号：按签名的发行商 + exe 名（同 mac 有团队的按「团队 + bundle id」）——Squirrel 这类每次更新换一个带版本号的文件夹的、
    /// 挪了安装位置的，还认得是同一个来源，不重问。发行商只取 WinVerifyTrust 验过的那张签名的名字（PublicLinks.Publisher）。
    /// </summary>
    public static string PublisherKey(string publisher, string exePath)
        => "pub:" + NotifyLink.Clean(publisher, 100, keepsLines: false).ToLowerInvariant() + ":" + System.IO.Path.GetFileName(exePath).ToLowerInvariant();

    /// <summary>
    /// SHQueryUserNotificationState 的结果里哪几种算「这会儿别打扰」（同 mac 专注模式开着时：外来的不问、不弹）：
    /// 2 全屏程序 / 演示设置（QUNS_BUSY）、3 全屏 D3D（QUNS_RUNNING_D3D_FULL_SCREEN）、4 演示模式（QUNS_PRESENTATION_MODE）。
    /// </summary>
    public static bool IsQuiet(int state) => state is 2 or 3 or 4;

    /// <summary>
    /// PE 头里的子系统（IMAGE_OPTIONAL_HEADER.Subsystem）：2 = 图形界面程序，3 = 控制台程序；读不出给 null。
    /// head 是 exe 开头的几 KB。控制台程序（cmd、PowerShell、python、node、各种命令行工具）发来的都算「命令行」一个来源（mac：不在 .app 里的）。
    /// </summary>
    public static int? Subsystem(ReadOnlySpan<byte> head)
    {
        if (head.Length < 0x40 || head[0] != 'M' || head[1] != 'Z')
        {
            return null;
        }

        var pe = BitConverter.ToInt32(head[0x3C..0x40]);
        // 签名 4 字节 + 文件头 20 字节之后是可选头；子系统在可选头的第 68 字节（PE32 和 PE32+ 一样）
        if (pe < 0 || pe + 24 + 70 > head.Length || head[pe] != 'P' || head[pe + 1] != 'E' || head[pe + 2] != 0 || head[pe + 3] != 0)
        {
            return null;
        }

        return BitConverter.ToUInt16(head[(pe + 24 + 68)..(pe + 24 + 70)]);
    }

    public const int ConsoleSubsystem = 3;

    /// <summary>认得出的浏览器（exe 名，不分大小写）：登记表里没有的也算（mac：系统登记成能开 https 的 App 一律不认）。WebView2 的宿主也算。</summary>
    private static readonly string[] BrowserNames =
    {
        "msedge.exe", "chrome.exe", "firefox.exe", "brave.exe", "opera.exe", "opera_gx.exe", "vivaldi.exe", "iexplore.exe", "chromium.exe",
        "arc.exe", "waterfox.exe", "librewolf.exe", "thorium.exe", "floorp.exe", "zen.exe", "msedgewebview2.exe", "360se.exe", "360chrome.exe",
        "qqbrowser.exe", "sogouexplorer.exe", "ucbrowser.exe", "2345explorer.exe", "liebao.exe", "maxthon.exe", "yandex.exe", "browser.exe",
    };

    /// <summary>发送方是不是浏览器：exe 名在上面那张表里，或者就是登记了的浏览器（registered：注册表 StartMenuInternet、https 的默认打开方式的 exe）。</summary>
    public static bool IsBrowser(string exePath, IEnumerable<string> registered)
    {
        var name = System.IO.Path.GetFileName(exePath);
        return BrowserNames.Contains(name, StringComparer.OrdinalIgnoreCase) ||
               registered.Any(browser => string.Equals(browser.Trim('"'), exePath, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 系统替别人打开网址的中转进程：商店应用、系统界面打开网址时，起我们的是它们，认不出真正是谁发的——不理（不当成哪个程序问一遍）。
    /// </summary>
    private static readonly string[] BrokerNames =
    {
        // explorer（Win+R、.url、快捷方式、「explorer.exe 网址」都是它转手）、rundll32（url.dll 的 FileProtocolHandler）：允许它一次 = 全放行（复查 A2）
        "explorer.exe", "rundll32.exe", "svchost.exe", "sihost.exe", "runtimebroker.exe", "dllhost.exe", "applicationframehost.exe", "wwahost.exe", "browser_broker.exe",
        "services.exe", "smss.exe", "wininit.exe", "winlogon.exe", "csrss.exe",
    };

    public static bool IsBroker(string exePath) => BrokerNames.Contains(System.IO.Path.GetFileName(exePath), StringComparer.OrdinalIgnoreCase);

    /// <summary>问过以后记下允许 / 不允许（同 mac record）：同一个来源先去掉旧的；名单按上次发来的先后、最多 MaxSources 个。</summary>
    public static List<ExternalSource> Record(
        IEnumerable<ExternalSource>? sources, string key, string? name, string? path, bool allowed, long now, bool? asks = null)
    {
        var list = (sources ?? Enumerable.Empty<ExternalSource>()).Where(source => source.Key != key).ToList();
        list.Add(new ExternalSource { Key = key, Name = name, Path = path, Allowed = allowed, Asks = asks, LastSeen = now });
        return Trim(list);
    }

    /// <summary>
    /// 发来了一条（同 mac touch）：更新上次发来的时刻、名字和位置；一分钟内名字位置都没变就不动（免得每条都写设置）。
    /// 返回 null = 不用改（名单里没有它，或者不到一分钟）。
    /// </summary>
    public static List<ExternalSource>? Touch(IReadOnlyList<ExternalSource>? sources, string key, string? name, string? path, long now)
    {
        if (sources is null || sources.FirstOrDefault(source => source.Key == key) is not { } found ||
            (now - found.LastSeen <= 60_000 && found.Name == name && found.Path == path))
        {
            return null;
        }

        var list = sources.Select(source => source.Key == key
            ? new ExternalSource { Key = key, Name = name, Path = path, Allowed = source.Allowed, Asks = source.Asks, LastSeen = now }
            : source).ToList();
        return Trim(list);
    }

    /// <summary>新发来的在前，最多 MaxSources 个（同 mac encode）。</summary>
    public static List<ExternalSource> Trim(IEnumerable<ExternalSource> sources)
        => sources.OrderByDescending(source => source.LastSeen).Take(MaxSources).ToList();
}

/// <summary>
/// 公开网址拆开的字段（notify、activity 共用，同 mac NotifyLink.Fields）：主机名对得上、整条不超过 MaxLength 才拆。同名的字段取第一个；
/// 字里的「+」当空格（网页表单的老规矩；要真的加号写 %2B），openUrl 里的不换（网址里的加号是加号）。
/// </summary>
public sealed class NotifyFields
{
    private readonly Dictionary<string, string> _items = new(StringComparer.Ordinal);

    private NotifyFields()
    {
    }

    public static NotifyFields? Parse(string url, string scheme, string host)
    {
        if (string.IsNullOrEmpty(url) || Encoding.UTF8.GetByteCount(url) > NotifyLink.MaxLength)
        {
            return null;
        }

        var prefix = scheme + "://";
        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var rest = url[prefix.Length..];
        // 主机名后面的路径不管（同 mac 只看 host()：notify/?title=、notify/x?title= 都认）
        var end = rest.IndexOfAny(new[] { '/', '?' });
        if (!string.Equals(end < 0 ? rest : rest[..end], host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var fields = new NotifyFields();
        var query = rest.IndexOf('?');
        if (query < 0)
        {
            return fields;
        }

        var text = rest[(query + 1)..];
        var hash = text.IndexOf('#');
        foreach (var pair in (hash < 0 ? text : text[..hash]).Split('&'))
        {
            var equals = pair.IndexOf('=');
            var name = equals < 0 ? pair : pair[..equals];
            if (name.Length > 0)
            {
                _ = fields._items.TryAdd(name, equals < 0 ? string.Empty : pair[(equals + 1)..]);
            }
        }

        return fields;
    }

    public string? Value(string name, bool plusIsSpace = true)
    {
        if (!_items.TryGetValue(name, out var raw))
        {
            return null;
        }

        try
        {
            return Uri.UnescapeDataString(plusIsSpace ? raw.Replace('+', ' ') : raw);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    /// <summary>同 Value，编进来的字节不是合法 UTF-8 的（%FF）当没有：认东西用的字段（activity 的 id）不能含含糊糊地收。</summary>
    public string? Strict(string name)
    {
        if (!_items.TryGetValue(name, out var raw))
        {
            return null;
        }

        var bytes = new List<byte>();
        for (var index = 0; index < raw.Length; index++)
        {
            if (raw[index] == '%' && index + 2 < raw.Length &&
                byte.TryParse(raw.AsSpan(index + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var one))
            {
                bytes.Add(one);
                index += 2;
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(raw[index] == '+' ? " " : raw[index].ToString()));
            }
        }

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes.ToArray());
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
