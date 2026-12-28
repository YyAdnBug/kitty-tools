// 大模型流式请求的公共部分：按「关闭思考」分档发请求；服务不认我们多带的参数时换一种带法重发（PLAN-v41 R213，mac e2f6c06b：
// 思考参数被拒降一档、max_tokens 被拒去掉它，判断在 Core AiEndpoint.Retry；正文已经露出来以后不重发）。
// 成功的带法按「地址 + 模型 + 附加请求参数」记在内存里，下次直接从它开始。
// 附加请求参数（PLAN-v60 §2）最后并进去：重发时去掉的只是程序自己带的，用户写的一直在；服务端不认就照原话报。
// 输出到上限（finish_reason = length / stop_reason = max_tokens）时先给半截、再抛 Truncated。
using System.Text.Json;
using System.Text.Json.Nodes;
using KittyTools.Core;

namespace KittyTools;

internal static class AiStreamRunner
{
    private static readonly Dictionary<string, AiAttempt> WorkingAttempt = new();
    private static readonly object Gate = new();

    /// <param name="keepsMaxTokens">max_tokens 是必填的（Anthropic 协议），被拒也不去掉。</param>
    /// <param name="extra">用户写的附加请求参数；和程序写的撞了哪些不发，调用方已经定好（tiers、body 里的 max_tokens）。</param>
    public static async IAsyncEnumerable<string> RunAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        JsonObject body,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> tiers,
        string model,
        Func<JsonElement, StreamDelta> delta,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken,
        bool keepsMaxTokens = false,
        JsonObject? extra = null)
    {
        var cacheKey = url + "\n" + model + "\n" + extra?.ToJsonString();
        var canDrop = !keepsMaxTokens && body.ContainsKey("max_tokens");
        AiAttempt attempt;
        lock (Gate)
        {
            attempt = WorkingAttempt.GetValueOrDefault(cacheKey);
        }

        // 同一个地址 + 模型换过协议时档数会变（Azure 4 档、OpenAI 兼容 2 档）：记下的档位别越界
        attempt = attempt with { Tier = Math.Min(attempt.Tier, tiers.Count - 1) };
        while (true)
        {
            var request = (JsonObject)body.DeepClone();
            TranslateHttp.Apply(request, tiers[attempt.Tier]);
            if (attempt.DropsMaxTokens && canDrop)
            {
                request.Remove("max_tokens");
            }

            ExtraBody.Merge(request, extra);
            var text = new StreamingText();
            var truncated = false;
            var changed = false;
            string? shown = null;
            AiAttempt? retry = null;

            var events = TranslateHttp.StreamAsync(url, headers, request, cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            try
            {
                while (true)
                {
                    bool moved;
                    try
                    {
                        moved = await events.MoveNextAsync();
                    }
                    catch (TranslateError error) when (string.IsNullOrEmpty(shown) &&
                                                       AiEndpoint.Retry(error.Status, error.ServerMessage, attempt, model, tiers.Count, canDrop) is { } next)
                    {
                        retry = next;
                        break;
                    }

                    if (!moved)
                    {
                        break;
                    }

                    JsonDocument document;
                    try
                    {
                        document = JsonDocument.Parse(events.Current);
                    }
                    catch (JsonException)
                    {
                        continue;
                    }

                    using (document)
                    {
                        var root = document.RootElement;
                        var serverMessage = TranslateHttp.ServerMessage(root);
                        if (serverMessage is not null)
                        {
                            // 流里报的错（状态码是 200）：正文还没露出来、说的是不认的参数时同样换一种带法重发
                            if (string.IsNullOrEmpty(shown) &&
                                AiEndpoint.Retry(null, serverMessage, attempt, model, tiers.Count, canDrop) is { } next)
                            {
                                retry = next;
                                break;
                            }

                            throw new TranslateError(serverMessage, serverMessage: serverMessage);
                        }

                        var piece = delta(root);
                        if (piece.Text is { } content)
                        {
                            text.Append(content);
                        }

                        truncated |= piece.IsTruncated;
                        var visible = text.Visible;
                        if ((visible.Length > 0 || piece.IsThinking || text.IsThinking) && visible != shown)
                        {
                            shown = visible;
                            changed = true;
                            yield return visible;
                        }
                    }
                }
            }
            finally
            {
                await events.DisposeAsync();
            }

            if (retry is { } again)
            {
                attempt = again;
                continue;
            }

            lock (Gate)
            {
                WorkingAttempt[cacheKey] = attempt;
            }

            var final = text.Final;
            if (final.Length == 0)
            {
                throw TranslateError.EmptyResult;
            }

            if (!changed || shown != final)
            {
                yield return final;
            }

            if (truncated)
            {
                throw TranslateError.Truncated;
            }

            yield break;
        }
    }

    public static StreamDelta OpenAiDelta(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array ||
            choices.GetArrayLength() == 0)
        {
            return default;
        }

        var choice = choices[0];
        var thinking = false;
        string? text = null;
        if (choice.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
        {
            if (delta.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
            {
                text = content.GetString();
            }

            foreach (var name in new[] { "reasoning_content", "reasoning" })
            {
                if (delta.TryGetProperty(name, out var reasoning) && reasoning.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrEmpty(reasoning.GetString()))
                {
                    thinking = true;
                }
            }
        }

        var truncated = choice.TryGetProperty("finish_reason", out var finish) &&
                        finish.ValueKind == JsonValueKind.String && finish.GetString() == "length";
        return new StreamDelta(text, thinking, truncated);
    }

    public static StreamDelta AnthropicDelta(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
        {
            return default;
        }

        switch (type.GetString())
        {
            case "content_block_delta":
                if (root.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object &&
                    delta.TryGetProperty("type", out var deltaType) && deltaType.ValueKind == JsonValueKind.String)
                {
                    return deltaType.GetString() switch
                    {
                        "text_delta" => new StreamDelta(
                            delta.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String
                                ? text.GetString()
                                : null),
                        "thinking_delta" => new StreamDelta(null, true),
                        _ => default,
                    };
                }

                return default;
            case "message_delta":
                var truncated = root.TryGetProperty("delta", out var messageDelta) &&
                                messageDelta.ValueKind == JsonValueKind.Object &&
                                messageDelta.TryGetProperty("stop_reason", out var stop) &&
                                stop.ValueKind == JsonValueKind.String && stop.GetString() == "max_tokens";
                return new StreamDelta(null, false, truncated);
            default:
                return default;
        }
    }
}
