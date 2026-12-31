// 浮动便签（PLAN-v13 第 6 批，照 mac Notes/NoteFloat.swift + NoteFloatPanel.swift + NoteFloats.swift；规则在 Core 的 NoteFloatLayout / NoteFloatSet）：
// - 一张一扇窗：没有标题栏、系统边框能拉大小（最小 320 × 220）、置顶、不进 Alt+Tab；里面画的是 NoteSheetView（和那叠、全部便签窗口同一套）。
//   要打字，所以点了会拿前台（Windows 没有「当键盘焦点又不激活」）；Esc / Ctrl+W 收回（只收这一张），键盘还给浮出来之前的程序。
// - 同时最多 5 张（NoteFloatSet.Limit）：再浮一张时最久没碰的那张收回边缘（轻提示说是哪张）；按菜单浮出来的和已经浮着的错开 24 往右下
//   （NoteFloatLayout.Cascaded），从那叠里拖出来的就落在鼠标那儿。
// - 按住头部空白处拖 = 系统的挪窗口（WM_NCLBUTTONDOWN + HTCAPTION，同标题栏）；松手后夹进那块屏的工作区（Settled）。
//   它带着的那张标签（R108，NoteSheetView.SetTab）同样是把手，没挪开就松手 = 收回边缘。
// - **动效**（PLAN-v71，照 mac；NoteWindowFade 整扇动，圆角、阴影一起）：拖出来的当场出现在它原来的地方（一点都不变）；按菜单浮出来的淡入
//   （0.12 s easeOut），从那叠里出来的同时从原处往屏幕里滑 48（glide）；松手落在工作区外的滑回来（settle）；收回朝那叠所在的那条边滑 48、
//   边滑边淡（retract），没有边可回、便签被删 / 归档了只淡（0.10 s easeIn）。系统关了动画效果时都直接出现 / 消失。
// - **固定着的每一张重启后回到原处**（NotesFloatPlaces，这台电脑自己的状态，不导出）；拉过的大小记在 NotesFloatSize（只有自己拉过才记）。
//   记的是**人放下它的地方**（NoteFloatWindow 的 anchor）：连那块屏的名字和原点，拔了屏、换了主显示器只挪窗口、不改记录（Update）。
// 坐标一律物理像素（屏幕的整块、工作区都是）；尺寸是 DIP × 那块屏的缩放。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using Windows.Win32;

namespace KittyTools;

internal static partial class NoteFloats
{
    private static readonly Dictionary<string, NoteFloatWindow> Windows = new(StringComparer.Ordinal);
    private static List<string> _order = new();

    public static bool IsFloating(string id) => Windows.ContainsKey(id);

    /// <summary>自检（NotesUiProbe）：浮着的几扇。</summary>
    internal static IEnumerable<Window> ProbeWindows => Windows.Values;

    public static IReadOnlyCollection<string> Floating => Windows.Keys;

    /// <summary>屏幕们（物理像素）。</summary>
    public static List<NoteDeckScreen> Screens()
        => Displays.All().Select(display => new NoteDeckScreen(
            display.Name,
            new RectD(display.Bounds.Left, display.Bounds.Top, display.Bounds.Width, display.Bounds.Height),
            new RectD(display.Work.Left, display.Work.Top, display.Work.Width, display.Work.Height))).ToList();

    /// <summary>那叠的设置变了、屏幕变了（NoteDeck.Refresh）：每张浮着的带着的那张标签跟上，位置按人放下它的地方重算。</summary>
    public static void Update(IReadOnlyList<NoteDeckScreen> screens)
    {
        foreach (var window in Windows.Values.ToList())
        {
            window.UpdateTab();
            window.Reposition(screens);
        }
    }

    /// <summary>浮着就收回，没浮就浮出来（菜单、工具栏的「浮在屏幕上 / 收回边缘」）。</summary>
    public static void Toggle(string id)
    {
        if (IsFloating(id))
        {
            Tuck(id);
        }
        else
        {
            Float(id, from: null, dragging: false);
        }
    }

    /// <summary>
    /// 浮出来。from：从那叠里出来时它原来的位置（物理像素），edge 是那叠在哪条边、selection 是正文里的选区（浮出去之后光标还在那儿）；
    /// from 是 null = 全部便签窗口、标签的右键菜单叫出来的，在鼠标所在屏的正中。dragging：按着鼠标拖出来的（接着交给系统挪窗口）。
    /// </summary>
    public static void Float(string id, RectD? from, bool dragging, NoteDeckEdge? edge = null, NoteRange? selection = null)
    {
        if (NoteStore.Instance is not { } store || store.Book.Find(id) is not { } note || !NoteFloatLayout.Floats(note))
        {
            return;
        }

        if (Windows.TryGetValue(id, out var existing))
        {
            existing.Activate();
            existing.Sheet.FocusBody();
            Touch(id);
            return;
        }

        store.Flush();
        var screens = Screens();
        PInvoke.GetCursorPos(out var cursor);
        var pointer = new PointD(cursor.X, cursor.Y);
        var display = from is { } at ? Displays.AtPoint((int)at.MidX, (int)at.MidY) : Displays.AtPoint(cursor.X, cursor.Y);
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        // 拉过的大小（没拉过 = 它在那叠里的大小），不大过它要出现的那块屏的工作区
        var stored = NoteFloatLayout.StoredSize(
            SettingsService.Current.NotesFloatSize,
            from is { } sheet
                ? (sheet.Width / scale, sheet.Height / scale)
                : NoteDeckOptions.Read(noteSize: SettingsService.Current.NotesDeckNoteSize).NoteSize.Dimensions(),
            (display.Work.Width / scale, display.Work.Height / scale));
        var size = (Width: stored.Width * scale, Height: stored.Height * scale);
        var side = edge ?? NoteDeck.Options.Edge;
        // 脱出那一刻摆在哪：带着标签的那一侧的上角不动，屏幕上一点都不变
        RectD? lifted = from is { } origin ? NoteFloatLayout.Lifted(origin, size, side == NoteDeckEdge.Right) : null;
        RectD frame;
        if (dragging && lifted is { } start)
        {
            frame = start;
        }
        else
        {
            frame = NoteFloatLayout.Placed(size, from, side, pointer, screens, scale);
            var others = Windows.Values.Select(window => window.Rest).ToList();
            if (others.Count > 0 && NoteFloatLayout.Screen(frame, null, screens) is { } home)
            {
                frame = NoteFloatLayout.Cascaded(frame, others, home.WorkArea, step: 24 * scale, near: 8 * scale);
            }
        }

        var (order, evicted) = NoteFloatSet.Admitted(_order, id);
        _order = order;
        foreach (var old in evicted)
        {
            if (store.Book.Find(old) is { } gone)
            {
                var (title, detail) = NoteFloatSet.EvictionNotice(gone.DisplayTitle);
                NoticeHost.Show(title, detail, NoticeTone.Normal);
            }

            Tuck(old);
        }

        var window = new NoteFloatWindow(id, from is null ? NoteDeck.HomeEdge(frame) : side);
        Windows[id] = window;
        window.Place(frame);
        if (selection is { } caret)
        {
            window.Sheet.Editor.Select(caret);
        }

        // 那叠里的那一份等这一扇画出来了再收：拖出来的那一下屏幕上不空一帧
        window.Appear(
            takesKey: !ScreenshotSession.IsActive, eases: !dragging,
            slideFrom: dragging ? null : lifted, shown: () => NoteDeck.Release(id));
        if (dragging)
        {
            // 回来就是松手了
            window.BeginMove();
        }
        else
        {
            window.Anchor(null);
        }

        NoteNotices.Announce(window.Sheet.View, T("已浮在屏幕上"));
        Log.Info($"notes.floated drag={dragging} count={Windows.Count}");
        Remember(id);
        NoteDeck.Refresh();
    }

    /// <summary>收回（那叠里照旧有它）。gone：便签不在了（删了、归档了）——没有边可回，原地淡掉。</summary>
    public static void Tuck(string id, bool gone = false)
    {
        if (!Windows.Remove(id, out var window))
        {
            return;
        }

        _order.Remove(id);
        NoteStore.Instance?.Flush();
        var edge = gone ? null : NoteDeck.HomeEdge(window.Rest);
        if (!gone)
        {
            NoteNotices.Announce(window.Sheet.View, edge is null ? T("已取消浮动") : T("已收回边缘"));
        }

        window.Leave(edge);
        Forget(id);
        NoteStore.Instance?.Left(id);
        NoteDeck.Refresh();
    }

    /// <summary>便签被归档、删了：浮着的那张收回（mac 浮动便签跟着仓库变）。</summary>
    public static void Prune()
    {
        if (NoteStore.Instance is not { } store)
        {
            return;
        }

        foreach (var id in Windows.Keys.ToList())
        {
            if (!NoteFloatLayout.Floats(store.Book.Find(id)))
            {
                Tuck(id, gone: true);
            }
            else
            {
                Remember(id);
            }
        }
    }

    public static void Touch(string id) => _order = NoteFloatSet.Touched(_order, id);

    /// <summary>长截图开始（mac NoteFloat.suspend(covering:)）：压在选区上的先藏起来，拍完由 CoveringWindows 放回，这中间收回、关掉的不放。
    /// 没存的字前一步 NoteDeck.Suspend 刚落过盘。</summary>
    public static void StepAside(PixelBounds rect)
    {
        foreach (var window in Windows.Values.ToList())
        {
            CoveringWindows.StepAside(window, rect, () => Windows.ContainsValue(window));
        }
    }

    /// <summary>便签功能关了 / 退出：全部收起（固定着的位置留着，下次回来）。</summary>
    public static void CloseAll()
    {
        foreach (var window in Windows.Values.ToList())
        {
            window.CloseQuietly();
        }

        Windows.Clear();
        _order.Clear();
    }

    /// <summary>启动时：固定着的每一张回到原处（不拿键盘）。</summary>
    public static void RestoreAtLaunch()
    {
        if (NoteStore.Instance is not { } store || !Features.IsOn(Feature.Notes))
        {
            return;
        }

        var screens = Screens();
        var restored = 0;
        foreach (var place in NoteFloatSet.Restorable(SettingsService.Current.NotesFloatPlaces))
        {
            if (restored >= NoteFloatSet.Limit)
            {
                break;
            }

            if (NoteFloatLayout.Restored(place, store.Book.Find(place.Id), screens) is not { } frame || Windows.ContainsKey(place.Id))
            {
                continue;
            }

            var window = new NoteFloatWindow(place.Id, NoteDeck.HomeEdge(frame));
            Windows[place.Id] = window;
            _order.Add(place.Id);
            window.Place(frame);
            // 记着的那个地方照旧，不按挤到哪改
            window.Anchor(place);
            window.Appear(takesKey: false, eases: true, slideFrom: null, shown: null);
            restored++;
        }
    }

    /// <summary>记下这一张在哪（固定着才记；没固定就把记着的删掉）：人放下它的地方，不是被拔屏挤过去的地方。
    /// size：自己拉完了大小（DIP）——下次浮出来还是这么大。</summary>
    public static void Remember(string id, (double Width, double Height)? size = null)
    {
        if (!Windows.TryGetValue(id, out var window) || NoteStore.Instance?.Book.Find(id) is not { } note)
        {
            return;
        }

        var at = window.Anchored;
        var place = NoteFloatLayout.Remembered(id, false, note, at.Frame, at.Display, at.Origin);
        var list = (SettingsService.Current.NotesFloatPlaces ?? new List<Dictionary<string, string>>())
            .Where(item => !item.TryGetValue("id", out var stored) || stored != id).ToList();
        if (place is { } value)
        {
            list.Add(value.ToStored());
        }

        var settings = SettingsService.Current;
        var text = size is { } pulled ? NoteFloatLayout.SizeText(pulled) : settings.NotesFloatSize;
        // 没变就不存：Prune 跟着仓库每变一次都来一趟（打一个字一次），每次都写设置文件、发「设置变了」太重（PLAN-v13 复查）
        if (SamePlaces(settings.NotesFloatPlaces, list) && settings.NotesFloatSize == text)
        {
            return;
        }

        settings.NotesFloatPlaces = list.Count == 0 ? null : list;
        settings.NotesFloatSize = text;
        SettingsService.Save();
    }

    private static bool SamePlaces(List<Dictionary<string, string>>? stored, List<Dictionary<string, string>> next)
    {
        if ((stored?.Count ?? 0) != next.Count)
        {
            return false;
        }

        for (var index = 0; index < next.Count; index++)
        {
            var a = stored![index];
            var b = next[index];
            if (a.Count != b.Count || a.Any(pair => !b.TryGetValue(pair.Key, out var value) || value != pair.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static void Forget(string id)
    {
        if (SettingsService.Current.NotesFloatPlaces is not { } list)
        {
            return;
        }

        list.RemoveAll(item => item.TryGetValue("id", out var stored) && stored == id);
        SettingsService.Current.NotesFloatPlaces = list.Count == 0 ? null : list;
        SettingsService.Save();
    }
}

/// <summary>一张浮动便签的窗口。</summary>
internal sealed partial class NoteFloatWindow : Window
{
    private readonly string _id;
    private readonly IntPtr _hwnd;
    private readonly NoteWindowFade _fade;

    /// <summary>它从哪条边来（标签在哪一侧、收回往哪边）；null = 屏幕边缘没有那叠，按设置里的那条。</summary>
    private NoteDeckEdge? _edge;
    private bool _closing;

    /// <summary>它该在的位置（还在滑的时候窗口在半路上，算落点、记位置都按它）。</summary>
    private RectD _rest;

    /// <summary>人放下它的地方：位置、那块屏的名字和当时的原点。</summary>
    private NoteFloatLayout.Place? _anchor;

    /// <summary>正由系统挪着（按住头部、标签）：这时位置、大小变了（换到缩放不同的屏）都不算人拉的。</summary>
    private bool _moving;
    private bool _resized;

    /// <summary>浮出来、被叫到前面之前前台是谁：收回时键盘还给它。</summary>
    private Windows.Win32.Foundation.HWND _previous;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _settle;

    public NoteFloatWindow(string id, NoteDeckEdge? edge)
    {
        MemoryProbe.Watch(this);
        _id = id;
        _edge = edge;
        Title = T("{0} 便签", Paths.ProductName);
        ExtendsContentIntoTitleBar = true;
        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = true;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        _fade = new NoteWindowFade(this);
        NoteDeckUi.NoOutline(_hwnd);
        var foreground = Foreground.Get();
        _previous = Foreground.IsOurs(foreground) ? default : foreground;
        Sheet = new NoteSheetView(new NoteSheetView.Host
        {
            Close = _ => NoteFloats.Tuck(_id),
            ToggleFloating = () => NoteFloats.Tuck(_id),
            IsFloating = () => true,
            GripPressed = _ => BeginMove(),
            TabPressed = _ => OnTabPressed(),
            TabName = () => NotesWindowRules.FloatTitle(true, _edge is not null),
        });
        // 它带着的那张标签（R108，同 mac）：在朝屏幕里面的那一侧，跟着那叠实际在哪条边、多大
        UpdateTab();
        Content = new Microsoft.UI.Xaml.Controls.Grid { RequestedTheme = Theme.ElementTheme, Children = { Sheet.View } };
        Sheet.Show(id);
        AppWindow.Closing += (_, args) =>
        {
            if (!_closing)
            {
                args.Cancel = true;
                NoteFloats.Tuck(_id);
            }
        };
        AppWindow.Changed += (_, args) =>
        {
            if (args.DidSizeChange && !_moving && !_placing)
            {
                _resized = true;
                ScheduleSettle();
            }
        };
        WindowRelease.OnActivated(this, state =>
        {
            if (state != WindowActivationState.Deactivated)
            {
                NoteFloats.Touch(_id);
            }
            else
            {
                NoteStore.Instance?.Flush();
            }
        });
    }

    public NoteSheetView Sheet { get; }

    private bool _placing;

    /// <summary>它该在的位置（物理像素）。</summary>
    public RectD Rest => _rest;

    /// <summary>人放下它的地方（还没放下过就是现在这里）。</summary>
    public NoteFloatLayout.Place Anchored => _anchor ?? new NoteFloatLayout.Place(_id, _rest);

    /// <summary>它带着的那张标签放哪一侧、多大：跟它所在那块屏的那叠（左右边、大小档）。没变时 SetTab 什么都不做。</summary>
    public void UpdateTab()
    {
        var had = _edge;
        if (_rest.Width > 0)
        {
            _edge = NoteDeck.HomeEdge(_rest);
        }

        Sheet.SetTab(
            (_edge ?? NoteDeck.Options.Edge) == NoteDeckEdge.Right ? NoteSheetView.TabSide.Leading : NoteSheetView.TabSide.Trailing,
            new NoteDeckMetrics(NoteDeck.Options.Size.Scale()));
        if ((had is null) != (_edge is null))
        {
            // 有了 / 没了可回的边：关闭钮、标签的名字跟着换（收回边缘 / 取消浮动）
            Sheet.Refresh();
        }
    }

    private RectD Frame => new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);

    private static double ScaleAt(RectD frame)
    {
        var scale = Displays.AtPoint((int)frame.MidX, (int)frame.MidY).Scale;
        return scale > 0 ? scale : 1;
    }

    /// <summary>当场摆到 frame（不做动画），并记成它该在的位置。</summary>
    public void Place(RectD frame)
    {
        _fade.Stop();
        var scale = ScaleAt(frame);
        var (width, height) = NoteFloatLayout.MinSize;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)Math.Round(width * scale);
            presenter.PreferredMinimumHeight = (int)Math.Round(height * scale);
        }

        _placing = true;
        try
        {
            AppWindow.MoveAndResize(new RectInt32(
                (int)Math.Round(frame.X), (int)Math.Round(frame.Y),
                (int)Math.Round(Math.Max(frame.Width, width * scale)), (int)Math.Round(Math.Max(frame.Height, height * scale))));
        }
        finally
        {
            _placing = false;
        }

        _rest = Frame;
    }

    /// <summary>露出来。takesKey：拿前台、焦点进正文；eases：淡入（slideFrom 给了的话同时从那里滑到位），不然当场出现；
    /// shown：画出来、显形的那一刻做什么。</summary>
    public void Appear(bool takesKey, bool eases, RectD? slideFrom, Action? shown)
    {
        eases = eases && !Motion.Reduced;
        if (eases)
        {
            _fade.Conceal();
        }

        WindowReveal.WhenDrawn(
            this,
            () =>
            {
                if (takesKey)
                {
                    Activate();
                    Sheet.FocusBody();
                }
                else
                {
                    AppWindow.Show(activateWindow: false);
                }
            },
            () =>
            {
                shown?.Invoke();
                if (eases && !_closing)
                {
                    var from = slideFrom is { } start ? (int)Math.Round(start.X - _rest.X) : 0;
                    _fade.Enter(
                        new PointInt32((int)_rest.X, (int)_rest.Y), from, MotionCurves.Of(MotionCurve.Glide)!.Value, MotionCurves.FadeInSeconds);
                }
            });
    }

    /// <summary>
    /// 收回：键盘当场还给原来的程序，这一扇朝 edge 那条边滑 48、边滑边淡（retract），走完再关；edge 是 null（没有边可回、便签不在了）
    /// 只淡 0.10 s。走的这一会儿点不到、不再算浮着。
    /// </summary>
    public void Leave(NoteDeckEdge? edge)
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _settle?.Stop();
        Sheet.View.IsHitTestVisible = false;
        if (Motion.Reduced || !AppWindow.IsVisible)
        {
            CloseNow();
            return;
        }

        // 这一会儿敲的字不进正文
        Sheet.Editor.ReadOnly = true;
        if (_previous != default && Foreground.Get() == new Windows.Win32.Foundation.HWND(_hwnd))
        {
            Foreground.Restore(_previous);
        }

        var slide = (int)Math.Round(NoteFloatLayout.TuckOffset(edge) * ScaleAt(_rest));
        _fade.Leave(slide, slide == 0 ? null : MotionCurves.Of(MotionCurve.Retract), MotionCurves.FadeOutSeconds, CloseNow);
    }

    private void CloseNow()
    {
        _fade.Stop();
        // 当场消失，不让系统收窗口的动画拿着空窗口缩下去（一块白 / 黑，WindowReveal）
        WindowReveal.HideNow(this);
        Close();
        // 编辑器这时才放掉：这次运行里新建的空白便签再看一次要不要丢
        NoteStore.Instance?.Left(_id);
    }

    /// <summary>便签功能关了 / 退出：当场关掉，不放动画。</summary>
    public void CloseQuietly()
    {
        _closing = true;
        _settle?.Stop();
        CloseNow();
    }

    /// <summary>记下人把它放在了哪：place 给了（重启后恢复）就照它，不然是现在这里、按 pointer（松手的地方）算在哪块屏上。</summary>
    public void Anchor(NoteFloatLayout.Place? place, PointD? pointer = null)
    {
        if (place is { } restored)
        {
            _anchor = restored;
            return;
        }

        var screen = NoteFloatLayout.Screen(_rest, pointer, NoteFloats.Screens());
        _anchor = new NoteFloatLayout.Place(
            _id, _rest, screen?.Name, screen is { } home ? new PointD(home.Frame.X, home.Frame.Y) : null);
    }

    /// <summary>屏幕变了、那叠重摆了：按人放下它的地方摆——那块屏不在就挤到别的屏（不改记录），回来了放回原处，原点变了跟着平移。
    /// 正挪着、正出场的不动。</summary>
    public void Reposition(IReadOnlyList<NoteDeckScreen> screens)
    {
        if (_closing || _moving || _resized || _anchor is not { } anchor || screens.Count == 0)
        {
            return;
        }

        var target = NoteFloatLayout.Placed(anchor.Frame, anchor.Display, anchor.Origin, screens);
        if (!Near(target, _rest) || !(_fade.IsRunning || Near(target, Frame)))
        {
            Place(target);
        }
    }

    private static bool Near(RectD a, RectD b)
        => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= 1 && Math.Abs(a.Width - b.Width) <= 1 && Math.Abs(a.Height - b.Height) <= 1;

    /// <summary>按住头部 = 系统的挪窗口（同按住标题栏）；挪窗口的循环到松手才回来，回来就落下。</summary>
    public void BeginMove()
    {
        // 还在滑的先停在原地
        _fade.Reset();
        var before = Frame;
        _moving = true;
        try
        {
            ReleaseCapture();
            SendMessage(_hwnd, 0x00A1 /* WM_NCLBUTTONDOWN */, 2 /* HTCAPTION */, IntPtr.Zero);
        }
        finally
        {
            _moving = false;
        }

        if (!_closing && (_anchor is null || !Near(before, Frame)))
        {
            Land();
        }
    }

    /// <summary>松手：整块夹进松手那块屏的工作区（要挪才滑过去，settle），记下位置和它在哪块屏上。</summary>
    private void Land()
    {
        PInvoke.GetCursorPos(out var cursor);
        var pointer = new PointD(cursor.X, cursor.Y);
        var target = NoteFloatLayout.Settled(Frame, pointer, NoteFloats.Screens());
        if (Motion.Reduced || Near(target, Frame) || Math.Abs(target.Width - Frame.Width) > 1 || Math.Abs(target.Height - Frame.Height) > 1)
        {
            Place(target);
        }
        else
        {
            _rest = target;
            _fade.SlideTo(new PointInt32((int)target.X, (int)target.Y), MotionCurves.Of(MotionCurve.Settle)!.Value);
        }

        Anchor(null, pointer);
        UpdateTab();
        NoteFloats.Remember(_id);
    }

    /// <summary>按下它带着的那张标签：同按住头部，是系统的挪窗口；没挪开就松手 = 点了一下 = 收回边缘（同 mac 点标签）。</summary>
    private void OnTabPressed()
    {
        PInvoke.GetCursorPos(out var before);
        BeginMove();
        PInvoke.GetCursorPos(out var after);
        var scale = ScaleAt(_rest);
        if (!_closing && !NoteFloatLayout.Moved(
                new PointD(before.X / scale, before.Y / scale), new PointD(after.X / scale, after.Y / scale)))
        {
            NoteFloats.Tuck(_id);
        }
    }

    /// <summary>拉着边改大小：停手（松开左键）以后夹进那块屏的工作区，记下位置和大小。</summary>
    private void ScheduleSettle()
    {
        if (_closing)
        {
            return;
        }

        if (_settle is null)
        {
            _settle = WindowRelease.CreateTimer(this, () =>
            {
                if (_closing || !_resized)
                {
                    return;
                }

                if (NoteDeckUi.KeyDown(0x01 /* VK_LBUTTON */))
                {
                    _settle?.Start();
                    return;
                }

                _resized = false;
                Place(NoteFloatLayout.Settled(Frame, null, NoteFloats.Screens()));
                Anchor(null);
                var scale = ScaleAt(_rest);
                NoteFloats.Remember(_id, (_rest.Width / scale, _rest.Height / scale));
            });
            _settle.Interval = TimeSpan.FromMilliseconds(120);
            _settle.IsRepeating = false;
        }

        _settle.Stop();
        _settle.Start();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial IntPtr SendMessage(IntPtr hwnd, uint message, nint wParam, IntPtr lParam);
}
