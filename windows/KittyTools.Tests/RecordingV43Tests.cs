// PLAN-v43（录制，跟上 mac 0.11.0）：修剪版的名字、留下哪一段、预览多大、时长变化（期望值照 mac VideoExportTests 的
// trimmedTargetSitsBesideTheOriginal / keptRangeFromTrimBar / trimWindowSizeAndLengthChange）；这一次用哪个麦克风（照 mac
// AudioRecorderTests.microphoneChoiceFallsBackToSystemDefault、meterHeightMapsDecibels）；临时 Esc 那一摞（mac 第七轮体检 E14）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class RecordingV43Tests
{
    [TestMethod]
    public void TrimmedFileSitsBesideTheOriginal()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kitty-trim-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string Name(string file) => Path.GetFileName(TrimRules.OutputPath(Path.Combine(folder, file)));
            Assert.AreEqual("录屏 2026-12-08 10.00.00 修剪版.mp4", Name("录屏 2026-12-08 10.00.00.mp4"));
            Assert.AreEqual("a 修剪版.mov", Name("a.mov"));
            File.WriteAllBytes(Path.Combine(folder, "a 修剪版.mov"), new byte[] { 0 });
            Assert.AreEqual("a 修剪版 2.mov", Name("a.mov"));
            // 修剪版再剪不叠后缀
            Assert.AreEqual("a 修剪版 2.mov", Name("a 修剪版.mov"));
            Assert.AreEqual("a 修剪版 2.mov", Name("a 修剪版 2.mov"));
            // 压缩版剪出来的还带「 压缩版」；名字中间的「 修剪版」不当成后缀
            Assert.AreEqual("录屏 a 压缩版 修剪版.mp4", Name("录屏 a 压缩版.mp4"));
            Assert.AreEqual("a 修剪版 压缩版 修剪版.mp4", Name("a 修剪版 压缩版.mp4"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void KeptRangeFromTheTwoSliders()
    {
        static (double, double)? Kept(double start, double end) => TrimRules.Kept(start, end, 10);

        Assert.AreEqual((2.0, 7.0), Kept(2, 7));
        // 只剪了头 / 只剪了尾（mac 另一头是无效时刻：这里给不是有限数的）
        Assert.AreEqual((2.0, 10.0), Kept(2, double.NaN));
        Assert.AreEqual((0.0, 7.0), Kept(double.NaN, 7));
        // 两头都没动：null
        Assert.IsNull(Kept(double.NaN, double.NaN));
        Assert.IsNull(Kept(0, 10));
        Assert.IsNull(Kept(0.001, 9.999));
        // 超出整段的夹回来；剩下的不到一帧：null
        Assert.IsNull(Kept(-1, 12));
        Assert.AreEqual((3.0, 10.0), Kept(3, 12));
        Assert.IsNull(Kept(5, 5.001));
        Assert.IsNull(Kept(6, 4));
        // 整段多长都不知道：null
        Assert.IsNull(TrimRules.Kept(1, 2, 0));
    }

    [TestMethod]
    public void PreviewSizeAndLengthChange()
    {
        Assert.AreEqual((800.0, 500.0), TrimRules.PreviewSize(3200, 2000));
        Assert.AreEqual((800.0, 450.0), TrimRules.PreviewSize(1920, 1080));
        Assert.AreEqual((520.0, 500.0), TrimRules.PreviewSize(1000, 2000));
        Assert.AreEqual((640.0, 360.0), TrimRules.PreviewSize(640, 360));
        Assert.AreEqual((800.0, 260.0), TrimRules.PreviewSize(3000, 200));
        Assert.AreEqual((800.0, 500.0), TrimRules.PreviewSize(0, 0));
        Assert.AreEqual("0:42 → 0:15", TrimRules.LengthChange(42, 15));
        Assert.AreEqual("1:02:05", TrimRules.LengthChange(null, 3725));
    }

    [TestMethod]
    public void MicrophoneChoiceFallsBackToSystemDefault()
    {
        var connected = new[] { "built-in", "usb" };
        Assert.AreEqual(("usb", false), AudioEndpoints.InUse("usb", connected, "built-in"));
        Assert.AreEqual(("built-in", false), AudioEndpoints.InUse(null, connected, "built-in"));
        Assert.AreEqual(("built-in", true), AudioEndpoints.InUse("gone", connected, "built-in"));
        Assert.AreEqual(((string?)null, true), AudioEndpoints.InUse("gone", Array.Empty<string>(), null));
        Assert.AreEqual(((string?)null, false), AudioEndpoints.InUse(null, Array.Empty<string>(), null));
        // 端点 Id 不分大小写（同 IsPresent）
        Assert.AreEqual(("USB", false), AudioEndpoints.InUse("USB", connected, "built-in"));
    }

    [TestMethod]
    public void GifSitsBesideTheVideoAndNeverOverwrites()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kitty-gif-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var video = Path.Combine(folder, "录屏 2026-09-30 14.03.21.mp4");
            Assert.AreEqual("录屏 2026-09-30 14.03.21.gif", Path.GetFileName(GifRules.OutputPath(video)));
            File.WriteAllBytes(Path.Combine(folder, "录屏 2026-09-30 14.03.21.gif"), new byte[] { 0 });
            Assert.AreEqual("录屏 2026-09-30 14.03.21 2.gif", Path.GetFileName(GifRules.OutputPath(video)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void SizesReadLikeTheMac()
    {
        // mac 结果岛「121.8 MB → 29.3 MB」那种写法（按 1000 进位）
        Assert.AreEqual("29.3 MB", Sizes.Text(29_300_000));
        Assert.AreEqual("121.8 MB", Sizes.Text(121_800_000));
        Assert.AreEqual("512 KB", Sizes.Text(512_000));
        Assert.AreEqual("1 KB", Sizes.Text(10));
        Assert.AreEqual("1.5 GB", Sizes.Text(1_500_000_000));
    }

    [TestMethod]
    public void ResultNoticeReadsLikeTheMac()
    {
        Assert.AreEqual(("已保存录屏", "录屏 a.mp4 · 0:12", false), RecorderRules.ResultText(true, "录屏 a.mp4", null, false, "0:12"));
        Assert.AreEqual(("已保存录音", "后半段没有麦克风声音 · 0:12", true), RecorderRules.ResultText(false, "录音 a.m4a", null, true, "0:12"));
        Assert.AreEqual(("已保存已录的部分", "锁屏时已自动停止 · 0:12", true),
            RecorderRules.ResultText(true, "录屏 a.mp4", "锁屏时已自动停止", false, "0:12"));
        Assert.AreEqual(("已保存已录的部分", "磁盘剩余不到 1 GB，已自动停止 · 后半段没有麦克风声音 · 1:02:03", true),
            RecorderRules.ResultText(true, "录屏 a.mp4", "磁盘剩余不到 1 GB，已自动停止", true, "1:02:03"));
    }

    [TestMethod]
    public void WriteFailureSaysWhy()
    {
        Assert.AreEqual("系统停止了录制，看看磁盘空间", RecorderRules.WriteFailure(unchecked((int)0x80070070)));
        Assert.AreEqual("写入失败：没有权限", RecorderRules.WriteFailure(unchecked((int)0x80070005)));
        Assert.AreEqual("写入失败：文件夹不在了", RecorderRules.WriteFailure(unchecked((int)0x8007048F)));
        // 低 16 位一样、不是文件那一类的：不能说成文件夹不在了
        Assert.AreEqual("写入失败：0xC00D0003", RecorderRules.WriteFailure(unchecked((int)0xC00D0003)));
        Assert.AreEqual("磁盘剩余空间不够", RecorderRules.Cause(unchecked((int)0x80070070)));
    }

    [TestMethod]
    public void RecentLevelsGroupAndCap()
    {
        // 期望值照 mac AudioRecorderTests.recentLevelsGroupAndCap
        var levels = new AudioLevels();
        foreach (var value in new float[] { -60, -40, -50, -30, -35 })
        {
            levels.Add(value);
        }

        CollectionAssert.AreEqual(new float[] { -40, -30 }, levels.Recent.ToArray());
        for (var index = 0; index < 200; index++)
        {
            levels.Add(-20);
        }

        Assert.AreEqual(AudioLevels.Bars, levels.Recent.Count);
        Assert.IsTrue(levels.Recent.All(value => value == -20));
        var three = new AudioLevels();
        for (var index = 0; index < 60; index++)
        {
            three.Add(-index);
        }

        Assert.AreEqual(24, three.Recent.Count);
        Assert.AreEqual(0f, three.Recent[0]);
        Assert.AreEqual(-58f, three.Recent[^1]);
    }

    [TestMethod]
    public void EnvelopeStaysBounded()
    {
        // 期望值照 mac AudioRecorderTests.envelopeStaysBounded
        var levels = new AudioLevels();
        for (var index = 0; index < AudioLevels.EnvelopeLimit; index++)
        {
            levels.Add(index == 7 ? -3 : -40);
        }

        Assert.AreEqual(AudioLevels.EnvelopeLimit, levels.Envelope.Count);
        levels.Add(-40);
        Assert.AreEqual(AudioLevels.EnvelopeLimit / 2 + 1, levels.Envelope.Count);
        Assert.AreEqual(-3f, levels.Envelope[3]);
        for (var index = 0; index < 20 * 60 * 60; index++)
        {
            levels.Add(-45);
        }

        Assert.IsTrue(levels.Envelope.Count <= AudioLevels.EnvelopeLimit);
        Assert.AreEqual(-3f, levels.Envelope.Max());
    }

    [TestMethod]
    public void ResampleKeepsPeaks()
    {
        CollectionAssert.AreEqual(new float[] { -10, -30 }, AudioLevels.Resample(new float[] { -10, -20, -30, -40 }, 2));
        CollectionAssert.AreEqual(new float[] { -10, -3, -50 }, AudioLevels.Resample(new float[] { -10, -20, -3, -40, -50, -60 }, 3));
        CollectionAssert.AreEqual(new float[] { -10, -10, -20, -20 }, AudioLevels.Resample(new float[] { -10, -20 }, 4));
        Assert.AreEqual(0, AudioLevels.Resample(Array.Empty<float>(), 4).Length);
    }

    [TestMethod]
    public void MeterHeightMapsDecibels()
    {
        // 期望值照 mac AudioRecorderTests.meterHeightMapsDecibels
        Assert.AreEqual(2, RecorderRules.MeterHeight(-120));
        Assert.AreEqual(2, RecorderRules.MeterHeight(-50));
        Assert.AreEqual(11, RecorderRules.MeterHeight(-25), 1e-9);
        Assert.AreEqual(20, RecorderRules.MeterHeight(0));
        Assert.AreEqual(20, RecorderRules.MeterHeight(6));
        Assert.AreEqual(70, RecorderRules.MeterHeight(0, tallest: 70));
        Assert.AreEqual(2, RecorderRules.MeterHeight(float.NaN));
    }

    [TestMethod]
    public void EscapeGoesToTheLastHolderAndRemovingOnlyDropsYourOwn()
    {
        var stack = new EscapeStack();
        var pressed = new List<string>();
        Assert.IsTrue(stack.IsEmpty);
        Assert.IsNull(stack.Top);
        var countdown = stack.Push(() => pressed.Add("countdown"));
        var audio = stack.Push(() => pressed.Add("audio"));
        Assert.AreNotEqual(countdown, audio);
        stack.Top!();
        // 先挂的那方（延时截图倒数）先结束：只拿掉它自己，录音条接着收 Esc（mac E14 的那个毛病）
        stack.Remove(countdown);
        stack.Top!();
        CollectionAssert.AreEqual(new[] { "audio", "audio" }, pressed);
        // 早就拿掉的、不认识的：什么都不做
        stack.Remove(countdown);
        stack.Remove(999);
        Assert.IsFalse(stack.IsEmpty);
        stack.Remove(audio);
        Assert.IsTrue(stack.IsEmpty);
        // 标识不重复用
        Assert.IsTrue(stack.Push(() => { }) > audio);
    }

    /// <summary>✕ 点两下才放弃（PLAN-v76，照 mac RecordingHUDTests.discardNeedsTwoClicks）：双击的第二下不算、还上着膛；过了 2 秒重新上膛。</summary>
    [TestMethod]
    public void DiscardIgnoresTheSecondHalfOfADoubleClick()
    {
        Assert.AreEqual(DiscardPress.Arm, RecorderRules.PressDiscard(null, 0, 500));
        Assert.AreEqual(DiscardPress.Discard, RecorderRules.PressDiscard(0, 1900, 500));
        Assert.AreEqual(DiscardPress.Arm, RecorderRules.PressDiscard(0, 2100, 500), "过了时间：重新上膛");
        Assert.AreEqual(DiscardPress.Ignore, RecorderRules.PressDiscard(5000, 5200, 500));
        Assert.AreEqual(DiscardPress.Discard, RecorderRules.PressDiscard(5000, 5500, 500));
        // 系统的双击间隔能调到 5 秒：最多认 1 秒，不然永远放弃不了
        Assert.AreEqual(DiscardPress.Discard, RecorderRules.PressDiscard(5000, 6000, 5000));
    }
}
