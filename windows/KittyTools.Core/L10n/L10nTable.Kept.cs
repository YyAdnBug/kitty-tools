// mac 0.10.6 之后删掉或改了说法、Windows 还在用的那一句的英文（PLAN-v47 重新从 mac 0.12.0 导表时留下的）。
// 哪一句在 Windows 上也不用了，就从这里删掉；一条都不剩时把文件和 Parts 里那一行一起删。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Kept() =>
    [
        ("等着下一条提醒；一条都没有时什么都不跑", "Waits for the next reminder; nothing runs when there are none"),
        // mac 0.12.1（bc65341e）删掉、Windows 这会儿还在用的（PLAN-v62；各块换掉说法时顺手删）
        ("钉住剪贴板内容", "Pin Clipboard Content"),
        ("这个文件夹", "This folder"),
        ("{0} · 这个文件夹", "{0} · This folder"),
        ("翻译：盖回原图", "Translate: On the Image"),
        ("翻译：在浮窗里看", "Translate: In the Panel"),
        ("删掉 {0} 条？", "{0|Delete {0} item?|Delete {0} items?}"),
        ("历史里这几条连同留着的原图一起删掉，不能撤销；已经存到文件夹里的文件不动。", "These history items and their originals will be deleted. This can’t be undone. Files already saved to folders aren’t affected."),
        ("找出手机号、邮箱、银行卡号、身份证号，自动打码", "Finds phone numbers, emails, bank card numbers, and ID numbers and blurs them"),
        ("App 图标的样子，颜色不变", "Looks like the app icon, in full color"),
        ("封面的颜色：跟着每首歌的封面变", "Artwork color follows each song’s artwork"),
        ("不缩成药丸，标签一直排在边上", "Tabs stay along the edge instead of collapsing into a pill"),
        ("不显示药丸", "Hide the pill"),
        ("边上什么都不画，鼠标靠过去照样展开", "Nothing is drawn on the edge; moving the pointer there still expands the tabs"),
        ("打开的便签 {0} × {1}", "Note opens at {0} × {1}"),
        ("工具栏的「识字」在图上挑着拷", "“Capture Text” lets you pick lines"),
        ("工具栏的「识字」认出来整段拷走", "“Capture Text” copies everything"),
        ("只用快捷键或主界面叫出来", "Only with a shortcut or from Home"),
        ("译文按原来的位置盖回图上", "Placed over the original text"),
        ("在翻译浮窗里看，能对比几个服务", "In the translation panel, to compare services"),
        ("每扇窗口一张缩略图", "A thumbnail for each window"),
        ("一排放得下更多", "Fits more in a row"),
        ("缩略图看得清，也不占地方", "Clear thumbnails without taking much space"),
        ("缩略图最大", "Largest thumbnails"),
        ("鼠标所在的屏幕", "Display with the Pointer"),
        ("前台窗口所在的屏幕", "Display with the Front Window"),
        ("切到选中的窗口", "Switches to the selected window"),
        ("和别的窗口一样按顺序列", "In order like any other window"),
        ("淡一点，排在最后面", "Dimmed, at the end"),
        ("切换器里看不到它们", "They don’t appear in the switcher"),
        ("{0}插件没添加，先不同步；到 设置 › 插件 里添加就接着同步", "The {0} plugin isn’t added, so it isn’t synced for now; add it in Settings › Plugins to resume"),
        ("{0}关着，先不同步；到 设置 › 通用 › 功能 里打开就接着同步", "{0} is off, so it isn’t synced for now; turn it on in Settings › General › Features to resume"),
        ("关掉就是纯列表，一屏多露出几行。", "Turn it off for a plain list that shows more rows."),
        ("图片条目显示成一张小图，选中时原地放大", "Image entries show a small picture that enlarges in place when selected"),
        ("关掉就和别的条目一样，行首一个小方块，一屏多露出几行。", "Turn it off to show images like other entries, as a small square, so more rows fit."),
        ("没找到书签文件", "No bookmarks file found"),
        ("停在侧栏、按钮上就框出那一块", "Outlines sidebars, buttons, and more"),
        ("不压暗、不染色，取色时打开", "No dimming or tint, for picking colors"),
        ("带透明边和阴影，四角照窗口自己的", "Shadow and clear edges, window’s own corners"),
        ("和启动器命令「{0}」重复", "Already used by the Launcher command “{0}”"),
        ("连网页里的也认", "Also in Web Pages"),
    ];
}
