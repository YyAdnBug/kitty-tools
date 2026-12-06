// 插件「资源管理器右键」（PLAN-v33，照 mac 访达右键 FinderMenu/FinderMenuItem.swift、KittyToolsFinder/FinderMenu.swift、FinderLink.swift：
// 1407f417 起）的纯函数，单测锁住（ExplorerMenuTests）。执行层（写注册表、单实例收请求、拷贝 / 移动 / 压缩解压）在 App 的 ExplorerMenu/。
// - 菜单是经典右键菜单里的静态动词（mac 是访达扩展画的）：HKCU\Software\Classes 下 *\shell（文件）、Directory\shell（文件夹）、
//   Directory\Background\shell（文件夹空白处）各一个级联子菜单「Kitty Tools」（MUIVerb + 空的 SubCommands + 下面一层 shell，
//   「压缩为」再套一层）。Windows 11 上它们在「显示更多选项」（Shift + F10）里；新菜单要打包签名，先不做（PLAN-v33 §2）。
// - 点了跑「KittyTools.exe --explorer 动作 "%1"」（空白处 "%V"）。选了几样时资源管理器给每一样起一个进程（命令行动词没有一次交几样的写法），
//   都转给在跑的那一个、攒 0.3 秒合成一批（App 的 ExplorerMenuHost）；MultiSelectModel = Player：一次最多 100 样（系统给命令行动词的上限），
//   不写的话超过 15 样菜单就没了。
// - 哪几项出现跟着设置（键同 mac FinderMenuItem：finderMenu<名字>，默认值同 mac）；压缩格式跟着这台电脑的 tar 能写什么（TarArchives）。
namespace KittyTools.Core;

/// <summary>右键里能单独关掉的每一项（mac FinderMenuItem 里 Windows 有的那几项；键拼进设置名，不能改）。</summary>
public enum ExplorerItem
{
    NewFile,
    CopyPath,
    CopyName,
    CopyText,
    Transfer,
    Compress,
    Extract,
}

/// <summary>一个注册表键：相对 HKCU\Software\Classes 的路径，和要写的值（"" 是默认值）。</summary>
public sealed record MenuKey(string Path, IReadOnlyDictionary<string, string> Values);

/// <summary>右键交过来的一次：动作和路径（一个进程一样；App 攒成一批）。</summary>
public sealed record ExplorerRequest(string Action, IReadOnlyList<string> Paths)
{
    /// <summary>单实例管道里第一行（App SingleInstance 认它，后面一行动作、每行一个路径）。</summary>
    public const string PipeCommand = "explorer";

    /// <summary>KittyTools.exe --explorer 动作 路径：不是这个写法、动作不认得、路径不像 Windows 的完整路径给 null。</summary>
    public static ExplorerRequest? Parse(IReadOnlyList<string> args)
    {
        var at = -1;
        for (var index = 0; index < args.Count; index++)
        {
            if (string.Equals(args[index], "--explorer", StringComparison.OrdinalIgnoreCase))
            {
                at = index;
                break;
            }
        }

        if (at < 0 || at + 2 >= args.Count || !ExplorerMenuRules.Actions.Contains(args[at + 1]))
        {
            return null;
        }

        var path = CleanPath(args[at + 2]);
        return path is null ? null : new ExplorerRequest(args[at + 1], new[] { path });
    }

    /// <summary>管道里的几行：explorer、动作、每行一个路径（路径里不会有换行：Windows 的文件名不许有控制字符）。</summary>
    public string Encode() => string.Join('\n', new[] { PipeCommand, Action }.Concat(Paths));

    /// <summary>管道里读到的几行（第一行 explorer 已经认过）：动作、路径。不对给 null。</summary>
    public static ExplorerRequest? Decode(IReadOnlyList<string> lines)
    {
        if (lines.Count < 2 || !ExplorerMenuRules.Actions.Contains(lines[0]))
        {
            return null;
        }

        var paths = lines.Skip(1).Select(CleanPath).OfType<string>().Take(ExplorerMenuRules.MaxItems).ToList();
        return paths.Count == 0 ? null : new ExplorerRequest(lines[0], paths);
    }

    /// <summary>
    /// 资源管理器交过来的路径收拾一下：盘根的空白处 "%V" 是「C:\」，套上引号后结尾的「\"」被命令行当成转义的引号，进来的是「C:"」——换回「C:\」。
    /// 只认 X:\… 和 \\服务器\… 这两种完整路径（相对路径、空的不认）。
    /// </summary>
    public static string? CleanPath(string raw)
    {
        var path = raw.Trim();
        if (path.EndsWith('"'))
        {
            path = path[..^1] + "\\";
        }

        var drive = path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/';
        var unc = path.Length > 2 && path.StartsWith(@"\\", StringComparison.Ordinal) && path[2] is not '\\' and not '?' and not '.';
        return (drive || unc) && path.IndexOfAny(new[] { '\n', '\r', '\0', '"' }) < 0 ? path : null;
    }
}

public static class ExplorerMenuRules
{
    public const string CopyPath = "copy-path";
    public const string CopyName = "copy-name";
    public const string CopyText = "copy-text";
    public const string MoveTo = "move-to";
    public const string CopyTo = "copy-to";
    public const string Zip = "zip";
    public const string TarGz = "tar.gz";
    public const string SevenZip = "7z";
    public const string CompressMore = "compress-more";
    public const string ExtractHere = "extract-here";
    public const string ExtractTo = "extract-to";
    public const string NewText = "new-text";

    /// <summary>认得的动作（命令行、管道里的第二段）。</summary>
    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        CopyPath, CopyName, CopyText, MoveTo, CopyTo, Zip, TarGz, SevenZip, CompressMore, ExtractHere, ExtractTo, NewText,
    };

    /// <summary>一次最多这么多样（同 mac maxFiles；命令行动词本来一次只给 100 样）。</summary>
    public const int MaxItems = 2000;

    /// <summary>攒一批等多久：上一个进程转来之后这么久没有新的，就当这一批齐了。</summary>
    public const int BatchMilliseconds = 300;

    /// <summary>设置名里的那一段（mac FinderMenuItem.rawValue，偏好键 finderMenu + 它）。</summary>
    public static string Key(ExplorerItem item) => item.ToString();

    /// <summary>mac 偏好键（同步、导出用）。</summary>
    public static string MacKey(ExplorerItem item) => "finderMenu" + Key(item);

    /// <summary>设置里那一行（同 mac FinderMenuItem.title，换成 Windows 上的叫法）。</summary>
    public static string Title(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => T("显示「新建文本文件」"),
        ExplorerItem.CopyPath => T("显示「拷贝路径」"),
        ExplorerItem.CopyName => T("显示「拷贝名称」"),
        ExplorerItem.CopyText => T("显示「拷贝图中文字」"),
        ExplorerItem.Transfer => T("显示「移动到…」「复制到…」"),
        ExplorerItem.Compress => T("显示「压缩为」"),
        _ => T("显示「解压到这里」「解压到…」"),
    };

    /// <summary>设置里那一行的小字：在哪右键（同 mac FinderMenuItem.detail）。</summary>
    public static string Detail(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => T("文件夹窗口的空白处右键：建一个空的文本文件，接着就能改名"),
        ExplorerItem.CopyPath => T("右键文件、文件夹，或者文件夹窗口的空白处；几样就一行一个，不加引号"),
        ExplorerItem.CopyName => T("右键文件、文件夹；几样就一行一个，带扩展名"),
        ExplorerItem.CopyText => T("右键图片：认出图里的字拷进剪贴板，有二维码就拷它的内容；只在选中的是图片时出现"),
        ExplorerItem.Transfer => T("右键文件、文件夹：选一个文件夹，移过去或复制一份过去"),
        ExplorerItem.Compress => T("右键文件、文件夹：一键打成 ZIP、TAR.GZ（这台电脑的 tar 认 7Z 时还有 7Z）；「其他格式和选项…」里还有别的格式和压缩级别"),
        _ => T("右键 zip、tar.gz 这类压缩包（这台电脑的 tar 能解的那些）；带密码的 zip 会问密码"),
    };

    /// <summary>出现在哪儿：文件、文件夹、文件夹空白处。</summary>
    public enum Context
    {
        Files,
        Folders,
        Background,
    }

    /// <summary>三处在 HKCU\Software\Classes 下的 shell 键。</summary>
    public static string ShellKey(Context context) => context switch
    {
        Context.Files => @"*\shell",
        Context.Folders => @"Directory\shell",
        _ => @"Directory\Background\shell",
    };

    /// <summary>认得出能识字的图片（WIC 解得开的；HEIC、WebP 要装了系统的扩展才解得开）。</summary>
    public static readonly IReadOnlyList<string> ImageExtensions = new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic" };

    /// <summary>
    /// 整个菜单要写的键（App 先删掉三处的 verb 再按这个写；空了的那一处不写）。verb 是键名（RunValueName：Dev 版另一套），
    /// title 是「Kitty Tools」那一行，exe 是 KittyTools.exe 的完整路径，sevenZip：这台电脑的 tar 写得了 7z，
    /// extractable：「解压」出现在哪些扩展名上（最后一段，.tar.gz 算 .gz；TarArchives.ExtractExtensions）。
    /// 子项的键名带两位序号：资源管理器按键名排。
    /// </summary>
    public static IReadOnlyList<MenuKey> Layout(
        string verb, string title, string exe, ISet<ExplorerItem> on, bool sevenZip, IReadOnlyList<string> extractable)
    {
        var keys = new List<MenuKey>();
        foreach (var context in Enum.GetValues<Context>())
        {
            var entries = Entries(context, on, sevenZip, extractable);
            if (entries.Count == 0)
            {
                continue;
            }

            var root = ShellKey(context) + @"\" + verb;
            keys.Add(new MenuKey(root, new Dictionary<string, string>
            {
                ["MUIVerb"] = title,
                ["Icon"] = exe + ",0",
                ["SubCommands"] = string.Empty,
                ["MultiSelectModel"] = "Player",
            }));
            var placeholder = context == Context.Background ? "%V" : "%1";
            foreach (var (name, text, action, appliesTo, children) in entries)
            {
                var key = root + @"\shell\" + name;
                if (children is null)
                {
                    keys.Add(new MenuKey(key, Values(text, appliesTo)));
                    keys.Add(new MenuKey(key + @"\command", new Dictionary<string, string> { [string.Empty] = Command(exe, action, placeholder) }));
                    continue;
                }

                var parent = Values(text, appliesTo);
                parent["SubCommands"] = string.Empty;
                keys.Add(new MenuKey(key, parent));
                foreach (var (childName, childText, childAction) in children)
                {
                    keys.Add(new MenuKey(key + @"\shell\" + childName, Values(childText, null)));
                    keys.Add(new MenuKey(key + @"\shell\" + childName + @"\command",
                        new Dictionary<string, string> { [string.Empty] = Command(exe, childAction, placeholder) }));
                }
            }
        }

        return keys;
    }

    /// <summary>一项的命令行：exe 套引号，路径套引号（"%1" / "%V"，learn.microsoft.com 写明要引号）。</summary>
    public static string Command(string exe, string action, string placeholder) => $"\"{exe}\" --explorer {action} \"{placeholder}\"";

    /// <summary>
    /// 只在这些扩展名上出现（AppliesTo，高级查询语法：System.FileExtension:=".png" OR …）。
    /// ponytail: 级联子菜单里的 AppliesTo 管不管用 learn.microsoft.com 没写；不管用时这一项一直在，点了 App 说「不是图片 / 不是压缩包」。
    /// </summary>
    public static string AppliesTo(IEnumerable<string> extensions)
        => string.Join(" OR ", extensions.Select(extension => $"System.FileExtension:=\"{extension}\""));

    private static Dictionary<string, string> Values(string text, string? appliesTo)
    {
        var values = new Dictionary<string, string> { ["MUIVerb"] = text, ["MultiSelectModel"] = "Player" };
        if (appliesTo is not null)
        {
            values["AppliesTo"] = appliesTo;
        }

        return values;
    }

    private static List<(string Name, string Text, string Action, string? AppliesTo, List<(string, string, string)>? Children)> Entries(
        Context context, ISet<ExplorerItem> on, bool sevenZip, IReadOnlyList<string> extractable)
    {
        var list = new List<(string, string, string, string?, List<(string, string, string)>?)>();
        if (context == Context.Background)
        {
            if (on.Contains(ExplorerItem.NewFile))
            {
                list.Add(("01newText", T("新建文本文件"), NewText, null, null));
            }

            if (on.Contains(ExplorerItem.CopyPath))
            {
                list.Add(("02copyPath", T("拷贝路径"), CopyPath, null, null));
            }

            return list;
        }

        var files = context == Context.Files;
        if (on.Contains(ExplorerItem.CopyPath))
        {
            list.Add(("02copyPath", T("拷贝路径"), CopyPath, null, null));
        }

        if (on.Contains(ExplorerItem.CopyName))
        {
            list.Add(("03copyName", T("拷贝名称"), CopyName, null, null));
        }

        if (files && on.Contains(ExplorerItem.CopyText))
        {
            list.Add(("04copyText", T("拷贝图中文字"), CopyText, AppliesTo(ImageExtensions), null));
        }

        if (on.Contains(ExplorerItem.Transfer))
        {
            list.Add(("05moveTo", T("移动到…"), MoveTo, null, null));
            list.Add(("06copyTo", T("复制到…"), CopyTo, null, null));
        }

        if (on.Contains(ExplorerItem.Compress))
        {
            // 「压缩为」：Windows 自己的「压缩为 ZIP 文件」在同一个菜单里，叫法同 mac（几样一个名字的格式）
            var formats = new List<(string, string, string)> { ("01zip", "ZIP", Zip), ("02targz", "TAR.GZ", TarGz) };
            if (sevenZip)
            {
                formats.Add(("03sevenzip", "7Z", SevenZip));
            }

            formats.Add(("09more", T("其他格式和选项…"), CompressMore));
            list.Add(("07compress", T("压缩为"), string.Empty, null, formats));
        }

        if (files && on.Contains(ExplorerItem.Extract) && extractable.Count > 0)
        {
            var applies = AppliesTo(extractable);
            list.Add(("08extractHere", T("解压到这里"), ExtractHere, applies, null));
            list.Add(("09extractTo", T("解压到…"), ExtractTo, applies, null));
        }

        return list;
    }

    /// <summary>「拷贝路径」拷进去的字：一行一个，不加引号（同 mac pathText）。</summary>
    public static string PathText(IEnumerable<string> paths) => string.Join("\r\n", paths);

    /// <summary>「拷贝名称」拷进去的字：一行一个、带扩展名（同 mac nameText）；盘根没有名字，拷它的写法「C:\」。</summary>
    public static string NameText(IEnumerable<string> paths)
        => string.Join("\r\n", paths.Select(path => System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path));

    /// <summary>拷完底部提示的小字：一个是路径，几个是「N 个路径」（同 mac copiedDetail）。</summary>
    public static string CopiedDetail(IReadOnlyList<string> paths, string unit) => paths.Count == 1 ? paths[0] : unit switch
    {
        // 整句带数（英文分单复数，PLAN-v37 E）：unit 只认「路径」「名称」
        "名称" => T("{0} 个名称", paths.Count),
        _ => T("{0} 个路径", paths.Count),
    };

    /// <summary>
    /// 在 folder 里给 name 找一个没人用的名字：Windows 的写法「名字 (2).txt」（资源管理器新建、粘贴重名时这么排；mac 是「名字 2.txt」）。
    /// suffix 是两段的扩展名（「.tar.gz」）时「 (2)」加在它前面（不然成了「名字.tar (2).gz」，再解压就不认了）；文件夹没有扩展名。
    /// taken 认不认大小写由调用方定（NTFS 不分）。
    /// </summary>
    public static string FreeName(string name, Func<string, bool> taken, string? suffix = null, bool folder = false)
    {
        if (!taken(name))
        {
            return name;
        }

        var extension = folder ? string.Empty
            : suffix is { Length: > 0 } && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && name.Length > suffix.Length ? name[^suffix.Length..]
            : System.IO.Path.GetExtension(name);
        var stem = name[..^extension.Length];
        for (var number = 2; ; number++)
        {
            var candidate = $"{stem} ({number}){extension}";
            if (!taken(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>新建文本文件叫什么（同 mac NewFile.fileName("txt")：跟建的那一刻的界面语言，「文本文件.txt」「Text File.txt」）。</summary>
    public static string NewTextName => T("文本文件") + ".txt";

    /// <summary>
    /// 能不能把 path 搬进 folder（同 mac FileMoves.movable）：不能是它自己或它下面（不分大小写，末尾的 \ 不算）；移动时本来就在 folder 里的不搬
    /// （复制照样复制一份「 (2)」，同资源管理器在原地复制）。
    /// </summary>
    public static bool Movable(string path, string folder, bool move)
    {
        static string Plain(string value) => value.Replace('/', '\\').TrimEnd('\\');
        var source = Plain(path);
        var destination = Plain(folder);
        if (string.Equals(destination, source, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(source + "\\", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var parent = Plain(System.IO.Path.GetDirectoryName(source) ?? string.Empty);
        return !move || !string.Equals(parent, destination, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>做完那一句（同 mac FileMoves 的刘海岛）：「已移动」「已复制」，小字一样是名字、几样是「N 项」，有没搬的写几样。</summary>
    public static (string Title, string Detail) TransferReport(bool move, IReadOnlyList<string> done, int skipped, int failed)
    {
        // 移动、复制各写整句（英文语序不一样，PLAN-v37 E）
        var notDone = move ? T("{0} 项没能移动", failed) : T("{0} 项没能复制", failed);
        if (done.Count == 0)
        {
            return (move ? T("没有移动") : T("没有复制"),
                failed > 0 ? notDone : skipped > 0 ? T("选中的都已经在那里，或者是那个文件夹自己") : T("选中的东西不在了"));
        }

        var detail = done.Count == 1 ? T("「{0}」", System.IO.Path.GetFileName(done[0])) : T("{0} 项", done.Count);
        if (skipped > 0)
        {
            detail += " · " + T("{0} 项已经在那里", skipped);
        }

        if (failed > 0)
        {
            detail += " · " + notDone;
        }

        return (move ? T("已移动") : T("已复制"), detail);
    }
}
