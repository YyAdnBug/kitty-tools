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
        ("封面的颜色：跟着每首歌的封面变", "Artwork color follows each song’s artwork"),
        ("不显示药丸", "Hide the pill"),
        ("译文按原来的位置盖回图上", "Placed over the original text"),
        ("在翻译浮窗里看，能对比几个服务", "In the translation panel, to compare services"),
        ("没找到书签文件", "No bookmarks file found"),
        ("和启动器命令「{0}」重复", "Already used by the Launcher command “{0}”"),
    ];
}
