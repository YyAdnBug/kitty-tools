// 随包的识字引擎（PLAN-v59 §3.3）：PP-OCRv6 small 两个 ONNX 模型（检测哪里有字、识别写的什么）在 ONNX Runtime 上跑，只用本机 CPU、不联网。
// 前后处理都在 Core（OcrDetect、OcrCtc、OcrShape）；什么时候用它、什么时候退回系统识字在 OcrService。
// 懒建：第一次识字才加载（约 0.25 秒，识字 / 截图翻译一开始框选就先建着，见 Prewarm），最后一次用完 60 秒放掉（两个会话约 80 MB）。
// 加载不了（文件缺、DLL 起不来、模型和字表不是一套）记一次日志，这次运行不再试，一律走系统识字。
// 线程和内存按 reference/ppocr/README.md 量过的来（REVIEW R338）：4 个线程（默认全部物理核，大小核混着反而慢五倍）、一行一跑（按批补到最宽那行，
// 更慢、内存翻倍）、每次跑完把内存池缩回去（不缩常驻 500 MB）。
using System.Diagnostics;
using System.Runtime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.ML.OnnxRuntime;
using CoreOcrLine = KittyTools.Core.OcrLine;

namespace KittyTools;

internal static class PaddleOcr
{
    /// <summary>最后一次用完多久放掉；内存探针的快速模式改短。</summary>
    public static int IdleSeconds { get; set; } = 60;

    /// <summary>同一时间只跑一次模型；加载、释放也排在这里面。</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private static readonly Timer IdleTimer = new(_ => Release(onlyIfIdle: true));

    private static Engine? _engine;
    private static bool? _present;
    private static volatile bool _broken;
    private static long _usedAt;

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Resources", "Ocr");

    private static string DetectionModel => Path.Combine(Folder, "ppocrv6_small_det.onnx");

    private static string RecognitionModel => Path.Combine(Folder, "ppocrv6_small_rec.onnx");

    private static string SymbolsFile => Path.Combine(Folder, "ppocrv6_small_dict.txt");

    /// <summary>用不用得了：文件都在、这次运行没判过不可用。只看文件和标记，不为了判断去加载。</summary>
    public static bool Available => !_broken && (_present ??= FilesPresent());

    /// <summary>先在后台建好会话，框选完马上能认。</summary>
    public static void Prewarm()
    {
        if (Available && _engine is null)
        {
            _ = Task.Run(async () =>
            {
                await Gate.WaitAsync();
                try
                {
                    Load();
                }
                finally
                {
                    Gate.Release();
                }
            });
        }
    }

    /// <summary>
    /// 认一张图（BGRA）：每行的字、贴着墨迹的行框、词框，按阅读顺序。认不了（没装好、出错）返回 null，调用方换系统识字；没有字是空的一份。
    /// </summary>
    public static async Task<IReadOnlyList<CoreOcrLine>?> RecognizeAsync(byte[] bgra, int width, int height)
    {
        if (!Available)
        {
            return null;
        }

        // 框得贴着字（只框一个词、一个按钮）时检测常常什么都找不到：补一圈背景再认，框最后挪回来（同系统识字，OcrScale.Pad）
        return await Task.Run(() => OcrScale.NeedsMargin(width, height) ? RunPaddedAsync(bgra, width, height) : RunAsync(bgra, width, height));
    }

    private static async Task<IReadOnlyList<CoreOcrLine>?> RunPaddedAsync(byte[] bgra, int width, int height)
    {
        const int margin = OcrScale.Margin;
        var lines = await RunAsync(OcrScale.Pad(bgra, width, height, margin), width + margin * 2, height + margin * 2);
        return lines?.Select(line => new CoreOcrLine(
            line.Text, Back(line.Box), line.Words?.Select(word => word with { Box = Back(word.Box) }).ToList())).ToList();

        // 减掉补的边，不许伸到图外
        RectD Back(RectD box) => RectD.FromLtrb(
            Math.Clamp(box.X - margin, 0, width), Math.Clamp(box.Y - margin, 0, height),
            Math.Clamp(box.Right - margin, 0, width), Math.Clamp(box.Bottom - margin, 0, height));
    }

    private static async Task<IReadOnlyList<CoreOcrLine>?> RunAsync(byte[] bgra, int width, int height)
    {
        try
        {
            var clock = Stopwatch.StartNew();
            var lines = new List<CoreOcrLine>();
            double detection = 0, recognition = 0;
            // 检测的长边封顶 4000，再高就要缩、小字会糊：高的切成几段认，框往下挪回原位。
            // 锁只占一次检测、一行字那么久：后台在认一张整屏的图（字密的要好几秒）时，用户按的识字插得进来，两边轮着认。
            // ponytail: 宽过 4000 的整张缩去检测（认的还是原图），宽过 8000 时小字可能检测不到；要支持就横着也切。
            var stride = width * 4;
            foreach (var (top, rows) in OcrScale.Bands(height, OcrDetect.MaxSide, 400, row => OcrScale.IsBlankRow(bgra, stride, row)))
            {
                var band = rows == height ? bgra : bgra[(top * stride)..((top + rows) * stride)];
                var (quads, took) = await WithEngineAsync(engine => engine.Detect(band, width, rows));
                detection += took;
                foreach (var quad in quads)
                {
                    var (read, spent) = await WithEngineAsync(engine => engine.ReadLine(band, width, rows, quad));
                    recognition += spent;
                    if (read is { } line)
                    {
                        lines.Add(top == 0 ? line : new CoreOcrLine(
                            line.Text, line.Box.Offset(0, top), line.Words?.Select(word => word with { Box = word.Box.Offset(0, top) }).ToList()));
                    }
                }
            }

            Log.Info($"ocr.recognize engine=paddle ms={clock.ElapsedMilliseconds} size={width}x{height} lines={lines.Count} det={detection:F0} rec={recognition:F0}");
            return lines;
        }
        catch (Exception ex)
        {
            // 加载不了的，Load 已经记过一条
            if (!_broken)
            {
                Log.Warn($"ocr.paddle-failed {ex.GetType().Name}");
            }

            return null;
        }
    }

    /// <summary>占着锁用一下引擎，顺带量花了多久；加载不了就抛。</summary>
    private static async Task<(T Result, double Milliseconds)> WithEngineAsync<T>(Func<Engine, T> work)
    {
        await Gate.WaitAsync();
        try
        {
            var engine = Load() ?? throw new InvalidOperationException();
            var clock = Stopwatch.StartNew();
            return (work(engine), clock.Elapsed.TotalMilliseconds);
        }
        finally
        {
            Used();
            Gate.Release();
        }
    }

    /// <summary>放掉两个会话（空闲回收、用完 60 秒）；正在认就等手上那一行认完（没认完的那张会再加载一次）。</summary>
    public static void Release() => Release(onlyIfIdle: false);

    private static void Release(bool onlyIfIdle)
    {
        if (_engine is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Gate.WaitAsync();
            try
            {
                if (_engine is null || (onlyIfIdle && Environment.TickCount64 - Interlocked.Read(ref _usedAt) < IdleSeconds * 1000 - 500))
                {
                    return;
                }

                _engine.Dispose();
                _engine = null;
            }
            finally
            {
                Gate.Release();
            }

            // 喂给模型的张量、抠出来的行图都是几 MB 到几十 MB 的数组，跟着收一次
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: true);
            Log.Info("ocr.paddle-released");
        });
    }

    private static void Used()
    {
        Interlocked.Exchange(ref _usedAt, Environment.TickCount64);
        IdleTimer.Change(IdleSeconds * 1000, Timeout.Infinite);
    }

    /// <summary>
    /// --smoke 和 --ocr-probe 用：真的建一次两个会话再放掉，量一量多久；建不成抛出原来的异常（打出来的包缺模型、缺 VC++ 运行库就在这儿露馅）。
    /// </summary>
    public static double CheckLoads()
    {
        var clock = Stopwatch.StartNew();
        using var engine = Engine.Open(DetectionModel, RecognitionModel, SymbolsFile, Threads);
        return clock.Elapsed.TotalMilliseconds;
    }

    /// <summary>在 Gate 里调。</summary>
    private static Engine? Load()
    {
        if (_engine is not null || _broken)
        {
            return _engine;
        }

        try
        {
            var clock = Stopwatch.StartNew();
            _engine = Engine.Open(DetectionModel, RecognitionModel, SymbolsFile, Threads);
            Used();
            Log.Info($"ocr.paddle-ready threads={Threads} load={clock.ElapsedMilliseconds}ms");
        }
        catch (Exception ex)
        {
            _broken = true;
            Log.Warn($"ocr.paddle-unavailable {ex.GetType().Name}");
        }

        return _engine;
    }

    /// <summary>用几个线程：物理核的一半、最多 4 个。测试档认 KITTY_OCR_THREADS，好量。</summary>
    private static int Threads
        => Paths.IsTestProfile && int.TryParse(Environment.GetEnvironmentVariable("KITTY_OCR_THREADS"), out var threads) && threads > 0
            ? threads
            : Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    /// <summary>
    /// 模型、字表、onnxruntime.dll 都在程序目录里。DLL 也要查：Win11 的 System32 里有系统自己用的一份老的 onnxruntime.dll，
    /// 我们的缺了会加载到它，版本对不上。Debug 编出来的 DLL 在 runtimes 下面。
    /// </summary>
    private static bool FilesPresent()
    {
        var native = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "onnxruntime.dll"),
            Path.Combine(AppContext.BaseDirectory, "runtimes",
                System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "win-arm64" : "win-x64",
                "native", "onnxruntime.dll"),
        };
        var present = File.Exists(DetectionModel) && File.Exists(RecognitionModel) && File.Exists(SymbolsFile) && native.Any(File.Exists);
        if (!present)
        {
            Log.Warn("ocr.paddle-unavailable files-missing");
        }

        return present;
    }

    /// <summary>两个会话和字表。不管线程，外面排好队再调。</summary>
    private sealed class Engine : IDisposable
    {
        private readonly InferenceSession _detection;
        private readonly InferenceSession _recognition;
        private readonly RunOptions _run = new();
        private readonly string[] _detectionInput;
        private readonly string[] _recognitionInput;
        private readonly string[] _symbols;

        private Engine(InferenceSession detection, InferenceSession recognition, string[] symbols)
        {
            _detection = detection;
            _recognition = recognition;
            _symbols = symbols;
            _detectionInput = [detection.InputNames[0]];
            _recognitionInput = [recognition.InputNames[0]];
            // 每次跑完把 CPU 内存池缩回去
            _run.AddRunConfigEntry("memory.enable_memory_arena_shrinkage", "cpu:0");
        }

        public static Engine Open(string detectionModel, string recognitionModel, string symbolsFile, int threads)
        {
            var symbols = OcrCtc.Symbols(File.ReadAllText(symbolsFile));
            using var options = new SessionOptions
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                IntraOpNumThreads = threads,
            };
            var detection = new InferenceSession(detectionModel, options);
            InferenceSession? recognition = null;
            try
            {
                recognition = new InferenceSession(recognitionModel, options);
                // 类别数 = 字表 + 2，对不上说明模型和字表不是一套，认出来全是错字
                var classes = recognition.OutputMetadata[recognition.OutputNames[0]].Dimensions[^1];
                if (classes > 0 && classes != OcrCtc.Classes(symbols.Length))
                {
                    throw new InvalidDataException($"classes={classes} symbols={symbols.Length}");
                }

                return new Engine(detection, recognition, symbols);
            }
            catch
            {
                recognition?.Dispose();
                detection.Dispose();
                throw;
            }
        }

        /// <summary>哪里有字：每行一个四边形，按阅读顺序。</summary>
        public List<OcrQuad> Detect(byte[] bgra, int width, int height)
        {
            var (inputWidth, inputHeight) = OcrDetect.InputSize(width, height);
            var pixels = inputWidth == width && inputHeight == height ? bgra : OcrScale.Resize(bgra, width, height, inputWidth, inputHeight);
            using var input = OrtValue.CreateTensorValueFromMemory(OcrDetect.Input(pixels, inputWidth, inputHeight), [1, 3, inputHeight, inputWidth]);
            using var outputs = _detection.Run(_run, _detectionInput, [input], _detection.OutputNames);
            var shape = outputs[0].GetTensorTypeAndShape().Shape;
            return OcrDetect.Sort(OcrDetect.Boxes(outputs[0].GetTensorDataAsSpan<float>(), (int)shape[^1], (int)shape[^2], width, height));
        }

        /// <summary>一个框里的一行：摆正抠出来认，补空格、换全角，框收紧到墨迹、按字的位置切词，再换回原图的坐标。没认出字是 null。</summary>
        public CoreOcrLine? ReadLine(byte[] bgra, int width, int height, OcrQuad quad)
        {
            var (crop, cropWidth, cropHeight) = OcrDetect.Crop(bgra, width, height, quad);
            var (text, centers) = Decode(crop, cropWidth, cropHeight);
            var ink = OcrShape.Ink(crop, cropWidth, cropHeight, centers) ?? new OcrInk(0, 0, cropWidth, cropHeight, []);
            if (ink.Columns.Length > 0)
            {
                (text, centers) = OcrShape.Spaces(text, centers, ink);
            }

            text = OcrShape.FullWidth(text);
            var clean = OcrText.RemoveCjkSpaces(string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
            if (clean.Length == 0 || OcrShape.IsArrow(clean, ink))
            {
                return null;
            }

            var words = OcrShape.Words(text, centers, ink)
                .Select(word => new OcrWord(word.Text, quad.Map(word.Left, ink.Top, word.Right, ink.Bottom, cropWidth, cropHeight)))
                .ToList();
            return new CoreOcrLine(clean, quad.Map(ink.Left, ink.Top, ink.Right, ink.Bottom, cropWidth, cropHeight), words);
        }

        private (string Text, double[] Centers) Decode(byte[] crop, int cropWidth, int cropHeight)
        {
            var (data, inputWidth, used) = OcrCtc.Input(crop, cropWidth, cropHeight);
            using var input = OrtValue.CreateTensorValueFromMemory(data, [1, 3, OcrCtc.Height, inputWidth]);
            using var outputs = _recognition.Run(_run, _recognitionInput, [input], _recognition.OutputNames);
            var shape = outputs[0].GetTensorTypeAndShape().Shape;
            var decoded = OcrCtc.Decode(
                outputs[0].GetTensorDataAsSpan<float>(), (int)shape[^2], (int)shape[^1], _symbols, inputWidth, used, cropWidth);
            return (decoded.Text, decoded.Centers);
        }

        public void Dispose()
        {
            _detection.Dispose();
            _recognition.Dispose();
            _run.Dispose();
        }
    }
}
