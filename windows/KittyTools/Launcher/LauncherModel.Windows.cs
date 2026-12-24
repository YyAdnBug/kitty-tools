// 启动器里搜开着的窗口（PLAN-v55，照 mac LauncherModel+Search.swift 的 windowMatches / loadWindows 和 LauncherModel+Execute.swift 的 .window，
// 4de580a6；归窗口切换器插件，插件没添加时没有这一组，「不列这些程序」里的也不列）。列窗口、切过去在 Shell/OpenWindows.cs，
// 一扇怎么包成一行、挑哪几扇、排在哪在 Core SwitcherRules。
// - 什么时候列：每次呼出第一次要用时排一个任务列一次（打字的那一下先把别的结果画出去，这一下先没有），列完还在搜就重搜：
//   挪过选中的留在原来那一行，没挪过的照新的排法（对得好的窗口可能成了第一行；接着上次的查询呼出时回到上次那一行）。
//   同一次呼出里再打字只是重新过滤；收起、再呼出重列。
// - Enter：切过去（最小化的还原，在别的桌面上的系统跟着换过去），再收起启动器；列的时候在、现在关掉了的只响一声。不记使用。
using System.Globalization;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class LauncherModel
{
    /// <summary>这次呼出列到的窗口，按最近用过排；还没列过是 null。</summary>
    private List<LauncherItem>? _windowRows;
    private bool _windowsQueued;

    /// <summary>呼出、收起时丢掉：窗口随时在变，每次呼出重列。</summary>
    private void ForgetWindows() => _windowRows = null;

    /// <summary>开着的窗口里对上 query 的；这次呼出还没列过就排一个任务去列，这一下先没有。</summary>
    private List<(LauncherItem Item, double Score)> WindowMatches(string query)
    {
        if (!Features.IsOn(Feature.WindowSwitcher))
        {
            return new List<(LauncherItem Item, double Score)>();
        }

        if (_windowRows is { } rows)
        {
            return SwitcherRules.LauncherMatches(rows, query);
        }

        LoadWindows();
        return new List<(LauncherItem Item, double Score)>();
    }

    private void LoadWindows()
    {
        if (_windowsQueued || Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is not { } queue)
        {
            return;
        }

        _windowsQueued = queue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _windowsQueued = false;
            if (!_shown)
            {
                return;
            }

            _windowRows = OpenWindows.Ordered(OpenWindows.List(SettingsService.Current.SwitcherExcludedApps)).Select(entry =>
            {
                var app = OpenWindows.AppFor(entry.App);
                return SwitcherRules.ToLauncher(entry) with { IconPath = app?.Exe, IconData = app?.Logo };
            }).ToList();
            if (Mode == LauncherMode.Normal && !InPathMode && _armed is null && Page is null && LauncherMatch.IsLongEnough(Query.Trim()))
            {
                Search(Query);
                ResultsChanged(KeptRow);
            }
        });
    }

    /// <summary>
    /// 窗口那一行的 Enter。先切过去再收起、前台不还给原来的程序：反过来的话原来那扇会先闪一下，还多等一次。
    /// </summary>
    private void RunWindow(LauncherItem item)
    {
        if (!nint.TryParse(item.Target, NumberStyles.Integer, CultureInfo.InvariantCulture, out var window) || !OpenWindows.Exists(window))
        {
            Close();
            Beep();
            return;
        }

        // 启动器一失去前台就会收起，这次的查询不留要先记下
        Executed = true;
        OpenWindows.Focus(window);
        OverlayHost.Hide(restoreForeground: false);
    }
}
