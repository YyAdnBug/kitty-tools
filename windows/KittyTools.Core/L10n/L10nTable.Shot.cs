// 英文表的「Shot」区（PLAN-v50，块 shot：在图上选字、涂黑、不透明、晾衣绳从哪里叫出来、拖开）：并行开发的几块各写各的文件。
// 译文照 mac 0.12.0 的 Localizable.xcstrings（ceee2ff9、80a58550、4e945a77、91eb61b7）；mac 说的 ⌘C、菜单栏、刘海换成 Windows 的说法。
// 写法同别的区（L10nTable.cs 文件头）：一条一个 ("中文原文", "English")，复数写 {k|一个时|别的}。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Shot() =>
    [
        // ---- 在图上选字
        ("Ctrl+C 拷贝", "Ctrl+C to copy"),
        ("拷贝全部文字：认出来就整段拷走，有二维码时拷它的内容。在图上选字：把认出的字标在截图上，拖动挑要的几句，Ctrl+C 或 Enter 拷贝；没选就拷全部。识字按钮右边的 ▾ 里也能切换。",
            "Copy All Text copies all recognized text at once, or a QR code’s contents if there is one. Select Text in Image marks the recognized text on the screenshot so you can drag to select the lines you want, then press Ctrl+C or Enter to copy; if nothing is selected, all text is copied. You can also switch with the ▾ next to the Capture Text button."),

        // ---- 一次截几扇窗口（mac 按 ⌘）
        ("Ctrl 单击选几扇窗口", "Ctrl-click to pick several windows"),
        ("松开 Ctrl 一起截", "Release Ctrl to capture them together"),

        // ---- 贴进 App（mac 是 ⌘V）
        ("已拷贝，按 Ctrl+V 粘贴", "Copied. Press Ctrl+V to paste"),

        // ---- 晾衣绳从哪里叫出来（mac 说菜单栏、刘海，Windows 说屏幕最上沿、顶部胶囊）
        ("停在屏幕顶边左半边", "Hover on the left half of the top edge"),
        ("停在屏幕顶边右半边", "Hover on the right half of the top edge"),
        ("停在屏幕顶边任意处", "Hover anywhere on the top edge"),
        ("屏幕最上沿从左边到正中", "The very top of the screen, from the left to the middle"),
        ("屏幕最上沿从正中到右边，最大化窗口的关闭按钮在这边，容易误触",
            "The very top of the screen, from the middle to the right, where a maximized window’s Close button is, so it triggers more easily"),
        ("屏幕最上沿哪儿都行，刘海岛除外", "Anywhere along the very top of the screen except the Notch"),
        ("指针在那一段上停住一会儿，绳子就从屏幕顶上滑下来；停多久在「高级」里改。在最上沿按过鼠标、菜单开着时不出来，刘海岛占着的那一块归胶囊。也能在快捷键页设一个快捷键，或者从主界面叫出来。",
            "Rest the pointer there and the line slides down from the top of the screen; change how long in “Advanced”. It stays up after you click along the top edge and while a menu is open, and the part under the top capsule belongs to the capsule. You can also set a shortcut on the Shortcuts page or bring it down from Home."),
        ("指针在屏幕最上沿停住这么久，晾衣绳才滑下来", "How long the pointer rests at the very top of the screen before Clothesline slides down"),
        ("挪动了就重新计时，所以沿着屏幕顶边划过去不会叫出来。", "Moving the pointer restarts the wait, so sweeping along the top edge won’t bring it down."),
        // 标注窗口、速查表
        ("复制一份选中的标注（按住 Alt 拖动同样）", "Duplicate the selected annotation (or Alt-drag)"),
        ("裁剪：拖边框或手柄调整，Enter 完成，Esc 取消", "Crop: drag the edges or handles, press Enter to finish, Esc to cancel"),
        ("数字键 1 到 0 选标注工具，Delete 删除选中的，Ctrl+Z 撤销，Enter 拷贝",
            "Number keys 1 to 0 choose an annotation tool, Delete deletes the selected one, Ctrl+Z undoes, Enter copies"),
    ];
}
