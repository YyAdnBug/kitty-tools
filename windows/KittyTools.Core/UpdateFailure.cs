// 自动更新失败时怎么说（PLAN-v26 G3，同 mac 0.10.1 92a057af）：只有网络问题给「重试」；磁盘满单独说；没权限、别的原因直接给「到发布页下载」
// 和原因（重试也还是一样失败）。按异常的类型名和 HResult 分，纯函数。检查更新没成的原因（CheckReason）也在这里：关于页和提示写同一句。
namespace KittyTools.Core;

public static class UpdateFailure
{
    public enum Kind
    {
        Network,
        DiskFull,
        Permission,
        Other,
    }

    /// <summary>ERROR_DISK_FULL、ERROR_HANDLE_DISK_FULL（IOException 的 HResult）。</summary>
    private static readonly int[] DiskFull = { unchecked((int)0x80070070), unchecked((int)0x80070027) };

    /// <summary>
    /// 一个异常归哪一类（mac failureKind 顺着错误链找）：外面包着几层的，哪一层是磁盘满都算，其次哪一层是网络的都算
    /// （TLS 没握成：外层 HttpRequestException、里层 AuthenticationException），都不是看最里面那层。
    /// </summary>
    public static Kind Classify(Exception exception)
    {
        var kinds = new List<Kind>();
        for (var layer = exception; layer is not null; layer = layer.InnerException)
        {
            kinds.Add(Classify(layer.GetType().Name, layer.HResult));
        }

        return kinds.Contains(Kind.DiskFull) ? Kind.DiskFull : kinds.Contains(Kind.Network) ? Kind.Network : kinds[^1];
    }

    /// <param name="type">异常的类型名（GetType().Name）；里头套着的先过上面那个。</param>
    public static Kind Classify(string type, int hresult)
    {
        if (DiskFull.Contains(hresult))
        {
            return Kind.DiskFull;
        }

        return type switch
        {
            "HttpRequestException" or "SocketException" or "TimeoutException" or "TaskCanceledException" or "HttpIOException" => Kind.Network,
            "UnauthorizedAccessException" => Kind.Permission,
            _ when hresult == unchecked((int)0x80070005) => Kind.Permission,
            _ => Kind.Other,
        };
    }

    /// <summary>提示的标题和说明（跟界面语言）。</summary>
    public static (string Title, string Detail) Message(Kind kind) => kind switch
    {
        Kind.Network => (T("更新没下载完"), T("网络断了或者太慢，旧版本还能正常用；点「重试」再下一次")),
        Kind.DiskFull => (T("磁盘空间不够，没能更新"), T("腾出一些空间再更新；旧版本还能正常用")),
        Kind.Permission => (T("没有权限替换程序文件"), T("自动更新改不了安装目录里的文件，到发布页下载新版本装上")),
        _ => (T("更新失败"), T("旧版本还能正常用；可以到发布页下载新版本装上")),
    };

    /// <summary>关于页「有新版本」下面写的那一句（mac failure.message）：页上的按钮是「更新并重新打开」，没有「重试」。</summary>
    public static string Line(Kind kind) => kind switch
    {
        Kind.Network => T("更新没下载完：网络断了或者太慢"),
        Kind.DiskFull => T("磁盘空间不够：腾出一些空间后再点「更新并重新打开」"),
        Kind.Permission => Message(kind).Detail,
        _ => T("更新失败"),
    };

    /// <summary>检查更新没成的原因（mac 的 error.localizedDescription 和 apiFailure；异常原话只有英文，这里按种类各写一句）。</summary>
    public static string CheckReason(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: { } status } => UpdateManifest.IsRateLimited((int)status)
            ? T(UpdateManifest.RateLimitedText)
            : T("GitHub 返回 {0}", (int)status),
        OperationCanceledException or TimeoutException => T("连接超时"),
        System.Text.Json.JsonException or InvalidOperationException => T("发布列表读不出来"),
        _ => T("网络不通或 GitHub 暂时打不开"),
    };
}
