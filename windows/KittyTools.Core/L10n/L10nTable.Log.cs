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
        // ---- 外部推送的「更多例子」（NotifyExamples）
        ("命令提示符", "Command Prompt"),
        ("在 PowerShell 窗口或 .ps1 脚本里跑这一行", "Run this line in a PowerShell window or a .ps1 script"),
        ("在命令提示符里跑这一行；写进 .bat、.cmd 文件时，每个 % 要写成 %%", "Run this line in Command Prompt. In a .bat or .cmd file, write each % as %%"),
        ("并进 %USERPROFILE%\\.claude\\settings.json：等你确认时带上它说的话，每一轮跑完再发一条",
            "Merge into %USERPROFILE%\\.claude\\settings.json: shows what it says when it needs you, and sends another notice after every turn"),
        ("加在 %USERPROFILE%\\.codex\\config.toml 的最前面：每一轮跑完发一条",
            "Add at the top of %USERPROFILE%\\.codex\\config.toml: sends a notice after every turn"),
    ];
}
