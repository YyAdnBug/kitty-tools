// 划词借剪贴板时另外要的几样（PLAN-v70 §8，复查 v62-review-clip 第 4 条、v62-review-trans 第 1 条）。
// 账（Lent）、备份、写回去都在 ClipboardFormats.cs，这里只读、只补「没用上」和「晚到了」两种收尾。
using KittyTools.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal static unsafe partial class ClipboardFormats
{
    /// <summary>剪贴板里眼下还是上一次借去写的那一份（展开的片段），没放回：要在 <see cref="CaptureSnapshot"/> 之前问，它一问账就拿走了。</summary>
    public static bool Lending => Lent.Held(PInvoke.GetClipboardSequenceNumber()) is not null;

    /// <summary>备份了、剪贴板却一动没动（没选中）：不用放回，也不再算借着。</summary>
    public static void EndBorrow() => _borrowedAt = null;

    /// <summary>借的那一下晚到了（from：它来之前的序号，那时剪贴板里是用户的）：重新算借着，马上就 <see cref="RestoreSnapshot"/>。</summary>
    public static void ResumeBorrow(uint from)
    {
        _borrowFrom = from;
        _borrowedAt = Environment.TickCount64;
    }

    /// <summary>
    /// 剪贴板眼下这一份是不是 <paramref name="window"/> 那个程序写的（写入方是它的子进程也算；拿不到写入方时当是）。
    /// ponytail: 商店应用的窗口归 ApplicationFrameHost、写剪贴板的是应用自己的进程，对不上，当成不是。
    /// </summary>
    public static bool WrittenBy(HWND window)
        => Foreground.PidOf(window) is var pid && pid != 0 &&
           (Foreground.PidOf(PInvoke.GetClipboardOwner()) == pid || Source(window).Pid == pid);
}
