// 正在录的那个文件，从开录到存好（PLAN-v66 第二轮，复查 1、3、5、13、14）：WGC、GDI、录音三种录制器共用。
// 录着写的是同一个文件夹里点开头的临时文件；停下以后由录制线程自己收尾（Settle）：分段 MP4 无损转存成普通 MP4，再改成正式的名字；
// 转不成就把分段的原样改名（能放）；连改名都不成，临时文件留在原地、「进行中」还记着它，下次启动接着存。
// 界面不在这儿等：Halted 是画面声音都停了（收摄像头小窗、显示回桌面图标），Saved 是真的存好了——存好之前不说「已保存」、不划「进行中」。
// 放弃的（Discard）不转存，直接删。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed class RecordingFile
{
    private readonly string _final;
    private readonly bool _fragmented;
    private readonly TaskCompletionSource _halted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<string?> _saved = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _discarded;

    private RecordingFile(string temporary, string final, bool fragmented)
    {
        Temporary = temporary;
        _final = final;
        _fragmented = fragmented;
    }

    /// <param name="fragmented">录着写的是分段 MP4，停下后要转存（GDI 那条直接写普通 MP4，只改名）。</param>
    public static RecordingFile In(string folder, bool audio, bool fragmented)
        => new(Path.Combine(folder, RecordFiles.TemporaryName(Guid.NewGuid())),
            Path.Combine(folder, RecorderRules.FileName(DateTime.Now, audio)), fragmented);

    public string Temporary { get; }

    /// <summary>画面、声音都不再往里写了。</summary>
    public Task Halted => _halted.Task;

    /// <summary>存好的文件；没存成（临时文件还在）、什么都没录下、放弃了是 null。</summary>
    public Task<string?> Saved => _saved.Task;

    /// <summary>存好的有多大（日志用）。</summary>
    public long Bytes { get; private set; }

    public bool Discarded => _discarded;

    /// <summary>没人叫停、自己停下的原因（写不进去了、出错了；第一个为准，给用户看的）。录制线程写，Halted / Saved 之后读；照常停的是 null。</summary>
    public string? Failure { get; private set; }

    public void Fail(string reason) => Failure ??= reason;

    /// <summary>不要了：收尾时不转存、直接删；正转着的停下来。</summary>
    public void Discard() => _discarded = true;

    public void Halt() => _halted.TrySetResult();

    /// <summary>录制线程的最后一步。empty：一帧画面、一点声音都没写进去（开录失败的也是），留下的是个空壳，删掉。</summary>
    public void Settle(bool empty)
    {
        Halt();
        string? path = null;
        try
        {
            if (!empty && !_discarded && File.Exists(Temporary))
            {
                path = Land(Temporary, _final, _fragmented, () => _discarded);
            }

            if (empty || _discarded)
            {
                Delete(path ?? Temporary);
                path = null;
            }

            // 先记下再交出去：交出去那一刻起它就可能被挪走、转成 GIF 后删掉
            Bytes = path is null ? 0 : new FileInfo(path).Length;
        }
        catch (Exception ex)
        {
            Log.Warn($"record.settle-failed {ex.GetType().Name}");
        }
        finally
        {
            _saved.TrySetResult(path);
        }
    }

    /// <summary>同步等它存好（自检、退出时）：等不到也是 null，临时文件和「进行中」都还在。</summary>
    public string? Wait(int seconds) => RecordWait.Awake(seconds, ms => Saved.Wait(ms)) ? Saved.Result : null;

    /// <summary>
    /// 临时文件 → 正式的名字（停下时、下次启动找回时同一套）。没有时限：转存自己看着有没有在走（Mp4Remux），几个 GB 的写到慢盘上也等它写完。
    /// 不在界面线程上调。断电时写坏的读不出来，照样改成正常的名字；打不打得开由找回的那边查（Mp4Remux.Opens）、照实说。
    /// </summary>
    public static string? Land(string temporary, string final, bool remux, Func<bool> cancelled)
    {
        if (remux)
        {
            var staging = RecordFiles.Staging(temporary);
            Delete(staging);
            if (Mp4Remux.Run(temporary, staging, cancelled) && Rename(staging, final) is { } path)
            {
                Delete(temporary);
                return path;
            }

            Delete(staging);
        }

        return cancelled() ? null : Rename(temporary, final);
    }

    /// <summary>改名：不盖已有的；杀毒、索引刚好开着它的那一下（几百毫秒）等一等再试。</summary>
    private static string? Rename(string from, string to)
    {
        for (var attempt = 1; ; attempt++)
        {
            var target = RecordFiles.Unique(to, File.Exists);
            try
            {
                File.Move(from, target);
                return target;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"record.rename-failed 0x{ex.HResult:X8} attempt={attempt}");
                if (attempt == 5)
                {
                    return null;
                }

                Thread.Sleep(200);
            }
        }
    }

    internal static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"record.delete-failed {ex.GetType().Name}");
        }
    }
}
