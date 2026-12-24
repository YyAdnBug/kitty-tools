// 日志的一行、留多久、一天写到上限、日志窗口的读和筛、前缀归哪个功能（Core LogLine.cs、LogAreas.cs）。期望值照搬 mac
// KittyToolsTests/LogTests.swift（一行读回来、时刻、写到上限、该删哪几个文件、筛选）；旧格式的行、崩溃记录、按前缀查功能是 Windows 自己的。
using System.Text;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class LogLineTests
{
    private const long Megabyte = 1L << 20;

    [TestMethod]
    public void OneEntryIsOneLineAndReadsBack()
    {
        var line = new LogLine("2026-12-14 14:02:11.204", LogLevel.Warn, "screenshot", "工具栏摆不下\n放进选区里\t(1180, 22)");
        Assert.AreEqual("2026-12-14 14:02:11.204\tW\tscreenshot\t工具栏摆不下 放进选区里 (1180, 22)", line.Text);
        Assert.AreEqual("14:02:11.204", line.Clock);
        Assert.AreEqual(line, LogLine.Parse(line.Text));
        Assert.AreEqual("a b", new LogLine("2026-12-14 14:02:11.204", LogLevel.Info, "app", "a\r\nb").Message);
        // 写到一半的、级别不认识的不要
        Assert.IsNull(LogLine.Parse("2026-12-14 14:02\tI\tapp\t半截"));
        Assert.IsNull(LogLine.Parse("2026-12-14 14:02:11.204\tX\tapp\t级别不认识"));
        Assert.IsNull(LogLine.Parse(string.Empty));
    }

    [TestMethod]
    public void OldLinesStillReadBack()
    {
        // 0.6.0 及以前写的：功能按前缀查出来
        var line = LogLine.Parse("2026-12-10 09:00:00.123 [WARN] scroll.no-room px=12");
        Assert.AreEqual(new LogLine("2026-12-10 09:00:00.123", LogLevel.Warn, "screenshot", "scroll.no-room px=12"), line);
        Assert.AreEqual(LogLevel.Error, LogLine.Parse("2026-12-10 09:00:00.123 [ERROR] db.failed SqliteException 0x80004005")?.Level);
        Assert.IsNull(LogLine.Parse("2026-12-10 09:00:00.123 [DEBUG] tray.added"));
        Assert.IsNull(LogLine.Parse("   at KittyTools.Shell.Tray.Add()"));
    }

    [TestMethod]
    public void StampsAreLocalTimeToTheMillisecond()
    {
        var moment = DateTimeOffset.FromUnixTimeMilliseconds(1_797_250_000_250);
        Assert.AreEqual("2026-12-14 20:06:40.250", LogLine.StampOf(moment.ToOffset(TimeSpan.FromHours(8)).DateTime));
        Assert.AreEqual("2026-12-14 12:06:40.250", LogLine.StampOf(moment.UtcDateTime));
    }

    [TestMethod]
    public void ADayStopsAtItsLimit()
    {
        var quota = new LogQuota(0, 400);
        var line = new LogLine(new DateTime(2026, 12, 14, 9, 0, 0), LogLevel.Info, "scroll.begin mode=auto");
        var written = new List<string>();
        while (quota.Admit(line) is { } text)
        {
            written.Add(text);
        }

        Assert.IsTrue(written.Count > 3, "上限以内的照写");
        Assert.IsTrue(written.SkipLast(1).Sum(text => Encoding.UTF8.GetByteCount(text)) <= 400);
        StringAssert.Contains(written[^1], "\tW\tapp\tlog.full");
        Assert.IsNull(quota.Admit(line), "说过一次就不再写");
        // 重新打开 App 接着今天的写：已经满了的一条都不写
        Assert.IsNull(new LogQuota(400, 400).Admit(line));
    }

    [TestMethod]
    public void OldLogsGoFirstAndTodayNever()
    {
        var today = new DateOnly(2026, 12, 14);
        var files = new[]
        {
            ("kitty-20261206.log", Megabyte), ("kitty-20261207.log", Megabyte), ("kitty-20261208.log", Megabyte), ("kitty-20261213.log", Megabyte),
            ("kitty-20261214.log", Megabyte), ("kitty-20270301.log", Megabyte), ("notes.txt", 100 * Megabyte),
        };
        CollectionAssert.AreEqual(new[] { "kitty-20261206.log", "kitty-20261207.log" }, LogRetention.Expired(files, today).ToArray());
        // 太大了：先删日期比今天还晚的（系统时钟调到过未来），再删最旧的
        CollectionAssert.AreEqual(
            new[] { "kitty-20261206.log", "kitty-20261207.log", "kitty-20270301.log", "kitty-20261208.log" },
            LogRetention.Expired(files, today, 2 * Megabyte).ToArray());
        CollectionAssert.DoesNotContain(LogRetention.Expired(files, today, 0).ToArray(), "kitty-20261214.log");
        // 跨年
        CollectionAssert.AreEqual(
            new[] { "kitty-20251226.log" },
            LogRetention.Expired(new[] { ("kitty-20251226.log", 1L), ("kitty-20251227.log", 1L) }, new DateOnly(2026, 1, 2)).ToArray());
        Assert.AreEqual("kitty-20261214.log", LogRetention.FileName(today));
        Assert.AreEqual(today, LogRetention.DayOf("kitty-20261214.log"));
        Assert.IsNull(LogRetention.DayOf("kitty-20261214-copy.log"));
    }

    [TestMethod]
    public void CrashLogsStayAMonth()
        => CollectionAssert.AreEqual(
            new[] { "crash-20261114-235959.log" },
            LogRetention.ExpiredCrashes(
                new[] { "crash-20261114-235959.log", "crash-20261115-000000.log", "crash-seen", "kitty-20200101.log" }, new DateOnly(2026, 12, 14)).ToArray());

    [TestMethod]
    public void TheViewerPicksUpWhereItStopped()
    {
        var first = Encoding.UTF8.GetBytes("2026-12-14 14:02:11.204\tI\tapp\ttray.added\r\n不是日志\r\n2026-12-14 14:02:12.000\tE\tupdate\tupdate.fai");
        using var stream = new MemoryStream();
        stream.Write(first);
        var (lines, offset) = LogView.Read(stream, 0);
        CollectionAssert.AreEqual(new[] { "tray.added" }, lines.Select(line => line.Message).ToArray());

        stream.Seek(0, SeekOrigin.End);
        stream.Write(Encoding.UTF8.GetBytes("led\r\n"));
        (lines, offset) = LogView.Read(stream, offset);
        CollectionAssert.AreEqual(new[] { "update.failed" }, lines.Select(line => line.Message).ToArray(), "写到一半的那行下一次读全");
        Assert.AreEqual(stream.Length, offset);
        Assert.AreEqual(0, LogView.Read(stream, offset).Lines.Count);
        // 第一次打开很大的一天：只读后面一段，切断的那行不要
        Assert.AreEqual(1, LogView.Read(stream, 0, firstBytes: 60).Lines.Count);
    }

    [TestMethod]
    public void TheViewerFilters()
    {
        const string stamp = "2026-12-14 14:02:11.204";
        var lines = new[]
        {
            new LogLine(stamp, LogLevel.Info, "app", "启动 0.11.0"),
            new LogLine(stamp, LogLevel.Warn, "screenshot", "工具栏 → inside"),
            new LogLine(stamp, LogLevel.Error, "update", "安装没成"),
            new LogLine(stamp, LogLevel.Info, "screenshot", "选区确定 812×430 pt"),
        };
        int[] Shown(string area, bool problemsOnly, string query)
            => Enumerable.Range(0, lines.Length).Where(index => LogView.Matches(lines[index], area, problemsOnly, query)).ToArray();

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, Shown(string.Empty, false, string.Empty));
        CollectionAssert.AreEqual(new[] { 1, 3 }, Shown("screenshot", false, string.Empty));
        CollectionAssert.AreEqual(new[] { 1, 2 }, Shown(string.Empty, true, string.Empty));
        CollectionAssert.AreEqual(new[] { 1 }, Shown(string.Empty, false, " INSIDE "));
        CollectionAssert.AreEqual(new[] { 2 }, Shown(string.Empty, false, "update"));
        Assert.AreEqual(0, Shown("screenshot", true, "选区").Length);
    }

    [TestMethod]
    public void AreasComeFromThePrefix()
    {
        Assert.AreEqual("screenshot", LogAreas.Of("scroll.begin mode=auto"));
        Assert.AreEqual("update", LogAreas.Of("update.found"));
        // 归哪个功能同 mac：粘贴到哪个程序归「通用」、便签的备份和恢复归「存储」、剪贴板后台识字归「剪贴板」
        Assert.AreEqual(LogAreas.App, LogAreas.Of("paste.sent ok=True"));
        Assert.AreEqual(LogAreas.Of("backup.made"), LogAreas.Of("backup.notes-failed"));
        Assert.AreEqual("storage", LogAreas.Of("recovery.notes-newer version=9"));
        Assert.AreEqual("clipboard", LogAreas.Of("clipboard.ocr-done"));
        Assert.AreEqual(LogAreas.Probe, LogAreas.Of("something-probe done"));
        Assert.AreEqual(LogAreas.App, LogAreas.Of("还没登记的话"));
        Assert.IsNull(LogAreas.Find("no-such-prefix"));
        Assert.AreEqual("截图", LogAreas.Title("screenshot"));
        Assert.AreEqual("顶部胶囊", LogAreas.Title("island"));
        Assert.AreEqual("以后的", LogAreas.Title("以后的"));
    }
}
