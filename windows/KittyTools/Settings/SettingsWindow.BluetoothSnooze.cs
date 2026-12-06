// 设置 › 睡眠关蓝牙（插件，PLAN-v31，照 mac Settings/BluetoothSnoozeTab.swift）。从 设置 › 插件 推进来；顶上没有「启用」，页底「移除插件」。
// 「睡眠关蓝牙」一组：只在合上盖子时关（默认开）、醒来时重新打开蓝牙（默认开，只打开睡前自己关掉的）、上次关和开的时刻；
// 「权限」一组：Windows 上要的是 设置 › 隐私和安全性 › 无线电「允许应用控制设备无线电」（mac 是蓝牙授权）；没允许、这台电脑没找到蓝牙时
// 排到页面最上面、说清楚这个插件什么都不做（同 mac 插件页改版 C2：缺的授权在最上面）。行为在 BluetoothSnooze/。
using KittyTools.Core;
using KittyTools.Infrastructure;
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
        _content.Children.Add(SettingsUi.BackButton(T("插件"), T("返回全部插件"), () => BuildPage("plugins")));
        _content.Children.Add(PageHeader("bluetoothSnooze"));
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
            ? T("电脑睡下去时关掉蓝牙：放进包里不会被蓝牙鼠标、键盘弄醒，睡着的电脑也不会抢走手机连着的耳机。接着外接显示器时不关；关机不管。开着盖子先睡着、之后才合上的那一次不关。醒来后蓝牙键盘鼠标、耳机要几秒到几十秒才重新连上。")
            : T("电脑睡下去时关掉蓝牙：放进包里不会被蓝牙鼠标、键盘弄醒，睡着的电脑也不会抢走手机连着的耳机。接着外接显示器时不关；关机不管。醒来后蓝牙键盘鼠标、耳机要几秒到几十秒才重新连上。")));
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
        _content.Children.Add(SettingsUi.Card(T("上次"), BluetoothSnoozeRules.History(
            settings.BluetoothSnoozeHeld, settings.BluetoothSnoozeReopen, Local(settings.BluetoothSnoozeOffAt), Local(settings.BluetoothSnoozeOnAt))));

        if (!problem)
        {
            AddRadioPermission(permission, problem);
        }

        AddPluginRemove(Feature.BluetoothSnooze);
    }

    /// <summary>「权限」那一行现在怎么说、是不是缺着（缺着的排到页面最上面）。</summary>
    private static (string Text, bool Problem) RadioPermission() => (BluetoothSnoozeHost.HasBluetooth, BluetoothSnoozeHost.Access) switch
    {
        (false, _) => (T("这台电脑上没找到蓝牙：这个插件什么都不做"), true),
        (_, RadioAccessStatus.Allowed) => (T("允许了：睡下去时能关掉蓝牙、醒来时打开"), false),
        (_, null) => (T("正在检查…"), false),
        _ => (T("没允许 Kitty Tools 控制无线电：这个插件什么都不做。打开 设置 › 隐私和安全性 › 无线电 里的「允许应用控制设备无线电」"), true),
    };

    private void AddRadioPermission(string text, bool problem)
    {
        _content.Children.Add(SettingsUi.Section(T("权限")));
        Button? open = null;
        if (problem && BluetoothSnoozeHost.HasBluetooth != false)
        {
            open = new Button { Content = T("去打开") };
            AutomationProperties.SetName(open, T("打开无线电的隐私设置"));
            open.Click += (_, _) => LauncherOpeners.Start("ms-settings:privacy-radios");
            // 从系统设置回来时再问一次（设置窗重新拿到焦点时也会重建这一页）
            Activated -= RecheckRadio;
            Activated += RecheckRadio;
        }

        _content.Children.Add(SettingsUi.Card(T("控制无线电"), text, open, problem: problem));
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
