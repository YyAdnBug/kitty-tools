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

    /// <summary>写入方一直忙、剪贴板一直在变：最多等这么久，过了这一次不读（读一个卡住的程序的延迟格式会把界面一起卡住）。</summary>
    private const int MaxSettleMs = 5000;

    private Database? _database;
    private long _ownSequence;
    private bool _selectionPaused;
    private bool _settling;
    private HWND _foregroundAtCopy;

    /// <summary>这一次是 RecordCurrent 叫来的：只记、不触发复制即译。</summary>
    private bool _quiet;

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
    /// 剪贴板里现有的那一条也记下（只在新装第一次开引导时，ShellRuntime；mac ClipboardWatcher.recordCurrent）：引导请他按 Alt + C
    /// 「看看你复制过什么」，第一次打开不能是空的。平时启动把现有的当看过了（Start 对齐了序号），这里拨成一个不可能的序号、照平时那条路走，
    /// 隐私标记、疑似密钥、排除的应用这些过滤都在。来源只认写剪贴板的那个窗口，不拿此刻的前台（安装程序、资源管理器）凑数；
    /// 不是刚复制的，不触发复制即译。
    /// </summary>
    public void RecordCurrent()
    {
        _ownSequence = -1;
        _foregroundAtCopy = default;
        _quiet = true;
        SettleSoon();
    }

    /// <summary>
    /// WM_CLIPBOARDUPDATE。不在这里读（issue #68）：CAD 这类程序一次复制分几步写剪贴板，中间忙着不回消息；
    /// 这时打开剪贴板、要它现画一张图（延迟渲染），就会占着剪贴板干等，它下一步打不开剪贴板，图元那一份写不进去，
    /// 粘贴出来只剩图片。所以先等剪贴板稳下来、写入方回到消息循环，再读。
    /// </summary>
    public void OnClipboardUpdate()
    {
        // 粘贴队列（PLAN-v40 R201）：剪贴板换成了不是队列写的那一份就停；暂停记录、剪贴板关着时照样要看，放在最前面
        PasteQueueHost.ClipboardChanged();
        if (!Wanted() || PInvoke.GetClipboardSequenceNumber() == _ownSequence)
        {
            return;
        }

        // 拿不到写入方的窗口时按复制那一刻的前台算来源（等完再看前台，用户可能已经切走了）。
        _foregroundAtCopy = Foreground.Get();
        _quiet = false;
        SettleSoon();
    }

    private void SettleSoon()
    {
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
            for (var waited = 0; ; waited += SettleMs)
            {
                if (waited >= MaxSettleMs)
                {
                    // ponytail: 5 秒还没等到就放过这一次，不重试；真有程序一次复制要忙更久再按它的进程放宽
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
                if (!await Task.Run(() => ClipboardFormats.OwnerBusy()))
                {
                    break;
                }
            }

            Process();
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

    private void Process()
    {
        // 等的这段时间里可能暂停了、开始划词了、功能关了，或者是本 App 刚写的：再看一遍。
        if (!Wanted() || PInvoke.GetClipboardSequenceNumber() == _ownSequence)
        {
            return;
        }

        var records = !Suspended;

        // 「忽略下一次复制」（PLAN-v40 R202，mac 8dc4b540 U6）：在排除的应用、隐私标记之前看——点了它再去密码管理器里复制密码（正是要用它的时候），
        // 这一次算用掉；别的程序清空剪贴板（一个格式都没有）不算一次复制
        if (SkipsNextCopy && records && PInvoke.CountClipboardFormats() > 0)
        {
            SkipsNextCopy = false;
            Log.Info("clipboard.skip-next");
            SkippedNext?.Invoke();
            return;
        }

        // 来源和排除的应用排在打开剪贴板之前：排除的应用复制的东西一个格式都不读，不让它现画图（issue #68）。
        var (exe, name, pid) = ClipboardFormats.Source(_foregroundAtCopy);
        if (IsExcluded(exe))
        {
            Log.Info("clipboard.skip-excluded");
            return;
        }

        // 一次更新只开一次剪贴板：隐私标记和内容一起读（第二版 §2 P3）。只为复制即译时只读文字。
        var capture = ClipboardFormats.Capture(textOnly: !records);
        if (capture is null)
        {
            return;
        }

        if (capture.IsPrivate)
        {
            Log.Info("clipboard.skip-private");
            return;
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

            return;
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

                    return;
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
                    Log.Info($"clipboard.record kind=text count={Store.Count}");
                }

                if (!ownWindow && !_quiet)
                {
                    TextCopied?.Invoke(text);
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
                Log.Info($"clipboard.record kind=files count={Store.Count}");
                break;
            case ClipKind.Image when read.ImageData is not null:
                if (!records)
                {
                    break;
                }

                _ = SaveImageAsync(read, exe, name);
                break;
        }
    }

    /// <summary>本 App 刚写进剪贴板：监听收到同一个序号就跳过。</summary>
    public void MarkOwnWrite() => _ownSequence = PInvoke.GetClipboardSequenceNumber();

    /// <summary>划词取词期间暂停（那次 Ctrl+C 和还原都不是用户的复制）。</summary>
    public void PauseForSelection() => _selectionPaused = true;

    public void ResumeAfterSelection()
    {
        _selectionPaused = false;
        _ownSequence = PInvoke.GetClipboardSequenceNumber();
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
            _skippedImages++;
            Log.Warn("clipboard.image-decode-failed");
            return;
        }

        if (!await Store.RecordImageAsync(image.Png, image.Width, image.Height, exe, name))
        {
            _skippedImages++;
            return;
        }

        OcrQueue.Kick();
        Log.Info($"clipboard.record kind=image count={Store.Count}");
    }
}
