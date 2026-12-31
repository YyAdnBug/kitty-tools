// 英文表的「Clip」区（PLAN-v40，块 2：剪贴板的转换、粘贴队列、暂停记录 ▸、第七轮体检第 1 批）：并行开发的几块各写各的文件，主会话并的时候不撞。
// 译文照 mac 0.11.0 的 Localizable.xcstrings（a57ba750、b6e5cc9a、8dc4b540），mac 说的 ⌘K / ⌘V、辅助功能换成 Windows 的说法。
// 写法同别的区（L10nTable.cs 文件头）：一条一个 ("中文原文", "English")，复数写 {k|一个时|别的}。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Clip() =>
    [
        // ---- 剪贴板 Ctrl+K「转换 ›」（R200）
        ("转换", "Transform"),
        ("大写", "Uppercase"),
        ("小写", "Lowercase"),
        ("首字母大写", "Capitalize Words"),
        ("去掉首尾空白和空行", "Clean Up Whitespace"),
        ("合成一行", "Join into One Line"),
        ("繁体转简体", "To Simplified Chinese"),
        ("简体转繁体", "To Traditional Chinese"),
        ("URL 编码", "URL Encode"),
        ("URL 解码", "URL Decode"),
        ("Base64 编码", "Base64 Encode"),
        ("Base64 解码", "Base64 Decode"),
        ("JSON 排版", "Pretty-Print JSON"),
        ("JSON 压成一行", "Minify JSON"),
        ("搜索转换", "Search transforms"),
        ("没有匹配的转换", "No matching transforms"),

        // ---- 设置 › 剪贴板「搜索框右边显示收藏和收藏夹」（PLAN-v48，标题和副标题在 mac 导入的表里，这一段的键换成 Windows 的）
        ("一排是全部、收藏、各个收藏夹和片段，放不下的收进「更多」；Shift+Tab、Ctrl+← Ctrl+→ 也能换。关着时收藏和收藏夹照旧按 Tab 筛选，Shift+Tab 在全部、收藏、片段之间换。卡片样式的顶栏一直有这一排。",
            "A row of All, Favorites, each collection and Snippets; what doesn’t fit goes under “More”. Shift+Tab and Ctrl+← Ctrl+→ switch too. When off, filter favorites and collections with Tab as before, and Shift+Tab cycles All, Favorites and Snippets. The card style’s top bar always has this row."),

        // ---- 片段改成插件（PLAN-v48）：mac 说的「App」换成「程序」，别的几句在 mac 导入的表里
        ("给片段设一个关键词，在任何程序里打出来就换成全文；输密码时、你指定的程序里不展开",
            "Give a snippet a keyword and typing it in any app replaces it with the full text — but not while you type a password, or in apps you exclude"),

        // ---- 速查表的剪贴板那一组（PLAN-v48）：说法照 mac，键换成 Windows 的
        ("打开 / 关闭操作菜单（→ 要在搜索词末尾按；在「移到收藏夹 ›」上按 → 或 Enter 进去）",
            "Show / hide the actions menu (→ only at the end of the search text; press → or Enter on “Move to Collection ›” to go in)"),
        ("删除选中的（管理收藏夹里是 Ctrl+Delete，条目留在收藏里）",
            "Delete the selected items (in Manage Collections it’s Ctrl+Delete; items stay in Favorites)"),
        ("管理收藏夹里：选择 / 给选中的改名（双击同样；输入框里有字时 Enter 是新建）",
            "In Manage Collections: choose / rename the selected one (or double-click; with text in the field, Enter creates a new one)"),

        // ---- 管理收藏夹（PLAN-v48）
        ("删除（Ctrl+Delete）", "Delete (Ctrl+Delete)"),

        // ---- 粘贴队列（R201）
        ("排成队列", "Queue for Pasting"),
        ("没能排成队列", "Couldn’t queue for pasting"),
        ("粘贴下一条", "Paste Next"),
        ("停止粘贴队列", "Stop Paste Queue"),
        ("粘贴队列 {0}", "Paste Queue {0}"),
        ("粘贴队列已粘完", "Paste queue finished"),
        ("粘贴队列到最后一条了", "Paste queue is at the last item"),
        ("粘贴队列已停止", "Paste queue stopped"),
        ("剪贴板换成了别的内容", "The clipboard now holds something else"),
        ("每按一次 Ctrl+V 粘一条，粘完自动换下一条", "Each Ctrl+V pastes the next item in turn"),
        ("现在听不到 Ctrl+V，用「粘贴下一条」换下一条", "Can’t hear Ctrl+V right now; use “Paste Next” to move on"),
        ("没有排着的粘贴队列", "No paste queue"),
        ("在剪贴板历史里多选几条，Ctrl+K「排成队列」", "Select several items in Clipboard History, then Ctrl+K “Queue for Pasting”"),
        ("剪贴板 Ctrl+K「排成队列」后按它粘下一条；平时直接按 Ctrl+V 就会自动换下一条",
            "After Ctrl+K “Queue for Pasting” in Clipboard History, press it to paste the next item. Usually Ctrl+V moves on by itself"),

        // ---- 暂停记录剪贴板 ▸、忽略下一次复制（R202）
        ("忽略下一次复制", "Ignore Next Copy"),
        ("15 分钟", "15 Minutes"),
        ("直到我恢复", "Until I Resume"),
        ("暂停的时间到了", "The pause is over"),
        ("复制的内容不进历史，{0:t} 自动恢复", "What you copy isn’t saved to history. Resumes at {0:t}."),
        ("照常记录剪贴板", "Clipboard recording continues"),
        ("下一次复制不记录", "Your next copy won’t be recorded"),
        ("复制一次之后照常记录", "Recording resumes after one copy"),
        ("这一次复制没有记录", "That copy wasn’t recorded"),
        ("之后照常记录", "Recording continues as usual"),
        ("等着下一次复制", "Waiting for the next copy"),

        // ---- 托盘菜单对 mac（R204）
        ("恢复提醒（暂停到明天 {0:H:mm}）", "Resume Reminders (Paused Until Tomorrow {0:t})"),
        ("提醒暂停到明天 {0:H:mm}", "Reminders paused until tomorrow at {0:t}"),

        // ---- 片段的编辑和填空（R205）：mac 说的「App」换成「程序」
        ("关键词（可选，如 ;mail：在任何程序里打出它就换成这段）", "Keyword (optional, like ;mail: type it in any app to replace it with this)"),
        ("如 ;mail：在任何程序里打出它就换成这段", "Like ;mail: type it in any app to replace it with this"),

        // ---- 底栏「上次以来 N 条没记录」（R203，mac U7）
        ("上次以来 {0} 条没记录：{1}", "{0|Skipped {0} copy: {1}|Skipped {0} copies: {1}}"),
        ("疑似密钥", "likely secrets"),
        ("超长文字", "huge text"),
        ("太大的图片", "large images"),

        // ---- 打关键词展开片段：借剪贴板之前没存全（PLAN-v68 §8）
        ("展开要借用剪贴板，里面原来的内容这次没存下来", "Expanding borrows the clipboard, and what’s on it couldn’t be saved this time"),
    ];
}
