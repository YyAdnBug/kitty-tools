// 大模型服务的附加请求参数（PLAN-v60 §2）：读和报错的位置、撞了听谁的、并进请求体、长文切段的上限。
using System.Text.Json.Nodes;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ExtraBodyTests
{
    private static JsonObject Fields(string text)
    {
        var (fields, problem) = ExtraBody.Read(text);
        Assert.IsNull(problem, text);
        return fields!;
    }

    private static ExtraBodyProblem Problem(string text)
    {
        var (fields, problem) = ExtraBody.Read(text);
        Assert.IsNull(fields, text);
        return problem!;
    }

    [TestMethod]
    public void EmptyIsNothing()
    {
        foreach (var text in new[] { null, "", "  ", "\r\r" })
        {
            Assert.AreEqual((null, null), ExtraBody.Read(text));
            Assert.IsNull(ExtraBody.Stored(text));
            Assert.IsNull(ExtraBody.Cleaned(text));
        }

        Assert.AreEqual(0, Fields("{}").Count);
        Assert.IsNull(ExtraBody.Cleaned("{ }"), "只写了 {} 等于没写");
    }

    [TestMethod]
    public void ReadsAnObject()
    {
        // 输入框给的换行是 \r
        var fields = Fields("{\r  \"temperature\": 0.30,\r  \"top_p\": 1e-1,\r  \"stop\": [\"。\"],\r  \"thinking\": {\"type\": \"enabled\"}\r}");
        CollectionAssert.AreEqual(new[] { "temperature", "top_p", "stop", "thinking" }, fields.Select(pair => pair.Key).ToList());
        Assert.AreEqual("0.30", fields["temperature"]!.ToJsonString(), "数字照用户写的样子发，不改写");
        Assert.AreEqual("{\n\"a\": 1\n}", ExtraBody.Stored("{\r\"a\": 1\r\n}"));
        Assert.AreEqual("{\"a\": 1}", ExtraBody.Cleaned("  {\"a\": 1}\r"));
        Assert.IsNull(ExtraBody.Cleaned("{\"a\": }"));
    }

    [TestMethod]
    public void SyntaxErrorsSayWhere()
    {
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, 1, 17), Problem("{\"temperature\": }"));
        // 第三行多了一个逗号后面接 }：位置是那一行的 }
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, 3, 1), Problem("{\r  \"top_p\": 0.5,\r}"));
        // 中文引号；前面有汉字时按字数、不按字节数
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, 1, 2), Problem("{“top_p”: 1}"));
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, 1, 14), Problem("{\"stop\": \"句号\"，\"n\": 1}"));
        // 没写完：停在末尾
        Assert.AreEqual(1, Problem("{\"a\": 1").Line);
        Assert.AreEqual(ExtraBodyProblemKind.Syntax, Problem("{\"a\": 1} {}").Kind);
        Assert.AreEqual(ExtraBodyProblemKind.Syntax, Problem("{\"a\": 1 // 注释\n}").Kind);
        Assert.AreEqual(ExtraBodyProblemKind.Syntax, Problem("temperature: 0.3").Kind);
        // 半个代理对：解析过得去，发请求时才会抛，在这里就拦下
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, 2, 6), Problem("{\n\"a\": \"\\ud800\"}"));
        Assert.AreEqual(ExtraBodyProblemKind.Syntax, Problem(new string('[', 100)).Kind, "嵌得太深也只是报错");
    }

    [TestMethod]
    public void OnlyObjectsWithoutReservedOrRepeatedFields()
    {
        foreach (var text in new[] { "[1]", "0.3", "\"temperature\"", "null", "[{\"a\": 1}]" })
        {
            Assert.AreEqual(ExtraBodyProblemKind.NotObject, Problem(text).Kind, text);
        }

        foreach (var name in new[] { "model", "messages", "stream", "system" })
        {
            Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Reserved, Field: name), Problem($"{{\"top_p\": 1, \"{name}\": 1}}"));
        }

        Assert.AreEqual(2, Fields("{\"stream_options\": {\"include_usage\": true}, \"metadata\": {\"model\": \"x\"}}").Count, "只管最外层、名字要一样");
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Duplicate, Field: "top_p"), Problem("{\"top_p\": 1, \"top_p\": 0.5}"));
        Assert.AreEqual(new ExtraBodyProblem(ExtraBodyProblemKind.Duplicate, Field: "a"), Problem("{\"x\": {\"a\": 1, \"a\": 2}}"));
        Assert.AreEqual(2, Fields("{\"x\": {\"a\": 1}, \"a\": 2}").Count, "不同层同名不算");
        Assert.AreEqual(ExtraBodyProblemKind.TooLong, Problem("{\"a\": \"" + new string('x', ExtraBody.MaxLength) + "\"}").Kind);
    }

    [TestMethod]
    public void UserFieldsWin()
    {
        Assert.IsFalse(ExtraBody.OwnsThinking(null));
        Assert.IsFalse(ExtraBody.OwnsThinking(Fields("{\"temperature\": 0}")));
        foreach (var name in new[] { "thinking", "reasoning", "reasoning_effort", "enable_thinking", "chat_template_kwargs" })
        {
            Assert.IsTrue(ExtraBody.OwnsThinking(Fields($"{{\"{name}\": null}}")), name);
        }

        var completion = Fields("{\"max_completion_tokens\": 2000}");
        Assert.IsTrue(ExtraBody.OwnsOutputLimit(completion, AiProtocol.OpenAi));
        Assert.IsFalse(ExtraBody.OwnsOutputLimit(completion, AiProtocol.Anthropic), "Anthropic 的 max_tokens 必填，程序的照发");
        Assert.IsTrue(ExtraBody.OwnsOutputLimit(Fields("{\"max_tokens\": 8000}"), AiProtocol.Anthropic));
        Assert.IsFalse(ExtraBody.OwnsOutputLimit(null, AiProtocol.OpenAi));

        var request = JsonNode.Parse("{\"model\":\"m\",\"stream\":true,\"thinking\":{\"type\":\"disabled\"},\"max_tokens\":4096}")!.AsObject();
        var extra = Fields("{\"max_tokens\": 100, \"thinking\": {\"type\": \"enabled\", \"budget_tokens\": 1024}, \"user\": null}");
        ExtraBody.Merge(request, extra);
        ExtraBody.Merge(request, null);
        Assert.AreEqual(
            "{\"model\":\"m\",\"stream\":true,\"thinking\":{\"type\":\"enabled\",\"budget_tokens\":1024},\"max_tokens\":100,\"user\":null}",
            request.ToJsonString().Replace(" ", string.Empty));
        // 并进去的是抄的一份：同一段参数每次请求都要用
        ExtraBody.Merge(new JsonObject(), extra);
    }

    [TestMethod]
    public void LongTextFollowsTheUsersLimit()
    {
        Assert.AreEqual(4096, ExtraBody.OutputTokens(null, AiProtocol.OpenAi, 4096));
        Assert.AreEqual(4096, ExtraBody.OutputTokens(Fields("{\"top_p\": 1}"), AiProtocol.OpenAi, 4096));
        Assert.AreEqual(16000, ExtraBody.OutputTokens(Fields("{\"max_tokens\": 16000}"), AiProtocol.OpenAi, 4096));
        Assert.AreEqual(16000, ExtraBody.OutputTokens(Fields("{\"max_completion_tokens\": 16000}"), AiProtocol.OpenAi, null), "官方地址原来不切");
        Assert.AreEqual(4096, ExtraBody.OutputTokens(Fields("{\"max_completion_tokens\": 16000}"), AiProtocol.Anthropic, 4096));
        Assert.AreEqual(ExtraBody.MinOutputTokens, ExtraBody.OutputTokens(Fields("{\"max_tokens\": 10}"), AiProtocol.OpenAi, 4096), "写得很小也不切成几百段");
        Assert.AreEqual(4096, ExtraBody.OutputTokens(Fields("{\"max_tokens\": \"很多\"}"), AiProtocol.OpenAi, 4096));
        Assert.IsNull(ExtraBody.OutputTokens(Fields("{\"max_tokens\": -1}"), AiProtocol.OpenAi, null));
    }
}
