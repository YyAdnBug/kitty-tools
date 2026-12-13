// App 快捷键自带的常用快捷键表（Windows 自己加的，0.6.0 真机反馈「每个应用都读不到」）：Windows 11 自带的记事本、画图是 WinUI 的
// 菜单栏，下拉里的项要打开才建出来（UI Automation 只读得到「文件 编辑 查看」）；资源管理器根本没有菜单栏；浏览器为了不让它们一直开着
// 辅助功能不去问（PLAN-v32 §2 第 4 条）。mac 上每个 App 都有菜单栏，这几样 Windows 只能照微软写的快捷键列一份（替用户定的，MAC-DIFF）。
// - 只在程序没有经典菜单时用：Windows 10 的记事本、旧版画图有经典菜单，照读它们自己的。
// - 和读到的合起来时程序自己菜单里有的同一个组合以它为准（MenuText.Combine）；执行时把那个组合按一遍（只有这一路发按键，MenuReader.PressChord）。
// - 表里只写各版本都一样、微软文档里写着的；标题、组名是中文当键（英文在 L10nTable.Notes.cs）。
// ponytail: 只收了资源管理器、记事本、画图和 Chromium 系浏览器（Chrome、Edge、Brave）；别的程序要加，照这里加一张表、写进 Apps。
namespace KittyTools.Core;

public static class AppShortcutsCatalog
{
    private static readonly (string Group, (string Title, string Keys)[] Items)[] Explorer =
    [
        ("文件",
        [
            ("新建窗口", "Ctrl+N"), ("新建标签页", "Ctrl+T"), ("关闭标签页", "Ctrl+W"), ("新建文件夹", "Ctrl+Shift+N"), ("属性", "Alt+Enter"),
        ]),
        ("编辑",
        [
            ("剪切", "Ctrl+X"), ("复制", "Ctrl+C"), ("粘贴", "Ctrl+V"), ("撤销", "Ctrl+Z"), ("重做", "Ctrl+Y"), ("全选", "Ctrl+A"),
            ("重命名", "F2"), ("删除", "Delete"), ("永久删除", "Shift+Delete"), ("复制路径", "Ctrl+Shift+C"),
        ]),
        ("转到",
        [
            ("后退", "Alt+Left"), ("前进", "Alt+Right"), ("上一级", "Alt+Up"), ("地址栏", "Alt+D"), ("搜索", "Ctrl+E"), ("刷新", "F5"),
            ("下一个标签页", "Ctrl+Tab"), ("上一个标签页", "Ctrl+Shift+Tab"),
        ]),
        ("查看",
        [
            ("预览窗格", "Alt+P"), ("详细信息窗格", "Alt+Shift+P"), ("全屏", "F11"), ("展开到当前文件夹", "Ctrl+Shift+E"),
        ]),
    ];

    private static readonly (string Group, (string Title, string Keys)[] Items)[] Notepad =
    [
        ("文件",
        [
            ("新建标签页", "Ctrl+N"), ("新建窗口", "Ctrl+Shift+N"), ("打开", "Ctrl+O"), ("保存", "Ctrl+S"), ("另存为", "Ctrl+Shift+S"),
            ("全部保存", "Ctrl+Alt+S"), ("打印", "Ctrl+P"), ("关闭标签页", "Ctrl+W"), ("关闭窗口", "Ctrl+Shift+W"),
        ]),
        ("编辑",
        [
            ("撤销", "Ctrl+Z"), ("重做", "Ctrl+Y"), ("剪切", "Ctrl+X"), ("复制", "Ctrl+C"), ("粘贴", "Ctrl+V"), ("删除", "Delete"),
            ("查找", "Ctrl+F"), ("查找下一个", "F3"), ("查找上一个", "Shift+F3"), ("替换", "Ctrl+H"), ("转到行", "Ctrl+G"),
            ("全选", "Ctrl+A"), ("插入时间和日期", "F5"),
        ]),
        ("查看",
        [
            ("放大", "Ctrl+Plus"), ("缩小", "Ctrl+Minus"), ("还原默认缩放", "Ctrl+0"),
        ]),
    ];

    private static readonly (string Group, (string Title, string Keys)[] Items)[] Paint =
    [
        ("文件",
        [
            ("新建图像", "Ctrl+N"), ("打开", "Ctrl+O"), ("保存", "Ctrl+S"), ("另存为", "F12"), ("打印", "Ctrl+P"), ("图像属性", "Ctrl+E"),
        ]),
        ("编辑",
        [
            ("撤销", "Ctrl+Z"), ("重做", "Ctrl+Y"), ("剪切", "Ctrl+X"), ("复制", "Ctrl+C"), ("粘贴", "Ctrl+V"), ("全选", "Ctrl+A"),
            ("删除选中部分", "Delete"), ("重设大小和倾斜", "Ctrl+W"),
        ]),
        ("查看",
        [
            ("放大", "Ctrl+PageUp"), ("缩小", "Ctrl+PageDown"), ("全屏", "F11"), ("标尺", "Ctrl+R"), ("网格线", "Ctrl+G"),
        ]),
    ];

    private static readonly (string Group, (string Title, string Keys)[] Items)[] Chromium =
    [
        ("标签页和窗口",
        [
            ("新建标签页", "Ctrl+T"), ("新建窗口", "Ctrl+N"), ("新建无痕窗口", "Ctrl+Shift+N"), ("重新打开关闭的标签页", "Ctrl+Shift+T"),
            ("关闭标签页", "Ctrl+W"), ("关闭窗口", "Ctrl+Shift+W"), ("下一个标签页", "Ctrl+Tab"), ("上一个标签页", "Ctrl+Shift+Tab"),
            ("最后一个标签页", "Ctrl+9"),
        ]),
        ("当前网页",
        [
            ("刷新", "F5"), ("强制刷新", "Ctrl+F5"), ("查找", "Ctrl+F"), ("打印", "Ctrl+P"), ("保存网页", "Ctrl+S"), ("放大", "Ctrl+Plus"),
            ("缩小", "Ctrl+Minus"), ("实际大小", "Ctrl+0"), ("全屏", "F11"), ("查看网页源代码", "Ctrl+U"), ("开发者工具", "F12"),
        ]),
        ("转到",
        [
            ("后退", "Alt+Left"), ("前进", "Alt+Right"), ("主页", "Alt+Home"), ("地址栏", "Ctrl+L"),
        ]),
        ("更多工具",
        [
            ("收藏此网页", "Ctrl+D"), ("显示或隐藏收藏栏", "Ctrl+Shift+B"), ("历史记录", "Ctrl+H"), ("下载", "Ctrl+J"),
            ("清除浏览数据", "Ctrl+Shift+Delete"), ("浏览器任务管理器", "Shift+Esc"),
        ]),
    ];

    /// <summary>哪个 exe（文件名，不分大小写）用哪张表。</summary>
    private static readonly Dictionary<string, (string Group, (string Title, string Keys)[] Items)[]> Apps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["explorer.exe"] = Explorer,
        ["notepad.exe"] = Notepad,
        ["mspaint.exe"] = Paint,
        ["chrome.exe"] = Chromium,
        ["msedge.exe"] = Chromium,
        ["brave.exe"] = Chromium,
    };

    /// <summary>这个程序有没有自带的表。</summary>
    public static bool Covers(string? exeFileName) => exeFileName is not null && Apps.ContainsKey(exeFileName);

    /// <summary>
    /// 这个程序（exe 的文件名）自带的那张表，翻成界面语言；没有的给空的。位置是「第几组、组里第几项」，组名当顶层菜单（面板照菜单分组画）。
    /// </summary>
    public static IReadOnlyList<MenuShortcut> For(string? exeFileName)
    {
        if (exeFileName is null || !Apps.TryGetValue(exeFileName, out var groups))
        {
            return Array.Empty<MenuShortcut>();
        }

        var result = new List<MenuShortcut>();
        for (var group = 0; group < groups.Length; group++)
        {
            var name = Loc.T(groups[group].Group);
            for (var index = 0; index < groups[group].Items.Length; index++)
            {
                var (title, keys) = groups[group].Items[index];
                result.Add(new MenuShortcut(name, Array.Empty<string>(), Loc.T(title), keys, new[] { group, index })
                {
                    Source = MenuSource.Catalog,
                });
            }
        }

        return result;
    }
}
