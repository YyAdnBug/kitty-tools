// 便签里的任务和列表（PLAN-v13 第 1 批，照 mac Notes/NoteTasks.swift）：全是纯函数，编辑器只管调。
// - 存储：正文里任务就是行首的五个方框之一（前面可以有空格 / Tab 缩进）：☐ 待办、◧ 进行中、▣ 紧急、☑ 完成、☒ 取消。
//   方框后面得是一个空格或者行尾（「☐abc」不算），行中间的方框不算。无序列表项是「- 」「* 」「+ 」开头，有序的是「1. 」「1) 」。
// - 改字的几件事都写成「这一行（或选区碰到的那几行）+ 光标在哪 → 换哪几段、换成什么、换完选区在哪」（Change），位置都是 UTF-16 的、
//   相对给进来的那段文字的开头：Ctrl+T 切换（Toggle）、改状态（SetState）、回车续行和空项退出（Newline）、Tab / Shift+Tab 缩进（Indent）、
//   打出「- [ ]」再按空格的自动转换（Shorthand）。
// - 有序列表插进、删掉一行后跟上编号（Renumber，PLAN-v57 R326，照 mac 2026-12-17 C6 和评审后的 b2b374e7）。
// - 和 Markdown 互转（导出导入用）：「☐ 」↔「- [ ] 」、「◧ 」↔「- [/] 」、「▣ 」↔「- [!] 」、「☑ 」↔「- [x] 」、「☒ 」↔「- [-] 」，
//   缩进和换行符原样；代码块里的行不换。
// - 任务进度（做完几条 / 共几条）：做完 = 完成，共 = 除了取消的全部；只有取消的没有进度。
// 完成 / 取消算「关掉了」（内容划线变淡）；点方框：待办 / 进行中 / 紧急 → 完成，完成 / 取消 → 待办。
using System.Text;

namespace KittyTools.Core.Notes;

public enum NoteTaskState
{
    Todo,
    Doing,
    Urgent,
    Done,
    Cancelled,
}

public static class NoteTasks
{
    public static readonly NoteTaskState[] AllStates =
        { NoteTaskState.Todo, NoteTaskState.Doing, NoteTaskState.Urgent, NoteTaskState.Done, NoteTaskState.Cancelled };

    public static char Character(NoteTaskState state) => state switch
    {
        NoteTaskState.Todo => '☐',
        NoteTaskState.Doing => '◧',
        NoteTaskState.Urgent => '▣',
        NoteTaskState.Done => '☑',
        _ => '☒',
    };

    public static string Title(NoteTaskState state) => state switch
    {
        NoteTaskState.Todo => T("待办"),
        NoteTaskState.Doing => T("进行中"),
        NoteTaskState.Urgent => T("紧急"),
        NoteTaskState.Done => T("完成"),
        _ => T("取消"),
    };

    /// <summary>Markdown 的方括号里那个字。</summary>
    public static char Markdown(NoteTaskState state) => state switch
    {
        NoteTaskState.Todo => ' ',
        NoteTaskState.Doing => '/',
        NoteTaskState.Urgent => '!',
        NoteTaskState.Done => 'x',
        _ => '-',
    };

    public static bool IsClosed(NoteTaskState state) => state is NoteTaskState.Done or NoteTaskState.Cancelled;

    public static bool CountsAsProgress(NoteTaskState state) => state != NoteTaskState.Cancelled;

    public static NoteTaskState? StateOf(char box) => box switch
    {
        '☐' => NoteTaskState.Todo,
        '◧' => NoteTaskState.Doing,
        '▣' => NoteTaskState.Urgent,
        '☑' => NoteTaskState.Done,
        '☒' => NoteTaskState.Cancelled,
        _ => null,
    };

    /// <summary>Markdown 方括号里那个字 → 状态（大小写都认 x）。</summary>
    public static NoteTaskState? StateOfMarkdown(char mark) => char.ToLowerInvariant(mark) switch
    {
        ' ' => NoteTaskState.Todo,
        '/' => NoteTaskState.Doing,
        '!' => NoteTaskState.Urgent,
        'x' => NoteTaskState.Done,
        '-' => NoteTaskState.Cancelled,
        _ => null,
    };

    public enum LeadKind
    {
        Task,
        Bullet,
        Ordered,
    }

    /// <summary>行首（缩进之后）的列表标记。Task 带 State；Bullet 带 Symbol（- * +）；Ordered 带 Number 和 Symbol（. 或 )）。</summary>
    public readonly record struct Lead(LeadKind Kind, NoteTaskState State = NoteTaskState.Todo, char Symbol = '\0', int Number = 0);

    /// <summary>一行开头的列表标记（位置是 UTF-16 的、相对行首）。</summary>
    public readonly record struct Prefix(int Indent, Lead Lead, int MarkerLength, bool HasSpace)
    {
        /// <summary>标记（连后面的空格）到哪为止 = 内容从哪开始。</summary>
        public int ContentStart => Indent + MarkerLength + (HasSpace ? 1 : 0);
    }

    public readonly record struct Replacement(NoteRange Range, string Text);

    /// <summary>一次改动：若干处替换（从前到后、互不相交，位置都是改之前的）和改完之后的选区。</summary>
    public sealed record Change(IReadOnlyList<Replacement> Replacements, NoteRange Selection)
    {
        /// <summary>把改动用到 text 上（从后往前换，位置都是改之前的）。</summary>
        public string Apply(string text)
        {
            var builder = new StringBuilder(text);
            for (var index = Replacements.Count - 1; index >= 0; index--)
            {
                var replacement = Replacements[index];
                builder.Remove(replacement.Range.Location, replacement.Range.Length);
                builder.Insert(replacement.Range.Location, replacement.Text);
            }

            return builder.ToString();
        }
    }

    // ---- 认标记 ----

    public static Prefix? PrefixOf(string line)
    {
        var indent = 0;
        while (indent < line.Length && line[indent] is ' ' or '\t')
        {
            indent++;
        }

        if (indent >= line.Length)
        {
            return null;
        }

        var first = line[indent];
        char? follower = indent + 1 < line.Length ? line[indent + 1] : null;
        if (StateOf(first) is { } state)
        {
            if (follower is not null && follower != ' ')
            {
                return null;
            }

            return new Prefix(indent, new Lead(LeadKind.Task, state), 1, follower is not null);
        }

        if (first is '-' or '*' or '+')
        {
            return follower == ' ' ? new Prefix(indent, new Lead(LeadKind.Bullet, Symbol: first), 1, true) : null;
        }

        var digits = 0;
        while (indent + digits < line.Length && char.IsAsciiDigit(line[indent + digits]))
        {
            digits++;
        }

        var end = indent + digits;
        if (digits is < 1 or > 9 || end + 1 >= line.Length || line[end + 1] != ' ' || line[end] is not ('.' or ')'))
        {
            return null;
        }

        var number = 0;
        for (var index = indent; index < end; index++)
        {
            number = number * 10 + (line[index] - '0');
        }

        return new Prefix(indent, new Lead(LeadKind.Ordered, Symbol: line[end], Number: number), digits + 1, true);
    }

    /// <summary>这一行是任务的话，方框那个字在第几个位置；不是任务给 null。</summary>
    public static int? Box(string line)
        => PrefixOf(line) is { Lead.Kind: LeadKind.Task } prefix ? prefix.Indent : null;

    public static NoteTaskState? StateOfLine(string line)
        => PrefixOf(line) is { Lead.Kind: LeadKind.Task } prefix ? prefix.Lead.State : null;

    /// <summary>点方框：待办 / 进行中 / 紧急 → 完成；完成 / 取消 → 待办。</summary>
    public static char Flipped(char box)
        => StateOf(box) is { } state ? Character(IsClosed(state) ? NoteTaskState.Todo : NoteTaskState.Done) : box;

    private static bool IsBlank(string line) => line.All(ch => ch is ' ' or '\t');

    private static int IndentOf(string line)
    {
        var indent = 0;
        while (indent < line.Length && line[indent] is ' ' or '\t')
        {
            indent++;
        }

        return indent;
    }

    // ---- Ctrl+T 和「任务状态」----

    /// <summary>Ctrl+T：block 是选区碰到的那几行（不含最后一行的换行），selection 相对 block 的开头。都已经是任务 → 都去掉标记；
    /// 否则把还不是任务的变成待办（「- 」「* 」「+ 」换成 ☐，别的在缩进后面加「☐ 」）。选了好几行时空行不动；只有一行时空行也变。</summary>
    public static Change? Toggle(string block, NoteRange selection)
    {
        var lines = LinesInBlock(block);
        var candidates = lines.Count == 1 ? lines : lines.Where(line => !IsBlank(line.Text)).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var prefixes = candidates.Select(line => PrefixOf(line.Text)).ToList();
        var allTasks = prefixes.All(prefix => prefix is { Lead.Kind: LeadKind.Task });
        var replacements = new List<Replacement>();
        for (var index = 0; index < candidates.Count; index++)
        {
            var line = candidates[index];
            var prefix = prefixes[index];
            if (allTasks && prefix is { } task)
            {
                replacements.Add(new Replacement(
                    new NoteRange(line.Start + task.Indent, task.ContentStart - task.Indent), string.Empty));
            }
            else if (prefix is { Lead.Kind: LeadKind.Task })
            {
                continue;
            }
            else if (prefix is { Lead.Kind: LeadKind.Bullet } bullet)
            {
                replacements.Add(new Replacement(new NoteRange(line.Start + bullet.Indent, 1),
                    Character(NoteTaskState.Todo).ToString()));
            }
            else
            {
                replacements.Add(new Replacement(new NoteRange(line.Start + IndentOf(line.Text), 0),
                    $"{Character(NoteTaskState.Todo)} "));
            }
        }

        return replacements.Count == 0 ? null : new Change(replacements, Mapped(selection, replacements));
    }

    /// <summary>右键菜单「任务状态 ›」：把选区碰到的每一行改成 state。一行都不用改时给 null。</summary>
    public static Change? SetState(NoteTaskState state, string block, NoteRange selection)
    {
        var lines = LinesInBlock(block);
        var candidates = lines.Count == 1 ? lines : lines.Where(line => !IsBlank(line.Text)).ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var replacements = new List<Replacement>();
        foreach (var line in candidates)
        {
            var prefix = PrefixOf(line.Text);
            if (prefix is { Lead.Kind: LeadKind.Task } task)
            {
                if (task.Lead.State == state)
                {
                    continue;
                }

                replacements.Add(new Replacement(new NoteRange(line.Start + task.Indent, 1), Character(state).ToString()));
            }
            else if (prefix is { Lead.Kind: LeadKind.Bullet } bullet)
            {
                replacements.Add(new Replacement(new NoteRange(line.Start + bullet.Indent, 1), Character(state).ToString()));
            }
            else
            {
                var indent = prefix?.Indent ?? IndentOf(line.Text);
                replacements.Add(new Replacement(new NoteRange(line.Start + indent, 0), $"{Character(state)} "));
            }
        }

        return replacements.Count == 0 ? null : new Change(replacements, Mapped(selection, replacements));
    }

    /// <summary>选区碰到的每一行是任务的话，都是同一种状态时给那种；没有任务、或不一样给 null。</summary>
    public static NoteTaskState? StateIn(string block, NoteRange selection)
    {
        NoteTaskState? found = null;
        foreach (var (start, contentsEnd, _) in NoteText.Lines(block))
        {
            var lineRange = NoteRange.Of(start, contentsEnd);
            var touched = selection.Length == 0
                ? lineRange.Contains(selection.Location) || selection.Location == lineRange.End
                : lineRange.Intersection(selection).Length > 0;
            if (!touched || StateOfLine(block[start..contentsEnd]) is not { } state)
            {
                continue;
            }

            if (found is not null && found != state)
            {
                return null;
            }

            found = state;
        }

        return found;
    }

    /// <summary>选区经过这些替换之后在哪（光标停在插入点上时挪到插进去的字后面；一段选区的开头停在插入点上时不挪）。</summary>
    public static NoteRange Mapped(NoteRange selection, IReadOnlyList<Replacement> replacements)
    {
        var start = MappedPosition(selection.Location, replacements, staysBeforeInsertion: selection.Length > 0);
        var end = MappedPosition(selection.End, replacements, staysBeforeInsertion: false);
        return new NoteRange(start, Math.Max(end - start, 0));
    }

    public static int MappedPosition(int position, IReadOnlyList<Replacement> replacements, bool staysBeforeInsertion)
    {
        var shift = 0;
        foreach (var replacement in replacements)
        {
            var range = replacement.Range;
            var added = replacement.Text.Length;
            if (position > range.End || (position == range.End && (range.Length > 0 || !staysBeforeInsertion)))
            {
                shift += added - range.Length;
            }
            else if (position > range.Location)
            {
                return range.Location + shift + added;
            }
            else
            {
                break;
            }
        }

        return position + shift;
    }

    // ---- 回车、Tab、自动转换 ----

    /// <summary>回车（没有选区时）：列表行、任务行下一行带同样的标记（任务一律「☐ 」，有序是下一个数字），保留缩进；
    /// 空的列表项 / 空任务：去掉这一行的标记（留着缩进）。不是列表行、光标在标记前面：null = 照常换行。</summary>
    public static Change? Newline(string line, int caret)
    {
        if (PrefixOf(line) is not { } prefix || caret < prefix.ContentStart || caret > line.Length)
        {
            return null;
        }

        if (line.Skip(prefix.ContentStart).All(ch => ch is ' ' or '\t'))
        {
            return new Change(
                new[] { new Replacement(new NoteRange(prefix.Indent, line.Length - prefix.Indent), string.Empty) },
                new NoteRange(prefix.Indent, 0));
        }

        var marker = prefix.Lead.Kind switch
        {
            LeadKind.Task => $"{Character(NoteTaskState.Todo)} ",
            LeadKind.Bullet => $"{prefix.Lead.Symbol} ",
            // 带前导零的（「01.」）续出来的也补零
            _ => $"{Padded(prefix.Lead.Number + 1, prefix.Lead.Number, prefix.MarkerLength - 1)}{prefix.Lead.Symbol} ",
        };
        var inserted = "\n" + line[..prefix.Indent] + marker;
        return new Change(
            new[] { new Replacement(new NoteRange(caret, 0), inserted) },
            new NoteRange(caret + inserted.Length, 0));
    }

    public const int IndentWidth = 2;

    /// <summary>Tab / Shift+Tab（没有选区时）：列表行缩进 / 退回一级。不是列表行：null = 照常。没有缩进可退：空改动（吞掉这一下）。</summary>
    public static Change? Indent(string line, int caret, bool outdent)
    {
        if (PrefixOf(line) is null)
        {
            return null;
        }

        if (!outdent)
        {
            return new Change(
                new[] { new Replacement(new NoteRange(0, 0), new string(' ', IndentWidth)) },
                new NoteRange(caret + IndentWidth, 0));
        }

        var spaces = 0;
        while (spaces < line.Length && line[spaces] == ' ')
        {
            spaces++;
        }

        var removed = line.Length > 0 && line[0] == '\t' ? 1 : Math.Min(spaces, IndentWidth);
        if (removed == 0)
        {
            return new Change(Array.Empty<Replacement>(), new NoteRange(caret, 0));
        }

        return new Change(
            new[] { new Replacement(new NoteRange(0, removed), string.Empty) },
            new NoteRange(Math.Max(caret - removed, 0), 0));
    }

    /// <summary>打字自动转换：行首（缩进之后）已经是「- [ ]」、光标紧跟在后面时按空格——换成方框 + 空格。</summary>
    public static Change? Shorthand(string line, int caret)
    {
        var indent = IndentOf(line);
        if (caret != indent + 5 || line.Length < caret)
        {
            return null;
        }

        var typed = line.Substring(indent, 5);
        if (typed[0] is not ('-' or '*' or '+') || typed[1] != ' ' || typed[2] != '[' || typed[4] != ']')
        {
            return null;
        }

        if (StateOfMarkdown(typed[3]) is not { } state)
        {
            return null;
        }

        return new Change(
            new[] { new Replacement(new NoteRange(indent, 5), $"{Character(state)} ") },
            new NoteRange(indent + 2, 0));
    }

    // ---- 和 Markdown 互转 ----

    /// <summary>正文 → Markdown：任务行的方框换成「- [ ]」等，代码块里的行不换。</summary>
    public static string MarkdownFromBody(string body)
    {
        var blocks = CodeBlocks(body);
        return MapLines(body, blocks, line =>
            PrefixOf(line) is { Lead.Kind: LeadKind.Task } prefix
                ? new Replacement(new NoteRange(prefix.Indent, 1), $"- [{Markdown(prefix.Lead.State)}]")
                : null);
    }

    /// <summary>Markdown → 正文：行首的「- [ ]」等（`*` `+` 开头也算，后面得是空格或行尾）换成方框；代码块里的行不换。</summary>
    public static string BodyFromMarkdown(string markdown)
    {
        var blocks = CodeBlocks(markdown);
        return MapLines(markdown, blocks, line =>
        {
            var indent = IndentOf(line);
            if (line.Length < indent + 5 || (line.Length != indent + 5 && line[indent + 5] != ' '))
            {
                return null;
            }

            var typed = line.Substring(indent, 5);
            if (typed[0] is not ('-' or '*' or '+') || typed[1] != ' ' || typed[2] != '[' || typed[4] != ']' ||
                StateOfMarkdown(typed[3]) is not { } state)
            {
                return null;
            }

            return new Replacement(new NoteRange(indent, 5), Character(state).ToString());
        });
    }

    private static IReadOnlyList<NoteMarkdown.CodeBlock> CodeBlocks(string text)
        => text.Contains("```", StringComparison.Ordinal) || text.Contains("~~~", StringComparison.Ordinal)
            ? NoteMarkdown.CodeBlocks(text)
            : Array.Empty<NoteMarkdown.CodeBlock>();

    private static string MapLines(string text, IReadOnlyList<NoteMarkdown.CodeBlock> blocks, Func<string, Replacement?> change)
    {
        var result = new StringBuilder(text.Length + 16);
        var location = 0;
        while (location < text.Length)
        {
            var (start, end, contentsEnd) = NoteText.Line(text, location);
            var line = text[start..contentsEnd];
            if (NoteMarkdown.RoleAt(start, blocks) is null && change(line) is { } replacement)
            {
                line = line[..replacement.Range.Location] + replacement.Text + line[replacement.Range.End..];
            }

            result.Append(line).Append(text, contentsEnd, end - contentsEnd);
            location = end;
        }

        return result.ToString();
    }

    /// <summary>把 block 拆成行（每行的 Start 相对 block 的开头；不含行尾的换行；block 以换行结尾时后面的空行也算一行）。</summary>
    private static List<(int Start, string Text)> LinesInBlock(string block)
    {
        var lines = new List<(int Start, string Text)>();
        var location = 0;
        do
        {
            var (start, end, contentsEnd) = NoteText.Line(block, location);
            lines.Add((start, block[start..contentsEnd]));
            if (end == block.Length && contentsEnd < end)
            {
                lines.Add((end, string.Empty));
            }

            location = end;
        }
        while (location < block.Length);

        return lines;
    }

    // ---- 有序列表跟上编号 ----

    /// <summary>往前、往后各最多看几行。</summary>
    private const int Lookaround = 2000;

    /// <summary>一行只看开头几个字（缩进 + 序号都在里面）。</summary>
    private const int HeadLimit = 64;

    /// <summary>序号最多九位（同 PrefixOf）。</summary>
    private const int MaxNumber = 999_999_999;

    /// <summary>一行开头的有序项：缩进多长、几、数字几位、内容从哪开始（都相对行首）。</summary>
    private readonly record struct ListItem(int Indent, int Number, int Digits, int ContentStart);

    /// <summary>
    /// 把 text（改之前的正文）里的 range 换成 inserted 之后，有序列表要跟着改的编号：只换数字，位置相对**改之后**的正文，都在换进来的字后面。
    /// 没有要改的给空的。规矩（mac NoteTasks.renumber）：
    /// - 只在改动动了列表的结构时才算：跨了行（换掉的或换进来的字里有换行），或者碰到的那一行的序号（是不是有序项、缩进、数字）变了；
    ///   只在一行的内容里打字、删字不算——不然一个本来就编得不连续的列表，在里面随便打个字整列都被改掉。
    /// - 同一缩进的有序项算一组，中间夹着缩进更深的行（子列表、续写的段落）不断开；空行、缩进不比它深的别的行（段落、无序项、任务）断开；
    ///   更浅的有序项断开更深的组。
    /// - 改动后面、同一组里的项接着前一项往下编，**只编这次碰到的那几个缩进层**（改之前、改之后碰到的行里有序项的缩进）：没碰过的子列表
    ///   （故意从 5 起、跳着编的）原样留着。序号是这次打的（手打的、回车续出来的、粘进来的）照用。前面没有同组的项时，接着改之前碰到的行里
    ///   这个缩进的第一项的编号（删掉开头的「1.」那一行，下面的「2.」变「1.」；每个缩进只用一次）；Tab / Shift+Tab 挪到另一层、前面没有同组的，从 1 起。
    /// - 带前导零的（「01.」）按原来的位数补零。前后看到的这几行里有代码块的围栏就不动；改在代码块里的由调用方挡掉。
    /// ponytail: 往前、往后各最多看 Lookaround 行；一行只看开头 HeadLimit 个字（缩进超过五十几个的列表项认不出来）。
    /// </summary>
    public static IReadOnlyList<Replacement> Renumber(string text, NoteRange range, string inserted)
    {
        var none = Array.Empty<Replacement>();
        if (range.Location < 0 || range.End > text.Length)
        {
            return none;
        }

        // 只改了一行、挪了缩进（Tab / Shift+Tab）的那一项到了哪一层：前面没有同组的项时从 1 起
        int? moved = null;
        if (!HasBreak(text.AsSpan(range.Location, range.Length)) && !HasBreak(inserted))
        {
            // 只改了一行：序号没变就不算。改的地方离行首比 HeadLimit 还远，序号一定没变
            if (NearLineStart(text, range.Location) is not { } start)
            {
                return none;
            }

            var old = ItemOf(Head(text, start).Text);
            var now = ItemOf(NoteText.SafePrefix(string.Concat(text.AsSpan(start, range.Location - start), inserted, Head(text, range.End).Text), HeadLimit));
            if (old == now)
            {
                return none;
            }

            moved = old is { } was && now is { } become && was.Indent != become.Indent ? become.Indent : null;
        }

        var touched = NoteText.LineRange(text, range);
        // 往前、往后看到整个断开的那一行（空行、不缩进的别的行）为止
        var windowStart = touched.Location;
        for (var looked = 0; windowStart > 0 && looked < Lookaround; looked++)
        {
            var previous = NoteText.Line(text, windowStart - 1).Start;
            var line = Head(text, previous);
            if (IsFence(line.Text))
            {
                return none;
            }

            if (BreaksAll(line))
            {
                break;
            }

            windowStart = previous;
        }

        var windowEnd = touched.End;
        for (var looked = 0; windowEnd < text.Length && looked < Lookaround; looked++)
        {
            var line = Head(text, windowEnd);
            if (IsFence(line.Text))
            {
                return none;
            }

            if (BreaksAll(line))
            {
                break;
            }

            windowEnd = NoteText.Line(text, windowEnd).End;
        }

        // 改之前碰到的行里、序号被删掉 / 改掉的（序号不在改动前面）那些项，每个缩进的第一项是几：删掉开头那项时下面的接着它。
        // 序号在改动前面的项还在，不算（在它后面插一个空行，下面那项不该变成 1）。同时记下这些行里有序项的缩进：这几层要重编
        var hint = new Dictionary<int, int>();
        var touchedIndents = new HashSet<int>();
        // 改之前碰到的行里最浅的缩进（空行不算）：只删了几整行时，删的那一处后面那一行比它深的话是没碰过的子列表
        var shallowest = int.MaxValue;
        for (var position = touched.Location; position < touched.End;)
        {
            var line = Head(text, position);
            if (IsFence(line.Text))
            {
                return none;
            }

            if (!IsBlankLine(line))
            {
                shallowest = Math.Min(shallowest, IndentOf(line.Text));
            }

            if (ItemOf(line.Text) is { } item)
            {
                touchedIndents.Add(item.Indent);
                if (position + item.Indent >= range.Location)
                {
                    hint.TryAdd(item.Indent, item.Number);
                }
            }

            position = NoteText.Line(text, position).End;
        }

        // 改之后的这几行
        var window = string.Concat(text.AsSpan(windowStart, range.Location - windowStart), inserted, text.AsSpan(range.End, windowEnd - range.End));
        var edit = new NoteRange(range.Location - windowStart, inserted.Length);
        // 改之后碰到的行（光是删掉的话是删的那一处所在的行）；改之前碰到的那几行在改之后到哪为止（这之后的行都是原样留下的）
        var edited = NoteText.LineRange(window, edit);
        var untouched = touched.End - range.End + edit.End;
        var last = new Dictionary<int, int>();
        var result = new List<Replacement>();
        for (var position = 0; position < window.Length;)
        {
            var row = NoteRange.Of(position, NoteText.Line(window, position).End);
            position = row.End;
            var line = Head(window, row.Location);
            if (IsFence(line.Text))
            {
                return none;
            }

            if (IsBlankLine(line))
            {
                last.Clear();
                continue;
            }

            if (ItemOf(line.Text) is not { } item)
            {
                var indent = IndentOf(line.Text);
                DropDeeper(last, indent - 1);
                // 改动后面原样留下的、不比它深的别的行：那几层的组断了，删掉的那项的编号不再往后带
                if (row.Location >= untouched)
                {
                    DropDeeper(hint, indent - 1);
                }

                continue;
            }

            DropDeeper(last, item.Indent);
            // 改动后面原样留下的更浅的有序项：更深那几层删掉的项的编号作废（后面的子列表本来就在这一项底下，是另一组）。
            // 这次挪了缩进的那一项不算（Shift+Tab 退出来的那项底下，原来的兄弟接着从 1 起）
            if (row.Location >= untouched)
            {
                DropDeeper(hint, item.Indent);
            }

            // 改之后碰到的行也算这一层被碰过；只删了东西时删的那一处所在的行，比删掉的那几行还深的不算（删掉「2. b」，原来在它
            // 底下、现在接到「1. a」底下的子列表没被碰过）
            if ((row.Intersection(edited).Length > 0 || row.Contains(edit.Location)) && (edit.Length > 0 || item.Indent <= shallowest))
            {
                touchedIndents.Add(item.Indent);
            }

            var markerStart = row.Location + item.Indent;
            var markerEnd = row.Location + item.ContentStart;
            // 改动碰到了「数字. 」那一段：这次打的序号，照用
            var typed = edit.Length > 0
                ? edit.Location < markerEnd && edit.End > markerStart
                : edit.Location > markerStart && edit.Location <= markerEnd;
            // 序号在改动开头前面的（改在这一行的内容里）不动：换的位数一变，前面的光标就错位了；这次没碰到的缩进层不动
            if (markerStart < edit.Location || typed || !touchedIndents.Contains(item.Indent))
            {
                last[item.Indent] = item.Number;
                continue;
            }

            int? expected = last.TryGetValue(item.Indent, out var before) ? before + 1 : null;
            if (expected is null && hint.Remove(item.Indent, out var first))
            {
                expected = first;
            }

            // Tab / Shift+Tab 挪到另一层、前面没有同组的项：新子列表的第一项从 1 起
            if (expected is null && item.Indent == moved && row.Contains(edit.Location))
            {
                expected = 1;
            }

            var number = expected is { } next && next <= MaxNumber ? next : item.Number;
            last[item.Indent] = number;
            if (number != item.Number)
            {
                result.Add(new Replacement(new NoteRange(windowStart + markerStart, item.Digits), Padded(number, item.Number, item.Digits)));
            }
        }

        return result;
    }

    /// <summary>算好的编号还没落下、又来了一次改字（range 换成 inserted 个字）：在它后面的跟着挪；碰到了哪一个就整份作废。</summary>
    public static IReadOnlyList<Replacement> Shifted(IReadOnlyList<Replacement> numbers, NoteRange range, int inserted)
    {
        var shifted = new List<Replacement>(numbers.Count);
        foreach (var number in numbers)
        {
            if (range.End < number.Range.Location)
            {
                shifted.Add(number with { Range = new NoteRange(number.Range.Location + inserted - range.Length, number.Range.Length) });
            }
            else if (range.Location > number.Range.End)
            {
                shifted.Add(number);
            }
            else
            {
                return Array.Empty<Replacement>();
            }
        }

        return shifted;
    }

    /// <summary>序号写出来：原来（was，写成 digits 位）带前导零的按原来的位数补零，别的照写。</summary>
    private static string Padded(int number, int was, int digits)
    {
        var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return digits > was.ToString(System.Globalization.CultureInfo.InvariantCulture).Length ? text.PadLeft(digits, '0') : text;
    }

    private static bool HasBreak(ReadOnlySpan<char> text)
    {
        foreach (var ch in text)
        {
            if (NoteText.IsBreak(ch))
            {
                return true;
            }
        }

        return false;
    }

    private static void DropDeeper(Dictionary<int, int> levels, int deepest)
    {
        foreach (var indent in levels.Keys.Where(indent => indent > deepest).ToList())
        {
            levels.Remove(indent);
        }
    }

    private static ListItem? ItemOf(string line)
        => PrefixOf(line) is { Lead.Kind: LeadKind.Ordered } prefix
            ? new ListItem(prefix.Indent, prefix.Lead.Number, prefix.MarkerLength - 1, prefix.ContentStart)
            : null;

    /// <summary>从 location 起到行尾的开头 HeadLimit 个字；Complete：这一行在 HeadLimit 以内就完了。</summary>
    private static (string Text, bool Complete) Head(string text, int location)
    {
        var end = location;
        while (end < text.Length && end - location < HeadLimit)
        {
            if (NoteText.IsBreak(text[end]))
            {
                return (text[location..end], true);
            }

            end++;
        }

        return (text[location..end], end >= text.Length);
    }

    /// <summary>location 往前 HeadLimit 个字以内的行首；更远给 null。</summary>
    private static int? NearLineStart(string text, int location)
    {
        for (var index = location; index > 0; index--)
        {
            if (NoteText.IsBreak(text[index - 1]))
            {
                return index;
            }

            if (location - index >= HeadLimit)
            {
                return null;
            }
        }

        return 0;
    }

    private static bool IsBlankLine((string Text, bool Complete) line) => line.Complete && IsBlank(line.Text);

    /// <summary>空行，或者不缩进的别的行（段落、无序项、任务）：哪一组都到这里断开。</summary>
    private static bool BreaksAll((string Text, bool Complete) line)
        => IsBlankLine(line) || (ItemOf(line.Text) is null && line.Text[0] is not (' ' or '\t'));

    private static bool IsFence(string line) => NoteMarkdown.FenceOf(line) is not null;

    // ---- 进度 ----

    /// <summary>任务做完几条 / 共几条；一条都不算（没有任务、只有取消的）是 null。代码块里的行不算。</summary>
    public static (int Done, int Total)? Progress(string body)
    {
        var blocks = CodeBlocks(body);
        var (finished, total) = (0, 0);
        var location = 0;
        while (location < body.Length)
        {
            var (start, end, contentsEnd) = NoteText.Line(body, location);
            var box = start;
            while (box < contentsEnd && body[box] is ' ' or '\t')
            {
                box++;
            }

            if (box < contentsEnd && (box + 1 == contentsEnd || body[box + 1] == ' ') &&
                StateOf(body[box]) is { } state && CountsAsProgress(state) && NoteMarkdown.RoleAt(start, blocks) is null)
            {
                total++;
                if (state == NoteTaskState.Done)
                {
                    finished++;
                }
            }

            location = Math.Max(end, location + 1);
        }

        return total > 0 ? (finished, total) : null;
    }
}
