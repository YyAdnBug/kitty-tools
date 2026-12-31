// 导入 / 从备份恢复之前要先说的（PLAN-v9 G2 G3，照 mac Settings/SettingsTransfer.swift 的 ImportSheet 和 SettingsBackup.title）：
// - HistoryCuts：会让历史留得更少的，各一句；PrivacyLosses：隐私保护变弱、会往外发、会自己下载的，各一小段（拼进「导入后隐私保护会
//   比现在弱：…」）；AddedPlugins：会添加的插件（mac keepsLessHistory / privacyLosses / addedPlugins）。只看 Windows 导出的「设置」，
//   mac 的那一类本来就不导；文件里没有的键导入时不动它，不说。以后加了「导入后会删数据、会把数据发出去、会关掉保护」的设置，往这里补；
// - Addresses：文件里的翻译服务会把要翻的字和密钥发到的自己填的地址（mac customHosts：只列主机，开着的排前面，去重，不省略）；
// - BackupTitle：备份清单里一份的名字（「10 月 7 日（昨天）」「导入前 · 10 月 8 日（今天） 15:30」；PLAN-v37 B：整句带参数，日期是格式项）。
// 给人看的字都包了 T（PLAN-v37 B）；文件名前缀 DailyPrefix / BeforeImportPrefix 是认文件用的，永远不翻。
using System.Globalization;
using System.Text.Json;
using KittyTools.Core.Sync;

namespace KittyTools.Core;

public static class ImportReview
{
    public const string DailyPrefix = "Kitty Tools 自动备份 ";

    public const string BeforeImportPrefix = "Kitty Tools 导入前 ";

    /// <param name="current">这台电脑现在的设置，写法同文件（App 用 ArchiveService.Build 只带「设置」那一类）：两边读同一个键来比。</param>
    public static List<string> HistoryCuts(SettingsArchive archive, SettingsArchive current)
    {
        var cuts = new List<string>();
        if (Compare(archive, current) is not { } settings)
        {
            return cuts;
        }

        if (settings.Smaller("clipboardHistoryRetentionDays", "clipboardRetentionDays") is { } days)
        {
            cuts.Add(T("剪贴板的普通历史会改成只留 {0} 天，更早的会清掉", days));
        }

        if (settings.Smaller("clipboardImageCacheMaxMb", "clipboardImageBudgetMB") is { } budget)
        {
            cuts.Add(T("剪贴板的图片会改成最多占 {0} MB，超出的会清掉", budget));
        }

        if (settings.Smaller("translateHistoryLimit") is { } limit)
        {
            cuts.Add(T("翻译历史会改成只留 {0} 条，更早的会清掉", limit));
        }

        if (settings.TurnsOn("clipboardClearOnExit"))
        {
            cuts.Add(T("退出 Kitty Tools 时会清空剪贴板的普通历史"));
        }

        if (settings.TurnsOn("clipboardClearOnLock"))
        {
            cuts.Add(T("锁屏时会清空剪贴板的普通历史"));
        }

        return cuts;
    }

    public static List<string> PrivacyLosses(SettingsArchive archive, SettingsArchive current)
    {
        var losses = new List<string>();
        if (Compare(archive, current) is not { } settings)
        {
            return losses;
        }

        if (settings.TurnsOff("clipboardBlockSensitive", "clipboardBlockSensitive"))
        {
            losses.Add(T("会关掉「不记录疑似密钥和银行卡号」"));
        }

        if (settings.Dropped("ClipboardExcludedApps", "clipboardExcludedApps") is > 0 and var dropped)
        {
            losses.Add(T("「不记录这些应用里的复制」会少掉 {0} 个应用", dropped));
        }

        if (settings.TurnsOn("feature.clipboard"))
        {
            losses.Add(T("会开始记录剪贴板"));
        }

        // 复制即译跑不跑看两样：翻译开着、复制即译开着（只比其中一样会漏掉「翻译从关变开」）
        if (settings.After("feature.translate") && settings.After("translateClipboardMonitor", "copyTranslate") &&
            !(settings.Now("feature.translate") && settings.Now("translateClipboardMonitor", "copyTranslate")))
        {
            losses.Add(T("会打开复制即译（复制的外语文字自动发给翻译服务）"));
        }

        if (settings.TurnsOn("emojiPackDownloads", "emojiPackDownloads"))
        {
            losses.Add(T("会自动下载挑的表情的动画"));
        }

        // 歌词从不显示变成显示 = 放的每首歌的歌名、艺人都发出去（PLAN-v67）
        var (lyrics, shown) = settings.Text("islandLyrics");
        if (lyrics == IslandLyrics.Off && shown != IslandLyrics.Off)
        {
            losses.Add(T("会打开歌词（放的歌的歌名和艺人会发给 lrclib.net）"));
        }

        if (settings.TurnsOn("updateEarlyAccess"))
        {
            losses.Add(T("会打开抢先体验"));
        }

        return losses;
    }

    /// <summary>导入后会添加的插件（键，同 PluginCatalog.Keys）：文件里添加着、这台现在没添加。</summary>
    public static List<string> AddedPlugins(SettingsArchive archive, SettingsArchive current)
        => Compare(archive, current) is { } settings
            ? PluginCatalog.Keys.Where(plugin => settings.TurnsOn("feature." + plugin)).ToList()
            : new List<string>();

    private static Comparison? Compare(SettingsArchive archive, SettingsArchive current)
        => archive.WindowsSettings is { } incoming ? new Comparison(incoming, current.WindowsSettings ?? new()) : null;

    /// <summary>文件里的设置和这台现在的设置比一项。键：同步对照表里的（不带 pref:），和设置导出原来的旧键名。</summary>
    private sealed class Comparison(Dictionary<string, JsonElement> incoming, Dictionary<string, JsonElement> current)
    {
        /// <summary>
        /// 一项在这份设置里的值。两种写法都在文件里（ArchiveService R84）：旧键名先落、同步的那份后落，后一份落不下时留着前一份——
        /// 两份不一样的（改过的文件）都算数，宁可多说一句。
        /// </summary>
        private static IEnumerable<SettingValue> Values(Dictionary<string, JsonElement> settings, string key, string? legacy)
        {
            var id = SettingsSyncMap.PrefPrefix + key;
            if (settings.TryGetValue(id, out var wire) && wire.ValueKind == JsonValueKind.String &&
                (SettingsSyncMap.FindShared(id) ?? SettingsSyncMap.FindWindows(id))?.Incoming(wire.GetString()!) is { } synced)
            {
                yield return synced;
            }

            if (legacy is null || !settings.TryGetValue(legacy, out var raw))
            {
                yield break;
            }

            if (raw.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                yield return SettingValue.Of(raw.GetBoolean());
            }
            else if (raw.ValueKind == JsonValueKind.Number && raw.TryGetInt64(out var number))
            {
                yield return SettingValue.Of(number);
            }
            else if (raw.ValueKind == JsonValueKind.Array)
            {
                yield return SettingValue.Of(raw.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!));
            }
        }

        public bool Now(string key, string? legacy = null) => Values(current, key, legacy).Any(value => value.Flag);

        /// <summary>导入以后开不开：文件里没有这一项就还是现在的。</summary>
        public bool After(string key, string? legacy = null)
        {
            var values = Values(incoming, key, legacy).ToList();
            return values.Count == 0 ? Now(key, legacy) : values.Any(value => value.Flag);
        }

        public bool TurnsOn(string key, string? legacy = null) => After(key, legacy) && !Now(key, legacy);

        public bool TurnsOff(string key, string? legacy = null)
            => Now(key, legacy) && Values(incoming, key, legacy).Any(value => !value.Flag);

        /// <summary>一项选单导入前后各是什么；没有的当默认值 off。</summary>
        public (string Now, string After) Text(string key)
        {
            var now = Values(current, key, null).FirstOrDefault()?.Text ?? IslandLyrics.Off;
            return (now, Values(incoming, key, null).FirstOrDefault()?.Text ?? now);
        }

        /// <summary>上限变小了：新的上限；没变小是 null。0 = 不限（两边都是）。</summary>
        public long? Smaller(string key, string? legacy = null)
        {
            var old = Values(current, key, legacy).Select(value => value.Number).FirstOrDefault();
            var smaller = Values(incoming, key, legacy).Select(value => value.Number)
                .Where(number => number > 0 && (old <= 0 || number < old))
                .ToList();
            return smaller.Count == 0 ? null : smaller.Min();
        }

        /// <summary>名单里少掉几个（大小写不算）。</summary>
        public int Dropped(string key, string? legacy = null)
        {
            var old = Values(current, key, legacy).FirstOrDefault()?.Texts ?? Array.Empty<string>();
            return Values(incoming, key, legacy)
                .Select(value => old.Count(item => !value.Texts.Contains(item, StringComparer.OrdinalIgnoreCase)))
                .DefaultIfEmpty(0)
                .Max();
        }
    }

    /// <summary>
    /// 只列主机（带端口）：整段地址太长会掐掉，「https://api.openai.com@evil.com」也容易看错；认不出主机的把填的原样列出来，不跳过。
    /// </summary>
    public static List<string> Addresses(SettingsArchive archive)
        => (archive.TranslateServices ?? new())
            .OrderBy(service => service.On != true)
            .Select(service => service.BaseUrl?.Trim() ?? string.Empty)
            .Where(url => url.Length > 0)
            .Select(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.Authority : url)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>备份文件名 → 清单里的名字；认不出的返回 null（不列）。</summary>
    public static string? BackupTitle(string fileName, DateTime now)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        if (DailyDay(fileName) is { } day)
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

    /// <summary>每天自动备份那一份是哪天的；不是（导入前的、另存的带编号的）给 null。</summary>
    public static DateTime? DailyDay(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        return name.StartsWith(DailyPrefix, StringComparison.Ordinal) &&
            DateTime.TryParseExact(name[DailyPrefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;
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
