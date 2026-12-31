// 托盘图标的两种动（PLAN-v74，照 mac StatusItem.setWorking / pop）：长任务期间呼吸（1 ↔ 0.45，一程 0.6 s，做完停），主动做完一件事弹一下。
// 托盘图标只能整张换（NIM_MODIFY），没有自己的图层：先把几帧画好，再在后台线程上一帧一帧换过去（资源管理器忙的时候不卡界面线程）。
// - 弹一下：mac 从 1.2 倍弹回；托盘那一格画不到外面去，这里从 0.8 倍弹回原大，时长、曲线同（pop）。
// - 系统关了动画效果时两样都不动（mac 同）。
using KittyTools.Core;
using Windows.Win32;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

internal static partial class Tray
{
    /// <summary>呼吸半程几帧、一帧多久：0.6 s 一程。每一帧都是一次跨进程调用，10 帧一秒够看出是在一明一暗。</summary>
    private const int BreatheSteps = 6;
    private const int BreatheFrameMs = 100;
    private const int PopFrameMs = 25;

    /// <summary>换图标和「这一段动画还算不算数」一起锁：动画停下、换了样子之后，后台那一头不能再把旧帧换上来。</summary>
    private static readonly Lock MotionGate = new();
    private static int _motion;
    private static bool _working;

    /// <summary>长任务开始 / 结束（顶部轻提示是「进行中」那一种时）。</summary>
    public static void Working(bool working)
    {
        if (working != _working)
        {
            _working = working;
            Breathe();
        }
    }

    /// <summary>做完一件事：弹一下。在呼吸时不弹（它马上会停，停下来那一次会弹）。</summary>
    public static void Pop()
    {
        if (_working)
        {
            return;
        }

        var spring = MotionCurves.Of(MotionCurve.Pop)!.Value;
        var count = (int)(spring.SettleSeconds * 1000 / PopFrameMs);
        Play(Enumerable.Range(0, count).Select(step => (SpringEase.Lerp(0.8, 1, spring, step * PopFrameMs / 1000.0), 1.0)), PopFrameMs, loops: false);
    }

    /// <summary>照 _working 开始呼吸 / 停下来；样子换了（角标、深浅）时 Refresh 也走这里，用新样子重画那几帧。</summary>
    private static void Breathe()
    {
        if (!_working)
        {
            Settle();
            return;
        }

        // 一来回：亮 → 暗 → 亮，缓入缓出
        Play(
            Enumerable.Range(0, BreatheSteps * 2).Select(step => (1.0, 1 - (0.55 * (1 - Math.Cos(Math.PI * step / BreatheSteps)) / 2))),
            BreatheFrameMs, loops: true);
    }

    /// <summary>停下来，换回平时那一张。</summary>
    private static void Settle()
    {
        lock (MotionGate)
        {
            _motion++;
            SetIcon(_icon);
        }
    }

    private static void Play(IEnumerable<(double Scale, double Opacity)> steps, int frameMs, bool loops)
    {
        if (!_added || Motion.Reduced || PixelsOf(_look) is not { } pixels)
        {
            return;
        }

        var frames = steps.Select(step => (HICON)MenuBitmaps.TrayFrame(pixels, step.Scale, step.Opacity)).Where(icon => icon != default).ToArray();
        int run;
        lock (MotionGate)
        {
            run = ++_motion;
        }

        _ = Task.Run(async () =>
        {
            for (var index = 0; index < frames.Length; index = loops ? (index + 1) % frames.Length : index + 1)
            {
                if (!Show(run, frames[index]))
                {
                    break;
                }

                await Task.Delay(frameMs);
            }

            // 自己走完的（没被别的顶掉）换回平时那一张，再放掉这几帧
            ShowResting(run);
            Release(frames);
        });
    }

    private static bool Show(int run, HICON icon)
    {
        lock (MotionGate)
        {
            return run == _motion && SetIcon(icon);
        }
    }

    private static void ShowResting(int run)
    {
        lock (MotionGate)
        {
            if (run == _motion)
            {
                SetIcon(_icon);
            }
        }
    }

    private static void Release(HICON[] frames)
    {
        foreach (var icon in frames)
        {
            PInvoke.DestroyIcon(icon);
        }
    }

    private static unsafe bool SetIcon(HICON icon)
    {
        if (!_added)
        {
            return false;
        }

        var data = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = HiddenWindow.Hwnd,
            uID = TrayIconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON,
            hIcon = icon,
        };
        return PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, in data);
    }
}
