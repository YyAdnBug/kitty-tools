// 图片的后台识字（第三版 §5，E4）：一张一张排队，结果写进 clips.ocr_text。
// 和截图历史、「识字」同一条路（ShotHistory.RecognizeFileAsync → OcrService，PLAN-v59、PLAN-v64；mac recognizeText(in:)）：长图分段、小字放大、中文之间没有空格、一行一行留着换行。
// 只认图片文件；某一张失败就落成空串（= 识过、没字），下次启动也不再重试（REVIEW R46）。
// 剪贴板列表只许 UI 线程碰：排队取下一张、写结果都回 UI 线程，后台线程只解码和识字。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static class OcrQueue
{
    /// <summary>识完一张歇多久再识下一张：一次复制很多图时别把几个核一直占着。</summary>
    private const int RestMilliseconds = 1000;

    private static DispatcherQueue? _dispatcher;
    private static bool _running;

    public static void Start(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        _ = Task.Run(PumpAsync);
    }

    /// <summary>正在识剪贴板的图（截图历史补字时先让它一轮，两边不同时识，PLAN-v42 R216，mac clipboardStore.isRecognizing）。</summary>
    public static bool Running => _running;

    /// <summary>新图片入库后踢一下（已经跑着就不管）。</summary>
    public static void Kick() => _ = Task.Run(PumpAsync);

    private static async Task PumpAsync()
    {
        if (_running || _dispatcher is null)
        {
            return;
        }

        _running = true;
        try
        {
            while (true)
            {
                if (await NextAsync() is not { } next)
                {
                    break;
                }

                if (!OcrService.HasEngine)
                {
                    // 没装识字组件：这一轮停下，不把图记成「识过」，装上以后下次 Kick 照样能识。
                    Log.Warn("clipboard.ocr-no-engine");
                    break;
                }

                // 失败（文件没了、解不开、识字抛错）也落成空串，免得每次启动都整张再解一遍、再失败一遍。
                var text = await RecognizeAsync(next.Path);
                if (text is null && !OcrService.HasEngine)
                {
                    // 识到一半才发现一个引擎都没有（随包的加载不了、系统的又没装）：同上，停下、不记成识过
                    Log.Warn("clipboard.ocr-no-engine");
                    break;
                }

                text ??= string.Empty;
                _dispatcher.TryEnqueue(() => ClipboardService.Instance?.Store.SetOcrText(next.Id, text));
                Log.Info($"clipboard.ocr-done bytes={next.Bytes} chars={text.Length}");
                await Task.Delay(RestMilliseconds);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.ocr-failed {ex.GetType().Name}");
        }
        finally
        {
            _running = false;
        }
    }

    /// <summary>待识的下一张：回 UI 线程去取；没有了（或者派不回去）返回 null。</summary>
    private static Task<(long Id, int Bytes, string Path)?> NextAsync()
    {
        var done = new TaskCompletionSource<(long Id, int Bytes, string Path)?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var queued = _dispatcher!.TryEnqueue(() =>
        {
            try
            {
                var store = ClipboardService.Instance?.Store;
                // 设置里关了「识别图片中的文字」：不再排队识字（mac clipboardImageOcr）。
                var next = SettingsService.Current.ClipboardImageOcr ? store?.PendingOcr(limit: 1).FirstOrDefault() : null;
                done.TrySetResult(next is null || store is null
                    ? null
                    : (next.Id, next.ImageBytes, store.Images.PathFor(next.Id)));
            }
            catch (Exception ex)
            {
                Log.Warn($"clipboard.ocr-next-failed {ex.GetType().Name}");
                done.TrySetResult(null);
            }
        });
        if (!queued)
        {
            done.TrySetResult(null);
        }

        return done.Task;
    }

    /// <summary>识一张；识不了（文件没了、解不开、识字出错）返回 null，没字返回 ""。</summary>
    private static async Task<string?> RecognizeAsync(string path)
    {
        try
        {
            return await ShotHistory.RecognizeFileAsync(path) is { } text ? ShotHistoryRules.StoredText(text) : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.ocr-image-failed {ex.GetType().Name}");
            return null;
        }
    }
}
