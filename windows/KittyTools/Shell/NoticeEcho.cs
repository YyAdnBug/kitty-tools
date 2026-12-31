// 刘海岛「显示在：所有显示器」（PLAN-v67，mac Shell/Island+Echo.swift、Island+Notch.swift followHome）：
// - 能展开的岛只有一座（NoticeHost._current），跟着指针换屏；别的屏上各一座副本，只画收着的样子（空着的刘海、两边挂着的东西），不出提示、不展开。
// - 真的那座眼下在的那块屏上副本隐身着（内容照样更新）：换屏时先亮出留下的、再挪真的，再过 60 毫秒把新家的副本藏起来，两边都不空一拍。
// - 正开着（提示、卡片、鼓着、正跟手、正缩回）时不换；全屏的那块不算家。拔掉的屏上的副本当场扔。
// - 换屏什么时候看：每秒那一跳、要出提示时、指针进了副本时（副本接得住指针，进来就换成真的那座，点下去已经是它了）。mac 是听全局的鼠标移动；
//   Windows 上那要挂低级鼠标钩子，为这个不值得。
// ponytail: 副本就是整个 NoticeHost（一扇窗口 + 一套内容），比 mac 只画两边的那个小视图重几 MB；三四块屏以内没关系，嫌重再把收着的样子单拆出来。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal sealed unsafe partial class NoticeHost
{
    private const int EchoCoverMs = 60;

    private static readonly List<NoticeHost> Echoes = new();

    /// <summary>「所有显示器」时岛的家（整块屏的范围）；null = 还没挑过，算主显示器。</summary>
    private static WorkArea? _homeScreen;
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? _echoCover;

    /// <summary>副本钉在哪块屏（整块的范围）；null = 能展开的那座。</summary>
    private WorkArea? _echoScreen;

    private bool _echo => _echoScreen is not null;

    private static bool OnAllDisplays => IslandOn && SettingsService.Current.IslandDisplay == IslandRules.AllDisplays;

    /// <summary>能展开的那座和各屏的副本。</summary>
    private static IEnumerable<NoticeHost> Everywhere => _current is { } host ? Echoes.Prepend(host) : Echoes;

    /// <summary>窗口中间那一点所在的整块屏。</summary>
    private WorkArea StageScreen
    {
        get
        {
            var position = _window.AppWindow.Position;
            var size = _window.AppWindow.Size;
            return Displays.MonitorBoundsAt(position.X + size.Width / 2, position.Y + size.Height / 2);
        }
    }

    /// <summary>岛的家：主显示器；「所有显示器」时是指针最近在的那块。</summary>
    private static Displays.Display Home
    {
        get
        {
            var all = Displays.All();
            var home = OnAllDisplays && _homeScreen is { } screen ? all.FindIndex(item => item.Bounds == screen) : 0;
            return all.Count == 0 ? Displays.AtCursor() : new Displays.Display(all[Math.Max(home, 0)].Work, all[Math.Max(home, 0)].Scale);
        }
    }

    /// <summary>照设置、接着的屏、挂着的东西补齐副本，多出来的（拔掉的屏、关了的、换了形态的）收掉。</summary>
    private static void SyncEchoes()
    {
        if (!OnAllDisplays && Echoes.Count == 0)
        {
            return;
        }

        var screens = OnAllDisplays && (WantsIdle || TopVisible() is not null) ? Displays.All().Select(item => item.Bounds).ToList() : new List<WorkArea>();
        if (screens.Count < 2)
        {
            screens.Clear();
        }

        foreach (var echo in Echoes.Where(item => item._notch != WantsNotch || !screens.Contains(item._echoScreen!.Value)).ToList())
        {
            Echoes.Remove(echo);
            echo._wings = false;
            echo.HideWindowNow();
            echo._window.Close();
        }

        foreach (var screen in screens)
        {
            if (Echoes.Find(item => item._echoScreen == screen) is not { } echo)
            {
                Echoes.Add(echo = new NoticeHost { _echoScreen = screen });
                Log.Info($"island.echo count={Echoes.Count}");
            }

            echo.UpdateActivityView();
        }
    }

    /// <summary>真的那座就在这块屏上：副本先藏着。</summary>
    private bool EchoCovered
        => _echo && _current is { } host && host._window.AppWindow.IsVisible && host.StageScreen == _echoScreen;

    /// <summary>
    /// 点在副本上。真的那座收着（没别的东西）：换过来再开（触屏直接点的，指针进来时没换成）。它在别的屏上开着活动的卡片、那一张：这一下是点在
    /// 外面，只收起；露着提示、提问：不管，别把它的按钮顶掉（mac notchClick）。
    /// </summary>
    private static void TapEcho(bool onNotch)
    {
        if (_current is not { } host || Environment.TickCount64 - _closedOutsideAt < 700)
        {
            // 按下的那一刻 WatchOutside 已经把卡片收了
            return;
        }

        if (host._cardId is not null)
        {
            host.Hide();
        }
        else if (!host._visible)
        {
            FollowHome();
            _ = host.OpenFromRest(onNotch);
        }
    }

    /// <summary>「所有显示器」：指针到了别的屏，家跟过去，收着的岛一起挪。只在能展开的那座上做。</summary>
    private static void FollowHome()
    {
        if (!OnAllDisplays || _current is not { } host)
        {
            return;
        }

        var all = Displays.All();
        PInvoke.GetCursorPos(out var cursor);
        var under = Displays.MonitorBoundsAt(cursor.X, cursor.Y);
        var pointer = all.FindIndex(item => item.Bounds == under);
        var current = _homeScreen is { } home ? all.FindIndex(item => item.Bounds == home) : -1;
        if (pointer >= 0 && pointer == current)
        {
            return;
        }

        if (pointer >= 0 && NoticeFullScreen.Covers(all[pointer].Bounds))
        {
            pointer = -1;
        }

        var shown = host._visible || host._wings;
        var busy = shown && (!host._wings || !host._onScreen || host._peeking || host._pull is not null);
        var next = IslandRules.PickHome(all.Count, current, pointer, stays: busy);
        if (next < 0 || next == current)
        {
            return;
        }

        _homeScreen = all[next].Bounds;
        if (!shown || !host._wings || !host._onScreen)
        {
            return;
        }

        // 留在原来那块屏上的先亮出来，真的再挪走；挪到以后压在那边的副本上面，副本晚一拍再藏
        foreach (var echo in Echoes.Where(item => item._echoScreen != _homeScreen && item._fullScreenHidden && !NoticeFullScreen.Covers(item._echoScreen!.Value)))
        {
            echo.UnhideFromFullScreen();
        }

        host.UnhideFromFullScreen();
        host.Place(expanded: false);
        PInvoke.SetWindowPos(host._hwnd, (HWND)new IntPtr(-1) /* HWND_TOPMOST */, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        if (_echoCover is null)
        {
            _echoCover = host._window.DispatcherQueue.CreateTimer();
            _echoCover.IsRepeating = false;
            _echoCover.Interval = TimeSpan.FromMilliseconds(EchoCoverMs);
            _echoCover.Tick += (_, _) =>
            {
                foreach (var echo in Echoes)
                {
                    echo.HideIfFullScreen();
                }
            };
        }

        _echoCover.Stop();
        _echoCover.Start();
        Log.Info($"island.home screens={all.Count} index={next}");
    }
}
