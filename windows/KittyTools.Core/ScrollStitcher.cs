// 长截图的拼接（第三版 §7，纯函数 + 单测）。PLAN-v29 S1（mac issue #57「长截图一直对不上」）起，找位移整个换成 mac 最终版
// Screenshot/ScrollStitcher.swift 的逐函数搬运（273253f0 分段投票、00b7b6c2 相似消息的复核；Find = mac add() 里判断的那一半）：
// - Rows（mac match）：逐行哈希（右边滚动条那一条不比，ScrollFrame.Compared），新帧每一行去上一帧里找一模一样的行，按行号差投票。
//   纯色行、在帧里出现超过 8 次的行（空白、竖线边框）、原地没变的行（吸顶栏、页脚）不投票；最高票要是第二名（离开 2 行以外的）的两倍。
// - Stripes（mac stripeMatch）：整行对不上时按 128 像素一段各自投票（规矩同上）。选区里只要有一条不跟着滚、又有内容的竖条——
//   聊天窗口的会话列表、导航窗格、冻结的表格列、多框进去的一截桌面——整行就一行都对不上；不动的段原地没变不投票。
//   算比例时去掉在这个位移下整条几乎没票的段（Living）。
// - Verify（mac verify）：票数接近时（一条条长得一样的聊天消息，错开整数条的位移票差不多）挑出候选，逐段比亮度和实际差多少；
//   几个候选一模一样时（一屏同一个字）取票数最多的，自动滚动时只在它滚的方向里取。
// - Runs（mac runAlignment，0.12.0）：每条记录只有一个小色块不同的表格，色块里各行都一样、超过 8 次不投票；改按「连着一样的行」的起点投。
//   认了直接算数；够格却对不上、有歧义的不往下走（容差会抹掉仅有的那点区别）。整条整条地滚时可能只有色块变了，要排在下面这一步前面。
// - 都对不上时：变了的行不到一成、或上一帧有字的行一半以上原地没动（悬停高亮、工具提示）= 画面没动（ScrollStep.Unchanged）；
//   否则 Relocate（mac relocate）：和上一帧没有重叠了（滚回去看、一下滚过头又往回滚），在已经拼好的整张长图里按段找这一帧在哪；
//   还没有就 Fuzzy（mac fuzzyMatch）：每行 16 像素一段的亮度和容差投票，只比两帧之间在动的段、只让有字的行投票，「落在两行之间」两个方向都认
//   （网页内核的界面滚动停在小数像素上，字每帧重画得不一样；移动端版式两边的留白、固定侧栏原地不动，不比）。
// - 0.12.0（PLAN-v51 C1，mac e40b78d6…fe598bec）：靠复核挑出来的、容差投票第二名有三分之一票的位移，再逐像素找它解释不了的笔画
//   （ScrollOverlap.Conflicts：整页重复的字里只有一列行号不同），有就作废；作废了、或前面都没有的，再按行签名找一遍（Signature，
//   ScrollOverlap.MatchDisplacement）、按「整帧是相邻两行混了一半」逐字节找一遍（HalfPixel）。都要两帧真有重叠才认，宁可对不上也不误接。
// 接的时候（ScrollCanvas.Apply，同 mac apply）看这一帧落在长图的哪里：压过下沿就往下接——先去掉长图末尾的页脚（首尾原地不变的行、对上的最后一行
// 以下，取大的）再接新内容连同新页脚；压过上沿就往上接，同理去掉顶上的吸顶栏；都没压过（在已经拼好的范围里来回滚）只挪位置，刚往下接过又往回滚时
// 去掉末尾滚过头露出来的纯色（触控板的回弹），往上的对称。长图始终是「最上面那帧的吸顶栏 + 内容 + 最下面那帧的页脚」，最高 30000 行、
// 最多 4000 万像素，再接就超了的那一帧整帧不接（ScrollStep.Full）。
// 找位移（ScrollCanvas.Prepare，线程池上，只读画布）和接上画布（Apply，UI 线程）分开，同 mac 的 prepare / apply。
// 行哈希是 FNV-1a（按 64 位算、折成 32 位存）、整行和分段各算（mac 64 位 FxHash、整行由分段合成）：只在一帧里比相等，同样的帧逐对比过结论一样
// （PLAN-v29 第 5 批）。
namespace KittyTools.Core;

/// <summary>
/// 选区的一帧（或拼好的长图）：BGRA 像素按行存成 int（小端，B 在最低字节）。Hashes 是每行「比较的列」[0, Compared) 的 FNV-1a：
/// 右边 scrollbar 宽的那一条不比（浮动滚动条随滚动出现、移动；同 mac compared），最多 1/4 宽。
/// </summary>
public sealed class ScrollFrame
{
    private ScrollStitcher.Analysis? _analysis;
    private ScrollRowSignatures? _signatures;

    public ScrollFrame(int width, int height, int[] pixels, int scrollbar = 0)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
        Compared = width - Math.Min(Math.Max(scrollbar, 0), width / 4);
        Hashes = new uint[height];
        for (var row = 0; row < height; row++)
        {
            Hashes[row] = ScrollStitcher.Fnv(pixels, row * width, Compared);
        }
    }

    public int Width { get; }

    public int Height { get; }

    public int[] Pixels { get; }

    /// <summary>参与比较的列 [0, Compared)。</summary>
    public int Compared { get; }

    public uint[] Hashes { get; }

    /// <summary>找位移要的东西，第一次用到才算（合成出来的长图用不到）。同一帧只在一个线程上用（ScrollingCapture 一次只拼一拍）。</summary>
    internal ScrollStitcher.Analysis Analysis => _analysis ??= new ScrollStitcher.Analysis(this);

    /// <summary>逐行签名（ScrollOverlap 兜底找位移用），走到那一步才算；同上，只在拼的那一拍里用。</summary>
    internal ScrollRowSignatures Signatures => _signatures ??= new ScrollRowSignatures(Pixels, Width, Height, Compared);

    /// <summary>先把找位移要的东西算好：第一帧在线程池上叫一次，回到 UI 线程建画布（要它每段的哈希）时就不用现算。</summary>
    public void Analyze() => _ = Analysis;
}

public enum ScrollDirection
{
    Down,
    Up,
}

/// <summary>
/// 找位移时一步投票的最高票（同 mac ScrollStitcher.Attempt；诊断日志用，只有数、没有画面内容）：哪一步（rows 整行、stripes 分段、runs 连续段、
/// canvas 在长图里找、fuzzy 容差、sig 签名、half 半像素；后两步不投票，票数写 0）、位移、票数、第二名、参与投票的（行或段的个数）；
/// 逐段复核比过的位移和每行差多少（Checks）、认下的那个（Checked）。
/// </summary>
public sealed class ScrollAttempt(string step, int dy, int votes, int second, int voters)
{
    public string Step { get; } = step;

    public int Dy { get; } = dy;

    public int Votes { get; } = votes;

    public int Second { get; } = second;

    public int Voters { get; } = voters;

    public IReadOnlyList<(int Dy, int Score)> Checks { get; internal set; } = [];

    public int? Checked { get; internal set; }

    /// <summary>同 mac 的 description：「rows dy=40 120/8/300 check 40:12,152:900 checked=40」。</summary>
    public override string ToString()
        => $"{Step} dy={Dy} {Votes}/{Second}/{Voters}" +
            (Checks.Count == 0 ? string.Empty : " check " + string.Join(",", Checks.Select(check => $"{check.Dy}:{check.Score}"))) +
            (Checked is { } value ? $" checked={value}" : string.Empty);
}

public static class ScrollStitcher
{
    /// <summary>长图最多多少行、多少像素（同 mac，约 160 MB）：宽的选区先到像素数（ScrollCanvas.MaxHeight）。</summary>
    public const int MaxOutputHeight = 30_000;

    public const int MaxOutputPixels = 40_000_000;

    /// <summary>ScrollPacerTests 的模拟窗口用（滚过「选区高 − 这么多」算对不上）；拼接本身按投票，不再有最少重叠行数。</summary>
    public const int MinOverlap = 8;

    /// <summary>吸顶栏最多算这么多行（StickyRows）。</summary>
    public const int MaxStickyRows = 120;

    /// <summary>一行（一段）在帧里出现超过这么多次就不投票（空白里的竖线边框、重复的代码行）。</summary>
    private const int MaxRepeat = 8;

    /// <summary>分段投票每段多宽（像素，最右一段连着余下的）：一条不动的竖条只毁掉它所在的一两段。</summary>
    private const int StripeWidth = 128;

    /// <summary>容差投票、复核按每行这么宽一段求亮度和（B + 2G + R）；和上一行或下一行在某一段上差出 InkLevels 级（每像素平均）的行算有字。</summary>
    private const int Bin = 16;

    private const int InkLevels = 3;

    /// <summary>对上至少要这么多票、是第二名的这么多倍，且占重叠部分可比的行（段）的这个比例。</summary>
    private const int MinVotes = 6;

    private const int MinLead = 2;

    private const double MinShare = 0.25;

    /// <summary>对不上时变了的行不到这个比例、或上一帧有字的行里原地没动的超过 StillShare，当画面没动（光标闪、悬停高亮）。</summary>
    private const double QuietShare = 0.1;

    private const double StillShare = 0.5;

    /// <summary>容差投票：每像素平均差不超过这么多级算一票，票数还要占重叠部分有字行的 FuzzyShare。</summary>
    private const int FuzzyTolerance = 2;

    private const double FuzzyShare = 0.5;

    /// <summary>
    /// 在长图里找位置（Relocate）比和上一帧比更容易碰巧：票数要占重叠部分可比的段的一半，还要占这一帧全部可比的段的四分之一——
    /// 只压着长图边上一小截的不接（长页面里隔很远的两处可能有几行一模一样，比如每段末尾的同一个按钮），再往回滚一点就够了。
    /// </summary>
    private const double RelocateShare = 0.5;

    private const double RelocateCover = 0.25;

    /// <summary>把两帧接起来（previous 是上一帧、和 next 一样大）：返回新的整幅画面；接不上返回 null。</summary>
    public static ScrollFrame? Append(ScrollFrame previous, ScrollFrame next, ScrollDirection direction)
    {
        var canvas = new ScrollCanvas(previous);
        return canvas.Append(next, direction) ? canvas.Compose() : null;
    }

    /// <summary>从多帧粘成一张（第一帧是起点，接不上的跳过，到最长就停）。</summary>
    public static ScrollFrame Stitch(IReadOnlyList<ScrollFrame> frames, ScrollDirection direction)
    {
        var canvas = new ScrollCanvas(frames[0]);
        foreach (var frame in frames.Skip(1))
        {
            canvas.Append(frame, direction);
            if (canvas.Step == ScrollStep.Full)
            {
                break;
            }
        }

        return canvas.Compose();
    }

    /// <summary>两帧怎么接：吸顶栏几行、（去掉吸顶栏以后）重叠几行；接不上（大小不一样、找不到位移、位移和方向反了）返回 null。</summary>
    public static (int Sticky, int Overlap)? Plan(ScrollFrame previous, ScrollFrame next, ScrollDirection direction)
    {
        if (Shift(previous, next, direction) is not { } dy)
        {
            return null;
        }

        var sticky = StickyRows(previous, next);
        return (sticky, next.Height - sticky - Math.Abs(dy));
    }

    /// <summary>重叠行数（= 帧高 − 位移）；接不上返回 0。</summary>
    public static int FindOverlap(ScrollFrame previous, ScrollFrame next, ScrollDirection direction)
        => Shift(previous, next, direction) is { } dy ? next.Height - Math.Abs(dy) : 0;

    /// <summary>吸顶栏：两帧最上面连续相同的行数。最多算 120 行、帧高的 1/4。</summary>
    public static int StickyRows(ScrollFrame previous, ScrollFrame next)
    {
        var limit = Math.Min(Math.Min(previous.Height, next.Height) / 4, MaxStickyRows);
        var rows = 0;
        while (rows < limit && previous.Hashes[rows] == next.Hashes[rows])
        {
            rows++;
        }

        return rows;
    }

    /// <summary>往下滚是 1（内容往上走，位移为正），往上滚是 -1；没给方向（手动滚）是 0。</summary>
    internal static int Heading(ScrollDirection? direction) => direction switch
    {
        ScrollDirection.Down => 1,
        ScrollDirection.Up => -1,
        _ => 0,
    };

    private static int? Shift(ScrollFrame previous, ScrollFrame next, ScrollDirection direction)
    {
        if (previous.Width != next.Width || previous.Height != next.Height || previous.Compared != next.Compared)
        {
            return null;
        }

        var heading = Heading(direction);
        return Find(previous, next, heading, null, out _) is { } match && Math.Sign(match.Dy) == heading ? match.Dy : null;
    }

    /// <summary>
    /// 一段像素的 FNV-1a，一次吃一个像素。按 64 位乘、最后折成 32 位（PLAN-v51 C1）：只按 32 位乘的话，红色那 8 位的差别只留在高 16 位里，
    /// 几处不一样能互相抵消（mac 的单测 rowHashSeesEveryByte 就过不了）。
    /// </summary>
    internal static uint Fnv(int[] pixels, int from, int count)
    {
        var hash = 14695981039346656037UL;
        for (var index = from; index < from + count; index++)
        {
            hash = (hash ^ (uint)pixels[index]) * 1099511628211UL;
        }

        return (uint)(hash ^ (hash >> 32));
    }

    /// <summary>
    /// b 相对 a（上一帧，一样大）滚了多少（同 mac align()）：b 的第 i 行 = a 的第 i + Dy 行（> 0 是往下滚）。
    /// 对不上返回 null，quiet = 是因为画面没动（没变、只有光标闪、悬停高亮）。heading：自动滚动时往哪边滚（几个位移一模一样时只在这个方向里取；
    /// 手动滚是 0，不限方向）。attempts 收每一步投票的最高票（诊断日志）。relocate：和上一帧对不上时在长图里找（ScrollCanvas 给）。
    /// </summary>
    internal static Match? Find(
        ScrollFrame a, ScrollFrame b, int heading, List<ScrollAttempt>? attempts, out bool quiet, Func<Match?>? relocate = null)
    {
        quiet = true;
        var height = a.Height;
        var (ha, hb) = (a.Hashes, b.Hashes);
        var changed = 0;
        for (var y = 0; y < height; y++)
        {
            if (ha[y] != hb[y])
            {
                changed++;
            }
        }

        if (changed == 0)
        {
            return null;
        }

        // 复核只比画面里在动的那一块：这两帧之间至少两段变了的第一行到最后一行（输入框里闪的光标只变一段，不算）。
        var (fa, fb) = (a.Analysis, b.Analysis);
        var bins = fa.Bins;
        int first = -1, last = -1;
        for (var y = 0; y < height; y++)
        {
            var differ = 0;
            for (var k = 0; k < bins; k++)
            {
                if (fa.Profile[y * bins + k] != fb.Profile[y * bins + k])
                {
                    differ++;
                }
            }

            if (differ >= 2)
            {
                first = first < 0 ? y : first;
                last = y;
            }
        }

        var hint = new Hint(Math.Max(first, 0), last + 1, heading);
        var found = Rows(a, b, hint, attempts) ?? Stripes(a, b, hint, attempts);
        if (found is null)
        {
            var (run, lost) = Runs(a, b, attempts);
            if (run is not null)
            {
                quiet = false;
                return run;
            }

            int ink = 0, still = 0;
            for (var y = 0; y < height; y++)
            {
                if (fa.Ink[y])
                {
                    ink++;
                    still += ha[y] == hb[y] ? 1 : 0;
                }
            }

            if (changed < QuietShare * height || still > StillShare * ink)
            {
                return null;
            }

            found = relocate?.Invoke();
            if (found is null)
            {
                if (lost)
                {
                    quiet = false;
                    return null;
                }

                found = Fuzzy(a, b, hint, attempts);
            }

            if (found is { Dy: 0 })
            {
                // 位置没变：原地变回了长图上更早的样子（悬停的高亮挪走了），算没动。
                return null;
            }
        }

        quiet = false;
        // 表格里几种位移的票数接近时，共同的列会盖过仅有的行号差别：复核选出的位移也得和每一笔对得上。
        if (found is { NeedsPixelCheck: true } match && ScrollOverlap.Conflicts(a, b, hint.Start, hint.End, match.Dy))
        {
            found = null;
        }

        return found ?? Signature(a, b, attempts, heading) ?? HalfPixel(a, b, attempts);
    }

    /// <summary>两帧之间变了的第一行、最后一行（整行哈希）；没有变的是 (-1, -1)。</summary>
    private static (int First, int Last) Changed(uint[] ha, uint[] hb)
    {
        int first = -1, last = -1;
        for (var y = 0; y < ha.Length; y++)
        {
            if (ha[y] != hb[y])
            {
                first = first < 0 ? y : first;
                last = y;
            }
        }

        return (first, last);
    }

    /// <summary>整行比（mac match）。</summary>
    private static Match? Rows(ScrollFrame a, ScrollFrame b, Hint hint, List<ScrollAttempt>? attempts)
    {
        var height = a.Height;
        var (fa, fb) = (a.Analysis, b.Analysis);
        var (ha, hb) = (a.Hashes, b.Hashes);
        // 能投票的行：非纯色、原地变了、在两帧里都不算常见。
        var voters = new List<int>();
        var tally = new int[2 * height + 1];
        for (var i = 0; i < height; i++)
        {
            var hash = hb[i];
            if (fb.Solid[i] || hash == ha[i] || fa.Common.Contains(hash) || fb.Common.Contains(hash))
            {
                continue;
            }

            voters.Add(i);
            if (fa.Lookup.TryGetValue(hash, out var rows))
            {
                foreach (var j in rows)
                {
                    tally[j - i + height]++;
                }
            }
        }

        var (peak, votes, second) = Best(tally);
        var attempt = new ScrollAttempt("rows", peak - height, votes, second, voters.Count);
        attempts?.Add(attempt);
        if (Settle(a, b, tally, hint, attempt) is not { } shift)
        {
            return null;
        }

        // 重叠部分里能对上的：落到上一帧原地没动的行上的（吸顶栏、页脚）本来就对不上，不算进比例。
        var overlap = voters.Where(i => i + shift >= 0 && i + shift < height && ha[i + shift] != hb[i + shift]).ToList();
        var support = tally[shift + height];
        if (shift == 0 || support < MinVotes || support < MinShare * overlap.Count)
        {
            return null;
        }

        return Matched(shift, height, overlap.Where(i => hb[i] == ha[i + shift]).ToList()) with { NeedsPixelCheck = attempt.Checked is not null };
    }

    /// <summary>
    /// 连续段（mac runAlignment）：每条记录只有一个小色块时，块内各行都一样，超过 MaxRepeat 就整块不投票了——改成每块只投一次（用它的起点）。
    /// Found = 认下的；Lost = 有足够的色块，但顺序对不上或有歧义，不能再用容差猜；都没有 = 不适用，照旧往下走。
    /// </summary>
    private static (Match? Found, bool Lost) Runs(ScrollFrame a, ScrollFrame b, List<ScrollAttempt>? attempts)
    {
        var height = a.Height;
        var (ha, hb) = (a.Hashes, b.Hashes);
        var (head, last) = Changed(ha, hb);
        var band = last - head + 1;
        if (head < 0 || band < Math.Max(20, height / 3))
        {
            return (null, false);
        }

        // 变了的那一段里每一块（连着 MaxRepeat 行以上一样、不是纯色）从哪一行起；同样的块多于 MaxRepeat 个的不要。
        Dictionary<uint, List<int>> Starts(ScrollFrame frame)
        {
            var result = new Dictionary<uint, List<int>>();
            var y = head;
            while (y <= last)
            {
                var start = y;
                var hash = frame.Hashes[y];
                while (y <= last && frame.Hashes[y] == hash)
                {
                    y++;
                }

                if (frame.Analysis.Solid[start] || y - start <= MaxRepeat)
                {
                    continue;
                }

                if (!result.TryGetValue(hash, out var rows))
                {
                    rows = [];
                    result[hash] = rows;
                }

                rows.Add(start);
            }

            foreach (var hash in result.Where(entry => entry.Value.Count > MaxRepeat).Select(entry => entry.Key).ToList())
            {
                result.Remove(hash);
            }

            return result;
        }

        var left = Starts(a);
        var right = Starts(b);
        if (left.Count < 3 || right.Count < 3)
        {
            return (null, false);
        }

        // 正文（去掉首尾可能被截断的块）几乎全是重复行时，色块的顺序才是分得出记录的线索；普通页面照旧走原来的几步。
        bool Repetitive(ScrollFrame frame)
        {
            var distinct = 0;
            for (var y = head + MaxRepeat; y <= last - MaxRepeat; y++)
            {
                distinct += frame.Analysis.Lookup.ContainsKey(frame.Hashes[y]) ? 1 : 0;
            }

            return distinct < MinVotes;
        }

        if (!Repetitive(a) || !Repetitive(b))
        {
            return (null, false);
        }

        // 整条滚动时，首尾相同的记录会和固定栏一起被裁掉：按剩下的正文算重叠，至少三分之一。
        var minimum = Math.Max(20, band / 3);
        var votes = new Dictionary<int, List<uint>>();
        foreach (var (hash, rows) in right)
        {
            foreach (var i in rows)
            {
                foreach (var j in left.GetValueOrDefault(hash) ?? [])
                {
                    if (i == j || band - Math.Abs(j - i) < minimum)
                    {
                        continue;
                    }

                    if (!votes.TryGetValue(j - i, out var hashes))
                    {
                        hashes = [];
                        votes[j - i] = hashes;
                    }

                    hashes.Add(hash);
                }
            }
        }

        // 至少四块、三种不同的，而且重叠的每一行都对得上。重复图案会有几个位移都成立：不能靠票多、也不能靠滚动方向挑。
        Match? found = null;
        foreach (var (dy, hashes) in votes)
        {
            var first = head + Math.Max(0, -dy);
            var stop = last + 1 - Math.Max(0, dy);
            if (hashes.Count < 4 || hashes.Distinct().Count() < 3 ||
                !hb.AsSpan(first, stop - first).SequenceEqual(ha.AsSpan(first + dy, stop - first)))
            {
                continue;
            }

            if (found is not null)
            {
                return (null, true);
            }

            found = new Match(dy, Math.Max(0, -dy), Math.Min(height, height - dy), first, stop - 1);
        }

        if (found is { } match)
        {
            attempts?.Add(new ScrollAttempt("runs", match.Dy, votes[match.Dy].Count,
                votes.Where(entry => entry.Key != match.Dy).Select(entry => entry.Value.Count).DefaultIfEmpty().Max(),
                right.Values.Sum(rows => rows.Count)));
        }

        return (found, found is null);
    }

    /// <summary>整行对不上时按段比（mac stripeMatch，规矩同 Rows，一行里的每一段各算一个投票的；键 = 行号 × 段数 + 段号）。</summary>
    private static Match? Stripes(ScrollFrame a, ScrollFrame b, Hint hint, List<ScrollAttempt>? attempts)
    {
        var height = a.Height;
        var (fa, fb) = (a.Analysis, b.Analysis);
        var stripes = fa.Stripes;
        if (stripes <= 1)
        {
            // 只有一段就是整行，Rows 已经比过了。
            return null;
        }

        var (sa, sb) = (fa.StripeHashes, fb.StripeHashes);
        var voters = new List<int>();
        var tally = new int[2 * height + 1];
        for (var key = 0; key < height * stripes; key++)
        {
            var stripe = key % stripes;
            var hash = sb[key];
            if (fb.StripeSolid[key] || hash == sa[key] || fa.StripeCommon[stripe].Contains(hash) || fb.StripeCommon[stripe].Contains(hash))
            {
                continue;
            }

            voters.Add(key);
            if (fa.StripeLookup[stripe].TryGetValue(hash, out var rows))
            {
                var i = key / stripes;
                foreach (var j in rows)
                {
                    tally[j - i + height]++;
                }
            }
        }

        var (peak, votes, second) = Best(tally);
        var attempt = new ScrollAttempt("stripes", peak - height, votes, second, voters.Count);
        attempts?.Add(attempt);
        if (Settle(a, b, tally, hint, attempt) is not { } shift)
        {
            return null;
        }

        bool Inside(int key)
        {
            var row = key / stripes + shift;
            return row >= 0 && row < height;
        }

        bool Hit(int key) => Inside(key) && sb[key] == sa[key + shift * stripes];

        var overlap = voters.Where(key => Inside(key) && sa[key + shift * stripes] != sb[key + shift * stripes]).ToList();
        var counted = Living(overlap, stripes, Hit);
        var support = tally[shift + height];
        if (shift == 0 || support < MinVotes || counted == 0 || support < MinShare * counted)
        {
            return null;
        }

        return Matched(shift, height, overlap.Where(Hit).ToList(), stripes) with { NeedsPixelCheck = attempt.Checked is not null };
    }

    /// <summary>
    /// 和上一帧对不上时，在整张长图里找 b 的位置（mac relocate）：按段投票，规矩同 Stripes——原地没变的段是吸顶栏、页脚、不动的竖条，照样不投。
    /// canvas：长图每行每段的哈希（按行连着存，共 rows 行）；position：上一帧的第 0 行是长图的第几行。找到的位移可以是 0：
    /// 长图上那几行是更早的帧留下的，和上一帧不一样（悬停的高亮挪走了）。
    /// </summary>
    internal static Match? Relocate(uint[] canvas, int rows, int position, ScrollFrame a, ScrollFrame b, List<ScrollAttempt>? attempts)
    {
        var height = b.Height;
        var fb = b.Analysis;
        var stripes = fb.Stripes;
        var (sa, sb) = (a.Analysis.StripeHashes, fb.StripeHashes);
        bool Votes(int key) => !fb.StripeSolid[key] && sb[key] != sa[key] && !fb.StripeCommon[key % stripes].Contains(sb[key]);
        var voters = Enumerable.Range(0, height * stripes).Where(Votes).ToList();

        // 长图第 j 行的某一段和 b 第 i 行的同一段一样：给「b 的第 0 行是长图的第 j − i 行」投一票。
        var tally = new int[rows + height];
        for (var key = 0; key < rows * stripes; key++)
        {
            var stripe = key % stripes;
            if (!fb.StripeLookup[stripe].TryGetValue(canvas[key], out var same))
            {
                continue;
            }

            foreach (var i in same)
            {
                if (Votes(i * stripes + stripe))
                {
                    tally[key / stripes - i + height]++;
                }
            }
        }

        var (peak, votes, second) = Best(tally);
        var offset = peak - height;
        attempts?.Add(new ScrollAttempt("canvas", offset - position, votes, second, voters.Count));
        var (start, end) = (Math.Max(0, -offset), Math.Min(height, rows - offset));
        bool Hit(int key) => sb[key] == canvas[key + offset * stripes];
        var overlap = voters.Where(key => key / stripes >= start && key / stripes < end).ToList();
        var counted = Living(overlap, stripes, Hit);
        if (votes < MinVotes || votes < MinLead * second || counted == 0 ||
            votes < RelocateShare * counted || votes < RelocateCover * voters.Count)
        {
            return null;
        }

        var matched = overlap.Where(Hit).ToList();
        return new Match(offset - position, start, end, matched[0] / stripes, matched[^1] / stripes);
    }

    /// <summary>
    /// 分段投票时算比例的段有几个（mac living）：去掉在这个位移下整条几乎一票都没有的段——它不跟着滚（混着一截不动的桌面、会话列表），
    /// 本来就对不上，算进分母会把对的位移拉到比例以下。调用方另要求留下的不是 0。
    /// </summary>
    private static int Living(List<int> overlap, int stripes, Func<int, bool> matched)
    {
        var total = new int[stripes];
        var hits = new int[stripes];
        foreach (var key in overlap)
        {
            total[key % stripes]++;
            hits[key % stripes] += matched(key) ? 1 : 0;
        }

        return overlap.Count(key => hits[key % stripes] * 10 > total[key % stripes]);
    }

    /// <summary>
    /// 容差投票（mac fuzzyMatch，逐字节对不上时的退路）：某个位移下在动的段每像素平均差不超过 FuzzyTolerance 级的有字行算一票。
    /// b 的第 i 行停在 a 的第 j 行和第 j + 1 行之间，或者倒过来 a 的第 j 行停在 b 的第 i − 1 行和第 i 行之间，都认（只算超出两行上下界的部分）。
    /// 下一个位移的票差不多一样多时取后一个（整像素滚动时相邻两个位移票一样）。
    /// ponytail: 一帧彻底对不上时要把所有位移比一遍（mac 实测整屏约 360 ms，先比每行总和筛掉一大半）；整屏选区连着对不上时会顿，
    /// 真碰到再先用每行总和的互相关挑出几个候选位移、只对它们逐段比。
    /// </summary>
    private static Match? Fuzzy(ScrollFrame a, ScrollFrame b, Hint hint, List<ScrollAttempt>? attempts)
    {
        var height = a.Height;
        var (fa, fb) = (a.Analysis, b.Analysis);
        var bins = fa.Bins;
        var (ha, hb) = (a.Hashes, b.Hashes);
        var (pa, pb) = (fa.Profile, fb.Profile);
        var moving = MovingBins(fa, fb, height);
        if (moving.Count == 0)
        {
            return null;
        }

        // 有字：在动的段里和上一行或下一行差出 InkLevels 级。隔一行取一行投票（比例不变、快一倍）。
        const int spread = InkLevels * Bin * 4;
        bool Varies(int y)
        {
            foreach (var k in moving)
            {
                var value = pb[y * bins + k];
                if ((y > 0 && Math.Abs(value - pb[(y - 1) * bins + k]) > spread) ||
                    (y + 1 < height && Math.Abs(value - pb[(y + 1) * bins + k]) > spread))
                {
                    return true;
                }
            }

            return false;
        }

        var voters = new List<int>();
        for (var y = 0; y < height; y += 2)
        {
            if (hb[y] != ha[y] && Varies(y))
            {
                voters.Add(y);
            }
        }

        var limit = FuzzyTolerance * Bin * 4 * moving.Count;
        var (low, high) = Envelope(pa, bins);
        var (lowB, highB) = Envelope(pb, -bins);

        // 每行在动的那几段加起来：逐段超出的加起来至少是总和超出的那么多，先比总和筛掉一大半。
        int[] Totals(int[] values)
        {
            var totals = new int[height];
            for (var y = 0; y < height; y++)
            {
                var sum = 0;
                foreach (var k in moving)
                {
                    sum += values[y * bins + k];
                }

                totals[y] = sum;
            }

            return totals;
        }

        var (totalA, totalB) = (Totals(pa), Totals(pb));
        var (lowTotal, highTotal) = (Totals(low), Totals(high));
        var (lowTotalB, highTotalB) = (Totals(lowB), Totals(highB));

        bool Within(int[] rows, int v, int[] lower, int[] upper, int e)
        {
            var sum = 0;
            foreach (var k in moving)
            {
                var value = rows[v * bins + k];
                sum += Math.Max(Math.Max(lower[e * bins + k] - value, value - upper[e * bins + k]), 0);
                if (sum > limit)
                {
                    return false;
                }
            }

            return true;
        }

        bool Close(int i, int j)
            => (totalB[i] >= lowTotal[j] - limit && totalB[i] <= highTotal[j] + limit && Within(pb, i, low, high, j)) ||
                (totalA[j] >= lowTotalB[i] - limit && totalA[j] <= highTotalB[i] + limit && Within(pa, j, lowB, highB, i));

        var tally = new int[2 * height];
        for (var dy = 1 - height; dy < height; dy++)
        {
            if (dy == 0)
            {
                continue;
            }

            foreach (var i in voters)
            {
                if (i + dy >= 0 && i + dy < height && Close(i, i + dy))
                {
                    tally[dy + height]++;
                }
            }
        }

        var (peak, votes, second) = Best(tally);
        if (peak + 1 < tally.Length && tally[peak + 1] * 10 >= votes * 9)
        {
            peak++;
            votes = tally[peak];
        }

        var attempt = new ScrollAttempt("fuzzy", peak - height, votes, second, voters.Count);
        attempts?.Add(attempt);
        if (Settle(a, b, tally, hint, attempt) is not { } shift)
        {
            return null;
        }

        var overlap = voters.Where(i => i + shift >= 0 && i + shift < height).ToList();
        var support = tally[shift + height];
        if (shift == 0 || support < MinVotes || support < FuzzyShare * overlap.Count)
        {
            return null;
        }

        // 容差投票允许相邻行混色，重复表格的错位也会拿到两倍票：第二名有三分之一就核对笔画。
        return Matched(shift, height, overlap.Where(i => Close(i, i + shift)).ToList()) with
        {
            NeedsPixelCheck = attempt.Checked is not null || second * 3 >= votes,
        };
    }

    /// <summary>
    /// 行签名粗筛 + 逐像素核对（mac signatureMatch）：前面几步都对不上时才走。heading：自动滚动正往哪边滚（0 = 手动，不管方向）——
    /// 位移和它相反的不接（日志照记）：签名认的是「像」，列表里两行一样的内容会让它认反。
    /// </summary>
    private static Match? Signature(ScrollFrame a, ScrollFrame b, List<ScrollAttempt>? attempts, int heading)
    {
        if (ScrollOverlap.MatchDisplacement(a, b) is not { } result)
        {
            return null;
        }

        attempts?.Add(new ScrollAttempt("sig", result.Dy, 0, 0, 0));
        return result.Dy == 0 || heading != 0 && Math.Sign(result.Dy) != heading ? null : new Match(result.Dy, result.OverlapStart, result.OverlapEnd, result.First, result.Last);
    }

    /// <summary>
    /// 半像素核对（mac halfPixelMatch）：网页停在半个像素上时整帧是相邻两行的平均。重叠不到四分之一屏、或内容太重复时签名认不出来，
    /// 但混色是逐字节的，可以整段核对——重叠里每一行都要是另一帧相邻两行的平均（差 1 以内，和为奇数时往上往下取整都行），
    /// 两帧里都只出现一次的字行至少 6 行、横跨一半重叠。重叠至少六分之一屏，不设上限（滚到底的最后一步常比前面短，重叠反而大）。
    /// </summary>
    private static Match? HalfPixel(ScrollFrame a, ScrollFrame b, List<ScrollAttempt>? attempts)
    {
        var (width, height, compared) = (a.Width, a.Height, a.Compared);
        var minimum = Math.Max(20, height / 6);
        var (head, last) = Changed(a.Hashes, b.Hashes);
        var band = last - head + 1;
        if (head < 0 || band <= minimum)
        {
            return null;
        }

        static bool Unique(ScrollFrame frame, int y)
            => frame.Analysis.Ink[y] && frame.Analysis.Lookup.TryGetValue(frame.Hashes[y], out var rows) && rows.Count == 1;

        // sharp 的第 i 行和下一行混一半是不是 mixed 的第 j 行：先拿分段亮度和排除（每个通道两倍均值的取整误差最多 1，一段最多差 4 × Bin），
        // 免得对每个候选都从左边的留白扫起。
        static bool Plausible(ScrollFrame sharp, int i, ScrollFrame mixed, int j)
        {
            var (bins, ps, pm) = (sharp.Analysis.Bins, sharp.Analysis.Profile, mixed.Analysis.Profile);
            for (var k = 0; k < bins; k++)
            {
                if (Math.Abs(ps[i * bins + k] + ps[(i + 1) * bins + k] - 2 * pm[j * bins + k]) > 4 * Bin)
                {
                    return false;
                }
            }

            return true;
        }

        bool Midpoint(ScrollFrame sharp, int i, ScrollFrame mixed, int j)
        {
            for (var x = 0; x < compared; x++)
            {
                var (above, below, middle) = (sharp.Pixels[i * width + x], sharp.Pixels[(i + 1) * width + x], mixed.Pixels[j * width + x]);
                for (var shift = 0; shift < 24; shift += 8)
                {
                    if (Math.Abs(((above >> shift) & 0xFF) + ((below >> shift) & 0xFF) - 2 * ((middle >> shift) & 0xFF)) > 1)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // 两个方向都化成「上一截的末尾对下一截的开头」；混色在哪一帧也各试一遍，整个重叠区必须一致。
        Match? found = null;
        foreach (var (upper, lower, sign) in new[] { (a, b, 1), (b, a, -1) })
        {
            var probe = head;
            while (probe < last && !Unique(lower, probe))
            {
                probe++;
            }

            if (probe == last)
            {
                continue;
            }

            // 探针和它的下一行都要在重叠区里；最多比到只滚了一行，不算原地重绘。
            for (var length = Math.Max(minimum, probe - head + 2); length < band; length++)
            {
                var shift = band - length;
                foreach (var mixedBelow in new[] { true, false })
                {
                    // 下一截的第 y 行对上一截的第 y + shift 行：清晰的那帧拿这一行和它下一行去解释混色的那帧。
                    var (sharp, mixed) = mixedBelow ? (upper, lower) : (lower, upper);
                    var (sharpShift, mixedShift) = mixedBelow ? (shift, 0) : (0, shift);

                    // 重叠的最后一行可能缺少下一行，不拿它验混色。
                    var rows = Enumerable.Range(head, length - 1);
                    if (!Plausible(sharp, probe + sharpShift, mixed, probe + mixedShift) ||
                        !rows.All(y => Midpoint(sharp, y + sharpShift, mixed, y + mixedShift)))
                    {
                        continue;
                    }

                    var evidence = rows
                        .Where(y => Unique(lower, y) && Unique(upper, y + shift) && lower.Hashes[y] != upper.Hashes[y + shift])
                        .ToList();
                    if (evidence.Count < MinVotes || evidence[^1] - evidence[0] < length / 2)
                    {
                        continue;
                    }

                    var dy = shift * sign;
                    if (found is { } other && other.Dy != dy)
                    {
                        return null;
                    }

                    found = new Match(dy, Math.Max(0, -dy), Math.Min(height, height - dy), head + Math.Max(0, -dy), last - Math.Max(0, dy));
                }
            }
        }

        if (found is { } match)
        {
            attempts?.Add(new ScrollAttempt("half", match.Dy, 0, 0, 0));
        }

        return found;
    }

    /// <summary>每个值和它往后数 next 个（next = Bins：下一行同一段；−Bins：上一行）取小、取大。</summary>
    private static (int[] Low, int[] High) Envelope(int[] profile, int next)
    {
        var low = (int[])profile.Clone();
        var high = (int[])profile.Clone();
        for (var index = Math.Max(0, -next); index < profile.Length - Math.Max(next, 0); index++)
        {
            low[index] = Math.Min(low[index], profile[index + next]);
            high[index] = Math.Max(high[index], profile[index + next]);
        }

        return (low, high);
    }

    /// <summary>票数最高的那个位移（同票取靠前的），和离它两行以外的位移里票最多的（mac best(exclude: 2)）。</summary>
    private static (int Index, int Votes, int Second) Best(int[] tally)
    {
        var peak = 0;
        for (var index = 1; index < tally.Length; index++)
        {
            if (tally[index] > tally[peak])
            {
                peak = index;
            }
        }

        var second = 0;
        for (var index = 0; index < tally.Length; index++)
        {
            if (Math.Abs(index - peak) > 2 && tally[index] > second)
            {
                second = tally[index];
            }
        }

        return (peak, tally[peak], second);
    }

    /// <summary>最高票够了以后认哪个位移：复核认下的，不然最高票得是第二名的两倍（三步共用，同 mac）。</summary>
    private static int? Settle(ScrollFrame a, ScrollFrame b, int[] tally, Hint hint, ScrollAttempt attempt)
    {
        if (attempt.Votes < MinVotes)
        {
            return null;
        }

        if (Verify(a, b, tally, hint, attempt) is { } verified)
        {
            return verified;
        }

        return attempt.Votes < MinLead * attempt.Second ? null : attempt.Dy;
    }

    /// <summary>在动的段：两帧同一位置上变了的行超过二十分之一（留白、固定侧栏、只有光标在闪的段不算）。</summary>
    private static List<int> MovingBins(Analysis fa, Analysis fb, int height)
    {
        var bins = fa.Bins;
        var moving = new List<int>();
        for (var k = 0; k < bins; k++)
        {
            var changed = 0;
            for (var y = 0; y < height; y++)
            {
                if (fa.Profile[y * bins + k] != fb.Profile[y * bins + k])
                {
                    changed++;
                }
            }

            if (changed > height / 20)
            {
                moving.Add(k);
            }
        }

        return moving;
    }

    /// <summary>
    /// 票数接近时的复核（mac verify，00b7b6c2，微信真帧：一条条消息长得差不多，错开整数条的几个位移票数差不多）：投票只挑候选——
    /// 票数到最高票一半以上、互相隔开 3 行以上的位移（最多 6 个，连上下各一行），再在画面里在动的那一块（hint）里逐段比实际差多少
    /// （分段亮度和，只看两帧之间在动的段，隔一行取一行）：差得最少的是第二少的 3/4 以下、每段平均至少少 16 就认它，比的行不到 20 不认。
    /// 几个候选一模一样时（一屏全是同一个字、空表格的格子）取其中票数最多的（重叠最多的），自动滚动时只在它滚的方向里取。
    /// </summary>
    private static int? Verify(ScrollFrame a, ScrollFrame b, int[] tally, Hint hint, ScrollAttempt attempt)
    {
        var height = a.Height;
        var (fa, fb) = (a.Analysis, b.Analysis);
        var bins = fa.Bins;
        var (ha, hb) = (a.Hashes, b.Hashes);
        var offset = tally.Length / 2;
        var top = tally.Max();
        var picks = new List<int>();
        // 票数从多到少（同票按位移从小到大：OrderByDescending 是稳定的，同 mac 的稳定排序）。
        foreach (var index in Enumerable.Range(0, tally.Length).OrderByDescending(i => tally[i]))
        {
            if (picks.Count >= 6 || top <= 0 || tally[index] * 2 < top)
            {
                break;
            }

            if (index != offset && picks.TrueForAll(pick => Math.Abs(pick - index) > 3))
            {
                picks.Add(index);
            }
        }

        if (picks.Count <= 1)
        {
            return null;
        }

        var moving = MovingBins(fa, fb, height);
        if (moving.Count == 0)
        {
            return null;
        }

        // 只比从在动那一块里来、落在它里面的行（落到输入框、吸顶栏上的本来就对不上，位移越大压上去的越多）。
        (int Dy, double Score, int Rows) Measure(int dy)
        {
            long total = 0;
            var rows = 0;
            for (var i = hint.Start; i < hint.End; i += 2)
            {
                if (i + dy < hint.Start || i + dy >= hint.End || hb[i] == ha[i])
                {
                    continue;
                }

                foreach (var k in moving)
                {
                    total += Math.Abs(fb.Profile[i * bins + k] - fa.Profile[(i + dy) * bins + k]);
                }

                rows++;
            }

            return (dy, rows > 0 ? (double)total / rows : double.PositiveInfinity, rows);
        }

        // 容差投票里对的位移和旁边一行的票差不多，挑出来的可能差一行：连上下各一行一起比，取差得最少的（同样少取靠前的）。
        var refined = picks
            .Select(index => new[] { -1, 0, 1 }.Select(d => index - offset + d).Where(dy => dy != 0).Select(dy => Measure(dy)).MinBy(scored => scored.Score))
            .ToList();
        var scores = refined.OrderBy(scored => scored.Score).ToList();
        attempt.Checks = scores.Select(scored => (scored.Dy, double.IsFinite(scored.Score) ? (int)scored.Score : -1)).ToList();
        if (scores[0].Rows < 20)
        {
            return null;
        }

        // 差得最少的要明显少：是第二少的 3/4 以下，而且每段平均至少少 16（一屏同样的消息时几个候选只差几十，那是噪声）。
        double noise = moving.Count * 16;
        if (scores[0].Score < 0.75 * scores[1].Score && scores[1].Score - scores[0].Score >= noise)
        {
            attempt.Checked = scores[0].Dy;
            return scores[0].Dy;
        }

        if (scores[0].Score >= noise)
        {
            return null;
        }

        var tied = scores.Where(scored => scored.Score - scores[0].Score < noise).Select(scored => scored.Dy).ToHashSet();
        foreach (var (dy, _, _) in refined)
        {
            if (tied.Contains(dy) && (hint.Heading == 0 || Math.Sign(dy) == hint.Heading))
            {
                attempt.Checked = dy;
                return dy;
            }
        }

        return null;
    }

    /// <summary>对上的结果：rows 是 overlap 里对上的那些（行号，或 divisor = 段数时是段的键）。</summary>
    private static Match Matched(int shift, int height, List<int> rows, int divisor = 1)
        => new(shift, Math.Max(0, -shift), Math.Min(height, height - shift),
            rows.Count > 0 ? rows[0] / divisor : 0, rows.Count > 0 ? rows[^1] / divisor : height - 1);

    /// <summary>
    /// 对上的结果（mac Match）：b 的第 i 行 = a 的第 i + Dy 行；[OverlapStart, OverlapEnd) 是 b 里和 a（Relocate 时是长图）有对应行的那段，
    /// First / Last 是其中对上的第一行、最后一行（估吸顶栏、页脚用）。NeedsPixelCheck：票数接近，还要逐像素找对不上的笔画。
    /// </summary>
    internal readonly record struct Match(int Dy, int OverlapStart, int OverlapEnd, int First, int Last, bool NeedsPixelCheck = false);

    /// <summary>复核只比的行 [Start, End)（两帧之间至少两段变了的那一块）；自动滚动时往哪边滚（1 / −1，手动滚是 0）。</summary>
    private readonly record struct Hint(int Start, int End, int Heading);

    /// <summary>
    /// 找位移要的东西（同 mac ScrollStitcher.Frame 除像素和行哈希以外的那几样，只看比较的列）：每行 Bins 段的亮度和、纯色行、有字的行、
    /// 每行 Stripes 段（128 像素一段，最右一段连着余下的）的哈希和纯色，整行、每一条段各一张「哈希 → 行号」表和出现太多次的哈希。
    /// ponytail: 每一条段一张表、每个哈希一个 List（2560 宽的选区一帧上万个小 List）；拼一帧慢得明显再换成「哈希 → 链表头」的数组。
    /// </summary>
    internal sealed class Analysis
    {
        public Analysis(ScrollFrame frame)
        {
            var (width, height, pixels, compared) = (frame.Width, frame.Height, frame.Pixels, frame.Compared);
            Bins = compared / Bin;
            Stripes = Math.Max(compared / StripeWidth, 1);
            Profile = new int[Bins * height];
            Solid = new bool[height];
            StripeHashes = new uint[Stripes * height];
            StripeSolid = new bool[Stripes * height];
            for (var y = 0; y < height; y++)
            {
                var row = y * width;
                for (var s = 0; s < Stripes; s++)
                {
                    var start = s * StripeWidth;
                    var end = s == Stripes - 1 ? compared : start + StripeWidth;
                    StripeHashes[y * Stripes + s] = Fnv(pixels, row + start, end - start);
                    StripeSolid[y * Stripes + s] = Uniform(pixels, row + start, end - start);
                }

                Solid[y] = Uniform(pixels, row, compared);
                for (var k = 0; k < Bins; k++)
                {
                    var sum = 0;
                    for (var x = k * Bin; x < (k + 1) * Bin; x++)
                    {
                        var pixel = pixels[row + x];
                        sum += (pixel & 0xFF) + 2 * ((pixel >> 8) & 0xFF) + ((pixel >> 16) & 0xFF);
                    }

                    Profile[y * Bins + k] = sum;
                }
            }

            // 有字：和上一行或下一行在某一段上差出 InkLevels 级（竖着有起伏；纯色、大块同色底和只差一两级的渐变底不算）。
            const int spread = InkLevels * Bin * 4;
            var edge = new bool[height + 1];
            for (var y = 1; y < height; y++)
            {
                for (var k = 0; k < Bins; k++)
                {
                    if (Math.Abs(Profile[y * Bins + k] - Profile[(y - 1) * Bins + k]) > spread)
                    {
                        edge[y] = true;
                        break;
                    }
                }
            }

            Ink = new bool[height];
            for (var y = 0; y < height; y++)
            {
                Ink[y] = edge[y] || edge[y + 1];
            }

            (Lookup, Common) = Table(frame.Hashes, Solid, 0, 1, height);
            StripeLookup = new Dictionary<uint, List<int>>[Stripes];
            StripeCommon = new HashSet<uint>[Stripes];
            for (var s = 0; s < Stripes; s++)
            {
                (StripeLookup[s], StripeCommon[s]) = Table(StripeHashes, StripeSolid, s, Stripes, height);
            }
        }

        public int Bins { get; }

        public int Stripes { get; }

        /// <summary>每行 Bins 段的亮度和（B + 2G + R），按行连着存。</summary>
        public int[] Profile { get; }

        public bool[] Solid { get; }

        public bool[] Ink { get; }

        public uint[] StripeHashes { get; }

        public bool[] StripeSolid { get; }

        /// <summary>整行哈希 → 行号：只收非纯色、在本帧里出现不超过 MaxRepeat 次的行。</summary>
        public Dictionary<uint, List<int>> Lookup { get; }

        /// <summary>在本帧里出现太多次的整行哈希。</summary>
        public HashSet<uint> Common { get; }

        public Dictionary<uint, List<int>>[] StripeLookup { get; }

        public HashSet<uint>[] StripeCommon { get; }

        private static bool Uniform(int[] pixels, int from, int count)
            => pixels.AsSpan(from, count).IndexOfAnyExcept(pixels[from]) < 0;

        /// <summary>hashes 里第 y 行（键 = y × stride + offset）：哈希 → 行号（非纯色、出现不超过 MaxRepeat 次），和出现更多次的哈希。</summary>
        private static (Dictionary<uint, List<int>> Lookup, HashSet<uint> Common) Table(
            uint[] hashes, bool[] solid, int offset, int stride, int height)
        {
            var rows = new Dictionary<uint, List<int>>();
            for (var y = 0; y < height; y++)
            {
                var key = y * stride + offset;
                if (solid[key])
                {
                    continue;
                }

                if (!rows.TryGetValue(hashes[key], out var list))
                {
                    list = [];
                    rows[hashes[key]] = list;
                }

                list.Add(y);
            }

            var common = rows.Where(entry => entry.Value.Count > MaxRepeat).Select(entry => entry.Key).ToHashSet();
            foreach (var hash in common)
            {
                rows.Remove(hash);
            }

            return (rows, common);
        }
    }
}

/// <summary>
/// 准备好的一帧（mac ScrollStitcher.Prepared）：帧和找到的位移，还没接上画布。ScrollCanvas.Prepare 在线程池上算，交给 Apply 接。
/// Quiet：没对上是因为画面没动（光标闪、悬停高亮、工具提示；同 mac 的 .unchanged），接的时候变成 ScrollCanvas.Step。Attempts：每一步投票的最高票。
/// </summary>
public sealed class ScrollPrepared
{
    internal ScrollPrepared(ScrollFrame frame, ScrollStitcher.Match? match, bool quiet, IReadOnlyList<ScrollAttempt> attempts)
    {
        Frame = frame;
        Match = match;
        Quiet = quiet;
        Attempts = attempts;
    }

    public ScrollFrame Frame { get; }

    /// <summary>找到的位移；没对上是 null。</summary>
    internal ScrollStitcher.Match? Match { get; }

    internal bool Quiet { get; }

    internal IReadOnlyList<ScrollAttempt> Attempts { get; }
}

/// <summary>
/// 拍到一半的长截图（REVIEW R43）：拼好的部分存成一串条带，Compose 时才合成一张。每拍拿上一次拼上的那一帧和新帧比（ScrollStitcher.Find，
/// 同 mac 的 reference），它落在长图的哪里记着（_position），两头都能接（同 mac apply()）；和它没有重叠时在整张长图里找（Relocate）。
/// 一拍分两步（PLAN-v51 C1，mac prepare / apply）：Prepare 找位移，只读画布，在线程池上跑；Apply 接上，只在 UI 线程上按截的先后来，
/// 只拷新露出来的那几行（不拷整张长图）。所以条带、高度只在 UI 线程上变，预览随时能取样。
/// </summary>
public sealed class ScrollCanvas
{
    private readonly List<Strip> _strips = new();

    /// <summary>每行几段（分段的哈希按行连着存）。</summary>
    private readonly int _stripes;

    /// <summary>上一次拼上的那一整帧，和它的第 0 行是哪一行（和 Top 同一套行号）。</summary>
    private ScrollFrame _last;
    private int _position;

    /// <param name="first">第一帧。</param>
    /// <param name="maxHeight">最多拼多少行（单测给小的）；宽的选区还要看像素数。</param>
    public ScrollCanvas(ScrollFrame first, int maxHeight = ScrollStitcher.MaxOutputHeight)
    {
        _last = first;
        _stripes = first.Analysis.Stripes;
        Width = first.Width;
        Height = first.Height;
        MaxHeight = Math.Max(first.Height, Math.Min(maxHeight, ScrollStitcher.MaxOutputPixels / first.Width));
        _strips.Add(new Strip(first.Pixels, first.Analysis.StripeHashes, 0, first.Height));
    }

    public int Width { get; }

    public int Height { get; private set; }

    /// <summary>最多拼多少行：30000，再不超过 4000 万像素（同 mac）。</summary>
    public int MaxHeight { get; }

    /// <summary>长图的第 0 行是哪一行：第一帧的顶是 0，往上接时往负数走（预览往回看的位置按它换算，往上接了也不跳）。</summary>
    public int Top { get; private set; }

    /// <summary>最近往哪头接过；还没接过是 null。</summary>
    public ScrollDirection? Grown { get; private set; }

    /// <summary>上一次接的那帧怎样：接上了（图不一定变高：在已经拼好的范围里来回滚只挪位置）、没动、对不上、满了。</summary>
    public ScrollStep Step { get; private set; } = ScrollStep.Unchanged;

    /// <summary>上一次接上的那帧滚了多少（> 0 是往下滚）。</summary>
    public int LastShift { get; private set; }

    /// <summary>上一次拼上的那一整帧（下一帧和它比）。</summary>
    public ScrollFrame Reference => _last;

    /// <summary>上一次接的那帧每一步投票的最高票（诊断日志用）。</summary>
    public IReadOnlyList<ScrollAttempt> LastAttempts { get; private set; } = [];

    /// <summary>接一帧；没接上返回 false，图不变（Step 说为什么）。direction：自动滚动时往哪边滚，手动滚不给（见 Prepare）。</summary>
    public bool Append(ScrollFrame next, ScrollDirection? direction = null) => Apply(Prepare(next, direction));

    /// <summary>
    /// 找这一帧滚了多少（mac prepare）：只读画布，能在线程池上跑。大小不一样、找不到位移算没对上。
    /// direction 只在几个位移一模一样时（一屏全是同一个字）用来挑；往哪头接看位移，不看它。
    /// </summary>
    public ScrollPrepared Prepare(ScrollFrame next, ScrollDirection? direction = null)
    {
        var attempts = new List<ScrollAttempt>();
        var last = _last;
        if (next.Width != Width || next.Height != last.Height || next.Compared != last.Compared)
        {
            return new ScrollPrepared(next, null, false, attempts);
        }

        var match = ScrollStitcher.Find(
            last, next, ScrollStitcher.Heading(direction), attempts, out var quiet,
            () => ScrollStitcher.Relocate(StripeHashes(), Height, _position - Top, last, next, attempts));
        return new ScrollPrepared(next, match, quiet, attempts);
    }

    /// <summary>把准备好的一帧接上画布（mac apply）；准备之后画布不能换过参照帧（ScrollingCapture 一次只准备一帧）。</summary>
    public bool Apply(ScrollPrepared prepared)
    {
        LastAttempts = prepared.Attempts;
        if (prepared.Match is not { } match)
        {
            Step = prepared.Quiet ? ScrollStep.Unchanged : ScrollStep.Lost;
            return false;
        }

        var (last, next) = (_last, prepared.Frame);
        var height = next.Height;
        // 这一帧的第 0 行是长图的第几行：负的 = 往上露出来了，at + height 比长图高 = 往下露出来了。
        var at = _position + match.Dy - Top;
        if (Math.Max(Height, at + height) - Math.Min(at, 0) > MaxHeight)
        {
            Step = ScrollStep.Full;
            return false;
        }

        var head = 0;
        while (head < height && last.Hashes[head] == next.Hashes[head])
        {
            head++;
        }

        var tail = 0;
        while (tail < height && last.Hashes[height - 1 - tail] == next.Hashes[height - 1 - tail])
        {
            tail++;
        }

        if (at < 0)
        {
            // 往上接：新帧顶上露出来的是新内容，重叠部分里对上的第一行往上都算吸顶栏；去掉长图顶上的吸顶栏，接上新帧的吸顶栏连同新内容。
            var header = Math.Min(Math.Max(head, match.First - match.OverlapStart), at + height);
            RemoveTop(header);
            AddTop(next, header - at);
            Grown = ScrollDirection.Up;
        }
        else if (at + height > Height)
        {
            // 往下接：页脚取「首尾原地不变的行」和「对上的最后一行以下」中大的：页脚里有闪烁的光标时前者会估小，估小会在长图中间留下
            // 页脚碎片；估大没关系（多去掉的内容由新帧补回）。
            var footer = Math.Min(Math.Max(tail, match.OverlapEnd - 1 - match.Last), Height - at);
            RemoveBottom(footer);
            AddBottom(next, at + height - Height);
            Grown = ScrollDirection.Down;
        }
        else if (match.Dy < 0 && Grown == ScrollDirection.Down)
        {
            TrimOverscroll(next, Height - at - height, atBottom: true);
        }
        else if (match.Dy > 0 && Grown == ScrollDirection.Up)
        {
            TrimOverscroll(next, at, atBottom: false);
        }

        _last = next;
        _position += match.Dy;
        LastShift = match.Dy;
        Step = ScrollStep.Moved;
        return true;
    }

    /// <summary>
    /// 刚往下接过又往回滚（触控板滚到底的回弹；往上的对称，同 mac apply 的后两支）：长图比这一帧多出来的 extra 行，要是全是纯色
    /// （越界露出来的底色）就去掉，有字的一行都不能少。最末尾和这一帧末尾一样的那几行（页脚）跟着换成这一帧的。
    /// </summary>
    private void TrimOverscroll(ScrollFrame next, int extra, bool atBottom)
    {
        var (kept, blank) = (0, 0);
        foreach (var (pixels, offset) in Rows(atBottom))
        {
            var row = pixels.AsSpan(offset, next.Compared);
            if (blank == 0 && kept < next.Height)
            {
                var same = (atBottom ? next.Height - 1 - kept : kept) * Width;
                if (row.SequenceEqual(next.Pixels.AsSpan(same, next.Compared)))
                {
                    kept++;
                    continue;
                }
            }

            if (blank == extra)
            {
                break;
            }

            if (row.IndexOfAnyExcept(row[0]) >= 0)
            {
                return;
            }

            blank++;
        }

        if (atBottom)
        {
            RemoveBottom(kept + extra);
            AddBottom(next, kept);
        }
        else
        {
            RemoveTop(kept + extra);
            AddTop(next, kept);
        }
    }

    /// <summary>合成一张（完成时调一次）。</summary>
    public ScrollFrame Compose()
    {
        var pixels = new int[Width * Height];
        var offset = 0;
        foreach (var strip in _strips)
        {
            Array.Copy(strip.Pixels, strip.Start * Width, pixels, offset * Width, strip.Rows * Width);
            offset += strip.Rows;
        }

        return new ScrollFrame(Width, Height, pixels, Width - _last.Compared);
    }

    /// <summary>平滑取样时每个输出像素每个方向最多取几个点（4 × 4 = 16 个）。</summary>
    private const int MaxTaps = 4;

    /// <summary>
    /// 预览（PLAN-v9 S11；R106 起照 mac 平滑取样，原来是最近邻）：第 start 起的 count 行缩成 width × height，不拷整张。
    /// 每个输出像素取它在长图里盖住的那一块（宽 Width / width、高 count / height）里均匀撒开的 n × m 个点求平均
    /// （n、m = 那一块的宽、高向上取整，最多 MaxTaps；盖不满一个像素时就是取那一块中心的那个点），B、G、R 各自平均，透明度一律 255
    /// （屏幕 DC 拷出来的 alpha 不可靠，画的时候也不看）。只管缩：比长图宽的 width 会把列重复取，放大交给画的那头（Win2D 线性插值）。
    /// 不加锁：接上画布（Apply）和它都在 UI 线程上。
    /// ponytail: 撒点平均不是严格的面积平均，一块比 4 像素宽时中间有的列 / 行没取到；预览里看不出来，要更清楚再换成按面积加权。
    /// </summary>
    public int[] Sample(int start, int count, int width, int height)
    {
        var result = new int[Math.Max(width, 0) * Math.Max(height, 0)];
        if (width <= 0 || height <= 0 || count <= 0 || Height <= 0)
        {
            return result;
        }

        start = Math.Clamp(start, 0, Height - 1);
        count = Math.Min(count, Height - start);
        var across = Taps(Width, width);
        var down = Taps(count, height);
        var divisor = across * down;
        var columns = new int[width * across];
        for (var x = 0; x < width; x++)
        {
            for (var i = 0; i < across; i++)
            {
                columns[x * across + i] = TapAt(x * across + i, across, Width, width);
            }
        }

        var rows = new int[down][];
        var offsets = new int[down];
        var index = 0;
        var stripRow = 0;
        for (var y = 0; y < height; y++)
        {
            for (var j = 0; j < down; j++)
            {
                // 行号只增不减（TapAt 单调），条带顺着往下找。
                var row = start + TapAt(y * down + j, down, count, height);
                while (stripRow + _strips[index].Rows <= row)
                {
                    stripRow += _strips[index].Rows;
                    index++;
                }

                var strip = _strips[index];
                rows[j] = strip.Pixels;
                offsets[j] = (strip.Start + row - stripRow) * Width;
            }

            for (var x = 0; x < width; x++)
            {
                // 红、蓝打包在一个数里一起加（各占 16 位：MaxTaps² = 16 个点 × 255 放得下；MaxTaps 别超过 16，红那半用无符号右移取）。
                int redBlue = 0, green = 0;
                for (var j = 0; j < down; j++)
                {
                    var pixels = rows[j];
                    var offset = offsets[j];
                    for (var i = 0; i < across; i++)
                    {
                        var pixel = pixels[offset + columns[x * across + i]];
                        redBlue += pixel & 0x00FF00FF;
                        green += (pixel >> 8) & 0xFF;
                    }
                }

                result[y * width + x] = unchecked((int)0xFF000000) | (Average(redBlue >>> 16, divisor) << 16) |
                    (Average(green, divisor) << 8) | Average(redBlue & 0xFFFF, divisor);
            }
        }

        return result;

        static int Average(int sum, int divisor) => (sum + divisor / 2) / divisor;
    }

    /// <summary>source 个像素缩成 output 个时每个输出像素取几个点：盖住的像素数向上取整，1–MaxTaps。</summary>
    private static int Taps(int source, int output)
        => output >= source ? 1 : Math.Min((source + output - 1) / output, MaxTaps);

    /// <summary>
    /// 第 position 个取样点（= 输出像素号 × taps + 这个像素里的第几个点）落在源的第几个像素：均匀撒在那个像素盖住的那一块里，
    /// 取各小段的中点，即 ⌊(position + ½) × source / (taps × output)⌋。随 position 单调不减，总在 [0, source) 里。
    /// </summary>
    private static int TapAt(int position, int taps, int source, int output)
        => (int)((2L * position + 1) * source / (2L * taps * output));

    /// <summary>整张长图每行每段的哈希，按行连着（在长图里找位置用）。</summary>
    private uint[] StripeHashes()
    {
        var result = new uint[Height * _stripes];
        var offset = 0;
        foreach (var strip in _strips)
        {
            var length = strip.Rows * _stripes;
            Array.Copy(strip.Stripes, strip.Start * _stripes, result, offset, length);
            offset += length;
        }

        return result;
    }

    /// <summary>长图一行一行在哪（哪个像素数组、从第几个像素起）：从末尾往上数，或者从顶上往下数。</summary>
    private IEnumerable<(int[] Pixels, int Offset)> Rows(bool fromBottom)
    {
        for (var index = 0; index < _strips.Count; index++)
        {
            var strip = _strips[fromBottom ? _strips.Count - 1 - index : index];
            for (var row = 0; row < strip.Rows; row++)
            {
                yield return (strip.Pixels, (strip.Start + (fromBottom ? strip.Rows - 1 - row : row)) * Width);
            }
        }
    }

    /// <summary>frame 的最后 rows 行接到长图末尾。</summary>
    private void AddBottom(ScrollFrame frame, int rows)
    {
        if (rows > 0)
        {
            _strips.Add(Copy(new Strip(frame.Pixels, frame.Analysis.StripeHashes, frame.Height - rows, rows)));
            Height += rows;
        }
    }

    /// <summary>frame 的头 rows 行接到长图顶上。</summary>
    private void AddTop(ScrollFrame frame, int rows)
    {
        if (rows > 0)
        {
            _strips.Insert(0, Copy(new Strip(frame.Pixels, frame.Analysis.StripeHashes, 0, rows)));
            Height += rows;
            Top -= rows;
        }
    }

    private void RemoveBottom(int rows)
    {
        Height -= rows;
        while (rows > 0)
        {
            var strip = _strips[^1];
            var cut = Math.Min(rows, strip.Rows);
            _strips.RemoveAt(_strips.Count - 1);
            if (cut < strip.Rows)
            {
                _strips.Add(Compact(strip with { Rows = strip.Rows - cut }));
            }

            rows -= cut;
        }
    }

    private void RemoveTop(int rows)
    {
        Height -= rows;
        Top += rows;
        while (rows > 0)
        {
            var strip = _strips[0];
            var cut = Math.Min(rows, strip.Rows);
            _strips.RemoveAt(0);
            if (cut < strip.Rows)
            {
                _strips.Insert(0, Compact(strip with { Start = strip.Start + cut, Rows = strip.Rows - cut }));
            }

            rows -= cut;
        }
    }

    /// <summary>条带切剩不到一半就拷成一份刚好的：不然每拍都留着上一帧整份的像素，拍上百帧能多占好几百 MB。</summary>
    private Strip Compact(Strip strip) => strip.Rows * Width * 2 < strip.Pixels.Length ? Copy(strip) : strip;

    /// <summary>只留这几行的一份。</summary>
    private Strip Copy(Strip strip) => new(
        strip.Pixels.AsSpan(strip.Start * Width, strip.Rows * Width).ToArray(),
        strip.Stripes.AsSpan(strip.Start * _stripes, strip.Rows * _stripes).ToArray(),
        0, strip.Rows);

    /// <summary>长图的一截：像素和每段的哈希（都从第 Start 行起取 Rows 行）。</summary>
    private readonly record struct Strip(int[] Pixels, uint[] Stripes, int Start, int Rows);
}
