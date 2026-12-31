// 翻译跟上 mac 0.12.1（PLAN-v70 R427–R430 R435）：大模型回包怎么认（结束原因、错误说明、整个回来的）、译文清洗、有道签名、
// 划词取来的是不是选中的字、替换前核对选区、读屏念哪几句。期望值照 mac（TranslateTests / ProviderSigningTests / SelectionReaderTests）。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class PlanV70TranslateTests
{
    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    // mac: endingReasons()
    [TestMethod]
    public void EndingReasons()
    {
        foreach (var reason in new[] { "length", "max_tokens", "model_context_window_exceeded", "model_length" })
        {
            Assert.AreEqual(AiEnding.Truncated, AiReply.Ending(reason), reason);
        }

        foreach (var reason in new[]
                 {
                     "sensitive", "network_error", "insufficient_system_resource", "refusal", "error", "content_filter",
                     "content_filter: PROHIBITED_CONTENT",
                 })
        {
            Assert.AreEqual(AiEnding.Stopped, AiReply.Ending(reason), reason);
        }

        foreach (var reason in new[] { "stop", "STOP", "end_turn", "stop_sequence", "tool_calls", "eos", "null", "", null })
        {
            Assert.AreEqual(AiEnding.None, AiReply.Ending(reason), reason);
        }
    }

    [TestMethod]
    public void OpenAiDeltas()
    {
        Assert.AreEqual(new StreamDelta("你好"), AiReply.OpenAi(Json("""{"choices":[{"delta":{"content":"你好"}}]}""")));
        Assert.IsTrue(AiReply.OpenAi(Json("""{"choices":[{"delta":{"reasoning_content":"hmm"}}]}""")).IsThinking);
        Assert.AreEqual(
            new StreamDelta(string.Empty, IsThinking: true),
            AiReply.OpenAi(Json("""{"choices":[{"delta":{"reasoning":"hmm","content":""}}]}""")));
        Assert.AreEqual(AiEnding.Truncated, AiReply.OpenAi(Json("""{"choices":[{"delta":{},"finish_reason":"length"}]}""")).Ending);
        Assert.AreEqual(default, AiReply.OpenAi(Json("""{"choices":[{"delta":{},"finish_reason":"stop"}]}""")));
        Assert.AreEqual(default, AiReply.OpenAi(Json("""{"choices":[]}""")));
        // 没见过的原因当翻完，只记进日志
        Assert.AreEqual("eos", AiReply.OpenAi(Json("""{"choices":[{"delta":{},"finish_reason":"eos"}]}""")).OddEnding);
    }

    // 网关不理 stream，整个回来：字写在 message 里
    [TestMethod]
    public void OpenAiWholeMessage()
    {
        var whole = AiReply.OpenAi(Json("""{"choices":[{"message":{"content":"你好"},"finish_reason":"stop"}]}"""));
        Assert.AreEqual("你好", whole.Text);
        Assert.IsTrue(whole.IsWhole);
        Assert.IsFalse(AiReply.OpenAi(Json("""{"choices":[{"message":{"content":""}}]}""")).IsWhole);
    }

    [TestMethod]
    public void AnthropicDeltas()
    {
        Assert.AreEqual("Hi", AiReply.Anthropic(Json("""{"type":"content_block_delta","delta":{"type":"text_delta","text":"Hi"}}""")).Text);
        Assert.IsTrue(AiReply.Anthropic(Json("""{"type":"content_block_delta","delta":{"type":"thinking_delta","thinking":"x"}}""")).IsThinking);
        Assert.AreEqual(AiEnding.Truncated, AiReply.Anthropic(Json("""{"type":"message_delta","delta":{"stop_reason":"max_tokens"}}""")).Ending);
        Assert.AreEqual(AiEnding.Stopped, AiReply.Anthropic(Json("""{"type":"message_delta","delta":{"stop_reason":"refusal"}}""")).Ending);
        Assert.AreEqual(default, AiReply.Anthropic(Json("""{"type":"message_delta","delta":{"stop_reason":"end_turn"}}""")));
    }

    // 错误说明写在哪（mac HTTP.message）
    [TestMethod]
    public void ErrorMessages()
    {
        Assert.AreEqual("Quota exceeded", AiReply.Message(Json("""{"message":"Quota exceeded"}"""), failed: true));
        Assert.AreEqual("no model", AiReply.Message(Json("""{"code":20012,"message":"no model","data":null}"""), failed: true));
        Assert.AreEqual("bad key", AiReply.Message(Json("""[{"error":{"code":400,"message":"bad key"}}]""")));
        Assert.AreEqual("nope", AiReply.Message(Json("""{"detail":"nope"}"""), failed: true));
        Assert.AreEqual("field required", AiReply.Message(Json("""{"detail":[{"loc":["body"],"msg":"field required"}]}"""), failed: true));
        // 成了的只认 error：正常内容里的 message 不当错误
        Assert.IsNull(AiReply.Message(Json("""{"message":"ok"}""")));
        Assert.IsNull(AiReply.Message(Json("""{"error":null,"message":"ok"}""")));
    }

    // 一行 data: 都没有的回包（mac HTTP.whole）
    [TestMethod]
    public void WholeReplies()
    {
        Assert.AreEqual("no", AiReply.Whole("""{"code":1,"message":"no"}""").Error);
        Assert.IsTrue(AiReply.Whole("<!DOCTYPE html><html></html>").IsWebPage);
        const string reply = """{"choices":[{"message":{"content":"你好"}}]}""";
        Assert.AreEqual(reply, AiReply.Whole(reply + "\n").Payload);
        Assert.AreEqual(default, AiReply.Whole(": keep-alive\n"));
    }

    // 开标签被服务吃掉的 </think>：取它后面的；原文自己带着这个标签就不动
    [TestMethod]
    public void LoneThinkClose()
    {
        var text = new StreamingText("Hello");
        text.Append("先想一想，Hello 是");
        Assert.AreEqual("先想一想，Hello 是", text.Visible);
        text.Append("问候</think>\n你好");
        Assert.AreEqual("你好", text.Visible);
        Assert.AreEqual("你好", text.Final);

        var own = new StreamingText("The </think> tag");
        own.Append("</think> 这个标签");
        Assert.AreEqual("</think> 这个标签", own.Final);
    }

    // 原文自己首尾就是引号的，译文的引号留着
    [TestMethod]
    public void QuotesOfTheSourceStay()
    {
        var quoted = new StreamingText("<原文>\"Hello, world.\"</原文>");
        quoted.Append("“你好，世界。”");
        Assert.AreEqual("“你好，世界。”", quoted.Final);

        var bare = new StreamingText("Hello, world.");
        bare.Append("“你好，世界。”");
        Assert.AreEqual("你好，世界。", bare.Final);
    }

    // 有道签名：换行算两个字、长度和截断按 UTF-16（mac ProviderSigningTests）
    [TestMethod]
    public void YoudaoSignCountsUtf16()
    {
        Assert.AreEqual(
            TranslateSigning.Sha256Hex("k012345678922abcdefghijs1x"),
            TranslateSigning.YoudaoSign("k", "0123456789\r\nabcdefghij", "s", "1", "x"));
        var hindi = string.Concat(Enumerable.Repeat("हिं", 7));
        Assert.AreEqual(21, hindi.Length);
        Assert.AreEqual(
            TranslateSigning.Sha256Hex("k" + hindi[..10] + "21" + hindi[^10..] + "s1x"),
            TranslateSigning.YoudaoSign("k", hindi, "s", "1", "x"));
    }

    // 网页里读到的（mac webSelections；Windows 上丢段落的只有 Firefox）
    [TestMethod]
    public void WebSelectionsPreferCopy()
    {
        const int document = SelectionRead.DocumentControlType;
        Assert.AreEqual(SelectionReadKind.Web, SelectionRead.Outcome(document, "Gecko", "First paragraph.Second one."));
        // 就一个词、带着换行的直接用
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(document, "Gecko", " serendipity "));
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(document, "Gecko", "First.\nSecond."));
        Assert.AreEqual(SelectionReadKind.Web, SelectionRead.Outcome(document, "Gecko", "hello world"));
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(document, "Chrome", "First paragraph.\nSecond one."));
        Assert.AreEqual(SelectionReadKind.Text, SelectionRead.Outcome(SelectionRead.EditControlType, "Gecko", "hello world"));
        Assert.AreEqual(250, SelectionRead.CopyWait(string.Empty));
        Assert.AreEqual(500, SelectionRead.CopyWait(null));
    }

    // 编辑器没选中时拷的是整行（mac isNotSelection）
    [TestMethod]
    public void EmptyEditorSelections()
    {
        const string empty = """{"version":1,"isFromEmptySelection":true,"multicursorText":null}""";
        Assert.IsTrue(SelectionRead.IsEmptyEditorSelection(Encoding.UTF8.GetBytes(empty)));
        Assert.IsFalse(SelectionRead.IsEmptyEditorSelection(Encoding.UTF8.GetBytes(empty.Replace("true", "false"))));
        // 网页自定义数据：前面有长度，字是 UTF-16
        var packed = new byte[] { 1, 0, 0, 0 }.Concat(Encoding.Unicode.GetBytes("vscode-editor-data" + empty)).ToArray();
        Assert.IsTrue(SelectionRead.IsEmptyEditorSelection(packed));
        // 拷的字里碰巧写着这一句：引号是转义过的
        const string quoted = """{"isFromEmptySelection":false,"multicursorText":["\"isFromEmptySelection\":true"]}""";
        Assert.IsFalse(SelectionRead.IsEmptyEditorSelection(Encoding.UTF8.GetBytes(quoted)));
        Assert.IsFalse(SelectionRead.IsEmptyEditorSelection(ReadOnlySpan<byte>.Empty));
    }

    // 粘译文之前核对（mac stillSelects）
    [TestMethod]
    public void StillSelects()
    {
        Assert.IsTrue(SelectionRead.StillSelects("hello world", SelectionReadKind.Text, "hello\u00A0world\n"));
        Assert.IsFalse(SelectionRead.StillSelects("hello world", SelectionReadKind.Text, "hello"));
        Assert.IsFalse(SelectionRead.StillSelects("hello world", SelectionReadKind.Empty, string.Empty));
        Assert.IsTrue(SelectionRead.StillSelects("a\n\nb", SelectionReadKind.Web, "a.b"));
        Assert.IsTrue(SelectionRead.StillSelects("hello world", SelectionReadKind.Unknown, null));
    }

    // 读屏念的那句（mac primaryAnnouncement）
    [TestMethod]
    public void PrimaryAnnouncement()
    {
        Assert.AreEqual("智谱 GLM：第一句。第二句！", TranslateSession.Announcement("智谱 GLM", "第一句。第二句！第三句。"));
        Assert.AreEqual("DeepL：Hello there. How are you?", TranslateSession.Announcement("DeepL", "Hello there. How are you? Fine."));
        Assert.AreEqual("A：一句话", TranslateSession.Announcement("A", "  一句话  "));
        Assert.AreEqual("A：" + new string('长', 80) + "…", TranslateSession.Announcement("A", new string('长', 200)));
    }
}
