// 从系统媒体会话的应用编号认出放歌的程序（Core MediaPlayers.cs，PLAN-v67）。
using KittyTools.Core;

namespace KittyTools.Tests;

[TestClass]
public sealed class MediaPlayersTests
{
    [TestMethod]
    [DataRow("Spotify.exe", "spotify.exe")]
    [DataRow(@"C:\Program Files\VLC\vlc.exe", "vlc.exe")]
    [DataRow("Chrome", "chrome.exe")]
    [DataRow("MSEdge", "msedge.exe")]
    [DataRow("Chrome._crx_cinhimbnkkaeohfgghhklpknlkffjgod", "chrome.exe")]
    [DataRow("308046B0AF4A39CB", "firefox.exe")]
    [DataRow("OperaStable", "opera.exe")]
    [DataRow("com.squirrel.Tidal.TIDAL", "tidal.exe")]
    [DataRow("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", null)]
    [DataRow(" ", null)]
    [DataRow(null, null)]
    public void NamesTheExecutable(string? id, string? exe) => Assert.AreEqual(exe, MediaPlayers.ExeName(id));

    [TestMethod]
    public void ListensToTheTopmostProcesses()
    {
        var processes = new Dictionary<uint, (uint Parent, string Name)>
        {
            [10] = (1, "chrome.exe"),
            [11] = (10, "chrome.exe"),
            [12] = (11, "chrome.exe"),
            [20] = (1, "Chrome.exe"),
            [30] = (10, "notepad.exe"),
        };
        CollectionAssert.AreEqual(
            new List<uint> { 10, 20 },
            MediaPlayers.Roots(processes, (_, name) => string.Equals(name, "chrome.exe", StringComparison.OrdinalIgnoreCase)));
        Assert.IsEmpty(MediaPlayers.Roots(processes, (_, _) => false));
    }
}
