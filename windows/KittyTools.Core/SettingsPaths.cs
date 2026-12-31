// 说明里写到的「设置 › …」给成能点的按钮（PLAN-v73 R457，照 mac Settings/SettingsPaths.swift，d6f136a3；纯函数配单测）：ⓘ 的说明和橙字的提示
// 下面各排一行小按钮，点了直接过去（App 的 SettingsUi.PathButtons）。路径从那段已经翻好的字里认（中英两种界面都认），写说明时照常写路径、
// 不用另外登记；认不认得在 SettingsPathsTests 里核对。
// 和 mac 不同：mac 的系统设置写「系统设置 › …」，Windows 写「设置 › 隐私和安全性 › …」「Windows 设置 › …」，和本 App 的「设置 › 截图」同一个开头——
// 两张表一起比，认最长的那条（本 App 的页名和系统设置的分类没有重名的）。
namespace KittyTools.Core;

/// <summary>说明里认出来的一个去处：Name 写在按钮上；SettingId（一行）、Page（一页，Sub 空）、Uri（ms-settings:）三样只有一样。</summary>
public sealed record SettingsPathLink(string Name, string? Page = null, string? SettingId = null, string? Uri = null)
{
    public bool IsSystem => Uri is not null;
}

public static class SettingsPaths
{
    private const string Separator = " › ";

    private sealed record Entry(string Path, SettingsPathLink Link);

    /// <summary>系统设置里说明写到过的那几页：（路径，ms-settings: 后面那截；英文在 L10nTable.Settings）。</summary>
    private static readonly (string Path, string Uri)[] SystemPages =
    {
        ("隐私和安全性 › 麦克风", "privacy-microphone"),
        ("隐私和安全性 › 相机", "privacy-webcam"),
        ("隐私和安全性 › 无线电", "privacy-radios"),
        ("隐私和安全性", "privacy"),
        ("个性化 › 颜色", "colors"),
        // 屏幕保护程序没有自己的地址，锁屏界面那一页最下面就是它
        ("个性化 › 锁屏界面 › 屏幕保护程序", "lockscreen"),
        ("应用 › 启动", "startupapps"),
        ("时间和语言 › 语言和区域", "regionlanguage"),
        ("时间和语言 › 语音", "speech"),
        ("系统 › 剪贴板", "clipboard"),
        ("系统 › 电源", "powersleep"),
        ("系统 › 通知", "notifications"),
        // Windows 10 里这一类叫「设备」，说明里都写 Windows 11 的名字
        ("蓝牙和其他设备 › 鼠标", "mousetouchpad"),
        ("蓝牙和设备 › 鼠标", "mousetouchpad"),
        ("蓝牙和设备", "bluetooth"),
        ("Windows 更新", "windowsupdate"),
    };

    private static (bool English, List<Entry> Entries)? _entries;

    /// <summary>本 App 的每一页、每一行（子页里的行也写成「页 › 子页」，落到子页的第一行）+ 系统设置那几页，跟着界面语言。</summary>
    private static List<Entry> Entries()
    {
        if (_entries is { } cached && cached.English == L10n.IsEnglish)
        {
            return cached.Entries;
        }

        var entries = SettingsIndex.PageTitles.Keys
            .Select(page => (Page: page, Title: SettingsIndex.PageTitle(page)))
            .Select(entry => new Entry(entry.Title, new SettingsPathLink(entry.Title, Page: entry.Page)))
            .ToList();
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in SettingsIndex.Items)
        {
            var page = SettingsIndex.PageTitle(item.Page);
            Add($"{page}{Separator}{SettingsIndex.DisplayTitle(item)}", item);
            if (item.Sub is { } sub && sub != SettingsIndex.Advanced)
            {
                Add($"{page}{Separator}{SettingsIndex.SubpageTitle(item.Page, sub)}", item);
            }
        }

        entries.AddRange(SystemPages.Select(entry =>
        {
            var path = T(entry.Path);
            return new Entry(path, new SettingsPathLink(LastPart(path), Uri: "ms-settings:" + entry.Uri));
        }));
        _entries = (L10n.IsEnglish, entries);
        return entries;

        void Add(string path, SettingsItem item)
        {
            if (paths.Add(path))
            {
                entries.Add(new Entry(path, new SettingsPathLink(LastPart(path), SettingId: item.Id)));
            }
        }
    }

    private static string LastPart(string path)
    {
        var at = path.LastIndexOf(Separator, StringComparison.Ordinal);
        return at < 0 ? path : path[(at + Separator.Length)..];
    }

    /// <summary>
    /// 这段字里写到的地方，按出现的先后，同一处只要一次；同一个位置认最长的那条。英文不分大小写（行名句首大写、路径里写成 Title Case）。shown：这台电脑上有没有这一行（没有的退到它那一页，App SettingsWindow.Shown）。
    /// </summary>
    public static List<SettingsPathLink> Links(string? text, Func<SettingsItem, bool>? shown = null)
    {
        var links = new List<SettingsPathLink>();
        if (string.IsNullOrEmpty(text))
        {
            return links;
        }

        // 「设置 › 截图「截完图放哪」」「设置 › 启动器 ›「搜索范围」」和「设置 › 截图 › 截图历史」是同一种写法
        var rest = text.Replace("›「", "› ", StringComparison.Ordinal).Replace("「", Separator, StringComparison.Ordinal)
            .Replace("“", string.Empty, StringComparison.Ordinal);
        var root = T("设置");
        for (var mark = rest.IndexOf(Separator, StringComparison.Ordinal); mark >= 0; mark = rest.IndexOf(Separator, StringComparison.Ordinal))
        {
            var isRoot = rest.AsSpan(0, mark).EndsWith(root, StringComparison.Ordinal);
            rest = rest[(mark + Separator.Length)..];
            if (!isRoot)
            {
                continue;
            }

            var match = Entries()
                .Where(entry => rest.StartsWith(entry.Path, StringComparison.OrdinalIgnoreCase) &&
                    (entry.Link.SettingId is not { } id || shown is null || SettingsIndex.Find(id) is { } item && shown(item)))
                .MaxBy(entry => entry.Path.Length);
            if (match is null)
            {
                continue;
            }

            if (!links.Contains(match.Link))
            {
                links.Add(match.Link);
            }

            rest = rest[match.Path.Length..];
        }

        return links;
    }
}
