// 剪贴板采集：收到 WM_CLIPBOARDUPDATE 后按 PLAN §6.1 的顺序判断
// （自家写入 → 隐私格式 → 来源 → 排除的应用 → 内容），再交给 ClipboardStore。
// 图片解码放后台，结果回 UI 线程再入库（库和列表只在 UI 线程用）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal sealed class ClipboardService
{
    private Database? _database;
    private long _ownSequence;
    private bool _selectionPaused;

    public static ClipboardService? Instance { get; private set; }

    public ClipboardStore Store { get; private set; } = null!;

    public Database Database => _database!;

    /// <summary>用户在托盘菜单暂停记录：不存盘，重启后恢复记录。</summary>
    public bool Paused { get; set; }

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

    /// <summary>取走攒下的没记下来的条数（剪贴板面板呼出时）。</summary>
    public (int Sensitive, int TooLarge) TakeSkipped()
    {
        (int Sensitive, int TooLarge) skipped = (_skippedSensitive, _skippedTooLarge);
        _skippedSensitive = 0;
        _skippedTooLarge = 0;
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

    public void OnClipboardUpdate()
    {
        // 用户在托盘「暂停记录」时连复制即译一起停（REVIEW R57，照 mac 的 isUserPaused：
        // 那一处 guard 在 onText 之前，暂停了就不译）；划词自己发的那次 Ctrl+C 也不算用户的复制。
        if (Paused || _selectionPaused)
        {
            return;
        }

        // 剪贴板功能关着时照样监听：只为复制即译（每次复制、连按两下 Ctrl+C 两档，PLAN-v29 T3），只是不入库（REVIEW R57，照 mac 的 records）。
        var records = !Suspended;
        var copyTranslates = SettingsService.Current.CopyTranslate || SettingsService.Current.TranslateCopyTwice;
        if (!records && !(copyTranslates && Features.IsOn(Feature.Translate)))
        {
            // 两样都用不上：照 mac 的 stop()，连读都不读。
            return;
        }

        var sequence = PInvoke.GetClipboardSequenceNumber();
        if (sequence == _ownSequence)
        {
            return;
        }

        // 一次更新只开一次剪贴板：隐私标记和内容一起读（第二版 §2 P3）。
        var capture = ClipboardFormats.Capture();
        if (capture is null)
        {
            return;
        }

        if (capture.IsPrivate)
        {
            Log.Info("clipboard.skip-private");
            return;
        }

        var (exe, name, pid) = ClipboardFormats.Source();
        if (IsExcluded(exe))
        {
            Log.Info("clipboard.skip-excluded");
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

                if (!ownWindow)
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
            Log.Warn("clipboard.image-decode-failed");
            return;
        }

        await Store.RecordImageAsync(image.Png, image.Width, image.Height, exe, name);
        OcrQueue.Kick();
        Log.Info($"clipboard.record kind=image count={Store.Count}");
    }
}
