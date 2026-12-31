// 设置窗给 SettingsProbe（PLAN-v23）用的几个口子：搜索、回上一层、关窗（= 隐藏）、此刻的页和子页、搜索框里的字。
// 只读状态或者走和用户操作同一条路，不另写一套逻辑。
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    internal string CurrentPageForProbe => _currentPage;

    /// <summary>此刻在哪个子页：features、service:&lt;编号&gt;、launcher:&lt;子页&gt;，不在子页是 null。</summary>
    internal string? SubpageForProbe => _featuresPage ? "features"
        : _serviceDetail is { } service ? "service:" + service
        : _launcherSubpage is { } sub ? "launcher:" + sub
        : _subpage is { } other ? _currentPage + ":" + other
        : null;

    internal string SearchTextForProbe => _search.Text;

    /// <summary>在「搜索设置」里打了这些字（同 TextChanged 的 UserInput 那条路）。</summary>
    internal void SearchForProbe(string text)
    {
        _search.Text = text;
        FilterPages(text);
    }

    internal bool GoBackForProbe() => GoBack();

    // ---- PLAN-v28：子页、「高级」、搜索落到行、ⓘ

    /// <summary>截图自检挨个拍的地方：每一页本身、登记表里出现过的子页和「高级」（按侧栏的先后）。</summary>
    internal static IEnumerable<(string Page, string? Sub)> PlacesForProbe()
    {
        foreach (var (tag, _, _) in Pages)
        {
            yield return (tag, null);
            foreach (var sub in Core.SettingsIndex.Items.Where(item => item.Page == tag && item.Sub is not null).Select(item => item.Sub).Distinct())
            {
                yield return (tag, sub);
            }
        }
    }

    internal void OpenItemForProbe(string id) => OpenItem(id);

    /// <summary>快捷键页顶上那排分段点了这一类（从零建，同 PickHotKeyKind，不动焦点）。</summary>
    internal void ShowHotKeyKindForProbe(Core.HotKeyKind kind)
    {
        ShowHotKeyKind(kind);
        BuildPage("hotkeys");
    }

    /// <summary>点开那一行的 ⓘ（平时藏着，说明开着时露出来；浮层关在窗口里画，WGC 只拍得到窗口自己）；CloseInfoForProbe 收起。</summary>
    internal void OpenInfoForProbe(string id)
    {
        _scroll.UpdateLayout();
        if (!_anchors.TryGetValue(id, out var row) || FindInfo(row) is not { Flyout: Flyout flyout } button)
        {
            return;
        }

        flyout.ShouldConstrainToRootBounds = true;
        _probeFlyout = flyout;
        flyout.ShowAt(button);

        static Button? FindInfo(Microsoft.UI.Xaml.DependencyObject node)
        {
            // ⓘ 的读屏名是 T("「{0}」的说明", 行名)：按当前语言的模板认前后两截（英文是 About “…”）
            var parts = T("「{0}」的说明", "\u0001").Split('\u0001');
            if (node is Button { Flyout: Flyout } candidate &&
                Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(candidate) is var name &&
                name.StartsWith(parts[0], StringComparison.Ordinal) && name.EndsWith(parts[^1], StringComparison.Ordinal))
            {
                return candidate;
            }

            for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); index++)
            {
                if (FindInfo(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index)) is { } found)
                {
                    return found;
                }
            }

            return null;
        }
    }

    private Flyout? _probeFlyout;

    internal void CloseInfoForProbe() => _probeFlyout?.Hide();

    /// <summary>启动器 › 应用：在「按应用名或别名找」里打了这些字（截图只留那几行，不拍这台电脑上装的别的应用）。</summary>
    internal void FilterAppsForProbe(string text)
    {
        if (_appsFilterForProbe is { } box)
        {
            box.Text = text;
        }
    }

    /// <summary>点了标题栏的 ×：同 AppWindow.Closing 里那一套（记下位置、隐藏）。</summary>
    internal void CloseForProbe() => HideInsteadOfClosing();

    internal void OpenServiceDetailForProbe(string id) => OpenServiceDetail(id);

    internal void OpenLauncherSubpageForProbe(string? sub) => OpenLauncherSubpage(sub);

    internal void OpenFeaturesPageForProbe() => OpenFeaturesPage(true);

    /// <summary>弹出快捷键速查（停在 page 那一类），关它用 CloseDialogsForProbe。</summary>
    internal void OpenShortcutsSheetForProbe(string page) => _ = ShortcutsSheet.ShowAsync(_content.XamlRoot, page);

    /// <summary>开着的详情页（PLAN-v23 E1）：哪一页、哪一条。</summary>
    internal (string Page, string Id)? DetailForProbe => _detail;

    internal void CloseDetailForProbe() => CloseDetail();

    /// <summary>详情页页头那一行状态（有问题时的橙字）。</summary>
    internal string? DetailStatusForProbe => _detailStatusForProbe?.Text;

    /// <summary>详情页里名字是 header 的那个输入框（PLAN-v44 复查共用 2：输入框包进了分组表单的一行，名字在行上、读屏名同它）。</summary>
    internal TextBox? DetailTextBoxForProbe(string header)
    {
        static IEnumerable<Microsoft.UI.Xaml.UIElement> Walk(Microsoft.UI.Xaml.UIElement element) => element switch
        {
            Panel panel => panel.Children.SelectMany(Walk).Prepend(element),
            Border { Child: { } child } => Walk(child).Prepend(element),
            _ => new[] { element },
        };

        return _content.Children.SelectMany(Walk).OfType<TextBox>()
            .FirstOrDefault(box => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(box) == header);
    }

    /// <summary>开一个对话框（同步「合在一起？」那个，点了也不会做什么），返回它，自检自己关。</summary>
    internal Task ReviewImportForProbe(Core.SettingsArchive archive) => ReviewAndApplyAsync(archive, restoring: null);

    /// <summary>开着的那个对话框（没有 = null）。</summary>
    internal ContentDialog? DialogForProbe
        => Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(_content.XamlRoot).Select(popup => popup.Child).OfType<ContentDialog>().FirstOrDefault();

    internal ContentDialog OpenDialogForProbe() => ShowSettingsJoinForProbe();

    internal void OpenDetailForProbe(string page, string id) => OpenDetail(page, id);

    /// <summary>描着强调色的那一行（两秒后撤掉）：有没有在描。</summary>
    internal bool RingingForProbe => _ringRestore is not null;

    /// <summary>「新建脚本」对话框（点了「新建」会用编辑器打开文件，自检只看不点）。</summary>
    internal void OpenNewScriptForProbe() => _ = NewScriptAsync();

    // ---- 快捷键录制（第 2 批）

    internal string? RecordingForProbe => _recordingAction;

    internal Button? RecorderForProbe(string action) => _hotKeyBoxes.GetValueOrDefault(action);

    internal Button? ClearButtonForProbe(string action) => _hotKeyClears.GetValueOrDefault(action);

    /// <summary>那一行下面此刻写着的字（橙字或说明）。</summary>
    internal string RowMessageForProbe(string action)
        => _hotKeyCards.TryGetValue(action, out var card) ? SettingsUi.DescriptionOf(card) : string.Empty;

    /// <summary>那一行此刻的「改给这个」（没有是 null）。</summary>
    internal Action? ReassignForProbe(string action) => _reassign is { } offer && offer.Action == action ? offer.Take : null;

    /// <summary>录着时按下了这个键（同 OnRecordKeyDown 算好修饰键之后那条路；不发真的按键）。</summary>
    internal void RecordKeyForProbe(string action, uint key, KittyTools.Core.HotKeyModifiers modifiers) => RecordKey(action, key, modifiers);

    internal void RestoreHotKeyForProbe(string action) => RestoreHotKey(action);

    // ---- 列表和跟着开关变的行（第 3 批）

    internal StackPanel ContentForProbe => _content;

    internal void RebuildPageForProbe() => BuildPage(_currentPage);

    /// <summary>页里叫 name 的那个有序列表（ListView 的读屏名字）。</summary>
    internal ListView? ListForProbe(string name)
        => _content.Children.OfType<ListView>().FirstOrDefault(list => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(list) == name);

    /// <summary>列表第 index 行按了键（同 ListViewItem 的 KeyDown 那条路；不发真的按键）。</summary>
    internal bool ListKeyForProbe(string name, int index, Windows.System.VirtualKey key, bool alt)
        => ListForProbe(name) is { } list && list.Items[index] is ListViewItem { Content: Microsoft.UI.Xaml.Controls.Border row } &&
           ListKey(key, alt, row, name, index);

    // ---- 屏上逐帧自检（MotionScreenProbe）：都走真的那条路——点侧栏先挪选中块、下一拍换页，换页和推进都没有中间帧

    /// <summary>点侧栏的一行。</summary>
    internal void SelectPageForMotion(string tag) => SelectPage(tag);

    /// <summary>点推进行进子页（sub 是 SettingsIndex.Advanced 时是「高级…」表单；null 回到页面）。</summary>
    internal void OpenSubpageForMotion(string page, string? sub) => OpenSubpage(page, sub);

    /// <summary>拨页头的总开关（这一页有的话）。</summary>
    internal void ToggleHeaderForMotion()
    {
        if (_headerSwitch is { } toggle)
        {
            toggle.IsOn = !toggle.IsOn;
        }
    }

    /// <summary>拨锚点那一行的开关（带出子行的那几个：展开、收起各录一遍）。</summary>
    internal void ToggleRowForMotion(string anchor)
    {
        var controls = new List<Control>();
        CollectControls(_anchors.GetValueOrDefault(anchor), controls);
        if (controls.OfType<ToggleSwitch>().FirstOrDefault() is { } toggle)
        {
            toggle.IsOn = !toggle.IsOn;
        }
    }

    // ---- 盖在页面上的表单（「高级…」、欢迎引导）：画在哪就得点得到哪（2026-12-28 用户报「打开高级弹窗就卡死」）

    /// <summary>
    /// 开着的那张表单：照画面上的位置（排版排到的）点它最后那颗按钮（「完成」「继续」）、点它的左沿，点不点得到。没有开着的是 null。
    /// 问的是点击判定（FindElementsInHostCoordinates）：TransformToVisual 在它错的时候照样是对的，查不出来。
    /// </summary>
    internal (bool Button, bool Edge)? SheetForProbe()
    {
        if (TopSheet() is not { } card)
        {
            return null;
        }

        card.UpdateLayout();
        var controls = new List<Control>();
        CollectControls(card, controls);
        var button = controls.OfType<Button>().Last();
        var center = button.TransformToVisual(card).TransformPoint(new Windows.Foundation.Point(button.ActualWidth / 2, button.ActualHeight / 2));
        return (Hits(center.X, center.Y, button), Hits(6, card.ActualHeight / 2, card));

        bool Hits(double x, double y, Microsoft.UI.Xaml.UIElement wanted)
        {
            var host = _sheetHost.TransformToVisual(null).TransformPoint(default);
            var point = new Windows.Foundation.Point(host.X + card.ActualOffset.X + x, host.Y + card.ActualOffset.Y + y);
            // 不走 LINQ：WinRT 的集合转 ICollection 在这里抛 NotSupportedException
            foreach (var element in Microsoft.UI.Xaml.Media.VisualTreeHelper.FindElementsInHostCoordinates(point, _shell))
            {
                if (IsInside(element, wanted))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>表单那一层此刻挡不挡点击。</summary>
    internal bool SheetBlocksForProbe => _sheetLayer.Visibility == Microsoft.UI.Xaml.Visibility.Visible && _sheetLayer.Background is not null;

    /// <summary>欢迎引导盖上来（重看，不记做到哪一屏）/ 关掉。</summary>
    internal void OpenOnboardingForProbe() => _ = ShowOnboardingAsync(firstRun: false);

    internal void CloseOnboardingForProbe() => _closeOnboarding?.Invoke(false);
}
