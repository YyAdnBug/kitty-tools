// 录音卡的波形图（PLAN-v43 R231 / C3，mac AudioRecorder.waveform）：200 × 125（按 2 倍出图），HUD 不透明的底色上一排 HUD 字色的竖条
// （宽 3、间隔 2、左右各留 14，竖直居中、最高图高的 56%，高度按 dB：RecorderRules.MeterHeight），包络来自录音时攒下的电平（Core/AudioLevels）。
// 用 Win2D 画、编成 PNG 交给角落卡（ScreenshotCard.ShowFile 的 poster）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Windows.Storage.Streams;

namespace KittyTools;

internal static class Waveform
{
    private const float Width = 200;
    private const float Height = 125;

    public static async Task<byte[]?> PosterAsync(IReadOnlyList<float> envelope)
    {
        try
        {
            const float bar = 3;
            const float gap = 2;
            const float margin = 14;
            var count = (int)((Width - 2 * margin + gap) / (bar + gap));
            var left = (Width - count * (bar + gap) + gap) / 2;
            var tallest = Math.Round(Height * 0.56);
            var levels = AudioLevels.Resample(envelope.Count == 0 ? new float[] { -120 } : envelope, count);
            using var target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), Width, Height, 192);
            using (var session = target.CreateDrawingSession())
            {
                session.Clear(Theme.Shot.HudBackground);
                for (var index = 0; index < levels.Length; index++)
                {
                    var height = (float)RecorderRules.MeterHeight(levels[index], tallest);
                    session.FillRoundedRectangle(
                        left + index * (bar + gap), (Height - height) / 2, bar, height,
                        bar / 2, Math.Min(bar, height) / 2, Theme.Shot.HudText);
                }
            }

            using var stream = new InMemoryRandomAccessStream();
            await target.SaveAsync(stream, CanvasBitmapFileFormat.Png);
            var bytes = new byte[stream.Size];
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch (Exception ex)
        {
            Log.Warn($"audio.waveform-failed {ex.GetType().Name}");
            return null;
        }
    }
}
