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
}
