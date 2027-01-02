// 录屏的入口和收尾：Alt+R / 托盘切换；录制中禁掉系统闲置睡眠；录的窗口关了、屏变了、录制线程自己停了、磁盘不够了按停止收尾（R8）；
// 停止后界面不等：录制线程自己把文件存好（RecordingFile），真存好了才出卡片、说「已保存」（RecordingSaves，PLAN-v66 第二轮）；没存成的照实说、
// 记着临时文件，下次启动接着存。
// PLAN-v6 第 1 批起默认走 WGC + 硬件 H.264；有系统声音 / 麦克风时仍走 GDI 那条（第 2 批再并到 GPU 管线）。
// 录成 GIF（PLAN-v43 R224，mac 0.11.0 issue #73）：录制条上开着「GIF」时这次不录声音、录满 1 分钟自动停；正常停或录满了先照常写成 MP4，
// 再交给 GifService 转、转好删掉 MP4；转不成 / 取消就把 MP4 当录屏存下（同 mac：不边录边编，暂停、闪退恢复都不用另写）。
// ponytail: 转到一半退出，MP4 留在录屏文件夹里（不进截图历史），下次启动说一声「已保存」（同 mac 找回成录屏）；要退出前转完得让退出等它。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static class RecordingHost
{
    private static IVideoRecorder? _recorder;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _watch;
    private static long _startedAt;

    /// <summary>录的那一块在哪块屏上（整块范围、缩放）：录着时变了就收尾。录单个窗口的跟着窗口走，不看（null）。</summary>
    private static (WorkArea Bounds, double Scale)? _screen;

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

    /// <summary>控制条上「放弃」那颗钮的说明：存的那块盘没有回收站（U 盘、网络文件夹）时放弃就是直接删，事先说对。</summary>
    public static string DiscardTip(bool audio, bool armed)
    {
        var recycles = LauncherOpeners.HasBin(Folder);
        if (armed)
        {
            return recycles ? T("再点一次放弃，会移到回收站") : T("再点一次放弃，不会保存");
        }

        return audio
            ? recycles ? T("放弃录音（移到回收站）") : T("放弃录音（不保存）")
            : recycles ? T("放弃录制（移到回收站）") : T("放弃录制（不保存）");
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
            RecordingSaves.KeepAwake();
            // 暂停中锁过屏、睡过：摄像头那时停了，再开
            RecordCamera.Resume();
            Log.Info("record.resumed");
        }
        else
        {
            _pausedAt = Environment.TickCount64;
            recorder.Paused = true;
            RecordingSaves.KeepAwake();
            // 点按圈、按键胶囊暂停时收起，也不画了（同 mac）
            RecordingEffects.Clear();
            RecordPen.Stop();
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

        // 刚叫停、最后几帧还在写（零点零几秒）：连按的第二下不算开新的一段
        if (_halting)
        {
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

        if (RefusesWhileUpdating(T("装好会自动重新打开，之后再录屏")))
        {
            return;
        }

        // 没在录：先开截图遮罩选区域（和截图同一套），Enter 后倒数 3 秒开始。
        ScreenshotSession.Start(ScreenshotMode.Record);
    }

    /// <summary>
    /// 要录音时先问一声（mac recordingBlocker）：正在录屏（含倒数）说「正在录屏 · 先停止这一段再录」，正在装更新说「正在更新」，都交回 true。
    /// </summary>
    public static bool RefusesAudio()
    {
        if (!IsRecording && !RecordingCountdown.Active)
        {
            return RefusesWhileUpdating(T("装好会自动重新打开，之后再录音"));
        }

        NoticeHost.Show(T("正在录屏"), T("先停止这一段再录"), NoticeTone.Warning);
        return true;
    }

    /// <summary>正在装更新（装好会自己重新打开，录到一半会被收掉）：说一声、交回 true。反过来录着时点更新，由 AutoUpdater 挡。</summary>
    internal static bool RefusesWhileUpdating(string detail)
    {
        if (!AutoUpdater.IsBusy)
        {
            return false;
        }

        NoticeHost.Show(T("正在更新"), detail, NoticeTone.Warning);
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
            RecordingHud.Hide();
            RecordCamera.Close();
            NoticeHost.Show(T("没能开始录屏"), T("拿不到这个窗口的位置"), NoticeTone.Error);
            RecordingAccess.OpenPendingPage();
            return;
        }

        Start(new PixelBounds(rect.left, rect.top, rect.right, rect.bottom), hwnd);
    }

    /// <summary>录的那一块（屏幕物理像素）：录完最后一帧从那儿飞到角落（ScreenshotCard.LandAsync）。</summary>
    private static PixelBounds _region;

    private static void Start(PixelBounds region, IntPtr window)
    {
        if (_recorder is not null)
        {
            return;
        }

        _region = region;
        // 提醒的长提示音别录进去（PLAN-v16 E2）
        ReminderSound.Stop();
        var settings = SettingsService.Current;
        // 录成 GIF：这次不录声音（两个声音开关自己记的值不动）
        var gif = settings.RecordGif;
        var systemSound = settings.RecordSystemSound && !gif;
        var microphone = settings.RecordMicrophone && !gif;
        Log.Info($"record.prepare {region.Width}x{region.Height} window={window != IntPtr.Zero} fps={settings.RecordFps} system={systemSound} mic={microphone} " +
                 $"gif={gif} clicks={settings.RecordClicks} keys={settings.RecordKeys} countdown={settings.RecordCountdown}");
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
            Log.Warn($"record.wgc-fallback {L10n.SourceOf(error)}");
            recorder = GdiMp4Recorder.StartRegion(
                region, settings.RecordFps, Folder,
                systemSound, microphone, out error, out note);
        }

        if (recorder is null)
        {
            Log.Error($"record.start-failed {L10n.SourceOf(error)}");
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

        var microphoneDenied = recorder.MicrophoneOpening == MicrophoneOpening.Denied;
        WithSystemAudio = systemSound;
        WithMicrophone = microphone && recorder.MicrophoneOpening == MicrophoneOpening.Opened;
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
        _screen = window == IntPtr.Zero ? ScreenOf(region) : null;
        _startedAt = Environment.TickCount64;
        _pausedTotal = 0;
        RecordingSaves.Begin(recorder.Output, screen: true);
        RecordingSaves.KeepAwake();
        RecordingFrame.Show(region, window);
        RecordCamera.Recording(region, window);
        RecordPen.Open(region, window);
        RecordingHud.Show(region);
        if (SettingsService.Current.RecordClicks || SettingsService.Current.RecordKeys)
        {
            InputOverlay.Open(region, window);
            InputHooks.ShortcutsOnly = SettingsService.Current.RecordKeysShortcutsOnly;
            InputHooks.Start(
                (x, y, button, down) =>
                {
                    // 排队来的，到的时候可能已经停了、暂停了
                    if (SettingsService.Current.RecordClicks && _recorder is { Paused: false } && (!down || ShowsClick(x, y)))
                    {
                        RecordingEffects.Click(x, y, button, down);
                    }
                },
                (name, repeat) =>
                {
                    if (ShowsKeys)
                    {
                        _keys = ShowKeyAsync(_keys, name, repeat);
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
    /// 不画——画面里那个位置没有它们，凭空多一个圈，点 ■ 时还会留在最后一帧里；正在画面上画的那几下也不画（RecordPen）。别的程序的窗口、
    /// 自己录得进去的窗口照画。
    /// </summary>
    private static unsafe bool ShowsClick(int x, int y)
    {
        var handle = (IntPtr)PInvoke.GetAncestor(
            PInvoke.WindowFromPoint(new System.Drawing.Point(x, y)), Windows.Win32.UI.WindowsAndMessaging.GET_ANCESTOR_FLAGS.GA_ROOT).Value;
        return handle == IntPtr.Zero || !ElementFinder.IsOwn(handle) ||
               (handle != CameraBubble.Handle && !RecordPen.Owns(handle) && GetWindowDisplayAffinity(handle, out var affinity) && affinity == 0);
    }

    private static bool ShowsKeys => SettingsService.Current.RecordKeys && _recorder is { Paused: false };

    /// <summary>前一个键显示完了没有：一个等一个，先后不乱。</summary>
    private static Task _keys = Task.CompletedTask;

    /// <summary>最近按下的那个键是不是打在密码框里（正在问的也在这）：按住不放的重复跟着它，不再问。</summary>
    private static Task<bool> _keyInPassword = Task.FromResult(false);

    /// <summary>上一次在密码框里按键是什么时候。</summary>
    private static long _passwordAt;

    /// <summary>
    /// 按了一个键：打在密码框里的不进胶囊（mac InputOverlay.isSecureInput）。mac 只用管自家的密码框（别的程序的系统自己挡着、监听收不到），
    /// 这里问系统的焦点，自家和别的程序一起盖住。按下那一刻就问——等前面的显示完再问，焦点可能已经挪走了。
    /// </summary>
    private static async Task ShowKeyAsync(Task previous, string name, bool repeat)
    {
        if (!repeat)
        {
            _keyInPassword = PasswordFocusedAsync();
        }

        var password = _keyInPassword;
        // 前一个出了错也接着走
        await Task.WhenAny(previous);
        if (await password)
        {
            _passwordAt = Environment.TickCount64;
            return;
        }

        // 紧跟着密码的也不显示：最后一位一打完框就关掉的（PIN），问到时焦点已经不在密码框里
        if (Environment.TickCount64 - _passwordAt >= 500 && ShowsKeys)
        {
            RecordingEffects.Key(name, repeat);
        }
    }

    /// <summary>
    /// 焦点此刻在不在密码框里；0.3 秒问不出来（那个程序卡着）当在：宁可少显示一个键，不把密码录进去。
    /// ponytail: 卡着的程序里每按一个键占一条线程池线程，到 UIA 自己超时（约 2 秒）才放
    /// </summary>
    private static async Task<bool> PasswordFocusedAsync()
    {
        var ask = Task.Run(SnippetTyping.FocusIsPassword);
        return await Task.WhenAny(ask, Task.Delay(300)) != ask || await ask;
    }

    public static void Stop() => StopCore(null, gifLimit: false);

    /// <summary>中途出事（R8）：和点停止走同一条收尾、保存已录的部分，原因写进「录屏已保存」的提示（同 mac 的结果岛）。</summary>
    public static void StopFor(string reason)
    {
        Log.Info($"record.interrupted {reason}");
        StopCore(reason, gifLimit: false);
    }

    private static (WorkArea Bounds, double Scale) ScreenOf(PixelBounds region)
    {
        var (x, y) = (region.Left + region.Width / 2, region.Top + region.Height / 2);
        return (Displays.MonitorBoundsAt(x, y), Displays.AtPoint(x, y).Scale);
    }

    /// <summary>录着时那块屏拔了、挪了、改了分辨率或缩放：停止并保存（mac checkScreen；GDI 那条退路没有别的地方知道）；别的屏变了不管。</summary>
    public static void DisplaysChanged()
    {
        if (_recorder is not null && _screen is { } screen && ScreenOf(_region) != screen)
        {
            StopFor(T("屏幕有变化，已自动停止"));
        }
    }

    /// <summary>
    /// R8（照 mac ScreenRecorder）：录的窗口关了 / 录的屏断开了（WGC 的 GraphicsCaptureItem.Closed）、改了分辨率，录制线程自己停了，
    /// 保存目录所在的盘剩不到 1 GB（每 5 s 看一次，暂停着不看）——都按停止收尾。锁屏、睡眠在 ShellRuntime。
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

        _watch = queue.CreateTimer();
        _watch.Interval = TimeSpan.FromSeconds(1);
        _watch.IsRepeating = true;
        var ticks = 0;
        _watch.Tick += (_, _) =>
        {
            if (!ReferenceEquals(_recorder, recorder))
            {
                return;
            }

            // 没人叫停、录制线程却停了（编码器不收画面了、写文件出错……）：不收尾的话控制条照样走、后面的全没录上（同录音 AudioHost）
            if (!recorder.Running)
            {
                StopFor(recorder.Output.Failure ?? T("录制意外结束"));
                return;
            }

            // 录成 GIF：录满 1 分钟自动停（暂停的时间不算，ElapsedMs 本来就不算）
            if (AsGif && ElapsedMs >= GifRules.MaxSeconds * 1000L)
            {
                Log.Info("record.gif-limit");
                StopCore(null, gifLimit: true);
                return;
            }

            if (++ticks % 5 == 0 && !IsPaused)
            {
                _ = CheckDiskAsync(recorder);
            }
        };
        _watch.Start();
    }

    private static async Task CheckDiskAsync(IVideoRecorder recorder)
    {
        if (await DiskRoom.IsLowAsync(recorder.Output.Temporary) && ReferenceEquals(_recorder, recorder))
        {
            StopFor(T("磁盘剩余不到 1 GB，已自动停止"));
        }
    }

    private static void StopWatching()
    {
        _watch?.Stop();
        _watch = null;
    }

    /// <summary>叫停了、最后几帧还没写完：这时小窗还开着、桌面图标还藏着。</summary>
    private static bool _halting;

    /// <summary>控制条、边框、画的线、点按圈都收掉（停下、放弃共用）；摄像头小窗和桌面图标等画面真停了再收（HaltAsync）。</summary>
    private static IVideoRecorder? TakeDown()
    {
        if (_recorder is not { } recorder)
        {
            return null;
        }

        _recorder = null;
        StopWatching();
        RecordingHud.Hide();
        RecordPen.Close();
        RecordingFrame.Hide();
        RecordCamera.HideControls();
        InputHooks.Stop();
        RecordingEffects.Clear();
        InputOverlay.Close();
        return recorder;
    }

    /// <summary>
    /// 叫停，等画面声音都停了再收摄像头小窗、显示回桌面图标：停的那一刻先收的话视频最后几帧没有它（GIF 每一圈结尾闪一下）。
    /// 平常零点零几秒；录制线程卡死了最多等 3 秒。
    /// </summary>
    private static async Task HaltAsync(IVideoRecorder recorder)
    {
        _halting = true;
        recorder.RequestStop();
        await Task.WhenAny(recorder.Output.Halted, Task.Delay(3000));
        _halting = false;
        ReleaseStage();
    }

    /// <summary>收摄像头小窗、显示回桌面图标。退出时（RecordingSaves.FinishOnExit）等不到上面那一下，直接调。</summary>
    internal static void ReleaseStage()
    {
        RecordCamera.Close();
        _desktopIcons?.Dispose();
        _desktopIcons = null;
    }

    /// <summary>录着麦克风、中途断过（还在录时读）。</summary>
    private static bool LostMicrophone
        => WithMicrophone && _recorder?.LiveNote?.Contains(T("麦克风断开了"), StringComparison.Ordinal) == true;

    /// <param name="gifLimit">录成 GIF 录满了 1 分钟（mac Reason.gifLimit）：照样转 GIF，提示里先说一句。</param>
    private static async void StopCore(string? reason, bool gifLimit)
    {
        // 时长、麦克风中途断没断，停之前读（mac 结果岛：文件名 · 时长；断过补「后半段没有麦克风声音」）
        var clock = Elapsed;
        var lostMicrophone = LostMicrophone;
        if (TakeDown() is not { } recorder)
        {
            return;
        }

        var region = _region;
        // 录成 GIF：正常停或录满了才转（中断的照常存成录屏，角落卡上还能「转成 GIF」，同 mac holdsForGIF）
        var toGif = AsGif && (reason is null || gifLimit);
        LastPath = null;
        var saved = RecordingSaves.WaitAsync(recorder.Output, screen: true, toGif);
        var halted = HaltAsync(recorder);
        Changed?.Invoke();
        await halted;
        var path = await saved;
        // 叫停的那一刻刚好写不进去了、最后没收好尾：也照实说（mac reason(writeFailed:)）；锁屏这类先有的原因不盖
        reason ??= recorder.Output.Failure;
        recorder.Dispose();
        IdleReclaimer.Schedule();
        if (path is null)
        {
            Log.Error("record.no-file");
            NotSaved(screen: true, recorder.Output.Temporary, reason);
            RecordingAccess.OpenPendingPage();
            return;
        }

        LastPath = path;
        Changed?.Invoke();
        if (toGif)
        {
            // 没授权的设置页不等转完（mac recorded：录完就打开，再转）。「进行中」一直记着这个 MP4，转完 / 存完才划掉——
            // 转到一半退出的，下次启动按「上次录屏没有正常结束」找回（同 mac）
            RecordingAccess.OpenPendingPage();
            await FinishAsGifAsync(path, gifLimit, clock, region);
            return;
        }

        Saved(path, reason, lostMicrophone, clock, region);
    }

    /// <summary>
    /// 录成的 GIF（mac convertRecording）：转好了删掉 MP4（GifService 已经记历史、出卡片、出提示）；转不成（GifService 先出「没能转成 GIF」）
    /// 或取消了，把 MP4 照常当录屏存下、出视频卡、「已保存录屏 · 文件名 · 时长」。都做完才把「进行中」划掉。
    /// </summary>
    private static async Task FinishAsGifAsync(string video, bool limitReached, string clock, PixelBounds region)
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
            Saved(video, null, false, clock, region);
        }

        RecordingSaves.Forget(video, screen: true);
    }

    /// <summary>
    /// 存成录屏之后：记进截图历史、最后一帧飞到角落停成卡片（ScreenshotCard.LandAsync）、提示（RecorderRules.ResultText，同 mac）。
    /// 飞过去的、正常录完的不再出提示：存到哪写在卡片的角标上（mac landRecording）；中途出事的照样说。
    /// </summary>
    private static async void Saved(string path, string? reason, bool microphoneLost, string clock, PixelBounds region)
    {
        Log.Info($"record.saved clock={clock} reason={L10n.SourceOf(reason)} microphone-lost={microphoneLost} " +
                 $"size={(File.Exists(path) ? new FileInfo(path).Length : 0)}");
        var flew = await ScreenshotCard.LandAsync(path, Core.ShotKind.Video, region);
        // 不再自己弹资源管理器（mac 也不弹，PLAN-v8 H14）：提示上给「在资源管理器中显示」「打开」。
        var (title, detail, warning) = RecorderRules.ResultText(true, Path.GetFileName(path), reason, microphoneLost, clock);
        if (!flew || warning)
        {
            // 前面是这一段的封面（mac Island.thumbnail(of: poster)）；中途出事的照旧是警告的符号
            NoticeHost.ShowWithImage(title, detail, warning ? NoticeTone.Warning : NoticeTone.Success,
                warning ? null : await VideoJobs.PosterAsync(path, gif: false), NoticeActions.Reveal(path), NoticeActions.Open(path));
        }

        RecordingAccess.OpenPendingPage();
    }

    /// <summary>
    /// 没存成（录屏、录音共用，mac ScreenRecorder.summary）：录下的还在临时文件里，说没能存进哪、按钮带用户去看它（mac 在访达里选中）；
    /// 连它也没有 = 什么都没录下。文件夹整个不在了（录着时拔了盘）不算：录下的在那个盘上，插回来下次启动接着存。
    /// 看一眼文件在不在也不占界面线程：断了的网络盘上要等很久。
    /// </summary>
    internal static async void NotSaved(bool screen, string temporary, string? reason)
    {
        var left = await Task.Run(() => RecordFiles.Next(
            temporary, File.Exists(temporary), Directory.Exists(Path.GetDirectoryName(temporary))));
        if (left == RecordLeftover.Drop)
        {
            NoticeHost.Show(screen ? T("录屏失败") : T("录音失败"), reason ?? T("没有录下内容"), NoticeTone.Error);
            return;
        }

        var folder = ExplorerMenuRules.FolderName(Path.GetDirectoryName(temporary) ?? temporary);
        NoticeHost.Show(
            screen ? T("录屏没能存进「{0}」", folder) : T("录音没能存进「{0}」", folder),
            T("录下的还在，下次打开 Kitty Tools 时再存一次"), NoticeTone.Warning,
            left == RecordLeftover.Settle ? [NoticeActions.Reveal(temporary)] : []);
    }

    /// <summary>
    /// 放弃这段录屏（PLAN-v76，mac discard）：停止、移到回收站（不先转存一遍，PLAN-v66 第二轮，复查 5），移好了再出提示，上面能放回。
    /// 放回 = 照正常停下那样存好、出卡片，录成 GIF 的接着转；时长、麦克风断没断、录的哪一块都是放弃那一刻的。
    /// </summary>
    public static async void Abandon()
    {
        var (clock, lostMicrophone, region, toGif) = (Elapsed, LostMicrophone, _region, AsGif);
        if (TakeDown() is not { } recorder)
        {
            return;
        }

        var output = recorder.Output;
        output.Discard(recycle: true);
        var dropped = DropAsync(recorder);
        Changed?.Invoke();
        await dropped;
        Log.Info($"record.abandoned recycled={output.Recycled is not null}");
        RecordingSaves.ShowDiscarded(output, screen: true, () => PutBack(output, toGif, clock, lostMicrophone, region));
        RecordingAccess.OpenPendingPage();
    }

    private static async void PutBack(RecordingFile dropped, bool toGif, string clock, bool lostMicrophone, PixelBounds region)
    {
        if (await RecordingSaves.PutBackAsync(dropped, screen: true, toGif) is not { } path)
        {
            return;
        }

        LastPath = path;
        Changed?.Invoke();
        if (toGif)
        {
            await FinishAsGifAsync(path, limitReached: false, clock, region);
            return;
        }

        Saved(path, null, lostMicrophone, clock, region);
    }

    private static async Task DropAsync(IVideoRecorder recorder)
    {
        var saved = RecordingSaves.WaitAsync(recorder.Output, screen: true);
        await HaltAsync(recorder);
        if (await saved is { } path)
        {
            // 放弃的那一刻刚好已经存完了（录制线程自己先停的）
            await Task.Run(() => recorder.Output.Scrap(path));
        }

        recorder.Dispose();
        IdleReclaimer.Schedule();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
}
