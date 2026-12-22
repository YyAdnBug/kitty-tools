// 录屏的入口和收尾：Alt+R / 托盘切换；录制中禁掉系统闲置睡眠；录的窗口关了、磁盘不够了按停止收尾（R8）；停止后放到保存目录，
// 轻提示 + 在资源管理器里显示。启动时看到上次留下的临时文件就挪进保存目录（闪退恢复）。
// PLAN-v6 第 1 批起默认走 WGC + 硬件 H.264；有系统声音 / 麦克风时仍走 GDI 那条（第 2 批再并到 GPU 管线）。
// 录成 GIF（PLAN-v43 R224，mac 0.11.0 issue #73）：录制条上开着「GIF」时这次不录声音、录满 1 分钟自动停；正常停或录满了先照常写成 MP4，
// 再交给 GifService 转、转好删掉 MP4；转不成 / 取消就把 MP4 当录屏存下（同 mac：不边录边编，暂停、闪退恢复都不用另写）。
// ponytail: 转到一半退出，MP4 留在录屏文件夹里（不进截图历史），同 mac「下次启动找回成录屏」差不多；要退出前转完得让退出等它。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class RecordingHost
{
    private static IVideoRecorder? _recorder;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _diskTimer;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _gifTimer;
    private static long _startedAt;

    public static bool IsRecording => _recorder is not null;

    /// <summary>录屏暂停着（PLAN-v26 V1）。</summary>
    public static bool IsPaused => _recorder?.Paused == true;

    private static long _pausedAt;
    private static long _pausedTotal;

    /// <summary>这段录屏藏起的桌面图标（PLAN-v11 F6），停下时显示回来。</summary>
    private static IDisposable? _desktopIcons;

    public static string? LiveNote => _recorder?.LiveNote;

    /// <summary>这一段录不录系统声音（开录时的设置；录制条上的图标，PLAN-v9 R7）。</summary>
    public static bool WithSystemAudio { get; private set; }

    /// <summary>这一段录不录麦克风（开录时的设置，权限被拒就是 false）。</summary>
    public static bool WithMicrophone { get; private set; }

    /// <summary>这一段录成 GIF（开录时录制条上的「GIF」开着）：录制条上换成「GIF」小标，停下后转成 GIF。</summary>
    public static bool AsGif { get; private set; }

    public static string? LastPath { get; private set; }

    public static event Action? Changed;

    /// <summary>
    /// 录屏、录音存到哪（PLAN-v44 复查：照 mac 和截图共用一个「保存到」，ScreenshotSaveFolder）：
    /// ① 以前在录制页单独选过的文件夹（RecordDirectory，升级上来的）照旧用它——设置 › 录制「保存到」下面一行看得见、能改成同一个，不悄悄丢；
    /// ② 选过截图的「快速保存到」就存那里；③ 都没选过时「视频」里的「Screen Recordings」（同系统的截图工具；截图的默认是「屏幕截图」）。
    /// </summary>
    public static string Folder
    {
        get
        {
            var settings = SettingsService.Current;
            if (!string.IsNullOrWhiteSpace(settings.RecordDirectory))
            {
                return settings.RecordDirectory;
            }

            return string.IsNullOrWhiteSpace(settings.ScreenshotSaveFolder) ? DefaultFolder : settings.ScreenshotSaveFolder;
        }
    }

    /// <summary>两边都没选过时录屏、录音的位置：「视频」里的「Screen Recordings」。</summary>
    public static string DefaultFolder
    {
        get
        {
            var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            return Path.Combine(
                string.IsNullOrEmpty(videos) ? Paths.DataDirectory : videos, "Screen Recordings");
        }
    }

    /// <summary>计时「0:42」「1:02:03」（同 mac ScreenRecorder.clock、顶部胶囊；以前过了一小时写成「75:03」）。</summary>
    public static string Elapsed => CapsuleActivities.Clock(ElapsedMs / 1000);

    /// <summary>已录的毫秒数，不算暂停的时间（同 AudioHost）。</summary>
    public static long ElapsedMs
    {
        get
        {
            if (!IsRecording)
            {
                return 0;
            }

            var elapsed = Environment.TickCount64 - _startedAt - _pausedTotal;
            if (IsPaused)
            {
                elapsed -= Environment.TickCount64 - _pausedAt;
            }

            return Math.Max(0, elapsed);
        }
    }

    /// <summary>
    /// 暂停 / 继续录屏（PLAN-v26 V1，同 mac 0.10.3）：暂停时不录画面和声音、不占麦克风、放开「别睡眠」；计时不算暂停的时间。
    /// </summary>
    public static void TogglePause()
    {
        if (_recorder is not { } recorder)
        {
            return;
        }

        if (recorder.Paused)
        {
            recorder.Paused = false;
            _pausedTotal += Environment.TickCount64 - _pausedAt;
            SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired);
            // 暂停中锁过屏、睡过：摄像头那时停了，再开
            RecordCamera.Resume();
            Log.Info("record.resumed");
        }
        else
        {
            _pausedAt = Environment.TickCount64;
            recorder.Paused = true;
            SetThreadExecutionState(EsContinuous);
            // 点按圈、按键胶囊暂停时收起（同 mac）
            RecordingEffects.Clear();
            Log.Info("record.paused");
        }

        RecordingFrame.SetRecordingPaused(recorder.Paused);

        RecordingHud.RefreshPause();
        Changed?.Invoke();
    }

    /// <summary>
    /// 全局动作「暂停 / 继续录制」（recordPause，PLAN-v26 V2）：在录屏就暂停 / 继续录屏，在录音就暂停 / 继续录音（待录时不算在录）；
    /// 都没在录时提示一句。
    /// </summary>
    public static void TogglePauseAny()
    {
        if (IsRecording)
        {
            TogglePause();
        }
        else if (AudioHost.IsRecording && !AudioHost.IsArmed)
        {
            if (AudioHost.IsPaused)
            {
                AudioHost.Resume();
            }
            else
            {
                AudioHost.Pause();
            }

            AudioHud.RefreshPause();
        }
        else
        {
            NoticeHost.Show(T("没有在录制"), T("录屏或录音时按它暂停、再按继续"), NoticeTone.Normal);
        }
    }

    public static void Toggle()
    {
        if (IsRecording)
        {
            Stop();
            return;
        }

        // 倒数中（含等摄像头）再按一次：取消（同 mac screenRecord）
        if (RecordingCountdown.Active)
        {
            RecordingCountdown.Cancel();
            return;
        }

        // 录屏和录音同时只录一个（mac recordingBlocker）：正在录音就说一声、不开。录音待录不算在录，真开录屏时收掉它（Start）
        if (AudioHost.IsRecording)
        {
            NoticeHost.Show(T("正在录音"), T("先停止这一段再录"), NoticeTone.Warning);
            return;
        }

        // 没在录：先开截图遮罩选区域（和截图同一套），Enter 后倒数 3 秒开始。
        ScreenshotSession.Start(ScreenshotMode.Record);
    }

    /// <summary>要录音时先问一声：正在录屏（含倒数）就说「正在录屏 · 先停止这一段再录」、交回 true（mac recordingBlocker）。</summary>
    public static bool RefusesAudio()
    {
        if (!IsRecording && !RecordingCountdown.Active)
        {
            return false;
        }

        NoticeHost.Show(T("正在录屏"), T("先停止这一段再录"), NoticeTone.Warning);
        return true;
    }

    /// <summary>选区确认、倒数结束后真正开始录。</summary>
    public static void StartRegion(PixelBounds region) => Start(region, IntPtr.Zero);

    /// <summary>录一个窗口本身（选区遮罩里单击窗口取整窗时走这条）。</summary>
    public static void StartWindow(IntPtr hwnd)
    {
        if (_recorder is not null || hwnd == IntPtr.Zero)
        {
            return;
        }

        if (!PInvoke.GetWindowRect(new HWND(hwnd), out var rect))
        {
            RecordingFrame.Hide();
            RecordCamera.Close();
            NoticeHost.Show(T("没能开始录屏"), T("拿不到这个窗口的位置"), NoticeTone.Error);
            RecordingAccess.OpenPendingPage();
            return;
        }

        Start(new PixelBounds(rect.left, rect.top, rect.right, rect.bottom), hwnd);
    }

    private static void Start(PixelBounds region, IntPtr window)
    {
        if (_recorder is not null)
        {
            return;
        }

        // 提醒的长提示音别录进去（PLAN-v16 E2）
        ReminderSound.Stop();
        var settings = SettingsService.Current;
        // 录成 GIF：这次不录声音（两个声音开关自己记的值不动）
        var gif = settings.RecordGif;
        var systemSound = settings.RecordSystemSound && !gif;
        var microphone = settings.RecordMicrophone && !gif;
        // 录一块区域时整段藏起桌面图标（PLAN-v11 F6）；录一扇窗口时画面里本来就没有桌面。
        var icons = window == IntPtr.Zero ? DesktopIcons.HideIfEnabled() : null;
        IVideoRecorder? recorder;
        string? error;
        string? note;
        recorder = window != IntPtr.Zero
            ? WgcRecorder.StartWindow(
                window, settings.RecordFps, Folder,
                systemSound, microphone, out error, out note)
            : WgcRecorder.StartRegion(
                region, settings.RecordFps, Folder,
                systemSound, microphone, out error, out note);
        if (recorder is null)
        {
            Log.Warn($"record.wgc-fallback {error}");
            recorder = GdiMp4Recorder.StartRegion(
                region, settings.RecordFps, Folder,
                systemSound, microphone, out error, out note);
        }

        if (recorder is null)
        {
            icons?.Dispose();
            RecordingFrame.Hide();
            RecordingHud.Hide();
            RecordCamera.Close();
            NoticeHost.Show(T("没能开始录屏"), error ?? T("未知原因"), NoticeTone.Error);
            RecordingAccess.OpenPendingPage();
            return;
        }

        _desktopIcons = icons;

        // 待录的录音控制条（还没开始录）：真正开录屏的那一刻收掉（同 mac：待录不算在录、不挡录屏）
        if (AudioHost.IsArmed)
        {
            AudioHost.Stop();
        }

        var microphoneDenied = recorder is WgcRecorder { MicrophoneDenied: true } ||
                               recorder is GdiMp4Recorder { MicrophoneDenied: true };
        WithSystemAudio = systemSound;
        WithMicrophone = microphone && !microphoneDenied;
        AsGif = gif;

        if (microphoneDenied)
        {
            // 开录前看过系统的开关（RecordingAccess.RefusesMicrophone），设备还是报「拒绝访问」：同一句话、同样录完打开设置页
            RecordingAccess.TurnMicrophoneOff();
            if (RecordCameraRules.DeniedNotice(microphone: true, camera: false) is { } denied)
            {
                NoticeHost.Show(denied.Title, denied.Detail, NoticeTone.Warning, NoticeActions.SystemSettings(RecordingAccess.MicrophonePage));
            }
        }
        else if (note is not null)
        {
            NoticeHost.Show(T("这段录屏没有完整声音"), note, NoticeTone.Warning);
        }

        _recorder = recorder;
        _startedAt = Environment.TickCount64;
        _pausedTotal = 0;
        SettingsService.Current.RecordingTempPath = recorder.TemporaryPath;
        SettingsService.Save();
        SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired);
        RecordingFrame.Show(region, window);
        RecordCamera.Recording(region, window);
        RecordingHud.Show(region);
        if (SettingsService.Current.RecordClicks || SettingsService.Current.RecordKeys)
        {
            InputHooks.ShortcutsOnly = SettingsService.Current.RecordKeysShortcutsOnly;
            InputHooks.Start(
                (x, y, down, right) =>
                {
                    if (SettingsService.Current.RecordClicks && !IsPaused && (!down || ShowsClick(x, y)))
                    {
                        RecordingEffects.Click(x, y, down, right);
                    }
                },
                text =>
                {
                    if (SettingsService.Current.RecordKeys && !IsPaused)
                    {
                        RecordingEffects.Key(text);
                    }
                });
        }

        WatchForInterruptions(recorder);
        // 开录不另出提示（同 mac：录制条上已经在走，读屏念「开始录屏」）；有问题的声音照上面出警告
        Log.Info($"record.begin gif={gif} camera={RecordCamera.IsShown}");
        Changed?.Invoke();
    }

    /// <summary>
    /// 点在自己的窗口上画不画圈（mac InputOverlay.showsClick(onOwnWindow:)）：录不进画面的（录制控制条、角落卡、小窗的悬停控件）和摄像头小窗上
    /// 不画——画面里那个位置没有它们，凭空多一个圈，点 ■ 时还会留在最后一帧里。别的程序的窗口、自己录得进去的窗口照画。
    /// </summary>
    private static unsafe bool ShowsClick(int x, int y)
    {
        var handle = (IntPtr)PInvoke.GetAncestor(
            PInvoke.WindowFromPoint(new System.Drawing.Point(x, y)), Windows.Win32.UI.WindowsAndMessaging.GET_ANCESTOR_FLAGS.GA_ROOT).Value;
        return handle == IntPtr.Zero || !ElementFinder.IsOwn(handle) ||
               (handle != CameraBubble.Handle && GetWindowDisplayAffinity(handle, out var affinity) && affinity == 0);
    }

    public static void Stop() => StopCore(null, gifLimit: false);

    /// <summary>中途出事（R8）：和点停止走同一条收尾、保存已录的部分，原因写进「录屏已保存」的提示（同 mac 的结果岛）。</summary>
    public static void StopFor(string reason)
    {
        Log.Info($"record.interrupted {reason}");
        StopCore(reason, gifLimit: false);
    }

    /// <summary>
    /// R8（照 mac ScreenRecorder）：录的窗口关了 / 录的屏断开了（WGC 的 GraphicsCaptureItem.Closed），
    /// 保存目录所在的盘剩不到 1 GB（每 10 s 看一次）——都按停止收尾。锁屏、睡眠在 ShellRuntime。
    /// </summary>
    private static void WatchForInterruptions(IVideoRecorder recorder)
    {
        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (recorder is WgcRecorder wgc && queue is not null)
        {
            wgc.SourceClosed += () => queue.TryEnqueue(() =>
            {
                if (ReferenceEquals(_recorder, wgc))
                {
                    StopFor(wgc.RecordsWindow ? T("录的窗口关了，已自动停止") : T("屏幕有变化，已自动停止"));
                }
            });
        }

        if (queue is null)
        {
            return;
        }

        _diskTimer = queue.CreateTimer();
        _diskTimer.Interval = TimeSpan.FromSeconds(10);
        _diskTimer.IsRepeating = true;
        _diskTimer.Tick += (_, _) =>
        {
            if (ReferenceEquals(_recorder, recorder) && !HasRoomFor(recorder.TemporaryPath))
            {
                StopFor(T("磁盘剩余不到 1 GB，已自动停止"));
            }
        };
        _diskTimer.Start();

        // 录成 GIF：录满 1 分钟自动停（暂停的时间不算，ElapsedMs 本来就不算）
        if (AsGif)
        {
            _gifTimer = queue.CreateTimer();
            _gifTimer.Interval = TimeSpan.FromSeconds(1);
            _gifTimer.IsRepeating = true;
            _gifTimer.Tick += (_, _) =>
            {
                if (ReferenceEquals(_recorder, recorder) && ElapsedMs >= GifRules.MaxSeconds * 1000L)
                {
                    Log.Info("record.gif-limit");
                    StopCore(null, gifLimit: true);
                }
            };
            _gifTimer.Start();
        }
    }

    internal static bool HasRoomFor(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            return string.IsNullOrEmpty(root) || RecorderRules.HasRoom(new DriveInfo(root).AvailableFreeSpace);
        }
        catch (Exception ex)
        {
            // 读不到剩余空间（网络盘之类）就不拦。
            Log.Warn($"record.disk-check {ex.GetType().Name}");
            return true;
        }
    }

    private static void StopWatching()
    {
        _diskTimer?.Stop();
        _diskTimer = null;
        _gifTimer?.Stop();
        _gifTimer = null;
    }

    /// <param name="gifLimit">录成 GIF 录满了 1 分钟（mac Reason.gifLimit）：照样转 GIF，提示里先说一句。</param>
    private static void StopCore(string? reason, bool gifLimit)
    {
        if (_recorder is not { } recorder)
        {
            return;
        }

        // 时长、麦克风中途断没断，停之前读（mac 结果岛：文件名 · 时长；断过补「后半段没有麦克风声音」）
        var clock = Elapsed;
        var lostMicrophone = WithMicrophone && recorder.LiveNote?.Contains(T("麦克风断开了"), StringComparison.Ordinal) == true;
        _recorder = null;
        StopWatching();
        RecordingHud.Hide();
        RecordingFrame.Hide();
        RecordCamera.HideControls();
        InputHooks.Stop();
        RecordingEffects.Clear();
        var path = recorder.Stop();
        recorder.Dispose();
        // 文件写完了才收小窗：停的那一刻先收的话视频最后几帧没有它（GIF 每一圈结尾闪一下）
        RecordCamera.Close();
        _desktopIcons?.Dispose();
        _desktopIcons = null;
        // 录成 GIF 要转的那段：「进行中」一直记着这个 MP4，转完 / 存完才划掉——转到一半退出的，下次启动按「上次录屏没有正常结束」找回（同 mac）
        var converting = path is not null && AsGif && (reason is null || gifLimit);
        SettingsService.Current.RecordingTempPath = converting ? path : null;
        SettingsService.Save();
        SetThreadExecutionState(EsContinuous);
        IdleReclaimer.Schedule();
        LastPath = path;
        Changed?.Invoke();
        if (path is null)
        {
            NoticeHost.Show(T("录屏失败"), T("没有写出文件"), NoticeTone.Error);
            return;
        }

        // 录成 GIF：正常停或录满了才转（中断的照常存成录屏，角落卡上还能「转成 GIF」，同 mac holdsForGIF）
        if (converting)
        {
            // 没授权的设置页不等转完（mac recorded：录完就打开，再转）
            RecordingAccess.OpenPendingPage();
            _ = FinishAsGifAsync(path, gifLimit, clock);
            return;
        }

        Saved(path, reason, lostMicrophone, clock);
    }

    /// <summary>
    /// 录成的 GIF（mac convertRecording）：转好了删掉 MP4（GifService 已经记历史、出卡片、出提示）；转不成（GifService 先出「没能转成 GIF」）
    /// 或取消了，把 MP4 照常当录屏存下、出视频卡、「已保存录屏 · 文件名 · 时长」。都做完才把「进行中」划掉。
    /// </summary>
    private static async Task FinishAsGifAsync(string video, bool limitReached, string clock)
    {
        var gif = await GifService.ConvertAsync(video, limitReached ? T("GIF 最长 1 分钟，已自动停止") : null);
        if (gif is not null)
        {
            try
            {
                File.Delete(video);
                if (LastPath == video)
                {
                    LastPath = null;
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"record.gif-delete-video {ex.GetType().Name}");
            }

            Log.Info("record.saved-as-gif");
        }
        else
        {
            Saved(video, null, false, clock);
        }

        if (SettingsService.Current.RecordingTempPath == video)
        {
            SettingsService.Current.RecordingTempPath = null;
            SettingsService.Save();
        }
    }

    /// <summary>存成录屏之后：记进截图历史、出角落卡、提示（RecorderRules.ResultText，同 mac）。</summary>
    private static void Saved(string path, string? reason, bool microphoneLost, string clock)
    {
        Log.Info($"record.saved {Path.GetFileName(path)}");
        _ = ShotHistory.RecordFileAsync(path, Core.ShotKind.Video);
        ScreenshotCard.ShowFile(path, Core.ShotKind.Video);
        // 不再自己弹资源管理器（mac 也不弹，PLAN-v8 H14）：提示上给「在资源管理器中显示」「打开」。
        var (title, detail, warning) = RecorderRules.ResultText(true, Path.GetFileName(path), reason, microphoneLost, clock);
        NoticeHost.Show(title, detail, warning ? NoticeTone.Warning : NoticeTone.Normal,
            NoticeActions.Reveal(path), NoticeActions.Open(path));
        RecordingAccess.OpenPendingPage();
    }

    /// <summary>放弃这段录屏：停止、删掉文件。</summary>
    public static void Abandon()
    {
        if (_recorder is not { } recorder)
        {
            return;
        }

        _recorder = null;
        StopWatching();
        RecordingHud.Hide();
        RecordingFrame.Hide();
        RecordCamera.HideControls();
        InputHooks.Stop();
        RecordingEffects.Clear();
        var path = recorder.Stop();
        recorder.Dispose();
        RecordCamera.Close();
        _desktopIcons?.Dispose();
        _desktopIcons = null;
        SettingsService.Current.RecordingTempPath = null;
        SettingsService.Save();
        SetThreadExecutionState(EsContinuous);
        IdleReclaimer.Schedule();
        Changed?.Invoke();
        if (path is not null)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Log.Warn($"record.abandon-delete {ex.GetType().Name}");
            }
        }

        Log.Info("record.abandoned");
        NoticeHost.Show(T("已放弃录屏"), T("没有保存"), NoticeTone.Normal);
        RecordingAccess.OpenPendingPage();
    }

    /// <summary>上次录到一半的文件（闪退恢复）。重封装在线程池上做（REVIEW R51：以前在启动路径的 UI 线程上同步等），做完回 UI 线程提示。</summary>
    public static async Task RecoverOnStartupAsync()
    {
        var temporary = SettingsService.Current.RecordingTempPath;
        if (string.IsNullOrEmpty(temporary) || !File.Exists(temporary))
        {
            return;
        }

        try
        {
            var folder = Folder;
            var path = Path.Combine(folder, RecorderRules.FileName(DateTime.Now));
            await Task.Run(() =>
            {
                Directory.CreateDirectory(folder);
                if (Mp4Remux.TryRemuxWithTimeout(temporary, path))
                {
                    File.Delete(temporary);
                }
                else
                {
                    // 分段 MP4 原样挪过去，至少能放（R23 的退路）。
                    File.Move(temporary, path, overwrite: true);
                }
            });

            // 恢复的这一会儿又开了一段新的录屏：它的临时文件别清掉。
            if (SettingsService.Current.RecordingTempPath == temporary)
            {
                SettingsService.Current.RecordingTempPath = null;
                SettingsService.Save();
            }

            Log.Info($"record.recovered size={(File.Exists(path) ? new FileInfo(path).Length : 0)}");
            NoticeHost.Show(T("上次录屏没有正常结束，已保存"), Path.GetFileName(path), NoticeTone.Normal, NoticeActions.Reveal(path));
        }
        catch (Exception ex)
        {
            Log.Warn($"record.recover-failed {ex.GetType().Name}");
        }
    }

    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);

    [DllImport("kernel32.dll", EntryPoint = "SetThreadExecutionState")]
    private static extern uint SetThreadExecutionStateNative(uint flags);

    private static uint SetThreadExecutionState(uint flags)
        => SetThreadExecutionStateNative(flags);
}
