// 录屏叠加摄像头（PLAN-v52，照 mac 0.12.0 Screenshot/RecordCamera.swift 和 ScreenRecorder 的「摄像头」一段；对标 Loom 的气泡、CleanShot X）：
// 屏幕上一个能拖的圆形摄像头小窗，录屏照常把它录进去。画面从 CameraFeed 来，窗口是 CameraBubble，悬停控件是 CameraControls，这里管什么时候
// 出来、摆在哪、收、授权和开不起来怎么说。全在 UI 线程上。
// - 开关：录制条的「摄像头」（设置 RecordCamera 记住上次，默认关）和录制控制条上那颗（录制中途开 / 关）；只录声音没有。
//   点小窗的 ✕ = 关掉摄像头，设置写回关，两处的开关跟着变。
// - 位置：框选调整时摆在选区里的右下角、离右边和底边 24，整屏录制是工作区的右下角。没拖过就跟着选区走，拖过就留在拖到的地方
//   （只管这一次框选 + 录制）；换到另一块屏框选、下一次录又回右下角。压着录制条 / 控制条 / 按键胶囊就抬到它们上面。拖出屏幕的松手时夹回来。
// - 大小：小 / 中 / 大（120 / 180 / 260 DIP，默认中，设置 RecordCameraSize）；没拖过的按右下角换，拖过的按中心换。
// - 开摄像头要半秒到一秒多：框选时一出来就在后台开，先是深色圆；开录前最多再等 3 秒（PrepareAsync），录制中从控制条打开时开起来了才露小窗。
// - 收：录完 / 放弃在文件写完之后（停的那一刻先收的话视频最后几帧就没有它），框选取消、倒数取消、没开成当场收。
//   暂停时不收；暂停中锁屏 / 睡眠 / 熄屏停摄像头、小窗画占位，继续、解锁、亮屏再开（Suspend / Resume）。用着的断开了、出错了自己收。
// - 录屏中截图：框选期间小窗不接鼠标（SetPassive），截图拍不到它（CaptureCover）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Win32;

namespace KittyTools;

internal static class RecordCamera
{
    /// <summary>开录前等摄像头开起来最多多久：再长就先开始倒数，画面好了自己补上。</summary>
    private const int PrepareMs = 3000;

    private static CameraFeed? _feed;
    private static Task<CameraStart>? _opening;
    private static Task _closing = Task.CompletedTask;

    /// <summary>每收一次加一：开到一半收掉的，开好了也不要。</summary>
    private static int _generation;

    /// <summary>跟着的区域、那块屏的工作区和缩放、要让开的东西（屏幕物理像素）。</summary>
    private static (PixelRect Region, WorkArea Visible, double Scale, PixelRect[] Avoid)? _anchor;

    /// <summary>用户拖过：不再跟着区域。</summary>
    private static bool _moved;
    private static bool _suspended;
    private static bool _passive;
    private static CameraControls? _controls;
    private static DispatcherQueueTimer? _hiding;

    /// <summary>这一次录的是哪：区域，或一扇窗口（录制中从控制条打开时摆到它的右下角）。</summary>
    private static (PixelBounds Region, IntPtr Window)? _recorded;

    /// <summary>小窗出来了 / 收了 / 正在开：录制控制条的开关跟着变。</summary>
    public static event Action? Changed;

    /// <summary>用户点了 ✕：框选时录制条的开关跟着变（ScreenshotSession 接，框选完放掉）。</summary>
    public static Action? OnDismiss { get; set; }

    public static bool IsShown => CameraBubble.IsVisible;

    /// <summary>截图自检：悬停控件的窗口（没建过是 0）。</summary>
    internal static IntPtr ControlsHandle => _controls?.Handle ?? IntPtr.Zero;

    /// <summary>录制中从控制条打开、还没开起来（小窗还没露）。</summary>
    public static bool IsOpening => !CameraBubble.IsVisible && _opening is not null;

    private static CameraSize Size => RecordCameraRules.Parse(SettingsService.Current.RecordCameraSize);

    // ---- 出来、收

    /// <summary>
    /// 摆到 region（选区 / 被录的区域）的右下角，visible 是那块屏的工作区，压着 avoid 里的东西就往上抬；拖过就不跟（换了一块屏就又跟）。
    /// 还没出来就先露出来、后台开摄像头。
    /// </summary>
    public static void Follow(PixelRect region, WorkArea visible, double scale, params PixelRect[] avoid)
    {
        var shown = CameraBubble.IsVisible;
        if (_anchor is { } before)
        {
            // 每次重画都会来：没变就不动（正在换大小的也不打断）
            if (shown && before.Region == region && before.Visible == visible && Enumerable.SequenceEqual(before.Avoid, avoid))
            {
                return;
            }

            if (before.Visible != visible)
            {
                // 换了一块屏框选：拖过的位置在原来那块屏上（录不进新选区），回到新选区的右下角
                _moved = false;
            }
        }

        _anchor = (region, visible, scale, avoid);
        if (shown)
        {
            if (!_moved)
            {
                CameraBubble.Place(DefaultFrame(), scale);
                // 指针停在小窗上、用方向键挪选区时控件正露着：跟着走（mac 是小窗的子窗口）
                PlaceControls();
            }

            return;
        }

        CameraBubble.Dragged = OnDragged;
        CameraBubble.Dropped = OnDropped;
        CameraBubble.Hovered = OnHover;
        CameraBubble.DisplaysChanged = OnDropped;
        CameraBubble.DisplayPower = OnDisplayPower;
        CameraBubble.Show(_moved ? CameraBubble.Frame : DefaultFrame(), scale);
        // 正在开的时候开始截图的：小窗这会儿才建出来，补上不接鼠标
        CameraBubble.SetPassive(_passive);
        _ = OpenAsync();
        Changed?.Invoke();
    }

    /// <summary>暂时藏起来（框选时选区没了：右键重新框）；摄像头不停，选好了接着用。</summary>
    public static void Hide()
    {
        HideControls();
        CameraBubble.Hide();
    }

    /// <summary>程序收（录完、放弃、取消、框选取消、断开）：关窗口、停摄像头，设置不动。</summary>
    public static void Close()
    {
        var changed = CameraBubble.IsVisible || _opening is not null;
        _generation++;
        _hiding?.Stop();
        _controls?.Close();
        _controls = null;
        CameraBubble.Close();
        StopFeed();
        _suspended = false;
        _anchor = null;
        _moved = false;
        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>用户点了 ✕、控制条上的开关：关掉摄像头，设置写回关。</summary>
    public static void Dismiss()
    {
        Save(on: false);
        Close();
        OnDismiss?.Invoke();
        RecordingHud.Say(T("摄像头：关"));
    }

    /// <summary>停录的那一刻：悬停控件当场收，小窗等文件写完再收。</summary>
    public static void HideControls()
    {
        _hiding?.Stop();
        _controls?.Hide();
    }

    /// <summary>录屏中截图：框选期间不接鼠标、收起悬停控件；结束时放开。</summary>
    public static void SetPassive(bool passive)
    {
        _passive = passive;
        CameraBubble.SetPassive(passive);
        if (passive)
        {
            HideControls();
        }
    }

    // ---- 开摄像头

    /// <summary>开着的、正在开的不再开。开不起来小窗画占位（开着小窗时）。</summary>
    private static Task<CameraStart> OpenAsync()
    {
        if (_feed is not null)
        {
            return Task.FromResult(CameraStart.Live);
        }

        if (_opening is { } running)
        {
            return running;
        }

        var opening = OpenCoreAsync(_generation);
        _opening = opening.IsCompleted ? null : opening;
        return opening;
    }

    private static async Task<CameraStart> OpenCoreAsync(int generation)
    {
        CameraBubble.ShowPlaceholder(symbol: false);
        // 刚收掉的那一路、开到一半不要了的那一次先放开（独占着的话马上再开会被自己挡住）；驱动卡住了不陪它等
        await Task.WhenAny(_closing, Task.Delay(2000));
        var queue = DispatcherQueue.GetForCurrentThread();
        var (start, feed) = generation == _generation
            ? await CameraFeed.OpenAsync(lost => queue.TryEnqueue(() => OnLost(lost)))
            : (CameraStart.Unavailable, null);
        if (generation != _generation)
        {
            // 开到一半已经收掉了：这一路不要了，放开了才算完（下一次等的就是它，StopFeed）
            if (feed is not null)
            {
                await feed.StopAsync();
            }

            return CameraStart.Unavailable;
        }

        _opening = null;
        _feed = feed;
        if (start == CameraStart.Live)
        {
            _suspended = false;
        }
        else
        {
            CameraBubble.ShowPlaceholder(symbol: true);
        }

        return start;
    }

    private static void StopFeed()
    {
        if (_feed is { } feed)
        {
            _closing = feed.StopAsync();
        }
        else if (_opening is { } opening)
        {
            _closing = opening;
        }

        _feed = null;
        _opening = null;
    }

    /// <summary>用着的摄像头断开 / 出错。第一帧刚到就断开的，这边还没记上是哪一路：等开的那一步走完再认。</summary>
    private static async void OnLost(CameraFeed feed)
    {
        if (_opening is { } opening)
        {
            await opening;
        }

        if (ReferenceEquals(feed, _feed))
        {
            Drop();
        }
    }

    /// <summary>摄像头用不了了：收掉小窗；录着（含倒数）时说一声，录屏不停。</summary>
    private static void Drop()
    {
        Close();
        if (RecordingHost.IsRecording || RecordingCountdown.Active)
        {
            NoticeHost.ShowWith(T("摄像头断开了"), T("后面的画面里没有摄像头小窗"), NoticeTone.Warning, Glyphs.VideoOff, null);
        }
    }

    /// <summary>暂停中锁屏 / 睡眠 / 熄屏：停摄像头（没人在看时灯不亮着），小窗画占位；继续、解锁、醒来、亮屏时 Resume 再开。</summary>
    public static void Suspend()
    {
        if (_feed is null && _opening is null)
        {
            return;
        }

        if (!CameraBubble.IsVisible)
        {
            // 刚从控制条打开、画面还没来：当没开过（控制条那颗跟着变回关）
            Close();
            return;
        }

        _generation++;
        StopFeed();
        _suspended = true;
        CameraBubble.ShowPlaceholder(symbol: true);
    }

    /// <summary>
    /// 解锁、醒来、继续录：停掉的摄像头再开。开不回来（刚醒来时外接的常常还没认回来）而录制还暂停着：留着占位，继续的时候再试一次（同 mac）；
    /// 已经接着录了就当断开：收掉、说一声，不把一个灰圆一直录进去。
    /// </summary>
    public static async void Resume()
    {
        if (!_suspended || !CameraBubble.IsVisible)
        {
            return;
        }

        var generation = _generation;
        if (await OpenAsync() != CameraStart.Live && generation == _generation && !RecordingHost.IsPaused)
        {
            Drop();
        }
    }

    /// <summary>暂停着熄屏（没锁）也停，亮屏再开（mac keepsPaused 的 displaySleep）；锁着的等解锁。正录着时系统不熄屏，不用管。</summary>
    private static void OnDisplayPower(bool on)
    {
        if (!on && RecordingHost.IsPaused)
        {
            Suspend();
        }
        else if (on && SessionLock.IsLocked() != true)
        {
            Resume();
        }
    }

    // ---- 录屏

    /// <summary>
    /// 开录前（遮罩收起后、倒数前，mac cameraAllowed；麦克风已经看过，withoutMicrophone = 它没拿到授权）：录制条上关着就不带（框选时出过的收掉）；
    /// 没授权照样开录、不带，开关写回关、提示和麦克风那句并成一条、录完打开设置页；能用就等它开起来（最多 3 秒），没出来的摆到右下角、
    /// 拖过的留在原地；没有摄像头收掉、开关写回关；有但这会儿开不了收掉、开关不动。
    /// </summary>
    public static async Task PrepareAsync(PixelBounds region, IntPtr window, bool withoutMicrophone)
    {
        _recorded = (region, window);
        var on = SettingsService.Current.RecordCamera;
        var refused = on && RecordingAccess.Camera() != CameraAccess.Allowed;
        if (!on || refused)
        {
            Close();
            Refused(withoutMicrophone, refused);
            return;
        }

        Refused(withoutMicrophone, camera: false);
        var generation = _generation;
        var opening = OpenAsync();
        await Task.WhenAny(opening, Task.Delay(PrepareMs));
        if (generation != _generation)
        {
            // 等的时候点了 ✕（不要了）、取消了
            return;
        }

        var report = ReportAsync(opening, generation);
        if (!report.IsCompleted)
        {
            // 还没开起来：先露出深色圆、开始倒数，结果出来再说
            FollowRecorded();
        }
    }

    /// <summary>开录前开摄像头的结果：开起来了摆好；开不起来的收掉、说一句。开到一半已经收掉的（取消了、点了 ✕）不管。</summary>
    private static async Task ReportAsync(Task<CameraStart> opening, int generation)
    {
        var start = await opening;
        if (generation != _generation)
        {
            return;
        }

        if (start == CameraStart.Live)
        {
            FollowRecorded();
            return;
        }

        Close();
        switch (start)
        {
            case CameraStart.NoAccess:
                Refused(microphone: false, camera: true);
                break;
            case CameraStart.NoCamera:
                Save(on: false);
                NoticeHost.ShowWith(T("找不到摄像头"), T("这段录屏不带摄像头"), NoticeTone.Warning, Glyphs.VideoOff, null);
                break;
            default:
                NoticeHost.ShowWith(T("摄像头这会儿开不了"), T("可能被别的 App 占着，这段录屏不带摄像头"), NoticeTone.Warning, Glyphs.VideoOff, null);
                break;
        }
    }

    /// <summary>麦克风、摄像头没拿到授权的那条提示（两样都有就并成一条）；摄像头的开关写回关、录完打开设置页（麦克风的已经在 RecordingAccess 里做了）。</summary>
    private static void Refused(bool microphone, bool camera)
    {
        if (camera)
        {
            Save(on: false);
            RecordingAccess.OpenCameraPageLater();
        }

        if (RecordCameraRules.DeniedNotice(microphone, camera) is { } notice)
        {
            // 两样都有时按钮给摄像头那一页（同 mac）：麦克风那一页录完自己会打开
            NoticeHost.Show(
                notice.Title, notice.Detail, NoticeTone.Warning,
                NoticeActions.SystemSettings(camera ? RecordingAccess.CameraPage : RecordingAccess.MicrophonePage));
        }
    }

    /// <summary>真的开录了（不经过倒数的自检、调试也走这里）：记下录的是哪，控制条上那颗要用。</summary>
    public static void Recording(PixelBounds region, IntPtr window) => _recorded = (region, window);

    /// <summary>
    /// 录制中点了控制条上的摄像头：开着就关（同点小窗的 ✕，正在开的也停掉）；关着就开——开起来了才露小窗、写回开、播报。
    /// 开不起来的各说各的；没授权时只给「打开设置」的按钮，不自己打开（会录进画面）。
    /// </summary>
    public static async Task ToggleAsync()
    {
        if (IsShown || IsOpening)
        {
            Dismiss();
            return;
        }

        var access = RecordingAccess.Camera();
        if (access != CameraAccess.Allowed)
        {
            ShowDenied(access);
            return;
        }

        var generation = _generation;
        var opening = OpenAsync();
        Changed?.Invoke();
        var start = await opening;
        if (generation != _generation)
        {
            // 等的时候又点了一下、录制已经收尾了：不再开回来
            return;
        }

        if (start == CameraStart.Live && RecordingHost.IsRecording)
        {
            FollowRecorded();
            Save(on: true);
            RecordingHud.Say(T("摄像头：开"));
            return;
        }

        Close();
        Changed?.Invoke();
        if (!RecordingHost.IsRecording)
        {
            return;
        }

        if (start == CameraStart.NoAccess)
        {
            // 几个开关看着都开、打开设备还是「拒绝访问」（公司的策略关掉的）
            ShowDenied(CameraAccess.Denied);
        }
        else if (start == CameraStart.NoCamera)
        {
            NoticeHost.ShowWith(T("找不到摄像头"), T("接上摄像头再试"), NoticeTone.Warning, Glyphs.VideoOff, null);
        }
        else
        {
            NoticeHost.ShowWith(T("摄像头这会儿开不了"), T("可能被别的 App 占着，等一下再试"), NoticeTone.Warning, Glyphs.VideoOff, null);
        }
    }

    private static void ShowDenied(CameraAccess access) => NoticeHost.Show(
        T("没有摄像头授权"), RecordCameraRules.AllowHint(access), NoticeTone.Warning,
        NoticeActions.SystemSettings(RecordingAccess.CameraPage));

    /// <summary>
    /// 自检：--record-test（录一扇窗口）、--record-region（录一块屏幕）带 --record-camera 时，开录后像点了控制条那颗一样打开；
    /// 配 KITTY_FAKE_CAMERA=pattern 不用真的摄像头，看录出来的视频里有没有小窗、左蓝右粉（已经翻转）。
    /// </summary>
    internal static async void ToggleForProbe()
    {
        if (!Environment.GetCommandLineArgs().Contains("--record-camera", StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        // 开录要建录制器，不是当场就录上：等到录上再点（最多 5 秒）
        for (var tries = 0; !RecordingHost.IsRecording && tries < 50; tries++)
        {
            await Task.Delay(100);
        }

        if (RecordingHost.IsRecording && !IsShown)
        {
            _ = ToggleAsync();
        }
    }

    /// <summary>
    /// 录着的那扇窗口挪了（RecordingFrame 每 200 ms 看一眼）：没拖过的小窗跟到它的右下角，不然就留在原处、录不进去了。
    /// 用户关掉的不重新打开，拖过的留在拖到的地方（同 mac）。
    /// </summary>
    internal static void WindowMoved()
    {
        if (IsShown)
        {
            FollowRecorded();
        }
    }

    /// <summary>摆到被录的区域（录窗口时是它此刻的位置）的右下角，让开录制控制条和按键胶囊。</summary>
    private static void FollowRecorded()
    {
        if (_recorded is not { } recorded)
        {
            return;
        }

        var region = recorded.Window != IntPtr.Zero && RecordingFrame.WindowBounds(recorded.Window) is { } now ? now : recorded.Region;
        var area = new PixelRect(region.Left, region.Top, region.Width, region.Height);
        var display = Displays.AtPoint(region.Left + region.Width / 2, region.Top + region.Height / 2);
        var hud = RecordingHud.Occupies(region);
        if (!SettingsService.Current.RecordKeys)
        {
            Follow(area, display.Work, display.Scale, hud);
            return;
        }

        // 胶囊宽多少看按了什么：按最宽的让
        var bottom = RecordingOverlay.KeysBottom(area, RecordingHud.DefaultFrame(region), display.Scale);
        Follow(area, display.Work, display.Scale, hud, RecordingOverlay.KeysFrame(double.MaxValue, bottom, area, display.Scale));
    }

    // ---- 大小、拖、悬停控件

    private static int Pixels(double dip, double scale) => (int)Math.Round(dip * scale);

    private static PixelRect DefaultFrame()
    {
        var (region, visible, scale, avoid) = _anchor!.Value;
        return RecordCameraRules.DefaultFrame(
            Pixels(RecordCameraRules.Diameter(Size), scale), region, visible, Pixels(RecordCameraRules.MarginDip, scale), avoid);
    }

    private static void Save(bool on)
    {
        SettingsService.Current.RecordCamera = on;
        SettingsService.Save();
    }

    /// <summary>换大小（悬停控件）：记住；没拖过的按区域右下角重摆，拖过的按中心换（夹回屏里），settle 过去。</summary>
    private static void Resize(CameraSize size)
    {
        SettingsService.Current.RecordCameraSize = RecordCameraRules.Key(size);
        SettingsService.Save();
        _controls?.Select(size);
        _controls?.Announce(T("摄像头小窗：{0}", RecordCameraRules.Title(size)));
        if (!CameraBubble.IsVisible)
        {
            return;
        }

        if (!_moved && _anchor is { } anchor)
        {
            CameraBubble.Glide(DefaultFrame(), anchor.Scale, PlaceControls);
        }
        else
        {
            Settle();
        }
    }

    private static void OnDragged()
    {
        _moved = true;
        PlaceControls();
    }

    /// <summary>松手、显示器变了：出了屏就夹回来；挪到缩放不同的屏上的按那块屏换直径（中心不动）。</summary>
    private static void OnDropped()
    {
        if (CameraBubble.IsVisible)
        {
            Settle();
        }
    }

    private static void Settle()
    {
        var frame = CameraBubble.Frame;
        var scale = Displays.AtPoint(frame.X + frame.Width / 2, frame.Y + frame.Height / 2).Scale;
        var screens = ScreenCapture.Monitors()
            .Select(monitor => new WorkArea(monitor.Bounds.Left, monitor.Bounds.Top, monitor.Bounds.Right, monitor.Bounds.Bottom))
            .ToList();
        var resized = RecordCameraRules.Resized(frame, Pixels(RecordCameraRules.Diameter(Size), scale));
        CameraBubble.Glide(RecordCameraRules.Clamped(resized, screens), scale, PlaceControls);
    }

    private static void OnHover(bool inside)
    {
        if (_passive)
        {
            return;
        }

        if (inside)
        {
            _hiding?.Stop();
            ShowControls();
            return;
        }

        // 离开小窗或控件：等一下，还不在两者上就收（从小窗挪到下面的控件要经过中间的空隙）
        if (_hiding is null)
        {
            _hiding = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _hiding.Interval = TimeSpan.FromMilliseconds(RecordCameraRules.HideControlsMs);
            _hiding.IsRepeating = false;
            _hiding.Tick += (_, _) =>
            {
                PInvoke.GetCursorPos(out var cursor);
                if (!RecordCameraRules.Hits(CameraBubble.Frame, cursor.X, cursor.Y) && _controls?.Contains(cursor.X, cursor.Y) != true)
                {
                    _controls?.Hide(animated: true);
                }
            };
        }

        _hiding.Stop();
        _hiding.Start();
    }

    private static void ShowControls()
    {
        if (!CameraBubble.IsVisible)
        {
            return;
        }

        _controls ??= new CameraControls(Resize, Dismiss, OnHover);
        _controls.Select(Size);
        _controls.Place(CameraBubble.Frame);
        _controls.Show();
    }

    private static void PlaceControls()
    {
        if (_controls is { IsShown: true } controls && CameraBubble.IsVisible)
        {
            controls.Place(CameraBubble.Frame);
        }
    }
}
