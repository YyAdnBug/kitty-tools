// 剪贴板的粘贴队列（PLAN-v40 R201，照 mac Clipboard/PasteQueue.swift，b6e5cc9a 第七轮体检 N9）：剪贴板面板里多选几条、Ctrl+K「排成队列」，
// 之后在别的程序里每按一次 Ctrl+V 粘下一条。这里是纯状态（剪贴板里现在是第几条、前进、什么时候停）和「这一下算不算一次粘贴」，配单测 PlanV40Tests
// （期望值照 mac PasteQueueTests）；写剪贴板、顶部提示、托盘、听键盘在 App 的 Clipboard/PasteQueueHost.cs。
// - 剪贴板里一直是「下一次 Ctrl+V 会粘的那一条」：开始时写第一条；认出一次粘贴（Paste）等目标程序读完（ReadDelayMs）再 Settle 换下一条；
//   最后一条粘完就结束，剪贴板留着最后一条（不清空）
// - 剪贴板被别人换了（序号对不上 Written：用户自己复制了别的）就停，不拿下一条把用户刚复制的冲掉；Kitty 自己借了剪贴板又原样放回的
//   （划词取字、片段展开：ClipboardFormats.Restored）不算，认放回后的那个序号（Adopt）
using System.Globalization;

namespace KittyTools.Core;

public enum PasteQueueStep
{
    /// <summary>换上了下一条（Index 已经往后挪）：把它写进剪贴板。</summary>
    Next,

    /// <summary>刚粘的是最后一条：结束，剪贴板留着它。</summary>
    Finished,

    /// <summary>剪贴板被别人换了：停。</summary>
    Interrupted,
}

public sealed class PasteQueue
{
    /// <summary>
    /// 认出 Ctrl+V 之后等多久再换下一条：目标程序收到 Ctrl+V 才去读剪贴板，换早了它读到的是下一条。
    /// ponytail: 照 mac 取 300 ms（片段展开借剪贴板的经验）；这 300 ms 里再按的 Ctrl+V 粘的还是这一条（不算第二次）。真有程序读得更慢再加长。
    /// </summary>
    public const int ReadDelayMs = 300;

    public PasteQueue(int count, uint written)
    {
        Count = count;
        Written = written;
    }

    public int Count { get; }

    /// <summary>剪贴板里现在是第几条（从 0 数）。</summary>
    public int Index { get; private set; }

    /// <summary>写进剪贴板之后的序号（GetClipboardSequenceNumber）：之后剪贴板变了、又不是我们写的，就是别人换了。</summary>
    public uint Written { get; set; }

    /// <summary>认出了一次粘贴、正等目标程序读完：这期间再来的 Ctrl+V 不算。</summary>
    public bool IsSettling { get; private set; }

    /// <summary>「2 / 5」（剪贴板里是第几条 / 一共几条）：提示、托盘的悬停提示里写。</summary>
    public string Position => $"{Index + 1} / {Count}";

    /// <summary>还剩几条没粘（含剪贴板里这一条）。</summary>
    public int Remaining => Count - Index;

    /// <summary>粘出去了一次：要等目标程序读完就 true；已经在等的 false（连着按的第二下粘的还是这一条，不往后挪两条）。</summary>
    public bool Paste()
    {
        if (IsSettling)
        {
            return false;
        }

        IsSettling = true;
        return true;
    }

    /// <summary>等完了（sequence：剪贴板此刻的序号）：还是我们写的那一份就往后挪一条；没有下一条了是 Finished；被别人换了是 Interrupted。</summary>
    public PasteQueueStep Settle(uint sequence)
    {
        IsSettling = false;
        if (sequence != Written)
        {
            return PasteQueueStep.Interrupted;
        }

        if (Index + 1 >= Count)
        {
            return PasteQueueStep.Finished;
        }

        Index++;
        return PasteQueueStep.Next;
    }

    /// <summary>
    /// 提示第二行写的这一条的摘要（mac Island.excerpt）：去掉两头空白，第一行的前 24 个字（按字素数，emoji、组合字符不切开），后面还有就加「…」。
    /// </summary>
    public static string Excerpt(string text)
    {
        var trimmed = text.Trim();
        var end = trimmed.IndexOfAny(new[] { '\n', '\r', '\u2028', '\u2029', '\u0085' });
        var head = end < 0 ? trimmed : trimmed[..end];
        var info = new StringInfo(head);
        if (info.LengthInTextElements > 24)
        {
            head = info.SubstringByTextElements(0, 24);
        }

        return head.Length < trimmed.Length ? head + "…" : head;
    }

    /// <summary>Kitty 借过剪贴板又原样放回（restored：借之前是我们写的这一份、放回成了 sequence）：还是这一条，认放回后的那个。</summary>
    public void Adopt((uint From, uint To)? restored, uint sequence)
    {
        if (restored is { } pair && pair.From == Written && pair.To == sequence)
        {
            Written = sequence;
        }
    }
}

/// <summary>
/// 这一下是不是要算进粘贴队列的粘贴（mac KeywordTap.isPaste）：真键盘（Raw Input，程序自己发的键早滤掉了）的 Ctrl+V——带 Shift 的
/// 「粘贴为纯文本」也算，带 Alt（AltGr）、Win 的不算——和 Shift+Insert；按住不放的连发不算；和「粘贴下一条」绑的组合一样的不算
/// （它是全局热键、到不了目标程序，热键那边自己发 Ctrl+V）。收键的是不是我们自己的窗口由 App 看。
/// 修饰键按没按着照这一路按下 / 松开自己记（mac 用事件自带的修饰键；事后再问系统，界面线程忙、Ctrl 松得快时会读成没按）。
/// ponytail: 松开那一下要是没收到（切到安全桌面、锁屏时按着），那个修饰键会一直当成按着，直到再按一次；队列每次开始都换一个新的。
/// </summary>
public sealed class PasteKeys
{
    private const uint V = 0x56;
    private const uint Insert = 0x2D;

    private readonly HashSet<uint> _down = new();

    /// <summary>「粘贴下一条」绑的组合（键、修饰键）；null = 没设。</summary>
    public (uint Key, HotKeyModifiers Modifiers)? Ignored { get; set; }

    /// <summary>喂一下真键盘的按下 / 松开；是一次粘贴就 true。</summary>
    public bool Key(uint key, bool up)
    {
        if (up)
        {
            _down.Remove(key);
            return false;
        }

        // 按住不放：Raw Input 每一下连发都是一次按下（修饰键的连发也在这里滤掉）
        if (!_down.Add(key) || key is not (V or Insert))
        {
            return false;
        }

        var modifiers = Held();
        if (Ignored is { } ignored && ignored.Key == key && ignored.Modifiers == modifiers)
        {
            return false;
        }

        return key == V
            ? modifiers.HasFlag(HotKeyModifiers.Control) && !modifiers.HasFlag(HotKeyModifiers.Alt) && !modifiers.HasFlag(HotKeyModifiers.Win)
            : modifiers == HotKeyModifiers.Shift;
    }

    /// <summary>此刻按着的修饰键（左右各自的码也认）。</summary>
    private HotKeyModifiers Held()
    {
        var held = HotKeyModifiers.None;
        foreach (var key in _down)
        {
            held |= key switch
            {
                0x11 or 0xA2 or 0xA3 => HotKeyModifiers.Control,
                0x10 or 0xA0 or 0xA1 => HotKeyModifiers.Shift,
                0x12 or 0xA4 or 0xA5 => HotKeyModifiers.Alt,
                0x5B or 0x5C => HotKeyModifiers.Win,
                _ => HotKeyModifiers.None,
            };
        }

        return held;
    }
}
