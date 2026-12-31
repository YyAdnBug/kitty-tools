// 正在播放的歌词：去 lrclib.net 查这一首带时间的词（PLAN-v67，mac Shell/Lyrics.swift LyricsLoader；该不该问、挑哪一条、怎么拆在 Core IslandLyrics）。
// - 设置「歌词」默认不显示，选了才查；发出去的只有歌名、艺人、专辑、时长，浏览器里放的不查。
// - 换歌停 0.6 秒再问（连着切不会每首都问一遍）；一首只问一次，没有的也记着（内存里最多 100 首，不落盘）；服务器说忙就照它说的歇着。
// - 日志只记查到几句，不记歌名、网址。
using System.Net;
using System.Net.Http;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class NoticeLyrics
{
    private const int MaxKnown = 100;
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(0.6);
    private static readonly Dictionary<LyricsQuery, List<LyricLine>> Known = new();
    private static HttpClient? _http;
    private static LyricsQuery? _query;
    private static CancellationTokenSource? _loading;
    private static long _quietUntil;

    /// <summary>现在这一首的词；没取到、没有是空的。</summary>
    public static IReadOnlyList<LyricLine> Lines { get; private set; } = Array.Empty<LyricLine>();

    /// <summary>现在要的是这一首（null = 不要）：和上次一样的不动。查到了在界面线程上叫 loaded。</summary>
    public static void Want(LyricsQuery? next, Action loaded)
    {
        if (next == _query)
        {
            return;
        }

        _query = next;
        _loading?.Cancel();
        _loading = null;
        Lines = next is not null && Known.TryGetValue(next, out var lines) ? lines : Array.Empty<LyricLine>();
        if (next is null || Known.ContainsKey(next))
        {
            return;
        }

        _loading = new CancellationTokenSource();
        _ = LoadAsync(next, loaded, _loading.Token);
    }

    /// <summary>从界面线程上开始，await 回来还在界面线程上。</summary>
    private static async Task LoadAsync(LyricsQuery query, Action loaded, CancellationToken cancel)
    {
        try
        {
            await Task.Delay(Settle, cancel);
            if (_quietUntil - Environment.TickCount64 is > 0 and var rest)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(rest), cancel);
            }

            var found = await FetchAsync(query, cancel);
            if (cancel.IsCancellationRequested)
            {
                return;
            }

            // ponytail: 记满 100 首整个清掉，不分先后
            if (Known.Count >= MaxKnown)
            {
                Known.Clear();
            }

            Known[query] = found;
            Lines = found;
            Log.Info($"nowplaying.lyrics lines={found.Count}");
            if (found.Count > 0)
            {
                loaded();
            }
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            // 换歌了
        }
        catch (Exception ex)
        {
            Log.Warn($"nowplaying.lyrics-failed {ex.GetType().Name}");
        }
    }

    /// <summary>先按歌名 + 艺人 + 专辑 + 时长问准的，没有再搜一遍、按时长挑。</summary>
    private static async Task<List<LyricLine>> FetchAsync(LyricsQuery query, CancellationToken cancel)
    {
        var exact = IslandLyrics.Pick(await AskAsync(IslandLyrics.GetUrl(query), cancel), query, Simplify);
        if (exact is not null)
        {
            return exact;
        }

        await Task.Delay(300, cancel);
        return IslandLyrics.Pick(await AskAsync(IslandLyrics.SearchUrl(query), cancel), query, Simplify) ?? new List<LyricLine>();
    }

    /// <summary>比歌名时繁简当一样的。</summary>
    private static string Simplify(string text) => ChineseScript.Convert(text, traditional: false) ?? text;

    private static async Task<List<LyricsRecord>> AskAsync(string url, CancellationToken cancel)
    {
        _http ??= NewClient();
        using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new List<LyricsRecord>();
        }

        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var seconds = IslandLyrics.RestSeconds(response.Headers.TryGetValues("Retry-After", out var values) ? values.FirstOrDefault() : null);
            _quietUntil = Environment.TickCount64 + (long)(seconds * 1000);
            Log.Warn($"nowplaying.lyrics-busy seconds={seconds:0}");
        }

        response.EnsureSuccessStatusCode();
        using var body = await response.Content.ReadAsStreamAsync(cancel);
        using var memory = new MemoryStream();
        var buffer = new byte[64 << 10];
        int read;
        while ((read = await body.ReadAsync(buffer, cancel)) > 0)
        {
            if (memory.Length + read > IslandLyrics.MaxBytes)
            {
                return new List<LyricsRecord>();
            }

            memory.Write(buffer, 0, read);
        }

        return IslandLyrics.Records(memory.GetBuffer().AsMemory(0, (int)memory.Length));
    }

    private static HttpClient NewClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        // 它请来问的程序写明自己是谁
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"KittyTools/{typeof(NoticeLyrics).Assembly.GetName().Version?.ToString(3) ?? "0"} (https://github.com/YyAdnBug/kitty-tools)");
        return client;
    }
}
