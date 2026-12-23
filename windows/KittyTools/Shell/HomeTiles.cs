// 主界面上有哪些、托盘菜单从哪来（PLAN-v29 M1 M2 M4、PLAN-v54，照 mac AppDelegate+Entry.swift 的 refreshHome / homeCommandTiles、Home.catalog）：
// 先后同 Core 的 ActionSections（和 mac HotKeyAction.sections 同名同序），这里接上 App 这边的东西——动作这一版有没有、归哪个功能、
// 开没开（Features）、名字 / 符号 / 家族色 / 快捷键（HotKeyDefaults、设置页的那一套符号）、钉图那两项、放上来的启动器命令
// （LauncherCommandKeys 的命令表）。怎么排（常用、藏、挪、分组）在 Core 的 HomeLayout，画在 HomePanel、设置 › 通用 › 托盘。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class HomeTiles
{
    /// <summary>不是全局动作的几项（有才出现，不让藏、不进常用）的编号打头：钉图那两项（mac MenuExtra pinsToggle / pinsClose）、停止粘贴队列。</summary>
    public const string ExtraPrefix = "extra:";
    public const string PinsToggle = ExtraPrefix + "pins-toggle";
    public const string PinsClose = ExtraPrefix + "pins-close";

    /// <summary>停止粘贴队列（PLAN-v40 R201，mac extra.stop-paste-queue）：排着时接在文字与搜索那一组末尾。</summary>
    public const string StopPasteQueue = ExtraPrefix + "stop-paste-queue";

    /// <summary>这一版有这个动作（表里先写上的、还没并进来的批次的动作没有）。</summary>
    public static bool Known(string action) => SettingsDefaults.Find(action) is not null;

    /// <summary>这个动作此刻用得上：这一版有、它归的功能开着（打开主界面一直在）。</summary>
    public static bool IsOn(string action) => Known(action) && Features.IsOnFor(action);

    /// <summary>动作归哪个功能（节名换成功能名时用）；打开主界面、这一版没有的动作不归哪个。</summary>
    public static string? FeatureOf(string action)
        => action == HotKeyActions.Home || !Known(action) ? null : Features.Title(Features.ForHotKey(action));

    /// <summary>此刻的分节（托盘菜单；主界面照它的先后）：关着的功能不在。</summary>
    public static List<ActionSection> Visible() => ActionSections.Visible(IsOn, FeatureOf);

    /// <summary>照 设置 › 通用 › 托盘 怎么排（常用、先后、藏掉的、分不分组；mac Home.Layout.stored）。</summary>
    public static HomeArrangement Arrangement()
    {
        var settings = SettingsService.Current;
        return HomeArrangement.Parse(settings.HomeFavorites, settings.HomeOrder, settings.HomeHidden, settings.HomeGrouped);
    }

    /// <summary>
    /// 主界面排之前的全部（mac Home.sections 里 arranged 之前那一段）：不放的动作去掉、关着的功能不在，暂停 / 继续录制只在录着时列；
    /// 钉图两项、停止粘贴队列接在后面（落在截图与录制那一组末尾），放上来的命令在最后。fresh：这次要标「新」的。
    /// </summary>
    public static List<HomeTile> Tiles(IReadOnlyList<WhatsNewEntry>? fresh = null)
    {
        var actions = Visible().SelectMany(section => section.Actions).ToList();
        var recording = RecordingHost.IsRecording || (AudioHost.IsRecording && !AudioHost.IsArmed);
        var tiles = actions.Where(action => !HomeLayout.Unlisted.Contains(action) && HomeLayout.Lists(action, recording))
            .Select(action => Tile(action, live: true) with { IsNew = fresh is not null && WhatsNew.MarksAction(action, fresh) })
            .ToList();
        // 有才出现的几项都归截图与录制（mac Home.families 的 .extra）
        var group = GroupOf(HotKeyActions.Screenshot);
        // 有钉图（截图关着就没有）：藏起 / 显示跟着钉图变（PinHost.Changed）
        if (actions.Contains(HotKeyActions.Screenshot) && PinHost.Count > 0)
        {
            tiles.Add(new HomeTile(PinsToggle, PinHost.AllHidden ? T("显示全部钉图") : T("隐藏全部钉图"), Glyphs.Pin, "capture") { Group = group });
            tiles.Add(new HomeTile(PinsClose, T("关闭全部钉图"), Glyphs.Unpin, "capture") { Group = group });
        }

        // 排着粘贴队列：主界面不摆「粘贴下一条」（HomeLayout.Unlisted）；开始 / 停了面板跟着重排（PasteQueueHost.Changed）
        if (actions.Contains(HotKeyActions.Clipboard) && PasteQueueHost.IsActive)
        {
            tiles.Add(new HomeTile(StopPasteQueue, T("停止粘贴队列"), Glyphs.Stop, "clipboard") { Group = group });
        }

        tiles.AddRange(CommandTiles(runnableOnly: true));
        return tiles;
    }

    /// <summary>
    /// 主界面一个都没有（全藏了，或者功能全关了、插件一个没添加、也没放命令，mac homeIsEmpty）：左键点托盘图标改弹菜单，不开一块只剩底栏的
    /// 空面板。快捷键、启动器、再打开一次照旧开主界面：那是专门要它。
    /// </summary>
    public static bool IsEmpty => HomeLayout.Arranged(Tiles(), Arrangement()).Count == 0;

    /// <summary>设置里列的（mac Home.catalog）：关着的功能、没添加的插件也列（设置里灰着）；放上来的命令只要命令表里有就列；不列钉图。</summary>
    public static List<HomeTile> Catalog()
        => ActionSections.Visible(Known, FeatureOf).SelectMany(section => section.Actions)
            .Where(action => !HomeLayout.Unlisted.Contains(action))
            .Select(action => Tile(action, live: false))
            .Concat(CommandTiles(runnableOnly: false))
            .ToList();

    /// <summary>放进 / 移出常用（主界面右键、设置里的图钉，mac Home.setFavorite）：放进去的顺带不再藏着；放不下时什么都不做。</summary>
    public static void SetFavorite(string action, bool on)
    {
        var layout = Arrangement();
        if (HomeLayout.Favoriting(action, on, layout.Favorites, IsOn) is not { } favorites)
        {
            return;
        }

        var settings = SettingsService.Current;
        settings.HomeFavorites = string.Join("\n", favorites);
        settings.HomeHidden = HomeLayout.HiddenText(HomeLayout.Hiding(layout.Hidden, action, false));
        SettingsService.Save();
        Log.Info($"home.favorite {action} on={on}");
    }

    /// <summary>动作归主界面的哪一组。</summary>
    private static string GroupOf(string action) => HomeLayout.GroupOf(action == HotKeyActions.Home ? null : Features.Key(Features.ForHotKey(action)));

    /// <summary>一个：名字同快捷键页（录着时「停止录屏」这些跟着变，live）、符号和家族色同快捷键页、右边写它此刻生效的快捷键。</summary>
    private static HomeTile Tile(string action, bool live)
    {
        var title = action switch
        {
            HotKeyActions.Record when live && RecordingHost.IsRecording => T("停止录屏"),
            HotKeyActions.Audio when live && AudioHost.IsRecording => T("停止录音"),
            HotKeyActions.KeepAwake => live && KeepAwakeHost.HasSession ? T("停止保持唤醒") : T("保持唤醒"),
            // 录着时跟着暂停没暂停换名字（同启动器那一行）
            HotKeyActions.RecordPause when live => (RecordingHost.IsRecording ? RecordingHost.IsPaused : AudioHost.IsPaused) ? T("继续录制") : T("暂停录制"),
            // 动作名存中文（快捷键页、托盘同一份），显示时翻（同 A 的托盘菜单）；「截图」用 mac 的显式键 Take Screenshot
            HotKeyActions.Screenshot => L10n.Id("action.screenshot", SettingsDefaults.Find(action)?.DisplayName ?? "截图"),
            // 「片段」这个种类的英文是单数，这一格是功能名（同托盘）
            HotKeyActions.Snippets => L10n.Id("settings.page.snippets", "片段"),
            _ => T(SettingsDefaults.Find(action)?.DisplayName ?? action),
        };
        var key = live && ShellRuntime.Instance?.HotKeys.ShortcutFor(action) is { Length: > 0 } shortcut ? shortcut : null;
        return new HomeTile(action, title, SettingsWindow.HotKeyGlyph(action), SettingsWindow.HotKeyFamily(action), key)
        {
            Group = GroupOf(action),
            // 「划词翻译并替换」英文全称折两行也放不下：写短说法（mac Home.shortTitle），悬停提示、读屏照旧全称
            ShortTitle = action == HotKeyActions.TranslateReplace ? L10n.Id("home.translateReplace", "划词翻译并替换") : null,
        };
    }

    /// <summary>
    /// 放到主界面的启动器命令（PLAN-v29 M2，mac homeCommandTiles）：名字同 设置 › 启动器 › 命令和别名 那张表，色块是命令的家族色，
    /// 快捷键是给它设的那个。runnableOnly：只要这一刻按得动的（启动器开着、那条开着、脚本这台电脑上有，LauncherCommandKeys.CanRun）——
    /// 删了的、关了的命令格子自己不出现。
    /// </summary>
    public static List<HomeTile> CommandTiles(bool runnableOnly)
    {
        var ids = HomeLayout.PinnedCommands(SettingsService.Current.HomeCommands);
        if (ids.Count == 0 || (runnableOnly && !Features.IsOn(Feature.Launcher)))
        {
            return new List<HomeTile>();
        }

        // 放了自己的脚本、脚本还没读过（启动器还没打开过）：在后台读，读完下次打开主界面就有（同 mac）
        if (!ScriptLibrary.IsLoaded && ids.Any(id => id.StartsWith("script:", StringComparison.Ordinal)))
        {
            ScriptLibrary.Refresh();
        }

        var rows = new Dictionary<string, LauncherBuiltIn>(StringComparer.Ordinal);
        foreach (var row in LauncherCommandKeys.Rows)
        {
            rows.TryAdd(row.Id, row);
        }

        var keys = SettingsService.Current.LauncherCommandHotKeys;
        var tiles = new List<HomeTile>();
        foreach (var id in ids)
        {
            if (!rows.TryGetValue(id, out var row) || (runnableOnly && !LauncherCommandKeys.CanRun(id)))
            {
                continue;
            }

            var key = runnableOnly && keys is not null && keys.TryGetValue(id, out var text) && text.Length > 0 ? text : null;
            // 关键词命令、系统命令的名字存中文、显示时翻；脚本的标题是脚本自己的（自带的已经按界面语言给了），原样
            var title = id.StartsWith("script:", StringComparison.Ordinal) ? row.Title : T(row.Title);
            tiles.Add(new HomeTile(id, title, CommandGlyph(row), "command", key));
        }

        return tiles;
    }

    /// <summary>命令格子的符号：表里自己带的（系统命令、脚本）；关键词命令在表里没有，用启动器里它那一行的符号。</summary>
    private static string CommandGlyph(LauncherBuiltIn row) => row.Glyph.Length > 0
        ? row.Glyph
        : row.Id switch
        {
            "builtin:port" => Glyphs.Port,
            "builtin:ip" => Glyphs.Globe,
            "builtin:kill" => Glyphs.Stop,
            "builtin:quit" => Glyphs.Close,
            "builtin:hide" => Glyphs.Minimize,
            "builtin:forcequit" => Glyphs.Error,
            "builtin:open" or "builtin:find" => Glyphs.Search,
            "builtin:cb" => FeatureIcons.Clipboard,
            "builtin:fy" => FeatureIcons.Translate,
            "builtin:reminder" => FeatureIcons.Reminders,
            "builtin:currency" => Glyphs.Calculator,
            _ => Glyphs.Command,
        };
}
