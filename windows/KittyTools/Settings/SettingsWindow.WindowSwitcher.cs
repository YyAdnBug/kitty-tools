// 设置 › 窗口切换器（插件，PLAN-v55；照 mac Settings/DockPreviewTab.swift「切换窗口」那一组 + WindowSwitcherPage.swift，f50c5fbe）。
// 页上一组「切换窗口」：两行录制框（同快捷键页那一节，就地录）、「换掉系统的 Alt+Tab」、「外观与窗口 ›」（行尾写现在的样子），页脚说面板里的键；
// 最后「关于这个插件」。推进去的子页三组：外观（样式整行大卡、合成一格、大小、显示在、预览、松开后、排序）、列哪些窗口（别的桌面、别的屏幕、
// 最小化的）、不列这些程序。mac 已经删掉界面的「更多」三项（卡片标题、角标、出现前等多久）和「没有窗口的 App」不做。
// 切换器每次打开读一次设置，改了不用通知谁；换掉 Alt+Tab 存盘后 ShellRuntime 当场装上 / 摘掉键盘钩子。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildWindowSwitcher()
    {
        if (_subpage == "windows")
        {
            BuildSwitcherWindows();
            return;
        }

        SetPluginBack();
        AddHeader(PageHeader("windowSwitcher"));
        var settings = SettingsService.Current;
        _content.Children.Add(Anchor("windowSwitcher.hotKeys", (FrameworkElement)SettingsUi.Section(T("切换窗口"))));
        foreach (var action in new[] { HotKeyActions.WindowSwitcher, HotKeyActions.WindowSwitcherApp })
        {
            if (SettingsDefaults.Find(action) is { } definition)
            {
                _content.Children.Add(HotKeyRow(definition));
            }
        }

        Anchor("windowSwitcher.altTab", AddToggle(T("换掉系统的 Alt+Tab"), T("Alt+Tab 也打开这个切换器；退出 Kitty Tools 时还给系统"),
            settings.SwitcherReplacesAltTab,
            isOn =>
            {
                settings.SwitcherReplacesAltTab = isOn;
                SettingsService.Save();
            },
            T("前台是以管理员身份运行的程序、或者正在玩全屏游戏时，Alt+Tab 还是系统的。")));
        AddSubpageRow(T("外观与窗口"), string.Empty, () => OpenSubpage("windowSwitcher", "windows"), new SettingsSummary.RowValue(SwitcherStatus()));
        _content.Children.Add(SettingsUi.Footnote(T("按住修饰键连按，挑一扇窗口，松开就切过去。W 关掉、M 最小化、Q 关掉这个程序的全部窗口、H 最小化或还原它们、F 最大化、1–9 直接切到第几张、/ 搜索，Esc 不切。")));
        AddPluginAbout(Feature.WindowSwitcher);
    }

    /// <summary>设置 › 窗口切换器 › 外观与窗口（mac WindowSwitcherPage）。</summary>
    private void BuildSwitcherWindows()
    {
        var settings = SettingsService.Current;
        var now = settings.SwitcherChoices();
        AddSubpageHeader("windowSwitcher", "windows", SwitcherStatus());

        // 一排缩略图 = 一个存成字的选项：captions、names 按枚举的先后
        void Pictures<TChoice>(string id, string title, string[] captions, string[] names, Func<TChoice, FrameworkElement> draw, TChoice selected,
            Action<string> store, bool fill = false)
            where TChoice : struct, Enum
        {
            var values = Enum.GetValues<TChoice>();
            Anchor(id, AddCard(Thumbnails.Row(title, index => captions[index], null, names, index => draw(values[index]), Array.IndexOf(values, selected),
                index =>
                {
                    store(SwitcherOptions.Key(values[index]));
                    SettingsService.Save();
                }, fill: fill)));
        }

        // 样式、大小换了，页头那一句跟着换
        void Retitle()
        {
            _pinned.Children.Clear();
            AddSubpageHeader("windowSwitcher", "windows", SwitcherStatus());
        }

        _content.Children.Add(SettingsUi.Section(T("外观")));
        // 「合成一格」只在图标样式时有
        Border? merges = null;
        void ShowMerges()
        {
            if (merges is not null)
            {
                merges.Visibility = settings.SwitcherChoices().Look == SwitcherLook.Icons ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        Pictures("windowSwitcher.look", T("样式"), new[] { T("每扇窗口一张缩略图"), T("一排大图标，标题写在最下面"), T("一行一扇，标题看得最全") },
            LookNames(), SwitcherSketch.Look, now.Look,
            value =>
            {
                settings.SwitcherLook = value;
                ShowMerges();
                Retitle();
            }, fill: true);
        merges = Anchor("windowSwitcher.merges", AddToggle(T("同一个程序合成一格"), T("按 ↓ 在它的窗口里挑"), settings.SwitcherMerges,
            isOn =>
            {
                settings.SwitcherMerges = isOn;
                SettingsService.Save();
            }));
        ShowMerges();
        Pictures("windowSwitcher.size", T("大小"), new[] { T("窗口多时自动变小"), T("一排放得下更多"), T("缩略图看得清，也不占地方"), T("缩略图最大") },
            new[] { T("自动"), T("小"), T("中"), T("大") }, SwitcherSketch.Size, now.Size,
            value =>
            {
                settings.SwitcherSize = value;
                Retitle();
            });
        Pictures("windowSwitcher.screen", T("显示在"), new[] { T("鼠标所在的屏幕"), T("前台窗口所在的屏幕"), T("系统设置里设成主显示器的那块") },
            new[] { T("鼠标所在"), T("前台窗口"), T("主屏幕") }, SwitcherSketch.Screen, now.Screen, value => settings.SwitcherScreen = value);
        Anchor("windowSwitcher.preview", AddToggle(T("预览所选窗口"), T("选中的那扇在原来的位置盖一层图"), settings.SwitcherPreview,
            isOn =>
            {
                settings.SwitcherPreview = isOn;
                SettingsService.Save();
            }));
        Pictures("windowSwitcher.release", T("松开修饰键后"), new[] { T("切到选中的窗口"), T("按 Enter 或点一张才切过去") },
            new[] { T("切过去"), T("保持开着") }, SwitcherSketch.Release, now.Release, value => settings.SwitcherRelease = value);
        Border? order = null;
        string OrderNote(SwitcherOrder value) => value == SwitcherOrder.App ? T("同一个程序的窗口挨在一起") : string.Empty;
        order = Anchor("windowSwitcher.order", AddCombo(T("排序"), OrderNote(now.Order), new[] { T("最近用过"), T("按程序分组") }, (int)now.Order,
            index =>
            {
                settings.SwitcherOrder = SwitcherOptions.Key((SwitcherOrder)index);
                SettingsService.Save();
                if (order is not null)
                {
                    SettingsUi.SetDescription(order, OrderNote((SwitcherOrder)index));
                }
            }));

        _content.Children.Add(SettingsUi.Section(T("列哪些窗口")));
        Anchor("windowSwitcher.spaces", AddToggle(T("别的桌面上的"), string.Empty, settings.SwitcherSpaces,
            isOn =>
            {
                settings.SwitcherSpaces = isOn;
                SettingsService.Save();
            }));
        Border? screens = null;
        string ScreensNote(bool on) => on ? string.Empty : T("只列切换器所在那块屏幕上的");
        screens = Anchor("windowSwitcher.screens", AddToggle(T("别的屏幕上的"), ScreensNote(settings.SwitcherScreens), settings.SwitcherScreens,
            isOn =>
            {
                settings.SwitcherScreens = isOn;
                SettingsService.Save();
                if (screens is not null)
                {
                    SettingsUi.SetDescription(screens, ScreensNote(isOn));
                }
            }));
        Pictures("windowSwitcher.tucked", T("最小化的"), new[] { T("和别的窗口一样按顺序列"), T("淡一点，排在最后面"), T("切换器里看不到它们") },
            new[] { T("列出来"), T("排在最后"), T("不列") }, SwitcherSketch.Tucked, now.Tucked, value => settings.SwitcherTucked = value);

        _content.Children.Add(Anchor("windowSwitcher.excluded", (FrameworkElement)SettingsUi.Section(T("不列这些程序"))));
        BuildExcludedApps(settings.SwitcherExcludedApps, "windowSwitcher", T("没有不列的程序"));
        _content.Children.Add(SettingsUi.Footnote(T("比如虚拟机、远程桌面：它们的窗口不出现在切换器里。")));
    }

    private static string[] LookNames() => new[] { T("缩略图"), T("程序图标"), T("标题列表") };

    /// <summary>页头那一句、推进行的行尾：「缩略图 · 自动大小」。</summary>
    private static string SwitcherStatus()
    {
        var now = SettingsService.Current.SwitcherChoices();
        var size = new[] { T("自动大小"), T("小"), T("中"), T("大") }[(int)now.Size];
        return $"{LookNames()[(int)now.Look]} · {size}";
    }
}
