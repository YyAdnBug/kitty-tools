// 长截图拼接的逐像素核对和签名兜底（PLAN-v51 C1，照 mac 0.12.0 Screenshot/ScrollOverlap.swift 逐函数搬，规格 reference/mac-0.12/c1-upload-scroll.md A3、A5）：
// - Conflicts：投票挑出来的位移票数接近时，在全宽里找「这个位移解释不了的笔画」——一列行号的差别会淹没在整页重复的文字里，票数看不出来。
// - MatchDisplacement：前面几步都对不上时，按行签名粗筛候选、逐行精扫，再逐像素核对（容得下半个像素的混色）。候选分不清、证据不够都返回
//   null：宁可报对不上也不误接（接错会让长图出现重复的内容、顺序乱掉）。
// 和 mac 不一样的只有一处：像素是一个 int 一点（BGRA 小端），比相等时不看最高的透明度那一字节——屏幕 DC 拷出来的不可靠。
namespace KittyTools.Core;

public static class ScrollOverlap
{
    /// <summary>
    /// 签名认下的位移：b 的第 y 行 = a 的第 y + Dy 行；逐像素的平均误差（每通道 0–255）；逐行签名的加权差；
    /// b 里和 a 有对应行的 [OverlapStart, OverlapEnd)，其中真正对上的第一行、最后一行。
    /// </summary>
    public readonly record struct Result(int Dy, double Error, double Score, int OverlapStart, int OverlapEnd, int First, int Last);

    private const int Partitions = ScrollRowSignatures.Partitions;

    private const int Rgb = 0xFFFFFF;

    /// <summary>
    /// 在两帧（一样大）之间找纵向位移（> 0 是往下滚）。去掉首尾不动的栏（最多各三成）后重叠至少要有四分之一屏：两帧正文完全没重叠时，
    /// 周期性的斑马纹、网格在错的位移上也「像对上」。
    /// </summary>
    public static Result? MatchDisplacement(ScrollFrame a, ScrollFrame b)
    {
        var (sa, sb) = (a.Signatures, b.Signatures);
        var height = a.Height;
        var margins = ScrollRowSignatures.StaticMargins(sa, sb);
        var top = Math.Min(height * 32 / 100, margins.Top);
        var bottom = height - Math.Min(height * 32 / 100, margins.Bottom);
        var work = bottom - top;
        var minOverlap = Math.Max(20, height * 25 / 100);
        var maxDy = work - minOverlap;
        if (work < 32 || maxDy < 2)
        {
            return null;
        }

        var (mask, count) = ScrollRowSignatures.ActiveBands(sa, sb, top, bottom);

        // 逐行签名的加权差：有字、有边的行权重 4，空白行 0.18——留白多的页面上空白对空白处处都低，不能当证据。
        double Score(int dy, int step)
        {
            var (start, end) = (Math.Max(top, top - dy), Math.Min(bottom, bottom - dy));
            if (end - start < minOverlap)
            {
                return double.PositiveInfinity;
            }

            double difference = 0, weights = 0;
            var textured = 0;
            for (var y = start; y < end; y += step)
            {
                var ay = y + dy;
                // 帧的首尾两行：纵向平滑在那里夹到自己，和正文差一行，跳过免得误伤小位移。
                if (y <= 0 || y >= height - 1 || ay <= 0 || ay >= height - 1)
                {
                    continue;
                }

                var ink = sa.Grad[ay] >= 3 || sb.Grad[y] >= 3;
                var weight = ink ? 4.0 : 0.18;
                textured += ink ? 1 : 0;
                difference += ScrollRowSignatures.MaskedDiff(sa, ay, sb, y, mask, count) * weight;
                weights += weight;
            }

            return weights <= 0 || textured < (step >= 3 ? 2 : 3)
                ? double.PositiveInfinity
                : difference / weights * (1.0 + (double)Math.Abs(dy) / (work * 10));
        }

        // 粗扫：每个位移约取 100 行（步长取奇数，免得只采到隔行的底色、或每次都跳过同一段文字），留 8 个互相隔开 8 行以上的。
        var coarse = new List<(int Dy, double Score)>();
        for (var dy = -maxDy; dy <= maxDy; dy++)
        {
            var score = Score(dy, Math.Max(3, (work - Math.Abs(dy)) / 96) | 1);
            if (double.IsFinite(score))
            {
                coarse.Add((dy, score));
            }
        }

        var picks = new List<int>();
        foreach (var (dy, _) in coarse.OrderBy(candidate => candidate.Score).ThenBy(candidate => Math.Abs(candidate.Dy)))
        {
            if (picks.TrueForAll(pick => Math.Abs(pick - dy) >= 8))
            {
                picks.Add(dy);
            }

            if (picks.Count == 8)
            {
                break;
            }
        }

        // 每个候选上下 3 行逐行精扫，留差得够少的。
        var fine = new List<int>();
        foreach (var pick in picks)
        {
            var (best, lowest) = (pick, double.PositiveInfinity);
            for (var dy = Math.Max(-maxDy, pick - 3); dy <= Math.Min(maxDy, pick + 3); dy++)
            {
                var score = Score(dy, 1);
                if (score < lowest)
                {
                    (best, lowest) = (dy, score);
                }
            }

            if (lowest <= 20.0 && fine.TrueForAll(other => Math.Abs(other - best) > 2))
            {
                fine.Add(best);
            }
        }

        // 连上下各一行一起逐像素核对。半像素的混色可能在任一帧：新帧是清晰的那张时，倒过来拿它的相邻行去解释上一帧。
        var scored = new List<(int Dy, double Error, double Score)>();
        foreach (var dy in fine.SelectMany(pick => new[] { pick - 1, pick, pick + 1 }).Where(dy => Math.Abs(dy) <= maxDy).Distinct())
        {
            if (!Conflicts(a, b, top, bottom, dy) &&
                (Verify(a, b, top, bottom, dy, mask) ?? Verify(b, a, top, bottom, -dy, mask)) is { } error)
            {
                scored.Add((dy, error, Score(dy, 1)));
            }
        }

        if (scored.Count == 0)
        {
            return null;
        }

        // 相邻两行的误差可能同为零：按签名的差细分。误差太大是没对上；离它 3 行以上的别的位移和它差不多 = 分不清，
        // 不靠预测、也不按位移大小挑（换方向、一甩变速时会挑错，后面一串跟着错）。
        var chosen = scored.OrderBy(entry => entry.Error).ThenBy(entry => entry.Score).ThenBy(entry => entry.Dy).First();
        if (chosen.Error > 14 ||
            scored.Exists(entry => Math.Abs(entry.Dy - chosen.Dy) > 2 && entry.Error <= chosen.Error + 1.5))
        {
            return null;
        }

        // 重叠取满整帧，first / last 是其中真正对上的首末行（吸顶栏、页脚对不上，落在外面）。
        var (from, to) = (Math.Max(0, -chosen.Dy), Math.Min(height, height - chosen.Dy));
        var matched = Enumerable.Range(from, to - from)
            .Where(y => ScrollRowSignatures.MaskedDiff(sa, y + chosen.Dy, sb, y, mask, count) <= 12)
            .ToList();
        return new Result(chosen.Dy, chosen.Error, chosen.Score, from, to,
            matched.Count > 0 ? matched[0] : from, matched.Count > 0 ? matched[^1] : to - 1);
    }

    /// <summary>
    /// 逐像素核对一个位移：只看有字的行（最多 52 行）、在动的分区（每 2 个像素一点），每点取和 a 同一行、上下各一行、和下一行混一半
    /// 之中最小的误差，丢掉最差的 15% 再平均（每通道 0–255）。证据不够返回 null。
    /// </summary>
    private static double? Verify(ScrollFrame a, ScrollFrame b, int top, int bottom, int dy, int mask)
    {
        var (sa, sb) = (a.Signatures, b.Signatures);
        var (width, height, compared) = (a.Width, a.Height, a.Compared);
        var (start, end) = (Math.Max(top, top - dy), Math.Min(bottom, bottom - dy));
        if (end - start < 16)
        {
            return null;
        }

        var rows = Enumerable.Range(start, end - start).Where(y => sa.Grad[y + dy] >= 2 || sb.Grad[y] >= 2).ToList();
        if (rows.Count == 0)
        {
            return null;
        }

        // 逐分区的包络：每个在动的分区的亮度要落在 a 相邻三行之间。稀疏的笔画在错的位移上落到别的分区、那里是空白，逐分区看才拦得住
        // （只看一行的总亮度会被「每行笔画数差不多」骗过）。三分之二的行要过。
        var active = Enumerable.Range(0, Partitions).Where(band => (mask & (1 << band)) != 0).ToList();
        int counted = 0, passed = 0;
        foreach (var y in rows)
        {
            var ay = y + dy;
            if (ay < 1 || ay + 1 >= height)
            {
                continue;
            }

            counted++;
            var outside = 0;
            foreach (var band in active)
            {
                var value = sb.Bands[y * Partitions + band];
                var (above, same, below) = (sa.Bands[(ay - 1) * Partitions + band], sa.Bands[ay * Partitions + band], sa.Bands[(ay + 1) * Partitions + band]);
                outside += Math.Max(0, Math.Max(Math.Min(above, Math.Min(same, below)) - value, value - Math.Max(above, Math.Max(same, below))));
            }

            passed += outside <= active.Count * 6 ? 1 : 0;
        }

        if (counted < 3 || passed * 3 < counted * 2)
        {
            return null;
        }

        var x0 = Math.Min(4, Math.Max(1, compared / 16));
        var span = Math.Max(16, compared - x0);
        var columns = new List<int>();
        foreach (var band in active)
        {
            // 取密一点：稀疏的笔画、行号这种很窄的区别，取稀了会整段漏掉，错的位移也算成 0。
            for (var x = x0 + span * band / Partitions; x < Math.Min(compared, x0 + span * (band + 1) / Partitions); x += 2)
            {
                columns.Add(x);
            }
        }

        if (columns.Count == 0)
        {
            columns = [compared * 30 / 100, compared * 50 / 100, compared * 70 / 100];
        }

        if (rows.Count > 52)
        {
            var step = rows.Count / 52.0;
            rows = Enumerable.Range(0, 52).Select(k => rows[(int)(k * step)]).ToList();
        }

        // 有区分度的点（落在笔画、色块的边上的）至少 8 个、九成要吻合。只看它们：大片一样的底色（白、浅灰、深色都一样）在哪个位移都相同，
        // 算进分母会把错的位移放过。
        var (pa, pb) = (a.Pixels, b.Pixels);
        var errors = new int[rows.Count * columns.Count];
        int index = 0, distinctive = 0, exact = 0;
        foreach (var y in rows)
        {
            var row = y * width;
            var at = (y + dy) * width;
            var (above, below) = (Math.Max(0, y + dy - 1) * width, Math.Min(height - 1, y + dy + 1) * width);
            foreach (var x in columns)
            {
                var (pixel, same, next) = (pb[row + x], pa[at + x], pa[below + x]);
                var error = Distance(same, pixel);
                if (error > 2)
                {
                    error = Math.Min(
                        Math.Min(error, Distance(Middle(same, next), pixel) + 2),
                        Math.Min(Distance(pa[above + x], pixel), Distance(next, pixel)) + 3);
                }

                errors[index++] = Math.Min(255, error / 3);
                if (Stroke(pa, at, x, compared) || Stroke(pb, row, x, compared))
                {
                    distinctive++;
                    exact += error < 3 ? 1 : 0;
                }
            }
        }

        if (distinctive < 8 || exact * 10 < distinctive * 9)
        {
            return null;
        }

        Array.Sort(errors);
        return errors.Take(Math.Max(1, errors.Length * 85 / 100)).Average();
    }

    /// <summary>
    /// 这个位移有没有解释不了的笔画（[start, end) 是在动的那一段）：隔得够远的两行里各有至少两点对不上才算，容许光标闪一下。
    /// 原地没动的（侧栏）、和相邻行混了一半的（两帧都可能停在半个像素上）、只挪了几行的列（框进来的浮动滚动条）不算。
    /// 重叠的首尾各跳过一行（混色会带进表头）。
    /// </summary>
    public static bool Conflicts(ScrollFrame a, ScrollFrame b, int start, int end, int dy)
    {
        var (width, pa, pb) = (a.Width, a.Pixels, b.Pixels);
        var (from, to) = (Math.Max(start, start - dy) + 1, Math.Min(end, end - dy) - 1);
        var gap = Math.Max(8, (to - from) / 5);

        // 这一列原地变过的行超过在动那一段的二十分之一才算正文；只在发现对不上时才数，数过的记着。
        var moving = new bool?[a.Compared];
        bool Moves(int x)
        {
            if (moving[x] is { } known)
            {
                return known;
            }

            var changed = 0;
            for (var y = start; y < end && changed <= (end - start) / 20; y++)
            {
                changed += ((pa[y * width + x] ^ pb[y * width + x]) & Rgb) != 0 ? 1 : 0;
            }

            var moves = changed > (end - start) / 20;
            moving[x] = moves;
            return moves;
        }

        int? seen = null;
        for (var y = from; y < to; y++)
        {
            if (seen is { } earlier && y - earlier < gap)
            {
                continue;
            }

            var (row, at) = (y * width, (y + dy) * width);
            var different = 0;
            for (var x = 0; x < a.Compared && different < 2; x++)
            {
                var (old, fresh) = (pa[at + x], pb[row + x]);
                // 三个通道合计容许 24 级的抗锯齿差别。
                if (Distance(old, fresh) <= 24 ||
                    (((old ^ pb[at + x]) & Rgb) == 0 && ((fresh ^ pa[row + x]) & Rgb) == 0) ||
                    Distance(fresh, Middle(old, pa[at - width + x])) <= 24 || Distance(fresh, Middle(old, pa[at + width + x])) <= 24 ||
                    Distance(old, Middle(fresh, pb[row - width + x])) <= 24 || Distance(old, Middle(fresh, pb[row + width + x])) <= 24 ||
                    !Moves(x))
                {
                    continue;
                }

                different++;
            }

            if (different >= 2)
            {
                if (seen is not null)
                {
                    return true;
                }

                seen = y;
            }
        }

        return false;
    }

    /// <summary>两点三个通道差的和（不看透明度）。</summary>
    private static int Distance(int p, int q)
        => Math.Abs((p & 0xFF) - (q & 0xFF)) + Math.Abs(((p >> 8) & 0xFF) - ((q >> 8) & 0xFF)) + Math.Abs(((p >> 16) & 0xFF) - ((q >> 16) & 0xFF));

    /// <summary>两点逐通道的平均（往下取整）。</summary>
    private static int Middle(int p, int q) => (p & q) + (((p ^ q) >> 1) & 0x7F7F7F);

    /// <summary>这一点在不在笔画、色块的边上：和左邻或右邻三个通道的和差出 24 以上（每通道约 8 级）。不看绝对颜色。</summary>
    private static bool Stroke(int[] pixels, int row, int x, int compared)
    {
        static int Sum(int pixel) => (pixel & 0xFF) + ((pixel >> 8) & 0xFF) + ((pixel >> 16) & 0xFF);
        var own = Sum(pixels[row + x]);
        return Math.Abs(own - Sum(pixels[row + Math.Max(0, x - 1)])) > 24 ||
            Math.Abs(own - Sum(pixels[row + Math.Min(compared - 1, x + 1)])) > 24;
    }
}
