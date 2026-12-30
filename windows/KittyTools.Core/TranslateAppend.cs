// 增量翻译（PLAN-v60 §1；2026-12-30 用户改定：接上以后整篇重翻，译文才看得到前后文）的纯规则：浮窗里点亮「增量翻译」后，
// 再划词、复制、截图带来的新文字另起一段接在原文后面，每家服务把接长了的整篇原文重新翻一遍。单测 TranslateAppendTests。
// 0.7.2 / 0.7.3 是只翻新的那一段、接在旧译文后面：省额度，但那一段看不到上文，代词、术语、半句话都会翻错。
// ponytail: 整篇比服务单次输出上限还长时照旧由 LongText 切开分别翻，切开的两半互相看不到；要补得给后一半带上前文。
using System.Text;

namespace KittyTools.Core;

/// <summary>增量翻译开着时，新带来的一段怎么办。</summary>
public enum AppendStep
{
    /// <summary>接上，整篇重新翻。</summary>
    Append,

    /// <summary>就是刚接上的那一段（同一段连着划了两次）：不再接。</summary>
    Repeat,

    /// <summary>接上就超过一次能翻的上限了：不接，前面的不动。</summary>
    TooLong,
}

public static class TranslateAppend
{
    /// <summary>段和段之间空一行（同识字的分段）。</summary>
    public const string Separator = "\n\n";

    /// <summary>换行统一成 \n（原文框给的是 \r，划词来的是 \r\n）、去首尾空白：比较、接起来都按它。</summary>
    private static string Clean(string text) => text.ReplaceLineEndings("\n").Trim();

    /// <summary>接上以后的原文；哪边空着就是另一边。</summary>
    public static string Source(string source, string piece)
    {
        var (head, tail) = (Clean(source), Clean(piece));
        return head.Length == 0 ? tail : tail.Length == 0 ? head : head + Separator + tail;
    }

    /// <summary>原文的最后一段就是它。</summary>
    public static bool Repeats(string source, string piece)
    {
        var added = Clean(piece);
        var text = Clean(source);
        return added.Length > 0 && (text == added || text.EndsWith(Separator + added, StringComparison.Ordinal));
    }

    /// <summary>接不接。原文框还空着时总是接：这一段自己就太长的，由开会话那边说「原文太长」。</summary>
    public static AppendStep Plan(string source, string piece, int maxBytes)
        => Repeats(source, piece) ? AppendStep.Repeat
            : Clean(source).Length > 0 && Encoding.UTF8.GetByteCount(Source(source, piece)) > maxBytes ? AppendStep.TooLong
            : AppendStep.Append;

    /// <summary>
    /// 整篇重翻的时候卡片上摆什么：新译文还没有上一次的长就先摆着上一次的，出到一样长了再换过去。不然每接一段，
    /// 卡片都空一下、从头再长出来一遍；前面几段的译文多半差不多，换过去看着就是接着往下出。翻完时一律换成新的，不走这里。
    /// </summary>
    public static string Shown(string earlier, string latest) => latest.Length < earlier.Length ? earlier : latest;
}
