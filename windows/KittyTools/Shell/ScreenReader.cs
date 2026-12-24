// 读屏念出键盘换了的选中（PLAN-v30 §3，照 mac 0.10.1 第五轮体检 A1 Island.announceSettled / cancelSettled）：
// 启动器、剪贴板、翻译历史和 Ctrl+K 菜单用 ↑↓ 换选中时，焦点一直在搜索框里，列表上的选中读屏看不到——讲述人这类读屏开着时
// 用 UIA 通知（RaiseNotificationEvent）说一句「标题，种类」（念什么在 Core SelectionAnnouncement）。
// - 读屏没开什么都不做：NVDA、JAWS 开着时会置系统的标记（SystemParametersInfo SPI_GETSCREENREADER），讲述人不置，另看它自己记的那一项
//   （Chromium 也这么认）；没开读屏的人只多一次系统调用、读一个注册表值；
// - 连按时只念停下来的那一下：0.15 s 内再来的顶掉前一句；两段字到真要念的那一刻才取（连按被顶掉的不白算）；
// - 面板收起、菜单关掉时还没念的那句作废（Cancel）。
// 只在界面线程上调（await 之后回到界面线程，靠 WinUI 的 DispatcherQueueSynchronizationContext）。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;

namespace KittyTools;

internal static partial class ScreenReader
{
    private const uint SpiGetScreenReader = 0x0046;

    /// <summary>每来一句 +1；排着的那句醒来时对不上就不念（被后来的顶掉、或者被 Cancel 了）。</summary>
    private static int _generation;

    /// <summary>读屏开着没有（每次现问，便宜）。</summary>
    public static bool IsOn => (SystemParametersInfo(SpiGetScreenReader, 0, out var on, 0) && on != 0) ||
        ToolRunning(@"Software\Microsoft\Narrator\NoRoam", "Narrator");

    /// <summary>
    /// 系统自带的辅助工具（讲述人、放大镜）开着没有：先看它自己记的 RunningState（没开过、关着就不往下查），再看进程在不在（它崩了那一项还是 1）。
    /// </summary>
    public static bool ToolRunning(string key, string process)
    {
        try
        {
            using var state = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key);
            if (state?.GetValue("RunningState") is not 1)
            {
                return false;
            }

            var found = System.Diagnostics.Process.GetProcessesByName(process);
            foreach (var item in found)
            {
                item.Dispose();
            }

            return found.Length > 0;
        }
        catch (Exception ex)
        {
            Log.Info($"screen-reader.tool-unreadable {process} {ex.GetType().Name}");
            return false;
        }
    }

    /// <summary>键盘换了选中：读屏开着时 0.15 s 后念「标题，说明」（source 是发通知的元素：面板、菜单本身）。</summary>
    public static void AnnounceSettled(UIElement source, Func<string> title, Func<string?>? detail = null)
    {
        if (!IsOn)
        {
            return;
        }

        var mine = ++_generation;
        _ = SettleAsync(source, mine, title, detail);
    }

    /// <summary>还没念出来的那一句不念了（面板收起、菜单关掉：↩ 执行、Esc 之后不该再念上一行）。</summary>
    public static void Cancel() => _generation++;

    private static async Task SettleAsync(UIElement source, int mine, Func<string> title, Func<string?>? detail)
    {
        await Task.Delay(150);
        if (mine != _generation)
        {
            return;
        }

        try
        {
            var text = SelectionAnnouncement.Text(title(), detail?.Invoke());
            if (text.Length == 0)
            {
                return;
            }

            var peer = FrameworkElementAutomationPeer.FromElement(source) ?? FrameworkElementAutomationPeer.CreatePeerForElement(source);
            peer?.RaiseNotificationEvent(
                AutomationNotificationKind.Other,
                AutomationNotificationProcessing.ImportantMostRecent,
                text,
                "kitty-selection");
        }
        catch (Exception ex)
        {
            // 日志里不写念的字（可能是剪贴板内容）
            Log.Warn($"screen-reader.announce-failed {ex.GetType().Name}");
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfo(uint action, uint parameter, out int value, uint update);
}
