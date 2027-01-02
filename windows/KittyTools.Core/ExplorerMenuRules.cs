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
// - 块 7 复查（PLAN-v45 §7.1）：每一项带自己那一类颜色的图标（Icon 指 App 画好的 .ico，同 mac 扩展的彩色方块，Tint）；「移动到 ▸」「复制到 ▸」
//   是级联，列桌面、文档、下载、最近选过的 3 个文件夹、插着的 U 盘和外接盘，最后「选择文件夹…」（同 mac transferMenu，TransferTargets）；
//   选中的都是压缩包时不出「压缩为」（AppliesTo 写 NOT）；「Kitty Tools ▸」里的项全只在某些文件上出时，它自己也只在那些文件上出（AnyOf）。
// - PLAN-v69（mac 0.12.1）：自己的脚本（@kitty.finder，issue #126）一个脚本一个动词，什么时候出写成放在哪一处 shell 下 + AppliesTo 扩展名，
//   命令行后面跟脚本的路径（App 只认脚本文件夹里读到的那几个）；空白处的动作是 script-here（没有参数、在那个文件夹里跑）。
//   选中时也能新建（NewBeside）、只认二维码（ScanCode，默认不显示）；快捷方式的「拷贝路径」给原身的（CopiedPathTitle）。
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

    // PLAN-v69 加的三项（mac 2026-12-24、12-31）。只加在最后：名字拼进设置键
    /// <summary>识别二维码：只认码、不识字；默认不显示。</summary>
    ScanCode,
    /// <summary>选中东西时也能新建文本文件：选中一个文件夹建在它里面，别的建在旁边。</summary>
    NewBeside,
    /// <summary>自己的脚本：一个脚本一项，归「启动器」的脚本命令。</summary>
    Scripts,

    // 按住 ⌥ 右键时 mac 换出来的两项（FinderMenu.build 的 option）：注册表里的静态动词看不了修饰键，做成两项自己的、默认不显示。
    // 两个名字只有 Windows 有，不和 mac 同步（InMac）
    /// <summary>拷贝路径（终端写法）：有空格这些的带引号，几个用空格隔开。</summary>
    CopyShellPath,
    /// <summary>拷贝名称（不带扩展名）。</summary>
    CopyStem,
}

/// <summary>右键里的一条脚本（mac FinderScript）：路径、名字、什么时候出（ScriptScope）、图标的键（ExplorerMenuRules.ScriptIcon 或带表情的那个）。</summary>
public sealed record ExplorerScript(string Path, string Title, IReadOnlyList<string> When, string Icon);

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

/// <summary>注册表里查到的一项菜单（诊断包用）：在哪一处、是不是这个程序写的、它和它下面的各条命令行。</summary>
public sealed record MenuEntry(ExplorerMenuRules.Context Place, bool Ours, IReadOnlyList<string> Commands);

/// <summary>
/// 「移动到 ▸」「复制到 ▸」里的一项（同 mac FinderMenu.transferTargets 的一个）：菜单里的名字、送到的文件夹（完整路径，盘根带「\」）、
/// 图标的键（Layout 交给调用方换成注册表里的 Icon 值）。
/// </summary>
public sealed record TransferTarget(string Title, string Path, string Icon);

/// <summary>
/// 右键交过来的一次：动作和路径（一个进程一样；App 攒成一批）。To：「移动到 ▸」「复制到 ▸」里点的那个文件夹（null = 点的是「选择文件夹…」）；
/// 只是交过来的说法，App 做之前再核一遍它是不是菜单里列的那几个（同 mac FinderLink.parse 只认常用文件夹和外接盘）。
/// </summary>
public sealed record ExplorerRequest(string Action, IReadOnlyList<string> Paths, string? To = null)
{
    /// <summary>单实例管道里第一行（App SingleInstance 认它，后面一行动作、有 To 时一行「&gt;文件夹」、每行一个路径）。</summary>
    public const string PipeCommand = "explorer";

    /// <summary>管道里 To 那一行的开头（「&gt;」不会出现在 Windows 的路径里，CleanPath 也不认它开头的行）。</summary>
    private const char ToMark = '>';

    /// <summary>
    /// KittyTools.exe --explorer 动作 路径 [送到的文件夹]：不是这个写法、动作不认得、路径不像 Windows 的完整路径给 null。
    /// 移动到 / 复制到后面多一个文件夹（盘根写成 "E:\\"，解出来是 E:\；有的解法给 E:"，CleanPath 换回来）；在空白处跑自己的脚本是脚本在前、
    /// 文件夹在后（ExplorerMenuRules.Command 写明了为什么）。
    /// </summary>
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
        if (path is null)
        {
            return null;
        }

        string? to = null;
        if (Carries(args[at + 1]) && at + 3 < args.Count)
        {
            // 写了送到哪却认不出来：不当成「选择文件夹…」悄悄弹框
            to = CleanPath(args[at + 3]);
            if (to is null)
            {
                return null;
            }
        }

        return args[at + 1] == ExplorerMenuRules.ScriptHere
            ? to is null ? null : new ExplorerRequest(args[at + 1], new[] { to }, path)
            : new ExplorerRequest(args[at + 1], new[] { path }, to);
    }

    /// <summary>管道里的几行：explorer、动作、（「&gt;文件夹」）、每行一个路径（路径里不会有换行：Windows 的文件名不许有控制字符）。</summary>
    public string Encode() => string.Join('\n',
        new[] { PipeCommand, Action }.Concat(To is null ? Array.Empty<string>() : new[] { ToMark + To }).Concat(Paths));

    /// <summary>管道里读到的几行（第一行 explorer 已经认过）：动作、（送到哪）、路径。不对给 null。</summary>
    public static ExplorerRequest? Decode(IReadOnlyList<string> lines)
    {
        if (lines.Count < 2 || !ExplorerMenuRules.Actions.Contains(lines[0]))
        {
            return null;
        }

        string? to = null;
        var skip = 1;
        if (lines[1].Length > 0 && lines[1][0] == ToMark)
        {
            to = CleanPath(lines[1][1..]);
            if (to is null)
            {
                return null;
            }

            skip = 2;
        }

        var paths = lines.Skip(skip).Select(CleanPath).OfType<string>().Take(ExplorerMenuRules.MaxItems).ToList();
        return paths.Count == 0 ? null : new ExplorerRequest(lines[0], paths, Carries(lines[0]) ? to : null);
    }

    /// <summary>这个动作带不带第二个路径：移动到、复制到是送到哪，自己的脚本是脚本文件。</summary>
    private static bool Carries(string action) => action is ExplorerMenuRules.MoveTo or ExplorerMenuRules.CopyTo
        or ExplorerMenuRules.Script or ExplorerMenuRules.ScriptHere;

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
    public const string ScanCode = "scan-code";
    public const string NewBeside = "new-beside";
    public const string CopyShellPath = "copy-shell-path";
    public const string CopyStem = "copy-stem";

    /// <summary>自己的脚本：选中的东西是参数；ScriptHere 是在空白处点的，没有参数、在那个文件夹里跑。</summary>
    public const string Script = "script";
    public const string ScriptHere = "script-here";

    /// <summary>「Kitty Tools ▸」末尾的「自定菜单…」：打开 设置 › 资源管理器右键（mac do=settings）。</summary>
    public const string Customize = "settings";

    /// <summary>认得的动作（命令行、管道里的第二段）。</summary>
    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        CopyPath, CopyName, CopyText, MoveTo, CopyTo, Zip, TarGz, SevenZip, CompressMore, ExtractHere, ExtractTo, NewText,
        TranslateText, Pin, Customize, ScanCode, NewBeside, Script, ScriptHere, CopyShellPath, CopyStem,
    };

    /// <summary>「钉到屏幕」一次最多钉几张（同 mac FinderMenuItem.maxPins）。</summary>
    public const int MaxPins = 5;

    /// <summary>设置页里一项一行的顺序（同 mac FinderMenuTab.rows 里 Windows 有的那几项），也是菜单里的顺序。</summary>
    public static readonly IReadOnlyList<ExplorerItem> Rows = new[]
    {
        ExplorerItem.NewFile, ExplorerItem.NewBeside, ExplorerItem.CopyPath, ExplorerItem.CopyShellPath, ExplorerItem.CopyName, ExplorerItem.CopyStem,
        ExplorerItem.CopyText, ExplorerItem.ScanCode, ExplorerItem.TranslateText, ExplorerItem.Pin, ExplorerItem.Transfer, ExplorerItem.CopyTo, ExplorerItem.Compress, ExplorerItem.Extract,
        ExplorerItem.Scripts,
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

    /// <summary>mac 也有这一项（设置的键两边通用）；终端写法、不带扩展名那两项 mac 没有单独的键，只在 Windows 之间同步。</summary>
    public static bool InMac(ExplorerItem item) => item is not (ExplorerItem.CopyShellPath or ExplorerItem.CopyStem);

    /// <summary>
    /// 没存过时放不放第一层（同 mac defaultTop，12-09 A2）：按类型才出的几项和新建文件、拷贝路径、移动到、压缩为在第一层，其余收进去。
    /// </summary>
    public static bool DefaultTop(ExplorerItem item) => item is ExplorerItem.NewFile or ExplorerItem.CopyPath or ExplorerItem.CopyText
        or ExplorerItem.Transfer or ExplorerItem.Compress or ExplorerItem.Extract;

    /// <summary>没存过时显示不显示（mac defaultOn）：识别二维码默认不显示——「拷贝图中文字」碰到二维码已经拷它的内容；mac 要按住 ⌥ 才有的两项也不显示。</summary>
    public static bool DefaultOn(ExplorerItem item) => item is not (ExplorerItem.ScanCode or ExplorerItem.CopyShellPath or ExplorerItem.CopyStem);

    /// <summary>按类型才出、放第一层时排在最前面的（同 mac isTypeSpecific）。</summary>
    public static bool IsTypeSpecific(ExplorerItem item)
        => item is ExplorerItem.Extract or ExplorerItem.CopyText or ExplorerItem.ScanCode or ExplorerItem.TranslateText or ExplorerItem.Pin;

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
        ExplorerItem.Transfer => T("移动到"),
        ExplorerItem.CopyTo => T("复制到"),
        ExplorerItem.Compress => T("压缩为"),
        ExplorerItem.ScanCode => T("识别二维码"),
        ExplorerItem.NewBeside => T("选中时也能新建文件"),
        ExplorerItem.Scripts => T("自己的脚本"),
        ExplorerItem.CopyShellPath => T("拷贝路径（终端写法）"),
        ExplorerItem.CopyStem => T("拷贝名称（不带扩展名）"),
        _ => T("解压到这里、解压到…"),
    };

    /// <summary>菜单里这一项的几行字（解压是两行；移动到、复制到、压缩为下面还有一层，预览画成带 › 的一行）。</summary>
    public static IReadOnlyList<string> MenuLabels(ExplorerItem item) => item switch
    {
        ExplorerItem.Extract => new[] { T("解压到这里"), T("解压到…") },
        ExplorerItem.NewBeside => new[] { T("在旁边新建文本文件") },
        _ => new[] { Title(item) },
    };

    /// <summary>菜单里下面还有一层（预览画行尾 ›，同 mac hasSubmenu 里 Windows 有的）。</summary>
    public static bool HasSubmenu(ExplorerItem item) => item is ExplorerItem.Transfer or ExplorerItem.CopyTo or ExplorerItem.Compress;

    /// <summary>
    /// 这一项图标方块的颜色（同 mac 扩展的 Tint、FinderMenuItem.tint，取浅色外观的系统色、深浅色同一份）：拷贝蓝、新建绿、移动复制橙、
    /// 压缩解压棕、钉到屏幕靛；翻译图中文字同拷贝的蓝。右键菜单的 .ico 和设置页那一行的色块都用它。
    /// </summary>
    public static (byte R, byte G, byte B) Tint(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile or ExplorerItem.NewBeside => (52, 199, 89),
        ExplorerItem.Scripts => GreyTint,
        ExplorerItem.Transfer or ExplorerItem.CopyTo => (255, 149, 0),
        ExplorerItem.Compress or ExplorerItem.Extract => (162, 132, 94),
        ExplorerItem.Pin => (88, 86, 214),
        _ => (0, 122, 255),
    };

    /// <summary>「自定菜单…」「选择文件夹…」的灰（mac Tint.hide / greyTint）。</summary>
    public static readonly (byte R, byte G, byte B) GreyTint = (142, 142, 147);

    // 图标的键（Layout 交给调用方换成 Icon 值）：每一项是 Key(item)，另有这几个
    public const string GroupIcon = "Kitty";
    public const string CustomizeIcon = "Customize";
    public const string ChooseIcon = "Choose";
    public const string FolderIcon = "Folder";

    /// <summary>脚本没写图标（或写的画不出来）时的那个：灰方块里一个命令提示符。写了表情的是 EmojiIcon。</summary>
    public const string ScriptIcon = "Scripts";
    private const string EmojiPrefix = "Emoji-";

    /// <summary>表情画成的图标的键：码点拼起来（文件名用它，同一个表情只画一次）。</summary>
    public static string EmojiIcon(string emoji) => EmojiPrefix + string.Join('-', emoji.EnumerateRunes().Select(rune => rune.Value.ToString("X")));

    /// <summary>键 → 要画的表情；不是表情的键是 null。</summary>
    public static string? EmojiOf(string key)
    {
        if (!key.StartsWith(EmojiPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var text = new System.Text.StringBuilder();
        foreach (var part in key[EmojiPrefix.Length..].Split('-'))
        {
            if (!int.TryParse(part, System.Globalization.NumberStyles.HexNumber, null, out var value) || !System.Text.Rune.IsValid(value))
            {
                return null;
            }

            text.Append(new System.Text.Rune(value).ToString());
        }

        return text.ToString();
    }

    /// <summary>行尾 ⓘ 里的说明（同 mac FinderMenuItem.info：做法、规则；在哪右键看上面的预览）。</summary>
    public static string Info(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => T("建一个空的「文本文件.txt」，在资源管理器里选中它、直接改名；重名的自动加「 (2)」。"),
        ExplorerItem.CopyPath => T("完整路径、不加引号，选了几个就一行一个，空白处是这个文件夹的路径，快捷方式是原身的路径。拷好后顶部提示说一声，剪贴板历史里也有。"),
        ExplorerItem.CopyName => T("带扩展名，几样就一行一个。"),
        ExplorerItem.CopyShellPath => T("能直接粘进终端：有空格、括号这些的加上双引号，几个用空格隔开。"),
        ExplorerItem.CopyStem => T("去掉 .docx、.png 这类系统认得的扩展名，文件夹的名字不动；几样就一行一个。"),
        ExplorerItem.CopyText => T("只在选中的是图片时出现；有二维码就拷它的内容。"),
        ExplorerItem.ScanCode => T("只在选中的是图片时出现：把二维码、条码的内容拷进剪贴板，是网址的在顶部提示上能点开。"),
        ExplorerItem.NewBeside => T("选中一个文件夹时建在它里面，选中别的建在旁边；建的和空白处的「新建文本文件」一样。"),
        ExplorerItem.Scripts => T("每个右键脚本一项，选中的东西交给它处理。脚本开头写一行「@kitty.finder」就会列在这里。"),
        ExplorerItem.TranslateText => T("只在选中一张图时出现：认出图里的字，在翻译浮窗里出译文；认出的原文也记进剪贴板历史。"),
        ExplorerItem.Pin => T("只在选中的是图片时出现：钉在鼠标所在屏幕的中央，几张依次错开，一次最多 {0} 张。", MaxPins),
        ExplorerItem.Transfer or ExplorerItem.CopyTo => T("送到桌面、文档、下载、最近选过的文件夹、插着的 U 盘和移动硬盘，或者另选一个。不会覆盖：重名的自动加「 (2)」；搬得久时顶部提示显示进度、能停下，做完能撤销：移动的挪回原处，复制的把复制出来的移到回收站。资源管理器的 Ctrl + Z 撤不回这里做的。"),
        ExplorerItem.Compress => T("交给 Windows 自带的 tar：一键打成 ZIP、TAR.GZ（这台电脑的 tar 认 7Z 时还有 7Z），「其他格式和选项…」里还有别的格式和压缩级别。压缩包放在旁边，重名的自动加「 (2)」；zip 里的中文名到别的系统上解开也不乱码，也不夹带 Mac 的隐藏文件。压缩包不能设密码（系统自带的 tar 做不到）。"),
        _ => T("只在选中的是这台电脑的 tar 能解的压缩包时出现，带密码的 zip 先问密码。只有一样东西就放在包旁边，几样就放进和包同名的文件夹；「解压到…」自己选放在哪。网上下载来的包，解出来的文件照样带着「来自网络」的标记。"),
    };

    /// <summary>
    /// 右键 target 时有没有这一项（同 mac appears，和 Layout 写进注册表的一致）：选中的都是压缩包时不出「压缩为」（Layout 里 AppliesTo 写 NOT）。
    /// </summary>
    public static bool Appears(ExplorerItem item, ExplorerTarget target) => item switch
    {
        // 脚本在哪种右键里出是它自己写的
        ExplorerItem.CopyPath or ExplorerItem.CopyShellPath or ExplorerItem.Scripts => true,
        ExplorerItem.NewFile => target == ExplorerTarget.Blank,
        ExplorerItem.CopyText or ExplorerItem.ScanCode or ExplorerItem.TranslateText or ExplorerItem.Pin => target == ExplorerTarget.Image,
        ExplorerItem.Extract => target == ExplorerTarget.Archive,
        ExplorerItem.Compress => target is ExplorerTarget.File or ExplorerTarget.Image,
        _ => target != ExplorerTarget.Blank,
    };

    /// <summary>右键 target 时没有这一项的话，它什么时候才有（设置页那一行变灰时写在名字后面，同 mac absence）；有就是 null。</summary>
    public static string? Absence(ExplorerItem item, ExplorerTarget target) => Appears(item, target) ? null : item switch
    {
        ExplorerItem.NewFile => T("空白处才有"),
        ExplorerItem.CopyText or ExplorerItem.ScanCode or ExplorerItem.TranslateText or ExplorerItem.Pin => T("图片才有"),
        ExplorerItem.Extract => T("压缩包才有"),
        ExplorerItem.Compress when target == ExplorerTarget.Archive => T("压缩包不出"),
        _ => T("选中东西时才有"),
    };

    /// <summary>
    /// 设置页的菜单预览：右键 target 时第一层的几项（按类型才出的排最前）和收进「Kitty Tools ▸」的几项（同 mac layout，和 Layout 一个排法）。
    /// placement 是每一项现在放哪（功能关着的、tar 没有的由调用方给 Off）；scripts：这种右键里有自己的脚本（没有就不列那一项）。
    /// </summary>
    public static (IReadOnlyList<ExplorerItem> Top, IReadOnlyList<ExplorerItem> Group) Preview(
        ExplorerTarget target, Func<ExplorerItem, ExplorerPlacement> placement, bool scripts = false)
    {
        var typed = new List<ExplorerItem>();
        var top = new List<ExplorerItem>();
        var group = new List<ExplorerItem>();
        foreach (var item in Rows.Where(item => Appears(item, target) && (scripts || item != ExplorerItem.Scripts)))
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
    /// targets：「移动到 ▸」「复制到 ▸」里列的文件夹和盘（TransferTargets；后面总跟一项「选择文件夹…」），
    /// icon：图标的键 → 注册表里的 Icon 值（每一项是 Key(item)，另有 GroupIcon、CustomizeIcon、ChooseIcon 和 targets 里的；给 null 的那一个不带）；
    /// 整个是 null = 一个图标都不带（mac finderMenuIcons 关掉，issue #85）；scripts：自己的脚本（开着的，路径里有「%」的不列）。
    /// 第一层的键名「verb_a…」（按类型才出的）「verb_b…」，级联「verb_z」：资源管理器按键名排，按类型才出的在最前、「Kitty Tools ▸」在最后；
    /// 级联里的子项键名带两位序号。
    /// </summary>
    public static IReadOnlyList<MenuKey> Layout(
        string verb, string title, string exe, Func<ExplorerItem, ExplorerPlacement> placement, bool sevenZip, IReadOnlyList<string> extractable,
        IReadOnlyList<TransferTarget>? targets = null, Func<string, string?>? icon = null, IReadOnlyList<ExplorerScript>? scripts = null)
    {
        var keys = new List<MenuKey>();
        foreach (var context in Enum.GetValues<Context>())
        {
            var shell = ShellKey(context);
            var placeholder = context == Context.Background ? "%V" : "%1";
            var entries = Entries(context, sevenZip, extractable, targets ?? Array.Empty<TransferTarget>());
            entries.AddRange(ScriptEntries(context, scripts ?? Array.Empty<ExplorerScript>()));
            // 按类型才出的排最前（同 Preview）；OrderBy 是稳定的，同一档里照 Rows 的顺序
            var top = entries.Where(entry => placement(entry.Item) == ExplorerPlacement.Top)
                .OrderBy(entry => IsTypeSpecific(entry.Item) ? 0 : 1).ToList();
            var group = entries.Where(entry => placement(entry.Item) == ExplorerPlacement.Group).ToList();
            foreach (var entry in top)
            {
                AddEntry(keys, shell + @"\" + verb + "_" + (IsTypeSpecific(entry.Item) ? "a" : "b") + entry.Name, entry, exe, placeholder, icon);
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
                // 收进去的只有「翻译图中文字」（只选一张图才出）：选了几张时整个「Kitty Tools ▸」也不出（不然里面只剩「自定菜单…」）
                ["MultiSelectModel"] = group.All(entry => entry.Single) ? "Single" : "Player",
            };
            // 复查 A4：收进去的每一项都只在某些文件上出（图片、压缩包）时，「Kitty Tools ▸」也只在这些文件上出——同 mac 一项都没收进去就没有这一项，
            // 不然右键别的文件只有一个「自定菜单…」
            if (group.All(entry => entry.AppliesTo is not null))
            {
                rootValues["AppliesTo"] = AnyOf(group.Select(entry => entry.AppliesTo!));
            }

            if (icon?.Invoke(GroupIcon) is { } kitty)
            {
                rootValues["Icon"] = kitty;
            }

            keys.Add(new MenuKey(root, rootValues));
            foreach (var entry in group)
            {
                AddEntry(keys, root + @"\shell\" + entry.Name, entry, exe, placeholder, icon);
            }

            // 「自定菜单…」：收进去的那一组最后一项，打开 设置 › 资源管理器右键（同 mac 12-09 A4，灰方块）
            AddEntry(keys, root + @"\shell\99settings",
                new Entry(ExplorerItem.CopyPath, "99settings", T("自定菜单…"), Customize, null, false, null, CustomizeIcon), exe, placeholder, icon);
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

    /// <summary>
    /// 我们自己的键底下该留的（不分大小写）：要写的每一个，和它们上面的每一层。写完再把别的删掉——先整个删了再写的话，写不成右键里就整组没了（PLAN-v76）。
    /// </summary>
    public static HashSet<string> Kept(IEnumerable<MenuKey> keys)
    {
        var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            var path = key.Path;
            while (path.Length > 0 && kept.Add(path))
            {
                path = path[..Math.Max(0, path.LastIndexOf('\\'))];
            }
        }

        return kept;
    }

    /// <summary>Command 写的命令行里是哪个 exe（开头那对引号里的）；不是这个写法给 null。</summary>
    public static string? CommandExe(string command)
        => command.StartsWith('"') && command.IndexOf('"', 1) is > 1 and var end ? command[1..end] : null;

    /// <summary>
    /// 一项的命令行：exe 套引号，路径套引号（"%1" / "%V"，learn.microsoft.com 写明要引号）；移动到 / 复制到列出来的那几个后面再跟送到的文件夹，
    /// 盘根结尾的「\」写成两个（"E:\\" 解出来是 E:\，一个的话「\"」会被当成引号）。在空白处跑自己的脚本时反过来，脚本在前、"%V" 放最后：
    /// 盘根的 %V 是「D:\」，结尾的「\"」当成了引号、会把后面的参数并进来；放最后就只多一个引号，CleanPath 会收拾。
    /// </summary>
    public static string Command(string exe, string action, string placeholder, string? to = null)
        => to is null
            ? $"\"{exe}\" --explorer {action} \"{placeholder}\""
            : action == ScriptHere
                ? $"\"{exe}\" --explorer {action} \"{to}\" \"{placeholder}\""
                : $"\"{exe}\" --explorer {action} \"{placeholder}\" \"{(to.EndsWith('\\') ? to + "\\" : to)}\"";

    /// <summary>
    /// 只在这些扩展名上出现（AppliesTo，高级查询语法：System.FileExtension:=".png" OR …）。
    /// ponytail: 级联子菜单里的 AppliesTo 管不管用 learn.microsoft.com 没写；不管用时这一项一直在，点了 App 说「不是图片 / 不是压缩包」。
    /// </summary>
    public static string AppliesTo(IEnumerable<string> extensions)
        => string.Join(" OR ", extensions.Select(extension => $"System.FileExtension:=\"{extension}\""));

    /// <summary>
    /// 除了这些都出（「压缩为」：选中的都是压缩包时不出，同 mac）：高级查询语法的 NOT 加括号。
    /// ponytail: 选了几样时资源管理器是每一样都看、还是只看右键的那一样，要上机核；只看一样的话选中压缩包 + 别的东西、右键在压缩包上时没有「压缩为」。
    /// </summary>
    public static string NoneOf(string condition) => $"NOT ({condition})";

    /// <summary>几个条件里有一个成立就出（「Kitty Tools ▸」的 AppliesTo，复查 A4）：一样的只写一次，两个以上各套一层括号再 OR。</summary>
    public static string AnyOf(IEnumerable<string> conditions)
    {
        var distinct = conditions.Distinct(StringComparer.Ordinal).ToList();
        return distinct.Count == 1 ? distinct[0] : string.Join(" OR ", distinct.Select(condition => $"({condition})"));
    }

    /// <summary>
    /// 「移动到 ▸」「复制到 ▸」里列哪几个、什么顺序（同 mac FinderMenu.transferTargets）：常用文件夹（桌面、文档、下载），后面接最近用「选择文件夹…」
    /// 选过的（常用里有的不重复，最多 3 个），再接插着的 U 盘和外接盘（前面已经有这块盘的根就不再列）。路径里有「%」的不列
    /// （资源管理器会把命令行里的 %1 这类换掉）。
    /// </summary>
    public static IReadOnlyList<TransferTarget> TransferTargets(
        IReadOnlyList<TransferTarget> favorites, IEnumerable<string>? recent, IReadOnlyList<TransferTarget> drives)
    {
        static bool Usable(string path) => !path.Contains('%') && ExplorerRequest.CleanPath(path) is not null;
        var list = favorites.Where(target => Usable(target.Path)).ToList();
        var count = list.Count;
        foreach (var path in recent ?? Enumerable.Empty<string>())
        {
            if (list.Count - count < 3 && Usable(path) && !list.Any(target => SameFolder(target.Path, path)))
            {
                list.Add(new TransferTarget(FolderName(path), path, FolderIcon));
            }
        }

        list.AddRange(drives.Where(drive => Usable(drive.Path) && !list.Any(target => SameFolder(target.Path, drive.Path))));
        return list;
    }

    /// <summary>用「选择文件夹…」选了一个：放到最近选过的最前面，原来有的挪上来，存 5 个（同 mac FileMoves.remember）。</summary>
    public static List<string> RecentFolders(IEnumerable<string>? stored, string chosen)
        => new[] { chosen }.Concat((stored ?? Enumerable.Empty<string>()).Where(path => !SameFolder(path, chosen))).Take(5).ToList();

    /// <summary>是不是同一个文件夹（不分大小写，结尾的「\」不算）。</summary>
    public static bool SameFolder(string a, string b)
        => string.Equals(a.Replace('/', '\\').TrimEnd('\\'), b.Replace('/', '\\').TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    /// <summary>菜单里文件夹的名字：最后一段；盘根就是「E:\」。</summary>
    public static string FolderName(string path)
        => System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path;

    /// <summary>
    /// 「钉到屏幕」这一张钉在哪（同 mac PinBoard.clipboardFrame → ClipboardPanelModel.pinFrame）：一个图片像素一个物理像素，超过工作区八成等比缩小，
    /// 放在工作区正中；那一格上已经有一张钉图（中心差不过 1 点）就往右下错开 24 点（按这块屏的缩放换成像素）再看下一格。
    /// pinned 是已有钉图的中心（物理像素），同一批前面钉上的也算。返回左上右下（物理像素）。
    /// </summary>
    public static WorkArea PinFrame(int width, int height, WorkArea work, double scale, IReadOnlyList<(int X, int Y)> pinned)
    {
        scale = scale > 0 ? scale : 1;
        var workWidth = work.Right - work.Left;
        var workHeight = work.Bottom - work.Top;
        var fit = Math.Min(1, Math.Min(workWidth * 0.8 / Math.Max(1, width), workHeight * 0.8 / Math.Max(1, height)));
        var w = Math.Max(1, (int)Math.Round(width * fit));
        var h = Math.Max(1, (int)Math.Round(height * fit));
        var tolerance = Math.Max(1, (int)Math.Round(scale));
        for (var index = 0; ; index++)
        {
            var offset = (int)Math.Round(index * 24 * scale);
            var left = (int)Math.Round(work.Left + (workWidth - w) / 2.0) + offset;
            var top = (int)Math.Round(work.Top + (workHeight - h) / 2.0) + offset;
            var (x, y) = (left + w / 2, top + h / 2);
            // 每一格的中心都不一样，钉图有限，总有一格是空的
            if (!pinned.Any(pin => Math.Abs(pin.X - x) <= tolerance && Math.Abs(pin.Y - y) <= tolerance))
            {
                return new WorkArea(left, top, left + w, top + h);
            }
        }
    }

    /// <summary>
    /// 几张 PNG 拼成一个 .ico（右键菜单每一项的图标；同 tools/app-icon.swift）：6 字节头 + 每张 16 字节的目录项 + 各张 PNG（Vista 起认 PNG 存的图标）。
    /// 宽高 256 及以上在目录项里写 0。
    /// </summary>
    public static byte[] IconFile(IReadOnlyList<(int Size, byte[] Png)> images)
    {
        using var stream = new System.IO.MemoryStream();
        using (var writer = new System.IO.BinaryWriter(stream))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)images.Count);
            var offset = 6 + 16 * images.Count;
            foreach (var (size, png) in images)
            {
                var side = (byte)(size >= 256 ? 0 : size);
                writer.Write(side);
                writer.Write(side);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(png.Length);
                writer.Write(offset);
                offset += png.Length;
            }

            foreach (var (_, png) in images)
            {
                writer.Write(png);
            }
        }

        return stream.ToArray();
    }

    /// <summary>级联里的一个子项：子键名、菜单里的字、动作、送到哪（移动到 / 复制到列出来的）、图标的键。</summary>
    private sealed record Child(string Name, string Text, string Action, string? To = null, string? Icon = null);

    private sealed record Entry(
        ExplorerItem Item, string Name, string Text, string Action, string? AppliesTo, bool Single, List<Child>? Children, string? Icon = null,
        string? To = null);

    private static void AddEntry(List<MenuKey> keys, string key, Entry entry, string exe, string placeholder, Func<string, string?>? icon)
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

        // 每一项自己那一类颜色的方块（同 mac 扩展，复查 §7.1 #9 #26）；级联里的照样带
        if (icon?.Invoke(entry.Icon ?? Key(entry.Item)) is { } image)
        {
            values["Icon"] = image;
        }

        if (entry.Children is null)
        {
            keys.Add(new MenuKey(key, values));
            keys.Add(new MenuKey(key + @"\command", new Dictionary<string, string> { [string.Empty] = Command(exe, entry.Action, placeholder, entry.To) }));
            return;
        }

        values["SubCommands"] = string.Empty;
        keys.Add(new MenuKey(key, values));
        foreach (var child in entry.Children)
        {
            var childValues = new Dictionary<string, string> { ["MUIVerb"] = child.Text, ["MultiSelectModel"] = "Player" };
            if (child.Icon is not null && icon?.Invoke(child.Icon) is { } childImage)
            {
                childValues["Icon"] = childImage;
            }

            keys.Add(new MenuKey(key + @"\shell\" + child.Name, childValues));
            keys.Add(new MenuKey(key + @"\shell\" + child.Name + @"\command",
                new Dictionary<string, string> { [string.Empty] = Command(exe, child.Action, placeholder, child.To) }));
        }
    }

    /// <summary>
    /// 文件夹、盘的名字放进菜单：「&amp;」写成两个（菜单把一个当成快捷键的下划线），「@」开头的前面垫一个零宽空格（资源管理器把 @ 开头的 MUIVerb 当成资源引用）。
    /// </summary>
    private static string MenuText(string text) => (text.StartsWith('@') ? "\u200B" : string.Empty) + text.Replace("&", "&&", StringComparison.Ordinal);

    /// <summary>「移动到 ▸」「复制到 ▸」的子项：列出来的每一个，最后「选择文件夹…」（点了弹系统的选文件夹框，同 mac chooseTag）。</summary>
    private static List<Child> TransferChildren(string action, IReadOnlyList<TransferTarget> targets)
    {
        var children = targets.Select((target, index) => new Child($"{index + 1:00}to", MenuText(target.Title), action, target.Path, target.Icon)).ToList();
        children.Add(new Child("99choose", T("选择文件夹…"), action, null, ChooseIcon));
        return children;
    }

    /// <summary>这一处（文件、文件夹、空白处）能有的每一项，按菜单里的顺序（Rows）；放哪由 Layout 分。</summary>
    private static List<Entry> Entries(Context context, bool sevenZip, IReadOnlyList<string> extractable, IReadOnlyList<TransferTarget> targets)
    {
        var list = new List<Entry>();
        if (context == Context.Background)
        {
            list.Add(new Entry(ExplorerItem.NewFile, "01newText", T("新建文本文件"), NewText, null, false, null));
            list.Add(new Entry(ExplorerItem.CopyPath, "02copyPath", T("拷贝路径"), CopyPath, null, false, null));
            list.Add(new Entry(ExplorerItem.CopyShellPath, "02shellPath", Title(ExplorerItem.CopyShellPath), CopyShellPath, null, false, null));
            return list;
        }

        var files = context == Context.Files;
        // 选中时也能新建（PLAN-v69，mac finderMenuNewBeside）：静态动词的字定死，所以文件夹上只在选了一个时出「…到这个文件夹」
        list.Add(files
            ? new Entry(ExplorerItem.NewBeside, "01newBeside", T("在旁边新建文本文件"), NewBeside, null, false, null)
            : new Entry(ExplorerItem.NewBeside, "01newBeside", T("新建文本文件到这个文件夹"), NewBeside, null, true, null));
        list.Add(new Entry(ExplorerItem.CopyPath, "02copyPath", T("拷贝路径"), CopyPath, null, false, null));
        list.Add(new Entry(ExplorerItem.CopyShellPath, "02shellPath", Title(ExplorerItem.CopyShellPath), CopyShellPath, null, false, null));
        list.Add(new Entry(ExplorerItem.CopyName, "03copyName", T("拷贝名称"), CopyName, null, false, null));
        list.Add(new Entry(ExplorerItem.CopyStem, "03copyStem", Title(ExplorerItem.CopyStem), CopyStem, null, false, null));
        if (files)
        {
            var images = AppliesTo(ImageExtensions);
            list.Add(new Entry(ExplorerItem.CopyText, "04copyText", T("拷贝图中文字"), CopyText, images, false, null));
            list.Add(new Entry(ExplorerItem.ScanCode, "04scanCode", T("识别二维码"), ScanCode, images, false, null));
            list.Add(new Entry(ExplorerItem.TranslateText, "05translateText", T("翻译图中文字"), TranslateText, images, true, null));
            list.Add(new Entry(ExplorerItem.Pin, "06pin", T("钉到屏幕"), Pin, images, false, null));
        }

        // 「移动到 ▸」「复制到 ▸」：子菜单列常用文件夹、最近选过的、外接盘，最后「选择文件夹…」（复查 §7.1 #13 #67，同 mac transferMenu）
        list.Add(new Entry(ExplorerItem.Transfer, "07moveTo", T("移动到"), string.Empty, null, false, TransferChildren(MoveTo, targets)));
        list.Add(new Entry(ExplorerItem.CopyTo, "08copyTo", T("复制到"), string.Empty, null, false, TransferChildren(CopyTo, targets)));

        // 「压缩为」：Windows 自己的「压缩为 ZIP 文件」在同一个菜单里，叫法同 mac（几样一个名字的格式）
        var formats = new List<Child> { new("01zip", "ZIP", Zip), new("02targz", "TAR.GZ", TarGz) };
        if (sevenZip)
        {
            formats.Add(new Child("03sevenzip", "7Z", SevenZip));
        }

        formats.Add(new Child("09more", T("其他格式和选项…"), CompressMore));
        // 选中的都是压缩包时不出（复查 §7.1 #11，同 mac）：文件上写「除了能解的压缩包」；文件夹不会是压缩包
        var archives = files && extractable.Count > 0 ? AppliesTo(extractable) : null;
        list.Add(new Entry(ExplorerItem.Compress, "09compress", T("压缩为"), string.Empty, archives is null ? null : NoneOf(archives), false, formats));

        if (archives is not null)
        {
            list.Add(new Entry(ExplorerItem.Extract, "10extractHere", T("解压到这里"), ExtractHere, archives, false, null));
            list.Add(new Entry(ExplorerItem.Extract, "11extractTo", T("解压到…"), ExtractTo, archives, false, null));
        }

        return list;
    }

    /// <summary>
    /// 自己的脚本，一个一项（mac build 末尾那一段）：什么时候出换成放在哪一处 shell 下，只写了扩展名的再加 AppliesTo。
    /// 选了几样时资源管理器只看右键的那一样，对不对得上 App 跑之前再核一遍（ScriptScope.Matches）。
    /// </summary>
    private static List<Entry> ScriptEntries(Context context, IReadOnlyList<ExplorerScript> scripts)
    {
        var list = new List<Entry>();
        foreach (var script in scripts.Where(script => !script.Path.Contains('%') && ExplorerRequest.CleanPath(script.Path) is not null))
        {
            var extensions = ScriptScope.Extensions(script.When);
            var anywhere = script.When.Count == 0;
            var files = anywhere || script.When.Contains(ScriptScope.Files);
            var shown = context switch
            {
                Context.Files => files || extensions.Count > 0,
                Context.Folders => anywhere || script.When.Contains(ScriptScope.Folders),
                _ => anywhere || script.When.Contains(ScriptScope.Blank),
            };
            if (!shown)
            {
                continue;
            }

            var applies = context == Context.Files && !files ? AppliesTo(extensions.Select(extension => "." + extension)) : null;
            list.Add(new Entry(ExplorerItem.Scripts, $"12script{list.Count:00}", MenuText(script.Title),
                context == Context.Background ? ScriptHere : Script, applies, false, null, script.Icon, script.Path));
        }

        return list;
    }

    /// <summary>选中东西时新建在哪（mac besideFolder）：只选中一个文件夹是它里面，别的是第一样所在的文件夹。</summary>
    public static string? BesideFolder(IReadOnlyList<string> paths, Func<string, bool> isFolder) => ScriptScope.Directory(paths, isFolder);

    /// <summary>
    /// 「拷贝路径」拷完那一句（mac FinderLink.copiedTitle）：total 样里 found 样是快捷方式、换成了原身的，lost 样找不到原身、还是快捷方式自己的。
    /// </summary>
    public static string CopiedPathTitle(int total, int found, int lost)
        => lost == total && total > 0 ? T("已拷贝快捷方式自己的路径")
            : lost > 0 ? T("已拷贝路径，有的是快捷方式自己的")
            : found == total && total > 0 ? T("已拷贝原身的路径")
            : found > 0 ? T("已拷贝路径，快捷方式换成了原身的")
            : T("已拷贝路径");

    /// <summary>
    /// 认出来的码里唯一的那个网址（mac onlyWebLink）：整个码就是一个 http / https 网址才算；几个不同的网址不知道开哪个，给 null。
    /// 域名里有别的字符（写成 %2F、看不见的字混进来的）也不算：按钮上看着会像别家。
    /// </summary>
    public static string? OnlyWebLink(IReadOnlyList<string> codes)
    {
        var links = codes.Select(code => code.Trim())
            .Where(code => !code.Any(char.IsWhiteSpace) && Uri.TryCreate(code, UriKind.Absolute, out var url) &&
                           url.Scheme is "http" or "https" && url.IdnHost.Length > 0 &&
                           url.IdnHost.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or ':' or '-'))
            .Distinct(StringComparer.Ordinal).ToList();
        return links.Count == 1 ? links[0] : null;
    }

    /// <summary>「打开 X」按钮上的域名（mac hostLabel）：中文域名写成 xn-- 那种（认得出长得像的假域名）；太长时留后半截——真正是谁家的在最后面。</summary>
    public static string HostLabel(string url, int limit = 30)
    {
        var host = new Uri(url).IdnHost;
        return host.Length <= limit ? host : "…" + host[^(limit - 1)..];
    }

    /// <summary>「拷贝路径」拷进去的字：一行一个，不加引号（同 mac pathText）。</summary>
    public static string PathText(IEnumerable<string> paths) => string.Join("\r\n", paths);

    /// <summary>
    /// 「拷贝路径（终端写法）」（同 mac shellText 的意思，换成 Windows 的引号）：只有字母、数字、汉字这些和 \ / : . _ - 的原样，别的整段加双引号
    /// （Windows 的路径里不会有双引号）；几个用空格连起来，粘进终端就是几个参数。盘根结尾的「\」写成两个（"D:\" 的「\"」会被当成引号）。
    /// ponytail: 双引号在命令提示符和 PowerShell 里都管用；PowerShell 里名字带 $ 或 ` 的还会被展开，要连它们也管得换成单引号、命令提示符就不认了。
    /// </summary>
    public static string ShellText(IEnumerable<string> paths) => string.Join(' ', paths.Select(path =>
        path.Length > 0 && path.All(ch => char.IsLetterOrDigit(ch) || ch is '\\' or '/' or ':' or '.' or '_' or '-')
            ? path
            : "\"" + (path.EndsWith('\\') ? path + "\\" : path) + "\""));

    /// <summary>
    /// 「拷贝名称（不带扩展名）」（同 mac nameText(stem:)）：只去系统认得的扩展名（「报告 v2.0 最终版」里的「.0 最终版」不是），文件夹的名字不动。
    /// known 收「.docx」这样的一截；一行一个。
    /// </summary>
    public static string StemText(IEnumerable<string> paths, Func<string, bool> isFolder, Func<string, bool> known)
        => NameText(paths.Select(path => System.IO.Path.GetExtension(path) is { Length: > 1 } extension && !isFolder(path) && known(extension) &&
                                         System.IO.Path.GetFileName(path).Length > extension.Length
            ? path[..^extension.Length]
            : path));

    /// <summary>「拷贝名称」拷进去的字：一行一个、带扩展名（同 mac nameText）；盘根没有名字，拷它的写法「C:\」。</summary>
    public static string NameText(IEnumerable<string> paths)
        => string.Join("\r\n", paths.Select(path => System.IO.Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name ? name : path));

    /// <summary>拷完顶部提示的小字：一个是路径，几个是「N 个路径」（同 mac copiedDetail）。</summary>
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

    /// <summary>正在做的那一条的小字：做到哪了，后面还排着几批（mac FileMoves.Batch.line，PLAN-v76）。</summary>
    public static string QueueLine(string detail, int waiting) => waiting > 0 ? detail + " · " + T("后面还排着 {0} 批", waiting) : detail;

    /// <summary>
    /// 没成的是哪几样、为什么：「报告.docx（它正被别的程序占着），……」，最多列 3 个（几样没成写在标题里）；一共只选了一样的只写原因。没有没成的给 null。
    /// </summary>
    public static string? Problems(IReadOnlyList<(string Name, string Reason)> failures, int total)
        => failures.Count == 0 ? null
            : total == 1 ? failures[0].Reason
            : string.Join(T("，"), failures.Take(3).Select(item => T("{0}（{1}）", item.Name, item.Reason)));

    /// <summary>
    /// 做完那一句（同 mac FileMoves.report）：标题写搬到了哪个文件夹（place）；有没成的写几项没成，小字是哪几样、为什么（problem = Problems，null = 说不出）。
    /// 小字一样是名字、几样是「N 项」，本来就在那里的写几项。left：停在半截时还有几项没动（null = 不是停的）；
    /// gone：轮到时选中的一样都不在了（点了两次「移动到」：前一批已经搬走了）。
    /// </summary>
    public static (string Title, string Detail) TransferReport(
        bool move, string place, IReadOnlyList<string> done, int skipped, int failed, string? problem = null, int? left = null, bool gone = false)
    {
        if (left is { } rest)
        {
            // 停在半截：说清楚搬了几样、几样没动（mac 2027-01-01）
            return done.Count == 0
                ? (move ? T("已停止移动") : T("已停止复制"), problem ?? string.Empty)
                : (move ? T("停下了：移了 {0} 项，{1} 项没动", done.Count, rest) : T("停下了：复制了 {0} 项，{1} 项没动", done.Count, rest),
                    T("到「{0}」", place) + (problem is null ? string.Empty : " · " + problem));
        }

        if (gone)
        {
            return (move ? T("没有移动") : T("没有复制"), T("选中的已经不在原来的地方了，可能前一批刚移走"));
        }

        // 移动、复制各写整句（英文语序不一样，PLAN-v37 E）
        if (done.Count == 0)
        {
            return failed > 0
                ? (move ? T("没能移动到「{0}」", place) : T("没能复制到「{0}」", place), problem ?? T("可能是没有权限，或者那里放不下"))
                : (move ? T("没有移动") : T("没有复制"), skipped > 0 ? T("选中的都已经在那里，或者是那个文件夹自己") : T("选中的东西不在了"));
        }

        if (failed > 0)
        {
            return (move ? T("移动了 {0} 项，{1} 项没成", done.Count, failed) : T("复制了 {0} 项，{1} 项没成", done.Count, failed),
                problem ?? T("到「{0}」", place));
        }

        var detail = done.Count == 1 ? T("「{0}」", System.IO.Path.GetFileName(done[0])) : T("{0} 项", done.Count);
        if (skipped > 0)
        {
            detail += " · " + T("{0} 项已经在那里", skipped);
        }

        return (move ? T("已移到「{0}」", place) : T("已复制到「{0}」", place), detail);
    }
}
