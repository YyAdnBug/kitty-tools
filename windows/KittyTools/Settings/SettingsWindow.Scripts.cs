// 设置 › 启动器 › 脚本命令（PLAN-v18 L1 第 8 批，mac ScriptsSection / ScriptGuide / NewScriptSheet）：启动器页上一行「脚本命令 ›」，
// 点进来：总开关（默认开）、「怎么写脚本 ›」、让 AI 来写（复制给 AI 的写法说明、把 AI 给的脚本从剪贴板新建——先看全文再存）、
// 脚本文件夹（新建脚本——先出小对话框选名字、关键词、结果方式、语言；在资源管理器中打开）、一个自己的脚本都没有时「用例子新建」、
// 另加的文件夹（只读、能移除）、「其他文件夹」、把脚本文件拖进来导入（先看一眼全文，点了才存进默认文件夹）、读不成的脚本和原因（橙字），
// 都在同一个框里，开关关着时下面几行变淡、停用（mac ScriptsSection 一个 Section，.disabled(!scriptsOn)）。
// 「怎么写脚本」：让 AI 来写（能展开看说明全文）、三步上手（品牌色数字圆圈）、一个能直接用的例子（查天气）、开头几行能写什么、列表、
// 用什么跑、安全和同步，每节一个框（mac ScriptGuidePage）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private bool _scriptsListening;

    /// <summary>「结果给谁」六种的说法（新建对话框、说明页一样）。每次现取（属性，不是静态字段：字跟着界面语言，PLAN-v37 §3）。</summary>
    private static (ScriptMode Mode, string Title)[] ScriptModeTitles => new (ScriptMode Mode, string Title)[]
    {
        (ScriptMode.Island, T("提示里显示最后一行")),
        (ScriptMode.Paste, T("粘贴到前台应用")),
        (ScriptMode.Copy, T("复制到剪贴板")),
        (ScriptMode.Full, T("在窗口里看全部输出")),
        (ScriptMode.List, T("列出几条结果来挑")),
        (ScriptMode.None, L10n.Id("launcher.scriptMode.none", "不显示")),
    };

    /// <summary>开头能写的字段：写法、做什么、怎么填（mac ScriptGuidePage.fields，语言换成 Windows 的）。</summary>
    private static (string Name, string Title, string Detail)[] ScriptFields => new (string Name, string Title, string Detail)[]
    {
        ("@kitty.title", T("名字"), T("启动器里显示的名字，不写就用文件名")),
        ("@kitty.keyword", T("关键词"), T("在启动器里打它就排第一；「命令和别名」里还能改")),
        ("@kitty.mode", T("结果给谁"), T("island 提示里显示最后一行（不写就是它）、paste 粘贴到前台应用、copy 复制、full 在窗口里看全部输出、list 每行一条结果可以挑、none 不显示")),
        ("@kitty.argument1", T("参数（最多 3 个）"),
            T("写参数的名字，如「城市」；在启动器里输「关键词 空格 文字」，PowerShell 里是 $args[0]（批处理 %~1），带空格的用引号括起来（\"New York\"）。可以不填的写成 {\"placeholder\": \"城市\", \"optional\": true}；要直接拼进网址的再加 \"percentEncoded\": true；只能从几个里挑的写 \"type\": \"dropdown\", \"data\": [{\"title\": \"耳机\", \"value\": \"headphones\"}]（打到这里时列出来挑，交给脚本的是 value）；密码写 \"type\": \"password\"（行上不显示、不记进使用记录，但打的时候搜索框里看得见）")),
        ("@kitty.description", T("副标题"), T("启动器里名字后面的那行小字")),
        ("@kitty.icon", T("图标"), T("一个 emoji、同一个文件夹里的图片文件名，或者 https 开头的图片网址（第一次用时下载一次，以后不再联网）；深色主题换一张写在 @kitty.iconDark；写 SF 符号名的照旧画脚本的图标")),
        ("@kitty.confirm", T("先确认再跑"), T("写一句话：Enter 第一下只显示这句，再按一次才跑；列表脚本打字时就跑，不能写")),
        ("@kitty.timeout", T("超时"), T("秒数，不写是 60 秒，写 0 不限")),
        ("@kitty.finder", T("列在资源管理器右键里"),
            T("写了就不进启动器，改在资源管理器里右键时出现；选中的东西一个一个是参数（PowerShell 里是 $args），在它们所在的文件夹里跑。后面能写什么时候出：files、folders、blank（空白处），或者扩展名（png jpg）；要先添加「资源管理器右键」插件")),
        ("@kitty.filter", T("只跑一次"), T("列表脚本才写：打完「关键词 空格」时跑一次，之后打的字由启动器按标题、说明过滤（认拼音、首字母），脚本收不到参数")),
    };

    /// <summary>启动器页上那一行：「脚本命令 ›」，行尾写有几个、读不成的橙字（PLAN-v28 X1，mac SettingsPushRow value）。</summary>
    private void AddScriptsRow()
    {
        var on = SettingsService.Current.LauncherScripts;
        var own = ScriptLibrary.Scripts.Count(script => !script.IsBundled);
        Anchor("launcher.scripts", AddSubpageRow(T("脚本命令"), string.Empty, () => OpenLauncherSubpage("scripts"),
            SettingsSummary.Scripts(on, own, on ? ScriptLibrary.Problems.Count : 0)));
    }

    /// <summary>读完换上时（后台读的）：开着这一页就重画（文件夹里新放的、读不成的跟着变）。</summary>
    private void ListenScripts()
    {
        if (_scriptsListening)
        {
            return;
        }

        _scriptsListening = true;
        void Changed()
        {
            if (_currentPage == "launcher" && _launcherSubpage == "scripts")
            {
                BuildPage("launcher");
            }
        }

        ScriptLibrary.Changed += Changed;
        _releases.Add(() => ScriptLibrary.Changed -= Changed);
    }

    private void BuildLauncherScripts()
    {
        ListenScripts();
        // 进这一页、回到设置窗（OnWindowActivated）都读一遍，有变化时 Changed 重画这一页
        ScriptLibrary.Refresh();

        var settings = SettingsService.Current;
        var on = settings.LauncherScripts;
        // 页头一句是现在的状态（PLAN-v28 X2，和推进行行尾同一个函数）
        var status = SettingsSummary.Scripts(on, ScriptLibrary.Scripts.Count(script => !script.IsBundled), on ? ScriptLibrary.Problems.Count : 0);
        AddSubpageHeader("launcher", "scripts", status.Text, status.Problem);
        // 一整组（mac ScriptsSection 一个 Section）：启用、怎么写脚本 ›、让 AI 来写、脚本文件夹、（还没有自己的脚本）、另加的文件夹、其他文件夹、
        // 拖进来导入、读不成的，连在一个框里；开关关着时下面几行整行变淡、停用（复查启动器 3、L951–L956）
        Anchor("launcher.scriptsEnabled", AddToggle(T("启用脚本命令"), T("每个脚本是启动器里的一条命令"),
            on, isOn =>
            {
                settings.LauncherScripts = isOn;
                SettingsService.Save();
                TouchScriptsNew();
                ScriptLibrary.Refresh();
                BuildPage("launcher");
            }, T("从网上下载的脚本，第一次运行前会先给你看一眼全文。Kitty Tools 自带的大功能（便签、提醒、保持唤醒这些）是插件，在 设置 › 插件 里添加。")));
        var from = _content.Children.Count;

        Button Action(string text, Action run)
        {
            var button = new Button { Content = text };
            AutomationProperties.SetName(button, text);
            button.Click += (_, _) => run();
            return button;
        }

        StackPanel Buttons(params Button[] buttons)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            foreach (var button in buttons)
            {
                row.Children.Add(button);
            }

            return row;
        }

        Anchor("launcher.scriptsGuide", AddSubpageRow(T("怎么写脚本"), T("三步上手、开头几行怎么写、结果给谁，带一个能直接用的例子"), () => OpenLauncherSubpage("script-guide")));
        _content.Children.Add(Anchor("launcher.scriptsAI", SettingsUi.Card(T("让 AI 来写"), T("把写法说明给 AI，再从剪贴板新建"),
            Buttons(Action(T("复制写法说明"), CopyScriptGuide), Action(T("从剪贴板新建"), NewScriptFromClipboard)),
            info: T("把写法说明贴给你常用的 AI、在最后写上想做什么；它给的脚本复制下来，点「从剪贴板新建」。"))));
        _content.Children.Add(Anchor("launcher.scriptsFolder", SettingsUi.Card(T("脚本文件夹"), ScriptLibrary.DefaultFolder,
            Buttons(Action(T("新建脚本"), () => _ = NewScriptAsync()), Action(T("在资源管理器中打开"), () => LauncherOpeners.Start(ScriptLibrary.EnsureDefaultFolder()))))));
        if (ScriptLibrary.HasNoOwnScripts)
        {
            _content.Children.Add(SettingsUi.Card(T("还没有自己的脚本"), T("用查天气的例子新建一个"),
                Action(T("用例子新建"), NewScriptExample),
                info: T("建好在启动器里输「tq 空格 北京」就能跑；或者点上面的「新建脚本」选好语言和结果方式。")));
        }

        // 另加的文件夹（只读）：一个一行，下面一行「其他文件夹」带「添加文件夹…」（mac 同一个框里）
        var added = (settings.LauncherScriptFolders ?? new List<string>()).ToList();
        void StoreFolders(List<string> updated)
        {
            settings.LauncherScriptFolders = updated.Count == 0 ? null : updated;
            SettingsService.Save();
            ScriptLibrary.Refresh();
            BuildPage("launcher");
        }

        foreach (var folder in added)
        {
            var target = folder;
            var card = SettingsUi.Card(Path.GetFileName(folder.TrimEnd('\\')) is { Length: > 0 } name ? name : folder,
                folder, Action(T("移除"), () => StoreFolders(added.Where(item => !string.Equals(item, target, StringComparison.OrdinalIgnoreCase)).ToList())));
            _content.Children.Add(card);
            // 在不在放到后台看：几台电脑共用的文件夹可能在断开了的网络盘上，在界面线程上问一次要卡十几秒
            _ = CheckAsync(target, card);
        }

        static async Task CheckAsync(string folder, Border card)
        {
            if (!await Task.Run(() => Directory.Exists(folder)))
            {
                SettingsUi.SetDescription(card, T("{0}（找不到）", folder), problem: true);
            }
        }

        var addFolder = Action(T("添加文件夹…"), () => { });
        addFolder.Click += async (_, _) =>
        {
            var picker = new FolderPicker(AppWindow.Id);
            if (await picker.PickSingleFolderAsync() is { Path: { Length: > 0 } chosen } &&
                !added.Contains(chosen, StringComparer.OrdinalIgnoreCase) &&
                !string.Equals(chosen, ScriptLibrary.DefaultFolder, StringComparison.OrdinalIgnoreCase))
            {
                StoreFolders(added.Append(chosen).ToList());
            }
        };
        _content.Children.Add(Anchor("launcher.scriptsOtherFolders", SettingsUi.Card(T("其他文件夹"), T("几台电脑共用的脚本文件夹，只读"), addFolder,
            info: T("比如放在 OneDrive 里的；不往里写。"))));
        _content.Children.Add(Anchor("launcher.scriptsImport", ScriptDropZone()));

        // 读不成的（同一个框里，橙字原因）
        var problems = on ? ScriptLibrary.Problems : Array.Empty<ScriptLibrary.Problem>();
        foreach (var problem in problems)
        {
            var path = problem.Path;
            _content.Children.Add(SettingsUi.Card(Path.GetFileName(path), ScriptCommand.ProblemText(problem.Kind),
                Action(T("在资源管理器中显示"), () => LauncherOpeners.Reveal(path)), problem: true));
        }

        if (!on)
        {
            // 脚本命令关着：开关下面几行变淡、停用（mac .disabled(!scriptsOn)，复查 L952）
            for (var index = from; index < _content.Children.Count; index++)
            {
                switch (_content.Children[index])
                {
                    case Border card:
                        SetCardEnabled(card, false);
                        break;
                    case Button { Content: Border inner } push:
                        push.IsEnabled = false;
                        SettingsUi.SetEnabled(inner, false);
                        break;
                }
            }
        }

        // 页脚只留后果那一句（mac ScriptsSection）：第一次运行前先看全文在「启用脚本命令」的 ⓘ 里，跟不跟同步在「怎么写脚本」的最后一节
        _content.Children.Add(SettingsUi.Footnote(T("脚本以你的身份运行、能用 Kitty Tools 已有的权限，只放信得过的。")));
    }

    /// <summary>
    /// 「把脚本文件拖到这里导入」那一块（mac ScriptsSection.dropZone）：虚线圆角框，图标 + 一句 + 「选择文件…」（键盘、读屏用）；
    /// 拖着文件进来时框和字换成强调色。拖了几个只看第一个；导入走从剪贴板新建同一条路（先看一眼全文，点了才存进默认文件夹）。
    /// </summary>
    private Border ScriptDropZone()
    {
        // 虚线框（Border 画不了虚线）；Shapes 不整个 using：它的 Path 和 System.IO.Path 撞名
        var border = new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            RadiusX = 8,
            RadiusY = 8,
            StrokeThickness = 1,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            Stroke = Theme.SecondaryText(),
            IsHitTestVisible = false,
        };
        var icon = new FontIcon { Glyph = Glyphs.Download, FontSize = 14, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(icon, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var text = new TextBlock
        {
            Text = T("把别人给的脚本文件拖到这里导入（导入前先看一眼全文）"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(text, T("把脚本文件拖到这里导入"));
        var choose = new Button { Content = T("选择文件…"), VerticalAlignment = VerticalAlignment.Center };
        choose.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            foreach (var extension in new[] { ".ps1", ".cmd", ".bat", ".py" })
            {
                picker.FileTypeFilter.Add(extension);
            }

            if (await picker.PickSingleFileAsync() is { Path: { Length: > 0 } chosen })
            {
                await ImportScriptAsync(chosen);
            }
        };
        var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(10, 6, 8, 6), MinHeight = 34 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(icon);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        Grid.SetColumn(choose, 2);
        row.Children.Add(choose);
        var zone = new Grid
        {
            // 底色透明也要有：没有底色的 Grid 接不到拖放
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            AllowDrop = true,
            Children = { border, row },
        };

        void Target(bool on)
        {
            var brush = on ? new SolidColorBrush(Theme.AccentColor) : Theme.SecondaryText();
            border.Stroke = brush;
            icon.Foreground = brush;
            text.Foreground = on ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText();
        }

        zone.DragOver += (_, e) =>
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
                Target(true);
            }
        };
        zone.DragLeave += (_, _) => Target(false);
        zone.Drop += async (_, e) =>
        {
            Target(false);
            if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                return;
            }

            var deferral = e.GetDeferral();
            string? path = null;
            try
            {
                path = (await e.DataView.GetStorageItemsAsync()).OfType<StorageFile>().FirstOrDefault()?.Path;
            }
            catch (Exception ex)
            {
                Log.Warn($"script.drop-failed {ex.GetType().Name}");
            }
            finally
            {
                deferral.Complete();
            }

            if (path is { Length: > 0 })
            {
                await ImportScriptAsync(path);
            }
        };
        return SettingsUi.Row(zone);
    }

    /// <summary>
    /// 导入一个脚本文件（mac ScriptsSection.review）：线程池里读全文（编码同读脚本：BOM、UTF-8、不然系统代码页），先给看一眼，点了才存进默认文件夹；
    /// 点开头的名字去掉开头的点（隐藏文件不列出来）。ponytail：超过 1 MB 的不收（脚本一般几 KB）。
    /// </summary>
    private async Task ImportScriptAsync(string path)
    {
        TouchScriptsNew();
        string? text;
        try
        {
            text = await Task.Run(() => new FileInfo(path).Length > 1024 * 1024 ? null : DecodeScript(File.ReadAllBytes(path)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            NoticeHost.Show(T("没能打开「{0}」", Path.GetFileName(path)), ErrorText.For(ex), NoticeTone.Error);
            return;
        }

        if (text is null)
        {
            NoticeHost.Show(T("没能打开「{0}」", Path.GetFileName(path)), T("文件太大了，脚本最多 1 MB"), NoticeTone.Warning);
            return;
        }

        var name = Path.GetFileName(path).TrimStart('.');
        if (name.Length == 0)
        {
            name = T("导入的脚本.ps1");
        }

        ReviewAndSave(text, name, ScriptTemplates.LanguageOf(name) ?? ScriptLanguage.Batch);
    }

    /// <summary>脚本文件的字节 → 字：带 BOM 的按 BOM，合法的 UTF-8 按 UTF-8，不然按系统的 ANSI 代码页（同 ScriptLibrary 读开头）。</summary>
    private static string DecodeScript(byte[] bytes)
    {
        if (bytes.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
        {
            return System.Text.Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (ScriptLaunch.LooksUtf8(bytes) || !bytes.Any(value => value >= 0x80))
        {
            return System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
        }

        return System.Text.Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage).GetString(bytes);
    }

    /// <summary>
    /// 设置 › 启动器 › 脚本命令 › 怎么写脚本（mac ScriptGuidePage）：每节一个框，说明、按钮、代码都是框里的一行（复查启动器 13）；
    /// 「看说明全文」是能展开的一行，三步上手是品牌色数字圆圈。
    /// </summary>
    private void BuildScriptGuide()
    {
        AddSubpageHeader("launcher", "script-guide", T("一个脚本文件就是启动器里的一条命令"), gated: false);
        void Line(UIElement content) => _content.Children.Add(SettingsUi.Row(content));

        // 让 AI 来写
        _content.Children.Add(SettingsUi.Section(T("让 AI 来写")));
        Line(GuideText(
            T("不会写也没关系：把这份写法说明复制给你常用的 AI，在最后一段写上想让脚本做什么，AI 会照规矩写好。把它给的脚本复制下来，回到「脚本命令」点「从剪贴板新建」，看一眼就能存。")));
        var copy = new Button { Content = T("复制写法说明") };
        copy.Click += (_, _) => CopyScriptGuide();
        Line(copy);
        Line(Disclosure(T("看说明全文"), GuideCode(ScriptTemplates.AIGuide)));

        // 三步上手
        _content.Children.Add(SettingsUi.Section(T("三步上手")));
        Line(GuideStep(1, T("在「脚本命令」里点「新建脚本」"), T("选好名字、关键词、结果给谁、用什么写，脚本文件夹里多一个照模板写好的脚本，用记事本打开")));
        Line(GuideStep(2, T("改开头几行，下面写要跑的命令"), T("开头几行写它叫什么、关键词、结果给谁；下面就是普通的 PowerShell 或批处理")));
        Line(GuideStep(3, T("保存，在启动器里输关键词，按 Enter"), T("不用重启；改了随时生效")));
        _content.Children.Add(SettingsUi.Footnote(T("脚本用文件自己的「编辑」打开（.ps1 一般是记事本）；双击 .ps1、.cmd 会直接运行，别双击。PowerShell 脚本存成「UTF-8 带 BOM」，不然中文是乱码（记事本另存为时选）。")));

        // 例子
        _content.Children.Add(SettingsUi.Section(T("一个例子：查天气")));
        Line(GuideCode(ScriptTemplates.Example));
        var copyExample = new Button { Content = T("复制这个例子") };
        copyExample.Click += (_, _) =>
        {
            Paster.WriteText(ScriptTemplates.Example);
            NoticeHost.Show(T("已复制例子"), T("贴进脚本文件夹里的一个 .ps1 文件（存成 UTF-8 带 BOM）就能用"), NoticeTone.Success);
        };
        var newExample = new Button { Content = T("用它新建") };
        newExample.Click += (_, _) => NewScriptExample();
        var exampleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        exampleRow.Children.Add(copyExample);
        exampleRow.Children.Add(newExample);
        Line(exampleRow);
        _content.Children.Add(SettingsUi.Footnote(T("在启动器里输「tq 空格 北京」，Enter 后提示里显示北京的天气。要联网。")));

        // 字段：一个一行（字段名等宽、强调色字，mac ScriptGuidePage.fields）
        _content.Children.Add(SettingsUi.Section(T("开头几行能写什么")));
        foreach (var (name, title, detail) in ScriptFields)
        {
            var item = new StackPanel { Spacing = 3 };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            head.Children.Add(new TextBlock { Text = name, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12, Foreground = new SolidColorBrush(Theme.AccentTextColor), VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.Medium });
            item.Children.Add(head);
            item.Children.Add(new TextBlock { Text = detail, FontSize = 12, Foreground = Theme.SecondaryText(), TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
            AutomationProperties.SetName(item, $"{name}，{title}：{detail}");
            Line(item);
        }

        _content.Children.Add(SettingsUi.Footnote(
            T("PowerShell、Python 的注释用 #，批处理用 :: 或 REM。网上常见的另一种写法（字段以 @raycast. 开头）也认。文件名里带 .template. 的、点开头的不列出来。")));

        // 列表
        _content.Children.Add(SettingsUi.Section(T("列出几条结果让人挑")));
        Line(GuideText(T("mode 写 list 时，脚本每打印一行就是一条结果，写成「结果⇥说明」（中间是 Tab，PowerShell 里写 `t），Enter 粘贴选中的那条。打字时会重新跑。")));
        Line(GuideCode(T("{\"items\": [{\"title\": \"显示的\", \"subtitle\": \"说明\", \"arg\": \"Enter 粘贴的\"}]}")));
        Line(GuideText(T("要显示的和粘贴的不一样时，打印上面这样一段 JSON。每条还可以写 url（Enter 用浏览器打开）、path（Enter 打开文件或文件夹）、autocomplete（Tab 填进搜索框，接在关键词后面）、text 里的 copy（Ctrl+C 复制的）、\"valid\": false（不能选）。"), secondary: true));

        // 用什么跑
        _content.Children.Add(SettingsUi.Section(T("用什么跑")));
        Line(GuideText(
            T("看扩展名，不看第一行：.ps1 用 Windows PowerShell 5.1（powershell -NoProfile -ExecutionPolicy Bypass -File，不读你的配置文件，起一次约 0.2 秒）；.cmd / .bat 用 cmd；.py 要装了 Python（带 py 启动器）才认。.sh、.js 这类 Windows 版不认，列在「读不成的脚本」里。")));
        Line(GuideText(
            T("工作目录是脚本所在的文件夹，没有窗口、读不到键盘。能用的环境变量：KITTY_SCRIPT_DIR（脚本所在的文件夹）、KITTY_DATA_DIR（Kitty Tools 的数据目录）、KITTY_VERSION。PATH 每次从系统重读，刚装的命令不用重启也找得到。退出码不是 0 算出错，最后一行显示在提示里。输出按系统的代码页读（中文 Windows 是 GBK），Python 和存成 UTF-8 的批处理按 UTF-8 读。"), secondary: true));

        // 安全和同步
        _content.Children.Add(SettingsUi.Section(T("安全和同步")));
        Line(GuideText(
            T("脚本以你的身份运行，能用 Kitty Tools 已有的权限，只放你信得过的。从网上下载的脚本（带「来自其他计算机」的标记），第一次运行前会先给你看一眼全文；里面有看不见的字时不让运行。")));
        Line(GuideText(
            T("脚本文件不跟着同步，也不进设置的导出；别名和开关跟着导出导入走。几台电脑共用，就把脚本文件夹放进网盘，在每台「添加文件夹…」。"), secondary: true));
    }

    /// <summary>三步上手的一步（mac ScriptGuidePage.step）：20 的品牌色圆圈里白字的数字 + 标题 + 一句小字。</summary>
    private static Grid GuideStep(int number, string title, string detail)
    {
        var circle = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Theme.AccentColor),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Theme.OnAccentColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap });
        texts.Children.Add(new TextBlock { Text = detail, FontSize = 12, Foreground = Theme.SecondaryText(), TextWrapping = TextWrapping.Wrap });
        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(circle);
        Grid.SetColumn(texts, 1);
        row.Children.Add(texts);
        AutomationProperties.SetName(row, $"{number} {title}，{detail}");
        return row;
    }

    /// <summary>能展开的一行（mac DisclosureGroup）：› + 标题，点了转过去、下面的 content 展开 / 收起；读屏是一个能展开的按钮。</summary>
    private static StackPanel Disclosure(string title, FrameworkElement content)
    {
        var chevron = new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        var head = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { chevron, new TextBlock { Text = title } } },
            Padding = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        SettingsUi.Plain(head);
        AutomationProperties.SetName(head, title);
        content.Visibility = Visibility.Collapsed;
        content.Margin = new Thickness(0, 8, 0, 0);

        head.Click += (_, _) =>
        {
            var open = !Motion.IsUnfolded(content);
            Motion.Fold(content, open, animate: true);
            Motion.RotateTo(chevron, open ? 90 : 0, MotionCurve.Settle);
            AutomationProperties.SetItemStatus(head, open ? T("已展开") : string.Empty);
        };
        return new StackPanel { Children = { head, content } };
    }

    private static TextBlock GuideText(string text, bool secondary = false) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        FontSize = secondary ? 12 : 13,
        Foreground = secondary ? Theme.SecondaryText() : Theme.PrimaryText(),
        IsTextSelectionEnabled = true,
    };

    /// <summary>代码块（mac code()：等宽 12、能选字、浅灰圆角底）。</summary>
    private static Border GuideCode(string text) => new()
    {
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(10),
        Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)),
        Child = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            LineHeight = 18,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        },
    };

    /// <summary>拨过开关、新建过脚本，「新」就算看过了（光点进这一页不算，同 mac）。</summary>
    private static void TouchScriptsNew() => WhatsNewHost.TouchSection("launcher", "脚本命令"); // 新功能标记按中文节名认（存的值），不翻

    private static void CopyScriptGuide()
    {
        Paster.WriteText(ScriptTemplates.AIGuide);
        NoticeHost.Show(T("已复制脚本写法说明"), T("贴给你常用的 AI，在最后一段写上想做什么"), NoticeTone.Success);
    }

    /// <summary>「从剪贴板新建」：剪贴板里是一整个脚本（带不带 ``` 都行）就先给看全文，点了才存。</summary>
    private void NewScriptFromClipboard()
    {
        TouchScriptsNew();
        if (ScriptTemplates.FromClipboard(ClipboardFormats.ReadTextForPin()) is not { } found)
        {
            NoticeHost.Show(T("剪贴板里不是脚本"), T("要开头几行写了 @kitty.title 的一整个脚本：先把 AI 给的代码块复制下来"), NoticeTone.Warning);
            return;
        }

        ReviewAndSave(found.Text, ScriptTemplates.SuggestedName(found.Text, found.Language), found.Language);
    }

    /// <summary>新来的一段脚本（从剪贴板新建、拖进来导入）：先给看一眼全文、说存成什么、接下来怎么用，点了才存。不是脚本的不给存（存了哪儿都不列）。</summary>
    private void ReviewAndSave(string text, string name, ScriptLanguage language)
    {
        var parsed = ScriptCommand.Parse(text, Path.Combine(ScriptLibrary.DefaultFolder, name), ScriptLibrary.PythonAvailable());
        if (parsed is null && !IsScriptTemplate(name))
        {
            NoticeHost.Show(T("「{0}」不是脚本，不能导入", name), ScriptCommand.ProblemText(ScriptProblem.Unsupported), NoticeTone.Warning);
            return;
        }

        var summary = parsed switch
        {
            { Script: { Finder: not null } } => T("存成「{0}」，在资源管理器里右键就有它", name),
            { Script: { Keyword: { } keyword } } => T("存成「{0}」，在启动器里输 {1} 试试", name, keyword),
            { Script: { } script } => T("存成「{0}」，在启动器里按名字「{1}」找它", name, script.Title),
            { Problem: { } problem } => T("存成「{0}」，现在还跑不了：{1}", name, ScriptCommand.ProblemText(problem)),
            _ => T("存成「{0}」。名字里带 .template.：这是要先填值的模板，不会列在启动器里；填好、把名字里的 .template. 去掉才会列出来", name),
        };
        ScriptTextWindow.ReviewNew(name, text, summary, () => SaveScript(text, name, language, edit: false));
    }

    /// <summary>文件名带 .template. 的：要先填值，不列出来（ScriptCommand.Parse 是 null）。</summary>
    private static bool IsScriptTemplate(string name) => name.Contains(".template.", StringComparison.OrdinalIgnoreCase);

    /// <summary>存好之后提示里那一句：接下来怎么用（mac ScriptCandidate.nextStep）。</summary>
    private static string ScriptNextStep(string text, string path) => ScriptCommand.Parse(text, path, ScriptLibrary.PythonAvailable()) switch
    {
        { Script: { Finder: not null } } => T("在资源管理器里右键就有它"),
        { Script: { Keyword: { } keyword } } => T("在启动器里输 {0} 试试", keyword),
        { Problem: { } problem } => T("现在还跑不了：{0}；改好就能用", ScriptCommand.ProblemText(problem)),
        null => T("填好里面要填的值、把名字里的 .template. 去掉，才会列在启动器里"),
        _ => T("在启动器里按名字找它"),
    };

    private void NewScriptExample()
    {
        TouchScriptsNew();
        SaveScript(ScriptTemplates.Example + "\n", ScriptTemplates.ExampleName, ScriptLanguage.PowerShell, edit: true, next: T("在启动器里输「tq 空格 北京」试试"));
    }

    /// <summary>存进默认文件夹（重名加数字），要的话用编辑器打开；提示里说接下来怎么用、带「在资源管理器中显示」。</summary>
    private void SaveScript(string text, string name, ScriptLanguage language, bool edit, string? next = null)
    {
        if (ScriptLibrary.Save(text, name, language) is not { } path)
        {
            NoticeHost.Show(T("没存上「{0}」", name), T("脚本文件夹写不进去"), NoticeTone.Error);
            return;
        }

        if (edit)
        {
            ScriptLibrary.Edit(path);
        }

        NoticeHost.Show(T("已存成「{0}」", Path.GetFileName(path)), next ?? ScriptNextStep(text, path),
            NoticeTone.Success, new NoticeAction(T("在资源管理器中显示"), () => LauncherOpeners.Reveal(path), Opens: true));
        if (_currentPage == "launcher")
        {
            BuildPage("launcher");
        }
    }

    /// <summary>启动器「新建脚本」：停在脚本命令那一页、弹新建的小表单（同 mac 的 NewScriptSheet 从启动器打开）。</summary>
    internal void NewScriptFromLauncher()
    {
        // 开着对话框时不推子页、不再弹一个（PLAN-v29 E5；同一时刻只能开一个 ContentDialog）
        if (HasOpenPopups())
        {
            return;
        }

        OpenLauncherSubpage("scripts");
        _ = NewScriptAsync();
    }

    /// <summary>
    /// 「新建脚本」的小对话框（mac NewScriptSheet）：名字、用在哪（添加了「资源管理器右键」插件才有这一行）、关键词、结果给谁、用什么写；建好用编辑器打开。
    /// forFinder：从「自己的脚本」那一页点的「新建右键脚本」——先选好右键。右键脚本没有关键词，也没有粘贴、列出来挑（没有地方出）。
    /// </summary>
    private async Task NewScriptAsync(bool forFinder = false)
    {
        TouchScriptsNew();
        // 占位字照 mac NewScriptSheet：名字空着就叫「新脚本」，关键词「可以不填，如 hello」（复查启动器 14）
        var title = new TextBox { Header = T("名字"), PlaceholderText = T("新脚本"), MaxLength = 60 };
        var keyword = new TextBox { Header = T("关键词"), PlaceholderText = T("可以不填，如 hello"), MaxLength = 24 };
        var place = new ComboBox { Header = T("用在哪"), ItemsSource = new List<string> { T("启动器"), T("资源管理器右键") }, SelectedIndex = forFinder ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        var modes = ScriptModeTitles.ToList();
        var mode = new ComboBox { Header = T("结果给谁"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var python = ScriptLibrary.PythonAvailable();
        var languages = new List<(ScriptLanguage Language, string Title)> { (ScriptLanguage.PowerShell, T("PowerShell（.ps1）")), (ScriptLanguage.Batch, T("批处理（.cmd）")) };
        if (python)
        {
            languages.Add((ScriptLanguage.Python, T("Python（.py）")));
        }

        var language = new ComboBox { Header = T("用什么写"), ItemsSource = languages.Select(item => item.Title).ToList(), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(title, T("脚本名字"));
        AutomationProperties.SetName(place, T("用在哪"));
        AutomationProperties.SetName(keyword, T("关键词"));
        AutomationProperties.SetName(mode, T("结果给谁"));
        AutomationProperties.SetName(language, T("用什么写"));
        var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
        panel.Children.Add(title);
        if (forFinder || Features.IsOn(Feature.FinderMenu))
        {
            panel.Children.Add(place);
        }

        panel.Children.Add(keyword);
        panel.Children.Add(mode);
        panel.Children.Add(language);
        // 表单下面那句：建好以后怎么跑（mac NewScriptSheet.help），跟着关键词换
        var help = new TextBlock { Foreground = Theme.SecondaryText(), TextWrapping = TextWrapping.Wrap };
        // 只取第一个词，同读脚本时的规则（打两个词的不会连成一个）
        string Word() => ScriptCommand.KeywordFor(keyword.Text) ?? string.Empty;
        void Help()
        {
            var word = Word();
            help.Text = T("建好后用编辑器打开，里面有一段能直接跑的示例；改好保存，{0}{1}",
                forFinder ? T("在资源管理器里右键就有它。") : word.Length > 0 ? T("在启动器里输 {0} 就能跑。", word) : T("在启动器里按名字找它。"), string.Empty);
        }

        // 换了用在哪：关键词那一格、能选的结果方式跟着换；选着的右键里没有就回到第一种
        void Place()
        {
            forFinder = place.SelectedIndex == 1;
            keyword.Visibility = forFinder ? Visibility.Collapsed : Visibility.Visible;
            var chosenMode = modes[Math.Max(0, mode.SelectedIndex)].Mode;
            modes = ScriptModeTitles.Where(item => !forFinder || item.Mode is not (ScriptMode.Paste or ScriptMode.List)).ToList();
            mode.ItemsSource = modes.Select(item => item.Title).ToList();
            mode.SelectedIndex = Math.Max(0, modes.FindIndex(item => item.Mode == chosenMode));
            Help();
        }

        place.SelectionChanged += (_, _) => Place();
        keyword.TextChanged += (_, _) => Help();
        Place();
        panel.Children.Add(help);
        if (!python)
        {
            panel.Children.Add(SettingsUi.Footnote(T("装了 Python（带 py 启动器）之后这里多一个 Python。")));
        }

        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = T("新建脚本"),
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
        var word = forFinder ? string.Empty : Word();
        var text = ScriptTemplates.Template(name, word.Length == 0 ? null : word, modes[Math.Max(0, mode.SelectedIndex)].Mode, chosen, forFinder);
        SaveScript(text, ScriptTemplates.NewFileName(name, word, chosen), chosen, edit: true,
            next: forFinder ? T("改好保存，在资源管理器里右键试试")
                : word.Length > 0 ? T("改好保存，在启动器里输 {0} 试试", word) : T("改好保存，在启动器里按名字「{0}」找它", name));
    }
}
