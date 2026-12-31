// launch 块（PLAN-v69）新加的设置行：各写成一个方法，注释里写「放在：哪一页 › 哪一组 › 哪一行后面」，由设置那一块摆上去（PLAN-v62 §3 第 6 条）。
// - AddCustomHotKeys：设置 › 快捷键「自己加的」（mac HotKeysTab.customSection，4a16eba2）：在启动器里用 Ctrl+K「设置快捷键…」给应用、命令、脚本、
//   网页搜索、状态设的键，只列设过的，能改能清。录制框是启动器里那一个（CommandKeyRecorder）。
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
    /// 放在：快捷键 › 通用那一类 ›「主界面」那一节后面、「全屏游戏时停用快捷键」前面（mac：打开主界面下面第一组）。启动器关着时整组不列。
    /// 录上、清掉、给应用目录扫完之后，这一组原地重列（不整页重建：正在录的那一行不能没了）。
    /// </summary>
    private void AddCustomHotKeys()
    {
        if (!Features.IsOn(Feature.Launcher))
        {
            return;
        }

        _content.Children.Add(Anchor("hotkeys.custom", (FrameworkElement)SettingsUi.Section(T("自己加的"))));
        var rows = CustomHotKeyRows();
        if (rows.Count == 0)
        {
            _content.Children.Add(SettingsUi.Card(string.Empty, T("还没有自己加的快捷键")));
        }

        foreach (var (id, title) in rows)
        {
            _content.Children.Add(CustomHotKeyRow(id, title));
        }

        _content.Children.Add(SettingsUi.Footnote(T("在启动器里选中应用、命令、网页搜索这些，按 Ctrl+K 选「设置快捷键…」，就会列在这里。")));
    }

    /// <summary>设过的那几条，按名字排（mac localizedStandardCompare）。</summary>
    private static List<(string Id, string Title)> CustomHotKeyRows()
        => (SettingsService.Current.LauncherCommandHotKeys?.Keys ?? Enumerable.Empty<string>())
            .Select(id => (Id: id, Title: LauncherCommandKeys.TitleOf(id)))
            .OrderBy(row => row.Title, NaturalOrder.Instance)
            .ToList();

    /// <summary>一行：色块、名字、录制框；下面橙字写录制时的提示、没注册上的原因、东西不在了。</summary>
    private static Border CustomHotKeyRow(string id, string title)
    {
        var recorder = new CommandKeyRecorder(null, id, title);
        var (family, glyph) = LauncherCommandKeys.TileOf(id);
        // 撞了键时的「改给这个」（mac HotKeyNoteText）：放在录制框左边，录着时按 Enter 也行
        var reassign = new Button { Content = T("改给这个"), Visibility = Visibility.Collapsed, AllowFocusOnInteraction = false, IsTabStop = false };
        ToolTipService.SetToolTip(reassign, T("清掉原来的，把这个组合设给这一个（↩）"));
        reassign.Click += (_, _) => recorder.Reassign?.Invoke();
        var card = SettingsUi.Card(title, string.Empty, SettingsUi.Beside(reassign, recorder), leading: Ui.KindTile.Create(family, glyph, 24));
        void Update()
        {
            var problem = recorder.Message ?? (recorder.IsRecording ? null : recorder.Failure);
            // 这台电脑上没有它：卸掉的应用、删了的脚本、别的电脑同步来的
            problem ??= LauncherCommandKeys.Knows(id) || LauncherCommandKeys.IsScript(id) && !ScriptLibrary.IsComplete
                ? null
                : T("这台电脑上没有它，按了不会响应");
            SettingsUi.SetDescription(card, problem ?? string.Empty, problem: true);
            reassign.Visibility = recorder.Reassign is null ? Visibility.Collapsed : Visibility.Visible;
        }

        recorder.Changed += Update;
        Update();
        return card;
    }

    // ---- 资源管理器右键：自己的脚本

    /// <summary>
    /// 放在：资源管理器右键 › 右键菜单 ›「自己的脚本」（ExplorerItem.Scripts）那一行后面、缩进到名字那一列（同「压缩为」下面的「压缩时跳过 ›」，
    /// AddExplorerItems 里照它加一段）。小字写前 4 个名字 /「都关着」/「还没有…」。
    /// </summary>
    private void AddExplorerScriptsRow()
    {
        var row = Anchor("finderMenu.scripts", AddSubpageRow(T("管理脚本"), ExplorerScriptsSummary(), () => OpenSubpage("finderMenu", ExplorerScriptsSub)));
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
    /// 放在：BuildExplorerMenu 里判断子页的那几句（和 _subpage == "skip" 并排）：_subpage == "scripts" 时建它、return。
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
            open.Click += (_, _) => ShowItem(Features.IsOn(Feature.Launcher) ? "launcher.scriptsEnabled" : "general.features");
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
        create.Click += (_, _) => _ = NewExplorerScriptAsync();
        var folder = new Button { Content = T("打开脚本文件夹"), IsEnabled = on };
        folder.Click += (_, _) => LauncherOpeners.Start(ScriptLibrary.EnsureDefaultFolder());
        var guide = new Button { Content = T("复制写法说明"), IsEnabled = on };
        guide.Click += (_, _) => CopyScriptGuide();
        _content.Children.Add(SettingsUi.Card(string.Empty, string.Empty, SettingsUi.Beside(create, folder, guide)));
        _content.Children.Add(SettingsUi.Footnote(
            T("选中的东西按顺序交给脚本（PowerShell 里是 $args），在它们所在的文件夹里跑；选中一个文件夹时就在它里面跑。脚本以你的身份运行，只放信得过的。")));
    }

    private bool _explorerScriptsListening;

    /// <summary>脚本读完换上时：正看着这一页（或外面那一行）就重画。</summary>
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

    /// <summary>
    /// 新建右键脚本（mac NewScriptSheet 选了「访达右键」）：名字、结果给谁（右键里没有粘贴和列表）、用什么写；没有关键词。建好用编辑器打开，里面是一段
    /// 列出选中的东西的示例。
    /// </summary>
    private async Task NewExplorerScriptAsync()
    {
        var title = new TextBox { Header = T("名字"), PlaceholderText = T("新脚本"), MaxLength = 60 };
        var modes = ScriptModeTitles.Where(item => item.Mode is not (ScriptMode.Paste or ScriptMode.List)).ToList();
        var mode = new ComboBox { Header = T("结果给谁"), ItemsSource = modes.Select(item => item.Title).ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var languages = new List<(ScriptLanguage Language, string Title)> { (ScriptLanguage.PowerShell, T("PowerShell（.ps1）")), (ScriptLanguage.Batch, T("批处理（.cmd）")) };
        if (ScriptLibrary.PythonAvailable())
        {
            languages.Add((ScriptLanguage.Python, T("Python（.py）")));
        }

        var language = new ComboBox { Header = T("用什么写"), ItemsSource = languages.Select(item => item.Title).ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(title, T("脚本名字"));
        AutomationProperties.SetName(mode, T("结果给谁"));
        AutomationProperties.SetName(language, T("用什么写"));
        var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
        panel.Children.Add(title);
        panel.Children.Add(mode);
        panel.Children.Add(language);
        panel.Children.Add(new TextBlock
        {
            Text = T("建好后用编辑器打开，里面有一段能直接跑的示例；改好保存，在资源管理器里右键就有它。"),
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = T("新建右键脚本"),
            Content = panel,
            PrimaryButtonText = T("新建"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = _content.XamlRoot,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var chosen = languages[Math.Max(0, language.SelectedIndex)].Language;
        var name = title.Text.Trim() is { Length: > 0 } typed ? typed : T("新脚本");
        SaveScript(ScriptTemplates.Template(name, null, modes[Math.Max(0, mode.SelectedIndex)].Mode, chosen, finder: true),
            ScriptTemplates.NewFileName(name, string.Empty, chosen), chosen, edit: true, next: T("改好保存，在资源管理器里右键试试"));
    }
}
