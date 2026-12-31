// 剪贴板的粘贴队列，App 这一半（PLAN-v40 R201，照 mac App/AppDelegate+PasteQueue.swift，b6e5cc9a 第七轮体检 N9；纯状态在 Core 的 PasteQueue）：
// 剪贴板面板里多选几条、Ctrl+K「排成队列」，之后在别的程序里每按一次 Ctrl+V 粘下一条。这里管开始、听到 Ctrl+V 后换下一条、「粘贴下一条」、停，
// 跟着更新顶部提示和托盘的悬停提示。
// - 听 Ctrl+V 不新建钩子：排着时订连按修饰键那一份键盘 Raw Input（ModifierTapListener.RawKey：只听不拦，程序自己 SendInput 的键早滤掉了，
//   所以「粘贴下一条」、面板粘贴发的 Ctrl+V 不会被算两次），按下 / 松开都喂给 Core 的 PasteKeys（修饰键它自己照这一路记，不事后问系统）
// - 写剪贴板后 MarkOwnWrite（不记新历史，同面板里的粘贴：从历史取出的已有条目，mac-native §5）
// - 停：粘完最后一条（剪贴板留着它）、剪贴板换成了不是队列写的那一份（ClipboardService 收到 WM_CLIPBOARDUPDATE 就问 ClipboardChanged，暂停记录时也问；
//   用户自己复制了别的、从面板粘了别的。Kitty 自己借了又原样放回的不算：ClipboardFormats.Restored / Borrowing）、提示 / 托盘 / 启动器「停止粘贴队列」、
//   剪贴板这个功能关掉。不为它注册全局 Esc（会吞掉所有程序的 Esc）。暂停记录不影响它
// - 退路：全局动作「粘贴下一条」（不设默认键）：听得到 Ctrl+V 时 = 粘出剪贴板里这一条再换下一条（同按 Ctrl+V）；听不到时（Raw Input 没登记上）只换，
//   换到最后一条就结束（再没有可换的）
// ponytail: 前台是管理员窗口时 Raw Input 可能收不到键（UIPI，待真机核），那时按的 Ctrl+V 粘的是这一条、不会自动换；在我们自己的窗口里（便签正文、
// 面板的搜索框）按的不算（启动器、面板的搜索框里粘的是在搜，分不开）。都用「粘贴下一条」换。不做：在队列里编辑、跨重启保留、复制时自动入队（同 mac）
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class PasteQueueHost
{
    /// <summary>
    /// 一条：提示里摘要用的字（文字条目是正文）+ 写进剪贴板的那一下（排队那一刻备好、图片的字节也读好，之后不再读历史和图片目录：排着时删了那一条照样粘得出来）。
    /// Gone：写不进去时是不是因为东西没了（文件条目的文件都被移走了）；null = 只可能是剪贴板被占着。
    /// </summary>
    internal sealed record Entry(string Title, Func<bool> Write, Func<string?>? Gone = null);

    /// <summary>为什么停。LastReady：听不到 Ctrl+V 时换到了最后一条（再没有可换的，剪贴板里是它）。</summary>
    private enum End
    {
        Finished,
        LastReady,
        Replaced,
        Stopped,
        Quiet,
    }

    private static PasteQueue? _queue;
    private static IReadOnlyList<Entry> _entries = Array.Empty<Entry>();
    private static PasteKeys _keys = new();
    private static bool _subscribed;

    /// <summary>排着（托盘、启动器只在这时列「粘贴下一条」「停止粘贴队列」）。</summary>
    public static bool IsActive => _queue is not null;

    /// <summary>「2 / 5」；没在排队是 null。</summary>
    public static string? Position => _queue?.Position;

    /// <summary>还剩几条（含剪贴板里这一条）：托盘图标角标上的数字；没在排队是 0。</summary>
    public static int Remaining => _queue?.Remaining ?? 0;

    /// <summary>开始了 / 停了（主界面「停止粘贴队列」那一格跟着出现 / 收起）。在界面线程上发。</summary>
    public static event Action? Changed;

    /// <summary>Ctrl+K「排成队列」备好的条目：第一条写进剪贴板，开始听 Ctrl+V，顶部说一声、托盘悬停提示跟上。已经排着的那个换掉。</summary>
    public static void Start(IReadOnlyList<Entry> entries)
    {
        if (entries.Count < 2)
        {
            return;
        }

        Stop(End.Quiet);
        var queue = new PasteQueue(entries.Count, 0);
        _entries = entries;
        if (!WriteCurrent(queue))
        {
            _entries = Array.Empty<Entry>();
            NoticeHost.Show(T("没能排成队列"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        _queue = queue;
        Subscribe(true);
        Show(starting: true);
        Changed?.Invoke();
        Log.Info($"paste-queue.start count={entries.Count} listening={ModifierTapListener.IsListening}");
    }

    /// <summary>全局动作「粘贴下一条」（托盘、启动器、快捷键）。没在排队时说怎么排。</summary>
    public static void PasteNext() => _ = PasteNextAsync();

    /// <summary>「停止粘贴队列」（提示上的「停止」、托盘、启动器）：剪贴板里留着停下时那一条。</summary>
    public static void StopByUser() => Stop(End.Stopped);

    /// <summary>剪贴板这个功能关掉：停，不说（功能都关了）。</summary>
    public static void StopQuietly() => Stop(End.Quiet);

    /// <summary>
    /// 剪贴板变了（ClipboardService 收到 WM_CLIPBOARDUPDATE 时、暂停记录时也调）：不是队列写的那一份就停——用户复制了别的、从面板粘了别的，
    /// 下一次 Ctrl+V 不能把它冲掉。Kitty 自己借着的、借了又原样放回的不算。读的是此刻的序号（消息晚到也不会把放回之前那一下当成换了）。
    /// </summary>
    public static void ClipboardChanged()
    {
        if (_queue is not { } queue)
        {
            return;
        }

        var sequence = PInvoke.GetClipboardSequenceNumber();
        queue.Adopt(ClipboardFormats.Restored, sequence);
        if (sequence == queue.Written || ClipboardFormats.Borrowing)
        {
            return;
        }

        Stop(End.Replaced);
    }

    private static async Task PasteNextAsync()
    {
        if (_queue is not { } queue)
        {
            NoticeHost.ShowWith(T("没有排着的粘贴队列"), T("在剪贴板历史里多选几条，Ctrl+K「排成队列」"), NoticeTone.Normal, Glyphs.Queue, null);
            return;
        }

        // 上一下还在等目标程序读：这一下不发 Ctrl+V（发了粘的还是这一条）
        if (queue.IsSettling)
        {
            return;
        }

        // 用户这期间自己复制了别的：不粘、不换，停。片段展开借着的先放回来；放不回来时剪贴板里还是那条片段，不能粘出去
        if (!ClipboardFormats.ReturnBorrowed())
        {
            NoticeHost.Show(T("没能粘贴"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        var sequence = PInvoke.GetClipboardSequenceNumber();
        queue.Adopt(ClipboardFormats.Restored, sequence);
        if (sequence != queue.Written)
        {
            Stop(End.Replaced);
            return;
        }

        if (ModifierTapListener.IsListening)
        {
            try
            {
                // 托盘、启动器里点的：前台是我们自己，先还给最上面那扇程序窗口、等它接住（同托盘「记下选中的字」）
                if (Foreground.IsOurs(PInvoke.GetForegroundWindow()))
                {
                    Foreground.Restore((HWND)RunningProcesses.TopAppWindow());
                    await Task.Delay(180);
                    if (!ReferenceEquals(_queue, queue))
                    {
                        return;
                    }
                }

                // 按快捷键来的：修饰键还按着，先等它松开（不然发出去是 Ctrl+Alt+V 这种）
                Keyboard.WaitAndReleaseModifiers(300);
                if (Keyboard.SendCtrlV())
                {
                    Pasted();
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"paste-queue.paste-next-failed {ex.GetType().Name}");
            }

            return;
        }

        // 听不到 Ctrl+V：用户自己按 Ctrl+V 粘了这一条，这一下只是换下一条；换到最后一条就结束（不挂着）
        queue.Paste();
        Settle(queue);
        if (ReferenceEquals(_queue, queue) && queue.Remaining == 1)
        {
            Stop(End.LastReady);
        }
    }

    /// <summary>真键盘的一下：是发给别的程序的粘贴就等目标程序读完剪贴板再换下一条。</summary>
    private static void OnRawKey(uint key, bool up)
    {
        if (_queue is null)
        {
            return;
        }

        if (!up && key is 0x56 or 0x2D)
        {
            // 「粘贴下一条」可能就绑在 Ctrl+Shift+V 这种组合上：那一下由热键那边发 Ctrl+V，这里不能先算一次（不然热键那下等着、300 ms 后跳过这一条）
            var binding = SettingsDefaults.BindingFor(SettingsService.Current, HotKeyActions.PasteNext);
            _keys.Ignored = binding.VirtualKey == 0 ? null : (binding.VirtualKey, binding.Modifiers);
        }

        if (!_keys.Key(key, up))
        {
            return;
        }

        var window = PInvoke.GetForegroundWindow();
        if (window == default || Foreground.IsOurs(window))
        {
            return;
        }

        Pasted();
    }

    /// <summary>粘出去了一次（认出的 Ctrl+V，或「粘贴下一条」刚发了 Ctrl+V）：等目标程序读完剪贴板再换下一条。</summary>
    private static void Pasted()
    {
        // 片段展开刚借走剪贴板、还没放回：这一下粘的是片段，不算队列的
        if (_queue is not { } queue || ClipboardFormats.Borrowing || !queue.Paste())
        {
            return;
        }

        _ = SettleLaterAsync(queue);
    }

    private static async Task SettleLaterAsync(PasteQueue queue)
    {
        await Task.Delay(PasteQueue.ReadDelayMs);
        Settle(queue);
    }

    /// <summary>等完了：剪贴板还是队列写的那一份就换下一条；粘完最后一条、被别人换了就停。</summary>
    private static void Settle(PasteQueue queue)
    {
        if (!ReferenceEquals(_queue, queue))
        {
            return;
        }

        // 片段展开借着、这会儿放不回来：剪贴板里不是队列那一条，也不是用户换的，过一会儿再看
        if (!ClipboardFormats.ReturnBorrowed())
        {
            _ = SettleLaterAsync(queue);
            return;
        }

        var sequence = PInvoke.GetClipboardSequenceNumber();
        queue.Adopt(ClipboardFormats.Restored, sequence);
        switch (queue.Settle(sequence))
        {
            case PasteQueueStep.Next:
                if (WriteCurrent(queue))
                {
                    Show(starting: false);
                }
                else
                {
                    // 写不进去：文件条目的文件都没了说没了，别的是剪贴板被占着
                    var reason = _entries[queue.Index].Gone?.Invoke() ?? T("剪贴板被别的程序占着，稍后再试");
                    Stop(End.Quiet);
                    NoticeHost.ShowWith(T("粘贴队列已停止"), reason, NoticeTone.Error, Glyphs.Queue, null);
                }

                break;
            case PasteQueueStep.Finished:
                Stop(End.Finished);
                break;
            default:
                Stop(End.Replaced);
                break;
        }
    }

    /// <summary>把这一条写进剪贴板（不记历史），记下写完的序号。</summary>
    private static bool WriteCurrent(PasteQueue queue)
    {
        if (!_entries[queue.Index].Write())
        {
            return false;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        queue.Written = PInvoke.GetClipboardSequenceNumber();
        return true;
    }

    private static void Subscribe(bool on)
    {
        if (on == _subscribed)
        {
            return;
        }

        _subscribed = on;
        _keys = new PasteKeys();
        if (on)
        {
            ModifierTapListener.RawKey += OnRawKey;
        }
        else
        {
            ModifierTapListener.RawKey -= OnRawKey;
        }
    }

    /// <summary>停：清掉队列、不再为它听键盘、托盘悬停提示跟上，顶部说一声（Quiet 不说）。剪贴板里留着现在那一条。</summary>
    private static void Stop(End end)
    {
        if (_queue is not { } queue)
        {
            return;
        }

        var last = _entries[queue.Index].Title;
        _queue = null;
        _entries = Array.Empty<Entry>();
        Subscribe(false);
        Tray.Refresh();
        Changed?.Invoke();
        Log.Info($"paste-queue.stop reason={end}");
        switch (end)
        {
            case End.Finished:
                NoticeHost.ShowWith(T("粘贴队列已粘完"), T("{0} 条", queue.Count), NoticeTone.Success, Glyphs.Queue, null);
                break;
            case End.LastReady:
                NoticeHost.ShowWith(T("粘贴队列到最后一条了"), PasteQueue.Excerpt(last), NoticeTone.Success, Glyphs.Queue, null);
                break;
            case End.Replaced:
                NoticeHost.ShowWith(T("粘贴队列已停止"), T("剪贴板换成了别的内容"), NoticeTone.Normal, Glyphs.Queue, null);
                break;
            case End.Stopped:
                NoticeHost.ShowWith(T("粘贴队列已停止"), string.Empty, NoticeTone.Normal, Glyphs.Queue, null);
                break;
        }
    }

    /// <summary>
    /// 顶部「粘贴队列 2 / 5」+ 下一次 Ctrl+V 会粘的那条的摘要，带「停止」；托盘悬停提示跟上。开始那一次说怎么用：听得到 Ctrl+V 就说按 Ctrl+V，
    /// 听不到说用「粘贴下一条」。
    /// </summary>
    private static void Show(bool starting)
    {
        if (_queue is not { } queue)
        {
            return;
        }

        Tray.Refresh();
        var detail = !starting
            ? PasteQueue.Excerpt(_entries[queue.Index].Title)
            : ModifierTapListener.IsListening
                ? T("每按一次 Ctrl+V 粘一条，粘完自动换下一条")
                : T("现在听不到 Ctrl+V，用「粘贴下一条」换下一条");
        NoticeHost.ShowWith(T("粘贴队列 {0}", queue.Position), detail, NoticeTone.Normal, Glyphs.Queue, null, new NoticeAction(T("停止"), StopByUser));
    }
}
