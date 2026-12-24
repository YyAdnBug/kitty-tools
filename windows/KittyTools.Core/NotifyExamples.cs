// 设置 › 通用 › 其他 App 发来的提示 ›「更多例子」里能拷贝的几段（PLAN-v58，照 mac 57896472 ExternalNoticesPage.examples，换成 Windows 的写法）。
// 单测 NotifyLinkTests.SettingsExamplesWork 查每段里的网址都拆得开。为什么写成这样：
// - Claude Code：钩子默认交给 Git Bash 跑，写上 "shell": "powershell" 才一定是 PowerShell。它把一行 JSON 从标准输入送进来，$input 就是那一行；
//   用正则取 message、不用 ConvertFrom-Json：Windows PowerShell 按系统代码页读，路径里有三个字的中文名时（UTF-8 九个字节按 GBK 两两一组）
//   后面的「\\」「"」会被吃掉半个，整段 JSON 就解不开了；message 自己是英文，不受影响。取不到时照样出提示，只是没有那句话。
// - Codex：把一段 JSON 接在 notify 的最后一个参数后面，powershell -Command 会把它也当成命令。结尾的「#」让它变成注释（JSON 里的换行是转义过的，
//   断不开注释）。别换成 cmd /c start：JSON 里有 AI 回的话，引号和 & 会让它变成要跑的命令。
namespace KittyTools.Core;

/// <summary>一段能拷贝的例子：标题、一句说明、代码。</summary>
public sealed record NotifyExample(string Id, string Title, string Note, string Code);

public static class NotifyExamples
{
    /// <summary>scheme：正在跑的这一份的网址方案（Dev 版是 kittytools-dev），拷过去就能用。</summary>
    public static IReadOnlyList<NotifyExample> All(string scheme)
    {
        var notify = scheme + "://" + NotifyLink.Host;
        return new NotifyExample[]
        {
            new("powershell", "PowerShell", T("在 PowerShell 窗口或 .ps1 脚本里跑这一行"),
                $"Start-Process \"{notify}?title=Build%20done&body=12%20s&level=success&sound=1\""),
            new("cmd", T("命令提示符"), T("在命令提示符里跑这一行；写进 .bat、.cmd 文件时，每个 % 要写成 %%"),
                $"start \"\" \"{notify}?title=Build%20done&body=12%20s&level=success&sound=1\""),
            new("claude", "Claude Code", T("并进 %USERPROFILE%\\.claude\\settings.json：等你确认时带上它说的话，每一轮跑完再发一条"),
                $$"""
                {
                  "hooks": {
                    "Notification": [{ "hooks": [{ "type": "command", "shell": "powershell",
                      "command": "if (\"$input\" -match '\"message\": *\"([^\"]+)') { $m = [uri]::EscapeDataString($matches[1]) }; Start-Process \"{{notify}}?title=Claude%20Code&body=$m&level=warning&sound=1\"" }] }],
                    "Stop": [{ "hooks": [{ "type": "command", "shell": "powershell",
                      "command": "Start-Process '{{notify}}?title=Claude%20Code&body=Done&level=success'" }] }]
                  }
                }
                """),
            new("codex", "Codex", T("加在 %USERPROFILE%\\.codex\\config.toml 的最前面：每一轮跑完发一条"),
                $"notify = [\"powershell\", \"-NoProfile\", \"-Command\", \"Start-Process '{notify}?title=Codex&body=Turn%20done&level=success' #\"]"),
            new("url", T("别的程序"), T("在「打开网址」这类动作里填这个网址；第一次发来时会问一次"),
                $"{notify}?title=Hello&body=From%20Another%20App"),
        };
    }
}
