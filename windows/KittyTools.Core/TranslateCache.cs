// 翻译浮窗的短时缓存（PLAN-v29 R125，照 mac Translate/TranslateCache.swift 76d734ce，issue #70）：同一个服务（整份配置）、同一次请求
// （预处理后的原文、源、目标、单词模式、讲解）5 分钟内再翻，直接给上次完整翻好的结果，不再请求服务。纯函数式的小类，由 TranslateCoordinator 拿着：
// - 只在内存里：不落盘、不进日志 / 备份 / 同步；锁屏、清空翻译历史时清空（Clear），退出时自然没了。
// - 只存完整翻完的：出错、截断、被取消、空结果都不存（调用方在卡片变成 Done 且有字时才 Store）。
// - 只给翻译浮窗用：「划词翻译并替换」、截图盖回不查也不存（重做多半是嫌上次的不好）。
// - 键是整份配置（Key 的 service 那一段由调用方给：服务的非密钥字段编成一行，比如 ServiceSync.Service 的那种写法）：
//   改了模型、地址、附加要求、讲解开关、名字……自然对不上；密钥不在键里（只存翻成功的，换密钥不影响）。
// - 卡片「重新翻译」、Ctrl+R 绕过并用新结果覆盖（大模型每次的说法可能不一样）。
// - 5 分钟从存进去那一刻算（命中不续期）；超过 50 条丢最久没用到的。时间由调用方给（Environment.TickCount64：睡眠也走，同 mac ContinuousClock）。
namespace KittyTools.Core;

public sealed class TranslateCache
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public const int Limit = 50;

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public int Count => _entries.Count;

    /// <summary>
    /// 键：服务（整份非密钥配置）+ 请求。各段之间用 U+001F 隔开（原文里有也不会拼出同一个键：每段前面带长度）。
    /// from 是 null = 自动检测。
    /// </summary>
    public static string Key(string service, string text, string? from, string to, bool isWord, bool explains)
    {
        static string Part(string value) => value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + value;
        return string.Join('\u001F', Part(service), Part(text), Part(from ?? string.Empty), Part(to), isWord ? "w" : "-",
            explains ? "e" : "-");
    }

    /// <summary>5 分钟内存过的完整结果；过期的顺手扔掉。命中记下「用过」的时刻（满了先丢最久没用到的），不续期。</summary>
    public string? Text(string key, TimeSpan now)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (now - entry.Stored >= Lifetime)
        {
            _entries.Remove(key);
            return null;
        }

        entry.Used = now;
        return entry.Text;
    }

    /// <summary>存一条完整翻完的结果（同一个键覆盖）：先扔掉过期的，多出上限就丢最久没用到的那条。空的不存。</summary>
    public void Store(string text, string key, TimeSpan now)
    {
        if (text.Length == 0)
        {
            return;
        }

        foreach (var stale in _entries.Where(pair => now - pair.Value.Stored >= Lifetime).Select(pair => pair.Key).ToList())
        {
            _entries.Remove(stale);
        }

        _entries[key] = new Entry(text, now) { Used = now };
        if (_entries.Count > Limit)
        {
            var oldest = _entries.MinBy(pair => pair.Value.Used).Key;
            _entries.Remove(oldest);
        }
    }

    public void Clear() => _entries.Clear();

    private sealed class Entry(string text, TimeSpan stored)
    {
        public string Text { get; } = text;

        public TimeSpan Stored { get; } = stored;

        public TimeSpan Used { get; set; }
    }
}
