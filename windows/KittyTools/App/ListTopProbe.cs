// 面板每次呼出列表都要在最顶上的自检（2026-12-31 用户反馈「剪贴板经常打开列表不在最顶上」）：`--list-top-probe=<目录>`（只在测试档）。
// 不发按键、不动鼠标：直接呼出剪贴板面板（列表、卡片两种样式）和启动器，滚下去 / 往下选 / 搜到只剩一条 / 滚到一半，再收起、隔不同的时间
// 重新呼出，量列表停在哪——滚动区报的位置和画出来的位置都要是 0。每一种写一行进 <目录>\report.md，跑完退出（有不对的退出码 1）。
// 「others」是别的也一直留着的面板：Ctrl+K 菜单、翻译浮窗的结果区和历史、应用快捷键、启动器里脚本那一页、截图历史换搜索词。
// KITTY_LIST_TOP_ONLY=list,list-no-lens,cards,launcher,others 只跑这几段：五段各开一个进程、各用各的 KITTY_DEV_SUFFIX 同时跑，一分钟内跑完。
// 报告里只有数字，不写条目内容、不截图。数据是自己塞的假条目，用一个新的 KITTY_DEV_SUFFIX 跑，带上 --clipboard-paused。
using System.Text;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal static class ListTopProbe
{
    private const string ArgumentPrefix = "--list-top-probe=";

    private static readonly StringBuilder Report = new("# 呼出时列表在不在最顶上\n\n");
    private static int _failures;

    public static string? DirectoryFrom(string[] args)
        => Paths.IsTestProfile && args.FirstOrDefault(arg => arg.StartsWith(ArgumentPrefix, StringComparison.OrdinalIgnoreCase)) is { } argument
            ? Path.GetFullPath(argument[ArgumentPrefix.Length..])
            : null;

    public static async Task RunAsync(string directory)
    {
        Directory.CreateDirectory(directory);
        var settings = SettingsService.Current;
        var style = settings.ClipboardStyle;
        var lens = settings.ClipboardShowLens;
        OverlayHost.KeepOpenForProbe = true;
        try
        {
            await Task.Delay(1200);
            await SeedAsync();
            foreach (var kind in new[] { "list", "list-no-lens", "cards" }.Where(Wanted))
            {
                settings.ClipboardStyle = kind == "cards" ? "cards" : "list";
                settings.ClipboardShowLens = kind != "list-no-lens";
                Report.Append($"\n## 剪贴板 {kind}\n\n");
                await ClipboardAsync();
            }

            if (Wanted("launcher"))
            {
                Report.Append("\n## 启动器\n\n");
                await LauncherAsync();
            }

            if (Wanted("others"))
            {
                Report.Append("\n## 别的面板\n\n");
                await MenuAsync();
                await TranslateAsync();
                await AppShortcutsAsync();
                await ScriptPageAsync();
                await ShotHistoryAsync();
            }
        }
        catch (Exception ex)
        {
            _failures++;
            Report.Append($"- **没跑完** {ex.GetType().Name} {ex.StackTrace}\n");
        }
        finally
        {
            settings.ClipboardStyle = style;
            settings.ClipboardShowLens = lens;
            SettingsService.Save();
        }

        Report.Append($"\n不对的：{_failures}\n");
        File.WriteAllText(Path.Combine(directory, "report.md"), Report.ToString());
        Environment.Exit(_failures == 0 ? 0 : 1);
    }

    private static bool Wanted(string section)
        => Environment.GetEnvironmentVariable("KITTY_LIST_TOP_ONLY") is not { Length: > 0 } only || only.Split(',').Contains(section);

    /// <summary>两百条文字分在十来天里，再隔几条一张图；最新的一条是图（透镜最高的那种）。</summary>
    private static async Task SeedAsync()
    {
        if (ClipboardService.Instance?.Store is not { Count: 0 } store)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        store.AdoptTextClips(Enumerable.Range(0, 200)
            .Select(index => ($"样例 {index:D3}" + (index % 7 == 0 ? "\n第二行\n第三行" : string.Empty), false, (DateTimeOffset?)now.AddHours(-1 - index)))
            .Append(("只有这一条搜得到", false, now.AddHours(-300)))
            .ToList());
        foreach (var (width, height) in new[] { (640, 360), (300, 700) })
        {
            await store.RecordImageAsync(await UiSnapshotProbe.SamplePngAsync(width, height), width, height, null, "样例");
        }
    }

    private static async Task ClipboardAsync()
    {
        var actions = new (string Name, Func<ClipboardPanel, Task> Do)[]
        {
            ("什么都不做", _ => Task.CompletedTask),
            ("滚到 900", async panel => { panel.WheelForProbe(900); await Task.Delay(450); }),
            ("滚到 5000", async panel => { panel.WheelForProbe(5000); await Task.Delay(450); }),
            ("滚着的时候收起", async panel => { panel.WheelForProbe(3000); await Task.Delay(60); }),
            ("往下选 30 条", async panel =>
            {
                for (var step = 0; step < 30; step++)
                {
                    panel.MotionStep("repeat");
                }

                await Task.Delay(300);
            }),
            ("往下选一条马上收起", async panel =>
            {
                for (var step = 0; step < 15; step++)
                {
                    panel.MotionStep("repeat");
                }

                panel.MotionStep("down");
                await Task.Delay(30);
            }),
            ("搜到只剩一条", async panel => { panel.SetQuery("只有这一条"); await Task.Delay(350); }),
            ("搜不到", async panel => { panel.SetQuery("没有没有没有"); await Task.Delay(350); }),
            ("滚下去再搜到只剩一条", async panel =>
            {
                panel.WheelForProbe(2000);
                await Task.Delay(350);
                panel.SetQuery("只有这一条");
                await Task.Delay(300);
            }),
            ("换到收藏（空的）", async panel => { panel.MotionStep("favorites"); await Task.Delay(350); }),
        };
        foreach (var (name, act) in actions)
        {
            foreach (var wait in new[] { 0, 300 })
            {
                OverlayHost.Show(OverlayKind.Clipboard);
                await Task.Delay(350);
                if (OverlayHost.VisibleClipboard is not { } panel)
                {
                    _failures++;
                    Report.Append($"- **没开起来** {name}\n");
                    continue;
                }

                await act(panel);
                var before = panel.ScrollState;
                OverlayHost.Hide(restoreForeground: false);
                if (wait > 0)
                {
                    await Task.Delay(wait);
                }

                OverlayHost.Show(OverlayKind.Clipboard);
                await Task.Delay(400);
                Check($"{name}，隔 {wait} ms 再开（收起前在 {before.Offset:F0}，视口 {before.Viewport:F0}）", panel.ScrollState, panel.SelectionForProbe.Selected);
                OverlayHost.Hide(restoreForeground: false);
                await Task.Delay(100);
            }
        }

        // 滚轮的惯性还没走完就打字：新的一批结果从头看（几种时机）
        foreach (var delay in new[] { 60, 150, 300 })
        {
            OverlayHost.Show(OverlayKind.Clipboard);
            await Task.Delay(350);
            if (OverlayHost.VisibleClipboard is { } typing)
            {
                typing.WheelForProbe(2000);
                await Task.Delay(delay);
                var before = typing.ScrollState;
                typing.SetQuery("样例");
                var drift = await DriftAsync(() => typing.ScrollState.Drawn);
                Check($"滚着的时候打字，滚了 {delay} ms（打之前在 {before.Offset:F0}）{drift}", typing.ScrollState, typing.SelectionForProbe.Selected);
            }

            OverlayHost.Hide(restoreForeground: false);
            await Task.Delay(100);
        }

        // 收起期间又复制了一条
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(350);
        OverlayHost.VisibleClipboard?.WheelForProbe(1500);
        await Task.Delay(350);
        OverlayHost.Hide(restoreForeground: false);
        ClipboardService.Instance?.Store.RecordOwnText($"收起期间新来的 {Environment.TickCount64}");
        await Task.Delay(300);
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(400);
        if (OverlayHost.VisibleClipboard is { } shown)
        {
            Check("收起期间新来一条", shown.ScrollState, shown.SelectionForProbe.Selected);
        }

        // 中间开过启动器（同一扇窗口、另一种高度）
        OverlayHost.Hide(restoreForeground: false);
        OverlayHost.Show(OverlayKind.Launcher);
        await Task.Delay(400);
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(400);
        if (OverlayHost.VisibleClipboard is { } switched)
        {
            Check("从启动器直接换过来", switched.ScrollState, switched.SelectionForProbe.Selected);
        }

        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(100);
    }

    private static async Task LauncherAsync()
    {
        foreach (var (name, query, down, wheel) in new[]
                 {
                     ("空着", string.Empty, 0, 0.0), ("打 a", "a", 0, 0.0), ("打 a 往下选 12 行", "a", 12, 0.0), ("打 a 滚到底", "a", 0, 2000.0),
                 })
        {
            foreach (var wait in new[] { 0, 300 })
            {
                OverlayHost.Show(OverlayKind.Launcher);
                await Task.Delay(350);
                if (OverlayHost.VisibleLauncher is not { } launcher)
                {
                    _failures++;
                    Report.Append($"- **没开起来** {name}\n");
                    continue;
                }

                launcher.SetQuery(query);
                await Task.Delay(400);
                for (var step = 0; step < down; step++)
                {
                    launcher.ProbeMove(1);
                }

                if (wheel > 0)
                {
                    launcher.WheelForProbe(wheel);
                }

                await Task.Delay(350);
                var before = launcher.ScrollState;
                // 清空搜索词再收：接着上次的查询是另一条路（留着选中的那一行，本来就不回顶）
                launcher.SetQuery(string.Empty);
                OverlayHost.Hide(restoreForeground: false);
                if (wait > 0)
                {
                    await Task.Delay(wait);
                }

                OverlayHost.Show(OverlayKind.Launcher);
                await Task.Delay(400);
                Check($"{name}，隔 {wait} ms 再开（收起前在 {before.Offset:F0}）", launcher.ScrollState, 0);
                // 同一次呼出里换搜索词：新的一批结果从头看
                launcher.SetQuery("e");
                await Task.Delay(400);
                launcher.WheelForProbe(2000);
                await Task.Delay(wait == 0 ? 80 : 300);
                before = launcher.ScrollState;
                launcher.SetQuery("s");
                var drift = await DriftAsync(() => launcher.ScrollState.Drawn);
                Check($"　换个词（换之前在 {before.Offset:F0}）{drift}", launcher.ScrollState, 0);
                launcher.SetQuery(string.Empty);
                OverlayHost.Hide(restoreForeground: false);
                await Task.Delay(100);
            }
        }
    }

    // ---- 别的一直留着的面板：在界面树里找能滚的那一块，滚下去、收起、再打开

    /// <summary>root 里露着的、能往下滚的滚动区里最长的那一块；没有是 null（内容没长到要滚，这一项就没测成）。</summary>
    private static ScrollViewer? Longest(DependencyObject? root)
    {
        ScrollViewer? best = null;
        void Walk(DependencyObject node)
        {
            if (node is UIElement { Visibility: Visibility.Collapsed })
            {
                return;
            }

            if (node is ScrollViewer { ScrollableHeight: > 0 } scroll && scroll.ScrollableHeight > (best?.ScrollableHeight ?? 0))
            {
                best = scroll;
            }

            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
            {
                Walk(VisualTreeHelper.GetChild(node, index));
            }
        }

        if (root is not null)
        {
            Walk(root);
        }

        return best;
    }

    /// <summary>open → 滚到底 → close → 隔 wait 毫秒再 open，量那一块停在哪。</summary>
    private static async Task ReopenAsync(string name, Func<DependencyObject?> root, Func<Task> open, Action close)
    {
        foreach (var (moving, wait) in new[] { (false, 0), (false, 300), (true, 300) })
        {
            await open();
            if (Longest(root()) is not { } scroll)
            {
                _failures++;
                Report.Append($"- **没测成** {name}：内容没长到要滚\n");
                return;
            }

            scroll.ChangeView(null, scroll.ScrollableHeight, null, disableAnimation: !moving);
            await Task.Delay(moving ? 60 : 250);
            var before = scroll.VerticalOffset;
            close();
            if (wait > 0)
            {
                await Task.Delay(wait);
            }

            await open();
            var after = Longest(root()) ?? scroll;
            Check($"{name}{(moving ? "，滚着的时候收起" : string.Empty)}，隔 {wait} ms 再开（收起前在 {before:F0}）",
                (after.VerticalOffset, after.VerticalOffset, after.ViewportHeight, after.ExtentHeight), 0);
            close();
            await Task.Delay(200);
        }
    }

    private static async Task MenuAsync()
    {
        OverlayHost.Show(OverlayKind.Clipboard);
        await Task.Delay(400);
        var panel = OverlayHost.VisibleClipboard!;
        DependencyObject? Menu() => Find<ClipPalette>(panel);
        await ReopenAsync("Ctrl+K 菜单", Menu, async () =>
        {
            panel.MotionStep("menu");
            await Task.Delay(300);
        }, () => panel.MotionStep("close-menu"));
        OverlayHost.Hide(restoreForeground: false);
        await Task.Delay(100);
    }

    private static T? Find<T>(DependencyObject node) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            var child = VisualTreeHelper.GetChild(node, index);
            if ((child as T ?? Find<T>(child)) is { } match)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>24 个连不上的本机地址（不联网）：每张卡一行错误，结果区长到要滚。历史塞 60 条假的。</summary>
    private static async Task TranslateAsync()
    {
        var store = TranslateServiceStore.Instance!;
        store.Services.Clear();
        for (var index = 0; index < 24; index++)
        {
            var service = store.AddAi(TranslatePresets.Ai[0]);
            service.Name = $"样例 {index}";
            service.Model = "none";
            service.BaseUrl = "http://127.0.0.1:9";
            service.Enabled = true;
        }

        store.Save();
        var settings = SettingsService.Current;
        settings.TranslateAutoCopy = false;
        settings.TranslateCollapsedServices = new List<string>();
        settings.TranslateHistoryEnabled = true;
        var count = 0;
        DependencyObject? Root() => TranslateHost.WindowForProbe?.Content;
        await ReopenAsync("翻译浮窗的结果区（换一段原文）", Root, async () =>
        {
            TranslateHost.ShowTextKeepOverlay($"Sample sentence number {++count}.");
            await Task.Delay(900);
        }, () => TranslateHost.Hide(restoreForeground: false));
        await ReopenAsync("翻译浮窗开着换一段原文", Root, async () =>
        {
            TranslateHost.ShowTextKeepOverlay($"Another sentence number {++count}.");
            await Task.Delay(900);
        }, () => { });

        for (var index = 0; index < 60; index++)
        {
            TranslationHistory.Instance!.Add($"sample {index}", "en", "zh-Hans", $"样例 {index}", "样例", limit: 200);
        }

        var window = (TranslateWindow)TranslateHost.WindowForProbe!;
        await ReopenAsync("翻译历史", Root, async () =>
        {
            window.ShowHistoryForProbe(true);
            await Task.Delay(500);
        }, () => window.ShowHistoryForProbe(false));
        await ReopenAsync("翻译历史（连浮窗一起收起）", () => Find<TranslateHistoryView>(Root()!), async () =>
        {
            TranslateHost.ShowTextKeepOverlay($"Third sentence number {++count}.");
            window.ShowHistoryForProbe(true);
            await Task.Delay(700);
        }, () => TranslateHost.Hide(restoreForeground: false));
        TranslateHost.Hide(restoreForeground: false);
    }

    private static async Task AppShortcutsAsync()
    {
        var menu = Enumerable.Range(0, 1200)
            .Select(index => new MenuShortcut($"菜单 {index / 40}", Array.Empty<string>(), $"样例 {index}", $"Ctrl+{index}", new[] { index / 40, index })
            {
                Source = MenuSource.Classic,
                CommandId = (uint)(100 + index),
            }).ToList();
        var result = new MenuReader.Result(new MenuReading(menu), "样例程序", null, null);
        var panel = new AppShortcutsWindow(_ => { }, () => { });
        await ReopenAsync("应用快捷键", () => panel.Content, async () =>
        {
            panel.ShowPanel(result, IntPtr.Zero, "Ctrl", staying: false, openedByKey: false);
            await Task.Delay(400);
        }, () => panel.HidePanel(restoreForeground: false));
    }

    /// <summary>脚本那一页：照 LauncherPanel.OnPageChanged 的顺序换上、收掉（不真的跑脚本）。</summary>
    private static async Task ScriptPageAsync()
    {
        var view = new ScriptPageView { Visibility = Visibility.Collapsed };
        var window = new Window { Content = view };
        window.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(8, 8, 700, 400));
        window.AppWindow.Show(activateWindow: false);
        await ReopenAsync("启动器里脚本那一页（换一个脚本）", () => view, async () =>
        {
            view.Show(new ScriptPage
            {
                Script = new ScriptCommand { Path = "sample.ps1", Title = "样例", Interpreter = Array.Empty<string>() },
                Arguments = Array.Empty<string>(),
                IsReview = true,
                Text = string.Join('\n', Enumerable.Range(0, 300).Select(index => $"echo {index}")),
            });
            view.Visibility = Visibility.Visible;
            await Task.Delay(300);
        }, () =>
        {
            view.Hide();
            view.Visibility = Visibility.Collapsed;
        });
        window.Close();
    }

    /// <summary>截图历史：滚下去以后改搜索框里的字（空的和「kitty」来回换，60 条假录音都对得上，长度不变）。</summary>
    private static async Task ShotHistoryAsync()
    {
        for (var index = 0; index < 60; index++)
        {
            await ShotHistory.RecordFileAsync(Path.Combine(Path.GetTempPath(), $"kitty-probe-{index}.m4a"), ShotKind.Audio);
        }

        if (ShotHistoryWindow.OpenForProbe() is not { } window)
        {
            _failures++;
            Report.Append("- **没开起来** 截图历史\n");
            return;
        }

        window.AppWindow.Show(activateWindow: false);
        await Task.Delay(800);
        var search = Find<TextBox>(window.Content);
        await ReopenAsync("截图历史换搜索词", () => window.Content, async () =>
        {
            search!.Text = search.Text.Length == 0 ? "kitty" : string.Empty;
            await Task.Delay(400);
        }, () => { });
        window.Close();
    }

    /// <summary>接下来半秒里每一帧画在哪：离顶上最远多少、有几帧不在顶上。</summary>
    private static async Task<string> DriftAsync(Func<double> drawn)
    {
        var offsets = new List<double>();
        void OnRendering(object? sender, object args) => offsets.Add(Math.Abs(drawn()));
        CompositionTarget.Rendering += OnRendering;
        await Task.Delay(500);
        CompositionTarget.Rendering -= OnRendering;
        return $"，之后 {offsets.Count} 帧里 {offsets.Count(offset => offset > 0.5)} 帧不在顶上、最远 {offsets.DefaultIfEmpty(0).Max():F0}";
    }

    private static void Check(string name, (double Offset, double Drawn, double Viewport, double Extent) state, int selected)
    {
        // 视口是 0 = 列表没露出来（启动器空着、没有常用的那几行），画在哪不算
        var ok = state.Viewport <= 0 || Math.Abs(state.Offset) < 0.5 && Math.Abs(state.Drawn) < 0.5 && selected <= 0;
        _failures += ok ? 0 : 1;
        Report.Append(ok ? "- ok " : "- **不对** ")
            .Append($"{name}：位置 {state.Offset:F1}、画出来 {state.Drawn:F1}、选中第 {selected} 条、视口 {state.Viewport:F0}、内容 {state.Extent:F0}\n");
    }
}
