// 分段 MP4 → 普通 MP4 的无损重封装（REVIEW R23）：录制时写 FMPEG4，停止时把临时文件的两路
// 压缩样本原样搬进一个普通 MP4，不重编码。闪退 / 断电时临时文件本身是分段 MP4，也能放。
//
// 用 Media Foundation 的 SourceReader + SinkWriter：
// - 一个 SourceReader 同时读视频 / 音频，ReadSample(ANY_STREAM) 按实际交错顺序取样本；
//   之前每路各开一个 reader，带音轨的长文件会在 copy-video 卡住（R24 探针发现）。
// - 每一路用 GetNativeMediaType 取原生压缩类型，AddStream / SetInputMediaType 都传同一个类型；
// - 时间戳按每一路的第一帧归零；
// - 每一路都读到头才算完（PLAN-v66 第二轮，复查 13：以前哪一路先到头、碰上一个空样本就当全部读完，后面的没了还算成功）；
// - 没有固定的时限，看它有没有在走（复查 1、3）：样本在一个个写就一直等（几个 GB 写到慢盘上要几分钟），一分钟没动静才当卡死、叫停；
// - 失败时调用方把分段文件原样改名（至少能放）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Media.MediaFoundation;

namespace KittyTools;

internal static unsafe class Mp4Remux
{
    private const uint AnyStream = 0xFFFFFFFE;
    private const uint StreamError = 0x00000001;
    private const uint EndOfStream = 0x00000002;

    /// <summary>连着多少次读不到样本算坏源（正常的空档一次就过去）。</summary>
    private const int MaxEmpty = 10_000;

    private static readonly Guid MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    private static readonly Guid VideoMajor = new("73646976-0000-0010-8000-00AA00389B71");
    private static readonly Guid AudioMajor = new("73647561-0000-0010-8000-00AA00389B71");
    private static readonly Guid TranscodeContainerType = new("150ff23f-4abc-478b-ac4f-e1916fba1cca");
    private static readonly Guid Mpeg4Container = new("dc6cd05d-b9d0-40ef-bd35-fa622c1ab28a");
    private static readonly Guid EnableHardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0");

    /// <summary>多久没写进一个样本算卡死（醒着的时间，RecordWait）。</summary>
    private const int StallSeconds = 60;

    /// <summary>
    /// 重封装。坏源、驱动卡住时不跟着一起卡死：没动静了叫停，等它放开两边的文件再交回（放不开的算没成，源文件还占着、
    /// 改不了名，留给下次启动）。不在界面线程上调。
    /// </summary>
    public static bool Run(string source, string destination, Func<bool> cancelled)
    {
        long steps = 0;
        var stalled = false;
        var task = Task.Run(() => Copy(
            source, destination, () => Interlocked.Increment(ref steps), () => Volatile.Read(ref stalled) || cancelled()));
        while (!task.IsCompleted)
        {
            var seen = Interlocked.Read(ref steps);
            if (!RecordWait.Awake(StallSeconds, ms => task.Wait(ms) || Interlocked.Read(ref steps) != seen))
            {
                Log.Warn($"record.remux-stalled samples={seen}");
                Volatile.Write(ref stalled, true);
                return RecordWait.Awake(5, ms => task.Wait(ms)) && task.Result;
            }
        }

        return task.Result;
    }

    /// <summary>
    /// 打得开吗（mac 找回时看的 isPlayable）：读得到一个样本就算。没转成、原样改名的不一定能放（断电时写坏的），也不一定坏（盘满了没转成）。
    /// 半分钟没读出来当打不开。不在界面线程上调。
    /// </summary>
    public static bool Opens(string path)
    {
        var task = Task.Run(() => ReadsSample(path));
        return RecordWait.Awake(30, ms => task.Wait(ms)) && task.Result;
    }

    private static bool ReadsSample(string path)
    {
        IMFSourceReader* reader = null;
        var started = false;
        try
        {
            started = PInvoke.MFStartup(0x00020070, 0).Succeeded;
            if (!started || PInvoke.MFCreateSourceReaderFromURL(path, null, &reader).Failed || reader is null)
            {
                return false;
            }

            for (var empty = 0; empty < 100; empty++)
            {
                IMFSample* sample = null;
                reader->ReadSample(AnyStream, 0, out _, out var flags, out _, &sample);
                if (sample is not null)
                {
                    sample->Release();
                    return true;
                }

                if ((flags & StreamError) != 0)
                {
                    return false;
                }
            }

            return false;
        }
        catch (Exception ex)
        {
            Log.Warn($"record.open-check {ex.GetType().Name} 0x{ex.HResult:X8}");
            return false;
        }
        finally
        {
            if (reader is not null)
            {
                reader->Release();
            }

            if (started)
            {
                PInvoke.MFShutdown();
            }
        }
    }

    private static bool Copy(string source, string destination, Action step, Func<bool> cancelled)
    {
        var started = Environment.TickCount64;
        IMFSourceReader* reader = null;
        IMFSinkWriter* writer = null;
        IMFAttributes* attributes = null;
        try
        {
            if (PInvoke.MFStartup(0x00020070, 0).Failed)
            {
                Log.Warn("record.remux-failed startup");
                return false;
            }

            if (PInvoke.MFCreateAttributes(&attributes, 1).Failed || attributes is null)
            {
                Log.Warn("record.remux-failed attributes");
                return false;
            }

            var container = Mpeg4Container;
            attributes->SetGUID(TranscodeContainerType, container);
            attributes->SetUINT32(EnableHardwareTransforms, 0);
            if (PInvoke.MFCreateSinkWriterFromURL(destination, null, attributes, &writer).Failed || writer is null)
            {
                Log.Warn("record.remux-failed sink-writer");
                return false;
            }

            if (PInvoke.MFCreateSourceReaderFromURL(source, null, &reader).Failed || reader is null)
            {
                Log.Warn("record.remux-failed source-reader");
                return false;
            }

            var outputs = new uint[8];
            var firsts = new long[8];
            Array.Fill(outputs, uint.MaxValue);
            Array.Fill(firsts, -1);
            var mapped = 0;
            for (uint index = 0; index < outputs.Length; index++)
            {
                IMFMediaType* native = null;
                try
                {
                    reader->GetNativeMediaType(index, 0, &native);
                    if (native is null)
                    {
                        break;
                    }

                    Guid major;
                    native->GetGUID(MajorType, out major);
                    if (major != VideoMajor && major != AudioMajor)
                    {
                        continue;
                    }

                    uint output = 0;
                    writer->AddStream(native, &output);
                    writer->SetInputMediaType(output, native, null);
                    outputs[index] = output;
                    mapped++;
                }
                catch (Exception ex) when (ex.HResult == unchecked((int)0xC00D36B3))
                {
                    // 没有这一路编号了。
                    break;
                }
                finally
                {
                    if (native is not null)
                    {
                        native->Release();
                    }
                }
            }

            if (mapped == 0)
            {
                Log.Warn("record.remux no-streams");
                return false;
            }

            writer->BeginWriting();
            var written = 0;
            var empty = 0;
            var ended = new bool[outputs.Length];
            var left = mapped;
            while (left > 0)
            {
                step();
                if (cancelled())
                {
                    Log.Info($"record.remux cancelled samples={written}");
                    return false;
                }

                uint actual = 0;
                uint flags = 0;
                long timestamp = 0;
                IMFSample* sample = null;
                try
                {
                    reader->ReadSample(AnyStream, 0, out actual, out flags, out timestamp, &sample);
                    if ((flags & StreamError) != 0)
                    {
                        Log.Warn($"record.remux stream-error stream={actual} written={written}");
                        return false;
                    }

                    if (actual >= outputs.Length || outputs[actual] == uint.MaxValue)
                    {
                        // 没建的那几路（正常没有）：一直只给它们的话按空的数
                        if (++empty > MaxEmpty)
                        {
                            return false;
                        }

                        continue;
                    }

                    if (sample is null)
                    {
                        if ((flags & EndOfStream) != 0 && !ended[actual])
                        {
                            ended[actual] = true;
                            left--;
                        }
                        else if ((flags & EndOfStream) != 0)
                        {
                            // 已经到头的那一路反复说到头：哪一路都没有东西了（有的话给的是它的样本）
                            left = ++empty > 100 ? 0 : left;
                        }
                        else if (++empty > MaxEmpty)
                        {
                            // 中间的空档一两个（STREAMTICK）接着读；一直是空的就是坏了
                            Log.Warn($"record.remux empty stream={actual} written={written}");
                            return false;
                        }

                        continue;
                    }

                    empty = 0;

                    if (firsts[actual] < 0)
                    {
                        firsts[actual] = timestamp;
                    }

                    // 防的是坏源让 ReadSample 一直不给结束：24 小时的时间戳、两千万个样本，远超能录的长度。
                    // 撞上了算失败（调用方保留整段分段 MP4），不能把截掉的半截当成功——以前上限是 90 秒（100 ns 单位的
                    // 9 亿）和 20 万个样本：超过一分半的录屏、录音都只存下前 90 秒，临时文件还被删了（2026-11-03 R24 的
                    // 10 分钟重测查出来的，0.1.0 就这样）。
                    if (++written > 20_000_000 || timestamp - firsts[actual] > 864_000_000_000L)
                    {
                        Log.Warn($"record.remux cap stream={actual} written={written}");
                        return false;
                    }

                    sample->SetSampleTime(timestamp - firsts[actual]);
                    writer->WriteSample(outputs[actual], sample);
                }
                finally
                {
                    if (sample is not null)
                    {
                        sample->Release();
                    }
                }
            }

            if (written == 0)
            {
                Log.Warn("record.remux no-samples");
                return false;
            }

            writer->Finalize();
            var ok = File.Exists(destination) && new FileInfo(destination).Length > 0;
            Log.Info($"record.remux ok={ok} ms={Environment.TickCount64 - started} samples={written}");
            return ok;
        }
        catch (Exception ex)
        {
            Log.Warn($"record.remux-failed {ex.GetType().Name} 0x{ex.HResult:X8}");
            return false;
        }
        finally
        {
            if (reader is not null)
            {
                reader->Release();
            }

            if (writer is not null)
            {
                writer->Release();
            }

            if (attributes is not null)
            {
                attributes->Release();
            }

            PInvoke.MFShutdown();
        }
    }
}
