// 翻译的错误和网络请求：JSON POST、SSE 流式读取、面向用户的中文错误信息。
// 红线：错误信息和日志里不出现请求 URL、请求头和密钥。
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KittyTools.Core;

namespace KittyTools;

internal enum TranslateErrorKind
{
    /// <summary>缺密钥、密钥不对、地址或模型没填 / 不存在：重试没用，要去改设置。</summary>
    Config,
    /// <summary>连不上、超时、断网。</summary>
    Network,
    /// <summary>服务端出错、太频繁、额度用完、空结果、截断、中断。</summary>
    Service,
    /// <summary>词典里没有这个词：不算出错（卡片上一行灰字、没有「重试」，PLAN-v70 R427）。</summary>
    NotFound,
}

internal sealed class TranslateError : Exception
{
    public TranslateError(string message, TranslateErrorKind kind = TranslateErrorKind.Service, int? status = null, string? serverMessage = null)
        : base(message)
    {
        Kind = kind;
        Status = status;
        ServerMessage = serverMessage;
    }

    /// <summary>下面几个全 App 一份的（按引用认）：存中文原文，Message 取的时候才翻（静态字段可能在定语言之前就建了，PLAN-v37 §3）。</summary>
    private TranslateError(string chinese, TranslateErrorKind kind, bool shared)
        : base(chinese)
    {
        Kind = kind;
        _chinese = shared ? chinese : null;
    }

    private readonly string? _chinese;

    public override string Message => _chinese is { } chinese ? T(chinese) : base.Message;

    public TranslateErrorKind Kind { get; }

    public int? Status { get; }

    /// <summary>
    /// 服务端说明的原文（不截断、不带我们的前缀）：大模型请求看它决定要不要换一种参数重发（Core AiEndpoint.Retry，PLAN-v41 R213）。
    /// 只用来判断，不进日志、不显示。
    /// </summary>
    public string? ServerMessage { get; }

    public static TranslateError Config(string message) => new(message, TranslateErrorKind.Config);

    public static readonly TranslateError EmptyResult =
        new("服务没有返回译文（输出额度可能被思考过程占满，可换非推理模型）", TranslateErrorKind.Service, shared: true);

    /// <summary>流正常结束但服务说输出到上限了：半截照常显示，但不算完成。</summary>
    public static readonly TranslateError Truncated =
        new("只翻了前一部分：超出这个服务单次输出上限", TranslateErrorKind.Service, shared: true);

    /// <summary>服务中途停下了（内容审核拦下、推理出错），已经出来一截：半截照常显示，同样不算完成（PLAN-v70 R427）。</summary>
    public static readonly TranslateError Stopped =
        new("服务中途停下了，后面的没出来（内容审核或服务出错）", TranslateErrorKind.Service, shared: true);

    /// <summary>服务中途停下、一个字都没给。</summary>
    public static readonly TranslateError Refused =
        new("服务没有给译文（内容审核或服务出错）", TranslateErrorKind.Service, shared: true);

    /// <summary>没翻完、半截照常显示的两种（卡片 Truncated，说明写 Message）。</summary>
    public bool KeepsHalf => this == Truncated || this == Stopped;

    public static readonly TranslateError Interrupted =
        new("已中断，点重试重新翻译", TranslateErrorKind.Service, shared: true);

    /// <summary>这台电脑断网了（不是哪一家连不上）：换一家也没用，错误卡不给「换一个免费服务」（PLAN-v29 T4，mac TranslateError.offline）。</summary>
    public static readonly TranslateError Offline = new("网络不可用", TranslateErrorKind.Network, shared: true);
}

internal static class TranslateHttp
{
    private static readonly HttpClient Shared = CreateClient(TimeSpan.FromSeconds(30));
    private static readonly HttpClient Local = CreateClient(TimeSpan.FromSeconds(180));

    private static HttpClient CreateClient(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(
            "KittyTools",
            typeof(TranslateHttp).Assembly.GetName().Version?.ToString(3) ?? "0"));
        return client;
    }

    private static HttpClient ClientFor(Uri url) => AiEndpoint.IsLocalNetwork(url) ? Local : Shared;

    public static async Task<JsonDocument> SendAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        JsonNode body,
        CancellationToken cancellationToken)
    {
        using var request = Build(url, headers, body);
        try
        {
            using var response = await ClientFor(url).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(text);
            }
            catch (JsonException)
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw Describe(response.StatusCode, null);
                }

                throw new TranslateError(T("服务返回的不是 JSON"), TranslateErrorKind.Service, (int)response.StatusCode);
            }

            var serverMessage = AiReply.Message(document.RootElement, failed: !response.IsSuccessStatusCode);
            if (!response.IsSuccessStatusCode || serverMessage is not null)
            {
                using (document)
                {
                    throw Describe(response.StatusCode, serverMessage);
                }
            }

            return document;
        }
        catch (TranslateError)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TranslateError(T("请求超时，请检查网络或服务地址"), TranslateErrorKind.Network);
        }
        catch (HttpRequestException ex)
        {
            throw NetworkError(ex);
        }
    }

    /// <summary>
    /// 传统接口用：表单 POST（百度 / 有道的 x-www-form-urlencoded）。
    /// </summary>
    public static async Task<JsonDocument> SendFormAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        IEnumerable<(string Name, string Value)> fields,
        CancellationToken cancellationToken)
        => await SendRawAsync(
            url,
            headers,
            TranslateSigning.Form(fields),
            "application/x-www-form-urlencoded",
            cancellationToken);

    /// <summary>按原始字节发（签名要签确切的 body：火山引擎 / 腾讯云）；状态码不对、不是 JSON 的照别的请求一样报。</summary>
    public static async Task<JsonDocument> SendRawAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        byte[] body,
        string contentType,
        CancellationToken cancellationToken)
    {
        var (status, document) = await PostRawAsync(url, headers, body, contentType, cancellationToken);
        Checked(status, document);
        return document!;
    }

    /// <summary>PostRawAsync 拿回来的过一遍：状态码不对、不是 JSON 的照别的请求一样报。</summary>
    public static JsonElement Checked(int status, JsonDocument? document)
    {
        if (status is < 200 or >= 300)
        {
            throw Describe((HttpStatusCode)status, document is null ? null : AiReply.Message(document.RootElement, failed: true));
        }

        return document?.RootElement ?? throw new TranslateError(T("服务返回的不是 JSON"), TranslateErrorKind.Service, status);
    }

    /// <summary>
    /// 按原始字节发，状态码和正文原样交回来（不是 JSON 的给 null）：阿里云、火山的错误不在 error 字段里，4xx 也要读出 Code 才知道是
    /// 密钥错了还是限流（PLAN-v49 T1，PLAN-v70 R427）。超时、断网照别的请求一样报。
    /// </summary>
    public static async Task<(int Status, JsonDocument? Body)> PostRawAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        byte[] body,
        string contentType,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new ByteArrayContent(body),
        };
        // Content-Type 只写这一次、和签进去的一字不差：签名的几家（火山、腾讯、阿里云）头里也带着它，再加一遍发出去就是
        // 「a, a」两份，和签的对不上
        request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        foreach (var (name, value) in headers)
        {
            if (!name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) &&
                !request.Headers.TryAddWithoutValidation(name, value))
            {
                request.Content.Headers.TryAddWithoutValidation(name, value);
            }
        }

        try
        {
            using var response = await ClientFor(url).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            JsonDocument? document;
            try
            {
                document = JsonDocument.Parse(text);
            }
            catch (JsonException)
            {
                document = null;
            }

            return ((int)response.StatusCode, document);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TranslateError(T("请求超时，请检查网络或服务地址"), TranslateErrorKind.Network);
        }
        catch (HttpRequestException ex)
        {
            throw NetworkError(ex);
        }
    }

    /// <summary>GET，返回原文（设置里取大模型的模型列表用）；状态码不对、超时、断网照别的请求一样报。</summary>
    public static async Task<string> GetTextAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        try
        {
            using var response = await ClientFor(url).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw Describe(response.StatusCode, ErrorMessage(text));
            }

            return text;
        }
        catch (TranslateError)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TranslateError(T("请求超时，请检查网络或服务地址"), TranslateErrorKind.Network);
        }
        catch (HttpRequestException ex)
        {
            throw NetworkError(ex);
        }
    }

    /// <summary>
    /// SSE：逐行给出 data: 之后的内容（遇到 [DONE] 结束）。一行 data: 都没有的，看回来的是什么（AiReply.Whole，PLAN-v70 R427）：错误照它说的报，
    /// 整份 JSON 当一段给，网页说地址不对。
    /// </summary>
    /// <param name="patient">用户自己开了思考：有的服务想的时候一个字都不发，平常的 30 秒不够，按 180 秒等。</param>
    public static async IAsyncEnumerable<string> StreamAsync(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        JsonNode body,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken,
        bool patient = false)
    {
        using var request = Build(url, headers, body);
        var client = patient ? Local : ClientFor(url);
        HttpResponseMessage? response = null;
        Stream? stream = null;
        StreamReader? reader = null;
        try
        {
            try
            {
                response = await client.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TranslateError(T("请求超时，请检查网络或服务地址"), TranslateErrorKind.Network);
            }
            catch (HttpRequestException ex)
            {
                throw NetworkError(ex);
            }

            stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            reader = new StreamReader(stream, Encoding.UTF8);
            // HttpClient.Timeout 只管到响应头（ResponseHeadersRead 之后就不管了）：服务卡住不发数据时
            // 卡片会永远停在「生成中」。每次读行都套一个空闲超时，本机 / 局域网 180 s，其余 30 s（PLAN §7.2）。
            var idleTimeout = ReferenceEquals(client, Local)
                ? TimeSpan.FromSeconds(180)
                : TimeSpan.FromSeconds(30);
            var succeeded = response.IsSuccessStatusCode;
            // 还没见过 data: 时攒着的别的行（状态码不对时整个错误说明都在这里），最多 MaxWhole 个字
            var other = new StringBuilder();
            var isStream = false;
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            while (true)
            {
                string? line;
                try
                {
                    idle.CancelAfter(idleTimeout);
                    line = await reader.ReadLineAsync(idle.Token);
                    idle.CancelAfter(Timeout.InfiniteTimeSpan);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TranslateError(T("服务太久没有返回内容，请检查网络后再试"), TranslateErrorKind.Network);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (IOException)
                {
                    throw new TranslateError(T("连接中断了，请重试"), TranslateErrorKind.Network);
                }

                if (line is null)
                {
                    break;
                }

                if (!succeeded || !Sse.TryPayload(line, out var payload))
                {
                    if (!isStream && other.Length < MaxWhole)
                    {
                        other.Append(line).Append('\n');
                    }
                    else if (!succeeded)
                    {
                        break;
                    }

                    continue;
                }

                isStream = true;
                if (payload.Length == 0)
                {
                    continue;
                }

                if (Sse.IsDone(payload))
                {
                    yield break;
                }

                yield return payload;
            }

            if (!succeeded)
            {
                throw Describe(response.StatusCode, ErrorMessage(other.ToString()));
            }

            if (!isStream)
            {
                var whole = AiReply.Whole(other.ToString());
                if (whole.IsWebPage)
                {
                    throw TranslateError.Config(T("这个地址回的是网页，不是翻译结果：检查服务地址"));
                }

                if (whole.Error is { } said)
                {
                    throw new TranslateError(said, serverMessage: said);
                }

                if (whole.Payload is { } single)
                {
                    yield return single;
                }
            }
        }
        finally
        {
            reader?.Dispose();
            stream?.Dispose();
            response?.Dispose();
        }
    }

    /// <summary>把一档「关思考」参数并进请求体（键都是简单的字符串 / 布尔 / 嵌套字典）。</summary>
    public static void Apply(JsonNode body, IReadOnlyDictionary<string, object?> extra)
    {
        foreach (var (key, value) in extra)
        {
            body[key] = ToNode(value);
        }
    }

    public static Dictionary<string, string> OpenCodeHeaders(Uri url)
    {
        if (!AiEndpoint.IsOpenCode(url))
        {
            return new Dictionary<string, string>();
        }

        return new Dictionary<string, string>
        {
            ["x-opencode-session"] = OpenCodeSession,
            ["User-Agent"] = $"KittyTools/{typeof(TranslateHttp).Assembly.GetName().Version?.ToString(3) ?? "0"}",
        };
    }

    /// <summary>不是流的回应最多看这么多字。</summary>
    private const int MaxWhole = 1 << 20;

    /// <summary>状态码不对时正文里的错误说明；不是 JSON 的只按状态码说（null）。</summary>
    private static string? ErrorMessage(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return AiReply.Message(document.RootElement, failed: true);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly string OpenCodeSession = Guid.NewGuid().ToString();

    private static HttpRequestMessage Build(
        Uri url,
        IReadOnlyDictionary<string, string> headers,
        JsonNode body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        foreach (var (name, value) in OpenCodeHeaders(url))
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }

    private static TranslateError Describe(HttpStatusCode status, string? serverMessage)
    {
        var code = (int)status;
        var kind = code is 401 or 403 or 404 ? TranslateErrorKind.Config : TranslateErrorKind.Service;
        var text = code switch
        {
            401 or 403 => T("密钥无效或没有权限"),
            404 => T("服务地址或模型不存在"),
            429 => T("请求太频繁或额度已用完"),
            456 => T("额度已用完"), // DeepL
            >= 500 => T("服务暂时不可用（{0}）", code),
            _ => T("请求失败（{0}）", code),
        };
        if (!string.IsNullOrWhiteSpace(serverMessage))
        {
            var clipped = serverMessage.Length > 160 ? serverMessage[..160] : serverMessage;
            text = $"{text}：{clipped}";
        }

        return new TranslateError(text, kind, code, serverMessage);
    }

    private static TranslateError NetworkError(HttpRequestException ex)
    {
        // 这台没有能用的网卡：断网时多半报的是 DNS 失败，和「那一家连不上」分不开，另外看一眼（PLAN-v29 T4）。
        if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
        {
            return TranslateError.Offline;
        }

        if (ex.InnerException is SocketException socket)
        {
            return socket.SocketErrorCode switch
            {
                SocketError.HostNotFound or SocketError.NoData => new TranslateError(T("连不上服务地址"), TranslateErrorKind.Network),
                SocketError.ConnectionRefused => new TranslateError(T("服务没有在监听（连接被拒绝）"), TranslateErrorKind.Network),
                SocketError.NetworkUnreachable or SocketError.HostUnreachable => TranslateError.Offline,
                _ => new TranslateError(T("网络错误，请检查连接"), TranslateErrorKind.Network),
            };
        }

        // 证书过期、不受信任、主机名对不上，和握手谈不拢都是它（mac HTTP.userFacing 同一句）；握手中途被掐断的里层是 IOException，
        // 不是证书的事，走最后那句。系统给的文字可能带主机名，不显示。
        return ex.InnerException is AuthenticationException
            ? new TranslateError(T("HTTPS 连接失败（证书问题）"), TranslateErrorKind.Network)
            : new TranslateError(T("网络错误，请检查连接"), TranslateErrorKind.Network);
    }

    private static JsonNode? ToNode(object? value) => value switch
    {
        null => null,
        JsonNode node => node,
        string text => JsonValue.Create(text),
        bool flag => JsonValue.Create(flag),
        int number => JsonValue.Create(number),
        long number => JsonValue.Create(number),
        double number => JsonValue.Create(number),
        IReadOnlyDictionary<string, object?> map => MapToNode(map),
        _ => JsonValue.Create(value.ToString()),
    };

    private static JsonObject MapToNode(IReadOnlyDictionary<string, object?> map)
    {
        var node = new JsonObject();
        foreach (var (key, value) in map)
        {
            node[key] = ToNode(value);
        }

        return node;
    }
}
