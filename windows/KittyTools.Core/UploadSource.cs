// 上传的正文（PLAN-v76）：截图是内存里编好的一份，录屏、录音、GIF 是磁盘上的一个文件（mac ShotUpload.Body）。
// 文件从头到尾开着一个句柄、一块一块读（几个 GB 也不进内存）：先读一遍算 SHA-256（S3 的签名要），再读一遍发出去；重发时从头再来。
// mp4、m4a 的目录在文件末尾的，按挪到开头的样子给（Mp4FastStart），两遍读到的一样。
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace KittyTools.Core;

public sealed class UploadSource : IDisposable
{
    private const int Chunk = 64 << 10;

    /// <summary>正文的一段：Bytes 不是 null 就是内存里的这一份，不然是文件里从 Offset 起的 Length 个字节。</summary>
    private sealed record Part(byte[]? Bytes, long Offset, long Length);

    private readonly SafeFileHandle? _file;
    private readonly Part[] _parts;

    private UploadSource(SafeFileHandle? file, params Part[] parts)
    {
        _file = file;
        _parts = parts;
        Length = parts.Sum(part => part.Length);
    }

    public long Length { get; }

    /// <summary>磁盘上的文件：可能很大，上传的时限放宽（ShotUpload）。</summary>
    public bool IsFile => _file is not null;

    public static UploadSource Of(byte[] data) => new(null, new Part(data, 0, data.Length));

    /// <summary>打开一个文件；不在了、读不了抛 ShotUploadException（Unreadable）。要读几次盘：在线程池上调。</summary>
    public static UploadSource Open(string path)
    {
        SafeFileHandle? opened = null;
        try
        {
            var file = File.OpenHandle(
                path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.Asynchronous | FileOptions.SequentialScan);
            opened = file;
            var length = RandomAccess.GetLength(file);
            var moved = Path.GetExtension(path).ToLowerInvariant() is ".mp4" or ".mov" or ".m4a"
                ? Mp4FastStart.Plan(length, (offset, buffer) => RandomAccess.Read(file, buffer, offset))
                : null;
            return moved is null
                ? new UploadSource(file, new Part(null, 0, length))
                : new UploadSource(
                    file,
                    new Part(null, 0, moved.Insert),
                    new Part(moved.Header, 0, moved.Header.Length),
                    new Part(null, moved.Insert, moved.Start - moved.Insert),
                    new Part(null, moved.End, length - moved.End));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            opened?.Dispose();
            throw Unreadable();
        }
    }

    public void Dispose() => _file?.Dispose();

    /// <summary>从头到尾一块一块交给 write（这一块、连它一共几个字节）。</summary>
    public async Task ReadAsync(Func<ReadOnlyMemory<byte>, long, ValueTask> write, CancellationToken cancel)
    {
        var buffer = _file is null ? Array.Empty<byte>() : new byte[Chunk];
        var done = 0L;
        foreach (var part in _parts)
        {
            for (var at = 0L; at < part.Length;)
            {
                cancel.ThrowIfCancellationRequested();
                var count = (int)Math.Min(Chunk, part.Length - at);
                ReadOnlyMemory<byte> block;
                if (part.Bytes is { } bytes)
                {
                    block = bytes.AsMemory((int)at, count);
                }
                else
                {
                    block = buffer.AsMemory(0, await FillAsync(buffer.AsMemory(0, count), part.Offset + at, cancel));
                }

                at += block.Length;
                done += block.Length;
                await write(block, done);
            }
        }
    }

    /// <summary>整个正文的 SHA-256（小写十六进制）；alive：读了一块就调一次（算「多久没动静」）。</summary>
    public async Task<string> Sha256HexAsync(Action? alive, CancellationToken cancel)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await ReadAsync(
            (block, _) =>
            {
                hash.AppendData(block.Span);
                alive?.Invoke();
                return ValueTask.CompletedTask;
            }, cancel);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private async ValueTask<int> FillAsync(Memory<byte> buffer, long offset, CancellationToken cancel)
    {
        int count;
        try
        {
            count = await RandomAccess.ReadAsync(_file!, buffer, offset, cancel);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 盘拔了：说读不到，别让它看着像网断了（HttpClient 会把 IOException 当成网络的）
            throw Unreadable();
        }

        // 传到一半文件变短了
        return count > 0 ? count : throw Unreadable();
    }

    private static ShotUploadException Unreadable() => new(new ShotUploadFailure(ShotUploadError.Unreadable));
}
