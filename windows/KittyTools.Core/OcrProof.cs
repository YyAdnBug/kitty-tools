// 对照原图改字（PLAN-v64，mac Screenshot/TextProofWindow.swift 的 TextProofModel，2026-12-30）：认出来的行、三种排版（按段接好 / 照原图分行 / 表格）、
// 各种排版里改过的那一份、文字里的第几行对着图上的哪几行。纯逻辑，配单测；窗口在 App 的 TextProofWindow。文字里一律 \n。
namespace KittyTools.Core;

public enum OcrProofLayout
{
    Paragraphs,
    Lines,
    Table,
}

public sealed class OcrProof
{
    private readonly List<OcrLine> _lines;
    private readonly double _imageWidth;
    private readonly Dictionary<OcrProofLayout, string> _drafts = new();
    private List<List<string>>? _table;

    /// <summary>joined：设置 › 截图「把换行接起来」开着就先按段接好。lines 的框是图上的像素、原点左上。</summary>
    public OcrProof(IReadOnlyList<OcrLine> lines, double imageWidth, bool joined)
    {
        _lines = lines.ToList();
        _imageWidth = imageWidth;
        Layout = joined ? OcrProofLayout.Paragraphs : OcrProofLayout.Lines;
        Text = Derived(Layout);
    }

    /// <summary>认出来的行；在「照原图分行」里改的字也改在这里，换成按段接好时跟着走。</summary>
    public IReadOnlyList<OcrLine> Lines => _lines;

    public OcrProofLayout Layout { get; private set; }

    public string Text { get; private set; }

    /// <summary>认过了、图里没有表格。</summary>
    public bool HasNoTable { get; private set; }

    /// <summary>光标在第几行。</summary>
    public int CaretLine { get; set; }

    /// <summary>改过、还没拷走。</summary>
    public bool HasUncopiedEdits { get; private set; }

    public int TableRows => _table?.Count ?? 0;

    private string Derived(OcrProofLayout layout) => layout switch
    {
        OcrProofLayout.Paragraphs => OcrText.Text(_lines, joined: true),
        OcrProofLayout.Lines => OcrText.Text(_lines, joined: false),
        _ => OcrTable.Tsv(_table ?? new List<List<string>>()),
    };

    /// <summary>换排版；图里没有表格时不换（HasNoTable），返回换了没有。</summary>
    public bool Choose(OcrProofLayout next)
    {
        if (next == Layout)
        {
            return false;
        }

        if (next == OcrProofLayout.Table && _table is null)
        {
            _table = OcrTable.Rows(_lines);
            HasNoTable = _table is null;
            if (HasNoTable)
            {
                return false;
            }
        }

        Layout = next;
        CaretLine = 0;
        Text = _drafts.TryGetValue(next, out var draft) ? draft : Derived(next);
        return true;
    }

    /// <summary>用户改了字。</summary>
    public void Edit(string text)
    {
        if (text == Text)
        {
            return;
        }

        Text = text;
        HasUncopiedEdits = true;
        var rows = text.Split('\n');
        if (Layout == OcrProofLayout.Lines && rows.Length == _lines.Count)
        {
            for (var index = 0; index < rows.Length; index++)
            {
                if (_lines[index].Text != rows[index])
                {
                    _lines[index] = _lines[index] with { Text = rows[index], Words = Retyped(_lines[index].Words, rows[index]) };
                    // 表格照改过的字重认
                    _table = null;
                }
            }

            _drafts.Remove(OcrProofLayout.Lines);
        }
        else
        {
            _drafts[Layout] = text;
        }
    }

    /// <summary>字数没变的行，各个词跟着改（表格按词拼格子，不跟着改的话换过去又变回原来的字）；字数变了的对不上，词照旧。</summary>
    private static IReadOnlyList<OcrWord>? Retyped(IReadOnlyList<OcrWord>? words, string text)
    {
        var solid = string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
        if (words is null || words.Sum(word => word.Text.Length) != solid.Length)
        {
            return words;
        }

        var at = 0;
        return words.Select(word =>
        {
            var piece = solid.Substring(at, word.Text.Length);
            at += word.Text.Length;
            return word with { Text = piece };
        }).ToList();
    }

    public void Copied() => HasUncopiedEdits = false;

    /// <summary>文字里的第几行对着图上的哪几行。加减过行就对不上了，空着；表格不对。</summary>
    private List<List<RectD>> Boxes()
    {
        var groups = Layout switch
        {
            OcrProofLayout.Paragraphs => OcrText.Groups(_lines).Select(group => group.Select(line => line.Box).ToList()).ToList(),
            OcrProofLayout.Lines => _lines.Select(line => new List<RectD> { line.Box }).ToList(),
            _ => new List<List<RectD>>(),
        };
        return Text.Split('\n').Length == groups.Count ? groups : new List<List<RectD>>();
    }

    /// <summary>图上要标出来的：光标所在的那一行。</summary>
    public IReadOnlyList<RectD> Highlighted
        => Boxes() is var boxes && CaretLine >= 0 && CaretLine < boxes.Count ? boxes[CaretLine] : new List<RectD>();

    /// <summary>在图上点了这里：文字里对着的那一行（光标跟过去），没点中是 null。框横着扩图宽的 1%、竖着扩行高的四分之一。</summary>
    public int? Pick(double x, double y)
    {
        var line = Boxes().FindIndex(boxes => boxes.Any(box =>
            x >= box.X - 0.01 * _imageWidth && x <= box.Right + 0.01 * _imageWidth &&
            y >= box.Y - 0.25 * box.Height && y <= box.Bottom + 0.25 * box.Height));
        if (line < 0)
        {
            return null;
        }

        CaretLine = line;
        return line;
    }

    /// <summary>第 line 行在文字里从哪到哪（跳过去选中它用）。</summary>
    public (int Start, int Length) LineRange(int line)
    {
        var rows = Text.Split('\n');
        var at = Math.Clamp(line, 0, rows.Length - 1);
        return (rows.Take(at).Sum(row => row.Length + 1), rows[at].Length);
    }

    /// <summary>文字里的这个位置在第几行。</summary>
    public static int LineAt(string text, int position) => text.AsSpan(0, Math.Clamp(position, 0, text.Length)).Count('\n');
}
