// 便签那几扇窗整扇地进出场（PLAN-v71）：打开的便签、预览卡、浮动便签连同圆角、阴影一起淡入淡出、滑一小段
// （mac 是透明面板里的一张纸，NoteDeckView 的 transition、NoteFloat.show / leave）。
// 做法同钉图的不透明度（PinWindow.SetWindowAlpha）：窗口加 WS_EX_LAYERED，SetLayeredWindowAttributes 调整扇的透明度，DWM 画的圆角、阴影跟着淡；
// 位置每帧用 AppWindow.Move 摆，跟着屏幕刷新走（CompositionTarget.Rendering，同 FrameSpring）。按时间算、不按帧数算：主线程忙掉了几帧也不拖长。
// 第一次用时才加 WS_EX_LAYERED，加上以后不摘。系统关了动画效果时调用方不来这里，直接出现 / 消失（同 mac 便签的规格）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace KittyTools;

internal sealed partial class NoteWindowFade
{
    /// <summary>一段：从哪滑到哪（物理像素，窗口的左上角）、走哪根弹簧，透明度从多少到多少、怎么变，走完做什么。</summary>
    private sealed record Run(
        PointInt32 From, PointInt32 To, SpringSpec? Slide, double AlphaFrom, double AlphaTo, SpringSpec? AlphaSpring, double AlphaSeconds, Action? Done);

    private readonly Window _window;
    private readonly IntPtr _hwnd;
    private Run? _run;
    private long _started;
    private double _alpha = 1;
    private bool _layered;

    public NoteWindowFade(Window window)
    {
        _window = window;
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
    }

    /// <summary>正在滑 / 淡。</summary>
    public bool IsRunning => _run is not null;

    /// <summary>正在往外走（走完就藏 / 关）。</summary>
    public bool IsLeaving => _run is { AlphaTo: 0 };

    /// <summary>露出来之前先压成全透明（头一帧不满着闪一下）。</summary>
    public void Conceal()
    {
        Stop();
        SetAlpha(0);
    }

    /// <summary>进场：从 rest 旁边 slideX 的地方滑到 rest，同时从眼下的透明度淡到全显；都走 spec 那根弹簧，给了 fadeSeconds 时淡入另按 easeOut 那么久。</summary>
    public void Enter(PointInt32 rest, int slideX, SpringSpec spec, double? fadeSeconds = null)
    {
        var from = new PointInt32(rest.X + slideX, rest.Y);
        Start(new Run(from, rest, spec, _alpha, 1, fadeSeconds is null ? spec : null, fadeSeconds ?? 0, null));
    }

    /// <summary>从眼下的地方滑到 rest（透明度接着走到全显）。</summary>
    public void SlideTo(PointInt32 rest, SpringSpec spec)
        => Start(new Run(_window.AppWindow.Position, rest, spec, _alpha, 1, spec, 0, null));

    /// <summary>退场：边滑 slideX 边淡掉，走完调 done。slide 是 null 时不滑、只按 easeIn 淡 fadeSeconds 秒。</summary>
    public void Leave(int slideX, SpringSpec? slide, double fadeSeconds, Action done)
    {
        var from = _window.AppWindow.Position;
        Start(new Run(from, new PointInt32(from.X + slideX, from.Y), slide, _alpha, 0, slide, fadeSeconds, done));
    }

    /// <summary>停在眼下，不调走完要做的事。</summary>
    public void Stop()
    {
        if (_run is not null)
        {
            _run = null;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    /// <summary>停下、整扇全显（马上要藏起来、或者交给系统挪之前）。</summary>
    public void Reset()
    {
        Stop();
        SetAlpha(1);
    }

    private void Start(Run run)
    {
        if (_run is null)
        {
            CompositionTarget.Rendering += OnRendering;
        }

        _run = run;
        _started = Stopwatch.GetTimestamp();
        Step(run, 0);
    }

    private void OnRendering(object? sender, object e)
    {
        if (_run is not { } run)
        {
            return;
        }

        try
        {
            var seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds;
            var length = Math.Max(run.Slide?.SettleSeconds ?? 0, run.AlphaSpring?.SettleSeconds ?? run.AlphaSeconds);
            Step(run, seconds);
            if (seconds >= length)
            {
                Stop();
                run.Done?.Invoke();
            }
        }
        catch (Exception ex)
        {
            // 走到一半窗口被关了
            Log.Warn($"notes.window-fade-failed {ex.GetType().Name}");
            Stop();
        }
    }

    private void Step(Run run, double seconds)
    {
        if (run.Slide is { } slide)
        {
            var at = SpringEase.At(slide, seconds);
            _window.AppWindow.Move(new PointInt32(
                (int)Math.Round(run.From.X + (run.To.X - run.From.X) * at), (int)Math.Round(run.From.Y + (run.To.Y - run.From.Y) * at)));
        }

        // easeIn / easeOut 用幂函数近似系统那两条贝塞尔（差不到 2%）
        var t = Math.Clamp(seconds / Math.Max(run.AlphaSeconds, 0.001), 0, 1);
        var faded = run.AlphaSpring is { } spring ? SpringEase.At(spring, seconds)
            : run.AlphaTo > run.AlphaFrom ? 1 - Math.Pow(1 - t, 1.7) : Math.Pow(t, 1.7);
        SetAlpha(run.AlphaFrom + (run.AlphaTo - run.AlphaFrom) * Math.Clamp(faded, 0, 1));
    }

    private void SetAlpha(double alpha)
    {
        _alpha = alpha;
        if (!_layered)
        {
            if (alpha >= 1)
            {
                return;
            }

            _layered = true;
            SetWindowLong(_hwnd, -20 /* GWL_EXSTYLE */, GetWindowLong(_hwnd, -20) | 0x00080000 /* WS_EX_LAYERED */);
        }

        SetLayeredWindowAttributes(_hwnd, 0, (byte)Math.Round(alpha * 255), 0x2 /* LWA_ALPHA */);
    }

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
}
