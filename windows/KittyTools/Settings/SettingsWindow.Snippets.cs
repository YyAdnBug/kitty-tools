// 设置 › 片段（PLAN-v29 C1，照 mac Settings/SnippetsTab.swift、SnippetExpandSection.swift，6d16abd9；新建 / 编辑照 003b3778 B4）：
// 启用片段 ｜「关键词」一组——打关键词展开片段（原来在剪贴板页，键照旧 ClipboardSnippetExpand）、开着时设了关键词的片段一行一条
// （关键词排序，撞了的写橙字「重复」；点一行 → 剪贴板面板里「编辑片段」）、「新建片段…」（不跟着展开开关藏）、关键词重复时的脚注。
// 片段本身在剪贴板面板里管（剪贴板关着时面板里只剩片段），不在设置窗里另写一个编辑器；点了以后设置窗记下要重建（_stale），
// 回到设置窗时这一页按面板里改过的重建。
// 「高级」里是「在这些应用里不展开片段」（PLAN-v30 §1，mac SnippetExcludedSection：同「不记录」那张名单的样子，存 exe 名，默认几个密码管理器）。
// 没做（MAC-DIFF）：「去授权」那一行、安全输入 / 听不到键盘的页脚。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>拨了「打关键词展开片段」、整页重建：新的舞台一建好就接着演（指针还停在开关上）。</summary>
    private bool _hoverSnippetExpand;

    private void BuildSnippets()
    {
        if (_subpage == SettingsIndex.Advanced)
        {
            BuildSnippetsAdvanced();
            return;
        }

        AddHeader(PageHeader("snippets"));
        AddFeatureToggle(Feature.Snippets);
        if (ClipboardService.Instance?.Store is not { } store)
        {
            _content.Children.Add(new TextBlock
            {
                Text = T("剪贴板数据库打不开，片段暂时用不了。看看数据目录里的 kitty.sqlite3 是不是被占着。"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.SecondaryText(),
            });
            return;
        }

        var settings = SettingsService.Current;
        var expands = settings.ClipboardSnippetExpand;
        _content.Children.Add(SettingsUi.Section(T("关键词")));
        // 演示舞台（mac 0.11.0 SnippetExpandDemo）：「关键词」这一组的第一行（和开关在同一个框里，中间一道细线，不钉在页头）；
        // 滚到看得见时演一遍（滚出去再滚回来再演），停在开关上一直演，拨了演一遍
        var demo = SettingsDemo.SnippetExpand();
        _content.Children.Add(SettingsUi.Row(demo.View));
        _pageStops.Add(demo.Stop);
        var inView = false;
        demo.View.EffectiveViewportChanged += (_, args) =>
        {
            var viewport = args.EffectiveViewport;
            var visible = !viewport.IsEmpty && viewport.Width > 0 && viewport.Height > 0 && viewport.Y < demo.View.ActualHeight && viewport.Y + viewport.Height > 0;
            if (visible && !inView)
            {
                demo.PlayTour();
            }

            inView = visible;
        };
        // 拨开关时整页重建：指针还停在开关上，新的舞台接着一直演（mac 拨的时候照新设置从头演、停着就一直演）
        if (_hoverSnippetExpand)
        {
            _hoverSnippetExpand = false;
            demo.Hover("expand");
        }
        DemoHover(Anchor("snippets.expand", AddToggle(T("打关键词展开片段"), T("在任何程序里打出片段的关键词，换成片段的内容"),
            expands,
            isOn =>
            {
                settings.ClipboardSnippetExpand = isOn;
                SettingsService.Save();
                // 设了关键词的那几行跟着开关出没
                _hoverSnippetExpand = true;
                BuildPage("snippets");
            },
            T("关键词在面板里设：新建片段时填上，已有的片段在 Ctrl+K 里选「关键词…」。打完关键词的最后一个字就展开；密码框里、输入法正在打拼音时、「高级」里列的程序里不展开。只在内存里留最近打的几个字用来比对，不存盘、不写进日志；没有片段设关键词时完全不听键盘。"))), demo, "expand");

        // 设了关键词的片段：按关键词排；同一个关键词有几条（同步合进来的）写「重复」，打出来时用最近用过的那条
        var keyed = store.Items
            .Where(item => item is { Kind: ClipKind.Text, Snippet: true, Keyword: not null })
            .OrderBy(item => item.Keyword, StringComparer.Ordinal)
            .ToList();
        var duplicated = keyed.GroupBy(item => item.Keyword!, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        if (expands)
        {
            foreach (var item in keyed)
            {
                var id = item.Id;
                var card = SettingsUi.Card(
                    item.Keyword!,
                    SnippetKeyword.Title(item.Note, item.Text),
                    duplicated.Contains(item.Keyword!)
                        ? new TextBlock { Text = L10n.Id("snippets.duplicate", "重复"), Foreground = Theme.Caution(), VerticalAlignment = VerticalAlignment.Center }
                        : null,
                    () => EditSnippetInPanel(id));
                ToolTipService.SetToolTip(card, T("在面板里编辑"));
                _content.Children.Add(card);
            }
        }

        var create = new Button { Content = T("新建片段…") };
        create.Click += (_, _) => EditSnippetInPanel(null);
        var createRow = SettingsUi.Card(expands && keyed.Count == 0 ? T("还没有片段设关键词") : string.Empty, string.Empty, create);
        // 「还没有片段设关键词」是次要字色（mac）
        if (createRow.Child is Grid createGrid && createGrid.Children.OfType<StackPanel>().FirstOrDefault()?.Children.FirstOrDefault() is TextBlock hint)
        {
            hint.Foreground = Theme.SecondaryText();
        }

        _content.Children.Add(createRow);
        if (expands && duplicated.Count > 0)
        {
            // 关键词重复是要处理的状态：橙字（mac）
            var duplicates = (TextBlock)SettingsUi.Footnote(T("有片段的关键词重复：打出来时用最近用过的那条。在面板里给其中一条换个关键词。"));
            duplicates.Foreground = Theme.Caution();
            _content.Children.Add(duplicates);
        }

        AddAdvancedRow("snippets");
    }

    /// <summary>
    /// 设置 › 片段 › 高级（PLAN-v30 §1，mac SnippetsTab 的「高级…」= SnippetExcludedSection）：「在这些应用里不展开片段」，
    /// 同剪贴板「不记录」那张名单的样子（一行一个、移除、「选择应用…」）。片段关着时变灰，同 mac。
    /// </summary>
    private void BuildSnippetsAdvanced()
    {
        AddAdvancedHeader("snippets");
        var settings = SettingsService.Current;
        settings.ClipboardSnippetExcluded ??= settings.ClipboardExcludedApps.ToList();
        _content.Children.Add(Anchor("snippets.excluded", (FrameworkElement)SettingsUi.Section(T("在这些应用里不展开片段"), null,
            T("列表里的程序在前台时，打关键词照原样留着。密码框不用放进来：焦点在密码框里时本来就不展开。默认放着几个密码管理器。"))));
        BuildExcludedApps(settings.ClipboardSnippetExcluded, "snippets", T("在所有程序里都展开"));
    }

    /// <summary>新建（id 是 null）/ 编辑一条片段：打开剪贴板面板里现成的编辑框；回到设置窗时这一页按改过的重建。</summary>
    private void EditSnippetInPanel(long? id)
    {
        _stale = true;
        ShellRuntime.Instance?.EditSnippet(id);
    }
}
