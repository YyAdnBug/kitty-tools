// 设置 › 睡眠关蓝牙（插件，PLAN-v31，照 mac Settings/BluetoothSnoozeTab.swift）。从 设置 › 插件 推进来；顶上没有「启用」，页底「关于这个插件」（AddPluginAbout）。
// 「睡眠关蓝牙」一组：只在合上盖子时关（默认开）、醒来时重新打开蓝牙（默认开，只打开睡前自己关掉的）、上次关和开的时刻；
// 「权限」一组：Windows 上要的是 设置 › 隐私和安全性 › 无线电「允许应用控制设备无线电」（mac 是蓝牙授权）；没允许、这台电脑没找到蓝牙时
// 排到页面最上面、说清楚这个插件什么都不做（同 mac 插件页改版 C2：缺的授权在最上面）。行为在 BluetoothSnooze/。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.Devices.Radios;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private bool _bluetoothSnoozeHooked;

    private void BuildBluetoothSnooze()
    {
        SetPluginBack();
        AddHeader(PageHeader("bluetoothSnooze"));
        var settings = SettingsService.Current;
        if (!_bluetoothSnoozeHooked)
        {
            // 授权、找蓝牙的结果回来了：正看着这一页就重画「权限」那一组
            _bluetoothSnoozeHooked = true;
            BluetoothSnoozeHost.Changed += () => DispatcherQueue.TryEnqueue(() =>
            {
                if (_currentPage == "bluetoothSnooze" && _subpage is null)
                {
                    BuildPage("bluetoothSnooze");
                }
            });
        }

        var (permission, problem) = RadioPermission();
        if (problem)
        {
            AddRadioPermission(permission, problem);
        }

        var lidOnly = settings.BluetoothSnoozeLidOnly;
        _content.Children.Add(SettingsUi.Section(T("睡眠关蓝牙"), null, lidOnly
            ? T("电脑睡下去时关掉蓝牙：放进包里不会被蓝牙鼠标、键盘弄醒，睡着的电脑也不会抢走手机连着的耳机。接着外接显示器时不关；关机不管。开着盖子先睡着、之后才合上的那一次不关。醒来后，蓝牙键盘、鼠标自己连回来，要几秒到几十秒；耳机、音箱连不连由系统决定，Kitty Tools 不去连。")
            : T("电脑睡下去时关掉蓝牙：放进包里不会被蓝牙鼠标、键盘弄醒，睡着的电脑也不会抢走手机连着的耳机。接着外接显示器时不关；关机不管。醒来后，蓝牙键盘、鼠标自己连回来，要几秒到几十秒；耳机、音箱连不连由系统决定，Kitty Tools 不去连。")));
        Anchor("bluetoothSnooze.lidOnly", AddToggle(T("只在合上盖子时关"),
            lidOnly ? T("开着盖子睡着时不关，蓝牙键盘鼠标照样能叫醒电脑") : T("每次睡眠都关：开着盖子时只能用电脑自己的键盘、触控板叫醒它"),
            lidOnly, isOn =>
            {
                settings.BluetoothSnoozeLidOnly = isOn;
                SettingsService.Save();
                BuildPage("bluetoothSnooze");
            }));
        Anchor("bluetoothSnooze.reopen", AddToggle(T("醒来时重新打开蓝牙"), T("只打开睡前由 Kitty Tools 关掉的；本来就关着的不会被打开"),
            settings.BluetoothSnoozeReopen, isOn =>
            {
                settings.BluetoothSnoozeReopen = isOn;
                SettingsService.Save();
            }));
        DateTime? Local(double seconds) => seconds > 0 ? DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000)).LocalDateTime : null;
        // 「上次」：值写在右边（mac LabeledContent("上次", value:)）
        var history = BluetoothSnoozeRules.History(
            settings.BluetoothSnoozeHeld, settings.BluetoothSnoozeReopen, Local(settings.BluetoothSnoozeOffAt), Local(settings.BluetoothSnoozeOnAt));
        var last = SettingsUi.Card(T("上次"), string.Empty,
            new TextBlock { Text = history, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        AutomationProperties.SetName(last, T("{0}，{1}", T("上次"), history));
        _content.Children.Add(last);

        if (!problem)
        {
            AddRadioPermission(permission, problem);
        }

        AddPluginAbout(Feature.BluetoothSnooze);
    }

    /// <summary>「权限」那一行是不是缺着（缺着的排到页面最上面）：没允许控制无线电、这台电脑没找到蓝牙。</summary>
    private static (string Text, bool Problem) RadioPermission() => (BluetoothSnoozeHost.HasBluetooth, BluetoothSnoozeHost.Access) switch
    {
        (false, _) => (T("这台电脑上没找到蓝牙：这个插件什么都不做"), true),
        (_, RadioAccessStatus.Allowed) => (string.Empty, false),
        (_, null) => (T("正在检查…"), false),
        _ => (T("没允许 Kitty Tools 控制无线电：这个插件什么都不做。打开 设置 › 隐私和安全性 › 无线电 里的「允许应用控制设备无线电」"), true),
    };

    /// <summary>
    /// 「权限」那一行（mac PluginPermissionRow）：24 的色块 + 授权的名字 + 这个插件为什么要它，右边是状态——允许了一个绿勾，
    /// 没允许是「去授权」+ 橙色的「!」（开 设置 › 隐私和安全性 › 无线电），还在问是「正在检查…」。
    /// 这台电脑没找到蓝牙时没东西可授权：副标题换成橙字说一声、右边空着（mac 没有这种情况）。
    /// </summary>
    private void AddRadioPermission(string text, bool problem)
    {
        _content.Children.Add(SettingsUi.Section(T("权限")));
        var missing = BluetoothSnoozeHost.HasBluetooth == false;
        var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        if (!missing && BluetoothSnoozeHost.Access is null)
        {
            trailing.Children.Add(new TextBlock { Text = text, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        }
        else if (!missing)
        {
            if (problem)
            {
                var open = new Button { Content = T("去授权") };
                AutomationProperties.SetName(open, T("打开无线电的隐私设置"));
                AutomationProperties.SetHelpText(open, text);
                ToolTipService.SetToolTip(open, text);
                open.Click += (_, _) => LauncherOpeners.Start("ms-settings:privacy-radios");
                // 从系统设置回来时再问一次（设置窗重新拿到焦点时也会重建这一页）
                Activated -= RecheckRadio;
                Activated += RecheckRadio;
                trailing.Children.Add(open);
            }

            var mark = new FontIcon
            {
                Glyph = problem ? Glyphs.Error : Glyphs.Check,
                FontSize = 16,
                Foreground = problem ? Theme.Caution() : Theme.Success(),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(mark, problem ? T("未授权") : T("已授权"));
            trailing.Children.Add(mark);
        }

        var tile = KindTile.Create(FamilyForPage("bluetoothSnooze"), Pages.First(entry => entry.Tag == "bluetoothSnooze").Glyph, 24);
        var row = SettingsUi.Card(T("控制无线电"), missing ? text : T("开关蓝牙；没有它这个插件什么都不做"), trailing, leading: tile, problem: missing);
        if (row.Child is Grid grid)
        {
            // 色块和字之间 10（mac PluginPermissionRow HStack(spacing: 10)，同推进行）
            grid.ColumnSpacing = 10;
        }

        _content.Children.Add(row);
    }

    private void RecheckRadio(object? sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            return;
        }

        Activated -= RecheckRadio;
        _ = BluetoothSnoozeHost.PrepareAsync();
    }
}
