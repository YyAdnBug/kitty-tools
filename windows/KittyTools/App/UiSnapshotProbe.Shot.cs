// --ui-snapshots 里截图这一族第五十版新加的几张（PLAN-v50）：不透明、涂黑的托盘，识字 / 翻译 ▾ 的 HUD 菜单，拖开的工具栏和尺寸，在图上选字，
// 刚开截图还没框时的样子，角落卡的几种大小（小选区、长截图、录音的波形图 / 没有图），用了晾衣绳时的设置页，截图历史一条都没有。
// 遮罩照旧开在合成的冻结帧上，不抓桌面；要往截图历史里记东西的只在自检档做。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class UiSnapshotProbe
{
    /// <summary>遮罩上的几张：overlay 是合成冻结帧上那扇，选区在主屏中间，crop 是围着它的那一块。</summary>
    private static async Task RenderShotOverlayAsync(SelectionOverlayWindow overlay, PixelBounds crop, string directory)
    {
        var dip = overlay.Screen.Scale;
        // 菜单开在工具栏下面，多留一截
        var around = crop with { Bottom = Math.Min(overlay.ScreenBounds.Height, crop.Bottom + (int)(60 * dip)) };
        async Task Shoot(string name, Action show)
        {
            if (!Wanted(name))
            {
                return;
            }

            show();
            await Task.Delay(500);
            await WindowShot.SaveAsync(overlay.Handle, Path.Combine(directory, name + ".png"), around);
        }

        // 矩形第三档「不透明」：同色的实底；打码第三档「涂黑」：纯黑块、三档强弱灰掉
        await Shoot("shot-tray-opaque", () => overlay.ShowProbeAnnotations(AnnotationKind.Rectangle, option: 2));
        await Shoot("shot-tray-blackout", () => overlay.ShowProbeAnnotations(AnnotationKind.Mosaic, option: 2));
        await Shoot("shot-menu-recognize", () => overlay.ShowProbeMenu(translate: false));
        await Shoot("shot-menu-translate", () => overlay.ShowProbeMenu(translate: true));
        overlay.ShowProbeMenu(translate: null);
        await Shoot("shot-dragged", () => overlay.ShowProbeDragged(true));
        overlay.ShowProbeDragged(false);
        await Shoot("shot-pick-text", () => overlay.ShowProbePickedText(SampleLines(overlay.ProbeSelection, dip), selected: 1));
        overlay.CloseProbePickedText();
    }

    /// <summary>三行假的识字结果（选区里的像素），够看词框、选中的底。</summary>
    private static List<OcrLine> SampleLines(RectD area, double dip)
    {
        var lines = new List<OcrLine>();
        foreach (var text in new[] { "Kitty Tools 在图上选字", "drag to pick the words", "合计 1,234.50 元" })
        {
            var words = new List<OcrWord>();
            var x = area.Width * 0.08;
            var y = area.Height * (0.2 + (lines.Count * 0.2));
            foreach (var word in text.Split(' '))
            {
                words.Add(new OcrWord(word, new RectD(x, y, word.Length * 14 * dip, 22 * dip)));
                x = words[^1].Box.Right + (8 * dip);
            }

            lines.Add(new OcrLine(text, RectD.FromLtrb(words[0].Box.X, y, words[^1].Box.Right, words[^1].Box.Bottom), words));
        }

        return lines;
    }

    /// <summary>刚开截图、还没框：整块压暗、提示卡。提示 3 秒后自己淡出，早点拍。</summary>
    private static async Task RenderShotIdleAsync(string directory)
    {
        if (!Wanted("shot-idle") || ScreenshotSession.StartProbe(new List<FrozenScreen> { ScreenCapture.Synthetic() }) is not { } session)
        {
            return;
        }

        await Task.Delay(1200);
        await WindowShot.SaveAsync(session.Overlays[0].Handle, Path.Combine(directory, "shot-idle.png"));
        ScreenshotSession.FinishCurrent();
    }

    /// <summary>角落卡的几种大小：很小的选区（不放大，放不下按钮的不画）、长截图（露开头那一屏）、录音（波形图 / 没有图）。</summary>
    private static async Task RenderShotCardsAsync(byte[] sample, string directory)
    {
        async Task Shoot(string name, Func<Task> show, bool hover)
        {
            if (!Wanted(name))
            {
                return;
            }

            await show();
            await Task.Delay(1200);
            if (hover)
            {
                ScreenshotCard.HoverForProbe();
                await Task.Delay(400);
            }

            await WindowShot.SaveAsync(ScreenshotCard.HandleForProbe, Path.Combine(directory, name + ".png"));
            ScreenshotCard.CloseForProbe();
        }

        await Shoot("shot-card-small", () =>
        {
            ScreenshotCard.Show(sample, new PixelBounds(200, 200, 290, 260));
            return Task.CompletedTask;
        }, hover: true);
        await Shoot("shot-card-long", async () =>
            ScreenshotCard.Show(await SamplePngAsync(400, 3000), new PixelBounds(200, 200, 600, 500)), hover: false);
        if (!Paths.IsTestProfile)
        {
            return;
        }

        // 不是真的录音：只看卡片长什么样（时长读不出来就不写）
        var audio = Path.Combine(Path.GetTempPath(), "kitty-probe.m4a");
        if (!File.Exists(audio))
        {
            await File.WriteAllBytesAsync(audio, Array.Empty<byte>());
        }

        var envelope = Enumerable.Range(0, 200).Select(index => (float)(-45 + (40 * Math.Abs(Math.Sin(index / 9.0))))).ToArray();
        await Shoot("shot-card-audio", async () =>
            _ = await ScreenshotCard.LandAsync(audio, ShotKind.Audio, null, await Waveform.PosterAsync(envelope)), hover: false);
        await Shoot("shot-card-audio-plain", () =>
        {
            ScreenshotCard.ShowFile(audio, ShotKind.Audio);
            return Task.CompletedTask;
        }, hover: true);
    }

    /// <summary>设置 › 截图：「截完图放哪」选了晾衣绳时露出来的「叫出晾衣绳」，和「高级」里能动的「停多久」。只在自检档改设置。</summary>
    private static async Task RenderShotSettingsAsync(SettingsWindow settings, bool dark, string directory)
    {
        if (!Paths.IsTestProfile || !Wanted("settings-shot"))
        {
            return;
        }

        var placement = SettingsService.Current.ShotPlacement;
        SettingsService.Current.ShotPlacement = "clothesline";
        foreach (var (sub, name) in new (string?, string)[] { (null, "settings-shot-clothesline"), ("advanced", "settings-shot-clothesline-advanced") })
        {
            settings.AppWindow.MoveAndResize(new RectInt32(8, 8, 1000, 2200));
            settings.OpenSubpageForProbe("screenshot", sub);
            await Task.Delay(400);
            await RenderWindowAsync(settings, name, dark, directory);
        }

        SettingsService.Current.ShotPlacement = placement;
        settings.OpenSubpageForProbe("general", null);
    }

    /// <summary>截图历史一条都没有：猫趴在窗口底边（自检档里头一次才有这个样子）。</summary>
    private static async Task RenderEmptyShotHistoryAsync(bool dark, string directory)
    {
        if (ShotHistory.Instance is { Items.Count: 0 } && ShotHistoryWindow.OpenForProbe() is { } window)
        {
            await RenderWindowAsync(window, "shot-history-empty", dark, directory);
            window.Close();
        }
    }
}
