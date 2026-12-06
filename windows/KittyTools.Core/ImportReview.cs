// 导入 / 从备份恢复之前要先说的（PLAN-v9 G2 G3，照 mac Settings/SettingsTransfer.swift 的 ImportSheet 和 SettingsBackup.title）：
// - Warnings：会让剪贴板历史留得更少、隐私保护变弱的，各一句（只看 Windows 导出的「设置」，mac 的那一类本来就不导）；
//   会打开抢先体验的也说一句（PLAN-v35 D5，mac e772f475 privacyLosses「会打开抢先体验」：从关变开 = 会收到、装上还没正式发布的版本）；
// - Addresses：文件里的翻译服务会把要翻的字发到的自己填的地址（去重，不省略）；
// - BackupTitle：备份清单里一份的名字（「10 月 7 日（昨天）」「导入前 · 10 月 8 日（今天） 15:30」；PLAN-v37 B：整句带参数，日期是格式项）。
// 给人看的字都包了 T（PLAN-v37 B）；文件名前缀 DailyPrefix / BeforeImportPrefix 是认文件用的，永远不翻。
using System.Globalization;
using System.Text.Json;

namespace KittyTools.Core;

public static class ImportReview
{
    public const string DailyPrefix = "Kitty Tools 自动备份 ";

    public const string BeforeImportPrefix = "Kitty Tools 导入前 ";

    /// <param name="earlyAccess">本机现在开没开抢先体验（默认当开着：不说这一句）。</param>
    public static List<string> Warnings(
        SettingsArchive archive, int retentionDays, bool blockSensitive, IReadOnlyCollection<string> excludedApps,
        bool earlyAccess = true)
    {
        var warnings = new List<string>();
        if (archive.WindowsSettings is not { } preferences)
        {
            return warnings;
        }

        if (preferences.TryGetValue("clipboardRetentionDays", out var days) && days.ValueKind == JsonValueKind.Number &&
            days.TryGetInt32(out var incoming) && incoming > 0 && (retentionDays <= 0 || incoming < retentionDays))
        {
            warnings.Add(T("剪贴板的普通历史会改成只留 {0} 天，更早的会清掉", incoming));
        }

        if (blockSensitive && preferences.TryGetValue("clipboardBlockSensitive", out var sensitive) &&
            sensitive.ValueKind == JsonValueKind.False)
        {
            warnings.Add(T("会关掉「不记录疑似密钥和银行卡号」"));
        }

        if (preferences.TryGetValue("clipboardExcludedApps", out var apps) && apps.ValueKind == JsonValueKind.Array)
        {
            var kept = apps.EnumerateArray()
                .Where(app => app.ValueKind == JsonValueKind.String)
                .Select(app => app.GetString()!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var dropped = excludedApps.Count(app => !kept.Contains(app));
            if (dropped > 0)
            {
                warnings.Add(T("「不记录这些应用里的复制」会少掉 {0} 个应用", dropped));
            }
        }

        // 同步表里的那几项在文件里写成同步记录的原文（ArchiveService R84）：布尔是 "true" / "false"
        if (!earlyAccess && preferences.TryGetValue("pref:updateEarlyAccess", out var early) &&
            early.ValueKind == JsonValueKind.String && early.GetString() == "true")
        {
            warnings.Add(T("会打开抢先体验（收到还没正式发布的版本）"));
        }

        return warnings;
    }

    public static List<string> Addresses(SettingsArchive archive)
        => archive.TranslateServices?
               .Select(service => service.BaseUrl?.Trim())
               .Where(url => !string.IsNullOrEmpty(url))
               .Select(url => url!)
               .Distinct(StringComparer.OrdinalIgnoreCase)
               .ToList()
           ?? new List<string>();

    /// <summary>备份文件名 → 清单里的名字；认不出的返回 null（不列）。</summary>
    public static string? BackupTitle(string fileName, DateTime now)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        if (name.StartsWith(DailyPrefix, StringComparison.Ordinal) &&
            DateTime.TryParseExact(name[DailyPrefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var day))
        {
            return Day(day, now);
        }

        if (name.StartsWith(BeforeImportPrefix, StringComparison.Ordinal) &&
            DateTime.TryParseExact(name[BeforeImportPrefix.Length..], "yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var at))
        {
            return T("导入前 · {0} {1:HH:mm}", Day(at, now), at);
        }

        return null;
    }

    /// <summary>「10 月 7 日（昨天）」：今天 / 昨天 / N 天前。</summary>
    private static string Day(DateTime day, DateTime now)
    {
        var ago = (now.Date - day.Date).Days;
        var relative = ago switch
        {
            <= 0 => T("今天"),
            1 => T("昨天"),
            _ => T("{0} 天前", ago),
        };
        return T("{0:M 月 d 日}（{1}）", day, relative);
    }
}
