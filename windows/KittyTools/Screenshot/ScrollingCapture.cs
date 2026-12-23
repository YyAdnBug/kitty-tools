// 长截图（第三版 §7）：选区收起后，一帧接一帧抓选区交给 Core 的 ScrollStitcher 拼——手动滚时画面在动就拼完立刻抓下一帧、静止 40 ms、
// 连着 5 帧静止 200 ms（PLAN-v18 S2，Core ScrollPacer.ManualDelayMs；原来固定 600 ms，滚快了两帧之间滚过一整屏就再也接不上），
// 对不上时状态行橙字「对不上了：往回滚一点，再慢慢滚」；画面在动时截下一帧和拼这一帧叠着做（PLAN-v20 W2，mac c7756c75：这一帧开拼就先截好
// 下一帧，拼完马上拿它接着拼），静止那一觉被选区里的滚轮叫醒（WheelWake：鼠标的 Raw Input，只在手动长截图期间注册）；
// 用户自己滚，往上往下、来回滚都行（接在长图的哪一头看这一帧落在哪，同 mac）；Enter / 「完成」结束，Esc 放弃；
// 到最长（30000 行、4000 万像素）后面的不接了，停下来等用户选拷贝、标注还是存储。
// 遮罩收起后选区外一圈品牌粉实线（RecordingFrame.ShowScrolling，同 mac ScrollCapture 的边框；2026-10-29 用户反馈
// 以前开始滚后什么框都没有）：线在选区外、又不进截图，抓的帧里没有它；
// 选区旁边一块预览面板（ScrollPreviewPanel，PLAN-v9 S11）：拼好的长图跟着长、能往回看，下面是尺寸、状态和「放弃」「完成」；
// Enter 用临时注册的全局热键（不带修饰键，只在长截图期间有效）；Esc 走只看不吞的低级钩子（EscapeKeyWatch，PLAN-v11 M13）。
// 自动滚动（A / Shift+A，照 mac 389289d4）：屏幕每刷新一帧（CompositionTarget.Rendering）按速度发一小段滚轮，匀速顺滑地滚；往最近长的那头滚；
// 速度在预览面板按钮行上面那一排「慢 / 标准 / 快」（每秒滚出 0.3 / 0.6 / 1.2 个选区高，记住上次，滚动中换档下一帧生效）。
// 抓帧 160 ms 一帧、边滚边截，每帧拼完按发出去的量和画面实际滚的像素对账校准（Core ScrollPacer）；对不上退回、放慢，
// 连着几帧不动 = 到头，停下、状态行说。滚轮交给光标下的窗口：开始 / 接着滚时光标不在选区里（或停在面板上）就挪到选区中间，
// 之后光标停在面板附近先不发，移出选区 = 暂停（按 A 接着滚）。
// 在动的那一块（PLAN-v20 W1，mac PR #20）：Core ScrollBand 累计真滚过的帧里变过的行 / 列，领先上限（ScrollPacer.Band）、对不上时的退让、
// 光标落点（AimAtBand：开始、接着滚、对不上时光标不在那一块上就挪进去）都按它算；还没量出来时按整个选区。
// REVIEW R43：每拍只 BitBlt 选区那一块（以前抓全部屏再裁），转像素、算行哈希、找重叠在线程池上做（一次只拼一拍，
// 上一拍没拼完这一拍就跳过），拼接按条带存（ScrollCanvas）；「完成」等正在拼的那一拍拼完再合成。
// PLAN-v51 C1（mac 0.12.0 prepare / apply）：线程池上只算这一帧滚了多少（ScrollCanvas.Prepare，只读画布），接上画布在 UI 线程上按先后来
// （Land），只拷新露出来的那几行；预览随时能从画布取样，不用等「没有正在拼的那一拍」。
// PLAN-v29 S1（mac issue #57，273253f0 / 00b7b6c2 / fd2dcd42）：帧的右边 16 DIP 不比（浮动滚动条）；拼接说「画面没动」（悬停高亮、光标闪）的
// 算没动、不报对不上；还没开始滚（滚轮、按下左键、开自动滚动都算开始）也没拼上过时，对不上的那一帧重新当第一帧（被截的程序刚拿回焦点、
// 失焦压暗、悬停）；对不上时日志记每一步投票的最高票（scroll.lost，只有数，一轮最多 40 条）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace KittyTools;

internal static class ScrollingCapture
{
    public const int EnterId = 920;

    // 原来是 934，和角落缩略图的 Esc（当时的 ScreenshotCard.CloseKeyId）撞号：长截图暂停时角落卡在拿键，两边互相撤（块 4 复查时钉图那份查出来的）；
    // 并 PLAN-v38 后角落卡的 Esc 改走 EscapeKey（929），934 空着
    public const int ResumeId = 935;

    /// <summary>手动滚时的保底间隔（静止时的 40 / 200 ms 由 ManualDelayMs 定，拼完再排下一帧）。</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(200);

    /// <summary>手动滚时连着几帧画面没动（定下一帧隔多久抓）；对不上的提示正挂着。</summary>
    private static int _quietFrames;
    private static bool _lostShown;

    /// <summary>帧的右边几像素不比（16 DIP，同 mac 的 scrollbarWidth：浮动滚动条随滚动出现、移动）。</summary>
    private static int _scrollbar;

    /// <summary>用户开始滚了没有（滚轮、按下左键——不在自家面板上——或开了自动滚动）：之前画面的变化都不是滚动（ScrollPacer.Restarts）。</summary>
    private static bool _hasScrolled;

    /// <summary>这一轮接上过（第一帧不算）。</summary>
    private static bool _stitched;

    /// <summary>到最长了：后面的不接，等用户选拿它做什么。</summary>
    private static bool _full;

    /// <summary>这一轮对不上几帧、重取了几次第一帧（日志的汇总）。</summary>
    private static int _lostCount;
    private static int _restarts;

    /// <summary>自动滚动时抓帧的间隔（同 mac：边滚边截，每帧滚出一两成选区高）。</summary>
    private static readonly TimeSpan AutoInterval = TimeSpan.FromMilliseconds(160);

    /// <summary>
    /// 这会儿截不到（锁着屏、UAC 的安全桌面、远程桌面断开）：拼好的留着、面板不收，每 500 ms 再试一次（同 mac 锁屏、熄屏时的节奏），
    /// 截到了接着来；截不到之前正在自动滚动的（_resumesAuto）接着滚。
    /// </summary>
    private static bool _blocked;
    private static bool _resumesAuto;
    private static readonly TimeSpan BlockedInterval = TimeSpan.FromMilliseconds(500);

    private static DispatcherQueueTimer? _timer;
    private static FrozenScreen? _screen;
    private static PixelBounds _rect;
    /// <summary>拼到一半的那张（条带，REVIEW R43）：每拍只拿找重叠要看的那几行比，完成时才合成一张。</summary>
    private static ScrollCanvas? _canvas;

    /// <summary>正在线程池上准备的那一拍（算完回 UI 线程接上）；没有时是 null。</summary>
    private static Task<Tick>? _work;

    /// <summary>在动的那一块（第一帧时建）。</summary>
    private static ScrollBand? _band;

    /// <summary>手动滚、画面在动时先截好的下一帧（拼这一帧的同时截）：拼完马上拿它接着拼；没有时是 null。</summary>
    private static byte[]? _prefetched;

    /// <summary>自动滚动的速度和校准；手动滚时是 null。</summary>
    private static ScrollPacer? _pacer;

    /// <summary>上一次屏幕刷新的时刻（Stopwatch 计数；0 = 刚挂上帧回调）。</summary>
    private static long _lastFrame;
    private static bool _framesHooked;

    /// <summary>这一轮来过几次屏幕刷新回调（日志里看帧回调是不是真的每帧都来）。</summary>
    private static int _renderFrames;

    /// <summary>「完成」进行中：等着正在拼的那一拍，这时候不再抓新的、也不再进「完成」。</summary>
    private static bool _completing;
    private static int _frames;
    /// <summary>拼完：整张图、拿它做什么（拷贝、标注、存储、另存为，面板上点的那颗）。</summary>
    private static Action<ScrollFrame, ScrollOutput>? _onComplete;
    private static Action? _onCancel;
    private static ScrollDirection _direction = ScrollDirection.Down;
    private static bool _autoScroll;
    private static bool _paused;
    private static bool _messageHooked;

    public static bool Active { get; private set; }

    /// <summary>自检（ScrollBandProbe）：不注册 Enter、不装 Esc 钩子（自检跑的那几秒不抢用户的键）。</summary>
    public static bool ProbeQuiet { get; set; }

    /// <summary>自检看：在动的那一块、手动滚时叠着截了几帧。</summary>
    public static ScrollBand? BandForProbe => _band;

    public static int PrefetchCountForProbe { get; private set; }

    public static void Start(
        FrozenScreen screen, PixelBounds rect, ScrollDirection direction, bool autoScroll,
        Action<ScrollFrame, ScrollOutput> onComplete, Action onCancel, string? note = null)
    {
        if (Active || rect.Width < 1 || rect.Height < 2)
        {
            // 调用方已经把遮罩收了：不告诉它一声，截图会话就一直占着、全局快捷键也注册不回来。窄的照常开始（同 mac，不看宽度）。
            onCancel();
            return;
        }

        NoteDeck.Suspend(NoteDeck.Suspension.UnlessPinned);
        PinHost.StepAside(rect);
        _screen = screen;
        _rect = rect;
        _canvas = null;
        _work = null;
        _band = null;
        _prefetched = null;
        var speed = ScrollPacer.Parse(SettingsService.Current.ScrollCaptureSpeed);
        var scale = Displays.AtPoint(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2).Scale;
        // 手动开始的也建好：面板上 ▶ 能中途转成自动滚动（REVIEW G2，mac toggleAutoScroll）
        _pacer = new ScrollPacer(rect.Height, scale, speed);
        _scrollbar = (int)Math.Round(16 * scale);
        _hasScrolled = false;
        _stitched = false;
        _full = false;
        _lostCount = 0;
        _restarts = 0;
        _completing = false;
        _frames = 0;
        _quietFrames = 0;
        _lostShown = false;
        _renderFrames = 0;
        _blocked = false;
        _resumesAuto = false;
        _escapeArmedAt = 0;
        _direction = direction;
        _autoScroll = autoScroll;
        _paused = false;
        _onComplete = onComplete;
        _onCancel = onCancel;
        Active = true;
        if (!_messageHooked)
        {
            _messageHooked = true;
            HiddenWindow.Message += OnHiddenMessage;
        }
        if (!ProbeQuiet)
        {
            PInvoke.RegisterHotKey(HiddenWindow.Hwnd, EnterId, 0, (uint)VIRTUAL_KEY.VK_RETURN);
            EscapeKeyWatch.Start(RequestCancel);
        }

        PrefetchCountForProbe = 0;
        if (!autoScroll)
        {
            WheelWake.Start(OnWheel);
        }
        RecordingFrame.ShowScrolling(rect);
        CaptureFrame();
        if (!Active)
        {
            // 第一帧就没截到：已经收掉了，别再把面板摆出来。
            return;
        }

        _timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        _timer.Interval = autoScroll ? AutoInterval : Interval;
        _timer.IsRepeating = true;
        _timer.Tick += (_, _) => CaptureFrame();
        _timer.Start();
        Log.Info($"scroll.begin {rect.Width}x{rect.Height} direction={direction} auto={autoScroll} speed={ScrollPacer.Name(speed)}");
        // note：开始时先说的一句（画了标注时「长截图不带这些标注…」，REVIEW G4），接在状态行前面
        var status = autoScroll ? T("自动滚动中，Enter 完成，Esc 放弃") : T("滚动选区，或点 ▶ 自动滚动；Enter 完成，Esc 放弃");
        ScrollPreviewPanel.Show(rect, note is null ? status : $"{note}。{status}", speed);
        if (autoScroll)
        {
            BeginAutoScroll();
        }
    }

    /// <summary>面板上换了速度（慢 / 标准 / 快）：下一帧就按新的速度发，记下来下次照用。</summary>
    public static void SetSpeed(ScrollSpeed speed)
    {
        _pacer?.SetSpeed(speed);
        var name = ScrollPacer.Name(speed);
        if (SettingsService.Current.ScrollCaptureSpeed != name)
        {
            SettingsService.Current.ScrollCaptureSpeed = name;
            SettingsService.Save();
        }

        Log.Info($"scroll.speed {name}");
    }

    /// <summary>自动滚动着（面板上那颗是 ⏸）。</summary>
    public static bool AutoScrolling => _autoScroll;

    /// <summary>
    /// 面板上的 ▶ / ⏸（REVIEW G2，mac toggleAutoScroll）：自动滚着就停（之后自己滚），暂停着就接着滚，手动滚着就转成自动滚动；
    /// 到头、对不上叫停过的再点一下从现在接着滚。
    /// </summary>
    public static void ToggleAuto()
    {
        if (!Active || _completing)
        {
            return;
        }

        if (_autoScroll)
        {
            HaltAuto();
            ScrollPreviewPanel.SetStatus(T("自动滚动停了：可以自己滚，点 ▶ 接着自动滚；Enter 完成"));
            Log.Info("scroll.auto-toggled off");
            return;
        }

        if (_paused)
        {
            Resume();
            return;
        }

        BeginAutoScroll();
        ScrollPreviewPanel.SetStatus(T("自动滚动中，Enter 完成，Esc 放弃"));
        Log.Info("scroll.auto-toggled on");
    }

    /// <summary>结束、合成整张；output = 面板上点的那颗（Enter = 拷贝；标注 = 拼完不拷贝，开长图标注窗口）。</summary>
    public static async void Complete(ScrollOutput output = ScrollOutput.Copy)
    {
        if (!Active || _completing)
        {
            return;
        }

        _completing = true;
        if (_work is { } work)
        {
            try
            {
                var tick = await work;
                if (!ReferenceEquals(_work, work))
                {
                    // 等的这一会儿按了 Esc：照放弃算。
                    return;
                }

                Land(tick);
            }
            catch (Exception ex)
            {
                Log.Warn($"scroll.frame-failed {ex.GetType().Name}");
            }
        }

        if (!Active)
        {
            return;
        }

        if (_canvas is not { } canvas)
        {
            Cancel();
            return;
        }

        var frame = canvas.Compose();
        var callback = _onComplete;
        Stop();
        Log.Info($"scroll.done frames={_frames} render-frames={_renderFrames} lost={_lostCount} restarts={_restarts} height={frame.Height}");
        callback?.Invoke(frame, output);
    }

    /// <summary>上一次「只上膛」的 Esc 是什么时候（Environment.TickCount64）；3 秒内再按才放弃。</summary>
    private static long _escapeArmedAt;

    /// <summary>
    /// 按了 Esc：拼得比第一帧长时第一下只上膛，提示「再按一次 Esc 放弃这张长图」（第四轮体检 U3：滚了一两分钟按一下就全丢）；
    /// 还没拼出东西、或者 3 秒内又按了一次，才放弃。面板上的「放弃」按钮是明着点的，照旧直接放弃。
    /// </summary>
    public static void RequestCancel()
    {
        if (!Active)
        {
            return;
        }

        var now = Environment.TickCount64;
        if (_canvas is { } canvas && canvas.Height > _rect.Height && now - _escapeArmedAt > 3000)
        {
            _escapeArmedAt = now;
            NoticeHost.Show(T("再按一次 Esc 放弃这张长图"), T("已经拼了 {0} 像素高，Enter 完成", canvas.Height), NoticeTone.Warning);
            return;
        }

        Cancel();
    }

    public static void Cancel()
    {
        if (!Active)
        {
            return;
        }

        var callback = _onCancel;
        Stop();
        Log.Info($"scroll.cancelled frames={_frames}");
        callback?.Invoke();
    }

    private static void Stop()
    {
        Active = false;
        _timer?.Stop();
        _timer = null;
        RecordingFrame.SetScrollingLost(false);
        RecordingFrame.HideScrolling();
        ScrollPreviewPanel.Hide();
        PinHost.StepBack();
        PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, EnterId);
        EscapeKeyWatch.Stop();
        WheelWake.Stop();
        PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, ResumeId);
        if (_messageHooked)
        {
            HiddenWindow.Message -= OnHiddenMessage;
            _messageHooked = false;
        }

        _paused = false;
        UnhookFrames();
        _screen = null;
        _canvas = null;
        _work = null;
        _band = null;
        _prefetched = null;
        _pacer = null;
        _completing = false;
        _onComplete = null;
        _onCancel = null;
    }

    private static async void CaptureFrame()
    {
        if (!Active || _screen is null || _timer is null && _frames > 0 || _completing)
        {
            return;
        }

        if (_work is not null)
        {
            // 正在拼上一帧：手动滚、画面在动时先把下一帧截好（叠着做），拼完马上接着拼；别的时候这一拍跳过。
            Prefetch();
            return;
        }

        try
        {
            // 只抓选区那一块（屏幕内容会变，冻结帧不能再用）；GDI 的屏幕 DC 用的就是全局的物理像素坐标。
            // 开抓前记下一共发了多少滚轮，拼完拿它和画面实际滚的对账（先截好的那一帧只有手动滚时才有，那时不对账）。
            var rect = _rect;
            var bgra = _prefetched;
            _prefetched = null;
            if (bgra is null)
            {
                _pacer?.Captured();
                // 锁着屏就不截：屏上是锁屏画面，不是那扇窗口。
                var locked = SessionLock.IsLocked() == true;
                bgra = locked ? null : ScreenCapture.CaptureRegion(rect);
                if (bgra is null && _canvas is not null)
                {
                    Block(locked);
                    return;
                }
            }

            if (bgra is null)
            {
                // 第一帧就没截到：还没有长图可留，说一声就收（同 mac）。
                NoticeHost.Show(T("长截图失败"), T("截屏失败"), NoticeTone.Error);
                Cancel();
                return;
            }

            Unblock();
            var canvas = _canvas;
            // 自动滚动时知道往哪边滚：一屏全是同一个字、几个位移一模一样时用它挑。手动滚往哪边都行。
            ScrollDirection? heading = _autoScroll ? _direction : null;
            var scrollbar = _scrollbar;
            var hasScrolled = _hasScrolled;
            // 只读画布；接上去在 Land（UI 线程）。
            var work = Task.Run(() =>
            {
                var pixels = new int[rect.Width * rect.Height];
                Buffer.BlockCopy(bgra, 0, pixels, 0, Math.Min(bgra.Length, pixels.Length * 4));
                var frame = new ScrollFrame(rect.Width, rect.Height, pixels, scrollbar);
                if (canvas is null)
                {
                    // 第一帧：建画布要的那几样先在这里算好。
                    frame.Analyze();
                    return new Tick(frame, null, hasScrolled);
                }

                // 和上次拼上的一样：不拿去拼（整片纯色时随便哪个重叠都对得上，会凭空长出空白）。
                return new Tick(
                    frame, ScrollPacer.Same(canvas.Reference.Hashes, frame.Hashes) ? null : canvas.Prepare(frame, heading), hasScrolled);
            });
            _work = work;
            if (!_autoScroll && _quietFrames == 0 && _frames > 0)
            {
                // 画面在动：拼这一帧的同时截下一帧。
                DispatcherQueue.GetForCurrentThread()?.TryEnqueue(DispatcherQueuePriority.Low, Prefetch);
            }

            var tick = await work;
            if (!ReferenceEquals(_work, work) || _completing)
            {
                // 算的时候长截图已经结束（放弃了、换了一轮）：这一拍不要了；「完成」正等着它：那边接。
                return;
            }

            _work = null;
            var (picture, step) = Land(tick);
            if (_pacer is { } tracked && _band is { } measured)
            {
                tracked.Band = measured.MovingRows.Count;
            }

            ScrollPreviewPanel.Update(picture);
            if (step == ScrollStep.Full)
            {
                // 到最长了：不替用户拷贝，停下来等他选（同 mac）。
                if (_autoScroll)
                {
                    HaltAuto();
                }

                if (!_full)
                {
                    _full = true;
                    ScrollPreviewPanel.SetStatus(T("已经最长了，按 Enter 拷贝"));
                    Log.Info($"scroll.full frames={_frames} height={picture.Height}");
                }
            }

            // 对不上时边框变橙，接上了换回粉色（REVIEW G2，mac ScrollBorderView.update(lost:)）；没动的那一拍不改，到最长以后不变橙
            if (step != ScrollStep.Unchanged)
            {
                RecordingFrame.SetScrollingLost(step == ScrollStep.Lost && !_full);
            }

            if (!_autoScroll)
            {
                ScheduleManual(step);
                return;
            }

            // 光标在面板附近（去点暂停、看预览）时这一帧不对账（同 mac）：那时不发滚轮，画面不动不能算到头。
            PInvoke.GetCursorPos(out var cursor);
            if (_autoScroll && _pacer is { } pacer && !ScrollPreviewPanel.Contains(cursor.X, cursor.Y, 16))
            {
                var back = pacer.After(step, _direction == ScrollDirection.Up ? -picture.LastShift : picture.LastShift);
                if (step == ScrollStep.Lost && pacer.Stopped == ScrollStopReason.None)
                {
                    // 也许是滚轮根本没落在在动的那一块上（光标停在选区里的外层页面上）：先把它挪进去。
                    AimAtBand();
                }

                if (back > 0)
                {
                    SendWheel(-back);
                }

                if (pacer.Stopped != ScrollStopReason.None)
                {
                    StopAutoScroll(pacer.Stopped);
                }
            }
        }
        catch (Exception ex)
        {
            _work = null;
            Log.Warn($"scroll.frame-failed {ex.GetType().Name}");
        }
    }

    /// <summary>截不到这一帧：自动滚动先停（记着，截到了接着滚），过 500 ms 再试。锁着屏时没人看，不说；别的时候状态行说一声。</summary>
    private static void Block(bool locked)
    {
        if (!_blocked)
        {
            _blocked = true;
            Log.Info($"scroll.blocked locked={locked} frames={_frames}");
        }

        if (_autoScroll)
        {
            _resumesAuto = true;
            HaltAuto();
        }

        if (!locked)
        {
            ScrollPreviewPanel.SetStatus(T("截屏失败"), warning: true);
        }

        if (_timer is { } timer)
        {
            timer.Stop();
            timer.Interval = BlockedInterval;
            timer.Start();
        }
    }

    /// <summary>又截到了：状态行换回来，原来在自动滚动的接着滚。手动滚的节奏拼完这一帧自己排（ScheduleManual）。</summary>
    private static void Unblock()
    {
        if (!_blocked)
        {
            return;
        }

        _blocked = false;
        Log.Info($"scroll.unblocked auto={_resumesAuto}");
        if (_resumesAuto)
        {
            _resumesAuto = false;
            BeginAutoScroll();
        }

        ScrollPreviewPanel.SetStatus(_autoScroll ? T("自动滚动中，Enter 完成，Esc 放弃") : T("滚动选区，或点 ▶ 自动滚动；Enter 完成，Esc 放弃"));
    }

    /// <summary>
    /// 把算好的一帧接上画布（只在 UI 线程上；「完成」等到的最后一拍也走这里）：返回画布、这一帧算哪种。
    /// </summary>
    private static (ScrollCanvas Canvas, ScrollStep Step) Land(Tick tick)
    {
        _frames++;
        var frame = tick.Frame;
        if (_canvas is not { } canvas)
        {
            return (StartFrom(frame), ScrollStep.Moved);
        }

        if (tick.Prepared is not { } prepared)
        {
            return (canvas, ScrollStep.Unchanged);
        }

        var reference = canvas.Reference;
        canvas.Apply(prepared);
        var step = canvas.Step;
        if (ScrollPacer.Restarts(step, tick.HasScrolled, _stitched))
        {
            // 还没开始滚、也没拼上过：这一帧重新当第一帧（同 mac restart(from:)）。
            _restarts++;
            Log.Info($"scroll.restart frames={_frames}");
            return (StartFrom(frame), ScrollStep.Unchanged);
        }

        if (step == ScrollStep.Moved)
        {
            // 真滚过了：变过的行 / 列记进「在动的那一块」（没滚时原地变的不算）。
            _stitched = true;
            _band?.NoteMoved(reference, frame);
        }
        else if (step == ScrollStep.Lost && ++_lostCount <= 40)
        {
            // 诊断（mac issue #57）：各步投票的最高票，用户报「对不上」时拿日志看是哪一步、差多少。只有数和步骤名。
            Log.Info($"scroll.lost auto={_autoScroll} {string.Join(", ", canvas.LastAttempts)}");
        }

        return (canvas, step);
    }

    /// <summary>从这一帧开始拼（第一帧，或者还没开始滚时重取）：画布、在动的那一块都从它重来。</summary>
    private static ScrollCanvas StartFrom(ScrollFrame frame)
    {
        // 一开始就自动滚动的那一轮也要算列（BeginAutoScroll 时 _band 还没建）。
        _band = new ScrollBand(frame.Width, frame.Height) { TracksColumns = _autoScroll };
        return _canvas = new ScrollCanvas(frame);
    }

    /// <summary>
    /// 手动滚：这一帧拼完排下一帧（ScrollPacer.ManualDelayMs）——在动就马上接着拼（拼的时候已经截好了下一帧），静止 40 / 200 ms
    /// （那一觉被选区里的滚轮叫醒，OnWheel）；对不上时状态行说一声，接上了换回来。
    /// </summary>
    private static void ScheduleManual(ScrollStep step)
    {
        // 到最长以后画面再动也不接，不用连着截。
        _quietFrames = step is ScrollStep.Unchanged or ScrollStep.Full ? _quietFrames + 1 : 0;
        if (step == ScrollStep.Lost && !_lostShown)
        {
            _lostShown = true;
            ScrollPreviewPanel.SetStatus(ScrollPacer.LostText, warning: true);
        }
        else if (step == ScrollStep.Moved && _lostShown)
        {
            _lostShown = false;
            ScrollPreviewPanel.SetStatus(T("滚动选区，或点 ▶ 自动滚动；Enter 完成，Esc 放弃"));
        }

        if (_timer is not { } timer || _paused)
        {
            return;
        }

        var delay = _prefetched is not null ? 0 : ScrollPacer.ManualDelayMs(_quietFrames);
        timer.Stop();
        timer.Interval = delay > 0 ? TimeSpan.FromMilliseconds(delay) : Interval;
        timer.Start();
        if (delay == 0)
        {
            DispatcherQueue.GetForCurrentThread()?.TryEnqueue(DispatcherQueuePriority.Low, CaptureFrame);
        }
    }

    /// <summary>手动滚、画面在动、正在拼上一帧时：先把下一帧截好（一次只存一帧）。</summary>
    private static void Prefetch()
    {
        if (!Active || _autoScroll || _completing || _work is null || _prefetched is not null || _quietFrames != 0)
        {
            return;
        }

        _prefetched = ScreenCapture.CaptureRegion(_rect);
        PrefetchCountForProbe++;
    }

    /// <summary>
    /// 选区里转了滚轮（WheelWake，只在手动长截图期间收）：静止时睡着的那一觉提前结束——停了一会儿再一甩，第一帧不用等满 200 ms。
    /// 滚轮事件比画面先到，马上截多半还没动，所以只把节奏拨回「刚静止」（40 ms 那档）、15 ms 后截。落在面板上是往回看预览，不管。
    /// </summary>
    private static void OnWheel(int x, int y)
    {
        // 滚轮、按下左键（拖别的程序的滚动条）不在自家面板上：用户开始滚了（在面板上滚是往回看预览，点是按按钮）。
        if (Active && !ScrollPreviewPanel.Contains(x, y, 0))
        {
            _hasScrolled = true;
        }

        if (!Active || _autoScroll || _completing || _quietFrames == 0 || !Inside(_rect, x, y) || _timer is not { } timer)
        {
            return;
        }

        _quietFrames = 1;
        if (_work is null)
        {
            timer.Stop();
            timer.Interval = TimeSpan.FromMilliseconds(15);
            timer.Start();
        }
    }

    /// <summary>
    /// 把光标放进在动的那一块（同 mac aimAtBand）：滚轮交给光标下的窗口，光标停在选区里别的地方（外层页面）就滚错了对象，画面不动、
    /// 怎么滚都对不上。光标已经在那一块上就不动；停在自家面板上（或选区外）照样挪进去。还没量出来时那一块就是整个选区。
    /// </summary>
    private static void AimAtBand()
    {
        var rows = _band?.MovingRows ?? default;
        var columns = _band?.MovingColumns ?? default;
        var (left, top, width, height) = ScrollBand.BandRect(_rect.Left, _rect.Top, _rect.Width, _rect.Height, rows, columns);
        PInvoke.GetCursorPos(out var cursor);
        var inside = cursor.X >= left && cursor.X < left + width && cursor.Y >= top && cursor.Y < top + height;
        if (inside && !ScrollPreviewPanel.Contains(cursor.X, cursor.Y, 0))
        {
            return;
        }

        SetCursorPos(left + width / 2, top + height / 2);
    }

    /// <summary>
    /// 开始 / 接着自动滚动：光标不在在动的那一块上（没量出来时是整个选区）、或停在面板上就挪进去（滚轮交给光标下的窗口），挂上帧回调。
    /// 自动滚动时不听滚轮叫醒（自己发的滚轮也收得到）。
    /// </summary>
    private static void BeginAutoScroll()
    {
        if (_pacer is not { } pacer)
        {
            return;
        }

        WheelWake.Stop();
        _prefetched = null;
        _hasScrolled = true;
        if (_band is { } band)
        {
            // 要它的左右边界才能把滚轮落进在动的那一块（手动滚的落点由用户的光标定，不算列）。
            band.TracksColumns = true;
        }

        AimAtBand();
        pacer.Begin();
        // 往最近长的那头滚（同 mac）；还没长过就是按 S / Shift+S 进来时的方向。
        _direction = _canvas?.Grown ?? _direction;
        _autoScroll = true;
        if (_timer is { } timer)
        {
            timer.Interval = AutoInterval;
        }

        if (!_framesHooked)
        {
            _framesHooked = true;
            _lastFrame = 0;
            CompositionTarget.Rendering += OnRendering;
        }

        ScrollPreviewPanel.SyncAuto();
    }

    /// <summary>停掉帧回调、抓帧回到慢的间隔（手动滚、暂停、叫停之后）。</summary>
    private static void UnhookFrames()
    {
        if (_framesHooked)
        {
            _framesHooked = false;
            CompositionTarget.Rendering -= OnRendering;
        }

        if (_timer is { } timer)
        {
            timer.Interval = Interval;
        }

        ScrollPreviewPanel.SyncAuto();
    }

    /// <summary>
    /// 屏幕每刷新一帧（自动滚动时）：按速度发这一帧的那一小段。光标在面板附近（去点按钮、看预览）先不发（滚轮会落到面板上），
    /// 移出选区 = 暂停（也免得滚到别的窗口）。
    /// </summary>
    private static void OnRendering(object? sender, object args)
    {
        var now = Stopwatch.GetTimestamp();
        var seconds = _lastFrame == 0 ? 1 / 60.0 : (double)(now - _lastFrame) / Stopwatch.Frequency;
        _lastFrame = now;
        _renderFrames++;
        if (!Active || !_autoScroll || _pacer is not { } pacer || _completing)
        {
            return;
        }

        PInvoke.GetCursorPos(out var cursor);
        if (ScrollPreviewPanel.Contains(cursor.X, cursor.Y, 16))
        {
            return;
        }

        if (!Inside(_rect, cursor.X, cursor.Y))
        {
            Pause();
            return;
        }

        var units = pacer.Frame(seconds);
        if (units != 0)
        {
            SendWheel(units);
        }
    }

    private static bool Inside(PixelBounds rect, int x, int y)
        => x >= rect.Left && x < rect.Right && y >= rect.Top && y < rect.Bottom;

    /// <summary>
    /// 往滚动方向发 units 个滚轮单位（120 = 一格；负数往回退），交给光标下的窗口。不到一格的量支持高精度滚轮的程序按比例滚，
    /// 老程序攒满一格才滚（ScrollPacer 算「到头」时会等发满一格）。
    /// </summary>
    private static unsafe void SendWheel(int units)
    {
        try
        {
            var input = new INPUT { type = INPUT_TYPE.INPUT_MOUSE };
            input.Anonymous.mi = new MOUSEINPUT
            {
                dx = 0,
                dy = 0,
                // 滚轮往下（内容往上走）是负数。
                mouseData = unchecked((uint)(_direction == ScrollDirection.Down ? -units : units)),
                dwFlags = MOUSE_EVENT_FLAGS.MOUSEEVENTF_WHEEL,
                time = 0,
                dwExtraInfo = 0,
            };
            PInvoke.SendInput(1, &input, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
        }
        catch (Exception ex)
        {
            Log.Warn($"scroll.wheel-failed {ex.GetType().Name}");
        }
    }

    /// <summary>ScrollPacer 叫停：滚到头了、或者连着几帧对不上。手动滚、Enter 完成照常。</summary>
    private static void StopAutoScroll(ScrollStopReason reason)
    {
        HaltAuto();
        var end = _direction == ScrollDirection.Down ? T("已经滚到底了") : T("已经滚到顶了");
        ScrollPreviewPanel.SetStatus(
            reason == ScrollStopReason.Lost
                ? T("对不上，已停止自动滚动：可以自己慢慢滚，Enter 完成")
                : T("{0}，Enter 完成，Esc 放弃", end),
            warning: reason == ScrollStopReason.Lost);
        Log.Info($"scroll.auto-stopped reason={reason} frames={_frames} render-frames={_renderFrames} gain={_pacer?.Gain:F2}");
    }

    private static void OnHiddenMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        if (message == PInvoke.WM_HOTKEY && wParam.Value == ResumeId)
        {
            Resume();
        }
    }

    private static void Pause()
    {
        if (_paused || !Active)
        {
            return;
        }

        _paused = true;
        HaltAuto();
        PInvoke.RegisterHotKey(HiddenWindow.Hwnd, ResumeId, 0, (uint)VIRTUAL_KEY.VK_A);
        ScrollPreviewPanel.SetStatus(T("自动滚动暂停了（光标移出了选区）：按 A 或点 ▶ 继续，Enter 完成"), warning: true);
        Log.Info("scroll.paused");
    }

    private static void Resume()
    {
        if (!_paused || !Active)
        {
            return;
        }

        _paused = false;
        // 停着的时候用户可能自己滚过：Begin 把参照清成现在、计数清零。
        BeginAutoScroll();
        PInvoke.UnregisterHotKey(HiddenWindow.Hwnd, ResumeId);
        ScrollPreviewPanel.SetStatus(T("自动滚动中，Enter 完成，Esc 放弃"));
        Log.Info("scroll.resumed");
    }

    /// <summary>自动滚动停下（点了停、叫停、暂停、截不到），之后就是手动滚：不再发滚轮、不再算列，听滚轮叫醒。</summary>
    private static void HaltAuto()
    {
        _autoScroll = false;
        UnhookFrames();
        if (_band is { } band)
        {
            band.TracksColumns = false;
        }

        if (Active && !_completing)
        {
            WheelWake.Start(OnWheel);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    /// <summary>
    /// 线程池上算好的一拍：这一帧、它滚了多少（和上次拼上的一样、或者是第一帧时是 null）、截它的时候用户开始滚了没有。
    /// </summary>
    private readonly record struct Tick(ScrollFrame Frame, ScrollPrepared? Prepared, bool HasScrolled);
}

/// <summary>长截图拼完拿它做什么（面板上的 ✓ 拷贝、标注、存储、另存为；REVIEW G2）。</summary>
internal enum ScrollOutput
{
    Copy,
    Annotate,
    Save,
    SaveAs,
}
