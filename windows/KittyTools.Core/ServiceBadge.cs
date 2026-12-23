// 翻译卡和设置里的服务图标（纯函数，配单测）：有官方 logo 用 logo（Logo，照 mac ServiceTile.logo(for:)），
// 没有就是品牌色块 + 首字（Color、Letter，照 mac ServiceTile.color / monogram；PLAN-v49 起和 mac 同一套颜色）。
using System.Globalization;

namespace KittyTools.Core;

public static class ServiceBadge
{
    /// <summary>
    /// 品牌色（0xRRGGBB）。自己加的 AI：Anthropic、Azure 协议用它们的颜色，OpenAI 协议看名字里有没有 Gemini、GPT、OpenAI；
    /// 都认不出按名字算一个色相（同一个名字总是同一个颜色）。
    /// </summary>
    public static uint Color(string kind, string? protocol, string name)
    {
        bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);

        return kind switch
        {
            "zhipu" => 0x3D5AFE,
            "baidu" => 0x2932E1,
            "youdao" or "youdaoDict" => 0xE1251B,
            "google" => 0x4285F4,
            "deepl" => 0x0F2B46,
            "microsoft" => 0x0078D4,
            "volcengine" => 0x1664FF,
            "tencent" => 0x0052D9,
            "bilibili" => 0x00A1D6,
            "aliyun" => 0xFF6A00,
            "apple" => 0x5E5CE6,
            "ai" when protocol == "anthropic" => 0xD97757,
            "ai" when protocol == "azure" => 0x0078D4,
            "ai" when Has("gemini") => 0x4F7DF3,
            _ when Has("gpt") || Has("openai") => 0x10A37F,
            _ => MediaRules.FromHsb(name.EnumerateRunes().Aggregate(0, (hash, rune) => ((hash * 31) + rune.Value) & 0xFFFF) % 360 / 360.0, 0.55, 0.85),
        };
    }

    /// <summary>
    /// 首字：给的是界面上显示的短名字。第一个字不是 ASCII 就用它（智谱 GLM → 智），否则第一个字母、大写；一个字母都没有用第一个字符，空的「?」。
    /// </summary>
    public static string Letter(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return "?";
        }

        var first = StringInfo.GetNextTextElement(trimmed);
        return !char.IsAscii(first[0]) || !trimmed.Any(char.IsLetter)
            ? first
            : char.ToUpperInvariant(trimmed.First(char.IsLetter)).ToString();
    }

    /// <summary>
    /// 官方 logo（Resources/ServiceLogo 里的文件名，不带 .png）：内置服务按种类；AI 服务 Azure 用微软，其余按厂商——
    /// 先看补全后的服务地址、再看服务名里的关键词、都认不出而协议是 Anthropic 的算 Anthropic。认不出是谁时 null（用色块首字）。
    /// </summary>
    public static string? Logo(string kind, string? protocol, string? baseUrl, string name)
    {
        if (kind != "ai")
        {
            // 有道词典和有道翻译是同一个牌子（mac）；系统翻译没有 logo，用色块
            return kind switch
            {
                "zhipu" or "baidu" or "youdao" or "google" or "deepl" or "microsoft" or "volcengine" or "tencent" => kind,
                "youdaoDict" => "youdao",
                _ => null,
            };
        }

        var aiProtocol = AiEndpoint.ParseProtocol(protocol);
        if (aiProtocol == AiProtocol.Azure)
        {
            return "microsoft";
        }

        var vendor = (AiEndpoint.Resolve(baseUrl, aiProtocol) is { } url ? AiEndpoint.VendorOf(url) : null)
            ?? AiEndpoint.VendorOfName(name)
            ?? (aiProtocol == AiProtocol.Anthropic ? AiVendor.Anthropic : (AiVendor?)null);
        return vendor?.ToString().ToLowerInvariant();
    }

    /// <summary>自带底色的满版 logo 直接裁圆角；其余只有图形，垫白底、四周留 14%（mac fullBleed）。</summary>
    public static bool IsFullBleed(string logo)
        => logo is "zhipu" or "baidu" or "youdao" or "anthropic" or "kimi" or "openrouter" or "grok" or "minimax";
}
