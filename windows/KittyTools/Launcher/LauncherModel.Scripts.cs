// 启动器里脚本的一整页（PLAN-v41 复查 MD:74，照 mac LauncherModel+Scripts：review / output）：列表原地换成高 320 的一页，不再另开窗口。
// - 看全文：从网上下载的脚本第一次跑之前，Enter「运行」（刚显示出来那 1 秒的 Enter 不算）、Esc「返回」。全文在线程池里读（文件夹可能在网络盘上），
//   没显示全的（超过 256 KB）、藏着看不见的字的、有认不出的字节的、读不出来的都不能在这里运行；看的时候文件又改了，重新给看一遍。
// - 全部输出（mode full）：启动器留着、边跑边显示；跑完 Enter 粘贴、Ctrl+C 复制、Ctrl+R 重跑、Esc 返回；还在跑时 Esc 停。
//   跑着时启动器收起了：接着跑，右下角挂「正在运行」带「停止」，跑完说结果（mac detach + deliver）。
// 页的样子在 ScriptPageView，底栏和按键在 LauncherPanel。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>脚本那一页现在的样子（一次看全文或一次运行一份）。</summary>
internal sealed class ScriptPage
{
    public required ScriptCommand Script { get; init; }

    /// <summary>交给它的参数；看全文时右键菜单又交来的文件并进来（RunFromExplorer）。</summary>
    public required IReadOnlyList<string> Arguments { get; set; }

    /// <summary>true = 看全文那一页；false = 全部输出那一页。</summary>
    public required bool IsReview { get; init; }

    /// <summary>看全文：显示出来的全文（看不见的字标成 ⟦U+…⟧）；还没读到、读不出来是 null。</summary>
    public string? Text { get; set; }

    /// <summary>看全文：有看不见的字，不能运行。</summary>
    public bool Blocked { get; set; }

    /// <summary>看全文：读不出来、没显示全的原因，不能运行（mac reading.problem）。</summary>
    public string? Problem { get; set; }

    /// <summary>看全文：读的那一刻文件的修改时间；按「运行」时对不上就是又改过了。</summary>
    public DateTime Modified { get; set; }

    /// <summary>显示出来的时刻（TickCount64）：看全文的 1 秒、输出页的「已 N 秒」都按它。</summary>
    public long ShownAt { get; set; } = Environment.TickCount64;

    /// <summary>输出：写到现在的全部（含颜色码）。</summary>
    public StringBuilder Raw { get; } = new();

    public bool IsRunning { get; set; }

    /// <summary>输出：没跑成的那一句（红字）。</summary>
    public string? Failure { get; set; }

    public CancellationTokenSource? Stop { get; set; }

    /// <summary>看全文：看够 1 秒、读全了、没有看不见的字（mac isRunnable && isSettled）。</summary>
    public bool IsRunnable => IsReview && Text is not null && !Blocked && Problem is null && Environment.TickCount64 - ShownAt >= LauncherModel.ReviewDwellMs;

    /// <summary>输出：粘贴、复制的那一份（去掉颜色码、结尾的换行）。</summary>
    public string Payload => ScriptText.Payload(Raw.ToString());
}

internal sealed partial class LauncherModel
{
    /// <summary>看全文那一页刚出来时 Enter 不算的那一段（mac reviewDwell）：呼出时照习惯连按两下 Enter 的第二下不能直接放行。</summary>
    public const long ReviewDwellMs = 1000;

    /// <summary>脚本那一页；null = 结果列表。</summary>
    public ScriptPage? Page { get; private set; }

    /// <summary>那一页换了、长了（面板重画那一页和底栏）。</summary>
    public Action PageChanged { get; set; } = () => { };

    /// <summary>最近一次给了「看输出」的那一页（mac lastOutput）：后来又有脚本要看输出，早先那条提示上的按钮就说没留着。</summary>
    public static ScriptPage? LastOutput { get; set; }

    /// <summary>全部输出的脚本在跑着时启动器收起了的（跑完右下角说结果）。</summary>
    private readonly HashSet<ScriptPage> _detachedPages = new();

    /// <summary>看全文最多显示这么多（mac ScriptRunner.reviewLimit）。</summary>
    private const int ReviewLimit = 256 * 1024;

    /// <summary>从网上下载的脚本：列表换成它的全文（mac showReview）；先出「正在读取…」，读到了换上、从这时起算那 1 秒。</summary>
    private void ShowReview(ScriptCommand script, IReadOnlyList<string> arguments)
    {
        _armed = null;
        var page = new ScriptPage { Script = script, Arguments = arguments, IsReview = true };
        Page = page;
        PageChanged();
        Announce(T("这个脚本是从网上下载的，先看一眼再运行。按回车运行，按 Esc 返回"));
        _ = ReadReviewAsync(page);
    }

    private async Task ReadReviewAsync(ScriptPage page)
    {
        var (text, problem, modified) = await Task.Run(() => ReadForReview(page.Script.Path));
        if (text is not null)
        {
            (page.Text, page.Blocked) = ScriptText.Revealed(text);
        }

        page.Problem = problem;
        page.Modified = modified;
        page.ShownAt = Environment.TickCount64;
        Log.Info($"script.review blocked={page.Blocked} problem={problem is not null}");
        if (Page == page)
        {
            PageChanged();
        }
    }

    /// <summary>读全文（线程池里）：只读显示得了的那么多；看到的和真会跑的不是同一份字时给原因（mac ScriptReading.problem）。</summary>
    private static (string? Text, string? Problem, DateTime Modified) ReadForReview(string path)
    {
        try
        {
            var modified = File.GetLastWriteTimeUtc(path);
            using var stream = File.OpenRead(path);
            var bytes = new byte[ReviewLimit + 1];
            var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            var shown = bytes.AsSpan(0, Math.Min(read, ReviewLimit));
            var text = ScriptLibrary.Decode(shown);
            return (text, read > ReviewLimit ? T("这个文件超过 {0} KB，下面只显示了开头。", ReviewLimit / 1024)
                : !ScriptLaunch.LooksUtf8(shown) && text.Contains('\uFFFD') ? T("这个文件里有认不出的字节，显示出来的和真正会跑的可能不一样。")
                : null, modified);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"script.review-read {ex.GetType().Name}");
            return (null, ErrorText.For(ex), default);
        }
    }

    /// <summary>看过了（Enter / 「运行」）：去掉下载标记，照常跑（mac approveReview）。</summary>
    public void ApproveReview()
    {
        if (Page is not { IsReview: true } page || !page.IsRunnable)
        {
            Beep();
            return;
        }

        // 看的时候文件又改了：再给看一遍，跑的只能是看过的那份字
        if (File.GetLastWriteTimeUtc(page.Script.Path) != page.Modified)
        {
            ShowReview(page.Script, page.Arguments);
            return;
        }

        Page = null;
        ScriptRunner.ClearDownloaded(page.Script.Path);
        ScriptLibrary.Refresh();
        var script = page.Script with { IsDownloaded = false };
        if (script.Mode == ScriptMode.List)
        {
            // 列表脚本：回到结果，脚本库重读完（去掉了下载标记）会重列、这下可以跑了（mac approveReview → search）
            PageChanged();
            return;
        }

        // 右键脚本不记使用（mac approveReview）
        if (!script.HasSecret && script.Finder is null)
        {
            Record(ScriptItem(script) with { Payload = null, Subtitle = string.Empty });
        }

        StartScript(script, page.Arguments);
    }

    /// <summary>不跑了（Esc / 「返回」）：回到结果。</summary>
    public void CancelReview()
    {
        if (Page is { IsReview: true })
        {
            Page = null;
            PageChanged();
        }
    }

    /// <summary>跑一条看过（或不用看）的脚本：全部输出的留在启动器里，别的收起再跑（ScriptHost 按模式交结果）。</summary>
    private void StartScript(ScriptCommand script, IReadOnlyList<string> arguments)
    {
        if (script.Mode == ScriptMode.Full)
        {
            // 启动器留着：打着密码的搜索框先清空，不清就一直看得见（mac record 的 query = ""）。先换模型的、再换框里的，
            // 两边一样就不算打了字，不会把马上要开的输出页关掉（LauncherPanel.OnSearchTextChanged）
            if (script.HasSecret)
            {
                Search(string.Empty);
                ReplaceQuery(string.Empty);
            }

            StartFull(script, arguments);
            return;
        }

        var target = OverlayHost.PasteTarget;
        Executed = true;
        HidePanel();
        ScriptHost.Run(script, arguments, target);
    }

    /// <summary>
    /// 在资源管理器右键里点了一条自己的脚本（PLAN-v69，mac runFromFinder，issue #126）。blank：在空白处点的，files 是那个文件夹（脚本不收参数、
    /// 在它里面跑）；不然选中的一个一个完整路径是参数。只认脚本文件夹里读到的、开着的那几条。还没读过的先读；下载来的先看全文；写了 confirm 的先问；
    /// 不记使用。一次选的文件可能分两批到：同一条正在读、正在问、正在跑时，后到的排着（ScriptHost.Leave），跑完接着做。
    /// </summary>
    public async void RunFromExplorer(string path, IReadOnlyList<string> files, bool blank)
    {
        if (!blank && (_explorerStarting.Contains(path) || ScriptHost.IsRunning(path)))
        {
            ScriptHost.Leave(path, files);
            return;
        }

        _explorerStarting.Add(path);
        try
        {
            await StartFromExplorer(path, files, blank);
        }
        catch (Exception ex)
        {
            Log.Warn($"script.explorer-failed {ex.GetType().Name}");
        }
        finally
        {
            _explorerStarting.Remove(path);
        }

        // 没跑起来（不在了、不处理这种文件、用户说不跑）：这会儿又到的也不跑。跑起来了的由 ScriptHost.End 接着做
        if (!ScriptHost.IsRunning(path))
        {
            ScriptHost.TakeLeft(path);
        }
    }

    /// <summary>右键菜单交来、还没跑起来的那几条（正在读脚本文件夹、正在问要不要跑）。</summary>
    private readonly HashSet<string> _explorerStarting = new(StringComparer.OrdinalIgnoreCase);

    private async Task StartFromExplorer(string path, IReadOnlyList<string> files, bool blank)
    {
        static ScriptCommand? Find(string path)
            => ScriptLibrary.FinderScripts.FirstOrDefault(script => string.Equals(script.Path, path, StringComparison.OrdinalIgnoreCase) &&
                                                                    LauncherCommandKeys.Settings.IsOn(LauncherCommandKeys.ScriptId(script)));

        if (Find(path) is null)
        {
            await ScriptWaits.AfterReading("explorer:" + path, Path.GetFileNameWithoutExtension(path), () => Find(path) is not null, () => { });
            // 等的时候又到的那一批，同一次选的：一起交
            files = files.Concat(blank ? new List<string>() : ScriptHost.TakeLeft(path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        if (Find(path) is not { } script)
        {
            return;
        }

        // 粘贴模式在右键脚本里已经换成了复制：这里的前台只留给以后要用的
        var foreground = Windows.Win32.PInvoke.GetForegroundWindow();
        // 看是不是文件夹要碰盘：在线程池里
        var folders = await Task.Run(() => files.Where(Directory.Exists).ToHashSet(StringComparer.OrdinalIgnoreCase));
        var selected = blank
            ? new List<(string Extension, bool IsFolder)>()
            : files.Select(file => (ScriptScope.ExtensionOf(file), folders.Contains(file))).ToList();
        if (!ScriptScope.Matches(script.Finder ?? Array.Empty<string>(), selected))
        {
            NoticeHost.Show(T("「{0}」不处理选中的东西", script.Title), T("它只在写明的几种文件上用"), NoticeTone.Warning);
            return;
        }

        script = script with { Directory = ScriptScope.Directory(files, folders.Contains) };
        IReadOnlyList<string> arguments = blank ? Array.Empty<string>() : files;
        if (script.IsDownloaded)
        {
            if (Page is { IsReview: true } page && page.Script.Path == script.Path && page.Script.Directory == script.Directory && !blank)
            {
                // 这一页已经开着（启动器一收起它就没了），是同一次选的第二批：一起交
                page.Arguments = page.Arguments.Union(arguments, StringComparer.OrdinalIgnoreCase).ToList();
                return;
            }

            if (OverlayHost.VisibleLauncher is null)
            {
                OverlayHost.Show(OverlayKind.Launcher);
            }

            ShowReview(script, arguments);
            return;
        }

        if (script.Confirmation is { } confirmation && !ScriptHost.IsRunning(script.Path))
        {
            // 只写了 @kitty.confirm、没写哪一句的，默认那句说的是启动器里再按一次 Enter
            var detail = confirmation != ScriptCommand.ConfirmationFor(string.Empty, script.Title) ? confirmation
                : blank ? string.Empty
                : T("选中的 {0} 项会交给它。", files.Count);
            if (!await ExplorerDialogs.AskRunAsync(script.Title, detail))
            {
                return;
            }
        }

        if (script.Mode == ScriptMode.Full)
        {
            LauncherCommandKeys.OpenAndRunFull(script, arguments);
        }
        else
        {
            ScriptHost.Run(script, arguments, foreground);
        }
    }

    /// <summary>
    /// 不经过启动器起的全部输出的脚本（快捷键、右键菜单；启动器已经叫出来了，mac startWithoutPanel）：别的全部输出的那一页还在跑就交给提示
    /// （跑完说一声带「看输出」），不停掉它；它自己还在跑时 StartFull 会说「还在运行」，不动眼前那一页。
    /// </summary>
    public void RunFull(ScriptCommand script, IReadOnlyList<string> arguments)
    {
        if (Page is { IsReview: false, IsRunning: true } current && !string.Equals(current.Script.Path, script.Path, StringComparison.OrdinalIgnoreCase))
        {
            DetachPage();
        }

        StartFull(script, arguments);
    }

    /// <summary>全部输出（mac startFull）：列表换成输出那一页，边跑边把写到现在的放上去；Ctrl+R 重跑也走这里。</summary>
    private void StartFull(ScriptCommand script, IReadOnlyList<string> arguments)
    {
        if (ScriptHost.Begin(script) is not { } stop)
        {
            return;
        }

        var page = new ScriptPage { Script = script, Arguments = arguments, IsReview = false, IsRunning = true, Stop = stop };
        Page = page;
        PageChanged();
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        var pending = false;
        void Live(string piece) => queue?.TryEnqueue(() =>
        {
            page.Raw.Append(piece);
            // 最多 0.1 s 重画一次（边跑边来的输出可能很碎）
            if (!pending && Page == page)
            {
                pending = true;
                var timer = queue.CreateTimer();
                timer.Interval = TimeSpan.FromMilliseconds(100);
                timer.IsRepeating = false;
                timer.Tick += (sender, _) =>
                {
                    sender.Stop();
                    pending = false;
                    if (Page == page)
                    {
                        PageChanged();
                    }
                };
                timer.Start();
            }
        });

        _ = RunFullAsync(page, Live);
    }

    private async Task RunFullAsync(ScriptPage page, Action<string> live)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        ScriptRunner.Outcome outcome;
        try
        {
            outcome = await ScriptRunner.RunAsync(page.Script, page.Arguments, page.Stop!.Token, live);
        }
        finally
        {
            ScriptHost.End(page.Script);
        }

        Log.Info($"script.run end={outcome.End} code={outcome.ExitCode} ms={watch.ElapsedMilliseconds} mode={page.Script.Mode}");
        page.IsRunning = false;
        page.Stop = null;
        page.Failure = ScriptHost.Failure(outcome, page.Script);
        page.Raw.Clear();
        page.Raw.Append(FullText(outcome));

        if (_detachedPages.Remove(page))
        {
            // 跑着时启动器收起了：右下角说结果；从提示上点「停止」的说停了（同别的模式）
            if (outcome.End == ScriptRunner.End.Stopped)
            {
                NoticeHost.Show(T("「{0}」停了", page.Script.Title), page.Failure ?? string.Empty, NoticeTone.Normal);
            }
            else
            {
                NoticeHost.Show(page.Failure is null ? T("「{0}」运行完了", page.Script.Title) : T("「{0}」没成", page.Script.Title),
                    page.Failure ?? ScriptText.LastLine(outcome.Output) ?? string.Empty,
                    page.Failure is null ? NoticeTone.Success : NoticeTone.Error, ScriptHost.ViewOutput(outcome, page.Script, page.Arguments));
            }

            return;
        }

        if (Page == page)
        {
            page.ShownAt = Environment.TickCount64;
            PageChanged();
            Announce(page.Failure ?? T("「{0}」运行完了", page.Script.Title));
        }
    }

    /// <summary>输出那一页是这一次的全部：没跑成时接上错误输出（mac outputPage）。</summary>
    private static string FullText(ScriptRunner.Outcome outcome)
    {
        if (outcome.Succeeded || ScriptText.Payload(outcome.Error).Length == 0)
        {
            return outcome.Output;
        }

        var text = outcome.Output.TrimEnd('\n', '\r');
        return text + (text.Length == 0 ? string.Empty : "\n\n") + outcome.Error;
    }

    /// <summary>跑完的一次做成一页（提示上的「看输出」用，mac outputPage）。</summary>
    public static ScriptPage OutputPage(ScriptRunner.Outcome outcome, ScriptCommand script, IReadOnlyList<string> arguments)
    {
        var page = new ScriptPage { Script = script, Arguments = arguments, IsReview = false, Failure = ScriptHost.Failure(outcome, script) };
        page.Raw.Append(FullText(outcome));
        return page;
    }

    /// <summary>
    /// 提示上的「看输出」：叫出启动器，原地显示那一次的全部输出（同全部输出那一页：Enter 粘贴、Ctrl+C 复制、Esc 回到结果）。只留着最近一次的。
    /// 眼前有别的输出页就换掉，还在跑的停掉（同 Esc）。
    /// </summary>
    public static void ShowOutput(ScriptPage page)
    {
        if (Instance is not { } model || LastOutput != page)
        {
            NoticeHost.Show(T("那次的输出没留着"), T("只留最近一次的输出"), NoticeTone.Normal);
            return;
        }

        if (!Features.IsOn(Feature.Launcher))
        {
            return;
        }

        model.CloseOutput();
        if (OverlayHost.VisibleLauncher is null)
        {
            OverlayHost.Show(OverlayKind.Launcher);
        }

        model._armed = null;
        model.Page = page;
        model.PageChanged();
    }

    /// <summary>输出那一页的 Ctrl+R：同样的参数再跑一次（按脚本现在的样子；还在跑的、写了 confirm 的、已经不在了的不跑）。</summary>
    public void RerunOutput()
    {
        if (Page is not { IsReview: false, IsRunning: false } page || page.Script.Confirmation is not null)
        {
            Beep();
            return;
        }

        if (Scripts.Concat(ScriptLibrary.FinderScripts.Where(script => LauncherCommandKeys.Settings.IsOn(LauncherCommandKeys.ScriptId(script))))
                .FirstOrDefault(script => string.Equals(script.Path, page.Script.Path, StringComparison.OrdinalIgnoreCase)) is not { IsDownloaded: false } script)
        {
            NoticeHost.Show(T("「{0}」不在了", page.Script.Title), T("脚本被删掉、关掉或者换过了"), NoticeTone.Normal);
            Beep();
            return;
        }

        // 右键脚本：还在原来那个文件夹里跑
        StartFull(script with { Directory = page.Script.Directory }, page.Arguments);
    }

    /// <summary>这一页能不能 Ctrl+R（底栏的「重跑」跟着它）。</summary>
    public bool CanRerunOutput => Page is { IsReview: false, IsRunning: false } page && page.Script.Confirmation is null;

    /// <summary>输出那一页的 Esc：回到结果，还在跑就停掉。</summary>
    public void CloseOutput()
    {
        if (Page is not { IsReview: false } page)
        {
            return;
        }

        page.Stop?.Cancel();
        Page = null;
        PageChanged();
    }

    /// <summary>输出那一页的 Enter：把全部输出粘贴到原来的程序（同计算结果的粘贴，记进剪贴板历史）。</summary>
    public void PasteOutput()
    {
        if (Page is not { IsReview: false, IsRunning: false } page || page.Payload.Length == 0)
        {
            Beep();
            return;
        }

        Page = null;
        Paste(page.Payload);
    }

    /// <summary>输出那一页的 Ctrl+C：全部复制（记进剪贴板历史），收起，右下角说一声。</summary>
    public void CopyOutput()
    {
        if (Page is not { IsReview: false, IsRunning: false } page || page.Payload.Length == 0)
        {
            Beep();
            return;
        }

        var text = page.Payload;
        Page = null;
        if (ClipboardWriter.WriteText(text))
        {
            ClipboardService.Instance?.MarkOwnWrite();
            ClipboardService.Instance?.Store.RecordOwnText(text);
        }

        Close();
        NoticeHost.Show(T("已复制「{0}」的输出", page.Script.Title), LauncherText.FirstLine(text), NoticeTone.Success);
    }

    /// <summary>收起时：看全文的不留；全部输出还在跑的接着跑，右下角挂「正在运行」带「停止」（mac detach）。</summary>
    private void DetachPage()
    {
        if (Page is not { } page)
        {
            return;
        }

        Page = null;
        if (page is { IsReview: false, IsRunning: true, Stop: { } stop })
        {
            _detachedPages.Add(page);
            NoticeHost.Show(T("正在运行「{0}」", page.Script.Title), string.Empty, NoticeTone.Normal, new NoticeAction(T("停止"), stop.Cancel));
        }
    }
}
