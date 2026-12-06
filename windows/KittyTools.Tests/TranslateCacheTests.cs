// R125：翻译浮窗的短时缓存（照 mac TranslateCacheTests 76d734ce 里纯值那几条：过期、上限、键对不上、覆盖、清空）。
// 浮窗再翻不请求、重新翻译 / Ctrl+R 绕过、出错截断不存、改了配置 / 清空历史 / 锁屏后不命中是接线的事，在 TranslateCoordinator，手测 HANDTEST。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class TranslateCacheTests
{
    private static readonly string Zhipu = TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-flash\"}", "hello", null, "zh-Hans", false, false);

    [TestMethod]
    public void HitsWithinFiveMinutes_NotAfter()
    {
        var cache = new TranslateCache();
        var start = TimeSpan.FromSeconds(100);
        cache.Store("你好", Zhipu, start);
        Assert.AreEqual("你好", cache.Text(Zhipu, start + TimeSpan.FromMinutes(4.9)));
        // 命中不续期：从存进去那一刻算
        Assert.IsNull(cache.Text(Zhipu, start + TranslateCache.Lifetime));
        Assert.AreEqual(0, cache.Count, "过期的顺手扔掉");
    }

    [TestMethod]
    public void KeyCoversServiceAndRequest()
    {
        var cache = new TranslateCache();
        cache.Store("你好", Zhipu, TimeSpan.Zero);
        var now = TimeSpan.FromSeconds(1);
        Assert.IsNull(cache.Text(TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-plus\"}", "hello", null, "zh-Hans", false, false), now), "改了模型");
        Assert.IsNull(cache.Text(TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-flash\"}", "hello", "en", "zh-Hans", false, false), now), "源语言");
        Assert.IsNull(cache.Text(TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-flash\"}", "hello", null, "ja", false, false), now), "目标语言");
        Assert.IsNull(cache.Text(TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-flash\"}", "hello", null, "zh-Hans", true, false), now), "单词模式");
        Assert.IsNull(cache.Text(TranslateCache.Key("{\"id\":\"zhipu\",\"model\":\"glm-4-flash\"}", "hello", null, "zh-Hans", false, true), now), "讲解");
        // 段里带分隔符也拼不出同一个键（每段前面带长度）
        Assert.AreNotEqual(TranslateCache.Key("a\u001F1:b", "c", null, "en", false, false), TranslateCache.Key("a", "b\u001F1:c", null, "en", false, false));
        Assert.AreEqual("你好", cache.Text(Zhipu, now));
    }

    [TestMethod]
    public void OverwritesAndKeepsAtMostFifty()
    {
        var cache = new TranslateCache();
        cache.Store("旧的", Zhipu, TimeSpan.Zero);
        cache.Store("新的", Zhipu, TimeSpan.FromSeconds(1));
        Assert.AreEqual("新的", cache.Text(Zhipu, TimeSpan.FromSeconds(2)), "重新翻译覆盖");

        cache.Store(string.Empty, "空", TimeSpan.FromSeconds(2));
        Assert.IsNull(cache.Text("空", TimeSpan.FromSeconds(2)), "空结果不存");

        for (var i = 0; i < TranslateCache.Limit; i++)
        {
            cache.Store($"译文{i}", $"键{i}", TimeSpan.FromSeconds(10 + i));
        }

        Assert.AreEqual(TranslateCache.Limit, cache.Count);
        Assert.IsNull(cache.Text(Zhipu, TimeSpan.FromSeconds(70)), "满了丢最久没用到的");
        Assert.AreEqual("译文0", cache.Text("键0", TimeSpan.FromSeconds(71)));
        cache.Store("再来一条", "键X", TimeSpan.FromSeconds(72));
        Assert.AreEqual("译文0", cache.Text("键0", TimeSpan.FromSeconds(73)), "刚用过的留着");
        Assert.IsNull(cache.Text("键1", TimeSpan.FromSeconds(73)), "键1 成了最久没用到的");

        cache.Clear();
        Assert.AreEqual(0, cache.Count);
    }
}
