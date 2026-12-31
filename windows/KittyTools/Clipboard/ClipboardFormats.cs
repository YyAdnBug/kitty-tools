// 读剪贴板：来源（不用打开剪贴板）→ 隐私标记 → 内容（文件 → 文本 + 格式 → 图片）。
// 一次更新只开一次剪贴板：隐私标记和内容在同一次打开里读完（第二版 §2 P3）。
// 只读要用的那几种格式：读一种格式可能让写入方现画（延迟渲染），画的时候我们占着剪贴板（issue #68）。
// 只为复制即译、划词取字时只读文字。OpenClipboard 失败时隔 30 ms 重试，最多 5 次。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed record ClipboardRead(
    ClipKind Kind,
    string? Text,
    string? FilePaths,
    string? Html,
    string? Rtf,
    byte[]? ImageData,
    bool ImageIsPng);

/// <summary>
/// 一次剪贴板更新的全部信息：隐私标记（是的话不带内容）+ 内容。TextTooLarge：文字超过 5 MB、又没有别的能记的（图片），
/// 所以这次没记下来（PLAN-v29 C3：下次打开剪贴板面板时底栏说一声）。
/// </summary>
/// ImageTooLarge：有图、但超过大小上限读不出来（PLAN-v40 R203，计进「上次以来 N 条没记录」）。
/// Unread：写着有文字 / 文件、要却没给（写入方还没放好）：不当成看过了，过一会儿再读（PLAN-v68，mac ClipboardWatcher 的三轮）。
internal sealed record ClipboardCapture(
    bool IsPrivate, ClipboardRead? Content, bool TextTooLarge = false, bool ImageTooLarge = false, bool Unread = false);

/// <summary>
/// 借剪贴板之前存下的原样（划词取词的 Ctrl+C 兜底、片段展开）：只备份这几样常用格式，还原时再写回去。Private：原来带着「不要记录」的标记，
/// 放回时一起放回去。Word、Excel 的链接格式（Link Source、ObjectLink……）从来不要：要了它就在文档里插书签，没动过的文档变成「已修改」
/// （mac Paster.borrowable）。
/// </summary>
internal sealed record ClipboardSnapshot(
    string? Text,
    string? Html,
    string? Rtf,
    byte[]? Png,
    byte[]? Dib,
    IReadOnlyList<string> Files,
    bool Private = false);

internal static unsafe partial class ClipboardFormats
{
    public const uint CF_DIB = 8;
    public const uint CF_UNICODETEXT = 13;
    public const uint CF_HDROP = 15;
    public const uint CF_DIBV5 = 17;

    /// <summary>超过的文本不记录（防内存暴涨，同 mac 的 5 MB）。</summary>
    public const int MaxTextBytes = 5 * 1_048_576;

    /// <summary>带格式数据超过就只留纯文本。</summary>
    public const int MaxRichBytes = 2 * 1_048_576;

    /// <summary>图片最多读这么多字节（8K 的 32 位 DIB 约 132 MB，再大就只按 PNG 记）。</summary>
    public const int MaxImageBytes = 128 * 1_048_576;

    private const int MaxOpenAttempts = 5;
    private const int OpenRetryDelayMs = 30;

    public static readonly uint HtmlFormat = Register("HTML Format");
    public static readonly uint RtfFormat = Register("Rich Text Format");
    public static readonly uint PngFormat = Register("PNG");
    public static readonly uint PreferredDropEffectFormat = Register("Preferred DropEffect");
    public static readonly uint ExcludeFromMonitorFormat = Register("ExcludeClipboardContentFromMonitorProcessing");
    public static readonly uint ClipboardViewerIgnoreFormat = Register("Clipboard Viewer Ignore");
    public static readonly uint CanIncludeInHistoryFormat = Register("CanIncludeInClipboardHistory");

    /// <summary>「复制图片」时有的程序单独放的那个网址（ClipboardSourceRules.IsImageAddress）。</summary>
    private static readonly uint UrlFormat = Register("UniformResourceLocatorW");

    /// <summary>上一次 <see cref="Capture"/> 读完、还没关剪贴板那一刻的序号（这时别的程序写不进来）。</summary>
    public static uint ReadSequence { get; private set; }

    /// <summary>密码管理器等打的「不要记录」标记。</summary>
    public static bool IsPrivate()
    {
        if (!OpenClipboard())
        {
            return false;
        }

        try
        {
            return IsPrivateCore();
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>
    /// 一次更新只开一次剪贴板：先看隐私标记，不是隐私的就把内容读出来；<paramref name="textOnly"/> 时只读文字（复制即译用不着图和格式）。
    /// 打开失败返回 null（调用方当这次更新没发生）。
    /// </summary>
    public static ClipboardCapture? Capture(bool textOnly)
    {
        if (!OpenClipboard())
        {
            Log.Warn("clipboard.read-open-failed");
            return null;
        }

        try
        {
            if (IsPrivateCore())
            {
                return new ClipboardCapture(true, null);
            }

            if (textOnly)
            {
                return new ClipboardCapture(false, ReadTextOnly());
            }

            var content = ReadCore(out var tooLarge, out var imageTooLarge, out var unread);
            return new ClipboardCapture(
                false, content, TextTooLarge: tooLarge && content is null, ImageTooLarge: imageTooLarge && content is null, Unread: unread && content is null);
        }
        finally
        {
            ReadSequence = PInvoke.GetClipboardSequenceNumber();
            PInvoke.CloseClipboard();
        }
    }

    private static bool IsPrivateCore()
    {
        // 我们自己放回去的那一份都带「不进系统历史」的标记：按原来有没有标记算，不然划过一次词，{clipboard}、「钉住剪贴板内容」就读不到东西了
        if (Restored is { } restored && restored.To == PInvoke.GetClipboardSequenceNumber())
        {
            return _restoredPrivate;
        }

        if (Has(ExcludeFromMonitorFormat) || Has(ClipboardViewerIgnoreFormat))
        {
            return true;
        }

        return Has(CanIncludeInHistoryFormat) && ReadDword(CanIncludeInHistoryFormat) == 0;
    }

    /// <summary>
    /// 用 <see cref="CaptureSnapshot"/> 备份、借完再还原，会不会丢东西（issue #68 D2，判断在 Core 的 ClipboardRestore）。
    /// 只看格式编号和名字：不打开剪贴板、不让对方现画。问不到格式时当不丢（照旧借）。
    /// </summary>
    public static bool SnapshotLoses()
    {
        var formats = new uint[256];
        uint count;
        fixed (uint* list = formats)
        {
            if (!GetUpdatedClipboardFormats(list, (uint)formats.Length, out count))
            {
                Log.Warn($"clipboard.formats-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        var names = new List<string>();
        var buffer = stackalloc char[256];
        foreach (var format in formats.AsSpan(0, (int)Math.Min(count, (uint)formats.Length)))
        {
            if (format < 0xC000)
            {
                continue;
            }

            var length = GetClipboardFormatNameW(format, buffer, 256);
            if (length > 0)
            {
                names.Add(new string(buffer, 0, length));
            }
        }

        return ClipboardRestore.Loses(Has(CF_UNICODETEXT), Has(CF_HDROP), names);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetUpdatedClipboardFormats(uint* formats, uint size, out uint count);

    [LibraryImport("user32.dll")]
    private static partial int GetClipboardFormatNameW(uint format, char* name, int size);

    /// <summary>借着还没放回的那一份（Core ClipboardBorrow：谁先存的、什么时候放回）。</summary>
    private static readonly ClipboardBorrow<ClipboardSnapshot> Lent = new();

    private static uint _borrowFrom;
    private static long? _borrowedAt;
    private static bool _restoredPrivate;

    /// <summary>
    /// 最近一次借剪贴板（CaptureSnapshot → RestoreSnapshot：划词取字、片段展开）是把借之前的序号（From）放回成了哪个序号（To）
    /// （PLAN-v40 R201，mac Paster.restored）：粘贴队列认「借了又原样放回的」还是它写的那一条，不当成用户换了。
    /// </summary>
    public static (uint From, uint To)? Restored { get; private set; }

    /// <summary>正借着剪贴板（备份了、还没放回）：这期间剪贴板变了是 Kitty 自己借的。3 秒没放回就不算了（借的那一路出了错没走到放回）。</summary>
    public static bool Borrowing => _borrowedAt is { } at && Environment.TickCount64 - at < 3000;

    /// <summary>
    /// 备份常用格式（划词时 Ctrl+C 会覆盖剪贴板）。借之前先看 <see cref="SnapshotLoses"/>。上一次借的还没放回、剪贴板里还是我们写的那一份时，
    /// 拿到的是头一次存下的（mac Paster.borrow），上一次的等待作废。
    /// </summary>
    public static ClipboardSnapshot? CaptureSnapshot()
    {
        if (Lent.Take(PInvoke.GetClipboardSequenceNumber()) is { } earlier)
        {
            _borrowedAt = Environment.TickCount64;
            return earlier;
        }

        if (!OpenClipboard())
        {
            return null;
        }

        _borrowFrom = PInvoke.GetClipboardSequenceNumber();
        _borrowedAt = Environment.TickCount64;
        try
        {
            var text = Has(CF_UNICODETEXT) ? ReadText() : null;
            var html = Has(HtmlFormat) ? ReadRich(HtmlFormat) : null;
            var rtf = Has(RtfFormat) ? ReadRich(RtfFormat) : null;
            var png = PngFormat != 0 && Has(PngFormat) ? ReadBlobWithin(PngFormat, MaxImageBytes) : null;
            var dib = Has(CF_DIBV5) ? ReadBlobWithin(CF_DIBV5, MaxImageBytes)
                : Has(CF_DIB) ? ReadBlobWithin(CF_DIB, MaxImageBytes)
                : null;
            var files = Has(CF_HDROP) ? ReadFiles() : new List<string>();
            return new ClipboardSnapshot(text, html, rtf, png, dib, files, IsPrivateCore());
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>写好了，等着放回（ClipboardService.ReturnLaterAsync 到点来 <see cref="ReturnDue"/>）；written 是我们写完那一刻的序号。</summary>
    public static int Lend(ClipboardSnapshot snapshot, uint written)
    {
        _borrowedAt = Environment.TickCount64;
        return Lent.Lend(snapshot, written);
    }

    /// <summary>到点放回：这期间剪贴板被别人写过就留着别人的，又有人来借就归那一次放。</summary>
    public static void ReturnDue(int round)
    {
        if (!Lent.IsCurrent(round))
        {
            return;
        }

        if (Lent.Take(PInvoke.GetClipboardSequenceNumber()) is { } due)
        {
            PutBack(due);
            return;
        }

        // 别人写过：不再算借着；粘贴队列当时当成是我们借的、没停，现在再看一眼
        _borrowedAt = null;
        PasteQueueHost.ClipboardChanged();
    }

    /// <summary>借着的现在就放回去（mac Paster.returnBorrowed）：退出、粘贴队列要核对剪贴板之前。没借着、别人写过了就什么都不做。</summary>
    public static void ReturnBorrowed()
    {
        if (Lent.Take(PInvoke.GetClipboardSequenceNumber()) is { } snapshot)
        {
            PutBack(snapshot);
        }
    }

    private static void PutBack(ClipboardSnapshot snapshot)
    {
        var ok = RestoreSnapshot(snapshot);
        ClipboardService.Instance?.MarkOwnWrite();
        Log.Info($"clipboard.returned ok={ok}");
    }

    /// <summary>把备份写回去；同时打上「不要进系统剪贴板历史」的标记，免得 Win+V 里多一份。</summary>
    public static bool RestoreSnapshot(ClipboardSnapshot snapshot)
    {
        if (!OpenClipboard())
        {
            _borrowedAt = null;
            return false;
        }

        var restored = false;
        try
        {
            if (!PInvoke.EmptyClipboard())
            {
                return false;
            }

            if (snapshot.Text is { } text)
            {
                SetBytes(CF_UNICODETEXT, Encoding.Unicode.GetBytes(text + "\0"));
            }

            if (snapshot.Html is { } html)
            {
                SetBytes(HtmlFormat, Encoding.UTF8.GetBytes(html));
            }

            if (snapshot.Rtf is { } rtf)
            {
                SetBytes(RtfFormat, Encoding.ASCII.GetBytes(rtf));
            }

            if (snapshot.Png is { } png)
            {
                SetBytes(PngFormat, png);
            }

            if (snapshot.Dib is { } dib)
            {
                SetBytes(CF_DIBV5, dib);
            }

            if (snapshot.Files.Count > 0)
            {
                SetBytes(CF_HDROP, BuildDropFiles(snapshot.Files));
            }

            // 借之前就是空的：清空就行，不留一个只有标记的剪贴板
            var empty = snapshot is { Text: null, Html: null, Rtf: null, Png: null, Dib: null, Files.Count: 0 };
            if (CanIncludeInHistoryFormat != 0 && !empty)
            {
                var marker = new byte[4];
                SetBytes(CanIncludeInHistoryFormat, marker);
            }

            if (ExcludeFromMonitorFormat != 0 && snapshot.Private)
            {
                SetBytes(ExcludeFromMonitorFormat, new byte[4]);
            }

            restored = true;
            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
            // 真的写回去了才记（mac Paster.restore 写完才记）：没还原成时剪贴板里是借的那一下留下的东西，不能认成队列那一条
            if (restored)
            {
                Restored = (_borrowFrom, PInvoke.GetClipboardSequenceNumber());
                _restoredPrivate = snapshot.Private;
            }

            _borrowedAt = null;
        }
    }

    /// <summary>划词取字那次 Ctrl+C 之后读剪贴板里的文字；只读文字，不让对方现画图（CAD 里 Ctrl+C 复制的是图元）。没有返回 null。</summary>
    public static string? ReadPlainText()
    {
        if (!OpenClipboard())
        {
            Log.Warn("clipboard.read-open-failed");
            return null;
        }

        try
        {
            return ReadTextOnly()?.Text;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>调用方已经打开着剪贴板。只要文字：有文件时同 <see cref="ReadCore"/> 算文件（不译），不碰图片和格式。</summary>
    private static ClipboardRead? ReadTextOnly()
    {
        if (Has(CF_HDROP) || !Has(CF_UNICODETEXT))
        {
            return null;
        }

        var text = ReadText();
        return string.IsNullOrWhiteSpace(text) || Encoding.UTF8.GetByteCount(text) > MaxTextBytes
            ? null
            : new ClipboardRead(ClipKind.Text, text, null, null, null, null, false);
    }

    /// <summary>
    /// 剪贴板的写入方 100 ms 内回不了消息：它还在忙着复制（issue #68）。这时打开剪贴板、要它现画图，我们会占着剪贴板等它，
    /// 它下一步要开剪贴板就开不了。没有写入方窗口时当不忙。最多等 100 ms，在后台线程调。
    /// </summary>
    public static bool OwnerBusy()
    {
        var owner = PInvoke.GetClipboardOwner();
        return owner != default &&
               SendMessageTimeoutW((IntPtr)owner.Value, 0 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero, 0x2 /* SMTO_ABORTIFHUNG */, 100, out _) == IntPtr.Zero;
    }

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static partial IntPtr SendMessageTimeoutW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    /// <summary>
    /// 调用方已经打开着剪贴板。tooLarge：有文字、但超过 5 MB 没读（接着照样看有没有图）；imageTooLarge：有图、但超过上限没读；
    /// unread：写着有文字 / 文件、要却没给。图片和文件一起来、文件只是陪衬时（ClipboardSourceRules.PrefersImage）记图，
    /// 路径放在 FilePaths 里：图存不成时退回记文件。
    /// </summary>
    private static ClipboardRead? ReadCore(out bool tooLarge, out bool imageTooLarge, out bool unread)
    {
        tooLarge = false;
        imageTooLarge = false;
        unread = false;
        var hasImage = (PngFormat != 0 && Has(PngFormat)) || Has(CF_DIBV5) || Has(CF_DIB);
        ClipboardRead? files = null;
        if (Has(CF_HDROP))
        {
            var paths = ReadFiles();
            unread = paths.Count == 0;
            if (paths.Count > 0)
            {
                files = new ClipboardRead(ClipKind.Files, null, string.Join('\n', paths), null, null, null, false);
                if (!ClipboardSourceRules.PrefersImage(paths, Has(CF_UNICODETEXT), hasImage))
                {
                    return files;
                }
            }
        }

        if (Has(CF_UNICODETEXT))
        {
            var text = ReadText();
            unread |= text is null;
            if (hasImage && Has(UrlFormat) && ClipboardSourceRules.IsImageAddress(text, ReadText(UrlFormat)))
            {
                // 「复制图片」带的那段字只是这张图的网址：是图（mac Paster.isImageWithAddress）
                text = null;
            }

            tooLarge = !string.IsNullOrWhiteSpace(text) && Encoding.UTF8.GetByteCount(text) > MaxTextBytes;
            if (!string.IsNullOrEmpty(text) && !string.IsNullOrWhiteSpace(text) && !tooLarge)
            {
                // PLAN §6.1：HTML 和 RTF 两样都存（以前有 HTML 就不读 RTF）。
                var html = ReadRich(HtmlFormat);
                var rtf = ReadRich(RtfFormat);
                return new ClipboardRead(ClipKind.Text, text, null, html, rtf, null, false);
            }
        }

        if (PngFormat != 0 && Has(PngFormat))
        {
            var png = ReadBlobWithin(PngFormat, MaxImageBytes);
            if (png is { Length: > 0 })
            {
                return new ClipboardRead(ClipKind.Image, null, files?.FilePaths, null, null, png, true);
            }
        }

        if (Has(CF_DIBV5) || Has(CF_DIB))
        {
            var dib = ReadBlobWithin(Has(CF_DIBV5) ? CF_DIBV5 : CF_DIB, MaxImageBytes);
            if (dib is { Length: > 0 })
            {
                return new ClipboardRead(ClipKind.Image, null, files?.FilePaths, null, null, dib, false);
            }
        }

        imageTooLarge = hasImage;
        return files;
    }

    /// <summary>复制的图片文件认这些扩展名（「钉住剪贴板里的图」，同 mac PinBoard.clipboardImage 的 file 那一支）。</summary>
    private static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic" };

    /// <summary>
    /// 「钉住剪贴板里的图」（PLAN-v9 F3）：剪贴板里的图——PNG 优先，其次 DIB；都没有时复制的第一个图片文件的路径。
    /// 只读、不改剪贴板；和 Read 不同，同时带着文字的（网页里复制的图）也认图。什么都没有返回 null。
    /// </summary>
    public static (byte[]? Image, bool IsDib, string? File)? ReadImageForPin()
    {
        if (!OpenClipboard())
        {
            Log.Warn("clipboard.pin-open-failed");
            return null;
        }

        try
        {
            if (PngFormat != 0 && Has(PngFormat) && ReadBlobWithin(PngFormat, MaxImageBytes) is { Length: > 0 } png)
            {
                return (png, false, null);
            }

            if ((Has(CF_DIBV5) || Has(CF_DIB)) &&
                ReadBlobWithin(Has(CF_DIBV5) ? CF_DIBV5 : CF_DIB, MaxImageBytes) is { Length: > 0 } dib)
            {
                return (dib, true, null);
            }

            if (Has(CF_HDROP) && ReadFiles().FirstOrDefault(path =>
                    ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)) is { } file)
            {
                return (null, false, file);
            }

            return null;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>
    /// 「钉住剪贴板内容」没有图时的文字（PLAN-v16 S3，mac PinBoard.clipboardText）：有文件就不算（资源管理器复制文件时也带着文件名）；
    /// 标了隐私的（密码管理器：ExcludeClipboardContentFromMonitorProcessing、CanIncludeInClipboardHistory = 0）不钉，不把密码明着摆在
    /// 屏幕上（同剪贴板历史不记它）；首尾空行去掉、缩进留着，只有空白 → null。只读。
    /// </summary>
    /// <summary>
    /// 剪贴板里此刻的文字（片段的 {clipboard}，同 mac 读 NSPasteboard 的字符串）；密码管理器标了不记录的不读。上一条片段刚展开、剪贴板还没放回时
    /// 是用户原来的那份，不是刚粘出去的片段。
    /// </summary>
    public static string? CurrentText()
    {
        if (Lent.Held(PInvoke.GetClipboardSequenceNumber()) is { } held)
        {
            return held.Private ? null : held.Text;
        }

        if (!OpenClipboard())
        {
            return null;
        }

        try
        {
            return Has(CF_UNICODETEXT) && !IsPrivateCore() ? ReadText() : null;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    public static string? ReadTextForPin()
    {
        if (!OpenClipboard())
        {
            Log.Warn("clipboard.pin-open-failed");
            return null;
        }

        try
        {
            if (Has(CF_HDROP) || IsPrivateCore() || !Has(CF_UNICODETEXT))
            {
                return null;
            }

            return PinText.Clean(ReadText());
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    /// <summary>
    /// 剪贴板写入方（拿不到时用复制那一刻的前台窗口 <paramref name="fallback"/>，标成推测值）。本 App 自己的窗口返回 null。
    /// 不用打开剪贴板。
    /// </summary>
    public static (string? Exe, string? Name, uint Pid) Source(HWND fallback)
    {
        var owner = PInvoke.GetClipboardOwner();
        var hwnd = owner;
        if (hwnd == default)
        {
            hwnd = fallback;
        }

        if (hwnd == default)
        {
            return (null, null, 0);
        }

        PInvoke.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == (uint)Environment.ProcessId)
        {
            return (null, null, pid);
        }

        // REVIEW R6：从 WebView2 之类的子进程复制时，往上找到主程序。
        var resolved = ProcessTree.Resolve(pid, SnapshotProcesses());
        var processId = resolved != 0 ? resolved : pid;
        var path = ProcessImage(processId);
        if (path is null)
        {
            return (null, null, processId);
        }

        return (path, DisplayName(path), processId);
    }

    /// <summary>进程号 → （父进程号, 文件名）：用 Toolhelp 快照一次拿全，找主程序时只查表（启动器的 kill / port 也用）。</summary>
    internal static Dictionary<uint, (uint Parent, string Name)> SnapshotProcesses()
    {
        var map = new Dictionary<uint, (uint, string)>();
        var snapshot = CreateToolhelp32Snapshot(Th32CsSnapProcess, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
        {
            return map;
        }

        try
        {
            var entry = new ProcessEntry32W
            {
                dwSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<ProcessEntry32W>(),
            };
            if (!Process32FirstW(snapshot, ref entry))
            {
                return map;
            }

            do
            {
                var name = (entry.szExeFile ?? string.Empty).TrimEnd('\0');
                map[entry.th32ProcessID] = (entry.th32ParentProcessID, name);
            }
            while (Process32NextW(snapshot, ref entry));
        }
        catch (Exception ex)
        {
            Log.Warn($"clipboard.process-snapshot-failed {ex.GetType().Name}");
        }
        finally
        {
            CloseHandle(snapshot);
        }

        return map;
    }

    private const uint Th32CsSnapProcess = 0x00000002;

    [System.Runtime.InteropServices.StructLayout(
        System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private struct ProcessEntry32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [System.Runtime.InteropServices.MarshalAs(
            System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [System.Runtime.InteropServices.DllImport(
        "kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry32W entry);

    [System.Runtime.InteropServices.DllImport(
        "kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry32W entry);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    public static string? ProcessImage(uint pid)
    {
        if (pid == 0)
        {
            return null;
        }

        var process = PInvoke.OpenProcess(
            Windows.Win32.System.Threading.PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION,
            false,
            pid);
        if (process == default)
        {
            return null;
        }

        try
        {
            Span<char> buffer = stackalloc char[1024];
            uint size = (uint)buffer.Length;
            fixed (char* p = buffer)
            {
                if (!PInvoke.QueryFullProcessImageName(process, 0, new PWSTR(p), &size))
                {
                    return null;
                }
            }

            return new string(buffer[..(int)size]);
        }
        finally
        {
            PInvoke.CloseHandle(process);
        }
    }

    public static string DisplayName(string exePath)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(exePath);
            if (!string.IsNullOrWhiteSpace(info.FileDescription))
            {
                return info.FileDescription;
            }
        }
        catch
        {
            // 取不到版本信息就用文件名。
        }

        return Path.GetFileNameWithoutExtension(exePath);
    }

    public static bool OpenClipboard()
    {
        for (var attempt = 0; attempt < MaxOpenAttempts; attempt++)
        {
            if (PInvoke.OpenClipboard(HiddenWindow.Hwnd))
            {
                return true;
            }

            Thread.Sleep(OpenRetryDelayMs);
        }

        return false;
    }

    /// <summary>自检用（--copy-file-probe）：一次打开读出这几种格式的原字节，没有的给 null；打不开剪贴板给 null。</summary>
    internal static Dictionary<uint, byte[]?>? ReadForProbe(params uint[] formats)
    {
        if (!OpenClipboard())
        {
            return null;
        }

        try
        {
            return formats.ToDictionary(format => format, format => Has(format) ? ReadBlobWithin(format, MaxImageBytes) : null);
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    private static bool Has(uint format) => format != 0 && PInvoke.IsClipboardFormatAvailable(format);

    private static void* Lock(uint format, out nuint size, out IntPtr local)
    {
        size = 0;
        local = IntPtr.Zero;
        var handle = PInvoke.GetClipboardData(format);
        if (handle == default)
        {
            return null;
        }

        local = (IntPtr)handle.Value;
        size = GlobalSize(local);
        return (void*)GlobalLock(local);
    }

    /// <summary>UTF-16 的文字格式（不给就是 CF_UNICODETEXT）；要却没给是 null。</summary>
    private static string? ReadText(uint format = CF_UNICODETEXT)
    {
        var pointer = Lock(format, out var size, out var local);
        if (pointer is null)
        {
            return null;
        }

        try
        {
            var chars = size == 0 ? 0 : (int)(size / sizeof(char));
            if (chars == 0)
            {
                return Marshal.PtrToStringUni((IntPtr)pointer);
            }

            var span = new ReadOnlySpan<char>(pointer, chars);
            var end = span.IndexOf('\0');
            if (end >= 0)
            {
                span = span[..end];
            }

            return new string(span);
        }
        finally
        {
            GlobalUnlock(local);
        }
    }

    private static string? ReadRich(uint format)
    {
        // REVIEW R59：以前用 ReadBlob 带上限读，超长会被截断成一半再存下来——粘贴回 Word / Outlook
        // 是坏的，划词兜底时还原的也是截断版（等于把用户原来的富文本弄坏）。改成超了就整块不要，
        // 和图片那几处一样：只留纯文本。
        var bytes = ReadBlobWithin(format, MaxRichBytes);
        if (bytes is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>超过上限就当读不到：图片截一半写回去会坏，不能截断。</summary>
    private static byte[]? ReadBlobWithin(uint format, int maximum)
    {
        var pointer = Lock(format, out var size, out var local);
        if (pointer is null || size == 0)
        {
            return null;
        }

        try
        {
            if (size > (nuint)maximum)
            {
                Log.Warn($"clipboard.read-too-large format={format} bytes={size}");
                return null;
            }

            var bytes = new byte[(int)size];
            new ReadOnlySpan<byte>(pointer, bytes.Length).CopyTo(bytes);
            return bytes;
        }
        finally
        {
            GlobalUnlock(local);
        }
    }

    private static uint ReadDword(uint format)
    {
        var pointer = Lock(format, out var size, out var local);
        if (pointer is null || size < sizeof(uint))
        {
            return 0;
        }

        try
        {
            return *(uint*)pointer;
        }
        finally
        {
            GlobalUnlock(local);
        }
    }

    /// <summary>CF_HDROP：DROPFILES 头 + 双 \0 结尾的文件名表（宽字符或 ANSI）。</summary>
    private static List<string> ReadFiles()
    {
        var pointer = Lock(CF_HDROP, out var size, out var local);
        if (pointer is null || size < 20)
        {
            return new List<string>();
        }

        try
        {
            var bytes = new ReadOnlySpan<byte>(pointer, (int)size);
            var offset = BitConverter.ToInt32(bytes);
            var wide = BitConverter.ToInt32(bytes[16..]) != 0;
            if (offset < 0 || offset >= bytes.Length)
            {
                return new List<string>();
            }

            var list = new List<string>();
            var cursor = offset;
            if (wide)
            {
                while (cursor + sizeof(char) <= bytes.Length)
                {
                    var chars = MemoryMarshal.Cast<byte, char>(bytes[cursor..]);
                    var end = chars.IndexOf('\0');
                    if (end <= 0)
                    {
                        break;
                    }

                    list.Add(new string(chars[..end]));
                    cursor += (end + 1) * sizeof(char);
                }
            }
            else
            {
                while (cursor < bytes.Length && bytes[cursor] != 0)
                {
                    var end = bytes[cursor..].IndexOf((byte)0);
                    if (end <= 0)
                    {
                        break;
                    }

                    list.Add(Encoding.Default.GetString(bytes.Slice(cursor, end)));
                    cursor += end + 1;
                }
            }

            return list;
        }
        finally
        {
            GlobalUnlock(local);
        }
    }

    private static uint Register(string name)
    {
        fixed (char* p = name)
        {
            return PInvoke.RegisterClipboardFormat(new PCWSTR(p));
        }
    }

    private static bool SetBytes(uint format, byte[] bytes)
    {
        var memory = PInvoke.GlobalAlloc(Windows.Win32.System.Memory.GLOBAL_ALLOC_FLAGS.GMEM_MOVEABLE, (nuint)bytes.Length);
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
            return false;
        }

        return true;
    }

    private static byte[] BuildDropFiles(IReadOnlyList<string> paths)
    {
        var names = paths.Select(path => path.Replace('/', '\\')).ToList();
        var chars = names.Sum(name => name.Length + 1) + 1;
        const int header = 20;
        var bytes = new byte[header + chars * sizeof(char)];
        BitConverter.TryWriteBytes(bytes.AsSpan(0), header);
        BitConverter.TryWriteBytes(bytes.AsSpan(16), 1); // fWide
        var cursor = header;
        foreach (var name in names)
        {
            var encoded = Encoding.Unicode.GetBytes(name);
            encoded.CopyTo(bytes, cursor);
            cursor += encoded.Length + sizeof(char);
        }

        return bytes;
    }

    // 剪贴板数据是 HGLOBAL：CsWin32 生成的 GlobalLock / GlobalSize 重载要 SafeHandle，这里自己声明。
    [LibraryImport("kernel32.dll", EntryPoint = "GlobalLock", SetLastError = true)]
    private static partial IntPtr GlobalLock(IntPtr handle);

    [LibraryImport("kernel32.dll", EntryPoint = "GlobalUnlock", SetLastError = true)]
    private static partial int GlobalUnlock(IntPtr handle);

    [LibraryImport("kernel32.dll", EntryPoint = "GlobalSize", SetLastError = true)]
    private static partial nuint GlobalSize(IntPtr handle);
}
