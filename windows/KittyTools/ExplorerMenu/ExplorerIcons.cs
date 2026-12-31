// 资源管理器右键每一项的图标（PLAN-v45 块 7 复查 §7.1 #9 #26 #29，照 mac 扩展 KittyToolsFinder/FinderMenu.swift 的 tile）：
// 一个圆角方块（四分之一边长的圆角、上浅下深、一道很淡的描边），中间一个白色符号，颜色按类别（ExplorerMenuRules.Tint：拷贝蓝、新建绿、
// 移动复制橙、压缩解压棕、钉到屏幕靛；「自定菜单…」「选择文件夹…」灰）。静态菜单的 Icon 只能指一个图标文件，所以一项一个 .ico：
// 第一次用到时用 Win2D 画好（符号是 Segoe Fluent Icons，Win10 上是 Segoe MDL2 Assets，同设置页那一行的色块），每个 16 / 20 / 24 / 32 / 40 / 48
// 六档（100%–300% 缩放下菜单图标的大小），存进数据目录的 explorer-icons-1\，之后直接用。改了样子把文件夹的序号加一（旧的不删，几 KB）。
// 画不出来（没有 Win2D 能用的显卡、写不了数据目录）只记日志，那几项照旧用 App 的图标（ExplorerMenuHost.IconValue）。
// mac 的符号是 SF Symbols（只许用在 Apple 平台上），这里换成意思相近的 Segoe 字形（Glyph）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Text;
using Windows.UI;

namespace KittyTools;

internal static class ExplorerIcons
{
    private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48 };

    private static string Folder => Path.Combine(Paths.DataDirectory, "explorer-icons-1");

    /// <summary>某一个图标文件（键是 ExplorerMenuRules.Key(item)、CustomizeIcon、ChooseIcon）。</summary>
    public static string PathOf(string key) => Path.Combine(Folder, key + ".ico");

    /// <summary>每一项色块里的符号（mac FinderMenuItem.Entry.symbol 的意思，字形用 Segoe）：右键菜单的 .ico、设置页那一行、预览都用它。</summary>
    public static string Glyph(ExplorerItem item) => item switch
    {
        ExplorerItem.NewFile => Glyphs.File,
        ExplorerItem.CopyPath => Glyphs.Link,
        ExplorerItem.CopyName => Glyphs.Copy,
        ExplorerItem.CopyShellPath => Glyphs.CommandPrompt,
        ExplorerItem.CopyStem => Glyphs.Copy,
        ExplorerItem.CopyText => Glyphs.Ocr,
        ExplorerItem.ScanCode => "\uED14", // QRCode
        ExplorerItem.NewBeside => Glyphs.File,
        ExplorerItem.Scripts => Glyphs.CommandPrompt,
        ExplorerItem.TranslateText => Glyphs.Translate,
        ExplorerItem.Pin => Glyphs.Pin,
        ExplorerItem.Transfer => Glyphs.MoveToFolder,
        ExplorerItem.CopyTo => Glyphs.Folder,
        ExplorerItem.Compress => Glyphs.ZipFolder,
        _ => Glyphs.OpenFolder,
    };

    /// <summary>要画的每一个：键、颜色、符号（每一项，加上「自定菜单…」的齿轮、「选择文件夹…」的「…」）。</summary>
    private static IEnumerable<(string Key, (byte R, byte G, byte B) Tint, string Glyph)> All()
    {
        foreach (var item in Enum.GetValues<ExplorerItem>())
        {
            yield return (ExplorerMenuRules.Key(item), ExplorerMenuRules.Tint(item), Glyph(item));
        }

        yield return (ExplorerMenuRules.CustomizeIcon, ExplorerMenuRules.GreyTint, Glyphs.Settings);
        yield return (ExplorerMenuRules.ChooseIcon, ExplorerMenuRules.GreyTint, Glyphs.More);
    }

    /// <summary>缺哪个画哪个（线程池里画、写盘；都在就什么都不做）。ExplorerMenuHost 问完 tar 时等它一次，再写菜单。</summary>
    public static Task EnsureAsync(IEnumerable<string>? emoji = null) => Task.Run(async () =>
    {
        // 自己的脚本用表情当图标的（mac 扩展直接画表情）：一个表情一个 .ico，键里带着它的码点（ExplorerMenuRules.EmojiIcon）
        var wanted = All().Concat((emoji ?? Array.Empty<string>()).Distinct()
            .Select(key => (key, ExplorerMenuRules.GreyTint, ExplorerMenuRules.EmojiOf(key) ?? string.Empty)).Where(each => each.Item3.Length > 0));
        var missing = wanted.Where(each => !File.Exists(PathOf(each.Item1))).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Folder);
            var device = CanvasDevice.GetSharedDevice();
            // Win11 自带 Segoe Fluent Icons；Win10 没有时用 Segoe MDL2 Assets（WinUI 的 FontIcon 也是这么退的）
            var font = CanvasTextFormat.GetSystemFontFamilies().Contains("Segoe Fluent Icons", StringComparer.OrdinalIgnoreCase)
                ? "Segoe Fluent Icons"
                : "Segoe MDL2 Assets";
            foreach (var (key, tint, glyph) in missing)
            {
                var images = new List<(int Size, byte[] Png)>();
                foreach (var size in Sizes)
                {
                    images.Add((size, ExplorerMenuRules.EmojiOf(key) is { } text
                        ? await RenderEmojiAsync(device, size, text)
                        : await RenderAsync(device, font, size, tint, glyph)));
                }

                // 先写临时名再换上：写到一半退出时下次还当它缺
                var path = PathOf(key);
                await File.WriteAllBytesAsync(path + ".tmp", ExplorerMenuRules.IconFile(images));
                File.Move(path + ".tmp", path, overwrite: true);
            }

            Log.Info($"explorer.icons-drawn count={missing.Count}");
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.icons-failed {ex.GetType().Name}");
        }
    });

    /// <summary>
    /// 一档：size 像素见方的方块（同 mac tile：16 点的方块圆角 4，上面掺白 18%、下面掺黑 8% 的渐变，0.5 点黑 12% 的描边），
    /// 白色符号字号是边长的 0.625（mac 9.5 点的符号放 16 点的方块；Segoe 的字形四周留白多，大一点才差不多大）。
    /// </summary>
    private static async Task<byte[]> RenderAsync(CanvasDevice device, string font, int size, (byte R, byte G, byte B) tint, string glyph)
    {
        var unit = size / 16f;
        using var target = new CanvasRenderTarget(device, size, size, 96);
        using (var ds = target.CreateDrawingSession())
        {
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
            var tile = new Windows.Foundation.Rect(0, 0, size, size);
            using (var fill = new CanvasLinearGradientBrush(ds, Mix(tint, 255, 0.18), Mix(tint, 0, 0.08))
                   {
                       StartPoint = new Vector2(0, 0),
                       EndPoint = new Vector2(0, size),
                   })
            {
                ds.FillRoundedRectangle(tile, 4 * unit, 4 * unit, fill);
            }

            var stroke = 0.5f * unit;
            ds.DrawRoundedRectangle(
                new Windows.Foundation.Rect(stroke / 2, stroke / 2, size - stroke, size - stroke),
                4 * unit - stroke / 2, 4 * unit - stroke / 2, Color.FromArgb(31, 0, 0, 0), stroke);
            using var format = new CanvasTextFormat
            {
                FontFamily = font,
                FontSize = size * 0.625f,
                HorizontalAlignment = CanvasHorizontalAlignment.Center,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                WordWrapping = CanvasWordWrapping.NoWrap,
            };
            ds.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
            ds.DrawText(glyph, tile, Color.FromArgb(255, 255, 255, 255), format);
        }

        return await PngAsync(target);
    }

    /// <summary>一个表情（彩色字形，不垫方块）：字号占边长的 0.78，正好不出边。</summary>
    private static async Task<byte[]> RenderEmojiAsync(CanvasDevice device, int size, string emoji)
    {
        using var target = new CanvasRenderTarget(device, size, size, 96);
        using (var ds = target.CreateDrawingSession())
        {
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
            using var format = new CanvasTextFormat
            {
                FontFamily = "Segoe UI Emoji",
                FontSize = size * 0.78f,
                HorizontalAlignment = CanvasHorizontalAlignment.Center,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                WordWrapping = CanvasWordWrapping.NoWrap,
                Options = CanvasDrawTextOptions.EnableColorFont,
            };
            ds.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
            ds.DrawText(emoji, new Windows.Foundation.Rect(0, 0, size, size), Color.FromArgb(255, 0, 0, 0), format);
        }

        return await PngAsync(target);
    }

    private static async Task<byte[]> PngAsync(CanvasRenderTarget target)
    {
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        await target.SaveAsync(stream, CanvasBitmapFileFormat.Png);
        var bytes = new byte[stream.Size];
        using (var reader = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0)))
        {
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(bytes);
        }

        return bytes;
    }

    /// <summary>颜色往白（255）或黑（0）掺 amount（mac Color.mix(with:by:)）。</summary>
    private static Color Mix((byte R, byte G, byte B) tint, byte toward, double amount)
    {
        static byte Channel(byte from, byte to, double amount) => (byte)Math.Round(from + (to - from) * amount);
        return Color.FromArgb(255, Channel(tint.R, toward, amount), Channel(tint.G, toward, amount), Channel(tint.B, toward, amount));
    }
}
