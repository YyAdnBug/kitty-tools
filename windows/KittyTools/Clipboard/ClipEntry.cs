// 剪贴板条目：内存里的样子（DB 行和它的映射见 Database.cs）。
// 正文、来源和文件名拼成搜索用的折叠文本，按需缓存（5000 条搜一次在 10 ms 量级）。
using KittyTools.Core;

namespace KittyTools;

internal sealed class ClipEntry
{
    public long Id { get; set; }

    public ClipKind Kind { get; set; }

    public string? Text
    {
        get => _text;
        set
        {
            _text = value;
            _formKnown = false;
        }
    }

    /// <summary>文本条目的内容形态（颜色 / JSON / 链接 / 代码），第一次用时算、正文变了重算（mac formCache）。</summary>
    public ContentForm? Form
    {
        get
        {
            if (!_formKnown)
            {
                _form = Kind == ClipKind.Text ? ContentForms.Detect(_text) : null;
                _formKnown = true;
            }

            return _form;
        }
    }

    private string? _text;
    private ContentForm? _form;
    private bool _formKnown;

    /// <summary>文件类：路径用换行拼起来。</summary>
    public string? FilePaths { get; set; }

    public string? ImageHash { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public int ImageBytes { get; set; }

    public string? SourceExe { get; set; }

    public string? SourceName { get; set; }

    /// <summary>
    /// 显示的来源（PLAN-v37 C）：新建的片段存的是中文「片段」（存下来的字不翻），显示时按界面语言；别的是程序名，原样。
    /// </summary>
    public string? SourceTitle => Snippet && SourceName == "片段" ? L10n.Id("clipboard.scope.snippets", "片段") : SourceName;

    public long CopiedAt { get; set; }

    public bool Favorite { get; set; }

    /// <summary>稳定的 UUID（片段 / 收藏才生成；大写带连字符，导出和第五版同步用）。</summary>
    public string? Uid { get; set; }

    public bool Snippet { get; set; }

    /// <summary>备注（能搜到；取消收藏不清备注）。</summary>
    public string? Note { get; set; }

    public string? GroupId { get; set; }

    /// <summary>片段的关键词（mac 0.10.3；SnippetKeyword 的规矩，没有是 null）：搜得到、同步、导出；不再是片段时留着但不起作用。</summary>
    public string? Keyword { get; set; }

    /// <summary>
    /// 置顶的时刻（PLAN-v39，mac issue #88 toppedAt；Unix 毫秒，null = 没置顶）：置顶的排在面板最前、先置顶的在上。
    /// 不变式：置顶的一定是收藏（取消收藏就清掉，ClipboardStore 和库的 SetFavorite 守着）。只在这台电脑：不同步、不导出。
    /// </summary>
    public long? ToppedAt { get; set; }

    public bool IsTopped => ToppedAt is not null;

    /// <summary>带格式（库里存着 HTML / RTF）：行上的「带格式」标记、替代粘贴和「复制为纯文本」只给它。</summary>
    public bool Rich { get; set; }

    /// <summary>后台识字的结果（第三版 §5）：搜索也搜它，靠它命中时行标题显示命中的那一段。</summary>
    public string? OcrText { get; set; }

    /// <summary>搜索用的折叠文本（Search.FoldBytes），第一次搜索时建。</summary>
    public byte[]? Folded { get; set; }

    public string[] Files
        => string.IsNullOrEmpty(FilePaths)
            ? Array.Empty<string>()
            : FilePaths.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public bool HasSameContent(ClipEntry other)
    {
        if (Kind != other.Kind)
        {
            return false;
        }

        return Kind switch
        {
            ClipKind.Image => !string.IsNullOrEmpty(ImageHash) && ImageHash == other.ImageHash,
            ClipKind.Files => string.Equals(FilePaths, other.FilePaths, StringComparison.OrdinalIgnoreCase),
            _ => string.Equals(Text, other.Text, StringComparison.Ordinal),
        };
    }

    public string SearchSource => Kind switch
    {
        ClipKind.Image => string.Join('\n', new[]
        {
            // 搜「图片」「image」都能搜到图片（PLAN-v37 C 搜索中英都认）
            $"图片 {L10n.InEnglish("图片")} {Width} {Height}",
            Note,
            OcrText is null ? null : OcrHit.Searchable(OcrText),
            SourceName,
            SourceExe,
        }.Where(s => !string.IsNullOrEmpty(s))),
        ClipKind.Files => string.Join('\n', new[] { FilePaths, Note, SourceName, SourceExe }.Where(s => !string.IsNullOrEmpty(s))),
        _ => string.Join('\n', new[] { Text, Note, Keyword, SourceName, SourceExe }.Where(s => !string.IsNullOrEmpty(s))),
    };

    public RetentionItem ToRetentionItem()
        => new(Id.ToString(), Kind, CopiedAt, ImageBytes, ClipboardStore.IsRetained(this));
}
