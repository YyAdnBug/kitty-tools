// 收藏的、用过的路径还在不在、是不是文件夹（PLAN-v49 L3，照 mac PathBrowser.missing：在主线程外看）。
// 原来每打一个字都在界面线程上对每个用过的路径 Directory.Exists，外接盘休眠、网络盘断了时一次要等好几秒，输入框跟着卡住。
// 现在界面线程只读上一次看到的；开机闲下来和每次呼出时在线程池里挨个重看一遍（同一时刻只有一趟：上一趟还卡在断了的网络盘上就不再起），
// 看到有变（删了、回来了、原来不知道是文件夹）才叫调用方重排一次。还没看过的先当「在着的文件」。
using System.Collections.Concurrent;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class PathFacts
{
    private enum Fact
    {
        File,
        Folder,
        Missing,
    }

    private static readonly ConcurrentDictionary<string, Fact> Known = new(StringComparer.OrdinalIgnoreCase);

    private static int _running;

    public static bool IsFolder(string path) => Known.TryGetValue(path, out var fact) && fact == Fact.Folder;

    public static bool IsMissing(string path) => Known.TryGetValue(path, out var fact) && fact == Fact.Missing;

    /// <summary>在线程池里把这些路径看一遍；有变的，看完在界面线程上叫 changed 一次。界面线程上调。</summary>
    public static void Refresh(IReadOnlyList<string> paths, Action changed)
    {
        if (paths.Count == 0 || Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        var dispatcher = DispatcherQueue.GetForCurrentThread();
        _ = Task.Run(() =>
        {
            var differs = false;
            // 网络路径放最后：断了的那几条不挡着本地的
            foreach (var path in paths.OrderBy(path => path.StartsWith(@"\\", StringComparison.Ordinal)))
            {
                // Exists 这两个不抛（没权限、路径不成样子都是 false）
                var fact = Directory.Exists(path) ? Fact.Folder : File.Exists(path) ? Fact.File : Fact.Missing;
                differs |= Known.TryGetValue(path, out var old) ? old != fact : fact != Fact.File;
                Known[path] = fact;
            }

            Volatile.Write(ref _running, 0);
            if (differs)
            {
                dispatcher?.TryEnqueue(() => changed());
            }
        });
    }
}
