// 晾衣绳的绳子、夹子和正在摆的卡（块 4 复查 C1 C2，主会话拍板：用 ReminderGlow 那套 Win32 分层窗口垫一层）：
// 一扇点穿、不激活的分层窗口（UpdateLayeredWindow，32 位预乘 alpha），盖在那一排卡片小窗**上面**，宽 = 那块屏的工作区、
// 高 = ClotheslineLayout.PanelHeight。每次重画：
// ① 绳子（mac ClotheslineView.rope：1.5 宽墨色圆头线 + 底下一道 +1 宽、往下偏 2.5、black 0.16 的影 + 上沿 0.5 宽 white 0.35 的高光）；
// ② 静止的卡片那一块挖空（卡片是下面那扇不透明的小窗，绳子从它后面穿过去）；
// ③ 正在摆 / 正在取下的卡：小窗转不了，把它的快照（ClotheslineCard.CaptureFaceAsync）连投影一起转着画在这里
//    （下面那扇小窗按转过的形状裁小、整个被快照盖住，点它照样点在小窗上）；挂上来那一下的结果角标也画在它上面、照样弹出来（Badge）；
// ④ 每张卡的弹簧夹（mac PegArt 照画：夹腿左亮右暗的渐变、细边、竖高光，金属弹簧圈和弹簧臂，往右下投一点影），盖在卡片上面。
// 只在动着的时候逐帧重画（Clothesline 的 OnFrame），静下来画一次就不动。
// 不设「不进录屏」（这台机器上设了它的分层窗口连屏幕上都不显示，见 ReminderGlow）：拍屏之前藏起来（ScreenCapture 调 HideForCapture），
// 录屏、录音时不出来（卡片照旧不进录屏，只是那几秒没有绳子）。
// ponytail: 每帧把整块画面从显卡读回来再交给系统（4K 一帧约 6 MB），只在弹簧没静下来的一两秒里这么做；要省就换 DirectComposition。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI.Xaml;
using Windows.Graphics.DirectX;
using Windows.UI;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace KittyTools;

/// <summary>
/// 分层窗口这一帧要画的一张卡（DIP，原点 = 工作区左上；Rect 是没转之前的框）：Lift 是悬停抬起来多少（0–1），
/// Badge 是摆着的时候右上角的结果角标。
/// </summary>
internal readonly record struct ClotheslineLayerCard(
    RectD Rect, double PivotX, double PivotY, double PegX, double PegY, double Angle, Color Peg,
    CanvasBitmap? Face, double Opacity, double Lift = 0, ClotheslineLayerBadge? Badge = null);

/// <summary>摆着的卡上那枚结果角标这一帧的样子（图由 ClotheslineLayer.Badge 画好、卡片拿着）。</summary>
internal readonly record struct ClotheslineLayerBadge(CanvasBitmap Image, double Scale, double Opacity);

internal static unsafe partial class ClotheslineLayer
{
    private const uint WsPopup = 0x80000000;
    private const uint ExStyle = 0x00000008 /* TOPMOST */ | 0x00000080 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */ |
                                 0x00080000 /* LAYERED */ | 0x00000020 /* TRANSPARENT：点穿 */;

    private const string ClassName = "KittyTools.ClotheslineLayer";
    private const uint UlwAlpha = 0x2;

    /// <summary>卡片的圆角（Windows 11 的窗口圆角，下面那扇小窗是 DWM 画的圆角）。</summary>
    private const float CardCorner = 8;

    private static readonly delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT> ProcPtr = &Proc;
    private static readonly Dictionary<uint, CanvasRenderTarget> Pegs = new();
    private static bool _registered;
    private static IntPtr _hwnd;

    /// <summary>截图自检：绳子、夹子这一层分层窗口（没建是 0）。</summary>
    internal static IntPtr HandleForProbe => _hwnd;
    private static bool _visible;
    private static CanvasRenderTarget? _target;
    private static byte[]? _pixels;
    private static IntPtr _memoryDc;
    private static IntPtr _bitmap;
    private static IntPtr _bits;
    private static int _width;
    private static int _height;

    public static bool IsVisible => _visible;

    /// <summary>
    /// 画一帧（UI 线程）：origin 是工作区左上（物理像素），widthDip / heightDip 是这一排多大，scale 是那块屏的缩放；
    /// ropes 是两段绳子此刻的点（DIP），cards 是挂着的每一张。画不成（显卡掉了之类）就藏起来，卡片照旧。
    /// </summary>
    public static void Draw(
        int originX, int originY, double widthDip, double heightDip, double scale,
        IReadOnlyList<IReadOnlyList<Vector2>> ropes, IReadOnlyList<ClotheslineLayerCard> cards)
    {
        try
        {
            if (!Ensure())
            {
                return;
            }

            var width = Math.Max(1, (int)Math.Ceiling(widthDip * scale));
            var height = Math.Max(1, (int)Math.Ceiling(heightDip * scale));
            if (!Resize(width, height) || _target is not { } target || _pixels is not { } pixels)
            {
                Hide();
                return;
            }

            using (var ds = target.CreateDrawingSession())
            {
                ds.Clear(Color.FromArgb(0, 0, 0, 0));
                ds.Antialiasing = CanvasAntialiasing.Antialiased;
                var toPixels = Matrix3x2.CreateScale((float)scale);
                ds.Transform = toPixels;
                DrawRopes(ds, ropes);

                // 悬停抬起来的那张：影子加深（在绳子上面、它自己那一块接着挖空）
                foreach (var card in cards.Where(item => item.Lift > 0.01))
                {
                    ds.Transform = Matrix3x2.CreateRotation((float)card.Angle, new Vector2((float)card.PivotX, (float)card.PivotY)) * toPixels;
                    DrawLift(ds, card);
                }

                ds.Transform = toPixels;
                // 静止的卡片那一块挖空：绳子从卡片后面穿过去（卡片是下面那扇小窗）
                ds.Blend = CanvasBlend.Copy;
                foreach (var card in cards.Where(item => item.Face is null))
                {
                    ds.FillRoundedRectangle(Rect(card.Rect), CardCorner, CardCorner, Color.FromArgb(0, 0, 0, 0));
                }

                ds.Blend = CanvasBlend.SourceOver;
                foreach (var card in cards.Where(item => item.Face is not null))
                {
                    ds.Transform = Matrix3x2.CreateRotation((float)card.Angle, new Vector2((float)card.PivotX, (float)card.PivotY)) * toPixels;
                    DrawFace(ds, card);
                }

                foreach (var card in cards)
                {
                    ds.Transform = Matrix3x2.CreateRotation((float)card.Angle, new Vector2((float)card.PivotX, (float)card.PivotY)) * toPixels;
                    var peg = PegImage(card.Peg);
                    var bounds = peg.Bounds;
                    // 图的原点在 (7, 20)：夹子那一点对上 PegX / PegY
                    ds.DrawImage(
                        peg, new Windows.Foundation.Rect(card.PegX - 7, card.PegY - 20, bounds.Width, bounds.Height), bounds,
                        (float)card.Opacity);
                    if (card.Badge is { } badge)
                    {
                        DrawBadge(ds, card.Rect, badge);
                    }
                }
            }

            target.GetPixelBytes(pixels.AsBuffer());
            Marshal.Copy(pixels, 0, _bits, pixels.Length);
            Present(originX, originY, width, height);
        }
        catch (Exception ex)
        {
            // 显卡掉了（驱动重置、远程桌面切换）：丢掉这一套，下一帧重建
            Log.Warn($"clothesline.layer-draw-failed {ex.GetType().Name} {ex.HResult:X8}");
            Release();
            Hide();
        }
    }

    /// <summary>收起（关掉晾衣绳、录屏开始时）。</summary>
    public static void Hide()
    {
        if (_visible && _hwnd != IntPtr.Zero)
        {
            ShowWindow(_hwnd, 0 /* SW_HIDE */);
        }

        _visible = false;
    }

    /// <summary>
    /// 拍屏之前（ScreenCapture）：露着就藏起来、等 DWM 合成完这一帧（不然冻结帧里有一根没有卡片的绳子——卡片不进截图，它进）。
    /// 晾衣绳那边下一拍发现截图遮罩开着就整个收起。
    /// </summary>
    public static void HideForCapture()
    {
        if (!_visible)
        {
            return;
        }

        Hide();
        DwmFlush();
    }

    /// <summary>把这一层提到卡片小窗上面（点了一张卡、新露出一张卡时，系统会把那扇小窗提到最上面）。</summary>
    public static void Raise()
    {
        if (_visible && _hwnd != IntPtr.Zero)
        {
            SetWindowPos(_hwnd, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 /* NOSIZE NOMOVE NOACTIVATE */);
        }
    }

    /// <summary>
    /// 停掉晾衣绳（没东西挂了、换了落点）：窗口、显卡上的画布、位图都放掉，强调色换了的夹子缓存也清掉。
    /// </summary>
    public static void Close()
    {
        Hide();
        Release();
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    /// <summary>把一张卡的快照（ClotheslineCard.CaptureFaceAsync 给的 BGRA 预乘像素）做成能画的位图。</summary>
    public static CanvasBitmap? Face(byte[] bgra, int width, int height)
    {
        try
        {
            return CanvasBitmap.CreateFromBytes(
                CanvasDevice.GetSharedDevice(), bgra, width, height, DirectXPixelFormat.B8G8R8A8UIntNormalized, 96,
                CanvasAlphaMode.Premultiplied);
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.face-failed {ex.GetType().Name}");
            return null;
        }
    }

    private static Windows.Foundation.Rect Rect(RectD rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    /// <summary>两段绳子：相邻两点的中点当锚、点当控制点（mac RopeShape，拐角才圆滑）；影、墨色、高光三遍。</summary>
    private static void DrawRopes(CanvasDrawingSession ds, IReadOnlyList<IReadOnlyList<Vector2>> ropes)
    {
        using var builder = new CanvasPathBuilder(ds);
        foreach (var points in ropes)
        {
            if (points.Count < 2)
            {
                continue;
            }

            builder.BeginFigure(points[0]);
            for (var index = 1; index < points.Count - 1; index++)
            {
                var point = points[index];
                var next = points[index + 1];
                builder.AddQuadraticBezier(point, (point + next) / 2);
            }

            builder.AddLine(points[^1]);
            builder.EndFigure(CanvasFigureLoop.Open);
        }

        using var rope = CanvasGeometry.CreatePath(builder);
        using var style = new CanvasStrokeStyle
        {
            StartCap = CanvasCapStyle.Round,
            EndCap = CanvasCapStyle.Round,
            LineJoin = CanvasLineJoin.Round,
        };
        // 墨色跟着外观（mac .primary：浅色下黑、深色下白）
        var ink = Theme.EffectiveTheme == ElementTheme.Dark ? (byte)255 : (byte)0;
        using var shadow = rope.Transform(Matrix3x2.CreateTranslation(0, (float)ClotheslineLayout.RopeShadowOffset));
        ds.DrawGeometry(
            shadow, Color.FromArgb(Alpha(ClotheslineLayout.RopeShadowInk), 0, 0, 0), (float)ClotheslineLayout.RopeWidth + 1, style);
        ds.DrawGeometry(
            rope, Color.FromArgb(Alpha(ClotheslineLayout.RopeInk), ink, ink, ink), (float)ClotheslineLayout.RopeWidth, style);
        using var highlight = rope.Transform(Matrix3x2.CreateTranslation(0, (float)ClotheslineLayout.RopeHighlightOffset));
        ds.DrawGeometry(
            highlight, Color.FromArgb(Alpha(ClotheslineLayout.RopeHighlight), 255, 255, 255),
            (float)ClotheslineLayout.RopeHighlightWidth, style);
    }

    /// <summary>
    /// 转着画的那张卡：投影（mac shotCard：black 0.28、向下 6、模糊 16）、圆角裁好的快照、一圈细边（DWM 的窗口边框）。
    /// 取下的那张带着透明度（往下坠的同时淡掉，mac 的离场过渡）。
    /// </summary>
    private static void DrawFace(CanvasDrawingSession ds, ClotheslineLayerCard card)
    {
        var rect = Rect(card.Rect);
        var opacity = (float)Math.Clamp(card.Opacity, 0, 1);
        if (SystemShadow.On)
        {
            using var mask = new CanvasCommandList(ds);
            using (var inner = mask.CreateDrawingSession())
            {
                inner.FillRoundedRectangle(rect, CardCorner, CardCorner, Color.FromArgb(255, 0, 0, 0));
            }

            using var shadow = new ShadowEffect
            {
                Source = mask,
                BlurAmount = 8,
                ShadowColor = Color.FromArgb((byte)Math.Round(71 * opacity), 0, 0, 0),
            };
            ds.DrawImage(shadow, 0, 6);
        }

        using var clip = CanvasGeometry.CreateRoundedRectangle(ds, rect, CardCorner, CardCorner);
        using (ds.CreateLayer(opacity, clip))
        {
            ds.DrawImage(card.Face!, rect, card.Face!.Bounds);
        }

        ds.DrawRoundedRectangle(rect, CardCorner, CardCorner, Color.FromArgb((byte)Math.Round(90 * opacity), 0, 0, 0), 0.5f);
    }

    /// <summary>悬停抬起来多出来的那层影（mac：black 0.28 × 0.5、模糊 22、向下 9，跟着抬起来的多少变浓）。</summary>
    private static void DrawLift(CanvasDrawingSession ds, ClotheslineLayerCard card)
    {
        using var mask = new CanvasCommandList(ds);
        using (var inner = mask.CreateDrawingSession())
        {
            inner.FillRoundedRectangle(Rect(card.Rect), CardCorner, CardCorner, Color.FromArgb(255, 0, 0, 0));
        }

        using var shadow = new ShadowEffect
        {
            Source = mask,
            BlurAmount = 11,
            ShadowColor = Color.FromArgb(Alpha(0.14 * Math.Clamp(card.Lift, 0, 1)), 0, 0, 0),
        };
        ds.DrawImage(shadow, 0, 9);
    }

    /// <summary>结果角标离卡片右上角多远（和卡片自己画的那枚对得上，ClotheslineCard.AddResult）。</summary>
    public const double BadgeInset = 6;

    /// <summary>角标那张图四边多留的一圈（投影画在里面）。</summary>
    private const double BadgeRoom = 6;

    /// <summary>画角标：以它自己的正中为轴放大缩小（mac .scale(scale: 0.4)），再跟着卡片一起转。</summary>
    private static void DrawBadge(CanvasDrawingSession ds, RectD card, ClotheslineLayerBadge badge)
    {
        var bounds = badge.Image.Bounds;
        var rect = new Windows.Foundation.Rect(
            card.Right - BadgeInset + BadgeRoom - bounds.Width, card.Y + BadgeInset - BadgeRoom, bounds.Width, bounds.Height);
        var center = new Vector2((float)(rect.X + rect.Width / 2), (float)(rect.Y + rect.Height / 2));
        var before = ds.Transform;
        ds.Transform = Matrix3x2.CreateScale((float)badge.Scale, center) * before;
        ds.DrawImage(badge.Image, rect, bounds, (float)badge.Opacity);
        ds.Transform = before;
    }

    /// <summary>
    /// 结果角标的样子（同 ClotheslineCard.AddResult 那一枚：高 22、强调色底、拷贝的是 ✓、存过的是文件夹 + 文件夹名、投影 black 0.25 半径 3 往下 1），
    /// 画成那块屏缩放的位图，四边多留 BadgeRoom。画不成交回 null（那次就没有角标）。
    /// </summary>
    public static CanvasBitmap? Badge(bool saved, string folder, double maxText, double scale)
    {
        try
        {
            var device = CanvasDevice.GetSharedDevice();
            // 同 MenuBitmaps：Win11 是 Segoe Fluent Icons，Win10 是 Segoe MDL2 Assets
            using var icon = new CanvasTextFormat
            {
                FontFamily = Environment.OSVersion.Version.Build >= 22000 ? "Segoe Fluent Icons" : "Segoe MDL2 Assets",
                FontSize = 11,
                FontWeight = saved ? Microsoft.UI.Text.FontWeights.Normal : Microsoft.UI.Text.FontWeights.Bold,
                HorizontalAlignment = CanvasHorizontalAlignment.Center,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                WordWrapping = CanvasWordWrapping.NoWrap,
            };
            using var font = new CanvasTextFormat
            {
                FontFamily = WindowsVersions.FontFor("Segoe UI Variable Text"),
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = CanvasVerticalAlignment.Center,
                WordWrapping = CanvasWordWrapping.NoWrap,
                TrimmingGranularity = CanvasTextTrimmingGranularity.Character,
                TrimmingSign = CanvasTrimmingSign.Ellipsis,
            };
            using var text = new CanvasTextLayout(device, folder, font, (float)maxText, 22);
            var textWidth = folder.Length == 0 ? 0 : Math.Min(maxText, Math.Ceiling(text.LayoutBounds.Width));
            // 左右各 8、图标 11、和文件夹名隔 4；拷贝的就是一个 22 的圆
            var width = saved ? Math.Max(22, 8 + 11 + (textWidth > 0 ? 4 + textWidth : 0) + 8) : 22;
            var body = new Windows.Foundation.Rect(BadgeRoom, BadgeRoom, width, 22);
            var image = new CanvasRenderTarget(
                device, (float)(width + BadgeRoom * 2), (float)(22 + BadgeRoom * 2), (float)(96 * Math.Max(1, scale)));
            using var ds = image.CreateDrawingSession();
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
            using (var mask = new CanvasCommandList(ds))
            {
                using (var inner = mask.CreateDrawingSession())
                {
                    inner.FillRoundedRectangle(body, 11, 11, Color.FromArgb(255, 0, 0, 0));
                }

                using var shadow = new ShadowEffect { Source = mask, BlurAmount = 1.5f, ShadowColor = Color.FromArgb(Alpha(0.25), 0, 0, 0) };
                ds.DrawImage(shadow, 0, 1);
            }

            ds.FillRoundedRectangle(body, 11, 11, Theme.Shot.Accent);
            ds.TextAntialiasing = CanvasTextAntialiasing.Grayscale;
            var slot = saved ? new Windows.Foundation.Rect(BadgeRoom + 8, BadgeRoom, 11, 22) : body;
            ds.DrawText(saved ? Glyphs.Folder : Glyphs.Check, slot, Theme.Shot.OnAccent, icon);
            if (textWidth > 0)
            {
                ds.DrawTextLayout(text, (float)(BadgeRoom + 8 + 11 + 4), (float)BadgeRoom, Theme.Shot.OnAccent);
            }

            return image;
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.badge-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>
    /// 一种颜色的弹簧夹（mac PegArt：画成 3 倍的位图缓存着，八张卡共用一张，随卡片转只是变换）。范围 x −7…7、y −20…16，
    /// 原点是卡片顶边上面 HangDrop、夹子那一点；夹腿 y −18…12，咬进卡片 6。
    /// </summary>
    private static CanvasRenderTarget PegImage(Color accent)
    {
        var key = (uint)accent.A << 24 | (uint)accent.R << 16 | (uint)accent.G << 8 | accent.B;
        if (Pegs.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var image = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), 14, 36, 96 * 3);
        using (var ds = image.CreateDrawingSession())
        {
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
            ds.Transform = Matrix3x2.CreateTranslation(7, 20);
            using var leg = Leg(ds);
            using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };

            // 投影：往右下（0.7, 1.3）、模糊 2、black 0.35
            using (var mask = new CanvasCommandList(ds))
            {
                using (var inner = mask.CreateDrawingSession())
                {
                    inner.FillGeometry(leg, accent);
                }

                using var shadow = new ShadowEffect { Source = mask, BlurAmount = 1, ShadowColor = Color.FromArgb(89, 0, 0, 0) };
                ds.DrawImage(shadow, 0.7f, 1.3f);
            }

            // 夹腿：左亮右暗（混 45% 白 → 本色 → 混 15% 黑 → 混 40% 黑）
            using (var shades = new CanvasLinearGradientBrush(ds, new[]
                   {
                       new CanvasGradientStop { Position = 0, Color = Mix(accent, 255, 0.45) },
                       new CanvasGradientStop { Position = 0.35f, Color = accent },
                       new CanvasGradientStop { Position = 0.75f, Color = Mix(accent, 0, 0.15) },
                       new CanvasGradientStop { Position = 1, Color = Mix(accent, 0, 0.40) },
                   })
                   {
                       StartPoint = new Vector2(-3.6f, 0),
                       EndPoint = new Vector2(3.6f, 0),
                   })
            {
                ds.FillGeometry(leg, shades);
            }

            ds.DrawGeometry(leg, Color.FromArgb(46, 0, 0, 0), 0.35f);
            ds.DrawLine(-2.5f, -16, -2.5f, 9, Color.FromArgb(140, 255, 255, 255), 0.55f, round);

            // 弹簧圈：上亮下暗的金属，四道圈纹；弹簧臂从圈上往上压着夹腿
            var coil = new Windows.Foundation.Rect(-4.7, -10.6, 9.4, 3.8);
            using (var metal = new CanvasLinearGradientBrush(ds, new[]
                   {
                       new CanvasGradientStop { Position = 0, Color = Color.FromArgb(255, 0xFB, 0xFB, 0xFC) },
                       new CanvasGradientStop { Position = 0.55f, Color = Color.FromArgb(255, 0xB3, 0xB8, 0xBF) },
                       new CanvasGradientStop { Position = 1, Color = Color.FromArgb(255, 0xE4, 0xE7, 0xEB) },
                   })
                   {
                       StartPoint = new Vector2(0, -10.6f),
                       EndPoint = new Vector2(0, -6.8f),
                   })
            {
                ds.FillRoundedRectangle(coil, 1.7f, 1.7f, metal);
            }

            ds.DrawRoundedRectangle(coil, 1.7f, 1.7f, Color.FromArgb(153, 0x6F, 0x75, 0x7D), 0.3f);
            foreach (var x in new[] { -2.8f, -0.95f, 0.95f, 2.8f })
            {
                ds.DrawLine(x, -10.4f, x, -7, Color.FromArgb(255, 0x80, 0x86, 0x8E), 0.4f, round);
            }

            ds.DrawLine(2.1f, -10.6f, 2.1f, -16.4f, Color.FromArgb(255, 0xC9, 0xCD, 0xD3), 0.8f, round);
        }

        Pegs[key] = image;
        return image;
    }

    /// <summary>夹腿的轮廓（mac PegArt.leg）：上头圆、中间两侧各一道卡弹簧的凹口、下头收窄成圆头的夹口。</summary>
    private static CanvasGeometry Leg(ICanvasResourceCreator creator)
    {
        using var path = new CanvasPathBuilder(creator);
        path.BeginFigure(-3.6f, -15.5f);
        path.AddQuadraticBezier(new Vector2(-3.6f, -18), new Vector2(-1.2f, -18));
        path.AddLine(1.2f, -18);
        path.AddQuadraticBezier(new Vector2(3.6f, -18), new Vector2(3.6f, -15.5f));
        foreach (var (x, y) in new[] { (3.6f, -11f), (2.9f, -10f), (2.9f, -7.2f), (3.6f, -6.2f), (3.1f, 9.5f) })
        {
            path.AddLine(x, y);
        }

        path.AddQuadraticBezier(new Vector2(2.9f, 12), new Vector2(0, 12));
        path.AddQuadraticBezier(new Vector2(-2.9f, 12), new Vector2(-3.1f, 9.5f));
        foreach (var (x, y) in new[] { (-3.6f, -6.2f), (-2.9f, -7.2f), (-2.9f, -10f), (-3.6f, -11f) })
        {
            path.AddLine(x, y);
        }

        path.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(path);
    }

    private static Color Mix(Color color, byte with, double share) => Color.FromArgb(
        255,
        (byte)Math.Round(color.R + (with - color.R) * share),
        (byte)Math.Round(color.G + (with - color.G) * share),
        (byte)Math.Round(color.B + (with - color.B) * share));

    private static byte Alpha(double opacity) => (byte)Math.Round(255 * opacity);

    // ---- 分层窗口

    private static bool Ensure()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        if (!EnsureClass())
        {
            return false;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        _hwnd = (IntPtr)Native.CreateWindowEx(
            ExStyle, ClassName, string.Empty, WsPopup, 0, 0, 1, 1, default, IntPtr.Zero, new HINSTANCE(module.Value), (void*)0).Value;
        if (_hwnd == IntPtr.Zero)
        {
            Log.Warn($"clothesline.layer-create-failed {Marshal.GetLastWin32Error()}");
            return false;
        }

        return true;
    }

    /// <summary>画布和交给系统的位图按这一帧的大小备好（大小没变就接着用）。</summary>
    private static bool Resize(int width, int height)
    {
        if (_target is not null && width == _width && height == _height)
        {
            return true;
        }

        Release();
        _target = new CanvasRenderTarget(CanvasDevice.GetSharedDevice(), width, height, 96);
        _pixels = new byte[width * height * 4];
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            _memoryDc = CreateCompatibleDC(screenDc);
            var info = new BitmapInfo
            {
                Size = 40, // sizeof(BITMAPINFOHEADER)
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32,
            };
            _bitmap = CreateDIBSection(screenDc, &info, 0, out _bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero || _bits == IntPtr.Zero)
            {
                Release();
                return false;
            }

            SelectObject(_memoryDc, _bitmap);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        _width = width;
        _height = height;
        return true;
    }

    private static void Present(int x, int y, int width, int height)
    {
        var screenDc = GetDC(IntPtr.Zero);
        try
        {
            var position = new Point32 { X = x, Y = y };
            var size = new Size32 { Width = width, Height = height };
            var source = new Point32();
            var blend = new BlendFunction { SourceConstantAlpha = 255, AlphaFormat = 1 /* AC_SRC_ALPHA */ };
            if (!UpdateLayeredWindow(_hwnd, screenDc, &position, &size, _memoryDc, &source, 0, &blend, UlwAlpha))
            {
                Log.Warn($"clothesline.layer-update-failed {Marshal.GetLastWin32Error()}");
                return;
            }
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        if (!_visible)
        {
            _visible = true;
            ShowWindow(_hwnd, 4 /* SW_SHOWNOACTIVATE */);
            Raise();
        }
    }

    private static void Release()
    {
        _target?.Dispose();
        _target = null;
        _pixels = null;
        if (_bitmap != IntPtr.Zero)
        {
            DeleteObject(_bitmap);
            _bitmap = IntPtr.Zero;
            _bits = IntPtr.Zero;
        }

        if (_memoryDc != IntPtr.Zero)
        {
            DeleteDC(_memoryDc);
            _memoryDc = IntPtr.Zero;
        }

        _width = 0;
        _height = 0;
        foreach (var peg in Pegs.Values)
        {
            peg.Dispose();
        }

        Pegs.Clear();
    }

    private static bool EnsureClass()
    {
        if (_registered)
        {
            return true;
        }

        var module = PInvoke.GetModuleHandle(default(PCWSTR));
        var windowClass = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            lpfnWndProc = ProcPtr,
            hInstance = new HINSTANCE(module.Value),
        };
        fixed (char* className = ClassName)
        {
            windowClass.lpszClassName = new PCWSTR(className);
            if (PInvoke.RegisterClassEx(in windowClass) == 0)
            {
                Log.Warn($"clothesline.layer-class-failed {Marshal.GetLastWin32Error()}");
                return false;
            }
        }

        _registered = true;
        return true;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static LRESULT Proc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
        => PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
        public uint Colors;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Size32
    {
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr destinationDc, Point32* position, Size32* size, IntPtr sourceDc, Point32* source,
        uint key, BlendFunction* blend, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(IntPtr hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr window, IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr dc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateDIBSection(IntPtr dc, BitmapInfo* info, uint usage, out IntPtr bits, IntPtr section, uint offset);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr obj);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr dc);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();
}
