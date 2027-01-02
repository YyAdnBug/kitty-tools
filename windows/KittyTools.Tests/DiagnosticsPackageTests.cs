// 诊断包（PLAN-v58，Core DiagnosticsPackage）：名字、两份文字、读系统事件、真的在临时文件夹里打一个包。名字和闪退摘要的期望值照搬 mac
// KittyToolsTests/LogTests.swift（diagnosticsTexts）；系统事件、包的内容是 Windows 自己的（mac 用系统的 ditto 打包，没有单测）。
using System.Globalization;
using System.IO.Compression;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class DiagnosticsPackageTests
{
    private const string Exe = "KittyTools.exe";

    /// <summary>wevtutil … /f:xml /e:Events 的输出：第一条是 Windows 11 的（字段带名字），第二条是 Windows 10 的（不带），第三条是别的程序。</summary>
    private const string Events = """
        <Events>
        <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Application Error'/><EventID>1000</EventID><TimeCreated SystemTime='2026-12-20T06:30:11.123456700Z'/><Channel>Application</Channel></System><EventData><Data Name='AppName'>KittyTools.exe</Data><Data Name='AppVersion'>0.7.0.0</Data><Data Name='AppTimeStamp'>6750c1c2</Data><Data Name='ModuleName'>Microsoft.UI.Xaml.dll</Data><Data Name='ModuleVersion'>3.1.7.0</Data><Data Name='ModuleTimeStamp'>67000000</Data><Data Name='ExceptionCode'>c0000005</Data><Data Name='FaultingOffset'>0000000000123456</Data><Data Name='ProcessId'>0x1a2c</Data><Data Name='ProcessCreationTime'>0x1dc0</Data><Data Name='AppPath'>C:\Users\someone\KittyTools.exe</Data><Data Name='ModulePath'>C:\Users\someone\Microsoft.UI.Xaml.dll</Data><Data Name='PackageFullName'></Data></EventData></Event>
        <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Application Error'/><EventID Qualifiers='0'>1000</EventID><TimeCreated SystemTime='2026-12-19T01:02:03.0000000Z'/></System><EventData><Data>kittytools.EXE</Data><Data>0.6.0.0</Data><Data>1</Data><Data>ntdll.dll</Data><Data>10.0.19041.1</Data><Data>2</Data><Data>c0000374</Data><Data>00000000000ff0a9</Data><Data>3</Data><Data>4</Data><Data>C:\a.exe</Data><Data>C:\b.dll</Data></EventData></Event>
        <Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><TimeCreated SystemTime='2026-12-18T01:02:03.0000000Z'/></System><EventData><Data>other.exe</Data><Data>1</Data><Data>1</Data><Data>KittyTools.exe</Data><Data>1</Data><Data>2</Data><Data>3</Data><Data>4</Data></EventData></Event>
        </Events>
        """;

    private string _folder = string.Empty;

    [TestInitialize]
    public void MakeFolder() => _folder = Directory.CreateTempSubdirectory("kitty-diagnostics-").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void NameIsUpToTheMinute()
        => Assert.AreEqual("Kitty Tools 诊断 2026-12-14 0905", DiagnosticsPackage.BaseName(new DateTime(2026, 12, 14, 9, 5, 59)));

    [TestMethod]
    public void CrashSummariesReadLikeMac()
    {
        StringAssert.Contains(DiagnosticsPackage.Crashes(Array.Empty<FeedbackLink.Crash>(), Array.Empty<string>()), "No crashes");
        var crash = new FeedbackLink.Crash("EXC_BAD_ACCESS", "0.10.5", new[] { "KittyTools  foo" });
        Assert.AreEqual(
            "EXC_BAD_ACCESS · 0.10.5\nKittyTools  foo\n\nEXC_BAD_ACCESS · 0.10.5\nKittyTools  foo\n",
            DiagnosticsPackage.Crashes(new[] { crash, crash }, Array.Empty<string>()));
        Assert.AreEqual(
            "EXC_BAD_ACCESS · 0.10.5\nKittyTools  foo\n\nRecorded by Windows (Application Error):\n一\n二\n",
            DiagnosticsPackage.Crashes(new[] { crash }, new[] { "一", "二" }));
        Assert.AreEqual(
            "Recorded by Windows (Application Error):\n一\n",
            DiagnosticsPackage.Crashes(Array.Empty<FeedbackLink.Crash>(), new[] { "一" }));
    }

    [TestMethod]
    public void SystemCrashesKeepModuleCodeAndOffsetButNoPaths()
    {
        static string Local(string utc)
            => DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        var expected = new[]
        {
            $"{Local("2026-12-20T06:30:11Z")} · 0.7.0.0 · Microsoft.UI.Xaml.dll 3.1.7.0 · c0000005 at 0000000000123456",
            $"{Local("2026-12-19T01:02:03Z")} · 0.6.0.0 · ntdll.dll 10.0.19041.1 · c0000374 at 00000000000ff0a9",
        };
        CollectionAssert.AreEqual(expected, DiagnosticsPackage.SystemCrashes(Events, Exe).ToArray());
        // 写到一半（超时停掉的）：前面读出来的照用；空的、不是 XML 的给空的
        CollectionAssert.AreEqual(
            expected[..1], DiagnosticsPackage.SystemCrashes(Events[..Events.IndexOf("ntdll", StringComparison.Ordinal)], Exe).ToArray());
        Assert.AreEqual(0, DiagnosticsPackage.SystemCrashes(string.Empty, Exe).Count);
        Assert.AreEqual(0, DiagnosticsPackage.SystemCrashes("Access is denied.", Exe).Count);
    }

    [TestMethod]
    public void EnvironmentListsScreensStateAndChangedSettings()
        => Assert.AreEqual(
            "版本：Kitty Tools 0.7.0\n插件：-\n\nScreens:\n#0 main 2560x1440 150%\n#1 1920x1080 100%\n\nState:\nadmin=no\n\n" +
            "Changed settings (1):\nThemeMode = dark\n",
            DiagnosticsPackage.Environment(
                "版本：Kitty Tools 0.7.0\n插件：-", new[] { "#0 main 2560x1440 150%", "#1 1920x1080 100%" }, new[] { "admin=no" },
                new[] { "ThemeMode = dark" }));

    [TestMethod]
    public void ExplorerMenuSaysHowManyAndNeverWhere()
    {
        const string here = @"C:\Users\someone\Kitty Tools\KittyTools.exe";
        static string Line(string exe) => ExplorerMenuRules.Command(exe, "copyPath", "%1");
        var lines = DiagnosticsPackage.ExplorerMenu(new[]
        {
            new MenuEntry(ExplorerMenuRules.Context.Files, true, new[] { Line(here), Line(@"D:\旧的\KittyTools.exe") }),
            new MenuEntry(ExplorerMenuRules.Context.Files, true, new[] { Line(@"E:\便携版\KittyTools.exe") }),
            new MenuEntry(ExplorerMenuRules.Context.Folders, false, new[] { Line(here) }),
        }, here, path => !path.StartsWith("D:", StringComparison.Ordinal));
        CollectionAssert.AreEqual(new[]
        {
            "files: 2 entries, 3 commands", "folders: 0 entries, 0 commands", "background: 0 entries, 0 commands",
            "commands point to: this app 1, missing 1, another copy 1", "entries under other Kitty Tools names: 1",
        }, lines.ToArray());
        Assert.IsFalse(lines.Any(line => line.Contains('\\') || line.Contains("someone", StringComparison.Ordinal)), "包是要贴到公开的问题里的");

        var text = DiagnosticsPackage.Environment("i", new[] { "s" }, new[] { "admin=no" }, new[] { "ThemeMode = dark" }, lines);
        StringAssert.Contains(text, "State:\nadmin=no\n\nExplorer menu:\nfiles: 2 entries");
        StringAssert.Contains(text, "names: 1\n\nChanged settings (1):\n");
    }

    [TestMethod]
    public void ZipHoldsLogsAndTwoTextsInOneFolder()
    {
        var logs = Directory.CreateDirectory(Path.Combine(_folder, "logs")).FullName;
        const string yesterday = "2026-12-13 23:59:59.000\tI\tapp\ttray.added";
        const string today = "2026-12-14 09:05:00.000\tI\tapp\ttray.added";
        // 升级那天新旧两种行在一个文件里：旧的里有带账户名的路径、异常原话（还会换行），不进包
        File.WriteAllText(
            Path.Combine(logs, "kitty-20261213.log"),
            $"2026-12-13 09:00:00.000 [WARN] links.refused app:c:\\users\\someone\\tool.exe\r\n   at Some.Where()\r\n{yesterday}\r\n");
        File.WriteAllText(Path.Combine(logs, "crash-20261213-101010.log"), "message: 用户的字");
        File.WriteAllText(Path.Combine(logs, "crash-seen"), "2026-12-13");
        // 今天那份正开着写（同 Log.cs 的共享方式）
        using var writing = new FileStream(
            Path.Combine(logs, "kitty-20261214.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        writing.Write(System.Text.Encoding.UTF8.GetBytes(today + "\r\n"));
        writing.Flush();

        const string name = "Kitty Tools 诊断 2026-12-14 0905";
        var zip = DiagnosticsPackage.Write(_folder, name, logs, "环境", "闪退");
        Assert.AreEqual(Path.Combine(_folder, name + ".zip"), zip);
        using (var archive = ZipFile.OpenRead(zip))
        {
            CollectionAssert.AreEquivalent(
                new[]
                {
                    name + "/logs/kitty-20261213.log", name + "/logs/kitty-20261214.log", name + "/environment.txt", name + "/crashes.txt",
                },
                archive.Entries.Select(entry => entry.FullName).ToArray());
            Assert.AreEqual(today + Environment.NewLine, Text(archive, name + "/logs/kitty-20261214.log"));
            Assert.AreEqual(yesterday + Environment.NewLine, Text(archive, name + "/logs/kitty-20261213.log"));
            Assert.AreEqual("环境", Text(archive, name + "/environment.txt"));
            Assert.AreEqual("闪退", Text(archive, name + "/crashes.txt"));
        }

        // 一分钟里导了两次：加个号，先前那份不动
        Assert.AreEqual(Path.Combine(_folder, name + " 2.zip"), DiagnosticsPackage.Write(_folder, name, logs, "环境", "闪退"));
        // 还没有日志文件夹：照样出包
        using var bare = ZipFile.OpenRead(DiagnosticsPackage.Write(_folder, "空", Path.Combine(_folder, "没有"), "环境", "闪退"));
        Assert.AreEqual(2, bare.Entries.Count);
    }

    private static string Text(ZipArchive archive, string entry)
    {
        using var reader = new StreamReader(archive.GetEntry(entry)!.Open());
        return reader.ReadToEnd();
    }
}
