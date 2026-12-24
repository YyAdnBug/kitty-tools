// 截图上传的设置登记（PLAN-v51）：子页有哪几行、恢复默认只动「链接拷贝成」、推进行行尾怎么写、哪些进同步表。传的逻辑在 ShotUploadTests。
using KittyTools.Core;
using KittyTools.Core.Sync;

namespace KittyTools.Tests;

[TestClass]
public sealed class ShotUploadSettingsTests
{
    [TestMethod]
    public void SubpageHasThreeRows()
    {
        Assert.AreEqual("上传", SettingsIndex.Subpage("screenshot", "upload")?.Title);
        CollectionAssert.AreEqual(
            new[] { "screenshot.uploadService", "screenshot.uploadAuto", "screenshot.uploadFormat" },
            SettingsIndex.In("screenshot", "upload").Select(item => item.Id).ToList());
        CollectionAssert.AreEqual(new[] { "ShotUploadFormat" }, SettingsIndex.ResetKeys("screenshot", "upload"), "恢复默认不清连接信息、不动自动上传");
    }

    /// <summary>mac 的说法和用户会打的词（图床、R2、OSS）都找得到「传到哪」。</summary>
    [TestMethod]
    public void UsersWordsFindTheRow()
    {
        foreach (var word in new[] { "传到哪", "图床", "R2", "OSS", "WebDAV", "存储桶" })
        {
            Assert.IsTrue(SettingsIndex.Matching(word, new[] { "screenshot" }).Any(item => item.Id == "screenshot.uploadService"), word);
        }
    }

    [TestMethod]
    public void PushRowValue()
    {
        Assert.AreEqual(new SettingsSummary.RowValue("还没设置"), SettingsSummary.ShotUpload(null, auto: false));
        Assert.AreEqual(new SettingsSummary.RowValue("还没设置"), SettingsSummary.ShotUpload(null, auto: true), "没填好时自动上传不算数");
        Assert.AreEqual("shots · s3.example.com", SettingsSummary.ShotUpload("shots · s3.example.com", auto: false).Text);
        Assert.AreEqual("shots · s3.example.com · 自动上传", SettingsSummary.ShotUpload("shots · s3.example.com", auto: true).Text);
    }

    /// <summary>连接信息和自动上传只在这台电脑上：同步表（导出、导入也看它）里只有「链接拷贝成」，认不出来的值不收。</summary>
    [TestMethod]
    public void OnlyTheLinkFormatTravels()
    {
        var fields = SettingsSyncMap.Shared.Concat(SettingsSyncMap.WindowsOnly).Select(key => key.Field)
            .Where(field => field.StartsWith("ShotUpload", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[] { "ShotUploadFormat" }, fields);
        Assert.IsNotNull(SettingsSyncMap.FindShared(SettingsSyncMap.PrefPrefix + "shotUploadFormat"));
    }
}
