// 设置 › 通用「顶部胶囊」一组最后一行：文件暂存（PLAN-v57 R322，mac 刘海岛「点刘海」一节的同名开关；Shell/NoticeShelf.cs、ShelfCatcher.cs）。
// 不跟着「提示显示在」变灰：同这一组别的行，只在屏幕顶部时才有用写在这一组的说明和 ⓘ 里。
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildShelfRow()
    {
        var settings = SettingsService.Current;
        // 关掉：不再认拖过来的文件、胶囊收走；架子上的留着，再打开都还在。SettingsService.Changed 自己跟上（NoticeActivities）
        Anchor("general.capsuleShelf", AddToggle(T("文件暂存"), T("拖着文件靠近屏幕顶部正中，先放在这里"), settings.IslandShelf, isOn =>
        {
            settings.IslandShelf = isOn;
            SettingsService.Save();
        }, T("拖着文件靠近屏幕顶部正中时胶囊长出一格，松手就放进去；点胶囊能打开、拖走、共享。只记位置、不拷贝文件：原文件被删或挪走，就从这里消失。拖到别处后从这里拿掉，按住 Ctrl 或 Alt 拖的留着。以管理员身份运行的程序里的文件拖不进来。")));
    }
}
