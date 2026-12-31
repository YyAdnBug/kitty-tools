// 识字用哪种语言的引擎（纯函数，配单测；REVIEW R357）。Windows 一种语言一个识字引擎：中文、日文、俄文这些引擎也认得拉丁字母和数字，
// 反过来不行——英文引擎碰到汉字给的是乱码（「WSL2和Docker」→「WSL2fiDocker」）或者一个字都没有。所以两种语言都装了时
// 先要非拉丁字母的那个；用户要读的那种没装，就当没装识字组件，别拿英文引擎硬认（PLAN-v2 §2 P3）。
// 随包的 PP-OCRv6（PLAN-v59）一个模型认好几种：BundledReads 说它认得哪些，两种语言都认得才用它。
namespace KittyTools.Core;

public static class OcrLanguages
{
    /// <summary>
    /// 在装着的引擎（BCP 47：en-US、zh-Hans-CN）里挑一个；null = 该提示去装 <see cref="Missing"/> 那种。
    /// first、second 是翻译的第一 / 第二语言；readsSecond：用户自己也读第二语言（系统语言列表里有它，或者界面就是中文），
    /// 这时第一语言是英文也不能拿英文引擎凑合。
    /// </summary>
    public static string? Pick(IReadOnlyList<string> available, Lang first, Lang second, bool readsSecond)
    {
        if (NeedsOwnEngine(first))
        {
            return Reader(available, first);
        }

        if (NeedsOwnEngine(second))
        {
            if (Reader(available, second) is { } both)
            {
                return both;
            }

            if (readsSecond)
            {
                return null;
            }
        }

        // 都是拉丁字母的（或者 Windows 没有它的引擎，如泰语）：对得上的先用，对不上的英文、别的也读得了字母和数字
        return Reader(available, first) ?? Reader(available, second) ?? Reader(available, Lang.En) ?? available.FirstOrDefault();
    }

    /// <summary>
    /// 随包的模型认不认得这种语言：字表里有它的全部字母才算（单测拿字表核）。韩文、西里尔、阿拉伯、希伯来、泰文、天城文没有，
    /// 越南语缺带两个附加符号的，希腊语缺带重音的。
    /// </summary>
    public static bool BundledReads(Lang lang)
        => lang is not (Lang.Ko or Lang.Ru or Lang.Uk or Lang.Ar or Lang.He or Lang.Th or Lang.Hi or Lang.Vi or Lang.El);

    /// <summary>没装识字组件时，提示里叫用户装哪种。</summary>
    public static Lang Missing(Lang first, Lang second) => !NeedsOwnEngine(first) && NeedsOwnEngine(second) ? second : first;

    /// <summary>不是拉丁字母、Windows 又有它的识字组件：只有它自己的引擎读得了。泰语、印地语、希伯来语、乌克兰语 Windows 没有，不能叫人去装。</summary>
    private static bool NeedsOwnEngine(Lang lang)
        => lang is Lang.ZhHans or Lang.ZhHant or Lang.Ja or Lang.Ko or Lang.Ru or Lang.Ar or Lang.El;

    /// <summary>读得了这种语言的引擎；中文简繁先要对得上的，没有就用另一种（认得出大半，比英文引擎强）。</summary>
    private static string? Reader(IReadOnlyList<string> available, Lang lang)
        => available.FirstOrDefault(tag => NewInstallDefaults.SystemLanguage(tag) == lang)
            ?? (IsChinese(lang) ? available.FirstOrDefault(tag => NewInstallDefaults.SystemLanguage(tag) is { } other && IsChinese(other)) : null);

    public static bool IsChinese(Lang lang) => lang is Lang.ZhHans or Lang.ZhHant;
}
