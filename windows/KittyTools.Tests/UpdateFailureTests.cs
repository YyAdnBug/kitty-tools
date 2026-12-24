// PLAN-v26 G3：更新失败的分类——只有网络问题给重试，磁盘满、没权限各说各的。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class UpdateFailureTests
{
    [TestMethod]
    public void Classifies()
    {
        Assert.AreEqual(UpdateFailure.Kind.Network, UpdateFailure.Classify("HttpRequestException", 0));
        Assert.AreEqual(UpdateFailure.Kind.Network, UpdateFailure.Classify("TaskCanceledException", 0));
        Assert.AreEqual(UpdateFailure.Kind.DiskFull, UpdateFailure.Classify("IOException", unchecked((int)0x80070070)));
        Assert.AreEqual(UpdateFailure.Kind.Permission, UpdateFailure.Classify("UnauthorizedAccessException", 0));
        Assert.AreEqual(UpdateFailure.Kind.Permission, UpdateFailure.Classify("IOException", unchecked((int)0x80070005)));
        Assert.AreEqual(UpdateFailure.Kind.Other, UpdateFailure.Classify("InvalidDataException", 0));
        Assert.IsTrue(UpdateFailure.Message(UpdateFailure.Kind.Network).Detail.Contains("重试"));
    }

    /// <summary>异常外面包着几层的：哪一层是磁盘满、网络都算，都不是看最里面那层（mac failureKind）。</summary>
    [TestMethod]
    public void LooksThroughTheLayers()
    {
        Assert.AreEqual(UpdateFailure.Kind.Network, UpdateFailure.Classify(
            new HttpRequestException("tls", new System.Security.Authentication.AuthenticationException("cert"))));
        Assert.AreEqual(UpdateFailure.Kind.DiskFull, UpdateFailure.Classify(
            new HttpRequestException("copy", new IOException("full", unchecked((int)0x80070070)))));
        Assert.AreEqual(UpdateFailure.Kind.Permission, UpdateFailure.Classify(
            new InvalidOperationException("outer", new UnauthorizedAccessException())));
    }

    /// <summary>检查更新没成时写的原因：限流的另说（指到发布页），连上了的写状态码。</summary>
    [TestMethod]
    public void SaysWhyTheCheckFailed()
    {
        Assert.AreEqual(UpdateManifest.RateLimitedText, UpdateFailure.CheckReason(
            new HttpRequestException("limited", null, System.Net.HttpStatusCode.Forbidden)));
        Assert.AreEqual("GitHub 返回 502", UpdateFailure.CheckReason(
            new HttpRequestException("bad gateway", null, System.Net.HttpStatusCode.BadGateway)));
        Assert.AreEqual("连接超时", UpdateFailure.CheckReason(new TaskCanceledException()));
        Assert.AreEqual("发布列表读不出来", UpdateFailure.CheckReason(new System.Text.Json.JsonException()));
        Assert.AreEqual("网络不通或 GitHub 暂时打不开", UpdateFailure.CheckReason(new HttpRequestException("dns")));
    }
}
