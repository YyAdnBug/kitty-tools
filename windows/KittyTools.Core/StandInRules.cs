// 面板淡入淡出的那张屏幕照片能照多大（Shell/PanelStandIn，PLAN-v74 §8）。照片照不到「不进截图」的窗口（截图卡片、录制控制条，还有别的程序自己
// 设了的，比如密码管理器）：把照片盖在它们上面，它们会整块没了、淡完再出来。照片只压在面板上面一层，比面板高的窗口照样露着；这里管的是
// 面板下面的那些。
namespace KittyTools.Core;

/// <summary>面板下面的一扇窗口：看得见的框；Unseen：照片里没有它（或者是黑的）；Solid：不透明，后面的看不见。</summary>
public readonly record struct StandInWindow(PixelRect Rect, bool Unseen, bool Solid);

public enum StandInReach
{
    /// <summary>不盖：面板当场出来。</summary>
    None,

    /// <summary>只照面板的框，不带四周放阴影的那一圈。</summary>
    Frame,

    /// <summary>连那一圈一起照。</summary>
    Ring,
}

public static class StandInRules
{
    /// <summary>
    /// below：面板下面的窗口，从上到下（只数到够用为止）。entering：面板正要出来，照的是它背后；收起时框里照的就是面板自己，下面有什么都不碍事。
    /// </summary>
    public static StandInReach Reach(IEnumerable<StandInWindow> below, PixelRect frame, PixelRect ring, bool entering)
    {
        var reach = StandInReach.Ring;
        foreach (var window in below)
        {
            if (window.Unseen)
            {
                if (entering && Meets(window.Rect, frame))
                {
                    return StandInReach.None;
                }

                if (Meets(window.Rect, ring))
                {
                    reach = StandInReach.Frame;
                }
            }

            if (window.Solid && Covers(window.Rect, ring))
            {
                // 再往下的都被它挡着，本来就看不见
                break;
            }
        }

        return reach;
    }

    private static bool Meets(PixelRect a, PixelRect b) => !a.IsEmpty && a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static bool Covers(PixelRect outer, PixelRect inner)
        => outer.X <= inner.X && outer.Y <= inner.Y && outer.Right >= inner.Right && outer.Bottom >= inner.Bottom;
}
