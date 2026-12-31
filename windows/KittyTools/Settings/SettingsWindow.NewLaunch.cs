// PLAN-v69 加的设置行：
// - AddCustomHotKeys：设置 › 快捷键「自己加的」（mac HotKeysTab.customSection，4a16eba2）：在启动器里用 Ctrl+K「设置快捷键…」给应用、命令、脚本、
//   网页搜索、状态设的键，只列设过的，能改能清。录制框、撞键、「改给这个」和同一页别的行是同一套（action 带 cmd: 前缀，同「命令和别名」那张表）。
// - AddExplorerScriptsRow / BuildExplorerScripts：设置 › 资源管理器右键 ›「管理脚本 ›」和推进去的「自己的脚本」（mac FinderScriptsPage，ac4e9f05）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>自己的脚本那一页的名字（SettingsIndex.Subpages 里登记的）。</summary>
    private const string ExplorerScriptsSub = "scripts";

    /// <summary>全部全局动作此刻的键（同这个窗口录键时查重的那一份）：启动器里就地录的也用它（CommandKeyRecorder）。</summary>
    internal static IEnumerable<HotKeyOwner> HotKeyOwners() => GlobalOwners();

    // ---- 自己加的

    /// <summary>
    /// 快捷键 › 通用，「主界面」那一节后面（mac：打开主界面下面第一组）；启动器关着时整组不列。录上、清掉都重建这一页，这一组跟着重列；
    /// 脚本、应用在后台读完一遍，名字、在不在变了也重建。
    /// </summary>
    private void AddCustomHotKeys()
    {
        if (!Features.IsOn(Feature.Launcher))
        {
            return;
        }

        ListenCustomHotKeys();
        _content.Children.Add(Anchor("hotkeys.custom", (FrameworkElement)SettingsUi.Section(T("自己加的"))));
        _customHotKeys = CustomHotKeys();
        if (_customHotKeys.Count == 0)
        {
            _content.Children.Add(SettingsUi.Row(new TextBlock { Text = T("还没有自己加的快捷键"), Foreground = Theme.SecondaryText() }));
        }

        foreach (var (id, title, here) in _customHotKeys)
        {
            _content.Children.Add(CustomHotKeyRow(id, title, here));
        }

        _content.Children.Add(SettingsUi.Footnote(T("在启动器里选中应用、命令、网页搜索这些，按 Ctrl+K 选「设置快捷键…」，就会列在这里。")));
    }

    /// <summary>「自己加的」此刻列着的。</summary>
    private List<(string Id, string Title, bool Here)> _customHotKeys = new();

    /// <summary>设过的那几条，按名字排（mac localizedStandardCompare）；Here：这台电脑上有它（还没读过的脚本、没扫过的应用当它在）。</summary>
    private static List<(string Id, string Title, bool Here)> CustomHotKeys()
        => (SettingsService.Current.LauncherCommandHotKeys?.Keys ?? Enumerable.Empty<string>())
            .Select(id => (Id: id, Title: LauncherCommandKeys.TitleOf(id), Here: IsHere(id)))
            .OrderBy(row => row.Title, NaturalOrder.Instance)
            .ToList();

    private static bool IsHere(string id)
        => LauncherCommandKeys.Knows(id) ||
           LauncherCommandKeys.IsScript(id) && !ScriptLibrary.IsComplete ||
           LauncherHotKeyItem.Parse(id) is { Kind: LauncherHotKeyKind.App } && AppCatalog.Instance?.HasScanned != true;

    /// <summary>一行下面的橙字：没注册上的原因，或者东西不在了（卸掉的应用、删了的脚本、别的电脑同步来的）。</summary>
    private static string? CustomHotKeyProblem(string id)
        => ShellRuntime.Instance?.HotKeys.FailureFor(CommandPrefix + id) ?? (IsHere(id) ? null : T("这台电脑上找不到它了，按了没反应，可以清掉"));

    /// <summary>一行：色块（应用是它自己的图标）、名字、和别的行一样的录制框；命令的右键有「在主界面显示」（mac HotKeyRow）。</summary>
    private Border CustomHotKeyRow(string id, string title, bool here)
    {
        var action = CommandPrefix + id;
        var clear = new MenuFlyoutItem { Text = T("清除") };
        clear.Click += (_, _) => ClearHotKey(action);
        var item = LauncherHotKeyItem.Parse(id);
        var icon = item is { Kind: LauncherHotKeyKind.App } app
            ? AppCatalog.Instance?.Apps.FirstOrDefault(entry => string.Equals(entry.AliasKey, app.Value, StringComparison.OrdinalIgnoreCase))?.IconData
            : null;
        var (family, glyph) = LauncherCommandKeys.TileOf(id);
        FrameworkElement leading = icon is { Length: > 0 }
            ? new Image { Width = 20, Height = 20, Source = IconSource(icon), VerticalAlignment = VerticalAlignment.Center }
            : Ui.KindTile.Create(family, glyph, 20);
        AutomationProperties.SetAccessibilityView(leading, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var problem = CustomHotKeyProblem(id);
        var card = SettingsUi.Card(title, problem ?? string.Empty, RecorderBox(action, T("点一下后按新的组合；右键可清除"), clear), leading: leading, problem: true);
        _hotKeyCards[action] = card;
        if (ShellRuntime.Instance?.HotKeys.FailureFor(action) is not null)
        {
            _page.FailedKeys.Add(action);
        }

        // 应用、网页搜索这些不是命令，主界面放不下它们（同 mac）
        if (item is null && here)
        {
            var home = new ToggleMenuFlyoutItem { Text = T("在主界面显示") };
            home.Click += (_, _) =>
            {
                SettingsService.Current.HomeCommands = HomeLayout.SetPinned(SettingsService.Current.HomeCommands, id, home.IsChecked);
                SettingsService.Save();
            };
            var menu = new MenuFlyout { Items = { home } };
            menu.Opening += (_, _) => home.IsChecked = HomeLayout.PinnedCommands(SettingsService.Current.HomeCommands).Contains(id);
            card.ContextFlyout = menu;
        }

        return card;
    }

    private bool _customHotKeysListening;

    private void ListenCustomHotKeys()
    {
        if (_customHotKeysListening)
        {
            return;
        }

        _customHotKeysListening = true;
        void Changed()
        {
            if (_currentPage == "hotkeys" && _hotKeyKind == HotKeyKind.General && !_customHotKeys.SequenceEqual(CustomHotKeys()))
            {
                RebuildIfShowing("hotkeys", null);
            }
        }

        var catalog = AppCatalog.Instance;
        ScriptLibrary.Changed += Changed;
        if (catalog is not null)
        {
            catalog.Changed += Changed;
        }

        _releases.Add(() =>
        {
            ScriptLibrary.Changed -= Changed;
            if (catalog is not null)
            {
                catalog.Changed -= Changed;
            }
        });
    }

    // ---- 资源管理器右键：自己的脚本

    /// <summary>
    /// 「自己的脚本」那一行后面、缩进到名字那一列（同「压缩为」下面的「压缩时跳过 ›」）。小字写前 4 个名字 /「都关着」/「还没有…」；
    /// 脚本读完、开关了，ExplorerMenuHost.Changed 会重画这一页。
    /// </summary>
    private void AddExplorerScriptsRow()
    {
        var row = Anchor("finderMenu.scripts", AddSubpageRow(T("管理脚本"), ExplorerScriptsSummary(), () => OpenSubpage("finderMenu", ExplorerScriptsSub),
            look: SubpageLook("finderMenu", ExplorerScriptsSub))); // 行名和子页名不一样，按名字找不到它的图标
        if (row.Content is Border card)
        {
            SettingsUi.MarkChild(card);
        }
    }

    private static string ExplorerScriptsSummary()
    {
        var scripts = ScriptLibrary.FinderScripts;
        if (scripts.Count == 0)
        {
            return T("还没有：自己写一个，或者让 AI 写");
        }

        var settings = LauncherCommandKeys.Settings;
        var on = scripts.Where(script => settings.IsOn(LauncherCommandKeys.ScriptId(script))).Select(script => script.Title).ToList();
        return on.Count == 0 ? T("都关着") : string.Join(L10n.Id("list.separator", "、"), on.Take(4));
    }

    /// <summary>
    /// 写了 @kitty.finder 的脚本一行一个：什么时候出、编辑、在资源管理器中显示、开关（和启动器「命令和别名」存在一起）；「新建右键脚本」先出小对话框，
    /// 脚本文件夹、写法说明是启动器那一份。脚本命令、启动器关着时橙字说明、带「去打开」。
    /// </summary>
    private void BuildExplorerScripts()
    {
        AddSubpageHeader("finderMenu", ExplorerScriptsSub, T("在资源管理器里右键就能对选中的东西跑"));
        ListenExplorerScripts();
        ScriptLibrary.Refresh();
        var on = ExplorerMenuHost.ScriptsOn;
        if (!on)
        {
            var open = new Button { Content = T("去打开") };
            open.Click += (_, _) =>
            {
                if (Features.IsOn(Feature.Launcher))
                {
                    ShowItem("launcher.scriptsEnabled");
                }
                else
                {
                    ShowItem("general.features");
                }
            };
            _content.Children.Add(SettingsUi.Card(string.Empty, T("「脚本命令」关着，右键里不出这些脚本"), open, problem: true));
        }

        _content.Children.Add(SettingsUi.Section(T("右键里的脚本"), null,
            T("脚本开头加一行「# @kitty.finder」就列在资源管理器右键里、不再进启动器。后面能写什么时候出：files 选中文件时，folders 选中文件夹时，blank 在空白处，或者几个扩展名（png jpg）；不写就都出。")));
        var scripts = ScriptLibrary.FinderScripts;
        if (scripts.Count == 0)
        {
            _content.Children.Add(SettingsUi.Card(string.Empty, T("还没有右键用的脚本")));
        }

        var settings = LauncherCommandKeys.Settings;
        foreach (var script in scripts)
        {
            var id = LauncherCommandKeys.ScriptId(script);
            var path = script.Path;
            var edit = new Button { Content = T("编辑") };
            edit.Click += (_, _) => ScriptLibrary.Edit(path);
            var reveal = new Button { Content = T("在资源管理器中显示") };
            reveal.Click += (_, _) => LauncherOpeners.Reveal(path);
            var toggle = SettingsUi.Toggle(settings.IsOn(id), isOn => LauncherCommandKeys.SetOn(id, isOn), T("在右键里显示「{0}」", script.Title));
            _content.Children.Add(SettingsUi.Card(script.Title, ScriptScope.Describe(script.Finder ?? Array.Empty<string>()), SettingsUi.Beside(edit, reveal, toggle)));
        }

        var create = new Button { Content = T("新建右键脚本"), IsEnabled = on };
        create.Click += (_, _) => _ = NewScriptAsync(forFinder: true);
        var folder = new Button { Content = T("打开脚本文件夹"), IsEnabled = on };
        folder.Click += (_, _) => LauncherOpeners.Start(ScriptLibrary.EnsureDefaultFolder());
        var guide = new Button { Content = T("复制写法说明"), IsEnabled = on };
        guide.Click += (_, _) => CopyScriptGuide();
        _content.Children.Add(SettingsUi.Card(string.Empty, string.Empty, SettingsUi.Beside(create, folder, guide)));
        _content.Children.Add(SettingsUi.Footnote(
            T("选中的东西按顺序交给脚本（PowerShell 里是 $args），在它们所在的文件夹里跑；选中一个文件夹时就在它里面跑。脚本以你的身份运行，只放信得过的。")));
    }

    private bool _explorerScriptsListening;

    /// <summary>脚本读完换上时：正看着这一页就重画（外面那一行跟着 ExplorerMenuHost.Changed）。</summary>
    private void ListenExplorerScripts()
    {
        if (_explorerScriptsListening)
        {
            return;
        }

        _explorerScriptsListening = true;
        void Changed()
        {
            if (_currentPage == "finderMenu" && _subpage == ExplorerScriptsSub)
            {
                BuildPage("finderMenu");
            }
        }

        ScriptLibrary.Changed += Changed;
        _releases.Add(() => ScriptLibrary.Changed -= Changed);
    }
}
