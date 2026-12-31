// 大模型流式请求的公共部分：按「关闭思考」分档发请求；服务不认我们多带的参数时换一种带法重发（PLAN-v41 R213，mac e2f6c06b：
// 思考参数被拒降一档、max_tokens 被拒去掉它，判断在 Core AiEndpoint.Retry；正文已经露出来以后不重发）。
// 成功的带法按「地址 + 模型 + 附加请求参数」记在内存里，下次直接从它开始。
// 附加请求参数（PLAN-v60 §2）最后并进去：重发时去掉的只是程序自己带的，用户写的一直在；服务端不认就照原话报。
// 没翻完的（输出到上限，或服务中途停下，Core AiReply.Ending）先给半截、再抛 Truncated / Stopped；停下时一个字都没有的抛 Refused（PLAN-v70 R427）。
using System.Text.Json;
using System.Text.Json.Nodes;
using KittyTools.Core;
using KittyTools.Infrastructure;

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
            // 要翻的那段（最后一条消息）：清洗译文时看引号、</think> 是不是原文带来的
            var source = ((body["messages"] as JsonArray)?.LastOrDefault() as JsonObject)?["content"]?.GetValue<string>() ?? string.Empty;
            var text = new StreamingText(source);
            var ending = AiEnding.None;
            var changed = false;
            string? shown = null;
            AiAttempt? retry = null;

            var events = TranslateHttp.StreamAsync(url, headers, request, cancellationToken, patient: ExtraBody.OwnsThinking(extra))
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
                        Log.Warn($"translate.bad-chunk chars={events.Current.Length}");
                        continue;
                    }

                    using (document)
                    {
                        var root = document.RootElement;
                        var serverMessage = AiReply.Message(root);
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
                        if (piece.IsWhole)
                        {
                            text = new StreamingText(source);
                        }

                        if (piece.Text is { } content)
                        {
                            text.Append(content);
                        }

                        ending = ending == AiEnding.None ? piece.Ending : ending;
                        if (piece.OddEnding is { } odd)
                        {
                            Log.Info($"translate.odd-ending reason={odd}");
                        }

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
                throw ending == AiEnding.Stopped ? TranslateError.Refused : TranslateError.EmptyResult;
            }

            if (!changed || shown != final)
            {
                yield return final;
            }

            if (ending != AiEnding.None)
            {
                throw ending == AiEnding.Stopped ? TranslateError.Stopped : TranslateError.Truncated;
            }

            yield break;
        }
    }
}
