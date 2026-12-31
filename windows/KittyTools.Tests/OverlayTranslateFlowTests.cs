// 截图翻译盖回的流程（PLAN-v64）：网址 / 邮箱 / @账号不翻、边翻边贴、一批没成别的照留、服务的先后（期望值照 mac ScreenshotOverlayTests）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class OverlayTranslateFlowTests
{
    private static string[] Kept(string text)
    {
        var pieces = OverlayKeptText.Pieces(text);
        Assert.AreEqual(text, string.Concat(pieces.Select(piece => piece.Text)));
        return pieces.Where(piece => piece.IsKept).Select(piece => piece.Text).ToArray();
    }

    [TestMethod]
    public void KeptTextIsNotTranslated()
    {
        CollectionAssert.AreEqual(new[] { "https://example.com/a?b=1&c=2" }, Kept("See https://example.com/a?b=1&c=2."));
        CollectionAssert.AreEqual(new[] { "https://example.com/" }, Kept("看（https://example.com/路径）"));
        CollectionAssert.AreEqual(new[] { "help@kitty-tools.app", "@kitty_tools" }, Kept("Mail help@kitty-tools.app, or @kitty_tools!"));
        CollectionAssert.AreEqual(new[] { "kitty-tools.app/zh" }, Kept("去 kitty-tools.app/zh 下载"));
        CollectionAssert.AreEqual(new[] { "@types/node" }, Kept("npm i @types/node"));
        Assert.AreEqual(0, Kept("Node.js 22.1, README.md, e.g. this. Me too").Length);
        Assert.AreEqual(0, Kept("3 for $5 @ the store").Length);

        static bool[] Plan(params string[] texts)
            => OverlayRequests.Plan(texts, null, null, Lang.ZhHans, Lang.En).Select(plan => plan is not null).ToArray();
        CollectionAssert.AreEqual(
            new[] { true, false, false, false, true },
            Plan("Sign in", "https://example.com", "@jack · 3", "help@example.com", "Mail help@example.com"));
        // 中文句子里一长串网址：还是中文，留原文
        CollectionAssert.AreEqual(new[] { false, true }, Plan("详情请看 https://example.com/very/long/path/to/some/article", "Settings"));
    }

    [TestMethod]
    public async Task KeptTextIsRestoredInTranslation()
    {
        var pieces = OverlayKeptText.Pieces("Ask @Jack or mail help@Example.com");
        Assert.AreEqual("请发邮件到 help@Example.com 或询问 @Jack", OverlayKeptText.Restored(pieces, "请发邮件到 Help@example.com 或询问 @jack"));
        Assert.IsNull(OverlayKeptText.Restored(pieces, "请询问 @杰克 或发邮件到 help@example.com"));
        var twice = OverlayKeptText.Pieces("example.com and example.com/zh");
        Assert.IsNull(OverlayKeptText.Restored(twice, "example.com/zh"));
        Assert.AreEqual("example.com/zh 和 example.com", OverlayKeptText.Restored(twice, "example.com/zh 和 Example.com"));
        // 拆开翻：中间的字去掉两头空格再送，拼回去空格照原文
        var asked = new List<string>();
        var around = await OverlayKeptText.TranslateAroundAsync(pieces, words =>
        {
            asked.Add(words);
            return Task.FromResult($"<{words}>\n");
        });
        CollectionAssert.AreEqual(new[] { "Ask", "or mail" }, asked);
        Assert.AreEqual("<Ask> @Jack <or mail> help@Example.com", around);
    }

    [TestMethod]
    public void FinishedLinesLeaveOutTheOneStillComing()
    {
        Assert.AreEqual(0, OverlayRequests.FinishedLines("第一段", 3).Count);
        CollectionAssert.AreEqual(new[] { "第一段" }, OverlayRequests.FinishedLines("第一段\n第二", 3));
        CollectionAssert.AreEqual(new[] { "第一段", "第二段" }, OverlayRequests.FinishedLines("第一段\n\n 第二段 \n", 3));
        Assert.AreEqual(0, OverlayRequests.FinishedLines("一\n二\n三\n", 2).Count);
    }

    [TestMethod]
    public void ChosenServiceGoesFirst()
    {
        static string Order(string? preferred) => string.Concat(OverlayRequests.Preferred(new[] { "a", "b", "c" }, id => id, preferred));
        Assert.AreEqual("bac", Order("b"));
        Assert.AreEqual("abc", Order(null));
        Assert.AreEqual("abc", Order("gone"));
    }

    [TestMethod]
    public async Task OneFailedBatchKeepsTheRest()
    {
        var done = new List<int>();
        var mixed = await OverlayRetry.ToleratingFailuresAsync(4, 2, async (index, _) =>
        {
            await Task.Yield();
            return index == 1 ? throw new InvalidOperationException() : index.ToString();
        }, CancellationToken.None, done.Add);
        CollectionAssert.AreEqual(new[] { "0", null, "2", "3" }, mixed);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, done);

        // 连着 limit 个没成、一个都没成：不往下试
        var tried = 0;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => OverlayRetry.ToleratingFailuresAsync<string>(50, 3, async (_, _) =>
        {
            Interlocked.Increment(ref tried);
            await Task.Yield();
            throw new InvalidOperationException();
        }, CancellationToken.None));
        Assert.IsTrue(tried < 10, $"{tried}");
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => OverlayRetry.ToleratingFailuresAsync<string>(2, 2, async (_, _) =>
        {
            await Task.Yield();
            throw new OperationCanceledException();
        }, CancellationToken.None));
    }

    /// <summary>贴的时候又到了几段只再贴一遍；没有新的不贴；都到齐了不贴（最后那张马上来），FinishAsync 之后不再贴。</summary>
    [TestMethod]
    public async Task PreviewDrawsOneAtATime()
    {
        var drawn = new List<string>();
        var first = new TaskCompletionSource();
        var second = new TaskCompletionSource();
        var preview = new OverlayPreview(3, texts =>
        {
            drawn.Add(string.Join("|", texts));
            return drawn.Count == 1 ? first.Task : second.Task;
        })
        {
            Expected = 3,
        };
        static KeyValuePair<int, string> Text(int index, string text) => new(index, text);
        preview.Arrived(new[] { Text(0, "一") });
        preview.Arrived(new[] { Text(0, "一"), Text(2, string.Empty) });
        preview.Arrived(new[] { Text(1, "二") });
        preview.Arrived(new[] { Text(1, "贰") });
        CollectionAssert.AreEqual(new[] { "一||" }, drawn);
        first.SetResult();
        while (drawn.Count < 2)
        {
            await Task.Yield();
        }

        second.SetResult();
        await preview.FinishAsync();
        CollectionAssert.AreEqual(new[] { "一||", "一|贰|" }, drawn);
        preview.Arrived(new[] { Text(2, "三") });
        Assert.AreEqual(2, drawn.Count);
    }
}
