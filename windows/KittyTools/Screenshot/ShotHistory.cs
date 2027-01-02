// 截图历史（PLAN-v8 第 1 批，照 mac 的 ShotHistory.swift）：截图、长截图、钉过的、录屏 / 录音 / GIF 都进这一个历史
// （识字、翻译不产出图，不进）。每条存原图 + 标注（JSON）+ 一张小缩略图：<数据目录>\shots\<id>.png、<id>-t.png，
// 记录在主库的 shots 表。录制的只记文件路径和一张封面（有的话），不复制文件。
// 和 mac 不一样（替用户定的）：画了标注的那几条另存一张成品 <id>-c.png——Windows 的标注渲染要冻结帧（马赛克取像素），
// 离开遮罩之后合成不了；没画标注的成品就是原图，不多存。
// 默认留 30 天、总共 2 GB，超了先删最旧的（ShotHistoryRules.Stale）；天数和占用在 设置 › 截图 里改（PLAN-v9 S8）。
// 「保留截图历史」关掉或截图功能关掉时不记、已记的留着。
// 图不进每日备份、历史不进同步。写图在线程池，库只在 UI 线程上碰（和别的几个 store 共用主库连接）。
// 图里的字（PLAN-v42 R216，mac 75fdf28e N2）：截图、长截图记下来以后，闲下来 5 秒（没在框选、长截图、录制，没开省电模式）一条一条在
// 后台识（OcrService.RecognizeAsync，和「识字」同一条路；长截图按段解码，复查 C9），旧的也补，识过的不重识（PLAN-v59 Q4）；录屏、录音、GIF 不识。
// 没有能用的识字引擎时这一轮停下、不记成识不成（复查 B11，同 OcrQueue），新截一张、重启、打开截图功能时再试。存在 shots 表的 ocr_text（null = 还没识，
// "" = 识过、图里没字），历史窗口按它搜、命中时卡片底下露一行摘录。原图换过（马赛克打进原图、裁过）就清掉重识：打码底下的字不能留在库里。
// 用户删掉的放得回来（PLAN-v65，mac 9a833139）：记录当场出库、图先留着，UndoRemove 放回来；5 分钟里没再删、清空历史、退出时才真删图。
// 启动时清一次没有记录的图（RemoveOrphans，mac cabaef73）：删到一半退出、写好图还没入库就闪退留下的，界面里看不到、也不算进上限。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;

namespace KittyTools;

internal sealed class ShotItem
{
    public string Id { get; init; } = string.Empty;

    public ShotKind Kind { get; init; }

    /// <summary>Unix 毫秒。</summary>
    public long CreatedAt { get; init; }

    /// <summary>原图的像素尺寸（录制的是封面的；没有封面是 0）。</summary>
    public int PixelWidth { get; set; }

    public int PixelHeight { get; set; }

    /// <summary>截的那块屏的缩放（1.5 = 150%）。</summary>
    public double Scale { get; init; } = 1;

    /// <summary>截的时候前台是哪个程序（拿不到就是 null）。</summary>
    public string? Source { get; init; }

    /// <summary>存过盘的话存到哪了（文件可能被挪走、删掉，那一条照样能看）。</summary>
    public string? SavedPath { get; set; }

    /// <summary>录制的那个文件。</summary>
    public string? FilePath { get; init; }

    /// <summary>当初画的标注（坐标是原图里的像素），第 3 批的标注遮罩接着改。</summary>
    public List<ShotAnnotationData> Annotations { get; set; } = new();

    /// <summary>钉过的时间（Unix 毫秒）。</summary>
    public long? PinnedAt { get; set; }

    /// <summary>当初在屏幕上框的那一块（物理像素，全局坐标），钉回原位用；录制的没有。</summary>
    public PixelBounds? Frame { get; set; }

    /// <summary>原图 + 成品 + 缩略图占多少字节（算总量上限用；改了标注跟着变）。</summary>
    public long Bytes { get; set; }

    /// <summary>图里认出来的字（PLAN-v42 R216）：null = 还没识（录制的那几条一直是 null），"" = 识过、图里没字。</summary>
    public string? Text { get; set; }
}

/// <summary>标注和存盘的样子互转（规则在 Core 的 ShotHistoryRules.ToData / FromData，配单测）。</summary>
internal static class ShotAnnotations
{
    public static ShotAnnotationData ToData(Annotation annotation, double dx, double dy)
        => ShotHistoryRules.ToData(annotation, dx, dy);

    /// <summary>
    /// 存盘的 → 标注；认不得的工具名返回 null。文字的框按这块屏的缩放重新量（旧数据没存大小，5d 之前存的是 Segoe UI 16 量的）。
    /// </summary>
    public static Annotation? FromData(ShotAnnotationData data, double dx, double dy, double scale)
        => ShotHistoryRules.FromData(data, dx, dy) is { } annotation
            ? annotation.Kind == AnnotationKind.Text ? AnnotationRenderer.Measured(annotation, scale) : annotation
            : null;
}

internal sealed class ShotHistory
{
    private const string Columns =
        "id, kind, created_at, pixel_width, pixel_height, scale_percent, source_name, saved_path, file_path, " +
        "annotations, pinned_at, bytes, frame, ocr_text";

    private readonly Database _database;
    private readonly DispatcherQueue _queue;
    private readonly List<ShotItem> _items = new();

    private ShotHistory(Database database, DispatcherQueue queue)
    {
        _database = database;
        _queue = queue;
        var startedAt = DateTime.UtcNow;
        Directory.CreateDirectory(Folder);
        Reload();
        Prune();
        RemoveOrphans(startedAt);
        // 还没识过字的（旧的、上次没识完的）：闲下来时一条一条补
        ScheduleText();
    }

    public static ShotHistory? Instance { get; private set; }

    public static string Folder => Path.Combine(Paths.DataDirectory, "shots");

    /// <summary>记不记：截图功能开着、「保留截图历史」开着。</summary>
    public static bool IsOn => SettingsService.Current.ShotHistory && Features.IsOn(Feature.Screenshot);

    /// <summary>新的在前。</summary>
    public IReadOnlyList<ShotItem> Items => _items;

    /// <summary>加了、删了、改了（历史窗口据此刷新）。在 UI 线程上触发。</summary>
    public event Action? Changed;

    /// <summary>某一条的缩略图重做好了（改了标注之后）：历史窗口清掉它的缓存。</summary>
    public event Action<string>? ThumbnailChanged;

    /// <summary>某一条的图里的字识出来了（PLAN-v42 R216）：历史窗口正在搜的话重排一遍。</summary>
    public event Action<string>? TextRead;

    /// <summary>每条原图换过几次（打码、裁剪写了新原图）：识字途中换了的，这次的结果不要。</summary>
    private readonly Dictionary<string, int> _versions = new();

    /// <summary>每条还没写完的回写（WritesDone）；写完的留着，只是一个完成了的 Task。只在 UI 线程上碰。</summary>
    private readonly Dictionary<string, Task> _writes = new();

    /// <summary>这次运行里识不成的（文件不在了、解不开、没装识字组件），不再试（下次启动再试一回，同 mac textFailed）。</summary>
    private readonly HashSet<string> _textFailed = new();

    /// <summary>正在识的那一条（同时只识一条）。</summary>
    private string? _readingText;

    private DispatcherQueueTimer? _textTimer;

    public static void Start(Database database, DispatcherQueue queue)
    {
        try
        {
            Instance = new ShotHistory(database, queue);
        }
        catch (Exception ex)
        {
            Log.Error("shots.start-failed", ex);
        }
    }

    /// <summary>
    /// 交给历史的那几份 PNG → 它是哪一条（按引用，图被回收了就跟着没了）：角落卡上的「改标注」靠它找到自己在历史里的那一条
    /// （PLAN-v11 F4，mac X7）。记的时候是 RecordAsync 写完文件之后、UpdateAnnotations 换成品时。
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], string> Outputs = new();

    /// <summary>这份 PNG 是历史里的哪一条；还没记完、历史关着、记失败时是 null。</summary>
    public static string? IdFor(byte[] png) => Outputs.TryGetValue(png, out var id) ? id : null;

    /// <summary>
    /// 正在记的那几份 PNG 定好的编号（RecordAsync 一开头就定，写完文件才进历史）：截完图飞上晾衣绳时起飞那一刻就要知道是哪一条
    /// （夹子的左右、挂的高低按编号散开，落点跟着它，mac 的编号也是截图那一刻定好的）。记完、记失败都留着，图被回收了跟着没。
    /// </summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], string> Reserved = new();

    /// <summary>这份 PNG 是（或将是）历史里的哪一条：记好了的，或者正在记的；历史关着、没交给历史时是 null。</summary>
    public static string? ReservedIdFor(byte[] png) => IdFor(png) ?? (Reserved.TryGetValue(png, out var id) ? id : null);

    /// <summary>这份 PNG 截的时候在用哪个程序（按引用，图被回收了跟着没）。</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[], string> Sources = new();

    public static string? SourceFor(byte[] png) => Sources.TryGetValue(png, out var source) ? source : null;

    /// <summary>
    /// 刚出的成品先把编号、来源定下（开始记之前）：画了标注的要先编没画标注的那张，等它的时候卡片已经起飞、文件名也在取了
    /// （PLAN-v63，遮罩一收就起飞）。历史关着时只记来源，返回 null。编号交给 RecordAsync 的 id。
    /// </summary>
    public static string? Reserve(byte[] png, string? source)
    {
        if (source is not null)
        {
            Sources.AddOrUpdate(png, source);
        }

        if (!IsOn)
        {
            return null;
        }

        var id = NewId();
        Reserved.AddOrUpdate(png, id);
        return id;
    }

    private static void Remember(string id, byte[]? png)
    {
        if (png is not null)
        {
            Outputs.AddOrUpdate(png, id);
        }
    }

    /// <summary>同一张截图又出了一份新的（从历史里重新读出来、钉图标过一遍）：来源跟过去，不然存的时候文件名里写成眼下的前台。</summary>
    public static void RememberSource(byte[] png, string? source)
    {
        if (source is not null)
        {
            Sources.AddOrUpdate(png, source);
        }
    }

    public static string ImagePath(string id) => Path.Combine(Folder, id + ".png");

    public static string ThumbnailPath(string id) => Path.Combine(Folder, id + "-t.png");

    /// <summary>画了标注的那几条的成品图（原图 + 标注）。</summary>
    public static string ComposedPath(string id) => Path.Combine(Folder, id + "-c.png");

    /// <summary>
    /// 截图 / 长截图：<paramref name="originalPng"/> 是没画标注的那张，<paramref name="composedPng"/> 是画了标注的成品
    /// （缩略图画成品，历史里一眼看到的就是最后那张；没有标注时传 null）。id：编号先定好的（Reserve）。返回这一条的编号，没记返回 null。
    /// </summary>
    public static async Task<string?> RecordAsync(
        byte[] originalPng,
        int width,
        int height,
        double scale,
        ShotKind kind,
        IReadOnlyList<ShotAnnotationData>? annotations = null,
        byte[]? composedPng = null,
        bool pinned = false,
        PixelBounds? frame = null,
        string? source = null,
        string? id = null)
    {
        // 文件名里的「App」要它（ScreenshotOutput.AppFor）：不记历史也留着，跟着图走
        if (source is not null)
        {
            Sources.AddOrUpdate(originalPng, source);
            if (composedPng is not null)
            {
                Sources.AddOrUpdate(composedPng, source);
            }
        }

        if (Instance is not { } history || !IsOn)
        {
            return null;
        }

        id ??= NewId();
        Reserved.AddOrUpdate(originalPng, id);
        if (composedPng is not null)
        {
            Reserved.AddOrUpdate(composedPng, id);
        }

        var bytes = await Task.Run(() => WriteFilesAsync(id, originalPng, composedPng ?? originalPng, composedPng));
        if (bytes is null)
        {
            return null;
        }

        Remember(id, originalPng);
        Remember(id, composedPng);

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        history.OnUi(() => history.Add(new ShotItem
        {
            Id = id,
            Kind = kind,
            CreatedAt = now,
            PixelWidth = width,
            PixelHeight = height,
            Scale = scale,
            // 来源程序：开遮罩之前记下的前台程序（PLAN-v9 S13，ScreenshotSession.ForegroundAppName）；拿不到是 null，历史窗口就不显示。
            Source = source,
            Annotations = annotations?.ToList() ?? new List<ShotAnnotationData>(),
            PinnedAt = pinned ? now : null,
            Frame = frame,
            Bytes = bytes.Value,
        }));
        return id;
    }

    /// <summary>
    /// 录屏 / 录音 / GIF：文件归保存的文件夹管，这里只记路径和一张封面。没给封面时录屏取最后一帧、GIF 取第一帧，
    /// 录音没有封面（历史窗口画种类图标；刚录完的给的是波形图）。哪个线程调都行。
    /// </summary>
    /// <param name="id">编号先定好的（刚录完要飞上晾衣绳的那条）。</param>
    /// <param name="source">录完那一刻的前台程序（mac frontmostAppName）；转出来的没有。</param>
    public static async Task RecordFileAsync(
        string file, ShotKind kind, byte[]? posterPng = null, string? id = null, string? source = null)
    {
        if (Instance is not { } history || !IsOn)
        {
            return;
        }

        try
        {
            posterPng ??= kind switch
            {
                ShotKind.Video => await VideoPosterAsync(file),
                ShotKind.Gif => await File.ReadAllBytesAsync(file),
                _ => null,
            };
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.poster-failed {ex.GetType().Name}");
            posterPng = null;
        }

        id ??= NewId();
        long bytes = 0;
        var width = 0;
        var height = 0;
        if (posterPng is not null && await ImageCodec.ReadPngAsync(posterPng) is { } poster)
        {
            width = poster.Width;
            height = poster.Height;
            bytes = await Task.Run(() => WriteFilesAsync(id, null, posterPng, null)) ?? 0;
        }

        // 录屏记视频本身的宽高，不是封面缩略图的（以前整屏 2560 × 1440 录的写成 480 × 270，PLAN-v11 第 3 批收口时查出来的）。
        if (kind == ShotKind.Video && await VideoSizeAsync(file) is { } size)
        {
            (width, height) = size;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        history.OnUi(() => history.Add(new ShotItem
        {
            Id = id,
            Kind = kind,
            CreatedAt = now,
            PixelWidth = width,
            PixelHeight = height,
            Source = source,
            SavedPath = file,
            FilePath = file,
            Bytes = bytes,
        }));
    }

    /// <summary>视频本身的像素宽高；读不出来是 null。</summary>
    private static async Task<(int Width, int Height)?> VideoSizeAsync(string path)
    {
        try
        {
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
            var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
            var properties = clip.GetVideoEncodingProperties();
            return properties.Width > 0 && properties.Height > 0 ? ((int)properties.Width, (int)properties.Height) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.video-size-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>录屏的封面：最后一帧（结束前 0.1 秒，不到 0.1 秒的取开头，mac posterTime），长边缩到 side（默认缩略图那么大）。</summary>
    internal static async Task<byte[]?> VideoPosterAsync(string path, int side = ShotHistoryRules.ThumbnailSide)
    {
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
        var composition = new Windows.Media.Editing.MediaComposition();
        composition.Clips.Add(clip);
        var properties = clip.GetVideoEncodingProperties();
        var (width, height) = ShotHistoryRules.ThumbnailSize((int)properties.Width, (int)properties.Height, side);
        var at = TimeSpan.FromSeconds(Math.Max(0, clip.OriginalDuration.TotalSeconds - 0.1));
        using var image = await composition.GetThumbnailAsync(
            at, width, height, Windows.Media.Editing.VideoFramePrecision.NearestFrame);
        var bytes = new byte[image.Size];
        using (var reader = new Windows.Storage.Streams.DataReader(image.GetInputStreamAt(0)))
        {
            await reader.LoadAsync((uint)image.Size);
            reader.ReadBytes(bytes);
        }

        return bytes;
    }

    /// <summary>存过盘了：那一条跟着记上存到哪（UI 线程）。</summary>
    public void MarkSaved(string id, string path)
    {
        if (Find(id) is not { } item)
        {
            return;
        }

        item.SavedPath = path;
        Execute("UPDATE shots SET saved_path = $p WHERE id = $id;", path, id);
        Changed?.Invoke();
    }

    /// <summary>又钉了一次（UI 线程）。</summary>
    public void MarkPinned(string id)
    {
        if (Find(id) is not { } item)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        item.PinnedAt = now;
        using var statement = _database.Connection.Prepare("UPDATE shots SET pinned_at = $at WHERE id = $id;");
        statement.BindInt64(1, now);
        statement.BindText(2, id);
        statement.Step();
        Changed?.Invoke();
    }

    /// <summary>
    /// 改标注回写同一条（UI 线程）：标注和成品换新的。两份图都还在编就先交过来（标注窗口先关再编），要读这一条的好等它，见 WritesDone；
    /// 成品没编成（null）的这一条不动，标注窗口自己说。<paramref name="maskedOriginal"/>：这次又画了马赛克时，打过码的新原图
    /// （第四轮体检 E6；标注里已经不带马赛克）。先把它写好，成功了再换标注和成品——中途失败或退出，库里的旧标注照旧、原图最多多一层码，
    /// 不会露出明文。没写成的说一声。
    /// </summary>
    /// <param name="croppedSize">
    /// 标注里裁剪过（PLAN-v11 F11）：maskedOriginal 是裁过的原图，这里是它的宽高，记录跟着改；当初框的那一块不对了，清掉
    /// （mac updateCropped：再钉就钉在正中，不会被拉回原来那么宽）。没裁时 null。
    /// </param>
    public void UpdateAnnotations(
        string id, IReadOnlyList<ShotAnnotationData> annotations, Task<byte[]?> composed, Task<byte[]?>? maskedOriginal = null,
        (int Width, int Height)? croppedSize = null)
    {
        // 标的是一张钉图（A、右键「标注…」）：换到钉图上，不进历史
        if (PinHost.TakesEdit(id, annotations, composed, maskedOriginal, croppedSize is not null) || Kept(id) is null)
        {
            return;
        }

        var write = RewriteAsync(WritesDone(id), id, annotations, composed, maskedOriginal, croppedSize);
        if (!write.IsCompleted)
        {
            _writes[id] = write;
        }
    }

    /// <summary>
    /// 这一条的回写（改了标注之后换成品、打过码的原图）都写完了没有：要读它的图的（拖出去、拷贝、存、钉、识字、再改标注）先等，
    /// 不然刚打上的码还没落盘，拿走的是打码之前的那张。UI 线程上调；不抛。
    /// </summary>
    public Task WritesDone(string id) => _writes.TryGetValue(id, out var write) ? write : Task.CompletedTask;

    private async Task RewriteAsync(
        Task before, string id, IReadOnlyList<ShotAnnotationData> annotations, Task<byte[]?> composed, Task<byte[]?>? maskedOriginal,
        (int Width, int Height)? croppedSize)
    {
        // 上一次的还没写完就排在它后面：连着改两次，留下的是后一次的
        await before;
        try
        {
            if (await composed is not { } composedPng)
            {
                return;
            }

            if (maskedOriginal is not null)
            {
                var masked = await maskedOriginal;
                if (masked is not null)
                {
                    await Task.Run(() => ReplaceAsync(ImagePath(id), masked));
                }

                if (Kept(id) is not null)
                {
                    if (masked is null)
                    {
                        Log.Warn("shots.mask-encode-failed");
                        ShowWriteFailed();
                        return;
                    }

                    // 盘上的原图刚换成新的（打了码、裁过）：认出来的字作废、排着照新图重识（mac originalRewritten）
                    ForgetText(id);
                }
            }

            // 删掉了、还放得回来的照样换完（库里没有它，下面的 UPDATE 改不到什么）：不然撤销以后拿到的是打码之前的成品
            if (Kept(id) is not { } item)
            {
                Erase(id);
                return;
            }

            item.Annotations = annotations.ToList();
            Remember(id, composedPng);
            Execute(
                "UPDATE shots SET annotations = $a WHERE id = $id;",
                ShotHistoryRules.EncodeAnnotations(annotations),
                id);
            if (croppedSize is { } size)
            {
                item.PixelWidth = size.Width;
                item.PixelHeight = size.Height;
                item.Frame = null;
                using var statement = _database.Connection.Prepare(
                    "UPDATE shots SET pixel_width = $1, pixel_height = $2, frame = NULL WHERE id = $3;");
                statement.BindInt64(1, size.Width);
                statement.BindInt64(2, size.Height);
                statement.BindText(3, id);
                statement.Step();
            }

            Changed?.Invoke();
            // 只有马赛克时标注是空的，成品照旧留一份：屏幕上「模糊」那档打进原图的是方块（MosaicBurn 的 ponytail）。
            var keeps = annotations.Count > 0 || maskedOriginal is not null;
            if (!await Task.Run(() => WriteOutputAsync(id, composedPng, keeps)))
            {
                ShowWriteFailed();
            }

            var bytes = await Task.Run(() => BytesOnDisk(id));
            if (Kept(id) is null)
            {
                Erase(id);
                return;
            }

            item.Bytes = bytes;
            using (var statement = _database.Connection.Prepare("UPDATE shots SET bytes = $1 WHERE id = $2;"))
            {
                statement.BindInt64(1, bytes);
                statement.BindText(2, id);
                statement.Step();
            }

            ThumbnailChanged?.Invoke(id);
        }
        catch (Exception ex)
        {
            // 新原图没换过去的走这里：旧标注、旧成品照旧
            Log.Error("shots.rewrite-failed", ex);
            if (Kept(id) is not null)
            {
                ShowWriteFailed();
            }
        }

        static void ShowWriteFailed() => NoticeHost.Show(T("没能存回"), T("文件写不进去"), NoticeTone.Error);
    }

    /// <summary>换成品和缩略图（没标注了就删掉成品）。成品写不进去时旧的那份也删：宁可拿到没画标注的，不拿上一版的。在线程池上跑。</summary>
    private static async Task<bool> WriteOutputAsync(string id, byte[] composedPng, bool keeps)
    {
        var written = true;
        try
        {
            if (keeps)
            {
                await ReplaceAsync(ComposedPath(id), composedPng);
            }
            else
            {
                TryDelete(ComposedPath(id));
            }
        }
        catch (Exception ex)
        {
            Log.Error("shots.output-write-failed", ex);
            TryDelete(ComposedPath(id));
            written = false;
        }

        try
        {
            if (await ImageCodec.ScaledPngAsync(composedPng, ShotHistoryRules.ThumbnailSide) is { } small)
            {
                await ReplaceAsync(ThumbnailPath(id), small);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.thumbnail-write-failed {ex.GetType().Name}");
        }

        return written;
    }

    /// <summary>
    /// 先写成临时名再换过去。别处正读着（拷贝、历史窗口的大预览）时换不过去：隔 100 ms 再试两次（复查 B3；自家的读都带
    /// FILE_SHARE_DELETE）。换不成抛出去、临时名不留。
    /// </summary>
    private static async Task ReplaceAsync(string path, byte[] data)
    {
        var temp = path + ".new";
        try
        {
            await File.WriteAllBytesAsync(temp, data);
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(temp, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (attempt < 2 && ex is IOException or UnauthorizedAccessException)
                {
                    await Task.Delay(100);
                }
            }
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    /// <summary>这一条的几份图一共多大（占用上限按它算）。</summary>
    private static long BytesOnDisk(string id)
        => new[] { ImagePath(id), ComposedPath(id), ThumbnailPath(id) }
            .Select(path => new FileInfo(path)).Where(file => file.Exists).Sum(file => file.Length);

    private static void Erase(string id)
    {
        TryDelete(ImagePath(id));
        TryDelete(ThumbnailPath(id));
        TryDelete(ComposedPath(id));
    }

    public ShotItem? Find(string id) => _items.FirstOrDefault(item => item.Id == id);

    /// <summary>原图（截图 / 长截图才有），来源一起记上（改标注时存储要）；文件没了返回 null。UI 线程上调。</summary>
    public static byte[]? ReadImage(string id)
    {
        var png = ReadFile(ImagePath(id));
        if (png is not null)
        {
            RememberSource(png, Instance?.Find(id)?.Source);
        }

        return png;
    }

    /// <summary>拷贝 / 存储 / 钉图用的成品：画了标注的是「编号-c.png」，没画的就是原图。</summary>
    public static byte[]? ReadOutput(string id) => ReadFile(ComposedPath(id)) ?? ReadFile(ImagePath(id));

    /// <summary>
    /// 读一个文件的全部字节；读的时候带 FILE_SHARE_DELETE、读完就放手（复查 B3：后台识字、拷贝正读着原图时，打码回写原图的
    /// File.Move(overwrite) 照样换得过去，不留临时名）。
    /// </summary>
    private static byte[]? ReadFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>这一条存过 / 录下来的那个文件还在不在（mac 2027-01-01：保存的文件夹是用户选的，可能在断了的网络盘上，不在界面线程上看）。</summary>
    public static Task<bool> FileExistsAsync(ShotItem item)
        => (item.FilePath ?? item.SavedPath) is { Length: > 0 } path ? IsThereAsync(path) : Task.FromResult(false);

    /// <summary>
    /// 在线程池上看一眼文件在不在。别的盘上的一个一个来：盘卡住时问一句要等几十秒，连着点几下也只占住一个线程，系统盘上的不跟着等。
    /// ponytail: 别的盘共用一条队，一块卡住时另一块上的也等着；真有人碰到再按盘分（mac 同）。
    /// </summary>
    public static Task<bool> IsThereAsync(string path)
        => IsAway(path) ? _lastLook = LookAsync(_lastLook, path) : Task.Run(() => File.Exists(path));

    private static Task<bool> _lastLook = Task.FromResult(true);

    private static async Task<bool> LookAsync(Task<bool> previous, string path)
    {
        await previous;
        return await Task.Run(() => File.Exists(path));
    }

    /// <summary>不在临时文件夹那块盘上（外接盘、网络盘、另一个分区）：看路径就知道，不碰盘。</summary>
    public static bool IsAway(string path)
        => !string.Equals(Path.GetPathRoot(path), Path.GetPathRoot(ScreenshotOutput.TempFolder), StringComparison.OrdinalIgnoreCase);

    // ---- 删

    /// <summary>用户删掉、还放得回来的那几批，后删的在后面（mac undoable）。</summary>
    private readonly List<List<ShotItem>> _undoable = new();

    private DispatcherQueueTimer? _forgetTimer;

    /// <summary>
    /// 删掉几条：记录当场删，录制的文件不动（它归保存的文件夹管）。<paramref name="undoable"/>：用户自己删的，图留 5 分钟、
    /// UndoRemove 放得回来（mac undoWindow）；过期清理、清空历史的图当场删。
    /// </summary>
    public void Remove(IReadOnlyCollection<string> ids, bool undoable = false)
    {
        if (ids.Count == 0)
        {
            return;
        }

        var doomed = new HashSet<string>(ids);
        var batch = _items.Where(item => doomed.Contains(item.Id)).ToList();
        _items.RemoveAll(item => doomed.Contains(item.Id));
        InTransaction(() =>
        {
            foreach (var id in doomed)
            {
                Execute("DELETE FROM shots WHERE id = $id;", id);
            }
        });
        foreach (var id in doomed)
        {
            _versions.Remove(id);
            _textFailed.Remove(id);
            if (WritesDone(id).IsCompleted)
            {
                _writes.Remove(id);
            }
        }

        if (!undoable)
        {
            EraseAll(doomed.ToList());
        }
        else if (batch.Count > 0)
        {
            _undoable.Add(batch);
            if (_forgetTimer is null)
            {
                _forgetTimer = _queue.CreateTimer();
                _forgetTimer.Interval = TimeSpan.FromMinutes(5);
                _forgetTimer.IsRepeating = false;
                _forgetTimer.Tick += (_, _) => ForgetRemoved();
            }

            // 每删一次重新计时（mac 同）
            _forgetTimer.Stop();
            _forgetTimer.Start();
        }

        Log.Info($"shots.removed count={doomed.Count} undoable={undoable}");
        Changed?.Invoke();
    }

    /// <summary>
    /// 把最近删的那一批放回来，交回放回来的编号（没有能放回来的是空的）。不当场按上限清：刚放回来就被清掉等于没放（mac undoRemove）。
    /// 晾衣绳上原来挂着的不跟着挂回去（mac 同）。
    /// </summary>
    public List<string> UndoRemove()
    {
        if (_undoable.Count == 0)
        {
            return new List<string>();
        }

        var batch = _undoable[^1];
        InTransaction(() => batch.ForEach(Insert));
        _undoable.RemoveAt(_undoable.Count - 1);
        var items = _items.Concat(batch).OrderByDescending(item => item.CreatedAt).ToList();
        _items.Clear();
        _items.AddRange(items);
        Log.Info($"shots.restored count={batch.Count}");
        Changed?.Invoke();
        if (NextUnread() is not null)
        {
            ScheduleText();
        }

        return batch.Select(item => item.Id).ToList();
    }

    /// <summary>
    /// 放不回来了：图真的删掉（5 分钟到了、清空历史、退出）。<paramref name="quitting"/>：退出那一刻线程池上的活跑不完，当场删
    /// （ShellRuntime.FinishSession）。
    /// </summary>
    public void ForgetRemoved(bool quitting = false)
    {
        _forgetTimer?.Stop();
        var ids = _undoable.SelectMany(batch => batch).Select(item => item.Id).ToList();
        _undoable.Clear();
        if (quitting)
        {
            ids.ForEach(Erase);
        }
        else if (ids.Count > 0)
        {
            EraseAll(ids);
        }
    }

    /// <summary>清空整个历史：记录和图都删，刚删掉还能撤销的那几批也一起（mac clear）；录制的文件不动。</summary>
    public void Clear()
    {
        Remove(_items.Select(item => item.Id).ToList());
        ForgetRemoved();
    }

    /// <summary>这一条还要不要：在历史里，或者删了还放得回来。</summary>
    private ShotItem? Kept(string id) => Find(id) ?? _undoable.SelectMany(batch => batch).FirstOrDefault(item => item.Id == id);

    private static void EraseAll(List<string> ids) => _ = Task.Run(() => ids.ForEach(Erase));

    /// <summary>一起成、一起不成（几条一批，不一条一条各自落盘；mac 第三轮体检 B9）。</summary>
    private void InTransaction(Action run)
    {
        _database.BeginTransaction();
        try
        {
            run();
            _database.Commit();
        }
        catch
        {
            _database.Rollback();
            throw;
        }
    }

    /// <summary>
    /// 目录里有、库里没有的图删掉，启动时做一次，只删这次启动之前就有的（ShotHistoryRules.Orphans）。直接问库里有哪些编号，不看 _items：
    /// 它不含这一版不认识的种类（更新版本写的）。一条记录都没有时不清：库丢了、重建成空的也是这样，图还能自己捡回来（mac 同）；
    /// 那一次还留一个记号，以后有了新记录，那之前的图也不清——不然再截一张、下次启动就把旧的全删了。
    /// </summary>
    private void RemoveOrphans(DateTime startedAt)
    {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var statement = _database.Connection.Prepare("SELECT id FROM shots;"))
        {
            while (statement.Step())
            {
                if (statement.GetText(0) is { } id)
                {
                    known.Add(id);
                }
            }
        }

        // 图不在了的记录（用备份恢复的库里有备份那天以后删掉的）：看不了、标不了，跟着清掉；录制的认它自己的文件，不算
        var shots = _items.Where(item => !ShotHistoryRules.IsRecording(item.Kind)).Select(item => item.Id).ToList();
        // 记号：修改时间以前的图不认得是谁的，不动
        var mark = new FileInfo(Path.Combine(Folder, ".keep"));
        _ = Task.Run(() =>
        {
            try
            {
                var files = new DirectoryInfo(Folder).EnumerateFiles().Select(file => (file.Name, file.CreationTimeUtc)).ToList();
                if (known.Count == 0)
                {
                    if (files.Count > 0)
                    {
                        File.WriteAllBytes(mark.FullName, Array.Empty<byte>());
                    }

                    return;
                }

                var orphans = ShotHistoryRules.Orphans(files, known, mark.Exists ? mark.LastWriteTimeUtc : DateTime.MinValue, startedAt);
                foreach (var name in orphans)
                {
                    TryDelete(Path.Combine(Folder, name));
                }

                if (orphans.Count > 0)
                {
                    Log.Info($"shots.orphans-removed count={orphans.Count}");
                }

                // 目录里一张都没有 = 整个目录被挪走了，记录先留着
                var empty = files.Count == 0 ? new List<string>() : shots.Where(id => !File.Exists(ImagePath(id))).ToList();
                if (empty.Count > 0)
                {
                    Log.Info($"shots.empty-removed count={empty.Count}");
                    _queue.TryEnqueue(() => Remove(empty));
                }
            }
            catch (Exception ex)
            {
                Log.Error("shots.orphans-failed", ex);
            }
        });
    }

    /// <summary>过期的、超总量的清掉（启动时、每记一条之后）。</summary>
    public void Prune()
    {
        var stale = Stale(SettingsService.Current.ShotHistoryDays, SettingsService.Current.ShotHistoryMegabytes);
        if (stale.Count > 0)
        {
            Remove(stale);
        }
    }

    /// <summary>干跑：换成这组上限会删掉几条（设置里改短保留期 / 改小占用之前先问，mac ShotHistory.pruneCount）。</summary>
    public int PruneCount(int days, int megabytes) => Stale(days, megabytes).Count;

    private List<string> Stale(int days, int megabytes) => ShotHistoryRules.Stale(
        _items.Select(item => new ShotStaleItem(item.Id, item.CreatedAt, item.Bytes)),
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        Math.Max(0, days),
        Math.Max(0, megabytes) * 1_048_576L);

    /// <summary>写进库里（新记的一条、撤销删除放回来的）。</summary>
    private void Insert(ShotItem item)
    {
        using var statement = _database.Connection.Prepare(
            $"INSERT INTO shots({Columns}) VALUES($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14);");
        statement.BindText(1, item.Id);
        statement.BindText(2, ShotHistoryRules.StorageName(item.Kind));
        statement.BindInt64(3, item.CreatedAt);
        statement.BindInt64(4, item.PixelWidth);
        statement.BindInt64(5, item.PixelHeight);
        statement.BindInt64(6, (long)Math.Round(item.Scale * 100));
        statement.BindText(7, item.Source);
        statement.BindText(8, item.SavedPath);
        statement.BindText(9, item.FilePath);
        statement.BindText(10, ShotHistoryRules.EncodeAnnotations(item.Annotations));
        if (item.PinnedAt is { } pinned)
        {
            statement.BindInt64(11, pinned);
        }
        else
        {
            statement.BindNull(11);
        }

        statement.BindInt64(12, item.Bytes);
        statement.BindText(13, item.Frame is { } frame
            ? $"{frame.Left},{frame.Top},{frame.Right},{frame.Bottom}"
            : null);
        statement.BindText(14, item.Text);
        statement.Step();
    }

    private void Add(ShotItem item)
    {
        _items.Insert(0, item);
        try
        {
            Insert(item);
            // 日志可记 StorageName：图片、视频、GIF 这几种
            Log.Info($"shots.recorded kind={ShotHistoryRules.StorageName(item.Kind)} bytes={item.Bytes}");
            Prune();
        }
        catch (Exception ex)
        {
            // 库写不进去（盘满了）：这次运行里照样看得到、改得了，等着编号的（标注窗口、存储）不跟着出错；重新打开就没有这一条了
            Log.Error("shots.insert-failed", ex);
        }

        Changed?.Invoke();
        if (ShotHistoryRules.ReadsText(item.Kind))
        {
            ScheduleText();
        }
    }

    private void Reload()
    {
        _items.Clear();
        using var statement = _database.Connection.Prepare(
            $"SELECT {Columns} FROM shots ORDER BY created_at DESC;");
        while (statement.Step())
        {
            if (ShotHistoryRules.Parse(statement.GetText(1)) is not { } kind || statement.GetText(0) is not { } id)
            {
                continue;
            }

            _items.Add(new ShotItem
            {
                Id = id,
                Kind = kind,
                CreatedAt = statement.GetInt64(2),
                PixelWidth = statement.GetInt32(3),
                PixelHeight = statement.GetInt32(4),
                Scale = Math.Max(1, statement.GetInt64(5)) / 100.0,
                Source = statement.GetText(6),
                SavedPath = statement.GetText(7),
                FilePath = statement.GetText(8),
                Annotations = ShotHistoryRules.DecodeAnnotations(statement.GetText(9)),
                PinnedAt = statement.IsNull(10) ? null : statement.GetInt64(10),
                Bytes = statement.GetInt64(11),
                Frame = ParseFrame(statement.GetText(12)),
                Text = statement.IsNull(13) ? null : statement.GetText(13) ?? string.Empty,
            });
        }
    }

    // ---- 图里的字（PLAN-v42 R216，mac ShotHistory.readNextText）

    /// <summary>排一轮：闲下来 5 秒才识一条，识完还有就再排一轮（旧的几百条也不一口气识完）。新记了一条截图、原图换过、启动时调。</summary>
    public void ScheduleText()
    {
        if (_textTimer is null)
        {
            _textTimer = _queue.CreateTimer();
            _textTimer.Interval = TimeSpan.FromSeconds(5);
            _textTimer.IsRepeating = false;
            _textTimer.Tick += (_, _) => ReadNextText();
        }

        _textTimer.Stop();
        _textTimer.Start();
    }

    /// <summary>
    /// 闲着（mac shotTextReader 的 isIdle + recorder == nil）：没在框选、长截图、录屏（连倒数）、录音（连待录），转 GIF / 压缩没在跑，
    /// 剪贴板的后台识字没在跑，启动器 / 剪贴板、翻译浮窗、主界面都收着（复查 C14），没开省电模式（同 mac 的低电量模式）。不闲就再等一轮。
    /// 停下以后还在存的录像、录音也算在忙（PLAN-v66 RecordingSaves；mac 存好才放掉 recorder）。
    /// </summary>
    private static bool Idle
        => !ScreenshotSession.IsActive && !ScrollingCapture.Active &&
           !RecordingHost.IsRecording && !RecordingCountdown.Active && !AudioHost.IsRecording && !AudioHost.IsArmed &&
           !RecordingSaves.Busy &&
           !GifService.IsRunning && !CompressionService.IsRunning && !OcrQueue.Running &&
           !OverlayHost.IsVisible && !TranslateHost.IsVisible && !HomePanel.IsVisible && !SavingEnergy();

    private static bool SavingEnergy()
    {
        try
        {
            return Windows.System.Power.PowerManager.EnergySaverStatus == Windows.System.Power.EnergySaverStatus.On;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>下一条该识的（新的在前：刚截的先能搜）。</summary>
    private ShotItem? NextUnread()
        => _items.FirstOrDefault(item => ShotHistoryRules.ReadsText(item.Kind) && item.Text is null && !_textFailed.Contains(item.Id));

    private int VersionOf(string id) => _versions.TryGetValue(id, out var version) ? version : 0;

    /// <summary>识下一条还没识的，一次只识一条；历史关着时不识、不补。识的这一会儿原图换过或者整条删了，这次的结果不要。</summary>
    private async void ReadNextText()
    {
        if (_readingText is not null || !IsOn || NextUnread() is not { } next)
        {
            return;
        }

        if (!Idle)
        {
            ScheduleText();
            return;
        }

        if (!OcrService.HasEngine)
        {
            // 没装识字组件：停下，不把整个历史记成识不成（复查 B11，同 OcrQueue）；下次新截一张 / 重启 / 打开截图功能时再看
            Log.Warn("shots.text-no-engine");
            return;
        }

        var id = next.Id;
        var version = VersionOf(id);
        _readingText = id;
        string? text = null;
        try
        {
            text = await Task.Run(() => RecognizeFileAsync(ImagePath(id)));
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.text-failed {ex.GetType().Name}");
        }

        OnUi(() =>
        {
            _readingText = null;
            if (text is null && !OcrService.HasEngine)
            {
                // 识的这一会儿识字组件没了（卸掉、换了语言）：同上，停下、这一条不记成识不成
                Log.Warn("shots.text-no-engine");
                return;
            }

            if (VersionOf(id) == version && Find(id) is { } item)
            {
                if (text is not null)
                {
                    item.Text = ShotHistoryRules.StoredText(text);
                    Execute("UPDATE shots SET ocr_text = $t WHERE id = $id;", item.Text, id);
                    Log.Info($"shots.text-read chars={item.Text.Length}");
                    TextRead?.Invoke(id);
                }
                else
                {
                    _textFailed.Add(id);
                }
            }

            if (IsOn && NextUnread() is not null)
            {
                ScheduleText();
            }
        });
    }

    /// <summary>原图换过了（马赛克打进去、裁过）：认出来的字作废，排着重识；正在识的那次也不要了。</summary>
    private void ForgetText(string id)
    {
        _versions[id] = VersionOf(id) + 1;
        _textFailed.Remove(id);
        if (Kept(id) is { Text: not null } item)
        {
            item.Text = null;
            Execute("UPDATE shots SET ocr_text = NULL WHERE id = $id;", id);
        }

        ScheduleText();
    }

    /// <summary>每次解码、识字的那一段有多少行（复查 C9）：4K 宽的长截图一段约 30 MB，原来整张 / 一万行一解要上百 MB。</summary>
    private const int TextBandRows = 2000;

    /// <summary>
    /// 识一个图片文件（线程池上；截图历史和剪贴板的图片共用）：识不了（文件没了、解不开）返回 null，没字返回 ""；一个引擎都没有时 OcrService
    /// 抛 InvalidOperationException（两边都自己认出来停下）。和「识字」同一条路（OcrService.RecognizeAsync：小字放大重认、词拼回一行、中日韩之间的空格去掉，复查 A7）。
    /// 先整个读进内存（带 FILE_SHARE_DELETE，读完就放手：打码回写原图的 File.Move 不撞，复查 B3）。宽过识字上限的按比例缩到上限；
    /// 长截图按段解码（复查 C9，BitmapTransform.Bounds 一次只解 TextBandRows 行），段尾往上 400 行里找一行空白切（找不到
    /// 硬切），攒够 MaxTextCharacters 个字就停（库里也只留这么多）。每一段里一个字都没有时 OcrService 自己切两半再认。
    /// </summary>
    internal static async Task<string?> RecognizeFileAsync(string path)
    {
        if (ReadFile(path) is not { } bytes)
        {
            return null;
        }

        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        using (var writer = new Windows.Storage.Streams.DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var max = OcrEngine.MaxImageDimension;
        var width = decoder.PixelWidth;
        var height = decoder.PixelHeight;
        if (width > max)
        {
            height = (uint)Math.Max(1, Math.Round(height * (double)max / width));
            width = max;
        }

        var parts = new List<string>();
        var characters = 0;
        var stride = (int)width * 4;
        for (uint top = 0; top < height && characters < ShotHistoryRules.MaxTextCharacters;)
        {
            var rows = Math.Min((uint)TextBandRows, height - top);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                new BitmapTransform
                {
                    ScaledWidth = width,
                    ScaledHeight = height,
                    InterpolationMode = BitmapInterpolationMode.Fant,
                    Bounds = new BitmapBounds { X = 0, Y = top, Width = width, Height = rows },
                },
                ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = new byte[stride * (int)rows];
            var buffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
            bitmap.CopyToBuffer(buffer);
            using (var reader = Windows.Storage.Streams.DataReader.FromBuffer(buffer))
            {
                reader.ReadBytes(pixels);
            }

            // 不是最后一段：从段尾往上 400 行里找一行空白，在那儿切（别把一行字切成两半），下一段从切口接着解
            var cut = (int)rows;
            if (top + rows < height)
            {
                for (var row = cut - 1; row > Math.Max(0, cut - 400); row--)
                {
                    if (OcrScale.IsBlankRow(pixels, stride, row))
                    {
                        cut = row + 1;
                        break;
                    }
                }
            }

            var slice = cut == rows ? pixels : pixels[..(cut * stride)];
            var (text, _) = await OcrService.RecognizeAsync(slice, (int)width, cut, joined: false);
            if (text.Trim() is { Length: > 0 } found)
            {
                parts.Add(found);
                characters += found.Length;
            }

            top += (uint)cut;
        }

        return string.Join('\n', parts);
    }

    private static PixelBounds? ParseFrame(string? text)
    {
        var parts = text?.Split(',');
        return parts is { Length: 4 } &&
               int.TryParse(parts[0], out var left) && int.TryParse(parts[1], out var top) &&
               int.TryParse(parts[2], out var right) && int.TryParse(parts[3], out var bottom)
            ? new PixelBounds(left, top, right, bottom)
            : null;
    }

    /// <summary>原图（可以没有）、成品（画了标注才有）和缩略图写盘，返回一共多少字节；写不成返回 null。在线程池上跑。</summary>
    private static async Task<long?> WriteFilesAsync(
        string id, byte[]? originalPng, byte[] thumbnailSource, byte[]? composedPng)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            long bytes = 0;
            if (originalPng is not null)
            {
                await File.WriteAllBytesAsync(ImagePath(id), originalPng);
                bytes += originalPng.Length;
            }

            if (composedPng is not null)
            {
                await File.WriteAllBytesAsync(ComposedPath(id), composedPng);
                bytes += composedPng.Length;
            }

            if (await ImageCodec.ScaledPngAsync(thumbnailSource, ShotHistoryRules.ThumbnailSide) is { } small)
            {
                await File.WriteAllBytesAsync(ThumbnailPath(id), small);
                bytes += small.Length;
            }

            return bytes;
        }
        catch (Exception ex)
        {
            Log.Warn($"shots.write-failed {ex.GetType().Name}");
            Erase(id);
            return null;
        }
    }

    private void Execute(string sql, string? first, string second)
    {
        using var statement = _database.Connection.Prepare(sql);
        statement.BindText(1, first);
        statement.BindText(2, second);
        statement.Step();
    }

    private void Execute(string sql, string only)
    {
        using var statement = _database.Connection.Prepare(sql);
        statement.BindText(1, only);
        statement.Step();
    }

    private void OnUi(Action action)
    {
        if (_queue.HasThreadAccess)
        {
            action();
        }
        else
        {
            _queue.TryEnqueue(() => action());
        }
    }

    internal static string NewId() => Guid.NewGuid().ToString("D").ToUpperInvariant();

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 删不掉留着，下次清理再试。
        }
    }
}
