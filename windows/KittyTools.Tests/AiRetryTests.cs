// 大模型参数被旧网关拒绝时怎么重发（PLAN-v41 R213）：期望值照 mac（KittyToolsTests/TranslateTests.swift › AIServiceTests ›
// retriesWithoutRejectedParameters，e2f6c06b），两句报错是用户反馈的原话。mac 那边逐次核对请求体；Windows 的请求体在 App 里拼
// （AiStreamRunner：档位并进去、去掉 max_tokens），这里核对每一次的带法（第几档、去没去 max_tokens）和那一档带的参数。
// mac 的 gatewayRetriesEndToEnd（假网关端到端）靠 URLProtocol，Windows 的 HttpClient 在 App 里，没有搬：真机手测 2985。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class AiRetryTests
{
    private static readonly Uri Gateway = new("https://llm.example.com/v1/chat/completions");

    private const string Effort = "litellm.APIConnectionError: Invalid reasoning effort: none Traceback (most recent call last):";

    private const string MaxTokens = "litellm.BadRequestError: OpenAIException - Unsupported parameter: 'max_tokens' is not " +
                                     "supported with this model. Use 'max_completion_tokens' instead.";

    /// <summary>照服务端的几次回复走一遍，交回每次的带法；null 回复 = 这一次成功。</summary>
    private static List<AiAttempt> Walk((int? Status, string Said)?[] replies, int tiers, bool canDrop = true, string model = "some-model")
    {
        var attempt = new AiAttempt();
        var sent = new List<AiAttempt>();
        foreach (var reply in replies)
        {
            sent.Add(attempt);
            if (reply is not { } rejected ||
                AiEndpoint.Retry(rejected.Status, rejected.Said, attempt, model, tiers, canDrop) is not { } next)
            {
                break;
            }

            attempt = next;
        }

        return sent;
    }

    [TestMethod]
    public void RetriesWithoutRejectedParameters()
    {
        var tiers = AiEndpoint.Tiers(Gateway, AiProtocol.OpenAi, "some-model");
        Assert.AreEqual("none", tiers[0]["reasoning_effort"]);
        Assert.AreEqual(0, tiers[^1].Count);

        // 报错 1：不认 reasoning_effort none，包成 500 → 第二次不带思考参数，max_tokens 照带
        var first = Walk(new (int?, string)?[] { (500, Effort), null }, tiers.Count);
        CollectionAssert.AreEqual(new[] { new AiAttempt(), new AiAttempt(Tier: 1) }, first);
        Assert.IsFalse(tiers[first[1].Tier].ContainsKey("reasoning_effort"));

        // 报错 2：推理模型只认 max_completion_tokens → 去掉 max_tokens；接着 none 也不认（GPT-5）就再降一档
        var none = "Unsupported value: 'reasoning_effort' does not support 'none'.";
        var second = Walk(new (int?, string)?[] { (400, MaxTokens), (400, none), null }, tiers.Count);
        CollectionAssert.AreEqual(
            new[] { new AiAttempt(), new AiAttempt(DropsMaxTokens: true), new AiAttempt(Tier: 1, DropsMaxTokens: true) }, second);

        // Anthropic 协议必填 max_tokens：不去掉，400 照常只降档
        CollectionAssert.AreEqual(
            new[] { new AiAttempt(), new AiAttempt(Tier: 1) },
            Walk(new (int?, string)?[] { (400, MaxTokens), null }, tiers.Count, canDrop: false));
    }

    [TestMethod]
    public void DoesNotRetry()
    {
        // 不重发的：到了最后一档、密钥 / 额度 / 超时 / 网关过载、没提到参数的 500、只是模型名里带关键词、
        // 自己的提示（没有服务端原话：「没有返回译文」里有「思考」、截断）
        AiAttempt? Retry(int? status, string? said, AiAttempt attempt)
            => AiEndpoint.Retry(status, said, attempt, "Kimi-K2-Thinking", 2, canDropMaxTokens: true);

        Assert.IsNull(Retry(500, Effort, new AiAttempt(Tier: 1, DropsMaxTokens: true)));
        foreach (var (status, said) in new (int?, string?)[]
                 {
                     (401, "Invalid reasoning effort"), (429, "Rate limit for reasoning models"), (503, "reasoning backend overloaded"),
                     (500, "Internal server error"), (500, "model kimi-k2-thinking is overloaded"), (null, null), (500, null),
                 })
        {
            Assert.IsNull(Retry(status, said, new AiAttempt()), $"{status} {said}");
        }

        // 原来的规矩照旧：400 / 422 不看说明也降一档
        Assert.AreEqual(new AiAttempt(Tier: 1), Retry(422, string.Empty, new AiAttempt()));
        // 模型名不带关键词时不动原话（名字只有一个字母也不会把「max_tokens」吃掉）
        Assert.AreEqual(new AiAttempt(DropsMaxTokens: true), AiEndpoint.Retry(400, MaxTokens, new AiAttempt(), "m", 2, canDropMaxTokens: true));
    }
}
