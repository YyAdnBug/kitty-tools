// 日志、诊断包、测试版频道、更新检查、外部推送的例子（PLAN-v58）里 mac 表没有、或者 mac 的英文说的是 mac 的东西的那几句。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Log() =>
    [
        // ---- 日志窗口的功能名（LogAreas）
        ("自检", "Self-Test"),
        // ---- 诊断包和反馈
        ("诊断包已存到桌面（资源管理器里选中了），拖进来就行", "The diagnostics zip is on your Desktop (selected in File Explorer). Drag it in here."),
        ("诊断包在资源管理器里选中了", "The diagnostics zip is selected in File Explorer"),
        ("版本、芯片、系统、语言和开着的功能", "Version, chip, system, language, and features that are on"),
    ];
}
