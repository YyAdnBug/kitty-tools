// 录屏的点按圈 / 按键胶囊此刻有什么（PLAN-v52 复查重写，照 mac Screenshot/InputOverlay.swift 的 press / move / release / showKey）：
// 钩子的回调往里记，屏上的小窗口（InputOverlay）和录制线程（WgcRecorder，录单个窗口时）各自来问「这一刻画什么」（Snapshot）。
// 圈什么样、多久收，胶囊怎么接着写、放在哪的规则在 Core 的 RecordingOverlay。
// 线程：记点按、按键、清空在 UI 线程上；按住拖动时挪圈（Move）在钩子线程上、Snapshot 哪条线程都能调，两样都由 Gate 挡着，锁里不做慢事
// （钩子回得慢了会被系统摘掉）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.UI;

namespace KittyTools;

internal static class RecordingEffects
{
    /// <summary>最多同时几个圈（连着猛点，前面的还没放完）；再多的丢最早的。</summary>
    private const int MaxRings = 16;

    private static readonly object Gate = new();
    private static readonly List<ClickRing> Rings = new();

    /// <summary>胶囊里的记号（只在 UI 线程上碰；给别的线程看的是 _bar 那一份）。</summary>
    private static readonly KeyStrip Strip = new();

    private static KeyBar? _bar;
    private static double _scale = 1;
    private static bool _reduced;
    private static Color _accent;
    private static volatile bool _holding;

    /// <summary>毫秒。不用 Environment.TickCount64：它约 16 毫秒才跳一格，动画会一顿一顿的。</summary>
    internal static long Now => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

    /// <summary>有还按着的圈：钩子这时才要报指针挪到哪。</summary>
    public static bool Holding => _holding;

    public static void Clear()
    {
        Strip.Clear();
        lock (Gate)
        {
            Rings.Clear();
            _bar = null;
            _holding = false;
        }
    }

    /// <summary>按下 / 松开了 button（0 左键、1 右键、别的键往上数），x、y 是屏幕物理像素。</summary>
    public static void Click(int x, int y, int button, bool down)
    {
        if (down)
        {
            Refresh();
        }

        lock (Gate)
        {
            var now = Now;
            // 按下时这颗键还有一圈没松开：上一次的松开没收到，先收掉，不让它留在屏幕上
            var held = Rings.FindLastIndex(ring => ring.UpAt == 0 && ring.Button == button);
            if (held >= 0)
            {
                Rings[held] = Rings[held] with { UpAt = now };
            }

            if (down)
            {
                Rings.RemoveAll(ring => RecordingOverlay.RingAt(ring, now, _reduced) is null);
                if (Rings.Count >= MaxRings)
                {
                    Rings.RemoveAt(0);
                }

                Rings.Add(new ClickRing(x, y, button, now, 0));
            }

            _holding = Rings.Exists(ring => ring.UpAt == 0);
        }

        InputOverlay.Wake();
    }

    /// <summary>按着拖动：圈跟着指针走（钩子线程上直接写，不排 UI 线程的队）。</summary>
    public static void Move(int x, int y)
    {
        lock (Gate)
        {
            for (var index = 0; index < Rings.Count; index++)
            {
                if (Rings[index].UpAt == 0)
                {
                    Rings[index] = Rings[index] with { X = x, Y = y };
                }
            }
        }
    }

    /// <summary>按了一个键（写法见 RecordingOverlay.KeycapText）；repeat：按住不放的重复，只加次数。</summary>
    public static void Key(string name, bool repeat)
    {
        Refresh();
        var bounds = InputOverlay.Region;
        var region = new PixelRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        Strip.Press(name, repeat, Now);
        try
        {
            Strip.Trim(RecordingOverlay.KeysWidthLimit(region, _scale) / _scale - 2 * RecordingOverlay.KeysPadding, InputMarks.TextWidth);
            var bar = new KeyBar(
                Strip.Tokens.ToArray(), Strip.ShownAt, Strip.PressedAt, InputMarks.TextWidth(Strip.Tokens),
                region.Bottom - RecordingOverlay.KeysBottom(region, RecordingHud.DefaultFrame(bounds), _scale),
                Theme.Shot.HudStroke, Theme.Shot.HudStrokeWidth);
            lock (Gate)
            {
                _bar = bar;
            }
        }
        catch (Exception ex)
        {
            // 显卡刚掉了，量不了字宽：这一下不显示，下一下再来
            Log.Warn($"record.keys-measure-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
        }

        InputOverlay.Wake();
    }

    /// <summary>那块屏的缩放、强调色、「减弱动态效果」：有新的点按、按键时在 UI 线程上取一次。</summary>
    private static void Refresh()
    {
        var region = InputOverlay.Region;
        var scale = Displays.AtPoint(region.Left + region.Width / 2, region.Top + region.Height / 2).Scale;
        var (reduced, accent) = (Motion.Reduced, Theme.Shot.Accent);
        lock (Gate)
        {
            (_scale, _reduced, _accent) = (scale, reduced, accent);
        }
    }

    /// <summary>这一刻要画的；都放完了、什么都没有交回 null。</summary>
    public static InputState? Snapshot()
    {
        lock (Gate)
        {
            var now = Now;
            var rings = new List<(ClickRing Ring, RingLook Look)>(Rings.Count);
            foreach (var ring in Rings)
            {
                if (RecordingOverlay.RingAt(ring, now, _reduced) is { } look)
                {
                    rings.Add((ring, look));
                }
            }

            var keys = _bar is { } bar ? RecordingOverlay.KeysAt(bar.ShownAt, bar.PressedAt, now, _reduced) : null;
            return rings.Count == 0 && keys is null
                ? null
                : new InputState(rings, keys is null ? null : _bar, keys ?? default, _scale, _accent);
        }
    }

    /// <summary>调试 / 自检（--record-effects）：左键、右键各轻点一下，按一次键，用来在录出来的画面里检查画得对不对（在画面上画的线也各来一笔）。两个开关关着也画。</summary>
    public static void InjectDemo(int width, int height)
    {
        if (!InputOverlay.IsOpen)
        {
            InputOverlay.Open(new PixelBounds(0, 0, width, height), IntPtr.Zero);
        }

        foreach (var button in new[] { 0, 1 })
        {
            var x = button == 0 ? width / 3 : width / 2;
            Click(x, height / 2, button, down: true);
            Click(x, height / 2, button, down: false);
        }

        Key("Ctrl+Shift+S", repeat: false);
        RecordPen.InjectDemo();
    }
}
