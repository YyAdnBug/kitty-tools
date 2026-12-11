// 插件「资源管理器右键」（PLAN-v33，照 mac 访达右键 FinderMenu/FinderMenuItem.swift、KittyToolsFinder/FinderMenu.swift、FinderLink.swift：
// 1407f417 起）的纯函数，单测锁住（ExplorerMenuTests）。执行层（写注册表、单实例收请求、拷贝 / 移动 / 压缩解压）在 App 的 ExplorerMenu/。
// - 菜单是经典右键菜单里的静态动词（mac 是访达扩展画的）：HKCU\Software\Classes 下 *\shell（文件）、Directory\shell（文件夹）、
//   Directory\Background\shell（文件夹空白处）各一个级联子菜单「Kitty Tools」（MUIVerb + 空的 SubCommands + 下面一层 shell，
//   「压缩为」再套一层）。Windows 11 上它们在「显示更多选项」（Shift + F10）里；新菜单要打包签名，先不做（PLAN-v33 §2）。
// - 点了跑「KittyTools.exe --explorer 动作 "%1"」（空白处 "%V"）。选了几样时资源管理器给每一样起一个进程（命令行动词没有一次交几样的写法），
//   都转给在跑的那一个、攒 0.3 秒合成一批（App 的 ExplorerMenuHost）；MultiSelectModel = Player：一次最多 100 样（系统给命令行动词的上限），
//   不写的话超过 15 样菜单就没了。
// - 哪几项出现跟着设置（键同 mac FinderMenuItem：finderMenu<名字>，默认值同 mac）；压缩格式跟着这台电脑的 tar 能写什么（TarArchives）。
// - 每一项三选一：放第一层 / 收进「Kitty Tools ▸」/ 不显示（PLAN-v45，mac 2026-12-09「访达右键下一版」9aa606bc）：显示不显示还是 finderMenu<名字>，
//   放不放第一层另一个键 finderMenuTop<名字>（默认值同 mac defaultTop），两个都和 mac 同步。第一层的每一项是三处 shell 下自己的一个静态动词
//   （键名「<verb>_a…」「<verb>_b…」，按类型才出的 a 排最前），收进去的照旧在级联「<verb>_z」里、末尾一项「自定菜单…」；资源管理器按键名排。
//   设置页的菜单预览按 Preview 排（同 Layout 一个排法），每一行在哪种右键里出看 Appears。
namespace KittyTools.Core;

/// <summary>
/// 右键里的每一项（mac FinderMenuItem 里 Windows 有的那几项；键拼进设置名，不能改）。后三项 2026-12-09 加（PLAN-v45）：
/// 复制到从「移动到」（Transfer）拆出来，图片的翻译图中文字、钉到屏幕。
/// </summary>
public enum ExplorerItem
{
    NewFile,
    CopyPath,
    CopyName,
    CopyText,
    /// <summary>移动到（0.6.0 之前的写法也管复制到）。</summary>
    Transfer,
    Compress,
    Extract,
    CopyTo,
    TranslateText,
    Pin,
}

/// <summary>一项放哪（mac FinderMenuItem.Placement）。</summary>
public enum ExplorerPlacement
{
    Top,
    Group,
    Off,
}

/// <summary>设置页的菜单预览右键的是什么（mac FinderMenuItem.Target）。</summary>
public enum ExplorerTarget
{
    File,
    Image,
    Archive,
    Blank,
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
    public const string TranslateText = "translate-text";
    public const string Pin = "pin";

    /// <summary>「Kitty Tools ▸」末尾的「自定菜单…」：打开 设置 › 资源管理器右键（mac do=settings）。</summary>
    public const string Customize = "settings";

    /// <summary>认得的动作（命令行、管道里的第二段）。</summary>
    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        CopyPath, CopyName, CopyText, MoveTo, CopyTo, Zip, TarGz, SevenZip, CompressMore, ExtractHere, ExtractTo, NewText,
        TranslateText, Pin, Customize,
    };

    /// <summary>「钉到屏幕」一次最多钉几张（同 mac FinderMenuItem.maxPins）。</summary>
    public const int MaxPins = 5;

    /// <summary>设置页里一项一行的顺序（同 mac FinderMenuTab.rows 里 Windows 有的那几项），也是菜单里的顺序。</summary>
    public static readonly IReadOnlyList<ExplorerItem> Rows = new[]
    {
        ExplorerItem.NewFile, ExplorerItem.CopyPath, ExplorerItem.CopyName, ExplorerItem.CopyText, ExplorerItem.TranslateText, ExplorerItem.Pin,
        ExplorerItem.Transfer, ExplorerItem.CopyTo, ExplorerItem.Compress, ExplorerItem.Extract,
    };

    /// <summary>一次最多这么多样（同 mac maxFiles；命令行动词本来一次只给 100 样）。</summary>
    public const int MaxItems = 2000;

    /// <summary>攒一批等多久：上一个进程转来之后这么久没有新的，就当这一批齐了。</summary>
    public const int BatchMilliseconds = 300;

    /// <summary>设置名里的那一段（mac FinderMenuItem.rawValue，偏好键 finderMenu + 它）。</summary>
    public static string Key(ExplorerItem item) => item.ToString();

    /// <summary>mac 偏好键（同步、导出用）。</summary>
    public static string MacKey(ExplorerItem item) => "finderMenu" + Key(item);

    /// <summary>mac 偏好键「放不放第一层」（finderMenuTop&lt;名字&gt;，同步、导出用）。</summary>
    public static string TopKey(ExplorerItem item) => "finderMenuTop" + Key(item);

    /// <summary>
    /// 没存过时放不放第一层（同 mac defaultTop，12-09 A2）：按类型才出的几项和新建文件、拷贝路径、移动到、压缩为在第一层，其余收进去。
    /// 显示不显示没存过时都是显示（mac defaultOn 里关着的那几项 Windows 没有）。
    /// </summary>
    public static bool DefaultTop(ExplorerItem item) => item is ExplorerItem.NewFile or ExplorerItem.CopyPath or ExplorerItem.CopyText
        or ExplorerItem.Transfer or ExplorerItem.Compress or ExplorerItem.Extract;

    /// <summary>按类型才出、放第一层时排在最前面的（同 mac isTypeSpecific）。</summary>
    public static bool IsTypeSpecific(ExplorerItem item)
        => item is ExplorerItem.Extract or ExplorerItem.CopyText or ExplorerItem.TranslateText or ExplorerItem.Pin;

    /// <summary>两个开关拼成三选一（同 mac placement()：关着就是不显示，开着看放不放第一层）。</summary>
    public static ExplorerPlacement Placement(bool on, bool top) => !on ? ExplorerPlacement.Off : top ? ExplorerPlacement.Top : ExplorerPlacement.Group;

    /// <summary>设置里那一行：就是菜单里的叫法（同 mac FinderMenuItem.title，换成 Windows 上的说法）。</summary>
    public static string Title(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => T("新建文本文件"),
        ExplorerItem.CopyPath => T("拷贝路径"),
        ExplorerItem.CopyName => T("拷贝名称"),
        ExplorerItem.CopyText => T("拷贝图中文字"),
        ExplorerItem.TranslateText => T("翻译图中文字"),
        ExplorerItem.Pin => T("钉到屏幕"),
        ExplorerItem.Transfer => T("移动到…"),
        ExplorerItem.CopyTo => T("复制到…"),
        ExplorerItem.Compress => T("压缩为"),
        _ => T("解压到这里、解压到…"),
    };

    /// <summary>菜单里这一项的几行字（解压是两行；压缩为下面还有一层，预览画成带 › 的一行）。</summary>
    public static IReadOnlyList<string> MenuLabels(ExplorerItem item) => item == ExplorerItem.Extract
        ? new[] { T("解压到这里"), T("解压到…") }
        : new[] { Title(item) };

    /// <summary>行尾 ⓘ 里的说明（同 mac FinderMenuItem.info：做法、规则；在哪右键看上面的预览）。</summary>
    public static string Info(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => T("建一个空的「文本文件.txt」，在资源管理器里选中它、直接改名；重名的自动加「 (2)」。"),
        ExplorerItem.CopyPath => T("完整路径、不加引号，选了几个就一行一个，空白处是这个文件夹的路径。拷好后底部提示说一声，剪贴板历史里也有。"),
        ExplorerItem.CopyName => T("带扩展名，几样就一行一个。"),
        ExplorerItem.CopyText => T("只在选中的是图片时出现；有二维码就拷它的内容。"),
        ExplorerItem.TranslateText => T("只在选中一张图时出现：认出图里的字，在翻译浮窗里出译文；认出的原文也记进剪贴板历史。"),
        ExplorerItem.Pin => T("只在选中的是图片时出现：钉在鼠标所在屏幕的中央，几张依次错开，一次最多 {0} 张。", MaxPins),
        ExplorerItem.Transfer or ExplorerItem.CopyTo => T("先选一个文件夹（U 盘、移动硬盘在「此电脑」下面）。不会覆盖：重名的自动加「 (2)」；搬得久时底部提示显示进度、能停下，做完能撤销：移动的挪回原处，复制的把复制出来的移到回收站。资源管理器的 Ctrl + Z 撤不回这里做的。"),
        ExplorerItem.Compress => T("交给 Windows 自带的 tar：一键打成 ZIP、TAR.GZ（这台电脑的 tar 认 7Z 时还有 7Z），「其他格式和选项…」里还有别的格式和压缩级别。压缩包放在旁边，重名的自动加「 (2)」；zip 里的中文名到别的系统上解开也不乱码，也不夹带 Mac 的隐藏文件。压缩包不能设密码（系统自带的 tar 做不到）。"),
        _ => T("只在选中的是这台电脑的 tar 能解的压缩包时出现，带密码的 zip 先问密码。只有一样东西就放在包旁边，几样就放进和包同名的文件夹；「解压到…」自己选放在哪。网上下载来的包，解出来的文件照样带着「来自网络」的标记。"),
    };

    /// <summary>
    /// 右键 target 时有没有这一项（同 mac appears，和 Layout 写进注册表的一致）。和 mac 不一样的一处：选中压缩包时「压缩为」照样出
    /// （静态菜单按扩展名只能「只在这些上出」，写不出「这些上不出」；PLAN-v45 §2）。
    /// </summary>
    public static bool Appears(ExplorerItem item, ExplorerTarget target) => item switch
    {
        ExplorerItem.CopyPath => true,
        ExplorerItem.NewFile => target == ExplorerTarget.Blank,
        ExplorerItem.CopyText or ExplorerItem.TranslateText or ExplorerItem.Pin => target == ExplorerTarget.Image,
        ExplorerItem.Extract => target == ExplorerTarget.Archive,
        _ => target != ExplorerTarget.Blank,
    };

    /// <summary>右键 target 时没有这一项的话，它什么时候才有（设置页那一行变灰时写在名字后面，同 mac absence）；有就是 null。</summary>
    public static string? Absence(ExplorerItem item, ExplorerTarget target) => Appears(item, target) ? null : item switch
    {
        ExplorerItem.NewFile => T("空白处才有"),
        ExplorerItem.CopyText or ExplorerItem.TranslateText or ExplorerItem.Pin => T("图片才有"),
        ExplorerItem.Extract => T("压缩包才有"),
        _ => T("选中东西时才有"),
    };

    /// <summary>
    /// 设置页的菜单预览：右键 target 时第一层的几项（按类型才出的排最前）和收进「Kitty Tools ▸」的几项（同 mac layout，和 Layout 一个排法）。
    /// placement 是每一项现在放哪（功能关着的、tar 没有的由调用方给 Off）。
    /// </summary>
    public static (IReadOnlyList<ExplorerItem> Top, IReadOnlyList<ExplorerItem> Group) Preview(
        ExplorerTarget target, Func<ExplorerItem, ExplorerPlacement> placement)
    {
        var typed = new List<ExplorerItem>();
        var top = new List<ExplorerItem>();
        var group = new List<ExplorerItem>();
        foreach (var item in Rows.Where(item => Appears(item, target)))
        {
            switch (placement(item))
            {
                case ExplorerPlacement.Top when IsTypeSpecific(item):
                    typed.Add(item);
                    break;
                case ExplorerPlacement.Top:
                    top.Add(item);
                    break;
                case ExplorerPlacement.Group:
                    group.Add(item);
                    break;
            }
        }

        return (typed.Concat(top).ToList(), group);
    }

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
    /// 整个菜单要写的键（App 先删掉三处我们的动词再按这个写；一项都没有的那一处不写）。verb 是键名的开头（RunValueName：Dev 版另一套），
    /// title 是「Kitty Tools」那一行，exe 是 KittyTools.exe 的完整路径，placement 是每一项放哪（功能关着、tar 没有的给 Off），
    /// sevenZip：这台电脑的 tar 写得了 7z，extractable：「解压」出现在哪些扩展名上（最后一段，.tar.gz 算 .gz；TarArchives.ExtractExtensions），
    /// icons：第一层的每一项和「Kitty Tools ▸」带不带图标（mac finderMenuIcons，issue #85）。
    /// 第一层的键名「verb_a…」（按类型才出的）「verb_b…」，级联「verb_z」：资源管理器按键名排，按类型才出的在最前、「Kitty Tools ▸」在最后；
    /// 级联里的子项键名带两位序号。
    /// </summary>
    public static IReadOnlyList<MenuKey> Layout(
        string verb, string title, string exe, Func<ExplorerItem, ExplorerPlacement> placement, bool sevenZip, IReadOnlyList<string> extractable,
        bool icons = true)
    {
        var keys = new List<MenuKey>();
        foreach (var context in Enum.GetValues<Context>())
        {
            var shell = ShellKey(context);
            var placeholder = context == Context.Background ? "%V" : "%1";
            var entries = Entries(context, sevenZip, extractable);
            // 按类型才出的排最前（同 Preview）；OrderBy 是稳定的，同一档里照 Rows 的顺序
            var top = entries.Where(entry => placement(entry.Item) == ExplorerPlacement.Top)
                .OrderBy(entry => IsTypeSpecific(entry.Item) ? 0 : 1).ToList();
            var group = entries.Where(entry => placement(entry.Item) == ExplorerPlacement.Group).ToList();
            foreach (var entry in top)
            {
                AddEntry(keys, shell + @"\" + verb + "_" + (IsTypeSpecific(entry.Item) ? "a" : "b") + entry.Name, entry, exe, placeholder, icons);
            }

            if (group.Count == 0)
            {
                continue;
            }

            var root = GroupKey(context, verb);
            var rootValues = new Dictionary<string, string>
            {
                ["MUIVerb"] = title,
                ["SubCommands"] = string.Empty,
                ["MultiSelectModel"] = "Player",
            };
            if (icons)
            {
                rootValues["Icon"] = exe + ",0";
            }

            keys.Add(new MenuKey(root, rootValues));
            foreach (var entry in group)
            {
                AddEntry(keys, root + @"\shell\" + entry.Name, entry, exe, placeholder, icons: false);
            }

            // 「自定菜单…」：收进去的那一组最后一项，打开 设置 › 资源管理器右键（同 mac 12-09 A4）
            AddEntry(keys, root + @"\shell\99settings",
                new Entry(ExplorerItem.CopyPath, "99settings", T("自定菜单…"), Customize, null, false, null), exe, placeholder, icons: false);
        }

        return keys;
    }

    /// <summary>「Kitty Tools ▸」级联的键（相对 HKCU\Software\Classes）。</summary>
    public static string GroupKey(Context context, string verb) => ShellKey(context) + @"\" + verb + "_z";

    /// <summary>
    /// 这个 shell 子键是不是我们写的（App 删菜单时逐个看三处 shell 下的子键）：「verb」本身（0.6.0 之前全收在它下面）和「verb_」开头的。
    /// Dev 版的 verb 是「KittyTools.Dev」，和正式版的「KittyTools_…」互不认。
    /// </summary>
    public static bool IsOurs(string subKey, string verb)
        => string.Equals(subKey, verb, StringComparison.OrdinalIgnoreCase) || subKey.StartsWith(verb + "_", StringComparison.OrdinalIgnoreCase);

    /// <summary>一项的命令行：exe 套引号，路径套引号（"%1" / "%V"，learn.microsoft.com 写明要引号）。</summary>
    public static string Command(string exe, string action, string placeholder) => $"\"{exe}\" --explorer {action} \"{placeholder}\"";

    /// <summary>
    /// 只在这些扩展名上出现（AppliesTo，高级查询语法：System.FileExtension:=".png" OR …）。
    /// ponytail: 级联子菜单里的 AppliesTo 管不管用 learn.microsoft.com 没写；不管用时这一项一直在，点了 App 说「不是图片 / 不是压缩包」。
    /// </summary>
    public static string AppliesTo(IEnumerable<string> extensions)
        => string.Join(" OR ", extensions.Select(extension => $"System.FileExtension:=\"{extension}\""));

    private sealed record Entry(
        ExplorerItem Item, string Name, string Text, string Action, string? AppliesTo, bool Single, List<(string Name, string Text, string Action)>? Children);

    private static void AddEntry(List<MenuKey> keys, string key, Entry entry, string exe, string placeholder, bool icons)
    {
        var values = new Dictionary<string, string>
        {
            ["MUIVerb"] = entry.Text,
            // 只选一张图时才出（翻译图中文字，同 mac「只翻第一张」）；别的一次最多 100 样
            ["MultiSelectModel"] = entry.Single ? "Single" : "Player",
        };
        if (entry.AppliesTo is not null)
        {
            values["AppliesTo"] = entry.AppliesTo;
        }

        if (icons)
        {
            values["Icon"] = exe + ",0";
        }

        if (entry.Children is null)
        {
            keys.Add(new MenuKey(key, values));
            keys.Add(new MenuKey(key + @"\command", new Dictionary<string, string> { [string.Empty] = Command(exe, entry.Action, placeholder) }));
            return;
        }

        values["SubCommands"] = string.Empty;
        keys.Add(new MenuKey(key, values));
        foreach (var (childName, childText, childAction) in entry.Children)
        {
            keys.Add(new MenuKey(key + @"\shell\" + childName, new Dictionary<string, string> { ["MUIVerb"] = childText, ["MultiSelectModel"] = "Player" }));
            keys.Add(new MenuKey(key + @"\shell\" + childName + @"\command",
                new Dictionary<string, string> { [string.Empty] = Command(exe, childAction, placeholder) }));
        }
    }

    /// <summary>这一处（文件、文件夹、空白处）能有的每一项，按菜单里的顺序（Rows）；放哪由 Layout 分。</summary>
    private static List<Entry> Entries(Context context, bool sevenZip, IReadOnlyList<string> extractable)
    {
        var list = new List<Entry>();
        if (context == Context.Background)
        {
            list.Add(new Entry(ExplorerItem.NewFile, "01newText", T("新建文本文件"), NewText, null, false, null));
            list.Add(new Entry(ExplorerItem.CopyPath, "02copyPath", T("拷贝路径"), CopyPath, null, false, null));
            return list;
        }

        var files = context == Context.Files;
        list.Add(new Entry(ExplorerItem.CopyPath, "02copyPath", T("拷贝路径"), CopyPath, null, false, null));
        list.Add(new Entry(ExplorerItem.CopyName, "03copyName", T("拷贝名称"), CopyName, null, false, null));
        if (files)
        {
            var images = AppliesTo(ImageExtensions);
            list.Add(new Entry(ExplorerItem.CopyText, "04copyText", T("拷贝图中文字"), CopyText, images, false, null));
            list.Add(new Entry(ExplorerItem.TranslateText, "05translateText", T("翻译图中文字"), TranslateText, images, true, null));
            list.Add(new Entry(ExplorerItem.Pin, "06pin", T("钉到屏幕"), Pin, images, false, null));
        }

        list.Add(new Entry(ExplorerItem.Transfer, "07moveTo", T("移动到…"), MoveTo, null, false, null));
        list.Add(new Entry(ExplorerItem.CopyTo, "08copyTo", T("复制到…"), CopyTo, null, false, null));

        // 「压缩为」：Windows 自己的「压缩为 ZIP 文件」在同一个菜单里，叫法同 mac（几样一个名字的格式）
        var formats = new List<(string, string, string)> { ("01zip", "ZIP", Zip), ("02targz", "TAR.GZ", TarGz) };
        if (sevenZip)
        {
            formats.Add(("03sevenzip", "7Z", SevenZip));
        }

        formats.Add(("09more", T("其他格式和选项…"), CompressMore));
        list.Add(new Entry(ExplorerItem.Compress, "09compress", T("压缩为"), string.Empty, null, false, formats));

        if (files && extractable.Count > 0)
        {
            var applies = AppliesTo(extractable);
            list.Add(new Entry(ExplorerItem.Extract, "10extractHere", T("解压到这里"), ExtractHere, applies, false, null));
            list.Add(new Entry(ExplorerItem.Extract, "11extractTo", T("解压到…"), ExtractTo, applies, false, null));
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
