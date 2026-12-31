// 外部推送提示（PLAN-v45 R241，mac issue #78）：kittytools://notify 的网址怎么拆、字怎么收拾、点了能打开什么、限频，
// 认发送方用的几样（PE 头的子系统、浏览器、中转进程）和名单。期望值照 mac NotifyLinkTests（Windows 不认 bundleId、路径换成 exe）。
// 登记网址协议、单实例管道、真的出提示不测（HANDTEST 3240 起）。
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NotifyLinkTests
{
    private static NotifyLink? Link(string text) => NotifyLink.Parse(text, "kittytools");

    [TestMethod]
    public void IssueExampleParses()
    {
        var notice = Link("kittytools://notify?title=%E6%9E%84%E5%BB%BA%E5%AE%8C%E6%88%90&body=frontend+%E7%BC%96%E8%AF%91%E8%80%97%E6%97%B6+12s" +
                          "&level=info&duration=4&openUrl=https%3A%2F%2Fgithub.com%2Fa%3Fb%3D1&bundleId=com.example.app");
        Assert.IsNotNull(notice);
        Assert.AreEqual("构建完成", notice.Title);
        Assert.AreEqual("frontend 编译耗时 12s", notice.Body);
        Assert.AreEqual(NotifyLink.Kind.Info, notice.Level);
        Assert.AreEqual(4.0, notice.Duration);
        Assert.AreEqual(new Uri("https://github.com/a?b=1"), notice.OpenUrl);
    }

    [TestMethod]
    public void RejectsWhatIsNotANotice()
    {
        Assert.IsNull(Link("kittytools://run/clipboard"));
        Assert.IsNull(Link("kittytools://notify?body=x"));
        Assert.IsNull(Link("kittytools://notify?title=%20%0A%E2%80%8B"), "只有空白和零宽字符");
        Assert.IsNull(Link("kittytools://notify?title=" + new string('a', NotifyLink.MaxLength)));
        Assert.IsNull(Link("https://notify?title=ok"), "别的方案");
        Assert.AreEqual("ok", Link("kittytools://NOTIFY?title=ok")?.Title);
        Assert.AreEqual("ok", Link("kittytools://notify/?title=ok&title=second")?.Title, "同名取第一个");
        Assert.AreEqual("ok", Link("kittytools://notify/x?title=ok")?.Title, "主机名后面的路径不管（同 mac）");
        Assert.IsNull(Link("kittytools://notifyx?title=ok"));
        Assert.AreEqual("ok", NotifyLink.Parse("kittytools-dev://notify?title=ok", "kittytools-dev")?.Title);
        Assert.IsNull(NotifyLink.Parse("kittytools://notify?title=ok", "kittytools-dev"), "Dev 版不认正式版的方案");
    }

    [TestMethod]
    public void LevelAndDurationAreClamped()
    {
        Assert.AreEqual(NotifyLink.Kind.Error, Link("kittytools://notify?title=a&level=ERROR")?.Level);
        Assert.AreEqual(NotifyLink.Kind.Info, Link("kittytools://notify?title=a&level=critical")?.Level);
        Assert.AreEqual(2.0, Link("kittytools://notify?title=a&duration=0.5")?.Duration);
        Assert.AreEqual(30.0, Link("kittytools://notify?title=a&duration=3600")?.Duration);
        Assert.IsNull(Link("kittytools://notify?title=a&duration=Infinity")?.Duration);
        Assert.IsNull(Link("kittytools://notify?title=a&duration=NaN")?.Duration);
        Assert.IsNull(Link("kittytools://notify?title=a&duration=soon")?.Duration);
        Assert.IsNull(Link("kittytools://notify?title=a&body=%20")?.Body);
    }

    [TestMethod]
    public void TextIsCleaned()
    {
        Assert.AreEqual("moc.elppa", NotifyLink.Clean("moc.\u202Eelppa\u200B\u0007", 80, keepsLines: false));
        Assert.AreEqual("👨\u200D👩\u200D👧", NotifyLink.Clean("👨\u200D👩\u200D👧", 80, keepsLines: false), "连 emoji 的 U+200D 留着");
        Assert.AreEqual("a b c d", NotifyLink.Clean("a\r\nb\tc\u2028d", 80, keepsLines: false));
        Assert.AreEqual("a\nb\nc", NotifyLink.Clean(" a\r\nb\u2029c ", 80, keepsLines: true));
        Assert.AreEqual("一二三…", NotifyLink.Clean("一二三四五六", 4, keepsLines: false));
        Assert.AreEqual("一二三四", NotifyLink.Clean("一二三四", 4, keepsLines: false));
        var body = NotifyLink.Clean(new string('长', 1000), NotifyLink.BodyLimit, keepsLines: true);
        Assert.AreEqual(NotifyLink.BodyLimit, new System.Globalization.StringInfo(body).LengthInTextElements);
    }

    [TestMethod]
    public void OnlySafeLinksOpen()
    {
        var own = new HashSet<string>(StringComparer.Ordinal) { "kittytools", "kittytools-dev" };
        const string Kettu = @"C:\Program Files\Kettu\Kettu.exe";
        const string Explorer = @"C:\Windows\explorer.exe";
        bool Opens(string text, string? handler = null, string? sender = Kettu) => NotifyLink.Opens(new Uri(text), handler, sender, own);

        Assert.IsTrue(Opens("https://github.com/x"));
        Assert.IsTrue(Opens("HTTP://example.com"));
        Assert.IsFalse(Opens(@"file:///C:/Users/me/x.bat", Explorer, Explorer));
        Assert.IsFalse(Opens("kittytools://notify?title=again", Kettu));
        Assert.IsFalse(Opens("KittyTools-Dev://run/clipboard", Kettu));
        Assert.IsTrue(Opens("kettu://session/1", @"c:\program files\kettu\KETTU.exe"), "发送方自己的链接（路径不分大小写）");
        Assert.IsFalse(Opens("ms-settings:privacy", Explorer), "交给别的程序的不行");
        Assert.IsFalse(Opens("ssh://host"));
        Assert.IsFalse(Opens("kettu://session/1", Kettu, sender: null), "命令行发来的没有自己的链接");

        // 复查 A2：Windows 目录下的发送方只开 https / http（search-ms 的默认打开方式就是 explorer，「自己的链接」会成立）
        const string Windows = @"C:\Windows";
        Assert.IsFalse(NotifyLink.Opens(new Uri("search-ms:query=x"), Explorer, Explorer, own, Windows));
        Assert.IsFalse(NotifyLink.Opens(new Uri("ms-settings:privacy"), @"C:\Windows\ImmersiveControlPanel\SystemSettings.exe",
            @"C:\Windows\ImmersiveControlPanel\SystemSettings.exe", own, Windows));
        Assert.IsTrue(NotifyLink.Opens(new Uri("https://example.com"), null, Explorer, own, Windows));
        Assert.IsTrue(NotifyLink.Opens(new Uri("kettu://session/1"), Kettu, Kettu, own, Windows), "不在 Windows 目录里的照旧");
        Assert.IsTrue(NotifyLink.Opens(new Uri("kettu://session/1"), @"C:\WindowsApps\Kettu.exe", @"C:\WindowsApps\Kettu.exe", own, Windows),
            "名字以 Windows 开头的别的文件夹不算");
    }

    /// <summary>命令行发来的（PLAN-v67，mac issue #113）：装在装程序的地方的开得了；系统的协议、系统也认领的、下载文件夹里的不行。</summary>
    [TestMethod]
    public void CommandLineOpensInstalledApps()
    {
        var own = new HashSet<string>(StringComparer.Ordinal) { "kittytools" };
        var folders = new[] { @"C:\Program Files", @"C:\Users\a\AppData\Local\Programs" };
        const string windows = @"C:\Windows";
        bool Opens(string url, string? handler, bool claimed = false) => NotifyLink.Opens(new Uri(url), handler, null, own, windows, folders, claimed);
        Assert.IsTrue(Opens("kettu://session/1", @"C:\Program Files\Kettu\Kettu.exe"));
        Assert.IsTrue(Opens("kettu://session/1", @"C:\Users\a\AppData\Local\Programs\Kettu\Kettu.exe"));
        Assert.IsFalse(Opens("kettu://session/1", @"C:\Users\a\Downloads\Kettu.exe"));
        Assert.IsFalse(Opens("kettu://session/1", null));
        Assert.IsFalse(Opens("kittytools://notify?title=x", @"C:\Program Files\Kettu\Kettu.exe"));
        Assert.IsFalse(Opens("ssh://host", @"C:\Program Files\PuTTY\putty.exe"));
        Assert.IsFalse(Opens("ms-settings:privacy", @"C:\Program Files\Kettu\Kettu.exe"));
        Assert.IsFalse(Opens("kettu://session/1", @"C:\Program Files\Kettu\Kettu.exe", claimed: true));
        Assert.IsFalse(Opens("kettu://session/1", @"C:\Windows\System32\x.exe"));
        Assert.IsFalse(Opens("file:///C:/x.exe", @"C:\Program Files\Kettu\Kettu.exe"));
    }

    [TestMethod]
    public void ThrottleLimitsBursts()
    {
        var throttle = new NotifyLink.Throttle();
        const long Start = 1_000_000_000;
        for (var index = 0; index < 5; index++)
        {
            Assert.AreEqual(NotifyLink.Throttle.Verdict.Show, throttle.Admit("cli", index.ToString(), Start + index * 1000));
        }

        Assert.AreEqual(NotifyLink.Throttle.Verdict.Mute, throttle.Admit("cli", "5", Start + 5_000));
        Assert.AreEqual(NotifyLink.Throttle.Verdict.Drop, throttle.Admit("cli", "6", Start + 30_000));
        Assert.AreEqual(NotifyLink.Throttle.Verdict.Show, throttle.Admit("app", "6", Start + 30_000), "来源之间互不影响");
        Assert.AreEqual(NotifyLink.Throttle.Verdict.Show, throttle.Admit("cli", "7", Start + 66_000));
        Assert.AreEqual(NotifyLink.Throttle.Verdict.Drop, throttle.Admit("cli", "7", Start + 67_000), "同样的字 3 秒内只出一次");
        Assert.AreEqual(NotifyLink.Throttle.Verdict.Show, throttle.Admit("cli", "7", Start + 70_000));
        var slow = new NotifyLink.Throttle();
        for (var index = 0; index < 20; index++)
        {
            Assert.AreEqual(NotifyLink.Throttle.Verdict.Show, slow.Admit("cli", index.ToString(), Start + index * 3000L), "慢慢发的不算刷屏");
        }
    }

    [TestMethod]
    public void SoundField()
    {
        NotifyLink.Chime? Sound(string value) => Link("kittytools://notify?title=a&sound=" + value)!.Sound;
        Assert.IsNull(Link("kittytools://notify?title=a")!.Sound);
        Assert.AreEqual(NotifyLink.Chime.Preferred, Sound("1"));
        Assert.AreEqual(NotifyLink.Chime.Preferred, Sound("TRUE"));
        Assert.AreEqual(NotifyLink.Chime.Preferred, Sound("default"));
        Assert.IsNull(Sound("0"));
        Assert.IsNull(Sound("none"));
        Assert.AreEqual(new NotifyLink.Chime("Glass"), Sound("Glass"));
        Assert.AreEqual(new NotifyLink.Chime("My Bell"), Sound("My+Bell"));
        Assert.IsNull(Sound("..%2Fx"));
        Assert.IsNull(Sound("a%2Fb"));
        Assert.IsNull(Sound("file:bell.mp3"));
    }

    [TestMethod]
    public void PlusStaysInOpenUrl()
    {
        var notice = Link("kittytools://notify?title=a+b&openUrl=https%3A%2F%2Fx.com%2F%3Fq%3Dc+d");
        Assert.AreEqual("a b", notice?.Title);
        Assert.AreEqual("https://x.com/?q=c+d", notice?.OpenUrl?.OriginalString);
    }

    [TestMethod]
    public void SendersAndSources()
    {
        // PE 头：子系统在可选头第 68 字节（PE32 / PE32+ 一样）
        var head = new byte[0x200];
        head[0] = (byte)'M';
        head[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(head, 0x3C);
        Encoding.ASCII.GetBytes("PE\0\0").CopyTo(head, 0x80);
        BitConverter.GetBytes((ushort)3).CopyTo(head, 0x80 + 24 + 68);
        Assert.AreEqual(PublicLinkRules.ConsoleSubsystem, PublicLinkRules.Subsystem(head));
        BitConverter.GetBytes((ushort)2).CopyTo(head, 0x80 + 24 + 68);
        Assert.AreEqual(2, PublicLinkRules.Subsystem(head));
        Assert.IsNull(PublicLinkRules.Subsystem(new byte[] { (byte)'M', (byte)'Z' }));
        Assert.IsNull(PublicLinkRules.Subsystem(new byte[0x200]), "不是 MZ 开头");

        Assert.IsTrue(PublicLinkRules.IsBrowser(@"C:\Program Files\Google\Chrome\Application\chrome.exe", Array.Empty<string>()));
        Assert.IsTrue(PublicLinkRules.IsBrowser(@"D:\Tools\MyBrowser\fox.exe", new[] { "\"D:\\Tools\\MyBrowser\\FOX.exe\"" }), "登记了的浏览器");
        Assert.IsFalse(PublicLinkRules.IsBrowser(@"C:\Users\me\AppData\Local\Programs\Microsoft VS Code\Code.exe", Array.Empty<string>()));
        Assert.IsTrue(PublicLinkRules.IsBroker(@"C:\Windows\System32\svchost.exe"));
        Assert.IsTrue(PublicLinkRules.IsBroker(@"C:\Windows\explorer.exe"), "替 Win+R、.url、快捷方式转手（复查 A2）");
        Assert.IsTrue(PublicLinkRules.IsBroker(@"C:\Windows\System32\rundll32.exe"));
        Assert.IsFalse(PublicLinkRules.IsBroker(@"C:\Program Files\Kettu\Kettu.exe"));
        Assert.AreEqual(@"app:c:\tools\a.exe", PublicLinkRules.AppKey(@"C:\Tools\A.exe"));

        // 签名有效的按发行商 + exe 名认（复查 C §7.2 #54）：Squirrel 这类每次更新换文件夹的还是同一个来源
        Assert.AreEqual(PublicLinkRules.PublisherKey("Discord Inc.", @"C:\Users\me\AppData\Local\Discord\app-1.0.9012\Discord.exe"),
            PublicLinkRules.PublisherKey("Discord Inc.", @"C:\Users\me\AppData\Local\Discord\app-1.0.9013\Discord.exe"));
        Assert.AreEqual("pub:discord inc.:discord.exe", PublicLinkRules.PublisherKey("Discord Inc.", @"C:\x\Discord.exe"));
        Assert.AreNotEqual(PublicLinkRules.PublisherKey("Microsoft Corporation", @"C:\a\Teams.exe"),
            PublicLinkRules.PublisherKey("Microsoft Corporation", @"C:\a\Code.exe"), "同一个发行商的不同程序分开认");
        Assert.IsFalse(PublicLinkRules.PublisherKey("Evil\nCo", @"C:\x\a.exe").Contains('\n'), "管道一行一项，名字里不能有换行");

        // 全屏程序、全屏 D3D、演示模式时不问不弹（复查 C §7.2 #81）
        CollectionAssert.AreEqual(new[] { 2, 3, 4 }, Enumerable.Range(0, 8).Where(PublicLinkRules.IsQuiet).ToArray());

        // 名单：问过记下、新发来的在前、最多 50 个；一分钟内没变不重写
        var list = PublicLinkRules.Record(null, "cli", null, null, allowed: true, 1000);
        list = PublicLinkRules.Record(list, "app:x", "X", @"C:\x.exe", allowed: false, 2000);
        CollectionAssert.AreEqual(new[] { "app:x", "cli" }, list.Select(source => source.Key).ToArray());
        list = PublicLinkRules.Record(list, "cli", null, null, allowed: false, 3000);
        Assert.AreEqual(2, list.Count);
        Assert.IsFalse(list.First(source => source.Key == "cli").Allowed);
        Assert.IsNull(PublicLinkRules.Touch(list, "cli", null, null, 30_000), "一分钟内名字位置都没变");
        Assert.AreEqual(70_000, PublicLinkRules.Touch(list, "cli", null, null, 70_000)![0].LastSeen);
        Assert.IsNull(PublicLinkRules.Touch(list, "app:y", "Y", null, 70_000), "名单里没有的不加");
        var many = Enumerable.Range(0, 60).Aggregate(new List<ExternalSource>(),
            (sources, index) => PublicLinkRules.Record(sources, "app:" + index, null, null, true, index));
        Assert.AreEqual(PublicLinkRules.MaxSources, many.Count);
        Assert.AreEqual("app:59", many[0].Key);
    }

    [TestMethod]
    public void LinkLaunchTakesExactlyTwoArguments()
    {
        // 复查 A1：登记的命令是「"exe" --link "%1"」，网址里没转义的引号会进命令行。
        // kittytools://notify?title=a" --uninstall-cleanup --remove-data " 拆出来是下面这样：认出是网址起的，但一个参数都不认
        var injected = new[] { "--link", "kittytools://notify?title=a", "--uninstall-cleanup", "--remove-data", "" };
        Assert.IsTrue(PublicLinkRules.IsLinkLaunch(injected));
        Assert.IsNull(PublicLinkRules.LinkArgument(injected, "kittytools", NotifyLink.MaxLength));
        var quit = new[] { "--link", "kittytools://notify?title=a", "--quit" };
        Assert.IsTrue(PublicLinkRules.IsLinkLaunch(quit));
        Assert.IsNull(PublicLinkRules.LinkArgument(quit, "kittytools", NotifyLink.MaxLength));
        Assert.IsTrue(PublicLinkRules.IsLinkLaunch(new[] { "--explorer", "pin", "--LINK" }), "不管在第几个、不分大小写");

        Assert.AreEqual("kittytools://notify?title=a",
            PublicLinkRules.LinkArgument(new[] { "--link", "kittytools://notify?title=a" }, "kittytools", NotifyLink.MaxLength));
        Assert.IsNull(PublicLinkRules.LinkArgument(new[] { "kittytools://notify?title=a", "--link" }, "kittytools", NotifyLink.MaxLength));
        Assert.IsNull(PublicLinkRules.LinkArgument(new[] { "--link", "https://example.com" }, "kittytools", NotifyLink.MaxLength));
        Assert.IsNull(PublicLinkRules.LinkArgument(new[] { "--link", "kittytools://notify?title=a\nb" }, "kittytools", NotifyLink.MaxLength));
        Assert.IsNull(PublicLinkRules.LinkArgument(new[] { "--link", "kittytools:" + new string('a', NotifyLink.MaxLength) }, "kittytools",
            NotifyLink.MaxLength));
        Assert.IsFalse(PublicLinkRules.IsLinkLaunch(new[] { "--explorer", "pin", @"C:\a\--link" }));
    }

    /// <summary>
    /// 设置页「更多例子」（mac settingsExamplesWork，Windows 是另外四段）：每一段里的网址都拆得开（$m 换成编好的样子），一共 5 个；
    /// Claude Code 那段是能并进设置的 JSON，里面的正则从钩子收到的那一行里取得出 message——按系统代码页读坏了的那一行也取得出。
    /// </summary>
    [TestMethod]
    public void SettingsExamplesWork()
    {
        const string prefix = "kittytools://notify?";
        var examples = NotifyExamples.All("kittytools", @"C:\Program Files\Kitty Tools\kitty-ask.exe");
        CollectionAssert.AreEqual(new[] { "powershell", "cmd", "activity", "ask", "claude-ask", "claude", "codex", "url" }, examples.Select(example => example.Id).ToArray());
        var count = 0;
        foreach (var example in examples)
        {
            var rest = example.Code.Replace("$m", "%E9%9C%80%20ok", StringComparison.Ordinal);
            for (var start = rest.IndexOf(prefix, StringComparison.Ordinal); start >= 0; start = rest.IndexOf(prefix, StringComparison.Ordinal))
            {
                rest = rest[start..];
                var end = rest.IndexOfAny(new[] { '"', '\'', '\\', ' ' });
                if (end < 0)
                {
                    // 最后一段就是光一个网址
                    end = rest.Length;
                }

                Assert.IsNotNull(Link(rest[..end]), example.Id);
                count++;
                rest = rest[end..];
            }
        }

        Assert.AreEqual(6, count);
        using var json = JsonDocument.Parse(examples.First(example => example.Id == "claude").Code);
        var command = json.RootElement.GetProperty("hooks").GetProperty("Notification")[0].GetProperty("hooks")[0].GetProperty("command").GetString()!;
        var from = command.IndexOf("-match '", StringComparison.Ordinal) + "-match '".Length;
        var pattern = command[from..command.IndexOf("')", from, StringComparison.Ordinal)];
        foreach (var cwd in new[] { @"C:\\code", "C:\\\\Users\\\\鐜嬪皬鏄嶾\\x" })
        {
            var line = $"{{\"cwd\":\"{cwd}\",\"message\":\"Claude needs your permission to use Bash\",\"title\":\"t\"}}";
            Assert.AreEqual("Claude needs your permission to use Bash", Regex.Match(line, pattern).Groups[1].Value);
        }

        // 批准命令：合法的 JSON，跑的是带引号的小工具路径（bash 认正斜杠），只认要跑命令的那两样
        using var hooks = JsonDocument.Parse(examples.First(example => example.Id == "claude-ask").Code);
        var request = hooks.RootElement.GetProperty("hooks").GetProperty("PermissionRequest")[0];
        Assert.AreEqual("Bash|PowerShell", request.GetProperty("matcher").GetString());
        Assert.AreEqual("\"C:/Program Files/Kitty Tools/kitty-ask.exe\" hook", request.GetProperty("hooks")[0].GetProperty("command").GetString());

        // Codex 把一段 JSON 接在最后：前面的 # 让它变成注释
        StringAssert.EndsWith(examples.First(example => example.Id == "codex").Code, " #\"]");
    }
}
