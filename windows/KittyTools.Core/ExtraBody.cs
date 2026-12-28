// 大模型服务的「附加请求参数」（PLAN-v60 §2，2026-12-28 用户「全部按推荐」）：用户自己写的一段 JSON 对象，逐项并进请求体最外层，
// 比如 {"temperature": 0.3}。纯函数，单测 ExtraBodyTests。
// - 只管请求体，不管请求头（头里常有密钥，得另外加密存）。
// - 和程序自己写的字段撞了听用户的：写了思考参数就不发程序的关思考档位，写了 max_tokens 就不发程序的上限；
//   只有 model、messages、stream、system 不让写（Reserved）：写了程序就翻不了，设置页用红字点名。
// - 写错的不存：设置页沿用上一次写对的（Read 说错在第几行第几个字）。JSON 按标准来（不许注释、末尾逗号），以后和 mac 对着读同一段字。
// - 内容明文存在设置里；日志只记有几个字段，不记写了什么。
// ponytail: 只并最外层，不逐层合（写了 thinking 就整个换成用户的）；真有人要改嵌套里的一项再说。
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KittyTools.Core;

public enum ExtraBodyProblemKind
{
    /// <summary>不是 JSON：Line / Column 是第几行第几个字附近。</summary>
    Syntax,

    /// <summary>是 JSON，但不是一个对象（写成了数组、数字、一句话）。</summary>
    NotObject,

    /// <summary>写了程序自己填的字段（Field 是哪一个）。</summary>
    Reserved,

    /// <summary>同一个字段写了两遍（Field 是哪一个）：各家认第一个还是最后一个不一样。</summary>
    Duplicate,

    TooLong,
}

public sealed record ExtraBodyProblem(ExtraBodyProblemKind Kind, int Line = 0, int Column = 0, string Field = "");

public static class ExtraBody
{
    /// <summary>最多多少个字（设置页的输入框、导入的文件都照它）。</summary>
    public const int MaxLength = 4000;

    /// <summary>不让写的：换了就不是翻译了（模型在上面那一格填），或者程序读不了回来的内容（stream）。</summary>
    public static readonly IReadOnlyList<string> Reserved = new[] { "model", "messages", "stream", "system" };

    /// <summary>各家管思考的字段：用户写了任何一个，程序就不发自己的关思考档位（AiEndpoint.Tiers）。</summary>
    private static readonly string[] Thinking =
    {
        "thinking", "reasoning", "reasoning_effort", "enable_thinking", "thinking_budget", "chat_template_kwargs",
    };

    private static readonly string[] OutputLimits = { "max_tokens", "max_completion_tokens" };

    /// <summary>长文按用户写的 max_tokens 切段时最少按这么多算：写得很小时按它切会切成几百段，宁可让卡片标「只翻了前一部分」。</summary>
    public const int MinOutputTokens = 512;

    /// <summary>存进设置的样子：换行统一成 \n（输入框给的是 \r，错误的行号也按它数），只有空白的是 null。</summary>
    public static string? Stored(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.ReplaceLineEndings("\n");

    /// <summary>真要用的（发请求、导出、导入的文件）：写对了、真有字段的那一段；空着、写错、只写了 {} 都是 null。</summary>
    public static string? Cleaned(string? text)
        => Read(text).Fields is { Count: > 0 } ? Stored(text)!.Trim() : null;

    /// <summary>读一段：两个都是 null = 空着；写对了给 Fields，写错了给 Problem。</summary>
    public static (JsonObject? Fields, ExtraBodyProblem? Problem) Read(string? text)
    {
        if (Stored(text) is not { } stored)
        {
            return (null, null);
        }

        if (stored.Length > MaxLength)
        {
            return (null, new ExtraBodyProblem(ExtraBodyProblemKind.TooLong));
        }

        var bytes = Encoding.UTF8.GetBytes(stored);
        var reader = new Utf8JsonReader(bytes);
        var names = new Stack<HashSet<string>>();
        var isObject = false;
        string? reserved = null;
        string? duplicate = null;
        try
        {
            for (var first = true; reader.Read(); first = false)
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        isObject |= first;
                        names.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.EndObject:
                        names.Pop();
                        break;
                    case JsonTokenType.PropertyName:
                        var name = reader.GetString()!;
                        if (!names.Peek().Add(name))
                        {
                            duplicate ??= name;
                        }

                        if (reader.CurrentDepth == 1 && Reserved.Contains(name))
                        {
                            reserved ??= name;
                        }

                        break;
                    case JsonTokenType.String:
                        // 半个代理对（"\ud800"）这一步才抛：不查的话要到发请求时才出错
                        _ = reader.GetString();
                        break;
                }
            }
        }
        catch (JsonException error)
        {
            return (null, Syntax(stored, (int)(error.LineNumber ?? 0), (int)(error.BytePositionInLine ?? 0)));
        }
        catch (InvalidOperationException)
        {
            var before = bytes.AsSpan(0, (int)reader.TokenStartIndex);
            return (null, Syntax(stored, before.Count((byte)'\n'), before.Length - (before.LastIndexOf((byte)'\n') + 1)));
        }

        if (!isObject)
        {
            return (null, new ExtraBodyProblem(ExtraBodyProblemKind.NotObject));
        }

        if (reserved is not null)
        {
            return (null, new ExtraBodyProblem(ExtraBodyProblemKind.Reserved, Field: reserved));
        }

        return duplicate is not null
            ? (null, new ExtraBodyProblem(ExtraBodyProblemKind.Duplicate, Field: duplicate))
            : (JsonNode.Parse(stored) as JsonObject, null);
    }

    /// <summary>第几行、这一行第几个字（都从 1 数；解析器给的是从 0 数的行和 UTF-8 字节）。</summary>
    private static ExtraBodyProblem Syntax(string text, int line, int bytes)
    {
        var lines = text.Split('\n');
        line = Math.Clamp(line, 0, lines.Length - 1);
        var row = Encoding.UTF8.GetBytes(lines[line]);
        var column = Encoding.UTF8.GetString(row, 0, Math.Clamp(bytes, 0, row.Length)).Length + 1;
        return new ExtraBodyProblem(ExtraBodyProblemKind.Syntax, line + 1, column);
    }

    /// <summary>用户自己管思考：程序的关思考档位不发。</summary>
    public static bool OwnsThinking(JsonObject? extra) => extra is not null && Thinking.Any(extra.ContainsKey);

    /// <summary>
    /// 用户自己定输出上限：程序的 max_tokens 不发（OpenAI 的推理模型只认 max_completion_tokens，两个一起带会被拒）。
    /// Anthropic 协议的 max_tokens 必填：只有写了 max_tokens 本身才算。
    /// </summary>
    public static bool OwnsOutputLimit(JsonObject? extra, AiProtocol protocol)
        => extra is not null && (protocol == AiProtocol.Anthropic ? extra.ContainsKey("max_tokens") : OutputLimits.Any(extra.ContainsKey));

    /// <summary>长文按多少 token 切段（TranslateServiceStore.OutputTokens）：用户写了上限就照他的，没写、写的不是正整数就照程序的。</summary>
    public static int? OutputTokens(JsonObject? extra, AiProtocol protocol, int? standard)
    {
        if (!OwnsOutputLimit(extra, protocol))
        {
            return standard;
        }

        foreach (var name in OutputLimits)
        {
            if (extra![name] is JsonValue value && value.TryGetValue<int>(out var tokens) && tokens > 0)
            {
                return Math.Max(tokens, MinOutputTokens);
            }
        }

        return standard;
    }

    /// <summary>并进请求体最外层（同名的换成用户的）。放在关思考档位、max_tokens 都定下来之后。</summary>
    public static void Merge(JsonObject request, JsonObject? extra)
    {
        if (extra is null)
        {
            return;
        }

        foreach (var (name, value) in extra)
        {
            request[name] = value?.DeepClone();
        }
    }
}
