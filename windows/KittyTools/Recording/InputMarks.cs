// 点按圈和按键胶囊长什么样（PLAN-v52 复查，照 mac Screenshot/InputOverlay.swift 的 mark、applyKeysSkin、keysText）：盖在屏上的小窗口
// （InputOverlay）和录制线程（WgcRecorder，录单个窗口时往画面里补画）共用这一份。坐标是屏幕物理像素，画到哪由 ds.Transform 定；
// 尺寸写的是 DIP，乘那块屏的缩放。哪条线程都能调：只读传进来的值。
using System.Numerics;
using System.Text;
using KittyTools.Core;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Text;
using Windows.UI;

namespace KittyTools;

/// <summary>
/// 胶囊此刻的内容；每按一个键换一份、不改旧的（录制线程可能正拿着）。TextWidth 是那行字多宽（DIP），BottomInset 是底边离被录区域底边多远（物理像素），
/// Stroke / StrokeWidth 是内描边（高对比度时加深，只能在 UI 线程上问系统）。
/// </summary>
internal sealed record KeyBar(
    IReadOnlyList<KeyToken> Tokens, long ShownAt, long PressedAt, double TextWidth, int BottomInset, Color Stroke, double StrokeWidth);

/// <summary>这一刻要画的：几个圈、胶囊（没有是 null），那块屏的缩放、强调色。</summary>
internal sealed record InputState(
    IReadOnlyList<(ClickRing Ring, RingLook Look)> Rings, KeyBar? Bar, KeysLook BarLook, double Scale, Color Accent);

internal static class InputMarks
{
    /// <summary>画出来的东西伸到圈心、胶囊的框外面多远（DIP）：扩到头的涟漪连投影，胶囊的投影。窗口按它留边。</summary>
    public const double RingReach = 60;

    public const double BarReach = 34;

    private static readonly Color Black = Color.FromArgb(255, 0, 0, 0);

    /// <summary>都画上（录制线程用）：region 是被录的那一块此刻在屏幕上的框，伸出它的裁掉（同屏上）；胶囊压在圈上面。</summary>
    public static void Draw(CanvasDrawingSession ds, InputState state, PixelRect region)
    {
        using var clip = ds.CreateLayer(1, Outset(region, 0));
        foreach (var (ring, look) in state.Rings)
        {
            DrawRing(ds, ring, look, state.Scale, state.Accent);
        }

        if (state.Bar is { } bar)
        {
            DrawBar(ds, bar, state.BarLook, BarFrame(bar, region, state.Scale), state.Scale);
        }
    }

    // ---- 圈

    /// <summary>左键是实心圆盘，右键和别的键是空心环（形状就分得开，不只靠颜色）；松开后圆盘下面多一圈往外扩的涟漪。</summary>
    public static void DrawRing(CanvasDrawingSession ds, ClickRing ring, RingLook look, double scale, Color accent)
    {
        var center = new Vector2(ring.X + 0.5f, ring.Y + 0.5f);
        if (look.Ripple > 0)
        {
            DrawMark(ds, center, filled: false, 2, (float)(look.Ripple * scale), (float)look.Alpha, accent);
        }

        var disc = ring.Button == 0;
        DrawMark(ds, center, disc, disc ? 2 : 3, (float)(look.Scale * scale), (float)look.Alpha, accent);
    }

    /// <summary>
    /// 一个圈：外面一圈 1.5 的白边带软阴影（和强调色相近、很亮、很暗的底上都分得出来），里面 line 宽的强调色圈；实心的填掺了 30% 白的强调色、
    /// 0.5 不透明。阴影只跟着圈那一环走，不从圆盘的填充里透出来（mac 的 shadowPath 同样只给一环）。
    /// </summary>
    private static void DrawMark(CanvasDrawingSession ds, Vector2 center, bool filled, float line, float size, float alpha, Color accent)
    {
        const float Radius = (float)RecordingOverlay.RingDiameter / 2;
        const float Halo = 1.5f;
        var reach = (Radius + Halo + 14) * size;
        using var layer = alpha < 1
            ? ds.CreateLayer(Math.Max(0, alpha), new Windows.Foundation.Rect(center.X - reach, center.Y - reach, 2 * reach, 2 * reach))
            : null;
        using (var band = new CanvasCommandList(ds))
        {
            using (var inner = band.CreateDrawingSession())
            {
                inner.DrawCircle(center, (Radius - (line - Halo) / 2) * size, Black, (line + Halo) * size);
            }

            using var shadow = new ShadowEffect { Source = band, BlurAmount = 4 * size, ShadowColor = Color.FromArgb(115, 0, 0, 0) };
            ds.DrawImage(shadow, 0, size);
        }

        ds.DrawCircle(center, (Radius + Halo / 2) * size, Color.FromArgb(230, 255, 255, 255), Halo * size);
        var radius = (Radius - line / 2) * size;
        if (filled)
        {
            static byte Lighter(byte channel) => (byte)Math.Round(channel + (255 - channel) * 0.3);
            ds.FillCircle(center, radius, Color.FromArgb(128, Lighter(accent.R), Lighter(accent.G), Lighter(accent.B)));
        }

        ds.DrawCircle(center, radius, accent, line * size);
    }

    // ---- 胶囊

    public static PixelRect BarFrame(KeyBar bar, PixelRect region, double scale)
        => RecordingOverlay.KeysFrame(
            (Math.Ceiling(bar.TextWidth) + 2 * RecordingOverlay.KeysPadding) * scale, region.Bottom - bar.BottomInset, region, scale);

    /// <summary>
    /// 两端半圆的深色胶囊（HUD 的描边和阴影，底不透明：它要录进视频，半透明会透出画面里的字），一行字居中；放不下时整行缩小
    /// （RecordingOverlay.KeysTextScale）。
    /// </summary>
    public static void DrawBar(CanvasDrawingSession ds, KeyBar bar, KeysLook look, PixelRect frame, double scale)
    {
        var (unit, alpha) = ((float)scale, (float)Math.Clamp(look.Alpha, 0, 1));
        var center = new Vector2(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);
        using var layer = alpha < 1 ? ds.CreateLayer(alpha, Outset(frame, (float)(BarReach * scale))) : null;
        var before = ds.Transform;
        ds.Transform = Matrix3x2.CreateScale((float)look.Scale, center) * before;

        var radius = frame.Height / 2f;
        using (var body = new CanvasCommandList(ds))
        {
            using (var inner = body.CreateDrawingSession())
            {
                inner.FillRoundedRectangle(Outset(frame, 0), radius, radius, Black);
            }

            using var shadow = new ShadowEffect { Source = body, BlurAmount = 9 * unit, ShadowColor = Color.FromArgb(89, 0, 0, 0) };
            ds.DrawImage(shadow, 0, 6 * unit);
        }

        ds.FillRoundedRectangle(Outset(frame, 0), radius, radius, HudParts.Solid);
        // 描边画在线的正中：内描边往里让半个线宽，外圈（black 0.5、0.5 宽）往外让
        var stroke = (float)bar.StrokeWidth * unit;
        ds.DrawRoundedRectangle(Outset(frame, -stroke / 2), radius - stroke / 2, radius - stroke / 2, bar.Stroke, stroke);
        var outer = 0.5f * unit;
        ds.DrawRoundedRectangle(Outset(frame, outer / 2), radius + outer / 2, radius + outer / 2, Theme.Shot.HudOutline, outer);

        using var text = Layout(ds, bar.Tokens, unit);
        var fit = (float)RecordingOverlay.KeysTextScale(bar.TextWidth, frame.Width / scale);
        if (fit < 1)
        {
            ds.Transform = Matrix3x2.CreateScale(fit, center) * ds.Transform;
        }

        ds.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
        ds.DrawTextLayout(
            text, MathF.Round(center.X - (float)text.LayoutBounds.Width / 2), MathF.Round(center.Y - (float)text.LayoutBounds.Height / 2), HudParts.Text);
        ds.Transform = before;
    }

    private static Windows.Foundation.Rect Outset(PixelRect frame, float by)
        => new(frame.X - by, frame.Y - by, frame.Width + 2 * by, frame.Height + 2 * by);

    /// <summary>那行字多宽（DIP；画的时候按缩放等比放大）。</summary>
    public static double TextWidth(IReadOnlyList<KeyToken> tokens)
    {
        using var layout = Layout(CanvasDevice.GetSharedDevice(), tokens, 1);
        return layout.LayoutBounds.Width;
    }

    /// <summary>排那行字：记号之间空一格；连着按了 n 次的后面跟「×n」（小一号、次要的灰）。</summary>
    private static CanvasTextLayout Layout(ICanvasResourceCreator creator, IReadOnlyList<KeyToken> tokens, float unit)
    {
        var text = new StringBuilder();
        var counts = new List<(int Start, int Length)>();
        foreach (var token in tokens)
        {
            if (text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(token.Name);
            if (token.Count > 1)
            {
                var count = $"×{token.Count}";
                counts.Add((text.Length, count.Length));
                text.Append(count);
            }
        }

        using var format = new CanvasTextFormat
        {
            FontFamily = WindowsVersions.FontFor("Segoe UI Variable"),
            FontSize = 24 * unit,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            WordWrapping = CanvasWordWrapping.NoWrap,
        };
        var layout = new CanvasTextLayout(creator, text.ToString(), format, 100_000, 1_000);
        foreach (var (start, length) in counts)
        {
            layout.SetFontSize(start, length, 18 * unit);
            layout.SetColor(start, length, HudParts.Secondary);
        }

        return layout;
    }
}
