// 右键脚本（PLAN-v69，照 mac FinderMenu/FinderScripts.swift，issue #126；纯函数，配单测）：脚本开头写了 @kitty.finder 的，不进启动器，
// 列在资源管理器右键里。后面能写什么时候出：files 选中文件、folders 选中文件夹、blank 空白处，或者扩展名（png jpg）；什么都没写是哪里都出。
// 选中的东西是参数、一个一个完整路径；在它们所在的文件夹里跑，只选中一个文件夹（空白处就是它）时就在它里面跑。
namespace KittyTools.Core;

public static class ScriptScope
{
    public const string Files = "files";
    public const string Folders = "folders";
    public const string Blank = "blank";

    /// <summary>@kitty.finder 后面的字：空格、逗号、顿号隔开，扩展名带不带点都行，单数也认；什么都没写、写了 any 是哪里都出（空的）。</summary>
    public static IReadOnlyList<string> Parse(string value)
    {
        var words = value.ToLowerInvariant()
            .Split(new[] { ' ', '\t', '\r', '\u3000', ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word switch
            {
                "file" => Files,
                "folder" or "dir" or "dirs" => Folders,
                _ => word.TrimStart('.'),
            })
            .Where(word => word.Length > 0)
            .ToList();
        return words.Contains("any") ? Array.Empty<string>() : words;
    }

    /// <summary>空的哪里都出；空白处（selected 是空的）看有没有写 blank；选中的每一样都要对得上（扩展名不带点、小写）。</summary>
    public static bool Matches(IReadOnlyList<string> when, IReadOnlyList<(string Extension, bool IsFolder)> selected)
        => when.Count == 0 ||
           (selected.Count == 0
               ? when.Contains(Blank)
               : selected.All(item => item.IsFolder ? when.Contains(Folders) : when.Contains(Files) || when.Contains(item.Extension)));

    /// <summary>写着的扩展名（去掉三个词）。</summary>
    public static IReadOnlyList<string> Extensions(IReadOnlyList<string> when)
        => when.Where(word => word is not (Files or Folders or Blank)).ToList();

    /// <summary>扩展名：不带点、小写（同 Parse 出来的写法）。</summary>
    public static string ExtensionOf(string path) => Path.GetExtension(path).TrimStart('.').ToLowerInvariant();

    /// <summary>脚本在哪个文件夹里跑：选中的正好是一个文件夹时是它，别的是第一样东西所在的文件夹。</summary>
    public static string? Directory(IReadOnlyList<string> paths, Func<string, bool> isFolder)
    {
        if (paths.Count == 0)
        {
            return null;
        }

        if (paths.Count == 1 && isFolder(paths[0]))
        {
            return paths[0];
        }

        return Path.GetDirectoryName(paths[0].TrimEnd('\\', '/')) ?? paths[0];
    }

    /// <summary>什么时候出，一句话（设置里每个脚本那一行，mac FinderScriptsPage.when）。</summary>
    public static string Describe(IReadOnlyList<string> when)
    {
        if (when.Count == 0)
        {
            return T("右键哪里都出");
        }

        var separator = L10n.Id("launcher.argumentSeparator", "，");
        var parts = new List<string>();
        var extensions = Extensions(when);
        if (when.Contains(Files))
        {
            parts.Add(T("选中文件时"));
        }
        else if (extensions.Count > 0)
        {
            parts.Add(T("选中 {0} 时", string.Join(L10n.Id("list.separator", "、"), extensions)));
        }

        if (when.Contains(Folders))
        {
            parts.Add(T("选中文件夹时"));
        }

        if (when.Contains(Blank))
        {
            parts.Add(T("在空白处"));
        }

        return string.Join(separator, parts);
    }
}
