// 写剪贴板：文本（可选带 HTML / RTF）、图片（PNG + CF_DIBV5）、文件（CF_HDROP + 复制效果）。
// 写完由 ClipboardService.MarkOwnWrite() 记下序号，监听那边就跳过这次自己写入。
// 图片要的 DIB 有几百毫秒的转换：先在后台转好（PrepareImageAsync），再打开剪贴板一次写完，
// 不占着全局剪贴板等编码（第二版 §2 第 7 条）。截图的拷贝另走 WriteImagePngDeferred（PLAN-v42 复查 A5，mac 4e49d698 ②）：
// PNG 原样当场写进去，CF_DIBV5 延迟渲染，有程序来要时隐藏窗口收到 WM_RENDERFORMAT 再交——「已复制」不再等转 DIB。
using System.Buffers.Binary;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;

namespace KittyTools;

internal static class ClipboardWriter
{
    /// <summary>准备写进剪贴板的图片：PNG 原字节 + 后台转好的 CF_DIBV5 字节。</summary>
    internal readonly record struct PreparedImage(byte[] Png, byte[]? Dib);

    /// <summary>在后台把 PNG 转成 DIB（大图要几百毫秒，别放在 UI 线程上，也别占着剪贴板等）。</summary>
    public static async Task<PreparedImage> PrepareImageAsync(byte[] png)
    {
        var dib = await Task.Run(() => ImageCodec.PngToDibAsync(png));
        return new PreparedImage(png, dib);
    }

    public static async Task<PreparedImage?> PrepareImageAsync(ClipEntry entry)
    {
        if (!File.Exists(Paths.ImagesFile(entry.Id)))
        {
            return null;
        }

        try
        {
            var png = await File.ReadAllBytesAsync(Paths.ImagesFile(entry.Id));
            return await PrepareImageAsync(png);
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.read-image-failed", ex);
            return null;
        }
    }

    public static bool WriteEntry(ClipEntry entry, string? html, string? rtf, bool plainText, byte[]? dib = null)
    {
        return entry.Kind switch
        {
            ClipKind.Image => WriteImage(entry, dib),
            ClipKind.Files => WriteFiles(entry.Files),
            _ => WriteText(entry.Text ?? string.Empty, plainText ? null : html, plainText ? null : rtf),
        };
    }

    /// <param name="borrowed">借剪贴板用一下、马上放回（片段展开）：标上不进 Win+V、不上云、别的剪贴板工具也别记（mac Paster.write 的 transient）。</param>
    public static bool WriteText(string text, string? html = null, string? rtf = null, bool borrowed = false)
    {
        if (!ClipboardFormats.OpenClipboard())
        {
            Log.Warn("clipboard.write-open-failed");
            return false;
        }

        try
        {
            if (!PInvoke.EmptyClipboard())
            {
                Log.Warn($"clipboard.empty-failed {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
                return false;
            }

            if (!SetBytes(ClipboardFormats.CF_UNICODETEXT, Encoding.Unicode.GetBytes(text + "\0")))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(html))
            {
                SetBytes(ClipboardFormats.HtmlFormat, Encoding.UTF8.GetBytes(html));
            }

            if (!string.IsNullOrEmpty(rtf))
            {
                SetBytes(ClipboardFormats.RtfFormat, Encoding.ASCII.GetBytes(rtf));
            }

            if (borrowed)
            {
                ClipboardFormats.MarkQuiet(excluded: true);
            }

            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    public static bool WriteImage(ClipEntry entry, byte[]? dib = null)
    {
        if (!File.Exists(Paths.ImagesFile(entry.Id)))
        {
            return false;
        }

        byte[] png;
        try
        {
            png = File.ReadAllBytes(Paths.ImagesFile(entry.Id));
        }
        catch (Exception ex)
        {
            Log.Error("clipboard.read-image-failed", ex);
            return false;
        }

        return WriteImagePng(png, dib);
    }

    /// <summary>截图 / 钉图 / 剪贴板条目用：把 PNG 字节写进剪贴板（PNG + CF_DIBV5）。</summary>
    public static bool WriteImagePng(byte[] png, byte[]? dib = null)
    {
        // 没转好就当场转，但一定在打开剪贴板之前转完：转换期间别的程序还要能用剪贴板。
        // 转换必须在后台线程上等（WinRT 的异步 API 在 UI 线程上阻塞等会等不到结果）。
        dib ??= Task.Run(() => ImageCodec.PngToDibAsync(png)).GetAwaiter().GetResult();
        if (!ClipboardFormats.OpenClipboard())
        {
            Log.Warn("clipboard.write-open-failed");
            return false;
        }

        try
        {
            if (!PInvoke.EmptyClipboard())
            {
                return false;
            }

            return WriteImageCore(png, dib);
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private static bool WriteImageCore(byte[] png, byte[]? dib)
    {
        SetBytes(ClipboardFormats.PngFormat, png);
        if (dib is { Length: > 0 })
        {
            SetBytes(ClipboardFormats.CF_DIBV5, dib);
        }

        MarkQuietForProbe();
        return true;
    }

    // ---- 截图的 DIB 晚点再给（PLAN-v42 复查 A5）

    private const uint WmRenderFormat = 0x0305;
    private const uint WmRenderAllFormats = 0x0306;
    private const uint WmDestroyClipboard = 0x0307;

    /// <summary>剪贴板里那张图还欠着的 CF_DIBV5（后台正在转）：有程序来要时等它转完交出去；剪贴板被清掉（谁清的都算）就扔掉。</summary>
    private static Task<byte[]?>? _pendingDib;
    private static bool _listening;
    private static uint _rendered;

    /// <summary>
    /// 剪贴板序号，去掉交上面那份欠着的 DIB 时自己加的那几下（有程序来要图，剪贴板里还是那张图）。截图上传拿它看传完时剪贴板换没换过
    /// （ShotUploader）：刚拷的截图一开着剪贴板历史（Win+V）马上就有人来要 DIB，按原来的序号比会当成「被别处动过」。
    /// </summary>
    public static uint ContentSequence => PInvoke.GetClipboardSequenceNumber() - _rendered;

    /// <summary>
    /// 截图的拷贝（ScreenshotOutput.CopyPngAsync）：PNG 当场写进剪贴板，CF_DIBV5 用延迟渲染（SetClipboardData(格式, NULL)）——
    /// 后台马上开始转，哪个程序来要 DIB / 位图（系统从 DIBV5 合成 CF_DIB、CF_BITMAP 时也走这一条）隐藏窗口收到 WM_RENDERFORMAT
    /// 再交出去；多数时候早就转完了。本程序退出时（WM_RENDERALLFORMATS）把还欠着的交掉。
    /// ponytail: 等的那一下在 UI 线程上（剪贴板的拥有者是隐藏窗口）：开着剪贴板历史（Win+V）时系统写完就来要，长截图转 DIB 那一秒多
    /// 界面会顿一下；要更好就另起一个线程、建它自己的拥有者窗口。
    /// </summary>
    public static bool WriteImagePngDeferred(byte[] png)
    {
        if (!_listening)
        {
            _listening = true;
            HiddenWindow.Message += OnRenderMessage;
        }

        var dib = Task.Run(() => ImageCodec.PngToDibAsync(png));
        if (!ClipboardFormats.OpenClipboard())
        {
            Log.Warn("clipboard.write-open-failed");
            return false;
        }

        try
        {
            // 上一张还欠着的 DIB：EmptyClipboard 里先收到 WM_DESTROYCLIPBOARD，扔掉
            if (!PInvoke.EmptyClipboard() || !SetBytes(ClipboardFormats.PngFormat, png))
            {
                return false;
            }

            PInvoke.SetClipboardData(ClipboardFormats.CF_DIBV5, default(HANDLE));
            _pendingDib = dib;
            MarkQuietForProbe();
            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private static void OnRenderMessage(uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == WmDestroyClipboard)
        {
            _pendingDib = null;
        }
        else if (msg == WmRenderFormat && (uint)wParam.Value == ClipboardFormats.CF_DIBV5)
        {
            // 要的那个程序开着剪贴板，这里不用（也不能）再开
            RenderDib();
        }
        else if (msg == WmRenderAllFormats && _pendingDib is not null && PInvoke.OpenClipboard(HiddenWindow.Hwnd))
        {
            try
            {
                if (PInvoke.GetClipboardOwner() == HiddenWindow.Hwnd)
                {
                    RenderDib();
                }
            }
            finally
            {
                PInvoke.CloseClipboard();
            }
        }
    }

    /// <summary>把欠着的 DIB 交出去：还没转完就等（转在线程池上，这里阻塞等不会锁死）；转不成就不给，要的程序拿不到 DIB、PNG 照样在。</summary>
    private static void RenderDib()
    {
        if (_pendingDib is not { } pending)
        {
            return;
        }

        _pendingDib = null;
        try
        {
            if (pending.GetAwaiter().GetResult() is { Length: > 0 } dib)
            {
                var before = PInvoke.GetClipboardSequenceNumber();
                SetBytes(ClipboardFormats.CF_DIBV5, dib);
                _rendered += PInvoke.GetClipboardSequenceNumber() - before;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.render-dib-failed {ex.GetType().Name}");
        }
    }

    public static bool WriteFiles(IReadOnlyList<string> paths)
    {
        // 只有全都不在原处才算失败（PLAN §6.3 / mac）：还有的在，就只写还在的那几个。
        var existing = paths.Where(path => File.Exists(path) || Directory.Exists(path)).ToList();
        if (existing.Count == 0)
        {
            return false;
        }

        if (existing.Count != paths.Count)
        {
            Log.Info($"clipboard.write-files partial total={paths.Count} existing={existing.Count}");
        }

        if (!ClipboardFormats.OpenClipboard())
        {
            return false;
        }

        try
        {
            if (!PInvoke.EmptyClipboard())
            {
                return false;
            }

            SetBytes(ClipboardFormats.CF_HDROP, BuildDropFiles(existing));

            // DROPEFFECT_COPY：资源管理器粘贴时是「复制」，不是「移动」。
            var effect = new byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(effect, 1);
            if (ClipboardFormats.PreferredDropEffectFormat != 0)
            {
                SetBytes(ClipboardFormats.PreferredDropEffectFormat, effect);
            }

            MarkQuietForProbe();
            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>
    /// 自检（--copy-file-probe，只在测试档）写的每一次都带上「别记」的标记：用户自己开着的 Kitty Tools 和 Win+V
    /// 都不记自检写进系统剪贴板的东西。
    /// </summary>
    internal static bool QuietForProbe { get; set; }

    private static void MarkQuietForProbe()
    {
        if (!QuietForProbe || !Paths.IsTestProfile)
        {
            return;
        }

        ClipboardFormats.MarkQuiet(excluded: true);
    }

    /// <summary>DROPFILES 头 + 宽字符文件表（双 \0 结尾）。</summary>
    private static byte[] BuildDropFiles(IReadOnlyList<string> paths)
    {
        var names = paths.Select(path => path.Replace('/', '\\')).ToList();
        var chars = names.Sum(name => name.Length + 1) + 1;
        var header = 20;
        var bytes = new byte[header + chars * sizeof(char)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0), header);
        var fWide = 1;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), fWide);
        var cursor = header;
        foreach (var name in names)
        {
            var encoded = Encoding.Unicode.GetBytes(name);
            encoded.CopyTo(bytes, cursor);
            cursor += encoded.Length;
            cursor += sizeof(char); // 名字的结尾 \0
        }

        return bytes;
    }

    private static unsafe bool SetBytes(uint format, byte[] bytes)
    {
        var memory = PInvoke.GlobalAlloc(GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)bytes.Length);
        if (memory == default)
        {
            return false;
        }

        var destination = PInvoke.GlobalLock(memory);
        if (destination is null)
        {
            PInvoke.GlobalFree(memory);
            return false;
        }

        bytes.AsSpan().CopyTo(new Span<byte>(destination, bytes.Length));
        PInvoke.GlobalUnlock(memory);

        if (PInvoke.SetClipboardData(format, new HANDLE(memory.Value)) == default)
        {
            PInvoke.GlobalFree(memory);
            Log.Warn($"clipboard.set-failed format={format}");
            return false;
        }

        return true;
    }
}
