// 设置写进日志和诊断包的样子（PLAN-v58，照 mac AppDelegate+Logging.swift 的 loggedValue / settingChanges、Diagnostics.changedSettings）：
// 只有键名和开关 / 数字 / 短选项 / 快捷键的组合；自己写的文字、名单、列表不写原文，只写 <text> / <changed>。纯函数，配单测 SettingLogTests。
using KittyTools.Core.Sync;

namespace KittyTools.Core;

public static class SettingLog
{
    private const int MaxOption = 32;

    /// <summary>键名：和 mac 互认的写 mac 的偏好键，别的写 Windows 自己的；快捷键是「hotkey:动作」「shotkey:键」。</summary>
    public static string Name(SettingKey key)
        => key.Id.StartsWith(SettingsSyncMap.PrefPrefix, StringComparison.Ordinal) ? key.Id[SettingsSyncMap.PrefPrefix.Length..] : key.Id;

    /// <summary>
    /// 一个值的样子。option：选项（默认值是一个非空的串：位置、格式、主题……），短值照写；默认是空的文字是用户自己填的（别名、要跳过的名字）。
    /// </summary>
    public static string Value(SettingValue? value, bool option = true)
    {
        if (value is null)
        {
            return "<default>";
        }

        return value.Type switch
        {
            SettingType.Bool => value.Flag ? "on" : "off",
            SettingType.Int or SettingType.Double => value.Encode(),
            SettingType.Text => option && value.Text.Length <= MaxOption && value.Text.All(IsPlain) ? value.Text : "<text>",
            _ => "<changed>",
        };

        static bool IsPlain(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-';
    }

    /// <summary>old 和 now 之间变了的（now 里新有的也算），一个一行「键 = 值」，按键名排。options：哪些键是选项。</summary>
    public static IReadOnlyList<string> Changes(
        IReadOnlyDictionary<string, SettingValue?> old, IReadOnlyDictionary<string, SettingValue?> now, IReadOnlySet<string> options)
        => now
            .Where(pair => !old.TryGetValue(pair.Key, out var before) || !Equals(before, pair.Value))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key} = {(IsHotKey(pair.Key) ? Keys(pair.Value) : Value(pair.Value, options.Contains(pair.Key)))}")
            .ToList();

    private static bool IsHotKey(string name)
        => name.StartsWith(SettingsSyncMap.HotKeyPrefix, StringComparison.Ordinal) ||
           name.StartsWith(SettingsSyncMap.ShotKeyPrefix, StringComparison.Ordinal);

    /// <summary>快捷键：HotKeyRules.Format 写出来的组合（Alt+C），不是用户的字，照写；清除了的是 none。</summary>
    private static string Keys(SettingValue? value) => value is { Text.Length: > 0 } ? value.Text : "none";
}
