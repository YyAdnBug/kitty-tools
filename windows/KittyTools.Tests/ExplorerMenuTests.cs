// 插件「资源管理器右键」（PLAN-v33）的纯函数：tar 版本行、格式和扩展名、包名和重名、压缩时跳过、tar 的参数、出错的说法、
// 右键交过来的请求、注册表里的菜单；块 7 复查（PLAN-v45 §7.1）加的：「Kitty Tools ▸」的 AppliesTo、压缩包上不出「压缩为」、
// 移动到 / 复制到的子项、钉图摆在哪、图标文件。期望值能照搬的照 mac ArchivesTests / FinderLinkTests / FileMovesTests。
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
        // 默认关的（识别二维码、终端里用的路径、不带扩展名的名称）不算在「默认」里（同 PreviewLikeTheMac）
        ExplorerPlacement Defaults(ExplorerItem item) => ExplorerMenuRules.Placement(ExplorerMenuRules.DefaultOn(item), ExplorerMenuRules.DefaultTop(item));
        static string? Icon(string key) => @"D:\icons\" + key + ".ico";
        var keys = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, Defaults, sevenZip: true, new[] { ".zip", ".gz" }, icon: Icon);
        var byPath = keys.ToDictionary(key => key.Path, key => key.Values);
        // 默认（同 mac defaultTop）：按类型才出的在第一层最前（a），新建、拷贝路径、移动到、压缩为在第一层（b），其余收进「Kitty Tools」（z）
        Assert.AreEqual($"\"{Exe}\" --explorer copy-path \"%1\"", byPath[@"*\shell\KittyTools_b02copyPath\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer new-text \"%V\"", byPath[@"Directory\Background\shell\KittyTools_b01newText\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer 7z \"%1\"", byPath[@"*\shell\KittyTools_b09compress\shell\03sevenzip\command"][string.Empty]);
        StringAssert.Contains(byPath[@"*\shell\KittyTools_a04copyText"]["AppliesTo"], "System.FileExtension:=\".png\" OR ");
        Assert.AreEqual("System.FileExtension:=\".zip\" OR System.FileExtension:=\".gz\"", byPath[@"*\shell\KittyTools_a10extractHere"]["AppliesTo"]);
        // 每一项带自己那一类颜色的图标（复查 §7.1 #9 #26）：第一层、「Kitty Tools ▸」、它里面、「自定菜单…」各是各的
        Assert.AreEqual(@"D:\icons\CopyPath.ico", byPath[@"*\shell\KittyTools_b02copyPath"]["Icon"], "第一层的带图标");
        Assert.AreEqual(@"D:\icons\Kitty.ico", byPath[@"*\shell\KittyTools_z"]["Icon"]);
        Assert.AreEqual(@"D:\icons\Customize.ico", byPath[@"*\shell\KittyTools_z\shell\99settings"]["Icon"]);
        Assert.AreEqual(@"D:\icons\Extract.ico", byPath[@"*\shell\KittyTools_a10extractHere"]["Icon"]);
        // 收进去的：拷贝名称、翻译图中文字、钉到屏幕、复制到；最后一项「自定菜单…」
        foreach (var root in new[] { @"*\shell\KittyTools_z", @"Directory\shell\KittyTools_z" })
        {
            Assert.AreEqual("Kitty Tools", byPath[root]["MUIVerb"]);
            Assert.AreEqual(string.Empty, byPath[root]["SubCommands"]);
            Assert.AreEqual("Player", byPath[root]["MultiSelectModel"]);
            Assert.AreEqual($"\"{Exe}\" --explorer settings \"%1\"", byPath[root + @"\shell\99settings\command"][string.Empty]);
        }

        Assert.IsTrue(byPath.ContainsKey(@"*\shell\KittyTools_z\shell\03copyName"));
        Assert.AreEqual("Single", byPath[@"*\shell\KittyTools_z\shell\05translateText"]["MultiSelectModel"], "只选一张图时才出");
        Assert.IsTrue(byPath.ContainsKey(@"*\shell\KittyTools_z\shell\06pin"));
        Assert.IsTrue(byPath.ContainsKey(@"Directory\shell\KittyTools_z\shell\08copyTo"));
        Assert.AreEqual(@"D:\icons\CopyName.ico", byPath[@"*\shell\KittyTools_z\shell\03copyName"]["Icon"], "子菜单里的也带");
        Assert.AreEqual(@"D:\icons\Pin.ico", byPath[@"*\shell\KittyTools_z\shell\06pin"]["Icon"]);
        Assert.IsFalse(byPath[@"*\shell\KittyTools_b09compress\shell\01zip"].ContainsKey("Icon"), "格式那一层不带");
        // 空白处两项都在第一层：没有「Kitty Tools」
        Assert.IsFalse(byPath.ContainsKey(@"Directory\Background\shell\KittyTools_z"));
        // 文件夹上没有识字、翻译、钉图、解压
        Assert.IsFalse(byPath.Keys.Any(path => path.StartsWith(@"Directory\shell\", StringComparison.Ordinal) &&
                                               (path.Contains("copyText", StringComparison.Ordinal) || path.Contains("pin", StringComparison.Ordinal) ||
                                                path.Contains("extract", StringComparison.Ordinal))));
        // 每个命令都在一个有 MUIVerb 的项下面
        foreach (var key in keys.Where(key => key.Path.EndsWith(@"\command", StringComparison.Ordinal)))
        {
            Assert.IsTrue(byPath[key.Path[..^@"\command".Length]].ContainsKey("MUIVerb"), key.Path);
        }

        // 按键名排：按类型才出的（a）在前、第一层其余（b）、「Kitty Tools」（z）最后（资源管理器按键名排）
        var fileVerbs = keys.Select(key => key.Path).Where(path => path.StartsWith(@"*\shell\", StringComparison.Ordinal) && path.Count(c => c == '\\') == 2)
            .Select(path => path[@"*\shell\".Length..]).ToList();
        CollectionAssert.AreEqual(fileVerbs.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList(), fileVerbs, "写的顺序就是键名的顺序");
        Assert.AreEqual("KittyTools_z", fileVerbs[^1]);
        Assert.IsTrue(fileVerbs.IndexOf("KittyTools_a04copyText") < fileVerbs.IndexOf("KittyTools_b02copyPath"));

        // 关掉图标（icon 给 null）：一个 Icon 都没有，「移动到 ▸」里的文件夹也不带
        Assert.IsFalse(ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, Defaults, true, new[] { ".zip" },
                new[] { new TransferTarget("桌面", @"C:\Users\me\Desktop", "Desktop") })
            .Any(key => key.Values.ContainsKey("Icon")));
        // 全收进去：第一层只有「Kitty Tools」
        var grouped = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, _ => ExplorerPlacement.Group, true, new[] { ".zip" });
        Assert.IsFalse(grouped.Any(key => key.Path.Contains("KittyTools_a", StringComparison.Ordinal) || key.Path.Contains("KittyTools_b", StringComparison.Ordinal)));
        Assert.IsTrue(grouped.Any(key => key.Path == @"Directory\Background\shell\KittyTools_z\shell\01newText"));
        // 没有 7z、没有能解的扩展名：那两项不出
        var plain = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, Defaults, sevenZip: false, Array.Empty<string>()).Select(key => key.Path).ToList();
        Assert.IsFalse(plain.Any(path => path.Contains("sevenzip", StringComparison.Ordinal)));
        Assert.IsFalse(plain.Any(path => path.Contains("extract", StringComparison.Ordinal)));
        // 只开着新建（第一层）：只有空白处那一项
        var newOnly = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe,
            item => item == ExplorerItem.NewFile ? ExplorerPlacement.Top : ExplorerPlacement.Off, true, new[] { ".zip" });
        CollectionAssert.AreEqual(
            new[] { @"Directory\Background\shell\KittyTools_b01newText", @"Directory\Background\shell\KittyTools_b01newText\command" },
            newOnly.Select(key => key.Path).ToArray());
        Assert.AreEqual(0, ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, _ => ExplorerPlacement.Off, true, new[] { ".zip" }).Count);

        // 删的时候认得出哪些是我们的：0.6.0 之前那个、新的几个；Dev 版和正式版互不认
        Assert.IsTrue(ExplorerMenuRules.IsOurs("KittyTools", "KittyTools"));
        Assert.IsTrue(ExplorerMenuRules.IsOurs("KittyTools_b02copyPath", "KittyTools"));
        Assert.IsFalse(ExplorerMenuRules.IsOurs("KittyTools.Dev_b02copyPath", "KittyTools"));
        Assert.IsFalse(ExplorerMenuRules.IsOurs("KittyTools_z", "KittyTools.Dev"));
        Assert.IsFalse(ExplorerMenuRules.IsOurs("VSCode", "KittyTools"));
    }

    [TestMethod]
    public void PreviewLikeTheMac()
    {
        // 期望值照 mac FinderLinkTests 的 layout（Windows 有的那几项）：默认右键文件时第一层是拷贝路径、移动到、压缩为，收进去的是选中时新建、
        // 拷贝名称、复制到；识别二维码默认不显示
        ExplorerPlacement Defaults(ExplorerItem item) => ExplorerMenuRules.Placement(ExplorerMenuRules.DefaultOn(item), ExplorerMenuRules.DefaultTop(item));
        var (top, group) = ExplorerMenuRules.Preview(ExplorerTarget.File, Defaults);
        CollectionAssert.AreEqual(new[] { ExplorerItem.CopyPath, ExplorerItem.Transfer, ExplorerItem.Compress }, top.ToArray());
        CollectionAssert.AreEqual(new[] { ExplorerItem.NewBeside, ExplorerItem.CopyName, ExplorerItem.CopyTo }, group.ToArray());
        // 图片：拷贝图中文字是按类型才出的，排第一层最前；翻译图中文字、钉到屏幕收进去
        (top, group) = ExplorerMenuRules.Preview(ExplorerTarget.Image, Defaults);
        Assert.AreEqual(ExplorerItem.CopyText, top[0]);
        CollectionAssert.IsSubsetOf(new[] { ExplorerItem.TranslateText, ExplorerItem.Pin }, group.ToList());
        Assert.IsFalse(top.Concat(group).Contains(ExplorerItem.ScanCode));
        // 这种右键里有自己的脚本才列那一项
        Assert.IsFalse(group.Contains(ExplorerItem.Scripts));
        Assert.AreEqual(ExplorerItem.Scripts, ExplorerMenuRules.Preview(ExplorerTarget.Blank, Defaults, scripts: true).Group.Single());
        // 压缩包：解压排最前；空白处：新建、拷贝路径，没有收进去的
        Assert.AreEqual(ExplorerItem.Extract, ExplorerMenuRules.Preview(ExplorerTarget.Archive, Defaults).Top[0]);
        (top, group) = ExplorerMenuRules.Preview(ExplorerTarget.Blank, Defaults);
        CollectionAssert.AreEqual(new[] { ExplorerItem.NewFile, ExplorerItem.CopyPath }, top.ToArray());
        Assert.AreEqual(0, group.Count);
        // 不显示的不出
        Assert.IsFalse(ExplorerMenuRules.Preview(ExplorerTarget.File, item => item == ExplorerItem.CopyPath ? ExplorerPlacement.Off : Defaults(item))
            .Top.Contains(ExplorerItem.CopyPath));
        // 什么时候才有（同 mac absence）
        Assert.IsNull(ExplorerMenuRules.Absence(ExplorerItem.CopyPath, ExplorerTarget.Blank));
        Assert.AreEqual("空白处才有", ExplorerMenuRules.Absence(ExplorerItem.NewFile, ExplorerTarget.File));
        Assert.AreEqual("图片才有", ExplorerMenuRules.Absence(ExplorerItem.Pin, ExplorerTarget.Archive));
        Assert.AreEqual("压缩包才有", ExplorerMenuRules.Absence(ExplorerItem.Extract, ExplorerTarget.Image));
        Assert.AreEqual("选中东西时才有", ExplorerMenuRules.Absence(ExplorerItem.CopyTo, ExplorerTarget.Blank));
        Assert.AreEqual(ExplorerPlacement.Off, ExplorerMenuRules.Placement(false, true));
        Assert.AreEqual(ExplorerPlacement.Group, ExplorerMenuRules.Placement(true, false));
        // 预览和写进注册表的一致（同 mac 锁 appears 和扩展 build 一致）：每一种右键里预览出的每一行，Layout 在对应的那一处（第一层 / 级联里）
        // 都写了同名的一项；图片、压缩包是文件那一处，空白处是 Directory\Background
        foreach (var placed in new[] { ExplorerPlacement.Top, ExplorerPlacement.Group })
        {
            var written = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", @"C:\k.exe", _ => placed, true, new[] { ".zip" });
            foreach (var target in Enum.GetValues<ExplorerTarget>())
            {
                var context = target == ExplorerTarget.Blank ? ExplorerMenuRules.Context.Background : ExplorerMenuRules.Context.Files;
                var parent = placed == ExplorerPlacement.Top ? ExplorerMenuRules.ShellKey(context) : ExplorerMenuRules.GroupKey(context, "KittyTools") + @"\shell";
                var labels = written
                    .Where(key => key.Path.StartsWith(parent + @"\", StringComparison.Ordinal) && !key.Path[(parent.Length + 1)..].Contains('\\'))
                    .Select(key => key.Values.TryGetValue("MUIVerb", out var text) ? text : null).ToHashSet();
                var (shownTop, shownGroup) = ExplorerMenuRules.Preview(target, _ => placed);
                foreach (var label in shownTop.Concat(shownGroup).SelectMany(item => ExplorerMenuRules.MenuLabels(item)))
                {
                    Assert.IsTrue(labels.Contains(label), $"{placed} {target}：{label}");
                }
            }
        }

        // 用户的说法搜得到「菜单里显示图标」（mac SettingsIndexTests：#85「关闭图标」）
        Assert.IsTrue(SettingsIndex.Matching("关闭图标", new[] { "finderMenu" }).Any(item => item.Id == "finderMenu.icons"));
        // 动作认得：新加的三个
        Assert.IsNotNull(ExplorerRequest.Parse(new[] { "--explorer", "translate-text", @"C:\a.png" }));
        Assert.IsNotNull(ExplorerRequest.Parse(new[] { "--explorer", "pin", @"C:\a.png" }));
        Assert.IsNotNull(ExplorerRequest.Parse(new[] { "--explorer", "settings", @"C:\a" }));
    }

    [TestMethod]
    public void MenuOnlyWhereItsItemsAre()
    {
        const string Exe = @"C:\k.exe";
        var extractable = new[] { ".zip", ".gz" };
        var images = ExplorerMenuRules.AppliesTo(ExplorerMenuRules.ImageExtensions);
        var archives = ExplorerMenuRules.AppliesTo(extractable);
        Dictionary<string, IReadOnlyDictionary<string, string>> Written(Func<ExplorerItem, ExplorerPlacement> placement, IReadOnlyList<string>? extract = null)
            => ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, placement, true, extract ?? extractable).ToDictionary(key => key.Path, key => key.Values);
        const string Root = @"*\shell\KittyTools_z";

        // 复查 A4：只收进了图片那两项 → 「Kitty Tools ▸」也只在图片上出（一样的条件只写一次）；文件夹上一项都没收进去，不写这一项
        var imageItems = Written(item => item is ExplorerItem.TranslateText or ExplorerItem.Pin ? ExplorerPlacement.Group : ExplorerPlacement.Off);
        Assert.AreEqual(images, imageItems[Root]["AppliesTo"]);
        Assert.AreEqual("Player", imageItems[Root]["MultiSelectModel"]);
        Assert.IsFalse(imageItems.Keys.Any(path => path.StartsWith(@"Directory\shell\KittyTools_z", StringComparison.Ordinal)));
        // 只收进了翻译图中文字（只选一张图才出）：选了几张时整个「Kitty Tools ▸」也不出
        Assert.AreEqual("Single", Written(item => item == ExplorerItem.TranslateText ? ExplorerPlacement.Group : ExplorerPlacement.Off)[Root]["MultiSelectModel"]);
        // 图片的和解压的：两个条件各套括号 OR 起来
        var mixed = Written(item => item is ExplorerItem.Pin or ExplorerItem.Extract ? ExplorerPlacement.Group : ExplorerPlacement.Off);
        Assert.AreEqual($"({images}) OR ({archives})", mixed[Root]["AppliesTo"]);
        // 有一项哪儿都出（拷贝名称）：「Kitty Tools ▸」不写 AppliesTo
        Assert.IsFalse(Written(item => item is ExplorerItem.Pin or ExplorerItem.CopyName ? ExplorerPlacement.Group : ExplorerPlacement.Off)[Root]
            .ContainsKey("AppliesTo"));
        Assert.AreEqual("a", ExplorerMenuRules.AnyOf(new[] { "a", "a" }));
        Assert.AreEqual("(a) OR (b)", ExplorerMenuRules.AnyOf(new[] { "a", "b", "a" }));

        // 复查 §7.1 #11：文件上的「压缩为」写「除了能解的压缩包」（NOT），文件夹上不写；这台电脑一种都解不了时也不写
        ExplorerPlacement AllTop(ExplorerItem item) => ExplorerPlacement.Top;
        var top = Written(AllTop);
        Assert.AreEqual($"NOT ({archives})", top[@"*\shell\KittyTools_b09compress"]["AppliesTo"]);
        Assert.IsFalse(top[@"Directory\shell\KittyTools_b09compress"].ContainsKey("AppliesTo"));
        Assert.IsFalse(Written(AllTop, Array.Empty<string>())[@"*\shell\KittyTools_b09compress"].ContainsKey("AppliesTo"));
        // 收进去的有「压缩为」：「Kitty Tools ▸」的条件里也带上它的 NOT
        Assert.AreEqual($"({images}) OR (NOT ({archives}))",
            Written(item => item is ExplorerItem.Compress or ExplorerItem.Pin ? ExplorerPlacement.Group : ExplorerPlacement.Off)[Root]["AppliesTo"]);
        // 预览、设置页那一行同 mac：压缩包上没有「压缩为」，写「压缩包不出」
        Assert.IsFalse(ExplorerMenuRules.Appears(ExplorerItem.Compress, ExplorerTarget.Archive));
        Assert.IsTrue(ExplorerMenuRules.Appears(ExplorerItem.Compress, ExplorerTarget.Image));
        Assert.AreEqual("压缩包不出", ExplorerMenuRules.Absence(ExplorerItem.Compress, ExplorerTarget.Archive));
        Assert.AreEqual("选中东西时才有", ExplorerMenuRules.Absence(ExplorerItem.Compress, ExplorerTarget.Blank));
        Assert.IsFalse(ExplorerMenuRules.Preview(ExplorerTarget.Archive, AllTop).Top.Contains(ExplorerItem.Compress));

        // 图标的颜色（同 mac Tint）：拷贝蓝、新建绿、移动复制橙、压缩解压棕、钉到屏幕靛
        Assert.AreEqual(((byte)0, (byte)122, (byte)255), ExplorerMenuRules.Tint(ExplorerItem.TranslateText));
        Assert.AreEqual(((byte)52, (byte)199, (byte)89), ExplorerMenuRules.Tint(ExplorerItem.NewFile));
        Assert.AreEqual(((byte)255, (byte)149, (byte)0), ExplorerMenuRules.Tint(ExplorerItem.CopyTo));
        Assert.AreEqual(((byte)162, (byte)132, (byte)94), ExplorerMenuRules.Tint(ExplorerItem.Extract));
        Assert.AreEqual(((byte)88, (byte)86, (byte)214), ExplorerMenuRules.Tint(ExplorerItem.Pin));
        CollectionAssert.AreEqual(new[] { ExplorerItem.Transfer, ExplorerItem.CopyTo, ExplorerItem.Compress },
            ExplorerMenuRules.Rows.Where(ExplorerMenuRules.HasSubmenu).ToArray());
    }

    [TestMethod]
    public void TransferSubmenuLikeTheMac()
    {
        const string Exe = @"C:\k.exe";
        var favorites = new[]
        {
            new TransferTarget("桌面", @"C:\Users\me\Desktop", "Desktop"),
            new TransferTarget("文档", @"C:\Users\me\Documents", "Documents"),
            new TransferTarget("下载", @"C:\Users\me\Downloads", "Downloads"),
        };
        // 最近选过的：常用里有的不重复（不分大小写、结尾的 \ 不算），有 % 的不列（命令行里会被换掉），列满 3 个就停
        var recent = new[] { @"D:\Work", @"c:\users\me\desktop\", @"E:\100%", @"G:\", @"D:\B", @"D:\C" };
        // 盘：前面已经有这块盘的根就不再列
        var drives = new[] { new TransferTarget("U 盘 (G:)", @"G:\", "DriveRemovable"), new TransferTarget("A&B (H:)", @"H:\", "DriveFixed") };
        var targets = ExplorerMenuRules.TransferTargets(favorites, recent, drives);
        CollectionAssert.AreEqual(
            new[] { @"C:\Users\me\Desktop", @"C:\Users\me\Documents", @"C:\Users\me\Downloads", @"D:\Work", @"G:\", @"D:\B", @"H:\" },
            targets.Select(target => target.Path).ToArray());
        CollectionAssert.AreEqual(new[] { "Work", @"G:\", "B" }, targets.Skip(3).Take(3).Select(target => target.Title).ToArray());
        Assert.AreEqual(ExplorerMenuRules.FolderIcon, targets[3].Icon);

        // 写进注册表：「移动到 ▸」「复制到 ▸」是级联，一项一个子键，命令里带送到的文件夹（盘根的 \ 写两个），最后「选择文件夹…」不带
        var keys = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, item => ExplorerPlacement.Top, true, new[] { ".zip" }, targets,
            key => "icon:" + key).ToDictionary(key => key.Path, key => key.Values);
        const string Move = @"*\shell\KittyTools_b07moveTo";
        Assert.AreEqual(string.Empty, keys[Move]["SubCommands"]);
        Assert.AreEqual("移动到", keys[Move]["MUIVerb"]);
        Assert.AreEqual("桌面", keys[Move + @"\shell\01to"]["MUIVerb"]);
        Assert.AreEqual("icon:Desktop", keys[Move + @"\shell\01to"]["Icon"]);
        Assert.AreEqual($"\"{Exe}\" --explorer move-to \"%1\" \"C:\\Users\\me\\Desktop\"", keys[Move + @"\shell\01to\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer move-to \"%1\" \"G:\\\\\"", keys[Move + @"\shell\05to\command"][string.Empty]);
        Assert.AreEqual("A&&B (H:)", keys[Move + @"\shell\07to"]["MUIVerb"], "& 写两个，不然成了快捷键下划线");
        Assert.AreEqual("选择文件夹…", keys[Move + @"\shell\99choose"]["MUIVerb"]);
        Assert.AreEqual("icon:" + ExplorerMenuRules.ChooseIcon, keys[Move + @"\shell\99choose"]["Icon"]);
        Assert.AreEqual($"\"{Exe}\" --explorer move-to \"%1\"", keys[Move + @"\shell\99choose\command"][string.Empty]);
        Assert.AreEqual($"\"{Exe}\" --explorer copy-to \"%1\" \"D:\\Work\"", keys[@"Directory\shell\KittyTools_b08copyTo\shell\04to\command"][string.Empty]);
        // 没有列的：只有「选择文件夹…」
        var bare = ExplorerMenuRules.Layout("KittyTools", "Kitty Tools", Exe, item => ExplorerPlacement.Top, true, new[] { ".zip" })
            .Select(key => key.Path).Where(path => path.StartsWith(Move + @"\shell\", StringComparison.Ordinal) && !path.EndsWith(@"\command", StringComparison.Ordinal));
        CollectionAssert.AreEqual(new[] { Move + @"\shell\99choose" }, bare.ToArray());

        // 命令行和管道里带着送到哪（解出来是 E:\；有的解法给 E:"，同 %V 换回来）
        Assert.AreEqual(@"E:\", ExplorerRequest.Parse(new[] { "--explorer", "move-to", @"C:\a.txt", @"E:\" })?.To);
        Assert.AreEqual(@"E:\", ExplorerRequest.Parse(new[] { "--explorer", "copy-to", @"C:\a.txt", "E:\"" })?.To);
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "move-to", @"C:\a.txt" })?.To, "「选择文件夹…」");
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "move-to", @"C:\a.txt", "relative" }), "写了送到哪却认不出来");
        Assert.IsNull(ExplorerRequest.Parse(new[] { "--explorer", "zip", @"C:\a.txt", @"D:\x" })?.To, "别的动作不带");
        var request = new ExplorerRequest("move-to", new[] { @"C:\a", @"C:\b" }, @"D:\Work");
        var back = ExplorerRequest.Decode(request.Encode().Split('\n').Skip(1).ToList());
        Assert.AreEqual(@"D:\Work", back?.To);
        CollectionAssert.AreEqual(request.Paths.ToArray(), back!.Paths.ToArray());
        Assert.IsNull(ExplorerRequest.Decode(new[] { "move-to", ">relative", @"C:\a" }));
        Assert.IsNull(ExplorerRequest.Decode(new[] { "copy-path", @">D:\x", @"C:\a" })?.To);

        // 选了一个：放最前，原来有的挪上来，存 5 个
        CollectionAssert.AreEqual(new[] { @"d:\C", @"D:\a", @"D:\b", @"D:\d", @"D:\e" },
            ExplorerMenuRules.RecentFolders(new[] { @"D:\a", @"D:\b", @"D:\c\", @"D:\d", @"D:\e", @"D:\f" }, @"d:\C"));
        CollectionAssert.AreEqual(new[] { @"D:\x" }, ExplorerMenuRules.RecentFolders(null, @"D:\x"));
    }

    [TestMethod]
    public void PinsGoInTheMiddleAndStepAside()
    {
        var work = new WorkArea(0, 0, 1920, 1040);
        // 一个像素一个物理像素，放在工作区正中（同 mac pinFrame）
        Assert.AreEqual(new WorkArea(560, 220, 1360, 820), ExplorerMenuRules.PinFrame(800, 600, work, 1, Array.Empty<(int, int)>()));
        // 超过工作区八成等比缩小
        Assert.AreEqual(new WorkArea(192, 104, 1728, 936), ExplorerMenuRules.PinFrame(3840, 2080, work, 1, Array.Empty<(int, int)>()));
        // 正中已经有一张（中心差 1 以内）：往右下错开 24 点；200% 屏上是 48 像素（复查 A17）
        Assert.AreEqual(new WorkArea(584, 244, 1384, 844), ExplorerMenuRules.PinFrame(800, 600, work, 1, new[] { (961, 519) }));
        Assert.AreEqual(new WorkArea(608, 268, 1408, 868), ExplorerMenuRules.PinFrame(800, 600, work, 2, new[] { (960, 520) }));
        Assert.AreEqual(new WorkArea(608, 268, 1408, 868), ExplorerMenuRules.PinFrame(800, 600, work, 1, new[] { (960, 520), (984, 544) }));
        // 别处的钉图不占格
        Assert.AreEqual(new WorkArea(560, 220, 1360, 820), ExplorerMenuRules.PinFrame(800, 600, work, 1, new[] { (964, 520), (100, 100) }));
        // 副屏（工作区不从 0 开始）
        Assert.AreEqual(new WorkArea(2480, 220, 3280, 820), ExplorerMenuRules.PinFrame(800, 600, new WorkArea(1920, 0, 3840, 1040), 1, Array.Empty<(int, int)>()));
    }

    [TestMethod]
    public void IconFileHoldsThePngs()
    {
        var icon = ExplorerMenuRules.IconFile(new[] { (16, new byte[] { 1, 2, 3 }), (256, new byte[] { 4, 5 }) });
        CollectionAssert.AreEqual(new byte[]
        {
            0, 0, 1, 0, 2, 0,
            16, 16, 0, 0, 1, 0, 32, 0, 3, 0, 0, 0, 38, 0, 0, 0,
            0, 0, 0, 0, 1, 0, 32, 0, 2, 0, 0, 0, 41, 0, 0, 0,
            1, 2, 3, 4, 5,
        }, icon);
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

        // 标题写搬到了哪（mac FileMoves.report）；没成的小字是头一样的原因，说不出原因时写到哪
        Assert.AreEqual(("已移到「归档」", "「a.txt」"), ExplorerMenuRules.TransferReport(true, "归档", new[] { @"D:\a.txt" }, 0, 0));
        Assert.AreEqual(("已复制到「归档」", "2 项 · 1 项已经在那里"), ExplorerMenuRules.TransferReport(false, "归档", new[] { "a", "b" }, 1, 0));
        Assert.AreEqual(("复制了 2 项，1 项没成", "磁盘空间不够了"), ExplorerMenuRules.TransferReport(false, "归档", new[] { "a", "b" }, 0, 1, "磁盘空间不够了"));
        Assert.AreEqual("到「归档」", ExplorerMenuRules.TransferReport(true, "归档", new[] { "a" }, 0, 1).Detail);
        Assert.AreEqual(("没能移动到「归档」", "可能是没有权限，或者那里放不下"), ExplorerMenuRules.TransferReport(true, "归档", Array.Empty<string>(), 0, 1));
        Assert.AreEqual("没有移动", ExplorerMenuRules.TransferReport(true, "归档", Array.Empty<string>(), 2, 0).Title);
    }

    [TestMethod]
    public void PathsForTheTerminalAndNamesWithoutExtension()
    {
        Assert.AreEqual(@"C:\Users\me\a.txt", ExplorerMenuRules.ShellText(new[] { @"C:\Users\me\a.txt" }), "不用引号的原样");
        Assert.AreEqual("\"C:\\Program Files\\x\" D:\\照片", ExplorerMenuRules.ShellText(new[] { @"C:\Program Files\x", @"D:\照片" }), "几个用空格隔开");
        Assert.AreEqual("\"C:\\a&b\"", ExplorerMenuRules.ShellText(new[] { @"C:\a&b" }), "命令提示符里有意思的字要引号");
        Assert.AreEqual("\"\\\\nas\\共 享\\\\\"", ExplorerMenuRules.ShellText(new[] { @"\\nas\共 享\" }), "结尾的反斜杠写两个，不吃掉引号");

        bool Known(string extension) => extension is ".docx" or ".png";
        Assert.AreEqual("报告\r\n图", ExplorerMenuRules.StemText(new[] { @"C:\x\报告.docx", @"C:\x\图.png" }, _ => false, Known));
        Assert.AreEqual("报告 v2.0 最终版", ExplorerMenuRules.StemText(new[] { @"C:\x\报告 v2.0 最终版" }, _ => false, Known), "不认得的不去");
        Assert.AreEqual("资料.docx", ExplorerMenuRules.StemText(new[] { @"C:\x\资料.docx" }, _ => true, Known), "文件夹不动");
        Assert.AreEqual(".png", ExplorerMenuRules.StemText(new[] { @"C:\x\.png" }, _ => false, Known), "只有扩展名的不动");
    }

    [TestMethod]
    public void StoppedTransfersTellWhatIsLeft()
    {
        // PLAN-v76（mac FileMovesTests.stoppedMoveTellsWhatIsLeft）：停在半截写移了几项、几项没动
        Assert.AreEqual(("停下了：移了 1 项，2 项没动", "到「归档」"), ExplorerMenuRules.TransferReport(true, "归档", new[] { "a" }, 0, 0, left: 2));
        Assert.AreEqual(("停下了：复制了 2 项，1 项没动", "到「归档」 · c（没有权限）"),
            ExplorerMenuRules.TransferReport(false, "归档", new[] { "a", "b" }, 0, 1, "c（没有权限）", left: 1), "没成的照样说");
        Assert.AreEqual(("已停止移动", string.Empty), ExplorerMenuRules.TransferReport(true, "归档", Array.Empty<string>(), 0, 0, left: 3), "一样都还没动");
        // 点了两次：第二批轮到时前一批已经搬走了
        Assert.AreEqual(("没有移动", "选中的已经不在原来的地方了，可能前一批刚移走"),
            ExplorerMenuRules.TransferReport(true, "归档", Array.Empty<string>(), 0, 3, "x", gone: true));

        // 没成的写出是哪几样，最多三个；一共只选了一样的只写原因
        var failures = new[] { ("a", "甲"), ("b", "乙"), ("c", "丙"), ("d", "丁") };
        Assert.AreEqual("a（甲），b（乙），c（丙）", ExplorerMenuRules.Problems(failures, 9));
        Assert.AreEqual("甲", ExplorerMenuRules.Problems(failures[..1], 1));
        Assert.IsNull(ExplorerMenuRules.Problems(failures[..0], 2));

        Assert.AreEqual("42%", ExplorerMenuRules.QueueLine("42%", 0));
        Assert.AreEqual("42% · 后面还排着 2 批", ExplorerMenuRules.QueueLine("42%", 2));
    }

    [TestMethod]
    public void UnpackSummaryNamesFailures()
    {
        // PLAN-v76，期望值照 mac ArchivesTests.summaryNamesFailures
        var a = new UnpackResult("a.zip", null);
        var bad = new UnpackResult("坏.zip", "压缩包不完整");
        var locked = new UnpackResult("锁.zip", "没有输入密码");
        Assert.AreEqual(("解了 2 个，1 个没成", "坏.zip（压缩包不完整）", UnpackTone.Warning), TarArchives.UnpackSummary(new[] { a, bad, a }));
        Assert.AreEqual(("没有解压这 2 个压缩包", "坏.zip（压缩包不完整），锁.zip（没有输入密码）", UnpackTone.Error), TarArchives.UnpackSummary(new[] { bad, locked }));
        Assert.AreEqual(("已解压", "2 个压缩包", UnpackTone.Success), TarArchives.UnpackSummary(new[] { a, a }));
        Assert.AreEqual(("已解压", "2 个压缩包 · 压缩包移到了回收站", UnpackTone.Success), TarArchives.UnpackSummary(new[] { a, a }, trashed: true));
        Assert.AreEqual(("已解压", "2 个压缩包 · 压缩包没能移到回收站", UnpackTone.Warning), TarArchives.UnpackSummary(new[] { a, a }, trashed: true, trashFailed: true));
        Assert.AreEqual(("已解压", "2 个压缩包 · 有 1 个文件在这块盘上和别的重名，只留下了一个", UnpackTone.Warning),
            TarArchives.UnpackSummary(new[] { a, a with { Lost = 1 } }, trashed: true));
    }

    [TestMethod]
    public void PasswordNoticeCountsTheRest()
    {
        var done = new UnpackResult("a.zip", null);
        var bad = new UnpackResult("坏.zip", "压缩包不完整");
        Assert.AreEqual(("「锁.zip」有密码", "点「输入密码」再解压"), TarArchives.PasswordNotice(new[] { "锁.zip" }, false, Array.Empty<UnpackResult>()));
        Assert.AreEqual(("2 个压缩包有密码", "别的 1 个解好了，点「输入密码」再解剩下的"), TarArchives.PasswordNotice(new[] { "锁.zip", "二.zip" }, false, new[] { done }));
        Assert.AreEqual(("密码不对", "解了 1 个，1 个没成；点「输入密码」再解剩下的"), TarArchives.PasswordNotice(new[] { "锁.zip" }, true, new[] { done, bad }));
    }

    [TestMethod]
    public void KeptKeysIncludeEveryLevelAbove()
    {
        // PLAN-v76：先写要的、再删多出来的。留下来的连同上面每一层，不分大小写；0.6.0 之前的写法、这次没有的项不在里面
        var kept = ExplorerMenuRules.Kept(new[] { new MenuKey(@"*\shell\KittyTools_z\shell\a\command", new Dictionary<string, string>()) });
        CollectionAssert.AreEquivalent(
            new[] { "*", @"*\shell", @"*\shell\KittyTools_z", @"*\shell\KittyTools_z\shell", @"*\shell\KittyTools_z\shell\a", @"*\shell\KittyTools_z\shell\a\command" },
            kept.ToArray());
        Assert.IsTrue(kept.Contains(@"*\SHELL\kittytools_Z"));
        Assert.IsFalse(kept.Contains(@"*\shell\KittyTools"));

        Assert.AreEqual(@"C:\Program Files\Kitty Tools\KittyTools.exe",
            ExplorerMenuRules.CommandExe(ExplorerMenuRules.Command(@"C:\Program Files\Kitty Tools\KittyTools.exe", "copyPath", "%1")));
        Assert.IsNull(ExplorerMenuRules.CommandExe("notepad.exe"));
        Assert.IsNull(ExplorerMenuRules.CommandExe(string.Empty));
    }

    [TestMethod]
    public void RarVolumesAreRecognized()
    {
        byte[] four = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00, 0xCF, 0x90, 0x73, 0x01, 0x00, 0x0D, 0x00];
        Assert.IsTrue(TarArchives.IsRarVolume(four));
        four[10] = 0x00;
        Assert.IsFalse(TarArchives.IsRarVolume(four));
        // RAR5：签名、CRC32、头大小 0x0A、类型 1、头标志 1（带附加区大小 0x05）、归档标志 1
        byte[] five = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00, 0x33, 0x92, 0xB5, 0xE5, 0x0A, 0x01, 0x01, 0x05, 0x01, 0x00];
        Assert.IsTrue(TarArchives.IsRarVolume(five));
        five[16] = 0x04;
        Assert.IsFalse(TarArchives.IsRarVolume(five));
        five[14] = 0x00;
        five[15] = 0x03;
        Assert.IsTrue(TarArchives.IsRarVolume(five), "不带附加区的，归档标志紧跟着");
        Assert.IsFalse(TarArchives.IsRarVolume(five.AsSpan(0, 13)), "读不全");
        Assert.IsFalse(TarArchives.IsRarVolume("PK\u0003\u0004"u8));
    }
}
