// 启动器里搜前台程序的菜单项（PLAN-v32，照 mac LauncherModel+Search.swift 的 menuMatches / loadMenu 和 LauncherModel+Execute.swift 的
// .menuItem，第五轮体检 N3 10875af2；归 App 快捷键插件，插件没添加时没有这一组）。行怎么建、怎么配、排在哪在 Core MenuSearch。
// - 读谁：这次呼出启动器之前的前台窗口（OverlayHost.PasteTarget，第一次要搜菜单时取；是本 App、任务栏、桌面时不读）。
// - 什么时候读：打字够长时在线程池上读一次它的菜单（MenuReader，没有快捷键的项也收，整次 1 秒封顶），读到的按窗口 + 时刻留着：
//   半分钟内、同一扇窗口不重读，再打字只是重新过滤；读的时候先用上一回的；读完还开着、还在搜就重搜一遍（选中还在原来那一行：
//   菜单项排在本地结果后面或者兜底后面，不当第一行）。启动器收起半分钟后丢掉。
// - Enter：收起启动器（前台还给那个程序），按读时的位置找回去执行（AppShortcutsHost.Press：找不回、这一刻用不了的说一声）；不记使用。
using KittyTools.Core;

namespace KittyTools;

internal sealed partial class LauncherModel
{
    /// <summary>读到的菜单：哪扇窗口、什么时候读的（毫秒刻度）、建好的行、程序名。</summary>
    private sealed record MenuCache(IntPtr Window, long ReadAt, List<MenuSearch.Row> Rows, string App);

    /// <summary>这次呼出时对着的那扇窗口（第一次要搜菜单时取）；还没取是 null，取了但不读（本 App、任务栏）是 0。</summary>
    private IntPtr? _menuTarget;
    private MenuCache? _menuRows;
    private CancellationTokenSource? _menuRead;
    private CancellationTokenSource? _menuExpiry;

    /// <summary>呼出前：这次对着哪扇窗口等第一次搜菜单时再取；收起时排的「半分钟后丢掉」不要了。</summary>
    private void PrepareMenus()
    {
        _menuTarget = null;
        _menuExpiry?.Cancel();
        _menuExpiry = null;
    }

    /// <summary>收起：在读的不要了，读到的半分钟后丢掉（这期间再呼出、同一扇窗口不用重读）。</summary>
    private void ForgetMenusLater()
    {
        _menuTarget = null;
        _menuRead?.Cancel();
        _menuRead = null;
        _menuExpiry?.Cancel();
        _menuExpiry = new CancellationTokenSource();
        ExpireMenus(_menuExpiry.Token);
    }

    private async void ExpireMenus(CancellationToken token)
    {
        try
        {
            await Task.Delay((int)MenuSearch.StaleAfterMs, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!_shown)
        {
            _menuRows = null;
        }
    }

    /// <summary>前台程序的菜单项里对上 query 的：读过、没过期的直接过滤；没读过、过期了在后台读一次，这期间先用同一扇窗口上一回读到的。</summary>
    private List<LauncherItem> MenuMatches(string query)
    {
        if (!Features.IsOn(Feature.AppShortcuts))
        {
            return new List<LauncherItem>();
        }

        _menuTarget ??= AppShortcutsHost.MenuTarget(OverlayHost.PasteTarget);
        if (_menuTarget is not { } window || window == IntPtr.Zero)
        {
            return new List<LauncherItem>();
        }

        var cached = _menuRows is { } rows && rows.Window == window ? rows : null;
        if (cached is null || Environment.TickCount64 - cached.ReadAt > MenuSearch.StaleAfterMs)
        {
            LoadMenus(window);
        }

        return cached is null
            ? new List<LauncherItem>()
            : MenuSearch.Matched(cached.Rows, query).Select(row => row.Item).ToList();
    }

    /// <summary>
    /// 在后台读那扇窗口的菜单、建好行（同一时刻只读一次）。读到的（没读完、一项都没有也记下，半分钟内不重读：不然没有菜单的程序
    /// 每打一个字都读一遍）换上；还开着、还对着这扇窗口、还在普通搜索里就按新的重搜。
    /// </summary>
    private async void LoadMenus(IntPtr window)
    {
        if (_menuRead is not null)
        {
            return;
        }

        var cts = new CancellationTokenSource();
        _menuRead = cts;
        var result = await MenuReader.ReadAsync(window, includesPlain: true, withIcon: false, cts.Token);
        if (_menuRead != cts)
        {
            return;
        }

        _menuRead = null;
        if (result is null)
        {
            return;
        }

        _menuRows = new MenuCache(window, Environment.TickCount64,
            MenuSearch.Rows(result.Reading.Shortcuts, result.AppName, result.ExePath), result.AppName);
        if (_shown && _menuTarget == window && Mode == LauncherMode.Normal && !InPathMode && _armed is null &&
            LauncherMatch.IsLongEnough(Query.Trim()))
        {
            Search(Query);
            ResultsChanged(null);
        }
    }

    /// <summary>菜单项的 Enter：收起启动器、前台还给那个程序，再按读时的位置找回去执行（mac pressMenu）。</summary>
    private void RunMenuItem(LauncherItem item)
    {
        if (_menuRows is not { } cache || cache.Rows.FirstOrDefault(row => row.Item.Target == item.Target) is not { } row)
        {
            Beep();
            return;
        }

        Close();
        _ = AppShortcutsHost.Press(cache.Window, row.Shortcut, cache.App.Length > 0 ? cache.App : T("这个程序"));
    }
}
