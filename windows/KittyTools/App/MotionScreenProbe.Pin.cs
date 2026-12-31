// 屏上逐帧自检（MotionScreenProbe）的钉图、晾衣绳那几段（PLAN-v65）：钉图弹出来、去掉边框和阴影、全部隐藏 / 显示、关闭全部、撤销放回；
// 晾衣绳叫出来、悬停抬起 / 放下、结果角标、空格大图从卡片长出来 / 缩回去、整排收起。看什么、期望多少写在 PLAN-v65 §4。
// 角落缩略图、挂上来摆的那一下有自己的自检（--overlay-screen-test 的 card、--clothesline-screen-test）。
// 不发按键、不动鼠标；图是自己画的两块色块，记进测试档的截图历史。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Windows.Graphics;

namespace KittyTools;

internal static partial class MotionScreenProbe
{
    private static async Task PinAsync()
    {
        var display = Displays.AtCursor();
        int Px(double dip) => (int)Math.Round(dip * display.Scale);
        var ground = _backdrop;
        _subject = IntPtr.Zero;
        var (width, height) = (Px(360), Px(220));
        var (left, top) = (_work.Left + (_work.Width - width) / 2, _work.Top + (_work.Height - height) / 2);
        var png = await SolidPngAsync(width, height, 60, 110, 220);
        var first = new PixelBounds(left, top, left + width, top + height);
        var second = new PixelBounds(first.Left + Px(60), first.Top + Px(50), first.Right + Px(60), first.Bottom + Px(50));
        var area = Inflate(new RectInt32(left, top, width + Px(60), height + Px(50)), Px(50), Px(50), Px(50), Px(50));
        var framed = SettingsService.Current.PinHidesFrame;
        try
        {
            await SegmentAsync("pin-01-pop", area, () => PinHost.Show(png, first), 900);
            // 后面几段钉图已经在屏上：底板别再提到它上面（同 calm）
            _backdrop = null;
            await SegmentAsync("pin-02-frame-off", area, () => PinHost.SetHidesFrame(true), 500);
            await SegmentAsync("pin-03-frame-on", area, () => PinHost.SetHidesFrame(false), 500);
            PinHost.Show(png, second);
            await Task.Delay(900);
            await SegmentAsync("pin-04-hide-all", area, PinHost.ToggleHidden, 500);
            await SegmentAsync("pin-05-show-all", area, PinHost.ToggleHidden, 500);
            await SegmentAsync("pin-06-close-all", area, PinHost.CloseAllByUser, 600);
            await SegmentAsync("pin-07-undo", area, PinHost.Undo, 700);
            await SegmentAsync("pin-08-close", area, PinHost.CloseAll, 600);
        }
        finally
        {
            PinHost.CloseAll();
            PinHost.SetHidesFrame(framed);
            _backdrop = ground;
        }

        await ClotheslineAsync(display, png, first);
    }

    private static async Task ClotheslineAsync(Displays.Display display, byte[] png, PixelBounds frame)
    {
        var settings = SettingsService.Current;
        var (placement, keeps, ground) = (settings.ShotPlacement, settings.ShotHistory, _backdrop);
        (settings.ShotPlacement, settings.ShotHistory) = ("clothesline", true);
        // 卡片小窗、大图不进录屏：放行，不然停稳以后（不在绳子那一层里画了）录不到
        Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", "1");
        try
        {
            _ = ShotHistory.RecordAsync(png, frame.Width, frame.Height, display.Scale, ShotKind.Shot, frame: frame);
            Clothesline.Peg(png, frame);
            // 摆完、自己收起
            for (var waited = 0; waited < 8000 && (waited < 3000 || Clothesline.ShownForProbe); waited += 100)
            {
                await Task.Delay(100);
            }

            var strip = new RectInt32(_work.Left, _work.Top, _work.Width / 2, (int)Math.Round(180 * display.Scale));
            _backdrop = ground;
            await SegmentAsync("pin-11-line-in", strip, Clothesline.Toggle, 1500);
            _backdrop = null;
            if (Clothesline.CardForProbe is not { } card)
            {
                Report.Append("\npin：晾衣绳没出来，后面几段跳过。\n");
                return;
            }

            await SegmentAsync("pin-12-hover", strip, () => card.SetHover(true), 500);
            await AgainAsync();
            card.SetHover(true);
            await Task.Delay(500);
            await SegmentAsync("pin-13-unhover", strip, () => card.SetHover(false), 400);
            await AgainAsync();
            await SegmentAsync("pin-14-badge", strip, () => card.ShowResult(null, hold: true), 1900);
            await AgainAsync();
            var whole = new RectInt32(_work.Left, _work.Top, _work.Width, _work.Height);
            await SegmentAsync("pin-15-preview-in", whole,
                () => ClotheslinePreview.Show(card.Item, display, _work.Top + (int)Math.Round(180 * display.Scale)), 900);
            ClotheslinePreview.Close();
            await AgainAsync();
            ClotheslinePreview.Show(card.Item, display, _work.Top + (int)Math.Round(180 * display.Scale));
            await Task.Delay(700);
            await SegmentAsync("pin-16-preview-out", whole, () => ClotheslinePreview.Close(animated: true), 500);
            await AgainAsync();
            await SegmentAsync("pin-17-line-out", strip, () => Clothesline.Hide(), 500);
        }
        finally
        {
            _backdrop = ground;
            Clothesline.Stop();
            Environment.SetEnvironmentVariable("KITTY_HUD_CAPTURE", null);
            (settings.ShotPlacement, settings.ShotHistory) = (placement, keeps);
        }

        // 叫出来只留 2.5 秒（指针不在绳子上）：每一段前重新叫一次，等它掉下来停稳
        static async Task AgainAsync()
        {
            if (Clothesline.ShownForProbe)
            {
                Clothesline.Hide(animated: false);
            }

            Clothesline.Toggle();
            await Task.Delay(1300);
        }
    }

    /// <summary>一整块颜色、外面一圈白的 PNG（和底板的绿差得多）。</summary>
    private static async Task<byte[]> SolidPngAsync(int width, int height, byte red, byte green, byte blue)
    {
        var pixels = new byte[width * height * 4];
        for (var index = 0; index < width * height; index++)
        {
            var (x, y) = (index % width, index / width);
            var edge = x == 0 || y == 0 || x == width - 1 || y == height - 1;
            (pixels[index * 4], pixels[index * 4 + 1], pixels[index * 4 + 2], pixels[index * 4 + 3]) =
                edge ? ((byte)255, (byte)255, (byte)255, (byte)255) : (blue, green, red, (byte)255);
        }

        return await ImageCodec.BgraToPngAsync(width, height, pixels) ?? throw new InvalidOperationException("png");
    }
}
