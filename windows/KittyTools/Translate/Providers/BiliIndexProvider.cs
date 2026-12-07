// 哔哩哔哩 Index（PLAN-v29 R127，照 mac Translate/Providers/FreeProviders.swift 的 BiliIndex，2026-11-27）：B 站 Index 团队公开的
// 免费大模型翻译接口（OpenAI 兼容、SSE 流式；官方 GitHub bilibili/Index-Translate 的 README「免费公网 API」一节）。
// key 是公开的固定值，不是密钥：不进凭据管理器、设置里没有密钥那一节。提示词用智谱那份（ZhipuProvider.Messages：中文 system +
// <原文> 标签；mac 实测官方 README 那句「请将以下文本翻译为…」的写法，原文是问句、指令时它会去回答）。
// 关思考照官方脚本传 chat_template_kwargs.enable_thinking = false，temperature 0。只有这一档：开着思考时正文前面多一段只有闭标签的
// </think>（mac 实测），StreamingText 去不掉；哪天不认这个参数报 400 就照常报错，不退到不关思考那一档出脏字。
using System.Text.Json.Nodes;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class BiliIndexProvider
{
    public static readonly Uri Endpoint = new("https://index-translate.bilibili.com/v1/chat/completions");

    /// <summary>公开的固定 key（官方说明是公开免费的接口；实测服务端不校验它）。</summary>
    public const string PublicKey = "bili";

    /// <summary>/v1/models 写这三种规模最多输出 4096 个 token（传多了 400「请求参数或格式有误」）；长文照它切段。</summary>
    public const int MaxTokens = 4096;

    /// <summary>三种规模，第一个是默认（mac TranslateService.indexModels）。</summary>
    public static readonly string[] Models = { "Index-Translate-35B-A3B", "Index-Translate-9B", "Index-Translate-2B" };

    /// <summary>存的不在里面（下架了的、别的值）回落第一个。</summary>
    public static string Model(string? stored) => stored is not null && Models.Contains(stored) ? stored : Models[0];

    public static async IAsyncEnumerable<string> StreamAsync(
        TranslateServiceConfig service,
        TranslateRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var model = Model(service.Model);
        var body = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = MaxTokens,
            ["stream"] = true,
            ["temperature"] = 0,
            ["messages"] = ZhipuProvider.Messages(service, request),
        };
        var headers = new Dictionary<string, string> { ["Authorization"] = $"Bearer {PublicKey}" };
        IReadOnlyList<IReadOnlyDictionary<string, object?>> tiers = new[]
        {
            new Dictionary<string, object?>
            {
                ["chat_template_kwargs"] = new Dictionary<string, object?> { ["enable_thinking"] = false },
            },
        };
        await foreach (var piece in AiStreamRunner.RunAsync(
                           Endpoint, headers, body, tiers, model, AiStreamRunner.OpenAiDelta, cancellationToken))
        {
            yield return piece;
        }
    }
}
