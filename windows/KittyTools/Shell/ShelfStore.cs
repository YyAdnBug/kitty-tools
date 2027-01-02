// 顶部胶囊的文件暂存：架子上有哪些文件、各自在不在（PLAN-v57 R321，mac Shell/Island+Shelf.swift 存取、核对的那一半；规矩在 Core IslandShelf）。
// - 只记文件在哪（Settings.IslandShelfItems，只在这台电脑），不拷文件。日志只写个数。
// - 在不在放后台核（没了的拿掉、盘没接上的画淡）：一块盘一组，2 秒没回来当没接上，上一次还没回来就不再起一次——
//   卡住的网络盘不能卡住界面，也不能每核一次多挂一个线程。mac 是主线程逐个看、写了 ponytail，这里不照抄。
// - 只在启动、叫出那一排、放进来、点一个、拖完之后，和插上 / 拔掉盘时核（ShellRuntime 收 WM_DEVICECHANGE），没有定时器。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class ShelfStore
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(2);

    /// <summary>核过的结果（没核过的不在里面：只画通用图标，不去盘上取）。</summary>
    private static readonly Dictionary<string, ShelfPresence> States = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>核到现在还没回话的盘。</summary>
    private static readonly HashSet<string> Stuck = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 放进来时各在哪块盘（卷序列号，Settings.IslandShelfVolumes）：两块 U 盘轮着插都是 E:，插着的是另一块时当没接上、不当成没了
    /// （mac islandShelfVolumes，按 UUID）。
    /// </summary>
    private static Dictionary<string, uint> Volumes => SettingsService.Current.IslandShelfVolumes ??= new(StringComparer.OrdinalIgnoreCase);

    /// <summary>每次换一份新的、不就地改：设置里存的就是这一份。</summary>
    private static List<string> _items = new();

    /// <summary>核出来的结果变了（架子上有哪些没变；有哪些变了走 SettingsService.Changed）。</summary>
    public static event Action? Checked;

    public static IReadOnlyList<string> Items => _items;

    public static ShelfPresence? StateOf(string path) => States.TryGetValue(path, out var state) ? state : null;

    /// <summary>启动时读回来、在后台核一遍（胶囊上写着个数，没了的要减掉）。这里不过 IslandShelf.Key：名字带「~」的会碰盘。</summary>
    public static void Load()
    {
        var stored = (SettingsService.Current.IslandShelfItems ?? new()).Where(path => !string.IsNullOrEmpty(path) && Path.IsPathFullyQualified(path));
        _items = IslandShelf.Adding(stored, Array.Empty<string>());
        // 从设置里读回来的字典分大小写：换一份不分的，架子上没有的不留
        SettingsService.Current.IslandShelfVolumes = new(
            Volumes.Where(item => _items.Contains(item.Key, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
        Refresh();
    }

    /// <summary>放进来（路径先过 IslandShelf.Key）：新的一批排最前。返回真正新加了几个。</summary>
    public static int Add(IReadOnlyList<string> files)
    {
        var before = new HashSet<string>(_items, StringComparer.OrdinalIgnoreCase);
        // 重新放进来的按现在这块盘记（同一个路径、换了一支 U 盘）：旧的忘掉，核的时候再记
        foreach (var file in files)
        {
            Volumes.Remove(file);
        }

        Set(IslandShelf.Adding(files, _items));
        Refresh();
        return files.Distinct(StringComparer.OrdinalIgnoreCase).Count(file => !before.Contains(file));
    }

    public static void Remove(string path)
        => Set(_items.Where(item => !string.Equals(item, path, StringComparison.OrdinalIgnoreCase)).ToList());

    /// <summary>清空前各个在哪块盘上：撤销时一起放回去（同一个盘符换了一支 U 盘时认得出）。</summary>
    private static List<KeyValuePair<string, uint>> _clearedVolumes = new();

    /// <summary>清空；返回清掉的（撤销用）。</summary>
    public static List<string> Clear()
    {
        var cleared = _items;
        _clearedVolumes = Volumes.ToList();
        Set(new());
        return cleared;
    }

    /// <summary>撤销清空：清掉的放回去，清空之后新放进来的照旧排在前面。</summary>
    public static void Restore(List<string> cleared)
    {
        foreach (var (path, volume) in _clearedVolumes)
        {
            Volumes.TryAdd(path, volume);
        }

        Set(IslandShelf.Adding(_items, cleared));
        Refresh();
    }

    /// <summary>在后台把架子上的都核一遍。</summary>
    public static void Refresh() => _ = UsableAsync(_items);

    /// <summary>在后台核这几个：没了的从架子上拿掉、结果记下来。返回现在用得了的，先后照旧。</summary>
    public static async Task<List<string>> UsableAsync(IReadOnlyList<string> paths)
    {
        await Task.WhenAll(paths
            .GroupBy(path => Path.GetPathRoot(path) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Select(group => CheckAsync(group.Key, group.ToList())));
        return paths.Where(path => StateOf(path) == ShelfPresence.Here).ToList();
    }

    /// <summary>--ui-snapshots 用：只在内存里摆这几个，不写设置、不核；null = 读回真的。</summary>
    internal static void ShowForProbe(IReadOnlyList<(string Path, ShelfPresence State)>? items)
    {
        States.Clear();
        if (items is null)
        {
            Load();
            return;
        }

        _items = items.Select(item => item.Path).ToList();
        foreach (var (path, state) in items)
        {
            States[path] = state;
        }
    }

    /// <summary>换成这一份并存下来（存设置会当场触发 SettingsService.Changed，胶囊听着它跟上）。</summary>
    private static void Set(List<string> items)
    {
        _items = items;
        foreach (var path in States.Keys.Except(items, StringComparer.OrdinalIgnoreCase).ToList())
        {
            States.Remove(path);
        }

        foreach (var path in Volumes.Keys.Except(items, StringComparer.OrdinalIgnoreCase).ToList())
        {
            Volumes.Remove(path);
        }

        SettingsService.Current.IslandShelfItems = items.Count == 0 ? null : items;
        SettingsService.Save();
    }

    private static async Task CheckAsync(string root, List<string> paths)
    {
        if (Stuck.Contains(root))
        {
            Apply(paths, paths.ConvertAll(_ => (ShelfPresence.Away, (uint?)null)));
            return;
        }

        var known = paths.ConvertAll(path => Volumes.TryGetValue(path, out var volume) ? volume : (uint?)null);
        var work = Task.Run(() =>
        {
            var serial = Serial(root);
            return paths.Select((path, index) => (IslandShelf.Check(path, known[index], _ => serial), serial)).ToList();
        });
        if (await Task.WhenAny(work, Task.Delay(CheckTimeout)) == work)
        {
            Apply(paths, await work);
            return;
        }

        Log.Info($"shelf.check-stuck count={paths.Count}");
        Stuck.Add(root);
        Apply(paths, paths.ConvertAll(_ => (ShelfPresence.Away, (uint?)null)));
        _ = SettleAsync(root, paths, work);
    }

    /// <summary>卡住的那块盘终于回话了：照它说的记，以后照常核。</summary>
    private static async Task SettleAsync(string root, List<string> paths, Task<List<(ShelfPresence State, uint? Volume)>> work)
    {
        var states = await work;
        Stuck.Remove(root);
        Apply(paths, states);
    }

    /// <summary>这块盘的卷序列号；问不到（网络盘、没插着）是 null，那就只看文件在不在。</summary>
    private static uint? Serial(string root)
        => root.Length > 0 && GetVolumeInformation(root, IntPtr.Zero, 0, out var serial, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0) != 0 && serial != 0 ? serial : null;

    [System.Runtime.InteropServices.LibraryImport("kernel32.dll", EntryPoint = "GetVolumeInformationW", StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf16)]
    private static partial int GetVolumeInformation(
        string root, IntPtr name, uint nameSize, out uint serial, IntPtr maxComponent, IntPtr flags, IntPtr fileSystem, uint fileSystemSize);

    private static void Apply(List<string> paths, List<(ShelfPresence State, uint? Volume)> states)
    {
        var gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var (changed, remembered) = (false, false);
        for (var index = 0; index < paths.Count; index++)
        {
            var (path, (state, volume)) = (paths[index], states[index]);
            // 核着的这一会儿已经拿掉的不管
            if (!_items.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (state == ShelfPresence.Gone)
            {
                gone.Add(path);
                continue;
            }

            if (state == ShelfPresence.Here && volume is { } serial && Volumes.TryAdd(path, serial))
            {
                remembered = true;
            }

            changed |= StateOf(path) != state;
            States[path] = state;
        }

        if (gone.Count > 0)
        {
            Set(_items.Where(path => !gone.Contains(path)).ToList());
            Log.Info($"shelf.pruned gone={gone.Count} left={_items.Count}");
        }

        if (remembered)
        {
            SettingsService.Save();
        }

        if (changed)
        {
            Checked?.Invoke();
        }
    }
}
