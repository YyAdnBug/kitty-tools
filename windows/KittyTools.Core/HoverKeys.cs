// 指针停在卡片 / 钉图上时临时接键盘的条件（mac Screenshot/HoverKeyPanel.swift 的 takesKeyboard，第五轮体检 A3；
// 晾衣绳、角落缩略图、钉图三处共用）：调用方允许、指针下面就是这扇窗口（没被别的窗口盖着）、最近 1 秒没按过键
// （人正在别处打字时不拿——只看按键，鼠标移动不算）、键盘不在本程序自己的别的窗口里（设置、剪贴板面板里正在打字）。
namespace KittyTools.Core;

public static class HoverKeys
{
    /// <summary>指针停多久才拿（毫秒，mac dwell 0.4 s）</summary>
    public const int DwellMs = 400;

    /// <summary>最近这么久里按过键就不拿（毫秒，mac quiet 1 s）</summary>
    public const int QuietMs = 1000;

    public static bool Takes(bool allowed, bool underPointer, long msSinceKey, bool keyboardInOwnWindow)
        => allowed && underPointer && msSinceKey >= QuietMs && !keyboardInOwnWindow;
}
