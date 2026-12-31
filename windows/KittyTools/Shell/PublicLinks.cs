// 公开网址的入口（PLAN-v45 R241，mac 0.11.0 issue #78：Shell/PublicLinks.swift，b2d2301d a1f0d600 afc26c64 4d5b5bd5）：
// kittytools://（Dev 版 kittytools-dev://），任何程序、终端、脚本都能打开。认两种：notify（Core NotifyLink：推一条提示到屏幕上）、
// activity（Core NotifyActivity：把一件进行中的事挂在刘海两边，PLAN-v67，PublicLinks.Activity.cs）。带按钮问你一句不走网址（发完就走，没地方交回）：
// 命令行小工具 + 命名管道，PublicLinks.Ask.cs / PublicLinks.AskPipe.cs；来源、名单、允不允许三样共用。
// 资源管理器右键那条路（--explorer）不走这里。
// Windows 的做法（mac 是 Info.plist 登记、苹果事件的审计令牌认发送方）：
// - 只在「接收其他 App 发来的提示」开着时在 HKCU\Software\Classes\<方案> 登记网址协议（URL Protocol，命令「exe --link "%1"」），关掉、卸载时删掉；
//   关着时这个网址系统根本不认（比 mac 多挡一层：开关关着时什么都起不来）。exe 换了地方（便携版挪了文件夹）重写。
// - 系统打开网址时，起「KittyTools.exe --link 网址」的就是调用 ShellExecute 的那个进程——它就是发送方（Program.Main 里、单实例之前认：Identify）：
//   · 父进程已经退出（或者进程号被别人用了：它比我们起得晚）：同 mac「发完就退出的」，算「命令行」；
//   · 读不了它的位置：退出途中 / 退出了还没被收走的（mac 的僵尸）等最多 0.5 s、退出了算「命令行」；一直活着却读不了的（受保护的进程）认不出，不理；
//   · 带了 --link 的只认「--link 网址」正好两个参数，别的开关一律不看（复查 A1：网址里没转义的引号会进命令行，能多塞 --uninstall-cleanup 这类参数；
//     Program.Main 第一步就认它）；拆不出网址的（多了参数、太长、带换行）、认不出发送方的、浏览器发来的：不起来、不转给在跑的那个；
//   · 系统替别人打开网址的中转进程（svchost、RuntimeBroker…，商店应用、系统界面打开网址时）：分不出是谁，不理；
//   · 浏览器（exe 名在表里，或者注册表 StartMenuInternet、https 默认打开方式登记的）一律不认：分不出是哪个网站；
//   · 控制台程序（PE 头的子系统是 3：cmd、PowerShell、python、node、各种命令行工具）都算「命令行」一个来源（mac：不在 .app 里的）；
//   · 签名有效的按发行商 + exe 名认（WinVerifyTrust 验过的那张签名，PublicLinks.Signer.cs，同 mac 按团队），别的按 exe 的完整路径认
//     （Core PublicLinkRules.PublisherKey / AppKey），名字取文件说明；explorer、rundll32 也是替别人转手的，同中转进程不认（复查 A2）。
//   挡不住、也不打算挡的：本机已经在跑的程序（它本来也能在屏幕上画任何东西，同 mac）。这一层挡的是网页。
// - 已经有一个在跑：认好发送方后经单实例管道转过去（第一行 link、网址、来源编号、名字、位置）；收的那边核对管道那头的进程就是本 exe
//   （GetNamedPipeClientProcessId，别的程序直接往管道里写、冒充来源的不认）。没在跑就照常起来、外壳起好后自己做（Pending）。
// - 总开关 ExternalNotices（默认关）、每个来源第一次问允许 / 不允许（30 秒，没点 = 这次不允许、下次再问；一次只问一个来源）、
//   限频去重（NotifyLink.Throttle）、外来的字收拾过（NotifyLink.Clean）、提示的字不进日志（只记来源编号和语气）。
// - 提示正露着一条进行中的、带按钮的、挂着的提醒、那一张（NoticeHost.HoldsOutside）：外来的排着（最多 5 条、60 秒），空了再出，过期的只记进
//   最近的提示。外来的不挡外来的（NoticeHost.ShowOutside）。没写 duration 的按语气、有没有说明 / 「打开」按钮停
//   （来源那一行、「不再接收」不算，同 mac）。转过来时不让出前台（SingleInstance）。
// - openUrl 只开 https / http、发送方自己的链接，命令行发来的还能开装在装程序的地方的程序自己的链接（PLAN-v67，NotifyLink.Opens）；按钮写域名
//   或者会打开哪个程序，点了就交给写的那一个。问的那条两个按钮一直露着、没有 ×（NoticeHost.ShowAsk），图标是 Kitty 自己的（外面的程序冒充不了）；
//   提示前面画发送方的图标、语气挂在右下角，展开的卡片最下面一行「来自「X」」+「不再接收」（NoticeHost.ShowOutside，同 mac originRow）。
// - 提示音：网址里带 sound 的才响，响设置里选的（ExternalSound，没存过 = 玻璃、空串 = 不响）或网址里写的那个声音名；提示真的出来那一刻才响，
//   录屏录音时不响，全局 5 秒最多一声，一声最多放 5 秒。
// - 全屏程序、全屏 D3D、演示模式时（SHQueryUserNotificationState）不问、不弹、只记进最近的提示（同 mac 专注模式开着时）；openUrl 的发送方在 Windows 目录里的只开 https / http。
// 和 mac 不一样的（PLAN-v45 §2）：认不出专注模式本身（PLAN-v30 §2），只认上面那几种；bundleId 不认（Windows 没有）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.Win32;

namespace KittyTools;

/// <summary>发网址的是谁（Program.Main 里认好，经管道带过来）。Key 是 PublicLinkRules.AppKey / CliKey；Name、Path 命令行是 null。</summary>
/// <remarks>Pid：发网址的那个程序的进程（挂着的事、问着的那句在它退出时收掉），命令行、认不出是 0；At：什么时候打开的（Unix 毫秒，认先后用），0 = 不知道。</remarks>
internal sealed record LinkSender(string Key, string? Name, string? Path, bool Browser = false, uint Pid = 0, long At = 0)
{
    /// <summary>写进日志的：编号里可能是 exe 的完整路径（带用户名），只写 exe 名；命令行是 cli。</summary>
    public string LogName => Path is { } path ? System.IO.Path.GetFileName(path) : "cli";
}

internal static partial class PublicLinks
{
    /// <summary>网址方案（Release kittytools、Dev kittytools-dev；同 mac PUBLIC_URL_SCHEME）。</summary>
#if DEBUG
    public const string Scheme = "kittytools-dev";
#else
    public const string Scheme = "kittytools";
#endif

    /// <summary>单实例管道里第一行（SingleInstance 认它）。</summary>
    public const string PipeCommand = "link";

    /// <summary>登记的命令里的那个参数（Program.Main 认：带了它却拆不出网址的不起来）。</summary>
    public const string CommandFlag = PublicLinkRules.CommandFlag;

    /// <summary>这一次启动就是网址起的（第一个进程自己那一条）：外壳起好以后交给 Receive。</summary>
    public static (string Url, LinkSender Sender)? Pending { get; set; }

    private static readonly NotifyLink.Throttle Throttle = new();
    private static readonly List<(long At, Action Run, Action? Expire)> Held = new();
    private static readonly Dictionary<string, LinkSender> Seen = new(StringComparer.Ordinal);
    private static DispatcherQueueTimer? _pump;

    /// <summary>认得出的一条网址：提示或者活动，二选一。</summary>
    private readonly record struct Incoming(NotifyLink? Notice, NotifyActivity? Activity);

    /// <summary>
    /// 正在问的那一个来源：等着的那条（问着时又来的换掉它；null = 又收掉了）、什么时候问的（Unix 毫秒）、问的那条出来过没有（还排着是 false）、
    /// 问的是不是「能不能带按钮」。问的那条还在不在岛上：NoticeHost.IsAsking(this)。
    /// </summary>
    private sealed class Prompt
    {
        public required LinkSender Sender { get; init; }

        public Incoming? Waiting { get; set; }

        public long At { get; set; }

        public double Seconds { get; init; } = PublicLinkRules.AskSeconds;

        public bool Shown { get; set; }

        public bool ForButtons { get; init; }
    }

    private static Prompt? _prompt;

    /// <summary>一秒能来好几条的那几句日志各是什么时候记的（Speaks）。</summary>
    private static readonly Dictionary<string, long> Spoken = new(StringComparer.Ordinal);

    private static long _lastSound;
    private static bool _hooked;

    /// <summary>注册表里现在写的命令（null = 这次启动还没碰过；空 = 删了）。</summary>
    private static string? _written;

    private static IReadOnlySet<string> OwnSchemes { get; } = new HashSet<string>(StringComparer.Ordinal) { "kittytools", "kittytools-dev" };

    // MARK: 命令行（Program.Main，WinUI 起来之前）

    /// <summary>KittyTools.exe --link 网址：网址（参数正好是这两个、本 App 的方案开头的，别的 null；规则在 Core PublicLinkRules.LinkArgument）。</summary>
    public static string? ParseArgs(IReadOnlyList<string> args) => PublicLinkRules.LinkArgument(args, Scheme, NotifyLink.MaxLength);

    /// <summary>
    /// 认发送方（这个进程刚被起来时、在单实例之前调）：父进程是谁，规则见文件头。null = 认不出（不理）。
    /// </summary>
    public static LinkSender? Identify()
    {
        try
        {
            var processes = ClipboardFormats.SnapshotProcesses();
            if (!processes.TryGetValue((uint)Environment.ProcessId, out var self) || self.Parent == 0 ||
                !processes.ContainsKey(self.Parent) || !StartedBefore(self.Parent))
            {
                // 发完就退出了（终端里 start 一下、脚本）：同 mac hasExited，算命令行
                return new LinkSender(PublicLinkRules.CliKey, null, null, At: StartedAt());
            }

            // 读不了位置：父进程正在退出、或者退出了只剩还没被收走的进程对象时也读不了（mac 4d5b5bd5：终端连发时一半是这样的僵尸）。
            // 每 20 ms 再看一次、最多 0.5 s：退出了按命令行算，读出来了照常认；一直活着却读不了的（受保护的进程）认不出
            var path = ClipboardFormats.ProcessImage(self.Parent);
            for (var attempt = 0; path is not { Length: > 0 } && attempt < 25; attempt++)
            {
                if (HasExited(self.Parent))
                {
                    return new LinkSender(PublicLinkRules.CliKey, null, null, At: StartedAt());
                }

                Thread.Sleep(20);
                path = ClipboardFormats.ProcessImage(self.Parent);
            }

            if (path is not { Length: > 0 } || PublicLinkRules.IsBroker(path))
            {
                return null;
            }

            // 控制台程序（终端、脚本）发来的都算「命令行」一个来源
            return (Subsystem(path) == PublicLinkRules.ConsoleSubsystem && !PublicLinkRules.IsBrowser(path, RegisteredBrowsers())
                ? new LinkSender(PublicLinkRules.CliKey, null, null)
                : SenderOf(path, self.Parent)) with { At = StartedAt() };
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>这个 exe 当发送方：浏览器标出来；签名有效的按发行商 + exe 名认（复查 C §7.2 #54，同 mac 有团队的按团队 + bundle id），别的按路径。</summary>
    private static LinkSender SenderOf(string path, uint pid)
    {
        if (PublicLinkRules.IsBrowser(path, RegisteredBrowsers()))
        {
            return new LinkSender(PublicLinkRules.AppKey(path), null, path, Browser: true);
        }

        var key = Publisher(path) is { } publisher ? PublicLinkRules.PublisherKey(publisher, path) : PublicLinkRules.AppKey(path);
        return new LinkSender(key, NotifyLink.Clean(ClipboardFormats.DisplayName(path), 40, keepsLines: false), path, Pid: pid);
    }

    /// <summary>
    /// 系统起我们的那一刻（Unix 毫秒）：同一个脚本连着发的几条各起一个进程，转过来的先后说不准，按这个认谁先谁后（PLAN-v67，mac「按到的先后办」）。
    /// </summary>
    private static long StartedAt()
    {
        try
        {
            using var self = Process.GetCurrentProcess();
            return new DateTimeOffset(self.StartTime).ToUnixTimeMilliseconds();
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>父进程比我们（child 给了就是它）起得早（进程号没被别人接着用）；问不到时间（权限不够）当是。</summary>
    private static bool StartedBefore(uint parent, uint? child = null)
    {
        try
        {
            using var process = Process.GetProcessById((int)parent);
            using var self = child is { } pid ? Process.GetProcessById((int)pid) : Process.GetCurrentProcess();
            return process.StartTime <= self.StartTime;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }

    /// <summary>父进程已经退出（快照里还在、只剩没被收走的进程对象也算）；问不到（权限不够）当没退出。</summary>
    private static bool HasExited(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.HasExited;
        }
        catch (ArgumentException)
        {
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>exe 头里的子系统（读开头 4 KB）。</summary>
    private static int? Subsystem(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var head = new byte[4096];
            var read = stream.Read(head, 0, head.Length);
            return PublicLinkRules.Subsystem(head.AsSpan(0, read));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// 登记了的浏览器的 exe：StartMenuInternet（这个用户的、本机的）、https 的默认打开方式，和 RegisteredApplications 里登记了能开 http / https 的
    /// 全部程序（复查 A9，同 mac「系统登记成能开 https 的 App 一律不认」：改了名的便携 Chromium 只要登记过也算）。
    /// </summary>
    private static List<string> RegisteredBrowsers()
    {
        var list = new List<string>();
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var clients = hive.OpenSubKey(@"SOFTWARE\Clients\StartMenuInternet");
            foreach (var name in clients?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                using var command = clients!.OpenSubKey(name + @"\shell\open\command");
                if (ExeOf(command?.GetValue(null) as string) is { } exe)
                {
                    list.Add(exe);
                }
            }

            // RegisteredApplications：值是 Capabilities 键的位置，它下面 URLAssociations 里 http / https 写的是 ProgID，ProgID 的打开命令就是那个程序
            using var registered = hive.OpenSubKey(@"SOFTWARE\RegisteredApplications");
            foreach (var value in registered?.GetValueNames() ?? Array.Empty<string>())
            {
                if (registered!.GetValue(value) is not string capabilities || capabilities.Length is 0 or > 512)
                {
                    continue;
                }

                using var associations = hive.OpenSubKey(capabilities.TrimEnd('\\') + @"\URLAssociations");
                foreach (var scheme in new[] { "http", "https" })
                {
                    if (associations?.GetValue(scheme) is string progId && progId.Length is > 0 and <= 256)
                    {
                        using var command = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command");
                        if (ExeOf(command?.GetValue(null) as string) is { } exe)
                        {
                            list.Add(exe);
                        }
                    }
                }
            }
        }

        if (Handler("https") is { } https)
        {
            list.Add(https);
        }

        return list;
    }

    /// <summary>命令行里的 exe（带引号的取引号里那段，不带的取第一个空格前）。</summary>
    private static string? ExeOf(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var text = command.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            return end > 1 ? text[1..end] : null;
        }

        var space = text.IndexOf(' ');
        return space < 0 ? text : text[..space];
    }

    /// <summary>一个网址方案的默认打开方式的 exe（AssocQueryString ASSOCSTR_EXECUTABLE；没有给 null）。</summary>
    private static string? Handler(string scheme)
    {
        try
        {
            uint size = 1024;
            var buffer = new char[size];
            var result = AssocQueryString(0x1000 /* ASSOCF_IS_PROTOCOL */, 2 /* ASSOCSTR_EXECUTABLE */, scheme, null, buffer, ref size);
            return result == 0 && size > 1 ? new string(buffer, 0, (int)size - 1) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>管道里 link 后面最多几行。</summary>
    public const int PipeLines = 7;

    /// <summary>管道里的几行：link、网址、来源编号、名字（命令行空）、位置（命令行空）、是不是浏览器、进程号、什么时候打开的。</summary>
    public static string Encode(string url, LinkSender sender)
        => string.Join('\n', PipeCommand, url, sender.Key, sender.Name ?? string.Empty, sender.Path ?? string.Empty, sender.Browser ? "1" : "0",
            sender.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture), sender.At.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>管道里读到的几行（第一行 link 已经认过）。不对给 null。</summary>
    public static (string Url, LinkSender Sender)? Decode(IReadOnlyList<string> lines)
    {
        if (lines.Count < 5 || !lines[0].StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase) || lines[0].Length > NotifyLink.MaxLength ||
            lines[1].Length is 0 or > 1024)
        {
            return null;
        }

        var cli = lines[1] == PublicLinkRules.CliKey;
        if (!cli && !lines[1].StartsWith("app:", StringComparison.Ordinal) && !lines[1].StartsWith("pub:", StringComparison.Ordinal))
        {
            return null;
        }

        return (lines[0], new LinkSender(lines[1], cli ? null : NotifyLink.Clean(lines[2], 40, keepsLines: false),
            cli || lines[3].Length == 0 ? null : lines[3], lines[4] == "1",
            lines.Count > 5 && uint.TryParse(lines[5], out var pid) ? pid : 0, lines.Count > 6 && long.TryParse(lines[6], out var at) ? at : 0));
    }

    /// <summary>
    /// 管道那头是不是本 exe（收的那边、在管道服务线程上调）：别的程序直接往管道里写、冒充来源的不认。
    /// </summary>
    public static bool FromOurselves(SafeHandle pipe)
    {
        return GetNamedPipeClientProcessId(pipe.DangerousGetHandle(), out var pid) && ClipboardFormats.ProcessImage(pid) is { } image &&
               string.Equals(image, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
    }

    // MARK: 登记网址协议

    /// <summary>启动时、设置改了：开关开着就登记（命令没变不写），关着删掉。只在 UI 线程调。</summary>
    public static void Apply()
    {
        if (!_hooked)
        {
            _hooked = true;
            SettingsService.Changed += Apply;
        }

        ActivitiesChanged();
        AsksChanged();
        var exe = Environment.ProcessPath ?? string.Empty;
        var command = $"\"{exe}\" {CommandFlag} \"%1\"";
        if (!SettingsService.Current.ExternalNotices || exe.Length == 0)
        {
            if (_written != string.Empty)
            {
                Remove();
                _written = string.Empty;
            }

            return;
        }

        if (_written == command)
        {
            return;
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + Scheme, writable: true);
            key.SetValue(null, "URL:" + Paths.ProductName);
            key.SetValue("URL Protocol", string.Empty);
            using (var icon = key.CreateSubKey("DefaultIcon", writable: true))
            {
                icon.SetValue(null, exe + ",0");
            }

            using (var open = key.CreateSubKey(@"shell\open\command", writable: true))
            {
                open.SetValue(null, command);
            }

            _written = command;
            Log.Info("links.registered");
        }
        catch (Exception ex)
        {
            Log.Warn($"links.register-failed {ex.GetType().Name}");
        }
    }

    /// <summary>删掉登记（开关关了、卸载时；UninstallCleanup 在 WinUI 之前调，这里不碰设置和界面）。</summary>
    public static bool Remove()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + Scheme, throwOnMissingSubKey: false);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"links.remove-failed {ex.GetType().Name}");
            return false;
        }
    }

    // MARK: 收

    /// <summary>外壳起好了：这次启动自己带来的那一条也交进来。</summary>
    public static void ReceivePending()
    {
        if (Pending is { } pending)
        {
            Pending = null;
            Receive(pending.Url, pending.Sender);
        }
    }

    /// <summary>收到一条（UI 线程）：认不出的网址、浏览器、本 App 自己、开关关着的不理；名单里不允许的不显示；没问过的先问。</summary>
    public static void Receive(string url, LinkSender sender)
    {
        var link = new Incoming(NotifyLink.Parse(url, Scheme), NotifyActivity.Parse(url, Scheme));
        if (link.Notice is null && link.Activity is null)
        {
            // 自家网址里的命令名（mac 同样记）；是别人写的，太长的不记
            var host = Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Host.Length <= 32 ? parsed.Host : "-";
            Log.Warn($"links.unknown-url host={host}");
            return;
        }

        if (sender.Browser)
        {
            Log.Info($"links.browser-ignored {sender.LogName}");
            return;
        }

        if (sender.Path is { } path && string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!SettingsService.Current.ExternalNotices)
        {
            if (Speaks("off " + sender.Key))
            {
                Log.Info($"links.off {sender.LogName}");
            }

            return;
        }

        if (link.Activity is { Notice.Title.Length: 0 } bare && bare.State != NotifyActivity.Kind.End)
        {
            // 标题没写：沿用这件事现在的（挂着的，或者还在等你点允许的）
            if (TitleOf(bare.Id, sender.Key) is not { } title)
            {
                if (Speaks("title " + sender.Key))
                {
                    Log.Warn($"links.activity-untitled {sender.LogName}");
                }

                return;
            }

            link = new Incoming(null, bare with { Notice = bare.Notice with { Title = title } });
        }

        Note(sender);
        switch (SourceOf(sender.Key)?.Allowed)
        {
            case false:
                // 被挡下的也刷新「上次发来」：不让它被新来的挤出名单、又问一遍
                Touch(sender);
                if (Speaks("blocked " + sender.Key))
                {
                    Log.Info($"links.blocked {sender.LogName}");
                }

                break;
            case true:
                Open(link, sender);
                break;
            default:
                Ask(sender, link);
                break;
        }
    }

    private static ExternalSource? SourceOf(string key) => SettingsService.Current.ExternalSources?.FirstOrDefault(source => source.Key == key);

    /// <summary>记下最近发来过的（「不再接收」时要照它补进名单）。</summary>
    private static void Note(LinkSender sender)
    {
        if (Seen.Count > 64)
        {
            Seen.Clear();
        }

        Seen[sender.Key] = sender;
    }

    /// <summary>活动的更新一秒能来好几条：同一句日志一分钟最多记一次。</summary>
    private static bool Speaks(string what)
    {
        if (Spoken.TryGetValue(what, out var last) && Math.Abs(Now - last) < 60_000)
        {
            return false;
        }

        if (Spoken.Count > 64)
        {
            Spoken.Clear();
        }

        Spoken[what] = Now;
        return true;
    }

    /// <summary>全屏程序、全屏 D3D、演示模式（复查 C §7.2 #81，同 mac 专注模式开着时）：不问、不弹。</summary>
    private static bool IsQuiet => SHQueryUserNotificationState(out var state) == 0 && PublicLinkRules.IsQuiet(state);

    private static void Open(Incoming link, LinkSender sender)
    {
        if (link.Activity is { } activity)
        {
            Update(activity, sender);
        }
        else if (link.Notice is { } notice)
        {
            Show(notice, sender);
        }
    }

    /// <summary>第一次：问「「X」想显示提示」，30 秒没点 = 这次不允许。一次只问一个来源（问着时别的来源来的这次不问、也不显示）。</summary>
    private static void Ask(LinkSender sender, Incoming link)
    {
        if (link.Activity is { State: not NotifyActivity.Kind.Running } over)
        {
            // 这件事完了：同一个 id 下次再来算新的一件，照样问
            Asked.Remove(sender.Key + "\n" + over.Id);
            if (over.State == NotifyActivity.Kind.End)
            {
                // 收掉一件没挂上去的事，不值得问；等着的正是它就不补出来了
                if (_prompt is { } waiting && waiting.Sender.Key == sender.Key && waiting.Waiting?.Activity?.Id == over.Id)
                {
                    waiting.Waiting = null;
                }

                return;
            }
        }

        if (IsQuiet)
        {
            if (Speaks("quiet " + sender.Key))
            {
                Log.Info($"links.quiet {sender.LogName}");
            }

            return;
        }

        var now = Now;
        if (_prompt is { } open && now - open.At < PublicLinkRules.AskSeconds * 1000)
        {
            if (open.Sender.Key != sender.Key)
            {
                if (Speaks("busy " + sender.Key))
                {
                    Log.Info($"links.asking-other {sender.LogName}");
                }

                return;
            }

            // 同一个来源又来一条：换掉等着的那条。问的那条还排着、还露着就不再问；被别的提示换走了、点了 × 就再问一次（同 mac）
            open.Waiting = link;
            if (!open.Shown || NoticeHost.IsAsking(open))
            {
                return;
            }
        }

        if (link.Activity is { State: NotifyActivity.Kind.Running } running)
        {
            // 同一件事的更新只问一次：每秒来一条的话，没点、点了 × 之后马上又问，就赶不走了
            if (Asked.Count > 64)
            {
                Asked.Clear();
            }

            if (!Asked.Add(sender.Key + "\n" + running.Id))
            {
                return;
            }
        }

        var prompt = _prompt = new Prompt { Sender = sender, Waiting = link, At = now };
        var title = sender.Name is { } name ? T("「{0}」想显示提示", name) : T("命令行程序想显示提示");
        WhenFree(() =>
        {
            if (!ReferenceEquals(_prompt, prompt))
            {
                return;
            }

            prompt.Shown = true;
            prompt.At = Now;
            ShowPrompt(prompt, title, allowed => Answer(sender, allowed));
            Log.Info($"links.ask {sender.LogName}");
        });
    }

    /// <summary>
    /// Kitty 自己问「允许 / 不允许」的那条：不带说明（两个按钮占了地方，标题要放得下，同 mac）；图标是 Kitty 的——外面来的提示、提问前面永远是它们
    /// 自己的图标，冒充不了这一句（PLAN-v67）。两个按钮一开始就并排露着（「允许」是主按钮、在最右），没有 ×，照常到点收。
    /// </summary>
    private static void ShowPrompt(Prompt prompt, string title, Action<bool> answer)
        => NoticeHost.ShowAsk(prompt.Seconds, title, new NoticeSource(Paths.ProductName, Environment.ProcessPath), prompt,
            new NoticeAction(T("允许"), () => answer(true)), new NoticeAction(T("不允许"), () => answer(false)));

    /// <summary>
    /// 答了。buttons：答的是「能不能带按钮」——以前允许过显示提示的，只记这一样；头一次来的，允许就两样都允许、不允许就都不允许。
    /// </summary>
    private static void Answer(LinkSender sender, bool allowed, bool buttons = false)
    {
        // 先取下来再记：一记名单，设置的通知当场就回到 Apply，可能马上接着问下一样
        var open = _prompt?.Sender.Key == sender.Key ? _prompt : null;
        if (open is not null)
        {
            _prompt = null;
        }

        Record(sender, buttons ? SourceOf(sender.Key)?.Allowed ?? allowed : allowed, buttons ? allowed : null);
        // 答过了：以后在设置里移除它，正在跑的那件事也要能再问
        Asked.RemoveWhere(one => one.StartsWith(sender.Key + "\n", StringComparison.Ordinal));
        if (allowed && SettingsService.Current.ExternalNotices && open?.Waiting is { } waiting)
        {
            Open(waiting, open.Sender);
        }

        Tend();
    }

    /// <summary>为哪几件事问过（来源 + id）：活动的更新不再问第二次。</summary>
    private static readonly HashSet<string> Asked = new(StringComparer.Ordinal);

    private static void Show(NotifyLink notice, LinkSender sender)
    {
        var quiet = IsQuiet;
        switch (Throttle.Admit(sender.Key, notice.Title + "\n" + notice.Body, Now))
        {
            case NotifyLink.Throttle.Verdict.Drop:
                return;
            case NotifyLink.Throttle.Verdict.Mute:
                Log.Info($"links.muted {sender.LogName}");
                if (!quiet)
                {
                    var title = sender.Name is { } name ? T("「{0}」发得太频繁，先停 1 分钟", name) : T("命令行程序发得太频繁，先停 1 分钟");
                    WhenFree(() => NoticeHost.ShowFrom(title, NoticeTone.Warning, new NoticeSource(sender.Name, sender.Path)));
                }

                return;
        }

        Touch(sender);
        var tone = notice.Level switch
        {
            NotifyLink.Kind.Success => NoticeTone.Success,
            NotifyLink.Kind.Warning => NoticeTone.Warning,
            NotifyLink.Kind.Error => NoticeTone.Error,
            _ => NoticeTone.Normal,
        };
        // 来源不写进说明（PLAN-v45 复查 C §7.2 #98）：NoticeHost 在展开的卡片最下面另起一行「来自「X」」+「不再接收」、前面画发送方的图标
        // （mac originRow / Leading.source）。那一行是 Kitty 自己写的、不受说明 4 行的限制，说明里写什么都冒充不了它
        var source = new NoticeSource(sender.Name, sender.Path);
        var actions = Actions(notice, sender);
        // 停多久：网址里写了照它；没写按语气、有没有说明、有没有「打开」按钮算（同 mac：来源那一行和「不再接收」不算说明、不算按钮，
        // 不然每条外来的都按「带按钮」停 6 秒）
        var seconds = notice.Duration ?? NoticeRules.Seconds(false, error: tone == NoticeTone.Error, warning: tone == NoticeTone.Warning,
            hasDetail: notice.Body is not null, hasActions: actions.Any(action => action.Opens), length: SettingsService.Current.NoticeLength);
        Log.Info($"links.show {sender.LogName} {notice.Level}");
        void Remember() => NoticeHost.Remember(notice.Title, notice.Body ?? string.Empty, tone, actions, source);
        // 全屏程序正占着：同系统通知，不弹，只记进最近的提示。它正带按钮问着你（PublicLinks.Ask）时又来的多半就是催这一问的
        // （Claude Code 等几秒会发「需要你确认」），排到你点完再出就是一句过时的话，也只记
        if (quiet || IsAskingFor(sender.Key))
        {
            Remember();
            return;
        }

        WhenFree(() =>
        {
            // 外来的不挡外来的（mac holdsOutside 不算 origin 不空的）：下一条外来的直接换上，自家的进行中 / 带按钮 / 挂着的照旧挡。
            // 「全屏时藏起来」藏掉了就不响（mac 只在真出来那一刻响，PLAN-v45 复查 A7）
            if (NoticeHost.ShowOutside(seconds, notice.Title, notice.Body ?? string.Empty, tone, source,
                    () => SetAllowed(sender.Key, allowed: false), actions))
            {
                Chime(notice.Sound);
            }
        }, Remember);
    }

    /// <summary>
    /// 提示上的按钮：openUrl 能开的（NotifyLink.Opens）是「打开 &lt;域名&gt;」或「打开「X」」（X 是登记的打开方式，不是网址里报的）。
    /// 「不再接收」在卡片最下面的来源那一行（NoticeHost.ShowOutside 的 mute），不是按钮。
    /// </summary>
    private static NoticeAction[] Actions(NotifyLink notice, LinkSender sender)
    {
        var actions = new List<NoticeAction>();
        if (notice.OpenUrl is { } url)
        {
            var handler = Handler(url.Scheme);
            if (NotifyLink.Opens(url, handler, sender.Path, OwnSchemes, Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    SquirrelFolder(handler) is { } own ? InstallFolders.Append(own).ToArray() : InstallFolders, SystemClaims(url.Scheme)))
            {
                if (url.Scheme is "https" or "http")
                {
                    // 域名照网址里的写法（国际化域名是 xn-- 那种，认得出是不是长得像的假域名），再收拾一遍
                    actions.Add(new NoticeAction(T("打开 {0}", NotifyLink.Clean(url.IdnHost, 60, keepsLines: false)), () => Launch(url), Opens: true));
                }
                else if (handler is not null)
                {
                    var name = NotifyLink.Clean(ClipboardFormats.DisplayName(handler), 40, keepsLines: false);
                    // 点的那一刻再认一遍：这中间登记换了人就不交出去（按钮上写的是谁就是谁）
                    actions.Add(new NoticeAction(L10n.Id("links.openApp", "打开「{0}」", name), () =>
                    {
                        if (string.Equals(Handler(url.Scheme), handler, StringComparison.OrdinalIgnoreCase))
                        {
                            Launch(url);
                        }
                    }, Opens: true));
                }
            }
            else if (Speaks("scheme " + sender.Key))
            {
                Log.Info($"links.url-refused {sender.LogName} {url.Scheme}");
            }
        }

        return actions.ToArray();
    }

    /// <summary>装程序的地方：Program Files（两个）、%LOCALAPPDATA%\Programs、商店的别名；各家装在 %LOCALAPPDATA% 下自己文件夹里的看 SquirrelFolder。</summary>
    private static IReadOnlyList<string> InstallFolders { get; } = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps"),
    }.Where(folder => folder.Length > 0).ToArray();

    /// <summary>Slack、Discord、GitHub Desktop 这类 Squirrel 装的：%LOCALAPPDATA% 下自己的文件夹、里面放着它的 Update.exe；临时目录不算。</summary>
    private static string? SquirrelFolder(string? handler)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (handler is null || local.Length == 0 || !handler.StartsWith(local + "\\", StringComparison.OrdinalIgnoreCase) ||
            handler[(local.Length + 1)..].Split('\\') is not [{ Length: > 0 } name, _, ..] || name is "." or ".." ||
            name.Equals("Temp", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var folder = Path.Combine(local, name);
        return File.Exists(Path.Combine(folder, "Update.exe")) ? folder : null;
    }

    /// <summary>系统自带的程序也认领这个协议（本机那一份登记指到 Windows 目录里）：命令行发来的不开（mac「系统自带 App 认领的不给」）。</summary>
    private static bool SystemClaims(string scheme)
    {
        try
        {
            using var command = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\" + scheme + @"\shell\open\command");
            return ExeOf(command?.GetValue(null) as string) is { } exe &&
                   (exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) ||
                    exe.StartsWith("%SystemRoot%", StringComparison.OrdinalIgnoreCase) || !Path.IsPathRooted(exe));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    private static void Launch(Uri url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn($"links.open-failed {ex.GetType().Name}");
        }
    }

    /// <summary>
    /// 提示不忙就当场做；忙着（NoticeHost.HoldsOutside）就排着，每半秒看一次，空了按先后做。最多排 HoldLimit 条（挤掉最早的）、
    /// 排 HoldMilliseconds，过期的丢掉。
    /// </summary>
    /// <remarks>expire：排到过期、被挤掉时做的（提示记进最近的提示；问的、太频繁的那句没有）。</remarks>
    private static void WhenFree(Action run, Action? expire = null)
    {
        if (!NoticeHost.HoldsOutside && Held.Count == 0)
        {
            run();
            return;
        }

        Held.Add((Now, run, expire));
        if (Held.Count > PublicLinkRules.HoldLimit)
        {
            var dropped = Held[0].Expire;
            Held.RemoveAt(0);
            dropped?.Invoke();
        }

        if (_pump is null)
        {
            _pump = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _pump.Interval = TimeSpan.FromMilliseconds(500);
            _pump.Tick += (_, _) => Pump();
        }

        _pump.Start();
    }

    private static void Pump()
    {
        while (Held.Count > 0 && Now - Held[0].At > PublicLinkRules.HoldMilliseconds)
        {
            var expired = Held[0].Expire;
            Held.RemoveAt(0);
            expired?.Invoke();
        }

        if (Held.Count > 0 && !NoticeHost.HoldsOutside)
        {
            var first = Held[0];
            Held.RemoveAt(0);
            first.Run();
        }

        if (Held.Count == 0)
        {
            _pump?.Stop();
        }
    }

    /// <summary>
    /// 响一声（提示出来的那一刻）：网址里没要、设置里选了「不响」、正在录屏录音、离上一声不到 5 秒时不响。网址里写的名字这台电脑上没有，
    /// 响设置里那一声。自己选的长文件放 5 秒就停（PublicLinkRules.SoundSeconds，同 mac soundLimit）。
    /// </summary>
    private static void Chime(NotifyLink.Chime? request)
    {
        if (request is null || RecordingHost.IsRecording || AudioHost.IsRecording || Now - _lastSound < PublicLinkRules.SoundGap)
        {
            return;
        }

        var chosen = SettingsService.Current.ExternalSound ?? Reminders.DefaultChime;
        if (chosen.Length == 0)
        {
            return;
        }

        _lastSound = Now;
        ReminderSound.Play(request.Named is { } named && ReminderSound.Exists(named) ? named : ReminderSound.Exists(chosen) ? chosen : Reminders.DefaultChime,
            limitSeconds: PublicLinkRules.SoundSeconds);
    }

    // MARK: 名单

    private static void Record(LinkSender sender, bool allowed, bool? asks = null)
    {
        var settings = SettingsService.Current;
        settings.ExternalSources = PublicLinkRules.Record(settings.ExternalSources, sender.Key, sender.Name, sender.Path, allowed, Now, asks);
        SettingsService.Save();
    }

    private static void Touch(LinkSender sender)
    {
        var settings = SettingsService.Current;
        if (PublicLinkRules.Touch(settings.ExternalSources, sender.Key, sender.Name, sender.Path, Now) is { } list)
        {
            settings.ExternalSources = list;
            SettingsService.Save();
        }
    }

    /// <summary>改允不允许（提示上的「不再接收」、设置页的开关）；名单里已经没有它（设置里移除了、被挤出去了）就照最近发来的补上。</summary>
    public static void SetAllowed(string key, bool allowed)
    {
        var settings = SettingsService.Current;
        if (settings.ExternalSources?.FirstOrDefault(source => source.Key == key) is { } found)
        {
            found.Allowed = allowed;
            SettingsService.Save();
            return;
        }

        if (Seen.TryGetValue(key, out var sender))
        {
            Record(sender, allowed);
        }
    }

    /// <summary>设置页「能带按钮问你」（PLAN-v67）：问过的来源才有这一行。</summary>
    public static void SetAsks(string key, bool asks)
    {
        if (SourceOf(key) is { } found)
        {
            found.Asks = asks;
            SettingsService.Save();
        }
    }

    /// <summary>设置页「移除」：下次发来时再问。</summary>
    public static void Forget(string key)
    {
        var settings = SettingsService.Current;
        settings.ExternalSources = settings.ExternalSources?.Where(source => source.Key != key).ToList();
        SettingsService.Save();
    }

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    [LibraryImport("shlwapi.dll", EntryPoint = "AssocQueryStringW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int AssocQueryString(uint flags, int str, string assoc, string? extra, [Out] char[] output, ref uint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetNamedPipeClientProcessId(IntPtr pipe, out uint clientProcessId);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
