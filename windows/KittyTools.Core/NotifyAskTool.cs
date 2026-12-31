// 命令行小工具 kitty-ask.exe 的纯逻辑（PLAN-v67，mac KittyToolsAsk/main.swift）：参数怎么拆、Claude Code 的钩子怎么读、终端里先答了没有。
// 配单测 NotifyAskTests。连管道、读标准输入、退出码在 KittyTools.Ask/Program.cs。
using System.Text;
using System.Text.Json;

namespace KittyTools.Core;

/// <summary>要问的那一句，和每个按钮的编号（留在小工具里，App 只回第几个）。</summary>
public sealed record AskRequest(NotifyAsk Ask, IReadOnlyList<string> Ids);

public static class NotifyAskTool
{
    public const string Usage =
        "usage: kitty-ask ask --title TEXT [--body TEXT|-] --button ID=TEXT [--button ID=TEXT ...] [--timeout SECONDS]\n" +
        "       kitty-ask hook < the JSON Claude Code gives a PermissionRequest hook";

    /// <summary>
    /// 拆参数（不含程序名）。readBody：--body - 时从标准输入读最多这么多字节。返回要问的，或者哪里不对（英文，给写脚本的人看）。
    /// </summary>
    public static (AskRequest? Request, string? Problem) Parse(IReadOnlyList<string> args, Func<int, byte[]> readBody)
    {
        if (args.Count == 0 || args[0] != "ask")
        {
            return (null, "the commands are ask and hook");
        }

        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        var ids = new List<string>();
        var buttons = new List<string>();
        for (var index = 1; index < args.Count; index += 2)
        {
            var name = args[index];
            if (name is not ("--title" or "--body" or "--button" or "--timeout"))
            {
                return (null, "unknown argument " + name);
            }

            if (index + 1 >= args.Count)
            {
                return (null, name + " needs a value");
            }

            var value = args[index + 1];
            if (name == "--button")
            {
                var cut = value.IndexOf('=');
                if (cut < 0)
                {
                    return (null, "--button is ID=TEXT");
                }

                var id = value[..cut];
                if (id.Length is 0 or > 32 || !id.All(letter => letter is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_'))
                {
                    return (null, "a button's ID is 1 to 32 of a-z 0-9 - _");
                }

                if (ids.Contains(id))
                {
                    return (null, "two buttons have the same ID");
                }

                ids.Add(id);
                buttons.Add(value[(cut + 1)..]);
            }
            else if (!given.TryAdd(name, value))
            {
                return (null, name + " is given twice");
            }
        }

        if (!given.TryGetValue("--title", out var title))
        {
            return (null, "--title is missing");
        }

        var timeout = NotifyAsk.DefaultTimeout;
        if (given.TryGetValue("--timeout", out var seconds) &&
            !int.TryParse(seconds, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out timeout))
        {
            return (null, "--timeout is not a number");
        }

        var body = given.GetValueOrDefault("--body");
        if (body == "-")
        {
            // 从标准输入读：不出现在进程列表里。多读一个字节：放不下的整条不收，不悄悄丢掉后半截——中间垫满换行时，剩下的开头去掉结尾的
            // 换行以后看着是完整的一条
            var data = readBody(NotifyAsk.MaxMessage + 1);
            if (data.Length > NotifyAsk.MaxMessage)
            {
                return (null, $"--body is longer than {NotifyAsk.BodyLimit}");
            }

            if (Decode(data) is not { } text)
            {
                return (null, "--body is not UTF-8");
            }

            body = text;
        }

        var ask = new NotifyAsk(title, body is null ? null : Tidy(body), buttons, timeout);
        return ask.Problem is { } problem ? (null, problem) : (new AskRequest(ask, ids), null);
    }

    /// <summary>
    /// 结尾的换行（$(…)、管道带来的）、Windows 的换行、tab：样子不变，先收拾掉；别的看不见的字符整条不收（NotifyAsk.Problem）。空的是 null。
    /// </summary>
    public static string? Tidy(string text)
    {
        var tidy = text.Replace("\r\n", "\n").Replace('\t', ' ').Trim('\n', '\r');
        return tidy.Length == 0 ? null : tidy;
    }

    /// <summary>UTF-8（PowerShell 5.1 的管道会在前面塞一个 BOM，去掉）；不是的 null。</summary>
    public static string? Decode(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith("\uFEFF"u8))
        {
            data = data[3..];
        }

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(data);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>钩子读出来的：要问的那一句、那条命令、会话记录在哪。</summary>
    public sealed record HookRequest(NotifyAsk Ask, string Command, string? TranscriptPath);

    /// <summary>
    /// Claude Code 从标准输入给的（PermissionRequest 钩子）。只认「要跑一条命令」：改文件、别的工具在卡片上写不全要做什么，照旧在终端里问。
    /// Windows 上命令走 Bash（Git Bash）或 PowerShell 两种工具，都认。不是、没有命令、写不下的都是 null = 不出声，照旧在终端里问。
    /// </summary>
    public static HookRequest? Hook(ReadOnlyMemory<byte> json, bool english)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Text(root, "hook_event_name") != "PermissionRequest" || Text(root, "tool_name") is not ("Bash" or "PowerShell") ||
                !root.TryGetProperty("tool_input", out var tool) || tool.ValueKind != JsonValueKind.Object || Text(tool, "command") is not { } command)
            {
                return null;
            }

            var title = "Claude Code";
            if (Text(root, "cwd") is { Length: > 0 } folder && folder.TrimEnd('\\', '/').Split('\\', '/')[^1] is { Length: > 0 } last)
            {
                title += " · " + last;
            }

            // 这一次不进沙盒跑：比平时多得多的权力，标题里要写出来
            if (tool.TryGetProperty("dangerouslyDisableSandbox", out var open) && open.ValueKind == JsonValueKind.True)
            {
                title += english ? " (no sandbox)" : "（不进沙盒）";
            }

            var ask = new NotifyAsk(title, Tidy(command), english ? ["Allow", "Deny"] : ["允许", "拒绝"], 300);
            // 没有命令的卡片点下去就是瞎批
            return ask.Body is null || ask.Problem is not null ? null : new HookRequest(ask, command, Text(root, "transcript_path"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static readonly IReadOnlyList<string> HookIds = new[] { "allow", "deny" };

    /// <summary>点了以后按它的格式回的那一段。</summary>
    public static string HookReply(int index)
        => $"{{\"hookSpecificOutput\":{{\"hookEventName\":\"PermissionRequest\",\"decision\":{{\"behavior\":\"{HookIds[index]}\"}}}}}}";

    /// <summary>
    /// 在终端里先答了没有：会话记录里新添的整行（added 只到最后一个换行）有没有这条命令的 call-started。终端里的选单和岛上的卡片是同时出来的，
    /// 在那边点「是」Claude Code 不会结束钩子的进程，只在会话记录里立刻添一行。
    /// ponytail: 认不出（换了格式、子代理的命令没有这一行）时卡片挂到你关掉或者到点；那时改成按 tool_use_id 找它的结果
    /// </summary>
    public static bool IsAnswered(ReadOnlySpan<byte> added, string command)
    {
        foreach (var range in added.Split((byte)'\n'))
        {
            var line = added[range];
            if (line.IndexOf("call-started"u8) < 0)
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(line.ToArray());
                var root = document.RootElement;
                if (Text(root, "type") == "call-started" && root.TryGetProperty("input", out var input) && input.ValueKind == JsonValueKind.Object &&
                    Text(input, "command") == command)
                {
                    return true;
                }
            }
            catch (JsonException)
            {
                // 坏的一行，下一行
            }
        }

        return false;
    }

    /// <summary>App 界面用的是不是英文（settings.json 里的 InterfaceLanguage；没单独选过的跟系统）：钩子问的那句跟着它。</summary>
    public static bool IsEnglish(ReadOnlyMemory<byte> settings, bool systemIsEnglish)
    {
        try
        {
            using var document = JsonDocument.Parse(settings);
            return Text(document.RootElement, "InterfaceLanguage") switch
            {
                "en" => true,
                "zh-Hans" => false,
                _ => systemIsEnglish,
            };
        }
        catch (JsonException)
        {
            return systemIsEnglish;
        }
    }

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
