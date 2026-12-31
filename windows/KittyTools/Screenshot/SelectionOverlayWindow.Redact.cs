// 截图遮罩里的一键打码（PLAN-v18 S17，mac ee303f55）：打码工具托盘最后的「自动」。识出选区里的字（OcrService，看的是屏幕上现在的样子），
// 手机号、邮箱、银行卡号、身份证号、密钥（折了行的整段盖）各加一块普通打码标注（托盘上打码现在的样式：选着涂黑就是涂黑），一起记一步撤销；
// 找哪几段、换成哪几块在 Core Redaction。
// 识字途中：选区变了这次作废；拖着标注就等松手再落；出图（拷贝、存储、钉、贴进 App）、识字、翻译先响一声、说「正在打码，稍等再出图」
// （RefusedByRedaction，mac output；出图的三条路在 ScreenshotSession.CopySelectionAsync / SaveSelectionAsync 和 PinSelectionAsync 开头拦）；
// 漏过去的，ScreenshotSession.SelectionPngAsync 等 RedactionDone。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    private Task? _redaction;

    /// <summary>正在识字找要打码的：出图之前等它。</summary>
    public Task RedactionDone => _redaction ?? Task.CompletedTask;

    /// <summary>一键打码还在识字：等它落下再出图、识字、翻译，不然号码先出去了。</summary>
    internal bool RefusedByRedaction()
    {
        if (_redaction is not { IsCompleted: false })
        {
            return false;
        }

        Beep();
        Flash(T("正在打码，稍等再出图"), 1500);
        Announce(T("正在打码，稍等再出图"));
        return true;
    }

    private void AutoRedact()
    {
        if (_redaction is { IsCompleted: false } || _translating || IsDraggingAnnotation || !_session.HasSelection ||
            _session.SelectionScreen != _screen || RefusedBySpan())
        {
            return;
        }

        _redaction = RedactAsync();
    }

    private async Task RedactAsync()
    {
        CommitText();
        var style = ShownStyle;
        var selection = _session.Selection;
        var rect = ScreenshotOutput.SelectionPixels(_screen, selection);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width < 8 || height < 8)
        {
            return;
        }

        var crop = _screen.Crop(rect);
        var (patch, original) = (_translatedPatch, _showingOriginal);
        // 找的时候、打好了都只播报；没找到、识字失败才在顶上说一句（mac autoRedact）
        Announce(T("正在找要打码的内容"));
        string reason;
        try
        {
            var (_, lines) = await OcrService.RecognizeAsync(crop, width, height, joined: false);
            // 正拖着标注就等松手再落：中途改了列表，松手记的那一步撤销会把打码一起撤掉
            while (IsDraggingAnnotation)
            {
                await Task.Delay(50);
            }

            // 选区挪了、截图收起了，或者这一会儿图上换了内容（盖上译文、换回原文）：位置对不上，这次作废
            if (_session.SelectionScreen != _screen || _session.Selection != selection || _translatedPatch != patch || _showingOriginal != original)
            {
                return;
            }

            var area = new RectD(rect.Left, rect.Top, width, height);
            var boxes = Redaction.Boxes(lines).Select(box => box.Offset(rect.Left, rect.Top));
            var existing = _document.Items.Where(item => item.Kind == AnnotationKind.Mosaic).Select(item => item.Rect);
            var areas = Redaction.Areas(boxes, area, existing, 3 * _scale, 2 * _scale);
            Log.Info($"screenshot.auto-redact count={areas.Count}");
            if (areas.Count > 0)
            {
                _document.Commit(_document.Items.Concat(
                    areas.Select(box => new Annotation { Kind = AnnotationKind.Mosaic, Rect = box, Style = style }).ToList()));
                _document.SelectedId = null;
                UpdateToolbarChrome();
                _canvas.Invalidate();
                Announce(T("已打码 {0} 处", areas.Count));
                return;
            }

            reason = T("没找到要打码的内容");
        }
        catch (Exception ex)
        {
            Log.Warn($"screenshot.auto-redact-failed {ex.GetType().Name}");
            reason = T("识字失败，没有打码");
        }

        Flash(reason, 1500);
        Announce(reason);
    }
}
