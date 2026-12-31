// 录屏里显示用户的输入：鼠标点按的圈、按键胶囊（照 mac Screenshot/InputOverlay.swift；期望值照 mac InputOverlayTests）。PLAN-v52 复查起是
// 真的盖在屏上的小窗口（App 工程的 Recording/InputOverlay.cs），录的人自己也看得到。这里只有纯规则：圈这一刻多大多淡、
// 胶囊里有哪几个记号、放在哪、写什么。时刻是毫秒、由调用方给；坐标是屏幕物理像素、原点左上（mac 是点、原点左下）；写着 Dip 的乘那块屏的缩放。
namespace KittyTools.Core;

/// <summary>一次点按：Button 0 左键、1 右键、2 中键、再往上是侧键；UpAt 是 0 = 还按着。</summary>
public readonly record struct ClickRing(int X, int Y, int Button, long DownAt, long UpAt);

/// <summary>圈这一刻的样子：圆盘几倍大、整个多不透明、外面那圈涟漪几倍大（0 = 没有涟漪）。</summary>
public readonly record struct RingLook(double Scale, double Alpha, double Ripple);

/// <summary>胶囊这一刻的样子：几倍大、多不透明。</summary>
public readonly record struct KeysLook(double Scale, double Alpha);

/// <summary>胶囊里的一个记号：键名，按住不放时一共几次（大于 1 时后面写「×n」）。</summary>
public readonly record struct KeyToken(string Name, int Count);

/// <summary>按键胶囊的内容（mac InputOverlay.Keys）：一次按键一个记号，停手满 <see cref="RecordingOverlay.KeysIdleMs"/> 之后的第一下从头开始。</summary>
public sealed class KeyStrip
{
    private readonly List<KeyToken> _tokens = new();

    public IReadOnlyList<KeyToken> Tokens => _tokens;

    /// <summary>这一颗胶囊是哪一刻出来的（从头开始的那一下）。</summary>
    public long ShownAt { get; private set; }

    /// <summary>最后一下按键的时刻。</summary>
    public long PressedAt { get; private set; }

    /// <summary>按了一个键；按住不放的重复（repeat）不追加，记在最后一个同名记号的次数上。</summary>
    public void Press(string name, bool repeat, long now)
    {
        if (_tokens.Count == 0 || now - PressedAt >= RecordingOverlay.KeysIdleMs)
        {
            _tokens.Clear();
            ShownAt = now;
        }

        PressedAt = now;
        if (repeat && _tokens.Count > 0 && _tokens[^1].Name == name)
        {
            _tokens[^1] = _tokens[^1] with { Count = _tokens[^1].Count + 1 };
        }
        else
        {
            _tokens.Add(new KeyToken(name, 1));
        }
    }

    /// <summary>放不下（width 量出来超过 limit）时从左边丢，至少留最后一个。</summary>
    public void Trim(double limit, Func<IReadOnlyList<KeyToken>, double> width)
    {
        while (_tokens.Count > 1 && width(_tokens) > limit)
        {
            _tokens.RemoveAt(0);
        }
    }

    public void Clear() => _tokens.Clear();
}

public static class RecordingOverlay
{
    /// <summary>圆盘直径、涟漪扩到的直径（DIP）。</summary>
    public const double RingDiameter = 44;

    public const double RippleDiameter = 72;

    /// <summary>圈至少显示这么久才收：轻点的按下和松开只隔几十毫秒，不等的话刚弹出来就没了。</summary>
    public const int RingHoldMs = 200;

    /// <summary>停手这么久胶囊淡出、内容清空。</summary>
    public const int KeysIdleMs = 1600;

    /// <summary>淡出（retract）这么久以后看不出还有。</summary>
    public const int RetractMs = 500;

    /// <summary>按键胶囊（DIP）：高、字两边的内边距、离被录区域左右至少多远、最宽多少。</summary>
    public const double KeysHeight = 46;

    public const double KeysPadding = 18;

    public const double KeysMargin = 16;

    public const double KeysMaxWidth = 640;

    private const int ReducedMs = (int)(MotionCurves.ReducedFadeSeconds * 1000);

    private static double Spring(MotionCurve curve, long milliseconds)
        => MotionCurves.SpringProgress(MotionCurves.Of(curve)!.Value, milliseconds / 1000.0);

    /// <summary>
    /// 收起来的那一段（圈、胶囊、画的线共用，mac InputOverlay.fadeOut）：到点之后 gone 毫秒还有多不透明，还没到点是 1，淡完了是 null。
    /// retract；减弱动态效果 0.2 秒 easeInOut。
    /// </summary>
    public static double? FadeOut(long gone, bool reduced)
        => gone < 0 ? 1
            : reduced ? gone < ReducedMs ? 1 - EaseInOut((double)gone / ReducedMs) : null
            : gone < RetractMs ? 1 - Spring(MotionCurve.Retract, gone) : null;

    private static double EaseInOut(double t) => ScrollPreview.CubicBezier(0.42, 0, 0.58, 1, t);

    // ---- 圈

    /// <summary>
    /// 这一圈此刻的样子；放完了交回 null。按下从 0.5 倍弹到 1（pop），按着一直在；松开后圆盘淡出、涟漪从 44 扩到 72 一起淡（retract），
    /// 按下不到 0.2 秒就松开的等满了再收。减弱动态效果：不弹不扩，松开 0.2 秒淡掉。
    /// </summary>
    public static RingLook? RingAt(ClickRing ring, long now, bool reduced)
    {
        var scale = reduced ? 1 : 0.5 + 0.5 * Spring(MotionCurve.Pop, now - ring.DownAt);
        var gone = now - Math.Max(ring.UpAt, ring.DownAt + RingHoldMs);
        if (ring.UpAt == 0 || gone < 0)
        {
            return new RingLook(scale, 1, 0);
        }

        // 涟漪扩出去和淡掉是同一根弹簧
        return FadeOut(gone, reduced) is { } alpha
            ? new RingLook(scale, alpha, reduced ? 0 : 1 + (RippleDiameter / RingDiameter - 1) * (1 - alpha))
            : null;
    }

    // ---- 胶囊

    /// <summary>
    /// 胶囊此刻的样子；淡完了交回 null。出来时淡入、从 0.9 倍弹到 1（减弱动态效果只淡入），接着按直接换字，停手满 1.6 秒淡出（retract）。
    /// </summary>
    public static KeysLook? KeysAt(long shownAt, long pressedAt, long now, bool reduced)
    {
        var gone = now - pressedAt - KeysIdleMs;
        if (gone >= 0)
        {
            return FadeOut(gone, reduced) is { } alpha ? new KeysLook(1, alpha) : null;
        }

        // 淡入 0.12 秒 easeOut，减弱动态效果 0.2 秒 easeInOut（mac showKey）
        var age = now - shownAt;
        return reduced
            ? new KeysLook(1, EaseInOut((double)age / ReducedMs))
            : new KeysLook(0.9 + 0.1 * Spring(MotionCurve.Pop, age), ScrollPreview.EaseOut(age / 1000.0 / MotionCurves.FadeInSeconds));
    }

    /// <summary>胶囊最宽多少（物理像素）：被录区域左右各留 16、也不超过 640；再窄也有一个圆那么宽。</summary>
    public static double KeysWidthLimit(PixelRect region, double scale)
        => Math.Max(KeysHeight * scale, Math.Min(region.Width - 2 * KeysMargin * scale, KeysMaxWidth * scale));

    /// <summary>
    /// 胶囊底边的 y：离被录区域底边 32；录制控制条落在被录区域里时（整屏录制、选区旁边都放不下它）放在它上面 24，屏幕上不叠着。
    /// hud 是控制条默认摆在哪——被拖到别处的不算（同 mac）。
    /// </summary>
    public static int KeysBottom(PixelRect region, PixelRect hud, double scale)
        => RecordCameraRules.Overlaps(hud, region)
            ? hud.Y - MonitorLayout.Pixels(24, scale)
            : region.Bottom - MonitorLayout.Pixels(32, scale);

    /// <summary>
    /// 胶囊的框：在被录区域里水平居中，宽不超过 <see cref="KeysWidthLimit"/>；底边在 bottom，区域太矮时往下夹进区域里（离顶至少 8），
    /// 连这也放不下就竖直居中。width、bottom 和交回的都是物理像素。
    /// </summary>
    public static PixelRect KeysFrame(double width, int bottom, PixelRect region, double scale)
    {
        var height = MonitorLayout.Pixels(KeysHeight, scale);
        var inset = MonitorLayout.Pixels(8, scale);
        var wide = (int)Math.Ceiling(Math.Min(width, KeysWidthLimit(region, scale)));
        var y = region.Y + inset > region.Bottom - inset - height
            ? region.Y + (region.Height - height) / 2
            : Math.Max(bottom - height, region.Y + inset);
        return new PixelRect(region.X + (region.Width - wide) / 2, y, wide, height);
    }

    /// <summary>胶囊里的字缩到几倍：放得下是 1，放不下缩到两边各留 8 刚好放下（很窄的选区里一个记号就比胶囊宽）。都是 DIP。</summary>
    public static double KeysTextScale(double textWidth, double barWidth)
        => Math.Min(1, Math.Max(0, barWidth - 2 * 8) / Math.Max(textWidth, 1));

    // ---- 写什么

    /// <summary>
    /// 按下一个键时胶囊上写什么（「Ctrl+Shift+S」，和快捷键页同一个写法）；null = 不显示（修饰键本身、没有名字的键）。
    /// 全部按键（默认，同 mac）：每一下都显示；只显示快捷键：带 Ctrl / Alt / Win 的组合、Esc 和 F 键才显示，打字（包括 Shift + 字母）不进画面。
    /// </summary>
    public static string? KeycapText(uint virtualKey, HotKeyModifiers modifiers, bool shortcutsOnly)
    {
        if (HotKeyRules.IsModifierKey(virtualKey) || KeyName(virtualKey) is not { } name)
        {
            return null;
        }

        var shortcut = (modifiers & ~HotKeyModifiers.Shift) != 0 || virtualKey is HotKeyRules.VkEscape or (>= HotKeyRules.VkF1 and <= HotKeyRules.VkF24);
        if (shortcutsOnly && !shortcut)
        {
            return null;
        }

        // 修饰键那一截借快捷键页的写法，只把最后的键名换成这里的
        return HotKeyRules.Format(virtualKey, modifiers)[..^HotKeyRules.KeyName(virtualKey).Length] + name;
    }

    /// <summary>方向键画箭头、小键盘写它上面的字、翻页那几颗写缩写，别的同快捷键页；没有名字的（那边写成「VK14」）交回 null。</summary>
    private static string? KeyName(uint virtualKey)
    {
        var name = virtualKey switch
        {
            HotKeyRules.VkLeft => "←",
            HotKeyRules.VkUp => "↑",
            HotKeyRules.VkRight => "→",
            HotKeyRules.VkDown => "↓",
            0x21 => "PgUp",
            0x22 => "PgDn",
            0x23 => "End",
            0x24 => "Home",
            0x2D => "Insert",
            >= 0x60 and <= 0x69 => ((char)('0' + virtualKey - 0x60)).ToString(),
            0x6A => "*",
            0x6B => "+",
            0x6D => "-",
            0x6E => ".",
            0x6F => "/",
            _ => HotKeyRules.KeyName(virtualKey),
        };
        return name.StartsWith("VK", StringComparison.Ordinal) ? null : name;
    }
}
