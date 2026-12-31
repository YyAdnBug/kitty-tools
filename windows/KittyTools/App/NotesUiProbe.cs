// 便签各扇窗的截图自检（PLAN-v13 第 5–7 批，Windows 核验时加的）：`--notes-ui-probe=<目录>`（只在测试档）
// 往这个测试档的便签库里放几条示例便签，依次打开快速记一条、全部便签窗口（便签墙、编辑卡、列表）、裁切对话框、
// 屏幕边缘那叠（药丸、扇出的标签列、预览卡、打开的便签）、浮动便签，每扇用 WindowShot 只抓它自己（WGC）。
// 浅色 / 深色靠 KITTY_APP_THEME=light|dark 各跑一次。不发按键、不点鼠标：那叠用 NoteDeckBay 的方法直接走状态机，
// 跑的时候 NoteDeckBay.ProbeHold 挡住「鼠标不在那叠上就收回」。窗口会拿前台，跑完就退。
using System.Text;
using KittyTools.Core.Notes;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace KittyTools;

internal static class NotesUiProbe
{
    public const string ArgumentPrefix = "--notes-ui-probe";

    public static bool IsRequested(string[] args)
        => Paths.IsTestProfile && args.Any(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return string.IsNullOrWhiteSpace(path)
            ? Path.Combine(Path.GetTempPath(), "kitty-notes-ui-probe")
            : Path.GetFullPath(path);
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var report = new StringBuilder("# 便签窗口截图自检\n\n");
        var theme = Theme.EffectiveTheme == ElementTheme.Dark ? "dark" : "light";
        await Task.Delay(1500);
        try
        {
            if (NoteStore.Instance is not { } store)
            {
                report.Append("- 便签库没开（NoteStore.Instance 是 null）\n");
                return;
            }

            var ids = Seed(store);
            report.Append($"- 示例便签 {ids.Count} 条\n");
            // PLAN-v57 R328：再放一条带图的，墙上那张卡片顶上是缩略图
            if (store.Images is { } pictures && !store.Book.Active.Any(note => NoteImages.First(note.Body) is not null) &&
                (await NoteImageStore.StoreBytesAsync(await Gradient(480, 300), pictures.Directory)).Stored is { } picture)
            {
                store.Create(NoteImages.Token(picture.Image) + "\n正文里的第一张图放在卡片顶上", "带图的一条");
            }

            await Task.Delay(800);
            if (Environment.GetEnvironmentVariable("KITTY_NOTES_UI_PROBE") == "cover")
            {
                await CoverAsync(store, directory, report);
                return;
            }

            // 快速记一条
            NoteCaptureWindow.Toggle();
            await Task.Delay(900);
            await Shoot(NoteCaptureWindow.ProbeInstance, directory, $"notes-capture-{theme}", report);
            // PLAN-v57 R327：一整段不带换行的字也撑高（折下来的行算数），「记下」不再变灰
            NoteCaptureWindow.FillForProbe(string.Empty, string.Concat(Enumerable.Repeat("一整段没有换行的字，面板要跟着长高。", 14)));
            await Task.Delay(500);
            await Shoot(NoteCaptureWindow.ProbeInstance, directory, $"notes-capture-wrapped-{theme}", report);
            NoteCaptureWindow.FillForProbe(string.Empty, string.Empty);
            await Task.Delay(100);
            NoteCaptureWindow.HideIfOpen();
            await Task.Delay(300);

            // 全部便签窗口：便签墙、编辑卡、列表
            NotesWindow.ShowWindow();
            await Task.Delay(500);
            if (NotesWindow.ProbeInstance is { } notes)
            {
                notes.AppWindow.MoveAndResize(new RectInt32(40, 40, 1100, 760));
                var opened = notes.ProbeWall ? $"一打开{(notes.ProbeWallFocused ? "在" : "不在")}墙上" : "打开是列表";
                if (!notes.ProbeWall)
                {
                    notes.ProbeToggleLayout();
                }

                await Task.Delay(1200);
                notes.ProbeToggleLayout();
                await Task.Delay(600);
                notes.ProbeToggleLayout();
                await Task.Delay(600);
                report.Append($"- 键盘：{opened}，换到墙以后{(notes.ProbeWallFocused ? "在" : "不在")}墙上\n");
                await Shoot(notes, directory, $"notes-wall-{theme}", report);
                notes.ProbeExpand(ids[2]);
                await Task.Delay(1000);
                await Shoot(notes, directory, $"notes-wall-card-{theme}", report);
                notes.ProbeCollapse();
                // PLAN-v20 N3：收回后还是那张；方向键往右、往下挑（不发真按键，走同一条路）
                var after = notes.ProbeWallKey(KittyTools.Core.Notes.NoteWall.Direction.Right);
                var below = notes.ProbeWallKey(KittyTools.Core.Notes.NoteWall.Direction.Down);
                await Task.Delay(500);
                await Shoot(notes, directory, $"notes-wall-focus-{theme}", report);
                string Title(string? id) => id is not null && NoteStore.Instance?.Book.Find(id) is { } found ? found.Title : "（没有）";
                report.Append($"- 便签墙方向键：起点「{Title(ids[2])}」，右移 →「{Title(after)}」，再下移 →「{Title(below)}」").Append('\n');
                // PLAN-v26 N3：墙上勾三张，工具栏换成整批的
                notes.ProbeMark(new[] { ids[0], ids[1], ids[3] });
                await Task.Delay(600);
                await Shoot(notes, directory, $"notes-wall-marked-{theme}", report);
                notes.ProbeMark(null);
                // PLAN-v57 R327：归档空着是探头猫（趴在墙的底边），搜不到照旧是放大镜
                notes.ProbeScope(NotesScope.Archive, string.Empty);
                await Task.Delay(600);
                await Shoot(notes, directory, $"notes-wall-empty-{theme}", report);
                notes.ProbeScope(NotesScope.All, "zzzz");
                await Task.Delay(600);
                await Shoot(notes, directory, $"notes-wall-nothing-{theme}", report);
                notes.ProbeScope(NotesScope.All, string.Empty);
                notes.ProbeToggleLayout();
                notes.ProbeScope(NotesScope.Archive, string.Empty);
                await Task.Delay(900);
                await Shoot(notes, directory, $"notes-list-empty-{theme}", report);
                NotesWindow.ShowNote(ids[2]);
                await Task.Delay(1200);
                await Shoot(notes, directory, $"notes-list-{theme}", report);

                // 裁切层（第 7 批）：盖在全部便签窗口右栏的正文上
                var png = Path.Combine(directory, "crop-source.png");
                await File.WriteAllBytesAsync(png, await Gradient(480, 300));
                await notes.ProbeCrop(await File.ReadAllBytesAsync(png), 480, 300, async () =>
                {
                    await Task.Delay(1000);
                    await Shoot(notes, directory, $"notes-crop-{theme}", report);
                });

                notes.ProbeToggleLayout();
                notes.Close();
                await Task.Delay(500);
            }
            else
            {
                report.Append("- 全部便签窗口没开出来\n");
            }

            // 屏幕边缘那叠
            NoteDeckBay.ProbeHold = true;
            if (NoteDeck.ProbeBay is { } bay)
            {
                await ShootBay(bay, directory, $"notes-deck-rest-{theme}", report);
                bay.PillEntered(altDown: false);
                await Task.Delay(900);
                await ShootBay(bay, directory, $"notes-deck-fanned-{theme}", report);
                bay.Hover(ids[1], inside: true);
                await Task.Delay(900);
                await ShootBay(bay, directory, $"notes-deck-preview-{theme}", report);
                bay.Hover(ids[1], inside: false);
                bay.TapTab(ids[1]);
                await Task.Delay(1200);
                await ShootBay(bay, directory, $"notes-deck-open-{theme}", report);
                bay.CloseSheet(byKeyboard: true);
                await Task.Delay(600);
            }
            else
            {
                report.Append("- 那叠没建出来（屏幕边缘关着、或者没有显示器）\n");
            }

            NoteDeckBay.ProbeHold = false;

            // 浮动便签
            NoteFloats.Float(ids[3], from: null, dragging: false);
            await Task.Delay(1200);
            var index = 0;
            foreach (var window in NoteFloats.ProbeWindows.ToList())
            {
                await Shoot(window, directory, $"notes-float-{index++}-{theme}", report);
            }

            NoteFloats.Tuck(ids[3]);
        }
        catch (Exception ex)
        {
            report.Append($"- 自检中途出错：{ex.GetType().Name} {ex.Message}\n");
        }
        finally
        {
            NoteDeckBay.ProbeHold = false;
            await File.WriteAllTextAsync(Path.Combine(directory, $"report-{theme}.md"), report.ToString());
            NoteStore.Instance?.Flush();
            Environment.Exit(0);
        }
    }

    /// <summary>放几条示例便签（库里已经有就照用），返回它们的编号。</summary>
    internal static List<string> Seed(NoteStore store)
    {
        if (store.Book.Active.Count >= 6)
        {
            return store.Book.Active.Select(note => note.Id).ToList();
        }

        var samples = new (string Title, string Body, int Color, bool Pinned)[]
        {
            ("周末要做的", "# 周末\n☐ 买菜\n◧ 打扫房间\n▣ 交水电费\n☑ 洗车\n☒ 看电影", 0, true),
            ("会议纪要", "**结论**：下周一上线\n- 前端改两处\n- 后端加一个接口\n> 记得同步给测试", 4, true),
            ("读书笔记", "*思考，快与慢*\n系统 1 快、直觉；系统 2 慢、费力。\n[重点]{red}：锚定效应", 3, false),
            ("灵感", "做一个能把剪贴板里的表格直接变成 Markdown 的小工具", 5, false),
            ("代码片段", "```\ngit log --oneline -5\n```\n看最近五条提交", 7, false),
            ("购物清单", "☐ 牛奶\n☐ 面包\n☑ 鸡蛋", 1, false),
            (string.Empty, "没有标题的一条：摘要就是正文的第一行", 2, false),
            ("旅行", "## 行李\n☐ 护照\n☐ 充电器\n☐ 雨伞", 6, false),
        };
        var ids = new List<string>();
        foreach (var (title, body, color, pinned) in samples)
        {
            var note = store.Create(body, title);
            store.SetColor(note.Id, color);
            if (pinned)
            {
                store.SetPinned(note.Id, true);
            }

            ids.Add(note.Id);
        }

        store.Flush();
        return ids;
    }

    /// <summary>
    /// KITTY_NOTES_UI_PROBE=cover（手测 5366、5369）：浮着的便签光标停在有标记的一行，换到自己的另一扇窗口 → 标记当场藏起来，
    /// 换回来又露出来；当成有程序全屏盖着，叫「屏幕边缘的便签」→ 那一列出得来、拿得到键盘，再叫一次收回。
    /// 不真的铺一扇满屏窗口（用户可能正用着电脑）：盖没盖着直接置上，后面走的是同一条路。
    /// </summary>
    private static async Task CoverAsync(NoteStore store, string directory, StringBuilder report)
    {
        static unsafe IntPtr Front() => (IntPtr)Windows.Win32.PInvoke.GetForegroundWindow().Value;

        static async Task<bool> BringAsync(Window window)
        {
            var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            for (var tries = 0; tries < 10 && Front() != handle; tries++)
            {
                window.Activate();
                Windows.Win32.PInvoke.SetForegroundWindow(new Windows.Win32.Foundation.HWND(handle));
                await Task.Delay(200);
            }

            await Task.Delay(300);
            return Front() == handle;
        }

        var note = store.Create("**粗体**\n第二行", "标记");
        NotesWindow.ShowWindow();
        NotesWindow.ProbeInstance?.AppWindow.MoveAndResize(new RectInt32(40, 40, 900, 600));
        NoteFloats.Float(note.Id, null, dragging: false);
        await Task.Delay(900);
        if (NoteFloats.ProbeWindows.OfType<NoteFloatWindow>().LastOrDefault() is not { } floating || NotesWindow.ProbeInstance is not { } other)
        {
            report.Append("- 窗口没出来\n");
            return;
        }

        var front = await BringAsync(floating);
        floating.Sheet.FocusBody();
        floating.Sheet.Editor.Select(new NoteRange(2, 0));
        await Task.Delay(400);
        report.Append($"- 浮动便签在前台 {front}，露着标记 {floating.Sheet.Editor.ShownLinesForProbe} 行（期望 1）\n");
        front = await BringAsync(other);
        report.Append($"- 换到全部便签窗口 {front}，浮着的那张露着标记 {floating.Sheet.Editor.ShownLinesForProbe} 行（期望 0）\n");
        front = await BringAsync(floating);
        report.Append($"- 换回来 {front}，露着标记 {floating.Sheet.Editor.ShownLinesForProbe} 行（期望 1）\n");
        // 5310：最小化着、最大化后再最小化的，从托盘打开都要回到原来的样子
        if (other.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            var was = (other.AppWindow.Position, other.AppWindow.Size);
            presenter.Minimize();
            await Task.Delay(500);
            NotesWindow.ShowWindow();
            await Task.Delay(700);
            report.Append($"- 最小化后再打开：{presenter.State}（期望 Restored），位置大小没变 {(other.AppWindow.Position, other.AppWindow.Size) == was}\n");
            presenter.Maximize();
            await Task.Delay(500);
            presenter.Minimize();
            await Task.Delay(500);
            NotesWindow.ShowWindow();
            await Task.Delay(700);
            report.Append($"- 最大化、最小化后再打开：{presenter.State}（期望 Maximized）\n");
            presenter.Restore();
            await Task.Delay(400);
        }

        // 5299：前面有图、有颜色的字，搜后面的一个词，标的正好是那个词；键盘进了正文，标着的字不留着（不会一打字就被换掉）
        var token = store.Book.Active.Select(item => NoteImages.First(item.Body)).FirstOrDefault(found => found is not null);
        var target = store.Create((token is { } image ? NoteImages.Token(image) + "\n" : string.Empty) + "前面 [红色的词]{red} 中间\n后面有 [要找的目标词]{blue} 在这里", "搜得到的");
        if (other.ProbeWall)
        {
            other.ProbeToggleLayout();
            await Task.Delay(600);
        }

        other.ProbeScope(NotesScope.All, "目标词");
        await Task.Delay(300);
        other.ProbeSelect(target.Id);
        await Task.Delay(1500);
        report.Append($"- 搜「目标词」点开（前面有图 {token is not null}）：标着「{other.ProbeEditor.SelectedTextForProbe}」（期望 目标词）\n");
        await BringAsync(other);
        other.ProbeSelectSearch();
        await Task.Delay(300);
        await Shoot(other, directory, "notes-search-hit", report);
        await BringAsync(other);
        other.ProbeEditor.Focus();
        await Task.Delay(500);
        report.Append($"- 键盘进了正文：选着「{other.ProbeEditor.SelectedTextForProbe}」（期望空）\n");
        if (NoteDeck.ProbeBay is not { } bay)
        {
            report.Append("- 屏幕边缘那叠没建\n");
            return;
        }

        string Shown() => string.Join('、', bay.ProbeWindows().Where(part => part.Window.AppWindow.IsVisible).Select(part => part.Name));
        NoteDeckBay.ProbeHold = true;
        bay.SetCovered(true);
        await Task.Delay(300);
        report.Append($"- 当成被全屏盖着：露着的 [{Shown()}]（期望没有）\n");
        NoteDeck.Summon();
        await Task.Delay(700);
        var column = bay.ProbeWindows().Select(part => part.Window).OfType<NoteDeckColumnWindow>().FirstOrDefault();
        report.Append($"- 叫出来：露着的 [{Shown()}]（期望标签列），键盘在它那儿 {column is not null && Front() == WinRT.Interop.WindowNative.GetWindowHandle(column)}\n");
        NoteDeck.Summon();
        await Task.Delay(700);
        report.Append($"- 再叫一次：露着的 [{Shown()}]（前台是自己，期望只有药丸）\n");
        NoteDeckBay.ProbeHold = false;
    }

    private static async Task ShootBay(NoteDeckBay bay, string directory, string name, StringBuilder report)
    {
        foreach (var (part, window) in bay.ProbeWindows().ToList())
        {
            if (window.AppWindow.IsVisible)
            {
                await Shoot(window, directory, $"{name}-{part}", report);
                // PLAN-v16 V1：窗口的实际位置和大小（物理像素）；药丸、标签列不该被系统的最小宽撑大、伸到屏幕外面
                var at = window.AppWindow.Position;
                var size = window.AppWindow.Size;
                var screen = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(window.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest).OuterBounds;
                var inside = at.X >= screen.X && at.Y >= screen.Y &&
                             at.X + size.Width <= screen.X + screen.Width && at.Y + size.Height <= screen.Y + screen.Height;
                // 截图拍的是整扇窗口，伸到屏幕外的那截照样拍得到：只能这样查（2026-11-08 标签列就是这么漏掉的）
                report.Append($"  - {part} 窗口 {at.X},{at.Y} {size.Width} × {size.Height}{(inside ? string.Empty : " **伸到屏幕外**")}\n");
            }
        }
    }

    private static async Task Shoot(Window? window, string directory, string name, StringBuilder report)
    {
        if (window is null)
        {
            report.Append($"- {name}：没有窗口\n");
            return;
        }

        var ok = await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(window), Path.Combine(directory, name + ".png"));
        report.Append($"- {name}：{(ok ? "好了" : "没拍到")}\n");
    }

    private static async Task<byte[]> Gradient(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var at = (y * width + x) * 4;
                pixels[at] = (byte)(255 * x / width);
                pixels[at + 1] = (byte)(255 * y / height);
                pixels[at + 2] = 180;
                pixels[at + 3] = 255;
            }
        }

        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)width, (uint)height, 96, 96, pixels);
        await encoder.FlushAsync();
        stream.Seek(0);
        var bytes = new byte[stream.Size];
        await System.IO.WindowsRuntimeStreamExtensions.AsStreamForRead(stream).ReadExactlyAsync(bytes);
        return bytes;
    }
}
