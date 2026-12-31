// 增量翻译和附加请求参数的自检（PLAN-v60）：`--translate-append-probe=<目录>`（只在测试档），翻译走本机假的大模型服务
// （先跑 windows/tools/fake-ai-server.py，地址写进 KITTY_APPEND_SERVER，如 http://127.0.0.1:18923）。不发按键、不点鼠标：
// 浮窗一律只露出、不拿前台，文字走剪贴板面板「翻译」那个入口，按钮用 UIA 的 Invoke 点，Esc 走它收起浮窗的那条路。
// 查的是：接上以后每家收到的是接长了的整篇、翻好以前上一次的译文一直摆着；翻着又接、没翻成留着上一次的、截断的再接一段就整篇补全；
// 收着时翻完写历史不写剪贴板；历史只留整篇一条、收藏跟着走；自动复制是整篇；附加参数真的在请求体里、撞了听用户的、服务商不认时显示原话、不去掉它再发；设置页写错的不存。
// KITTY_APPEND_ROLE 另有三份走同步（同步文件夹是 KITTY_APPEND_SYNC 给的临时文件夹，两个测试档、不用假服务）：sync-a 建一个带参数的服务、合上去，
// 查文件夹里没有参数；sync-b（另一个测试档）收下来、改模型、自己另写参数；sync-a2（回到第一个测试档）查模型跟过来了、自己写的参数还在。
// KITTY_APPEND_ROLE=live：用内置的免费智谱真翻（要联网、不用假服务，请求一个个来、别并发，会撞频率限制）：后一段单独翻、接在前一段后面整篇翻，译文写进 report.md 给人看。
// KITTY_APPEND_ROLE=endings：没翻完的几种结束、流里夹的错误、回网页、引号、思考（PLAN-v70 R427 R428），每种截一张；另加 KITTY_APPEND_NET=1 再查两条要联网的。
// 截图存 <目录>\*.png，结果写 report.md，跑完就退（有不对的退出码 1）。剪贴板先备份、跑完写回去。
using System.Text;
using System.Text.Json;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class TranslateAppendProbe
{
    public const string ArgumentPrefix = "--translate-append-probe=";

    public static string? DirectoryFrom(string[] args)
        => Paths.IsTestProfile && args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase)) is { } argument
            ? Path.GetFullPath(argument[ArgumentPrefix.Length..])
            : null;

    private static readonly StringBuilder Report = new("# 增量翻译、附加请求参数自检（PLAN-v60）\n\n");
    private static readonly HttpClient Client = new();
    private static string _server = string.Empty;
    private static string _directory = string.Empty;
    private static int _failures;

    private static void Check(bool ok, string text)
    {
        _failures += ok ? 0 : 1;
        Report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        _directory = directory;
        _server = Environment.GetEnvironmentVariable("KITTY_APPEND_SERVER") ?? "http://127.0.0.1:18923";
        var snapshot = ClipboardFormats.CaptureSnapshot();
        ClipboardWriter.QuietForProbe = true;
        await Task.Delay(1000);
        try
        {
            var role = Environment.GetEnvironmentVariable("KITTY_APPEND_ROLE");
            if (role == "live")
            {
                await RunLiveAsync();
            }
            else if (role == "endings")
            {
                await RunEndingsAsync();
            }
            else if (role is { Length: > 0 })
            {
                await RunSyncAsync(role);
            }
            else
            {
                await RequestsAsync("reset");
                await RunPanelAsync();
                await RunSettingsAsync();
                RunArchive();
            }
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex}");
        }

        var restored = snapshot is not null && ClipboardFormats.RestoreSnapshot(snapshot);
        Report.Append($"\n剪贴板写回去：{restored}\n\n{(_failures == 0 ? "全部通过。" : $"{_failures} 项不对。")}\n");
        await File.WriteAllTextAsync(Path.Combine(directory, "report.md"), Report.ToString());
        Environment.Exit(_failures == 0 ? 0 : 1);
    }

    /// <summary>假服务收到过的请求体（reset：顺手清空）。</summary>
    private static async Task<List<JsonElement>> RequestsAsync(string path = "requests")
    {
        using var document = JsonDocument.Parse(await Client.GetStringAsync($"{_server}/{path}"));
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static string Text(JsonElement body) => body.GetProperty("messages").EnumerateArray().Last().GetProperty("content").GetString() ?? string.Empty;

    private static async Task<List<string>> SentAsync(string model)
        => (await RequestsAsync()).Where(body => body.GetProperty("model").GetString() == model).Select(Text).ToList();

    private static async Task<bool> UntilAsync(Func<bool> done, int seconds = 10)
    {
        for (var tick = 0; tick < seconds * 20; tick++)
        {
            if (done())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
    }

    private static TranslateServiceConfig Add(TranslateServiceStore store, string name, string model, string protocol, string? extra)
    {
        var service = store.AddAi(TranslatePresets.Ai[0]);
        service.Name = name;
        service.Model = model;
        service.Protocol = protocol;
        service.BaseUrl = _server;
        service.ExtraBody = extra;
        service.Enabled = true;
        return service;
    }

    private static async Task ShootAsync(Window window, string name)
    {
        await Task.Delay(500);
        await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), Path.Combine(_directory, name + ".png"));
    }

    private static async Task RunPanelAsync()
    {
        var store = TranslateServiceStore.Instance!;
        var history = TranslationHistory.Instance!;
        var settings = SettingsService.Current;
        store.Services.Clear();
        history.ClearNonFavorites();
        var alpha = Add(store, "Alpha", "alpha", "openai", "{\"temperature\": 0.3, \"max_tokens\": 777}");
        var beta = Add(store, "Beta", "beta", "openai", null);
        var gamma = Add(store, "Gamma", "gamma", "anthropic", "{\"max_tokens\": 1000, \"thinking\": {\"type\": \"disabled\"}}");
        store.Save();
        settings.TranslateHistoryEnabled = true;
        settings.TranslateAutoCopy = true;
        settings.TranslateCollapsedServices = new List<string>();

        TranslateHost.ShowTextKeepOverlay("Hello one.");
        var window = (TranslateWindow)TranslateHost.WindowForProbe!;
        var session = window.CoordinatorForProbe;
        TranslateCard Card(TranslateServiceConfig service) => session.Cards.First(card => card.Service.Id == service.Id);
        Task<bool> Settled() => UntilAsync(() => session.Cards.Count > 0 && !session.IsRunning, 25);
        string Below(TranslateServiceConfig service) => window.CardViewForProbe(service.Id).BelowForProbe.ToString("F0");
        bool AtEnd(params TranslateServiceConfig[] services) => services.All(service => window.CardViewForProbe(service.Id).BelowForProbe <= 1);
        string Clipboard() => ClipboardFormats.ReadPlainText() ?? string.Empty;

        // ---- 附加参数在请求体里
        Check(await Settled(), "第一段翻完");
        var bodies = await RequestsAsync();
        Check(bodies.Count == 3, $"三家各发一次（{bodies.Count}）");
        var first = bodies.First(body => body.GetProperty("model").GetString() == "alpha");
        Check(first.GetProperty("temperature").GetDouble() == 0.3 && first.GetProperty("max_tokens").GetInt32() == 777 && first.GetProperty("stream").GetBoolean(),
            "Alpha 带着 temperature 0.3、max_tokens 777，stream 还是程序的");
        var third = bodies.First(body => body.GetProperty("model").GetString() == "gamma");
        Check(third.GetProperty("max_tokens").GetInt32() == 1000 && third.GetProperty("thinking").GetProperty("type").GetString() == "disabled" && third.TryGetProperty("system", out _),
            "Gamma（Anthropic）max_tokens 换成 1000、带着 thinking，system 还是程序的");
        Check(!bodies.First(body => body.GetProperty("model").GetString() == "beta").TryGetProperty("temperature", out _), "Beta 没写就不带");
        Check(history.Counts().Total == 1, "历史一条");
        Check(Clipboard() == "译：HELLO ONE.", "自动复制了第一家的译文");
        await ShootAsync(window, "1-off");

        // ---- 打开按钮，接一段
        ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new ButtonAutomationPeer(window.AppendButtonForProbe)
            .GetPattern(PatternInterface.Invoke)).Invoke();
        await UntilAsync(() => session.Incremental, 2);
        Check(session.Incremental && TranslateHost.IsIncremental, "点一下按钮就亮了");
        // 原文框空着时接上的是第一段，和平常翻一段一样，不算接上来的
        session.BeginInput();
        // 历史也清掉：以前翻过的同一句是沿用原来那条，接长时不改它、另记一条，下面就数不出「还是一条」了
        history.ClearNonFavorites();
        TranslateHost.ShowTextKeepOverlay("Hello one.");
        Check(session.Cards.Count == 3 && session.Cards.All(card => !card.Appended), "清空后的第一段：卡片从开头看");
        Check(await Settled(), "清空后的第一段翻完");
        await RequestsAsync("reset");
        TranslateHost.ShowTextKeepOverlay("Second part.\r\nTwo lines.");
        Check(session.Cards.All(card => card.State == CardState.Running && card.Text == "译：HELLO ONE."), "接上时上一次的译文还摆着，没回到骨架");
        var shortest = int.MaxValue;
        await UntilAsync(() =>
        {
            shortest = Math.Min(shortest, session.Cards.Min(card => card.Text.Length));
            return !session.IsRunning;
        });
        Check(!session.IsRunning && shortest == "译：HELLO ONE.".Length, "翻的途中没有哪张卡空过、短过");
        const string source = "Hello one.\n\nSecond part.\nTwo lines.";
        Check((await SentAsync("alpha")).SequenceEqual(new[] { source }) && (await RequestsAsync()).Count == 3, "三家收到的都是接长了的整篇，各一次");
        const string two = "译：HELLO ONE.\n\nSECOND PART.\nTWO LINES.";
        Check(session.Cards.All(card => card.Text == two), "译文是整篇重翻的");
        Check(window.SourceForProbe.Replace('\r', '\n') == source, "原文框里是两段");
        Check(!session.NeedsTranslate, "不出「翻译 ↩」（换行写法不同不算改过）");
        var rows = history.Search(string.Empty);
        Check(rows.Count == 1 && rows[0].Result == two, $"历史还是一条、是整篇（{rows.Count}）");
        Check(Clipboard() == two, "自动复制的是整篇");
        await ShootAsync(window, "2-on");

        // ---- 收藏跟着整篇走；同一段再来一次不接
        session.ToggleFavorite();
        var id = history.Search(string.Empty)[0].Id;
        await RequestsAsync("reset");
        TranslateHost.ShowTextKeepOverlay("Second part.\nTwo lines.");
        await Task.Delay(300);
        Check((await RequestsAsync()).Count == 0 && session.Cards.All(card => card.Text == two), "同一段连着来两次：不再接、不发请求");

        // ---- 翻着的时候又接上两段
        const string slow = "SLOW third part here, long enough to still be running while two more parts come in.";
        TranslateHost.ShowTextKeepOverlay(slow);
        await Task.Delay(600);
        await ShootAsync(window, "3-running");
        TranslateHost.ShowTextKeepOverlay("Fourth.");
        TranslateHost.ShowTextKeepOverlay("Fifth.");
        Check(session.Cards.All(card => card.State == CardState.Running && card.Text.Length >= two.Length), "翻着又接：译文没退回去");
        Check(await Settled(), "翻着又接的都翻完");
        const string five = source + "\n\n" + slow + "\n\nFourth.\n\nFifth.";
        Check((await SentAsync("beta")).Last() == five, "停掉手头的，五段一起整篇翻");
        Check(session.Cards.All(card => card.State == CardState.Done && card.Text == "译：" + five.ToUpperInvariant()), "每张卡都是五段整篇的译文");
        rows = history.Search(string.Empty);
        Check(rows.Count == 1 && rows[0].Id == id && rows[0].Favorite && session.IsFavorite, "历史还是那一条、收藏还在");

        // ---- 没翻成：上一次的译文留着，重试翻整篇
        await RequestsAsync("reset");
        beta.Enabled = true;
        var before = Card(beta).Text;
        TranslateHost.ShowTextKeepOverlay("BREAK here.");
        Check(await Settled(), "BREAK 那一次都有结果");
        Check(session.Cards.All(card => card.State == CardState.Failed && card.Text == before), "没翻成：上一次的译文留着，卡片标成出错");
        await ShootAsync(window, "4-failed");
        session.Retry(beta.Id);
        Check(await UntilAsync(() => Card(beta).State == CardState.Done), "重试成了");
        const string six = five + "\n\nBREAK here.";
        Check((await SentAsync("beta")).SequenceEqual(new[] { six, six }), "重试发的也是整篇");
        Check(Card(beta).Text == before + "\n\nBREAK HERE.", "重试后是整篇的译文");
        session.Retry(alpha.Id);
        session.Retry(gamma.Id);
        Check(await Settled(), "另外两家也重试成了");

        // ---- 截断了的，再接一段就整篇重来
        TranslateHost.ShowTextKeepOverlay("CUT this one please.");
        Check(await Settled() && session.Cards.All(card => card.State == CardState.Truncated), "截断：卡片标成没翻完整");
        await RequestsAsync("reset");
        TranslateHost.ShowTextKeepOverlay("After the cut.");
        Check(await Settled() && session.Cards.All(card => card.State == CardState.Done && card.Text == "译：" + (six + "\n\nCUT this one please.\n\nAfter the cut.").ToUpperInvariant()),
            "再接一段：整篇重翻，补全了");
        rows = history.Search(string.Empty);
        Check(rows.Count == 1 && rows[0].Id == id && rows[0].Favorite, "历史照旧一条");
        await ShootAsync(window, "5-after-cut");
        Check(AtEnd(alpha, beta, gamma), $"三张卡都停在最后一行（离底下 {Below(alpha)} / {Below(beta)} / {Below(gamma)}）");

        // ---- 正文跟着末尾走；用户自己往上翻了的那张不拽回去
        TranslateHost.ShowTextKeepOverlay("SLOW reading back while this part is still coming in, line after line after line.");
        await Task.Delay(700);
        window.CardViewForProbe(gamma.Id).ScrollToTopForProbe();
        Check(await Settled(), "往上翻着的那一段翻完");
        await Task.Delay(300);
        Check(AtEnd(alpha, beta) && !AtEnd(gamma), $"往上翻过的不拽回去，别的照跟（离底下 {Below(alpha)} / {Below(beta)} / {Below(gamma)}）");

        // ---- 整篇重翻；收起不算结束，收着时翻完写历史、不写剪贴板
        session.BeginInput();
        TranslateHost.ShowTextKeepOverlay("Fresh start.");
        await Settled();
        await RequestsAsync("reset");
        TranslateHost.ShowTextKeepOverlay("SLOW while hidden.");
        await Task.Delay(300);
        TranslateHost.Hide();
        var copied = Clipboard();
        Check(session.Incremental && session.IsRunning, "收起：按钮还亮着、请求没停");
        Check(await Settled(), "收着时翻完");
        const string hidden = "译：FRESH START.\n\nSLOW WHILE HIDDEN.";
        rows = history.Search(string.Empty);
        Check(rows.Count == 2 && rows[0].Result == hidden, $"清空以后另起一条，收着时翻完的也写进去（{rows.Count}）");
        Check(Clipboard() == copied && copied != hidden, "收着时不自动复制");
        TranslateHost.ShowTextKeepOverlay("Back again.");
        Check(await Settled() && Card(alpha).Text == hidden + "\n\nBACK AGAIN.", "再露出来接着接");
        await RequestsAsync("reset");
        session.Start(fresh: true);
        Check(await Settled() && (await SentAsync("alpha")).SequenceEqual(new[] { "Fresh start.\n\nSLOW while hidden.\n\nBack again." }), "Ctrl+R 是整篇重翻");
        Check(history.Search(string.Empty).Count == 2, "重翻不多记一条");

        // ---- 太长的不接；第一段是单个词时照平常查词，接上以后是普通翻译
        var kept = session.SourceText;
        TranslateHost.ShowTextKeepOverlay(new string('x', 33 * 1024));
        Check(session.SourceText == kept && !session.IsRunning, "接上就超过 32 KB：不接、前面的不动");
        await RequestsAsync("reset");
        session.BeginInput();
        TranslateHost.ShowTextKeepOverlay("serendipity");
        Check(await Settled() && session.IsWordLookup, "单个词照平常查词");

        // ---- 折叠着的不跟着翻；关掉的服务收走
        settings.TranslateCollapsedServices = new List<string> { gamma.Id };
        beta.Enabled = false;
        await RequestsAsync("reset");
        TranslateHost.ShowTextKeepOverlay("Then more.");
        Check(session.Cards.All(card => card.Text.Length == 0), "查词的释义不留着当上一次的译文");
        Check(await Settled() && !session.IsWordLookup && session.Cards.Count == 2 && Card(gamma).State == CardState.Idle && (await RequestsAsync()).Count == 1, "折叠着的不发请求、关掉的卡收走");
        settings.TranslateCollapsedServices.Clear();
        session.Expand(gamma.Id);
        Check(await Settled() && (await SentAsync("gamma")).SequenceEqual(new[] { "serendipity\n\nThen more." }) && Card(gamma).Text == "译：SERENDIPITY\n\nTHEN MORE.",
            "点开才翻，翻的也是整篇");
        beta.Enabled = true;

        // ---- 特意关掉才结束
        window.Hide(restoreForeground: false, ends: true);
        Check(!session.Incremental, "Esc 那条路：按钮灭了");
        TranslateHost.ShowTextKeepOverlay("Plain again.");
        Check(await Settled() && session.SourceText == "Plain again." && Card(alpha).Text == "译：PLAIN AGAIN.", "之后是整个换掉");

        // ---- 服务商不认的参数：显示原话，只发一次
        alpha.ExtraBody = "{\"bogus_param\": 1}";
        await RequestsAsync("reset");
        session.Retry(alpha.Id);
        await Settled();
        Check(Card(alpha).State == CardState.Failed && Card(alpha).Error?.Message.Contains("bogus_param", StringComparison.Ordinal) == true, "错误行就是服务商的原话");
        // 程序自己带的关思考参数会照旧换一档再试，用户写的一直在
        Check((await RequestsAsync()).All(body => body.TryGetProperty("bogus_param", out _)), "没有悄悄去掉用户写的参数再发");
        await ShootAsync(window, "6-rejected");
        TranslateHost.Hide(ends: true);
        alpha.ExtraBody = null;
    }

    /// <summary>没翻完的几种结束、流里夹的错误、网页、引号和思考（PLAN-v70 R427 R428，手测 4860–4867）：假服务按原文里的记号答，每种截一张。</summary>
    private static async Task RunEndingsAsync()
    {
        var store = TranslateServiceStore.Instance!;
        var history = TranslationHistory.Instance!;
        store.Services.Clear();
        history.ClearNonFavorites();
        Add(store, "Alpha", "alpha", "openai", null);
        Add(store, "Gamma", "gamma", "anthropic", null);
        store.Save();
        SettingsService.Current.TranslateHistoryEnabled = true;
        SettingsService.Current.TranslateAutoCopy = true;
        SettingsService.Current.TranslateCollapsedServices = new List<string>();
        foreach (var mark in new[] { "HALF", "CUT", "NONE", "MIDERR", "PAGE", "WHOLE", "QUOTED", "THINK" })
        {
            ClipboardWriter.WriteText("没有动过");
            var before = history.Counts().Total;
            TranslateHost.ShowTextKeepOverlay($"The river flooded last night {mark}.");
            var window = (TranslateWindow)TranslateHost.WindowForProbe!;
            var session = window.CoordinatorForProbe;
            var ended = await UntilAsync(() => session.Cards.Count > 0 && !session.IsRunning, 20);
            await ShootAsync(window, "end-" + mark.ToLowerInvariant());
            Report.Append($"- {mark}：结束 {ended}，历史 +{history.Counts().Total - before}，剪贴板动过 {ClipboardFormats.ReadPlainText() != "没有动过"}\n");
            foreach (var card in session.Cards)
            {
                Report.Append($"  - {card.Service.Name} {card.State}：「{card.Text.ReplaceLineEndings("⏎")}」 错误 {card.Error?.Kind.ToString() ?? "—"}「{card.Error?.Message}」\n");
            }
        }

        // 要联网的两条（手测 4865、4918），平时不跑：词典里没有的词、证书过期的站
        if (Environment.GetEnvironmentVariable("KITTY_APPEND_NET") == "1")
        {
            store.Services.Clear();
            var expired = Add(store, "Expired", "alpha", "openai", null);
            expired.BaseUrl = "https://expired.badssl.com/v1";
            // 这个测试档自己的凭据名，随手编的，看完就删
            store.SetSecret(expired, "not-a-key");
            store.AddBuiltin(TranslateKinds.YoudaoDict).Enabled = true;
            store.Save();
            TranslateHost.ShowTextKeepOverlay("asdfgh");
            var window = (TranslateWindow)TranslateHost.WindowForProbe!;
            var session = window.CoordinatorForProbe;
            await UntilAsync(() => session.Cards.Count > 0 && !session.IsRunning, 40);
            await ShootAsync(window, "end-net");
            foreach (var card in session.Cards)
            {
                Report.Append($"- 联网 {card.Service.Name} {card.State}：错误 {card.Error?.Kind.ToString() ?? "—"}「{card.Error?.Message}」\n");
            }

            store.SetSecret(expired, null);
        }

        TranslateHost.Hide(ends: true);
    }

    private static async Task RunLiveAsync()
    {
        var store = TranslateServiceStore.Instance!;
        store.Services.Clear();
        store.AddBuiltin(TranslateKinds.Zhipu).Enabled = true;
        store.Save();
        SettingsService.Current.TranslateAutoCopy = false;
        foreach (var (first, second) in new[]
                 {
                     ("The river flooded last night.", "Both banks are under water."),
                     ("The committee, which had met three times that week,", "finally rejected it."),
                 })
        {
            TranslateHost.ShowTextKeepOverlay(second);
            var session = ((TranslateWindow)TranslateHost.WindowForProbe!).CoordinatorForProbe;
            async Task ReportAsync(string what)
                => Check(await UntilAsync(() => !session.IsRunning, 20) && session.Cards[0].State == CardState.Done,
                    $"{what}：{session.Cards[0].Text.ReplaceLineEndings(" ")}");

            await ReportAsync($"「{second}」单独翻");
            TranslateHost.ShowTextKeepOverlay(first);
            await ReportAsync($"「{first}」单独翻");
            session.Incremental = true;
            TranslateHost.ShowTextKeepOverlay(second);
            await ReportAsync("接起来整篇翻");
            session.Incremental = false;
        }
    }

    private static async Task RunSettingsAsync()
    {
        var store = TranslateServiceStore.Instance!;
        var service = store.Services.First(item => item.Model == "alpha");
        service.ExtraBody = "{\"temperature\": 0.3}";
        SettingsWindow.BuildsAtOnce = true;
        var window = new SettingsWindow();
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(8, 8, 1000, 1250));
        window.ShowPage(welcome: false, "translate", service.Id);
        window.AppWindow.Show(activateWindow: false);
        await Task.Delay(1500);
        var box = Find<TextBox>(window.Content, item => AutomationProperties.GetName(item) == T("附加请求参数"));
        Check(box is not null, "AI 服务详情里有「附加请求参数」");
        if (box is null)
        {
            return;
        }

        await ShootAsync(window, "7-settings-ok");

        // ---- 测试连接也带着
        async Task<bool> TestAsync(string expected)
        {
            var button = Find<Button>(window.Content, item => item.Content as string == T("测试连接"))!;
            ((Microsoft.UI.Xaml.Automation.Provider.IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
            return await UntilAsync(() => Find<TextBlock>(window.Content, item => item.Text.Contains(expected, StringComparison.Ordinal)) is not null);
        }

        await RequestsAsync("reset");
        Check(await TestAsync("译：HELLO, WORLD"), "测试连接通过");
        Check((await RequestsAsync()).All(body => body.GetProperty("temperature").GetDouble() == 0.3), "测试连接的请求里有 temperature 0.3");
        service.ExtraBody = "{\"bogus_param\": 1}";
        Check(await TestAsync("bogus_param"), "服务商不认时，测试连接写的是它的原话");
        await ShootAsync(window, "7b-settings-test-failed");
        service.ExtraBody = "{\"temperature\": 0.3}";
        async Task TypeAsync(string text)
        {
            box.Text = text;
            await Task.Delay(900);
        }

        string Problem() => AutomationProperties.GetHelpText(box);
        await TypeAsync("{\"temperature\": 0.5,\r  \"top_p\": }");
        Check(service.ExtraBody == "{\"temperature\": 0.3}" && Problem().Length > 0, $"写错的不存，红字：{Problem()}");
        await ShootAsync(window, "8-settings-syntax");
        await TypeAsync("{\"model\": \"x\"}");
        Check(service.ExtraBody == "{\"temperature\": 0.3}" && Problem().Contains("model", StringComparison.Ordinal), $"不让写的：{Problem()}");
        await ShootAsync(window, "9-settings-reserved");
        await TypeAsync("{\"temperature\": 0.7,\r\"top_p\": 0.9}");
        Check(service.ExtraBody == "{\"temperature\": 0.7,\n\"top_p\": 0.9}" && Problem().Length == 0, "改对了当场存、红字没了");
        await TypeAsync("  ");
        Check(service.ExtraBody is null && Problem().Length == 0, "清空就是不带");
        await TypeAsync("[1]");
        Check(service.ExtraBody is null && Problem().Length > 0, $"之前没写对过的：{Problem()}");
        var saved = File.ReadAllText(Paths.SettingsFile);
        Check(!saved.Contains("top_p", StringComparison.Ordinal), "设置文件里没有写错的那份");

        store.AddBuiltin(TranslateKinds.Zhipu);
        window.ShowPage(welcome: false, "translate", store.Services.First(item => item.Kind == TranslateKinds.Zhipu).Id);
        await Task.Delay(800);
        Check(Find<TextBox>(window.Content, item => AutomationProperties.GetName(item) == T("附加请求参数")) is null, "内置的免费服务没有这一格");
    }

    /// <summary>导出带着、导回来还在；文件里没有这一项（mac、旧版本导出的）时留本机写的。</summary>
    private static void RunArchive()
    {
        var store = TranslateServiceStore.Instance!;
        var id = store.Services.First(item => item.Model == "alpha").Id;
        string? Extra() => store.Find(id)?.ExtraBody;
        const string mine = "{\"temperature\": 0.4}";
        store.Find(id)!.ExtraBody = mine;
        var text = ArchiveService.Encode(ArchiveService.Build(new[] { ArchiveSection.Services }));
        store.Find(id)!.ExtraBody = null;
        var archive = ArchiveService.Decode(text)!;
        Check(ArchiveService.Apply(archive, null).Item2 is null && Extra() == mine, $"导出再导入：参数回来了（{Extra()}）");
        foreach (var entry in archive.TranslateServices!)
        {
            entry.ExtraBody = null;
        }

        Check(ArchiveService.Apply(archive, null).Item2 is null && Extra() == mine, "文件里没有这一项：留本机写的");
        archive.TranslateServices!.First(entry => entry.Id == id).ExtraBody = "{\"model\": \"x\"}";
        Check(ArchiveService.Apply(archive, null).Item2 is null && Extra() == mine, "文件里写了不让写的：当没写");
    }

    private static async Task RunSyncAsync(string role)
    {
        const string first = "{\"temperature\": 0.11}";
        var folder = Environment.GetEnvironmentVariable("KITTY_APPEND_SYNC")!;
        Directory.CreateDirectory(folder);
        var store = TranslateServiceStore.Instance!;
        var settings = SettingsService.Current;
        settings.SyncFolder = folder;
        settings.SyncEnabled = true;
        settings.SyncServices = true;
        SettingsService.Save();
        TranslateServiceConfig? Mine() => store.Services.FirstOrDefault(item => item.Name == "同步自检");
        async Task SyncAsync()
        {
            for (var round = 0; round < 2; round++)
            {
                await Syncer.Instance!.RoundAsync();
                Report.Append($"- 合了一轮，状态 {Syncer.Instance.Status.State} {Syncer.Instance.Status.Message}\n");
                await Task.Delay(300);
            }
        }

        if (role == "sync-a")
        {
            Add(store, "同步自检", "m1", "openai", first).BaseUrl = "https://llm.example.com/v1";
            store.Save();
        }

        await SyncAsync();
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(File.ReadAllText).ToList();
        Check(files.Any(text => text.Contains("llm.example.com", StringComparison.Ordinal)), "服务写进了同步文件夹");
        Check(!files.Any(text => text.Contains("extraBody", StringComparison.OrdinalIgnoreCase) || text.Contains("temperature", StringComparison.Ordinal)), "同步文件夹里没有附加请求参数");
        switch (role)
        {
            case "sync-a":
                Check(Mine()?.ExtraBody == first, "合完本机写的还在");
                break;
            case "sync-b":
                Check(Mine() is { Model: "m1", ExtraBody: null }, "另一台收到服务，没有参数");
                if (Mine() is { } mine)
                {
                    mine.Model = "m2";
                    mine.ExtraBody = "{\"top_p\": 0.22}";
                    store.Save();
                    await SyncAsync();
                    Check(Mine() is { Model: "m2", ExtraBody: "{\"top_p\": 0.22}" }, "改了模型再合：自己写的还在");
                }

                break;
            default:
                Check(Mine() is { Model: "m2", ExtraBody: first }, $"模型跟过来了、自己写的参数还在（{Mine()?.Model} {Mine()?.ExtraBody}）");
                break;
        }
    }

    private static TItem? Find<TItem>(DependencyObject root, Func<TItem, bool> match) where TItem : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is TItem item && match(item))
            {
                return item;
            }

            if (Find(child, match) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
