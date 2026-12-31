// 浮层逐帧自检（OverlayScreenProbe）里截图识字、翻译盖回原图那几段（PLAN-v64 §7 的期望值）：扫光、译文贴上去、卡片长出来、
// 换成列着字的卡片（原地换、不重放）、看原文来回切、翻译 ▾ 的菜单、图上选字。KITTY_OVERLAY_ONLY=ocr 只跑这一段。
// 都是摆出来的样子：不识字、不联网。长截图面板（高度数字、纸带、接缝）看 scroll 那一段。
using KittyTools.Core;
using Windows.Graphics;

namespace KittyTools;

internal static partial class OverlayScreenProbe
{
    private static async Task OcrAsync()
    {
        var (screen, monitor) = GroundFrozen();
        // 选区是主屏中间 0.3–0.7 × 0.25–0.6：译文卡片在它上面、工具栏和菜单在它下面，都要抓得到
        var area = new RectInt32(monitor.Left + monitor.Width / 4, monitor.Top + monitor.Height / 20, monitor.Width / 2, monitor.Height * 8 / 10);
        SelectionOverlayWindow? overlay = null;
        await RecordAsync("ocr", "识字和翻译盖回原图", area, async take =>
        {
            try
            {
                overlay = ScreenshotSession.StartSynthetic(screen);
                await Task.Delay(1200);
                await take.Step("1-扫光", () => overlay?.ShowProbeSweep(true), 2400);
                await take.Step("2-译文贴上", () =>
                {
                    overlay?.ShowProbeSweep(false);
                    overlay?.ShowProbeCover();
                }, 700);
                await take.Step("3-卡片出现", () => overlay?.ShowProbeTranslationCard(leftovers: false), 900);
                await take.Step("4-换成列着字的", () => overlay?.ShowProbeTranslationCard(leftovers: true), 700);
                await take.Step("5-看原文", () => overlay?.ToggleOriginal(), 700);
                await take.Step("6-看译文", () => overlay?.ToggleOriginal(), 700);
                await take.Step("7-翻译菜单", () => overlay?.ShowProbeMenu(translate: true), 700);
                await take.Step("8-菜单收起", () => overlay?.ShowProbeMenu(translate: null), 400);
                await take.Step("9-图上选字", () => overlay?.ShowProbePickedText(
                    new[] { new OcrLine("Kitty", new RectD(40, 40, 200, 30), new[] { new OcrWord("Kitty", new RectD(40, 40, 200, 30)) }) }, selected: null), 600);
            }
            finally
            {
                ScreenshotSession.FinishCurrent();
            }
        });
    }

    /// <summary>
    /// 遮罩和「识别中…」：交给翻译浮窗的那条路是认完才收遮罩，提示要在遮罩上面；识字并拷贝是先收遮罩再认，提示要在收起后约 0.3 秒出来。
    /// 识字拿等一会儿代替，只看提示和遮罩的先后。
    /// </summary>
    private static async Task SlowReadAsync()
    {
        var (screen, monitor) = GroundFrozen();
        var area = new RectInt32(monitor.Left + monitor.Width / 4, monitor.Top, monitor.Width / 2, monitor.Height * 4 / 10);
        static async Task<bool> Wait(int milliseconds)
        {
            await Task.Delay(milliseconds);
            return true;
        }

        static async Task ReadAsync(int milliseconds)
        {
            await OcrService.SayIfSlowAsync(Wait(milliseconds));
            OcrService.HideSlowNotice();
        }

        await RecordAsync("slowread", "遮罩和「识别中…」", area, async take =>
        {
            try
            {
                ScreenshotSession.StartSynthetic(screen);
                await Task.Delay(1200);
                await take.Step("1-遮罩开着时认", () => _ = ReadAsync(900), 1500);
                await take.Step("2-收了遮罩再认", () =>
                {
                    ScreenshotSession.FinishCurrent();
                    _ = ReadAsync(900);
                }, 1500);
            }
            finally
            {
                ScreenshotSession.FinishCurrent();
            }
        });
    }
}
