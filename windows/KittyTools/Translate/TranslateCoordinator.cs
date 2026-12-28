// 翻译会话（照 mac TranslateCoordinator，PLAN-v9-translate 8a）：一段原文 → 预处理（去首尾空白、换行统一成 \n；开着「把同一段里的
// 换行接起来」就接）→ 检测语种、解析源 / 目标 → 所有启用的服务并行翻译（大模型逐字流式）。新会话取消旧会话的全部请求；单张卡可单独重试。
// 按列表顺序第一个翻成功的服务（主结果，TranslateSession.Primary）定下来时写历史、按设置自动复制一次：排在前面的出错了就往后取，
// 前面的还在跑就先等。截断的不算完成。被取消的请求一个字都不再写回卡片（每次跑一个号，旧号写不进新卡）。
// 替换原文只给划词来的会话（Replace）；静默的「划词翻译并替换」走 TranslateOnceAsync（只用第一个启用的服务、不开浮窗）。
// 流式的片段合并成 33 ms 刷一次窗口（REVIEW R45）；换状态（出完、出错、重试）照旧当场刷。
// 折叠着的服务不自动翻译（PLAN-v22，同 mac）：开会话时它们是「没翻」的卡（Idle）、不发请求，点开（Expand）才翻当前原文；
// 点开后才翻的卡不当主结果（不写历史、不自动复制），静默替换和截图翻译盖回先用没折叠的服务（ReplaceServices）。
// 短时缓存（PLAN-v29 T1，照 mac 76d734ce，issue #70；Core TranslateCache）：同一个服务（整份非密钥配置）、同一次请求 5 分钟内再翻，
// 卡片当场是上次完整翻好的结果；卡片「重新翻译」、Ctrl+R 绕过并覆盖；静默替换、截图盖回不查不存；锁屏、清空翻译历史后不命中。
// 错误卡「换一个免费服务」（PLAN-v29 T4，mac 003b3778 D2）：FreeFallback 挑哪一家、UseFreeService 加上并打开、当场翻这次的原文。
// 增量翻译（PLAN-v60 §1，规则在 Core TranslateAppend）：Incremental 开着时浮窗的各个入口走 Append，新文字接在原文后面，每张卡只翻还没翻的
// 那一截（Covered 往后），译文接在自己翻好的（Settled）后面；翻历史、自动复制、收藏都认整篇。平时一张卡就是「从 0 翻到底」的一截，走的是同一条路。
// ponytail: 读流、解析 JSON 还在 UI 线程上（每段很小）；量出来还卡再挪进线程池，只把累积好的字交回来。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using Windows.Win32.Foundation;

namespace KittyTools;

/// <summary>
/// 截图翻译交给浮窗的那块图（PLAN-v41 R210）：选区连标注合成的 BGRA（和冻结帧 1:1）、它在屏幕上的位置（物理像素）、那块屏每 DIP 几个像素。
/// </summary>
internal sealed record TranslateOverlayShot(byte[] Bgra, int Width, int Height, PixelBounds Bounds, double Scale);

internal sealed class TranslateCard
{
    public required TranslateServiceConfig Service { get; init; }

    public CardState State { get; set; } = CardState.Waiting;

    /// <summary>到目前为止的译文；出错时只剩前面几段翻好的（Settled），没有就是空的（只显示错误行）。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>翻好的那几截译文（增量翻译，PLAN-v60 §1）；正在翻的那一截不在里面。</summary>
    public string Settled { get; set; } = string.Empty;

    /// <summary>翻到了这次原文（RequestText）的第几个字；往后的是还没翻的那一截。</summary>
    public int Covered { get; set; }

    /// <summary>有一截的译文被截断了（半截照样留着）：全翻完时整张卡是 Truncated。</summary>
    public bool Cut { get; set; }

    /// <summary>译文是几截接起来的：截断的说明要说「有一段」，新的一截来了滚到底。</summary>
    public bool Joined { get; set; }

    /// <summary>从头翻：翻好的都不要了。</summary>
    public void Restart()
    {
        Settled = string.Empty;
        Covered = 0;
        Cut = false;
        Joined = false;
    }

    /// <summary>生成中、还没有正文：模型在思考（卡片上「思考中」）。</summary>
    public bool Thinking => State == CardState.Running && Text.Length == 0;

    public TranslateError? Error { get; set; }

    /// <summary>折叠着、点开后才翻的：不当主结果（点开一张卡不该换掉剪贴板、再写一条历史，PLAN-v22 D5）。</summary>
    public bool Opened { get; set; }

    /// <summary>这一张是讲解（PLAN-v26 T3）：同单词卡——不自动复制、没有替换原文、喇叭只读第一行。</summary>
    public bool Explained { get; set; }
}

/// <summary>划词来的会话：取到的原文（不去首尾空白，替换时照它补回）、取词时的前台窗口和它的进程（粘之前核对）。</summary>
internal sealed record ReplaceTarget(string Text, HWND Window, uint ProcessId);

internal sealed class TranslateCoordinator
{
    /// <summary>复制后卡上的对勾留多久（mac Style.copiedHold）。</summary>
    public static readonly TimeSpan CopiedHold = TimeSpan.FromSeconds(1.2);

    /// <summary>
    /// 短时缓存（PLAN-v29 T1）和它是在第几次清空翻译历史之后存的（清空过就整个作废）。只有一扇浮窗，静态的好让锁屏时清（ShellRuntime）；
    /// 只在 UI 线程上读写。
    /// </summary>
    private static readonly TranslateCache Cache = new();
    private static int _cacheClears;

    private readonly List<TranslateCard> _cards = new();
    private readonly Dictionary<string, (int Run, CancellationTokenSource Cts)> _runs = new();
    private int _runCounter;
    private TranslateRequest? _request;

    /// <summary>复制即译带来的原文（去首尾空白）：没改过就不自动复制（免得盖掉刚复制的原文）；别的入口开会话时清掉。</summary>
    private string? _copiedSource;

    /// <summary>这次会话已经按哪个服务写过历史 / 自动复制过：主结果定下来时只做一次。</summary>
    private string? _recordedPrimary;

    /// <summary>这次会话自己写进翻译历史的那一条：接上新的一段后换成整篇，不另记一条（会话之前就有的不动，是 null）。</summary>
    private string? _entry;

    private int _copyTick;

    /// <summary>流式片段的刷新合并成一拍（33 ms，一次性的计时器）：以前每来一段就把所有卡片、窗口高度重算一遍。</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _streamTimer;

    public event Action? Changed;

    /// <summary>复制了一张卡（服务 id）：卡上换对勾、整张卡闪一下。</summary>
    public event Action<string>? Copied;

    /// <summary>给读屏的播报（焦点一直在原文框，卡上的对勾、星标读屏看不到）。</summary>
    public event Action<string>? Announce;

    public IReadOnlyList<TranslateCard> Cards => _cards;

    /// <summary>流式片段来了：33 ms 之内再来的并进同一拍，拍子到了用当时最新的字刷一次。没有 UI 线程（单测）就当场刷。</summary>
    private void ChangedSoon()
    {
        if (_streamTimer is null)
        {
            if (Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is not { } queue)
            {
                Changed?.Invoke();
                return;
            }

            _streamTimer = queue.CreateTimer();
            _streamTimer.Interval = TimeSpan.FromMilliseconds(33);
            _streamTimer.IsRepeating = false;
            _streamTimer.Tick += (_, _) => Changed?.Invoke();
        }

        if (!_streamTimer.IsRunning)
        {
            _streamTimer.Start();
        }
    }

    public string SourceText { get; private set; } = string.Empty;

    /// <summary>「增量翻译」亮着（PLAN-v60 §1）：只在内存里，按 Esc 关掉浮窗就灭（TranslateWindow.Hide），重启后是关的。</summary>
    public bool Incremental { get; set; }

    /// <summary>
    /// 浮窗收着：增量翻译开着时收起不停请求，这期间翻完的照常写历史，但不自动复制——用户在别处干活、或正要划下一段
    /// （取词要备份、还原剪贴板），不能这时候换掉剪贴板。
    /// </summary>
    public bool Hidden { get; set; }

    /// <summary>划词没取到文字、当输入翻译打开的：原文框占位换成「没取到选中的文字…」，开始输入就恢复。</summary>
    public bool MissedSelection { get; private set; }

    /// <summary>最近一次翻译的原文（去首尾空白）；复制即译拿它去重。</summary>
    public string? TranslatedSource { get; private set; }

    /// <summary>本地检测出的原文语种（偏向第一 / 第二语言；纯数字等认不出时为 null）。</summary>
    public Lang? Detected { get; private set; }

    /// <summary>实际译成的语言。</summary>
    public Lang? Target { get; private set; }

    /// <summary>这次用的固定源语言（null = 自动检测）；方向标签按这次的值，不看浮窗上此刻的选择。</summary>
    public Lang? FixedSource { get; private set; }

    /// <summary>选的固定目标正好是原文语言、这次改按「自动」译了：记下原来选的目标（「原文已是 X，改译成 Y」）。</summary>
    public Lang? AbandonedTarget { get; private set; }

    public ReplaceTarget? Replace { get; private set; }

    /// <summary>
    /// 这次原文来自截图翻译、知道选区在哪（截图翻译、截图工具栏的「翻译」；PLAN-v41 R210，mac bbf72a35 可发现性 H1）：原文那一排多一颗
    /// 「盖回原图」，点了把译文盖回这张图、钉在框选的原处。别的来源开始翻译、清空、浮窗收起时清掉（整块选区的像素，不一直留着）。
    /// </summary>
    public TranslateOverlayShot? OverlayShot { get; set; }

    /// <summary>
    /// 这次的原文不是单词、启用的服务却都只能查词（有道词典）：一张卡都没开，结果区说「启用的服务只能查单词」、带「打开翻译设置」，
    /// 不当成还没开始翻译（PLAN-v41，mac TranslateCoordinator.onlyDictionaries，第五轮体检 U8）。
    /// </summary>
    public bool OnlyDictionaries { get; private set; }

    /// <summary>刚被复制的卡（Ctrl+1–9、卡上的复制、自动复制），卡上短暂显示对勾。</summary>
    public string? CopiedCard { get; private set; }

    /// <summary>结果区的提示（原文太长这类）；有它就不画卡片。</summary>
    public string? Notice { get; private set; }

    /// <summary>这次原文是单个词、大模型按词典格式回答（结果是释义：不自动复制、不给「替换原文」）。</summary>
    public bool IsWordLookup { get; private set; }

    /// <summary>浮窗收着时在设置里换了第一 / 第二语言：卡片还是旧语言的，下次 ResumeInput 照新语言重译。</summary>
    public bool LanguageChanged { get; set; }

    public bool IsRunning => _cards.Any(card => card.State is CardState.Waiting or CardState.Running);

    /// <summary>原文改过还没重新翻译：原文框右下角出「翻译 ↩」。</summary>
    public bool NeedsTranslate => TranslateSession.IsEdited(SourceText, TranslatedSource);

    /// <summary>
    /// 主结果：按列表顺序第一个翻成功的卡（写历史、自动复制、收藏、替换原文都认它）。没翻的折叠卡不挡着等，
    /// 点开后才翻的也不认（PLAN-v22 D5）。
    /// </summary>
    public TranslateCard? Primary
    {
        get
        {
            // 词典类服务给的是释义，不是译文（PLAN-v14 V4）
            var index = TranslateSession.Primary(
                _cards.Select(card => (card.State, card.Text, TranslateKinds.IsDictionary(card.Service.Kind) || card.Opened)).ToList());
            return index >= 0 ? _cards[index] : null;
        }
    }

    /// <summary>这次翻译的原文（预处理后的）；没开会话是 null。卡片的读音行拿它当要念的词。</summary>
    public string? RequestText => _request?.Text;

    /// <summary>这次检测出 / 固定的源语言（读音行、原文框喇叭判断是不是英文词）。</summary>
    public Lang? SourceLanguage => FixedSource ?? Detected;

    /// <summary>这次翻译收藏了没有（星标）。</summary>
    public bool IsFavorite
        => _request is { } request && TranslationHistory.Instance is { } history &&
           (history.IsFavorite(request.Text, request.To.Code()) ||
            // 收藏过、又接上了一段还没翻完：历史里那条还是上一次的样子
            (Incremental && _entry is { } entry && history.IsFavorite(entry)));

    /// <summary>替换原文这时能不能用：划词来的、主结果出来了、不是查词。</summary>
    public bool CanReplace => Replace is not null && !IsWordLookup && Primary is { Explained: false };

    public void SetSource(string text)
    {
        SourceText = text;
        if (text.Length > 0)
        {
            MissedSelection = false;
        }

        Changed?.Invoke();
    }

    /// <summary>清空上一次的内容等输入（划词没取到文字、浮窗里的「清空」）。输入翻译热键不走这里（保留上次的，见 ResumeInput）。</summary>
    public void BeginInput(bool missedSelection = false)
    {
        Cancel();
        SourceText = string.Empty;
        MissedSelection = missedSelection;
        TranslatedSource = null;
        Replace = null;
        OverlayShot = null;
        OnlyDictionaries = false;
        _copiedSource = null;
        _entry = null;
        _request = null;
        _cards.Clear();
        IsWordLookup = false;
        Detected = null;
        Target = null;
        FixedSource = null;
        AbandonedTarget = null;
        Notice = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// 输入翻译再打开浮窗：保留上次的原文和结果（调用方把原文全选）；上次收起时被中断的卡重新跑——折叠着的不跑、
    /// 回到「没翻」，点开再翻（PLAN-v22 D4）。收着时换过语言的整个重译。
    /// </summary>
    public void ResumeInput()
    {
        Notice = null;
        MissedSelection = false;
        if (LanguageChanged && SourceText.Trim().Length > 0)
        {
            Start();
            return;
        }

        var collapsed = CollapsedIds();
        foreach (var card in _cards.ToList())
        {
            var next = TranslateSession.ResumeState(
                card.State, card.Error == TranslateError.Interrupted, collapsed.Contains(card.Service.Id));
            if (next == CardState.Idle)
            {
                Fold(card);
            }
            else if (next is not null)
            {
                _ = RunAsync(card);
            }
        }

        Changed?.Invoke();
    }

    /// <summary>折叠着的卡回到「没翻」：翻好的那几段记着（Settled），点开时只翻后面的。</summary>
    private static void Fold(TranslateCard card)
    {
        card.State = CardState.Idle;
        card.Text = string.Empty;
        card.Error = null;
        card.Opened = false;
    }

    /// <summary>点开一张没翻的折叠卡：现在才翻当前原文（这张卡记成「点开后才翻的」，不当主结果）；翻过 / 在翻的不动（D2）。</summary>
    public void Expand(string serviceId)
    {
        if (_cards.FirstOrDefault(card => card.Service.Id == serviceId) is not { } card ||
            !TranslateSession.ExpandRuns(card.State))
        {
            return;
        }

        card.Opened = true;
        Retry(serviceId, fresh: false);
    }

    /// <summary>浮窗里折叠着的服务（按服务 id 记住、跨重启；同步也带着）。</summary>
    private static HashSet<string> CollapsedIds() => new(SettingsService.Current.TranslateCollapsedServices ?? new List<string>());

    /// <summary>开新会话。replace：划词来的（浮窗里给「替换原文」）；fromCopy：复制即译带来的（不自动复制）。</summary>
    public void Translate(string text, ReplaceTarget? replace = null, bool fromCopy = false)
    {
        SourceText = text;
        Replace = replace;
        // 截图翻译在这之后另设（TranslateHost.ShowRecognized）
        OverlayShot = null;
        _copiedSource = fromCopy ? text.Trim() : null;
        _entry = null;
        Start();
    }

    /// <summary>
    /// 增量翻译（PLAN-v60 §1）：新来的一段接在原文后面、只翻新的；接不上去只翻新的那几种（原文框空着、改过没翻、前面是查词或讲解）
    /// 整篇重翻。返回怎么办了：同一段连着来两次、接上就太长的，什么都不动（浮窗自己说）。
    /// </summary>
    public AppendStep Append(string text, bool fromCopy = false)
    {
        var step = TranslateAppend.Plan(SourceText, text, TranslatedSource, Continues, CopyTranslateRules.MaxSourceBytes);
        Log.Info($"translate.append step={step} chars={text.Length} cards={_cards.Count}");
        if (step is AppendStep.Repeat or AppendStep.TooLong)
        {
            return step;
        }

        SourceText = TranslateAppend.Source(SourceText, text);
        // 替换、盖回只管得了一段原文：接过以后都不给
        Replace = null;
        OverlayShot = null;
        _copiedSource = fromCopy ? SourceText : null;
        if (step == AppendStep.Restart || _request is not { } request)
        {
            Start();
            return step;
        }

        TranslatedSource = SourceText;
        MissedSelection = false;
        _request = request with { Text = TranslateAppend.Join(request.Text, Preprocess(text, SettingsService.Current.TranslateJoinLines)) };
        _recordedPrimary = null;
        var waiting = AlignCards();
        Changed?.Invoke();
        foreach (var card in waiting)
        {
            _ = RunAsync(card);
        }

        return step;
    }

    /// <summary>前面那次翻的能接着用：翻过、出的是译文（不是查词、讲解、词典的释义），语言没在收着时换过。</summary>
    private bool Continues => _request is not null && Notice is null && !IsWordLookup && !LanguageChanged && _cards.Count > 0 &&
                              _cards.All(card => !card.Explained && !TranslateKinds.IsDictionary(card.Service.Kind));

    /// <summary>
    /// 接上一段之后，卡片照设置里现在的服务对一遍：关掉的收走、新开的补上（从头翻整篇）、折叠着的停下来记着、同步换过配置的换成新的那份。
    /// 返回要跑的；正在翻的不用动，翻完手头这一截自己接着翻后面的（RunAsync）。
    /// </summary>
    private List<TranslateCard> AlignCards()
    {
        var waiting = new List<TranslateCard>();
        if (TranslateServiceStore.Instance is not { } store)
        {
            return waiting;
        }

        var collapsed = CollapsedIds();
        var cards = new List<TranslateCard>();
        foreach (var service in store.Enabled.Where(service => TranslateKinds.IsRunnable(service.Kind) && !TranslateKinds.IsDictionary(service.Kind)))
        {
            var old = _cards.FirstOrDefault(card => card.Service.Id == service.Id);
            var card = old is not null && ReferenceEquals(old.Service, service) ? old : Renewed(old, service);
            cards.Add(card);
            if (collapsed.Contains(service.Id))
            {
                StopRun(service.Id);
                Fold(card);
            }
            else if (!ReferenceEquals(card, old) || !_runs.ContainsKey(service.Id))
            {
                // 先都标成在翻：不然排在前面的一出错，后面还没开跑的那张拿着上一段的「完成」当了主结果
                card.State = card.Settled.Length > 0 ? CardState.Running : CardState.Waiting;
                card.Text = card.Settled;
                card.Error = null;
                card.Opened = false;
                waiting.Add(card);
            }
        }

        foreach (var gone in _cards.Where(card => cards.All(kept => kept.Service.Id != card.Service.Id)))
        {
            StopRun(gone.Service.Id);
        }

        _cards.Clear();
        _cards.AddRange(cards);
        return waiting;
    }

    /// <summary>同一个服务换了一份配置：新的卡接着旧卡翻好的往下翻。</summary>
    private static TranslateCard Renewed(TranslateCard? old, TranslateServiceConfig service) => new()
    {
        Service = service,
        Opened = old?.Opened ?? false,
        Settled = old?.Settled ?? string.Empty,
        Covered = old?.Covered ?? 0,
        Cut = old?.Cut ?? false,
        Joined = old?.Joined ?? false,
    };

    /// <summary>停掉这个服务正在跑的那次（没有就不管）；卡片的状态由调用方改。</summary>
    private void StopRun(string id)
    {
        if (_runs.Remove(id, out var running))
        {
            running.Cts.Cancel();
            running.Cts.Dispose();
        }
    }

    /// <summary>用当前原文开新会话（Enter、Ctrl+R、换了语言）。fresh：绕过短时缓存、用新结果覆盖（Ctrl+R，PLAN-v29 T1）。</summary>
    public void Start(bool fresh = false)
    {
        LanguageChanged = false;
        Cancel();
        if (!Incremental)
        {
            _entry = null;
        }

        Notice = null;
        MissedSelection = false;
        TranslatedSource = SourceText.Trim();
        var text = Preprocess(SourceText, SettingsService.Current.TranslateJoinLines);
        if (text.Length == 0)
        {
            Changed?.Invoke();
            return;
        }

        if (System.Text.Encoding.UTF8.GetByteCount(text) > CopyTranslateRules.MaxSourceBytes)
        {
            Notice = T("原文太长（上限 32 KB），请分段翻译");
            _cards.Clear();
            Changed?.Invoke();
            return;
        }

        // 增量翻译开着时单个词也照译文翻：后面还要接，词典格式的释义接不起来
        var plan = PlanFor(text, wordMode: !Incremental);
        Detected = plan.Detected;
        FixedSource = plan.FixedSource;
        Target = plan.Request.To;
        AbandonedTarget = plan.AbandonedTarget;
        _request = plan.Request;
        IsWordLookup = plan.Request.IsWord;
        _recordedPrimary = null;
        _cards.Clear();
        OnlyDictionaries = false;
        var lookup = !Incremental && (WordLookup.IsWord(text) || WordLookup.IsPhrase(text));
        if (TranslateServiceStore.Instance is { } store)
        {
            // 系统翻译、不认识的种类不开卡（V2、V3）；词典类服务只查单词和短语（V4）；折叠着的不自动翻译，点开再翻（PLAN-v22）
            var collapsed = CollapsedIds();
            _cards.AddRange(store.Enabled
                .Where(service => TranslateKinds.IsRunnable(service.Kind) && (lookup || !TranslateKinds.IsDictionary(service.Kind)))
                .Select(service => new TranslateCard
                {
                    Service = service,
                    State = TranslateSession.StartState(collapsed.Contains(service.Id)),
                }));
            OnlyDictionaries = _cards.Count == 0 &&
                               store.Enabled.Any(service => TranslateKinds.IsRunnable(service.Kind) && TranslateKinds.IsDictionary(service.Kind));
        }

        Log.Info($"translate.start chars={text.Length} from={Detected?.Code() ?? "?"} to={plan.Request.To.Code()} services={_cards.Count} " +
                 $"collapsed={_cards.Count(card => card.State == CardState.Idle)} lookup={lookup} fresh={fresh}");
        Changed?.Invoke();
        foreach (var card in _cards.Where(card => card.State != CardState.Idle).ToList())
        {
            _ = RunAsync(card, fresh);
        }
    }

    /// <summary>
    /// 重试用设置里现在的那份配置（第四轮体检 E20）：删掉或关掉了的服务，卡片收掉；同步换过服务列表的
    /// （卡上还是旧的那个对象），换成新的那份再跑。fresh：卡片上的「重新翻译」、错误卡的「重试」绕过短时缓存（PLAN-v29 T1，同 mac 默认 true）；
    /// 点开折叠卡传 false。翻完了的从头翻；没翻完的（增量翻译断在某一段）只接着翻后面的，前面翻好的不动。
    /// </summary>
    public void Retry(string serviceId, bool fresh = true)
    {
        var index = _cards.FindIndex(card => card.Service.Id == serviceId);
        if (index < 0)
        {
            return;
        }

        if (TranslateServiceStore.Instance?.Find(serviceId) is not { Enabled: true } current)
        {
            StopRun(serviceId);
            _cards.RemoveAt(index);
            Changed?.Invoke();
            return;
        }

        if (!ReferenceEquals(_cards[index].Service, current))
        {
            _cards[index] = Renewed(_cards[index], current);
        }

        if (_request is { } request && TranslateAppend.RetriesWhole(request.Text, _cards[index].Covered))
        {
            _cards[index].Restart();
        }

        _ = RunAsync(_cards[index], fresh);
    }

    /// <summary>锁屏时清空短时缓存（ShellRuntime；退出时内存自然没了，清空翻译历史在 RunAsync 里认出来）。</summary>
    public static void ForgetCache() => Cache.Clear();

    /// <summary>
    /// 错误卡上的「换一个免费服务」换成哪一种（PLAN-v29 T4，TranslateSession.FreeFallback）：null = 不给按钮。配置类、断网（TranslateError.Offline）、
    /// 被中断的不给；「只开了一家」只数能整句翻的（有道词典只查词、系统翻译这台跑不了，不数）。
    /// </summary>
    public static string? FreeFallback(TranslateCard card)
    {
        if (card.State != CardState.Failed || card.Error is not { } error || TranslateServiceStore.Instance is not { } store)
        {
            return null;
        }

        var switchable = error.Kind != TranslateErrorKind.Config && error != TranslateError.Offline && error != TranslateError.Interrupted;
        return TranslateSession.FreeFallback(card.Service.Id, card.Service.Kind, switchable,
            store.Services.Select(service => (service.Id, service.Kind,
                service.Enabled && TranslateKinds.IsRunnable(service.Kind) && !TranslateKinds.IsDictionary(service.Kind))).ToList(),
            () => store.Find(TranslateKinds.Microsoft) is { } microsoft && store.Secret(microsoft) is not null);
    }

    /// <summary>
    /// 点了「换一个免费服务」：加上这一种（排在列表末尾；已在列表里就原地打开）、当场翻这次的原文（只开它这一张新卡）；出错的那家照旧启用。
    /// </summary>
    public void UseFreeService(string kind)
    {
        if (TranslateServiceStore.Instance is not { } store)
        {
            return;
        }

        var service = store.AddBuiltin(kind);
        service.Enabled = true;
        store.Save();
        Log.Info($"translate.use-free kind={kind}");
        if (_request is null || _cards.Any(card => card.Service.Id == service.Id))
        {
            Changed?.Invoke();
            return;
        }

        var added = new TranslateCard { Service = service };
        _cards.Add(added);
        _ = RunAsync(added);
    }

    /// <summary>停掉还在跑的服务，没出完的卡标成中断（不然隐藏的浮窗里骨架、彗星、光标停不下来）。</summary>
    public void Cancel()
    {
        foreach (var (_, cts) in _runs.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }

        _runs.Clear();
        foreach (var card in _cards.Where(card => card.State is CardState.Waiting or CardState.Running))
        {
            card.State = CardState.Failed;
            card.Error = TranslateError.Interrupted;
            card.Text = card.Settled;
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Ctrl+1–9 / 卡上的复制 / 自动复制：复制这张卡当前的译文（流式中也能复制已出来的部分）；返回是否复制了（没有字时调用方出提示音）。
    /// announces：播报「已复制译文」；自动复制不播，免得打断朗读。
    /// </summary>
    public bool CopyCard(string id, bool announces = true)
    {
        if (_cards.FirstOrDefault(card => card.Service.Id == id) is not { Text.Length: > 0 } card)
        {
            return false;
        }

        if (!ClipboardWriter.WriteText(card.Text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着"), NoticeTone.Error);
            return true;
        }

        // 译文是本 App 给出的新文字：同时记进剪贴板历史。
        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(card.Text);
        CopiedCard = id;
        if (announces)
        {
            Announce?.Invoke(T("已复制译文"));
        }

        var tick = ++_copyTick;
        Copied?.Invoke(id);
        _ = ClearCopiedAsync(tick);
        return true;
    }

    /// <summary>Ctrl+D / 星标：收藏或取消这次翻译（主结果定下来后才能收藏）；返回是否做了。关着历史时取消收藏 = 删掉这条。</summary>
    public bool ToggleFavorite()
    {
        if (_request is not { } request || Primary is not { } primary || TranslationHistory.Instance is not { } history)
        {
            return false;
        }

        var favorite = !IsFavorite;
        if (!favorite && !SettingsService.Current.TranslateHistoryEnabled)
        {
            history.Remove(request.Text, request.To.Code());
        }
        else
        {
            _entry = history.SetFavorite(request.Text, request.From?.Code(), request.To.Code(), primary.Text, primary.Service.Name, favorite) ?? _entry;
        }

        Announce?.Invoke(favorite ? T("已收藏") : T("已取消收藏"));
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// 静默替换（划词翻译并替换）：不开浮窗、不动当前会话，按顺序用启用的服务（没折叠的先试）、等完整结果；记历史（开着的话）。
    /// 一个服务失败就试下一个（第四轮体检 U14，同 mac）；取消、截断不换（截断的半截不该悄悄换成别家的全文）。
    /// 不接行、不用单词模式：要替换回去的是译文、段落得保住。
    /// </summary>
    public static async Task<string> TranslateOnceAsync(string source, CancellationToken cancellationToken)
    {
        var text = Preprocess(source, joinLines: false);
        if (text.Length == 0 || System.Text.Encoding.UTF8.GetByteCount(text) > CopyTranslateRules.MaxSourceBytes)
        {
            throw new TranslateError(T("原文为空或太长"));
        }

        var services = ReplaceServices();
        if (services.Count == 0)
        {
            throw TranslateError.Config(T("没有启用的翻译服务"));
        }

        var request = PlanFor(text, wordMode: false).Request;
        Exception? failure = null;
        foreach (var service in services)
        {
            try
            {
                var latest = string.Empty;
                await foreach (var piece in TranslateServiceStore.Translate(service, request, cancellationToken)
                                   .WithCancellation(cancellationToken))
                {
                    latest = piece;
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (latest.Length == 0)
                {
                    throw TranslateError.EmptyResult;
                }

                var settings = SettingsService.Current;
                if (settings.TranslateHistoryEnabled)
                {
                    TranslationHistory.Instance?.Add(
                        request.Text, request.From?.Code(), request.To.Code(), latest, service.Name, settings.TranslateHistoryLimit);
                }

                return latest;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && !ReferenceEquals(ex, TranslateError.Truncated))
            {
                Log.Info($"translate.replace-next kind={service.Kind} error={(ex as TranslateError)?.Kind.ToString() ?? ex.GetType().Name}");
                failure = ex;
            }
        }

        throw failure!;
    }

    /// <summary>
    /// 不开浮窗的两条路（静默替换、截图翻译盖回）按这个顺序试服务：没折叠的在前、折叠的垫底（PLAN-v22 D6：排第一的贵模型折叠了
    /// 也不先用它）。词典类服务不进来；系统翻译、不认识的种类不跑。
    /// </summary>
    internal static List<TranslateServiceConfig> ReplaceServices()
        => TranslateSession.Ordered(
            TranslateServiceStore.Instance?.Enabled
                .Where(service => TranslateKinds.IsRunnable(service.Kind) && !TranslateKinds.IsDictionary(service.Kind))
            ?? Enumerable.Empty<TranslateServiceConfig>(),
            service => service.Id,
            CollapsedIds());

    /// <summary>UI 截图自检（--ui-snapshots）：直接摆出一组卡片（不发请求）。正常入口不碰。</summary>
    internal void ShowProbe(string source, Lang detected, Lang target, IReadOnlyList<TranslateCard> cards, bool isWord = false)
    {
        Cancel();
        SourceText = source;
        TranslatedSource = source.Trim();
        MissedSelection = false;
        Replace = null;
        Notice = null;
        Detected = detected;
        Target = target;
        FixedSource = null;
        AbandonedTarget = null;
        IsWordLookup = isWord;
        _request = new TranslateRequest(source.Trim(), null, target, isWord);
        _recordedPrimary = null;
        _cards.Clear();
        _cards.AddRange(cards);
        Changed?.Invoke();
    }

    /// <summary>去首尾空白、换行统一成 \n（输入框给的是 \r）；开着就把同一段里的换行接起来（段间空一行，同识字）。</summary>
    internal static string Preprocess(string source, bool joinLines)
    {
        var text = source.ReplaceLineEndings("\n").Trim();
        return joinLines ? OcrText.JoiningLines(text, "\n\n") : text;
    }

    /// <summary>截图页里就地翻时只认出一个词：改走浮窗（WordLookup.PrefersPanel），看现在的设置和启用着的服务。</summary>
    public static bool PrefersPanel(string text) => WordLookup.PrefersPanel(
        text,
        SettingsService.Current.TranslateWordLookup,
        TranslateServiceStore.Instance?.Enabled.Any(service => TranslateKinds.IsDictionary(service.Kind)) == true);

    /// <summary>按浮窗上选的源 / 目标（全局记住的）和检测结果定这次的请求；wordMode：单个词时让大模型按词典格式回答。</summary>
    private static (TranslateRequest Request, Lang? Detected, Lang? FixedSource, Lang? AbandonedTarget) PlanFor(
        string text, bool wordMode)
    {
        var settings = SettingsService.Current;
        var (first, second) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
        // 拉丁字母的原文交给系统的语言识别（PLAN-v11 C8：法 / 德 / 西 / 葡 / 意不再一律认成英文）。
        var detected = Langs.Detect(text, new[] { first, second }, LanguageRecognizer.Recognize);
        var chosenTarget = Langs.FromCode(settings.TranslateTarget);
        var fixedSource = Langs.FromCode(settings.TranslateSource);
        var plan = Langs.Resolve(fixedSource, chosenTarget, detected, first, second);
        var isWord = wordMode && settings.TranslateWordLookup && WordLookup.IsWord(text);
        return (new TranslateRequest(text, plan.From, plan.To, isWord), detected, fixedSource,
            plan.FellBack ? chosenTarget : null);
    }

    /// <summary>这个服务这次讲不讲解：大模型服务、打开了讲解、不是单词模式、一句外文译成第一语言（SentenceExplain.Applies）。</summary>
    private bool Explains(TranslateServiceConfig service, TranslateRequest request)
    {
        if (Incremental || service.ExplainsSentences != true || request.IsWord || !TranslateCardView.IsStreamingKind(service.Kind))
        {
            return false;
        }

        var settings = SettingsService.Current;
        var (first, _) = Langs.Pair(settings.TranslateFirstLanguage, settings.TranslateSecondLanguage);
        return SentenceExplain.Applies(request.Text, request.From ?? Detected, request.To, first);
    }

    /// <summary>
    /// 翻这张卡还没翻的（Covered 往后）：平时就是整篇、一截；翻着的时候又接上来的（增量翻译），翻完这一截接着翻后面的，全翻完才算完成。
    /// </summary>
    private async Task RunAsync(TranslateCard card, bool fresh = false)
    {
        if (_request is null)
        {
            return;
        }

        var id = card.Service.Id;
        StopRun(id);

        // 重跑的正是记过历史的那个：出来了照常再记一次、再复制一次。
        if (_recordedPrimary == id)
        {
            _recordedPrimary = null;
        }

        card.Error = null;

        // 短时缓存（PLAN-v29 T1）：清空过翻译历史就整个作废。
        if (TranslationHistory.Instance is { } history && history.Clears != _cacheClears)
        {
            Cache.Clear();
            _cacheClears = history.Clears;
        }

        var run = ++_runCounter;
        var cts = new CancellationTokenSource();
        _runs[id] = (run, cts);

        // 取消后流里缓冲的增量照样会交出来：每一段都先看还是不是自己的，不然标成「已中断」的卡被改回生成中。
        bool Current() => !cts.IsCancellationRequested && _runs.TryGetValue(id, out var entry) && entry.Run == run;

        var started = Environment.TickCount64;
        var latest = string.Empty;
        try
        {
            while (_request is { } whole && card.Covered < whole.Text.Length)
            {
                var end = whole.Text.Length;
                latest = string.Empty;
                started = Environment.TickCount64;

                // 浮窗里的请求：接上这个服务的附加要求；打开了讲解、这次是一句外文译成第一语言时换成讲解（PLAN-v26 T3）
                var request = whole with { Text = TranslateAppend.Pending(whole.Text, card.Covered), InPanel = true };
                request = request with { Explains = card.Covered == 0 && Explains(card.Service, request) };
                card.Explained = request.Explains;

                // 5 分钟内同一个服务、同一次请求翻完过就直接给那一份（不模拟逐字出），写历史、自动复制照旧。
                var key = CacheKey(card.Service, request);
                if (!fresh && Cache.Text(key, CacheNow) is { } cached)
                {
                    Log.Info($"translate.cached kind={card.Service.Kind}");
                    Settle(card, cached, end);
                    continue;
                }

                // 前面有翻好的就让它一直摆着、新的接在后面出；没有才是骨架
                card.State = card.Settled.Length > 0 ? CardState.Running : CardState.Waiting;
                card.Text = card.Settled;
                Changed?.Invoke();

                // R12 调试用：让请求停在等待状态，量等待动画期间的 CPU（KITTY_TRANSLATE_FAKE_DELAY_MS）。
                if (int.TryParse(Environment.GetEnvironmentVariable("KITTY_TRANSLATE_FAKE_DELAY_MS"), out var fakeDelay) &&
                    fakeDelay > 0)
                {
                    await Task.Delay(fakeDelay, cts.Token);
                }

                try
                {
                    await foreach (var piece in TranslateServiceStore.Translate(card.Service, request, cts.Token)
                                       .WithCancellation(cts.Token))
                    {
                        if (!Current())
                        {
                            return;
                        }

                        latest = piece;
                        card.State = CardState.Running;
                        card.Text = TranslateAppend.Join(card.Settled, piece);
                        ChangedSoon();
                    }

                    // 取消时流会正常结束而不是抛错：半截结果不能当成完成。
                    if (!Current())
                    {
                        return;
                    }

                    // 前面有译文时，这一段一个字没出不能悄悄当成翻完了
                    if (latest.Length == 0 && card.Settled.Length > 0)
                    {
                        throw TranslateError.EmptyResult;
                    }

                    Log.Info($"translate.done kind={card.Service.Kind} ms={Environment.TickCount64 - started} chars={latest.Length}");
                    Cache.Store(latest, key, CacheNow);
                }
                catch (TranslateError error) when (error == TranslateError.Truncated && latest.Length > 0 && Current())
                {
                    // 截断：半截照常显示、另写一行说明；不写历史、不自动复制（主结果不认它）。后面接上来的段照翻。
                    LogFailure(card, error, started);
                    card.Cut = true;
                }

                Settle(card, latest, end);
            }

            card.State = card.Cut ? CardState.Truncated : CardState.Done;
            card.Error = card.Cut ? TranslateError.Truncated : null;
            card.Text = card.Settled;
            _streamTimer?.Stop();
            Changed?.Invoke();
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            if (!Current())
            {
                return;
            }

            LogFailure(card, ex, started);
            card.State = CardState.Failed;
            card.Text = card.Settled;
            card.Error = ex as TranslateError ?? new TranslateError(T("翻译失败，请重试"));
            _streamTimer?.Stop();
            Changed?.Invoke();
        }
        finally
        {
            if (_runs.TryGetValue(id, out var current) && current.Run == run)
            {
                _runs.Remove(id);
            }

            cts.Dispose();
        }

        // 这一张成了、或者没成让后面已经出来的那张轮上：都在这里定主结果。
        SettlePrimary();
    }

    /// <summary>翻好一截：接在前面的后面，记下翻到哪了。</summary>
    private static void Settle(TranslateCard card, string piece, int end)
    {
        card.Joined |= card.Settled.Length > 0;
        card.Settled = TranslateAppend.Join(card.Settled, piece);
        card.Covered = end;
    }

    private static void LogFailure(TranslateCard card, Exception ex, long started)
    {
        var error = ex as TranslateError;
        Log.Warn($"translate.failed kind={card.Service.Kind} ms={Environment.TickCount64 - started} " +
                 $"error={error?.Kind.ToString() ?? ex.GetType().Name} status={error?.Status?.ToString() ?? "-"} " +
                 $"truncated={error == TranslateError.Truncated} kept={card.Covered > 0}");
    }

    /// <summary>
    /// 短时缓存的键（PLAN-v29 T1）：服务的非密钥字段照同步的写法编成一行（改了模型、地址、附加要求、讲解开关、名字都对不上；密钥不在里面）+
    /// 附加请求参数（不进同步，另外接上）+ 这次的请求。
    /// </summary>
    private static string CacheKey(TranslateServiceConfig service, TranslateRequest request)
        => TranslateCache.Key(
            ServiceSync.Service(new SyncService(service.Id, service.Kind, service.Name, service.Enabled, service.Model, service.BaseUrl,
                service.Protocol, service.Region, service.UsesDeepLX, service.ExplainsSentences, service.ExtraPrompt)) + service.ExtraBody,
            request.Text, request.From?.Code(), request.To.Code(), request.IsWord, request.Explains);

    /// <summary>缓存的钟：开机以来的毫秒（睡眠也走，同 mac ContinuousClock）。</summary>
    private static TimeSpan CacheNow => TimeSpan.FromMilliseconds(Environment.TickCount64);

    /// <summary>主结果定下来（或换成了另一个服务的）时写历史、自动复制，同一个服务只做一次：后面的服务再出来不各复制一次。</summary>
    private void SettlePrimary()
    {
        if (_request is not { } request || Primary is not { } primary || primary.Service.Id == _recordedPrimary)
        {
            return;
        }

        _recordedPrimary = primary.Service.Id;
        var settings = SettingsService.Current;
        // 接过几段的只留整篇那一条（_entry）；关着历史、但收藏过的也跟到整篇
        if (TranslationHistory.Instance is { } history &&
            (settings.TranslateHistoryEnabled || (_entry is { } kept && history.IsFavorite(kept))))
        {
            _entry = history.Add(
                request.Text, request.From?.Code(), request.To.Code(), primary.Text, primary.Service.Name,
                settings.TranslateHistoryLimit, continues: _entry);
        }

        // 单词模式的结果是释义、讲解是一大段，不自动复制；复制即译带来、还没改过的原文也不复制；收着时翻完的也不（Hidden）。
        if (!Hidden && TranslateSession.AutoCopies(settings.TranslateAutoCopy, request.IsWord || primary.Explained, _copiedSource, TranslatedSource))
        {
            CopyCard(primary.Service.Id, announces: false);
        }

        Changed?.Invoke();
    }

    private async Task ClearCopiedAsync(int tick)
    {
        await Task.Delay(CopiedHold);
        if (tick == _copyTick)
        {
            CopiedCard = null;
            Changed?.Invoke();
        }
    }
}
