// 截图历史里「改标注」存回去的自检（HANDTEST 4153–4155、4169、4170，2026-12-24 Windows 核验时加的）：`--shot-history-probe=<目录>`，只在测试档。
// 往测试档的截图历史里放一张自己画的图（中间一块纯红当要盖住的内容），走「改标注」同一条路：开标注窗口、涂黑、点「完成」，
// 窗口一关马上拿拖出去的那份 / 成品 / 盘上的原图，看还有没有红的；连着完成两次留后一次的；裁小一半；盘上写不进去。
// 不碰剪贴板、不发按键，结果写 <目录>\report.md，跑完就退。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class LongAnnotateWindow
{
    public const string HistoryProbePrefix = "--shot-history-probe=";

    internal static async Task ProbeHistoryAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 截图历史里改标注（PLAN-v50）\n\n");
        var failures = 0;
        void Check(bool ok, string text)
        {
            failures += ok ? 0 : 1;
            report.Append(ok ? "- ok " : "- **不对** ").Append(text).Append('\n');
        }

        const int width = 1600;
        const int height = 1000;
        // 要盖住的那一块（纯红）；涂黑的框比它大一圈
        var secret = new RectD(400, 200, 500, 200);
        var cover = new RectD(380, 180, 540, 240);
        try
        {
            await Task.Delay(1500);
            var history = ShotHistory.Instance!;
            var bgra = new byte[width * height * 4];
            for (var index = 0; index < width * height; index++)
            {
                var (x, y) = (index % width, index / width);
                var red = x >= secret.X && x < secret.Right && y >= secret.Y && y < secret.Bottom;
                bgra[index * 4] = red ? (byte)0 : (byte)(200 + x % 50);
                bgra[index * 4 + 1] = red ? (byte)0 : (byte)(200 + y % 50);
                bgra[index * 4 + 2] = 255;
                bgra[index * 4 + 3] = 255;
            }

            static async Task<int> RedAsync(byte[]? png)
            {
                if (png is null || await ImageCodec.PngToBgraAsync(png) is not { } image)
                {
                    return -1;
                }

                var count = 0;
                for (var index = 0; index < image.Bgra.Length; index += 4)
                {
                    count += image.Bgra[index] < 60 && image.Bgra[index + 1] < 60 && image.Bgra[index + 2] > 120 ? 1 : 0;
                }

                return count;
            }

            var png = (await ImageCodec.BgraToPngAsync(width, height, (byte[])bgra.Clone()))!;
            var id = (await ShotHistory.RecordAsync(png, width, height, 1, ShotKind.Shot))!;
            await Task.Delay(300);
            var saved = Path.Combine(directory, "当初存的名字.png");
            await File.WriteAllBytesAsync(saved, png);
            history.MarkSaved(id, saved);
            var item = history.Find(id)!;

            // 开标注、加几条、点「完成」；times 是连着点几下
            async Task EditAsync(IReadOnlyList<Annotation> items, RectD? crop = null, int times = 1)
            {
                await history.WritesDone(id);
                var original = (await ImageCodec.PngToBgraAsync(ShotHistory.ReadImage(id)!))!.Value;
                var drawn = item.Annotations.Select(data => ShotAnnotations.FromData(data, 0, 0, 1)).OfType<Annotation>().ToList();
                Open(original.Bgra, original.Width, original.Height, 1, drawn, id, null, fromHistory: true);
                var window = _instance!;
                await Task.Delay(700);
                window._document.Commit(window._document.Items.Concat(items));
                if (crop is { } area)
                {
                    window.ToggleCropping();
                    window._crop = area;
                    window.Changed();
                    window.FinishCropping(apply: true);
                }

                for (var time = 0; time < times; time++)
                {
                    window.FinishToHistory();
                }

                for (var tries = 0; tries < 800 && !window._closed; tries++)
                {
                    await Task.Delay(5);
                }
            }

            static Annotation Drawn(AnnotationKind kind, RectD box, int option = 0)
                => Annotation.Drawn(kind, new PointD(box.X, box.Y), new PointD(box.Right, box.Bottom), false,
                    AnnotationStyle.DefaultFor(kind) with { Option = option })!;

            Check(await RedAsync(png) == (int)(secret.Width * secret.Height), "样图里有那一块红的");
            var arrow = Drawn(AnnotationKind.Rectangle, new RectD(1000, 600, 200, 100)) with { Style = AnnotationStyle.Default with { Color = 0x2060FF } };
            await EditAsync(new[] { Drawn(AnnotationKind.Mosaic, cover, 2), arrow }, times: 2);
            // 窗口刚关：成品、打过码的原图还在往盘上写，这时就去拿
            var dragged = await ShotHistoryWindow.DragFileAsync(item);
            var output = await ShotHistoryWindow.OutputAsync(item);
            Check(dragged is not null && await RedAsync(await File.ReadAllBytesAsync(dragged)) == 0, "4153 涂黑后马上拖出去：拿到的是涂过的");
            Check(Path.GetFileName(dragged) == "当初存的名字.png", $"4153 文件名还是当初存的那个（{Path.GetFileName(dragged)}）");
            Check(await RedAsync(output) == 0, "4153 / 4156 拷贝、识字、上传、钉用的那一份：涂过的");
            Check(await RedAsync(ShotHistory.ReadImage(id)) == 0, "4155 盘上的原图也涂过了（再打开看不到底下）");
            Check((await File.ReadAllBytesAsync(saved)).AsSpan().SequenceEqual(png), "4153 截图文件夹里原来那个文件没变");
            Check(item.Annotations.Count == 1, $"4153 别的标注还能改（{item.Annotations.Count} 条），码不再是标注");
            Check(await RedAsync(ShotHistory.ReadImage(id)) == 0 && Directory.GetFiles(ShotHistory.Folder, id + "*").Length == 3, "连着点两下「完成」只存一次");

            // 4154：完成、马上再打开、再完成
            var first = Drawn(AnnotationKind.Mosaic, new RectD(100, 100, 100, 100), 2);
            var second = Drawn(AnnotationKind.Ellipse, new RectD(1000, 100, 200, 200));
            await EditAsync(new[] { first });
            await EditAsync(new[] { second });
            await history.WritesDone(id);
            Check(item.Annotations.Count == 2 && item.Annotations[^1].Tool == ShotAnnotations.ToData(second, 0, 0).Tool, "4154 连着改两次：留下的是后一次的（两条标注）");
            Check((await ImageCodec.PngToBgraAsync(ShotHistory.ReadImage(id)!))!.Value is var twice && twice.Bgra[(150 * width + 150) * 4 + 2] == 0, "4154 前一次的码也在");

            // 4169：盘上写不进去（原图被别的程序占着）
            var before = ShotHistory.ReadOutput(id)!;
            using (new FileStream(ShotHistory.ImagePath(id), FileMode.Open, FileAccess.Read, FileShare.Read))
            using (new FileStream(ShotHistory.ComposedPath(id), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                await EditAsync(new[] { Drawn(AnnotationKind.Mosaic, new RectD(0, 600, 300, 300), 2) });
                await history.WritesDone(id);
                await Task.Delay(300);
                Check(NoticeHost.TextForProbe.StartsWith("没能存回", StringComparison.Ordinal), $"4169 写不进去：说「没能存回」（{NoticeHost.TextForProbe}）");
            }

            Check(ShotHistory.ReadOutput(id) is { } kept && kept.AsSpan().SequenceEqual(before) && item.Annotations.Count == 2, "4169 历史里那张还是原来的样子");

            // 4170：裁小一半，占用跟着变小
            var bytes = item.Bytes;
            await EditAsync(Array.Empty<Annotation>(), crop: new RectD(0, 0, width / 2, height));
            await history.WritesDone(id);
            await Task.Delay(300);
            Check(item.PixelWidth == width / 2 && item.PixelHeight == height && item.Bytes < bytes, $"4170 裁小一半：{item.PixelWidth} × {item.PixelHeight}，占用 {bytes} → {item.Bytes}");
            var cropped = await ImageCodec.PngToBgraAsync((await ShotHistoryWindow.OutputAsync(item))!);
            Check(cropped is { } image && image.Width == width / 2, "4170 马上拿成品：是裁过的");
            history.Remove(new[] { item.Id });
        }
        catch (Exception ex)
        {
            Check(false, $"出错 {ex.GetType().Name} {ex.Message}");
        }

        report.Append(failures == 0 ? "\n全部通过。\n" : $"\n{failures} 项不对。\n");
        await File.WriteAllTextAsync(Path.Combine(directory, "report.md"), report.ToString());
        Environment.Exit(failures == 0 ? 0 : 1);
    }
}
