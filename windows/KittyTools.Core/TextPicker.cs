// 识出来的字拖着选（PLAN-v50 §1，mac 0.12.0 在图上选字 ceee2ff9；原来是钉图自己那一套，PLAN-v26 S8）：钉图和截图框选共用。
// 只管「现在选的是哪一段」：按下、拖着走、双击选词、全选、清掉；词怎么排、落在哪个词、怎么接成一段在 PinTextSelection。
// 换坐标、画高亮、接鼠标和键盘归两边自己。坐标都是认字那张图的像素。
// 同 mac 的实况文本：字上单击不选（只清掉原来选中的），拖开才选，双击选一个词。
namespace KittyTools.Core;

public sealed class TextPicker
{
    private List<(int Line, OcrWord Word)> _words = new();

    /// <summary>选中的那一段（词的下标，两头都含）。</summary>
    private (int First, int Last)? _range;

    /// <summary>按下时压着的那一段（单击是一个词，双击是整个词）：拖着走时它一直在选中里。</summary>
    private (int First, int Last) _held;
    private (double X, double Y) _pressed;
    private bool _moved;

    public int WordCount => _words.Count;

    public bool HasWords => _words.Count > 0;

    public bool HasSelection => _range is not null;

    /// <summary>按在字上、还没松手。</summary>
    public bool IsDragging { get; private set; }

    /// <summary>选中的字；没选是空串。</summary>
    public string SelectedText => _range is { } range ? PinTextSelection.Text(_words, range.First, range.Last) : string.Empty;

    /// <summary>认出来的全部。</summary>
    public string AllText => HasWords ? PinTextSelection.Text(_words, 0, _words.Count - 1) : string.Empty;

    /// <summary>选中的每一行一块。</summary>
    public List<RectD> SelectedBoxes => _range is { } range ? PinTextSelection.Boxes(_words, range.First, range.Last) : new List<RectD>();

    /// <summary>有字的每一行一块（遮罩把它们标出来）。</summary>
    public List<RectD> LineBoxes => HasWords ? PinTextSelection.Boxes(_words, 0, _words.Count - 1) : new List<RectD>();

    /// <summary>换上认出来的字，选中的清掉。</summary>
    public void Load(IReadOnlyList<OcrLine> lines)
    {
        _words = PinTextSelection.Flatten(lines);
        _range = null;
        IsDragging = false;
    }

    /// <summary>指针在不在字上（词框外扩 slack 也算）。</summary>
    public bool OnText(double x, double y, double slack) => PinTextSelection.Hit(_words, x, y, slack) is not null;

    /// <summary>
    /// 按下。不在字上交回 false、什么都不动（空白处怎么办归调用方）；在字上就开始选：原来选中的清掉，doubled 时马上选中那个词。
    /// segment：一串连着的中日韩字里第几个字属于哪个词（起点、长度；Windows 的识字一个字给一个框，断词归系统），不给就只选那一个字。
    /// </summary>
    public bool Press(double x, double y, double slack, bool doubled = false, Func<string, int, (int Start, int Length)>? segment = null)
    {
        if (PinTextSelection.Hit(_words, x, y, slack) is not { } hit)
        {
            return false;
        }

        _pressed = (x, y);
        _held = doubled ? WordAround(hit, segment) : (hit, hit);
        _range = doubled ? _held : null;
        _moved = false;
        IsDragging = true;
        return true;
    }

    /// <summary>拖着走：离按下的地方不到 threshold 不算拖开；选到离指针最近的那个词。选中变了交回 true。</summary>
    public bool Drag(double x, double y, double threshold)
    {
        if (!IsDragging || (!_moved && Math.Sqrt(Math.Pow(x - _pressed.X, 2) + Math.Pow(y - _pressed.Y, 2)) < threshold) ||
            PinTextSelection.Nearest(_words, x, y) is not { } focus)
        {
            return false;
        }

        _moved = true;
        var range = (Math.Min(_held.First, focus), Math.Max(_held.Last, focus));
        if (_range == range)
        {
            return false;
        }

        _range = range;
        return true;
    }

    public void Release() => IsDragging = false;

    public void SelectAll()
    {
        if (HasWords)
        {
            _range = (0, _words.Count - 1);
        }
    }

    /// <summary>选中第 line 行（自检用）。</summary>
    public void SelectLine(int line)
    {
        var first = _words.FindIndex(word => word.Line == line);
        if (first >= 0)
        {
            _range = (first, _words.FindLastIndex(word => word.Line == line));
        }
    }

    /// <summary>清掉选中的；本来就没选交回 false。</summary>
    public bool Clear()
    {
        IsDragging = false;
        if (_range is null)
        {
            return false;
        }

        _range = null;
        return true;
    }

    /// <summary>双击选哪一段：西文就是那个框；中日韩一个字一个框，把这一行里前后连着的字接起来问 segment。</summary>
    private (int First, int Last) WordAround(int hit, Func<string, int, (int Start, int Length)>? segment)
    {
        bool IsCharacter(int index) => _words[index].Line == _words[hit].Line && _words[index].Word.Text is { Length: 1 } text && OcrText.IsCjk(text[0]);
        if (segment is null || !IsCharacter(hit))
        {
            return (hit, hit);
        }

        var first = hit;
        while (first > 0 && IsCharacter(first - 1))
        {
            first--;
        }

        var last = hit;
        while (last + 1 < _words.Count && IsCharacter(last + 1))
        {
            last++;
        }

        var offset = hit - first;
        var (start, length) = segment(string.Concat(_words.Skip(first).Take(last - first + 1).Select(word => word.Word.Text)), offset);
        // 点在标点上时断词给的是后面那个词：只选点的这一个
        return start <= offset && offset < start + length
            ? (Math.Max(first, first + start), Math.Min(last, first + start + length - 1))
            : (hit, hit);
    }
}
