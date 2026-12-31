// 正在播放的歌词（PLAN-v67）：解析、挑哪一条、该不该问、唱到哪句。期望值照 mac LyricsTests；不联网，歌词都是编的。
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class IslandLyricsTests
{
    private const string Sample = "[00:10.00]甲\n[00:12.50]乙\n[00:15]\n[00:20.00]丙";

    private static void Same(string text, params (double At, string Text)[] expected)
        => CollectionAssert.AreEqual(expected.Select(line => new LyricLine(line.At, line.Text)).ToArray(), IslandLyrics.Parse(text).ToArray());

    [TestMethod]
    public void ParsesTimedLines()
    {
        Same(Sample, (10, "甲"), (12.5, "乙"), (15, ""), (20, "丙"));
        // 副歌一行几个时间；说明、没有时间的行不要；逐字的时间去掉；Windows 的换行
        Same("[ar:某人]\r\n[01:00.5][00:30.250] 副歌\r\n没有时间\r\n[00:40.00]<00:40.00>一 <00:41.20>二", (30.25, "副歌"), (40, "一 二"), (60.5, "副歌"));
        // 正的 offset 是提前；减过头的停在 0
        Same("[offset:+500]\n[00:00.20]一\n[00:10.00]二", (0, "一"), (9.5, "二"));
        // 外来的字：太长的截短、句数有上限、控制字符去掉
        Assert.AreEqual(200, IslandLyrics.Parse("[00:01.00]" + new string('长', 999))[0].Text.Length);
        Assert.AreEqual(IslandLyrics.MaxLines, IslandLyrics.Parse(string.Concat(Enumerable.Repeat("[00:01.00]一\n", 2000))).Count);
        Assert.AreEqual("一二", IslandLyrics.Parse("[00:01.00]一\u0007二")[0].Text);
        // 两句中间空一小会儿的空行不算间奏
        CollectionAssert.AreEqual(new[] { "一", "二" }, IslandLyrics.Parse("[00:01.00]一\n[00:03.00]\n[00:06.00]二").Select(line => line.Text).ToArray());
        // 不像话的长行不卡住
        var spaces = new string(' ', 1_000_000);
        CollectionAssert.AreEqual(new[] { "一" }, IslandLyrics.Parse("[00:01.00]一\n" + spaces + "[00:02.00]二").Select(line => line.Text).ToArray());
        Assert.AreEqual("歌", IslandLyrics.Plain("歌" + spaces + "("));
        Assert.AreEqual(0, IslandLyrics.Parse(string.Empty).Count);
        Assert.AreEqual(0, IslandLyrics.Parse("没有时间的词\n第二行").Count);
    }

    [TestMethod]
    public void FollowsPosition()
    {
        var lines = IslandLyrics.Parse(Sample);
        Assert.AreEqual(-1, IslandLyrics.Index(lines, 3));
        Assert.AreEqual(0, IslandLyrics.Index(lines, 9.8), "提前 0.25 秒换");
        Assert.AreEqual(0, IslandLyrics.Index(lines, 12));
        Assert.AreEqual(1, IslandLyrics.Index(lines, 12.3));
        Assert.AreEqual(3, IslandLyrics.Index(lines, 999));
        var now = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);
        MediaSnapshot Song(double? elapsed, double rate = 1, bool playing = true)
            => new() { Title = "歌", Artist = "人", Duration = 240, Elapsed = elapsed, Timestamp = now, Rate = rate, IsPlaying = playing };
        Assert.AreEqual(0.125, IslandLyrics.UntilNext(lines, Song(12, 2), now)!.Value, 1e-9);
        Assert.IsNull(IslandLyrics.UntilNext(lines, Song(12, 0), now));
        Assert.IsNull(IslandLyrics.UntilNext(lines, Song(12, playing: false), now));
        Assert.IsNull(IslandLyrics.UntilNext(lines, Song(null), now));
        Assert.IsNull(IslandLyrics.UntilNext(lines, Song(30), now), "唱完了");
        Assert.AreEqual(2.4, IslandLyrics.Stay(2), 1e-9);
        Assert.AreEqual(8.4, IslandLyrics.Stay(null), 1e-9);
        Assert.AreEqual(8.4, IslandLyrics.Stay(60), 1e-9);
    }

    /// <summary>歌名会发出去：不该问的一条都不问。</summary>
    [TestMethod]
    public void AsksOnlyForSongs()
    {
        static LyricsQuery? Query(string title = "歌", string? artist = "人", double? duration = 240, bool browser = false)
            => IslandLyrics.Query(title, artist, string.Empty, duration, browser);
        Assert.AreEqual(new LyricsQuery("歌", "人", null, 240), Query());
        Assert.IsNull(Query(browser: true));
        Assert.IsNull(Query(artist: null));
        Assert.IsNull(Query(artist: " "));
        Assert.IsNull(Query(" "));
        Assert.IsNull(Query(duration: null));
        Assert.IsNull(Query(duration: 12));
        Assert.IsNull(Query(duration: 3600));
        foreach (var title in new[] { "Track 7", "track07", "Audio Track 3", "Untitled 4", "音轨 12" })
        {
            Assert.IsNull(Query(title), title);
        }

        Assert.IsNull(Query(artist: "Unknown Artist"));
        Assert.IsNull(Query(artist: "未知艺人"));
        foreach (var title in new[] { "Untitled", "22", "Track 7 Blues" })
        {
            Assert.IsNotNull(Query(title), title);
        }

        // 「+」不能当成空格发出去
        Assert.AreEqual("https://lrclib.net/api/get?artist_name=C%2BC%20%26%20Co", IslandLyrics.Url("get", ("artist_name", "C+C & Co")));
        Assert.AreEqual("https://lrclib.net/api/get?track_name=a&artist_name=b&duration=201&album_name=c", IslandLyrics.GetUrl(new LyricsQuery("a", "b", "c", 200.5)));
        Assert.AreEqual(60, IslandLyrics.RestSeconds(null));
        Assert.AreEqual(6, IslandLyrics.RestSeconds("5"));
        Assert.AreEqual(3600, IslandLyrics.RestSeconds("99999"));
        Assert.AreEqual(60, IslandLyrics.RestSeconds("Wed, 21 Oct"));
        Assert.AreEqual(60, IslandLyrics.RestSeconds("-1"));
    }

    [TestMethod]
    public void BrowsersAreNeverLookedUp()
    {
        foreach (var id in new[]
                 {
                     "Chrome", "chrome.exe", "Google.Chrome", "Chrome._crx_cinhimbnkkaeohfgghhklpknlkffjgod", "MSEdge", "308046B0AF4A39CB", "firefox.exe",
                     "Brave", "OperaStable", "Vivaldi.X", "Microsoft.MicrosoftEdge.Stable_8wekyb3d8bbwe!App", "360se.exe", "QQBrowser.exe", "", null,
                 })
        {
            Assert.IsTrue(IslandLyrics.IsBrowser(id), id);
        }

        foreach (var id in new[] { "Spotify.exe", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "cloudmusic.exe", "QQMusic.exe", "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App" })
        {
            Assert.IsFalse(IslandLyrics.IsBrowser(id), id);
        }
    }

    /// <summary>挑一条：别的版本（时长差得多）、没有时间的、歌名对不上的都不要；剩下的取时长最近的。</summary>
    [TestMethod]
    public void PicksTheSameRecording()
    {
        var query = new LyricsQuery("愛 (Live)", "人", null, 200);
        static string Simplify(string text) => text.Replace('愛', '爱').Replace('現', '现').Replace('場', '场');
        List<LyricLine>? Pick(params LyricsRecord[] records) => IslandLyrics.Pick(records, query, Simplify);
        CollectionAssert.AreEqual(new[] { "最近" }, Pick(
            new("爱", 276, "[00:01]别的版本"), new("爱", 200, null), new("别的歌", 200, "[00:01]别的歌"),
            new("爱", 202, "[00:01]远一点"), new("爱（现场）", 201, "[00:01]最近"))!.Select(line => line.Text).ToArray());
        Assert.IsNull(Pick(new LyricsRecord("爱", null, "[00:01]不知道多长")));
        Assert.IsNull(Pick(new LyricsRecord(null, 200, "[00:01]没有歌名")));
        Assert.IsNull(Pick(new LyricsRecord("爱", 200, "[00:01]\n[00:02]")));
        Assert.IsNull(Pick());
        Assert.AreEqual("歌", IslandLyrics.Plain("歌 (feat. 某人)"));
        Assert.AreEqual("歌", IslandLyrics.Plain("歌 - Remastered 2011"));
        Assert.AreEqual("(开头就是括号)", IslandLyrics.Plain("(开头就是括号)"));
        Assert.AreEqual("Anti-Hero", IslandLyrics.Plain("Anti-Hero"));
    }

    [TestMethod]
    public void ReadsWhatComesBack()
    {
        var one = IslandLyrics.Records(Encoding.UTF8.GetBytes("{\"trackName\":\"a\",\"duration\":200.4,\"syncedLyrics\":\"[00:01]x\",\"id\":1}"));
        Assert.AreEqual(new LyricsRecord("a", 200.4, "[00:01]x"), one.Single());
        Assert.AreEqual(2, IslandLyrics.Records(Encoding.UTF8.GetBytes("[{\"trackName\":null},{\"duration\":\"x\"}]")).Count);
        Assert.AreEqual(0, IslandLyrics.Records(Encoding.UTF8.GetBytes("<html>")).Count);
    }
}
