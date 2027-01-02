// 录音的入口（PLAN-v6 第 3 批）：托盘 / 快捷键开始或停止，和录屏同一个文件夹、同一套 WASAPI 采集。
// 只建一路 AAC 音轨写 .m4a；支持系统声音 / 麦克风、暂停 / 继续、电平（RMS dBFS）、放弃（R9）。
// 保存目录的盘剩不到 1 GB 时按停止收尾（同录屏 R8，mac AudioRecorder）；锁屏时只录麦克风的照录（R11，在 ShellRuntime）。
// 录哪一路看 设置 › 录制「来源」（PLAN-v9 V5：麦克风（默认）/ 系统声音 / 两者，和录屏的两个开关分开）；
// 麦克风用不了（隐私设置里关着、没插麦克风）时退回系统声音，来源改成「系统声音」，提示带「打开设置」（同 mac）。
// 麦克风用 设置 › 录制「麦克风」选的那个（PLAN-v43 R226，mac 第七轮体检 N8），没连着开录时说一声；控制条计时下面写这一次用的是哪个。
// 待录时挂一个临时 Esc = 关掉控制条（PLAN-v43 R229，mac 第五轮体检 A3：控制条不拿键盘，只用键盘的人原来关不掉它）；
// 按了开始、设备还没开起来那一小会儿（蓝牙耳机的麦克风要一两秒）：控制条的开关和 ● 变淡点不动，✕ 还能点 = 不录了（PLAN-v66，mac setStarting）。
// 前台换了（去别处干活了、开了截图遮罩）就放开，免得别的程序一直收不到 Esc；回到打开它时的那个前台再挂上（截完图 Esc 照样关它，mac 第七轮体检 28）。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static class AudioHost
{
    private static AudioRecorder? _recorder;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _diskTimer;
    private static long _startedAt;
    private static long _pausedAt;
    private static long _pausedTotal;
    private static int? _escape;
    private static Windows.Win32.Foundation.HWND _escapeFront;

    public static bool IsRecording => _recorder is not null || _starting;

    /// <summary>按了开始、设备还在开（开设备不在 UI 线程上等）。这时叫停 = 不录了。</summary>
    private static bool _starting;

    /// <summary>第几次开始：开着的时候叫停了的，开好了也不要。</summary>
    private static int _attempt;

    /// <summary>“待录”：控制条出来了，但还没开始采（R28 的「按快捷键后立即开始录音」关掉时）。</summary>
    public static bool IsArmed { get; private set; }

    public static bool IsPaused => _recorder?.IsPaused == true;

    /// <summary>麦克风那一路开录以来最大的振幅（「没听到声音」只看它，PLAN-v11 C6）。</summary>
    public static float MicrophonePeak => _recorder?.MicrophonePeak ?? 0;

    /// <summary>录音中的实时状态：麦克风 / 系统声音断了（R28）。</summary>
    public static string? StatusNote => _recorder?.LiveNote;

    public static string? LastPath { get; private set; }

    public static event Action? Changed;

    /// <summary>麦克风真的在录（选了、也打开了；「没听到声音」只在这时提示，同 mac listens）。</summary>
    public static bool RecordsMicrophone => _recorder is { RecordsMicrophone: true, MicrophoneOpening: MicrophoneOpening.Opened };

    /// <summary>录这一路有没有系统声音（只录麦克风时锁屏照录，R11）；设备还在开的那一小会儿看要开的是哪几路——以前当没有，锁屏刚好落在这时就照开不停。</summary>
    public static bool RecordsSystemAudio => _recorder?.RecordsSystemAudio ?? (_starting && _opensSystemAudio);

    private static bool _opensSystemAudio;

    /// <summary>正在开的那一路（开好交给 StartAsync 就清掉）。</summary>
    private static Task<(AudioRecorder? Recorder, string? Error, string? Note)>? _opening;

    /// <summary>计时「0:42」「1:02:03」（同 mac ScreenRecorder.clock、顶部胶囊；以前过了一小时写成「75:03」）。</summary>
    public static string Elapsed => CapsuleActivities.Clock(ElapsedMs / 1000);

    /// <summary>已录的毫秒数，不算暂停的时间。</summary>
    public static long ElapsedMs
    {
        get
        {
            if (_recorder is null)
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

    public static void Toggle()
    {
        if (IsRecording)
        {
            Stop();
            return;
        }

        if (RecordingHost.RefusesAudio())
        {
            return;
        }

        if (IsArmed)
        {
            // 待录时再按一次（快捷键、托盘、启动器）= 开始录（同 mac「点 ● 或再按一次才开始」）；不录就点控制条上的 ✕ 关闭。
            BeginFromHud();
            return;
        }

        if (SettingsService.Current.RecordInstantStart)
        {
            Start();
        }
        else
        {
            IsArmed = true;
            // 先挂 Esc 再出控制条：✕ 的提示要知道有没有挂上
            HoldEscape();
            AudioHud.ShowPending();
        }
    }

    /// <summary>临时 Esc 挂着（待录条 ✕ 的提示写不写「（Esc）」，同 mac）。</summary>
    public static bool HoldsEscape => _escape is not null;

    /// <summary>
    /// 待录时挂临时 Esc（= ✕ 关闭），记下这一刻的前台；前台一换就放开、换回来再挂上。
    /// 前台是 Kitty 自己的窗口（主界面、设置窗、截图遮罩……）时不挂：Esc 归那扇窗口（mac 把 Esc 转给本 App 的窗口）；
    /// 从自家窗口打开的，等前台第一次换到别的程序再认它是「打开时的前台」。
    /// </summary>
    private static void HoldEscape()
    {
        DropEscape();
        var front = Foreground.Get();
        _escapeFront = Foreground.IsOurs(front) ? default : front;
        HotKeyBlocker.ForegroundChanged += OnForegroundChanged;
        if (_escapeFront != default)
        {
            _escape = EscapeKey.Push(Stop);
        }
    }

    private static void OnForegroundChanged(IntPtr hwnd)
    {
        var window = new Windows.Win32.Foundation.HWND(hwnd);
        if (Foreground.IsOurs(window))
        {
            // 自家窗口在前：Esc 给它
            if (_escape is not null)
            {
                EscapeKey.Pop(_escape);
                _escape = null;
            }

            return;
        }

        if (_escapeFront == default)
        {
            _escapeFront = window;
        }

        var home = window == _escapeFront;
        if (home && _escape is null)
        {
            _escape = EscapeKey.Push(Stop);
        }
        else if (!home && _escape is not null)
        {
            EscapeKey.Pop(_escape);
            _escape = null;
        }
    }

    private static void DropEscape()
    {
        HotKeyBlocker.ForegroundChanged -= OnForegroundChanged;
        EscapeKey.Pop(_escape);
        _escape = null;
    }

    /// <summary>控制条上的 ●：从待录开始真正采。</summary>
    public static void BeginFromHud()
    {
        // 待录条开着时开始了录屏的倒数：先不录，条留着（真开录屏时收掉）
        if (RecordingHost.RefusesAudio())
        {
            return;
        }

        IsArmed = false;
        DropEscape();
        AudioHud.SetStarting();
        Start();
    }

    public static async void Start()
    {
        if (IsRecording)
        {
            return;
        }

        var attempt = ++_attempt;
        _starting = true;
        try
        {
            await StartAsync(attempt);
        }
        catch (Exception ex)
        {
            Log.Error("audio.start-failed", ex);
            if (attempt == _attempt)
            {
                _starting = false;
                AudioHud.Hide();
                NoticeHost.Show(T("没能开始录音"), T("未知原因"), NoticeTone.Error);
                Changed?.Invoke();
            }
        }
    }

    /// <summary>开录音机要等采集线程把设备打开（平常零点几秒，最多 8 秒）：在线程池上等。</summary>
    private static async Task<(AudioRecorder? Recorder, string? Error, string? Note)> OpenAsync(
        string folder, bool system, bool microphone, string? device)
    {
        _opensSystemAudio = system;
        var opening = Task.Run(() =>
        {
            var recorder = AudioRecorder.Start(folder, system, microphone, device, out var error, out var note);
            return (recorder, error, note);
        });
        _opening = opening;
        try
        {
            return await opening;
        }
        finally
        {
            // 叫停以后马上又开了一次：记着的已经是新的那一路
            if (_opening == opening)
            {
                _opening = null;
            }
        }
    }

    /// <summary>退出时设备还在开：等它开完，录下的那一点删掉（不然存的文件夹里留一个点开头的小文件，没人清）。</summary>
    internal static void DropOpening()
    {
        if (_opening is { } opening && RecordWait.Awake(3, ms => opening.Wait(ms)) && opening.Result.Recorder is { } recorder)
        {
            recorder.Output.Discard();
            recorder.Stop();
        }
    }

    private static async Task StartAsync(int attempt)
    {
        // 提醒的长提示音别录进去（PLAN-v16 E2）
        ReminderSound.Stop();
        var settings = SettingsService.Current;
        var (systemAudio, microphone) = RecorderRules.AudioSource(settings.AudioSource);
        var device = microphone ? settings.RecordMicrophoneDevice : null;
        var folder = RecordingHost.Folder;
        var (recorder, error, note) = await OpenAsync(folder, systemAudio, microphone, device);
        // 只选了麦克风、麦克风开不了：退回系统声音再试一次（选了「两者」时系统声音那一路照录，下面一样改来源）。
        var fellBack = false;
        if (recorder is null && microphone && !systemAudio && attempt == _attempt)
        {
            Log.Info("audio.microphone-unavailable fallback=system");
            // 两样都开不了时说麦克风为什么没开成：要录的是它
            (recorder, _, note) = await OpenAsync(folder, system: true, microphone: false, null);
            fellBack = recorder is not null;
        }

        if (attempt != _attempt)
        {
            // 开着的时候点了 ✕、锁屏：这一路不要了，录下的那一点删掉
            if (recorder is not null)
            {
                await DropAsync(recorder);
            }

            return;
        }

        _starting = false;
        // 系统不让用麦克风才指去系统设置（mac 同）；没插、被别的程序占着、存不进去的，那一页帮不上
        var denied = microphone && (RecordingAccess.Microphone() != CameraAccess.Allowed ||
                                    recorder?.MicrophoneOpening == MicrophoneOpening.Denied);
        NoticeAction[] allow = denied ? [NoticeActions.SystemSettings(RecordingAccess.MicrophonePage)] : [];
        if (recorder is null)
        {
            Log.Error($"audio.start-failed denied={denied} {L10n.SourceOf(error)}");
            IsArmed = false;
            DropEscape();
            AudioHud.Hide();
            NoticeHost.Show(T("没能开始录音"), error ?? T("未知原因"), NoticeTone.Error, allow);
            Changed?.Invoke();
            return;
        }

        var silent = fellBack || recorder.MicrophoneOpening != MicrophoneOpening.Opened;
        if (silent && denied)
        {
            settings.AudioSource = "system";
            SettingsService.Save();
            note = T("麦克风用不了，改成录系统声音（设置 › 隐私和安全性 › 麦克风）");
        }
        else if (fellBack)
        {
            // 麦克风只是这会儿没插、被占着：只这一次改录系统声音，选的来源留着，下次照录
            note = error;
        }

        // 选的麦克风没连着、用了系统默认的（mac 开录时岛上「选的麦克风不在」）
        var missing = note is null && recorder.FellBack;

        _recorder = recorder;
        // 计时先归零再让控制条换样子：它换的那一下就要读计时
        _startedAt = Environment.TickCount64;
        _pausedAt = 0;
        _pausedTotal = 0;
        Levels = new AudioLevels();
        RecordingSaves.Begin(recorder.Output, screen: false);
        RecordingSaves.KeepAwake();
        IsArmed = false;
        DropEscape();
        AudioHud.MarkStarted();
        Log.Info($"audio.begin source={settings.AudioSource} mic={RecordsMicrophone} denied={denied} fell-back={fellBack || recorder.FellBack}");
        WatchDisk(recorder);
        AudioHud.Show();
        if (RecordsMicrophone)
        {
            _ = ShowMicrophoneAsync(recorder, recorder.FellBack ? null : device);
        }

        if (missing)
        {
            NoticeHost.ShowWith(T("选的麦克风不在"), AudioCaptureSet.MicrophoneFallbackText, NoticeTone.Warning, Glyphs.MicrophoneOff, null);
        }
        else if (silent)
        {
            NoticeHost.Show(T("这段录音不带麦克风"), note ?? string.Empty, NoticeTone.Warning, allow);
        }
        else if (!string.IsNullOrEmpty(note))
        {
            // 「两者」里系统声音没打开：控制条上不写，只在这里说，别说成麦克风
            NoticeHost.Show(T("这段录音不带系统声音"), note, NoticeTone.Warning);
        }

        Changed?.Invoke();
    }

    /// <summary>控制条计时下面写这一次用的麦克风（查名字要列一遍设备，几十毫秒，不挡开录）。</summary>
    private static async Task ShowMicrophoneAsync(AudioRecorder recorder, string? chosen)
    {
        var name = await AudioDevices.NameInUseAsync(chosen);
        if (ReferenceEquals(_recorder, recorder))
        {
            AudioHud.SetMicrophone(name);
        }
    }

    /// <summary>这一段的电平历史：HUD 的 24 根竖条、停下后录音卡的波形图（mac AudioRecorder.levels）。</summary>
    public static AudioLevels Levels { get; private set; } = new();

    /// <summary>HUD 每 50 ms 调一次：录着、没暂停时把这段时间最响的那一块记进去（mac 20 Hz 电平）。</summary>
    public static void SampleMeter()
    {
        if (_recorder is { IsPaused: false } recorder)
        {
            Levels.Add(recorder.TakePeak());
        }
    }

    public static void Pause()
    {
        if (_recorder is null || _recorder.IsPaused)
        {
            return;
        }

        _recorder.Pause();
        RecordingSaves.KeepAwake();
        _pausedAt = Environment.TickCount64;
        Changed?.Invoke();
        Log.Info("audio.paused");
    }

    public static void Resume()
    {
        if (_recorder is null || !_recorder.IsPaused)
        {
            return;
        }

        _recorder.Resume();
        RecordingSaves.KeepAwake();
        _pausedTotal += Environment.TickCount64 - _pausedAt;
        _pausedAt = 0;
        Changed?.Invoke();
        Log.Info("audio.resumed");
    }

    public static void Stop() => StopCore(null);

    /// <summary>中途出事（锁屏、睡眠……）：停止并保存已录的部分，原因写进提示（同录屏 StopFor）。</summary>
    public static void StopFor(string reason) => StopCore(reason);

    /// <summary>每 5 s 看一次保存目录的盘（暂停着不看），剩不到 1 GB 就停下保存（同录屏 R8、mac AudioRecorder）。</summary>
    private static void WatchDisk(AudioRecorder recorder)
    {
        if (Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread() is not { } queue)
        {
            return;
        }

        // 每秒看一次：只录麦克风、麦克风没了（拔了、关了）就停止并保存（PLAN-v43，mac N8：设备不在了按「麦克风断开了」收尾；
        // 「两者」时系统声音照录、控制条上橙字）；磁盘每 5 秒看一次
        _diskTimer = queue.CreateTimer();
        _diskTimer.Interval = TimeSpan.FromSeconds(1);
        _diskTimer.IsRepeating = true;
        var ticks = 0;
        _diskTimer.Tick += (_, _) =>
        {
            if (!ReferenceEquals(_recorder, recorder))
            {
                return;
            }

            // 没人叫停、录音线程却停了（写文件出错之类）：照存已录的部分（mac「录音意外停止」）
            if (!recorder.Running)
            {
                Log.Info("audio.interrupted thread");
                StopCore(recorder.Output.Failure ?? T("录音意外停止"));
                return;
            }

            if (recorder.RecordsMicrophone && !recorder.RecordsSystemAudio && recorder.SourcesLeft == 0)
            {
                Log.Info("audio.interrupted microphone");
                StopCore(T("麦克风断开了，已自动停止"));
                return;
            }

            if (++ticks % 5 == 0 && !recorder.IsPaused)
            {
                _ = CheckDiskAsync(recorder);
            }
        };
        _diskTimer.Start();
    }

    private static async Task CheckDiskAsync(AudioRecorder recorder)
    {
        if (await DiskRoom.IsLowAsync(recorder.Output.Temporary) && ReferenceEquals(_recorder, recorder))
        {
            Log.Info("audio.interrupted disk");
            StopCore(T("磁盘剩余不到 1 GB，已自动停止"));
        }
    }

    /// <summary>不要了：叫停，开到一半不要了的删掉文件，用户点的放弃（recycle）移到回收站。界面不等。</summary>
    private static async Task DropAsync(AudioRecorder recorder, bool recycle = false)
    {
        recorder.Output.Discard(recycle);
        var saved = RecordingSaves.WaitAsync(recorder.Output, screen: false);
        recorder.RequestStop();
        if (await saved is { } path)
        {
            // 不要的那一刻刚好已经存完了（录音线程自己先停的）
            await Task.Run(() => recorder.Output.Scrap(path));
        }

        recorder.Dispose();
        IdleReclaimer.Schedule();
    }

    /// <summary>「两者」时麦克风中途断过（停之前读）：只剩系统声音。</summary>
    private static bool LostMicrophone(AudioRecorder recorder)
        => recorder.RecordsMicrophone && recorder.RecordsSystemAudio &&
           recorder.LiveNote?.Contains(T("麦克风断开了"), StringComparison.Ordinal) == true;

    /// <summary>
    /// 放弃这段录音（控制条上的 ✕ 点两下，R9）：停止、移到回收站，移好了再出提示，上面能放回（PLAN-v76，同录屏 RecordingHost.Abandon）。
    /// 时长、波形、从哪儿飞都是放弃那一刻的。
    /// </summary>
    public static async void Abandon()
    {
        if (_recorder is not { } recorder)
        {
            return;
        }

        var (clock, lostMicrophone, envelope, hud) = (Elapsed, LostMicrophone(recorder), Levels.Envelope.ToArray(), FlightStart());
        _recorder = null;
        _diskTimer?.Stop();
        _diskTimer = null;
        IsArmed = false;
        DropEscape();
        AudioHud.Hide();
        var dropped = DropAsync(recorder, recycle: true);
        Changed?.Invoke();
        await dropped;
        var output = recorder.Output;
        Log.Info($"audio.abandoned recycled={output.Recycled is not null}");
        RecordingSaves.ShowDiscarded(output, screen: false, () => PutBack(output, clock, lostMicrophone, envelope, hud));
    }

    private static async void PutBack(RecordingFile dropped, string clock, bool lostMicrophone, float[] envelope, PixelBounds? hud)
    {
        if (await RecordingSaves.PutBackAsync(dropped, screen: false) is not { } path)
        {
            return;
        }

        LastPath = path;
        Changed?.Invoke();
        var (title, detail, warning) = RecorderRules.ResultText(false, Path.GetFileName(path), null, lostMicrophone, clock);
        await LandAsync(path, envelope, hud, title, detail, warning);
    }

    private static async void StopCore(string? reason)
    {
        if (_recorder is not { } recorder)
        {
            // 待录时控制条上的「停止」= 关掉控制条（以前点了没反应，只能再按一次托盘 / 快捷键）；设备还在开时同样，开好了也不要。
            if (IsArmed || _starting)
            {
                if (_starting)
                {
                    _attempt++;
                    _starting = false;
                    Log.Info("audio.start-cancelled");
                }

                IsArmed = false;
                DropEscape();
                AudioHud.Hide();
                Changed?.Invoke();
            }

            return;
        }

        // 时长、「两者」时麦克风中途断没断，停之前读（mac 结果岛：文件名 · 时长；断过补「后半段没有麦克风声音」）
        var clock = Elapsed;
        var envelope = Levels.Envelope.ToArray();
        var lostMicrophone = LostMicrophone(recorder);
        _recorder = null;
        _diskTimer?.Stop();
        _diskTimer = null;
        IsArmed = false;
        DropEscape();
        var hud = FlightStart();
        AudioHud.Hide();
        LastPath = null;
        // 界面不等它存（同录屏，RecordingSaves）；没存成的「进行中」还记着，下次启动接着存
        var saved = RecordingSaves.WaitAsync(recorder.Output, screen: false);
        recorder.RequestStop();
        Changed?.Invoke();
        var path = await saved;
        // 叫停的那一刻刚好写不进去了、最后没收好尾：也照实说（mac reason(writeFailed:)）；锁屏这类先有的原因不盖
        reason ??= recorder.Output.Failure;
        recorder.Dispose();
        IdleReclaimer.Schedule();
        if (path is null)
        {
            Log.Error("audio.no-file");
            RecordingHost.NotSaved(screen: false, recorder.Output.Temporary, reason);
            return;
        }

        LastPath = path;
        Changed?.Invoke();
        Log.Info($"audio.saved clock={clock} reason={L10n.SourceOf(reason)} size={recorder.Output.Bytes}");
        // 同 mac（RecorderRules.ResultText）：正常停「已保存录音 · 文件名 · 时长」，中途出事「已保存已录的部分 · 原因 · 时长」（警告）
        var (title, detail, warning) = RecorderRules.ResultText(false, Path.GetFileName(path), reason, lostMicrophone, clock);
        await LandAsync(path, envelope, hud, title, detail, warning);
    }

    /// <summary>
    /// 记进截图历史、停成录音卡：图是这一段的波形（mac 录音卡的 poster，Waveform；画不出来卡片上只有时长和记号），从控制条那里飞到角落。
    /// 飞过去的、正常停的不再出提示：存到哪写在卡片的角标上（mac landRecording）；中途出事的照样说。
    /// </summary>
    private static async Task LandAsync(string path, float[] envelope, PixelBounds? hud, string title, string detail, bool warning)
    {
        var poster = await Waveform.PosterAsync(envelope);
        var flew = await ScreenshotCard.LandAsync(path, Core.ShotKind.Audio, hud, poster);
        if (!flew || warning)
        {
            // 不再自己弹资源管理器（PLAN-v8 H14）：提示上给「在资源管理器中显示」「打开」。
            NoticeHost.ShowWithImage(title, detail, warning ? NoticeTone.Warning : NoticeTone.Success,
                warning || poster is null ? null : ScreenshotOutput.NoticeImage(poster), NoticeActions.Reveal(path), NoticeActions.Open(path));
        }
    }

    /// <summary>录音卡从哪儿飞（mac AudioRecorder.flightStart）：控制条正中，控制条那么高、波形图的宽高比。收起控制条之前问。</summary>
    private static PixelBounds? FlightStart()
    {
        var hud = AudioHud.HandleForProbe;
        if (hud == IntPtr.Zero ||
            !Windows.Win32.PInvoke.GetWindowRect(new Windows.Win32.Foundation.HWND(hud), out var bar))
        {
            return null;
        }

        var height = bar.bottom - bar.top;
        var width = (int)Math.Round(height * ShelfCardRules.AudioSize.Width / ShelfCardRules.AudioSize.Height);
        var left = (bar.left + bar.right - width) / 2;
        return new PixelBounds(left, bar.top, left + width, bar.bottom);
    }
}
