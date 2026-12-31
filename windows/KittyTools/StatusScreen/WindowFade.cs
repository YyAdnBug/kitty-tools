// 整扇窗口的淡入淡出（PLAN-v72）：状态屏的几扇窗、全屏提醒的压暗层和底板。mac 这几块面板进来时整扇 0 → 1（fadeIn 0.12），收掉时窗口当场交出键盘、
// 画面由系统淡 0.15 s；这里用分层窗口的整体透明度（WS_EX_LAYERED + SetLayeredWindowAttributes，WinUI 窗口也认，同钉图的透明度），
// 跟着屏幕刷新逐帧设。用得着时才给窗口加分层样式，加上以后不摘。
// 只给不透明的窗口用：亚克力面板整扇淡的话底下的材质会先变样，那几块用 Shell/PanelStandIn（照一张盖上去淡）。
// 刷新的回调万一一直不来（窗口全被盖住、远程桌面切换），到时间照样停在终点：状态屏拦着键盘，窗口不能一直是透明的。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class WindowFade
{
    private readonly IntPtr _hwnd;

    /// <summary>「全露出来」是多不透明（压暗层 0.68，别的 1）。</summary>
    private readonly double _full;

    private bool _layered;
    private double _from;
    private double _to;
    private double _seconds;
    private long _began;
    private Func<double, double>? _ease;
    private Action<double>? _moved;
    private Action? _done;
    private bool _running;
    private DispatcherQueueTimer? _fallback;

    /// <param name="layered">窗口已经是分层的（压暗层）：现在多不透明由 shown 说。</param>
    public WindowFade(IntPtr hwnd, double full = 1, bool layered = false, bool shown = true)
    {
        _hwnd = hwnd;
        _full = full;
        _layered = layered;
        Alpha = shown ? 1 : 0;
    }

    /// <summary>现在露出来几成（0–1，1 = 全露出来）。</summary>
    public double Alpha { get; private set; }

    /// <summary>当场设。</summary>
    public void Set(double alpha)
    {
        Stop();
        Apply(alpha);
    }

    /// <summary>淡进来（easeOut 0.12）；seconds 另给时用它（透出的底板 0.2）。moved：每一帧露出几成时调（跟着一起挪位置）。</summary>
    public void In(double seconds = MotionCurves.FadeInSeconds, Action<double>? moved = null) => To(1, seconds, ScrollPreview.EaseOut, moved);

    /// <summary>淡出去（easeIn 0.10），走完调 done。</summary>
    public void Out(Action<double>? moved = null, Action? done = null)
        => To(0, MotionCurves.FadeOutSeconds, t => ScrollPreview.CubicBezier(0.42, 0, 1, 1, t), moved, done);

    /// <summary>从眼下接着走到 alpha。</summary>
    private void To(double alpha, double seconds, Func<double, double> ease, Action<double>? moved = null, Action? done = null)
    {
        Stop();
        (_from, _to, _seconds, _ease, _moved, _done) = (Alpha, alpha, seconds, ease, moved, done);
        _began = Stopwatch.GetTimestamp();
        _running = true;
        CompositionTarget.Rendering += OnRendering;
        _fallback = DispatcherQueue.GetForCurrentThread()?.CreateTimer();
        if (_fallback is { } timer)
        {
            timer.Interval = TimeSpan.FromSeconds(seconds + 0.4);
            timer.IsRepeating = false;
            timer.Tick += (_, _) => Step(finish: true);
            timer.Start();
        }
    }

    private void OnRendering(object? sender, object args) => Step(finish: false);

    private void Step(bool finish)
    {
        if (!_running)
        {
            return;
        }

        var progress = finish ? 1 : Math.Min(1, Stopwatch.GetElapsedTime(_began).TotalSeconds / _seconds);
        Apply(progress >= 1 ? _to : _from + (_to - _from) * (_ease?.Invoke(progress) ?? progress));
        _moved?.Invoke(Alpha);
        if (progress >= 1)
        {
            var done = _done;
            Stop();
            done?.Invoke();
        }
    }

    private void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        CompositionTarget.Rendering -= OnRendering;
        // 停了还要放手（同 WindowReveal.WhenDrawn）：不然窗口再也回收不了
        _fallback?.Stop();
        _fallback = null;
        _moved = null;
        _done = null;
    }

    private void Apply(double alpha)
    {
        Alpha = Math.Clamp(alpha, 0, 1);
        if (!_layered)
        {
            if (Alpha >= 1)
            {
                return;
            }

            _layered = true;
            SetWindowLong(_hwnd, -20 /* GWL_EXSTYLE */, GetWindowLong(_hwnd, -20) | 0x00080000 /* WS_EX_LAYERED */);
        }

        // 最少留 1（看不出来）：真的是 0 时系统不画这扇窗口里的东西，淡进来的头几帧只有黑底，淡完才跳成内容（2026-12-31 逐帧自检）
        SetLayeredWindowAttributes(_hwnd, 0, (byte)Math.Max(1, Math.Round(255 * _full * Alpha)), 0x2 /* LWA_ALPHA */);
    }

    /// <summary>
    /// 这几扇一起收掉（mac orderOut 时系统淡的那 0.15 s，匀速）：先点得穿（这会儿的点击归底下的程序），从各自眼下的样子淡到没有，走完调 done
    /// （调用方这时再关窗口）。键盘由调用方在这之前就还回去。along：每一帧还剩几成（1 → 0），给不归 WindowFade 管的那一层（眼睛）一起淡。
    /// </summary>
    public static void Vanish(IReadOnlyList<WindowFade> fades, Action done, Action<double>? along = null)
    {
        if (fades.Count == 0)
        {
            done();
            return;
        }

        var starts = fades.Select(fade => fade.Alpha).ToList();
        foreach (var fade in fades)
        {
            fade.Stop();
            // 分层 + 点穿：先让它是分层的（全露着时 Apply 不会加）
            fade.Apply(Math.Min(fade.Alpha, 0.999));
            SetWindowLong(fade._hwnd, -20, GetWindowLong(fade._hwnd, -20) | 0x00000020 /* WS_EX_TRANSPARENT */);
        }

        var began = Stopwatch.GetTimestamp();
        var closed = false;
        DispatcherQueueTimer? fallback = DispatcherQueue.GetForCurrentThread()?.CreateTimer();

        void Finish()
        {
            if (closed)
            {
                return;
            }

            closed = true;
            CompositionTarget.Rendering -= Tick;
            fallback?.Stop();
            fallback = null;
            done();
        }

        void Tick(object? sender, object args)
        {
            var left = Math.Max(0, 1 - Stopwatch.GetElapsedTime(began).TotalSeconds / StatusScreenRules.VanishSeconds);
            for (var index = 0; index < fades.Count; index++)
            {
                fades[index].Apply(starts[index] * left);
            }

            along?.Invoke(left);

            if (left <= 0)
            {
                Finish();
            }
        }

        CompositionTarget.Rendering += Tick;
        if (fallback is { } timer)
        {
            timer.Interval = TimeSpan.FromSeconds(StatusScreenRules.VanishSeconds + 0.4);
            timer.IsRepeating = false;
            timer.Tick += (_, _) => Finish();
            timer.Start();
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
}
