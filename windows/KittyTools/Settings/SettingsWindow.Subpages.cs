// 设置里推进去的子页和「高级」（PLAN-v28 X2 X4 X5，照 mac SettingsSubpage.swift / AdvancedSheet.swift / SettingsReset.swift）：
// 一页里同一主题 4 项以上、或本身是一组状态的，外面留一行推进行（行尾写现在的状态），点进去是一页：左上角「‹ 上一页」、页头一句现在的状态。
// 零散的、一年改一次的收进页面最后一行「高级」（D1 = A：推进的子页，不是对话框——Windows 设置里「高级 xx 设置」都是推进去的一页）。
// 子页和「高级」最后一行右边「恢复默认」：只管登记在这里的设置里这台电脑改过的那几个，点了不问、顶部提示带「撤销」（原样写回）；
// 会当场删数据的上限、功能开关不管（SettingsIndex.ResetKeys）。子页是哪一个记在 _subpage（只属于 _subpageOwner 那一页，换页就收起）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>此刻推进去的子页（SettingsIndex.Subpages 的名字，或 "advanced"）；null = 页本身。</summary>
    private string? _subpage;

    /// <summary>_subpage 是哪一页的。</summary>
    private string? _subpageOwner;

    /// <summary>这一页上登记过的行（SettingsIndex 的 id → 那一行），搜索、别处直达时滚到它、描一圈。</summary>
    private Dictionary<string, FrameworkElement> _anchors => _page.Anchors;

    private void SetSubpage(string page, string? sub)
    {
        _subpage = sub;
        _subpageOwner = page;
    }

    /// <summary>
    /// 推进 / 退出一个子页（sub = null 回到页本身）：推进去从顶上开始，返回时停在原来滚到的地方（ScrollTarget）；「高级…」是盖在页面上的表单，
    /// 开、关它时底下的页面不动。
    /// </summary>
    private void OpenSubpage(string page, string? sub)
    {
        SetSubpage(page, sub);
        _commandFilter = string.Empty;
        _commandOnly = null;
        // 删掉了的选项改回默认以后，换一层回来就没有了（mac RetiredRows 跟着视图重建）
        _retiredShown.Clear();
        BuildPage(page);
    }

    /// <summary>登记一行（SettingsIndex 的 id）：返回原样，好直接包在 Children.Add 里。</summary>
    private T Anchor<T>(string id, T element) where T : FrameworkElement
    {
        _anchors[id] = element;
        return element;
    }

    /// <summary>
    /// 子页的页头（mac SubpageForm 的 DetailHeader，PLAN-v53）：工具栏的 ‹ 回上一层（Alt + ← 也行）和子页名，页头只剩一句现在的状态，钉在表单上面；
    /// 子页的色块在推进行上，这里不画。功能关着时下面变灰，同页面（管数据的那几行各自 Ungated）。
    /// 建「高级…」表单的时候不画（表单自己有页头），只记从哪一行起跟着功能变灰。
    /// gated = false：功能关着也不灰的子页（mac 只有网页搜索、脚本命令两页 .gated(by: .launcher)；应用别名、命令和别名、怎么写脚本不灰）。
    /// </summary>
    /// <remarks>trailing：页头行尾的东西（整页就是一张列表的，它的「+」放这里）。</remarks>
    private SettingsUi.PageLineView? AddSubpageHeader(string page, string sub, string status, bool problem = false, FrameworkElement? trailing = null, bool gated = true)
    {
        SettingsUi.PageLineView? line = null;
        if (!_buildingSheet)
        {
            var parent = SettingsIndex.Parent(page, sub);
            // 页名、子页名显示时才翻（PLAN-v37，SettingsIndex.PageTitle / SubpageTitle）
            var back = parent is null ? SettingsIndex.PageTitle(page) : SettingsIndex.SubpageTitle(page, parent);
            SetBack(back, T("返回{0}设置", back), () => OpenSubpage(page, parent));
            var title = SettingsIndex.SubpageTitle(page, sub);
            line = SettingsUi.PageLine(title, status, problem, trailing: trailing, maxLines: 2);
            AddHeader(line.View);
            _titleOverride = title;
        }

        if (gated && Features.ForPage(page) is { } feature)
        {
            _gateFeature = feature;
            _gateFrom = _content.Children.Count;
        }

        return line;
    }

    /// <summary>
    /// 页头那一句是现在的状态的子页（和推进行行尾同一个函数）：这一页里拨了什么，设置存下的那一刻重读一遍（mac SubpageForm 的 status 是现算的），
    /// 不用整页重建。
    /// </summary>
    private void AddSubpageHeader(string page, string sub, Func<SettingsSummary.RowValue> status, bool gated = true)
    {
        var value = status();
        if (AddSubpageHeader(page, sub, value.Text, value.Problem, gated: gated) is not { } line)
        {
            return;
        }

        _page.Status += () =>
        {
            var now = status();
            line.Text.Text = now.Text;
            line.Text.Foreground = now.Problem ? Theme.Caution() : Theme.SecondaryText();
        };
    }

    /// <summary>「高级」：在「高级…」表单里建（ShowAdvancedSheet），这里只记变灰从哪一行起。</summary>
    private void AddAdvancedHeader(string page) => _ = AddSubpageHeader(page, SettingsIndex.Advanced, string.Empty);

    /// <summary>
    /// 推进行行首的色块（mac SettingsSubpage.symbol / color：颜色见 SubpageFamily，各自换符号）。
    /// 符号是 Segoe 里意思对得上的那个（mac 的 SF 符号在 Windows 上不能用）。
    /// </summary>
    private static (string Family, string Glyph) SubpageLook(string page, string sub) => (SubpageFamily(page, sub), (page, sub) switch
    {
        ("general", "features") => "\uE80A",
        // 权限（mac hand.raised.fill）：Segoe 的 Permissions
        ("general", "permissions") => "\uE8D7",
        ("general", "sync") => Glyphs.Update,
        ("general", "backup") => Glyphs.History,
        ("general", "home") => Glyphs.Home,
        // 其他 App 发来的提示（mac app.badge.fill）：Segoe 的 Ringer（铃铛）
        ("general", "external") => "\uEA8F",
        // 框选与截取（mac viewfinder）：Segoe 的 FullScreen（四个角）
        ("screenshot", "capture") => "\uE740",
        ("screenshot", "history") => FeatureIcons.ScreenshotHistory,
        // 翻译服务（mac square.stack.3d.up.fill，叠着的几层）：Segoe 的 MapLayers
        ("translate", "services") => "\uE81E",
        ("translate", "lookup") => "\uE82D",
        ("translate", "history") => Glyphs.Clock,
        ("launcher", "apps") => Glyphs.App,
        ("launcher", "web") => Glyphs.Search,
        ("launcher", "scripts") => Glyphs.CommandPrompt,
        ("launcher", "script-guide") => "\uE736",
        ("launcher", "commands") => Glyphs.Keyboard,
        // 搜索范围（mac externaldrive.fill）
        ("launcher", FileScopeSub) => Glyphs.Drive,
        ("notes", "deck") => Glyphs.DockRight,
        ("finderMenu", "skip") => "\uF012",
        // 自己的脚本（mac terminal.fill）：和启动器的「脚本命令」同一个
        ("finderMenu", ExplorerScriptsSub) => Glyphs.CommandPrompt,
        // 外观与窗口（mac rectangle.on.rectangle）：Segoe 的一叠窗口
        ("windowSwitcher", "windows") => Glyphs.WindowStack,
        // 刘海岛的快捷动作（mac square.grid.2x2.fill）：Segoe 的 GridView
        ("island", "actions") => "\uF0E2",
        // 正在播放（mac music.note）：Segoe 的 MusicNote
        ("island", "media") => "\uEC4F",
        _ => Pages.FirstOrDefault(entry => entry.Tag == page).Glyph ?? FeatureIcons.General,
    });

    /// <summary>页内的子页用这一页的颜色；通用、刘海岛的子页各管一摊，照系统设置里同类的那一行挑（mac SettingsSubpage.color）。</summary>
    private static string SubpageFamily(string page, string sub) => (page, sub) switch
    {
        ("general", "permissions") => "clipboard",
        ("general", "sync") => "url",
        ("general", "backup") => "translate",
        ("general", "home") => "search",
        ("general", "external") => "command",
        ("island", "actions") => "hotkeys",
        ("island", "media") => "capture",
        _ => FamilyForPage(page),
    };

    /// <summary>推进行行首的 24 色块。</summary>
    private static Border PushTile(string family, string glyph) => KindTile.Create(family, glyph, 24);

    /// <summary>这个子页 / 「高级」里有没有此刻标「新」的行（WhatsNew 按行的标题认，X10）。</summary>
    private bool PlaceIsNew(string page, string sub)
        => SettingsIndex.In(page, sub).Any(item => WhatsNew.Marks(item.Title, page, _whatsNewShown)) ||
           (SettingsIndex.Subpage(page, sub) is { } subpage && WhatsNew.Marks(subpage.Title, page, _whatsNewShown));

    /// <summary>这一处的「恢复默认」管的、能写回默认值的设置（没接上读写的不算）。</summary>
    private static List<string> ResettableKeys(string page, string? sub)
        => SettingsIndex.ResetKeys(page, sub).Where(key => SettingsSyncFields.DefaultField(key) is not null).ToList();

    /// <summary>子页最后一行右对齐「恢复默认」（mac SubpageForm 最后一组页脚右边）；「高级…」的在表单底栏左边（ShowAdvancedSheet）。</summary>
    private void AddResetRow()
    {
        if (_subpage is not { } sub || sub == SettingsIndex.Advanced || _serviceDetail is not null || _detail is not null)
        {
            return;
        }

        if (ResetButton(_currentPage, sub) is { } button)
        {
            _content.Children.Add(button);
        }
    }

    /// <summary>
    /// 「恢复默认」（mac ResetDefaultsButton）：一个都没改过时灰着，这一页里拨了什么当场跟着亮、灰；点了把改过的写回默认，
    /// 顶部提示「已恢复默认 · 截图 · 高级改回了 3 项」带「撤销」（写回那几项里还是默认值的：恢复之后又改过的不盖）。
    /// 这一处没登记能恢复的设置时是 null（不放：放了永远是灰的）。
    /// </summary>
    private Button? ResetButton(string page, string sub)
    {
        var keys = ResettableKeys(page, sub);
        if (keys.Count == 0)
        {
            return null;
        }

        var settings = SettingsService.Current;
        List<(string Key, SettingValue Value)> Changed()
            => SettingsReset.Changed(keys, key => SettingsSyncFields.ReadField(settings, key), SettingsSyncFields.DefaultField);
        var button = new Button { Content = L10n.Id("settings.restoreDefaults", "恢复默认"), IsEnabled = Changed().Count > 0, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        AutomationProperties.SetName(button, T("恢复默认（{0}）", SettingsIndex.Location(page, sub)));
        _page.Status += () => button.IsEnabled = Changed().Count > 0;
        button.Click += (_, _) =>
        {
            var before = Changed();
            if (before.Count == 0)
            {
                return;
            }

            foreach (var (key, _) in before)
            {
                SettingsSyncFields.WriteField(settings, key, null);
            }

            SettingsService.Save();
            Log.Info($"settings.reset {page}.{sub} keys={before.Count}");
            RebuildIfShowing(page, sub);
            NoticeHost.Show(T("已恢复默认"), T("{0}改回了 {1} 项", SettingsIndex.Location(page, sub), before.Count), NoticeTone.Success,
                new NoticeAction(T("撤销"), () =>
                {
                    var back = SettingsReset.Undoable(before, key => SettingsSyncFields.ReadField(settings, key), SettingsSyncFields.DefaultField);
                    foreach (var (key, value) in back)
                    {
                        SettingsSyncFields.WriteField(settings, key, value);
                    }

                    SettingsService.Save();
                    Log.Info($"settings.reset-undo {page}.{sub} keys={back.Count}");
                    RebuildIfShowing(page, sub);
                }));
        };
        return button;
    }

    /// <summary>页头（一句 + 行尾的控件，SettingsUi.PageLine）钉在表单上面（mac 的页头在表单外面，表单在它下面滚）。null = 这一页没有页头；建「高级…」表单时不画。</summary>
    private void AddHeader(UIElement? header)
    {
        if (header is not null && !_buildingSheet)
        {
            _pinned.Children.Add(header);
        }
    }

    /// <summary>整页清空重来（提醒、状态的详情页从列表那一页里推进去时）：表单和钉着的页头一起清。</summary>
    private void ClearPage()
    {
        _content.Children.Clear();
        _pinned.Children.Clear();
    }

    /// <summary>开着的还是那一处就重建（控件换成新值）；已经换到别处了不动。</summary>
    private void RebuildIfShowing(string page, string? sub)
    {
        if (!IsClosed && _currentPage == page && _subpage == sub && _recordingAction is null)
        {
            BuildPage(page);
        }
    }
}
