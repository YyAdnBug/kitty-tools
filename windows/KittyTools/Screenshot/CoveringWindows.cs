// 长截图时压在选区上的自家浮层先藏起来，拍完放回（mac AppDelegate+Screenshot.scrollCapture 开头那几行）：Windows 按选区抓屏，置顶的窗口
// 会一帧帧印进长图（mac 的长截图滤掉了本 App），滚轮和自动滚动也被它们吃掉。浮动便签、固定着的剪贴板面板和翻译浮窗用这一份；
// 钉图（PinHost）、那叠便签（NoteDeck）藏和放看它们自己的状态，各有一份。
using Microsoft.UI.Xaml;

namespace KittyTools;

internal static class CoveringWindows
{
    /// <summary>让开的那几扇，和「现在还该露着吗」（这中间关掉、收起了的不放回）。</summary>
    private static readonly List<(Window Window, Func<bool> Showing)> Aside = new();

    /// <summary>露着、又和选区（物理像素、全局坐标）相交。</summary>
    public static bool Covers(Window window, PixelBounds rect)
    {
        var position = window.AppWindow.Position;
        var size = window.AppWindow.Size;
        return window.AppWindow.IsVisible && position.X < rect.Right && rect.Left < position.X + size.Width &&
               position.Y < rect.Bottom && rect.Top < position.Y + size.Height;
    }

    /// <summary>压着选区就藏起来；showing：放回的那一刻它还该不该露着。窗口的状态不动，正在做的事（翻译）照常做完。</summary>
    public static void StepAside(Window window, PixelBounds rect, Func<bool> showing)
    {
        if (Covers(window, rect))
        {
            window.AppWindow.Hide();
            Aside.Add((window, showing));
        }
    }

    /// <summary>让开的放回原处，不拿键盘。</summary>
    public static void StepBack()
    {
        foreach (var (window, showing) in Aside)
        {
            if (showing())
            {
                window.AppWindow.Show(activateWindow: false);
            }
        }

        Aside.Clear();
    }
}
