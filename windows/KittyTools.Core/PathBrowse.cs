// PLAN-v26 L1：启动器的路径模式（同 mac 0.10.1 311fa831、07082ab2，换成 Windows 的写法）。输入以盘符（C:\）、~\、%变量%\、
// \\服务器\共享\ 开头时，直接列出那个文件夹里的东西，顺序同资源管理器按名称排（文件夹在前、数字按大小）；最后一个 \ 后面没打完的那段按名字筛
// （开头对上的在前、名字中间对上的在后）。Tab 进（补成「路径\名字\」）、Shift+Tab 回上一级。
// 列整个文件夹时（PLAN-v69，mac 06eba2ab）：第一行是面包屑（Crumbs，点哪一截去哪一级），隐藏的项（点开头、隐藏属性）排在原位、淡一点，
// 那一行固定在列表上面不跟着滚；往上走时选中来的那一支（Branch，mac 0eed7e1c）；
// 拨眼睛 / Ctrl+Shift+. 收起；系统保护的（隐藏 + 系统属性：desktop.ini、$RECYCLE.BIN，资源管理器打开「隐藏的项目」也不列）没打字时不列。
// 最多 200 行，多的那些最后一行「还有 N 项」（mac PathBrowser.limit / pick）。
// 这里只管字符串和排序，读文件夹在 Launcher/LauncherModel（线程池，网络路径 1 秒没回就不列）。
namespace KittyTools.Core;

public static class PathBrowse
{
    /// <summary>一个文件夹最多列多少项（mac PathBrowser.limit）：再多的接着打名字筛，或者「还有 N 项」那一行 Enter 在资源管理器里看。</summary>
    public const int Limit = 200;

    /// <summary>「还有 N 项」那一行的目标：这个前缀 + 文件夹（Enter 在资源管理器中打开，mac pathOpenPrefix）。</summary>
    public const string OpenPrefix = "path-open:";

    /// <summary>输入拆成：它写的那个文件夹（原样，补全时接着用）、展开后的真实文件夹、最后没打完的那段。不是路径写法返回 null。</summary>
    public readonly record struct Parsed(string Typed, string Folder, string Partial)
    {
        public bool IsNetwork => Folder.StartsWith(@"\\", StringComparison.Ordinal);
    }

    /// <summary>文件夹里的一项。IsSystem：系统保护的（隐藏 + 系统属性），资源管理器平时怎么都不列。Key：折叠好的名字（读的时候算一次）。</summary>
    public readonly record struct Entry(string Name, bool IsFolder, bool IsHidden, bool IsSystem = false)
    {
        public string Key { get; } = LauncherMatch.Fold(Name);
    }

    /// <summary>面包屑的一截：名字，和点它时搜索框里换成什么（以 \ 结尾）。</summary>
    public readonly record struct Crumb(string Name, string Query);

    /// <summary>
    /// 从盘符（网络路径是 \\服务器\共享）到这个文件夹，一级一截；用户文件夹里的写成 ~\…，和自己输的一样（mac crumbs）。
    /// 盘符那一截写「C:」，不画成磁盘符号：Windows 不止一块盘。
    /// </summary>
    public static List<Crumb> Crumbs(string folder, string home)
    {
        var text = folder.TrimEnd('\\');
        var network = text.StartsWith(@"\\", StringComparison.Ordinal);
        var parts = text.TrimStart('\\').Split('\\', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count == 0)
        {
            return new List<Crumb>();
        }

        // \\服务器\共享 是一截：只有服务器名的列不出来
        var root = network && parts.Count > 1 ? 2 : 1;
        var path = (network ? @"\\" : string.Empty) + string.Join('\\', parts.Take(root));
        var crumbs = new List<Crumb> { new(path, Abbreviated(path, home)) };
        foreach (var name in parts.Skip(root))
        {
            path += "\\" + name;
            crumbs.Add(new Crumb(name, Abbreviated(path, home)));
        }

        return crumbs;
    }

    /// <summary>用户文件夹和它里面的写成 ~\…，结尾都带 \。</summary>
    private static string Abbreviated(string path, string home)
    {
        var full = path + "\\";
        var root = home.TrimEnd('\\') + "\\";
        return root.Length > 1 && full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? @"~\" + full[root.Length..] : full;
    }

    /// <summary>斜杠都换成反斜杠；单独一个 ~ 当成 ~\（mac request(for:)）。</summary>
    private static string Normalized(string query)
    {
        var text = query.TrimStart().Replace('/', '\\');
        return text == "~" ? @"~\" : text;
    }

    /// <param name="home">用户文件夹（~ 换成它）。</param>
    /// <param name="variable">%名字% 换成什么；没有这个变量返回 null（那就不是路径）。</param>
    public static Parsed? Parse(string query, string home, Func<string, string?> variable)
    {
        var text = Normalized(query);
        var cut = text.LastIndexOf('\\');
        if (cut < 0 || !LooksLikePath(text))
        {
            return null;
        }

        var typed = text[..(cut + 1)];
        var partial = text[(cut + 1)..];
        string folder;
        if (typed.StartsWith(@"~\", StringComparison.Ordinal))
        {
            folder = home.TrimEnd('\\') + typed[1..];
        }
        else if (typed.StartsWith('%'))
        {
            var close = typed.IndexOf('%', 1);
            if (close < 2 || variable(typed[1..close]) is not { Length: > 0 } value)
            {
                return null;
            }

            folder = value.TrimEnd('\\') + typed[(close + 1)..];
        }
        else
        {
            folder = typed;
        }

        // 「C:\a\\b」这种连着的分隔符并成一个（网络路径开头的两个留着）
        var head = folder.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\" : string.Empty;
        var rest = folder[head.Length..];
        while (rest.Contains(@"\\", StringComparison.Ordinal))
        {
            rest = rest.Replace(@"\\", @"\", StringComparison.Ordinal);
        }

        return new Parsed(typed, head + rest, partial);
    }

    /// <summary>盘符（C:\）、~\、%变量%\、\\服务器\共享\ 开头。</summary>
    public static bool LooksLikePath(string text)
    {
        if (text.Length >= 3 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] == '\\')
        {
            return true;
        }

        if (text.StartsWith(@"~\", StringComparison.Ordinal))
        {
            return true;
        }

        if (text.StartsWith('%') && text.IndexOf('%', 1) is var close and > 1 && close + 1 < text.Length && text[close + 1] == '\\')
        {
            return true;
        }

        // \\服务器\共享\：至少到共享那一层才列（只打了服务器名的列不出来）
        return text.StartsWith(@"\\", StringComparison.Ordinal) && text.Length > 2 &&
               text.IndexOf('\\', 2) is var share and > 2 && text.IndexOf('\\', share + 1) > share + 1;
    }

    /// <summary>顺序同资源管理器按名称排：文件夹在前，名字里的数字按大小（第 2 在第 10 前）。</summary>
    public static List<Entry> Sorted(IEnumerable<Entry> entries)
        => entries.OrderBy(entry => entry.IsFolder ? 0 : 1).ThenBy(entry => entry.Name, NaturalOrder.Instance).ToList();

    /// <summary>有没有该算隐藏的项（系统保护的不算）：有才出那只眼睛。</summary>
    public static bool HasHidden(IEnumerable<Entry> entries) => entries.Any(entry => entry.IsHidden && !entry.IsSystem);

    /// <summary>
    /// 列哪些（mac pick，entries 是排好的）：没打字时照原来的顺序，showsHidden 关着就不列隐藏的；打了字先是名字开头对上的（在全部里找），
    /// 再是名字中间对上的（至少两个字、点开头的词只比开头；不带隐藏项，在点开头的文件夹里除外）。给前 Limit 项和一共对上了几项。
    /// </summary>
    public static (List<Entry> Entries, int Total) Pick(IReadOnlyList<Entry> entries, string partial, string folder, bool showsHidden = true)
    {
        var key = LauncherMatch.Fold(partial);
        List<Entry> matched;
        if (key.Length == 0)
        {
            matched = entries.Where(entry => !entry.IsHidden || (showsHidden && !entry.IsSystem)).ToList();
        }
        else
        {
            matched = entries.Where(entry => entry.Key.StartsWith(key, StringComparison.Ordinal)).ToList();
            if (key.Length >= 2 && key[0] != '.')
            {
                var inHidden = folder.Split('\\').Any(part => part.StartsWith('.'));
                matched.AddRange(entries.Where(entry => !entry.Key.StartsWith(key, StringComparison.Ordinal) &&
                                                        entry.Key.Contains(key, StringComparison.Ordinal) && (inHidden || !entry.IsHidden)));
            }
        }

        return (matched.Take(Limit).ToList(), matched.Count);
    }

    /// <summary>写给人看的路径：去掉结尾的 \（盘符的根 C:\ 留着）。</summary>
    public static string Location(string folder)
    {
        var trimmed = folder.TrimEnd('\\');
        return trimmed.Length == 2 && trimmed[1] == ':' ? trimmed + "\\" : trimmed;
    }

    /// <summary>
    /// 没打完的那段正好是这里的一个文件夹（mac folder(named:)）：输入就当是进到它里面（C:\Windows 直接列 Windows 里的）。先比大小写一样的。
    /// </summary>
    public static Entry? FolderNamed(string name, IReadOnlyList<Entry> entries)
    {
        if (name.Length == 0)
        {
            return null;
        }

        foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
        {
            foreach (var entry in entries)
            {
                if (entry.IsFolder && string.Equals(entry.Name, name, comparison))
                {
                    return entry;
                }
            }
        }

        return null;
    }

    /// <summary>名字是不是隐藏项：点开头，或者带隐藏 / 系统属性。</summary>
    public static bool IsHidden(string name, FileAttributes attributes)
        => name.StartsWith('.') || (attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;

    /// <summary>系统保护的：隐藏 + 系统两个属性都带（资源管理器「隐藏受保护的操作系统文件」认的就是它）。</summary>
    public static bool IsProtected(FileAttributes attributes)
        => (attributes & (FileAttributes.Hidden | FileAttributes.System)) == (FileAttributes.Hidden | FileAttributes.System);

    /// <summary>Tab 进：文件夹补成「写的那个文件夹 + 名字\」，文件补成「写的那个文件夹 + 名字」（保留 ~\、%变量%\ 的写法）。</summary>
    public static string Completion(string typed, Entry entry) => typed + entry.Name + (entry.IsFolder ? @"\" : string.Empty);

    /// <summary>
    /// 终端里的写法（L2「复制终端写法的路径」）：PowerShell 的单引号字符串，里面的单引号写两遍；
    /// 单引号里 $、`、空格都不展开。
    /// </summary>
    public static string PowerShellQuoted(string path) => "'" + path.Replace("'", "''", StringComparison.Ordinal) + "'";

    /// <summary>
    /// Backspace 该退一级而不是删字：路径以 \ 结尾（只删掉那个 \ 的话列表不变，等于白按）。「~\」和根照常删字，按住不放能清空（mac goesUpOnDelete）。
    /// </summary>
    public static bool GoesUpOnDelete(string query, string home)
        => Normalized(query) is var text && text.EndsWith('\\') && text != @"~\" && Up(query, home) is not null;

    /// <summary>
    /// 从 to 往上走到 folder（以 \ 结尾）时，来的是里面的哪一项（真实路径）；不是往上走就是 null。手打的大小写可以和盘上的不一样（mac branch）。
    /// </summary>
    public static string? Branch(string to, string folder)
    {
        if (!to.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var name = to[folder.Length..].Split('\\')[0];
        return name.Length == 0 ? null : folder + name;
    }

    /// <summary>
    /// 回上一级（Shift+Tab、Ctrl+↑、路径末尾的 \ 后面按 Backspace）：先去掉没打完的那段；已经是「…\」就去掉最后一层。
    /// ~\ 换成展开的写法往上走（C:\Users\，mac parentQuery）；到了根（C:\、%变量%\、\\服务器\共享\）不再往上，返回 null。
    /// </summary>
    public static string? Up(string query, string home)
    {
        var text = Normalized(query);
        if (text == @"~\")
        {
            text = home.TrimEnd('\\') + "\\";
        }

        if (!LooksLikePath(text))
        {
            return null;
        }

        var cut = text.LastIndexOf('\\');
        if (cut + 1 < text.Length)
        {
            return text[..(cut + 1)];
        }

        var previous = text.LastIndexOf('\\', Math.Max(0, cut - 1));
        if (previous < 0)
        {
            return null;
        }

        var up = text[..(previous + 1)];
        return LooksLikePath(up) && up.Length < text.Length ? up : null;
    }
}
