// 录屏里显示用户的输入（PLAN-v52 复查，照 mac Screenshot/InputOverlay.swift）：点按的圈一个一扇、按键胶囊一扇，都是盖在屏上的点穿小窗口
// （LayeredLayer）——录的人自己也看得到，录屏幕时系统照实录进去；录单个窗口时抓到的只有那扇窗口，录制线程自己往画面里补画
// （WgcRecorder，画法同一份 InputMarks）。现在有哪几个圈、胶囊里是什么在 RecordingEffects，这里只管摆在哪、一帧一帧画。
// 都裁在被录的区域里（同 mac 被那块窗口裁掉）：在区域外面按下的看不见，按住拖进来才有。不铺一整块透明窗口：4K 上每帧要传 33 MB。
// ponytail: 动画在 UI 线程上一帧一帧画（mac 交给渲染服务），主线程卡一下它跟着卡；只在有圈、有胶囊时跑，放完就停。
using KittyTools.Core;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class InputOverlay
{
    private static readonly List<LayeredLayer> Rings = new();
    private static LayeredLayer? _bar;
    private static PixelBounds _region;
    private static IntPtr _window;
    private static bool _running;

    public static bool IsOpen { get; private set; }

    /// <summary>被录的那一块此刻在屏幕上的框（录单个窗口时跟着窗口走）。</summary>
    public static PixelBounds Region => _window != IntPtr.Zero && RecordingFrame.WindowBounds(_window) is { } now ? now : _region;

    /// <summary>开录：记下录哪儿。窗口等第一次点按、按键时才建。</summary>
    public static void Open(PixelBounds region, IntPtr window)
    {
        Close();
        (_region, _window, IsOpen) = (region, window, true);
    }

    /// <summary>停止、放弃的那一刻：马上收掉（同边框和控制条）。</summary>
    public static void Close()
    {
        Rest();
        foreach (var layer in Rings)
        {
            layer.Close();
        }

        Rings.Clear();
        _bar?.Close();
        _bar = null;
        IsOpen = false;
    }

    /// <summary>有新的点按、按键：接着一帧帧画，直到都放完。</summary>
    public static void Wake()
    {
        if (IsOpen && !_running)
        {
            _running = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    /// <summary>提到最前面（摄像头小窗提上去之后：圈和胶囊压在它上面）。</summary>
    public static void Raise()
    {
        foreach (var layer in Rings)
        {
            layer.Raise();
        }

        _bar?.Raise();
    }

    private static void Rest()
    {
        if (_running)
        {
            _running = false;
            CompositionTarget.Rendering -= OnRendering;
        }

        foreach (var layer in Rings)
        {
            layer.Hide();
        }

        _bar?.Hide();
    }

    private static void OnRendering(object? sender, object args)
    {
        if (RecordingEffects.Snapshot() is not { } state)
        {
            Rest();
            return;
        }

        var bounds = Region;
        var region = new PixelRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        var scale = state.Scale;
        var shown = false;
        for (var index = 0; index < Math.Max(state.Rings.Count, Rings.Count); index++)
        {
            if (index >= state.Rings.Count)
            {
                Rings[index].Hide();
                continue;
            }

            if (index == Rings.Count)
            {
                Rings.Add(new LayeredLayer());
            }

            var (ring, look) = state.Rings[index];
            var reach = MonitorLayout.Pixels(InputMarks.RingReach, scale);
            shown |= Rings[index].Paint(
                new PixelRect(ring.X - reach, ring.Y - reach, 2 * reach, 2 * reach), region, (ring, look, scale, state.Accent),
                ds => InputMarks.DrawRing(ds, ring, look, scale, state.Accent));
        }

        if (state.Bar is { } bar)
        {
            var frame = InputMarks.BarFrame(bar, region, scale);
            var reach = MonitorLayout.Pixels(InputMarks.BarReach, scale);
            _bar ??= new LayeredLayer();
            _bar.Paint(
                new PixelRect(frame.X - reach, frame.Y - reach, frame.Width + 2 * reach, frame.Height + 2 * reach), region,
                (bar, state.BarLook, frame, scale), ds => InputMarks.DrawBar(ds, bar, state.BarLook, frame, scale));
            if (shown)
            {
                // 刚露出来的圈到了最前面：胶囊压在圈上面
                _bar.Raise();
            }
        }
        else
        {
            _bar?.Hide();
        }
    }
}
