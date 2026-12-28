// 增量翻译（PLAN-v60 §1，2026-12-28 用户「全部按推荐」）的纯规则：浮窗里点亮「增量翻译」后，再划词、复制、截图带来的新文字
// 另起一段接在原文后面，每家服务只翻还没翻的那一截、接在自己那张卡后面。单测 TranslateAppendTests。
// 一张卡记两样：Settled（翻好的译文）和 Covered（翻到原文的第几个字）；还没翻的就是原文从 Covered 往后的那一截——
// 翻着的时候又接上来几段，翻完手头这一截再把剩下的一起翻；某一截没翻成，前面翻好的留着，重试只从断的地方接着翻。
// ponytail: 新的一截单独翻，前面几段的上下文不带给服务（省额度、快）；要前后用词一致按 Ctrl+R 整篇重翻。
using System.Text;

namespace KittyTools.Core;

/// <summary>增量翻译开着时，新带来的一段怎么办。</summary>
public enum AppendStep
{
    /// <summary>接上，只翻新的。</summary>
    Append,

    /// <summary>接上，但整篇重新翻：原文框还空着（这是第一段）、原文改过还没翻、或者前面那次是查词 / 讲解（出的不是译文）。</summary>
    Restart,

    /// <summary>就是刚接上的那一段（同一段连着划了两次）：不再接。</summary>
    Repeat,

    /// <summary>接上就超过一次能翻的上限了：不接，前面的不动。</summary>
    TooLong,
}

public static class TranslateAppend
{
    /// <summary>段和段之间空一行（同识字的分段）。</summary>
    public const string Separator = "\n\n";

    /// <summary>两段接起来；哪边空着就是另一边。</summary>
    public static string Join(string head, string tail)
        => head.Length == 0 ? tail : tail.Length == 0 ? head : head + Separator + tail;

    /// <summary>换行统一成 \n（原文框给的是 \r，划词来的是 \r\n）、去首尾空白：比较、接起来都按它。</summary>
    private static string Clean(string text) => text.ReplaceLineEndings("\n").Trim();

    /// <summary>接上以后的原文。</summary>
    public static string Source(string source, string piece) => Join(Clean(source), Clean(piece));

    /// <summary>原文的最后一段就是它。</summary>
    public static bool Repeats(string source, string piece)
    {
        var added = Clean(piece);
        var text = Clean(source);
        return added.Length > 0 && (text == added || text.EndsWith(Separator + added, StringComparison.Ordinal));
    }

    /// <param name="translated">最近一次翻译的原文（没翻过是 null）。</param>
    /// <param name="continues">前面那次翻的能接着用：不是查词、讲解，也不是「原文太长」这类没翻的。</param>
    public static AppendStep Plan(string source, string piece, string? translated, bool continues, int maxBytes)
    {
        if (Repeats(source, piece))
        {
            return AppendStep.Repeat;
        }

        if (Clean(source).Length == 0)
        {
            return AppendStep.Restart;
        }

        if (Encoding.UTF8.GetByteCount(Source(source, piece)) > maxBytes)
        {
            return AppendStep.TooLong;
        }

        return continues && !TranslateSession.IsEdited(source, translated) ? AppendStep.Append : AppendStep.Restart;
    }

    /// <summary>还没翻的那一截（covered：翻到第几个字）；都翻完了是空串。段间的空行不算进去。</summary>
    public static string Pending(string text, int covered) => text[Math.Clamp(covered, 0, text.Length)..].Trim('\n');

    /// <summary>
    /// 点「重试 / 重新翻译」时从头翻还是从断的地方接着翻：翻完了的（要一份新的）从头，没翻完的（出错、中断、还在翻）接着，前面翻好的不动。
    /// </summary>
    public static bool RetriesWhole(string text, int covered) => covered >= text.Length;
}
