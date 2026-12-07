// 设置 › 通用「语言」（PLAN-v37 A，照 mac GeneralTab.languageRow 4d426108）：跟随系统 / 简体中文 / English，存 Settings.InterfaceLanguage
// （这台电脑自己的，不导出、不同步）。界面语言启动时定下（App.StartLanguage → Core L10n.Start），改了要重新打开才生效：
// 选的和这次启动时的不一样、而且推出来的语言真的变了，行下面一句「重新打开 Kitty Tools 后换成新的语言」、右边「现在重新打开」。
// 语言名写它自己的文字（简体中文、English），不翻（mac TRANSLATION.md 四）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>下拉框的先后（同 mac InterfaceLanguage.allCases）。</summary>
    private static readonly string[] LanguageChoices = { L10n.FollowSystem, L10n.Chinese, L10n.English };

    /// <summary>这一行的设置项 id 和 mac 那一行标题的字串 id 正好同名：写一处，挂锚点和查英文两处用。</summary>
    private const string LanguageItem = "general.language";

    private void AddLanguageRow()
    {
        var settings = SettingsService.Current;
        var title = L10n.Id(LanguageItem, "语言");
        var relaunch = new Button { Content = T("现在重新打开"), VerticalAlignment = VerticalAlignment.Center };
        // 便签有没存上的改动时 Exit 会先问；选了取消就什么都不做（ShellRuntime.Exit 的 relaunch）
        relaunch.Click += (_, _) => ShellRuntime.Instance?.Exit(relaunch: true);
        var combo = SettingsUi.Combo(
            new[] { L10n.Id("language.system", "跟随系统"), "简体中文", "English" },
            Math.Max(0, Array.IndexOf(LanguageChoices, L10n.Normalize(settings.InterfaceLanguage))),
            _ => { },
            title);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(relaunch);
        controls.Children.Add(combo);
        var card = SettingsUi.Card(title, string.Empty, controls,
            info: T("跟随系统：Windows 的首选语言里英语排在中文前面就用英文，别的都用简体中文。"));
        Apply();
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0)
            {
                return;
            }

            settings.InterfaceLanguage = LanguageChoices[combo.SelectedIndex];
            SettingsService.Save();
            Log.Info($"settings.language {settings.InterfaceLanguage}");
            Apply();
        };
        _content.Children.Add(Anchor(LanguageItem, card));

        void Apply()
        {
            var needs = NeedsRelaunch(settings.InterfaceLanguage);
            relaunch.Visibility = needs ? Visibility.Visible : Visibility.Collapsed;
            SettingsUi.SetDescription(card, needs ? T("重新打开 Kitty Tools 后换成新的语言") : string.Empty);
        }
    }

    /// <summary>
    /// 要不要重新打开（mac InterfaceLanguage.needsRelaunch）：这次运行里改过（和启动时存的不一样），而且换成的语言和现在的不一样。
    /// 只看「改过没有」，不拿系统语言硬算——测试档用 KITTY_LANGUAGE 指定语言启动时，界面本来就和设置推出来的不一样。
    /// </summary>
    private static bool NeedsRelaunch(string stored)
    {
        var choice = L10n.Normalize(stored);
        return choice != SettingsService.LanguageAtLaunch &&
               L10n.Resolve(choice, SettingsService.SystemLanguages()) != L10n.IsEnglish;
    }
}
