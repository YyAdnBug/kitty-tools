// 停下以后等录像、录音真的存好（PLAN-v66 第二轮，复查 1、3、4；照 mac ScreenRecorder.finalize / settle / recover，录屏录音共用）：
// 「进行中」开录时记下、真存好了才划掉，记的是一列（设置里 RecordingPending / AudioPending，这台电脑自己的，不导出不同步）；
// 等的时候界面照常用，超过 1 秒亮「正在存储录屏…」；还没存完就退出、更新重开、关机的，退出时等一等，等不完的下次启动接着存（RecoverAsync）。
// 录着、存着的时候不让电脑自己睡（KeepAwake，两边一起算：以前录音不管，没人碰键鼠时录到一半电脑睡了就断）。都在界面线程上调。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal static partial class RecordingSaves
{
    /// <summary>超过这么久没存完才出提示（mac 同：1 秒）。</summary>
    private const int SlowMs = 1000;

    /// <summary>进度提示 60 秒没动静自己收：隔这么久续一次。</summary>
    private const int RefreshMs = 20_000;

    /// <summary>退出时每一段最多等多久（秒，醒着的）。</summary>
    private const int ExitSeconds = 20;

    /// <summary>找回来的不止一段：前一条提示留这么久再出下一条。</summary>
    private const int NextNoticeMs = 5000;

    private sealed record Take(RecordingFile File, bool Screen, bool ToGif);

    /// <summary>停下了、还没存完的。</summary>
    private static readonly List<Take> Open = new();

    /// <summary>有录像、录音还在存：这时别装更新、别当成闲着。</summary>
    public static bool Busy => Open.Count > 0;

    /// <summary>开录了：记进「进行中」。</summary>
    public static void Begin(RecordingFile file, bool screen) => Change(screen, pending => RecordFiles.Add(pending, file.Temporary));

    public static void Forget(string path, bool screen) => Change(screen, pending => RecordFiles.Remove(pending, path));

    /// <summary>
    /// 等它存好（叫停之前就调，退出时才知道还有它）：交回存好的文件；没存成、什么都没录下、放弃了是 null。
    /// toGif：存好的录像还要转成 GIF，「进行中」改记它，转完由调用方划掉（Forget）。
    /// </summary>
    public static async Task<string?> WaitAsync(RecordingFile file, bool screen, bool toGif = false)
    {
        var take = new Take(file, screen, toGif);
        Open.Add(take);
        KeepAwake();
        try
        {
            if (await Task.WhenAny(file.Saved, Task.Delay(SlowMs)) != file.Saved && !file.Discarded)
            {
                var title = screen ? T("正在存储录屏…") : T("正在存储录音…");
                NoticeHost.ShowProgress(title, string.Empty, double.NaN, screen ? Glyphs.VideoFilled : Glyphs.Microphone);
                while (await Task.WhenAny(file.Saved, Task.Delay(RefreshMs)) != file.Saved)
                {
                    NoticeHost.UpdateProgress(title, string.Empty, double.NaN);
                }

                NoticeHost.HideIfShowing(title);
            }

            var path = await file.Saved;
            Settled(take, path);
            return path;
        }
        finally
        {
            Open.Remove(take);
            KeepAwake();
        }
    }

    /// <summary>
    /// 放回放弃的那一段（提示上的「放回」，录屏录音共用，mac putBack）：重新记进「进行中」，挪出回收站，照停下时那样收尾、等它存好。
    /// 交回存好的文件；没放回来、没存成是 null（提示已经出了）。
    /// </summary>
    public static async Task<string?> PutBackAsync(RecordingFile dropped, bool screen, bool toGif = false)
    {
        if (dropped.Recycled is not { } item)
        {
            return null;
        }

        var file = dropped.Again();
        Begin(file, screen);
        var saving = WaitAsync(file, screen, toGif);
        var problem = await Task.Run(() => file.Restore(item));
        var path = await saving;
        Log.Info($"record.put-back screen={screen} back={problem is null} ok={path is not null} bytes={file.Bytes}");
        if (problem is not null)
        {
            Forget(file.Temporary, screen);
            NoticeHost.Show(screen ? T("没能放回录屏") : T("没能放回录音"), problem, NoticeTone.Warning);
        }
        else if (path is null)
        {
            RecordingHost.NotSaved(screen, file.Temporary, null);
        }

        return path;
    }

    /// <summary>「已放弃录屏 / 录音」（mac discardIsland）：移进回收站的带「放回」；什么都没录下、移不进去直接删了的说没有保存。</summary>
    public static void ShowDiscarded(RecordingFile file, bool screen, Action putBack)
    {
        var title = screen ? T("已放弃录屏") : T("已放弃录音");
        if (file.Recycled is null)
        {
            NoticeHost.Show(title, T("没有保存"), NoticeTone.Normal);
            return;
        }

        NoticeHost.Show(title, T("已移到回收站"), NoticeTone.Normal, new NoticeAction(T("放回"), putBack));
    }

    /// <summary>存好了（或者放弃了、删掉了）才划掉；没存成的留着，临时文件还在，下次启动再存一次。</summary>
    private static void Settled(Take take, string? path)
    {
        if (path is null && !take.File.Discarded)
        {
            return;
        }

        Change(take.Screen, pending =>
        {
            var rest = RecordFiles.Remove(pending, take.File.Temporary);
            return take.ToGif && path is not null ? RecordFiles.Add(rest, path) : rest;
        });
    }

    /// <summary>退出、更新重开、关机：叫停了的等它们存好；等不到的「进行中」还记着，下次启动接着存。</summary>
    public static void FinishOnExit()
    {
        foreach (var take in Open.ToArray())
        {
            var path = take.File.Wait(ExitSeconds);
            Log.Info($"record.exit-saved ok={path is not null} discarded={take.File.Discarded}");
            Settled(take, path);
        }

        RecordingHost.ReleaseStage();
        AudioHost.DropOpening();
    }

    /// <summary>
    /// 上次没存完的（闪退、断电、没等存完就退出、盘当时写不进去）：接着存，存在它自己的文件夹里、用开录那一刻的名字。没有时限，
    /// 都在线程池上。文件夹不在的（移动硬盘没插）记着、不吭声；存不成的说一声文件在哪，下次再试。
    /// </summary>
    public static async Task RecoverAsync()
    {
        var settings = SettingsService.Current;
        if (settings.RecordingTempPath is not null || settings.AudioTempPath is not null)
        {
            // 0.8.0 以前各只记一个
            settings.RecordingPending = Adopted(settings.RecordingPending, settings.RecordingTempPath);
            settings.AudioPending = Adopted(settings.AudioPending, settings.AudioTempPath);
            settings.RecordingTempPath = null;
            settings.AudioTempPath = null;
            SettingsService.Save();
        }

        // 先都读好：恢复的这一会儿又开录的那一段也会记进来，它不是「上次没正常结束」的
        var left = (settings.RecordingPending ?? []).Select(path => (Path: path, Screen: true))
            .Concat((settings.AudioPending ?? []).Select(path => (Path: path, Screen: false)))
            .ToList();
        var shown = false;
        foreach (var (path, screen) in left)
        {
            var (next, saved, opens, bytes) = await Task.Run(() => Recover(path, screen));
            Log.Info($"record.recovered screen={screen} next={next} ok={saved is not null} opens={opens} bytes={bytes}");
            if (next == RecordLeftover.Drop || saved is not null)
            {
                Forget(path, screen);
            }

            if (next is RecordLeftover.Drop or RecordLeftover.Wait)
            {
                continue;
            }

            if (shown)
            {
                await Task.Delay(NextNoticeMs);
            }

            shown = true;
            if (saved is not null && opens)
            {
                NoticeHost.Show(
                    screen ? T("上次录屏没有正常结束，已保存") : T("上次录音没有正常结束，已保存"),
                    Path.GetFileName(saved), NoticeTone.Normal, NoticeActions.Reveal(saved));
                continue;
            }

            // 没存成、打不开的：说在哪、多大（mac recoverOne）
            var file = saved ?? path;
            var title = (screen, opens) switch
            {
                (true, true) => T("上次录屏没有正常结束"),
                (true, false) => T("上次录屏没有正常结束，文件打不开"),
                (false, true) => T("上次录音没有正常结束"),
                (false, false) => T("上次录音没有正常结束，文件打不开"),
            };
            NoticeHost.Show(title, $"{file} · {Sizes.Text(bytes)}", NoticeTone.Warning, NoticeActions.Reveal(file));
        }
    }

    private static List<string>? Adopted(List<string>? pending, string? old)
        => string.IsNullOrEmpty(old) ? pending : RecordFiles.Add(pending, old);

    private static (RecordLeftover Next, string? Saved, bool Opens, long Bytes) Recover(string path, bool screen)
    {
        var folder = Path.GetDirectoryName(path);
        var next = RecordFiles.Next(path, File.Exists(path), Directory.Exists(folder));
        if (next is RecordLeftover.Drop or RecordLeftover.Wait)
        {
            return (next, null, false, 0);
        }

        var saved = next == RecordLeftover.Adopt ? path : null;
        try
        {
            if (next == RecordLeftover.Settle)
            {
                var final = Path.Combine(folder ?? string.Empty, RecorderRules.FileName(File.GetCreationTime(path), audio: !screen));
                saved = RecordingFile.Land(path, final, remux: true, () => false);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"record.recover-failed {ex.GetType().Name}");
        }

        var file = new FileInfo(saved ?? path);
        return (next, saved, Mp4Remux.Opens(file.FullName), file.Exists ? file.Length : 0);
    }

    private static void Change(bool screen, Func<List<string>?, List<string>> change)
    {
        var settings = SettingsService.Current;
        if (screen)
        {
            settings.RecordingPending = change(settings.RecordingPending);
        }
        else
        {
            settings.AudioPending = change(settings.AudioPending);
        }

        SettingsService.Save();
    }

    /// <summary>
    /// 录着、存着时不让电脑自己睡（暂停时放开，同 mac beginActivity）。录着屏幕、系统声音时屏幕也不自己关：关屏常跟着锁屏，一锁就停；
    /// 只录麦克风的屏幕照常关、照录。开录、暂停、继续、停下时各调一次。
    /// </summary>
    public static void KeepAwake()
    {
        var screen = RecordingHost.IsRecording && !RecordingHost.IsPaused;
        var audio = AudioHost.IsRecording && !AudioHost.IsPaused;
        // 状态屏的「不睡眠 / 屏幕常亮」也在这里合上（同一个线程的同一份状态）
        var flags = EsContinuous | StatusScreenHost.PowerFlags;
        if (screen || audio || Busy)
        {
            flags |= EsSystemRequired;
        }

        if (screen || (audio && AudioHost.RecordsSystemAudio))
        {
            flags |= EsDisplayRequired;
        }

        SetThreadExecutionState(flags);
    }

    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);
}
