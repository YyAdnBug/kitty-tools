// 截图翻译盖回时每段往哪翻、哪几段合成一个请求（PLAN-v29 T2，照 mac AppDelegate+ShotText.swift 的 overlayRequests / overlayBatches /
// splitBatch，576b28a7，PR #69 拍板第 4、5 条；纯函数配单测）。请求怎么发、同时几个在 App 的 ScreenshotTranslator。
// - 方向按段定：目标自动时不是第一语言的段译成第一语言、第一语言的段留原文，整张都是第一语言照旧译第二语言；浮窗顶上固定了目标的，
//   已经是那种语言的段留原文、别的译成它（源语言也固定了就一段不跳）。都经 Langs.Resolve。原来整张原文只定一次方向，英文界面里夹几个
//   汉字会整张翻成英文。纯符号、纯数字不发请求；只有网址、邮箱、@账号的同样不发，夹在句子里的不拿去定语言（PLAN-v64，OverlayKeptText）。
// - 合批：同方向、相邻的段按行拼成一个请求，每批不超过 6 段 / 1500 字节；交回的行数对不上（SplitBatch 交 null）调用方就在这一批里逐段补。
using System.Text;

namespace KittyTools.Core;

public static class OverlayRequests
{
    /// <summary>
    /// 一批最多几段、原文最多多少字节。ponytail: 1500 字节是照智谱 max_tokens 1024 留的（中文译文大约是原文字节数一半个 token）；
    /// 服务按行翻对不上（大模型把两行并成一行）时整批改成逐段，费一倍请求。
    /// </summary>
    public const int BatchSegments = 6;

    public const int BatchBytes = 1500;

    /// <summary>
    /// 每段的方向；null = 这段不翻（纯符号、纯数字，只有网址、邮箱、@账号，本来就是目标语言的）。source / target 是浮窗顶上的源 / 目标（null = 自动）；
    /// latin：拉丁字母的原文交给系统的语言识别（App 里是 LanguageRecognizer.Recognize，同浮窗）。
    /// </summary>
    public static List<LangPlan?> Plan(
        IReadOnlyList<string> texts, Lang? source, Lang? target, Lang first, Lang second, Func<string, string?>? latin = null)
    {
        var preferring = new[] { first, second };
        var detected = texts
            .Select(text =>
            {
                // 一长串网址会把中文句子认成英文：先把要原样留着的去掉
                var pieces = OverlayKeptText.Pieces(text);
                var prose = string.Join(" ", pieces.Where(piece => !piece.IsKept).Select(piece => piece.Text));
                var hasWords = pieces.Any(piece => piece.IsKept) ? prose.Any(char.IsLetter) : ScreenshotOverlay.HasTranslatableContent(text);
                return hasWords ? Langs.Detect(prose, preferring, latin) : null;
            })
            .ToList();
        var allFirst = detected.All(lang => lang is not { } found || found.SameLanguage(first));
        var plans = new List<LangPlan?>(detected.Count);
        foreach (var lang in detected)
        {
            var skip = lang is not { } found ||
                       (target is { } fixedTarget ? source is null && found.SameLanguage(fixedTarget) : !allFirst && found.SameLanguage(first));
            plans.Add(skip ? null : Langs.Resolve(source, target, lang, first, second));
        }

        return plans;
    }

    /// <summary>要翻的段按原来的顺序分批（下标）：同方向、相邻，每批不超过 BatchSegments 段 / BatchBytes 字节。</summary>
    public static List<List<int>> Batches(IReadOnlyList<string> texts, IReadOnlyList<LangPlan?> plans)
    {
        var batches = new List<List<int>>();
        var bytes = 0;
        for (var index = 0; index < plans.Count; index++)
        {
            if (plans[index] is not { } plan)
            {
                continue;
            }

            var size = Encoding.UTF8.GetByteCount(texts[index]);
            if (batches.Count > 0 && plans[batches[^1][0]] is { } head && head.From == plan.From && head.To == plan.To &&
                batches[^1].Count < BatchSegments && bytes + size <= BatchBytes)
            {
                batches[^1].Add(index);
                bytes += size;
            }
            else
            {
                batches.Add(new List<int> { index });
                bytes = size;
            }
        }

        return batches;
    }

    /// <summary>合批的译文按行分回去：去掉空行和首尾空白后正好 count 行才算对得上，不然 null。</summary>
    public static List<string>? SplitBatch(string text, int count)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        return lines.Count == count ? lines : null;
    }
    /// <summary>流出到一半时已经出完的几行（最后一行可能还没完，不算）；比段数还多就是对不上，一行都不算（mac finishedLines）。</summary>
    public static List<string> FinishedLines(string text, int count)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n').SkipLast(1).Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        return lines.Count <= count ? lines : new List<string>();
    }

    /// <summary>按什么顺序试服务：截图页里选过的那家在前，它没翻成时别的照列表接着试；停用了、删掉了就当没选过（mac overlayServices）。</summary>
    public static List<T> Preferred<T>(IReadOnlyList<T> ordered, Func<T, string> id, string? preferred)
        => ordered.Where(item => id(item) == preferred).Concat(ordered.Where(item => id(item) != preferred)).ToList();
}
