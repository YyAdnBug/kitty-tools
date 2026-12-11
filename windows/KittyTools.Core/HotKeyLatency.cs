// 快捷键叫出翻译浮窗慢了记一条日志（PLAN-v41 R212，mac 19c17aa2 latencyNote，issue #81；纯函数配单测）：按下到露出超过 150 ms 才记，
// 分三段写——按下到本程序处理到这条快捷键（系统把按键交过来、UI 线程空出来）、其中取词（划词的 UIA / Ctrl+C）、处理到露出（建浮窗、排版）。
// 只有毫秒数，不带字（日志红线）。
namespace KittyTools.Core;

/// <summary>一次全局快捷键的两个时刻（Environment.TickCount64 的毫秒）：按下（WM_HOTKEY 的消息时间）和本程序处理到它。</summary>
public readonly record struct HotKeyPress(long PressedMs, long FiredMs);

public static class HotKeyLatency
{
    /// <summary>按下到露出慢于这么久才记。</summary>
    public const long SlowMs = 150;

    /// <summary>要记的那句；不慢是 null。shownMs 是露出的时刻（同一个钟）。</summary>
    public static string? Note(HotKeyPress press, long? readingMs, long shownMs)
    {
        var total = shownMs - press.PressedMs;
        if (total < SlowMs)
        {
            return null;
        }

        var reading = readingMs is { } ms ? $" reading={ms}ms" : string.Empty;
        return $"total={total}ms key-to-handler={press.FiredMs - press.PressedMs}ms{reading} handler-to-shown={shownMs - press.FiredMs}ms";
    }
}
