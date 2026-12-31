// 公开网址的另一半：别的程序把进行中的事挂在刘海两边（PLAN-v67，mac issue #112：PublicLinks.swift「活动」一节）。
// 拆网址、记账（几个封顶、多久没更新收掉、移除过的）是 Core NotifyActivity；来源认谁、问不问、名单同 notify（PublicLinks.cs）。
// - 进行中：记下来、稍后放上岛（最多每秒换一次，中间的只留最后一次）；完成 / 失败：收掉，按 notify 一条出（没挂过的也出）；end：静默收掉。
// - 收：关总开关、来源关掉 / 移除、「不再接收」、发送的那个程序退出（命令行没有这一条）、1 小时没更新。退出 Kitty 就没了。
// - 刘海岛插件没添加时进行中的不显示（NoticeHost 自己看），结束那条照出；添加了补上（TakeStale 的 missing）。
// - 按到的先后办：同一个脚本连着发的几条各起一个进程，转过来的先后说不准——「完成」办了以后，打开得比它早的「进行中」不再挂回去（Ended）。
// - 日志只记挂上、收掉（为什么）、满了没收，同一个来源同一句一分钟最多一次；id、标题、进度都不记。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class PublicLinks
{
    /// <summary>活动最多多久往岛上放一次（毫秒）。</summary>
    private const long SyncGap = 1_000;

    private static readonly NotifyActivity.Ledger Ledger = new();

    /// <summary>账上每个来源的样子（图标、名字、进程）：账只记编号。</summary>
    private static readonly Dictionary<string, LinkSender> Hung = new(StringComparer.Ordinal);

    /// <summary>刚结束的那几件（来源 + id → 结束那条是什么时候打开的）：晚到的「进行中」不挂回去。</summary>
    private static readonly Dictionary<string, long> Ended = new(StringComparer.Ordinal);

    /// <summary>盯着退没退出的那几个进程（来源 → 进程）。</summary>
    private static readonly Dictionary<string, Process> Watched = new(StringComparer.Ordinal);

    private static long _synced;
    private static DispatcherQueueTimer? _syncLater;
    private static DispatcherQueueTimer? _expiry;

    private static void Update(NotifyActivity link, LinkSender sender)
    {
        var name = sender.Key + "\n" + link.Id;
        if (link.State != NotifyActivity.Kind.Running)
        {
            if (Ended.Count > 64)
            {
                Ended.Clear();
            }

            Ended[name] = sender.At;
            TakeDown(Ledger.Remove(entry => entry.Link.Id == link.Id && entry.Source == sender.Key), link.State.ToString().ToLowerInvariant());
            if (link.State != NotifyActivity.Kind.End)
            {
                Show(link.Notice, sender);
            }

            return;
        }

        if (sender.At > 0 && Ended.TryGetValue(name, out var ended) && ended >= sender.At)
        {
            return;
        }

        Ended.Remove(name);
        Touch(sender);
        var isNew = Ledger.Find(link.Id, sender.Key) is null;
        if (Ledger.Update(link, sender.Key, Now) is not { } yielded)
        {
            if (Speaks("full " + sender.Key))
            {
                Log.Info($"links.activity-full {sender.LogName}");
            }

            return;
        }

        Hung[sender.Key] = sender;
        Watch(sender);
        TakeDown(yielded, "yielded");
        if (isNew && Speaks("hung " + sender.Key))
        {
            Log.Info($"links.activity-hung {sender.LogName} count={Ledger.Entries.Count}");
        }

        SyncActivities();
        if (_expiry is null)
        {
            _expiry = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _expiry.Interval = TimeSpan.FromMinutes(1);
            _expiry.IsRepeating = true;
            _expiry.Tick += (timer, _) =>
            {
                TakeDown(Ledger.Expire(Now), "expired");
                if (Ledger.Entries.Count == 0)
                {
                    timer.Stop();
                }
            };
        }

        _expiry.Start();
    }

    /// <summary>这件事现在的标题：挂着的，或者还在等你点允许的。</summary>
    private static string? TitleOf(string id, string source)
        => Ledger.Find(id, source)?.Link.Notice.Title ??
           (_prompt is { Waiting.Activity: { } waiting } open && open.Sender.Key == source && waiting.Id == id ? waiting.Notice.Title : null);

    /// <summary>记下的放上岛：离上一次不到 SyncGap 就到点再放（中间的只留最后一次）。</summary>
    private static void SyncActivities()
    {
        if (_syncLater?.IsRunning == true)
        {
            return;
        }

        var passed = Math.Abs(Now - _synced);
        if (passed < SyncGap)
        {
            if (_syncLater is null)
            {
                _syncLater = DispatcherQueue.GetForCurrentThread().CreateTimer();
                _syncLater.IsRepeating = false;
                _syncLater.Tick += (_, _) => SyncActivities();
            }

            _syncLater.Interval = TimeSpan.FromMilliseconds(SyncGap - passed);
            _syncLater.Start();
            return;
        }

        if (!Features.IsOn(Feature.Island))
        {
            return;
        }

        var stale = Ledger.TakeStale(key => !NoticeHost.HasActivity(key));
        if (stale.Count == 0)
        {
            return;
        }

        _synced = Now;
        foreach (var entry in stale)
        {
            if (Hung.TryGetValue(entry.Source, out var sender))
            {
                NoticeHost.SetActivity(ActivityOf(entry, sender));
            }
        }
    }

    private static CapsuleActivity ActivityOf(NotifyActivity.Entry entry, LinkSender sender)
    {
        var notice = entry.Link.Notice;
        var remove = new NoticeAction(T("移除"), () =>
        {
            Ledger.Dismiss(entry.Key);
            TakeDown([entry], "removed");
        });
        return new CapsuleActivity(entry.Key, CapsuleActivityKind.External, notice.Title, Glyphs.More)
        {
            Detail = notice.Body ?? string.Empty,
            Reading = entry.Link.Progress is { } progress ? CapsuleReading.Of(progress) : default,
            Fraction = entry.Link.Progress ?? double.NaN,
            Actions = [.. Actions(notice, sender), remove],
            Source = new NoticeSource(sender.Name, sender.Path),
            Mute = () => SetAllowed(sender.Key, allowed: false),
        };
    }

    private static void TakeDown(IReadOnlyList<NotifyActivity.Entry> entries, string reason)
    {
        foreach (var entry in entries)
        {
            NoticeHost.EndActivity(entry.Key);
            if (Speaks(reason + " " + entry.Source))
            {
                Log.Info($"links.activity-gone {(Hung.TryGetValue(entry.Source, out var sender) ? sender.LogName : "-")} why={reason}");
            }
        }
    }

    /// <summary>设置变了（Apply 里叫）：总开关关了、来源被关掉 / 移除了，它挂着的当场收；刘海岛插件刚添加就把还在跑的补上去。</summary>
    private static void ActivitiesChanged()
    {
        if (Ledger.Entries.Count == 0)
        {
            return;
        }

        var settings = SettingsService.Current;
        var allowed = settings.ExternalNotices
            ? settings.ExternalSources?.Where(source => source.Allowed).Select(source => source.Key).ToHashSet(StringComparer.Ordinal) ?? new()
            : new HashSet<string>(StringComparer.Ordinal);
        TakeDown(Ledger.Remove(entry => !allowed.Contains(entry.Source)), "revoked");
        SyncActivities();
    }

    /// <summary>
    /// 盯着发送的那个程序：它退出了，挂着的、问着的当场收，没人会来结束了（mac didTerminateApplication）。命令行、打不开的进程（管理员身份的）不盯。
    /// </summary>
    private static void Watch(LinkSender sender)
    {
        if (sender.Pid == 0 || sender.Path is not { } path || Watched.ContainsKey(sender.Key))
        {
            return;
        }

        try
        {
            var queue = DispatcherQueue.GetForCurrentThread();
            var process = Process.GetProcessById((int)sender.Pid);
            Watched[sender.Key] = process;
            process.Exited += (_, _) => queue.TryEnqueue(() => SenderQuit(sender.Key, path));
            process.EnableRaisingEvents = true;
        }
        catch (ArgumentException)
        {
            // 已经退出了
            SenderQuit(sender.Key, path);
        }
        catch (Exception ex)
        {
            Log.Info($"links.watch-failed {ex.GetType().Name}");
        }
    }

    private static void SenderQuit(string key, string path)
    {
        if (Watched.Remove(key, out var process))
        {
            process.Dispose();
        }

        // 同一个程序还开着别的进程（发的那个只是它的帮手）：换一个接着盯
        foreach (var (pid, _) in ClipboardFormats.SnapshotProcesses().Where(one => string.Equals(one.Value.Name, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)))
        {
            if (string.Equals(ClipboardFormats.ProcessImage(pid), path, StringComparison.OrdinalIgnoreCase))
            {
                if (Hung.TryGetValue(key, out var sender))
                {
                    Hung[key] = sender = sender with { Pid = pid };
                    Watch(sender);
                }
                else if (Questions.Find(question => question.Sender.Key == key) is { } asking)
                {
                    // 只在问、没挂东西的也接着盯
                    Watch(asking.Sender with { Pid = pid });
                }

                return;
            }
        }

        Withdraw(sender => sender.Key == key);
        TakeDown(Ledger.Remove(entry => entry.Source == key), "quit");
    }
}
