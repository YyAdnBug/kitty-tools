// 全局动作的分节（PLAN-v29 M1 M4，照 mac Shell/HotKeyCenter.swift 的 HotKeyAction.sections / visibleSections）：主界面的格子、
// 托盘右键菜单按这一份分节、同名同序。编号是 Windows 的动作名（App/HotKeyDefaults.cs 的 HotKeyActions；mac 的 screenRecord、
// recognizeText、screenshotLastRegion 这里叫 record、ocr、screenshotLast），所以主界面那五个设置只在 Windows 之间同步。
// 表里先写上了这一版还没有的动作：片段 snippets（PLAN-v29 第 2 批，mac 的位置：剪贴板和启动器中间）、记下选中的字 noteFromSelection
// （第 8 批，mac 在便签那一节最后）。App 传进来的 isOn 对不认识的动作给 false，它们不出现；那两批并进来就落在这里写的位置。
// ponytail: 快捷键页（Settings/SettingsWindow.cs 的 VisibleHotKeySections）还是自己那一份同样的表，改分节时两处一起改；以后让它也读这里。
namespace KittyTools.Core;

/// <summary>一节：标题（节里有的功能关掉一部分时换成剩下的功能名；Visible 给出的是跟着界面语言的显示用的字）、动作（按表里的先后）。</summary>
public sealed record ActionSection(string Title, IReadOnlyList<string> Actions);

public static class ActionSections
{
    /// <summary>全部的节（快捷键页、托盘、主界面同名同序）。</summary>
    public static readonly IReadOnlyList<ActionSection> All = new ActionSection[]
    {
        // 粘贴下一条（PLAN-v40 R201，mac b6e5cc9a）紧跟剪贴板：托盘、启动器里只在排着粘贴队列时列
        new("剪贴板与启动器", new[] { "clipboard", "pasteNext", "snippets", "launcher" }),
        new("翻译", new[] { "selectionTranslate", "inputTranslate", "translateReplace", "screenshotTranslate" }),
        new("截图与录制", new[]
        {
            "screenshot", "screenshotLast", "delayedScreenshot", "scrollScreenshot", "ocr", "pickColor",
            "record", "audioRecord", "recordPause", "pinClipboard", "shotHistory",
            // 晾衣绳（PLAN-v35 D4）；隐藏 / 关闭全部钉图排在最后（PLAN-v65，同 mac）：托盘里只在有钉图时列，主界面由 HomeTiles 自己接
            "clothesline", "pinsToggle", "pinsClose",
        }),
        new("便签", new[] { "noteCapture", "noteNew", "noteAll", "noteDeck", "noteFromSelection" }),
        new("提醒", new[] { "reminderNew" }),
        new("状态屏", new[] { "statusScreen" }),
        // 窗口切换器（插件，PLAN-v55；mac「切换窗口」归程序坞预览，同一个位置）：托盘、启动器、主界面都不列（按住修饰键连按的东西，点开没有可松的键）
        new("窗口切换器", new[] { "windowSwitcher", "windowSwitcherApp", "windowSwitcherScreen" }),
        new("保持唤醒", new[] { "keepAwake" }),
        // App 快捷键（插件，PLAN-v32，同 mac：排在保持唤醒后面、主界面前面）
        new("App 快捷键", new[] { "appShortcuts" }),
        // 窗口布局（插件，PLAN-v55，同 mac）：托盘是一行子菜单，主界面不摆格子
        new("窗口布局", WindowLayoutActions.Ids),
        // 刘海岛（插件，PLAN-v61，同 mac）
        new("刘海岛", new[] { "island" }),
        new("主界面", new[] { "home" }),
    };

    /// <summary>
    /// 这一刻的节（mac visibleSections）：isOn 给 false 的动作去掉、空了的节去掉；featureOf 给动作归的功能名（null = 不归哪个功能，
    /// 或者这一版没有这个动作）。一节里的功能不止一个、只剩一个开着时节名换成它的名字（「截图」「录制」）；三个只剩两个时两个名字
    /// 连起来（「片段与启动器」）。
    /// </summary>
    public static List<ActionSection> Visible(Func<string, bool> isOn, Func<string, string?> featureOf)
    {
        var result = new List<ActionSection>();
        foreach (var section in All)
        {
            var actions = section.Actions.Where(isOn).ToList();
            if (actions.Count == 0)
            {
                continue;
            }

            var owners = Owners(section.Actions, featureOf);
            var left = Owners(actions, featureOf);
            // 给出去的是显示用的字（PLAN-v37）：功能名 featureOf 已经翻过，表里的节名在这里翻；All 里的中文节名不给别处当键
            var title = owners.Count > 1 && left.Count == 1
                ? left[0]
                : owners.Count > 2 && left.Count == 2
                    ? T("{0}与{1}", left[0], left[1])
                    : T(section.Title);
            result.Add(new ActionSection(title, actions));
        }

        return result;
    }

    /// <summary>
    /// 这个动作所在那一节（没去掉关着的功能之前）打头的动作（mac HotKeyAction.sectionLead，PLAN-v48）：那一节算功能的还是插件的、快捷键页归哪一类
    /// 都看它，不看这会儿剩下的第一项——片段是插件，剪贴板关着时「片段与启动器」那一节打头的成了片段。没归进哪一节的是它自己。
    /// </summary>
    public static string Lead(string action) => All.FirstOrDefault(section => section.Actions.Contains(action))?.Actions[0] ?? action;

    /// <summary>这几个动作归的功能：按出现的先后、不重复。</summary>
    private static List<string> Owners(IEnumerable<string> actions, Func<string, string?> featureOf)
        => actions.Select(featureOf).OfType<string>().Distinct().ToList();
}
