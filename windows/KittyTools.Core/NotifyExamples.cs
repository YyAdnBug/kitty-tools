// 设置 › 通用 › 其他 App 发来的提示 ›「更多例子」里能拷贝的几段（PLAN-v58，照 mac 57896472 ExternalNoticesPage.examples，换成 Windows 的写法）。
// 单测 NotifyLinkTests.SettingsExamplesWork 查每段里的网址都拆得开。为什么写成这样：
// - Claude Code：钩子默认交给 Git Bash 跑，写上 "shell": "powershell" 才一定是 PowerShell。它把一行 JSON 从标准输入送进来，$input 就是那一行；
//   用正则取 message、不用 ConvertFrom-Json：Windows PowerShell 按系统代码页读，路径里有三个字的中文名时（UTF-8 九个字节按 GBK 两两一组）
//   后面的「\\」「"」会被吃掉半个，整段 JSON 就解不开了；message 自己是英文，不受影响。取不到时照样出提示，只是没有那句话。
// - Codex：把一段 JSON 接在 notify 的最后一个参数后面，powershell -Command 会把它也当成命令。结尾的「#」让它变成注释（JSON 里的换行是转义过的，
//   断不开注释）。别换成 cmd /c start：JSON 里有 AI 回的话，引号和 & 会让它变成要跑的命令。
// - 在岛上批准 Claude Code 的命令（PLAN-v67）：小工具要从标准输入读原样的 JSON，这一条得用 Git Bash 跑——PowerShell 会自己把标准输入读掉、
//   按系统代码页拆，中文的命令到岛上就成了乱码。没装 Git Bash 时钩子跑不起来，照旧在终端里问。
namespace KittyTools.Core;

/// <summary>一段能拷贝的例子：标题、一句说明、代码。</summary>
public sealed record NotifyExample(string Id, string Title, string Note, string Code);

public static class NotifyExamples
{
    /// <summary>
    /// scheme：正在跑的这一份的网址方案（Dev 版是 kittytools-dev）；tool：命令行小工具在哪（不给 = 正在跑的这一份旁边那个 kitty-ask.exe）。
    /// 拷过去就能用。
    /// </summary>
    public static IReadOnlyList<NotifyExample> All(string scheme, string? tool = null)
    {
        tool ??= Path.Combine(AppContext.BaseDirectory, NotifyAsk.ToolName);
        var notify = scheme + "://" + NotifyLink.Host;
        var activity = scheme + "://" + NotifyActivity.Host;
        return new NotifyExample[]
        {
            new("powershell", "PowerShell", T("在 PowerShell 窗口或 .ps1 脚本里跑这一行"),
                $"Start-Process \"{notify}?title=Build%20done&body=12%20s&level=success&sound=1\""),
            new("cmd", T("命令提示符"), T("在命令提示符里跑这一行；写进 .bat、.cmd 文件时，每个 % 要写成 %%"),
                $"start \"\" \"{notify}?title=Build%20done&body=12%20s&level=success&sound=1\""),
            new("activity", T("带进度的任务"),
                T("挂在刘海两边，要先添加「刘海岛」插件。同一个 id 再发就是更新；progress 写 0–1，不写只显示进行中；state 写 done、failed 换成一条提示，写 end 直接收掉"),
                $$"""
                $id = "backup-$PID"
                foreach ($i in 1..4) {
                  Start-Process "{{activity}}?id=$id&title=Backup&body=$i%20/%204&progress=$($i / 5)"
                  Start-Sleep 2
                }
                Start-Process "{{activity}}?id=$id&title=Backup&state=done"
                """),
            new("ask", T("等你点一下"),
                T("脚本停在这里，等你在岛上点了再往下走；编号由你起，没点、关掉、到点都是空的。第一次会单独问你一次；开着全屏程序、锁着屏幕时不弹"),
                $$"""
                $choice = & "{{tool}}" ask --title "Push to main?" --body "git push origin main" `
                  --button allow=Allow --button deny=Deny --timeout 60
                if ($choice -eq "allow") { git push origin main }
                """),
            new("claude-ask", T("在岛上批准 Claude Code 的命令"),
                T("并进 %USERPROFILE%\\.claude\\settings.json：它要跑命令时，岛上把整条命令写出来，点「允许」才跑。终端里照样能选，在那边选了卡片自己收；没点、关掉、命令超过 300 个字或 6 行时只在终端里问"),
                $$"""
                {
                  "hooks": {
                    "PermissionRequest": [{ "matcher": "Bash|PowerShell", "hooks": [{ "type": "command", "shell": "bash",
                      "command": "\"{{tool.Replace('\\', '/')}}\" hook" }] }]
                  }
                }
                """),
            new("claude", T("Claude Code 的提醒"), T("并进 %USERPROFILE%\\.claude\\settings.json：等你确认时带上它说的话，每一轮跑完再发一条"),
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
