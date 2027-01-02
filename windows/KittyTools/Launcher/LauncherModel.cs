// 启动器的状态和动作（PLAN-v9-launcher，照 mac LauncherModel）：查询 → 结果 → 执行。
// 空查询先列「收藏」（Ctrl+D 加，按加入顺序、Ctrl+Alt+↑↓ 调，最多 8 个），再用「常用」（全局使用分）补足到 8 行；
// 「常用」里 Ctrl+Delete 移除一项、Ctrl+Z 撤销。
// 结果顺序：cb / fy 那一行 → 直达网址 / 路径 → 计算 → 关键词搜索 → 正好是关键词的补全提示 → 本地结果（应用 + 设置页 + 内置动作
// + 系统命令 + 快捷链接 + 书签 + 用过的网址 / 文件，一起按匹配分排；同分系统命令最后）→ 浏览历史（至少 2 个字、最多 5 行、
// 和书签 / 用过的不重复）→ 拼到一半的补全提示 → 兜底搜索（只在没有本地结果时，设置里可改成总是；有直达项不兜底）。
// 「open / find 词」、空格开头搜文件，「quit / hide / forcequit / kill / port 空格」列正在运行的应用 / 后台进程 / 在监听的端口
// （都在后台列、异步到）。不可撤销的（清空回收站、注销、重启、关机、结束进程、强制退出）第一下只上膛（选中行的副标题换成
// 确认提示），同一个键再按一次才执行；打字、移动选中、Esc、收起都撤掉。打开应用 / 文件 / 网址先收起面板、再交给系统，
// 打开成功才记使用。没执行就收起的、打开了文件（文件搜索、路径模式）的，90 秒内再呼出保留查询和选中项（PLAN-v26 L4）。
// Ctrl+K 的动作表在 ActionsFor（右键同一份）。输入以 C:\、~\、%变量%\、\\服务器\共享\ 开头时是路径模式（PLAN-v26 L1，Core/PathBrowse）：
// 第一行是能点的面包屑，隐藏的项照原位排、能收起（PLAN-v69）。文件、列表脚本的结果到之前按 Enter 先记下、到了执行第一条（_runsWhenListed）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>按住的修饰键：选中行的副标题换成它对应的替代动作。</summary>
internal enum LauncherAlternate
{
    None,
    Control,
    Alt,
    Shift,
}

internal sealed partial class LauncherModel
{
    public static LauncherModel? Instance { get; private set; }

    /// <summary>浏览历史最多列几行：排在书签后面，别把兜底搜索、补全提示挤出可见区。</summary>
    private const int HistoryLimit = 5;

    /// <summary>没执行就收起、或者打开了文件之后，多久内再呼出保留查询（PLAN-v26 L4，同 mac eb4c9495：60 → 90 秒）。</summary>
    private const long KeepQueryMs = 90_000;

    /// <summary>这次执行的是文件搜索 / 路径模式里的一行（打开了也留着查询，L4）。</summary>
    private bool _executedFile;

    /// <summary>路径模式里读过的一个文件夹（L1）：排好序的东西；读不出来时是原因（Missing = 没有这个文件夹）。</summary>
    private sealed record PathListing(IReadOnlyList<PathBrowse.Entry>? Entries, string? Problem = null, bool Missing = false);

    /// <summary>这次呼出里读过的文件夹（mac pathListings）；删了、放回了东西、收起时整个作废。</summary>
    private readonly Dictionary<string, PathListing> _pathListings = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>正在线程池上读的；作废一次换一批（读完的认自己那一批）。</summary>
    private HashSet<string> _pathReads = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>路径模式要的文件夹还没读到时：0.15 s 后才清空、写「正在读取…」（mac waitForPath）。</summary>
    private CancellationTokenSource? _pathWaitCts;

    /// <summary>要的文件夹还没读到：看得见的还是上一次的行，Enter 只响一声（mac pathPending）。</summary>
    private bool _pathPending;

    /// <summary>
    /// 结果到之前按了 Enter（文件搜索换了词、列表脚本还在跑）：到了就执行第一条；打字、收起就作罢（mac runsWhenListed）。
    /// </summary>
    private bool _runsWhenListed;

    /// <summary>这次输入里有密码参数：没跑就收起的也不留（mac holdsSecret）。</summary>
    private bool _holdsSecret;

    /// <summary>这次 Search 之前的分组（路径模式等着读时连同结果一起先留着）。</summary>
    private List<LauncherGroup> _groupsBefore = new();

    /// <summary>现在是路径模式（Shift+Tab 回上一级、多选认它）。</summary>
    public bool InPathMode { get; private set; }

    private sealed record Armed(string Id, bool CommandKey, string Text);

    private readonly List<LauncherItem> _settings = SettingsPages.Items();
    private Armed? _armed;
    private (LauncherItem Item, List<LauncherUsageRow> Rows)? _forgotten;

    /// <summary>空搜索框的「常用」此刻列的是系统记的最近运行的应用（PLAN-v29 L1）：这几行没有记录可删，不给 Ctrl+Delete。</summary>
    private bool _suggestsApps;

    /// <summary>这次呼出里移除过常用、还没打别的字：删掉最后一条常用时首页不突然换成建议（mac forgotten，a200851e 评审）。</summary>
    private bool _bareHome;
    private bool _shown;
    private long _keptAt;
    private string _keptQuery = string.Empty;

    // 带对象模式列出来的（进模式时列一次，之后打字只过滤）；文件搜索的这一批。
    private LauncherMode _targetsMode = LauncherMode.Normal;
    private List<LauncherItem>? _targets;
    private CancellationTokenSource? _targetsCts;
    private CancellationTokenSource? _filesCts;
    private string? _filesQuery;

    /// <summary>眼前这些行是哪一次文件搜索的（_filesQuery 那种键）：和现在要的不一样 = 还是上一个词的（mac listedFileRequest）。</summary>
    private string? _filesListed;

    // 「ip」这次呼出里的结果（收起、再呼出时全清：这期间可能换了网络）：本机那几行、两家查询服务各自查到没有、还在查的。
    private List<LauncherItem>? _ipLocal;
    private readonly Dictionary<IpService, IpLookup> _ipLookups = new();
    private readonly Dictionary<IpService, CancellationTokenSource> _ipTasks = new();

    // 汇率换算（PLAN-v12 N1）：存着的汇率表（第一次用到时从数据目录读）、在等 / 在取的那一次、上一次取没取到。
    private ExchangeRates.Table? _rates;
    private bool _ratesLoaded;
    private CancellationTokenSource? _ratesCts;
    private bool _ratesFailed;

    public static LauncherModel Start()
    {
        Instance = new LauncherModel();
        return Instance;
    }

    private LauncherModel()
    {
        BrowserIndex.Changed += () => RefreshIfIdle(minLength: 2);
        if (AppCatalog.Instance is { } catalog)
        {
            // 空搜索框还一行都没有（新装第一次呼出时还没扫完）也重排：系统记的最近运行的应用要等扫完才有（PLAN-v29 L1）
            catalog.Changed += () => RefreshIfIdle(minLength: 1, whenBare: true);
        }

        ScriptLibrary.Changed += ScriptsChanged;
    }

    // ---- 面板接上的

    /// <summary>执行了东西、面板跟着收起。</summary>
    public Action HidePanel { get; set; } = () => { };

    /// <summary>Tab / 补全提示：把字填进搜索框（面板会接着调 Search）。</summary>
    public Action<string> ReplaceQuery { get; set; } = _ => { };

    /// <summary>底栏左边的就地提示（文字、按钮字、按钮动作、是不是成功的绿勾）。</summary>
    public Action<string, string?, Action?, bool> ShowBarNotice { get; set; } = (_, _, _, _) => { };

    /// <summary>读屏播报（上膛的确认提示）。</summary>
    public Action<string> Announce { get; set; } = _ => { };

    /// <summary>有几行要从列表里拿掉（移到回收站）：之前（这几行还在 Results 里）、之后各叫一次，面板把这一下做成动画。</summary>
    public Action<IReadOnlySet<string>> RowsRemoving { get; set; } = _ => { };

    public Action RowsRemoved { get; set; } = () => { };

    /// <summary>结果换了（异步到的进程 / 文件 / 浏览器数据，或收藏、移除之后）：面板重画，选中留在 keepId 那一项上。</summary>
    public Action<string?> ResultsChanged { get; set; } = _ => { };

    // ---- 状态

    public string Query { get; private set; } = string.Empty;

    public LauncherMode Mode { get; private set; } = LauncherMode.Normal;

    /// <summary>带对象模式 / 文件搜索里关键词后面的那段。</summary>
    public string Terms { get; private set; } = string.Empty;

    public List<LauncherItem> Results { get; private set; } = new();

    public List<LauncherGroup> Groups { get; private set; } = new();

    /// <summary>空查询时前几行是收藏（其余是常用）。</summary>
    public int FavoriteCount { get; private set; }

    /// <summary>没有结果时那一行字。</summary>
    public string EmptyText { get; private set; } = T("没有匹配的结果");

    /// <summary>
    /// 打不开时搜索线下面那一行红字（PLAN-v41 复查 L23，mac model.error）：网址 / 搜索页的地址不成样子时面板不收、写在这里；
    /// 每次搜索、呼出都清掉。收起之后才打不开的（系统拒绝）照旧是右下角的提示。
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>自检（MotionScreenProbe.Launch）：摆出打不开那一行。</summary>
    internal void ProbeError() => Error = T("打不开搜索页");

    /// <summary>空查询：「收藏」+「常用」。</summary>
    public bool IsShowingHome => Mode == LauncherMode.Normal && Query.Trim().Length == 0;

    /// <summary>有查询却没有结果：显示那一行字（空查询什么都没有时连这行字都没有，同 mac）。</summary>
    public bool ShowsEmptyText => !IsShowingHome && Results.Count == 0;

    /// <summary>这次呼出里执行过会收起面板的动作：收起时不留查询。</summary>
    public bool Executed { get; private set; }

    /// <summary>用户按过 ↑↓ / 点选过：异步到的新结果按 id 保持选中项，否则回到第一行。面板设。</summary>
    public bool UserMovedSelection { get; set; }

    /// <summary>这次呼出接着上次的查询（面板把字全选：直接打字就替换）。</summary>
    public bool ResumesQuery { get; private set; }

    /// <summary>接着上次的查询时要选回的那一项。</summary>
    public string? KeptSelection { get; private set; }

    /// <summary>这一下按键是自动连发（按住不放）：确认必须是新的一下。面板在调 Execute 前设。</summary>
    public bool KeyRepeat { get; set; }

    public IReadOnlyList<SearchEngine> Engines
        => SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults();

    // ---- 呼出 / 收起

    /// <summary>呼出前：60 秒内没执行就收起的，接着上次的查询和选中项；浏览器数据该重读就在后台读。</summary>
    public void PrepareForShow()
    {
        _shown = true;
        _showCount++;
        Executed = false;
        _executedFile = false;
        UserMovedSelection = false;
        PrepareMenus();
        ForgetWindows();
        LauncherOpeners.ForgetBrowsers();
        ResetIp();
        var keeps = _keptAt != 0 && Environment.TickCount64 - _keptAt <= KeepQueryMs && _keptQuery.Trim().Length > 0;
        _keptAt = 0;
        ResumesQuery = keeps;
        if (!keeps)
        {
            KeptSelection = null;
        }

        Search(keeps ? _keptQuery : string.Empty);
        CheckPaths();
        var settings = SettingsService.Current;
        _ = BrowserIndex.RefreshAsync(Browsers.BookmarkIds(settings), Browsers.HistoryIds(settings));
        AppCatalog.Instance?.RefreshIfStale();
        // 脚本命令（PLAN-v18 L1）：每次呼出在后台重读一遍，读完换上、开着就重搜
        ScriptLibrary.Refresh();
    }

    /// <summary>
    /// 开机闲下来先算好（PLAN-v49 L3，mac prewarmPanels）：内置动作和设置项的搜索名（折叠、拼音、中英两份）、收藏和用过的路径还在不在——
    /// 第一次在启动器里打字不等它们。
    /// </summary>
    public void Prewarm()
    {
        LauncherActions.Items();
        CheckPaths();
        _ = Task.Run(SettingsIndex.Prepare);
    }

    /// <summary>收藏的、用过的路径在后台看一遍还在不在（PathFacts）；有变的，开着、没在挪选中时重排一次。</summary>
    private void CheckPaths()
    {
        var favorites = LauncherFavorites.Instance?.Load() ?? new List<LauncherFavorite>();
        var paths = favorites
            .Where(favorite => favorite.Kind == nameof(LauncherKind.Path))
            .Select(favorite => favorite.Target)
            .Concat((LauncherUsageStore.Instance?.UsedLocations() ?? Enumerable.Empty<LauncherUsageRow>())
                .Where(row => LauncherUsageStore.KindFromText(row.Kind) == LauncherKind.Path)
                .Select(row => row.Target))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        PathFacts.Refresh(paths, () =>
        {
            if (_shown && !UserMovedSelection && _armed is null && Mode == LauncherMode.Normal && !UsesListScript)
            {
                Search(Query);
                ResultsChanged(KeptRow);
            }
        });
    }

    /// <summary>脚本库读完换上了：启动器开着、没在挪选中时按新的重搜。</summary>
    public void ScriptsChanged()
    {
        if (_shown && !UserMovedSelection && _armed is null && Mode == LauncherMode.Normal && Query.Trim().Length > 0)
        {
            // 在跑的列表脚本接着跑（同一条不会重起，StartList）：按过的 Enter 接着等它（mac scriptsChanged）
            var runs = _runsWhenListed;
            Search(Query);
            _runsWhenListed = runs && _listPending is not null;
            ResultsChanged(null);
        }
    }

    /// <summary>
    /// 现在打的是在用一条列表脚本：后台读完别的东西（应用目录、书签、图标）时不重搜——会让它再跑一遍，按过的 Enter 也丢了（mac usesListScript）。
    /// </summary>
    private bool UsesListScript
        => ScriptText.InvocationFor(Query, Scripts, ScriptAlias) is { Script.Mode: ScriptMode.List };

    /// <summary>开着的脚本（命令表里没关的；脚本命令整个关着时没有）。</summary>
    private IReadOnlyList<ScriptCommand> Scripts
        => SettingsService.Current.LauncherScripts
            ? ScriptLibrary.Scripts.Where(script => _commands.IsOn(LauncherCommandKeys.ScriptId(script))).ToList()
            : Array.Empty<ScriptCommand>();

    /// <summary>这条脚本此刻的别名（命令表里改过的，没改过是头部写的 keyword；清空了是 null）。</summary>
    private string? ScriptAlias(ScriptCommand script)
        => _commands.Alias(LauncherCommandKeys.ScriptId(script), script.Keyword ?? string.Empty) is { Length: > 0 } alias ? alias : null;

    /// <summary>脚本的一行：标题、副标题（说明 / 包名 / 别名）、按标题、别名、文件名都搜得到。</summary>
    private LauncherItem ScriptItem(ScriptCommand script, IReadOnlyList<string>? arguments = null)
    {
        var alias = ScriptAlias(script);
        var names = new List<string> { LauncherMatch.Fold(script.Title), LauncherMatch.Fold(Path.GetFileNameWithoutExtension(script.Path)) };
        if (alias is not null)
        {
            names.Add(alias);
        }

        if (Pinyin.For(script.Title) is { } pinyin)
        {
            names.Add(pinyin.Full);
        }

        // 另一种语言的标题和它的全拼（自带命令，PLAN-v37 C）
        if (script.OtherTitle is { } other)
        {
            names.Add(LauncherMatch.Fold(other));
            if (Pinyin.For(other) is { } otherPinyin)
            {
                names.Add(otherPinyin.Full);
            }
        }

        var subtitle = arguments is null
            ? script.Summary ?? script.Package ?? alias ?? string.Empty
            : script.Arguments.Count == 0
                ? string.Join(" ", arguments)
                : string.Join(L10n.Id("launcher.argumentSeparator", "，"), script.Arguments.Select((argument, index) =>
                    T("{0}：{1}", argument.Placeholder,
                        index < arguments.Count ? (argument.IsSecret ? new string('•', arguments[index].Length) : arguments[index]) : T("（还没填）"))));
        return new LauncherItem
        {
            Kind = LauncherKind.Script,
            Target = script.Path,
            Title = script.Title,
            Subtitle = subtitle,
            Names = names.Where(name => name.Length > 0).Distinct().ToList(),
            Initials = new[] { LauncherMatch.Initials(script.Title) }.Where(value => value.Length > 0).ToList(),
            Payload = arguments is null ? null : string.Join('\u001F', arguments),
            Completion = script.TakesInput ? (alias ?? script.Title) + " " : null,
            // 头部写的图标（PLAN-v20 L1，mac scriptIcon）：表情照画、脚本旁边的图片读进来；深色下有 iconDark 用它。
            // https 网址第一次要画时在后台下载一次、下到了换上（PLAN-v41 复查 MD:76，mac ScriptIcons.fetch）；
            // 图标名（mac 是 SF 符号名）照旧画统一的脚本图标
            Emoji = ScriptLibrary.IconFor(script) is ScriptIcon.Emoji emoji && StatusEmojiCatalog.IsCustom(emoji.Text.TrimEnd('\uFE0F')) ? emoji.Text : null,
            IconData = ScriptLibrary.IconFor(script) switch
            {
                ScriptIcon.Image image => ScriptLibrary.ImageBytes(image.Path),
                ScriptIcon.Remote remote => ScriptIcons.Remote(remote.Url, ScriptIconArrived),
                _ => null,
            },
        };
    }

    /// <summary>脚本的网址图标下到了：开着就按原来的查询重列一遍（选中留在原来那一行），图标换上。上着膛时不动。</summary>
    private void ScriptIconArrived()
    {
        if (_shown && _armed is null && Mode == LauncherMode.Normal && !UsesListScript)
        {
            Search(Query);
            ResultsChanged(null);
        }
    }

    /// <summary>收起：执行过、或者查询是空的，清空；没执行就收起的留着查询和选中项。带对象模式的列表再呼出时重列。</summary>
    public void DidHide(string? selectedId)
    {
        _shown = false;
        DetachPage();
        _armed = null;
        _forgotten = null;
        _bareHome = false;
        ForgetMenusLater();
        ForgetWindows();
        _targetsCts?.Cancel();
        _filesCts?.Cancel();
        _targets = null;
        _targetsMode = LauncherMode.Normal;
        // 新的词还没查到、眼前还是上一个词的文件：再呼出不接着用它选中的那一行（mac isStale）
        if (_filesQuery is not null && _filesListed != _filesQuery)
        {
            selectedId = null;
        }

        _filesQuery = null;
        _filesListed = null;
        _runsWhenListed = false;
        CloseHotKeyEdit(redraw: false);
        // 还在跑的列表脚本不要了（同 mac 收起时撤 listTask）；跑出来的留着，再呼出时先列着、马上重跑
        _listRun?.Cancel();
        _listRun = null;
        _listPending = null;
        ForgetPaths();
        StopPathWait();
        ResetIp();
        if ((Executed && !_executedFile) || Query.Trim().Length == 0 || _holdsSecret)
        {
            _keptAt = 0;
            _keptQuery = string.Empty;
            KeptSelection = null;
        }
        else
        {
            _keptAt = Environment.TickCount64;
            _keptQuery = Query;
            KeptSelection = selectedId;
        }

        Executed = false;
        _executedFile = false;
    }

    /// <summary>后台换上了新的应用目录 / 浏览器数据：开着、在搜、用户还没挑过、没上膛时按新的重搜。</summary>
    private void RefreshIfIdle(int minLength, bool whenBare = false)
    {
        if (_shown && !UserMovedSelection && _armed is null && Mode == LauncherMode.Normal && !UsesListScript &&
            (Query.Trim().Length >= minLength || (whenBare && IsShowingHome && Results.Count == 0)))
        {
            Search(Query);
            ResultsChanged(null);
        }
    }

    // ---- 搜索

    public void Search(string query)
    {
        _bareHome &= query == Query;
        if (query != Query)
        {
            _pathBranch = null;
        }

        Query = query;
        Error = null;
        _armed = null;
        _forgotten = null;
        _runsWhenListed = false;
        _holdsSecret = false;
        FavoriteCount = 0;
        _groupsBefore = Groups;
        Groups = new List<LauncherGroup>();
        // 「命令」表（PLAN-v18 L2）：改过的别名换回原关键词交给原来那一套；原关键词改掉 / 关掉的那几条挡住
        _commands = LauncherCommandTable.FromStored(SettingsService.Current.LauncherCommandAliases, SettingsService.Current.LauncherCommandsOff);
        var (canonical, blocked) = LauncherCommandTable.Canonical(query, _commands);
        // 中文叫法接空格（「退出 微信」「端口 3000」「文件 报告」，PLAN-v29 L2）：被脚本、网页搜索关键词、整句对得上的应用占着时让给它们
        if (LauncherCommandTable.Spoken(canonical, _commands) is { } spoken && !SpokenTaken(query))
        {
            canonical = spoken;
        }

        _blocked = blocked;
        var (mode, terms) = LauncherCommands.Classify(canonical);
        if (mode != LauncherMode.Normal && !char.IsWhiteSpace(canonical.FirstOrDefault()) &&
            blocked.Contains("builtin:" + LauncherCommands.Keyword(mode)))
        {
            (mode, terms) = (LauncherMode.Normal, query);
        }

        Mode = mode;
        Terms = terms;
        if (!mode.ListsProcesses() && !mode.ListsApps())
        {
            _targets = null;
            _targetsMode = LauncherMode.Normal;
            _targetsCts?.Cancel();
        }

        if (!mode.IsFileMode())
        {
            _filesCts?.Cancel();
            _filesQuery = null;
            _filesListed = null;
        }

        // 打字路过 ip（「iphone」）时还没查完的不要了。
        if (!LauncherIp.Matches(query))
        {
            CancelIpLookups();
        }

        // 不是汇率换算了：还在等的那次取汇率不要了（打字路过「100 u」不发请求）。
        if (ExchangeRates.RequestFor(query) is null)
        {
            CancelRatesFetch();
        }

        InPathMode = false;
        if (mode == LauncherMode.Normal && PathQuery(query) is { } browse)
        {
            InPathMode = true;
            BrowsePath(browse);
            return;
        }

        StopPathWait();

        if (mode.IsFileMode())
        {
            SearchFiles();
            return;
        }

        if (mode.ListsProcesses() || mode.ListsApps())
        {
            ShowTargets();
            return;
        }

        EmptyText = T("没有匹配的结果");
        Results = Assemble(query, canonical);
        if (IsShowingHome)
        {
            Groups = LauncherHome.Groups(Results.Count, FavoriteCount);
        }
    }

    /// <summary>「命令」表此刻的设置、这次输入里被挡住的内置命令编号（Search 一开头算）。</summary>
    private LauncherCommandSettings _commands = LauncherCommandSettings.Empty;
    private IReadOnlySet<string> _blocked = new HashSet<string>();

    private bool CommandOn(string id) => !_blocked.Contains(id);

    /// <summary>补全提示跟着「命令」表：改了别名的换词，清空的、关掉的不出。</summary>
    private IEnumerable<LauncherItem> Relabeled(IEnumerable<LauncherItem> items)
        => items.Select(item => LauncherCommandTable.Relabel(item, _commands)).OfType<LauncherItem>();

    /// <summary>关掉的系统命令也不出现在常用、收藏里（收藏不删，打开就回来）。</summary>
    private bool Hidden(LauncherItem item)
        => item.Kind == LauncherKind.Command && SystemCommands.IdOf(item.Target) is { } id && !_commands.IsOn(id);

    private List<LauncherItem> Assemble(string original, string query)
    {
        var clipboardOn = Features.IsOn(Feature.Clipboard) && CommandOn("builtin:cb");
        // sn（PLAN-v29 C1）跟着片段这个功能，剪贴板关着照样有
        var snippetsOn = Features.IsOn(Feature.Snippets) && CommandOn("builtin:sn");
        var translateOn = Features.IsOn(Feature.Translate) && CommandOn("builtin:fy");
        var currencyOn = _commands.IsOn("builtin:currency");
        if (translateOn && LauncherCommands.TranslateQuery(query) is { } text)
        {
            return new List<LauncherItem> { LauncherCommands.TranslateItem(text, Definition(text)) };
        }

        // 「cb 词」（带空格）只有这一行；单输 cb 时它排第一，后面照常接本地结果（mac 体检 B33）。
        if (clipboardOn && LauncherCommands.ClipQuery(query) is { } keyword && query.Trim().Length > 2)
        {
            return new List<LauncherItem> { LauncherCommands.ClipItem(keyword) };
        }

        // 「sn 词」同上，搜片段（PLAN-v29 C1，mac fe98a71c）
        if (snippetsOn && LauncherCommands.SnippetQuery(query) is { } snippetWord && query.Trim().Length > 2)
        {
            return new List<LauncherItem> { LauncherCommands.ClipItem(snippetWord, snippets: true) };
        }

        // 「提醒 …」（带空格）只列提醒（PLAN-v12 N6）：能认出时间的先是「建一条」，再是已有的提醒；单输「提醒」出补全提示（排在本地结果后面）。
        // 提醒：关掉了全不认；只是改了别名时原来的 remind 不认，中文「提醒」、tx 照旧
        var remindersOn = Features.IsOn(Feature.Reminders) && _commands.IsOn("builtin:reminder");
        var firstWord = query.TrimStart().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        var remindBlocked = !CommandOn("builtin:reminder") && LauncherMatch.Fold(firstWord) == "remind";
        if (remindersOn && !remindBlocked && ReminderPhrase.Query(query) is { } rest)
        {
            EmptyText = ReminderLauncher.EmptyText;
            return ReminderLauncher.Items(rest, ReminderCenter.List, DateTime.UtcNow, TimeZoneInfo.Local, ReminderCenter.PausedUntil);
        }

        // 「awake 2小时」「保持唤醒 到18点」（插件，PLAN-v20 K1）：只列保持唤醒那几行；只打关键词的是内置动作那一行（LauncherActions）
        if (Features.IsOn(Feature.KeepAwake) && KeepAwakePlan.Query(query) is { } awake)
        {
            return KeepAwakeLauncher.Items(awake, KeepAwakeHost.HasSession ? KeepAwakeHost.Status() : null, DateTime.UtcNow, TimeZoneInfo.Local);
        }

        // 「别名 空格 参数」给脚本（PLAN-v18 L1）：内置命令先认（上面那几样），其次脚本，网页搜索的关键词最后。
        // 它的那几行排在普通结果前面、下面照常接普通结果（2026-12-16 照 mac search() invocationRows：「time machine」照样搜得到应用）
        var invocation = ScriptText.InvocationFor(original, Scripts, ScriptAlias);
        var (scriptRows, scriptFailed) = invocation is null ? (new List<LauncherItem>(), false) : ScriptRows(invocation);
        // 参数里有密码：不出网页搜索的行（mac 第七轮体检 E10：兜底、关键词那一行的标题都是整句明文）
        var secret = _holdsSecret = invocation?.HoldsSecret == true;
        var command = query.Trim();
        var trimmed = original.Trim();
        if (trimmed.Length == 0)
        {
            return Home().Where(item => !Hidden(item)).ToList();
        }

        var engines = Engines;
        var direct = DirectItems.ItemsFor(trimmed);
        var keywordItem = secret ? null : WebSearch.KeywordItem(trimmed, engines);
        var prompts = WebSearch.PromptItems(trimmed, engines);
        var commandPrompts = LauncherCommands.PromptItems(command);
        var currencyPrompts = ExchangeRates.PromptItems(command);
        if (!CommandOn("builtin:currency"))
        {
            currencyPrompts = (new List<LauncherItem>(), new List<LauncherItem>());
        }

        var top = new List<LauncherItem>();
        if (clipboardOn && LauncherCommands.ClipQuery(command) is not null)
        {
            top.Add(LauncherCommands.ClipItem(string.Empty));
        }

        if (snippetsOn && LauncherCommands.SnippetQuery(command) is not null)
        {
            top.Add(LauncherCommands.ClipItem(string.Empty, snippets: true));
        }

        if (translateOn)
        {
            top.AddRange(Relabeled(LauncherCommands.TranslatePrompts(command)));
        }

        top.AddRange(Relabeled(currencyPrompts.Exact));

        // 「ip」排在 cb / fy 后面、直达前面（mac）。
        if (CommandOn("builtin:ip") && LauncherIp.Matches(command))
        {
            top.AddRange(IpItems());
        }

        top.AddRange(direct);
        if (currencyOn)
        {
            StartRatesFetchIfStale(trimmed);
        }

        if (CalculationRow(trimmed, currencyOn) is { } calculation)
        {
            top.Add(calculation);
        }
        else if (currencyOn)
        {
            // 货币打到一半（「100 美元 转 英」）列候选；有计算结果时（「10 km to m」）不出。
            top.AddRange(ExchangeRates.Suggestions(trimmed, SettingsService.Current.LauncherRecentCurrencies));
        }

        if (keywordItem is not null)
        {
            top.Add(keywordItem);
        }

        top.AddRange(prompts.Exact);
        top.AddRange(Relabeled(commandPrompts.Exact));

        // 书签、浏览历史至少 2 个字才搜（1 个字母命中太多；含中文时 1 个字就搜，第四轮体检 U8）；
        // 书签先粗筛（几千个每敲一个字都完整打分太慢）。
        var longEnough = LauncherMatch.IsLongEnough(trimmed);
        var bookmarks = longEnough ? BrowserIndex.Bookmarks : (IReadOnlyList<LauncherItem>)Array.Empty<LauncherItem>();
        var tokens = LauncherMatch.Tokens(trimmed);
        var used = UsedLocations(bookmarks);
        var candidates = new List<LauncherItem>();
        if (AppCatalog.Instance is { } catalog)
        {
            candidates.AddRange(AppsWithAliases(catalog));
        }

        candidates.AddRange(_settings);
        candidates.AddRange(LauncherActions.Items());
        candidates.AddRange(SystemCommands.Items(_commands));
        candidates.AddRange(Scripts.Select(script => ScriptItem(script)));
        candidates.AddRange(WebSearch.QuicklinkItems(engines));
        candidates.AddRange(bookmarks.Where(item => LauncherMatch.MayMatch(tokens, item)));
        candidates.AddRange(used);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var local = LauncherMatch.Rank(candidates, trimmed, item =>
            LauncherUsageStore.Instance?.Boost(item, trimmed, now) ?? default);
        var history = longEnough ? Visited(trimmed, tokens, bookmarks, used, now) : new List<LauncherItem>();

        // 兜底只在没有本地结果时出现（设置里可改成总是附在最后）；已经有网址 / 路径直达项、或明写了 http(s):// 的不兜底。
        var lower = trimmed.ToLowerInvariant();
        var isExplicit = direct.Any(item => item.Kind is LauncherKind.Url or LauncherKind.Path) ||
                         lower.StartsWith("http://", StringComparison.Ordinal) ||
                         lower.StartsWith("https://", StringComparison.Ordinal);
        var wantsFallback = local.Count == 0 || SettingsService.Current.LauncherFallbackAlways;
        var fallback = keywordItem is null && wantsFallback && !isExplicit && !secret
            ? WebSearch.FallbackItems(trimmed, engines)
            : new List<LauncherItem>();

        // 直达项和书签 / 用过的网址可能是同一项：按 id 去重，留靠前的。
        // 在这个输入下选过的本地结果排到固定行前面（第四轮体检 E8）。
        // 只有一字不差选过的才提到固定行前面（PLAN-v18 L6：开头对上的只加分，不越过固定行）
        var ordered = LauncherMatch.Promoting(local, top, item => LauncherUsageStore.Instance?.Chose(item, trimmed) == true);
        // 脚本的别名一字不差：排第一（mac：别名一字不差排第一）。下载来、还没看过的不算（mac 第三轮评审：头部写个 ip 就能抢走第一行）
        if (Scripts.FirstOrDefault(script => !script.IsDownloaded && ScriptAlias(script) == LauncherMatch.Fold(trimmed)) is { } aliasedScript)
        {
            var row = ScriptItem(aliasedScript);
            ordered.RemoveAll(item => item.Id == row.Id);
            ordered.Insert(0, row);
        }

        // 应用别名（PLAN-v18 L5）：输完整的别名时那个应用排第一
        if (SettingsService.Current.LauncherAppAliases is { Count: > 0 } appAliases &&
            AppAliases.KeyFor(trimmed, appAliases) is { } aliasKey &&
            AppCatalog.Instance?.Apps.FirstOrDefault(app => app.AliasKey == aliasKey) is { } aliased)
        {
            ordered.RemoveAll(item => item.Id == aliased.Id);
            ordered.Insert(0, aliased);
        }

        var seen = new HashSet<string>();
        // 「新建提醒…」提示排在本地结果后面：输「提醒」想打开别的「提醒」应用的，Enter 照旧打开它（mac）。
        var reminderPrompts = remindersOn && !remindBlocked ? ReminderLauncher.Prompts(command) : Array.Empty<LauncherItem>();
        var translatePartial = translateOn ? LauncherCommands.TranslatePromptsPartial(command) : new List<LauncherItem>();
        var beforeFallback = history.Concat(prompts.Partial).Concat(Relabeled(commandPrompts.Partial)).Concat(Relabeled(translatePartial))
            .Concat(Relabeled(currencyPrompts.Partial))
            .Concat(Relabeled(reminderPrompts))
            // 没添加的插件打到名字或关键词：「添加…插件」一行，本地结果后面、兜底前面（PLAN-v20 K2）
            .Concat(PluginOffers.For(trimmed, Features.PluginInfos, Features.Plugins.Where(Features.IsOn).Select(Features.Key).ToHashSet()))
            .ToList();
        // 对得上的设置项（PLAN-v41 R209，mac 036e71c2 S3）：排在最后——没有本地结果时 Enter 照旧是兜底那一行
        var settingRows = SettingsIndex.LauncherRows(trimmed, SettingsWindow.SearchablePages(), SettingsWindow.Shown);
        // 前台程序的菜单项（PLAN-v32，mac N3）：同书签至少 2 个字才搜；排在本地结果后面、浏览历史前面，本地结果一条都没有时排到兜底后面
        var menus = longEnough ? MenuMatches(trimmed) : new List<LauncherItem>();
        // 开着的窗口（PLAN-v55，归窗口切换器插件）：同上够长才搜；排在哪在 SwitcherRules.PlaceInLauncher
        var windows = longEnough ? WindowMatches(trimmed) : new List<(LauncherItem Item, double Score)>();
        // 脚本的那几行：排在普通结果前面，下载来没看过的接在后面；列表没跑成、下面又有别的结果时那行错误不留
        // （mac startList 看别的全部、自己过滤的看本地结果；兜底的网页搜索不算，所以这里不带它）
        var (leading, trailing) = invocation is null
            ? (Array.Empty<LauncherItem>(), Array.Empty<LauncherItem>())
            : ScriptText.InvocationPlacement(scriptRows, trusted: !invocation.Script.IsDownloaded, scriptFailed,
                invocation.Script.Filters
                    ? ordered
                    : ordered.Concat(windows.Select(window => window.Item)).Concat(menus).Concat(beforeFallback).Concat(settingRows));
        // 上面这一段：脚本的行、固定行（cb、fy、ip、网址 / 路径、计算、关键词）、本地结果
        var head = leading.Concat(ordered).Concat(trailing).Where(item => !Hidden(item)).ToList();
        // 兜底那一组最后一行「在文件里搜「词」」（PLAN-v25 F15；PLAN-v41 照 mac 挪到网页兜底后面：没有本地结果时 Enter 照旧是网页搜索）：
        // Enter 换成「空格 + 词」进文件搜索；上面一行都没有时才出（PLAN-v49 L5.2，mac head.isEmpty），open 命令关掉了、只有一个字母的不出
        if (head.Count == 0 && !isExplicit && !secret && CommandOn("builtin:open") && !LauncherCommands.IsTooShort(trimmed))
        {
            fallback.Add(FileSearchHints.FallbackItem(trimmed));
        }

        var tail = beforeFallback.Concat(fallback).Concat(settingRows).ToList();
        return SwitcherRules.PlaceInLauncher(head, windows, menus, tail)
            .Where(item => !Hidden(item) && seen.Add(item.Id))
            .ToList();
    }

    /// <summary>
    /// 「ip」那几行（mac ipItems）：本机地址，再是外网地址。外网这次呼出里没查过、上次没查到的，等 0.3 s 再问（还在打字就撤掉）；
    /// 查到一家换一次那几行（可能多出一行：两家看到的不一样），选中留在原来那一项上（第一行外网的 id 不变）。
    /// </summary>
    private List<LauncherItem> IpItems()
    {
        var local = _ipLocal ??= IpAddresses.LocalItems();
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        foreach (var service in new[] { IpService.Domestic, IpService.Overseas })
        {
            if (_ipTasks.ContainsKey(service) ||
                (_ipLookups.TryGetValue(service, out var known) && known.State == IpLookupState.Found))
            {
                continue;
            }

            _ipLookups[service] = new IpLookup(IpLookupState.Pending);
            var cts = new CancellationTokenSource();
            _ipTasks[service] = cts;
            _ = Task.Run(async () =>
            {
                string? address;
                try
                {
                    await Task.Delay(LauncherIp.LookupDelayMs, cts.Token).ConfigureAwait(false);
                    address = await IpAddresses.LookUpAsync(service, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                dispatcher?.TryEnqueue(() =>
                {
                    if (cts.IsCancellationRequested || !_ipTasks.TryGetValue(service, out var current) || current != cts)
                    {
                        return;
                    }

                    _ipTasks.Remove(service);
                    _ipLookups[service] = address is null ? new IpLookup(IpLookupState.Failed) : new IpLookup(IpLookupState.Found, address);
                    var start = Results.FindIndex(item => item.Kind == LauncherKind.Ip);
                    if (start < 0)
                    {
                        return;
                    }

                    var rest = Results.Where(item => item.Kind != LauncherKind.Ip).ToList();
                    rest.InsertRange(Math.Min(start, rest.Count), local.Concat(LauncherIp.PublicItems(_ipLookups)));
                    Results = rest;
                    ResultsChanged(null);
                });
            });
        }

        return local.Concat(LauncherIp.PublicItems(_ipLookups)).ToList();
    }

    /// <summary>撤掉还在等 / 在查的外网查询（查到的、没查到的留着）。</summary>
    private void CancelIpLookups()
    {
        foreach (var (service, cts) in _ipTasks)
        {
            cts.Cancel();
            _ipLookups.Remove(service);
        }

        _ipTasks.Clear();
    }

    /// <summary>呼出、收起时全清：这期间可能换了网络，再输 ip 重读重查。</summary>
    private void ResetIp()
    {
        CancelIpLookups();
        _ipLookups.Clear();
        _ipLocal = null;
        CancelRatesFetch();
        _ratesFailed = false;
    }

    // ---- 汇率换算（PLAN-v12 N1，照 mac LauncherModel 的 rates / ratesTask）

    private ExchangeRates.Table? Rates
    {
        get
        {
            if (!_ratesLoaded)
            {
                _ratesLoaded = true;
                _rates = ExchangeRateStore.Load();
            }

            return _rates;
        }
    }

    /// <summary>本机地区的货币（只写一种货币时换成它）：系统地区的货币不在表里时按人民币。</summary>
    private static string HomeCurrency
    {
        get
        {
            try
            {
                return ExchangeRates.HomeOr(System.Globalization.RegionInfo.CurrentRegion.ISOCurrencySymbol);
            }
            catch (ArgumentException)
            {
                return ExchangeRates.HomeOr(null);
            }
        }
    }

    /// <summary>计算那一行：算得出来就是结果；是汇率换算、可还没有汇率表时是「正在取汇率…」/「没取到汇率」占位行（不能粘贴）。</summary>
    /// <summary>计算那一行；currency：「命令」表里汇率换算开着（关掉 = 不换算货币、不取汇率表，算式照算）。</summary>
    private LauncherItem? CalculationRow(string query, bool currency = true)
    {
        if (Calculator.ItemFor(query, currency ? Rates : null, HomeCurrency) is { } item)
        {
            return item;
        }

        return currency && Rates is null && ExchangeRates.RequestFor(query) is not null
            ? ExchangeRates.Placeholder(query, _ratesFailed)
            : null;
    }

    /// <summary>
    /// 计算那一行要粘贴 / 复制时按这一刻再算一遍（PLAN-v41 R208，mac refreshed）：时区和日期跟着钟走，启动器开着放一会儿，
    /// 「东京时间」不粘出列出来那一刻的钟点；算不出来（汇率还没表）就用列出来的那份。
    /// </summary>
    private LauncherItem Refreshed(LauncherItem item)
        => item.Kind == LauncherKind.Calculation && item.Payload is not null &&
           Calculator.ResultFor(item.Target, Rates, HomeCurrency) is { } result
            ? item with { Payload = result.Payload }
            : item;

    /// <summary>
    /// 是汇率换算、又没有表或表过期了：停 0.3 s 再取（还在打字就撤掉），取到存起来、换掉计算那一行；过期的表取到之前照旧用。
    /// 没取到时占位行写「没取到汇率」，下次再打字再试。
    /// </summary>
    private void StartRatesFetchIfStale(string query)
    {
        if (_ratesCts is not null || ExchangeRates.RequestFor(query) is null ||
            (Rates is { } table && !ExchangeRates.IsStale(table, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())))
        {
            return;
        }

        _ratesFailed = false;
        var cts = new CancellationTokenSource();
        _ratesCts = cts;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(async () =>
        {
            ExchangeRates.Table? fetched;
            try
            {
                await Task.Delay(ExchangeRates.FetchDelayMs, cts.Token).ConfigureAwait(false);
                fetched = await ExchangeRateStore.FetchAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (fetched is not null)
            {
                ExchangeRateStore.Save(fetched);
            }

            dispatcher?.TryEnqueue(() =>
            {
                // 取到了就换上（已经写了盘），撤掉的那次也是：不然下一次打字又联网取一遍。
                if (fetched is not null)
                {
                    _rates = fetched;
                    _ratesLoaded = true;
                }

                if (cts.IsCancellationRequested || _ratesCts != cts)
                {
                    return;
                }

                _ratesCts = null;
                _ratesFailed = fetched is null;

                // 计算那一行换成结果（或「没取到汇率」）；还在列表里才换，选中照旧。取到的表里没有这种货币时也是「没取到汇率」
                // （mac calculationRow(query) ?? placeholder(failed: true)；不然「正在取汇率…」一直挂着）。
                var index = Results.FindIndex(item => item.Kind == LauncherKind.Calculation);
                var current = Query.Trim();
                if (index < 0 ||
                    (CalculationRow(current) ?? (ExchangeRates.RequestFor(current) is not null ? ExchangeRates.Placeholder(current, true) : null))
                    is not { } row)
                {
                    return;
                }

                var updated = Results.ToList();
                updated[index] = row;
                Results = updated;
                ResultsChanged(null);
            });
        });
    }

    private void CancelRatesFetch()
    {
        _ratesCts?.Cancel();
        _ratesCts = null;
    }

    /// <summary>用了一次汇率换算（Enter 粘贴、复制）：它的两种货币记成用过的，候选里排最前（这台电脑自己的，不导出）。</summary>
    private static void RememberCurrencies(string query)
    {
        var settings = SettingsService.Current;
        var recents = settings.LauncherRecentCurrencies ?? new List<string>();
        var updated = ExchangeRates.Remembering(query, recents, HomeCurrency);
        if (!updated.SequenceEqual(recents))
        {
            settings.LauncherRecentCurrencies = updated;
            SettingsService.Save();
        }
    }

    /// <summary>
    /// 「fy 单词」的释义（mac 体检 D10 用系统词典的第一条）：Windows 没有系统词典，取本机翻译历史 / 生词本里这个词上一次的译文
    /// （生词本里的优先）；只给「一个词」（WordLookup.IsWord，同查词模式）查，没翻过的不显示。查本机的库，几条记录，不联网。
    /// </summary>
    private static string Definition(string text)
        => WordLookup.IsWord(text) ? TranslationHistory.Instance?.LatestResult(text) ?? string.Empty : string.Empty;

    /// <summary>浏览历史里匹配上的（mac visited）：去掉已经是书签 / 用过的网址，只按名字排、不加使用分，最多 5 行；副标题拼上多久前。</summary>
    private static List<LauncherItem> Visited(
        string query, string[] tokens, IReadOnlyList<LauncherItem> bookmarks, List<LauncherItem> used, long now)
    {
        var pages = BrowserIndex.History;
        if (pages.Count == 0)
        {
            return new List<LauncherItem>();
        }

        var known = new HashSet<string>(bookmarks.Concat(used).Select(item => item.Target), StringComparer.OrdinalIgnoreCase);
        var candidates = pages.Where(page => LauncherMatch.MayMatch(tokens, page) && !known.Contains(page.Target)).ToList();
        return LauncherMatch.Rank(candidates, query)
            .Take(HistoryLimit)
            .Select(item => item with { Subtitle = LauncherText.HistorySubtitle(item.Subtitle, item.VisitedAt, now) })
            .ToList();
    }

    /// <summary>
    /// 用过的网址 / 文件（mac usedLocations）：靠使用记录找回来；和书签同一网址时只留书签；从书签 / 快捷链接打开的不找回
    /// （PLAN-v16 L2：浏览器里删了就搜不到）。
    /// </summary>
    private static List<LauncherItem> UsedLocations(IReadOnlyList<LauncherItem> bookmarks)
    {
        if (LauncherUsageStore.Instance is not { } store)
        {
            return new List<LauncherItem>();
        }

        var bookmarked = new HashSet<string>(bookmarks.Select(item => item.Target), StringComparer.OrdinalIgnoreCase);
        return store.UsedLocations()
            .Where(row => LauncherHome.IsUsedLocation(row.Query, row.Kind, row.Target, row.Listed, bookmarked))
            .Select(row => Location(LauncherUsageStore.KindFromText(row.Kind), row.Target, row.Title))
            .ToList();
    }

    /// <summary>网址 / 文件：不在任何目录里，按记下的标题还原。</summary>
    private static LauncherItem Location(LauncherKind kind, string target, string title) => new()
    {
        Kind = kind,
        Target = target,
        Title = title,
        Subtitle = LauncherText.MiddleEllipsis(target),
        Names = new List<string> { LauncherMatch.Fold(title), LauncherMatch.Fold(target) }.Distinct().ToList(),
        // 不在这里碰盘：每打一个字对每个用过的路径都要来一遍（PathFacts，PLAN-v49 L3）
        IsFolder = kind == LauncherKind.Path && PathFacts.IsFolder(target),
    };

    /// <summary>
    /// 空查询：先收藏（藏起还原不出来的），再按全局使用分用常用补足 8 行。设置里关掉「空搜索框里列出常用」时只有收藏
    /// （PLAN-v16 L1，issue #2；使用记录照记、照样给排序加成）。从书签 / 快捷链接打开的只从它们现在的列表里找（L2）。
    /// </summary>
    private List<LauncherItem> Home()
    {
        var store = LauncherUsageStore.Instance;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        List<LauncherItem>? listed = null;
        List<LauncherItem> Listed() => listed ??= BrowserIndex.Bookmarks.Concat(WebSearch.QuicklinkItems(Engines)).ToList();
        var frequent = store is null || !SettingsService.Current.LauncherShowsFrequent
            ? Enumerable.Empty<LauncherItem?>()
            : store.Top(64, now).Select(row => row.Listed
                ? LauncherHome.RestoreListed(LauncherUsageStore.KindFromText(row.Kind), row.Target, Listed())
                : Restore(LauncherUsageStore.KindFromText(row.Kind), row.Target, row.Title));
        var (items, favoriteCount) = LauncherHome.Merge(VisibleFavorites(), frequent);
        FavoriteCount = favoriteCount;
        _suggestsApps = false;
        // 还原得出来的常用一条都没有（新装、清空过）：「常用」先列系统记的最近运行的应用（PLAN-v29 L1，mac a200851e），用过一次就换成自己的记录；
        // 这次呼出里移除过常用的不换（删掉最后一条时首页突然冒出另一列会吓人）
        if (SettingsService.Current.LauncherShowsFrequent && items.Count == favoriteCount && !_bareHome && AppCatalog.Instance is { } catalog)
        {
            var picks = LauncherHome.MostUsedApps(catalog.Apps, LauncherHome.RecentLimit + items.Count, Environment.ProcessPath)
                .Where(app => items.All(item => item.Id != app.Id))
                .Take(Math.Max(0, LauncherHome.RecentLimit - items.Count))
                .ToList();
            _suggestsApps = picks.Count > 0;
            items.AddRange(picks);
        }

        return items;
    }

    /// <summary>还原得出来的收藏（按顺序；还原不出来的是 null = 藏起来、不删）。</summary>
    private IEnumerable<LauncherItem?> VisibleFavorites()
    {
        if (LauncherFavorites.Instance is not { } favorites)
        {
            yield break;
        }

        foreach (var favorite in favorites.Load())
        {
            yield return Enum.TryParse<LauncherKind>(favorite.Kind, out var kind)
                ? Restore(kind, favorite.Target, favorite.Title)
                : null;
        }
    }

    private LauncherItem? Restore(LauncherKind kind, string target, string title) => kind switch
    {
        LauncherKind.App => AppCatalog.Instance?.Find(target),
        LauncherKind.Setting => SettingsPages.Find(target),
        LauncherKind.Command => SystemCommands.Find(target),
        LauncherKind.Script => Scripts.FirstOrDefault(script => string.Equals(script.Path, target, StringComparison.OrdinalIgnoreCase)) is { } script
            ? ScriptItem(script)
            : null,
        LauncherKind.Action => LauncherActions.Find(target),
        LauncherKind.Url => Location(kind, target, title),
        LauncherKind.Path => PathFacts.IsMissing(target) ? null : Location(kind, target, title),
        _ => null,
    };

    // ---- 文件搜索、带对象模式（异步）

    /// <summary>
    /// 后台结果到了时停在哪一行：接着上次的查询呼出、还没自己挪过选中时，回到上次那一行（L4：打开文件后再呼出，文件结果是后到的）；
    /// 路径模式往上走、那个文件夹刚读到时，是来的那一支（GoToPath）。
    /// </summary>
    private string? KeptRow => UserMovedSelection ? null : _pathBranch ?? (ResumesQuery ? KeptSelection : null);

    // ---- 路径模式（PLAN-v26 L1）

    private static PathBrowse.Parsed? PathQuery(string query)
        => PathBrowse.Parse(query, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable);

    /// <summary>
    /// 列出输入的那个文件夹（PLAN-v41 复查 L24、PLAN-v69，mac showPath）：读过就按没打完的那段筛，没读过先在后台读（读好了重搜一遍）；没打完的那段
    /// 正好是里面的一个文件夹就当进到它里面。列整个文件夹时第一行是面包屑（Enter 打开它），固定在列表上面（PinnedRows）；都不写副标题和种类，最多 200 行、
    /// 多的最后一行「还有 N 项」。还没读到时先留着上一次的结果，0.15 s 还没到才清空、写「正在读取…」。
    /// </summary>
    private void BrowsePath(PathBrowse.Parsed browse)
    {
        if (ListingOf(browse.Folder) is not { } listing)
        {
            KeepWhileReading();
            return;
        }

        var (folder, typed, partial) = (browse.Folder, browse.Typed, browse.Partial);
        if (listing.Entries is { } siblings && PathBrowse.FolderNamed(partial, siblings) is { } inside)
        {
            folder += inside.Name + "\\";
            typed += inside.Name + "\\";
            partial = string.Empty;
            if (ListingOf(folder) is not { } inner)
            {
                KeepWhileReading();
                return;
            }

            listing = inner;
        }

        StopPathWait();
        var rows = new List<LauncherItem>();
        if (listing.Entries is not { } entries)
        {
            // 不在了的文件夹不出面包屑那一行；没有权限、没反应的到资源管理器里看（它会问要不要用管理员权限继续）
            if (!listing.Missing)
            {
                if (partial.Length == 0)
                {
                    rows.Add(PathFolderRow(folder, typed, showsHidden: null));
                }

                rows.Add(new LauncherItem
                {
                    Kind = LauncherKind.Prompt,
                    Target = PathBrowse.OpenPrefix + folder,
                    Title = listing.Problem ?? T("读不出这个文件夹"),
                });
            }

            Results = rows;
            EmptyText = T("找不到「{0}」", PathBrowse.Location(typed));
            return;
        }

        var showsHidden = SettingsService.Current.LauncherPathHidden;
        var (picked, total) = PathBrowse.Pick(entries, partial, folder, showsHidden);
        if (partial.Length == 0)
        {
            rows.Add(PathFolderRow(folder, typed, PathBrowse.HasHidden(entries) ? showsHidden : null));
        }

        rows.AddRange(picked.Select(entry => new LauncherItem
        {
            Kind = LauncherKind.Path,
            Target = folder + entry.Name,
            Title = entry.Name,
            Completion = PathBrowse.Completion(typed, entry),
            IsFileResult = true,
            IsFolder = entry.IsFolder,
            IsPathEntry = true,
            IsHiddenEntry = entry.IsHidden,
        }));
        if (total > picked.Count)
        {
            rows.Add(new LauncherItem
            {
                Kind = LauncherKind.Prompt,
                Target = PathBrowse.OpenPrefix + folder,
                Title = T("还有 {0} 项", total - picked.Count),
            });
        }

        Results = rows;
        EmptyText = T("没有名字里有「{0}」的项", partial);
    }

    /// <summary>第一行：这个文件夹自己（mac pathFolderRow），行里画面包屑；showsHidden 给 null 时行尾没有眼睛。</summary>
    private static LauncherItem PathFolderRow(string folder, string typed, bool? showsHidden)
    {
        var crumbs = PathBrowse.Crumbs(folder, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        return new LauncherItem
        {
            Kind = LauncherKind.Path,
            Target = folder,
            Title = crumbs.Count > 0 ? crumbs[^1].Name : folder,
            Completion = typed,
            IsFileResult = true,
            IsFolder = true,
            Crumbs = crumbs,
            ShowsHidden = showsHidden,
        };
    }

    /// <summary>前几行固定在列表上面、不跟着滚：路径模式的面包屑（0 或 1 行，mac pinnedRows）。</summary>
    public int PinnedRows => Results.Count > 0 && Results[0].Crumbs is not null ? 1 : 0;

    /// <summary>往上走时来的那一支（结果的编号）：要的文件夹还没读到就先记着，读到了选中它；搜索框的字一变就不算了。</summary>
    private string? _pathBranch;

    /// <summary>
    /// 点面包屑的一截、文件夹行尾的箭头，和往上走的几个键：搜那个文件夹。往上走时交回来的那一支，面板选中它，Tab 就能回去（mac goToPath）。
    /// </summary>
    public string? GoToPath(string path)
    {
        var from = PathQuery(Query) is { } old ? old.Folder + old.Partial : null;
        Search(path);
        _pathBranch = from is not null && PathQuery(path) is { } now && PathBrowse.Branch(from, now.Folder) is { } branch
            ? new LauncherItem { Kind = LauncherKind.Path, Target = branch }.Id
            : null;
        return _pathBranch;
    }

    /// <summary>上一级（搜索框里换成什么）；不在路径模式、已经到了根是 null。</summary>
    public string? PathAbove => InPathMode ? PathBrowse.Up(Query, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) : null;

    /// <summary>Backspace 退一级：列着一个文件夹的时候才是（不存在的文件夹里照常改错字，mac goesUpOnDelete）。</summary>
    public bool GoesUpOnDelete
        => PinnedRows > 0 && PathBrowse.GoesUpOnDelete(Query, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    /// <summary>第一行末尾有没有那只眼睛：在筛选、里面没有隐藏的、读不出来时没有，Ctrl+Shift+. 也就不管用（mac offersPathHidden）。</summary>
    public bool OffersPathHidden => InPathMode && Results.Count > 0 && Results[0].ShowsHidden is not null;

    /// <summary>拨那只眼睛 / Ctrl+Shift+.：收起或列出隐藏的项，记住；选中留在原来那一项（keep）上，收起来了就回到第一行。</summary>
    public void TogglePathHidden(string? keep)
    {
        if (!OffersPathHidden)
        {
            Beep();
            return;
        }

        SettingsService.Current.LauncherPathHidden = !SettingsService.Current.LauncherPathHidden;
        SettingsService.Save();
        Search(Query);
        ResultsChanged(keep);
    }

    private void KeepWhileReading()
    {
        Groups = _groupsBefore;
        _pathPending = true;
        WaitForPath();
    }

    /// <summary>要的文件夹还没读到：结果先不动，0.15 s 还没读到才清空、写「正在读取…」（mac waitForPath）。</summary>
    private void WaitForPath()
    {
        if (_pathWaitCts is not null)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _pathWaitCts = cts;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Delay(150, cts.Token).ContinueWith(task => dispatcher?.TryEnqueue(() =>
        {
            if (task.IsCanceled || cts.IsCancellationRequested || !_shown || !InPathMode)
            {
                return;
            }

            _pathWaitCts = null;
            Results = new List<LauncherItem>();
            Groups = new List<LauncherGroup>();
            EmptyText = T("正在读取…");
            ResultsChanged(null);
        }), TaskScheduler.Default);
    }

    private void StopPathWait()
    {
        _pathWaitCts?.Cancel();
        _pathWaitCts = null;
        _pathPending = false;
    }

    /// <summary>读过的文件夹作废（里面的东西可能变了）；还在读的、往上走来的那一支都不要了。</summary>
    private void ForgetPaths()
    {
        _pathBranch = null;
        _pathListings.Clear();
        _pathReads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 这个文件夹读到的东西；没读过就在线程池上读（不卡打字，读到了重搜），先交回 null。网络路径（\\）1 秒没回就不等了（L1）。
    /// </summary>
    private PathListing? ListingOf(string folder)
    {
        if (_pathListings.TryGetValue(folder, out var known))
        {
            return known;
        }

        var reads = _pathReads;
        if (!reads.Add(folder))
        {
            return null;
        }

        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        void Done(PathListing listing) => dispatcher?.TryEnqueue(() =>
        {
            // 作废过了、超时那一份先到了的不要
            if (reads != _pathReads || !reads.Remove(folder))
            {
                return;
            }

            _pathListings[folder] = listing;
            if (_shown && InPathMode)
            {
                // 选回哪一行：回到原来的路径模式时收起前那一行；等着读的时候挪过选中的，留在挪到的那一行（面板按 null 自己留）
                Search(Query);
                ResultsChanged(KeptRow);
            }
        });

        _ = Task.Run(() => Done(ReadEntries(folder)));
        if (folder.StartsWith(@"\\", StringComparison.Ordinal))
        {
            _ = Task.Delay(1000).ContinueWith(_ => Done(new PathListing(null, T("这个网络文件夹 1 秒内没有回应"))), TaskScheduler.Default);
        }

        return null;
    }

    private static PathListing ReadEntries(string folder)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return new PathListing(null, Missing: true);
            }

            var entries = new List<PathBrowse.Entry>();
            var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = 0 };
            foreach (var info in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
            {
                entries.Add(new PathBrowse.Entry(info.Name, (info.Attributes & FileAttributes.Directory) != 0,
                    PathBrowse.IsHidden(info.Name, info.Attributes), PathBrowse.IsProtected(info.Attributes)));
                // ponytail：几万项的文件夹只读前两万项（筛之前），再多的要换成边读边列
                if (entries.Count >= 20_000)
                {
                    break;
                }
            }

            return new PathListing(PathBrowse.Sorted(entries));
        }
        catch (UnauthorizedAccessException)
        {
            return new PathListing(null, T("没有权限查看「{0}」里的东西", Path.GetFileName(folder.TrimEnd('\\')) is { Length: > 0 } name ? name : folder));
        }
        catch (Exception ex)
        {
            Log.Warn($"launcher.path-read {ex.GetType().Name}");
            return new PathListing(null, T("读不出这个文件夹"));
        }
    }

    // ---- 文件的几样（PLAN-v26 L2、L3）：在终端中打开、拷贝文件、复制 PowerShell 写法的路径，多选时一起打开 / 显示 / 复制 / 删

    /// <summary>
    /// 这一行是文件、文件夹（mac isPathRow）：能在终端里打开、拷贝成文件、拖出去、勾上。不碰盘（可能在断开的网络盘上）：用过的、收藏的看后台
    /// 查过的那一份（PathFacts），真不在了的做的时候再说。
    /// </summary>
    public static bool IsFileRow(LauncherItem item) => item.Kind == LauncherKind.Path && !PathFacts.IsMissing(item.Target);

    /// <summary>
    /// 对着文件搜索、路径模式里的一行做了事（打开、显示、在终端中打开、复制、拷贝、拖出去）：收起后 90 秒内再呼出回到原来的搜索——
    /// 同一次搜索常要连开几个（mac ranFile）。
    /// </summary>
    private void RanOn(LauncherItem item) => _executedFile = item.Kind == LauncherKind.Path && (Mode.IsFileMode() || InPathMode);

    /// <summary>Ctrl+T：在终端中打开（文件夹就是它，文件是它所在的文件夹）。</summary>
    public void OpenInTerminal(LauncherItem item)
    {
        RanOn(item);
        // 不在界面线程上问盘（断了的网络盘要等好几秒，PLAN-v76 R518）：列的时候就知道是不是文件夹，收藏、常用的看 PathFacts
        var folder = item.IsFolder || PathFacts.IsFolder(item.Target) ? item.Target : Path.GetDirectoryName(item.Target);
        if (folder is null)
        {
            Beep();
            return;
        }

        Close();
        if (LauncherOpeners.OpenTerminal(folder) is { } error)
        {
            NoticeHost.Show(T("没能打开终端"), error, NoticeTone.Error);
        }
    }

    /// <summary>Ctrl+Shift+C：把文件本身拷进剪贴板（在资源管理器里能粘贴；剪贴板历史照常记）。</summary>
    public void CopyFiles(IReadOnlyList<LauncherItem> items)
    {
        var paths = items.Where(IsFileRow).Select(item => item.Target).ToList();
        if (paths.Count == 0)
        {
            Beep();
            return;
        }

        if (!ClipboardWriter.WriteFiles(paths))
        {
            NoticeHost.Show(T("没能拷贝"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        RanOn(items[0]);
        Close();
        NoticeHost.Show(paths.Count == 1 ? T("已拷贝文件") : T("已拷贝 {0} 个文件", paths.Count),
            paths.Count == 1 ? Path.GetFileName(paths[0].TrimEnd('\\')) : T("到资源管理器里粘贴"), NoticeTone.Success);
    }

    /// <summary>Ctrl+Alt+C：复制 PowerShell 写法的路径（单引号括起，多个用空格隔开）。</summary>
    public void CopyShellPaths(IReadOnlyList<LauncherItem> items)
        => CopyText(string.Join(" ", items.Where(item => item.Kind == LauncherKind.Path).Select(item => PathBrowse.PowerShellQuoted(item.Target))),
            "复制终端写法的路径", items.FirstOrDefault());

    /// <summary>多选时 Ctrl+C：一行一个路径。</summary>
    public void CopyPaths(IReadOnlyList<LauncherItem> items)
        => CopyText(string.Join("\r\n", items.Where(item => item.Kind == LauncherKind.Path).Select(item => item.Target)), "复制路径", items.FirstOrDefault());

    private void CopyText(string text, string title, LauncherItem? item = null)
    {
        if (item is not null)
        {
            RanOn(item);
        }

        if (text.Length == 0)
        {
            Beep();
            return;
        }

        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        Close();
        NoticeHost.Show(CopiedTitle(title), LauncherText.MiddleEllipsis(text, 80), NoticeTone.Success);
    }

    /// <summary>
    /// 多选时 Enter（commandKey：Ctrl+Enter），和单个同一个分法（RevealsOnReturn，看第一个，mac runChecked）：平时一起打开，
    /// find 模式一起在资源管理器里显示；Ctrl+Enter 反过来。
    /// </summary>
    public void RunMany(IReadOnlyList<LauncherItem> items, bool commandKey = false)
    {
        if (RevealsMany(items, commandKey))
        {
            // 同单个：find 模式的 Enter 记使用，Ctrl+Enter 不记
            RevealAll(items, record: !commandKey);
        }
        else
        {
            OpenAll(items);
        }
    }

    /// <summary>勾着几个时 Enter / Ctrl+Enter 那一项的字（底栏和 Ctrl+K 同一套，mac checkedPrimaryTitle）。</summary>
    public string ManyTitle(IReadOnlyList<LauncherItem> items, bool commandKey = false)
        => RevealsMany(items, commandKey) ? T("在资源管理器中显示 {0} 个", items.Count) : T("打开 {0} 个", items.Count);

    private bool RevealsMany(IReadOnlyList<LauncherItem> items, bool commandKey)
        => items.Count > 0 && RevealsOnReturn(items[0]) != commandKey;

    /// <summary>一起打开（一个打不开不挡别的，最后说哪几个没打开）。</summary>
    private void OpenAll(IReadOnlyList<LauncherItem> items)
    {
        var query = Query;
        RanOn(items[0]);
        Close();
        var failed = 0;
        foreach (var item in items)
        {
            if (LauncherOpeners.Start(item.Target) is null)
            {
                Record(item, query);
            }
            else
            {
                failed++;
            }
        }

        if (failed > 0)
        {
            NoticeHost.Show(T("有 {0} 个没能打开", failed), string.Empty, NoticeTone.Warning);
        }
    }

    /// <summary>一起在资源管理器里显示。</summary>
    private void RevealAll(IReadOnlyList<LauncherItem> items, bool record)
    {
        var query = Query;
        RanOn(items[0]);
        Close();
        foreach (var item in items)
        {
            if (record)
            {
                Record(item, query);
            }

            LauncherOpeners.Reveal(item.Target);
        }
    }

    /// <summary>
    /// 多选时 Ctrl+K 里的「移到回收站」：一个个删，删掉的从列表里拿掉；提示上一个「撤销」全部放回（PLAN-v30 §2，mac trashChecked）。
    /// 没删成的说一声，删成了的照样在回收站里。
    /// </summary>
    public void RecycleAll(IReadOnlyList<LauncherItem> items)
    {
        var removed = new HashSet<string>();
        var moved = new List<RecycledItem>();
        string? error = null;
        foreach (var item in items)
        {
            if (LauncherOpeners.Recycle(item.Target, out var recycled) is { } problem)
            {
                error ??= problem;
            }
            else
            {
                removed.Add(item.Id);
                if (recycled is not null)
                {
                    moved.Add(recycled);
                }
            }
        }

        if (removed.Count == 0)
        {
            NoticeHost.Show(T("没能移到回收站"), error ?? string.Empty, NoticeTone.Error);
            return;
        }

        // 读过的文件夹内容作废（删的可能就在正在列的文件夹里）
        ForgetPaths();
        RemoveRows(removed);
        var undo = moved.Count == 0
            ? Array.Empty<NoticeAction>()
            : new[] { new NoticeAction(T("撤销"), () => PutBackAll(moved)) };
        NoticeHost.ShowWith(error is null ? T("已把 {0} 项移到回收站", removed.Count) : T("移到回收站 {0} 项，有的没删成", removed.Count),
            error ?? (moved.Count == 0 ? T("在回收站里能还原") : string.Empty), error is null ? NoticeTone.Success : NoticeTone.Warning, error is null ? Glyphs.Delete : null, null, undo);
    }

    /// <summary>多选「移到回收站」的「撤销」：能放回的都放回，原处有同名的、原来的文件夹不在了的跳过并说一声（mac 同）。</summary>
    private void PutBackAll(IReadOnlyList<RecycledItem> moved)
    {
        var back = moved.Count(item => LauncherOpeners.PutBack(item) is null);
        if (back == moved.Count)
        {
            NoticeHost.ShowWith(T("已放回 {0} 项", back), string.Empty, NoticeTone.Success, Glyphs.Undo, null);
        }
        else
        {
            NoticeHost.Show(T("放回了 {0} 项", back), T("有的原处已经有同名的了、或者原来的文件夹不在了"), NoticeTone.Warning);
        }

        AfterPutBack();
    }

    /// <summary>放回之后：读过的文件夹作废；开着就按现在的查询重搜（收起着不搜，下次呼出自己会搜，同「关掉这条命令」的撤销）。</summary>
    private void AfterPutBack()
    {
        ForgetPaths();
        if (_shown)
        {
            Search(Query);
            ResultsChanged(null);
        }
    }

    /// <summary>
    /// 多选时的 Ctrl+K（L3；点在勾着的行上的右键同一份，mac checkedActions）：一起打开 / 显示（find 模式对调）/ 复制路径 / 拷贝文件 /
    /// 复制终端写法 / 移到回收站（勾着的里面有系统文件夹本身这类不给移的时没有这一项，PLAN-v30 §3，mac 同）。
    /// </summary>
    public List<PaletteItem> ActionsForMany(IReadOnlyList<LauncherItem> items)
    {
        PaletteItem OnReturn(bool commandKey) => new(ManyTitle(items, commandKey),
            RevealsMany(items, commandKey) ? Glyphs.Folder : Glyphs.OpenInNewWindow, 0, () => RunMany(items, commandKey),
            commandKey ? "Ctrl+Enter" : "Enter");
        var actions = new List<PaletteItem>
        {
            OnReturn(commandKey: false),
            OnReturn(commandKey: true),
            new(T("复制路径"), Glyphs.Link, 2, () => CopyPaths(items), "Ctrl+C"),
            new(T("拷贝文件"), Glyphs.Copy, 2, () => CopyFiles(items), "Ctrl+Shift+C"),
            new(T("复制终端写法的路径"), Glyphs.CommandPrompt, 2, () => CopyShellPaths(items), "Ctrl+Alt+C"),
        };
        if (items.All(item => LauncherOpeners.CanRecycle(item.Target)))
        {
            actions.Add(new(T("移到回收站"), Glyphs.Delete, 4, () => RecycleAll(items), Danger: true));
        }

        return actions;
    }

    private void SearchFiles()
    {
        var terms = Terms;
        if (LauncherCommands.IsTooShort(terms))
        {
            _filesCts?.Cancel();
            _filesQuery = null;
            _filesListed = null;
            Results = new List<LauncherItem>();
            EmptyText = LauncherCommands.EmptyText(Mode, terms, loading: false);
            return;
        }

        if (LauncherCommands.GroupTitle(Mode, terms) is { } title)
        {
            Groups = new List<LauncherGroup> { new(0, title) };
        }

        var key = Mode + "\n" + terms;
        if (_filesQuery == key)
        {
            return;
        }

        // 查询还在跑时留着上一次的文件结果（免得列表先空再长）。
        _filesQuery = key;
        if (Results.All(item => !item.IsFileResult))
        {
            Results = new List<LauncherItem>();
        }

        EmptyText = LauncherCommands.EmptyText(Mode, terms, loading: true);
        _filesCts?.Cancel();
        var cts = new CancellationTokenSource();
        _filesCts = cts;
        var mode = Mode;
        var useEverything = SettingsService.Current.LauncherUseEverything;
        var folders = FileSearch.Folders();
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        void Show(List<LauncherItem> items, bool loading) => dispatcher?.TryEnqueue(() =>
        {
            if (cts.IsCancellationRequested || _filesQuery != key)
            {
                return;
            }

            ShowFiles(mode, terms, items, loading);
            _filesListed = key;
            ResultsChanged(KeptRow);
            RunFirstIfWaiting();
        });
        _ = Task.Run(async () =>
        {
            List<LauncherItem> items;
            try
            {
                // 打字时别每个字都查一遍。
                await Task.Delay(180, cts.Token);
                if (terms.Length == 0)
                {
                    items = FileSearch.Recent(20).Select(FileItem).ToList();
                }
                else
                {
                    // 另加的文件夹（外接盘、网络盘）还要再扫几秒时，先把别处搜到的列出来，扫完再换上全部的（PLAN-v49 L2，mac 也是一批批到）。
                    // 最后一行是说明（服务没开、还在建索引、哪些盘不在索引里；PLAN-v25 F9），不算文件结果
                    var outcome = await FileSearch.SearchAsync(terms, useEverything, folders,
                        firstBatch: early => Show(early.Paths.Select(FileItem).ToList(), loading: true), cts.Token);
                    items = outcome.Paths.Select(FileItem).ToList();
                    if (outcome.Hint is { } hint)
                    {
                        items.Add(hint);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log.Warn($"launcher.files-failed {ex.GetType().Name}");
                items = new List<LauncherItem>();
            }

            Show(items, loading: false);
        });
    }

    /// <summary>查到之前按过 Enter：执行这次的第一条（只有提示行时接着等下一批，mac runFirstIfWaiting）。</summary>
    private void RunFirstIfWaiting()
    {
        if (!_runsWhenListed || Results.FirstOrDefault() is not { Kind: not LauncherKind.Prompt } first)
        {
            return;
        }

        _runsWhenListed = false;
        Execute(first);
    }

    /// <summary>眼前的第一条还是上一个词的文件：新的还没查到（mac isStaleFile）。自己挪过选中的是看着它按的，不算。</summary>
    private bool IsStaleFile(LauncherItem item)
        => LauncherStale.IsStale(_filesQuery, _filesListed, UserMovedSelection, Results.Count > 0 && Results[0].Id == item.Id);

    /// <summary>列表脚本的这一行还在等结果（看得见的是上一次的、或者「正在运行…」；Core ScriptText.IsListPending）。</summary>
    public bool IsPending(LauncherItem item) => ScriptText.IsListPending(item.Target, _listPending?.Split(ListKeySeparator)[0], _listResult?.Path);

    /// <summary>应用目录，起了别名的把别名加进能搜的名字（PLAN-v27 B5，同 mac：打别名的开头、拼音也能搜到；输完整的别名照旧排第一）。</summary>
    private static IEnumerable<LauncherItem> AppsWithAliases(AppCatalog catalog)
        => SettingsService.Current.LauncherAppAliases is { Count: > 0 } aliases
            ? catalog.Apps.Select(app => AppAliases.Apply(app, aliases))
            : catalog.Apps;

    /// <summary>文件结果到了：前面放整句（连关键词）匹配到的应用 / 内置动作（「find my」照样能打开同名的应用）；空格开头的不放。</summary>
    private void ShowFiles(LauncherMode mode, string terms, List<LauncherItem> files, bool loading)
    {
        var whole = Query.Trim();
        var named = new List<LauncherItem>();
        if (terms.Length > 0 && Query.Length > 0 && !char.IsWhiteSpace(Query[0]))
        {
            var apps = new List<LauncherItem>();
            if (AppCatalog.Instance is { } catalog)
            {
                apps.AddRange(AppsWithAliases(catalog));
            }

            apps.AddRange(LauncherActions.Items());
            var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            named = LauncherMatch.Rank(apps, whole, item => LauncherUsageStore.Instance?.Boost(item, whole, now) ?? default);
        }

        var seen = new HashSet<string>();
        Results = named.Concat(files).Where(item => seen.Add(item.Id)).ToList();
        EmptyText = LauncherCommands.EmptyText(mode, terms, loading);
        Groups = LauncherCommands.GroupTitle(mode, terms) is { } title && Results.Count > 0
            ? new List<LauncherGroup> { new(0, title) }
            : new List<LauncherGroup>();
    }

    /// <summary>文件搜索的一行：标题是文件名，副标题是所在文件夹（从中间截），右边写扩展名或「文件夹」。线程池里调。</summary>
    private static LauncherItem FileItem(string path)
    {
        var folder = Directory.Exists(path);
        var name = Path.GetFileName(path.TrimEnd('\\'));
        var stem = folder ? name : Path.GetFileNameWithoutExtension(name);
        var pinyin = stem.Any(Pinyin.IsHan) ? Pinyin.For(stem) : null;
        return new LauncherItem
        {
            Kind = LauncherKind.Path,
            Target = path,
            Title = name.Length > 0 ? name : path,
            Subtitle = LauncherText.MiddleEllipsis(Path.GetDirectoryName(path) ?? string.Empty),
            Names = new[] { LauncherMatch.Fold(name), pinyin?.Full }
                .Where(value => !string.IsNullOrEmpty(value)).Select(value => value!).Distinct().ToList(),
            IsFileResult = true,
            IsFolder = folder,
        };
    }

    /// <summary>quit / hide / forcequit / kill / port：进模式时在后台列一次，之后按输入的词过滤（不加使用分）。</summary>
    private void ShowTargets()
    {
        var mode = Mode;
        if (_targets is null || _targetsMode != mode)
        {
            Results = new List<LauncherItem>();
            EmptyText = LauncherCommands.EmptyText(mode, Terms, loading: true);
            if (_targetsMode == mode && _targetsCts is { IsCancellationRequested: false })
            {
                return; // 同一个关键词还在列，等它（打字不重列）。
            }

            _targetsCts?.Cancel();
            var cts = new CancellationTokenSource();
            _targetsCts = cts;
            _targetsMode = mode;
            _targets = null;
            var foreground = (int)Foreground.PidOf(OverlayHost.PasteTarget);
            var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            _ = Task.Run(() =>
            {
                List<LauncherItem> items;
                try
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var snapshot = RunningProcesses.Take(foreground);
                    items = mode switch
                    {
                        LauncherMode.Kill => RunningProcesses.KillTargets(snapshot),
                        LauncherMode.Port => RunningProcesses.PortTargets(snapshot),
                        _ => RunningProcesses.AppTargets(snapshot, mode, LauncherCommands.Keyword(mode)),
                    };
                    Log.Info($"launcher.targets mode={mode} ms={watch.ElapsedMilliseconds} processes={snapshot.Processes.Count} rows={items.Count}");
                }
                catch (Exception ex)
                {
                    Log.Warn($"launcher.targets-failed {ex.GetType().Name}");
                    items = new List<LauncherItem>();
                }

                dispatcher?.TryEnqueue(() =>
                {
                    if (cts.IsCancellationRequested || _targetsMode != mode || Mode != mode)
                    {
                        return;
                    }

                    _targets = items;
                    ShowTargets();
                    ResultsChanged(null);
                });
            });
            return;
        }

        Results = LauncherCommands.FilterTargets(_targets, mode, Terms);
        EmptyText = LauncherCommands.EmptyText(mode, Terms, loading: false);
        Groups = LauncherCommands.GroupTitle(mode, Terms) is { } title && Results.Count > 0
            ? new List<LauncherGroup> { new(0, title) }
            : new List<LauncherGroup>();
    }

    // ---- 上膛

    public bool IsArmed(LauncherItem item) => _armed?.Id == item.Id;

    /// <summary>上膛后选中行的副标题；没上膛是 null。</summary>
    public string? ArmedText(LauncherItem item) => _armed is { } armed && armed.Id == item.Id ? armed.Text : null;

    /// <summary>上膛的那一项（Ctrl+1–9 执行的不一定是选中行：面板据此先选中它，提示才看得见）。</summary>
    public string? ArmedId => _armed?.Id;

    /// <summary>移动选中、点别的行、Esc：撤掉上膛。返回刚才有没有上膛。</summary>
    public bool Disarm()
    {
        var was = _armed is not null;
        _armed = null;
        return was;
    }

    /// <summary>移动、Esc 之后不能再撤销移除常用（mac）。</summary>
    public void DropUndo() => _forgotten = null;

    /// <summary>不可撤销的：第一下只上膛（副标题换成确认提示、播报），同一行同一个键再按一次才放行；按住不放的连发不算。</summary>
    private bool Confirm(LauncherItem item, bool commandKey, string text)
    {
        var armed = new Armed(item.Id, commandKey, text);
        if (_armed == armed)
        {
            if (KeyRepeat)
            {
                return false;
            }

            _armed = null;
            return true;
        }

        _armed = armed;
        Announce(text);
        return false;
    }

    // ---- 执行

    /// <summary>执行了东西、面板跟着收起：这次的查询不留。</summary>
    private void Close()
    {
        Executed = true;
        HidePanel();
    }

    /// <summary>不经过启动器做的事（快捷键）：它开着就收起、这次的查询不留；没开着不动（mac runWithoutPanel）。</summary>
    public void CloseIfShown()
    {
        if (_shown)
        {
            Close();
        }
    }

    // ---- 拖出去（PLAN-v69，mac 11555c43 dragged / didDrop）

    /// <summary>
    /// 拖起这一行时一起拖的（mac dragged）：它是勾着的之一 = 勾着的全部，否则只它自己；拖不了的（应用、网址、整块盘）给空表。不改选中、不改勾。
    /// </summary>
    public static List<LauncherItem> Dragged(LauncherItem item, IReadOnlyList<LauncherItem> marked)
        => (marked.Any(other => other.Id == item.Id) ? marked : new[] { item }).Where(CanDrag).ToList();

    /// <summary>拖得出去的：文件、文件夹的行；一块盘的根拖不出去。</summary>
    public static bool CanDrag(LauncherItem item) => IsFileRow(item) && Path.GetPathRoot(item.Target) != item.Target;

    /// <summary>放成了：收起启动器，搜索词照「文件结果例外」留 90 秒，不记使用；拖回来、Esc、对方不收都不走这里。</summary>
    public void DidDrop()
    {
        _executedFile = true;
        Close();
    }

    private bool InTargetMode(LauncherItem item)
        => item.Kind == LauncherKind.Process && (Mode.ListsProcesses() || Mode.ListsApps());

    /// <summary>find 搜到的文件：Enter 在资源管理器中显示、Ctrl+Enter 打开（和 open 反过来）。</summary>
    public bool RevealsOnReturn(LauncherItem item) => Mode == LauncherMode.FileFind && item.IsFileResult;

    private static bool IsStoreApp(LauncherItem item)
        => item.Target.StartsWith(@"shell:AppsFolder\", StringComparison.Ordinal);

    /// <summary>Enter。</summary>
    public void Execute(LauncherItem item)
    {
        // 只记哪一类、第几条、打了几个字、带不带命令（mac 8598600b）：不记标题、目标、搜的词
        Log.Info($"launcher.execute kind={item.Kind} row={Results.FindIndex(row => row.Id == item.Id) + 1}/{Results.Count} chars={Query.Length} mode={Mode}");
        // 要的文件夹还没读到、看得见的是上一次的行：不打开它（mac pathPending）
        if (_pathPending)
        {
            Beep();
            return;
        }

        // 文件还没查到、列表脚本还在跑：先记下这一下，到了执行第一条（mac runsWhenListed）
        if (IsStaleFile(item) || IsPending(item))
        {
            _runsWhenListed = true;
            return;
        }

        // 打开了文件搜索 / 路径模式里的一行：收起后 90 秒内再呼出回到原来的搜索和那一行（L4）
        RanOn(item);
        if (InTargetMode(item))
        {
            RunTarget(item, LauncherCommands.RowMode(Mode, item.Process), commandKey: false);
            return;
        }

        // Ctrl+K 里按过「强制退出」的应用（PLAN-v29 L2）：这一下 Enter 是确认
        if (item.Kind == LauncherKind.App && _armed is { CommandKey: false } armedApp && armedApp.Id == item.Id)
        {
            Control(item, LauncherMode.ForceQuit);
            return;
        }

        switch (item.Kind)
        {
            case LauncherKind.Calculation:
                // 「正在取汇率…」「没取到汇率」那一行没有结果：只响一声。时区和日期按这一刻再算（PLAN-v41 R208）。
                if (Refreshed(item).Payload is { } value)
                {
                    RememberCurrencies(item.Target);
                    Paste(value);
                }
                else
                {
                    Beep();
                }

                break;
            case LauncherKind.Ip:
                // 外网还在查、没查到、没连上网络的那一行没有地址：只响一声。
                if (item.Payload is { } address)
                {
                    Paste(address);
                }
                else
                {
                    Beep();
                }

                break;
            case LauncherKind.Clip:
                // 先收起（还前台），再呼出剪贴板面板：它粘贴的目标才是原来那个程序，不是启动器（REVIEW R56 那一条）。
                Close();
                if (LauncherCommands.IsSnippetsClip(item))
                {
                    // sn 那一行（PLAN-v29 C1）：面板停在片段
                    OverlayHost.ShowSnippets(item.Target);
                    break;
                }

                OverlayHost.Show(OverlayKind.Clipboard);
                OverlayHost.SetClipboardQuery(item.Target);
                break;
            case LauncherKind.Translate:
                Close();
                TranslateHost.ShowText(item.Target);
                break;
            case LauncherKind.Script:
                RunScript(item);
                break;
            case LauncherKind.MenuItem:
                RunMenuItem(item);
                break;
            case LauncherKind.Window:
                RunWindow(item);
                break;
            case LauncherKind.Prompt:
                if (item.Completion is { } completion)
                {
                    ReplaceQuery(completion);
                }
                else if (item.Target == ReminderLauncher.HintTarget)
                {
                    // 「认不出时间」那一行：只响一声，改一下再建。
                    Beep();
                }
                else if (item.Target == ReminderLauncher.RepeatTarget)
                {
                    OpenRepeatingReminder(item);
                }
                else if (FileSearchHints.IsHint(item.Target))
                {
                    RunFileHint(item.Target);
                }
                else if (item.Target.StartsWith(PathBrowse.OpenPrefix, StringComparison.Ordinal))
                {
                    // 路径模式「还有 N 项」：在资源管理器中打开这个文件夹（mac pathOpenPrefix「在访达中打开」）
                    Open(item.Target[PathBrowse.OpenPrefix.Length..], null);
                }
                else if (KeepAwakeLauncher.IsKeepAwake(item.Target))
                {
                    RunKeepAwake(item);
                }
                else if (item.Target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal))
                {
                    // 「添加…插件」：不直接添加，去设置里那张卡（先看清要什么授权，同 mac）
                    Close();
                    ShellRuntime.Instance?.FocusPlugin(item.Target[PluginOffers.Prefix.Length..]);
                }
                else if (SettingsIndex.FromLauncher(item.Target) is { } setting)
                {
                    // 设置项那一行（PLAN-v41 R209）：打开设置、落到那一行描一圈
                    Close();
                    ShellRuntime.Instance?.ShowSettingsItem(setting.Id);
                }

                break;
            case LauncherKind.Search:
                // 地址不成样子：面板不收，搜索线下面写一行（PLAN-v41 复查 L23，mac「打不开搜索页」）
                if (!IsOpenable(item.Target))
                {
                    Error = T("打不开搜索页");
                    return;
                }

                Open(item.Target, null);
                break;
            case LauncherKind.Action when ReminderLauncher.IsReminder(item.Target):
                RunReminder(item);
                break;
            case LauncherKind.Action:
                // 退出本 App、进入状态屏不记使用：不进「常用」，也不会越用越排到别的前缀查询前面（Enter 不确认）。
                if (item.Target != LauncherActions.Quit && !LauncherActions.IsStatusPreset(item.Target))
                {
                    Record(item);
                }

                Close();
                if (item.HotKeyAction is { } hotKeyAction)
                {
                    WhatsNewHost.Touch(hotKeyAction);
                }

                LauncherActions.Execute(item.Target);
                break;
            case LauncherKind.Command:
                if (SystemCommands.Confirmation(item.Target) is { } text && !Confirm(item, commandKey: false, text))
                {
                    return;
                }

                Record(item);
                Close();
                if (!SystemCommands.Execute(item.Target, out var error))
                {
                    NoticeHost.Show(T("没能{0}", item.Title), error.Length == 0 ? T("系统没有接受这个命令") : error, NoticeTone.Warning);
                }

                break;
            case LauncherKind.App:
            case LauncherKind.Path:
                if (RevealsOnReturn(item))
                {
                    Record(item);
                    Close();
                    LauncherOpeners.Reveal(item.Target);
                }
                else
                {
                    Open(item.Target, item);
                }

                break;
            case LauncherKind.Setting:
            case LauncherKind.Url:
                if (item.Kind == LauncherKind.Url && !IsOpenable(item.Target))
                {
                    Error = T("打不开「{0}」", item.Title);
                    return;
                }

                Open(item.Target, item);
                break;
        }
    }

    /// <summary>交给系统之前先看地址成不成样子（mac URL(string:) 那一下）：不成样子的不收面板。</summary>
    private static bool IsOpenable(string target) => Uri.TryCreate(WebSearch.OpenUrl(target), UriKind.Absolute, out _);

    /// <summary>
    /// 「awake …」那几行（PLAN-v20 K1，mac runKeepAwake）：「到…」的按这一刻再算一遍（行列出来之后过了一会儿，「2小时」要从现在算，
    /// 「到18点」可能已经过了）。
    /// </summary>
    private void RunKeepAwake(LauncherItem item)
    {
        var command = item.Target[KeepAwakeLauncher.Prefix.Length..];
        // 行标题是「保持唤醒 2 小时」：去掉前面那一段（界面语言的和中文的都认，PLAN-v37）
        var prefix = new[] { T("保持唤醒 {0}", string.Empty), "保持唤醒 " }
            .FirstOrDefault(head => item.Title.StartsWith(head, StringComparison.Ordinal));
        var label = prefix is null ? item.Title : item.Title[prefix.Length..];
        switch (command)
        {
            case "stop":
                Close();
                KeepAwakeHost.End();
                break;
            case "until":
                if (KeepAwakePlan.Parse(item.Payload ?? string.Empty, DateTime.UtcNow, TimeZoneInfo.Local) is not KeepAwakeParsed.Until until)
                {
                    Beep();
                    return;
                }

                Close();
                KeepAwakeHost.Begin(until.AtUtc, until.Label);
                break;
            case var value when value.StartsWith("for:", StringComparison.Ordinal):
                Close();
                KeepAwakeHost.Begin(int.TryParse(value["for:".Length..], out var minutes) ? DateTime.UtcNow.AddMinutes(minutes) : null, label);
                break;
            default:
                Beep();
                break;
        }
    }

    /// <summary>
    /// 「提醒 …」的行（PLAN-v12 N6，mac LauncherModel）：「建一条」按 Enter 的这一刻再解析一遍（「10分钟」要从现在算），时间过了只响一声；
    /// 已有的那条 = 打开 / 暂停：启动器不收，摘要里的「已暂停」当场跟上，选中留在这一行。都不记使用。
    /// </summary>
    private void RunReminder(LauncherItem item)
    {
        var now = DateTime.UtcNow;
        if (item.Target == ReminderLauncher.NewTarget)
        {
            if (item.Payload is not { } text || ReminderPhrase.Parse(text, now, TimeZoneInfo.Local) is not { } parsed || parsed.At <= now)
            {
                Beep();
                return;
            }

            Close();
            var schedule = new ReminderSchedule { Kind = ReminderSchedule.Once, Date = ReminderTime.FromUtc(parsed.At) };
            ReminderCenter.AddAndAnnounce(new Reminder { Id = Guid.NewGuid().ToString().ToUpperInvariant(), Title = parsed.Title, Schedule = schedule });
            return;
        }

        if (ReminderLauncher.IdOf(item.Target) is not { } id)
        {
            return;
        }

        var settings = SettingsService.Current;
        var list = Reminders.Load(settings.Reminders);
        if (list.FirstOrDefault(reminder => reminder.Id == id) is not { } found)
        {
            Beep();
            return;
        }

        found.IsOn = !found.IsOn;
        settings.Reminders = list;
        SettingsService.Save();
        Search(Query);
        ResultsChanged(item.Id);
        Announce(found.IsOn ? T("已打开「{0}」", Reminders.DisplayTitle(found)) : T("已暂停「{0}」", Reminders.DisplayTitle(found)));
    }

    /// <summary>Ctrl+Enter（mac ⌘↩）：应用 / 文件在资源管理器中显示（find 反过来是打开）、计算只复制、网址用第二个浏览器打开；
    /// quit / hide / port 里有窗口的程序强制退出（上膛）。没有这个动作时响一声。</summary>
    public void CommandReturn(LauncherItem item)
    {
        // 还没读到的文件夹、上一个词的文件、正在重跑的列表脚本上一次的行：不对着它做（mac 只响一声）
        if (_pathPending || IsStaleFile(item) || IsPending(item))
        {
            Beep();
            return;
        }

        RanOn(item);
        if (InTargetMode(item))
        {
            if (CanForceQuit(item))
            {
                RunTarget(item, LauncherMode.ForceQuit, commandKey: true);
            }
            else
            {
                Beep();
            }

            return;
        }

        if (LauncherText.IsWebLink(item))
        {
            if (LauncherOpeners.OtherBrowsers().FirstOrDefault() is { } browser)
            {
                OpenWithBrowser(item, browser);
            }
            else
            {
                Beep();
            }

            return;
        }

        switch (item.Kind)
        {
            case LauncherKind.App when !IsStoreApp(item):
            case LauncherKind.Path:
                if (RevealsOnReturn(item))
                {
                    Open(item.Target, item);
                    return;
                }

                Close();
                LauncherOpeners.Reveal(item.Target);
                break;
            case LauncherKind.Calculation:
            case LauncherKind.Ip when item.Payload is not null:
                Copy(item);
                break;
            case LauncherKind.Action when ReminderLauncher.IdOf(item.Target) is { } reminderId:
                // 已有的提醒：到设置里直接打开那一条（mac openReminder，REVIEW R100）。
                Close();
                ShellRuntime.Instance?.OpenReminder(reminderId);
                break;
            // 列表脚本的一行：文件在资源管理器里显示，别的只复制 Enter 会打开 / 粘贴的那个（text.copy 归 Ctrl+C）；自己的脚本找到它那个文件
            case LauncherKind.Script when ListLine(item) is { OpensUrl: null, OpensFile: { } file }:
                Close();
                LauncherOpeners.Reveal(file);
                break;
            case LauncherKind.Script when ListLine(item) is { } line:
                CopyText(line.OpensUrl ?? line.Value, line.OpensUrl is null ? "复制结果" : "复制网址");
                break;
            case LauncherKind.Script when OwnScript(item) is { } own:
                Close();
                LauncherOpeners.Reveal(own.Path);
                break;
            default:
                Beep();
                break;
        }
    }

    /// <summary>Ctrl+Shift+Enter：以管理员身份运行（Windows 独有，商店应用不行）。</summary>
    public void RunAsAdmin(LauncherItem item)
    {
        if (item.Kind != LauncherKind.App || IsStoreApp(item))
        {
            Beep();
            return;
        }

        var query = Query;
        Close();
        if (LauncherOpeners.Start(item.Target, "runas") is { } error)
        {
            if (error != LauncherOpeners.Cancelled)
            {
                NoticeHost.Show(T("打不开「{0}」", item.Title), error, NoticeTone.Error);
            }

            return;
        }

        Record(item, query);
    }

    /// <summary>quit / hide / port 里有窗口的程序能强制退出（资源管理器不行：同 mac 的访达）。</summary>
    private bool CanForceQuit(LauncherItem item)
        => LauncherCommands.RowMode(Mode, item.Process) is LauncherMode.Quit or LauncherMode.Hide &&
           !string.Equals(item.Process?.Name, "explorer", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 带对象模式的一行（mac runTarget）：退出（关窗口）/ 最小化 / 强制退出 / 结束进程。结束、强制退出不可撤销，先上膛
    /// （Windows 的结束进程就是硬结束，所以 kill 的 Enter 也要上膛：PLAN-v9-launcher D5）。不记使用。
    /// </summary>
    private void RunTarget(LauncherItem item, LauncherMode mode, bool commandKey)
    {
        if (item.Process is not { } process)
        {
            return;
        }

        var name = Mode == LauncherMode.Port ? process.Label : null;
        var force = mode == LauncherMode.ForceQuit || commandKey;
        if (mode == LauncherMode.Kill)
        {
            if (!Confirm(item, commandKey: false, LauncherCommands.KillConfirmation(name)))
            {
                return;
            }
        }
        else if (force)
        {
            if (!Confirm(item, commandKey, LauncherCommands.ForceQuitConfirmation(commandKey ? "Ctrl+Enter" : "Enter", name)))
            {
                return;
            }
        }

        Close();
        var error = mode == LauncherMode.Kill || force
            ? RunningProcesses.Kill(process.Pid)
            : mode == LauncherMode.Hide
                ? RunningProcesses.Minimize(process.Pid)
                : RunningProcesses.Quit(process.Pid);
        if (error is not null)
        {
            NoticeHost.Show(mode == LauncherMode.Hide ? T("没能最小化「{0}」", process.Label) : T("没能结束「{0}」", process.Label), error, NoticeTone.Warning);
        }
        else if (mode == LauncherMode.Kill || force)
        {
            NoticeHost.ShowWith(T("已结束 {0}", process.Label), $"PID {process.Pid}", NoticeTone.Success, Glyphs.StopCircle, null);
        }
    }

    /// <summary>打开应用 / 文件 / 网址 / 搜索页：先收起，再交给系统；打开成功才记使用（item 为 null 的搜索页不记）。</summary>
    private void Open(string target, LauncherItem? item)
    {
        var query = Query;
        Close();
        // 地图预设存的是 mac 的 maps://…，打开时换成 Windows 的地图协议（PLAN-v3 §1.5）。
        if (LauncherOpeners.Start(WebSearch.OpenUrl(target)) is { } error)
        {
            NoticeHost.Show(T("打不开「{0}」", item?.Title ?? target), error, NoticeTone.Error);
            return;
        }

        if (item is not null)
        {
            Record(item, query);
        }
    }

    private void OpenWithBrowser(LauncherItem item, BrowserApp browser)
    {
        var query = Query;
        Close();
        if (LauncherOpeners.OpenWith(browser, item.Target) is { } error)
        {
            NoticeHost.Show(T("打不开「{0}」", item.Title), error, NoticeTone.Error);
            return;
        }

        if (item.Kind == LauncherKind.Url)
        {
            Record(item, query);
        }
    }

    /// <summary>
    /// 计算结果、ip、脚本的一行：收起后粘贴回原来的程序（Paster 自己收起浮层、还前台）。本 App 给出的新文字同时记进剪贴板历史
    /// （PLAN-v41 细节核对：mac Paster.write(record: true)，mac-native §5；原来只有 Ctrl+Enter 复制时记，Enter 粘贴不记）。
    /// </summary>
    private void Paste(string text)
    {
        var target = OverlayHost.PasteTarget;
        Executed = true;
        Paster.PasteText(target, text);
        ClipboardService.Instance?.Store.RecordOwnText(text);
        HidePanel();
    }

    private void Record(LauncherItem item, string? query = null)
        => LauncherUsageStore.Instance?.Record(item, query ?? Query, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    private static void Beep() => MessageBeep(0xFFFFFFFF);

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool MessageBeep(uint type);

    /// <summary>
    /// Alt+Enter / Shift+Enter 搜的字：文件搜索去掉关键词、fy 是要翻译的那段；cb、带对象模式没有，路径模式里是一条路径、也没有。
    /// 正打着脚本的密码参数也没有（mac holdsSecret）：不把整句连密码送去网页搜，按住 Shift / Alt 的副标题、Ctrl+K 菜单也不写出来。
    /// </summary>
    private string SearchText
    {
        get
        {
            if (_holdsSecret)
            {
                return string.Empty;
            }

            if (Features.IsOn(Feature.Translate) && LauncherCommands.TranslateQuery(Query) is { } text)
            {
                return text;
            }

            var trimmed = Query.Trim();
            if ((Features.IsOn(Feature.Clipboard) && LauncherCommands.ClipQuery(trimmed) is not null) ||
                (Features.IsOn(Feature.Snippets) && LauncherCommands.SnippetQuery(trimmed) is not null) ||
                Mode.ListsProcesses() || Mode.ListsApps() || InPathMode)
            {
                return string.Empty;
            }

            return Mode.IsFileMode() ? Terms : trimmed;
        }
    }

    /// <summary>Alt+Enter（mac ⌥↩）：在资源管理器里搜当前的词。</summary>
    public void SearchInExplorer()
    {
        var text = SearchText;
        if (text.Length == 0)
        {
            Beep();
            return;
        }

        Close();
        LauncherOpeners.SearchInExplorer(text);
    }

    /// <summary>
    /// 文件搜索最后一行的 Enter（PLAN-v25 F9、F10）：服务没开 → 以管理员身份启用（系统弹 UAC，点「否」什么都不变）；
    /// 正在建 / 暂停 / 有盘不在索引里 → 打开 设置 › 隐私和安全性 › 搜索 Windows；没有搜索服务的电脑 → 只响一声。
    /// 先收起（UAC 和设置都会抢前台，启动器反正要收）。
    /// </summary>
    private void RunFileHint(string target)
    {
        switch (target)
        {
            case FileSearchHints.ServiceTarget:
                Close();
                _ = EnableWindowsSearchAsync();
                break;
            case FileSearchHints.SettingsTarget:
                Close();
                LauncherOpeners.Start("ms-settings:cortana-windowssearch");
                break;
            default:
                Beep();
                break;
        }
    }

    private static async Task EnableWindowsSearchAsync()
    {
        var result = await SearchIndexStatus.EnableServiceAsync();
        if (result == true)
        {
            NoticeHost.Show(T("Windows 搜索已启用"), T("索引要过一会儿才建好，建好之前结果可能不全"), NoticeTone.Success);
        }
        else if (result == false)
        {
            NoticeHost.Show(T("没能启用 Windows 搜索"), T("可以在服务管理器里把「Windows Search」设成「自动（延迟启动）」再启动"), NoticeTone.Warning);
        }
    }

    /// <summary>Shift+Enter（mac ⌃↩）：不管有没有本地结果，用第一个兜底搜索搜当前的词。</summary>
    public void SearchWeb()
    {
        var text = SearchText;
        if (text.Length == 0 || WebSearch.Primary(Engines) is not { } engine)
        {
            Beep();
            return;
        }

        Open(WebSearch.Url(engine, text), null);
    }

    private string? FinderSearchTitle => SearchText is { Length: > 0 } text ? T("在资源管理器里搜索「{0}」", text) : null;

    private string? WebSearchTitle
        => SearchText is { Length: > 0 } text && WebSearch.Primary(Engines) is { } engine ? T("用 {0} 搜索「{1}」", WebSearch.DisplayName(engine), text) : null;

    /// <summary>Tab：把选中项（右键里是被点的那一项）补进输入框。</summary>
    public void Complete(LauncherItem item)
    {
        if (LauncherText.Completion(item) is { } text)
        {
            ReplaceQuery(text);
        }
    }

    // ---- 复制

    public enum CopyFormat
    {
        Value,
        Markdown,
        Title,
    }

    /// <summary>
    /// Ctrl+C 复制什么（中文原文：显示时 T，提示「已复制路径」按它挑，CopiedTitle）；内置动作、提示、cb / fy、进程、设置页没有（按 Ctrl+C 响一声）。
    /// </summary>
    public string? CopyTitle(LauncherItem item) => item.Kind switch
    {
        LauncherKind.App when !IsStoreApp(item) => "复制路径",
        LauncherKind.Path => "复制路径",
        LauncherKind.Url or LauncherKind.Search => "复制网址",
        LauncherKind.Calculation when item.Payload is not null => "复制结果",
        LauncherKind.Ip when item.Payload is not null => "复制地址",
        // 列表脚本的一行（PLAN-v20 L3）：给了 text.copy 的拷它，写了 url / path 的拷网址、路径，别的拷它的值；「没有结果」那一行不算
        LauncherKind.Script when ListLine(item) is { CopyText: null, OpensUrl: not null } => "复制网址",
        LauncherKind.Script when ListLine(item) is { CopyText: null, OpensFile: not null } => "复制路径",
        LauncherKind.Script when ListLine(item) is not null => "复制结果",
        LauncherKind.Script when OwnScript(item) is not null => "复制路径",
        _ => null,
    };

    /// <summary>
    /// 复制完提示的标题：动作名（中文原文）→「已复制路径」（PLAN-v37 C：一句一个键，英文 Copied path；没列到的写「已复制」）。
    /// </summary>
    private static string CopiedTitle(string action) => action switch
    {
        "复制路径" => T("已复制路径"),
        "复制网址" => T("已复制网址"),
        "复制结果" => T("已复制结果"),
        "复制地址" => T("已复制地址"),
        "复制为 Markdown 链接" => T("已复制为 Markdown 链接"),
        "复制标题" => T("已复制标题"),
        "复制终端写法的路径" => T("已复制终端写法的路径"),
        "复制原始数字" => T("已复制原始数字"),
        "复制汇率" => T("已复制汇率"),
        "复制十进制" => T("已复制十进制"),
        "复制十六进制" => T("已复制十六进制"),
        "复制二进制" => T("已复制二进制"),
        _ => T("已复制"),
    };

    /// <summary>列表脚本跑出来的这一行是哪一条（scriptline:0…）；「正在运行…」「出错」那一行（-1）、写了 valid = false 的给 null。</summary>
    private ScriptLine? ListLine(LauncherItem item)
        => item.Target.StartsWith("scriptline:", StringComparison.Ordinal) &&
           int.TryParse(item.Target["scriptline:".Length..], out var index) &&
           _listResult?.Lines is { } lines && index >= 0 && index < lines.Count && lines[index].IsValid
            ? lines[index]
            : null;

    /// <summary>这一行是自己的脚本时给它（自带的是 C# 写的命令，没有文件）。</summary>
    private ScriptCommand? OwnScript(LauncherItem item)
        => item.Kind == LauncherKind.Script
            ? Scripts.FirstOrDefault(script => !script.IsBundled && string.Equals(script.Path, item.Target, StringComparison.OrdinalIgnoreCase))
            : null;

    /// <summary>这一行在 设置 › 启动器 › 命令和别名 里是哪一条（PLAN-v20 L2）：自己的 / 自带的脚本、系统命令、关键词命令的提示行；别的给 null。</summary>
    private static string? CommandIdFor(LauncherItem item) => item.Kind switch
    {
        LauncherKind.Script when !item.Target.StartsWith("scriptline:", StringComparison.Ordinal) => "script:" + item.Target,
        LauncherKind.Command => SystemCommands.IdOf(item.Target),
        LauncherKind.Prompt => LauncherCommandTable.BuiltInForPrompt(item.Target)?.Id,
        _ => null,
    };

    /// <summary>复制路径 / 网址 / 结果（Ctrl+Enter 的计算也走这里）；网址另有 Markdown 链接、标题。面板收起，轻提示说复制了什么。</summary>
    public void Copy(LauncherItem item, CopyFormat format = CopyFormat.Value, CalcCopy? calculation = null)
    {
        // 列表脚本正在重跑：看得见的是上一次的结果，不拷它（mac copy）
        if (IsPending(item))
        {
            Beep();
            return;
        }

        RanOn(item);
        if (item.Kind == LauncherKind.Calculation && item.Payload is null && calculation is null)
        {
            Beep();
            return;
        }

        if (item.Kind == LauncherKind.Calculation)
        {
            item = Refreshed(item); // 时区和日期按这一刻再算
            RememberCurrencies(item.Target);
        }

        var (text, title) = calculation is { } extra
            ? (extra.Text, extra.Title)
            : format switch
            {
                CopyFormat.Markdown => (LauncherText.MarkdownLink(item.Title, item.Target), "复制为 Markdown 链接"),
                CopyFormat.Title => (item.Title, "复制标题"),
                // 自己的脚本的 Payload 是打好的参数，拷的是它的路径
                _ => (ListLine(item) is { } line
                    ? line.CopyText ?? line.OpensUrl ?? line.OpensFile ?? line.Value
                    : item.Kind == LauncherKind.Script ? item.Target : item.Payload ?? item.Target, CopyTitle(item) ?? "复制"),
            };

        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        // 本 App 给出的新文字，同时记进剪贴板历史（mac-native §5）。
        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        Close();
        NoticeHost.Show(CopiedTitle(title), LauncherText.MiddleEllipsis(text, 80), NoticeTone.Success);
    }

    // ---- 收藏和常用

    /// <summary>能收藏的：记使用的那几类，带对象模式里的不算；提醒那几行（reminder:…）借的是内置动作的种类，同 mac 的 .reminder 不能收藏。</summary>
    public bool CanFavorite(LauncherItem item)
        => item.Kind.IsRecorded() && !ReminderLauncher.IsReminder(item.Target) && !Mode.ListsProcesses() && !Mode.ListsApps();

    public bool IsFavorite(LauncherItem item) => LauncherFavorites.Instance?.IsFavorite(item.Target) == true;

    /// <summary>空查询里「常用」那一组的（收藏的不算）：Ctrl+Delete 能移除。</summary>
    public bool IsCommon(LauncherItem item)
    {
        if (!IsShowingHome || !item.Kind.IsRecorded() || _suggestsApps)
        {
            return false;
        }

        var index = Results.FindIndex(result => result.Id == item.Id);
        return index >= FavoriteCount;
    }

    /// <summary>Ctrl+D：加入 / 取消收藏；看得见的满 8 个时响一声 + 底栏说一声。空查询时列表跟着变，选中留在这一项上。</summary>
    public void ToggleFavorite(LauncherItem item)
    {
        if (!CanFavorite(item) || LauncherFavorites.Instance is not { } favorites)
        {
            Beep();
            return;
        }

        var adding = !favorites.IsFavorite(item.Target);
        if (adding && !LauncherHome.CanAddFavorite(VisibleFavorites().Count(favorite => favorite is not null)))
        {
            Beep();
            ShowBarNotice(T("收藏最多 {0} 个，先取消一个", LauncherHome.FavoriteLimit), null, null, false);
            return;
        }

        favorites.Toggle(item.Target, item.Kind.ToString(), item.Title);
        ShowBarNotice(adding ? T("已加入收藏") : T("已取消收藏"), null, null, true);
        if (IsShowingHome)
        {
            Search(Query);
            ResultsChanged(item.Id);
        }
    }

    /// <summary>Ctrl+Alt+↑↓：空查询里选中的收藏和看得见的上一个 / 下一个换位置。不是收藏时返回 false（不接这个键）。</summary>
    public bool MoveFavorite(LauncherItem item, int delta)
    {
        var index = Results.FindIndex(result => result.Id == item.Id);
        if (!IsShowingHome || index < 0 || index >= FavoriteCount || LauncherFavorites.Instance is not { } favorites)
        {
            return false;
        }

        var visible = Results.Take(FavoriteCount).Select(result => result.Target).ToList();
        if (favorites.Move(item.Target, visible, delta))
        {
            Search(Query);
            ResultsChanged(item.Id);
        }
        else
        {
            Beep();
        }

        return true;
    }

    /// <summary>「常用」里 Ctrl+Delete：忘掉这一项的使用记录，底栏「已从常用中移除 · 撤销 Ctrl+Z」。</summary>
    public void Forget(LauncherItem item)
    {
        if (!IsCommon(item) || LauncherUsageStore.Instance is not { } store)
        {
            Beep();
            return;
        }

        var rows = store.Forget(item);
        _bareHome = true;
        Search(Query);
        _forgotten = (item, rows);
        ResultsChanged(null);
        ShowBarNotice(T("已从常用中移除"), T("撤销 Ctrl+Z"), UndoForget, false);
    }

    public bool CanUndoForget => _forgotten is not null && Query.Length == 0;

    public void UndoForget()
    {
        if (_forgotten is not { } forgotten)
        {
            return;
        }

        LauncherUsageStore.Instance?.Restore(forgotten.Rows);
        _bareHome = false;
        Search(Query);
        ResultsChanged(forgotten.Item.Id);
        Announce(T("已撤销移除"));
    }

    // ---- 底栏、副标题、Ctrl+K

    /// <summary>Enter 做什么（底栏右边的主动作、Ctrl+K 第一行）：名字、图标、要不要危险色。</summary>
    public (string Title, string Glyph, bool Danger) PrimaryAction(LauncherItem item)
    {
        var confirming = _armed is { CommandKey: false } armed && armed.Id == item.Id;
        if (InTargetMode(item))
        {
            var mode = LauncherCommands.RowMode(Mode, item.Process);
            var title = LauncherCommands.VerbTitle(mode);
            var glyph = mode switch
            {
                LauncherMode.Hide => Glyphs.Hide,
                LauncherMode.Quit => Glyphs.QuitApp,
                LauncherMode.ForceQuit => Glyphs.ForceQuit,
                _ => Glyphs.StopCircle,
            };
            return (confirming ? T("确认{0}", title) : title, glyph,
                confirming || mode is LauncherMode.Kill or LauncherMode.ForceQuit);
        }

        // Ctrl+K 里按过「强制退出」的应用（PLAN-v29 L2）
        if (item.Kind == LauncherKind.App && confirming)
        {
            return (T("确认强制退出"), Glyphs.ForceQuit, true);
        }

        if (RevealsOnReturn(item))
        {
            return (T("在资源管理器中显示"), Glyphs.Folder, false);
        }

        // 「提醒 …」的行（PLAN-v12 N6）：建好提醒 / 暂停 / 打开 / 改一下再建。
        if (item.Kind == LauncherKind.Action && ReminderLauncher.IsReminder(item.Target))
        {
            // 图标给字体里的（动作菜单里是字体图标，画不了功能图标的路径）。
            return item.Target == ReminderLauncher.NewTarget ? (T("建好提醒"), Glyphs.Alarm, false)
                : item.Payload == "on" ? (T("暂停"), Glyphs.PauseCircle, false)
                : (T("打开"), Glyphs.PlayCircle, false);
        }

        if (item.Kind == LauncherKind.Prompt && item.Target == ReminderLauncher.HintTarget)
        {
            return (T("改一下再建"), Glyphs.PickText, false);
        }

        // 设置项那一行（PLAN-v41 R209）：「打开设置」、齿轮（mac act("打开设置", "gearshape")）
        if (item.Kind == LauncherKind.Prompt && SettingsIndex.FromLauncher(item.Target) is not null)
        {
            return (T("打开设置"), Glyphs.Settings, false);
        }

        // 路径模式「还有 N 项」（PLAN-v41 复查 L24，mac act("在访达中打开", "folder")）
        if (item.Kind == LauncherKind.Prompt && item.Target.StartsWith(PathBrowse.OpenPrefix, StringComparison.Ordinal))
        {
            return (T("在资源管理器中打开"), Glyphs.Folder, false);
        }

        // 「提醒 每天9点 吃药」（PLAN-v29 E1，mac 4322f41d）
        if (item.Kind == LauncherKind.Prompt && item.Target == ReminderLauncher.RepeatTarget)
        {
            return (T("在设置里确认"), Glyphs.Alarm, false);
        }

        // 状态那一行「进入状态屏」；要参数的脚本只打了关键词时「补全关键词」，必填的没填够「先填参数」（mac primaryAction，REVIEW R92）
        if (item.Kind == LauncherKind.Action && item.Target.StartsWith(LauncherActions.StatusPrefix, StringComparison.Ordinal))
        {
            return (T("进入状态屏"), Glyphs.Monitor, false);
        }

        // 列表脚本跑出来的一行（mac .scriptResult）：写了 url / path 的打开它，别的把值粘贴出去
        if (item.Target.StartsWith("scriptline:", StringComparison.Ordinal))
        {
            return ListLine(item) switch
            {
                { OpensUrl: not null } => (T("打开"), Glyphs.Browser, false),
                { OpensFile: not null } => (T("打开"), Glyphs.OpenInNewWindow, false),
                _ => (T("粘贴"), Glyphs.ReturnKey, false),
            };
        }

        if (item.Kind == LauncherKind.Script &&
            Scripts.FirstOrDefault(script => string.Equals(script.Path, item.Target, StringComparison.OrdinalIgnoreCase)) is { } script)
        {
            if (script.TakesInput && item.Payload is null)
            {
                return (T("补全关键词"), Glyphs.PickText, false);
            }

            if (IsMissingArguments(item))
            {
                return (T("先填参数"), Glyphs.PickText, false);
            }
        }

        var verb = PanelFooterText.LauncherVerb(item.Kind, item.Target, confirming, item.Title);
        return (verb.Text, confirming && item.Kind == LauncherKind.Command ? Glyphs.Warning : ActionGlyph(item), verb.Danger);
    }

    /// <summary>
    /// 主动作的图标（mac primaryAction 的 act(…, symbol)）：画的是「做什么」，不是那一行的色块。Ctrl+K 和右键菜单里是字体图标，
    /// 只能给字体里的码点——以前直接用色块的，内置动作那几行给的是功能图标的路径数据，菜单第一行把「F1 M…」当字画了出来。
    /// </summary>
    private static string ActionGlyph(LauncherItem item) => item.Kind switch
    {
        LauncherKind.App or LauncherKind.Path => Glyphs.OpenInNewWindow,
        LauncherKind.Action => Glyphs.Command,
        LauncherKind.Calculation or LauncherKind.Ip => Glyphs.ReturnKey,
        LauncherKind.Clip => Glyphs.ClipboardHistory,
        LauncherKind.Translate => Glyphs.TextTranslate,
        LauncherKind.Process => Glyphs.StopCircle,
        LauncherKind.Script => Glyphs.PlayOutline,
        LauncherKind.MenuItem => Glyphs.Menu,
        LauncherKind.Prompt when item.Target == KeepAwakeLauncher.Prefix + "stop" => Glyphs.StopCircle,
        LauncherKind.Prompt when item.Target == KeepAwakeLauncher.Prefix + "hint" => Glyphs.PickText,
        LauncherKind.Prompt when KeepAwakeLauncher.IsKeepAwake(item.Target) => Glyphs.Cafe,
        LauncherKind.Prompt when item.Target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal) => Glyphs.Puzzle,
        LauncherKind.Prompt when item.Target == FileSearchHints.FallbackTarget => Glyphs.FileSearch,
        LauncherKind.Prompt when item.Target == FileSearchHints.SettingsTarget => Glyphs.Settings,
        LauncherKind.Prompt when item.Target == FileSearchHints.ServiceTarget => Glyphs.PlayOutline,
        LauncherKind.Prompt when item.Target == FileSearchHints.NoneTarget => Glyphs.Check,
        // 补全关键词、填进示例、补全货币、选这个：都是往搜索框里填字
        LauncherKind.Prompt => Glyphs.PickText,
        LauncherKind.Url => Glyphs.Browser,
        LauncherKind.Setting => Glyphs.Settings,
        // 搜索、开着的窗口、系统命令：和色块是同一个图标
        _ => Ui.KindTile.GlyphOf(item.Kind, item.Target),
    };

    /// <summary>
    /// 带参数的脚本必填的还没填够、或者填的不在选项里（mac isMissingArguments）：Enter 只响一声，底栏的主动作不画成该按的按钮。
    /// 只打了名字的不算（那是「补全关键词」）。
    /// </summary>
    public bool IsMissingArguments(LauncherItem item)
    {
        if (item.Kind != LauncherKind.Script || item.Payload is not { } payload ||
            Scripts.FirstOrDefault(script => string.Equals(script.Path, item.Target, StringComparison.OrdinalIgnoreCase)) is not { } script)
        {
            return false;
        }

        var arguments = payload.Split('\u001F', StringSplitOptions.RemoveEmptyEntries);
        return arguments.Length < script.RequiredCount || script.InvalidChoice(arguments) is not null;
    }

    /// <summary>Ctrl+Enter 做什么；没有就是 null（网址没有第二个浏览器时也是 null：副标题不写，按了只响一声）。</summary>
    public (string Title, string Glyph, bool Danger)? CommandReturnAction(LauncherItem item)
    {
        var confirming = _armed is { CommandKey: true } armed && armed.Id == item.Id;
        if (InTargetMode(item))
        {
            return CanForceQuit(item) ? (confirming ? T("确认强制退出") : T("强制退出"), Glyphs.ForceQuit, true) : null;
        }

        if (LauncherText.IsWebLink(item))
        {
            return LauncherOpeners.OtherBrowsers().FirstOrDefault() is { } browser
                ? (T("用「{0}」打开", browser.Name), Glyphs.Browser, false)
                : null;
        }

        return item.Kind switch
        {
            LauncherKind.App when !IsStoreApp(item) => (T("打开文件所在位置"), Glyphs.Folder, false),
            LauncherKind.Path => RevealsOnReturn(item)
                ? (T("打开"), Glyphs.OpenInNewWindow, false)
                : (T("在资源管理器中显示"), Glyphs.Folder, false),
            LauncherKind.Calculation when item.Payload is not null => (T("只复制，不粘贴"), Glyphs.Copy, false),
            LauncherKind.Action when ReminderLauncher.IdOf(item.Target) is not null => (T("在设置里编辑"), Glyphs.Settings, false),
            LauncherKind.Ip when item.Payload is not null => (T("只复制，不粘贴"), Glyphs.Copy, false),
            LauncherKind.Script when ListLine(item) is { OpensUrl: not null } => (T("复制网址"), Glyphs.Copy, false),
            LauncherKind.Script when ListLine(item) is { OpensFile: not null } => (T("在资源管理器中显示"), Glyphs.Folder, false),
            LauncherKind.Script when ListLine(item) is not null => (T("只复制，不粘贴"), Glyphs.Copy, false),
            LauncherKind.Script when OwnScript(item) is not null => (T("在资源管理器中显示"), Glyphs.Folder, false),
            _ => null,
        };
    }

    /// <summary>按住修饰键时选中行的副标题：说明松手前按 Enter 会做什么；上了膛的换成确认提示。</summary>
    public string? AlternateSubtitle(LauncherItem item, LauncherAlternate alternate)
    {
        if (ArmedText(item) is { } armed)
        {
            return armed;
        }

        return alternate switch
        {
            LauncherAlternate.Control => CommandReturnAction(item) is { } action ? "Ctrl+Enter " + action.Title : null,
            LauncherAlternate.Alt => FinderSearchTitle is { } finder ? "Alt+Enter " + finder : null,
            LauncherAlternate.Shift => WebSearchTitle is { } web ? "Shift+Enter " + web : null,
            _ => null,
        };
    }

    /// <summary>
    /// 一项能做的全部动作（mac actions(for:)；右键同一份）：主动作在最前，每行写上键位，执行的和按键是同一段代码。
    /// 分节：0 打开 ｜ 1 用别的程序打开（脚本是编辑、改别名、关掉）｜ 2 复制 ｜ 3 搜索框（补全、Alt+Enter、Shift+Enter）｜ 4 收藏、移除、回收站。
    /// </summary>
    public List<PaletteItem> ActionsFor(LauncherItem item)
    {
        var actions = new List<PaletteItem>();
        var primary = PrimaryAction(item);
        actions.Add(new PaletteItem(primary.Title, primary.Glyph, 0, () => Execute(item), "Enter", Danger: primary.Danger));
        var web = LauncherText.IsWebLink(item);
        if (!web && CommandReturnAction(item) is { } secondary)
        {
            actions.Add(new PaletteItem(secondary.Title, secondary.Glyph, 0, () => CommandReturn(item), "Ctrl+Enter",
                Danger: secondary.Danger));
        }

        if (item.Kind == LauncherKind.App && !IsStoreApp(item))
        {
            actions.Add(new PaletteItem(T("以管理员身份运行"), Glyphs.App, 0, () => RunAsAdmin(item), "Ctrl+Shift+Enter"));
        }

        if (IsFileRow(item))
        {
            actions.Add(new PaletteItem(T("在终端中打开"), Glyphs.CommandPrompt, 0, () => OpenInTerminal(item), "Ctrl+T"));
        }

        // 文件搜索最后一行「服务没开」（PLAN-v25 F10）：自己去服务管理器里改
        if (item.Kind == LauncherKind.Prompt && item.Target == FileSearchHints.ServiceTarget)
        {
            actions.Add(new PaletteItem(T("打开服务管理器"), Glyphs.Settings, 1, () =>
            {
                Close();
                LauncherOpeners.Start("services.msc");
            }));
        }

        // 1 用别的程序打开：网址是默认浏览器以外的浏览器（第一个是 Ctrl+Enter），文件是系统的「打开方式」。
        if (web)
        {
            var first = true;
            foreach (var browser in LauncherOpeners.OtherBrowsers())
            {
                actions.Add(new PaletteItem(T("用「{0}」打开", browser.Name), Glyphs.Browser, 1, () => OpenWithBrowser(item, browser),
                    first ? "Ctrl+Enter" : null, IconExe: browser.ExePath));
                first = false;
            }
        }
        else if (IsFileRow(item) && !item.IsFolder && !PathFacts.IsFolder(item.Target))
        {
            actions.Add(new PaletteItem(T("打开方式…"), Glyphs.OpenWith, 1, () =>
            {
                Close();
                LauncherOpeners.ShowOpenWith(item.Target);
            }));
        }

        // 1 正在运行的应用（PLAN-v29 L2）：退出、最小化、强制退出（LauncherModel.Verbs.cs）
        actions.AddRange(RunningAppActions(item));

        // 1 脚本（mac 第二轮 D1）：发现一条不对劲，就地改它、换个词、关掉；接在打开后面，不用滚就看得到。自带的没有文件，不能改。
        // 改别名（PLAN-v20 L2，mac bda29731）：打开设置滚到命令表里那一行、光标放进别名框
        if (item.Kind == LauncherKind.Script && CommandIdFor(item) is { } scriptId && LauncherCommandKeys.Rows.Any(row => row.Id == scriptId))
        {
            if (OwnScript(item) is not null)
            {
                actions.Add(new PaletteItem(T("编辑脚本"), Glyphs.Edit, 1, () => EditScript(item), "Ctrl+E"));
            }

            actions.Add(new PaletteItem(T("改别名…"), Glyphs.Keyboard, 1, () => EditAlias(scriptId)));
            actions.Add(new PaletteItem(T("关掉这条命令"), Glyphs.Blocked, 1, () => DisableCommand(scriptId, item.Title)));
        }

        // 2 复制。计算结果、ip 的 Ctrl+C 和 Ctrl+Enter 一样，不重复列；列表脚本的一行也是，除了文件（Ctrl+Enter 是在资源管理器里显示）
        // 和另给了 text.copy 的。
        var listLine = ListLine(item);
        if (item.Kind is not (LauncherKind.Calculation or LauncherKind.Ip) &&
            (listLine is null || listLine.CopyText is not null || CopyTitle(item) == "复制路径") && CopyTitle(item) is { } copyTitle)
        {
            actions.Add(new PaletteItem(T(copyTitle), copyTitle == "复制路径" ? Glyphs.Link : Glyphs.Copy, 2, () => Copy(item), "Ctrl+C"));
        }

        if (IsFileRow(item))
        {
            actions.Add(new PaletteItem(T("拷贝文件"), Glyphs.Copy, 2, () => CopyFiles(new[] { item }), "Ctrl+Shift+C"));
            actions.Add(new PaletteItem(T("复制终端写法的路径"), Glyphs.CommandPrompt, 2, () => CopyShellPaths(new[] { item }), "Ctrl+Alt+C"));
        }

        if (web)
        {
            actions.Add(new PaletteItem(T("复制为 Markdown 链接"), Glyphs.MarkdownLink, 2, () => Copy(item, CopyFormat.Markdown), "Ctrl+Shift+C"));
            actions.Add(new PaletteItem(T("复制标题"), Glyphs.Quote, 2, () => Copy(item, CopyFormat.Title)));
        }

        if (item.Kind == LauncherKind.Calculation && Calculator.ResultFor(item.Target, Rates, HomeCurrency) is { } result)
        {
            foreach (var extra in result.Copies)
            {
                actions.Add(new PaletteItem(T(extra.Title), Glyphs.Copy, 2, () => Copy(item, calculation: extra), Detail: extra.Text));
            }
        }

        // 3 搜索框：提示行、只打了名字的要参数的脚本，主动作就是补全。
        var completesOnReturn = item.Kind == LauncherKind.Prompt || (item.Kind == LauncherKind.Script && item.Payload is null);
        if (!completesOnReturn && LauncherText.Completion(item) is not null)
        {
            actions.Add(new PaletteItem(T("补全到搜索框"), Glyphs.PickText, 3, () => Complete(item), "Tab"));
        }

        if (FinderSearchTitle is { } finder)
        {
            actions.Add(new PaletteItem(finder, Glyphs.Search, 3, SearchInExplorer, "Alt+Enter"));
        }

        if (WebSearchTitle is { } webSearch)
        {
            actions.Add(new PaletteItem(webSearch, Glyphs.Globe, 3, SearchWeb, "Shift+Enter"));
        }

        // 4 收藏、移除、回收站。
        if (CanFavorite(item))
        {
            var favorite = IsFavorite(item);
            actions.Add(new PaletteItem(favorite ? T("取消收藏") : T("加入收藏"), favorite ? Glyphs.StarOff : Glyphs.Favorite, 4,
                () => ToggleFavorite(item), "Ctrl+D"));
        }

        if (IsCommon(item))
        {
            actions.Add(new PaletteItem(T("从常用中移除"), Glyphs.Forget, 4, () => Forget(item), "Ctrl+Delete"));
        }

        // 就地设快捷键（PLAN-v69，mac 4a16eba2）：右边小字写现在的键；会消失的（文件、窗口…）没有这一项
        if (HotKeyTarget(item) is { } hotKey)
        {
            actions.Add(new PaletteItem(T("设置快捷键…"), Glyphs.Keyboard, 4, () => EditHotKey(hotKey), Detail: hotKey.Current));
        }

        // 系统文件夹本身、Windows / Program Files 里的不给（PLAN-v30 §3，mac canTrash）
        if (item.IsFileResult && LauncherOpeners.CanRecycle(item.Target))
        {
            actions.Add(new PaletteItem(T("移到回收站"), Glyphs.Delete, 4, () => MoveToRecycleBin(item), Danger: true));
        }

        // 便携软件（PLAN-v18 §6 A4 A5）：搜到的 exe 能加成启动器的应用；不想看到的应用藏起来（设置 › 启动器 › 应用 里能恢复）
        if (item.IsFileResult && item.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            actions.Add(new PaletteItem(T("添加到启动器的应用"), Glyphs.Add, 4, () => AddToApps(item)));
        }

        if (item.Kind == LauncherKind.App)
        {
            actions.Add(new PaletteItem(T("从启动器里隐藏"), Glyphs.Hide, 4, () => HideApp(item)));
        }

        // 系统命令、关键词命令的改别名（脚本的在上面脚本那一组）
        if (item.Kind != LauncherKind.Script && CommandIdFor(item) is { } commandId && LauncherCommandKeys.Rows.Any(row => row.Id == commandId))
        {
            actions.Add(new PaletteItem(T("改别名…"), Glyphs.Keyboard, 4, () => EditAlias(commandId)));
        }

        // 放到主界面 / 从主界面拿掉（PLAN-v29 M2，mac 442973a1，同 mac 在第 4 节）：「命令和别名」表里的那几种行（脚本、系统命令、关键词命令的提示行）。
        // 放上去的格子点了 = 按它的快捷键（LauncherCommandKeys.Run）；端口、IP 两格在主界面里原地展开
        if (CommandIdFor(item) is { } homeId && LauncherCommandKeys.Rows.Any(row => row.Id == homeId))
        {
            var pinned = HomeLayout.PinnedCommands(SettingsService.Current.HomeCommands).Contains(homeId);
            actions.Add(new PaletteItem(pinned ? T("从主界面拿掉") : T("放到主界面"), Glyphs.Grid, 4, () =>
            {
                SettingsService.Current.HomeCommands = HomeLayout.SetPinned(SettingsService.Current.HomeCommands, homeId, !pinned);
                SettingsService.Save();
                NoticeHost.ShowWith(pinned ? T("已从主界面拿掉") : T("已放到主界面"), string.Empty, NoticeTone.Success, Glyphs.Grid, null);
            }));
        }

        // 画的时候节一变就加分隔线：按节排好（稳定的，节内先后照上面加的），同一节不会被拆成两段
        return actions.OrderBy(action => action.Section).ToList();
    }

    private void EditAlias(string commandId)
    {
        HidePanel();
        ShellRuntime.Instance?.FocusCommand(commandId);
    }

    /// <summary>Ctrl+E（mac ⌘E）：选中的是自己的脚本时用编辑器打开它；不是响一声。</summary>
    public void EditScript(LauncherItem item)
    {
        if (OwnScript(item) is { } own)
        {
            HidePanel();
            ScriptLibrary.Edit(own.Path);
            return;
        }

        Beep();
    }

    /// <summary>
    /// Ctrl+K「关掉这条命令」（mac disable）：从搜索里拿掉（就是 设置 › 启动器「命令和别名」里那个开关），启动器留着、重搜；提示里带「撤销」。
    /// </summary>
    private void DisableCommand(string id, string title)
    {
        LauncherCommandKeys.SetOn(id, false);
        Search(Query);
        ResultsChanged(null);
        NoticeHost.Show(T("已关掉「{0}」", title), T("设置 › 启动器「命令和别名」里能再打开"), NoticeTone.Success,
            new NoticeAction(T("撤销"), () =>
            {
                LauncherCommandKeys.SetOn(id, true);
                // 收起着就不搜（留着的查询可能正好会跑一个列表脚本）；下次呼出自己会搜
                if (_shown)
                {
                    Search(Query);
                    ResultsChanged(null);
                }
            }));
    }

    // ---- 脚本的参数和列表（PLAN-v18 L1 第 7 批）

    /// <summary>
    /// 列表脚本上一次跑出来的：哪条脚本、哪组参数（列表打字时跑的那组；filter 的只按脚本），一行行结果，第几次呼出里跑的（Show）。
    /// 只用来在新的一遍跑完之前先列着（ScriptText.ListRunFor）：普通列表每搜一次都重跑，自己过滤的每次呼出跑一次。
    /// </summary>
    private (string Path, string Key, IReadOnlyList<ScriptLine> Lines, string? Failure, int Show)? _listResult;
    private CancellationTokenSource? _listRun;
    private string? _listPending;

    /// <summary>「哪条脚本 + 哪组参数」那串里的分隔（路径里不会有）。</summary>
    private const char ListKeySeparator = '\u001F';

    /// <summary>列表脚本每跑一次最多几秒。</summary>
    private const int ListLimit = 10;

    /// <summary>呼出过几次（PrepareForShow 加一）：自己过滤的列表脚本认「这次呼出里跑过没有」。</summary>
    private int _showCount;

    /// <summary>正在按刚跑完的列表结果重搜：这一次不再跑。</summary>
    private bool _listArriving;

    /// <summary>
    /// 「别名 空格 参数」那几行（排在普通结果前面，Assemble 里接普通结果）：正在打的参数是下拉的列出选项（Enter / Tab 补进去）；
    /// 列表脚本（mode list）停 0.15 s 跑一遍、每行一条结果（filter 的只跑一次、按打的字过滤），没跑成是一行错误（Failed）、
    /// 跑出来一行都没有就不出行（同 mac：下面照常是普通结果）；从网上下载、还没看过的不跑，是脚本那一行（Enter 先看全文）；
    /// 别的就是脚本那一行。
    /// </summary>
    private (List<LauncherItem> Rows, bool Failed) ScriptRows(ScriptInvocation invocation)
    {
        var script = invocation.Script;
        var rows = new List<LauncherItem>();
        if (invocation.Typing < script.Arguments.Count && script.Arguments[invocation.Typing].Choices.Count > 0)
        {
            var argument = script.Arguments[invocation.Typing];
            var typed = invocation.Typing < invocation.Arguments.Count ? invocation.Arguments[invocation.Typing] : string.Empty;
            if (argument.OptionFor(typed) is null || invocation.Arguments.Count <= invocation.Typing)
            {
                var folded = LauncherMatch.Fold(typed);
                rows.AddRange(Filtered(folded, argument.Choices.Select(option =>
                {
                    var (names, initials) = SearchTerms(folded, option.Title);
                    return new LauncherItem
                    {
                        Names = names,
                        Initials = initials,
                        Kind = LauncherKind.Prompt,
                        Target = "script-option:" + option.Value,
                        Title = option.Title,
                        Subtitle = argument.Placeholder,
                        Completion = ScriptText.OptionCompletion(invocation, option.Title),
                    };
                })));
                if (rows.Count > 0)
                {
                    rows.Add(ScriptItem(script, invocation.Arguments) with { Subtitle = T("从下面选一个「{0}」", argument.Placeholder) });
                    return (rows, false);
                }
            }
        }

        // 没填够、下拉参数填的不是选项：说清还要什么、能选哪几个，列表脚本也不拿它去跑（mac invocationRows / startList）
        var wants = invocation.IsMissing
            ? T("输入「{0} 空格 {1}」", invocation.Keyword,
                string.Join(" ", script.Arguments.Take(script.RequiredCount).Skip(invocation.Arguments.Count).Select(argument => argument.Placeholder)))
            : script.InvalidChoice(invocation.Arguments) is { } bad
                ? T("「{0}」不是「{1}」能选的：{2}", invocation.Arguments[bad], script.Arguments[bad].Placeholder,
                    string.Join(" / ", script.Arguments[bad].Choices.Select(option => option.Title)))
                : null;
        if (wants is not null)
        {
            rows.Add(ScriptItem(script, invocation.Arguments) with { Subtitle = wants });
            return (rows, false);
        }

        // 从网上下载、还没看过的列表脚本也不跑（mac invocationRows / startList 同一个条件）：看过全文去掉标记、脚本库重读完才跑
        if (script.Mode != ScriptMode.List || script.IsDownloaded)
        {
            var row = ScriptItem(script, invocation.Arguments);
            if (script.IsDownloaded)
            {
                row = row with { Subtitle = T("从网上下载的脚本，↩ 先看一眼") };
            }

            rows.Add(row);
            return (rows, false);
        }

        // 列表：filter 的一次呼出只跑一次（不带参数）、按打的字过滤；别的每搜一次跑一遍，跑完之前先列着这条脚本上一次的，
        // 多打一个字换了参数也一样（mac kept）：不然每打一个字列表塌成「正在运行…」一行再长回来
        var key = ListKey(invocation);
        var cached = _listResult?.Key == key ? _listResult : null;
        var run = ScriptText.ListRunFor(cached is not null, script.Filters, cached?.Show == _showCount, _listArriving);
        if (run == ListRun.Rerun)
        {
            StartList(script, invocation.Arguments, key);
        }

        if (cached is null)
        {
            StartList(script, invocation.Arguments, key);
            // 只接着列眼前就列着的（mac 从 results 里挑）：删光了重打的、上一次呼出留下的不拿出来
            cached = _listResult is { } last && last.Failure is null && last.Lines.Count > 0 && last.Path == script.Path &&
                     Results.Any(item => item.Target.StartsWith("scriptline:", StringComparison.Ordinal) && item.Target != "scriptline:-1")
                ? last
                : null;
        }

        if (cached is { } result)
        {
            if (result.Failure is { } failure)
            {
                return (new List<LauncherItem> { ListNote(script, failure) }, true);
            }

            if (result.Lines.Count == 0)
            {
                // 脚本一行都没给：不出行，下面照常是普通结果；什么都没有时那一行字说是它没给（mac startList 的 emptyText）
                EmptyText = T("「{0}」没有给出结果", script.Title);
                return (rows, false);
            }

            // 自己过滤的：标题、说明、拼音、首字母都认（Filtered）
            var filter = script.Filters ? LauncherMatch.Fold(string.Join(" ", invocation.Arguments)) : string.Empty;
            rows.AddRange(Filtered(filter, result.Lines.Select((line, index) =>
            {
                var (names, initials) = SearchTerms(filter, line.Title, line.Subtitle);
                return new LauncherItem
                {
                    Names = names,
                    Initials = initials,
                    Kind = LauncherKind.Script,
                    Target = $"scriptline:{index}",
                    Title = line.Title,
                    Subtitle = line.Subtitle,
                    // 写了 url / path 的行右边写「网址」「文件」（mac kindTitle），不能选的不写
                    Note = !line.IsValid ? null
                        : line.OpensUrl is not null ? L10n.Id("launcher.kind.url", "网址")
                        : line.OpensFile is not null ? L10n.Id("launcher.kind.file", "文件") : null,
                    Payload = line.Value,
                    Completion = line.Autocomplete is { } complete ? invocation.Keyword + " " + complete : null,
                };
            })));

            // 自己过滤的按打的字一行都没剩：同样不出行（mac filtered 是空的就是空的）
            return (rows, false);
        }

        return (new List<LauncherItem> { ListNote(script, T("正在运行…")) }, false);
    }

    /// <summary>列表脚本的一次结果认什么：自己过滤的只认是哪条脚本，别的连参数一起认。</summary>
    private static string ListKey(ScriptInvocation invocation)
        => invocation.Script.Filters
            ? invocation.Script.Path
            : invocation.Script.Path + ListKeySeparator + string.Join(ListKeySeparator, invocation.Arguments);

    /// <summary>按打的字过滤用的叫法（标题、说明、拼音、首字母，同搜应用）；没打字时不去算。</summary>
    private static (List<string> Names, List<string> Initials) SearchTerms(string filter, string title, string? subtitle = null)
        => filter.Length > 0
            ? LauncherMatch.SearchTerms(title, null, null, subtitle is null ? new[] { title } : new[] { title, subtitle })
            : (new List<string>(), new List<string>());

    /// <summary>对得上 filter 的（没打字是全部），按匹配分排、同分照原来的顺序（mac filtered）：自己过滤的列表脚本、下拉参数的选项。</summary>
    private static IEnumerable<LauncherItem> Filtered(string filter, IEnumerable<LauncherItem> items)
        => filter.Length == 0
            ? items
            : items.Select(item => (Item: item, Score: LauncherMatch.Score(filter, item))).Where(entry => entry.Score > 0)
                .OrderByDescending(entry => entry.Score).Select(entry => entry.Item);

    private LauncherItem ListNote(ScriptCommand script, string text) => new()
    {
        Kind = LauncherKind.Script,
        Target = "scriptline:-1",
        Title = script.Title,
        Subtitle = text,
    };

    /// <summary>
    /// 停 0.15 s（还在打字就撤掉，mac listDelay）跑列表脚本，跑完记下结果、眼下要的还是它就重搜；同一组参数再跑（重新呼出、重搜）同样等。
    /// </summary>
    private void StartList(ScriptCommand script, IReadOnlyList<string> arguments, string key)
    {
        if (_listPending == key)
        {
            return;
        }

        _listRun?.Cancel();
        var cts = new CancellationTokenSource();
        _listRun = cts;
        _listPending = key;
        var show = _showCount;
        // 列表每跑一次最多等 10 秒（mac listTimeout）：打字时一直在重跑，慢的不能挂着；没跑完说的秒数也是这次真用的
        script = script with { Timeout = script.Limit == 0 ? ListLimit : Math.Min(script.Limit, ListLimit) };
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(150, cts.Token);
                var outcome = await ScriptRunner.RunAsync(script, script.Filters ? Array.Empty<string>() : arguments, cts.Token);
                if (cts.IsCancellationRequested)
                {
                    return;
                }

                var failure = ScriptHost.Failure(outcome, script);
                var lines = ScriptText.Lines(outcome.Output, script.Folder);
                dispatcher?.TryEnqueue(() =>
                {
                    if (_listPending != key)
                    {
                        return;
                    }

                    _listPending = null;
                    _listResult = (script.Path, key, lines, failure, show);
                    // 等的时候接着打了字（过滤的字、末尾一个空格）、要的还是这一次的结果就重搜；已经不是在用这条脚本了：结果记着，不动眼前的列表
                    if (_shown && ScriptText.InvocationFor(Query, Scripts, ScriptAlias) is { } now && ListKey(now) == key)
                    {
                        // 结果到之前按了 Enter：执行这次的第一条
                        var runs = _runsWhenListed;
                        _listArriving = true;
                        try
                        {
                            Search(Query);
                        }
                        finally
                        {
                            _listArriving = false;
                        }

                        ResultsChanged(null);
                        if (runs && Results.FirstOrDefault() is { } first && first.Target.StartsWith("scriptline:", StringComparison.Ordinal))
                        {
                            Execute(first);
                        }
                    }
                });
            }
            catch (OperationCanceledException)
            {
                // 打字撤掉了
            }
        });
    }

    /// <summary>列表的一行：Enter 打开它的网址 / 文件，不然粘贴它的值；valid = false 的只响一声。</summary>
    private void RunListLine(LauncherItem item)
    {
        if (ListLine(item) is not { } line)
        {
            Beep();
            return;
        }

        if ((line.OpensUrl ?? line.OpensFile) is { } open)
        {
            Executed = true;
            HidePanel();
            if (LauncherOpeners.Start(open) is { } error)
            {
                NoticeHost.Show(T("打不开"), error, NoticeTone.Warning);
            }

            return;
        }

        Paste(line.Value);
    }

    /// <summary>
    /// Enter 跑脚本（PLAN-v18 L1）：要参数的只打了名字时先补「别名 空格」；必填的没填够响一声；写了 confirm 的先上膛；
    /// 跑之前收起启动器（粘贴往原来的前台粘），结果交给 ScriptHost。
    /// </summary>
    private void RunScript(LauncherItem item)
    {
        if (item.Target.StartsWith("scriptline:", StringComparison.Ordinal))
        {
            RunListLine(item);
            return;
        }

        if (Scripts.FirstOrDefault(script => string.Equals(script.Path, item.Target, StringComparison.OrdinalIgnoreCase)) is not { } script)
        {
            Beep();
            return;
        }

        var arguments = item.Payload is null
            ? Array.Empty<string>()
            : item.Payload.Split('\u001F', StringSplitOptions.RemoveEmptyEntries);
        if (script.TakesInput && item.Payload is null)
        {
            Complete(item);
            return;
        }

        if (arguments.Length < script.RequiredCount || script.InvalidChoice(arguments) is not null)
        {
            Beep();
            Announce(arguments.Length < script.RequiredCount ? T("还要填「{0}」", script.Arguments[arguments.Length].Placeholder) : T("选项里没有这个"));
            return;
        }

        // 从网上下载的：列表原地换成全文，看过了才跑（写了 confirm 的不再上膛：看全文就是确认；PLAN-v41 复查 MD:74，mac showReview）
        if (script.IsDownloaded)
        {
            ShowReview(script, arguments);
            return;
        }

        if (script.Confirmation is { } text && !Confirm(item, commandKey: false, text))
        {
            return;
        }

        // 密码参数：不记使用（mac 第三轮 C3）
        if (!script.HasSecret)
        {
            Record(item with { Payload = null, Subtitle = string.Empty });
        }

        StartScript(script, arguments);
    }

    /// <summary>「从启动器里隐藏」：记进隐藏名单（按目标），这一行原地删掉；设置 › 启动器 › 应用 里能恢复。</summary>
    private void HideApp(LauncherItem item)
    {
        var hidden = SettingsService.Current.LauncherHiddenApps ?? new List<string>();
        if (!hidden.Contains(item.Target, StringComparer.OrdinalIgnoreCase))
        {
            hidden.Add(item.Target);
        }

        SettingsService.Current.LauncherHiddenApps = hidden;
        SettingsService.Save();
        AppCatalog.Instance?.Remove(item.Target);
        RemoveRows(new HashSet<string> { item.Id });
        NoticeHost.Show(T("已从启动器里隐藏「{0}」", item.Title), T("设置 › 启动器 › 应用 里能恢复"), NoticeTone.Success);
    }

    /// <summary>「添加到启动器的应用」：这个 exe 记进应用文件夹那一节（单个程序），重新扫一遍应用。</summary>
    private void AddToApps(LauncherItem item)
    {
        var folders = SettingsService.Current.LauncherAppFolders ?? new List<string>();
        if (!folders.Contains(item.Target, StringComparer.OrdinalIgnoreCase))
        {
            folders.Add(item.Target);
        }

        SettingsService.Current.LauncherAppFolders = folders;
        SettingsService.Save();
        AppCatalog.Instance?.Rescan();
        NoticeHost.Show(T("已添加「{0}」", Path.GetFileNameWithoutExtension(item.Target)), T("过一会儿就能当应用搜到"), NoticeTone.Success);
    }

    /// <summary>
    /// 移到回收站（能放回，不二次确认）：轻提示说一声、带「撤销」（PLAN-v30 §2，mac 第五轮体检 U5①：从回收站挪回原处，原处有同名的不覆盖），
    /// 结果行原地删掉。找不到删除记录（这块盘没有回收站之类）时不给撤销，照旧说「在回收站里能还原」。
    /// </summary>
    private void MoveToRecycleBin(LauncherItem item)
    {
        if (LauncherOpeners.Recycle(item.Target, out var recycled) is { } error)
        {
            NoticeHost.Show(T("没能移到回收站"), error, NoticeTone.Error);
            return;
        }

        if (recycled is null)
        {
            NoticeHost.ShowWith(T("已移到回收站「{0}」", item.Title), T("在回收站里能还原"), NoticeTone.Success, Glyphs.Delete, null);
        }
        else
        {
            var name = Path.GetFileName(recycled.Original);
            NoticeHost.ShowWith(T("已移到回收站「{0}」", item.Title), string.Empty, NoticeTone.Success, Glyphs.Delete, null, new NoticeAction(T("撤销"), () =>
            {
                if (LauncherOpeners.PutBack(recycled) is { } problem)
                {
                    NoticeHost.Show(T("没能放回「{0}」", name), problem, NoticeTone.Warning);
                    return;
                }

                NoticeHost.ShowWith(T("已放回「{0}」", name), string.Empty, NoticeTone.Success, Glyphs.Undo, null);
                AfterPutBack();
            }));
        }

        // 读过的文件夹内容作废（删的可能就在正在列的文件夹里，mac pathListings = [:]）
        ForgetPaths();
        RemoveRows(new HashSet<string> { item.Id });
    }

    /// <summary>
    /// 移到回收站了的几行从列表里拿掉（mac withAnimation(settle)）：那几行淡掉、下面的顶上来，选中停在原来的位置（面板 RowsRemoved 里做）。
    /// </summary>
    internal void RemoveRows(HashSet<string> removed)
    {
        RowsRemoving(removed);
        // 前面删掉几行，分组标题跟着往前挪；一组里一行都不剩了就不出它
        var before = Results;
        Results = before.Where(result => !removed.Contains(result.Id)).ToList();
        FavoriteCount -= before.Take(FavoriteCount).Count(result => removed.Contains(result.Id));
        Groups = Groups
            .Select(group => group with { Row = group.Row - before.Take(group.Row).Count(result => removed.Contains(result.Id)) })
            .Where(group => group.Row < Results.Count).ToList();
        RowsRemoved();
    }
}
