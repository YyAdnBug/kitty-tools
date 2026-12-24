// PLAN-v7 §2.4：`--ui-snapshots=<目录>` 把界面的各种状态离屏出成 PNG（浅色 / 深色），
// 只渲染我们自己的元素、用现有数据，不抓桌面，可以直接放进 windows-shots。
//
// 做法：开一个窗口（位置在屏幕外），把面板放进纯色底里，等布局稳定后用 RenderTargetBitmap 出图。
// 亚克力在 RenderTargetBitmap 里画不出来，所以底下垫的是 Kitty.CardSolid 的实色近似。
// 透明宿主窗口（轻提示、录制条、录音待录条、托盘菜单）和截图遮罩的工具栏走 WindowShot：
// WGC 只抓那一扇窗口；截图遮罩用合成的冻结帧，不抓桌面（REVIEW R33）。
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    public const string ArgumentPrefix = "--ui-snapshots";

    public static bool IsRequested(string[] args)
        => args.Any(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));

    public static string? DirectoryFrom(string[] args)
    {
        var argument = args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase));
        if (argument is null)
        {
            return null;
        }

        var path = argument.Contains('=') ? argument[(argument.IndexOf('=') + 1)..] : string.Empty;
        return string.IsNullOrWhiteSpace(path)
            ? Path.Combine(Path.GetTempPath(), "kitty-ui-snapshots")
            : Path.GetFullPath(path);
    }

    private static string? _errors;

    /// <summary>哪一张没出来：日志里记类型，完整的异常（连调用栈）写进输出目录的 errors.txt。</summary>
    private static void Failed(string what, Exception ex)
    {
        Log.Warn($"ui-snapshots {what} {ex.GetType().Name}"); // 日志可记 what：哪一张图
        if (_errors is { } path)
        {
            File.AppendAllText(path, $"{what}\n{ex}\n\n");
        }
    }

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        _errors = Path.Combine(directory, "errors.txt");
        var root = new Grid { Width = 720, Height = 620 };
        var host = new Window
        {
            Title = Paths.ProductName + " 截图自检",
            Content = root,
        };
        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.SetBorderAndTitleBar(false, false);
        host.AppWindow.SetPresenter(presenter);
        // RenderTargetBitmap 对屏幕外的窗口不画内容（实测全黑），所以放到左上角、跑完就关；
        // 只渲染自己的窗口，不抓桌面。
        host.AppWindow.MoveAndResize(new RectInt32(8, 8, 720, 620));
        host.Activate();
        await Task.Delay(600);

        try
        {
            SeedSampleClips();
            // 程序图标的方向（2026-10-28 用户报「程序图标是倒着的」）：记事本的图标出一张，书脊应该在上面。
            var notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe");
            if (Wanted("icon") && ShellIcons.LoadPng(notepad, 2, 24) is { } png)
            {
                File.WriteAllBytes(Path.Combine(directory, "icon-notepad.png"), png);
            }
            var originalTheme = SettingsService.Current.Theme;
            foreach (var dark in new[] { false, true })
            {
                var theme = dark ? ElementTheme.Dark : ElementTheme.Light;
                // 先切设置里的外观：代码里建的画刷（Theme.Brush、垫底的 Kitty.CardSolid）按它取色，
                // 只改 RequestedTheme 的话深色图会是浅底白字。
                SettingsService.Current.Theme = dark ? "dark" : "light";
                if (Paths.IsTestProfile)
                {
                    // PLAN-v16 V5：启动器不读浏览器的书签和历史（默认读 Edge / Chrome 的，测试档也会拍进这台电脑真实的书签）
                    SettingsService.Current.LauncherBookmarkBrowsers = new List<string>();
                    SettingsService.Current.LauncherHistoryBrowsers = new List<string>();
                }

                SettingsService.Save();
                root.RequestedTheme = theme;
                // PLAN-v9-launcher 7b：收藏 + 常用、计算卡、kill / port 列表、补全提示、空结果、Ctrl+K 菜单、按住 Ctrl 的键帽。
                foreach (var state in new[]
                         {
                             "launcher", "launcher-home", "launcher-calc", "launcher-kill", "launcher-port", "launcher-prompt",
                             "launcher-empty", "launcher-actions", "launcher-actions-builtin", "launcher-calc-actions", "launcher-keys",
                             "launcher-icons-shot", "launcher-icons-clip", "launcher-icons-record", "launcher-icons-home",
                             "launcher-icons-fy", "launcher-currency", "launcher-path", "launcher-path-filter", "launcher-path-multi",
                         })
                {
                    await SafeRenderAsync(root, () => new LauncherPanel(), state, dark, directory);
                }
                await SafeRenderAsync(root, () => new ClipboardPanel(), "clip", dark, directory);
                // PLAN-v7 §3.1：多选时的底栏（已选 N 条 · 合并粘贴 / 收藏 / 删除 / 取消）。
                await SafeRenderAsync(root, () => new ClipboardPanel(), "clip-multi", dark, directory);
                // 6f：Ctrl+Y 放大卡（真窗口，不激活；RenderTargetBitmap 只画它自己的内容）。
                foreach (var form in new[] { "json", "text" })
                {
                    var quick = new ClipboardPanel { Width = 720, Height = 520 };
                    root.Children.Add(quick);
                    quick.OnShown();
                    await Task.Delay(300);
                    quick.ApplyProbeState("clip-quicklook-" + form);
                    if (quick.QuickLookForProbe is { } window)
                    {
                        await RenderWindowAsync(window, "clip-quicklook-" + form, dark, directory);
                    }

                    quick.OnHidden();
                    root.Children.Remove(quick);
                }

                if (!dark && Environment.GetEnvironmentVariable("KITTY_CLIP_PERF") == "1")
                {
                    await MeasureClipboardAsync(root);
                }

                // PLAN-v26 第 4 批：两张图（图片行）、一条带关键词和填空的片段
                if (!dark)
                {
                    await SeedSampleExtrasAsync();
                }

                // PLAN-v9-clipboard 6b：命中高亮、片段范围的「＋ 新建片段」行、收藏标签、滚动后吸顶的分组标题。
                foreach (var state in new[]
                         {
                             "clip-search", "clip-search-cleared", "clip-snippets", "clip-favorites", "clip-scrolled",
                             "clip-lens-text", "clip-lens-code", "clip-lens-json", "clip-lens-color", "clip-lens-link",
                             "clip-actions", "clip-actions-multi", "clip-filter", "clip-chips",
                             "clip-note", "clip-edit", "clip-new-snippet", "clip-groups",
                             "clip-images", "clip-images-selected", "clip-keyword", "clip-inputs",
                             // PLAN-v29 C1–C3：只剩片段、片段关着（筛选面板）、清空普通历史的确认卡、没记下来的复制
                             "clip-snippets-only", "clip-snippets-off", "clip-clear-history", "clip-skipped",
                         })
                {
                    await SafeRenderAsync(root, () => new ClipboardPanel(), state, dark, directory);
                }

                await RenderClipV48Async(root, dark, directory);
                await SafeRenderSettingsAsync(dark, directory);
                // 代码建的三级文字（速查表的「全局」、空状态的符号、截图历史的分组标题和种类符号）要按设置里的外观给色。
                await SafeRenderAsync(root, ShortcutsSheet.ProbeView, "shortcuts", dark, directory);
                // 0.1.1 功能图标：左栏五类、截图那一类的组头（框选 / 钉图 / 录制换了，标注 / 出图 / 长截图照旧）。
                await SafeRenderAsync(root, () => ShortcutsSheet.ProbeSheet("screenshot"), "shortcuts-sheet", dark, directory);
                await SafeRenderAsync(root, IconScaleView, "icons-scale", dark, directory);
                // PLAN-v27 W-2：用到的全部 Segoe 图标码点（Win10 上退到 MDL2，缺的是空白）
                await SafeRenderAsync(root, GlyphSheetView, "glyphs", dark, directory);
                await SafeRenderShotHistoryAsync(dark, directory);
                await SafeRenderLogAsync(dark, directory);
            }

            // PLAN-v9-translate：翻译浮窗六种状态 × 浅深。每种外观新建一扇浮窗（代码建的画刷按建的时候的外观取色）。
            foreach (var dark in new[] { false, true })
            {
                SettingsService.Current.Theme = dark ? "dark" : "light";
                SettingsService.Save();
                await SafeRenderTranslateAsync(dark, directory);
            }

            await RenderWithWgcAsync(directory);
            await SaveCalmAsync(directory);

            SettingsService.Current.Theme = originalTheme;
            SettingsService.Save();
            Log.Info($"ui-snapshots done dir={directory}");
        }
        catch (Exception ex)
        {
            Failed($"failed", ex);
        }
        finally
        {
            try
            {
                host.Close();
            }
            catch
            {
                // 关不掉就让退出流程收尾。
            }

            Environment.Exit(0);
        }
    }

    /// <summary>R33：轻提示、录制条、录音待录条、托盘菜单（浅 / 深）、截图工具栏，各抓各的窗口。</summary>
    private static async Task RenderWithWgcAsync(string directory)
    {
        try
        {
            // 录制条平时不让自己被录进去（显示亲和性），这里要拍它。
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
            // PLAN-v39 R193：剪贴板「卡片」样式（屏幕底部一排）：真的呼出浮层、抓它那一扇窗口（会出现在屏幕底边、拿前台）；
            // 浅、深各一张（浮层第一次呼出时按设置里的外观建；换深色后等毛玻璃的过渡走完再拍），拍完收起、换回原来的样式和外观
            if (Wanted("clip-cards"))
            {
                var style = SettingsService.Current.ClipboardStyle;
                var savedTheme = SettingsService.Current.Theme;
                SettingsService.Current.ClipboardStyle = "cards";
                foreach (var look in new[] { "light", "dark" })
                {
                    SettingsService.Current.Theme = look;
                    OverlayHost.Show(OverlayKind.Clipboard);
                    await Task.Delay(1500);
                    await WindowShot.SaveAsync(OverlayHost.HandleForProbe, Path.Combine(directory, $"clip-cards-{look}.png"));
                    OverlayHost.Hide(restoreForeground: false);
                    await Task.Delay(500);
                }

                SettingsService.Current.ClipboardStyle = style;
                SettingsService.Current.Theme = savedTheme;
            }

            NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal);
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-notice.png"));
            NoticeHost.Show("更新失败", "旧版本还能正常用，详情看日志", NoticeTone.Error);
            await Task.Delay(1200);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-error.png"));
            // PLAN-v8 第 5 批：带按钮的提示，收着 / 悬停展开两张。
            NoticeHost.Show(
                "录屏已保存",
                "录屏 2026-10-26 23.15.08.mp4 · 1 分 23 秒，存在「视频 › Kitty Tools」",
                NoticeTone.Normal,
                new NoticeAction("在资源管理器中显示", () => { }, Opens: true),
                new NoticeAction("打开", () => { }, Opens: true));
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-buttons.png"));
            NoticeHost.ExpandForProbe();
            await Task.Delay(700);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-expanded.png"));

            // PLAN-v27 I-2：灵动岛样式（屏幕顶部的黑胶囊）收着 / 展开 / 进度三张；只改内存里的设置、拍完换回去（下一条 Show 自己按设置重建）。
            // WindowShot 存图不带透明：胶囊两头外面干不干净看 --notice-anim-test（KITTY_NOTICE_TOP=1）存的棋盘格 PNG。
            var position = SettingsService.Current.NoticePosition;
            SettingsService.Current.NoticePosition = "top";
            NoticeHost.Show("已复制到剪贴板", "3 条记录已合并", NoticeTone.Normal);
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-top.png"));
            NoticeHost.Show(
                "录屏已保存",
                "录屏 2026-10-26 23.15.08.mp4 · 1 分 23 秒，存在「视频 › Kitty Tools」",
                NoticeTone.Normal,
                new NoticeAction("在资源管理器中显示", () => { }, Opens: true),
                new NoticeAction("打开", () => { }, Opens: true));
            await Task.Delay(900);
            NoticeHost.ExpandForProbe();
            await Task.Delay(700);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-top-expanded.png"));
            // 展开那一下记成了「鼠标在上面」，新来的提示会排着（H13）：先收掉再出进度
            NoticeHost.HideNow();
            await Task.Delay(300);
            NoticeHost.ShowProgress("正在转成 GIF", "42%", 0.42);
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-top-progress.png"));
            // 前导换成符号的那种，再走一格（PLAN-v57）：标题对得上的改成 42%；对不上的不动，图上不该有 99%
            NoticeHost.ShowProgress("正在上传…", "img.example.com", double.NaN, Glyphs.Up, new NoticeAction("取消", () => { }));
            NoticeHost.UpdateProgress("正在上传…", "img.example.com · 42%", 0.42);
            NoticeHost.UpdateProgress("正在压缩…", "99%", 0.99);
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "island-top-progress-glyph.png"));
            NoticeHost.HideNow();
            // PLAN-v34：顶部胶囊的活动——录屏计时的胶囊、它的卡片、正在播放的卡片（假数据：只改内存里的开关，不起系统的媒体会话）
            var capsule = (SettingsService.Current.CapsuleRecording, SettingsService.Current.CapsuleNowPlaying);
            SettingsService.Current.CapsuleRecording = true;
            SettingsService.Current.CapsuleNowPlaying = true;
            await Task.Delay(300);
            NoticeHost.SetActivity(new CapsuleActivity("probe-record", CapsuleActivityKind.Record, "录屏中", Glyphs.Record)
            {
                Tint = Theme.Argb(255, 255, 69, 58),
                Reading = CapsuleReading.Since(DateTime.UtcNow.AddSeconds(-42)),
                Actions = new[] { new NoticeAction("停止", () => { }), new NoticeAction("暂停", () => { }) },
            });
            await Task.Delay(900);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "capsule-wings.png"));
            NoticeHost.ExpandActivityForProbe("probe-record");
            await Task.Delay(700);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "capsule-card.png"));
            NoticeHost.SetActivity(new CapsuleActivity("probe-media", CapsuleActivityKind.Media, "一首歌的名字", NoticeHost.MusicGlyph)
            {
                Detail = "艺人 · Spotify",
                Media = new CapsuleMedia(
                    new MediaSnapshot
                    {
                        Title = "一首歌的名字", Artist = "艺人", App = "Spotify", Duration = 240, Elapsed = 65, Timestamp = DateTime.UtcNow,
                        IsPlaying = true, CanPrevious = true, CanNext = true, CanSeek = true,
                    },
                    null, Theme.Argb(255, 255, 159, 10), _ => { }, _ => { }),
            });
            NoticeHost.ExpandActivityForProbe("probe-media");
            await Task.Delay(700);
            await WindowShot.SaveAsync(NoticeHost.HandleForProbe, Path.Combine(directory, "capsule-media.png"));
            NoticeHost.EndActivity("probe-media");
            NoticeHost.EndActivity("probe-record");
            (SettingsService.Current.CapsuleRecording, SettingsService.Current.CapsuleNowPlaying) = capsule;
            await Task.Delay(300);
            await SaveShelfAsync(directory);
            SettingsService.Current.NoticePosition = position;

            // 2026-12-08：两条控制条的宽跟着内容走、换态时右边线不动；悬停展开的提示压在录音条上面。
            // 窗口矩形和「重叠那一点最上面是谁」写进 hud-rects.txt（WindowShot 只拍得到一扇窗口，看不出叠放）。
            var rects = new List<string>();
            static string RectOf(IntPtr hwnd)
            {
                Windows.Win32.PInvoke.GetWindowRect((Windows.Win32.Foundation.HWND)hwnd, out var r);
                return $"x={r.left} y={r.top} right={r.right} bottom={r.bottom} width={r.right - r.left}";
            }

            RecordingHud.ShowCountdown(new PixelBounds(200, 200, 1000, 700), 3);
            await Task.Delay(800);
            rects.Add("record-countdown " + RectOf(RecordingHud.HandleForProbe));
            await WindowShot.SaveAsync(RecordingHud.HandleForProbe, Path.Combine(directory, "shot-record-countdown.png"));
            RecordingHud.Show(new PixelBounds(200, 200, 1000, 700));
            await Task.Delay(800);
            rects.Add("record-recording " + RectOf(RecordingHud.HandleForProbe));
            await WindowShot.SaveAsync(RecordingHud.HandleForProbe, Path.Combine(directory, "shot-record-hud.png"));
            RecordingHud.Hide();
            await SaveCameraAsync(directory);

            AudioHud.ShowPending();
            await Task.Delay(800);
            rects.Add("audio-pending " + RectOf(AudioHud.HandleForProbe));
            await WindowShot.SaveAsync(AudioHud.HandleForProbe, Path.Combine(directory, "shot-audio-pending.png"));
            AudioHud.MarkStarted();
            await Task.Delay(500);
            rects.Add("audio-recording " + RectOf(AudioHud.HandleForProbe));
            await WindowShot.SaveAsync(AudioHud.HandleForProbe, Path.Combine(directory, "shot-audio-recording.png"));
            AudioHud.Hide();
            AudioHud.Show();
            await Task.Delay(500);
            rects.Add("audio-hint " + RectOf(AudioHud.HandleForProbe));
            await WindowShot.SaveAsync(AudioHud.HandleForProbe, Path.Combine(directory, "shot-audio-hint.png"));
            // 开录那条提示在录音条下面，悬停展开往上长：重叠那一行上最上面的应该是提示
            if (SettingsService.Current.NoticePosition != "top")
            {
                NoticeHost.Show("正在录音", "托盘「停止录音」结束", NoticeTone.Normal);
                await Task.Delay(900);
                NoticeHost.ExpandForProbe();
                await Task.Delay(700);
                rects.Add("notice-expanded " + RectOf(NoticeHost.HandleForProbe));
                Windows.Win32.PInvoke.GetWindowRect((Windows.Win32.Foundation.HWND)NoticeHost.HandleForProbe, out var card);
                Windows.Win32.PInvoke.GetWindowRect((Windows.Win32.Foundation.HWND)AudioHud.HandleForProbe, out var bar);
                if (card.top < bar.bottom)
                {
                    var point = new System.Drawing.Point((card.left + card.right) / 2, (card.top + bar.bottom) / 2);
                    var hit = Windows.Win32.PInvoke.GetAncestor(Windows.Win32.PInvoke.WindowFromPoint(point),
                        Windows.Win32.UI.WindowsAndMessaging.GET_ANCESTOR_FLAGS.GA_ROOT);
                    rects.Add($"overlap top={(hit == (Windows.Win32.Foundation.HWND)NoticeHost.HandleForProbe ? "notice" : hit == (Windows.Win32.Foundation.HWND)AudioHud.HandleForProbe ? "audio-bar" : "other")}");
                }
                else
                {
                    rects.Add("overlap none");
                }

                NoticeHost.HideNow();
            }

            AudioHud.Hide();
            await File.WriteAllLinesAsync(Path.Combine(directory, "hud-rects.txt"), rects);

            // PLAN-v32：App 快捷键的面板（假的菜单：三组、一个子菜单、一项带「…」），按着修饰键弹出来那样不激活；浅、深各一张
            if (Wanted("appshortcuts"))
            {
                var menu = new List<MenuShortcut>();
                void Add(string top, string title, string keys, params string[] path)
                    => menu.Add(new MenuShortcut(top, path, title, keys, new[] { top switch { "文件" => 0, "编辑" => 1, _ => 2 }, menu.Count }) { Source = MenuSource.Classic, CommandId = (uint)(100 + menu.Count) });
                Add("文件", "新建", "Ctrl+N");
                Add("文件", "打开", "Ctrl+O");
                Add("文件", "保存", "Ctrl+S");
                Add("文件", "另存为", "Ctrl+Shift+S");
                Add("文件", "打印", "Ctrl+P");
                Add("编辑", "撤销", "Ctrl+Z");
                Add("编辑", "重做", "Ctrl+Y");
                Add("编辑", "剪切", "Ctrl+X");
                Add("编辑", "复制", "Ctrl+C");
                Add("编辑", "粘贴", "Ctrl+V");
                Add("编辑", "查找", "Ctrl+F");
                Add("编辑", "替换", "Ctrl+H");
                Add("编辑", "转到大写", "Ctrl+Shift+U", "转换");
                Add("编辑", "转到小写", "Ctrl+U", "转换");
                Add("视图", "放大", "Ctrl+Plus");
                Add("视图", "缩小", "Ctrl+Minus");
                Add("视图", "全屏", "F11");
                var result = new MenuReader.Result(new MenuReading(menu), "记事本", null, null);
                var panelTheme = SettingsService.Current.Theme;
                foreach (var dark in new[] { false, true })
                {
                    SettingsService.Current.Theme = dark ? "dark" : "light";
                    var panel = new AppShortcutsWindow(_ => { }, () => { });
                    panel.ShowPanel(result, IntPtr.Zero, "Ctrl", staying: false, openedByKey: false);
                    await Task.Delay(1200);
                    await WindowShot.SaveAsync(WinRT.Interop.WindowNative.GetWindowHandle(panel),
                        Path.Combine(directory, $"appshortcuts-{(dark ? "dark" : "light")}.png"));
                    panel.HidePanel(restoreForeground: false);
                    panel.Close();
                }

                SettingsService.Current.Theme = panelTheme;
            }

            await ShootSwitcherAsync(directory);

            // PLAN-v10 §5：主界面（快捷键那条路：鼠标所在屏的上方正中；浅 / 深跟着外观设置，高对比度和贴任务栏的位置靠手测）。
            // 0.1.1 功能图标：浅、深各一张（主界面每次打开按当时的外观设置取色）。
            var theme = SettingsService.Current.Theme;
            foreach (var dark in new[] { false, true })
            {
                SettingsService.Current.Theme = dark ? "dark" : "light";
                HomePanel.ShowAtCursor();
                await Task.Delay(900);
                await WindowShot.SaveAsync(
                    HomePanel.HandleForProbe, Path.Combine(directory, $"home-{(dark ? "dark" : "light")}.png"));
                HomePanel.Hide(restoreForeground: false);
                await Task.Delay(300);
            }

            SettingsService.Current.Theme = theme;

            // PLAN-v20 M1：主界面开着时钉图的状态变了，那两格当场跟着换（不用关了再开）。钉图窗口一出来会拿前台、把主界面收掉，
            // 所以先钉、再开主界面，然后在它开着时「隐藏全部钉图」「关闭全部钉图」（这两样不抢前台），各拍一张
            if (Paths.IsTestProfile)
            {
                var device = Microsoft.Graphics.Canvas.CanvasDevice.GetSharedDevice();
                using var target = new Microsoft.Graphics.Canvas.CanvasRenderTarget(device, 160, 100, 96);
                using (var ds = target.CreateDrawingSession())
                {
                    ds.Clear(Microsoft.UI.Colors.SteelBlue);
                }

                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await target.SaveAsync(stream, Microsoft.Graphics.Canvas.CanvasBitmapFileFormat.Png);
                var bytes = new byte[stream.Size];
                using (var reader = new Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0)))
                {
                    await reader.LoadAsync((uint)stream.Size);
                    reader.ReadBytes(bytes);
                }

                PinHost.Show(bytes, new PixelBounds(40, 40, 200, 140));
                await Task.Delay(600);
                HomePanel.ShowAtCursor();
                await Task.Delay(900);
                await WindowShot.SaveAsync(HomePanel.HandleForProbe, Path.Combine(directory, "home-pins-1-shown.png"));
                PinHost.ToggleHidden();
                await Task.Delay(700);
                await WindowShot.SaveAsync(HomePanel.HandleForProbe, Path.Combine(directory, "home-pins-2-hidden.png"));
                PinHost.CloseAll();
                await Task.Delay(700);
                await WindowShot.SaveAsync(HomePanel.HandleForProbe, Path.Combine(directory, "home-pins-3-closed.png"));
                Log.Info($"ui-snapshots home-pins-live pins={PinHost.Count} home-open={HomePanel.HandleForProbe != IntPtr.Zero}");
                HomePanel.Hide(restoreForeground: false);
                await Task.Delay(300);
            }

            // 托盘菜单换成了系统的 Win32 菜单（2026-10-27）：TrackPopupMenuEx 一直占着界面线程等到菜单收起，
            // 这里截不了；深浅色两张靠手测截（HANDTEST 367）。
            Log.Info("snapshot.tray-menu skipped (system menu)");

            if (ScreenshotSession.StartSynthetic() is { } overlay)
            {
                await Task.Delay(900);
                // 选区是主屏中间 0.3–0.7 × 0.25–0.6；工具栏和样式托盘在选区下面。
                var width = overlay.ScreenBounds.Width;
                var height = overlay.ScreenBounds.Height;
                var below = (int)(160 * overlay.Screen.Scale);
                var crop = new PixelBounds(
                    (int)(width * 0.3) - 40, (int)(height * 0.25) - 40, (int)(width * 0.7) + 40, (int)(height * 0.6) + below);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-toolbar.png"), crop);
                // REVIEW G6：放大镜（15 × 15、白环、网格、十字带）和下面那张信息卡
                if (Wanted("shot-magnifier"))
                {
                    overlay.ProbeMagnifier(new KittyTools.Core.PointD(width * 0.62, height * 0.3));
                    await Task.Delay(400);
                    await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-magnifier.png"), crop);
                    overlay.ProbeMagnifier(null);
                    await Task.Delay(200);
                }

                // PLAN-v9 第 5b 批：十种标注、选中弯箭头（托盘 8 色 + 三档）、再选中实心椭圆（托盘多一段空心 / 实心）
                overlay.ShowProbeAnnotations(KittyTools.Core.AnnotationKind.Arrow);
                await Task.Delay(500);
                await WindowShot.SaveAsync(
                    overlay.Handle, Path.Combine(directory, "shot-annotations.png"),
                    crop with { Top = 0 });
                overlay.ShowProbeAnnotations(KittyTools.Core.AnnotationKind.Ellipse);
                await Task.Delay(500);
                await WindowShot.SaveAsync(
                    overlay.Handle, Path.Combine(directory, "shot-annotations-tray.png"),
                    crop with { Left = Math.Max(0, crop.Left - (int)(120 * overlay.Screen.Scale)) });
                // PLAN-v18 第 1 批：选中文字（托盘 A− 字号 A+）、选中序号（四个角的手柄、托盘「− n +」）、选中打码（托盘模糊在前、「自动」）
                foreach (var (kind, name) in new[]
                         {
                             (KittyTools.Core.AnnotationKind.Text, "shot-tray-text"),
                             (KittyTools.Core.AnnotationKind.Counter, "shot-tray-counter"),
                             (KittyTools.Core.AnnotationKind.Mosaic, "shot-tray-mosaic"),
                         })
                {
                    overlay.ShowProbeAnnotations(kind);
                    await Task.Delay(500);
                    await WindowShot.SaveAsync(
                        overlay.Handle, Path.Combine(directory, name + ".png"),
                        crop with { Left = Math.Max(0, crop.Left - (int)(120 * overlay.Screen.Scale)) });
                }

                // PLAN-v18 第 2 批：翻完挂的译文窄栏（看原文、拷贝、✕）、列着两段放不下的译文卡片（工具栏在选区下面，卡片挂上面）
                foreach (var (leftovers, name) in new[] { (false, "shot-translate-bar"), (true, "shot-translate-card") })
                {
                    if (!Wanted(name))
                    {
                        continue;
                    }

                    overlay.ShowProbeTranslationCard(leftovers);
                    await Task.Delay(600);
                    await WindowShot.SaveAsync(
                        overlay.Handle, Path.Combine(directory, name + ".png"),
                        crop with { Top = Math.Max(0, crop.Top - (int)(260 * overlay.Screen.Scale)) });
                }

                overlay.CloseProbeTranslationCard();
                // PLAN-v18 S3：工具栏右键「改…的快捷键」之后等新键（钉图那颗钮亮粉底、顶部提示）
                if (Wanted("shot-rebind"))
                {
                    overlay.ShowProbeRebind("pin");
                    await Task.Delay(500);
                    await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-rebind.png"), crop with { Top = 0 });
                    overlay.ShowProbeRebind(null);
                }

                // 裁剪（PLAN-v11 F11）：开着裁剪、拖着一个框（框外压暗、虚线框、工具栏「裁剪」亮着）
                overlay.ShowProbeCrop();
                await Task.Delay(500);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-crop.png"), crop with { Top = 0 });
                overlay.ShowProbeCrop(off: true);
                // 导出走同一个 AnnotationRenderer.Draw（按像素）：和屏幕上的那张对着看
                if (await overlay.ExportPngAsync() is { } exported)
                {
                    await File.WriteAllBytesAsync(Path.Combine(directory, "shot-annotations-export.png"), exported);
                }

                // PLAN-v11 M4：截图历史存的原图（马赛克打进去、别的标注不画），和导出那张对着看马赛克那块
                var historyRect = ScreenshotOutput.SelectionPixels(overlay.Screen, overlay.ProbeSelection);
                if (await ImageCodec.BgraToPngAsync(
                        historyRect.Width, historyRect.Height, overlay.OriginalForHistory(historyRect)) is { } historyPng)
                {
                    await File.WriteAllBytesAsync(Path.Combine(directory, "shot-history-original.png"), historyPng);
                }

                // PLAN-v50：不透明、涂黑、▾ 菜单、拖开、在图上选字
                await RenderShotOverlayAsync(overlay, crop, directory);

                // 第 5d 批：文字三种样式 × 三档（只截选区）；再依次在无底小号、描边中号、底色大号那条上打开输入框，和收下后的那张逐像素对着看
                var texts = crop with { Top = (int)(height * 0.25) - 20, Bottom = (int)(height * 0.6) + 20 };
                overlay.ShowProbeTexts(null);
                await Task.Delay(500);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-text.png"), texts);
                for (var option = 0; option < 3; option++)
                {
                    overlay.ShowProbeTexts(option * 4);
                    await Task.Delay(500);
                    await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, $"shot-text-editing-{option}.png"), texts);
                }

                // 第 5e 批：底块停在矩形上 + 比例锁 16:9 + 宽度输入框；再切到录屏看录制条（选区上方留出尺寸胶囊）
                var chrome = crop with
                {
                    Top = Math.Max(0, (int)(height * 0.25) - (int)(60 * overlay.Screen.Scale)),
                    Bottom = Math.Min(height, crop.Bottom + (int)(120 * overlay.Screen.Scale)),
                };
                overlay.ShowProbeChrome(0);
                await Task.Delay(600);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-toolbar-chrome.png"), chrome);
                overlay.ShowProbeChrome(1);
                await Task.Delay(600);
                await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, "shot-record-bar.png"), chrome);
                ScreenshotSession.FinishCurrent();
                await RenderShotIdleAsync(directory);
            }

            // 角落缩略图：拿刚出的设置窗那张当截图内容（图里只有我们自己的界面）；落地后一张、悬停一张。
            var sample = Path.Combine(directory, "settings-light.png");
            if (File.Exists(sample))
            {
                ScreenshotCard.Show(await File.ReadAllBytesAsync(sample), new PixelBounds(200, 200, 1184, 881), "saved");
                await Task.Delay(1200);
                await WindowShot.SaveAsync(ScreenshotCard.HandleForProbe, Path.Combine(directory, "shot-card.png"));
                ScreenshotCard.HoverForProbe();
                await Task.Delay(400);
                await WindowShot.SaveAsync(ScreenshotCard.HandleForProbe, Path.Combine(directory, "shot-card-hover.png"));
                ScreenshotCard.CloseForProbe();
                await RenderShotCardsAsync(await File.ReadAllBytesAsync(sample), directory);

                // PLAN-v42：晾衣绳（截完图放哪的第三档）：同一张图记进截图历史、挂两张，等摆完，抓绳子和夹子那一层分层窗口、
                // 后挂的那张卡（都出现在屏幕顶上），拍完全部取下。图片尺寸读 PNG 头。2026-12-12 核验时这一段先抓出了晾衣绳一收起就崩
                // （ClotheslineCard 同一个元素又设 OpacityTransition 又拿合成器 Visual）
                if (Wanted("shot-clothesline"))
                {
                    var placement = SettingsService.Current.ShotPlacement;
                    SettingsService.Current.ShotPlacement = "clothesline";
                    var bytes = await File.ReadAllBytesAsync(sample);
                    var pixelWidth = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
                    var pixelHeight = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
                    foreach (var offset in new[] { 0, 160 })
                    {
                        var png = bytes.ToArray();
                        var frame = new PixelBounds(200 + offset, 200, 200 + offset + pixelWidth, 200 + pixelHeight);
                        _ = ShotHistory.RecordAsync(png, pixelWidth, pixelHeight, 1, ShotKind.Shot, frame: frame);
                        Log.Info($"ui-snapshots clothesline peg={Clothesline.Peg(png, frame)}");
                        await Task.Delay(1600);
                    }

                    // 挂上来停 ClotheslineLayout.PegHoldMs（2.5 秒）就收起（指针不在上面）：摆完、还没收的时候拍
                    await WindowShot.SaveAsync(ClotheslineLayer.HandleForProbe, Path.Combine(directory, "shot-clothesline-layer.png"));
                    if (Clothesline.CardHandlesForProbe.LastOrDefault() is var card && card != IntPtr.Zero)
                    {
                        await WindowShot.SaveAsync(card, Path.Combine(directory, "shot-clothesline-card.png"));
                    }

                    Log.Info($"ui-snapshots clothesline pegged={Clothesline.PeggedShots().Count} cards={Clothesline.CardHandlesForProbe.Count}");
                    Clothesline.Stop();
                    SettingsService.Current.ShotPlacement = placement;
                }
            }
        }
        catch (Exception ex)
        {
            Failed($"wgc-set failed", ex);
        }
        finally
        {
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", null);
        }
    }

    /// <summary>
    /// PLAN-v9-clipboard 6b 的验收（KITTY_CLIP_PERF=1，只在自检档）：5000 条历史，在第 4000 条附近按 ↓，每一下从选中到布局更新完的耗时。
    /// 屏外排版，不弹面板；这 5000 条留在自检档的库里，跑完删掉那个数据目录。
    /// </summary>
    private static async Task MeasureClipboardAsync(Grid root)
    {
        if (!Paths.IsTestProfile || ClipboardService.Instance?.Store is not { } store)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var clips = new List<(string Text, bool Favorite, DateTimeOffset? CopiedAt)>();
        for (var index = 0; index < 5000; index++)
        {
            clips.Add((string.Concat("R33 样本 ", index.ToString(), "：一段普通剪贴板文本。"), false, now.AddSeconds(-index * 40)));
        }

        store.AdoptTextClips(clips);
        var panel = new ClipboardPanel { Width = 720, Height = 520 };
        root.Children.Add(panel);
        panel.OnShown();
        await Task.Delay(500);
        var result = panel.MeasureSelection(150);
        Log.Info($"clip.scroll median={result.Median:F2}ms p95={result.P95:F2}ms n={result.Count} items={store.Count}");
        panel.OnHidden();
        root.Children.Remove(panel);
    }

    /// <summary>
    /// PLAN-v26 第 4 批的截图要的：一张横图、一张手机截图那么窄长的图（图片行），一条带关键词和填空的片段、一条撞前缀的。
    /// 只在自检档、只塞一次（已经有图就不塞）。
    /// </summary>
    private static async Task SeedSampleExtrasAsync()
    {
        if (!Paths.IsTestProfile || ClipboardService.Instance?.Store is not { } store)
        {
            return;
        }

        if (!store.Items.Any(item => item.Kind == ClipKind.Image))
        {
            foreach (var (width, height) in new[] { (1600, 800), (585, 1266) })
            {
                await store.RecordImageAsync(await SamplePngAsync(width, height), width, height, null, "截图");
            }
        }

        if (!store.Items.Any(item => item.Keyword == ClipboardPanel.ProbeKeyword))
        {
            store.AddSnippet("你好 {input:称呼}，{date+1d:M月d日} 下午三点在 {input:地点} 见。{cursor}", "约见", ClipboardPanel.ProbeKeyword);
            store.AddSnippet("Kitty Tools\n上海市浦东新区", "地址", ";meetup");
        }
    }

    /// <summary>一张渐变 + 横条的 PNG（只用来看图片行怎么裁）。</summary>
    private static async Task<byte[]> SamplePngAsync(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width + x) * 4;
                var band = y * 12 / height % 2 == 0;
                pixels[index] = (byte)(band ? 230 : 120 + 100 * x / width);
                pixels[index + 1] = (byte)(80 + 150 * y / height);
                pixels[index + 2] = (byte)(band ? 90 : 255 - 120 * x / width);
                pixels[index + 3] = 255;
            }
        }

        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)width, (uint)height, 96, 96, pixels);
        await encoder.FlushAsync();
        var bytes = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        return bytes;
    }

    /// <summary>
    /// 自检的那套数据里剪贴板是空的时候塞几条假文本，底栏和透镜才有东西可看。
    /// 只在自检档（Debug / KITTY_PROBE_PROFILE）、而且一条都没有时才塞，不碰真实历史。
    /// </summary>
    internal static void SeedSampleClips()
    {
        if (!Paths.IsTestProfile || ClipboardService.Instance?.Store is not { Count: 0 } store)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        store.AdoptTextClips(new List<(string Text, bool Favorite, DateTimeOffset? CopiedAt)>
        {
            ("会议改到周四下午三点，地点不变", false, now.AddMinutes(-2)),
            ("https://github.com/microsoft/WindowsAppSDK", false, now.AddMinutes(-9)),
            ("dotnet publish -c Release -r win-x64", true, now.AddMinutes(-31)),
            ("#FF2D55", false, now.AddHours(-3)),
            ("Kitty Tools 0.7.0 界面对齐 mac", false, now.AddHours(-26)),
            ("SELECT id, text FROM clips ORDER BY copied_at DESC LIMIT 20;", false, now.AddHours(-30)),
            ("{\"name\": \"kitty\", \"version\": \"0.2.0\", \"features\": [\"clipboard\", \"screenshot\"]}", false, now.AddDays(-3)),
            ("周报：本周完成剪贴板对齐 mac 的数据底子和列表重写，下周做透镜和键盘。\n风险：Release 构建的 AOT 警告要一直保持为零。", true, now.AddDays(-3).AddHours(-1)),
            ("rgba(52, 199, 89, 0.6)", false, now.AddDays(-4)),
            ("git log --oneline -20 | cat", false, now.AddDays(-5)),
            ("// 透镜的代码样例\nfunction lensHeight(kind) {\n  if (kind === \"json\") return 128; // 最高\n  return 90;\n}", false, now.AddDays(-5).AddHours(-2)),
            ("https://learn.microsoft.com/windows/apps/winui/winui3/", false, now.AddDays(-6)),
        });
        Log.Info("ui-snapshots seeded sample clips");
    }

    /// <summary>
    /// KITTY_SNAPSHOT_ONLY=clip-,settings：只出文件名以这些前缀开头的图（同 mac 的 TEST_RUNNER_KITTY_SNAPSHOT_ONLY），
    /// 只改了一族界面时省时间。没设就全出。
    /// </summary>
    private static bool Wanted(string name)
        => Environment.GetEnvironmentVariable("KITTY_SNAPSHOT_ONLY") is not { Length: > 0 } only ||
           only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
               .Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 0.1.1 功能图标（HANDTEST 800）：用到的 18 个图标放在 20 / 32 的色块里，按 1、1.5、2 倍各排两行（9 个一行），
    /// 看边缘和居中。这台机器只有一块 100% 的屏，150% / 200% 靠放大变换近似（矢量照样按最终尺寸栅格化）。
    /// </summary>
    private static FrameworkElement IconScaleView()
    {
        string[] icons =
        {
            FeatureIcons.General, FeatureIcons.Clipboard, FeatureIcons.Launcher, FeatureIcons.Translate,
            FeatureIcons.Screenshot, FeatureIcons.Record, FeatureIcons.Hotkeys, FeatureIcons.About, FeatureIcons.Home,
            FeatureIcons.TranslateSelection, FeatureIcons.TranslateInput, FeatureIcons.TranslateReplace,
            FeatureIcons.TranslateScreenshot, FeatureIcons.ScreenshotLast, FeatureIcons.ScreenshotText,
            FeatureIcons.ScreenshotHistory, FeatureIcons.RecordAudio, FeatureIcons.Pin,
        };
        var canvas = new Canvas();
        var y = 8.0;
        foreach (var scale in new[] { 1.0, 1.5, 2.0 })
        {
            foreach (var size in new[] { 20.0, 32.0 })
            {
                for (var row = 0; row < 2; row++)
                {
                    for (var column = 0; column < 9; column++)
                    {
                        var tile = KindTile.Create("capture", icons[row * 9 + column], size);
                        tile.RenderTransform = new ScaleTransform { ScaleX = scale, ScaleY = scale };
                        Canvas.SetLeft(tile, 8 + column * (size * scale + 8));
                        Canvas.SetTop(tile, y);
                        canvas.Children.Add(tile);
                    }

                    y += size * scale + 6;
                }
            }
        }

        return canvas;
    }

    /// <summary>
    /// PLAN-v27 W-2：用到的全部 Segoe 图标码点排成一张（152 个，带十六进制号）。Win11 上是 Segoe Fluent Icons，Win10 上 WinUI 退到 Segoe MDL2 Assets，
    /// 缺的字形是空白——Win10 虚拟机、Win11 各出一张对着看（2026-11-26 对过微软的 MDL2 图标表：这些码点 2019 年起都在，最低 2004 应该一个不缺）。
    /// ponytail: 码点是写方案时 grep 出来的表，新加的图标不会自己进来；加了新码点顺手补一个。
    /// </summary>
    private static FrameworkElement GlyphSheetView()
    {
        const string codes =
            "E700 E706 E708 E70B E70D E70E E70F E710 E711 E712 E713 E718 E71A E71B E71C E71D E71F E720 E721 E722 E72A E72C E72D E72E E734 E735 E736 E738 " +
            "E739 E73A E73E E73F E740 E74A E74B E74D E74E E74F E751 E753 E756 E75C E765 E767 E768 E769 E76B E76C E76E E774 E77A E77B E77F E783 E785 E790 " +
            "E792 E7A6 E7A7 E7A8 E7AC E7B8 E7BA E7C3 E7C8 E7C9 E7E6 E7E8 E7F4 E7FB E7FD E80A E80F E81C E81E E823 E82D E838 E840 E841 E890 E892 E893 E894 " +
            "E895 E896 E898 E8A3 E8A5 E8A7 E8AB E8AC E8AD E8B5 E8B7 E8B9 E8BD E8C1 E8C6 E8C7 E8C8 E8CB E8CE E8D2 E8D3 E8D7 E8D9 E8DE E8E4 E8E7 E8E8 E8EF " +
            "E8F4 E8FD E90A E90D E921 E923 E924 E92E E943 E946 E94E E962 E968 E97E E993 E994 E995 E9D5 EA0C EA18 EA39 EA3A EA86 EA8F EB9F EC32 EC4F EC54 " +
            "EC61 EC8F ECC9 ECE4 ED1A EDA2 EDE1 EF3C F012 F0E2 F463 F714";
        var grid = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            ItemWidth = 60,
            ItemHeight = 46,
            MaximumRowsOrColumns = 12,
            Margin = new Thickness(0, 8, 0, 0),
        };
        foreach (var code in codes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var cell = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            cell.Children.Add(new FontIcon { Glyph = ((char)Convert.ToInt32(code, 16)).ToString(), FontSize = 20, Foreground = Theme.PrimaryText() });
            cell.Children.Add(new TextBlock { Text = code, FontSize = 10, Foreground = Theme.SecondaryText(), HorizontalAlignment = HorizontalAlignment.Center });
            grid.Children.Add(cell);
        }

        return grid;
    }

    private static async Task SafeRenderAsync(
        Grid root, Func<FrameworkElement> create, string name, bool dark, string directory)
    {
        if (!Wanted(name))
        {
            return;
        }

        try
        {
            await RenderAsync(root, create(), name, dark, directory);
        }
        catch (Exception ex)
        {
            Failed($"{name} dark={dark} failed", ex);
            root.Children.Clear();
            // 第一次建 ClipboardPanel 偶尔会在设置窗关闭时撞一个 COMException；等半秒再试一次。
            await Task.Delay(400);
            try
            {
                await RenderAsync(root, create(), name, dark, directory);
            }
            catch (Exception retry)
            {
                Failed($"{name} dark={dark} retry-failed", retry);
                root.Children.Clear();
            }
        }
    }

    private static async Task SafeRenderShotHistoryAsync(bool dark, string directory)
    {
        if (!Wanted("shot-history"))
        {
            return;
        }

        try
        {
            await RenderEmptyShotHistoryAsync(dark, directory);
            if (Paths.IsTestProfile && ShotHistory.Instance is { Items.Count: 0 })
            {
                // 一条没有封面的录音：卡片画种类符号，顶上是「今天」分组标题。
                await ShotHistory.RecordFileAsync(Path.Combine(Path.GetTempPath(), "kitty-probe.m4a"), ShotKind.Audio);
                await Task.Delay(300);
            }

            if (ShotHistoryWindow.OpenForProbe() is { } window)
            {
                await RenderWindowAsync(window, "shot-history", dark, directory);
                window.Close();
            }
        }
        catch (Exception ex)
        {
            Failed($"shot-history dark={dark} failed", ex);
        }
    }

    /// <summary>翻译浮窗：空状态、生成中两张卡、完成 + 配置错误、截断、历史、历史的 Ctrl+K 菜单。</summary>
    private static async Task SafeRenderTranslateAsync(bool dark, string directory)
    {
        if (!Wanted("translate"))
        {
            return;
        }

        SeedTranslationHistory();
        TranslateWindow? window = null;
        try
        {
            window = new TranslateWindow();
            // 第一次露出时窗口还在按光标那块屏的缩放摆，等它在 (8, 8) 定下宽再拍。
            window.ShowProbe("translate-empty");
            await Task.Delay(600);
            var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
            foreach (var state in new[]
                     {
                         "translate-empty", "translate-running", "translate-done", "translate-truncated", "translate-word", "translate-explain",
                         "translate-collapsed", "translate-history", "translate-history-menu",
                     })
            {
                if (!Wanted(state))
                {
                    continue;
                }

                try
                {
                    window.ShowProbe(state);
                    // 生成中的彗星、骨架扫光转起来再拍。
                    await Task.Delay(state == "translate-running" ? 900 : 300);
                    await RenderWindowAsync(window, state, dark, directory);
                    // 彗星边框、骨架扫光是合成层的，RenderTargetBitmap 画不出来；WGC 只抓这一扇窗口再出一张（真窗口的样子和高）。
                    await WindowShot.SaveAsync(handle, Path.Combine(directory, $"{state}-{(dark ? "dark" : "light")}-window.png"));
                    if (state == "translate-running" && Environment.GetEnvironmentVariable("KITTY_COMET_FRAMES") == "1")
                    {
                        // 逐帧量光头位置（原始像素），同时用录屏那条路录一段 mp4 给人看；都只抓这一扇窗口。
                        if (Environment.GetEnvironmentVariable("KITTY_COMET_RECORD") is { Length: > 0 } seconds &&
                            double.TryParse(seconds, out var length))
                        {
                            var video = WgcRecorder.StartWindow(
                                handle, 60, Path.Combine(directory, $"comet-{(dark ? "dark" : "light")}-video"),
                                false, false, out var recordError, out _);
                            await WindowShot.RecordRawAsync(handle, Path.Combine(directory, $"comet-{(dark ? "dark" : "light")}-raw"), length);
                            Log.Info($"ui-snapshots comet video={video?.Stop()} error={recordError}");
                            video?.Dispose();
                        }

                        for (var frame = 0; frame < 8; frame++)
                        {
                            await Task.Delay(300);
                            await WindowShot.SaveAsync(handle, Path.Combine(directory, $"comet-{(dark ? "dark" : "light")}-{frame}.png"));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Failed($"{state} dark={dark} failed", ex);
                }
            }
        }
        catch (Exception ex)
        {
            Failed($"translate dark={dark} failed", ex);
        }
        finally
        {
            window?.Hide(restoreForeground: false);
        }
    }

    /// <summary>
    /// 自检档里只有默认的智谱时补几个服务，好看出服务行的各种状态（HANDTEST 577）：谷歌、微软（没 key：Edge 接口，标「免费」）、
    /// DeepSeek（填了模型）、Kimi（没填模型：橙字）、百度（关着、缺密钥：灰字）。
    /// </summary>
    private static void SeedTranslateServices()
    {
        if (!Paths.IsTestProfile || TranslateServiceStore.Instance is not { } store || store.Services.Count > 1)
        {
            return;
        }

        // 设置里「添加服务」加回来的内置服务直接是开着的，这里照着开。
        store.AddBuiltin(TranslateKinds.Google).Enabled = true;
        store.AddBuiltin(TranslateKinds.Microsoft).Enabled = true;
        var deepseek = store.AddAi(TranslatePresets.Ai.First(preset => preset.Name == "DeepSeek"));
        deepseek.Model = "deepseek-chat";
        deepseek.Enabled = true;
        store.AddAi(TranslatePresets.Ai.First(preset => preset.Name == "Kimi")).Enabled = true;
        store.AddBuiltin(TranslateKinds.Baidu).Enabled = false;
        store.Save();
    }

    /// <summary>自检档里没有翻译历史时塞几条：今天两条（一条收藏）、昨天一条、前几天一条收藏。</summary>
    private static void SeedTranslationHistory()
    {
        if (!Paths.IsTestProfile || TranslationHistory.Instance is not { } history || history.Counts().Total > 0)
        {
            return;
        }

        var now = DateTimeOffset.Now;
        history.InsertForProbe("serendipity", "zh-Hans", "意外发现珍宝的运气；机缘巧合", "智谱 GLM（免费）", now.AddDays(-4), true);
        history.InsertForProbe("It was the best of times, it was the worst of times.", "zh-Hans", "那是最好的时代，也是最坏的时代。", "DeepSeek", now.AddDays(-1), false);
        history.InsertForProbe("Hello, world", "zh-Hans", "你好，世界", "谷歌翻译", now.AddMinutes(-40), false);
        history.InsertForProbe("The quick brown fox jumps over the lazy dog.", "zh-Hans", "敏捷的棕色狐狸跳过了那只懒狗。", "智谱 GLM（免费）", now.AddMinutes(-5), true);
    }

    private static async Task SafeRenderSettingsAsync(bool dark, string directory)
    {
        // 设置窗的图都以 settings 开头：KITTY_SNAPSHOT_ONLY 里有一个前缀是它的（或者比它还短）才开设置窗
        if (Environment.GetEnvironmentVariable("KITTY_SNAPSHOT_ONLY") is { Length: > 0 } only &&
            !only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(prefix => prefix.StartsWith("settings", StringComparison.OrdinalIgnoreCase) || "settings".StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        SettingsWindow? settings = null;
        try
        {
            // 建完马上拍、马上滚：一次建全、切走的页不留
            SettingsWindow.BuildsAtOnce = true;
            settings = new SettingsWindow();
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 720));
            settings.ShowPage(welcome: false, "general");
            await RenderWindowAsync(settings, "settings", dark, directory);
            // 通用页整页（HANDTEST 576：「功能」每行的家族色块、单独的「数据」一节），一屏放不下就滚到底再拍一张。
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1500));
            await RenderWindowAsync(settings, "settings-general", dark, directory);
            settings.ScrollToEndForProbe();
            await RenderWindowAsync(settings, "settings-general-end", dark, directory);
            // 2026-11-12 用户反馈：换强调色后通用页「功能」的开关要当场变色（不等重开窗口）。换成橙色拍一张、再换回来。
            if (Wanted("settings-accent"))
            {
                var accent = SettingsService.Current.Accent;
                settings.ShowPage(welcome: false, "general");
                settings.PickAccentForProbe("orange");
                await Task.Delay(300);
                await ShootSettingsWindowAsync(settings, "settings-accent-orange", dark, directory);
                settings.PickAccentForProbe(accent);
            }
            // PLAN-v9-clipboard 6g：设置 › 剪贴板整页（拉长看到排除的应用列表，同 mac settings-clipboard-full）。
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1700));
            settings.ShowPage(welcome: false, "clipboard");
            await RenderWindowAsync(settings, "settings-clipboard", dark, directory);
            await ShootSettingsWindowAsync(settings, "settings-clipboard", dark, directory);
            // PLAN-v29 C1：设置 › 片段（自检档里塞的那条带关键词的片段在「关键词」一组里）
            settings.ShowPage(welcome: false, "snippets");
            await RenderWindowAsync(settings, "settings-snippets", dark, directory);
            // PLAN-v9-translate 8e：设置 › 翻译整页（字号预览卡）、一个 AI 服务的详情子页、快捷键页。
            SeedTranslateServices();
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1900));
            settings.ShowPage(welcome: false, "translate");
            await RenderWindowAsync(settings, "settings-translate", dark, directory);
            // 服务列表在「翻译服务」子页里（PLAN-v53）
            settings.OpenSubpageForProbe("translate", "services");
            await RenderWindowAsync(settings, "settings-translate-services", dark, directory);
            // PLAN-v22 F2 F3：服务行上的「免费」、「添加服务」菜单的「免费」「要填密钥」两节（真窗口，菜单是弹出层）
            if (Wanted("settings-translate-add"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.OpenSubpageForProbe("translate", "services");
                await Task.Delay(600);
                settings.OpenAddServiceMenuForProbe();
                await Task.Delay(1500);
                await WindowShot.SaveAsync(
                    WinRT.Interop.WindowNative.GetWindowHandle(settings),
                    Path.Combine(directory, $"settings-translate-add-{(dark ? "dark" : "light")}-window.png"));
                settings.CloseAddServiceMenuForProbe();
            }

            if (Paths.IsTestProfile && TranslateServiceStore.Instance?.Services.FirstOrDefault(service => service.Model == "deepseek-chat") is { } ai)
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1100));
                settings.ShowPage(welcome: false, "translate", ai.Id);
                await RenderWindowAsync(settings, "settings-translate-service", dark, directory);
                await ShootSettingsWindowAsync(settings, "settings-translate-service", dark, directory);
            }

            // PLAN-v11 第 7 批：截图页（PLAN-v53 重排成四组，框选的细节在「框选与截取」子页，settings-v28-screenshot-capture）、录制页整页。
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1900));
            settings.ShowPage(welcome: false, "screenshot");
            await RenderWindowAsync(settings, "settings-screenshot", dark, directory);
            // PLAN-v15：「截图拷贝为」那一行在上面一屏里，真窗口的样子拍一张。
            await ShootSettingsWindowAsync(settings, "settings-screenshot", dark, directory);
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1900));
            settings.ShowPage(welcome: false, "record");
            await RenderWindowAsync(settings, "settings-record", dark, directory);

            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1300));
            settings.ShowPage(welcome: false, "hotkeys");
            await RenderWindowAsync(settings, "settings-hotkeys", dark, directory);
            // PLAN-v53：顶上分段的四类各一张
            foreach (var kind in Enum.GetValues<HotKeyKind>())
            {
                var name = "settings-hotkeys-" + kind.ToString().ToLowerInvariant();
                if (Wanted(name))
                {
                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1300));
                    settings.ShowHotKeyKindForProbe(kind);
                    await RenderWindowAsync(settings, name, dark, directory);
                }
            }

            // PLAN-v17：快捷键页「通用」那一类最下面「在这些应用里停用」：空着一张；三行（全部 / 只停两个 / 本机没有的 exe）一张。只在测试档改名单，拍完换回去。
            if (Paths.IsTestProfile && Wanted("settings-hotkeys-block"))
            {
                var saved = SettingsService.Current.HotKeyBlockedApps;
                foreach (var (name, entries) in new[]
                         {
                             ("settings-hotkeys-block-empty", new List<string>()),
                             ("settings-hotkeys-block", new List<string> { "notepad.exe", "Code.exe|clipboard,screenshot", "NotInstalled.exe" }),
                         })
                {
                    SettingsService.Current.HotKeyBlockedApps = entries;
                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                    settings.ShowPage(welcome: false, "hotkeys");
                    settings.ShowHotKeyKindForProbe(HotKeyKind.General);
                    await Task.Delay(400);
                    settings.ScrollToSectionForProbe("在这些应用里停用");
                    await Task.Delay(300);
                    await ShootSettingsWindowAsync(settings, name, dark, directory);
                }

                SettingsService.Current.HotKeyBlockedApps = saved;
            }

            // PLAN-v18 L2 L4：启动器页（命令和网页搜索各一行）、命令和别名（改了 kill → k、cb → g 和 Google 撞了、睡眠关掉）、
            // 网页搜索子页、通用页「功能」一行和它的子页。只在测试档改设置，拍完换回去
            if (Paths.IsTestProfile && Wanted("settings-sub"))
            {
                var aliases = SettingsService.Current.LauncherCommandAliases;
                var off = SettingsService.Current.LauncherCommandsOff;
                SettingsService.Current.LauncherCommandAliases = new Dictionary<string, string> { ["builtin:kill"] = "k", ["builtin:cb"] = "g" };
                SettingsService.Current.LauncherCommandsOff = new List<string> { "system:sleep" };
                // PLAN-v18 L5 / §6：应用页里一条别名（计算器 → jsq）、一个找不到的文件夹、一个隐藏的应用
                var appAliases = SettingsService.Current.LauncherAppAliases;
                var appFolders = SettingsService.Current.LauncherAppFolders;
                var hiddenApps = SettingsService.Current.LauncherHiddenApps;
                SettingsService.Current.LauncherAppAliases = new Dictionary<string, string> { ["aumid:microsoft.windowscalculator_8wekyb3d8bbwe!app"] = "jsq" };
                SettingsService.Current.LauncherAppFolders = new List<string> { @"D:\Tools-not-here" };
                SettingsService.Current.LauncherHiddenApps = new List<string> { @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Example.lnk" };
                // PLAN-v18 第 8 批：脚本命令页里一个找不到的「其他文件夹」
                var scriptFolders = SettingsService.Current.LauncherScriptFolders;
                SettingsService.Current.LauncherScriptFolders = new List<string> { @"D:\Scripts-not-here" };
                foreach (var (name, page, sub) in new[]
                         {
                             ("settings-sub-launcher", "launcher", (string?)null), ("settings-sub-commands", "launcher", "commands"),
                             ("settings-sub-web", "launcher", "web"), ("settings-sub-apps", "launcher", "apps"),
                             ("settings-sub-scripts", "launcher", "scripts"), ("settings-sub-script-guide", "launcher", "script-guide"),
                             ("settings-sub-script-fields", "launcher", "script-guide"),
                             ("settings-sub-general", "general", null),
                             ("settings-sub-features", "general", "features"),
                         })
                {
                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                    if (sub == "apps")
                    {
                        // 应用扫完再开（没扫完是「正在读取应用…」）；只留计算器那一行（别名 jsq），不拍这台电脑上装的别的应用
                        for (var wait = 0; wait < 100 && AppCatalog.Instance is { HasScanned: false }; wait++)
                        {
                            await Task.Delay(100);
                        }
                    }

                    settings.OpenSubpageForProbe(page, sub);
                    await Task.Delay(500);
                    if (sub == "apps")
                    {
                        settings.FilterAppsForProbe("计算器");
                        await Task.Delay(1500);
                    }
                    if (page == "launcher" && sub is null)
                    {
                        settings.ScrollToSectionForProbe("脚本命令");
                        await Task.Delay(300);
                    }

                    if (sub == "scripts")
                    {
                        // 后台读脚本文件夹，读完重画这一页
                        await Task.Delay(800);
                    }

                    if (name == "settings-sub-script-fields")
                    {
                        settings.ScrollToSectionForProbe("开头几行能写什么");
                        await Task.Delay(300);
                    }

                    await ShootSettingsWindowAsync(settings, name, dark, directory);
                }

                settings.OpenSubpageForProbe("general", null);
                SettingsService.Current.LauncherCommandAliases = aliases;
                SettingsService.Current.LauncherCommandsOff = off;
                SettingsService.Current.LauncherAppAliases = appAliases;
                SettingsService.Current.LauncherAppFolders = appFolders;
                SettingsService.Current.LauncherHiddenApps = hiddenApps;
                SettingsService.Current.LauncherScriptFolders = scriptFolders;
            }

            // PLAN-v20 K1 K2：通用 › 功能 下面的插件卡片（没添加）；添加之后侧栏「插件」一组和保持唤醒页（没开 / 开着 30 分钟、定时开着），拍完移除、停掉
            if (Paths.IsTestProfile && Wanted("settings-sub"))
            {
                var features = SettingsService.Current.Features is { } map ? new Dictionary<string, bool>(map) : null;
                var schedule = SettingsService.Current.KeepAwakeSchedule;
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.OpenSubpageForProbe("general", "features");
                await Task.Delay(400);
                settings.ScrollToSectionForProbe("插件");
                await Task.Delay(300);
                await ShootSettingsWindowAsync(settings, "settings-sub-plugins", dark, directory);
                Features.Set(Feature.KeepAwake, true);
                SettingsService.Current.KeepAwakeSchedule = new KittyTools.Core.KeepAwakeSchedule { IsOn = true }.Encode();
                SettingsService.Save();
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 980));
                settings.ShowPage(welcome: false, "keepAwake");
                settings.RebuildForProbe();
                await Task.Delay(500);
                await ShootSettingsWindowAsync(settings, "settings-sub-keepawake", dark, directory);
                // 自动停（PLAN-v56）只在内存里关掉一会儿：电量低、锁着屏的机器上不然开不了
                var (stopOnLock, stopOnBattery) = (SettingsService.Current.KeepAwakeStopOnLock, SettingsService.Current.KeepAwakeStopOnLowBattery);
                SettingsService.Current.KeepAwakeStopOnLock = SettingsService.Current.KeepAwakeStopOnLowBattery = false;
                KeepAwakeHost.Begin(DateTime.UtcNow.AddMinutes(30), "30 分钟");
                await Task.Delay(400);
                await ShootSettingsWindowAsync(settings, "settings-sub-keepawake-on", dark, directory);
                Log.Info($"ui-snapshots keep-awake active={KeepAwakeHost.IsActive} status={KeepAwakeHost.Status()}");
                KeepAwakeHost.End();
                (SettingsService.Current.KeepAwakeStopOnLock, SettingsService.Current.KeepAwakeStopOnLowBattery) = (stopOnLock, stopOnBattery);
                SettingsService.Current.Features = features;
                SettingsService.Current.KeepAwakeSchedule = schedule;
                SettingsService.Save();
                settings.ShowPage(welcome: false, "general");
            }

            // PLAN-v20 L2：启动器 Ctrl+K「改别名…」落到 命令和别名 的那一行（描强调色、光标在别名框里）
            if (Paths.IsTestProfile && Wanted("settings-sub"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "launcher");
                settings.FocusCommand("system:sleep");
                await Task.Delay(600);
                await ShootSettingsWindowAsync(settings, "settings-sub-command-focus", dark, directory);
                settings.OpenSubpageForProbe("launcher", null);
            }

            // PLAN-v18 S3：快捷键页「截图时」两组（改过一个键：钉图 Alt+P；清掉一个：录屏），拍完换回去
            if (Paths.IsTestProfile && Wanted("settings-hotkeys-shot"))
            {
                var saved = SettingsService.Current.ScreenshotKeys;
                SettingsService.Current.ScreenshotKeys = new Dictionary<string, string> { ["pin"] = "Alt+P", ["record"] = string.Empty };
                foreach (var (name, section) in new[] { ("settings-hotkeys-shot-tools", "截图时：标注工具"), ("settings-hotkeys-shot-others", "截图时：出图和操作") })
                {
                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                    settings.ShowPage(welcome: false, "hotkeys");
                    settings.ShowHotKeyKindForProbe(HotKeyKind.Capture);
                    await Task.Delay(400);
                    settings.ScrollToSectionForProbe(section);
                    await Task.Delay(300);
                    await ShootSettingsWindowAsync(settings, name, dark, directory);
                }

                SettingsService.Current.ScreenshotKeys = saved;
            }

            // PLAN-v25：设置 › 启动器「文件搜索」那一节（索引的状态、找没找到 Everything，两行都是线程池里读完再填）
            if (Wanted("settings-launcher-files"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "launcher");
                await Task.Delay(400);
                settings.ScrollToSectionForProbe("文件搜索");
                await Task.Delay(1500);
                await ShootSettingsWindowAsync(settings, "settings-launcher-files", dark, directory);
            }

            // PLAN-v28：每一页、每个子页、每个「高级」整页各一张（屏外画，拉长到放得下）；侧栏「设置项」的搜索结果、
            // 选了一项落到那一行描着边的那一刻、点开一个 ⓘ 的样子拍真窗口（浮层是弹出层，关在窗口里画）。
            if (Wanted("settings-v28"))
            {
                // 插件页（PLAN-v31–v33）：只在内存里当成添加了，不存、不发 Changed——平滑滚动的钩子、右键菜单的注册表都不起来。
                // 换页会存「上次停的页」（存了外壳就按内存里的开关起钩子，2026-12-12 核验时看到平滑滚动、App 快捷键各起了一两秒），先把它设成要去的那页
                var savedFeatures = SettingsService.Current.Features is { } savedMap ? new Dictionary<string, bool>(savedMap) : null;
                var savedLastPage = SettingsService.Current.SettingsLastPage;
                foreach (var (page, sub) in SettingsWindow.PlacesForProbe())
                {
                    var name = "settings-v28-" + page + (sub is null ? string.Empty : "-" + sub);
                    if (!Wanted(name))
                    {
                        continue;
                    }

                    if (Features.ForPage(page) is { } plugin && Features.IsPlugin(plugin))
                    {
                        SettingsService.Current.Features = savedFeatures is null ? new() : new Dictionary<string, bool>(savedFeatures);
                        SettingsService.Current.Features[page] = true;
                    }
                    else
                    {
                        SettingsService.Current.Features = savedFeatures is null ? null : new Dictionary<string, bool>(savedFeatures);
                    }

                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 2200));
                    SettingsService.Current.SettingsLastPage = page;
                    settings.OpenSubpageForProbe(page, sub);
                    await Task.Delay(sub is "scripts" or "apps" ? 1200 : 400);
                    await RenderWindowAsync(settings, name, dark, directory);
                }

                SettingsService.Current.Features = savedFeatures;
                SettingsService.Current.SettingsLastPage = savedLastPage;
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.OpenSubpageForProbe("general", null);
                foreach (var (name, query) in new[] { ("settings-v28-search-lens", "透镜"), ("settings-v28-search-position", "面板位置"), ("settings-v28-search-history", "历史") })
                {
                    settings.SearchForProbe(query);
                    await Task.Delay(500);
                    await ShootSettingsWindowAsync(settings, name, dark, directory);
                }

                settings.SearchForProbe(string.Empty);
                settings.OpenItemForProbe("clipboard.linkPreview");
                await Task.Delay(500);
                await ShootSettingsWindowAsync(settings, "settings-v28-highlight", dark, directory);
                settings.OpenSubpageForProbe("clipboard", null);
                await Task.Delay(400);
                settings.OpenInfoForProbe("clipboard.pasteOnClick");
                await Task.Delay(600);
                await ShootSettingsWindowAsync(settings, "settings-v28-info", dark, directory);
                settings.CloseInfoForProbe();
                settings.OpenSubpageForProbe("general", null);
            }

            await RenderShotSettingsAsync(settings, dark, directory);

            // PLAN-v12 第 3、5 批 / PLAN-v13 第 5 批：设置 › 状态屏、提醒、便签整页（真窗口的样子各拍一张上面一屏）。
            foreach (var page in new[] { "statusScreen", "reminders", "notes" })
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1500));
                settings.ShowPage(welcome: false, page);
                await RenderWindowAsync(settings, "settings-" + page, dark, directory);
                await ShootSettingsWindowAsync(settings, "settings-" + page, dark, directory);
            }

            // mac 9acd4306：便签「屏幕边缘 › 位置」左边在前（展开的下拉框在设置窗里面，只拍真窗口）。
            if (Wanted("settings-notes-edge"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "notes");
                await Task.Delay(600);
                settings.OpenSubpageForProbe("notes", "deck");
                settings.OpenDeckEdgeForProbe();
                await Task.Delay(1200);
                await WindowShot.SaveAsync(
                    WinRT.Interop.WindowNative.GetWindowHandle(settings),
                    Path.Combine(directory, $"settings-notes-edge-{(dark ? "dark" : "light")}-window.png"));
                settings.CloseDeckEdgeForProbe();
            }

            // PLAN-v16 E1 / E2：状态、提醒的编辑框（图标格子最后一格「系统表情」选着一个系统表情；提醒滚到底看提示音和自定义催促）。
            // ContentDialog 在弹出层里，RenderTargetBitmap 画不出，只用 WGC 拍真窗口。
            foreach (var (name, reminder, end) in new[] { ("settings-status-editor", false, false), ("settings-reminder-editor", true, false), ("settings-reminder-editor-end", true, true) })
            {
                if (!Wanted(name))
                {
                    continue;
                }

                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, reminder ? "reminders" : "statusScreen");
                await Task.Delay(300);
                settings.OpenEditorForProbe(reminder);
                await Task.Delay(900);
                if (end)
                {
                    settings.ScrollDialogForProbe();
                    await Task.Delay(400);
                }

                await WindowShot.SaveAsync(
                    WinRT.Interop.WindowNative.GetWindowHandle(settings),
                    Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}-window.png"));
                settings.CloseDialogsForProbe();
                await Task.Delay(400);
            }

            // 快捷键速查（截图那一类最长）：右栏滚动条贴对话框外边、键帽不被盖住（2026-11-17）
            if (Wanted("settings-shortcuts-sheet"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "screenshot");
                await Task.Delay(300);
                settings.OpenShortcutsSheetForProbe("screenshot");
                await Task.Delay(900);
                await WindowShot.SaveAsync(
                    WinRT.Interop.WindowNative.GetWindowHandle(settings),
                    Path.Combine(directory, $"settings-shortcuts-sheet-{(dark ? "dark" : "light")}-window.png"));
                settings.CloseDialogsForProbe();
                await Task.Delay(400);
            }

            await RenderUploadAsync(settings, dark, directory);

            // PLAN-v19：设置 › 通用「同步」没开（两个按钮）、「连接服务器…」对话框（空的、http 橙字、测试连接成 / 不成、问合不合在一起）、
            // 连上之后的状态行（正常、还有几个没拿下来 / 没传上去、请求太多）。要 KITTY_SNAPSHOT_DAV=「地址|用户名|密码」指着本机的测试服务器，
            // KITTY_SNAPSHOT_DAV_SHARED 是服务器上已经有别的电脑在同步的文件夹（问合不合那张）；每种外观连一个新文件夹，拍完停同步。
            if (Wanted("settings-sync") && Environment.GetEnvironmentVariable("KITTY_SNAPSHOT_DAV") is { Length: > 0 } dav &&
                dav.Split('|') is { Length: 3 } account && Syncer.Instance is { } syncer)
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(settings);
                async Task SyncShotAsync(string name, int wait)
                {
                    await Task.Delay(wait);
                    await WindowShot.SaveAsync(hwnd, Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}-window.png"));
                }

                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "general");
                await Task.Delay(400);
                settings.ScrollToSectionForProbe("同步");
                await SyncShotAsync("settings-sync-off", 600);
                var fresh = $"snap-{(dark ? "dark" : "light")}-{Guid.NewGuid():N}"[..17];
                var shared = Environment.GetEnvironmentVariable("KITTY_SNAPSHOT_DAV_SHARED") ?? "Kitty Tools 同步";
                var dialogs = new (string Name, SettingsWindow.SyncServerProbeFill? Fill)[]
                {
                    ("settings-sync-dialog", null),
                    ("settings-sync-dialog-http", new(account[0], "Kitty Tools 同步", account[1], account[2], string.Empty)),
                    ("settings-sync-dialog-test-ok", new(account[0], fresh, account[1], account[2], "test")),
                    ("settings-sync-dialog-test-failed", new(account[0], fresh, account[1], "wrong-password", "test")),
                    ("settings-sync-dialog-join", new(account[0], shared, account[1], account[2], "connect")),
                };
                foreach (var (name, fill) in dialogs)
                {
                    settings.OpenSyncServerForProbe(fill);
                    await SyncShotAsync(name, 1500);
                    settings.CloseDialogsForProbe();
                    await Task.Delay(400);
                }

                settings.OpenSyncServerForProbe(new(account[0], fresh, account[1], account[2], "connect"));
                await Task.Delay(3000);
                settings.CloseDialogsForProbe();
                settings.RebuildForProbe();
                settings.ScrollToSectionForProbe("同步");
                await SyncShotAsync("settings-sync-server", 800);
                syncer.Status.Downloading = 12;
                syncer.Status.Uploading = 3;
                settings.RebuildForProbe();
                settings.ScrollToSectionForProbe("同步");
                await SyncShotAsync("settings-sync-server-pending", 600);
                syncer.Status.Downloading = 0;
                syncer.Status.Uploading = 0;
                syncer.Status.State = "busy";
                syncer.Status.Message = Syncer.BusyMessage(DateTimeOffset.Now.AddMinutes(10));
                settings.RebuildForProbe();
                settings.ScrollToSectionForProbe("同步");
                await SyncShotAsync("settings-sync-server-busy", 600);
                // PLAN-v26 I4：服务器不认密码之后那一行（「更新密码…」）和换密码的对话框
                syncer.Status.State = "stopped";
                syncer.Status.Message = new WebDavFailure(WebDavError.Unauthorized).Message + "；先不再自动重试，点「更新密码…」或「立即同步」";
                syncer.Status.NeedsPassword = true;
                settings.RebuildForProbe();
                settings.ScrollToSectionForProbe("同步");
                await SyncShotAsync("settings-sync-server-password", 600);
                settings.OpenSyncPasswordForProbe();
                await SyncShotAsync("settings-sync-password-dialog", 1200);
                settings.CloseDialogsForProbe();
                await Task.Delay(400);
                syncer.Status.NeedsPassword = false;
                syncer.ForgetServer();
                SettingsService.Current.SyncEnabled = false;
                SettingsService.Save();
                syncer.Status.State = "off";
                syncer.Status.Message = string.Empty;
                settings.RebuildForProbe();
            }

            // PLAN-v21 第 4 批：同步文件夹开着时「同步的内容」里新的两行——升级上来的（设置与快捷键还没定过，先不勾、说是新的）、
            // 勾着的，和勾上时那一问。文件夹是临时的空文件夹，不合真的一轮；拍完恢复原来的同步设置。
            if (Wanted("settings-sync-settings") && Paths.IsTestProfile)
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(settings);
                var current = SettingsService.Current;
                var saved = (current.SyncEnabled, current.SyncFolder, current.SyncSettings, current.SyncLauncher);
                var folder = Path.Combine(Path.GetTempPath(), "kitty-snap-sync-" + Guid.NewGuid().ToString("N")[..8]);
                Directory.CreateDirectory(folder);
                try
                {
                    async Task ShotAsync(string name, int wait)
                    {
                        await Task.Delay(wait);
                        await WindowShot.SaveAsync(hwnd, Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}-window.png"));
                    }

                    settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1200));
                    current.SyncFolder = folder;
                    current.SyncEnabled = true;
                    current.SyncSettings = null;
                    current.SyncLauncher = null;
                    SettingsService.Save();
                    settings.ShowPage(welcome: false, "general");
                    settings.RebuildForProbe();
                    settings.ScrollToSectionForProbe("同步");
                    await ShotAsync("settings-sync-settings-upgraded", 600);
                    current.SyncSettings = true;
                    current.SyncLauncher = true;
                    SettingsService.Save();
                    settings.RebuildForProbe();
                    settings.ScrollToSectionForProbe("同步");
                    await ShotAsync("settings-sync-settings-on", 600);
                    var join = settings.ShowSettingsJoinForProbe();
                    await ShotAsync("settings-sync-settings-join", 700);
                    join.Hide();
                    // 对话框收起还有一小段动画，弹出层没关完时 ShowPage 不换页：后面那几张会拍成这一页
                    await Task.Delay(400);
                }
                finally
                {
                    (current.SyncEnabled, current.SyncFolder, current.SyncSettings, current.SyncLauncher) = saved;
                    SettingsService.Save();
                    settings.RebuildForProbe();
                    try
                    {
                        Directory.Delete(folder, recursive: true);
                    }
                    catch (IOException)
                    {
                        // 临时文件夹留给系统清理
                    }
                }
            }

            await ShootSettingsV49Async(settings, dark, directory);

            // PLAN-v16 L1 / V12：设置 › 启动器滚到底（使用记录的「空搜索框里列出常用」）。
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 1500));
            settings.ShowPage(welcome: false, "launcher");
            settings.ScrollToEndForProbe();
            await RenderWindowAsync(settings, "settings-launcher-end", dark, directory);

            // 0.1.1 功能图标（HANDTEST 794）：关于页页头 32 的色块是猫头。
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 720));
            settings.ShowPage(welcome: false, "about");
            await RenderWindowAsync(settings, "settings-about", dark, directory);
            // PLAN-v16 G1：更新日志只展开当前版本，滚到底看折叠成一行的那几版。
            settings.ScrollToEndForProbe();
            await RenderWindowAsync(settings, "settings-about-end", dark, directory);
            // 当前版本那一条整条展开的样子（几十项，一屏放不下；看占位符、路径里的 { } \ 显示对不对）
            if (Wanted("settings-about-full"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 3200));
                settings.ShowPage(welcome: false, "about");
                await RenderWindowAsync(settings, "settings-about-full", dark, directory);
            }

            await ShootInputPagesAsync(settings, dark, directory);
            await ShootWindowPagesAsync(settings, dark, directory);

            // PLAN-v44 核验：剪贴板「高级…」表单（搜索落到高级里的一行时它自己开）、提醒全删掉时的探头猫、两个插件页、
            // 欢迎引导。表单、猫在合成器上，只拍真窗口。只在测试档改提醒，拍完换回去
            if (Paths.IsTestProfile && Wanted("settings-v44"))
            {
                settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
                settings.ShowPage(welcome: false, "clipboard");
                await Task.Delay(600);
                settings.OpenItemForProbe("clipboard.panelSize");
                await Task.Delay(1500);
                await ShootSettingsWindowAsync(settings, "settings-v44-advanced", dark, directory);

                var reminders = SettingsService.Current.Reminders;
                SettingsService.Current.Reminders = new List<KittyTools.Core.Reminder>();
                settings.ShowPage(welcome: false, "reminders");
                settings.RebuildForProbe();
                await Task.Delay(2500);
                await ShootSettingsWindowAsync(settings, "settings-v44-reminders-empty", dark, directory);
                SettingsService.Current.Reminders = reminders;

                // 两个插件页（平滑滚动、App 快捷键；没添加的插件页进不来）：只在内存里把两个插件标成已添加、拍完马上还原。
                // 中间不能存设置：存了外壳会 ApplyFeatures、真的装上鼠标钩子和键盘监听（2026-12-12 第一版这样跑过，各起了约 7 秒）。
                // 设置窗失去前台、关窗时会存「上次停的页」，所以先把它设成要去的那页；还原之前记一行钩子在不在
                var features = SettingsService.Current.Features;
                var lastPage = SettingsService.Current.SettingsLastPage;
                SettingsService.Current.Features = new Dictionary<string, bool>(features ?? new Dictionary<string, bool>())
                {
                    [KittyTools.Features.Key(Feature.SmoothScroll)] = true,
                    [KittyTools.Features.Key(Feature.AppShortcuts)] = true,
                };
                foreach (var page in new[] { "smoothScroll", "appShortcuts" })
                {
                    SettingsService.Current.SettingsLastPage = page;
                    settings.ShowPage(welcome: false, page);
                    await Task.Delay(800);
                    await ShootSettingsWindowAsync(settings, "settings-v44-" + page, dark, directory);
                }

                Log.Info($"ui-snapshots v44 plugin pages smooth-hook={ScrollHook.IsRunning}");
                SettingsService.Current.Features = features;
                SettingsService.Current.SettingsLastPage = lastPage;
                settings.ShowPage(welcome: true);
                await Task.Delay(1500);
                await ShootSettingsWindowAsync(settings, "settings-v44-onboarding", dark, directory);
                settings.CloseOnboardingForSmoke();
                await Task.Delay(400);
            }
        }
        catch (Exception ex)
        {
            Failed($"settings dark={dark} failed", ex);
        }
        finally
        {
            try
            {
                settings?.AppWindow.Hide();
            }
            catch
            {
                // 已经关了。
            }
        }
    }

    /// <summary>
    /// 设置窗真窗口的样子（WGC 抓自己的窗口，带毛玻璃底；RenderTargetBitmap 画不出底，深色图会是浅底白字）：
    /// 只拍上面一屏，看开关圆点、搜索框和输入框的字（HANDTEST 805–806）。
    /// </summary>
    private static async Task ShootSettingsWindowAsync(SettingsWindow settings, string name, bool dark, string directory)
    {
        if (!Wanted(name))
        {
            return;
        }

        settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 760));
        await Task.Delay(800);
        await WindowShot.SaveAsync(
            WinRT.Interop.WindowNative.GetWindowHandle(settings),
            Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}-window.png"));
    }

    private static async Task RenderWindowAsync(
        Window window, string name, bool dark, string directory)
    {
        if (!Wanted(name))
        {
            return;
        }

        await Task.Delay(800);
        if (window.Content is not FrameworkElement content)
        {
            return;
        }

        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(content);
        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        // 透明窗口的空白像素是 alpha=0，PNG 查看器会显示成黑；截图里补成卡片实色。
        // 设置窗的页底是 Mica（RenderTargetBitmap 画不出来），内容区那层又是半透明的：每个不透明度不满的像素都
        // 叠在没有 Mica 时的页底色上（像素是预乘的），不然深色图的内容区是一片浅灰。
        var settings = window is SettingsWindow;
        var fill = settings ? (dark ? 32 : 243) : 251;
        for (var index = 0; index + 3 < pixels.Length; index += 4)
        {
            var alpha = pixels[index + 3];
            if (alpha == 0 || (settings && alpha < 255))
            {
                var rest = 255 - alpha;
                pixels[index] = (byte)(pixels[index] + fill * rest / 255);
                pixels[index + 1] = (byte)(pixels[index + 1] + fill * rest / 255);
                pixels[index + 2] = (byte)(pixels[index + 2] + fill * rest / 255);
                pixels[index + 3] = 255;
            }
        }

        var path = Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}.png");
        using (var stream = File.Create(path))
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream.AsRandomAccessStream());
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                (uint)bitmap.PixelWidth,
                (uint)bitmap.PixelHeight,
                96,
                96,
                pixels);
            await encoder.FlushAsync();
        }

        Log.Info($"ui-snapshots {name} dark={dark} px={bitmap.PixelWidth}x{bitmap.PixelHeight}");
    }

    private static async Task RenderAsync(
        Grid root, FrameworkElement panel, string name, bool dark, string directory)
    {
        root.Children.Clear();
        var surface = new Border
        {
            Background = Theme.Brush("Kitty.CardSolid", Theme.Argb(255, 251, 251, 251)),
            Child = panel,
        };
        root.Children.Add(surface);
        panel.Width = 720;
        panel.Height = 600;
        switch (panel)
        {
            case LauncherPanel launcher:
                launcher.OnShown();
                launcher.ApplyProbeState(name);
                // kill / port 在后台列：等它到了再按内容定高。
                await Task.Delay(name is "launcher-kill" or "launcher-port" || name.StartsWith("launcher-path", StringComparison.Ordinal) ? 1500 : 300);
                panel.Height = launcher.ContentHeightDip;
                break;
            case ClipboardPanel clipboard:
                clipboard.OnShown();
                // 先按内容定高（真的浮层也是先改窗口高度、之后才有选中和滚动），再摆状态。
                panel.Height = clipboard.ContentHeightDip;
                await Task.Delay(300);
                clipboard.ApplyProbeState(name);
                panel.Height = clipboard.ContentHeightDip;
                break;
        }

        await Task.Delay(500);
        if (panel is ClipboardPanel settled)
        {
            // 搜索框的 TextChanged 是异步的（clip-search-cleared）：按刷新后的内容再定一次高。
            panel.Height = settled.ContentHeightDip;
        }

        root.UpdateLayout();

        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(surface);
        var pixels = (await bitmap.GetPixelsAsync()).ToArray();
        // 透明窗口的空白像素是 alpha=0，PNG 查看器会显示成黑；截图里补成卡片实色。
        for (var index = 0; index + 3 < pixels.Length; index += 4)
        {
            if (pixels[index + 3] == 0)
            {
                pixels[index] = 251;
                pixels[index + 1] = 251;
                pixels[index + 2] = 251;
                pixels[index + 3] = 255;
            }
        }

        var path = Path.Combine(directory, $"{name}-{(dark ? "dark" : "light")}.png");
        using (var stream = File.Create(path))
        {
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream.AsRandomAccessStream());
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                (uint)bitmap.PixelWidth,
                (uint)bitmap.PixelHeight,
                96,
                96,
                pixels);
            await encoder.FlushAsync();
        }

        Log.Info($"ui-snapshots {name} dark={dark} px={bitmap.PixelWidth}x{bitmap.PixelHeight}");
    }
}
