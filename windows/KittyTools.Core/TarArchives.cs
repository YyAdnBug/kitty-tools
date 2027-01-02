// 资源管理器右键的压缩解压（PLAN-v33，照 mac FinderMenu/Archives.swift、CompressOptions.swift、Settings/CompressSkipPage.swift：
// 2026-11-08 起，TAR.GZ 38eaacb1，格式扩充 d074953d / 2970faa2 / 4cbe71b3）的纯函数，单测锁住（ExplorerMenuTests）。都交给系统自带的
// tar.exe（System32，libarchive 的 bsdtar；另起进程，停得住），执行层在 App 的 ExplorerMenu/ExplorerArchives。
// - 系统 tar 各版本能做的不一样（2026-12-06 查的，learn.microsoft.com「tar」、用户贴出的 tar --version）：Windows 10（1803 起）是
//   「bsdtar 3.3.2 - libarchive 3.3.2 zlib/1.2.5.f-ipp」，只带 zlib：ZIP、TAR、TAR.GZ、ISO 写得了，7z（LZMA）解不开（「LZMA codec is unsupported」）；
//   Windows 11 的是 3.6.2 / 3.7.x，另带 liblzma、bz2lib、libzstd：7Z、TAR.XZ、TAR.BZ2 也写得了，TAR.ZST 解得开。所以 App 起来时问一次
//   tar --version（TarCaps.Parse），菜单、格式、「解压」认哪些扩展名都按它来。
// - ZIP 密码不做：上面两种版本行里都没有加密库（libarchive 的 AES 要它；3.8 起的版本行里有 cng/），7z 收了密码却不加密（mac 实测）。
//   解压带密码的 zip 照问（tar 自己解 ZipCrypto；AES 的看有没有加密库，没有就说解不开）。
// - 文件名的写法：系统 tar 的命令行和 -T / -X 两个清单按「系统的 ANSI 代码页」读（中文系统是 936），代码页里没有的字（emoji、别的语言的字）
//   传不进去——App 先查、照实说（ExplorerArchives.Representable）；工作目录由 App 用进程的当前目录给（那条路是 Unicode 的），
//   压缩包先落成纯 ASCII 的临时名再改名，所以命令行里只剩选中的那几样的名字。
using System.Text;

namespace KittyTools.Core;

/// <summary>打成什么（Key 是 mac Archives.Format.rawValue，记在「其他格式和选项…」的设置里，不能改）。DMG 是 Mac 的，Windows 没有。</summary>
public enum ArchiveFormat
{
    Zip,
    SevenZip,
    TarGz,
    TarBz2,
    TarXz,
    Tar,
    Iso,
}

/// <summary>压缩级别（mac Archives.Level：更快 1、标准 = 工具默认、更小 9）。</summary>
public enum ArchiveLevel
{
    Fast,
    Normal,
    Small,
}

/// <summary>一个包解下来怎样：叫什么、没成的原因（null = 成了）、只差大小写只留下一个的有几个。</summary>
public sealed record UnpackResult(string Name, string? Failure, int Lost = 0);

/// <summary>几个包一起解完那一句的语气（App 换成 NoticeTone）。</summary>
public enum UnpackTone
{
    Success,
    Warning,
    Error,
}

/// <summary>这台电脑的 tar 带了哪些压缩库（tar --version 那一行）。</summary>
public sealed record TarCaps(int Major, int Minor, bool Lzma, bool Bz2, bool Zstd)
{
    /// <summary>问不出来时当 Windows 10 那一版（只有 zlib）。</summary>
    public static readonly TarCaps Baseline = new(3, 3, false, false, false);

    /// <summary>「bsdtar 3.6.2 - libarchive 3.6.2 zlib/1.2.5.f-ipp liblzma/5.2.5 bz2lib/1.0.8 libzstd/1.5.4」；认不出版本给 null。</summary>
    public static TarCaps? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var at = Array.FindIndex(tokens, token => token.Equals("libarchive", StringComparison.OrdinalIgnoreCase));
        if (at < 0)
        {
            at = Array.FindIndex(tokens, token => token.Equals("bsdtar", StringComparison.OrdinalIgnoreCase));
        }

        if (at < 0 || at + 1 >= tokens.Length)
        {
            return null;
        }

        var parts = tokens[at + 1].Split('.');
        if (parts.Length < 2 || !int.TryParse(parts[0], out var major) || !int.TryParse(parts[1], out var minor))
        {
            return null;
        }

        bool Has(string prefix) => tokens.Any(token => token.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return new TarCaps(major, minor, Has("liblzma/"), Has("bz2lib/"), Has("libzstd/"));
    }

    public bool AtLeast(int major, int minor) => Major > major || (Major == major && Minor >= minor);
}

public static class TarArchives
{
    /// <summary>解压时没给密码也给一个：不给的话碰到加了密的条目，tar 从标准输入问（同 mac）。</summary>
    public const string NoPassword = "kitty-no-password";

    /// <summary>mac 的写法（rawValue）。</summary>
    public static string Key(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => "zip",
        ArchiveFormat.SevenZip => "7z",
        ArchiveFormat.TarGz => "tar.gz",
        ArchiveFormat.TarBz2 => "tar.bz2",
        ArchiveFormat.TarXz => "tar.xz",
        ArchiveFormat.Tar => "tar",
        _ => "iso",
    };

    public static ArchiveFormat? FromKey(string? key)
    {
        foreach (var format in Enum.GetValues<ArchiveFormat>())
        {
            if (Key(format) == key)
            {
                return format;
            }
        }

        return null;
    }

    public static string Extension(ArchiveFormat format) => "." + Key(format);

    /// <summary>菜单、对话框里的叫法（格式名，不翻）。</summary>
    public static string Title(ArchiveFormat format) => Key(format).ToUpperInvariant();

    /// <summary>这台电脑的 tar 写得了的（对话框里的顺序，同 mac CompressOptions.formats 去掉 DMG）：7Z、TAR.XZ 要 liblzma，TAR.BZ2 要 bz2lib。</summary>
    public static IReadOnlyList<ArchiveFormat> Writable(TarCaps caps)
    {
        var list = new List<ArchiveFormat> { ArchiveFormat.Zip };
        if (caps.Lzma)
        {
            list.Add(ArchiveFormat.SevenZip);
        }

        list.Add(ArchiveFormat.TarGz);
        if (caps.Bz2)
        {
            list.Add(ArchiveFormat.TarBz2);
        }

        if (caps.Lzma)
        {
            list.Add(ArchiveFormat.TarXz);
        }

        list.Add(ArchiveFormat.Tar);
        list.Add(ArchiveFormat.Iso);
        return list;
    }

    /// <summary>格式下面那一行小字（同 mac CompressOptions.hint，说的是 Windows 上谁打得开）。</summary>
    public static string Hint(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Zip => T("哪儿都能直接打开"),
        ArchiveFormat.SevenZip => T("比 ZIP 小；Windows 11 和 Mac 自带的工具都能打开"),
        ArchiveFormat.TarGz => T("Linux 和开发者常用"),
        ArchiveFormat.TarBz2 => T("比 TAR.GZ 小一点、慢一点"),
        ArchiveFormat.TarXz => T("比 TAR.GZ 小得多，也慢得多"),
        ArchiveFormat.Tar => T("不压缩，只打成一个包；照片、视频这类已经压过的最快"),
        _ => T("光盘映像，给虚拟机、刻录用；在 Windows 里双击就能打开"),
    };

    /// <summary>这种格式能选的级别（同 mac Format.levels）：TAR、ISO 不压缩没有；bzip2 默认就是 9，没有「更小」。</summary>
    public static IReadOnlyList<ArchiveLevel> Levels(ArchiveFormat format) => format switch
    {
        ArchiveFormat.Tar or ArchiveFormat.Iso => Array.Empty<ArchiveLevel>(),
        ArchiveFormat.TarBz2 => new[] { ArchiveLevel.Fast, ArchiveLevel.Normal },
        _ => Enum.GetValues<ArchiveLevel>(),
    };

    public static string LevelKey(ArchiveLevel level) => level switch
    {
        ArchiveLevel.Fast => "fast",
        ArchiveLevel.Small => "small",
        _ => "normal",
    };

    public static ArchiveLevel LevelFromKey(string? key) => key switch
    {
        "fast" => ArchiveLevel.Fast,
        "small" => ArchiveLevel.Small,
        _ => ArchiveLevel.Normal,
    };

    public static string LevelTitle(ArchiveLevel level) => level switch
    {
        ArchiveLevel.Fast => T("更快"),
        ArchiveLevel.Small => T("更小"),
        _ => T("标准"),
    };

    /// <summary>交给 tar 的级别：标准 = 工具默认，不写（同 mac Level.number）。</summary>
    public static int? LevelNumber(ArchiveLevel level) => level switch
    {
        ArchiveLevel.Fast => 1,
        ArchiveLevel.Small => 9,
        _ => null,
    };

    // MARK: 解压认哪些

    /// <summary>
    /// 这台电脑的 tar 解得开的（同 mac Archives.suffixes 里 libarchive 那一族）：zip、tar、tar.gz、cab、iso、cpio、rar 都认；
    /// 7z、tar.xz、tar.lzma 要 liblzma，tar.bz2 要 bz2lib，tar.zst 要 libzstd。单独压了一个文件的 .gz / .xz 系统 tar 不解（它只认包），不列。
    /// </summary>
    public static IReadOnlyList<string> ReadableSuffixes(TarCaps caps)
    {
        var list = new List<string> { ".zip", ".tar", ".tar.gz", ".tgz", ".cab", ".iso", ".cpio", ".rar" };
        if (caps.Lzma)
        {
            list.AddRange(new[] { ".7z", ".tar.xz", ".txz", ".tar.lzma", ".tlz" });
        }

        if (caps.Bz2)
        {
            list.AddRange(new[] { ".tar.bz2", ".tbz", ".tbz2" });
        }

        if (caps.Zstd)
        {
            list.AddRange(new[] { ".tar.zst", ".tzst" });
        }

        return list;
    }

    /// <summary>菜单「解压」出现在哪些扩展名上（AppliesTo 只认最后一段：.tar.gz 算 .gz）。</summary>
    public static IReadOnlyList<string> ExtractExtensions(TarCaps caps)
        => ReadableSuffixes(caps).Select(suffix => suffix[suffix.LastIndexOf('.')..]).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>认得的扩展名里最长的那个（.tar.gz 不当成 .gz）；光有扩展名、前面没名字的不算。</summary>
    public static string? Suffix(string name, IEnumerable<string> suffixes)
        => suffixes.Where(suffix => name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(suffix => suffix.Length)
            .FirstOrDefault();

    /// <summary>解出来的文件夹叫什么：去掉扩展名（.tar.gz 整个去掉）。</summary>
    public static string Stem(string name, IEnumerable<string> suffixes)
        => Suffix(name, suffixes) is { } suffix ? name[..^suffix.Length] : name;

    // MARK: 压缩

    /// <summary>
    /// 打出来的包叫什么：一样东西用它的名字，几样叫「归档」（同 mac / 访达）。名字太长的截短：加上扩展名、重名时的「 (99)」还在 255 个字以内。
    /// </summary>
    public static string ArchiveName(IReadOnlyList<string> names, ArchiveFormat format)
    {
        var extension = Extension(format);
        var stem = names.Count == 1 ? names[0] : T("归档");
        while (stem.Length > 1 && (stem + " (99)" + extension).Length > 255)
        {
            stem = stem[..^1];
        }

        return stem + extension;
    }

    /// <summary>同名的第一个（不分大小写：解到 Windows 上会撞）：包里只放得下一个（同 mac clash）。</summary>
    public static string? Clash(IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return names.FirstOrDefault(name => !seen.Add(name.Normalize(NormalizationForm.FormC)));
    }

    /// <summary>
    /// 解到 Windows 上会撞的有几个（同名、只差大小写：NTFS 认成同一个，后一个盖掉前一个；mac formClashes 的 Windows 版，PLAN-v69）。
    /// entries 是包里的名字（「/」分隔，文件夹带结尾的「/」）；文件夹、不要的杂文件不算。
    /// </summary>
    public static int CaseClashes(IEnumerable<string> entries)
    {
        var files = entries.Where(name => !name.EndsWith('/') && !name.Split('/').Any(part => part is "__MACOSX" or ".DS_Store" || part.StartsWith("._", StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal).ToList();
        return files.Count - files.Distinct(StringComparer.OrdinalIgnoreCase).Count();
    }

    /// <summary>
    /// Mac 打的包里名字是拆开存的（「が」存成「か」加一个浊点、「한」存成三个字母），解到 Windows 上看着散架、也搜不到：合回一个字的写法。
    /// 本来就合着的、没有能合的给 null（只看带组合符号、韩文字母的名字：别的字不动，免得把兼容汉字换成另一个字）。
    /// </summary>
    public static string? Recomposed(string name)
    {
        if (!name.Any(ch => ch is >= '\u1100' and <= '\u11FF' || System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark))
        {
            return null;
        }

        try
        {
            var composed = name.Normalize(NormalizationForm.FormC);
            return composed == name ? null : composed;
        }
        catch (ArgumentException)
        {
            // 名字里有半个代理对：不动
            return null;
        }
    }

    /// <summary>打包、解包都不要的 Mac 杂文件（同 mac junk）。</summary>
    public static readonly IReadOnlyList<string> Junk = new[] { "__MACOSX", "._*", ".DS_Store" };

    /// <summary>一组常见的「压缩时跳过」（同 mac CompressSkipPage.presets：名字照原样存，说明换成 Windows 的说法）。默认都不开。</summary>
    public static readonly IReadOnlyList<(string Title, IReadOnlyList<(string Name, string Detail)> Items)> SkipPresets = new (string, IReadOnlyList<(string, string)>)[]
    {
        ("项目文件夹里的", new[]
        {
            ("node_modules", "前端项目装的依赖，往往几万个文件"),
            (".git", "版本库，存着每一次改动的历史"),
            (".venv", "Python 项目的虚拟环境"),
            ("__pycache__", "Python 运行时生成的缓存"),
            ("*.log", "日志文件"),
        }),
        ("别的系统、软件留下的", new[]
        {
            ("~$*", "Office 打开文档时生成的临时文件，像「~$报告.docx」"),
            ("Thumbs.db", "Windows 生成的缩略图缓存"),
            ("desktop.ini", "Windows 记文件夹样子的文件"),
        }),
    };

    /// <summary>设置里那一行字拆成的每一条：全角半角逗号隔开、去掉两头空白、去掉空的和重复的；写错的也留着（同 mac skipEntries）。</summary>
    public static List<string> SkipEntries(string? text)
    {
        var entries = new List<string>();
        foreach (var part in (text ?? string.Empty).Split(new[] { ',', '，' }))
        {
            var name = part.Trim();
            if (name.Length > 0 && !entries.Contains(name))
            {
                entries.Add(name);
            }
        }

        return entries;
    }

    /// <summary>真的拿去跳的：不带毛病的，最多 50 条（设置是导入、同步来的，不信它；同 mac skipNames）。</summary>
    public static List<string> SkipNames(string? text) => SkipEntries(text).Where(name => SkipProblem(name) is null).Take(50).ToList();

    /// <summary>一条为什么不算（设置页上的橙字）：带「\」「/」的不认（只认名字）、超过 100 个字的不收；null = 照跳。</summary>
    public static string? SkipProblem(string name)
        => name.IndexOfAny(new[] { '/', '\\' }) >= 0 ? T("只认名字、不认路径")
            : name.Length > 100 ? T("超过 100 个字")
            : null;

    /// <summary>改完拼回去存的那一行（逗号隔开，同 mac）。</summary>
    public static string JoinSkip(IEnumerable<string> entries) => string.Join(",", entries);

    /// <summary>「压缩和解压」里「压缩时跳过 ›」那一行的小字（mac CompressSkipPage.summary）：跳哪几个（多了只列前 4 个）、几条写错了。</summary>
    public static string SkipSummary(string? text)
    {
        var applied = SkipNames(text);
        var wrong = SkipEntries(text).Count - applied.Count;
        var names = L10n.List(applied.Take(4));
        var line = applied.Count == 0 ? T("只跳过 Mac 自己的隐藏文件")
            : applied.Count > 4 ? T("{0} 等 {1} 个", names, applied.Count)
            : names;
        return wrong > 0 ? L10n.Clauses(new[] { line, T("{0} 条写错了、不算", wrong) }) : line;
    }

    /// <summary>
    /// 「+」小框里打的字 → 要加的名字，或者为什么加不了（mac CompressSkipPage.additions）：全角半角逗号隔开能一次加几个；去两头空白、
    /// 结尾的「/」「\」（从忽略文件里抄来的「node_modules/」）；只写「*」、写错的、都已经有了的、加完超过 50 个的不加。
    /// </summary>
    public static (List<string> Names, string? Problem) SkipAdditions(string input, string? text)
    {
        var names = new List<string>();
        foreach (var part in input.Split(new[] { ',', '，' }))
        {
            var name = part.Trim();
            while (name.Length > 1 && (name.EndsWith('/') || name.EndsWith('\\')))
            {
                name = name[..^1];
            }

            if (name.Length > 0 && !names.Contains(name))
            {
                names.Add(name);
            }
        }

        foreach (var name in names)
        {
            var problem = name.All(letter => letter == '*') ? T("只写「*」会把文件夹里的东西全跳过") : SkipProblem(name);
            if (problem is not null)
            {
                return (new List<string>(), names.Count > 1 ? T("「{0}」{1}", name, problem) : problem);
            }
        }

        var existing = SkipEntries(text);
        var fresh = names.Where(name => !existing.Contains(name)).ToList();
        if (names.Count > 0 && fresh.Count == 0)
        {
            return (new List<string>(), names.Count > 1 ? T("这几个都已经在里面了") : T("已经在里面了"));
        }

        if (SkipNames(text).Count + fresh.Count > 50)
        {
            return (new List<string>(), T("最多 50 个，先移除几个不用的"));
        }

        return (fresh, null);
    }

    /// <summary>名字对不对得上一条（只有 * 和 ? 是通配，不分大小写：NTFS 不分）。</summary>
    public static bool SkipMatches(string name, string pattern)
    {
        // 经典的回溯写法：* 记住位置，对不上时退回去多吞一个字
        int n = 0, p = 0, star = -1, mark = 0;
        while (n < name.Length)
        {
            if (p < pattern.Length && (pattern[p] == '?' || char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(name[n])))
            {
                n++;
                p++;
            }
            else if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                mark = n;
            }
            else if (star >= 0)
            {
                p = star + 1;
                n = ++mark;
            }
            else
            {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*')
        {
            p++;
        }

        return p == pattern.Length;
    }

    /// <summary>
    /// 交给 tar -X 的一行（一个确切的路径，tar 里的写法：相对、「/」分隔）：* ? [ ] \ ^ $ 前面加反斜杠，不让它当通配和锚点（同 mac escapedForTar）。
    /// 不直接把名单交给 tar 的 --exclude：它的 * 能跨「/」、能从任意一层开头（mac 评审实测），「Screenshot*.png」会扔掉 Screenshots\2024\a.png。
    /// </summary>
    public static string Escaped(string relative)
    {
        var line = new StringBuilder(relative.Length + 8);
        foreach (var character in relative.Replace('\\', '/'))
        {
            if ("\\*?[]^$".Contains(character))
            {
                line.Append('\\');
            }

            line.Append(character);
        }

        return line.ToString();
    }

    /// <summary>
    /// 交给 tar -T 的清单：每个文件夹先一行「-C」、下一行那个文件夹，再每行一个名字（bsdtar 手册：-T 里单独一行「-C」，下一行是要进的文件夹）。
    /// 第一组就在 tar 的当前目录（current）里时不写「-C」（那个文件夹的路径就不用过代码页）；之后的组都写（-C 换了就换回不来）。
    /// 名字不走命令行：叫「-x」这类的不会被当成选项（mac 用「./名字」加 -s 去掉；Windows 的 tar 不一定带 -s 要的正则）。
    /// ponytail: 恰好叫「-C」的文件会被当成换文件夹；真碰到再给它前面加「.\」。
    /// </summary>
    public static List<string> ListLines(IEnumerable<(string Folder, IReadOnlyList<string> Names)> groups, string? current = null)
    {
        var lines = new List<string>();
        var first = true;
        foreach (var (folder, names) in groups)
        {
            if (!first || !string.Equals(folder.TrimEnd('\\'), current?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                lines.Add("-C");
                lines.Add(folder);
            }

            first = false;
            lines.AddRange(names);
        }

        return lines;
    }

    /// <summary>
    /// 压缩用 tar 的参数（同 mac compressArguments，去掉 Mac 才有的 --no-mac-metadata、扩展属性那几个）：archive 是相对当前目录的临时名（纯 ASCII），
    /// list 是 -T 清单，excludes 是 -X 清单（没有要跳的给 null），volume 是 ISO 的卷名（VolumeName）。
    /// </summary>
    public static List<string> CompressArguments(
        ArchiveFormat format, string archive, string list, string? excludes = null, ArchiveLevel level = ArchiveLevel.Normal, string volume = "ISO")
    {
        var arguments = new List<string> { "-c", "-f", archive };
        var number = Levels(format).Contains(level) ? LevelNumber(level) : null;
        IEnumerable<string> Level(string name) => number is { } value ? new[] { $"{name}:compression-level={value}" } : Array.Empty<string>();
        var options = new List<string>();
        switch (format)
        {
            case ArchiveFormat.Zip:
                // 名字标上 UTF-8（别的系统解开中文名不乱码，同 mac）
                arguments.AddRange(new[] { "--format", "zip" });
                options.Add("zip:hdrcharset=UTF-8");
                options.AddRange(Level("zip"));
                break;
            case ArchiveFormat.SevenZip:
                arguments.AddRange(new[] { "--format", "7zip" });
                options.Add("7zip:compression=lzma2");
                options.AddRange(Level("7zip"));
                break;
            case ArchiveFormat.TarGz:
                arguments.Add("-z");
                options.AddRange(Level("gzip"));
                break;
            case ArchiveFormat.TarBz2:
                arguments.Add("-j");
                options.AddRange(Level("bzip2"));
                break;
            case ArchiveFormat.TarXz:
                arguments.Add("-J");
                options.AddRange(Level("xz"));
                break;
            case ArchiveFormat.Iso:
                // iso-level 3：默认的 2 级单个文件最多 4 GB，大的 tar 只说一句就跳过、照样退出 0（mac 评审实测）
                arguments.AddRange(new[] { "--format", "iso9660" });
                options.Add("iso9660:volume-id=" + volume);
                options.Add("iso9660:iso-level=3");
                break;
        }

        // 几个选项只能写成一个 --options、逗号隔开（mac 实测）
        if (options.Count > 0)
        {
            arguments.AddRange(new[] { "--options", string.Join(",", options) });
        }

        foreach (var junk in Junk)
        {
            arguments.AddRange(new[] { "--exclude", junk });
        }

        if (excludes is not null)
        {
            arguments.AddRange(new[] { "-X", excludes });
        }

        arguments.AddRange(new[] { "-T", list });
        return arguments;
    }

    /// <summary>解压用 tar 的参数（当前目录就是解到的临时文件夹，不用 -C）。</summary>
    public static List<string> ExtractArguments(string archive, string? password)
    {
        var arguments = new List<string> { "-x", "-f", archive, "--passphrase", string.IsNullOrEmpty(password) ? NoPassword : password };
        foreach (var junk in Junk)
        {
            arguments.AddRange(new[] { "--exclude", junk });
        }

        return arguments;
    }

    /// <summary>检查压缩包能完整解开：每一样都解到标准输出（App 扔掉），坏的、不完整的 tar 退出非 0（同 mac verify 解到 /dev/null）。</summary>
    public static List<string> VerifyArguments(string archive) => new() { "-x", "-O", "-f", archive, "--passphrase", NoPassword };

    /// <summary>ISO 的卷名：包名去掉扩展名，去掉逗号（会被当成选项的分隔）、UTF-8 不超过 32 个字节，空了叫「ISO」（同 mac volumeName）。</summary>
    public static string VolumeName(string archiveName, ArchiveFormat format)
    {
        var name = archiveName.EndsWith(Extension(format), StringComparison.OrdinalIgnoreCase) ? archiveName[..^Extension(format).Length] : archiveName;
        if (format != ArchiveFormat.Iso)
        {
            return name;
        }

        name = name.Replace(",", string.Empty).Trim();
        while (Encoding.UTF8.GetByteCount(name) > 32)
        {
            name = name[..^1];
        }

        return name.Length == 0 ? "ISO" : name;
    }

    /// <summary>
    /// RAR 的主头标着「分卷」吗（mac isRARVolume；head 是包开头的几十个字节）：分卷的不交给 tar——RAR5 读到第一卷末尾它当成包结束了，没被切开的
    /// 那几样解出来、照样退出 0，像是解完了。RAR4：7 字节的签名后是主头（类型 0x73），标志第 0 位；RAR5：8 字节的签名后是 CRC32、头大小、
    /// 头类型（1 = 主头）、头标志（第 0 位：后面跟附加区大小），再是归档标志，第 0 位，都是变长整数。
    /// </summary>
    public static bool IsRarVolume(ReadOnlySpan<byte> head)
    {
        ReadOnlySpan<byte> four = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00];
        ReadOnlySpan<byte> five = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00];
        if (head.StartsWith(four))
        {
            return head.Length > 10 && head[9] == 0x73 && (head[10] & 1) != 0;
        }

        if (!head.StartsWith(five))
        {
            return false;
        }

        var index = 12;
        if (Number(head, ref index) is null || Number(head, ref index) != 1 || Number(head, ref index) is not { } flags ||
            ((flags & 1) != 0 && Number(head, ref index) is null))
        {
            return false;
        }

        return ((Number(head, ref index) ?? 0) & 1) != 0;

        static ulong? Number(ReadOnlySpan<byte> bytes, ref int index)
        {
            ulong value = 0;
            for (var shift = 0; index < bytes.Length && shift < 64; shift += 7)
            {
                var one = bytes[index++];
                value |= (ulong)(one & 0x7F) << shift;
                if ((one & 0x80) == 0)
                {
                    return value;
                }
            }

            return null;
        }
    }

    // MARK: 几个包一起解（PLAN-v76，mac Archives.Extraction）

    /// <summary>
    /// 刚给的密码打不开、还没给密码的那几个，提示上怎么说（mac Archives.unlock）：locked 是它们的名字，wrong：刚给的密码一个都没打开，
    /// results：同一批里已经有了结果的。
    /// </summary>
    public static (string Title, string Detail) PasswordNotice(IReadOnlyList<string> locked, bool wrong, IReadOnlyList<UnpackResult> results)
    {
        var title = wrong ? L10n.Id("finder.wrongPassword", "密码不对")
            : locked.Count == 1 ? T("「{0}」有密码", locked[0])
            : T("{0} 个压缩包有密码", locked.Count);
        var failed = results.Count(result => result.Failure is not null);
        var done = results.Count - failed;
        return (title, results.Count == 0 ? T("点「输入密码」再解压")
            : failed == 0 ? T("别的 {0} 个解好了，点「输入密码」再解剩下的", done)
            : T("解了 {0} 个，{1} 个没成；点「输入密码」再解剩下的", done, failed));
    }

    /// <summary>
    /// 几个包一起解完说什么（mac Archives.summary）：有没成的写出是哪个、为什么（最多列 3 个）；都成了说几个，有要交代的跟在后面。
    /// trashed：原包移到了回收站，trashFailed：设置里开着、有没移成的。
    /// </summary>
    public static (string Title, string Detail, UnpackTone Tone) UnpackSummary(IReadOnlyList<UnpackResult> results, bool trashed = false, bool trashFailed = false)
    {
        var failures = results.Where(result => result.Failure is not null).Select(result => (result.Name, result.Failure!)).ToList();
        var done = results.Count - failures.Count;
        if (failures.Count > 0)
        {
            return (done == 0 ? T("没有解压这 {0} 个压缩包", failures.Count) : T("解了 {0} 个，{1} 个没成", done, failures.Count),
                ExplorerMenuRules.Problems(failures, results.Count) ?? string.Empty, done == 0 ? UnpackTone.Error : UnpackTone.Warning);
        }

        var lost = results.Sum(result => result.Lost);
        var note = lost > 0 ? T("有 {0} 个文件在这块盘上和别的重名，只留下了一个", lost)
            : trashFailed ? T("压缩包没能移到回收站")
            : trashed ? T("压缩包移到了回收站")
            : null;
        return (T("已解压"), T("{0} 个压缩包", done) + (note is null ? string.Empty : " · " + note),
            lost > 0 || trashFailed ? UnpackTone.Warning : UnpackTone.Success);
    }

    // MARK: 出错

    /// <summary>tar 说要密码、或者密码不对（libarchive：「Passphrase required for this entry」「Incorrect passphrase」）：问用户要。</summary>
    public static bool AsksPassword(string errors)
        => errors.Contains("passphrase required", StringComparison.OrdinalIgnoreCase) ||
           errors.Contains("incorrect passphrase", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 失败的原因（给用户看的一句，同 mac outcome / packFailure 换成 Windows tar 的报错）。errors 是 tar 的标准错误输出（不进日志：里面有文件名），
    /// suffix 是包的扩展名（解压时；认 RAR）。
    /// </summary>
    public static string Failure(string errors, bool extract, TarCaps caps, string? suffix = null)
    {
        bool Has(string text) => errors.Contains(text, StringComparison.OrdinalIgnoreCase);
        if (Has("No space") || Has("not enough space") || Has("disk full"))
        {
            return T("磁盘空间不够了");
        }

        if (extract && (Has("crypto library") || Has("ncrypt")))
        {
            return T("这个包加了密码，这台电脑自带的 tar 解不开这种加密");
        }

        if (Has("codec is unsupported") || Has("external program") || Has("unable to run program") || Has("Can't initialize filter"))
        {
            return T("这台电脑自带的 tar 不认这种压缩方式（Windows 10 自带的只认 ZIP、TAR、TAR.GZ 这几种）");
        }

        if (Has("Permission denied") || Has("Access is denied"))
        {
            return T("没有权限读写这个位置");
        }

        if (!extract)
        {
            return Has("Can't open") || Has("Cannot stat") || Has("Couldn't visit") || Has("No such file")
                ? T("有文件读不到（被移走、改了名，或者正被别的程序独占打开着）")
                : T("系统的 tar 没能打包");
        }

        if (Has("Unrecognized archive format"))
        {
            return string.Equals(suffix, ".rar", StringComparison.OrdinalIgnoreCase) && !caps.AtLeast(3, 4)
                ? T("这台电脑自带的 tar 太旧，解不开新版的 RAR（RAR5）")
                : T("不是压缩包，或者是这台电脑自带的 tar 不认的格式");
        }

        if (Has("Truncated") || Has("Premature end") || Has("unexpected end") || Has("Damaged"))
        {
            return T("压缩包不完整，可能没下载完");
        }

        return string.Equals(suffix, ".rar", StringComparison.OrdinalIgnoreCase) ? T("压缩包可能坏了，或者加了密码（RAR 的密码这里解不开）") : T("压缩包可能坏了");
    }
}
