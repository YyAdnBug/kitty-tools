// 设置 › 便签（PLAN-v13 第 5 批 → PLAN-v28 §1.7，照 mac Settings/NotesTab.swift）：便签（正文字号、行距、Markdown 样式）｜
// 打开全部便签…、屏幕边缘 ›（推进去的子页：显示开关、位置、显示器、样式、大小、感应范围、一直展开、不显示药丸、悬停预览、悬停即打开、
// 盖在全屏程序上、便签大小）｜ 数据（导出为 Markdown、从 Markdown 导入；怎么存的在组标题的 ⓘ 里）｜ 便签的按键 ｜ 关于这个插件。没有「高级」（同 mac）。
// PLAN-v44 复查起便签是插件（照 mac）：从 设置 › 插件 推进来，页头没有总开关，没添加时这一页进不来。
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private static readonly int[] NoteFontSizes = { 13, 15, 17, 20 };

    private void BuildNotes()
    {
        if (_subpage == "deck")
        {
            BuildNotesDeck();
            return;
        }

        SetPluginBack();
        AddHeader(PageHeader("notes"));
        var settings = SettingsService.Current;
        if (NotesRecovery.Unavailable is { } reason)
        {
            _content.Children.Add(SettingsUi.Card(T("便签这次用不了"), reason, problem: true));
        }

        void Save(Action change)
        {
            change();
            SettingsService.Save();
            NoteDeck.Refresh();
        }

        // 便签
        _content.Children.Add(SettingsUi.Section(T("便签")));
        Anchor("notes.fontSize", AddRadios(T("正文字号"), T("所有便签里正文的大小"),
            new[] { T("小"), T("标准"), T("大"), T("特大") }, Math.Max(Array.IndexOf(NoteFontSizes, settings.NotesFontSize), 1),
            index => Save(() => settings.NotesFontSize = NoteFontSizes[index])));
        var spacing = NoteStyles.SpacingFromName(settings.NotesLineSpacing) ?? NoteSpacing.Standard;
        Anchor("notes.lineSpacing", AddRadios(T("行距"), T("所有便签里正文的行距"),
            NoteStyles.AllSpacings.Select(NoteStyles.SpacingTitle).ToArray(), Array.IndexOf(NoteStyles.AllSpacings, spacing),
            index => Save(() => settings.NotesLineSpacing = NoteStyles.SpacingName(NoteStyles.AllSpacings[index]))));
        Anchor("notes.markdown", AddToggle(T("Markdown 样式"), T("写法显示成样式，光标那行露出标记"),
            settings.NotesMarkdown, isOn => Save(() => settings.NotesMarkdown = isOn),
            T("# 标题、**粗体**、*斜体*、`代码`、[链接](地址)、三个反引号围起来的代码块，这些写法直接显示成样式，标记只在光标所在的那一行露出来。")));

        // 「全部便签」是「便签」组最后一行（mac：标题 + 副标题，右边按钮「打开全部便签…」）；屏幕边缘 › 自己一组
        var openAll = new Button { Content = T("打开全部便签…") };
        openAll.Click += (_, _) => NotesWindow.ShowWindow();
        _content.Children.Add(Anchor("notes.openAll", SettingsUi.Card(T("全部便签"), T("看、改、搜索、归档便签，找回删掉的"), openAll)));
        _content.Children.Add(new Border { Height = 8 });
        AddSubpageRow(T("屏幕边缘"), string.Empty, () => OpenSubpage("notes", "deck"), SettingsSummary.Deck(settings.NotesDeckEnabled, settings.NotesDeckEdge));

        // 数据（导出 / 导入不套开关）
        _content.Children.Add(Ungated(SettingsUi.Section(T("数据"), null,
            T("便签存在这台电脑上，和剪贴板历史分开：清空历史、保留天数都碰不到它。每天自动备份一份，留最近 7 份（正文里的图片跟着一起备）。删掉的便签在「最近删除」里留 {0} 天。设置 › 通用 › 备份与导出导入 带便签的文字、不带图片；要连图片一起带走、或者拿别的工具看，用这里的 Markdown 导出。在几台电脑之间同步到 设置 › 通用 › 同步 里选文件夹。",
                NoteBook.TrashDays))));
        var export = new Button { Content = T("导出…"), IsEnabled = NoteStore.Instance is not null };
        export.Click += (_, _) => _ = NotesTransfer.ExportAllAsync(this);
        _content.Children.Add(Ungated(Anchor("notes.export", SettingsUi.Card(T("导出为 Markdown"), T("每条一个 .md 文件，图片放在旁边"), export))));
        // Windows 的选择框不能同时选文件和文件夹：「导入…」弹两项（选择文件… / 选择文件夹…）
        var import = new DropDownButton { Content = T("导入…"), IsEnabled = NoteStore.Instance is not null, Flyout = NotesTransfer.ImportMenu(this) };
        _content.Children.Add(Ungated(Anchor("notes.import", SettingsUi.Card(T("从 Markdown 导入"), T("导回导出过的不会重复"), import,
            info: T("别处的 .md 文件每个变成一条新便签。")))));
        // 按键那一行在「数据」组里（mac NotesTab 同一组）
        Anchor("notes.keys", AddShortcutsRow("notes", T("便签的按键"), T("快速记一条和便签窗口里的按键")));
        AddPluginAbout(Feature.Notes);
    }

    /// <summary>
    /// 设置 › 便签 › 屏幕边缘（PLAN-v28 X2，mac sub:notes.deck）：总开关是第一行，依赖照旧（总开关关着下面停用、一直展开时「不显示药丸」停用、
    /// 悬停即打开时「悬停预览」停用）；最后一行恢复默认（「指定的那块显示器」是这台电脑的，不动）。
    /// </summary>
    private void BuildNotesDeck()
    {
        var settings = SettingsService.Current;
        var value = SettingsSummary.Deck(settings.NotesDeckEnabled, settings.NotesDeckEdge);
        // 页头状态和外面那一行同一句（mac SubpageForm status）
        AddSubpageHeader("notes", "deck", value.Text);
        // 那叠的实时预览（设置焕新 A2，mac 钉在 便签 › 屏幕边缘 子页：选项都在这里）
        AddPreview(SettingsPreview.Scene.Deck, Feature.Notes);

        void Save(Action change)
        {
            change();
            SettingsService.Save();
            NoteDeck.Refresh();
            RefreshPreview();
        }

        // 照 mac：第一组没有组标题，长说明并进总开关的 ⓘ
        var deckInfo = T("关掉后便签照样能从快捷键、启动器和全部便签窗口打开。") + (L10n.IsEnglish ? " " : string.Empty) + T("鼠标靠到屏幕边上的药丸就展开一列标签，点一张，便签在边上打开。按住 Alt 拖药丸可以换边、换高度。右键一张标签可以直接固定、换颜色、浮到屏幕上、归档、删除；右键「+」或标签之间的空处有新建便签、全部便签和设置。不挡任务栏。打开的便签点别处就收起，固定（Ctrl+P）之后不收。按住打开的便签顶上的空白处往外拖，它就浮在屏幕上、可以拉大小。浮着的便签一直在别的窗口上面；固定之后，重启还回到原处。");
        Anchor("notes.deckEnabled", AddToggle(T("在屏幕边缘显示便签"), T("有了第一条便签才出现"),
            settings.NotesDeckEnabled, isOn =>
            {
                Save(() => settings.NotesDeckEnabled = isOn);
                BuildPage("notes");
            }, deckInfo));
        var deckCards = new List<UIElement>();
        void Deck(Action add)
        {
            var before = _content.Children.Count;
            add();
            for (var index = before; index < _content.Children.Count; index++)
            {
                deckCards.Add(_content.Children[index]);
            }
        }

        // 照屏幕上的方位左边在前（mac 9acd4306）；默认仍是右边，存的值不变。
        // 位置、样式、大小换成缩略图（设置焕新 A5，mac NoteDeckThumbnail），左边那句随选项换
        // 三行的缩略图互相照着画（换了边，「样式」「大小」那两行也画到那一边去）：改了就重建这个子页（mac 三行都读同一组设置）
        void SaveDeck(Action change)
        {
            Save(change);
            DispatcherQueue.TryEnqueue(() => RebuildIfShowing("notes", "deck"));
        }

        Deck(() => Anchor("notes.deckEdge", AddCard(Thumbnails.Row(T("位置"), index => index == 0 ? T("贴在屏幕左边") : T("贴在屏幕右边"), null,
            new[] { T("左边"), T("右边") },
            index => Thumbnails.Deck(index == 0 ? "left" : "right", settings.NotesDeckStyle, settings.NotesDeckSize),
            settings.NotesDeckEdge == "left" ? 0 : 1, index => SaveDeck(() => settings.NotesDeckEdge = index == 0 ? "left" : "right")))));
        var displays = Displays.All().Select(display => display.Name).ToList();
        if (displays.Count > 1)
        {
            var choices = new List<string> { T("主显示器"), T("所有显示器") };
            choices.AddRange(displays.Select(Displays.Shown));
            var selected = settings.NotesDeckDisplay switch
            {
                "all" => 1,
                "chosen" when settings.NotesDeckChosenDisplay is { } chosen && displays.Contains(chosen) => displays.IndexOf(chosen) + 2,
                _ => 0,
            };
            Deck(() => Anchor("notes.deckDisplay", AddCombo(T("显示器"), string.Empty, choices.ToArray(), selected, index => Save(() =>
            {
                settings.NotesDeckDisplay = index switch
                {
                    0 => "main",
                    1 => "all",
                    _ => "chosen",
                };
                if (index >= 2)
                {
                    settings.NotesDeckChosenDisplay = displays[index - 2];
                }
            }))));
        }

        Deck(() => Anchor("notes.deckStyle", AddCard(Thumbnails.Row(T("样式"), index => index == 1 ? T("只有一排纸色，更省地方") : T("每张标签上写着标题"), null,
            new[] { T("带标题的标签"), T("只有色块") },
            index => Thumbnails.Deck(settings.NotesDeckEdge, index == 1 ? "chips" : "tabs", settings.NotesDeckSize),
            settings.NotesDeckStyle == "chips" ? 1 : 0, index => SaveDeck(() => settings.NotesDeckStyle = index == 1 ? "chips" : "tabs")))));
        var sizes = new[] { "small", "standard", "large" };
        var sizeNotes = new[] { T("标签窄一点，少挡东西"), T("标签标准大小"), T("标签宽一点，字大一点") };
        Deck(() => Anchor("notes.deckSize", AddCard(Thumbnails.Row(T("大小"), index => sizeNotes[index], null,
            new[] { T("小"), T("标准"), T("大") },
            index => Thumbnails.Deck(settings.NotesDeckEdge, settings.NotesDeckStyle, sizes[index]),
            Math.Max(Array.IndexOf(sizes, settings.NotesDeckSize), 1), index => SaveDeck(() => settings.NotesDeckSize = sizes[index])))));
        Deck(() => Anchor("notes.deckSense", AddRadios(T("感应范围"), T("鼠标离屏幕边缘多近就展开"), new[] { T("窄"), T("标准"), T("宽"), T("很宽") },
            Math.Max(Array.IndexOf(NoteDeckOptions.SenseChoices, settings.NotesDeckSense), 1),
            index => Save(() => settings.NotesDeckSense = NoteDeckOptions.SenseChoices[index]))));
        // 「一直展开」开着时「不显示药丸」没意义、「悬停即打开」开着时「悬停预览」没意义：跟着变灰（PLAN-v23 L5，mac NotesTab .disabled）
        Border? hidesPill = null;
        Border? preview = null;
        Deck(() => Anchor("notes.deckAlwaysFanned", AddToggle(T("一直展开"), T("不缩成药丸，标签一直排在边上"), settings.NotesDeckAlwaysFanned,
            isOn =>
            {
                Save(() => settings.NotesDeckAlwaysFanned = isOn);
                if (hidesPill is not null)
                {
                    SetCardEnabled(hidesPill, !isOn);
                }
            })));
        Deck(() => hidesPill = Anchor("notes.deckHidesPill", AddToggle(T("不显示药丸"), T("边上什么都不画，鼠标靠过去照样展开"), settings.NotesDeckHidesPill,
            isOn => Save(() => settings.NotesDeckHidesPill = isOn))));
        Deck(() => preview = Anchor("notes.deckPreview", AddToggle(T("悬停预览"), T("停在标签上时显示开头几行"), settings.NotesDeckPreview,
            isOn => Save(() => settings.NotesDeckPreview = isOn))));
        Deck(() => Anchor("notes.deckOpensOnHover", AddToggle(T("悬停即打开"), T("鼠标在标签上停一下就打开，不用点"), settings.NotesDeckOpensOnHover,
            isOn =>
            {
                Save(() => settings.NotesDeckOpensOnHover = isOn);
                if (preview is not null)
                {
                    SetCardEnabled(preview, !isOn);
                }
            })));
        if (settings.NotesDeckEnabled && settings.NotesDeckAlwaysFanned && hidesPill is not null)
        {
            SetCardEnabled(hidesPill, false);
        }

        if (settings.NotesDeckEnabled && settings.NotesDeckOpensOnHover && preview is not null)
        {
            SetCardEnabled(preview, false);
        }
        Deck(() => Anchor("notes.deckOverFullScreen", AddToggle(T("盖在全屏程序上"), T("别的程序全屏时边缘也有便签"), settings.NotesDeckOverFullScreen,
            isOn => Save(() => settings.NotesDeckOverFullScreen = isOn))));
        var noteSizes = new[] { "small", "medium", "large", "extraLarge" };
        Deck(() => Anchor("notes.deckNoteSize", AddRadios(T("便签大小"), T("从边缘打开的便签多大"), new[] { T("小"), T("中"), T("大"), T("特大") },
            Math.Max(Array.IndexOf(noteSizes, settings.NotesDeckNoteSize), 1), index => Save(() => settings.NotesDeckNoteSize = noteSizes[index]))));
        if (!settings.NotesDeckEnabled)
        {
            foreach (var card in deckCards)
            {
                if (card is Microsoft.UI.Xaml.Controls.Control control)
                {
                    control.IsEnabled = false;
                }
                else
                {
                    card.Opacity = 0.5;
                    card.IsHitTestVisible = false;
                }
            }
        }
    }

    /// <summary>UI 截图自检（mac 9acd4306）：滚到「屏幕边缘」、展开「位置」下拉框看选项的先后；CloseDeckEdgeForProbe 收起。</summary>
    internal void OpenDeckEdgeForProbe()
    {
        ScrollToSectionForProbe(T("屏幕边缘"));
        if (DeckEdgeCombo(_content) is { } combo)
        {
            // 平时下拉列表是单独的弹出窗口，只抓设置窗拍不到：自检里关在窗口里画（同 OpenAddServiceMenuForProbe）。
            if (Descendant<Microsoft.UI.Xaml.Controls.Primitives.Popup>(combo) is { } popup)
            {
                popup.ShouldConstrainToRootBounds = true;
            }

            combo.IsDropDownOpen = true;
        }
    }

    private static T? Descendant<T>(DependencyObject node) where T : DependencyObject
    {
        for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); index++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index);
            if ((child as T ?? Descendant<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    internal void CloseDeckEdgeForProbe()
    {
        if (DeckEdgeCombo(_content) is { } combo)
        {
            combo.IsDropDownOpen = false;
        }
    }

    private static ComboBox? DeckEdgeCombo(DependencyObject node)
    {
        if (node is ComboBox combo && Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(combo) == T("位置"))
        {
            return combo;
        }

        for (var index = 0; index < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node); index++)
        {
            if (DeckEdgeCombo(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, index)) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
