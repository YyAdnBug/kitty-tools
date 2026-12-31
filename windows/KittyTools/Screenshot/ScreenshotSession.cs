// 一次截图会话：冻结帧 → 每块屏一个遮罩 → 框选 / 吸附 / 放大镜 / 快捷键出图。
// 截图模式出图后停下（标注工具栏在下一轮补）；识字 / 截图翻译模式松手就确认。
// 会话期间暂停全部全局热键，结束再注册回来。
// 跨屏框选（PLAN-v30 §4 = PLAN-v24 C1–C7 的窗口那一半，X1–X6）：选区还是记在 SelectionScreen 的屏内坐标里，但可以伸出这块屏；
// SelectionScreen 永远是和选区相交最大的那块（ScreenSpan.Owner，SetSelection 时换算），工具栏、尺寸胶囊、标注都在它上面。
// 跨了两块以上（Spans）时只能出图：拷贝、存储、钉图、识字、交给翻译浮窗；出图从各块屏的冻结帧拼（ComposeSpan），空角填黑、按物理像素原样拼。
// 只有一块屏、或者选区整块在一块屏里时什么都不变。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;

namespace KittyTools;

internal enum ScreenshotMode
{
    Capture,
    Ocr,
    Translate,
    Record,
}

internal sealed partial class ScreenshotSession
{
    private static ScreenshotSession? _current;

    /// <summary>这次框选是怎么结束的（只给日志，mac「框选结束」）：出图的各处写上自己的，什么都没出就是 cancel。</summary>
    internal string Outcome { get; set; } = "cancel";

    private readonly List<SelectionOverlayWindow> _overlays = new();
    private bool _finished;

    /// <summary>正在出图（编图、抓窗口、等一键打码要一会儿，遮罩这时还开着）：再按一次不再出一份。</summary>
    private bool _outputting;

    /// <summary>已经收起了：出图等回来的时候看它，按了 Esc 的不再写剪贴板、不存文件（mac 的 finish 是一次性的）。</summary>
    internal bool IsFinished => _finished;

    /// <summary>要出图了（拷贝、存储、钉、识字、交给翻译浮窗）：已经在出、已经收起了的交回 false。没出成、又没收起的用 EndOutput 放开。</summary>
    internal bool TryBeginOutput()
    {
        if (_finished || _outputting)
        {
            return false;
        }

        _outputting = true;
        return true;
    }

    internal void EndOutput() => _outputting = false;

    /// <summary>进遮罩时前台的程序（截图历史的「来源」，PLAN-v9 S13）。</summary>
    private string? _sourceName;

    public ScreenshotSession(ScreenshotMode mode, List<FrozenScreen> screens, List<SnapWindow> windows)
    {
        Mode = mode;
        LastRegion = SavedRegion(recording: mode == ScreenshotMode.Record);
        Screens = screens;
        Windows = windows;
        _boxes = screens.Select(screen => (screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Right, screen.Bounds.Bottom)).ToList();
    }

    /// <summary>各块屏的全局矩形（顺序同 Screens，ScreenSpan 用；Finish 清掉 Screens 之后也不再用它）。</summary>
    private readonly List<(int Left, int Top, int Right, int Bottom)> _boxes;

    public static bool IsActive => _current is not null;

    /// <summary>结束当前会话（含内存探针这种没有遮罩交互的调用方）。</summary>
    public static void FinishCurrent() => _current?.Finish();

    /// <summary>
    /// 框选期间插拔显示器、改分辨率（WM_DISPLAYCHANGE）：冻结帧和遮罩都对不上现在的屏幕了（拔掉那块屏的遮罩会被系统挪到剩下的屏上盖着），
    /// 直接退出这次截图。长截图已经收了遮罩，不动它。
    /// </summary>
    public static void DisplaysChanged()
    {
        if (_current is { _overlays.Count: > 0 } session)
        {
            Log.Info("screenshot.displays-changed");
            session.Finish();
            NoticeHost.Show(T("截图已取消"), T("显示器变了，再截一次"), NoticeTone.Normal);
        }
    }

    public static void AuditAccessibility()
    {
        if (_current is not null)
        {
            foreach (var overlay in _current._overlays)
            {
                overlay.AuditAccessibility();
            }
        }
    }

    /// <summary>
    /// 按「上次区域」选回来的那一块（物理像素；null = 没有）：开始时按这一次是截图还是录屏定下，中途切成录屏也不换（PLAN-v63，mac session.lastRegion）。
    /// </summary>
    public PixelBounds? LastRegion { get; }

    /// <summary>录屏、截图各记各的（mac recordingLastRegion / screenshotLastRegion）：一段一段地录的人中间截了张图，录屏的那一块还在；没录过时用截图的。</summary>
    private static PixelBounds? SavedRegion(bool recording)
    {
        var settings = SettingsService.Current;
        if (recording && settings.RecordingLastRegion is [var x, var y, >= 8 and var width, >= 8 and var height])
        {
            return new PixelBounds(x, y, x + width, y + height);
        }

        return settings.ScreenshotLastWidth < 8 || settings.ScreenshotLastHeight < 8
            ? null
            : new PixelBounds(settings.ScreenshotLastX, settings.ScreenshotLastY,
                settings.ScreenshotLastX + settings.ScreenshotLastWidth, settings.ScreenshotLastY + settings.ScreenshotLastHeight);
    }

    /// <summary>截图调整时按 R / 点「录屏」会切成 Record（SwitchToRecording），别的时候不变。</summary>
    public ScreenshotMode Mode { get; private set; }

    /// <summary>
    /// 截图翻译、设置 › 翻译开着「把译文直接盖回截图上」（PLAN-v16 S1）：会话按截图开（同一个编辑页），框完松手自动就地翻译。
    /// </summary>
    public bool AutoTranslate { get; private init; }

    /// <summary>尺寸胶囊锁住的比例（宽 / 高），null = 自由；框选、拖手柄都按它（mac session.lockedRatio，PLAN-v9 S4）。</summary>
    public double? LockedRatio { get; set; }

    /// <summary>
    /// 按 H 藏起了工具栏、样式托盘和调整阶段的尺寸胶囊（PLAN-v29 S2，mac barsHidden）：这一次截图里一直藏着（重新框也是、几块屏共用），
    /// 再按一次回来。只在截图（Capture）里。
    /// </summary>
    public bool BarsHidden { get; set; }

    public List<FrozenScreen> Screens { get; }

    public List<SnapWindow> Windows { get; }

    public FrozenScreen? SelectionScreen { get; private set; }

    public RectD Selection { get; private set; }

    public bool HasSelection => SelectionScreen is not null && Selection.Width >= 1 && Selection.Height >= 1;

    /// <summary>只冻结了鼠标那块屏、别的屏照常显示（设置 › 截图「只冻结鼠标所在的屏幕」）：还没框选时点到别的程序就收起（遮罩 OnActivated）。</summary>
    public bool LeavesScreensLive { get; private init; }

    /// <summary>
    /// autoScroll：「长截图」那个快捷键开的（PLAN-v63，mac scrollScreenshot），和截图同一个框选，框完松手、单击选中直接转长截图。
    /// picksColor：「取色」那个快捷键开的（mac pickColor），只有放大镜，点一下复制那一点的色值。
    /// </summary>
    public static void Start(ScreenshotMode mode, bool autoScroll = false, bool picksColor = false)
    {
        if (_current is not null || TranslateHost.IsSelectionBusy)
        {
            // 划词还在取词：不要叠一次截图（两边都要拿剪贴板 / 前台）。
            return;
        }

        SelectionOverlayWindow.EndLeaving();
        // 截图历史记来源（PLAN-v9 S13）：开遮罩之前、我们的面板还没收起时记下前台是谁（前台是我们自己就不记）。
        var source = ForegroundAppName();
        // 便签屏幕边缘那叠（PLAN-v13 第 6 批）：扇着的收起；打开着的便签框选 / 录屏时留着（它是内容），识字、截图翻译时没固定的收。
        NoteDeck.Suspend(mode is ScreenshotMode.Ocr or ScreenshotMode.Translate ? NoteDeck.Suspension.UnlessPinned : NoteDeck.Suspension.KeepsOpen);
        ShellRuntime.Instance?.HotKeys.UnregisterAll();
        // 本程序开着的面板（剪贴板、启动器、翻译浮窗）：截图、录屏时留在冻结帧里（块 4 复查 C5，mac hidingPanels: false——面板是内容，
        // 能悬停、单击选中）；识字、截图翻译收没固定的（mac hideUnpinnedPanels），同上一行的便签那叠。
        // 遮罩一拿前台，没固定的面板照旧自己收起（失去激活就收），冻结帧里还是有它。
        if (mode is ScreenshotMode.Ocr or ScreenshotMode.Translate)
        {
            // ponytail: OverlayHost 读不到剪贴板面板固定没固定，固定着的也收；要分就给 OverlayHost 加 IsPinned
            OverlayHost.Hide(restoreForeground: false);
            if (!SettingsService.Current.TranslatePinned)
            {
                TranslateHost.Hide(restoreForeground: false);
            }
        }

        List<FrozenScreen> screens;
        var began = Environment.TickCount64;
        try
        {
            // 设置开着时藏起桌面图标、带上鼠标指针（PLAN-v11 F5、F6）：只在截冻结帧的这一下。
            // 露着的提示、活动照样拍进去（PLAN-v50，mac 57c22b2d；「截图、录屏时藏起来」开着的不进）
            using (picksColor ? null : DesktopIcons.HideIfEnabled())
            {
                // 「只冻结鼠标所在的屏幕」开着时只有一块屏：别的屏照常显示，选区也跨不出这块屏（ScreenSpan 只认这一块）。
                // 鼠标指针只给截图带上（mac captureShots）：识字、截图翻译里它挡字，取色里它挡着要取的那一点，录屏自己会录
                screens = ScreenCapture.CaptureAll(
                    mode == ScreenshotMode.Capture && !picksColor && SettingsService.Current.ScreenshotCursor,
                    SettingsService.Current.CaptureFreezesPointerScreen, hdr: true);
            }
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.capture-failed", ex);
            ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
            TrayMenu.Close();
            return;
        }
        if (screens.Count == 0)
        {
            NoticeHost.Show(T("没能截图"), T("抓不到屏幕内容"), NoticeTone.Error);
            ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
            // 没截成也收起开着的托盘菜单（mac 失败时同样收）
            TrayMenu.Close();
            return;
        }

        var captured = Environment.TickCount64;
        var windows = WindowList.Capture();
        // 悬停识别元素（PLAN-v20 E1）：每次框选重新问（窗口里的东西会变）
        ElementFinder.Reset();
        // 增量翻译亮着：截图翻译也接进浮窗，不盖回原图（PLAN-v60 §1）
        var overlays = mode == ScreenshotMode.Translate && SettingsService.Current.TranslateScreenshotOverlay && !TranslateHost.IsIncremental;
        var session = new ScreenshotSession(overlays ? ScreenshotMode.Capture : mode, screens, windows)
        {
            _sourceName = source,
            AutoTranslate = overlays,
            AutoScroll = autoScroll,
            PicksColor = picksColor,
            BeganAt = began,
            LeavesScreensLive = SettingsService.Current.CaptureFreezesPointerScreen && screens.Count < ScreenCapture.Monitors().Count,
        };
        _current = session;
        // issue #80：抓屏、列窗口各用了多久；每块屏的大小和缩放（露出来用了多久见 screenshot.overlay-shown）
        Log.Info($"screenshot.begin mode={(autoScroll ? "Scroll" : picksColor ? "Color" : mode.ToString())} screens={screens.Count} capture={captured - began}ms " +
                 $"windows={Environment.TickCount64 - captured}ms " +
                 string.Join(' ', screens.Select(screen => $"{screen.Width}x{screen.Height}@{screen.Scale:0.##}")));
        // 托盘菜单开着时按的（PLAN-v42 R221，mac 2b023154）：冻结帧已经拍进了菜单，收起菜单、等它的模态循环退出再出遮罩
        if (!TrayMenu.CloseThen(() =>
            {
                if (ReferenceEquals(_current, session))
                {
                    session.ShowOverlays();
                    Log.Info($"screenshot.overlays-built ms={Environment.TickCount64 - began} after=tray-menu");
                }
            }))
        {
            session.ShowOverlays();
            Log.Info($"screenshot.overlays-built ms={Environment.TickCount64 - began}");
        }
    }

    /// <summary>
    /// 开一张去改标注会不会被拒（E11）：标注窗口里正在改的那张改过了（标注变了、裁了、正打着字），就提到前面、说「先完成或放弃正在标的那张」，
    /// 交回 true。角落缩略图「改标注」先问它，被拒就不收卡片（mac 卡片留着）。
    /// </summary>
    internal static bool RefusesEdit()
    {
        if (!LongAnnotateWindow.FrontIfChanged())
        {
            return false;
        }

        NoticeHost.Show(T("先完成或放弃正在标的那张"), string.Empty, NoticeTone.Warning);
        return true;
    }

    /// <summary>按下快捷键的那一刻（TickCount64；遮罩露出来时记日志用）。</summary>
    public long BeganAt { get; private init; } = Environment.TickCount64;

    /// <summary>
    /// 自检（ShotPerfProbe，issue #80）：用给的（合成的）冻结帧开一次截图，不抓桌面、不列窗口（windows 给几块假的）、不选区。用完调 FinishCurrent。
    /// </summary>
    internal static ScreenshotSession? StartProbe(List<FrozenScreen> screens, List<SnapWindow>? windows = null)
    {
        if (_current is not null)
        {
            return null;
        }

        ShellRuntime.Instance?.HotKeys.UnregisterAll();
        var session = new ScreenshotSession(ScreenshotMode.Capture, screens, windows ?? new List<SnapWindow>());
        _current = session;
        session.ShowOverlays();
        Log.Info($"screenshot.overlays-built ms={Environment.TickCount64 - session.BeganAt}");
        return session;
    }

    /// <summary>自检用：每块屏的遮罩（顺序同 Screens）。</summary>
    internal IReadOnlyList<SelectionOverlayWindow> Overlays => _overlays;

    /// <summary>
    /// 截图历史「改标注」（PLAN-v8 第 3 批）：不分大小一律开标注窗口（LongAnnotateWindow，PLAN-v50；mac 的标注遮罩），当初的标注照原样摆上，
    /// 拷贝 / 存储 / 完成时回写同一条。以前放得进屏幕的摆进截图遮罩里改，同一件事两种样子。
    /// 已经在改另一张（PLAN-v42 R220，mac 45c3232b E11）：改过的不被顶掉，提到前面、说一声；一笔没改的照旧换掉。
    /// </summary>
    internal static async void StartEditing(ShotItem item)
    {
        if (RefusesEdit() || _current is not null || TranslateHost.IsSelectionBusy)
        {
            return;
        }

        // 上一次的标注还在回写就等它写完：不然读到的是打码之前的原图、旧的标注
        if (ShotHistory.Instance is { } history)
        {
            await history.WritesDone(item.Id);
        }

        if (ShotHistory.ReadImage(item.Id) is not { } png || await ImageCodec.PngToBgraAsync(png) is not { } image)
        {
            NoticeHost.Show(T("这张图已经不在了"), T("历史里的原图被清掉了"), NoticeTone.Warning);
            return;
        }

        var scale = Math.Max(1, item.Scale);
        _ = LongAnnotateWindow.Open(
            image.Bgra, image.Width, image.Height, scale,
            item.Annotations.Select(data => ShotAnnotations.FromData(data, 0, 0, scale)).OfType<Annotation>().ToList(),
            item.Id, png, fromHistory: true);
    }

    /// <summary>
    /// R33 截图自检：用合成的冻结帧开一次遮罩（不抓桌面、不列窗口），在主屏中间选好一块，工具栏就出来了。
    /// frozen：用这张冻结帧（--overlay-screen-test 给一整块底板色）；不给就用合成的那张。返回那扇遮罩；用完调 FinishCurrent。
    /// </summary>
    internal static SelectionOverlayWindow? StartSynthetic(FrozenScreen? frozen = null)
    {
        if (_current is not null)
        {
            return null;
        }

        ShellRuntime.Instance?.HotKeys.UnregisterAll();
        var screen = frozen ?? ScreenCapture.Synthetic();
        var session = new ScreenshotSession(ScreenshotMode.Capture, new List<FrozenScreen> { screen }, new List<SnapWindow>());
        _current = session;
        session.ShowOverlays();
        session.SetSelection(screen, new RectD(screen.Width * 0.3, screen.Height * 0.25, screen.Width * 0.4, screen.Height * 0.35));
        return session._overlays.FirstOrDefault();
    }

    /// <summary>
    /// PLAN-v20 E1 自检：合成的冻结帧、窗口列表只有 window（自检自己开的测试窗口），不选区——悬停识别元素那条路。用完调 FinishCurrent。
    /// </summary>
    internal static SelectionOverlayWindow? StartSyntheticWithWindow(SnapWindow window)
    {
        if (_current is not null)
        {
            return null;
        }

        ShellRuntime.Instance?.HotKeys.UnregisterAll();
        ElementFinder.Reset();
        var screen = ScreenCapture.Synthetic();
        var session = new ScreenshotSession(ScreenshotMode.Capture, new List<FrozenScreen> { screen }, new List<SnapWindow> { window });
        _current = session;
        session.ShowOverlays();
        return session._overlays.FirstOrDefault();
    }

    private void ShowOverlays()
    {
        try
        {
            foreach (var screen in Screens)
            {
                var overlay = new SelectionOverlayWindow(screen, this);
                _overlays.Add(overlay);
            }

            PInvoke.GetCursorPos(out var cursor);
            var key = _overlays.FirstOrDefault(overlay => overlay.ScreenBounds.Contains(cursor.X, cursor.Y))
                      ?? _overlays[0];
            foreach (var overlay in _overlays)
            {
                overlay.ShowOverlay(overlay == key);
            }

            CameraOverlaysShown();
            foreach (var window in Windows.Where(window => WindowList.MayBeClear(window.Hwnd) && WindowGroup.CoversAScreen(
                         Rect(window.Bounds), Screens.Select(screen => Rect(screen.Bounds)))).ToList())
            {
                _ = DropIfClearAsync(window);
            }
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.overlay-failed", ex);
            Finish();
        }
    }

    private static RectD Rect(PixelBounds bounds) => new(bounds.Left, bounds.Top, bounds.Width, bounds.Height);

    /// <summary>
    /// 铺满一块屏、能透的窗口单独抓一张看看：几乎全透明的（语音输入、自动化工具每块屏铺一扇）从悬停列表里去掉，不然单击只选得中整块屏
    /// （PLAN-v63，mac ScreenCapture 的 screenCovers + WindowShot.fits）。抓不到的当有东西。mac 和冻结一起做，这里等遮罩出来以后再做：
    /// 抓一张要几十到几百毫秒，不让截图等它；去掉的那一刻悬停框自己滑到底下那扇上。
    /// </summary>
    private async Task DropIfClearAsync(SnapWindow window)
    {
        using var shot = await WindowShadowShot.GrabAsync(window.Hwnd);
        if (shot is null || _finished ||
            WindowGroup.Fits(WindowGroup.AlphaGrid(WindowShadowShot.Pixels(shot), shot.PixelWidth, shot.PixelHeight)))
        {
            return;
        }

        Windows.Remove(window);
        foreach (var overlay in _overlays)
        {
            overlay.DropWindow(window.Hwnd);
        }

        Log.Info("screenshot.clear-window-dropped");
    }

    /// <summary>
    /// 改选区：rect 是 screen 这块屏的屏内坐标（可以伸出这块屏，PLAN-v30 §4）。伸出去了就换算到和它相交最大的那块屏上记
    /// （ScreenSpan.Owner）；整块在这块屏里、只有一块屏时原样记。
    /// </summary>
    public void SetSelection(FrozenScreen screen, RectD rect)
    {
        var before = SelectedBox();
        var previousOwner = SelectionScreen;
        (SelectionScreen, Selection) = Rebased(screen, rect);
        PickedWindow = IntPtr.Zero;
        SelectionChanged();
        // 拖框时每挪一下都会来：只重画选区改前、改后沾到的屏和改前、改后选区归的那块屏（工具栏、尺寸胶囊在它上面）。
        // 别的屏画的还是整屏压暗，不用动——三块屏时每次都全重画，拖起来卡（issue #80）。
        var touched = ScreenSpan.Touched(before, SelectedBox(), _boxes).ToHashSet();
        foreach (var overlay in _overlays)
        {
            if (overlay.Screen == SelectionScreen || overlay.Screen == previousOwner || touched.Contains(Screens.IndexOf(overlay.Screen)))
            {
                overlay.Invalidate();
            }
        }
    }

    /// <summary>选区的全局矩形；没有选区是 null。</summary>
    private (int Left, int Top, int Right, int Bottom)? SelectedBox()
        => HasSelection ? Box(GlobalRect(SelectionScreen!, Selection)) : null;

    /// <summary>
    /// 单击整扇窗口截下（PLAN-v26 S3）：选区是那扇窗口的矩形，另记下它的句柄——出图时「窗口截图带阴影」开着就单独抓它。
    /// 之后再拖、再改选区（SetSelection）就忘掉。
    /// </summary>
    public void SetWindowSelection(FrozenScreen screen, RectD rect, IntPtr window)
    {
        SetSelection(screen, rect);
        PickedWindow = window;
    }

    /// <summary>选区换到和它相交最大的那块屏的屏内坐标（PLAN-v30 §4）；一块屏都不沾的（拖的时候夹着，不会有）照原样。</summary>
    private (FrozenScreen Screen, RectD Rect) Rebased(FrozenScreen screen, RectD rect)
    {
        if (Screens.Count < 2 || (rect.X >= 0 && rect.Y >= 0 && rect.Right <= screen.Width && rect.Bottom <= screen.Height))
        {
            return (screen, rect);
        }

        if (ScreenSpan.Owner(Box(GlobalRect(screen, rect)), _boxes) is not { } index || Screens[index] == screen)
        {
            return (screen, rect);
        }

        var owner = Screens[index];
        return (owner, new RectD(
            rect.X + screen.Bounds.Left - owner.Bounds.Left, rect.Y + screen.Bounds.Top - owner.Bounds.Top, rect.Width, rect.Height));
    }

    /// <summary>选区跨了两块以上的屏（PLAN-v30 §4，X2：这时只能出图，标注、裁剪、长截图、录屏、盖回截图都不行）。</summary>
    public bool Spans => HasSelection && Screens.Count > 1 && ScreenSpan.Spans(Box(GlobalRect(SelectionScreen!, Selection)), _boxes);

    /// <summary>跨屏时能做的都不能做时说的那句（工具栏悬停、按键挡下）。</summary>
    public static string SpanRefusal => T("选区跨了两块屏，缩回一块屏里才能用");

    /// <summary>
    /// 这一次拖能不能拖到别的屏上去（X1 X2）：几块屏、截图 / 识字 / 截图翻译、没画标注、不是框完就地翻（盖回截图那条）、不是框完就滚的。
    /// 录屏、就地翻译、长截图、画了标注的照旧夹在一块屏里。
    /// </summary>
    public bool CanSpan => Screens.Count > 1 && (Mode is ScreenshotMode.Capture or ScreenshotMode.Ocr or ScreenshotMode.Translate) &&
                           !AutoTranslate && !AutoScroll && !_overlays.Any(overlay => overlay.HasAnnotations);

    /// <summary>选区在 screen 那块屏的屏内坐标（跨屏时别的屏画自己那一段、在上面拖边挪选区用）。</summary>
    public RectD LocalTo(FrozenScreen screen)
        => SelectionScreen is not { } owner || owner == screen
            ? Selection
            : new RectD(Selection.X + owner.Bounds.Left - screen.Bounds.Left, Selection.Y + owner.Bounds.Top - screen.Bounds.Top,
                Selection.Width, Selection.Height);

    /// <summary>所有屏的外接矩形，换成 screen 的屏内坐标（跨屏拖的时候夹在它里面，X6 之外的 C2）。</summary>
    public RectD SpanBounds(FrozenScreen screen)
    {
        var (left, top, right, bottom) = ScreenSpan.Bounds(_boxes);
        return RectD.FromLtrb(left - screen.Bounds.Left, top - screen.Bounds.Top, right - screen.Bounds.Left, bottom - screen.Bounds.Top);
    }

    /// <summary>出图的像素大小：跨屏时是整个选区（拼出来的那张），否则同 ScreenshotOutput.SelectionPixels（夹在屏内）。</summary>
    public PixelBounds OutputPixels(FrozenScreen screen, RectD selection)
    {
        if (!Spans)
        {
            return ScreenshotOutput.SelectionPixels(screen, selection);
        }

        var global = GlobalRect(screen, selection);
        return new PixelBounds(0, 0, global.Width, global.Height);
    }

    /// <summary>跨屏选区的成品 PNG（X3 X4）：各块屏冻结帧拼起来，空角黑的；不带圆角、不带窗口阴影（ponytail，见 ComposeSpan）。</summary>
    public async Task<byte[]?> SpanningPngAsync()
    {
        if (SelectionScreen is not { } screen)
        {
            return null;
        }

        var global = GlobalRect(screen, Selection);
        var started = Environment.TickCount64;
        var bgra = ComposeSpan(Screens, global);
        var png = await ImageCodec.BgraToPngAsync(global.Width, global.Height, bgra);
        Log.Info($"screenshot.span-compose size={global.Width}x{global.Height} ms={Environment.TickCount64 - started}");
        return png;
    }

    /// <summary>
    /// 把 global（虚拟桌面物理像素）那块从各块屏的冻结帧里拼出来（PLAN-v24 C4）：先整张填不透明的黑（没有屏的空角，X3），
    /// 再按 ScreenSpan.Pieces 一段段按行拷。物理像素原样拼，两块屏缩放不同时那半边的字大小不一样（X4，同屏上看到的）。
    /// ponytail: 跨屏的图不切截图圆角（设置里的圆角只管一块屏的选区），要切再在这张上套一层圆角蒙版。
    /// </summary>
    internal static byte[] ComposeSpan(IReadOnlyList<FrozenScreen> screens, PixelBounds global)
    {
        var width = global.Width;
        var bgra = new byte[width * global.Height * 4];
        for (var alpha = 3; alpha < bgra.Length; alpha += 4)
        {
            bgra[alpha] = 255;
        }

        var boxes = screens.Select(screen => (screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Right, screen.Bounds.Bottom)).ToList();
        foreach (var (index, source, x, y) in ScreenSpan.Pieces(Box(global), boxes))
        {
            var screen = screens[index];
            var rowBytes = (source.Right - source.Left) * 4;
            for (var row = 0; row < source.Bottom - source.Top; row++)
            {
                Buffer.BlockCopy(screen.Bgra, ((source.Top + row) * screen.Width + source.Left) * 4, bgra, ((y + row) * width + x) * 4, rowBytes);
            }
        }

        return bgra;
    }

    private static (int Left, int Top, int Right, int Bottom) Box(PixelBounds bounds) => (bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);

    /// <summary>「长截图」那个快捷键开的（mac autoScrolls）：框完松手、单击选中就直接开始滚。</summary>
    public bool AutoScroll { get; private init; }

    /// <summary>
    /// 「取色」那个快捷键开的（PLAN-v63）：mac 用系统的取色放大镜（NSColorSampler），Windows 没有，用框选的冻结帧和放大镜做——不压暗、不认窗口，
    /// 放大镜带着色值跟着指针，点一下复制，Esc、右键取消。
    /// </summary>
    public bool PicksColor { get; private init; }

    /// <summary>单击选中的那扇窗口（本 App 自己的、元素层、拖出来的选区是 0）。</summary>
    public IntPtr PickedWindow { get; private set; }

    private long _discardArmedUntil;

    /// <summary>画过标注时放弃要按两下（PLAN-v26 S5）：上了膛、还在 2 秒内。</summary>
    public bool DiscardArmed => Environment.TickCount64 < _discardArmedUntil;

    public void ArmDiscard() => _discardArmedUntil = Environment.TickCount64 + 2000;

    /// <summary>选区变了：就地翻译贴上去的译文换回原图（PLAN-v18 S6：译文只属于翻的那个选区）。</summary>
    private void SelectionChanged()
    {
        foreach (var overlay in _overlays)
        {
            overlay.OnSelectionChanged();
        }
    }

    /// <summary>别的屏上画了标注（含正在输入的字）：会把它们清掉的操作（换屏框选）都不做（mac hasAnnotations(besides:)）。</summary>
    public bool HasAnnotations(SelectionOverlayWindow besides)
        => _overlays.Any(overlay => overlay != besides && overlay.HasAnnotations);

    public void ClearSelection()
    {
        SelectionScreen = null;
        Selection = default;
        SelectionChanged();
        InvalidateAll();
    }

    public void InvalidateAll()
    {
        foreach (var overlay in _overlays)
        {
            overlay.Invalidate();
        }
    }

    /// <summary>
    /// D 键（PLAN-v9 S5，mac selectLastRegion）：选中上次截的区域，落在哪块屏就在哪块屏上、那块屏的遮罩拿到键盘。
    /// null = 没有上次区域或已不在任何屏上（调用方出提示音）；false = 在别的屏上、跳过去会清掉这边画的标注，没跳（调用方提示）。
    /// </summary>
    public bool? SelectLastRegion()
    {
        if (LastRegion is not { } last)
        {
            return null;
        }

        // 跨屏的上次区域照样选回来（PLAN-v30 §4 = PLAN-v24 C6）：和哪块屏沾边就算，超出所有屏外接矩形的夹掉（拔了一块屏只剩还在的那半）；
        // 这一次不能跨屏（录屏、就地翻、画了标注）时只要相交最大的那块屏里那一段
        if (ScreenSpan.LastRegion(Box(last), _boxes) is not { } region || ScreenSpan.Owner(region, _boxes) is not { } index)
        {
            return null;
        }

        var target = _overlays.FirstOrDefault(overlay => overlay.Screen == Screens[index]);
        if (target is null)
        {
            return null;
        }

        var bounds = target.ScreenBounds;
        var (left, top, right, bottom) = CanSpan
            ? region
            : (Math.Max(region.Left, bounds.Left), Math.Max(region.Top, bounds.Top), Math.Min(region.Right, bounds.Right), Math.Min(region.Bottom, bounds.Bottom));
        if (right - left < 8 || bottom - top < 8)
        {
            return null;
        }

        if (HasAnnotations(besides: target))
        {
            return false;
        }

        target.SelectedAnew();
        SetSelection(target.Screen, new RectD(left - bounds.Left, top - bounds.Top, right - left, bottom - top));
        GiveKeyboard(target);
        LogSelected();
        return true;
    }

    /// <summary>选区定下来了（框完松手、单击窗口、选上次区域）：多大（像素）、在第几块屏、那块屏多大（mac「选区确定」）。</summary>
    internal void LogSelected()
    {
        if (HasSelection && SelectionScreen is { } screen)
        {
            var box = GlobalRect(screen, Selection);
            Log.Info($"screenshot.selected {box.Width}x{box.Height} screen={screen.Index} {screen.Width}x{screen.Height}@{screen.Scale:0.##} " +
                     $"window={PickedWindow != IntPtr.Zero} spans={Spans}");
        }
    }

    /// <summary>
    /// 这块屏的遮罩拿键盘（提示、放大镜、按键跟过去），别的屏放下（mac mouseMoved / selectLastRegion 里 makeKey）。
    /// 以前只有 D 键会换、而且旧的那块不放下；鼠标挪到别的屏，放大镜和提示还留在按快捷键时那块屏的边上（多屏反馈 2026-11-22）。
    /// </summary>
    public void GiveKeyboard(SelectionOverlayWindow target)
    {
        foreach (var overlay in _overlays)
        {
            if (overlay != target)
            {
                overlay.DropKeyboard();
            }
        }

        target.TakeKeyboard();
    }

    /// <summary>键盘交给选区那块屏的遮罩（跨屏拖完选区换了屏，PLAN-v30 §4）。</summary>
    public void KeyboardToOwner()
    {
        if (_overlays.FirstOrDefault(overlay => overlay.Screen == SelectionScreen) is { } owner)
        {
            GiveKeyboard(owner);
        }
    }

    /// <summary>哪块屏正按着鼠标拖（拖框、拖边、画标注、还没拖开的按下）：这时键盘不换屏。</summary>
    public bool IsDragging => _overlays.Any(overlay => overlay.IsDragging);

    /// <summary>哪块屏正在拖一个新框：选区还没定下来，几块屏上都不画手柄。</summary>
    public bool IsDrawing => _overlays.Any(overlay => overlay.IsFraming);

    /// <summary>Tab：只认窗口、不认窗口里的元素（mac session.windowOnly：这次框选里几块屏一起换，下次截图又回来）。</summary>
    public bool WindowsOnly { get; private set; }

    public void ToggleWindowsOnly()
    {
        WindowsOnly = !WindowsOnly;
        foreach (var overlay in _overlays)
        {
            overlay.ElementModeChanged();
        }
    }

    /// <summary>
    /// 截图调整时按 R / 点工具栏「录屏」（mac switchToRecording）：会话切成录屏，每块屏的工具栏原地换成录制条，选区不变。
    /// 切不了时返回原因（调用方提示音 + 顶部提示）：录屏功能关着、画了标注（录屏不带标注）、这会儿录不了（RecordingBlocker）。
    /// force 只给 --ui-snapshots 用（录屏功能默认关着也能截到录制条）。
    /// </summary>
    public string? SwitchToRecording(bool force = false)
    {
        if (Mode != ScreenshotMode.Capture)
        {
            return null;
        }

        if (!force && !Features.IsOn(Feature.Recording))
        {
            return T("录屏在 设置 › 通用 › 功能 里关着");
        }

        if (_overlays.Any(overlay => overlay.HasAnnotations))
        {
            return T("录屏不带标注，先撤销或 Esc 退出");
        }

        if (RecordingBlocker() is { } blocker)
        {
            return blocker.Title + SelectionOverlayWindow.HintDot + blocker.Detail;
        }

        // 录屏按一块屏抓（X2）
        if (Spans)
        {
            return SpanRefusal;
        }

        Mode = ScreenshotMode.Record;
        foreach (var overlay in _overlays)
        {
            overlay.BecomeRecorder();
        }

        Log.Info("screenshot.switch-to-record");
        return null;
    }

    /// <summary>
    /// 这会儿录不了屏的原因（标题、说明；mac recordingBlocker）：已经在录屏（含倒数）、正在录音（待录不算）、正在装更新。能录是 null。
    /// </summary>
    private static (string Title, string Detail)? RecordingBlocker()
    {
        if (RecordingHost.IsRecording || RecordingCountdown.Active)
        {
            return (T("已经在录屏"), T("先停止这一段再录"));
        }

        if (AudioHost.IsRecording)
        {
            return (T("正在录音"), T("先停止这一段再录"));
        }

        return AutoUpdater.IsBusy ? (T("正在更新"), T("装好会自动重新打开，之后再录屏")) : null;
    }

    /// <summary>
    /// 录屏模式：选区确认后收起遮罩，倒数 3 秒开始录这块区域（第四版）。短边不到 64 DIP 的录出来看不清：不开始，返回为什么
    /// （mac startRecording 的 ScreenRecorder.minimumSide；不写数，尺寸胶囊显示的是像素）。
    /// </summary>
    public string? BeginRecordingSelection()
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return null;
        }

        if (Math.Min(Selection.Width, Selection.Height) < 64 * screen.Scale)
        {
            return T("选区太小，拉大一点再录");
        }

        // 开始框选、按 R 时都问过；框选这一会儿录音开起来了、更新开始装了，这里兜底（mac beginRecording）
        if (RecordingBlocker() is { } blocker)
        {
            Finish();
            NoticeHost.Show(blocker.Title, blocker.Detail, NoticeTone.Warning);
            return null;
        }

        Outcome = "record";
        var global = GlobalRect(screen, Selection);
        // 录屏的上次区域自己记一份，截图的不动（PLAN-v63）
        SettingsService.Current.RecordingLastRegion = new List<int> { global.Left, global.Top, global.Width, global.Height };
        SettingsService.Save();
        var window = Windows.FirstOrDefault(item =>
            Math.Abs(item.Bounds.Left - global.Left) <= 2 &&
            Math.Abs(item.Bounds.Top - global.Top) <= 2 &&
            Math.Abs(item.Bounds.Right - global.Right) <= 2 &&
            Math.Abs(item.Bounds.Bottom - global.Bottom) <= 2);
        // 录制 HUD 接在录制条的位置（PLAN-v43；拖开过的就是拖到的地方，PLAN-v50）：遮罩关之前记下它在屏幕上的哪
        RecordingHud.Anchor = _overlays.Select(overlay => overlay.RecordBarBounds()).FirstOrDefault(anchor => anchor is not null);
        _handsCameraOver = true;
        Finish();
        // 压在录的那一块上的角落卡收走（mac beginRecording）
        ScreenshotCard.DismissCovering(global);
        RecordingCountdown.Start(global, window.Hwnd);
        return null;
    }

    public async void ConfirmQuick()
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return;
        }

        var rect = Selection;
        if (Mode == ScreenshotMode.Ocr)
        {
            await CopyRecognizedTextAsync(screen, rect);
        }
        else
        {
            await TranslateSelectionAsync(screen, rect);
        }
    }

    /// <summary>一键打码还在识字：这一次不出图，那块屏响一声、说一句（mac output；点哪颗钮、按哪个键、双击都走到这里）。</summary>
    private bool RefusedByRedaction() => _overlays.Any(overlay => overlay.RefusedByRedaction());

    /// <param name="pasteInto">拷完切到这个程序、替用户贴上（ShotPaste）；null = 只拷贝。</param>
    public async Task CopySelectionAsync(ShotPaste.Target? pasteInto = null)
    {
        if (!HasSelection || SelectionScreen is not { } screen || RefusedByRedaction() || !TryBeginOutput())
        {
            return;
        }

        Outcome = "copy";
        var selection = Selection;
        var png = await SelectionPngAsync();
        if (_finished)
        {
            return;
        }

        if (png is not null)
        {
            // 先进历史再写剪贴板（mac output）：剪贴板被别的程序占着、没拷成，图还在历史里
            _ = RecordHistory(screen, selection, png);
        }

        var origin = GlobalRect(screen, selection);
        SaveLast(origin);
        Finish();
        // 遮罩一收就起飞（飞入 + 角落缩略图，PLAN-v2 §3.8 / D5），边飞边拷（PLAN-v63，mac output）。
        // ponytail: 飞的那张从 PNG 解，所以还是编好了才收遮罩；mac 拿位图直接飞、编码也在飞的时候做，要跟上就让 ShotToss 收位图
        if (png is null)
        {
            return;
        }

        // 多大问图自己：带阴影边的窗口截图比选区大一圈
        var (width, height) = PngInfo.Size(png) ?? (origin.Width, origin.Height);
        if (await ShotFeedback.Copied(png, origin, () => ScreenshotOutput.CopyQuietlyAsync(png, width, height, scale: screen.Scale)) is null)
        {
            return;
        }

        // 贴进 App（PLAN-v63）：排在自动上传前面，传完的链接会顶掉剪贴板里的图
        if (pasteInto is not null)
        {
            await ShotPaste.PasteAsync(pasteInto);
        }

        // 截完自动上传（PLAN-v51，同 mac output）：拷成了才传。它拿这一刻的剪贴板号判断后来有没有被别处写过
        ShotUploader.Auto(png, screen.Scale);
    }

    public async Task SaveSelectionAsync(bool saveAs)
    {
        if (!HasSelection || SelectionScreen is not { } screen || RefusedByRedaction() || !TryBeginOutput())
        {
            return;
        }

        Outcome = saveAs ? "save-as" : "save";
        var selection = Selection;
        var png = await SelectionPngAsync();
        if (_finished)
        {
            return;
        }

        if (png is null)
        {
            Finish();
            return;
        }

        // 另存为点了取消还能接着标：没画标注的那张和画了哪些，趁冻结帧还在先取好（截图历史关着也要）
        var taken = saveAs ? Take(screen, selection, png) : null;
        var recorded = taken is not null && ShotHistory.IsOn ? RecordAsync(taken, png) : RecordHistory(screen, selection, png);
        var origin = GlobalRect(screen, selection);
        SaveLast(origin);
        Finish();
        await StoreAsync(png, screen.Scale, origin, taken, recorded);
    }

    /// <summary>
    /// 存储、另存为（框选、长截图共用，mac output 的 .save / .saveAs）：遮罩、面板先收好了，存盘框不浮在压暗的屏幕上；图已经在往历史里记，
    /// 点了取消、没存成也还在。存好了：存储的出卡片，另存为的由 SavePngAsAsync 自己说（mac saveImageAs）；历史里那一条记上存到哪。
    /// taken 有值 = 另存为；点了取消就给两条出路（PLAN-v63，SaveAsCancelledAsync）。
    /// </summary>
    private static async Task StoreAsync(byte[] png, double scale, PixelBounds origin, Taken? taken, Task<string?> recorded)
    {
        string? path;
        if (taken is not null)
        {
            ShotFeedback.PlayShutter();
            ScreenshotOutput.SaveAsCancelled = false;
            path = await ScreenshotOutput.SavePngAsAsync(origin, png, scale);
            if (path is null && ScreenshotOutput.SaveAsCancelled)
            {
                await SaveAsCancelledAsync(png, taken, recorded);
            }
        }
        else
        {
            path = await ShotFeedback.Saved(png, origin, () => ScreenshotOutput.QuickSavePngAsync(png, quiet: true, scale: scale));
        }

        if (path is null)
        {
            return;
        }

        if (await recorded is { } id)
        {
            ShotHistory.Instance?.MarkSaved(id, path);
        }

        ShotUploader.Auto(png, scale);
    }

    /// <summary>
    /// 刚截的（框选、长截图）「另存为」点了取消（PLAN-v63，mac saveAsCancelled）：遮罩早就收了，截图历史关着的话这张图原来一声不响就没了。
    /// 提示上给两条出路：拷贝、接着标（标注照样能改）。从钉图、截图历史另存的图还在原处，不提示。
    /// </summary>
    private static async Task SaveAsCancelledAsync(byte[] png, Taken taken, Task<string?> recorded)
    {
        var id = await recorded;
        NoticeHost.ShowWithImage(
            T("没有另存"), id is not null ? T("这张图在截图历史里") : T("没记进截图历史，不拷贝就没了"), NoticeTone.Normal,
            ScreenshotOutput.NoticeImage(png),
            new NoticeAction(T("拷贝"), () => _ = CopyAsync()), new NoticeAction(T("继续标注"), () => _ = AnnotateAsync()));

        async Task CopyAsync()
        {
            if (await ScreenshotOutput.CopyPngAsync(png, taken.Width, taken.Height, scale: taken.Scale))
            {
                ShotUploader.Auto(png, taken.Scale);
            }
        }

        async Task AnnotateAsync()
        {
            if (await taken.Original is { } original && await ImageCodec.PngToBgraAsync(original) is { } image &&
                LongAnnotateWindow.Open(
                    image.Bgra, image.Width, image.Height, taken.Scale,
                    taken.Annotations.Select(data => ShotAnnotations.FromData(data, 0, 0, taken.Scale)).OfType<Annotation>().ToList(),
                    id, original) == false)
            {
                await KeepRefusedAsync(png, taken.Scale, inHistory: id is not null);
            }
        }
    }

    /// <summary>
    /// 开着的那扇标注窗口改过、这一张没开成（PLAN-v42 R220，mac E11 keepRefusedAnnotate）：别让它就这么丢了——在截图历史里就说去那里标，
    /// 不在（历史关着、没记成）就存进截图文件夹、给文件。
    /// </summary>
    private static async Task KeepRefusedAsync(byte[] png, double scale, bool inHistory)
    {
        if (inHistory)
        {
            NoticeHost.Show(T("先完成或放弃正在标的那张"), T("这张图在截图历史里，可以在那里改标注"), NoticeTone.Warning);
        }
        else if (await ScreenshotOutput.QuickSavePngAsync(png, quiet: true, scale: scale) is { } saved)
        {
            NoticeHost.ShowWithImage(T("先完成或放弃正在标的那张"), T("这张图已存为「{0}」", Path.GetFileName(saved)), NoticeTone.Warning,
                ScreenshotOutput.NoticeImage(png), NoticeActions.Open(saved), NoticeActions.Reveal(saved));
        }
    }

    /// <summary>截取上次区域（第三版 §7）：不再弹遮罩，直接裁出来复制 + 飞入。</summary>
    public static async void StartLast()
    {
        if (_current is not null)
        {
            return;
        }

        // 刚取消、还在淡的遮罩当场收：不然截进图里（Start 同）
        SelectionOverlayWindow.EndLeaving();
        if (SavedRegion(recording: false) is not { } global)
        {
            NoticeHost.Show(T("还没有上次区域"), T("先截一次图，再按这个热键"), NoticeTone.Normal);
            Start(ScreenshotMode.Capture);
            return;
        }

        var source = ForegroundAppName();
        List<FrozenScreen> screens;
        try
        {
            // 设置开着时藏起桌面图标、带上鼠标指针（PLAN-v11 F5、F6）：只在截冻结帧的这一下。
            // 露着的提示、活动照样拍进去（PLAN-v50，mac 57c22b2d；「截图、录屏时藏起来」开着的不进）
            using (DesktopIcons.HideIfEnabled())
            {
                screens = ScreenCapture.CaptureAll(SettingsService.Current.ScreenshotCursor, hdr: true);
            }
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.last-failed", ex);
            TrayMenu.Close();
            return;
        }

        // 托盘菜单开着时按的：冻结帧拍进了菜单，这就收起它（这条路不出遮罩，PLAN-v42 R221）
        TrayMenu.Close();

        var screen = screens.FirstOrDefault(item =>
            global.Left >= item.Bounds.Left && global.Top >= item.Bounds.Top &&
            global.Right <= item.Bounds.Right && global.Bottom <= item.Bounds.Bottom);
        if (screen is null)
        {
            // 跨屏的上次区域（PLAN-v30 §4 = PLAN-v24 C6）：拼起来出图；拔了屏的只剩还在的那半，一块屏都不沾才改成普通截图
            var boxes = screens.Select(item => (item.Bounds.Left, item.Bounds.Top, item.Bounds.Right, item.Bounds.Bottom)).ToList();
            if (screens.Count > 1 && ScreenSpan.LastRegion(Box(global), boxes) is { } region &&
                region.Right - region.Left >= 8 && region.Bottom - region.Top >= 8 && ScreenSpan.Owner(region, boxes) is { } owner)
            {
                await CopySpanningLastAsync(screens, new PixelBounds(region.Left, region.Top, region.Right, region.Bottom), screens[owner].Scale, source);
                return;
            }

            foreach (var item in screens)
            {
                item.ReleasePixels();
            }

            NoticeHost.Show(T("上次的区域不在屏幕上了"), T("改成普通截图"), NoticeTone.Warning);
            Start(ScreenshotMode.Capture);
            return;
        }

        var local = new RectD(
            global.Left - screen.Bounds.Left, global.Top - screen.Bounds.Top,
            global.Width, global.Height);
        // REVIEW R54：Crop 吃的是这块屏里的像素坐标，不是全局的，也不能从 (0, 0) 起。
        var pixels = new PixelBounds(
            (int)local.X, (int)local.Y, (int)local.X + global.Width, (int)local.Y + global.Height);
        try
        {
            var bgra = screen.Crop(pixels);
            var png = await ImageCodec.BgraToPngAsync(global.Width, global.Height, bgra);
            if (png is not null)
            {
                // 先进历史再拷（同 CopySelectionAsync）：没拷成图也还在历史里
                _ = ShotHistory.RecordAsync(png, global.Width, global.Height, screen.Scale, ShotKind.Shot, frame: global,
                    source: source);
                if (await ShotFeedback.Copied(
                        png, global, () => ScreenshotOutput.CopyQuietlyAsync(png, global.Width, global.Height, scale: screen.Scale)) is not null)
                {
                    ShotUploader.Auto(png, screen.Scale);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.last-copy-failed {ex.GetType().Name}");
        }
        finally
        {
            foreach (var item in screens)
            {
                item.ReleasePixels();
            }
        }
    }

    /// <summary>「截取上次区域」那块跨了屏（PLAN-v30 §4）：从各块屏的冻结帧拼出来拷贝 + 飞入，同一块屏的那条路。用完放掉冻结帧。</summary>
    private static async Task CopySpanningLastAsync(List<FrozenScreen> screens, PixelBounds global, double scale, string? source)
    {
        try
        {
            var png = await ImageCodec.BgraToPngAsync(global.Width, global.Height, ComposeSpan(screens, global));
            if (png is not null)
            {
                // 先进历史再拷（同 CopySelectionAsync）：没拷成图也还在历史里
                _ = ShotHistory.RecordAsync(png, global.Width, global.Height, scale, ShotKind.Shot, frame: global, source: source);
                if (await ShotFeedback.Copied(
                        png, global, () => ScreenshotOutput.CopyQuietlyAsync(png, global.Width, global.Height, scale: scale)) is not null)
                {
                    ShotUploader.Auto(png, scale);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.last-copy-failed {ex.GetType().Name}");
        }
        finally
        {
            foreach (var item in screens)
            {
                item.ReleasePixels();
            }
        }
    }

    /// <summary>
    /// 选区收起，开始长截图（S 键或工具栏）：自己滚，Enter 完成、Esc 放弃。开始不了（选区太矮，REVIEW G4）返回原因，
    /// 由框选那块屏提示音 + 顶部提示 + 播报；画了标注照样开始，面板的状态行先说一句标注不带过去。
    /// </summary>
    public string? BeginScrolling(bool up = false, bool autoScroll = false)
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return null;
        }

        // 长截图在一块屏里滚（X2）
        if (Spans)
        {
            return SpanRefusal;
        }

        var (refusal, note) = ScrollPacer.StartCheck(Selection.Height, screen.Scale, _overlays.Any(overlay => overlay.HasAnnotations));
        if (refusal is not null)
        {
            return refusal;
        }

        var global = GlobalRect(screen, Selection);
        foreach (var overlay in _overlays)
        {
            overlay.CloseCloaked();
        }

        _overlays.Clear();
        ScrollingCapture.Start(
            screen,
            global,
            up ? ScrollDirection.Up : ScrollDirection.Down,
            autoScroll,
            (frame, output) => _ = CompleteScrollingAsync(frame, global, output),
            Finish,
            note);
        return null;
    }

    /// <summary>
    /// 长截图拼完：拷贝、进历史、出角落卡；面板上点了「标注」时不拷贝，进历史后开长图标注窗口（PLAN-v9 S12）；
    /// 点了「存储」「另存为…」时存成文件（REVIEW G2，StoreAsync，同截图的）。哪一种都先进历史（mac output）。
    /// </summary>
    private async Task CompleteScrollingAsync(ScrollFrame frame, PixelBounds global, ScrollOutput output)
    {
        Outcome = "scroll";
        var bgra = new byte[frame.Width * frame.Height * 4];
        for (var index = 0; index < frame.Pixels.Length; index++)
        {
            var value = frame.Pixels[index];
            bgra[index * 4] = (byte)(value & 0xFF);
            bgra[index * 4 + 1] = (byte)((value >> 8) & 0xFF);
            bgra[index * 4 + 2] = (byte)((value >> 16) & 0xFF);
            bgra[index * 4 + 3] = (byte)((value >> 24) & 0xFF);
        }

        var png = await ImageCodec.BgraToPngAsync(frame.Width, frame.Height, bgra);
        var screen = SelectionScreen;
        if (output is ScrollOutput.Save or ScrollOutput.SaveAs)
        {
            Finish();
            if (png is null)
            {
                NoticeHost.Show(T("长截图没拼成"), T("再试一次"), NoticeTone.Warning);
                return;
            }

            var recorded = ShotHistory.RecordAsync(
                png, frame.Width, frame.Height, screen?.Scale ?? 1, ShotKind.Scroll, frame: global, source: _sourceName);
            await StoreAsync(png, screen?.Scale ?? 1, global, output == ScrollOutput.SaveAs
                ? new Taken(Task.FromResult<byte[]?>(png), null, new List<ShotAnnotationData>(), frame.Width, frame.Height, screen?.Scale ?? 1, global)
                : null, recorded);
            return;
        }

        if (output == ScrollOutput.Annotate)
        {
            Finish();
            if (png is null)
            {
                NoticeHost.Show(T("长截图没拼成"), T("再试一次"), NoticeTone.Warning);
                return;
            }

            var scale = screen?.Scale ?? 1;
            var id = ShotHistory.IsOn
                ? await ShotHistory.RecordAsync(png, frame.Width, frame.Height, scale, ShotKind.Scroll, frame: global, source: _sourceName)
                : null;
            if (LongAnnotateWindow.Open(bgra, frame.Width, frame.Height, scale, Array.Empty<Annotation>(), id, png) == false)
            {
                await KeepRefusedAsync(png, scale, inHistory: id is not null);
            }

            return;
        }

        Finish();
        if (png is null || screen is null)
        {
            return;
        }

        _ = ShotHistory.RecordAsync(png, frame.Width, frame.Height, screen.Scale, ShotKind.Scroll, frame: global, source: _sourceName);
        // REVIEW R62：宽高用拼好的那张长图的，不是选区那块（1440 × 12000 的长图
        // 以前在剪贴板历史、预览角标、「已复制截图」里都写着选区的大小）。
        if (await ShotFeedback.Copied(
                png, global, () => ScreenshotOutput.CopyQuietlyAsync(png, frame.Width, frame.Height, scale: screen.Scale)) is not null)
        {
            ShotUploader.Auto(png, screen.Scale);
        }
    }

    /// <summary>
    /// 截图历史（PLAN-v8）：在 Finish 放掉冻结帧之前，取出没画标注的原图和标注坐标，后台写盘入库、不用等；交回的是记好那一条的编号
    /// （没记成是 null），存成文件的等它记好再标存到哪。没有标注时成品就是原图，直接拿 <paramref name="composed"/> 存，不再编一遍。
    /// </summary>
    internal Task<string?> RecordHistory(FrozenScreen screen, RectD selection, byte[] composed, bool pinned = false)
    {
        if (ShotHistory.IsOn)
        {
            return RecordAsync(Take(screen, selection, composed), composed, pinned);
        }

        // 历史关着也记下来源：文件名里的「App」要它
        ShotHistory.Reserve(composed, _sourceName);
        return Task.FromResult<string?>(null);
    }

    /// <summary>
    /// 刚出的一张图拆开的样子：没画标注的原图（后台编着；没标注时就是成品）、成品（和原图是同一张时 null）、标注、多大、在屏幕上的哪。
    /// </summary>
    private sealed record Taken(
        Task<byte[]?> Original, byte[]? Composed, List<ShotAnnotationData> Annotations, int Width, int Height, double Scale, PixelBounds Frame);

    private Taken Take(FrozenScreen screen, RectD selection, byte[] composed)
    {
        var overlay = _overlays.FirstOrDefault(item => item.Screen == screen);
        // 马赛克不进标注、直接打进存下的原图（第四轮体检 E6）：历史文件夹里的原图不留马赛克下面的明文。
        var annotations = overlay?.AnnotationsForHistory() ?? new List<ShotAnnotationData>();
        var masks = overlay?.HasMosaics == true;
        // 跨屏的（PLAN-v30 §4）是拼出来的整张；跨屏时没有标注，原图就是成品
        var rect = OutputPixels(screen, selection);
        // 按窗口的形状出的（PLAN-v63）：打码已经打在里面；画了标注的另有没画标注的那张，也带着阴影边
        var dressed = overlay?.Dressed;
        var original = dressed is not null || (annotations.Count == 0 && !masks) ? null : overlay!.OriginalForHistory(rect);
        var plain = dressed?.Original;
        var grown = (dressed?.Margin ?? 0) * 2;
        return new Taken(
            original is null ? Task.FromResult<byte[]?>(plain ?? composed) : ImageCodec.BgraToPngAsync(rect.Width, rect.Height, original),
            original is null && plain is null ? null : composed, annotations, rect.Width + grown, rect.Height + grown, screen.Scale,
            GlobalRect(screen, selection));
    }

    private async Task<string?> RecordAsync(Taken taken, byte[] composed, bool pinned = false)
    {
        // 编号、来源这一刻就跟着成品定下：下面等原图编好时卡片已经起飞了
        var id = ShotHistory.Reserve(composed, _sourceName);
        return await taken.Original is { } png
            ? await ShotHistory.RecordAsync(
                png, taken.Width, taken.Height, taken.Scale, ShotKind.Shot, taken.Annotations, taken.Composed, pinned, taken.Frame, _sourceName, id)
            : null;
    }

    /// <summary>
    /// 进遮罩那一刻前台窗口所属的程序名（截图历史的「来源」，PLAN-v9 S13）；是我们自己、拿不到时 null。
    /// 托盘菜单开着（菜单开着时按的截图热键）、前台是任务栏（点托盘图标、选了菜单项之后）时前台不是用户在用的程序：
    /// 用最后一个外部程序（HotKeyBlocker 记的；mac 菜单开着时前台 App 不变，块 4 复查 A27）。
    /// </summary>
    internal static string? ForegroundAppName()
    {
        try
        {
            var hwnd = Foreground.Get();
            if ((TrayMenu.IsOpen || IsTaskbar(hwnd)) && HotKeyBlocker.LastAppWindow is var last && last != IntPtr.Zero)
            {
                hwnd = new Windows.Win32.Foundation.HWND(last);
            }

            if (hwnd == default)
            {
                return null;
            }

            PInvoke.GetWindowThreadProcessId(hwnd, out var pid);
            return pid == 0 || pid == (uint)Environment.ProcessId
                ? null
                : ClipboardFormats.ProcessImage(pid) is { } path ? ClipboardFormats.DisplayName(path) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.source-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>是不是任务栏（主屏的、副屏的）。</summary>
    private static unsafe bool IsTaskbar(Windows.Win32.Foundation.HWND hwnd)
    {
        if (hwnd == default)
        {
            return false;
        }

        var name = stackalloc char[32];
        var length = GetClassName((IntPtr)hwnd, name, 32);
        return new ReadOnlySpan<char>(name, Math.Max(0, length)) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(IntPtr hwnd, char* name, int max);

    /// <summary>记住这次截图的区域（物理像素，进 settings 但不进导出文件）。</summary>
    private static void SaveLast(PixelBounds origin)
    {
        var settings = SettingsService.Current;
        settings.ScreenshotLastX = origin.Left;
        settings.ScreenshotLastY = origin.Top;
        settings.ScreenshotLastWidth = origin.Width;
        settings.ScreenshotLastHeight = origin.Height;
        SettingsService.Save();
    }

    private static PixelBounds GlobalRect(FrozenScreen screen, RectD selection) => new(
            screen.Bounds.Left + (int)Math.Round(selection.X),
            screen.Bounds.Top + (int)Math.Round(selection.Y),
            screen.Bounds.Left + (int)Math.Round(selection.Right),
            screen.Bounds.Top + (int)Math.Round(selection.Bottom));

    private async Task<byte[]?> SelectionPngAsync()
    {
        var overlay = _overlays.FirstOrDefault(item => item.Screen == SelectionScreen);
        if (overlay is null)
        {
            return null;
        }

        // 兜底：一键打码还在识字就走到这里的（识字、交给翻译浮窗的别的路），等它盖完再出，号码不跟着图出去（PLAN-v18 S17）
        await overlay.RedactionDone;
        return await overlay.ExportPngAsync();
    }

    public async Task RecognizedSelectionAsync()
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return;
        }

        await CopyRecognizedTextAsync(screen, Selection);
    }

    /// <summary>在图上选字（PLAN-v50，mac .text）：拷走挑的那几句、记进剪贴板历史、记成上次区域，结束截图。</summary>
    public void FinishWithText(string text)
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return;
        }

        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着，稍后再试"), NoticeTone.Error);
            return;
        }

        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        SaveLast(GlobalRect(screen, Selection));
        Outcome = "ocr";
        Finish();
        NoticeHost.Show(T("已复制"), OcrService.Excerpt(text.Replace('\n', ' '), 30), NoticeTone.Success);
        Log.Info("screenshot.pick-text-copied");
    }

    public async Task TranslateSelectionAsync()
    {
        if (!HasSelection || SelectionScreen is not { } screen)
        {
            return;
        }

        // 留在截图页里就地翻（PLAN-v16 S1，2026-12-30 起默认）；特意选过在浮窗里看的、浮窗开着增量翻译（PLAN-v60）的交给翻译浮窗
        if (SettingsService.Current.TranslateScreenshotOverlay && !TranslateHost.IsIncremental &&
            _overlays.FirstOrDefault(item => item.Screen == screen) is { } overlay)
        {
            overlay.TranslateInPlace();
            return;
        }

        await TranslateSelectionAsync(screen, Selection);
    }

    /// <summary>这一次走翻译浮窗，不看设置里选的是哪种（PLAN-v49，SelectionOverlayWindow.TranslateInPanelOnceAsync）。</summary>
    public Task TranslateInPanelAsync(CancellationToken cancellationToken)
        => HasSelection && SelectionScreen is { } screen ? TranslateSelectionAsync(screen, Selection, cancellationToken) : Task.CompletedTask;

    public void CopyColor(string hex)
    {
        Outcome = "color";
        if (ClipboardWriter.WriteText(hex))
        {
            ClipboardService.Instance?.MarkOwnWrite();
            ClipboardService.Instance?.Store.RecordOwnText(hex);
            ShowColor(hex);
        }

        Finish();
    }

    /// <summary>「已复制色值 #RRGGBB」，左边是这个颜色（mac Leading.color）。</summary>
    private static async void ShowColor(string hex)
    {
        var rgb = Convert.FromHexString(hex.TrimStart('#'));
        var swatch = await ImageCodec.BgraToPngAsync(1, 1, new byte[] { rgb[2], rgb[1], rgb[0], 255 });
        NoticeHost.ShowWithImage(T("已复制色值"), hex, NoticeTone.Success, swatch is null ? null : ScreenshotOutput.NoticeImage(swatch));
    }

    /// <summary>开遮罩之前的前台：取消时先把键盘还给它，遮罩才在上面慢慢淡掉。</summary>
    private readonly Windows.Win32.Foundation.HWND _opener = Foreground.Get();

    /// <summary>用户取消（Esc、✕、右键、点了没冻住的屏）：遮罩淡掉（mac finish(nil)）。出图、出错、换了显示器照旧当场没。</summary>
    public void Cancel() => Finish(fades: true);

    public void Finish(bool fades = false)
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        var box = HasSelection ? GlobalRect(SelectionScreen!, Selection) : default;
        Log.Info($"screenshot.end result={Outcome} mode={Mode} {box.Width}x{box.Height} ms={Environment.TickCount64 - BeganAt}");
        _current = null;
        // 键盘还不回去（原来那扇不在了）就不淡：遮罩拿着键盘慢慢淡的话，接着打的字全被吞掉
        var fading = fades && !Motion.Reduced && _overlays.Count > 0 &&
                     (!Foreground.IsOurs(Foreground.Get()) || Foreground.Restore(_opener));
        foreach (var overlay in _overlays)
        {
            if (fading)
            {
                overlay.CloseFading();
            }
            else
            {
                overlay.CloseCloaked();
            }
        }

        _overlays.Clear();
        // 冻结帧（每块屏「宽 × 高 × 4」字节）和遮罩上的 CanvasBitmap 都在大对象堆里：
        // 会话结束就把像素放掉、引用清空，再延后一拍做一次带大对象堆压缩的 GC
        // （Close 之后 WinUI 还要把窗口从内部列表里放掉，紧接着 GC 收不到）。
        // 淡着的遮罩可能还要再画一帧：像素由它淡完自己放（CloseCloaked）。
        if (!fading)
        {
            foreach (var screen in Screens)
            {
                screen.ReleasePixels();
            }

            Screens.Clear();
            Windows.Clear();
        }

        ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        ReleaseCapturedMemory();
        // 两分钟后空闲回收：放掉遮罩的 Win2D 设备等（REVIEW R27，之前截图之后从不回收）。
        IdleReclaimer.Schedule();
        // 摄像头小窗最后收（mac：遮罩收起、结果交回之后）
        FinishCamera();
    }

    private static void ReleaseCapturedMemory()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(400);
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
                System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            Log.Info("screenshot.memory-released");
        });
    }

    private async Task CopyRecognizedTextAsync(FrozenScreen screen, RectD selection)
    {
        if (!TryBeginOutput())
        {
            return;
        }

        Outcome = "ocr";
        try
        {
            var png = await SelectionPngAsync();
            var decoded = png is null ? null : await ImageCodec.PngToBgraAsync(png);
            if (_finished)
            {
                return;
            }

            // 图拿到了就收起，再慢慢识（mac deliver）：识字的几百毫秒里遮罩不占着屏，也没有「按了 Esc 剪贴板照样被改」
            Finish();
            if (decoded is not { } image)
            {
                return;
            }

            // 框里有二维码 / 条码就拷码的内容，不再识字（REVIEW R105，同 mac）；认码不用识字组件，所以在下面的检查之前
            if (await OcrService.CopyBarcodesAsync(image.Bgra, image.Width, image.Height))
            {
                return;
            }

            if (!OcrService.HasEngine)
            {
                // 不再自己弹系统设置（PLAN-v8 H14）：提示上给「打开设置」。
                NoticeHost.Show(
                    T("没装中文识字组件"),
                    T("设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别"),
                    NoticeTone.Warning,
                    NoticeActions.SystemSettings("ms-settings:regionlanguage"));
                return;
            }

            // PLAN-v9 V2：识字看设置（默认不接行，和 mac 一样）；截图翻译那一处（下面）也看这个设置。
            var (text, lines) = await OcrService.RecognizeAsync(
                image.Bgra, image.Width, image.Height, joined: SettingsService.Current.OcrJoinLines);
            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            if (ClipboardWriter.WriteText(text))
            {
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(text);
            }

            Log.Info($"screenshot.ocr-copied chars={text.Length}");
            TextProofWindow.NotifyCopied(text, Task.FromResult(png), image.Width, image.Height, lines);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.ocr-failed", ex);
            NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
        }

        Finish();
    }

    private async Task TranslateSelectionAsync(FrozenScreen screen, RectD selection, CancellationToken cancellationToken = default)
    {
        if (!TryBeginOutput())
        {
            return;
        }

        Outcome = "translate";
        if (!OcrService.HasEngine)
        {
            NoticeHost.Show(
                T("没装中文识字组件"),
                T("设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别"),
                NoticeTone.Warning,
                NoticeActions.SystemSettings("ms-settings:regionlanguage"));
            Finish();
            return;
        }

        try
        {
            var png = await SelectionPngAsync();
            var decoded = png is null ? null : await ImageCodec.PngToBgraAsync(png);
            if (decoded is not { } image)
            {
                Finish();
                return;
            }

            // 原文的换行默认原样留着（0.1.0 用户反馈：分行的原文进了输入框变成一整段）；
            // 开了「把同一段里的换行接起来」才接，段和段之间空一行。mac 这里总是接，Windows 不学。
            var (text, _) = await OcrService.RecognizeAsync(
                image.Bgra, image.Width, image.Height,
                joined: SettingsService.Current.OcrJoinLines, separator: "\n\n");
            // 识字这一下按 Esc 收起了截图、动了选区：不翻了，浮窗不弹
            if (_finished || cancellationToken.IsCancellationRequested)
            {
                EndOutput();
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                NoticeHost.Show(T("没有识别到文字"), T("换个区域再试"), NoticeTone.Warning);
                Finish();
                return;
            }

            // 浮窗上的「盖回原图」要的那块图和它在屏幕上的位置（PLAN-v41 R210，mac bbf72a35）：先算好，Finish 会放掉冻结帧
            var shot = new TranslateOverlayShot(image.Bgra, image.Width, image.Height, GlobalRect(screen, selection), screen.Scale);
            Finish();
            // 原文记进剪贴板历史（开了「复制识别出的原文」就当复制一次），浮窗照「浮窗位置」放（PLAN-v9-translate F6、D2）。
            TranslateHost.ShowRecognized(text, shot);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.translate-failed", ex);
            NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
            Finish();
        }
    }
}
