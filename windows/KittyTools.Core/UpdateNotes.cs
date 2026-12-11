// 更新前就能看到这一版改了什么（PLAN-v45 R243，mac 0.11.0 第七轮体检 N4，75fdf28e，App/Updater.swift 的 notes / brief / availableDetail）：
// build-release.ps1 往 windows-update.json 加 changelog.json 这一版的 summary / summaryEn 两个键（只加新键，旧版本不认、照旧能读）；
// 读清单时按界面语言挑一份（英文界面只用 summaryEn，没有就不显示——不退回中文），按不可信输入收拾成一句（Notes），
// 「有新版本」的提示、关于页各露一句。API 那条路（发布列表）没有它，照旧只写版本号。纯函数，配单测（UpdateNotesTests，期望值照 mac）。
using System.Globalization;
using System.Text;

namespace KittyTools.Core;

public static class UpdateNotes
{
    /// <summary>摘要最多显示多少个字（关于页两行、悬停提示；提示上另截到 NoticeColumns）。</summary>
    public const int MaxNotes = 160;

    /// <summary>提示上那句摘要最宽多少个半角字宽（约两行：后面还要放得下「Kitty Tools x 已发布」那句）。</summary>
    public const int NoticeColumns = 100;

    /// <summary>
    /// 清单里的摘要 → 显示的那一句（同 mac notes）：控制字符和行 / 段分隔符换成空格，看不见的格式字符（方向覆盖、零宽空格）去掉，
    /// 零宽连接符留着（表情要它）；一个字后面最多留 3 个组合附加符号；连着的空白并成一个、去头尾；只要第一句（中文到「。！？」，
    /// 英文到后面跟着空白或结尾的「. ! ?」，「15.0」不算）；再长截到 MaxNotes 个字补「…」；空的是 null。只看前 4096 个字。
    /// </summary>
    public static string? Notes(string? raw)
    {
        if (raw is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        var marks = 0;
        var count = 0;
        foreach (var rune in raw.EnumerateRunes())
        {
            if (++count > 4096)
            {
                break;
            }

            switch (Rune.GetUnicodeCategory(rune))
            {
                case UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator:
                    builder.Append(' ');
                    break;
                case UnicodeCategory.Format when rune.Value != 0x200D:
                    continue;
                case UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark:
                    marks++;
                    if (marks <= 3)
                    {
                        builder.Append(rune.ToString());
                    }

                    continue;
                default:
                    builder.Append(rune.ToString());
                    break;
            }

            marks = 0;
        }

        var line = string.Join(' ', builder.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var end = line.Length;
        for (var index = 0; index < line.Length; index++)
        {
            var ch = line[index];
            var next = index + 1;
            if ("。！？".Contains(ch) || ("!?.".Contains(ch) && (next == line.Length || char.IsWhiteSpace(line[next]))))
            {
                end = next;
                break;
            }
        }

        var sentence = line[..end];
        if (sentence.Length == 0)
        {
            return null;
        }

        var info = new StringInfo(sentence);
        return info.LengthInTextElements > MaxNotes ? info.SubstringByTextElements(0, MaxNotes - 1) + "…" : sentence;
    }

    /// <summary>那一句再截到 columns 个半角字宽（不是 ASCII 的算两个）、截了补「…」（同 mac brief）。</summary>
    public static string Brief(string notes, int columns)
    {
        var used = 0;
        var info = new StringInfo(notes);
        var take = 0;
        for (; take < info.LengthInTextElements; take++)
        {
            var element = info.SubstringByTextElements(take, 1);
            used += element.All(char.IsAscii) ? 1 : 2;
            if (used > columns)
            {
                break;
            }
        }

        return take < info.LengthInTextElements ? info.SubstringByTextElements(0, take) + "…" : notes;
    }

    /// <summary>
    /// 「有新版本」提示的说明（同 mac availableDetail）：有摘要时先说改了什么（截到约两行），后面接着原来那句；摘要那句有句号就接成两句
    /// （中文直接接、英文隔一个空格），截短了没句号的用分号并成一句（L10n.Clauses）。没有摘要就是原来那句。
    /// </summary>
    public static string Detail(string? notes, string hint)
    {
        if (notes is null || Brief(notes, NoticeColumns) is not { Length: > 0 } brief)
        {
            return hint;
        }

        var last = brief[^1];
        if ("。！？".Contains(last))
        {
            return brief + hint;
        }

        return ".!?".Contains(last) ? brief + " " + hint : L10n.Clauses(new[] { brief, hint });
    }
}
