// 主界面里原地展开的端口、IP 两页（PLAN-v29 M3，照 mac Shell/HomeDetail.swift 8504141f 30a6a31c 72567538、Launcher/Processes.swift 的
// listeners）的纯函数和「结束」的状态，配单测。放到主界面的「查看端口占用」「IP 地址」两格点了不跳启动器：主界面原地换成一页列表，
// 顶上「‹ 端口」，‹ / Esc / ← 回到格子。端口那一页一个进程一行（父进程也在听的端口不算），点端口胶囊拷贝「localhost:端口」；
// 行尾「结束」点一下上膛成「再点一次结束」，3 秒不点退回去；结束过、1.5 秒后刷新时还在就换成「强制结束」。系统服务（服务进程、PID 4 的
// System、会话 0 的）只列不结束。画面、读端口（线程池、每 2 秒）、读网卡在 App 的 Shell/HomePanel.Detail.cs。
namespace KittyTools.Core;

public enum HomeDetailKind
{
    Ports,
    Ip,
}

/// <summary>
/// 一个在听 TCP 端口的进程（读一次端口表拍的）：Parent 父进程；HasWindow 有应用窗口（按钮叫「退出」，先发 WM_CLOSE）；
/// Service 系统服务（只列不结束，HomeDetail.IsService）；Directory 项目目录（它的工作目录，HomeDetail.ProjectDirectory 收拾过；没有是 null）。
/// </summary>
public sealed record PortOwner(
    int Pid, int Parent, string Label, long MemoryBytes, IReadOnlyList<int> Ports, bool HasWindow, bool Service, string? Directory = null);

/// <summary>端口那一页的一行（mac Processes.Listener）：一个进程和它在听的几个端口（排好序，父进程也在听的不算）。</summary>
public sealed record PortListener(PortOwner Owner, IReadOnlyList<int> Ports)
{
    public int Pid => Owner.Pid;
}

public static class HomeDetail
{
    /// <summary>顶上「‹ 端口」那一行。</summary>
    public const double HeaderHeight = 36;

    /// <summary>端口那一页一行：名字 · PID · 内存、项目目录、一排端口胶囊（mac portRowHeight 62；没有目录的行也这么高，同 mac）。</summary>
    public const double PortRowHeight = 62;

    /// <summary>IP 那一页一行：地址、哪块网卡 / 外网（mac addressRowHeight 42）。</summary>
    public const double AddressRowHeight = 42;

    /// <summary>超过这么多行就在里面滚。</summary>
    public const int MaxRows = 7;

    /// <summary>端口那一页开着时多久读一遍。</summary>
    public const int RefreshMs = 2000;

    /// <summary>「结束」上了膛多久不点退回去。</summary>
    public const int ArmMs = 3000;

    /// <summary>底栏左边「已复制」停多久。</summary>
    public const int NoticeMs = 1500;

    /// <summary>结束了多久还在才算「没退出」、换成强制。</summary>
    public static readonly TimeSpan StubbornAfter = TimeSpan.FromSeconds(1.5);

    public static string LoadingText => T("正在读取…");

    /// <summary>哪两格原地展开（命令表的编号）；别的命令格子照旧在启动器里执行。</summary>
    public static HomeDetailKind? KindOf(string commandId) => commandId switch
    {
        "builtin:port" => HomeDetailKind.Ports,
        "builtin:ip" => HomeDetailKind.Ip,
        _ => null,
    };

    public static string Title(HomeDetailKind kind) => kind == HomeDetailKind.Ports ? T("端口") : T("IP 地址");

    public static string EmptyText(HomeDetailKind kind) => kind == HomeDetailKind.Ports ? T("没有在听的端口") : T("没有连上网络");

    /// <summary>点端口拷贝成什么。</summary>
    public static string Address(int port) => $"localhost:{port}";

    public static double RowHeight(HomeDetailKind kind) => kind == HomeDetailKind.Ports ? PortRowHeight : AddressRowHeight;

    /// <summary>这一页的面板高：顶上一行 + 行（至少一行的位置：正在读取 / 没有）+ 底栏。</summary>
    public static double Height(HomeDetailKind kind, int rows)
        => HomeLayout.Top + HeaderHeight + Math.Max(1, Math.Min(rows, MaxRows)) * RowHeight(kind) + HomeLayout.Bottom + HomeLayout.BarHeight;

    /// <summary>
    /// 系统服务（只列不结束，mac Entry.isService 的 Windows 说法）：PID 4 的 System 和更小的、会话 0 的（服务都在会话 0）、
    /// 会话读不到的（-1）、svchost（每个用户自己的那份服务在用户的会话里，也是 svchost 带着）。
    /// </summary>
    public static bool IsService(int pid, int session, string exeName)
        => pid <= 4 || session <= 0 || exeName.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 行里写的项目目录（mac Processes.listeners 的 directory）：工作目录去掉结尾的「\」，家目录缩成「~」；系统目录（C:\Windows 和它下面的，
    /// 服务、系统进程都在那，mac 不写根目录「/」）、空的不写（null）。有窗口的应用不读（调用方管，mac 程序坞里的 App 不写）。
    /// </summary>
    public static string? ProjectDirectory(string? raw, string home, string windows)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var path = raw.Length > 3 ? raw.TrimEnd('\\') : raw;
        if (windows.Length > 0 && Under(path, windows.TrimEnd('\\')))
        {
            return null;
        }

        var root = home.TrimEnd('\\');
        return root.Length > 0 && Under(path, root) ? "~" + path[root.Length..] : path;
    }

    /// <summary>path 就是 folder，或在它下面（不分大小写，按「\」分段：C:\Users\yy 不算在 C:\Users\y 下面）。</summary>
    private static bool Under(string path, string folder)
        => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && (path.Length == folder.Length || path[folder.Length] == '\\');

    /// <summary>
    /// 按进程分组（mac Processes.listeners）：不列本 App 和它起的子进程；父进程也在听同一个端口的那个端口不算（结束子进程，父进程会再拉一个）；
    /// 一个端口都不剩的不列；按最小的端口号、再按 PID 排。
    /// </summary>
    public static List<PortListener> Listeners(IReadOnlyList<PortOwner> owners, int ownPid)
    {
        var ports = new Dictionary<int, IReadOnlyList<int>>();
        foreach (var owner in owners)
        {
            ports.TryAdd(owner.Pid, owner.Ports);
        }

        return owners
            .Where(owner => owner.Pid != ownPid && owner.Parent != ownPid)
            .Select(owner => new PortListener(owner, owner.Ports.Distinct()
                .Where(port => !(ports.TryGetValue(owner.Parent, out var parent) && owner.Parent != owner.Pid && parent.Contains(port)))
                .OrderBy(port => port)
                .ToList()))
            .Where(listener => listener.Ports.Count > 0)
            .OrderBy(listener => listener.Ports[0])
            .ThenBy(listener => listener.Pid)
            .ToList();
    }

    /// <summary>
    /// 两次读回来画出来的行是不是一样（内存不算，它每次都在变）：一样就不用整页重画，只换内存那几个字——重画会把悬停、按到一半的点击冲掉。
    /// </summary>
    public static bool SameRows(IReadOnlyList<PortListener> before, IReadOnlyList<PortListener> after)
        => before.Count == after.Count && before.Zip(after).All(pair =>
            Bare(pair.First.Owner) == Bare(pair.Second.Owner) && pair.First.Ports.SequenceEqual(pair.Second.Ports));

    /// <summary>去掉不画的（Ports 是没按父进程减过的那份，画的是 PortListener.Ports）和每次都变的。</summary>
    private static PortOwner Bare(PortOwner owner) => owner with { MemoryBytes = 0, Ports = Array.Empty<int>() };

    /// <summary>按钮上的字（mac PortRow.endTitle）：有窗口的应用是退出（先发 WM_CLOSE），别的是结束。</summary>
    public static string EndTitle(bool app, bool force, bool armed)
    {
        // 整句一个键（同 mac PortRow：「再点一次强制结束」Click Again to Force End）
        return (app, force, armed) switch
        {
            (false, false, false) => T("结束"),
            (false, false, true) => T("再点一次结束"),
            (false, true, false) => T("强制结束"),
            (false, true, true) => T("再点一次强制结束"),
            (true, false, false) => T("退出"),
            (true, false, true) => T("再点一次退出"),
            (true, true, false) => T("强制退出"),
            _ => T("再点一次强制退出"),
        };
    }

    /// <summary>↑↓ 在行里走（mac handleDetail）：夹在头尾；还没选中时 ↓ 是第一行、↑ 是最后一行；没有行时不动。</summary>
    public static int? Moved(int? selection, int count, bool down)
    {
        if (count <= 0)
        {
            return selection;
        }

        return down ? Math.Min(count - 1, (selection ?? -1) + 1) : Math.Max(0, (selection ?? count) - 1);
    }

    /// <summary>刷新后选中跟着那一行走（按编号，不按第几行：行挪了位置，Delete / Enter 不能落到别的进程上）；它不在了就不选。</summary>
    public static int? Follow<T>(int? selection, IReadOnlyList<T> before, IReadOnlyList<T> after)
    {
        if (selection is not { } index || index < 0 || index >= before.Count)
        {
            return null;
        }

        var id = before[index];
        for (var at = 0; at < after.Count; at++)
        {
            if (EqualityComparer<T>.Default.Equals(after[at], id))
            {
                return at;
            }
        }

        return null;
    }
}

/// <summary>
/// 端口那一页「结束」的状态（mac HomeModel 的 armed / stubborn / ended）：第一下上膛、第二下才做；结束过、过了 StubbornAfter 刷新时
/// 还在的换成强制；上膛的那个不在了就退膛。系统服务没有「结束」。
/// </summary>
public sealed class PortEnding
{
    private readonly Dictionary<int, DateTime> _ended = new();
    private readonly HashSet<int> _stubborn = new();

    /// <summary>上了膛的那个进程（再点一次才结束）。</summary>
    public int? Armed { get; private set; }

    /// <summary>结束过、过了一会儿还在的：按钮换成「强制结束 / 强制退出」。</summary>
    public IReadOnlySet<int> Stubborn => _stubborn;

    /// <summary>换页、收起时清掉。</summary>
    public void Reset()
    {
        _ended.Clear();
        _stubborn.Clear();
        Armed = null;
    }

    /// <summary>读回来一遍：结束过、过了 StubbornAfter 还在的换成强制；上膛的那个不在了就退膛。now 按开始读的那一刻算。</summary>
    public void Apply(IReadOnlyList<PortListener> rows, DateTime now)
    {
        var alive = rows.Select(row => row.Pid).ToHashSet();
        foreach (var pid in _ended.Keys.Where(pid => !alive.Contains(pid)).ToList())
        {
            _ended.Remove(pid);
        }

        _stubborn.Clear();
        foreach (var (pid, at) in _ended)
        {
            if (now - at >= HomeDetail.StubbornAfter)
            {
                _stubborn.Add(pid);
            }
        }

        if (Armed is { } armed && !alive.Contains(armed))
        {
            Armed = null;
        }
    }

    /// <summary>
    /// 点了「结束」（或按了 Delete）：第一下上膛、返回 null；第二下返回要做的（PID、是不是强制）。系统服务什么都不做。
    /// 1.5 秒里又点了两下不把计时往后推（不然一直换不成强制）。
    /// </summary>
    public (int Pid, bool Force)? End(PortListener listener, DateTime now)
    {
        if (listener.Owner.Service)
        {
            return null;
        }

        var pid = listener.Pid;
        if (Armed != pid)
        {
            Armed = pid;
            return null;
        }

        Armed = null;
        var force = _stubborn.Contains(pid);
        if (!force)
        {
            _ended.TryAdd(pid, now);
        }

        _stubborn.Remove(pid);
        return (pid, force);
    }

    /// <summary>上膛 3 秒没再点：退回去（期间换成了别的就不管）。</summary>
    public void Disarm(int pid)
    {
        if (Armed == pid)
        {
            Armed = null;
        }
    }
}
