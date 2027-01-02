// 截图遮罩里一块屏的标注、选中的那条和撤销 / 重做栈（纯逻辑，配单测 AnnotationGeometryTests；照 mac SelectionView
// 「标注」一节，PLAN-v9-annotate B1、B2）。标注是不可变的，栈里存列表的浅拷贝；选中记 Id，撤销后那条不在了就取消选中。
// 每次改动一步：画一条、挪一次、改一次样式、删一条；没变不记。拖动途中用 Replace 跟手、不记，松手时 RecordUndo(按下前的)。
namespace KittyTools.Core;

public sealed class AnnotationDocument
{
    private readonly List<Annotation[]> _undo = new();
    private readonly List<Annotation[]> _redo = new();
    private Annotation[] _items = Array.Empty<Annotation>();

    /// <summary>滚轮上一档改完的样子和时刻（毫秒）：接着滚的并进同一步撤销。</summary>
    private (Annotation[] Items, long At)? _wheel;

    /// <summary>方向键上一下挪完的样子、挪的哪条和时刻（毫秒）：接着挪的并进同一步撤销。</summary>
    private (Annotation[] Items, Guid Id, long At)? _nudge;

    public IReadOnlyList<Annotation> Items => _items;

    public Guid? SelectedId { get; set; }

    public Annotation? Selected => SelectedId is { } id ? Find(id) : null;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public Annotation? Find(Guid id) => Array.Find(_items, annotation => annotation.Id == id);

    /// <summary>改成 next，变了就记一步撤销（返回 true）；没变不记。</summary>
    public bool Commit(IEnumerable<Annotation> next)
    {
        var list = next.ToArray();
        if (list.SequenceEqual(_items))
        {
            return false;
        }

        _undo.Add(_items);
        _redo.Clear();
        _items = list;
        return true;
    }

    /// <summary>换掉同 Id 的那条（拖动、改大小时跟手），不记撤销。</summary>
    public void Replace(Annotation annotation)
    {
        var index = Array.FindIndex(_items, item => item.Id == annotation.Id);
        if (index < 0)
        {
            return;
        }

        var next = (Annotation[])_items.Clone();
        next[index] = annotation;
        _items = next;
    }

    /// <summary>退回到 items、不记撤销（Alt 单击没拖开：不留一份叠在原处、看不出来的副本）。</summary>
    public void Restore(IReadOnlyList<Annotation> items) => _items = items.ToArray();

    /// <summary>放在最上面、先不记撤销（单击放序号接着就能拖，松手时 RecordUndo 一共记一步）。</summary>
    public void AppendLive(Annotation annotation) => _items = _items.Append(annotation).ToArray();

    /// <summary>一次拖动（挪、改大小）松手时按按下前的样子记一步撤销；没变不记。</summary>
    public bool RecordUndo(IReadOnlyList<Annotation> before)
    {
        if (before.SequenceEqual(_items))
        {
            return false;
        }

        _undo.Add(before.ToArray());
        _redo.Clear();
        return true;
    }

    /// <summary>撤销一步；栈空返回 false（调用方出提示音）。</summary>
    public bool Undo() => Step(_undo, _redo);

    public bool Redo() => Step(_redo, _undo);

    /// <summary>删掉选中的那条（记一步撤销）。</summary>
    public bool DeleteSelected()
    {
        if (SelectedId is not { } id || Find(id) is null)
        {
            return false;
        }

        SelectedId = null;
        return Commit(_items.Where(annotation => annotation.Id != id));
    }

    /// <summary>
    /// 改选中那条的样式（记一步撤销），返回改完的样式；没选中返回 null。refit 给文字换了字号后重新量框（量字在 App 里）。
    /// </summary>
    public AnnotationStyle? RestyleSelected(Func<AnnotationStyle, AnnotationStyle> change, Func<Annotation, Annotation>? refit = null)
    {
        if (Selected is not { } selected)
        {
            return null;
        }

        var restyled = selected with { Style = change(selected.Style) };
        restyled = refit?.Invoke(restyled) ?? restyled;
        Commit(_items.Select(annotation => annotation.Id == selected.Id ? restyled : annotation));
        return restyled.Style;
    }

    /// <summary>
    /// 滚轮换了一档之后调（PLAN-v63，mac wheelRestyle）：连着滚的几档算一步撤销——隔了 1 秒、中间动过别的才另起一步；滚了一圈又滚回原样的
    /// 那一步去掉。depth 是换之前的 UndoDepth（没多记一步：到头了，不管），now 是毫秒。
    /// </summary>
    public void MergeWheelStep(int depth, long now)
    {
        if (_undo.Count <= depth)
        {
            return;
        }

        if (_wheel is { } last && now - last.At < 1000 && last.Items.SequenceEqual(_undo[^1]) && _undo.Count > 1)
        {
            _undo.RemoveAt(_undo.Count - 1);
        }

        if (_undo[^1].SequenceEqual(_items))
        {
            _undo.RemoveAt(_undo.Count - 1);
            _wheel = null;
        }
        else
        {
            _wheel = (_items, now);
        }
    }

    public int UndoDepth => _undo.Count;

    /// <summary>
    /// 方向键挪了一下（mac Annotation.NudgeRun）：连着挪同一条算一步撤销——换了一条、隔了 1 秒、中间动过别的才另起一步。moved 是挪完的那条，
    /// now 是毫秒。挪不动了（贴着边）返回 false。
    /// </summary>
    public bool Nudge(Annotation moved, long now)
    {
        if (Find(moved.Id) is not { } before || before == moved)
        {
            return false;
        }

        if (_nudge is { } last && last.Id == moved.Id && now - last.At < 1000 && _undo.Count > 0 && last.Items.SequenceEqual(_items))
        {
            Replace(moved);
            _redo.Clear();
        }
        else
        {
            Commit(_items.Select(annotation => annotation.Id == moved.Id ? moved : annotation));
        }

        _nudge = (_items, moved.Id, now);
        return true;
    }

    /// <summary>整份换掉（截图历史里接着改），撤销栈清空。</summary>
    public void Load(IEnumerable<Annotation> annotations)
    {
        _items = annotations.ToArray();
        _undo.Clear();
        _redo.Clear();
        _wheel = null;
        _nudge = null;
        SelectedId = null;
    }

    public void Reset() => Load(Array.Empty<Annotation>());

    private bool Step(List<Annotation[]> from, List<Annotation[]> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        to.Add(_items);
        _items = from[^1];
        from.RemoveAt(from.Count - 1);
        if (SelectedId is { } id && Find(id) is null)
        {
            SelectedId = null;
        }

        return true;
    }
}
