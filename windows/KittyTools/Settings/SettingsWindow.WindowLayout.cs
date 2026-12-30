// 设置 › 窗口布局（插件，PLAN-v55；照 mac Settings/WindowLayoutTab.swift，2acf3a92 / 97bc73f8）：一组「窗口布局」——「快捷键 ›」（十九个录制框
// 只在快捷键页那一节）、页脚说还能从哪儿摆；最后「关于这个插件」。没有别的设置（比例、间隙、重复按切换都不做，同 mac）。
// 「快捷键 ›」下面按情况多一行：别的摆窗口工具也在跑（橙字，不写名字）；放大镜开着、或者键盘布局用 AltGr 打字，有键让给了它们
// （mac 是让给旁白）。打开这一页、设置窗回到前台时看一次。Windows 不要授权，没有 mac 的「权限」组；挪不动管理员窗口在按的那一下说。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildWindowLayout()
    {
        SetPluginBack();
        AddHeader(PageHeader("windowLayout"));
        _content.Children.Add(SettingsUi.Section(T("窗口布局"), null,
            T("按快捷键把前台程序当前的窗口摆到半屏、四分之一、三分之一或三分之二，最大化、居中，或挪到上一块 / 下一块屏；摆的时候避开任务栏。「还原窗口」回到第一次摆之前的样子。以管理员身份运行的窗口挪不动。放大镜开着时，只带 Ctrl+Alt 的键让给放大镜（它的导航也用 Ctrl+Alt）。")));
        _content.Children.Add(Anchor("windowLayout.hotKeys", HotKeysLink(WindowLayoutActions.LeftHalf)));

        // 两句提醒都是「快捷键 ›」那个框里的一行正文（同 mac）
        var others = NoteRow(OtherManagerNote, Theme.Caution(), out _);
        var yields = NoteRow(string.Empty, Theme.SecondaryText(), out var yieldsText);
        _content.Children.Add(others);
        _content.Children.Add(yields);
        void Look()
        {
            others.Visibility = WindowLayoutHost.OtherManagerRunning() ? Visibility.Visible : Visibility.Collapsed;
            WindowLayoutHost.CheckYields();
            yieldsText.Text = WindowLayoutHost.MagnifierOn ? T("放大镜开着：只带 Ctrl+Alt 的键让给放大镜，带 Shift 的照常")
                : WindowLayoutHost.YieldsToAltGr ? T("装着的键盘布局里有用 AltGr 打字的：打得出字的那几个键让给它，快捷键页里能换一个组合")
                : string.Empty;
            yields.Visibility = yieldsText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        LookWhenActive(Look);
        _content.Children.Add(SettingsUi.Footnote(T("启动器里打「左半」「最大化」，托盘菜单和鼠标按键里也能摆")));
        AddPluginAbout(Feature.WindowLayout);
    }

    /// <summary>现在看一次，设置窗每次回到前台再看一次；换页时停（mac onSettingsBecameKey）。</summary>
    private void LookWhenActive(Action look)
    {
        void Came(object sender, WindowActivatedEventArgs args)
        {
            if (args.WindowActivationState != WindowActivationState.Deactivated)
            {
                look();
            }
        }

        look();
        Activated += Came;
        _pageStops.Add(() => Activated -= Came);
    }

    /// <summary>
    /// 快捷键页：放大镜开了、关了，换了键盘布局，窗口布局让路的那几行就地换下面的话（不整页重建，滚到哪、焦点都留着）；换页时停。
    /// </summary>
    private void FollowYields()
    {
        if (ShellRuntime.Instance?.HotKeys is not { } hotKeys)
        {
            return;
        }

        void Refresh()
        {
            foreach (var action in WindowLayoutActions.Ids)
            {
                if (action != _recordingAction &&
                    WindowLayoutActions.YieldsCtrlAlt(SettingsDefaults.EffectiveBinding(SettingsService.Current, action).Modifiers))
                {
                    SetHotKeyMessage(action, null);
                }
            }
        }

        Refresh();
        hotKeys.Reregistered += Refresh;
        _pageStops.Add(() => hotKeys.Reregistered -= Refresh);
    }

    /// <summary>
    /// 设置窗开着时：这一页上被别的程序占着的每两秒再试一次（人正在那个程序里改键，前台不一定换），注册上了就地去掉那几行的「被占用」；
    /// 换页时停。别处（前台一换）试成的也从这里跟上。
    /// </summary>
    private void FollowOccupied()
    {
        if (ShellRuntime.Instance?.HotKeys is not { } hotKeys)
        {
            return;
        }

        void Refresh()
        {
            foreach (var action in _page.FailedKeys.ToList())
            {
                if (action != _recordingAction && hotKeys.FailureFor(action) is null)
                {
                    _page.FailedKeys.Remove(action);
                    SetHotKeyMessage(action, null);
                }
            }
        }

        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2);
        timer.Tick += (_, _) =>
        {
            if (AppWindow.IsVisible)
            {
                hotKeys.RetryOccupied();
                // 录快捷键前后整个重新注册过的也在这里跟上（不报 Recovered）
                Refresh();
            }
        };
        Refresh();
        hotKeys.Recovered += Refresh;
        timer.Start();
        _pageStops.Add(() =>
        {
            timer.Stop();
            hotKeys.Recovered -= Refresh;
        });
    }

    /// <summary>框里一行正文字的提醒（设置页、介绍页）。</summary>
    private static Border NoteRow(string text, Brush color, out TextBlock label)
        => SettingsUi.Row(label = new TextBlock { Text = text, FontSize = 14, Foreground = color, TextWrapping = TextWrapping.Wrap });

    /// <summary>别的摆窗口工具也在跑（设置页、介绍页同一句，不写它的名字）。</summary>
    private static string OtherManagerNote => T("另一个摆窗口的工具也在运行，同样的快捷键会撞；在那边关掉或改掉这些键");
}
