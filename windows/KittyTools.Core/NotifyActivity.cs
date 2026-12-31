// 别的程序挂上刘海岛的一件进行中的事（PLAN-v67，mac issue #112：Shell/ActivityLink.swift）：
// kittytools://activity?id=…&title=…&body=…&progress=…&state=…&openUrl=…&sound=…&duration=…（Dev 版 kittytools-dev://；和 mac 一样，发布后只加不改）。
// 这里只放纯函数，配单测（NotifyActivityTests，期望值照 mac）：拆网址，和现在挂着哪些的账（几个封顶、多久没更新收掉、移除过的）。
// 谁发来的、问不问、上岛在 App 的 Shell/PublicLinks.Activity.cs；标题、说明、点了打开什么这些字段和 notify 同一套（NotifyLink.From）。
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

/// <summary>一件事这一刻的全部样子。Progress：做到哪了 0–1，null = 说不出来、只显示在进行；Notice.Title 空串 = 没写。</summary>
public sealed record NotifyActivity(string Id, NotifyActivity.Kind State, double? Progress, NotifyLink Notice)
{
    /// <summary>进行中、完成、失败、收掉不出提示。不写、不认识的当进行中（以后加的取值，旧版照样挂着）。</summary>
    public enum Kind
    {
        Running,
        Done,
        Failed,
        End,
    }

    public const string Host = "activity";

    /// <summary>id 最长多少字节（再长的整条不认：截短的话两个会撞成一个）。</summary>
    public const int IdLimit = 128;

    public static NotifyActivity? Parse(string url, string scheme)
    {
        if (NotifyFields.Parse(url, scheme, Host) is not { } fields || fields.Strict("id") is not { Length: > 0 } id ||
            Encoding.UTF8.GetByteCount(id) > IdLimit)
        {
            return null;
        }

        var state = (fields.Value("state") ?? string.Empty).ToLowerInvariant() switch
        {
            "done" => Kind.Done,
            "failed" => Kind.Failed,
            "end" => Kind.End,
            _ => Kind.Running,
        };
        double? progress = double.TryParse(fields.Value("progress"), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? Math.Clamp(value, 0, 1)
            : null;
        // 语气只看 state，不看 notify 的 level
        return new NotifyActivity(id, state, progress,
            NotifyLink.From(fields) with { Level = state == Kind.Failed ? NotifyLink.Kind.Error : NotifyLink.Kind.Success });
    }

    /// <summary>账上的一件。Key 是岛上那个活动的编号：不用来源和 id 拼，外面起的字别和自家的编号撞。时刻是 Unix 毫秒。</summary>
    public sealed class Entry
    {
        public string Key { get; } = "external:" + Guid.NewGuid().ToString("N");

        /// <summary>来源的编号（ExternalSource.Key）。</summary>
        public required string Source { get; init; }

        public required NotifyActivity Link { get; set; }

        public long Updated { get; set; }

        /// <summary>改过、还没放上岛。</summary>
        public bool IsStale { get; set; } = true;

        /// <summary>你移除过：之后的更新只记时刻、不再挂上来，直到它结束或者太久没动静。</summary>
        public bool IsRemoved { get; set; }
    }

    /// <summary>现在挂着哪些（时间由调用方给）。上限只算挂着的，移除过的不算。</summary>
    public sealed class Ledger
    {
        /// <summary>一个来源、全部来源同时最多挂几个。</summary>
        public const int PerSource = 3;

        public const int Total = 5;

        /// <summary>满了时，自己的里面多久没更新的让位（毫秒）：脚本被中断、没发结束的那种。</summary>
        public const long YieldAfter = 300_000;

        /// <summary>多久没更新收掉（毫秒）。</summary>
        public const long Expiry = 3_600_000;

        private readonly List<Entry> _entries = new();

        public IReadOnlyList<Entry> Entries => _entries;

        public Entry? Find(string id, string source)
            => _entries.FirstOrDefault(entry => entry.Link.Id == id && entry.Source == source);

        /// <summary>挂上 / 更新一个。null = 满了、没收下；不然是给它让位的那几个（没有是空的）。</summary>
        public List<Entry>? Update(NotifyActivity link, string source, long now)
        {
            if (Find(link.Id, source) is { } known)
            {
                known.IsStale |= known.Link != link;
                known.Link = link;
                known.Updated = now;
                return new();
            }

            var yielded = new List<Entry>();
            var hung = _entries.Where(entry => !entry.IsRemoved).ToList();
            var own = hung.Where(entry => entry.Source == source).ToList();
            if (own.Count >= PerSource || hung.Count >= Total)
            {
                if (own.MinBy(entry => entry.Updated) is not { } oldest || now - oldest.Updated <= YieldAfter)
                {
                    return null;
                }

                yielded = Remove(entry => ReferenceEquals(entry, oldest));
            }

            _entries.Add(new Entry { Source = source, Link = link, Updated = now });
            return yielded;
        }

        /// <summary>拿走合条件的，交回拿走的那些。</summary>
        public List<Entry> Remove(Func<Entry, bool> matches)
        {
            var removed = _entries.Where(matches).ToList();
            _entries.RemoveAll(removed.Contains);
            return removed;
        }

        /// <summary>太久没更新的。</summary>
        public List<Entry> Expire(long now) => Remove(entry => now - entry.Updated > Expiry);

        /// <summary>你点了「移除」。</summary>
        public void Dismiss(string key)
        {
            if (_entries.FirstOrDefault(entry => entry.Key == key) is { } entry)
            {
                entry.IsRemoved = true;
            }
        }

        /// <summary>该放上岛的：改过的，和岛上没有的（刘海岛插件刚添加）。交出去就算放上了。</summary>
        public List<Entry> TakeStale(Func<string, bool> missing)
        {
            var taken = _entries.Where(entry => !entry.IsRemoved && (entry.IsStale || missing(entry.Key))).ToList();
            foreach (var entry in taken)
            {
                entry.IsStale = false;
            }

            return taken;
        }
    }
}
