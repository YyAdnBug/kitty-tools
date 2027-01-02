// 设置窗换页（PLAN-v53，照 mac 0.12.0 SettingsNavigation、LaterSections、SettingsPageCache）：
// - 点侧栏一行：这一刻只挪选中块，16 ms 后才建右边的页；等着的时候又点了别的，只建最后点的那一页（Core SettingsPick）。别处直接换页以它为准。
// - 换页、推进、返回都瞬时：不淡入、不滑入。
// - 长的页（剪贴板、快捷键、资源管理器右键、「命令和别名」、一条提醒）先建第一屏那几组，往下的一批一批隔 16 ms 补（Later）；
//   同一处重建、返回、要落到某一行、开着读屏、窗口不在前台时一次建全。
// - 剪贴板、快捷键这两页（控件最多）切走后先放着：30 秒内切回来原样挂上、停在原来滚到的地方；最多放一张，设置存过一次（控件是照当时的值建的，
//   不是绑定）、换了外观、窗口藏起来或最小化就丢掉。
// - 「上次停在哪一页」不在换页时存：关窗、设置窗失去前台、退出时才存（存一次设置，热键、各功能的开关都要跟着查一遍，压在点下去的那一下里）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>建好的一页：表单那一栏和建它时记下的东西。换一页就是新的一份；切走的页先放着时原样留着。</summary>
    private sealed class PageForm(StackPanel? content = null)
    {
        /// <summary>表单那一栏：同一页重建时接着用原来那一栏（滚动位置照旧），换页是新的一栏。</summary>
        // 透明底：功能关着时变灰的行不接点击（IsHitTestVisible = false），滚轮落在它们上面时也要能滚动这一页
        public StackPanel Content { get; } = content ?? new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };

        /// <summary>这一页上登记过的行（SettingsIndex 的 id → 那一行）。</summary>
        public Dictionary<string, FrameworkElement> Anchors { get; } = new(StringComparer.Ordinal);

        public List<Action> BrowserRefreshers { get; } = new();

        /// <summary>快捷键页（和命令表）：动作 → 那一行 / 录制框 / 清除钮 / 它所在那一节的标题。</summary>
        public Dictionary<string, Border> HotKeyCards { get; } = new();

        /// <summary>这一页上写着注册不上的动作（FollowOccupied 盯着它们）。</summary>
        public HashSet<string> FailedKeys { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, Button> HotKeyBoxes { get; } = new();

        public Dictionary<string, Button> HotKeyClears { get; } = new();

        public Dictionary<string, FrameworkElement> HotKeySections { get; } = new();

        /// <summary>功能关着时从哪一行起变灰、哪几样除外（ApplyGate）。</summary>
        public Feature? GateFeature { get; set; }

        public int GateFrom { get; set; }

        public HashSet<UIElement> Ungated { get; } = new();

        /// <summary>页头右边的总开关。</summary>
        public ToggleSwitch? HeaderSwitch { get; set; }

        /// <summary>每张列表最后选到的那一行（「−」删它）和它的「−」按钮。</summary>
        public Dictionary<string, Border> ListPicked { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, Button> ListRemove { get; } = new(StringComparer.Ordinal);

        /// <summary>这一页上的程序名单被同步换成另一份了没有（OnSyncChanged 看它；页上没有名单时是 null）。</summary>
        public Func<bool>? ListReplaced { get; set; }

        /// <summary>切走再回来时现读一遍的（剪贴板「图片当前占用」）。</summary>
        public List<Action> Returns { get; } = new();

        /// <summary>设置存过一次之后重读的：页头那一句（子页的「现在的状态」，AddSubpageHeader）、「恢复默认」亮不亮（ResetButton）。</summary>
        public Action? Status { get; set; }
    }

    private PageForm _page = null!;

    /// <summary>右边此刻摆着的是哪一页（建好时记下）：和要建的不一样就是换页。</summary>
    private string? _builtPage;

    /// <summary>摆着的推进了几层（0 = 那一页本身），和推进每一层之前滚到了哪：返回时滚回去（mac 的 NavigationStack 留着底下那一页）。</summary>
    private int _builtDepth;

    private readonly List<double> _leftAt = new();

    /// <summary>推进了几层：子页（怎么写脚本是两层）、详情、翻译服务详情各算一层；「高级…」是表单，不算；插件的页是换页。</summary>
    private int RouteDepth()
        => (_subpage is { } sub && sub != SettingsIndex.Advanced ? SettingsIndex.Parent(_currentPage, sub) is null ? 1 : 2 : 0)
           + (_detail is not null ? 1 : 0)
           + (_serviceDetail is not null ? 1 : 0);

    // ---- 侧栏点了一页

    /// <summary>
    /// 等多久再建新的一页（mac 16 ms）：先让选中块那一帧画出去。DispatcherQueue 的低优先级不保证排在这一帧提交之后，所以用计时。
    /// </summary>
    private const int PickDelayMs = 16;

    private DispatcherQueueTimer? _pickTimer;

    /// <summary>点了侧栏的一页（↑↓ 也是；同 mac SettingsNavigation.pick）：选中块当场挪过去，右边的页下一拍再建。正在录快捷键就先不录了（mac 2027-01-01，原来点了不换页）。</summary>
    private void SelectPage(string tag)
    {
        if (_recordingAction is { } recording)
        {
            StopRecording(recording, null);
        }

        if (_pick.Pick(tag))
        {
            if (_pickTimer is null)
            {
                _pickTimer = DispatcherQueue.CreateTimer();
                _pickTimer.IsRepeating = false;
                _pickTimer.Interval = TimeSpan.FromMilliseconds(PickDelayMs);
                _pickTimer.Tick += (_, _) => CommitPick();
            }

            _pickTimer.Start();
        }

        UpdateNavSelection();
    }

    /// <summary>等到了：换到最后点的那一页，从子页、详情回到那一页本身。点的就是正看着的那一页（没推进子页）时什么都不用建。</summary>
    private void CommitPick()
    {
        if (_pick.Commit() is not { } tag || IsClosed)
        {
            return;
        }

        if (tag == _builtPage && !_stale && _subpage is null && _detail is null && _serviceDetail is null)
        {
            UpdateNavSelection();
            return;
        }

        PopToRoot();
        BuildPage(tag);
    }

    /// <summary>推进着的子页、详情都收起（接着 BuildPage 就是那一页的最上层）。</summary>
    private void PopToRoot()
    {
        _serviceDetail = null;
        _subpage = null;
        FlushDetail();
        _detail = null;
    }

    // ---- 建一页

    /// <summary>自检一次建全、切走的页不留（SettingsProbe、UiSnapshotProbe 建完马上读页面上的东西）。</summary>
    internal static bool BuildsAtOnce { get; set; }

    /// <summary>whole：一次建全（马上要滚到某一行）。</summary>
    private void BuildPage(string page, bool whole = false)
    {
        _pickTimer?.Stop();
        var watch = Stopwatch.StartNew();
        // 详情页改的先写掉；换到别的页，详情收起（PLAN-v23 E1）
        FlushDetail();
        StopPreviews();
        if (_detail is { } open && open.Page != (page == "launcher" && _launcherSubpage == "web" ? "launcher-web" : page))
        {
            _detail = null;
        }

        if (page != "translate")
        {
            _serviceDetail = null;
        }

        // 子页、「高级」只属于它那一页：从别处换到另一页时收起（PLAN-v28 X2）
        if (_subpageOwner != page)
        {
            _subpage = null;
        }

        LeaveDetail();
        var arriving = page != _builtPage;
        // 从插件自己的页回插件页：滚回原来的地方（ScrollTarget），要一次建全
        var fromPlugin = page == "plugins" && arriving && _builtPage is { } plugin && SettingsSidebar.PluginPages.Contains(plugin);
        ParkedPage? parked = null;
        if (arriving)
        {
            parked = LeavePage(page);
            // 删掉了的选项：换页回来就照此刻的值重新看列不列（RetiredRow）
            _retiredShown.Clear();
        }

        _later.Clear();
        _laterTimer?.Stop();
        _currentPage = page;
        _stale = false;
        // 开着的「高级…」表单先留着：同一页重建（拨开关、恢复默认）时换上新建的那份、不重演入场、滚动和焦点照旧（PLAN-v44 复查 B2）
        var openSheet = _advanced;
        _advanced = null;
        StopPageTimers();
        _backAction = null;
        _titleOverride = null;
        if (parked is not null && _subpage is null && _detail is null && _serviceDetail is null)
        {
            RestorePage(parked);
            Log.Info($"settings.restore {page}");
        }
        else
        {
            var was = _scroll.VerticalOffset;
            _page = arriving ? new PageForm() : new PageForm(_page.Content);
            _content = _page.Content;
            _content.Children.Clear();
            _pinned.Children.Clear();
            _scroll.Content = _content;
            // 「高级…」是盖在页面上的表单（PLAN-v44，mac AdvancedSheet）：先照常建页面本身，建完再把「高级」建进表单
            var sheet = _subpage == SettingsIndex.Advanced;
            if (sheet)
            {
                _subpage = null;
            }

            // 换到这一页、推进一个子页时才分批；返回要滚回原来的地方、同一处重建要停在手底下，都一次建全
            _batches = (arriving || RouteDepth() > _builtDepth) && !fromPlugin && !whole && !sheet && !BuildsAtOnce && _active && AppWindow.IsVisible && !ScreenReader.IsOn;
            BuildBody(page);
            _batches = false;
            AddResetRow();
            ApplyGate();
            SettingsUi.GroupCards(_content, _content.Spacing);
            // 建的时候详情页那一条可能已经没了（退回了列表），所以建完再看推进了几层
            if (ScrollTarget(arriving, fromPlugin, was, RouteDepth()) is { } y)
            {
                if (y > 0)
                {
                    // 刚建好还没排过版，长度是 0，当场滚不过去：先排一遍
                    _scroll.UpdateLayout();
                }

                _scroll.ChangeView(null, y, null, disableAnimation: true);
            }

            if (sheet)
            {
                _subpage = SettingsIndex.Advanced;
                ShowAdvancedSheet(_currentPage, () => BuildBody(_currentPage), openSheet?.Page == _currentPage ? openSheet : null);
            }

            var sub = _subpage is null ? string.Empty : "." + _subpage;
            Log.Info($"settings.build {_currentPage}{sub} ms={watch.ElapsedMilliseconds} later={_later.Count}");
        }

        if (openSheet is not null)
        {
            // 「完成」、Esc、返回：收回到工具栏下面（mac sheet）；换上了新的那份、换到别的页时直接撤
            DismissSheet(openSheet.Card, animate: _advanced is null && openSheet.Page == _currentPage);
        }

        FollowOccupied();
        // 没有一句说明、也没有总开关的页不画页头，表单从第一组开始
        _pinned.Visibility = _pinned.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateBack();
        _builtPage = _currentPage;
        _builtDepth = RouteDepth();
        _shownDetail = _detail;
        RememberPage(arriving);
        // 新功能标记：换到这一页时算一遍（看着的这页原来标着的留着，换页才没）
        _whatsNewShown = WhatsNew.Shown(_currentPage, WhatsNewHost.Current(), _whatsNewShown);
        RebuildSidebar();
        if (!_active && _everShown)
        {
            // 在后台重建的（同步改了设置）：新建的分段也是中性灰，回到前台才换回强调色
            MarkSegments();
        }

        if (_later.Count > 0)
        {
            StartLater();
        }
    }

    /// <summary>在读着「朗读标题」试听的那句（提醒的详情）；别处的朗读不归设置管。</summary>
    private string? _spokenPreview;

    /// <summary>试听着的声音停掉（换页、重建、关窗；mac onDisappear）：提示音和「朗读标题」，翻译浮窗自己在读的不碰。</summary>
    private void StopPreviews()
    {
        ReminderSound.StopPreview();
        if (_spokenPreview is { } text && Speech.Speaking == text)
        {
            Speech.Stop();
        }

        _spokenPreview = null;
    }

    /// <summary>离开插件页那一刻它滚到哪。</summary>
    private double _pluginsAt;

    /// <summary>
    /// 建好之后滚到哪：换页、推进到顶上（推进前那一层滚到了 was，记下来），返回滚回那一层原来的地方，同一层重建不动（null）。
    /// _leftAt 的第 n 项是推进第 n + 1 层之前滚到的地方。插件自己的页在侧栏里算「插件」的下一层、这里却是另一页：
    /// 离开插件页时另记一份，从那些页回来滚回去（mac keepScroll，2027-01-01，原来回到最顶上）。
    /// </summary>
    private double? ScrollTarget(bool arriving, bool fromPlugin, double was, int depth)
    {
        if (arriving)
        {
            if (_builtPage == "plugins")
            {
                _pluginsAt = _leftAt.Count > 0 ? _leftAt[0] : was;
            }

            _leftAt.Clear();
            return fromPlugin && depth == 0 ? _pluginsAt : 0;
        }

        if (depth == _builtDepth)
        {
            return null;
        }

        var back = depth < _leftAt.Count ? _leftAt[depth] : 0;
        var kept = Math.Min(depth, _builtDepth);
        if (_leftAt.Count > kept)
        {
            _leftAt.RemoveRange(kept, _leftAt.Count - kept);
        }

        if (depth < _builtDepth)
        {
            return back;
        }

        _leftAt.Add(was);
        // 一下推进两层（搜索落到「怎么写脚本」里）：中间那一层没看过，记成顶上
        while (_leftAt.Count < depth)
        {
            _leftAt.Add(0);
        }

        return 0;
    }

    // ---- 第一屏以下晚一拍建（mac LaterSections）

    private readonly Queue<Action> _later = new();

    private DispatcherQueueTimer? _laterTimer;

    private bool _batches;

    /// <summary>这几组在第一屏以下：换到这一页、推进这个子页时晚一批再建（按先后，一批一次）；不分批的时候当场建。断在组和组之间，别把一组拆成两批。</summary>
    private void Later(Action build)
    {
        if (_batches && !_buildingSheet)
        {
            _later.Enqueue(build);
        }
        else
        {
            build();
        }
    }

    private void StartLater()
    {
        if (_laterTimer is null)
        {
            _laterTimer = DispatcherQueue.CreateTimer();
            _laterTimer.IsRepeating = false;
            _laterTimer.Interval = TimeSpan.FromMilliseconds(PickDelayMs);
            _laterTimer.Tick += (_, _) => BuildLater();
        }

        _laterTimer.Start();
    }

    private void BuildLater()
    {
        // 侧栏又点了别的页：先不建，马上要换走了；换页时 _later 清空
        if (_later.Count == 0 || IsClosed)
        {
            return;
        }

        if (_pick.Picked is null)
        {
            var watch = Stopwatch.StartNew();
            _later.Dequeue()();
            ApplyGate();
            SettingsUi.GroupCards(_content, _content.Spacing);
            Log.Info($"settings.build-later {_currentPage} ms={watch.ElapsedMilliseconds} left={_later.Count}");
        }

        if (_later.Count > 0)
        {
            StartLater();
        }
    }

    // ---- 切走的页先放着（mac SettingsPageCache：只有剪贴板、快捷键两页，最多一张，30 秒）

    private sealed record ParkedPage(string Page, PageForm Form, List<UIElement> Pinned, double Offset);

    private ParkedPage? _parked;

    private DispatcherQueueTimer? _parkTimer;

    private static bool Keeps(string page) => page is "clipboard" or "hotkeys";

    /// <summary>
    /// 从此刻那一页换到 next：原来放着的那张拿出来（是 next 就交回去原样挂上，不是就丢掉）；这一页是剪贴板或快捷键页本身就换它放着
    /// （没补完的、旧了的、窗口没露着的不放）。
    /// </summary>
    private ParkedPage? LeavePage(string next)
    {
        // 录着快捷键时换页：录的先停掉
        if (_recordingAction is { } recording)
        {
            StopRecording(recording, null);
        }

        var back = _parked is { } waiting && waiting.Page == next ? waiting : null;
        DropParked();
        if (_builtPage is { } leaving && Keeps(leaving) && _builtDepth == 0 && _advanced is null && _later.Count == 0 && !_stale && !BuildsAtOnce && AppWindow.IsVisible)
        {
            _parked = new ParkedPage(leaving, _page, _pinned.Children.ToList(), _scroll.VerticalOffset);
            if (_parkTimer is null)
            {
                _parkTimer = DispatcherQueue.CreateTimer();
                _parkTimer.IsRepeating = false;
                _parkTimer.Interval = TimeSpan.FromSeconds(30);
                _parkTimer.Tick += (_, _) => DropParked();
            }

            _parkTimer.Start();
        }

        return back;
    }

    /// <summary>放着的那一页原样挂回来，停在原来滚到的地方；活的数现读一遍。</summary>
    private void RestorePage(ParkedPage parked)
    {
        _page = parked.Form;
        _content = parked.Form.Content;
        _pinned.Children.Clear();
        foreach (var element in parked.Pinned)
        {
            _pinned.Children.Add(element);
        }

        _leftAt.Clear();
        _scroll.Content = _content;
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, parked.Offset, null, disableAnimation: true);
        foreach (var refresh in parked.Form.Returns)
        {
            refresh();
        }
    }

    /// <summary>丢掉放着的那一页（30 秒到了、设置存过、换了外观、窗口藏起来或最小化）。</summary>
    private void DropParked()
    {
        _parkTimer?.Stop();
        _parked = null;
    }

    // ---- 记住停在哪一页

    /// <summary>
    /// 换到一页之后（PLAN-v23 W1 W7 W8，同 mac SettingsRoot.onChange(of: page)）：从别处跳过来、旧搜索词把它筛掉了就清掉搜索词；
    /// 它在收起的组里就把那组展开并记住。
    /// </summary>
    private void RememberPage(bool pageChanged)
    {
        // 侧栏里这一页那一行还列着就留着搜索词（mac keepsQuery：插件的页算「插件」那一行——搜「最近删除」停在便签页、‹ 回插件页时不清）；
        // 列着的页算上搜到的行所在的页（ListedPages，PLAN-v41 复查 A1）：点了「设置项」里的结果不清搜索词
        if (_sidebarQuery.Length > 0 && !ListedPages(_sidebarQuery)
                .Any(page => SettingsSidebar.SidebarPage(page) == SettingsSidebar.SidebarPage(_currentPage)))
        {
            _sidebarQuery = string.Empty;
            _search.Text = string.Empty;
        }

        // 只在换到这一页的那一下展开它所在的组（同 mac onChange(of: page)）：同一页重建时不动，点组标题收起来的就留着收起
        if (pageChanged && SettingsSidebar.GroupTitle(_currentPage) is { } group &&
            SettingsService.Current.SettingsCollapsedGroups?.Remove(group) == true)
        {
            SaveOwn();
        }
    }

    /// <summary>「上次停在哪一页」（mac SettingsNavigation.remember）：关窗、设置窗失去前台、退出时调，和存着的一样就不写。</summary>
    internal void RememberLastPage()
    {
        if (!_pick.ShouldRemember(SettingsService.Current.SettingsLastPage))
        {
            return;
        }

        SettingsService.Current.SettingsLastPage = _currentPage;
        SaveOwn();
    }

    /// <summary>设置窗自己记的东西（上次的页、收起的组、窗口位置）存盘：不算「别处存了设置」，不让下次切回来再整页重建一遍。</summary>
    private void SaveOwn()
    {
        _savingOwn = true;
        try
        {
            SettingsService.Save();
        }
        finally
        {
            _savingOwn = false;
        }
    }

    private bool _savingOwn;

    // ---- 删掉了的选项（mac RetiredRows）

    /// <summary>这一页上列出来过的（改回默认当场不从手底下消失）；换页、关窗时清。</summary>
    private readonly HashSet<string> _retiredShown = new(StringComparer.Ordinal);

    /// <summary>
    /// 删掉了的选项那一行（名单在 Core SettingsIndex.Retired，搜索和启动器搜设置看同一条）：改过才列，没改过的人页面上就没有它、效果是默认值。
    /// 列出来以后就一直在，改回默认的那一下不消失，换页回来、关掉设置窗再打开才没有。build 建出那一行（自己加进页面），这里挂上锚。
    /// </summary>
    private FrameworkElement? RetiredRow(string id, Func<FrameworkElement> build)
    {
        if (!_retiredShown.Contains(id))
        {
            if (SettingsIndex.Find(id) is not { } item || !SettingsIndex.IsListed(item, IsChanged))
            {
                return null;
            }

            _retiredShown.Add(id);
        }

        return Anchor(id, build());
    }

    /// <summary>关窗：这一页上有改回默认的删掉了的行，下次打开时重建（窗口关掉只是藏起来，页面还是那一份）。</summary>
    private void RecheckRetired()
    {
        if (_retiredShown.Any(id => SettingsIndex.Find(id) is { } item && !SettingsIndex.IsListed(item, IsChanged)))
        {
            _stale = true;
        }

        _retiredShown.Clear();
    }

    /// <summary>这一项设置和默认值不一样（没接上读写的不算改过）。</summary>
    internal static bool IsChanged(string key)
        => SettingsSyncFields.ReadField(SettingsService.Current, key) is { } value && !value.Equals(SettingsSyncFields.DefaultField(key));
}
