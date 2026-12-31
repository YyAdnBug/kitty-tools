// 别的程序带按钮问你一句（PLAN-v67，mac issue #113）：什么收、什么整条不收，编出去、拆回来；小工具的参数和 Claude Code 的钩子。
// 期望值照 mac AskWireTests、AskToolTests（真的起小工具、连管道的不在这里，HANDTEST 4634 起）。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class NotifyAskTests
{
    private static NotifyAsk Ask(string title = "运行这条命令吗？", string? body = null, string[]? buttons = null, int timeout = 60)
        => new(title, body, buttons ?? new[] { "允许一次", "拒绝" }, timeout);

    private static string Long(int count) => string.Concat(Enumerable.Repeat("字", count));

    [TestMethod]
    public void AcceptsOrdinaryAsks()
    {
        Assert.IsNull(Ask().Problem);
        Assert.IsNull(Ask(body: "git push origin main\n目录 ~/work/site").Problem);
        Assert.IsNull(Ask(buttons: new[] { "OK" }, timeout: 5).Problem);
        Assert.IsNull(Ask(buttons: new[] { "允许一次", "这次会话都允许", "拒绝" }, timeout: 600).Problem);
        // emoji：连接符、变体选择符、肤色、旗子；带声调的字母、泰文、阿拉伯文
        Assert.IsNull(Ask("部署 👨\u200D👩\u200D👧 ❤\uFE0F\u200D🔥 👍🏽 🇨🇳 1\uFE0F\u20E3").Problem);
        Assert.IsNull(Ask("Cafe\u0301 ก็ مرحبا").Problem);
    }

    /// <summary>超了就整条不收：刚好到上限的收。</summary>
    [TestMethod]
    public void Limits()
    {
        Assert.IsNull(Ask(Long(80)).Problem);
        Assert.IsNotNull(Ask(Long(81)).Problem);
        Assert.IsNull(Ask(body: Long(300)).Problem);
        Assert.IsNotNull(Ask(body: Long(301)).Problem);
        Assert.IsNull(Ask(body: "1\n2\n3\n4\n5\n6").Problem);
        Assert.IsNotNull(Ask(body: "1\n2\n3\n4\n5\n6\n7").Problem);
        Assert.IsNotNull(Ask(body: "1\n\n\n\n\n\n2").Problem, "空行也算行");
        Assert.IsNull(Ask(buttons: new[] { Long(12) }).Problem);
        Assert.IsNotNull(Ask(buttons: new[] { Long(13) }).Problem);
        Assert.IsNotNull(Ask(buttons: Array.Empty<string>()).Problem);
        Assert.IsNotNull(Ask(buttons: new[] { "1", "2", "3", "4" }).Problem);
        Assert.IsNotNull(Ask(buttons: new[] { "允许", "允许" }).Problem);
        Assert.IsNotNull(Ask(buttons: new[] { "允许", " " }).Problem);
        Assert.IsNotNull(Ask(" ").Problem);
        Assert.IsNotNull(Ask(string.Empty).Problem);
        Assert.IsNotNull(Ask(timeout: 4).Problem);
        Assert.IsNotNull(Ask(timeout: 601).Problem);
    }

    /// <summary>看不见的、会骗人的字符：标题、说明、按钮里有一个就整条不收。</summary>
    [TestMethod]
    [DataRow("\0")]
    [DataRow("\u001B")]
    [DataRow("\u007F")]
    [DataRow("\u0085")]
    [DataRow("\t")]
    [DataRow("\r")]
    [DataRow("\r\n")]
    [DataRow("\u2028")]
    [DataRow("\u2029")]
    [DataRow("\u202E")]
    [DataRow("\u2066")]
    [DataRow("\u200B")]
    [DataRow("\u200C")]
    [DataRow("\u200E")]
    [DataRow("\u2060")]
    [DataRow("\uFEFF")]
    [DataRow("\u00AD")]
    [DataRow("\u3164")]
    [DataRow("\u115F")]
    [DataRow("\U000E0041")]
    [DataRow("\uFE0F")]
    [DataRow("\u200D")]
    [DataRow("a\u0301\u0301\u0301\u0301\u0301")]
    public void RejectsInvisible(string bad)
    {
        Assert.IsNotNull(Ask("rm" + bad + " x").Problem);
        Assert.IsNotNull(Ask(body: "rm" + bad + " x").Problem);
        Assert.IsNotNull(Ask(buttons: new[] { "允" + bad + "许", "拒绝" }).Problem);
    }

    [TestMethod]
    public void LinesOnlyInBody()
    {
        Assert.IsNotNull(Ask("一\n二").Problem);
        Assert.IsNotNull(Ask(buttons: new[] { "一\n二" }).Problem);
    }

    [TestMethod]
    public void Messages()
    {
        var ask = Ask(body: "第一行\n\"第二行\"");
        var data = ask.Message!;
        // 一行：正文里的换行编进 JSON 里了，结尾那个才是分界
        Assert.AreEqual((byte)'\n', data[^1]);
        Assert.AreEqual(1, data.Count(one => one == (byte)'\n'));
        var back = NotifyAsk.Decode(data.AsSpan(0, data.Length - 1))!;
        Assert.AreEqual(ask.Title, back.Title);
        Assert.AreEqual(ask.Body, back.Body);
        CollectionAssert.AreEqual(ask.Buttons.ToArray(), back.Buttons.ToArray());
        Assert.AreEqual(ask.Timeout, back.Timeout);
        // 拆得开、内容不对的也不收（App 那一头不信小工具查过了）
        var bad = Ask("一\u202E二").Message!;
        Assert.IsNull(NotifyAsk.Decode(bad.AsSpan(0, bad.Length - 1)));
        Assert.IsNull(NotifyAsk.Decode(default));
        Assert.IsNull(NotifyAsk.Decode("{}"u8));
        Assert.IsNull(NotifyAsk.Decode(Encoding.UTF8.GetBytes(new string(' ', NotifyAsk.MaxMessage) + "{}")));
        // 每个字都在上限里，合起来太大：编不出来
        var huge = Ask(string.Concat(Enumerable.Repeat("👨\u200D👩\u200D👧\u200D👦", 80)), string.Concat(Enumerable.Repeat("👨\u200D👩\u200D👧\u200D👦", 300)));
        Assert.IsNull(huge.Problem);
        Assert.IsNull(huge.Message);
    }

    [TestMethod]
    public void AnswerLines()
    {
        Assert.AreEqual("0", NotifyAsk.Line(0));
        Assert.AreEqual("timeout", NotifyAsk.Line(NotifyAsk.Refusal.Timeout));
        foreach (var refusal in Enum.GetValues<NotifyAsk.Refusal>())
        {
            Assert.IsTrue(NotifyAsk.Line(refusal).All(char.IsAsciiLetterLower));
            Assert.AreEqual(refusal, NotifyAsk.RefusalOf(NotifyAsk.Line(refusal)));
        }

        Assert.IsNull(NotifyAsk.RefusalOf("0"));
        Assert.IsNull(NotifyAsk.RefusalOf("later"));
    }

    private static (AskRequest? Request, string? Problem) Parse(params string[] args) => NotifyAskTool.Parse(args, _ => "echo hi\r\n"u8.ToArray());

    [TestMethod]
    public void ToolReadsArguments()
    {
        var (request, problem) = Parse("ask", "--title", "Run this?", "--body", "git push\n", "--button", "allow=Allow", "--button", "deny=Deny=no", "--timeout", "30");
        Assert.IsNull(problem);
        Assert.AreEqual("git push", request!.Ask.Body, "结尾的换行去掉");
        CollectionAssert.AreEqual(new[] { "allow", "deny" }, request.Ids.ToArray());
        CollectionAssert.AreEqual(new[] { "Allow", "Deny=no" }, request.Ask.Buttons.ToArray());
        Assert.AreEqual(30, request.Ask.Timeout);
        Assert.AreEqual(60, Parse("ask", "--title", "x", "--button", "a=A").Request!.Ask.Timeout);
        Assert.AreEqual("echo hi", Parse("ask", "--title", "x", "--button", "a=A", "--body", "-").Request!.Ask.Body, "从标准输入读");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("--help")]
    [DataRow("run")]
    [DataRow("ask")]
    [DataRow("ask|--title|x")]
    [DataRow("ask|--title")]
    [DataRow("ask|--title|x|--button|allow")]
    [DataRow("ask|--title|x|--button|Allow=A")]
    [DataRow("ask|--title|x|--button|=A")]
    [DataRow("ask|--title|x|--button|a=A|--button|a=B")]
    [DataRow("ask|--title|x|--button|a=A|--button|b=A")]
    [DataRow("ask|--title|x|--title|y|--button|a=A")]
    [DataRow("ask|--title|x|--button|a=A|--timeout|soon")]
    [DataRow("ask|--title|x|--button|a=A|--timeout|1")]
    [DataRow("ask|--title|x|--button|a=A|--open|https://a.com")]
    public void ToolRejectsWrongArguments(string line)
    {
        var (request, problem) = Parse(line.Split('|', StringSplitOptions.RemoveEmptyEntries));
        Assert.IsNull(request);
        Assert.IsFalse(string.IsNullOrEmpty(problem));
    }

    [TestMethod]
    public void ToolRefusesWhatDoesNotFit()
    {
        var (request, problem) = NotifyAskTool.Parse(new[] { "ask", "--title", "x", "--button", "a=A", "--body", "-" },
            count => Encoding.UTF8.GetBytes("rm" + new string('\n', count)));
        Assert.IsNull(request, "放不下的整条不收，不悄悄丢掉后半截");
        Assert.IsNotNull(problem);
        Assert.IsNull(NotifyAskTool.Decode(new byte[] { 0xFF, 0xFE }));
        Assert.AreEqual("a", NotifyAskTool.Decode(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'a' }));
    }

    private static NotifyAskTool.HookRequest? Hook(object value, bool english = false)
        => NotifyAskTool.Hook(JsonSerializer.SerializeToUtf8Bytes(value), english);

    [TestMethod]
    public void HookAsksAboutCommands()
    {
        var hook = Hook(new
        {
            hook_event_name = "PermissionRequest",
            tool_name = "Bash",
            tool_input = new { command = "git push origin main\n" },
            cwd = @"C:\work\site",
            transcript_path = @"C:\x.jsonl",
        })!;
        Assert.AreEqual("Claude Code · site", hook.Ask.Title);
        Assert.AreEqual("git push origin main", hook.Ask.Body);
        CollectionAssert.AreEqual(new[] { "允许", "拒绝" }, hook.Ask.Buttons.ToArray());
        Assert.AreEqual(300, hook.Ask.Timeout);
        Assert.AreEqual("git push origin main\n", hook.Command);
        var open = Hook(new { hook_event_name = "PermissionRequest", tool_name = "PowerShell", tool_input = new { command = "ls", dangerouslyDisableSandbox = true } }, english: true)!;
        Assert.AreEqual("Claude Code (no sandbox)", open.Ask.Title);
        CollectionAssert.AreEqual(new[] { "Allow", "Deny" }, open.Ask.Buttons.ToArray());
        Assert.AreEqual("{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"deny\"}}}", NotifyAskTool.HookReply(1));
    }

    /// <summary>别的一律不问（照旧在终端里问）：别的工具、别的事件、空命令、写不下的、带看不见的字符的。</summary>
    [TestMethod]
    public void HookLeavesTheRestToTheTerminal()
    {
        Assert.IsNull(Hook(new { hook_event_name = "PermissionRequest", tool_name = "Edit", tool_input = new { command = "x" } }));
        Assert.IsNull(Hook(new { hook_event_name = "PreToolUse", tool_name = "Bash", tool_input = new { command = "x" } }));
        Assert.IsNull(Hook(new { hook_event_name = "PermissionRequest", tool_name = "Bash", tool_input = new { command = "\n" } }));
        Assert.IsNull(Hook(new { hook_event_name = "PermissionRequest", tool_name = "Bash", tool_input = new { command = Long(301) } }));
        Assert.IsNull(Hook(new { hook_event_name = "PermissionRequest", tool_name = "Bash", tool_input = new { command = "a\u202Eb" } }));
        Assert.IsNull(Hook(new { hook_event_name = "PermissionRequest", tool_name = "Bash" }));
        Assert.IsNull(NotifyAskTool.Hook("not json"u8.ToArray(), false));
    }

    [TestMethod]
    public void NoticesTheAnswerInTheTerminal()
    {
        const string mine = "{\"type\":\"call-started\",\"input\":{\"command\":\"ls\"}}\n";
        Assert.IsTrue(NotifyAskTool.IsAnswered(Encoding.UTF8.GetBytes("{\"type\":\"x\"}\n" + mine), "ls"));
        Assert.IsFalse(NotifyAskTool.IsAnswered(Encoding.UTF8.GetBytes(mine), "ls -a"));
        Assert.IsFalse(NotifyAskTool.IsAnswered("{\"type\":\"call-started\"\n{\"type\":\"call-started\"}\n"u8, "ls"));
        Assert.IsFalse(NotifyAskTool.IsAnswered(default, "ls"));
    }

    [TestMethod]
    public void HookFollowsTheAppLanguage()
    {
        Assert.IsTrue(NotifyAskTool.IsEnglish("{\"InterfaceLanguage\":\"en\"}"u8.ToArray(), systemIsEnglish: false));
        Assert.IsFalse(NotifyAskTool.IsEnglish("{\"InterfaceLanguage\":\"zh-Hans\"}"u8.ToArray(), systemIsEnglish: true));
        Assert.IsTrue(NotifyAskTool.IsEnglish("{\"InterfaceLanguage\":\"system\"}"u8.ToArray(), systemIsEnglish: true));
        Assert.IsFalse(NotifyAskTool.IsEnglish("broken"u8.ToArray(), systemIsEnglish: false));
    }
}
