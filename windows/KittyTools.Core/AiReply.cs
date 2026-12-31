// 大模型 / 翻译接口回来的 JSON 怎么认（纯函数，配单测；照 mac 0.12.1 AIService.openAIDelta / anthropicDelta / ending 和 HTTP.message / whole，
// PLAN-v70 R427 R428）：流里一段是什么、为什么结束的、错误说明写在哪、整条流一行 data: 都没有时回来的是什么。
using System.Text.Json;

namespace KittyTools.Core;

/// <summary>没翻完的两种结束：输出到服务的单次上限；服务中途停下（内容审核拦下、推理出错）。</summary>
public enum AiEnding
{
    None,
    Truncated,
    Stopped,
}

/// <param name="Text">这一段的字；没有是 null。</param>
/// <param name="IsWhole">不是逐段给的，是整篇：换掉前面攒的，不接在后面。</param>
/// <param name="OddEnding">没见过的结束原因（当翻完了），只给日志；带别的字符的不留。</param>
public readonly record struct StreamDelta(
    string? Text = null, bool IsThinking = false, AiEnding Ending = AiEnding.None, bool IsWhole = false, string? OddEnding = null);

/// <summary>整条流一行 data: 都没有时回来的东西（三样里至多一样）：当一段用的 JSON、服务自己说的错、是网页。</summary>
public readonly record struct WholeReply(string? Payload = null, string? Error = null, bool IsWebPage = false);

public static class AiReply
{
    /// <summary>
    /// OpenAI 兼容：choices[0].delta.content；reasoning_content / reasoning 只标「在思考」、不显示。网关不理 stream、整个回来的那种写在 message 里；
    /// 有的网关逐段给完，最后一帧再在 message 里给一遍全文（IsWhole）。
    /// </summary>
    public static StreamDelta OpenAi(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0 || choices[0] is not { ValueKind: JsonValueKind.Object } choice)
        {
            return default;
        }

        var streams = choice.TryGetProperty("delta", out var piece);
        if (!streams)
        {
            choice.TryGetProperty("message", out piece);
        }

        var text = Text(piece, "content");
        var thinking = !string.IsNullOrEmpty(Text(piece, "reasoning_content")) || !string.IsNullOrEmpty(Text(piece, "reasoning"));
        return Ended(new StreamDelta(text, thinking, IsWhole: !streams && !string.IsNullOrEmpty(text)), Text(choice, "finish_reason"));
    }

    /// <summary>Anthropic：content_block_delta 里的 text_delta；thinking_delta 只标「在思考」；message_delta 的 stop_reason 看是不是没翻完。</summary>
    public static StreamDelta Anthropic(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("delta", out var delta))
        {
            return default;
        }

        return (Text(root, "type"), Text(delta, "type")) switch
        {
            ("content_block_delta", "text_delta") => new StreamDelta(Text(delta, "text")),
            ("content_block_delta", "thinking_delta") => new StreamDelta(IsThinking: true),
            ("message_delta", _) => Ended(default, Text(delta, "stop_reason")),
            _ => default,
        };
    }

    /// <summary>
    /// 服务给的结束原因 → 是不是没翻完。只认点名的（各家文档里的值），不认识的当翻完：有的网关发「eos」「STOP」、字符串「null」这类
    /// 非标准的值，当没翻完的话每次都不进历史、不给复制和替换。
    /// </summary>
    public static AiEnding Ending(string? reason) => reason?.ToLowerInvariant() switch
    {
        // model_length 是 Mistral 的
        "length" or "max_tokens" or "model_context_window_exceeded" or "model_length" => AiEnding.Truncated,
        // 智谱 sensitive / network_error，DeepSeek insufficient_system_resource，Anthropic refusal，OpenRouter / Mistral error
        "sensitive" or "network_error" or "insufficient_system_resource" or "refusal" or "error" => AiEnding.Stopped,
        // Gemini 的兼容接口在后面跟着细分的原因（「content_filter: …」）
        { } other when other.StartsWith("content_filter", StringComparison.Ordinal) => AiEnding.Stopped,
        _ => AiEnding.None,
    };

    /// <summary>
    /// 错误 JSON 里的说明：error.message → 字符串 error → 有 error 时的顶层 message；最外层是数组的（Gemini 的兼容接口）看第一个。没有是 null。
    /// failed：已经知道这一次没成（状态码不对、流里一行都没有），另认没有 error 的几种写法：DeepL、硅基流动的顶层 message，FastAPI 的 detail
    /// （一句话，或者一串 {msg}）。成了的只认 error，免得把正常内容里的 message 当错误。
    /// </summary>
    public static string? Message(JsonElement root, bool failed = false)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.GetArrayLength() > 0 ? Message(root[0], failed) : null;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (root.TryGetProperty("error", out var error) && error.ValueKind != JsonValueKind.Null)
        {
            if (Text(error, "message") is { } nested)
            {
                return nested;
            }

            if (error.ValueKind == JsonValueKind.String && error.GetString() is { Length: > 0 } said)
            {
                return said;
            }

            if (Text(root, "message") is { } top)
            {
                return top;
            }
        }

        if (!failed)
        {
            return null;
        }

        foreach (var key in new[] { "message", "detail", "msg" })
        {
            if (Text(root, key) is { Length: > 0 } said)
            {
                return said;
            }
        }

        if (!root.TryGetProperty("detail", out var detail) || detail.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var details = detail.EnumerateArray().Select(item => Text(item, "msg")).OfType<string>().ToList();
        return details.Count == 0 ? null : string.Join("; ", details);
    }

    /// <summary>
    /// 整条流一行 data: 都没有时回来的是什么：网页说地址不对；错误就照它说的报；网关不理 stream、整个回了一份 JSON 就当一段用；都不是 = 空的。
    /// 不看响应的类型：有的网关类型写成 JSON、正文照样是 data: 流。
    /// </summary>
    public static WholeReply Whole(string body)
    {
        var text = body.Trim();
        if (text.StartsWith('<'))
        {
            return new WholeReply(IsWebPage: true);
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            var hasChoices = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("choices", out _);
            return Message(root, failed: !hasChoices) is { } said ? new WholeReply(Error: said) : new WholeReply(Payload: text);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static StreamDelta Ended(StreamDelta delta, string? reason)
    {
        var known = string.IsNullOrEmpty(reason) || reason.ToLowerInvariant() is "stop" or "end_turn" or "stop_sequence" or "tool_calls" or "null";
        var ending = Ending(reason);
        return delta with
        {
            Ending = ending,
            OddEnding = !known && ending == AiEnding.None && reason!.Length <= 40 &&
                        reason.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '_' or '-')
                ? reason
                : null,
        };
    }

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
