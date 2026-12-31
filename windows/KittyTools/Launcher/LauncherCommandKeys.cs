// 启动器每条命令的快捷键（PLAN-v18 L3，mac 8a8c7eac bf9add16 LauncherModel.runHotKey）：设置 › 启动器 › 命令和别名 那一列录的键，
// HotKeyManager 每条命令一个固定的热键号（这次运行里不复用）。按了：系统命令不用确认的直接执行，要确认的（清空回收站、注销、重启、关机）
// 打开启动器填好它的别名、等再按一次 Enter；关键词命令打开启动器填好「别名 」接着打（ip、汇率只填别名）。
// 注册跟着启动器功能开关和这条命令的开关；「在这些应用里停用」选「全部」时连它们一起停（PLAN-v17 H3）。
// PLAN-v69（mac 4a16eba2 LauncherModel+CommandHotKeys.swift）：不只是命令——应用、网页搜索和快捷链接、没有全局动作的内置动作（暂停记录、
// 状态屏的一个状态…）在启动器里选中按 Ctrl+K「设置快捷键…」就地录（LauncherModel.HotKeys、CommandKeyRecorder），存在同一张表里，
// 编号的前缀不同（Core LauncherHotKeyItem）。应用按别名那种键认（aumid: / exe:），目录还没扫完时先注册着。
// 快捷键、鼠标键、主界面格子跑命令都走 Run：脚本还没读过（刚重新打开）时它先读、读完接着跑（ScriptWaits），各入口不用自己管。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class LauncherCommandKeys
{
    /// <summary>「命令」表此刻的设置。</summary>
    public static LauncherCommandSettings Settings
        => LauncherCommandTable.FromStored(SettingsService.Current.LauncherCommandAliases, SettingsService.Current.LauncherCommandsOff);

    /// <summary>开 / 关一条命令（同 设置 › 启动器「命令和别名」里那个开关；启动器 Ctrl+K「关掉这条命令」也走它）。</summary>
    public static void SetOn(string id, bool on)
    {
        var settings = Settings.WithOn(id, on);
        SettingsService.Current.LauncherCommandsOff = settings.Off.Count == 0 ? null : settings.Off.OrderBy(item => item, StringComparer.Ordinal).ToList();
        SettingsService.Save();
    }

    /// <summary>表里全部的行：我的脚本（PLAN-v18 L1）、关键词命令、系统命令（编号、标题、原来的关键词、图标）。</summary>
    public static IEnumerable<LauncherBuiltIn> Rows
        => ScriptRows.Concat(BundledRows).Concat(LauncherCommandTable.BuiltIns).Concat(SystemCommands.Rows());

    /// <summary>自己的脚本那几行：编号「script:路径」，原来的别名是头部写的 keyword（没写是空）。</summary>
    public static IEnumerable<LauncherBuiltIn> ScriptRows => ScriptRowsWhere(bundled: false);

    /// <summary>自带的命令那几行（PLAN-v18 D8）。</summary>
    public static IEnumerable<LauncherBuiltIn> BundledRows => ScriptRowsWhere(bundled: true);

    private static IEnumerable<LauncherBuiltIn> ScriptRowsWhere(bool bundled)
        => SettingsService.Current.LauncherScripts
            ? ScriptLibrary.Scripts.Where(script => script.IsBundled == bundled)
                .Select(script => new LauncherBuiltIn(ScriptId(script), script.Title, script.Keyword ?? string.Empty, Glyphs.CommandPrompt))
            : Enumerable.Empty<LauncherBuiltIn>();

    public static string ScriptId(ScriptCommand script) => "script:" + script.Path;

    public static bool IsScript(string id) => id.StartsWith(ScriptPrefix, StringComparison.Ordinal);

    private const string ScriptPrefix = "script:";

    /// <summary>最多注册这么多条（文件、同步来的再多也不注册，mac maxCommandHotKeys）。</summary>
    private const int MaxBindings = 200;

    /// <summary>设了快捷键、此刻注册着的（编号 → 组合）：能按得动的，加上脚本、应用还没读完时先占着的（Holds）。</summary>
    public static IEnumerable<(string Id, HotKeyBinding Binding)> Bindings()
    {
        if (!Features.IsOn(Feature.Launcher) || SettingsService.Current.LauncherCommandHotKeys is not { Count: > 0 } stored)
        {
            yield break;
        }

        var settings = Settings;
        var rows = Rows.ToList();
        foreach (var (id, text) in stored.OrderBy(pair => pair.Key, StringComparer.Ordinal).Take(MaxBindings).ToList())
        {
            if (Holds(id, settings, rows) && HotKeyRules.TryParse(text, out var key, out var modifiers))
            {
                yield return (id, new HotKeyBinding(key, modifiers));
            }
        }
    }

    /// <summary>
    /// 注册哪些（mac holdsHotKey）：此刻能做事的；脚本还没全读过时给脚本设的先都注册着（按了先读再跑，文件夹卡住时也有话说），应用目录还没扫过时
    /// 给应用设的也是。读完、扫完一遍再把不在的收掉（ScriptLibrary.Changed、AppCatalog.Changed → ReregisterIfCommandsChanged）。
    /// </summary>
    private static bool Holds(string id, LauncherCommandSettings settings, IReadOnlyList<LauncherBuiltIn> rows)
        => CanRun(id, settings, rows) || (!ScriptLibrary.IsComplete && LacksScript(id, settings, rows)) ||
           (LauncherHotKeyItem.Parse(id) is { Kind: LauncherHotKeyKind.App } && AppCatalog.Instance?.HasScanned != true);

    /// <summary>编号是脚本、开着，眼下的列表里却没有它：App 重新打开后还没读过，或者读的时候那块盘没接上，也可能真的删了——再读一遍才知道。</summary>
    private static bool LacksScript(string id, LauncherCommandSettings settings, IReadOnlyList<LauncherBuiltIn> rows)
        => IsScript(id) && SettingsService.Current.LauncherScripts && settings.IsOn(id) && rows.All(row => row.Id != id);

    /// <summary>
    /// 这一条此刻按得动（PLAN-v29 M2，mac canRunHotKey）：启动器开着、这条开着、表里有它（脚本这台电脑上有）；关键词命令的功能开着、还有别名
    /// （别名清空了打不出它）；应用装着；网页搜索还有关键词；内置动作的功能开着。主界面放上来的命令格子只在这时出现，点了就是 Run。
    /// </summary>
    public static bool CanRun(string id) => Features.IsOn(Feature.Launcher) && CanRun(id, Settings, Rows.ToList());

    private static bool CanRun(string id, LauncherCommandSettings settings, IReadOnlyList<LauncherBuiltIn> rows)
    {
        if (LauncherHotKeyItem.Parse(id) is { } item)
        {
            return item.Kind switch
            {
                LauncherHotKeyKind.App => AppFor(item.Value) is not null,
                LauncherHotKeyKind.Web => EngineFor(item.Value) is { } engine && (engine.IsQuicklink || engine.Keyword.Length > 0),
                _ => LauncherActions.IsKnown(LauncherActions.TargetOf(item.Value)) && LauncherActions.FeatureIsOn(LauncherActions.TargetOf(item.Value)),
            };
        }

        if (!settings.IsOn(id) || rows.FirstOrDefault(row => row.Id == id) is not { } found)
        {
            return false;
        }

        Feature? needs = id switch
        {
            "builtin:cb" => Feature.Clipboard,
            "builtin:sn" => Feature.Snippets,
            "builtin:fy" => Feature.Translate,
            "builtin:reminder" => Feature.Reminders,
            _ => null,
        };
        return !id.StartsWith("builtin:", StringComparison.Ordinal) ||
               ((needs is not { } feature || Features.IsOn(feature)) && settings.Alias(id, found.Keyword) is not null);
    }

    private static LauncherItem? AppFor(string key)
        => AppCatalog.Instance?.Apps.FirstOrDefault(app => string.Equals(app.AliasKey, key, StringComparison.OrdinalIgnoreCase));

    private static SearchEngine? EngineFor(string id)
        => (SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults()).FirstOrDefault(engine => engine.Id == id);

    /// <summary>
    /// 这台电脑上有这一条（关着的也算；录快捷键查重只算有的——没有的那一条没有地方清，会一直挡着，mac hasCommand）。
    /// </summary>
    public static bool Knows(string id) => LauncherHotKeyItem.Parse(id) is { } item
        ? item.Kind switch
        {
            LauncherHotKeyKind.App => AppFor(item.Value) is not null,
            LauncherHotKeyKind.Web => EngineFor(item.Value) is not null,
            _ => LauncherActions.IsKnown(LauncherActions.TargetOf(item.Value)),
        }
        : Rows.Any(row => row.Id == id);

    /// <summary>
    /// 给人看的名字（快捷键页「自己加的」、撞键的提示、「不在了」，mac commandTitle / LauncherHotKeyItem.title）；东西不在了的：脚本写文件名、
    /// 应用写编号里的文件名，网页搜索、状态写「删掉的…」。
    /// </summary>
    public static string TitleOf(string id)
    {
        if (LauncherHotKeyItem.Parse(id) is not { } item)
        {
            return Rows.FirstOrDefault(row => row.Id == id) is { } row ? IsScript(id) ? row.Title : T(row.Title)
                : IsScript(id) ? Path.GetFileName(id[ScriptPrefix.Length..])
                : id;
        }

        switch (item.Kind)
        {
            case LauncherHotKeyKind.App:
                return AppFor(item.Value)?.Title ?? Path.GetFileNameWithoutExtension(item.Value[(item.Value.IndexOf(':') + 1)..]);
            case LauncherHotKeyKind.Web:
                return EngineFor(item.Value) is { } engine ? WebSearch.DisplayName(engine) : T("删掉的网页搜索");
            default:
                return LauncherActions.TitleOf(LauncherActions.TargetOf(item.Value)) ?? T("删掉的状态");
        }
    }

    /// <summary>快捷键页那一行的色块（mac LauncherHotKeyItem.tile）：家族、图标。</summary>
    public static (string Family, string Glyph) TileOf(string id) => LauncherHotKeyItem.Parse(id) switch
    {
        { Kind: LauncherHotKeyKind.App } => ("general", Glyphs.App),
        { Kind: LauncherHotKeyKind.Web } => ("search", Glyphs.Globe),
        { Kind: LauncherHotKeyKind.Action } item => (LauncherActions.FamilyOf(LauncherActions.TargetOf(item.Value)), LauncherActions.GlyphOf(LauncherActions.TargetOf(item.Value))),
        _ => ("command", Rows.FirstOrDefault(row => row.Id == id) is { Glyph.Length: > 0 } row ? row.Glyph : Glyphs.Command),
    };

    /// <summary>设过键、这台电脑上有的那几条（撞键检查用）。</summary>
    public static IEnumerable<CommandKeyOwner> Owners()
    {
        foreach (var (id, text) in SettingsService.Current.LauncherCommandHotKeys ?? new Dictionary<string, string>())
        {
            if (Knows(id) && HotKeyRules.TryParse(text, out var virtualKey, out var modifiers))
            {
                yield return new CommandKeyOwner(id, TitleOf(id), virtualKey, modifiers);
            }
        }
    }

    /// <summary>现在的键（没设给 null）。</summary>
    public static HotKeyBinding? BindingOf(string id)
        => SettingsService.Current.LauncherCommandHotKeys?.GetValueOrDefault(id) is { Length: > 0 } text &&
           HotKeyRules.TryParse(text, out var key, out var modifiers)
            ? new HotKeyBinding(key, modifiers)
            : null;

    /// <summary>存一条（null = 清除）；重新注册由调用方来。</summary>
    public static void Set(string id, HotKeyBinding? binding)
    {
        var keys = new Dictionary<string, string>(SettingsService.Current.LauncherCommandHotKeys ?? new Dictionary<string, string>());
        if (binding is { } value)
        {
            keys[id] = HotKeyRules.Format(value.VirtualKey, value.Modifiers);
        }
        else
        {
            keys.Remove(id);
        }

        SettingsService.Current.LauncherCommandHotKeys = keys.Count == 0 ? null : keys;
        SettingsService.Save();
    }

    /// <summary>
    /// 快捷键、鼠标键、主界面格子按下了（mac runHotKey）。脚本：从网上下载没看过的、要参数的（含列表）、写了 confirm 的打开启动器，做在启动器里
    /// 按 Enter 的那一步（先看全文 / 填好「别名 」/ 选中并上膛）；全部输出的打开启动器看输出；别的直接跑（粘贴的粘进眼前的程序）。关键词命令
    /// 打开启动器填好「别名 」。系统命令要确认的同脚本，别的直接做。应用、快捷链接直接打开，网页搜索打开启动器填好「关键词 」，内置动作直接做。
    /// </summary>
    public static void Run(string id)
    {
        if (!Features.IsOn(Feature.Launcher))
        {
            return;
        }

        var settings = Settings;
        var rows = Rows.ToList();
        if (!CanRun(id, settings, rows))
        {
            // 列表里没有这条脚本：先读一遍再说。别的是注册着、东西却刚没了（卸掉的应用）：响一声，别按了没反应
            if (LacksScript(id, settings, rows))
            {
                _ = ScriptWaits.AfterReading(id, TitleOf(id), () => CanRun(id), () => Run(id));
            }
            else if (settings.IsOn(id))
            {
                SystemSound.Beep();
            }

            return;
        }

        // 主界面开着时按的：先收起它、把前台还给原来的窗口（同 ShellRuntime.OnHotKey；从主界面点的，它已经收了）
        HomePanel.Hide(restoreForeground: true);
        // 脚本、应用的编号里是路径，网页搜索、状态是自己起的：日志里只写哪一种（AGENTS 红线）
        Log.Info($"launcher.command-hotkey {(IsScript(id) ? "script" : LauncherHotKeyItem.Parse(id) is { } parsed ? parsed.Kind.ToString() : id)}");
        if (LauncherHotKeyItem.Parse(id) is { } item)
        {
            RunItem(item);
            return;
        }

        var row = rows.First(entry => entry.Id == id);
        var alias = settings.Alias(id, row.Keyword);
        if (IsScript(id) && ScriptLibrary.Scripts.FirstOrDefault(script => ScriptId(script) == id) is { } script)
        {
            if (script.IsDownloaded || script.TakesInput || script.Confirmation is not null)
            {
                OpenAndExecute(LauncherKind.Script, script.Path, alias is { Length: > 0 } typed ? typed : script.Title);
            }
            else if (script.Mode == ScriptMode.Full)
            {
                OpenAndRunFull(script, Array.Empty<string>());
            }
            else
            {
                LauncherModel.Instance?.CloseIfShown();
                ScriptHost.Run(script, Array.Empty<string>(), Windows.Win32.PInvoke.GetForegroundWindow());
            }

            return;
        }

        if (id.StartsWith("system:", StringComparison.Ordinal) && SystemCommands.TargetOf(row.Keyword) is { } target)
        {
            if (SystemCommands.Confirmation(target) is not null)
            {
                // 不可撤销的：打开启动器、选中它、上膛，再按 Enter 才执行
                OpenAndExecute(LauncherKind.Command, target, alias ?? T(row.Title));
                return;
            }

            LauncherModel.Instance?.CloseIfShown();
            if (SystemCommands.Find(target) is { } command)
            {
                Record(command);
            }

            if (!SystemCommands.Execute(target, out var error))
            {
                NoticeHost.Show(T("没能{0}", T(row.Title)), error, NoticeTone.Error);
            }

            return;
        }

        Open(alias is null ? string.Empty : id is "builtin:ip" or "builtin:currency" ? alias : alias + " ");
    }

    /// <summary>命令以外的（mac runItem）；使用只记总数，不记在哪个词上。</summary>
    private static void RunItem(LauncherHotKeyItem item)
    {
        switch (item.Kind)
        {
            case LauncherHotKeyKind.App when AppFor(item.Value) is { } app:
                Launch(app);
                break;
            case LauncherHotKeyKind.Web when EngineFor(item.Value) is { } engine:
                if (WebSearch.QuicklinkItems(new[] { engine }).FirstOrDefault() is { } link)
                {
                    Launch(link);
                }
                else
                {
                    Open(engine.Keyword + " ");
                }

                break;
            case LauncherHotKeyKind.Action:
                // 这会儿没有这一项（暂停着时的「忽略下一次复制」、没在排队时的「停止粘贴队列」）：启动器里也不列
                var target = LauncherActions.TargetOf(item.Value);
                if (LauncherActions.Find(target) is null)
                {
                    SystemSound.Beep();
                    return;
                }

                LauncherModel.Instance?.CloseIfShown();
                LauncherActions.Execute(target);
                break;
        }
    }

    private static void Launch(LauncherItem item)
    {
        LauncherModel.Instance?.CloseIfShown();
        if (LauncherOpeners.Start(WebSearch.OpenUrl(item.Target)) is { } error)
        {
            NoticeHost.Show(T("打不开「{0}」", item.Title), error, NoticeTone.Error);
            return;
        }

        Record(item);
    }

    private static void Record(LauncherItem item)
        => LauncherUsageStore.Instance?.Record(item, string.Empty, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    private static void Open(string query)
    {
        OverlayHost.SetLauncherQuery(query);
        OverlayHost.Show(OverlayKind.Launcher);
    }

    /// <summary>打开启动器、打 word、选中那一行按一下 Enter（上膛、补关键词、先看全文都在 Execute 里，mac showAndExecute）。</summary>
    private static void OpenAndExecute(LauncherKind kind, string target, string word)
    {
        Open(word);
        OverlayHost.VisibleLauncher?.ExecuteRow(kind, target);
    }

    /// <summary>全部输出的脚本：打开启动器，直接跑、看输出（快捷键、右键菜单同一条路，mac startWithoutPanel）。</summary>
    public static void OpenAndRunFull(ScriptCommand script, IReadOnlyList<string> arguments)
    {
        if (OverlayHost.VisibleLauncher is null)
        {
            Open(string.Empty);
        }

        LauncherModel.Instance?.RunFull(script, arguments);
    }
}
