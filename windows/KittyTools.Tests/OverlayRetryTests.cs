// 截图翻译合批出错只在有一家截断时逐段补（mac ScreenshotOverlayTests.batchErrorsRetrySegmentsOnlyWhenTruncated，块 4 复查 C15）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OverlayRetryTests
{
    [TestMethod]
    public void BatchErrorsRetrySegmentsOnlyWhenTruncated()
    {
        static bool Truncated(string error) => error == "truncated";

        Assert.IsTrue(OverlayRetry.RetriesSegments(new[] { "truncated" }, Truncated));
        Assert.IsTrue(OverlayRetry.RetriesSegments(new[] { "truncated", "offline" }, Truncated));
        Assert.IsTrue(OverlayRetry.RetriesSegments(new[] { "timeout", "truncated" }, Truncated));
        Assert.IsFalse(OverlayRetry.RetriesSegments(Array.Empty<string>(), Truncated));
        Assert.IsFalse(OverlayRetry.RetriesSegments(new[] { "offline" }, Truncated));
        Assert.IsFalse(OverlayRetry.RetriesSegments(new[] { "empty", "config", "timeout" }, Truncated));
    }
}
