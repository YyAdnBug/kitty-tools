// 英文表的「Notes」区（PLAN-v37 §2）：E：便签、提醒、状态屏、插件、关于、欢迎引导、更新日志。
// 一条一个 ("中文原文", "English")，键和代码里 T("…") 的字一字不差（带参数的写 {0}）；复数写 {k|一个时|别的}，
// 显式 id 写 ("<族>.<名>", "English")。mac 表里已经有、英文也合适的不用再写；mac 的英文说的是 mac 的东西时在这里另写一条盖过去。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Notes() =>
    [
    ];
}
