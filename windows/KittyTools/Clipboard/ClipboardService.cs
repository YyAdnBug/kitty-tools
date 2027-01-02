// 剪贴板采集：收到 WM_CLIPBOARDUPDATE 后不马上读，等剪贴板稳下来、写入方回到消息循环再读（issue #68），
// 然后按 PLAN §6.1 的顺序判断（自家写入 → 来源 → 排除的应用 → 隐私格式 → 内容），再交给 ClipboardStore。
// 来源和排除的应用不用打开剪贴板，排在最前：排除的应用复制的东西 Kitty 连剪贴板都不打开。
// 图片解码放后台，结果回 UI 线程再入库（库和列表只在 UI 线程用）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed class ClipboardService
{
    /// <summary>剪贴板变了以后先等这么久，期间又变了就再等（同类工具的「更新后延迟读取」，约 100 ms 起）。</summary>
    private const int SettleMs = 150;

    /// <summary>说有内容、要却没给：隔 SettleMs 再读，最多这么多轮（mac ClipboardWatcher 的 3 轮）。</summary>
    private const int MaxUnreadRounds = 3;

    /// <summary>写入方一直忙、剪贴板一直在变：最多等这么久，过了这一次不读（读一个卡住的程序的延迟格式会把界面一起卡住）。</summary>
    private const int MaxSettleMs = 5000;

    /// <summary>一轮读超过这么久记一行日志（mac 同是 50 ms，PLAN-v76 R519）：内容是问来源程序现要的，它忙时界面线程陪着等，查「偶尔卡一下」用。</summary>
    private const int SlowReadMs = 50;

    private Database? _database;
    private long _ownSequence;

    /// <summary>已经看过的那一份的序号（记了、跳过了都算）：<see cref="RecordPending"/> 靠它认出还没看的那一次。</summary>
    private long _seenSequence;
    private bool _selectionPaused;
    private bool _settling;
    private HWND _foregroundAtCopy;

    /// <summary>这一轮读的时候来源是哪个程序（读得慢的那行日志用）。</summary>
    private string? _readExe;

    public static ClipboardService? Instance { get; private set; }

    public ClipboardStore Store { get; private set; } = null!;

    public Database Database => _database!;

    /// <summary>用户在托盘菜单暂停记录：不存盘，重启后恢复记录。</summary>
    public bool Paused { get; set; }

    /// <summary>
    /// 「忽略下一次复制」（PLAN-v40 R202，mac 8dc4b540 U6：要复制一条密码时不用暂停了再记得恢复）：下一次别的程序写剪贴板不记、不翻，之后照常。
    /// 不存盘，同暂停；暂停记录、关掉剪贴板时清掉（ShellRuntime）。
    /// </summary>
    public bool SkipsNextCopy { get; set; }

    /// <summary>忽略掉了那一次（ShellRuntime 在顶部说一声）。</summary>
    public event Action? SkippedNext;

    /// <summary>功能开关关掉剪贴板时挂起（第三版 §2.3）：不记录、托盘和热键都不出现。</summary>
    public bool Suspended { get; set; }

    /// <summary>新文本入库后回调（复制即译在第 3 批接上）。</summary>
    public event Action<string>? TextCopied;

    /// <summary>
    /// 没记下来的复制（PLAN-v29 C3，mac ClipboardWatcher.Skipped，003b3778 D8）：被当成疑似密钥 / 卡号的、文字超过 5 MB 的。只记条数，
    /// 不记内容、不存盘；下次打开剪贴板面板时底栏说一次（TakeSkipped 取走就清零）。暂停记录、排除的应用、隐私标记、自己写的是用户自己要的，不算；
    /// 剪贴板关着（只为复制即译在听）不算。
    /// ponytail: 只在这次运行的内存里、两种各一个计数（几次没开面板就累加），要分时段、分来源再改成一张小表。
    /// </summary>
    private int _skippedSensitive;
    private int _skippedTooLarge;

    /// <summary>超过大小上限、解不开、存不下的图片（PLAN-v40 R203，mac 8dc4b540 U7：原来什么都不说，以为在历史里，要用时找不到）。</summary>
    private int _skippedImages;

    /// <summary>取走攒下的没记下来的条数（剪贴板面板呼出时）。</summary>
    public (int Sensitive, int TooLarge, int Images) TakeSkipped()
    {
        (int Sensitive, int TooLarge, int Images) skipped = (_skippedSensitive, _skippedTooLarge, _skippedImages);
        _skippedSensitive = 0;
        _skippedTooLarge = 0;
        _skippedImages = 0;
        return skipped;
    }

    public static ClipboardService Start(Database database, ImageStore images)
    {
        var service = new ClipboardService
        {
            _database = database,
            Store = new ClipboardStore(database, images),
        };
        service.Store.Load();
        // 开着「退出时清空」：启动时先清一次。闪退、强退、关机没走完收尾时，上一次的普通历史不会带回来（第四轮体检 E5）。
        if (SettingsService.Current.ClipboardClearOnQuit)
        {
            Log.Info($"clipboard.cleared-on-launch count={service.Store.ClearOrdinary()}");
        }

        service.Store.EnforceLimits();
        service._ownSequence = PInvoke.GetClipboardSequenceNumber();
        service._seenSequence = service._ownSequence;
        Instance = service;
        Log.Info($"clipboard.ready items={service.Store.Count}");
        return service;
    }

    /// <summary>卸载前停掉采集并真正关掉 SQLite 连接（REVIEW R25）；之后不能再读写这个库。</summary>
    public void Stop()
    {
        try
        {
            Store.CommitDeletion();
        }
        catch
        {
            // 已经关掉的跳过。
        }

        _database?.Dispose();
        _database = null;
        Instance = null;
    }

    /// <summary>
    /// WM_CLIPBOARDUPDATE。不在这里读（issue #68）：CAD 这类程序一次复制分几步写剪贴板，中间忙着不回消息；
    /// 这时打开剪贴板、要它现画一张图（延迟渲染），就会占着剪贴板干等，它下一步打不开剪贴板，图元那一份写不进去，
    /// 粘贴出来只剩图片。所以先等剪贴板稳下来、写入方回到消息循环，再读。
    /// </summary>
    public void OnClipboardUpdate()
    {
        var late = NoteLateCopy();
        // 粘贴队列（PLAN-v40 R201）：剪贴板换成了不是队列写的那一份就停；暂停记录、剪贴板关着时照样要看，放在最前面
        PasteQueueHost.ClipboardChanged();
        var sequence = PInvoke.GetClipboardSequenceNumber();
        if (!late && !Wanted())
        {
            // 暂停时复制的：恢复以后也不算
            _seenSequence = sequence;
            return;
        }

        if (sequence == _ownSequence || sequence == _seenSequence)
        {
            return;
        }

        // 拿不到写入方的窗口时按复制那一刻的前台算来源（等完再看前台，用户可能已经切走了）。
        _foregroundAtCopy = Foreground.Get();
        if (_settling)
        {
            // 正在等的那一轮会看到序号又变了，接着等。
            return;
        }

        _settling = true;
        _ = SettleThenProcessAsync();
    }

    /// <summary>
    /// 用户在托盘「暂停记录」时连复制即译一起停（REVIEW R57，照 mac 的 isUserPaused：那一处 guard 在 onText 之前，暂停了就不译）；
    /// 划词自己发的那次 Ctrl+C 也不算用户的复制。剪贴板功能关着时照样监听：只为复制即译（每次复制、连按两下 Ctrl+C 两档，PLAN-v29 T3），
    /// 只是不入库（照 mac 的 records）；两样都用不上就连读都不读（照 mac 的 stop()）。
    /// </summary>
    private bool Wanted() =>
        !Paused && !_selectionPaused &&
        (!Suspended ||
         ((SettingsService.Current.CopyTranslate || SettingsService.Current.TranslateCopyTwice) && Features.IsOn(Feature.Translate)));

    private async Task SettleThenProcessAsync()
    {
        try
        {
            var seen = PInvoke.GetClipboardSequenceNumber();
            var unread = 0;
            for (var waited = 0; ; waited += SettleMs)
            {
                if (waited >= MaxSettleMs)
                {
                    if (_late is { Arrived: true })
                    {
                        // 划词晚到的那一下：对面还忙着也得放回，留着的话下一次复制会被它换掉
                        Process();
                        return;
                    }

                    // ponytail: 5 秒还没等到就放过这一次，不重试；真有程序一次复制要忙更久再按它的进程放宽
                    _seenSequence = PInvoke.GetClipboardSequenceNumber();
                    Log.Info("clipboard.skip-unsettled");
                    return;
                }

                await Task.Delay(SettleMs);
                var now = PInvoke.GetClipboardSequenceNumber();
                if (now != seen)
                {
                    seen = now;
                    continue;
                }

                // 发一个空消息最多等 100 ms，在后台线程等，不卡界面
                if (await Task.Run(() => ClipboardFormats.OwnerBusy()))
                {
                    continue;
                }

                // 打不开（别的剪贴板工具正读着）、说有却没给（分两步写的程序）：不当成看过了，过一会儿再读
                // （以前这一次就没记下来；mac ClipboardWatcher：什么都没读到不认账，连着 3 轮都空才算）
                if (Process(lastTry: ++unread >= MaxUnreadRounds))
                {
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            // 以前在窗口过程里同步跑，出错由 HiddenWindow 记 wndproc.exception；现在是没人等的任务，自己记
            Log.Error("clipboard.process-failed", ex);
        }
        finally
        {
            _settling = false;
        }
    }

    /// <summary>看一次剪贴板：该记的记、该译的译。读不出来、又不是最后一次时返回 false（调用方过一会儿再来）。</summary>
    private bool Process(bool translates = true, bool lastTry = true)
    {
        // 等的这段时间里可能暂停了、开始划词了、功能关了，或者是本 App 刚写的、划词之前已经补看过的：再看一遍。
        var sequence = PInvoke.GetClipboardSequenceNumber();
        if (_late is { Arrived: true } late)
        {
            _late = null;
            ReturnLateCopy(late, sequence);
            return true;
        }

        if (!Wanted() || sequence == _ownSequence || sequence == _seenSequence)
        {
            _seenSequence = sequence;
            return true;
        }

        var timer = new StepTimer();
        _readExe = null;
        bool looked;
        try
        {
            looked = Look(translates, lastTry, timer);
        }
        finally
        {
            if (timer.Total is var total and > SlowReadMs)
            {
                var (step, ms) = timer.Slowest;
                Log.Warn($"clipboard.slow-read ms={total} step={step} step-ms={ms} kinds={PInvoke.CountClipboardFormats()} from={Log.Exe(_readExe)}");
            }
        }

        if (looked)
        {
            // 延迟渲染的内容要的时候才算写进去，那一下序号也会加：按读完、还没关剪贴板那一刻的算
            _seenSequence = Math.Max(sequence, ClipboardFormats.ReadSequence);
        }

        return looked;
    }

    private bool Look(bool translates, bool lastTry, StepTimer timer)
    {
        var records = !Suspended;

        // 「忽略下一次复制」（PLAN-v40 R202，mac 8dc4b540 U6）：在排除的应用、隐私标记之前看——点了它再去密码管理器里复制密码（正是要用它的时候），
        // 这一次算用掉；别的程序清空剪贴板（一个格式都没有）不算一次复制
        if (SkipsNextCopy && records && PInvoke.CountClipboardFormats() > 0)
        {
            SkipsNextCopy = false;
            Log.Info("clipboard.skip-next");
            SkippedNext?.Invoke();
            return true;
        }

        // 来源和排除的应用排在打开剪贴板之前：排除的应用复制的东西一个格式都不读，不让它现画图（issue #68）。
        var (exe, name, pid) = ClipboardFormats.Source(_foregroundAtCopy);
        _readExe = exe;
        timer.Mark("source");
        if (IsExcluded(exe))
        {
            Log.Info($"clipboard.skip-excluded from={Log.Exe(exe)}");
            return true;
        }

        // 一次更新只开一次剪贴板：隐私标记和内容一起读（第二版 §2 P3）。只为复制即译时只读文字。
        var capture = ClipboardFormats.Capture(textOnly: !records, timer);
        if (capture is null || capture.Unread)
        {
            if (lastTry)
            {
                Log.Info($"clipboard.skip-unread opened={capture is not null}");
            }

            return lastTry;
        }

        if (capture.IsPrivate)
        {
            Log.Info("clipboard.skip-private");
            return true;
        }

        var read = capture.Content;
        if (read is null)
        {
            if (capture.TextTooLarge && records)
            {
                _skippedTooLarge++;
                Log.Info("clipboard.skip-too-large");
            }
            else if (capture.ImageTooLarge && records)
            {
                _skippedImages++;
                Log.Info("clipboard.skip-image-too-large");
            }

            return true;
        }

        // 在本 App 自己的窗口里复制的：没有来源、不触发复制即译（mac-clipboard §2「来源」）。
        var ownWindow = pid == (uint)Environment.ProcessId;
        if (ownWindow)
        {
            exe = null;
            name = null;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        switch (read.Kind)
        {
            case ClipKind.Text:
                var text = read.Text ?? string.Empty;
                if (SettingsService.Current.ClipboardBlockSensitive && SensitiveText.LooksSensitive(text))
                {
                    Log.Info("clipboard.skip-sensitive");
                    if (records)
                    {
                        _skippedSensitive++;
                    }

                    return true;
                }

                if (records)
                {
                    Store.Record(new ClipEntry
                    {
                        Kind = ClipKind.Text,
                        Text = text,
                        SourceExe = exe,
                        SourceName = name,
                        CopiedAt = now,
                    }, read.Html, read.Rtf);
                    timer.Mark("record");
                }

                if (!ownWindow && translates)
                {
                    TextCopied?.Invoke(text);
                    timer.Mark("translate");
                }

                break;
            case ClipKind.Files:
                if (!records)
                {
                    break;
                }

                Store.Record(new ClipEntry
                {
                    Kind = ClipKind.Files,
                    FilePaths = read.FilePaths,
                    SourceExe = exe,
                    SourceName = name,
                    CopiedAt = now,
                });
                break;
            case ClipKind.Image when read.ImageData is not null:
                if (!records)
                {
                    break;
                }

                _ = SaveImageAsync(read, exe, name);
                break;
        }

        return true;
    }

    /// <summary>本 App 刚写进剪贴板：监听收到同一个序号就跳过。</summary>
    public void MarkOwnWrite() => _ownSequence = PInvoke.GetClipboardSequenceNumber();

    /// <summary>划词取词期间暂停（那次 Ctrl+C 和还原都不是用户的复制）。</summary>
    public void PauseForSelection()
    {
        RecordPending();
        _late = null;
        _selectionPaused = true;
    }

    /// <summary>
    /// 借剪贴板之前补看一眼：刚复制、还在等它稳下来的那一次先记下，不触发复制即译。不然借完放回去的那一份算自己写的，刚复制的就再也进不了历史
    /// （mac ClipboardWatcher.pause → poll(translates: false)）。
    /// </summary>
    public void RecordPending()
    {
        if (!_settling)
        {
            _foregroundAtCopy = Foreground.Get();
        }

        NoteLateCopy();
        Process(translates: false);
    }

    /// <summary>
    /// 过一会儿再看这一轮要不要放回：上一次没放成的、接手了又没用上的（ClipboardFormats.PutBack / CaptureSnapshot）。打不开剪贴板只试一下，不卡界面。
    /// （ClipboardFormats 整个是 unsafe 的，里面不能 await。）
    /// </summary>
    internal static async Task ReturnAgainAsync(int round, int delay)
    {
        await Task.Delay(delay);
        ClipboardFormats.ReturnDue(round, attempts: 1);
    }

    /// <summary>借来写了自己的东西之后 1 秒，把原来的放回去（mac Paster.restoreLater，三处共用：片段展开、划词、按住说话）。</summary>
    public static async Task ReturnLaterAsync(ClipboardSnapshot snapshot, uint written)
    {
        var round = ClipboardFormats.Lend(snapshot, written);
        await Task.Delay(ClipboardBorrow<ClipboardSnapshot>.RestoreDelayMs);
        ClipboardFormats.ReturnDue(round);
    }

    public void ResumeAfterSelection()
    {
        _selectionPaused = false;
        _ownSequence = PInvoke.GetClipboardSequenceNumber();
    }

    // ---- 划词的 Ctrl+C 晚到（PLAN-v70 §8）：等到点了剪贴板没动，慢的程序（大文档的 Office、远程桌面、卡着的浏览器）过一会儿才处理那一下，
    // 会把用户原来复制的盖掉、还当成用户复制的记进历史、触发复制即译。所以放手以后再盯一小段。

    /// <summary>放手以后再盯多久。</summary>
    private const int LateCopyMs = 1500;

    private LateCopy? _late;

    /// <summary>还在盯着上一次划词的 Ctrl+C：这时又划词，对面欠着的不止一下，取到字以后也要接着盯。</summary>
    public bool AwaitingLateCopy => _late is not null;

    /// <summary>
    /// 从现在起盯 <see cref="LateCopyMs"/>：剪贴板换成了取词那个程序写的、这期间用户没自己按过复制，就把 snapshot 再放回一次，不记、不翻。
    /// ponytail: 只听得到键盘的 Ctrl+C / X / Insert；划完词 1.5 秒内在同一个程序里用鼠标点菜单复制，会被当成晚到的那一下放回去。
    /// </summary>
    public async Task WatchLateCopyAsync(ClipboardSnapshot snapshot, HWND target)
    {
        var late = new LateCopy(snapshot, PInvoke.GetClipboardSequenceNumber(), target);
        _late = late;
        ModifierTapListener.RawKey += late.OnKey;
        await Task.Delay(LateCopyMs);
        ModifierTapListener.RawKey -= late.OnKey;
        // 到了、正等它写完的，由 Process 放回
        if (_late == late && !late.Arrived)
        {
            _late = null;
        }
    }

    /// <summary>剪贴板变了：是晚到的那一下就记着（等它写完再放回）。别的程序、用户自己复制的：那就是用户的，不盯了。</summary>
    private bool NoteLateCopy()
    {
        if (_late is not { } late || PInvoke.GetClipboardSequenceNumber() == late.Before)
        {
            return false;
        }

        if (late.UserCopied || !ClipboardFormats.WrittenBy(late.Target))
        {
            if (late.Arrived)
            {
                ClipboardFormats.EndBorrow();
            }

            _late = null;
            return false;
        }

        late.Arrived = true;
        ClipboardFormats.ResumeBorrow(late.Before);
        return true;
    }

    private void ReturnLateCopy(LateCopy late, uint sequence)
    {
        // 拷来的正好就是原来那段字：不用换，原来那份的格式也都还在
        var same = late.Snapshot.Text is { } text && ClipboardFormats.ReadPlainText() == text;
        var returned = same || ClipboardFormats.RestoreSnapshot(late.Snapshot);
        if (same)
        {
            ClipboardFormats.EndBorrow();
        }
        else if (!returned)
        {
            _ = ReturnLaterAsync(late.Snapshot, sequence);
        }

        MarkOwnWrite();
        Log.Info($"selection.late-copy same={same} returned={returned}");
    }

    private sealed class LateCopy(ClipboardSnapshot snapshot, uint before, HWND target)
    {
        public ClipboardSnapshot Snapshot => snapshot;

        /// <summary>放手那一刻的序号。</summary>
        public uint Before => before;

        /// <summary>取词的那扇窗口。</summary>
        public HWND Target => target;

        public bool Arrived { get; set; }

        public bool UserCopied { get; private set; }

        /// <summary>真键盘的按键（我们自己发的那一下 Raw Input 滤掉了）。</summary>
        public void OnKey(uint key, bool up)
            => UserCopied |= !up && key is 0x43 /* C */ or 0x58 /* X */ or 0x2D /* Insert */ && PInvoke.GetAsyncKeyState(0x11) < 0;
    }

    public int EnforceLimits() => Store.EnforceLimits();

    public void CommitDeletion() => Store.CommitDeletion();

    public bool IsExcluded(string? exePath)
        => ClipboardSourceRules.IsExcluded(exePath, SettingsService.Current.ClipboardExcludedApps);

    private async Task SaveImageAsync(ClipboardRead read, string? exe, string? name)
    {
        var data = read.ImageData!;
        var png = read.ImageIsPng;
        var decoded = await Task.Run(async () =>
            png ? await ImageCodec.ReadPngAsync(data) : await ImageCodec.DibToPngAsync(data));
        if (decoded is not { } image)
        {
            Log.Warn("clipboard.image-decode-failed");
        }
        else if (await Store.RecordImageAsync(image.Png, image.Width, image.Height, exe, name))
        {
            OcrQueue.Kick();
            return;
        }

        if (read.FilePaths is { } files)
        {
            // 图和文件一起来、图没存成：退回记文件，不能两头都没记（mac ClipboardWatcher）
            Store.Record(new ClipEntry
            {
                Kind = ClipKind.Files,
                FilePaths = files,
                SourceExe = exe,
                SourceName = name,
                CopiedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            });
            return;
        }

        _skippedImages++;
    }
}
