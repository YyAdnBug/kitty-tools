// 截图翻译「盖回原图」的边翻边显示（PLAN-v64，mac Translate/OverlayPreview.swift，2026-12-30）：哪几段的译文到了先记着，把到了的贴上去给人看，
// 不等全部翻完。一次只贴一遍：贴的时候又到了几段，贴完再贴一遍（合成、贴回整屏都要时间，一段排一遍会越落越后）。
namespace KittyTools.Core;

public sealed class OverlayPreview
{
    private readonly string[] _texts;
    private readonly Func<IReadOnlyList<string>, Task> _draw;
    private Task? _drawing;
    private bool _isDrawing;
    private bool _stale;

    /// <summary>count：一共几段；draw 收到的数组按段的顺序，还没到的是空串。draw 自己接住出错，贴之前看一眼 Finished。</summary>
    public OverlayPreview(int count, Func<IReadOnlyList<string>, Task> draw)
    {
        _texts = Enumerable.Repeat(string.Empty, count).ToArray();
        _draw = draw;
    }

    /// <summary>一共要翻几段（有的段本来就不用翻）：都到齐了就不贴了，最后那张马上来。</summary>
    public int Expected { get; set; } = int.MaxValue;

    /// <summary>翻完、没翻成、停了：正在合成的那一遍不要再贴上去。</summary>
    public bool Finished { get; private set; }

    /// <summary>下标 → 译文（空串当没到）。</summary>
    public void Arrived(IEnumerable<KeyValuePair<int, string>> translations)
    {
        lock (_texts)
        {
            var news = translations.Where(pair => pair.Value.Length > 0 && _texts[pair.Key] != pair.Value).ToList();
            if (news.Count == 0 || Finished)
            {
                return;
            }

            foreach (var (index, text) in news)
            {
                _texts[index] = text;
            }

            if (_texts.Count(text => text.Length > 0) >= Expected)
            {
                return;
            }

            _stale = true;
            if (_isDrawing)
            {
                return;
            }

            _isDrawing = true;
        }

        _drawing = DrawAsync();
    }

    private async Task DrawAsync()
    {
        while (true)
        {
            string[] texts;
            lock (_texts)
            {
                if (!_stale || Finished)
                {
                    _isDrawing = false;
                    return;
                }

                _stale = false;
                texts = (string[])_texts.Clone();
            }

            await _draw(texts);
        }
    }

    /// <summary>不再贴，并等正在贴的那一遍完（不然它晚到，会盖掉最后那张）。</summary>
    public async Task FinishAsync()
    {
        Finished = true;
        if (_drawing is { } drawing)
        {
            await drawing;
        }
    }
}
