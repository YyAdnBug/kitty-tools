// 一块屏的刷新信号（垂直同步），平滑滚动按它出帧（PLAN-v74 §8，照 mac ScrollClock 跟显示链的做法）。
// 等垂直同步的系统函数没有时限，屏灭了、拔了可能一直不回来，所以放在单独一条线程上等：要一次、等一次，要的那边（滚动的帧线程）自己带上限，
// 到点没来就退回定时器；它卡着的时候问也不问，屏亮回来接着用。没人要时那条线程停在一个事件上，不占 CPU。
// 用的是 gdi32 里公开的 D3DKMT 接口（浏览器同步垂直信号也走它底下这一层）；虚拟机的基本显示驱动不支持，一直是 false，照旧用定时器。
// ponytail: 那条线程起了就留着（插件去掉也不收，正卡着时也收不了），一条睡着的线程。
using System.Runtime.InteropServices;

namespace KittyTools;

internal static unsafe partial class ScreenPulse
{
    private static readonly AutoResetEvent Ask = new(false);
    private static readonly AutoResetEvent Beat = new(false);
    private static Thread? _thread;
    private static volatile string? _wanted;
    private static volatile bool _busy;
    private static volatile bool _came;

    // 只在等信号的那条线程上碰
    private static string? _opened;
    private static uint _adapter;
    private static uint _source;

    /// <summary>跟哪块屏（\\.\DISPLAY1 这种设备名；null = 不跟）。每次都重开一次：换了分辨率、插拔过以后旧的那份可能指着别的屏。</summary>
    public static void Follow(string? device) => _wanted = device is null ? null : new string(device.AsSpan());

    /// <summary>等下一次刷新，最多 limit。没等到（没有、不支持、屏灭了、上一次还没回来）是 false。只给一条线程用。</summary>
    public static bool Wait(TimeSpan limit)
    {
        if (_wanted is null || _busy)
        {
            return false;
        }

        if (_thread is null)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "kitty-screen-pulse", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        _busy = true;
        Beat.Reset();
        Ask.Set();
        return Beat.WaitOne(limit) && _came;
    }

    private static void Run()
    {
        while (true)
        {
            Ask.WaitOne();
            try
            {
                _came = Next();
            }
            catch (Exception)
            {
                _came = false;
            }

            _busy = false;
            Beat.Set();
        }
    }

    private static bool Next()
    {
        // 比的是同一个对象：Follow 每次给一份新的，就重开一次
        var wanted = _wanted;
        if (!ReferenceEquals(wanted, _opened))
        {
            Close();
            _opened = wanted;
            if (wanted is not null)
            {
                var name = new DisplayName();
                wanted.AsSpan(0, Math.Min(wanted.Length, 31)).CopyTo(new Span<char>(name.Device, 32));
                if (D3DKMTOpenAdapterFromGdiDisplayName(&name) >= 0)
                {
                    (_adapter, _source) = (name.Adapter, name.Source);
                }
            }
        }

        if (_adapter == 0)
        {
            return false;
        }

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var blank = new VerticalBlank { Adapter = _adapter, Source = _source };
        if (D3DKMTWaitForVerticalBlankEvent(&blank) != 0)
        {
            // 显卡停过、换了模式：关掉，下次换屏或重查时（最多 10 秒）再开
            Close();
            return false;
        }

        // 屏睡着、拔掉时马上就返回成功：不算（同浏览器的门槛，1 毫秒）。真的刚好赶上的那一次少了无妨，下一帧再等
        return System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 1;
    }

    private static void Close()
    {
        if (_adapter != 0)
        {
            var adapter = _adapter;
            _adapter = 0;
            D3DKMTCloseAdapter(&adapter);
        }
    }

    /// <summary>D3DKMT_OPENADAPTERFROMGDIDISPLAYNAME：名字给进去，拿回显卡的句柄和这块屏在它上面是第几路。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayName
    {
        public fixed char Device[32];
        public uint Adapter;
        public uint LuidLow;
        public int LuidHigh;
        public uint Source;
    }

    /// <summary>D3DKMT_WAITFORVERTICALBLANKEVENT。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct VerticalBlank
    {
        public uint Adapter;
        public uint Device;
        public uint Source;
    }

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTOpenAdapterFromGdiDisplayName(DisplayName* name);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTWaitForVerticalBlankEvent(VerticalBlank* blank);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTCloseAdapter(uint* adapter);
}
