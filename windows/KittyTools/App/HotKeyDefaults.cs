// 热键的默认表和 action 名字。设置里只存覆盖过的项，缺的用默认值补上。
using KittyTools.Core;

namespace KittyTools.Infrastructure;

internal static class HotKeyActions
{
    public const string Clipboard = "clipboard";
    public const string Launcher = "launcher";
    public const string SelectionTranslate = "selectionTranslate";
    public const string InputTranslate = "inputTranslate";
    public const string ScreenshotTranslate = "screenshotTranslate";
    public const string Screenshot = "screenshot";
    public const string ScreenshotLast = "screenshotLast";
    public const string Record = "record";
    public const string Ocr = "ocr";

    /// <summary>截图历史（PLAN-v8），默认不设键。</summary>
    public const string ShotHistory = "shotHistory";

    /// <summary>划词翻译并替换（不开浮窗，PLAN-v9-translate F7），默认不设键；名字同 mac。</summary>
    public const string TranslateReplace = "translateReplace";

    /// <summary>录音（PLAN-v9 F2），默认不设键；录着时按是停止，待录时按是开始（同 mac audioRecord）。</summary>
    public const string Audio = "audioRecord";

    /// <summary>钉住剪贴板里的图或文字（PLAN-v9 F3；PLAN-v65 照 mac 又改了名、id 不变），默认不设键（同 mac pinClipboard）。</summary>
    public const string PinClipboard = "pinClipboard";

    /// <summary>打开主界面（PLAN-v10 §5），默认不设键、不归哪个功能（同 mac home）；托盘菜单里不放。</summary>
    public const string Home = "home";

    /// <summary>状态屏（PLAN-v12 N5），默认不设键（同 mac statusScreen）：先出选状态的面板，设置里开了就直接进排在最前面的。</summary>
    public const string StatusScreen = "statusScreen";

    /// <summary>新建提醒（PLAN-v12 N6），默认不设键（同 mac reminderNew）：打开启动器填好「提醒 」，启动器关着时打开 设置 › 提醒。</summary>
    public const string ReminderNew = "reminderNew";

    /// <summary>便签（PLAN-v13，名字同 mac）：快速记一条默认 Alt+N（mac ⌥N）；新建便签、全部便签不设默认键。</summary>
    public const string NoteCapture = "noteCapture";

    public const string NoteNew = "noteNew";

    public const string NoteAll = "noteAll";

    /// <summary>保持唤醒（插件，PLAN-v20 K1）：按一下开无限期、再按停；不设默认键（同 mac）。</summary>
    public const string KeepAwake = "keepAwake";

    /// <summary>延时截图（PLAN-v26 S2，同 mac 名字）：倒数几秒再进框选；不设默认键。</summary>
    public const string DelayedScreenshot = "delayedScreenshot";

    /// <summary>长截图、取色（PLAN-v63，同 mac 名字）：不用先开截图再按 S / C；都不设默认键。</summary>
    public const string ScrollScreenshot = "scrollScreenshot";

    public const string PickColor = "pickColor";

    /// <summary>暂停 / 继续录制（PLAN-v26 V2，同 mac 名字）：录屏、录音都认；不设默认键。</summary>
    public const string RecordPause = "recordPause";

    /// <summary>屏幕边缘的便签（PLAN-v26 N5，同 mac 名字）：叫出那一列，↑↓ 选、Enter 打开、Esc 收回；不设默认键。</summary>
    public const string NoteDeck = "noteDeck";

    /// <summary>片段（PLAN-v29 C1，同 mac 名字）：呼出剪贴板面板停在片段，开着时再按收起；不设默认键。</summary>
    public const string Snippets = "snippets";

    /// <summary>记下选中的字（PLAN-v29 N1，同 mac noteFromSelection）：选中一段字按一下，记成一条便签；不设默认键。</summary>
    public const string NoteFromSelection = "noteFromSelection";

    /// <summary>晾衣绳（PLAN-v35 D4，同 mac clothesline）：出来 / 收起；主入口是鼠标停到屏幕最上沿，不设默认键。</summary>
    public const string Clothesline = "clothesline";
    /// <summary>显示 App 快捷键（插件，PLAN-v32，同 mac appShortcuts）：直接打开成留住的样子、开着时再按收起；不设默认键。</summary>
    public const string AppShortcuts = "appShortcuts";

    /// <summary>
    /// 粘贴下一条（PLAN-v40 R201，同 mac pasteNext）：剪贴板 Ctrl+K「排成队列」之后粘下一条；不设默认键——按 Ctrl+V 就会自动换下一条，
    /// 听不到 Ctrl+V 时才用得着。
    /// </summary>
    public const string PasteNext = "pasteNext";

    /// <summary>
    /// 窗口切换器（插件，PLAN-v55，同 mac windowSwitcher / windowSwitcherApp）：所有窗口默认 Alt+`、只看当前程序默认 Ctrl+Alt+`（mac 是 ⌥Tab、⌥`；
    /// Alt+Tab 是系统的，要换掉它另有开关）。窗口布局的十九个动作名在 Core WindowLayoutActions。
    /// </summary>
    public const string WindowSwitcher = "windowSwitcher";

    public const string WindowSwitcherApp = "windowSwitcherApp";

    /// <summary>只列这块屏幕上的窗口（PLAN-v76 R544，同 mac windowSwitcherScreen）：不设默认键。</summary>
    public const string WindowSwitcherScreen = "windowSwitcherScreen";

    /// <summary>打开刘海岛（插件，PLAN-v61，同 mac island）：打开那一张、拿着键盘，再按收起；不设默认键。</summary>
    public const string Island = "island";

    /// <summary>隐藏 / 显示全部钉图、关闭全部钉图（PLAN-v65，同 mac pinsToggle / pinsClose）：默认不设键——「关闭全部」会关东西，要的人自己设。</summary>
    public const string PinsToggle = "pinsToggle";

    public const string PinsClose = "pinsClose";
}

internal sealed record HotKeyDefault(
    string Action,
    string DisplayName,
    HotKeyModifiers Modifiers,
    uint VirtualKey);

internal static class SettingsDefaults
{
    // 和 mac 一样都是单 Alt（2026-11-18 用户「快捷键和 macos 保持一致」）：划词 Alt+D（会盖掉浏览器、资源管理器的「跳到地址栏」）、
    // 截图 Alt+A（和微信截图的默认键撞，谁先启动谁拿到）、截取上次区域 Alt+X，用户知道这两个代价后定的。
    // 装过旧版的电脑在设置加载时换一次（Core 的 HotKeyDefaultsMigration，Settings.Version 3）。
    public static readonly HotKeyDefault[] DefaultHotKeys = new HotKeyDefault[]
    {
        new(HotKeyActions.Clipboard, "剪贴板历史", HotKeyModifiers.Alt, (uint)'C'),
        new(HotKeyActions.Launcher, "启动器", HotKeyModifiers.Alt, 0x20),
        new(HotKeyActions.SelectionTranslate, "划词翻译", HotKeyModifiers.Alt, (uint)'D'),
        new(HotKeyActions.InputTranslate, "输入翻译", HotKeyModifiers.Alt, (uint)'T'),
        new(HotKeyActions.ScreenshotTranslate, "截图翻译", HotKeyModifiers.Alt, (uint)'S'),
        new(HotKeyActions.Screenshot, "截图", HotKeyModifiers.Alt, (uint)'A'),
        new(HotKeyActions.ScreenshotLast, "截取上次区域", HotKeyModifiers.Alt, (uint)'X'),
        new(HotKeyActions.Record, "录屏", HotKeyModifiers.Alt, (uint)'R'),
        new(HotKeyActions.Ocr, "识字", HotKeyModifiers.Alt, (uint)'O'),
        // 新动作只加在最后（快捷键页和速查表按这张表的顺序排）。
        new(HotKeyActions.ShotHistory, "截图历史", HotKeyModifiers.None, 0),
        new(HotKeyActions.TranslateReplace, "划词翻译并替换", HotKeyModifiers.None, 0),
        new(HotKeyActions.Audio, "录音", HotKeyModifiers.None, 0),
        new(HotKeyActions.PinClipboard, "钉住剪贴板里的图或文字", HotKeyModifiers.None, 0),
        new(HotKeyActions.Home, "打开主界面", HotKeyModifiers.None, 0),
        new(HotKeyActions.StatusScreen, "状态屏", HotKeyModifiers.None, 0),
        new(HotKeyActions.ReminderNew, "新建提醒", HotKeyModifiers.None, 0),
        new(HotKeyActions.NoteCapture, "快速记一条", HotKeyModifiers.Alt, (uint)'N'),
        new(HotKeyActions.NoteNew, "新建便签", HotKeyModifiers.None, 0),
        new(HotKeyActions.NoteAll, "全部便签", HotKeyModifiers.None, 0),
        new(HotKeyActions.KeepAwake, "保持唤醒（再按一次停止）", HotKeyModifiers.None, 0),
        new(HotKeyActions.DelayedScreenshot, "延时截图", HotKeyModifiers.None, 0),
        new(HotKeyActions.ScrollScreenshot, "长截图", HotKeyModifiers.None, 0),
        new(HotKeyActions.PickColor, "取色", HotKeyModifiers.None, 0),
        new(HotKeyActions.RecordPause, "暂停 / 继续录制", HotKeyModifiers.None, 0),
        new(HotKeyActions.NoteDeck, "屏幕边缘的便签", HotKeyModifiers.None, 0),
        new(HotKeyActions.Snippets, "片段", HotKeyModifiers.None, 0),
        new(HotKeyActions.NoteFromSelection, "记下选中的字", HotKeyModifiers.None, 0),
        new(HotKeyActions.Clothesline, "晾衣绳", HotKeyModifiers.None, 0),
        new(HotKeyActions.AppShortcuts, "显示 App 快捷键", HotKeyModifiers.None, 0),
        new(HotKeyActions.PasteNext, "粘贴下一条", HotKeyModifiers.None, 0),
        // 0xC0 = VK_OEM_3：美式键盘上数字 1 左边那颗，别的键盘布局上是别的键
        new(HotKeyActions.WindowSwitcher, "切换窗口", HotKeyModifiers.Alt, 0xC0),
        new(HotKeyActions.WindowSwitcherApp, "切换当前程序的窗口", HotKeyModifiers.Control | HotKeyModifiers.Alt, 0xC0),
    }.Concat(WindowLayoutActions.All.Select(item => new HotKeyDefault(item.Action, item.Title, item.Modifiers, item.VirtualKey)))
        .Append(new(HotKeyActions.Island, "打开刘海岛", HotKeyModifiers.None, 0))
        .Append(new(HotKeyActions.PinsToggle, "隐藏 / 显示全部钉图", HotKeyModifiers.None, 0))
        .Append(new(HotKeyActions.PinsClose, "关闭全部钉图", HotKeyModifiers.None, 0))
        .Append(new(HotKeyActions.WindowSwitcherScreen, "切换这块屏幕上的窗口", HotKeyModifiers.None, 0)).ToArray();

    public static void Apply(Settings settings)
    {
        foreach (var definition in DefaultHotKeys)
        {
            if (settings.HotKeys.All(h => h.Action != definition.Action))
            {
                settings.HotKeys.Add(new HotKeySetting
                {
                    Action = definition.Action,
                    Modifiers = (uint)definition.Modifiers,
                    VirtualKey = definition.VirtualKey,
                });
            }
        }

        settings.HotKeys.RemoveAll(h => DefaultHotKeys.All(d => d.Action != h.Action));
        // 翻译浮窗「跟随鼠标」旧版存 pointer，同 mac 改存 mouse（REVIEW R83）
        settings.TranslateWindowPosition = PanelPositions.Normalize(settings.TranslateWindowPosition);
        // 片段自己的「不展开」名单（PLAN-v30 §1）：没存过时照抄剪贴板「不记录」那张——0.5.0 之前展开借的就是它；新装两张是同一个默认
        settings.ClipboardSnippetExcluded ??= settings.ClipboardExcludedApps.ToList();
    }

    public static HotKeyDefault? Find(string action)
        => DefaultHotKeys.FirstOrDefault(d => d.Action == action);

    /// <summary>
    /// 快捷键页、速查表里这一行的名字（mac HotKeyAction.rowTitle，PLAN-v12 第 7 批）：状态屏的键照它实际做的事写——
    /// 默认「选一个状态进入」，设置 › 状态屏开了直接进入时「进入排在最前面的状态」；别的同 DisplayName。
    /// 这里是**中文原文**（PLAN-v37：侧栏搜索、速查表搜索拿它去认中文、当前语言和英文，C 的 L10n.SearchForms）；显示用 RowTitleShown。
    /// </summary>
    public static string RowTitle(string action)
        => action == HotKeyActions.StatusScreen
            ? SettingsService.Current.StatusScreenHotKeyEntersFirst ? "进入排在最前面的状态" : "选一个状态进入"
            : Find(action)?.DisplayName ?? action;

    /// <summary>
    /// 给人看的 RowTitle：按界面语言翻（PLAN-v37 B；DisplayName 表里存中文，「截图」「片段」用 mac 的显式键 Take Screenshot / Snippets，同托盘）。
    /// 快捷键页、速查表、撞键的橙字和提示都用它。
    /// </summary>
    public static string RowTitleShown(string action)
        => action == HotKeyActions.Screenshot ? Core.L10n.Id("action.screenshot", "截图")
            : action == HotKeyActions.Snippets ? Core.L10n.Id("settings.page.snippets", "片段")
            : T(RowTitle(action));

    public static HotKeyBinding BindingFor(Settings settings, string action)
    {
        var stored = settings.HotKeys.FirstOrDefault(h => h.Action == action);
        if (stored is not null)
        {
            return new HotKeyBinding(stored.VirtualKey, (HotKeyModifiers)stored.Modifiers);
        }

        var definition = Find(action);
        return definition is null
            ? default
            : new HotKeyBinding(definition.VirtualKey, definition.Modifiers);
    }

    /// <summary>
    /// 这个动作此刻真正用的键（PLAN-v55，mac HotKeyAction.resolve）：插件的默认键和别的动作、启动器命令设了的同一个组合时让给它们、当没设——
    /// 没添加的插件不挡别处录键（HotKeyConflicts.Counts），添加后不能反过来抢。注册、显示都用它；存、比、同步用 BindingFor。
    /// </summary>
    public static HotKeyBinding EffectiveBinding(Settings settings, string action)
    {
        var binding = BindingFor(settings, action);
        if (binding.VirtualKey == 0 || action == HotKeyActions.Home || !Features.IsPlugin(Features.ForHotKey(action)) ||
            Find(action) is not { } definition)
        {
            return binding;
        }

        var others = DefaultHotKeys.Where(other => other.Action != action).Select(other => BindingFor(settings, other.Action))
            .Concat(LauncherCommandKeys.Bindings().Select(command => command.Binding))
            .Select(other => new HotKeyChord(other.VirtualKey, other.Modifiers));
        return HotKeyConflicts.DefaultYields(
            new HotKeyChord(binding.VirtualKey, binding.Modifiers), new HotKeyChord(definition.VirtualKey, definition.Modifiers), others)
            ? default
            : binding;
    }

    public static void SetBinding(Settings settings, string action, HotKeyBinding binding)
    {
        var stored = settings.HotKeys.FirstOrDefault(h => h.Action == action);
        if (stored is null)
        {
            stored = new HotKeySetting { Action = action };
            settings.HotKeys.Add(stored);
        }

        stored.Modifiers = (uint)binding.Modifiers;
        stored.VirtualKey = binding.VirtualKey;
    }

    public static void ResetBinding(Settings settings, string action)
    {
        settings.HotKeys.RemoveAll(h => h.Action == action);
        SettingsDefaults.Apply(settings);
    }
}

internal readonly record struct HotKeyBinding(uint VirtualKey, HotKeyModifiers Modifiers);
