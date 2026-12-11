// 插件「资源管理器右键」（PLAN-v33）的纯函数：tar 版本行、格式和扩展名、包名和重名、压缩时跳过、tar 的参数、出错的说法、
// 右键交过来的请求、注册表里的菜单。期望值能照搬的照 mac ArchivesTests / FinderLinkTests / FileMovesTests。
// 写注册表、单实例收请求、真的压缩解压不测（HANDTEST 2510 起）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ExplorerMenuTests
{
    private const string Win10 = "bsdtar 3.3.2 - libarchive 3.3.2 zlib/1.2.5.f-ipp";
    private const string Win11 = "bsdtar 3.6.2 - libarchive 3.6.2 zlib/1.2.5.f-ipp liblzma/5.2.5 bz2lib/1.0.8 libzstd/1.5.4";

    [TestMethod]
    public void ReadsTheTarVersionLine()
    {
        Assert.AreEqual(new TarCaps(3, 3, false, false, false), TarCaps.Parse(Win10));
        Assert.AreEqual(new TarCaps(3, 6, true, true, true), TarCaps.Parse(Win11));
        Assert.AreEqual(new TarCaps(3, 8, true, true, true),
            TarCaps.Parse("bsdtar 3.8.4 - libarchive 3.8.4 zlib/1.2.13.1-motley liblzma/5.8.1 bz2lib/1.0.8 libzstd/1.5.7 cng/2.0 libb2/bundled\r\n"));
        Assert.IsNull(TarCaps.Parse(null));
        Assert.IsNull(TarCaps.Parse("tar (GNU tar) 1.35"));
        Assert.IsTrue(TarCaps.Parse(Win11)!.AtLeast(3, 4));
        Assert.IsFalse(TarCaps.Baseline.AtLeast(3, 4));
    }

    [TestMethod]
    public void FormatsFollowWhatTheTarCanDo()
    {
        var win10 = TarCaps.Parse(Win10)!;
        var win11 = TarCaps.Parse(Win11)!;
        CollectionAssert.AreEqual(new[] { ArchiveFormat.Zip, ArchiveFormat.TarGz, ArchiveFormat.Tar, ArchiveFormat.Iso }, TarArchives.Writable(win10).ToArray());
        CollectionAssert.AreEqual(
            new[] { ArchiveFormat.Zip, ArchiveFormat.SevenZip, ArchiveFormat.TarGz, ArchiveFormat.TarBz2, ArchiveFormat.TarXz, ArchiveFormat.Tar, ArchiveFormat.Iso },
            TarArchives.Writable(win11).ToArray());
        // 解压：Windows 10 的不认 7z（LZMA）、xz、bz2、zst
        var old = TarArchives.ExtractExtensions(win10);
        CollectionAssert.Contains(old.ToList(), ".zip");
        CollectionAssert.Contains(old.ToList(), ".gz");
        CollectionAssert.DoesNotContain(old.ToList(), ".7z");
        CollectionAssert.DoesNotContain(old.ToList(), ".xz");
        CollectionAssert.IsSubsetOf(new[] { ".7z", ".xz", ".bz2", ".zst", ".rar", ".cab" }, TarArchives.ExtractExtensions(win11).ToList());
        CollectionAssert.AllItemsAreUnique(TarArchives.ExtractExtensions(win11).ToList());
        // 级别：同 mac Format.levels
        Assert.AreEqual(0, TarArchives.Levels(ArchiveFormat.Tar).Count);
        Assert.AreEqual(0, TarArchives.Levels(ArchiveFormat.Iso).Count);
        CollectionAssert.AreEqual(new[] { ArchiveLevel.Fast, ArchiveLevel.Normal }, TarArchives.Levels(ArchiveFormat.TarBz2).ToArray());
        Assert.AreEqual(3, TarArchives.Levels(ArchiveFormat.SevenZip).Count);
        // 设置里存的写法同 mac rawValue
        foreach (var format in Enum.GetValues<ArchiveFormat>())
        {
            Assert.AreEqual(format, TarArchives.FromKey(TarArchives.Key(format)));
        }

        Assert.AreEqual("tar.gz", TarArchives.Key(ArchiveFormat.TarGz));
        Assert.IsNull(TarArchives.FromKey("dmg"), "DMG 是 Mac 的");
        Assert.AreEqual(ArchiveLevel.Normal, TarArchives.LevelFromKey(null));
        Assert.AreEqual(ArchiveLevel.Small, TarArchives.LevelFromKey(TarArchives.LevelKey(ArchiveLevel.Small)));
    }

    [TestMethod]
    public void SuffixesAndStems()
    {
        var suffixes = TarArchives.ReadableSuffixes(TarCaps.Parse(Win11)!);
        Assert.AreEqual(".tar.gz", TarArchives.Suffix("资料.TAR.GZ", suffixes), "最长的那个、不分大小写");
        Assert.AreEqual("资料", TarArchives.Stem("资料.tar.gz", suffixes));
        Assert.AreEqual("a.b", TarArchives.Stem("a.b.zip", suffixes));
        Assert.IsNull(TarArchives.Suffix(".zip", suffixes), "光有扩展名不算");
        Assert.IsNull(TarArchives.Suffix("readme.txt", suffixes));
        Assert.AreEqual("readme.txt", TarArchives.Stem("readme.txt", suffixes));
    }

    [TestMethod]
    public void ArchiveNamesAndFreeNames()
    {
        Assert.AreEqual("照片.zip", TarArchives.ArchiveName(new[] { "照片" }, ArchiveFormat.Zip));
        Assert.AreEqual("报告.docx.tar.gz", TarArchives.ArchiveName(new[] { "报告.docx" }, ArchiveFormat.TarGz));
        Assert.AreEqual("归档.7z", TarArchives.ArchiveName(new[] { "a", "b" }, ArchiveFormat.SevenZip));
        var longName = TarArchives.ArchiveName(new[] { new string('x', 300) }, ArchiveFormat.TarBz2);
        Assert.IsTrue((longName[..^".tar.bz2".Length] + " (99).tar.bz2").Length <= 255);

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a.txt", "A (2).txt", "资料.tar.gz", "新建" };
        Assert.AreEqual("b.txt", ExplorerMenuRules.FreeName("b.txt", taken.Contains));
        Assert.AreEqual("a (3).txt", ExplorerMenuRules.FreeName("a.txt", taken.Contains), "Windows 的「 (2)」，不分大小写");
        Assert.AreEqual("资料 (2).tar.gz", ExplorerMenuRules.FreeName("资料.tar.gz", taken.Contains, ".tar.gz"), "加在整个扩展名前面");
        Assert.AreEqual("资料.tar (2).gz", ExplorerMenuRules.FreeName("资料.tar.gz", taken.Contains), "不给两段的扩展名时只认最后一段");
        Assert.AreEqual("新建 (2)", ExplorerMenuRules.FreeName("新建", taken.Contains, folder: true));
        Assert.AreEqual("v1.2 (2)", ExplorerMenuRules.FreeName("v1.2", new HashSet<string> { "v1.2" }.Contains, folder: true), "文件夹名里的点不是扩展名");

        Assert.AreEqual("A.txt", TarArchives.Clash(new[] { "a.txt", "b", "A.txt" }), "不同文件夹里的同名东西包里只放得下一个");
        Assert.IsNull(TarArchives.Clash(new[] { "a", "b" }));
    }

    [TestMethod]
    public void SkipListLikeTheMac()
    {
        CollectionAssert.AreEqual(new[] { "node_modules", ".git", "a/b", "*.log" }, TarArchives.SkipEntries(" node_modules, .git，a/b,,.git, *.log ").ToArray());
        CollectionAssert.AreEqual(new[] { "node_modules", ".git", "*.log" }, TarArchives.SkipNames("node_modules,.git,a/b,c\\d,*.log").ToArray());
        Assert.AreEqual("只认名字、不认路径", TarArchives.SkipProblem("src\\bin"));
        Assert.AreEqual("超过 100 个字", TarArchives.SkipProblem(new string('a', 101)));
        Assert.IsNull(TarArchives.SkipProblem("Thumbs.db"));
        Assert.AreEqual(50, TarArchives.SkipNames(string.Join(",", Enumerable.Range(0, 80).Select(index => "n" + index))).Count);
        Assert.AreEqual("a,b", TarArchives.JoinSkip(new[] { "a", "b" }));

        Assert.IsTrue(TarArchives.SkipMatches("debug.log", "*.log"));
        Assert.IsTrue(TarArchives.SkipMatches("NODE_MODULES", "node_modules"), "不分大小写");
        Assert.IsTrue(TarArchives.SkipMatches("~$报告.docx", "~$*"));
        Assert.IsTrue(TarArchives.SkipMatches("a.txt", "?.txt"));
        Assert.IsFalse(TarArchives.SkipMatches("ab.txt", "?.txt"));
        Assert.IsFalse(TarArchives.SkipMatches("Screenshots", "Screenshot*.png"), "只看这一层的名字");
        Assert.IsTrue(TarArchives.SkipMatches("Screenshot 1.png", "Screenshot*.png"));
        Assert.IsFalse(TarArchives.SkipMatches("[a].txt", "a.txt"), "[ ] 不是通配");
        Assert.IsTrue(TarArchives.SkipMatches("x", "*"));
        Assert.IsTrue(TarArchives.SkipMatches("aXbXc", "a*b*c"));
        Assert.IsFalse(TarArchives.SkipMatches("aXbX", "a*b*c"));

        // -X 的一行：确切的路径，通配和锚点都转义（同 mac escapedForTar）
        Assert.AreEqual("资料/node_modules", TarArchives.Escaped("资料\\node_modules"));
        Assert.AreEqual("a/\\[b\\]\\*\\?\\^x\\$", TarArchives.Escaped("a/[b]*?^x$"));
    }

    /// <summary>「压缩时跳过」子页的「+」小框和页上那一行的小字（PLAN-v44 复查，mac CompressSkipPage.additions / summary）。</summary>
    [TestMethod]
    public void SkipAdditionsAndSummaryLikeTheMac()
    {
        CollectionAssert.AreEqual(new[] { "node_modules", "dist" }, TarArchives.SkipAdditions(" node_modules/ ，dist\\,node_modules", ".git").Names);
        Assert.IsNull(TarArchives.SkipAdditions("build", "").Problem);
        Assert.AreEqual("只写「*」会把文件夹里的东西全跳过", TarArchives.SkipAdditions("**", "").Problem);
        Assert.AreEqual("「a/b」只认名字、不认路径", TarArchives.SkipAdditions("ok, a/b", "").Problem);
        Assert.AreEqual(0, TarArchives.SkipAdditions("ok, a/b", "").Names.Count, "有一个写错就都不加");
        Assert.AreEqual("已经在里面了", TarArchives.SkipAdditions(".git", "node_modules,.git").Problem);
        Assert.AreEqual("这几个都已经在里面了", TarArchives.SkipAdditions(".git, node_modules", "node_modules,.git").Problem);
        Assert.AreEqual("最多 50 个，先移除几个不用的",
            TarArchives.SkipAdditions("more", string.Join(",", Enumerable.Range(0, 50).Select(index => "n" + index))).Problem);
        Assert.AreEqual(0, TarArchives.SkipAdditions(" , ", "").Names.Count);

        Assert.AreEqual("只跳过 Mac 自己的隐藏文件", TarArchives.SkipSummary(""));
        Assert.AreEqual("node_modules、.git", TarArchives.SkipSummary("node_modules,.git"));
        Assert.AreEqual("a、b、c、d 等 5 个", TarArchives.SkipSummary("a,b,c,d,e"));
        Assert.AreEqual("a；1 条写错了、不算", TarArchives.SkipSummary("a,x/y"));
    }

    [TestMethod]
    public void TarArguments()
    {
        CollectionAssert.AreEqual(
            new[]
            {
                "-c", "-f", ".kitty-1.zip", "--format", "zip", "--options", "zip:hdrcharset=UTF-8",
                "--exclude", "__MACOSX", "--exclude", "._*", "--exclude", ".DS_Store", "-T", ".kitty-1.list",
            },
            TarArchives.CompressArguments(ArchiveFormat.Zip, ".kitty-1.zip", ".kitty-1.list"));
        var sevenZip = TarArchives.CompressArguments(ArchiveFormat.SevenZip, "o", "l", "x", ArchiveLevel.Small);
        CollectionAssert.IsSubsetOf(new[] { "--format", "7zip", "7zip:compression=lzma2,7zip:compression-level=9", "-X", "x" }, sevenZip);
        var gz = TarArchives.CompressArguments(ArchiveFormat.TarGz, "o", "l", null, ArchiveLevel.Fast);
        CollectionAssert.IsSubsetOf(new[] { "-z", "gzip:compression-level=1" }, gz);
        CollectionAssert.DoesNotContain(gz, "-X");
        var tar = TarArchives.CompressArguments(ArchiveFormat.Tar, "o", "l", null, ArchiveLevel.Small);
        CollectionAssert.DoesNotContain(tar, "--options", "不压缩的没有级别");
        var bz2 = TarArchives.CompressArguments(ArchiveFormat.TarBz2, "o", "l", null, ArchiveLevel.Small);
        CollectionAssert.DoesNotContain(bz2, "--options", "bzip2 没有「更小」：按标准");
        var iso = TarArchives.CompressArguments(ArchiveFormat.Iso, "o", "l", volume: "资料");
        CollectionAssert.Contains(iso, "iso9660:volume-id=资料,iso9660:iso-level=3");

        var groups = new (string, IReadOnlyList<string>)[] { (@"C:\a", new[] { "x", "-y" }), (@"D:\b", new[] { "z" }) };
        CollectionAssert.AreEqual(new[] { "-C", @"C:\a", "x", "-y", "-C", @"D:\b", "z" }, TarArchives.ListLines(groups));
        CollectionAssert.AreEqual(new[] { "x", "-y", "-C", @"D:\b", "z" }, TarArchives.ListLines(groups, @"c:\A\"), "第一组就在当前目录：不写 -C");
        CollectionAssert.AreEqual(new[] { "-C", @"C:\a", "x", "-y", "-C", @"D:\b", "z" }, TarArchives.ListLines(groups, @"D:\b"), "只有第一组能省");

        CollectionAssert.AreEqual(
            new[] { "-x", "-f", @"..\a.zip", "--passphrase", TarArchives.NoPassword, "--exclude", "__MACOSX", "--exclude", "._*", "--exclude", ".DS_Store" },
            TarArchives.ExtractArguments(@"..\a.zip", null));
        CollectionAssert.Contains(TarArchives.ExtractArguments("a.zip", "pw"), "pw");
        CollectionAssert.AreEqual(new[] { "-x", "-O", "-f", "t.zip", "--passphrase", TarArchives.NoPassword }, TarArchives.VerifyArguments("t.zip"));

        Assert.AreEqual("资料", TarArchives.VolumeName("资料.iso", ArchiveFormat.Iso));
        Assert.AreEqual("ab", TarArchives.VolumeName("a,b.iso", ArchiveFormat.Iso));
        Assert.AreEqual("ISO", TarArchives.VolumeName(",.iso", ArchiveFormat.Iso));
        Assert.IsTrue(System.Text.Encoding.UTF8.GetByteCount(TarArchives.VolumeName(new string('中', 20) + ".iso", ArchiveFormat.Iso)) <= 32);
    }

    [TestMethod]
    public void FailuresSaySomethingUseful()
    {
        var win10 = TarCaps.Parse(Win10)!;
        var win11 = TarCaps.Parse(Win11)!;
        Assert.IsTrue(TarArchives.AsksPassword("tar.exe: Incorrect passphrase"));
        Assert.IsTrue(TarArchives.AsksPassword("x a.txt: Passphrase required for this entry"));
        Assert.IsFalse(TarArchives.AsksPassword("Decryption is unsupported due to lack of crypto library"));
        StringAssert.Contains(TarArchives.Failure("Decryption is unsupported due to lack of crypto library", true, win10), "解不开这种加密");
        StringAssert.Contains(TarArchives.Failure("tar.exe: Error opening archive: LZMA codec is unsupported", true, win10, ".7z"), "不认这种压缩方式");
        StringAssert.Contains(TarArchives.Failure("Unrecognized archive format", true, win10, ".rar"), "RAR5");
        StringAssert.Contains(TarArchives.Failure("Unrecognized archive format", true, win11, ".rar"), "不是压缩包");
        StringAssert.Contains(TarArchives.Failure("Truncated input file", true, win11, ".zip"), "不完整");
        StringAssert.Contains(TarArchives.Failure("write failed: No space left on device", false, win11), "空间");
        StringAssert.Contains(TarArchives.Failure("a.txt: Can't open `a.txt'", false, win11), "读不到");
        StringAssert.Contains(TarArchives.Failure("Access is denied", true, win11, ".zip"), "没有权限");
        Assert.AreEqual("压缩包可能坏了", TarArchives.Failure("something odd", true, win11, ".zip"));
        Assert.AreEqual("系统的 tar 没能打包", TarArchives.Failure("something odd", false, win11));
    }

    [TestMethod]
    public void RequestsFromTheMenu()
    {
        var request = ExplorerRequest.Parse(new[] { "--explorer", "zip", @"C:\Users\me\照片" });
        Assert.AreEqual("zip", request?.Action);
        CollectionAssert.AreEqual(new[] { @"C:\Users\me\照片" }, request!.Paths.ToArray());
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "format-disk", @"C:\a" }), "不认得的动作");
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "zip", @"a\b" }), "相对路径");
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "zip" }));
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--updated" }));
        // 盘根的空白处："%V" = C:\，套引号后进来的是 C:"
        Assert.AreEqual(@"C:\", ExplorerRequest.Parse(new[] { "--explorer", "new-text", "C:\"" })?.Paths[0]);
        Assert.AreEqual(@"\\nas\share\a", ExplorerRequest.CleanPath(@"\\nas\share\a"));
        Assert.IsNull(ExplorerRequest.CleanPath(@"\\?\C:\a"));
        Assert.IsNull(ExplorerRequest.CleanPath("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"), "「此电脑」这类没有路径");

        var many = new ExplorerRequest("copy-path", new[] { @"C:\a", @"D:\b c" });
        var lines = many.Encode().Split('\n');
        Assert.AreEqual(ExplorerRequest.PipeCommand, lines[0]);
        var back = ExplorerRequest.Decode(lines.Skip(1).ToList());
        Assert.AreEqual("copy-path", back?.Action);
        CollectionAssert.AreEqual(many.Paths.ToArray(), back!.Paths.ToArray());
        Assert.IsNull(ExplorerRequest.Decode(new[] { "copy-path", "relative" }));
    }

    [TestMethod]
    public void RegistryLayout()
    {
        const string Exe = @"C:\Program Files\Kitty Tools\KittyTools.exe";
        var all = Enum.GetValues<ExplorerItem>().ToHashSet();
        var keys = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, all, sevenZip: true, new[] { ".zip", ".gz" });
        var byPath = keys.ToDictionary(key => key.Path, key => key.Values);
        // 三处各一个级联
        foreach (var root in new[] { @"*\shell\KittyTools", @"Directory\shell\KittyTools", @"Directory\Background\shell\KittyTools" })
        {
            Assert.AreEqual("Kitty Tools", byPath[root]["MUIVerb"]);
            Assert.AreEqual(string.Empty, byPath[root]["SubCommands"]);
            Assert.AreEqual("Player", byPath[root]["MultiSelectModel"]);
        }

        Assert.AreEqual($"\"{Exe}\" --explorer copy-path \"%1\"", byPath[@"*\shell\KittyTools\shell\02copyPath\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer new-text \"%V\"", byPath[@"Directory\Background\shell\KittyTools\shell\01newText\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer 7z \"%1\"", byPath[@"*\shell\KittyTools\shell\07compress\shell\03sevenzip\command"][string.Empty]);
        StringAssert.Contains(byPath[@"*\shell\KittyTools\shell\04copyText"]["AppliesTo"], "System.FileExtension:=\".png\" OR ");
        Assert.AreEqual("System.FileExtension:=\".zip\" OR System.FileExtension:=\".gz\"", byPath[@"*\shell\KittyTools\shell\08extractHere"]["AppliesTo"]);
        // 文件夹上没有识字、解压；空白处只有新建和拷贝路径
        Assert.IsFalse(byPath.Keys.Any(path => path.StartsWith(@"Directory\shell\KittyTools\shell\04", StringComparison.Ordinal)));
        Assert.IsFalse(byPath.Keys.Any(path => path.StartsWith(@"Directory\shell\KittyTools\shell\08", StringComparison.Ordinal)));
        Assert.AreEqual(2, keys.Count(key => key.Path.StartsWith(@"Directory\Background\shell\KittyTools\shell\", StringComparison.Ordinal) && !key.Path.EndsWith("command", StringComparison.Ordinal)));
        // 每个命令都在一个有 MUIVerb 的项下面
        foreach (var key in keys.Where(key => key.Path.EndsWith(@"\command", StringComparison.Ordinal)))
        {
            Assert.IsTrue(byPath[key.Path[..^@"\command".Length]].ContainsKey("MUIVerb"), key.Path);
        }

        // 没有 7z、没有能解的扩展名：那两项不出
        var plain = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, all, sevenZip: false, Array.Empty<string>()).Select(key => key.Path).ToList();
        Assert.IsFalse(plain.Any(path => path.Contains("sevenzip", StringComparison.Ordinal)));
        Assert.IsFalse(plain.Any(path => path.Contains("extract", StringComparison.Ordinal)));
        // 只开着新建：只有空白处那一个级联
        var newOnly = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, new HashSet<ExplorerItem> { ExplorerItem.NewFile }, true, new[] { ".zip" });
        CollectionAssert.AreEqual(
            new[] { @"Directory\Background\shell\KittyTools", @"Directory\Background\shell\KittyTools\shell\01newText", @"Directory\Background\shell\KittyTools\shell\01newText\command" },
            newOnly.Select(key => key.Path).ToArray());
        Assert.AreEqual(0, ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, new HashSet<ExplorerItem>(), true, new[] { ".zip" }).Count);
    }

    [TestMethod]
    public void CopyingAndMoving()
    {
        Assert.AreEqual("C:\\a b\r\nD:\\c", ExplorerMenuRules.PathText(new[] { @"C:\a b", @"D:\c" }), "不加引号、一行一个");
        Assert.AreEqual("报告.docx\r\nC:\\", ExplorerMenuRules.NameText(new[] { @"C:\x\报告.docx", @"C:\" }), "盘根拷它的写法");
        Assert.AreEqual("资料", ExplorerMenuRules.NameText(new[] { @"C:\x\资料\" }));
        Assert.AreEqual(@"C:\a", ExplorerMenuRules.CopiedDetail(new[] { @"C:\a" }, "路径"));
        Assert.AreEqual("3 个路径", ExplorerMenuRules.CopiedDetail(new[] { "a", "b", "c" }, "路径"));

        Assert.IsFalse(ExplorerMenuRules.Movable(@"C:\a", @"C:\a", move: false), "它自己");
        Assert.IsFalse(ExplorerMenuRules.Movable(@"C:\a", @"c:\A\b\", move: false), "它下面，不分大小写");
        Assert.IsTrue(ExplorerMenuRules.Movable(@"C:\a", @"C:\ab", move: true), "名字开头一样不算下面");
        Assert.IsFalse(ExplorerMenuRules.Movable(@"C:\x\a.txt", @"C:\x", move: true), "移动时本来就在那里");
        Assert.IsTrue(ExplorerMenuRules.Movable(@"C:\x\a.txt", @"C:\x", move: false), "复制照样复制一份");

        Assert.AreEqual(("已移动", "「a.txt」"), ExplorerMenuRules.TransferReport(true, new[] { @"D:\a.txt" }, 0, 0));
        Assert.AreEqual(("已复制", "2 项 · 1 项没能复制"), ExplorerMenuRules.TransferReport(false, new[] { "a", "b" }, 0, 1));
        Assert.AreEqual("没有移动", ExplorerMenuRules.TransferReport(true, Array.Empty<string>(), 2, 0).Title);
    }
}
