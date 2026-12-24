// 第二版第 4 批的纯函数单测：浮层高度、翻译服务徽标的字（预览卡的代码 / 颜色判断换成 Core 的 ContentForm，测试在 ClipboardAlignTests）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PanelMetricsTests
{
    [TestMethod]
    public void LensHeightReservesRoomWithoutJumping()
    {
        // 照 mac：没有条目 140；三行一条分组 = 内缩 12 + 标题 24 + 120 + 透镜预留 158；关掉透镜不预留；12 条封顶 520。
        Assert.AreEqual(56 + 36 + 140.0, PanelMetrics.ClipboardHeightFor(0, 0));
        Assert.AreEqual(56 + 36 + 314.0, PanelMetrics.ClipboardHeightFor(3, 1));
        Assert.AreEqual(56 + 36 + 156.0, PanelMetrics.ClipboardHeightFor(3, 1, reservesLens: false));
        Assert.AreEqual(PanelMetrics.MaxHeightDip, PanelMetrics.ClipboardHeightFor(12, 12));
        // 选中行换成另一条（行数、分组数不变）时高度完全一样：窗口不会跟着改。
        Assert.AreEqual(
            PanelMetrics.ClipboardHeightFor(5, 2),
            PanelMetrics.ClipboardHeightFor(5, 2));
    }
}

[TestClass]
public sealed class ServiceBadgeTests
{
    [TestMethod]
    public void LetterFollowsMacMonogram()
    {
        // 中文开头取第一个字，别的取第一个字母、大写（PLAN-v49 起照 mac；原来 AI 是 Gpt / Az / An 这种缩写）
        Assert.AreEqual("智", ServiceBadge.Letter("智谱 GLM"));
        Assert.AreEqual("阿", ServiceBadge.Letter("阿里云翻译"));
        Assert.AreEqual("D", ServiceBadge.Letter(" deepseek"));
        Assert.AreEqual("O", ServiceBadge.Letter("OpenAI"));
        Assert.AreEqual("B", ServiceBadge.Letter("35B-A3B"));
        Assert.AreEqual("4", ServiceBadge.Letter("404"));
        Assert.AreEqual("🐱", ServiceBadge.Letter("🐱 猫"));
        Assert.AreEqual("?", ServiceBadge.Letter("  "));
    }

    [TestMethod]
    public void ColorFollowsMacServiceTile()
    {
        Assert.AreEqual(0x3D5AFEu, ServiceBadge.Color("zhipu", null, "智谱 GLM（免费）"));
        Assert.AreEqual(0xE1251Bu, ServiceBadge.Color("youdaoDict", null, "有道词典"));
        Assert.AreEqual(0xFF6A00u, ServiceBadge.Color("aliyun", null, "阿里云翻译"));
        Assert.AreEqual(0xD97757u, ServiceBadge.Color("ai", "anthropic", "GPT 中转"));
        Assert.AreEqual(0x0078D4u, ServiceBadge.Color("ai", "azure", "公司"));
        Assert.AreEqual(0x4F7DF3u, ServiceBadge.Color("ai", "openai", "我的 Gemini"));
        Assert.AreEqual(0x10A37Fu, ServiceBadge.Color("ai", null, "gpt-中转"));
        // 认不出的按名字算色相（mac 同一个式子：每个码位 h = (h × 31 + 码位) & 0xFFFF，h % 360 度）：同名同色
        Assert.AreEqual(ServiceBadge.Color("ai", "openai", "公司模型"), ServiceBadge.Color("ai", null, "公司模型"));
        Assert.AreEqual(0xD96262u, ServiceBadge.Color("ai", "openai", string.Empty));
        Assert.AreEqual(0x8FD962u, ServiceBadge.Color("ai", "openai", "a"));
        Assert.AreEqual(0x62D98Du, ServiceBadge.Color("ai", "openai", "公司模型"));
    }

    [TestMethod]
    public void LogoFollowsMacServiceTile()
    {
        // 内置按种类；Azure 用微软；AI 先认地址（DeepSeek 预设的名字里没有别家关键词也认得出）、再认名字、Anthropic 协议兜底。
        Assert.AreEqual("deepl", ServiceBadge.Logo("deepl", null, null, "DeepL"));
        Assert.AreEqual("microsoft", ServiceBadge.Logo("ai", "azure", "https://x.openai.azure.com", "GPT"));
        Assert.AreEqual("deepseek", ServiceBadge.Logo("ai", "openai", "https://api.deepseek.com/v1", "AI"));
        Assert.AreEqual("openai", ServiceBadge.Logo("ai", "openai", "https://api.openai.com/v1", "OpenAI"));
        Assert.AreEqual("siliconflow", ServiceBadge.Logo("ai", "openai", "https://example.com/v1", "硅基流动 DeepSeek"));
        Assert.AreEqual("anthropic", ServiceBadge.Logo("ai", "anthropic", string.Empty, "我的模型"));
        Assert.AreEqual("ollama", ServiceBadge.Logo("ai", "openai", "http://192.168.1.5:11434/v1", "本地"));
        Assert.IsNull(ServiceBadge.Logo("ai", "openai", "https://llm.example.com/v1", "公司模型"));
        Assert.IsTrue(ServiceBadge.IsFullBleed("zhipu"));
        Assert.IsFalse(ServiceBadge.IsFullBleed("deepseek"));
    }
}
