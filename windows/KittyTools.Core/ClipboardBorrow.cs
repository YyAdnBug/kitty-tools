// 借剪贴板用一下再放回的账（照 mac Shell/Paster.swift borrow / restoreLater / returnBorrowed，0.12.1；纯状态，配单测 ClipboardBorrowTests）：
// 打关键词展开片段、划词取字的 Ctrl+C 兜底都要借。序号是 GetClipboardSequenceNumber，内容怎么存、怎么写回去归 App 的 ClipboardFormats。
// - 上一次借的还没放回、剪贴板里还是我们写的那一份时又借：拿到的是头一次存下的那份，不把自己写的当成用户的
// - 到点（1 秒后）才放回；这期间别人写过就不放回，又借了一次就作废上一次的等待
namespace KittyTools.Core;

public sealed class ClipboardBorrow<T>
    where T : class
{
    /// <summary>写完多久放回：目标程序要来得及把剪贴板里的读走（mac Paster.restoreDelay）。</summary>
    public const int RestoreDelayMs = 1000;

    private (T Original, uint Written)? _lent;
    private int _round;

    /// <summary>还没放回、剪贴板（序号 <paramref name="sequence"/>）还是我们写的那一份：头一次存下的原样；别的时候 null。</summary>
    public T? Held(uint sequence) => _lent is { } lent && lent.Written == sequence ? lent.Original : null;

    /// <summary>写好了，等着放回：original 是借之前的原样，written 是写完那一刻的序号。返回这一轮的号，到点拿它来问 <see cref="IsCurrent"/>。</summary>
    public int Lend(T original, uint written)
    {
        _lent = (original, written);
        return ++_round;
    }

    /// <summary>到点了，这一轮还算不算数：又有人来借、已经放回了就不算。</summary>
    public bool IsCurrent(int round) => round == _round;

    /// <summary>要放回了（到点、退出、粘贴队列要核对剪贴板、又有人来借）：该放回的那一份；没借着、别人写过了是 null。拿走就不再欠着。</summary>
    public T? Take(uint sequence)
    {
        var held = Held(sequence);
        _lent = null;
        _round++;
        return held;
    }
}
