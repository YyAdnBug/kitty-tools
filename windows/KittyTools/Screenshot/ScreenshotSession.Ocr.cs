// 截图页里的翻译、识字要跟着这一次截图走的东西（PLAN-v64，mac RegionSelector.translateTarget）：几块屏的遮罩共用一份。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class ScreenshotSession
{
    /// <summary>截图翻译译成什么语言（null = 自动）：开始时照翻译浮窗上选的，在截图页里换了只管这一次截图，不改设置。</summary>
    internal Lang? TranslateTarget { get; set; } = Langs.FromCode(SettingsService.Current.TranslateTarget);

    /// <summary>
    /// 对照原图改字（识字 ▾，mac AppDelegate proofread）：图拿到就收起截图，只认行、不拷贝，在 TextProofWindow 里改好了再拷。
    /// </summary>
    public async Task ProofreadSelectionAsync()
    {
        if (!HasSelection || !TryBeginOutput())
        {
            return;
        }

        Outcome = "ocr";
        try
        {
            var png = await SelectionPngAsync();
            var decoded = png is null ? null : await ImageCodec.PngToBgraAsync(png);
            if (_finished)
            {
                return;
            }

            Finish();
            if (png is null || decoded is not { } image)
            {
                NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
                return;
            }

            if (!OcrService.HasEngine)
            {
                NoticeHost.Show(
                    T("没装中文识字组件"),
                    T("设置 › 时间和语言 › 语言和区域 › 中文 › 语言选项 › 光学字符识别"),
                    NoticeTone.Warning,
                    NoticeActions.SystemSettings("ms-settings:regionlanguage"));
                return;
            }

            var (_, lines) = await OcrService.SayIfSlowAsync(OcrService.RecognizeAsync(image.Bgra, image.Width, image.Height, joined: false));
            if (lines.Count == 0)
            {
                NoticeHost.Show(T("没有识别到文字"), string.Empty, NoticeTone.Warning);
                return;
            }

            OcrService.HideSlowNotice();
            await TextProofWindow.ShowAsync(png, image.Width, image.Height, lines);
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.proof-failed", ex);
            NoticeHost.Show(T("文字识别失败"), T("请重试"), NoticeTone.Error);
        }

        Finish();
    }
}
