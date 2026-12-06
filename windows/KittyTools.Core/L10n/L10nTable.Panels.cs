// 英文表的「Panels」区（PLAN-v37 §2）：C：剪贴板、启动器、翻译、主界面、托盘图标的提示，启动器和设置搜索认英文。
// 一条一个 ("中文原文", "English")，键和代码里 T("…") 的字一字不差（带参数的写 {0}）；复数写 {k|一个时|别的}，
// 显式 id 写 ("<族>.<名>", "English")。mac 表里已经有、英文也合适的不用再写；mac 的英文说的是 mac 的东西时在这里另写一条盖过去。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Panels() =>
    [
    ];
}
