// 框选遮罩：按住 Ctrl 点几扇窗口、松开一起截，和按窗口的形状出图（PLAN-v63，照 mac SelectionView+WindowGroup.swift、WindowShot.swift；
// 该选哪几块、挡没挡住这些纯规则在 Core WindowGroup.cs）。mac 用 ⌘，这里 ⌘ 换成 Ctrl，和十字准线同一个键（mac 也是同一个）。
//
// 按窗口的形状出图（单击的那一扇开着「窗口截图带阴影」时、一起截的几扇）：**画面一律是冻结帧**——框选时看到的那一帧，标注指着的东西都在；
// 只有别的程序的窗口盖住的那几块换成单独抓的（WindowShadowShot.GrabAsync）；按窗口的圆角裁好摆回原来的位置，几扇之间的空隙透明。
// 画了打码的不换：码是按冻结那一刻看到的摆的，挡住的地方底下的字没被认过。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;

namespace KittyTools;

internal sealed partial class SelectionOverlayWindow
{
    /// <summary>和 _windows 一一对应：窗口归哪个进程（0 = 不知道），认「谁挡着谁」。</summary>
    private readonly List<uint> _windowOwners = new();

    /// <summary>和 _windows 一一对应：整扇都在这块屏里（伸出去的不按窗口的形状出图，mac 同）。</summary>
    private readonly List<bool> _windowWhole = new();

    /// <summary>这扇是透明的，不再悬停、选中它（ScreenshotSession.DropIfClearAsync）；正按着 Ctrl 点窗口时下标都记着，不动。</summary>
    internal void DropWindow(IntPtr hwnd)
    {
        var index = _windowHandles.IndexOf(hwnd);
        if (index < 0 || _group.Count > 0)
        {
            return;
        }

        _windows.RemoveAt(index);
        _windowHandles.RemoveAt(index);
        _windowOwners.RemoveAt(index);
        _windowWhole.RemoveAt(index);
        UpdateHover();
        UpdateSizeCapsule();
        _canvas.Invalidate();
    }

    /// <summary>按着 Ctrl 点选上的窗口（_windows 的下标），按点的先后。</summary>
    private readonly List<int> _group = new();

    /// <summary>一起截的几扇合出来的选区，和里面是哪几扇（从前到后）。</summary>
    private (RectD Frame, int[] Windows)? _grouped;

    /// <summary>现在能不能按住 Ctrl 点选几扇：普通截图、还没有选区；截图翻译、长截图框完就自动往下走，不给选。</summary>
    private bool PicksGroup => _session.Mode == ScreenshotMode.Capture && !_session.HasSelection && !_session.AutoTranslate &&
                               !_session.AutoScroll && !_session.PicksColor && IsDown(Windows.System.VirtualKey.Control);

    /// <summary>Ctrl 单击：点到窗口就选上 / 去掉它。返回 true = 这一下归它（选着几扇时点在桌面上也归它：响一声，不当成截整屏）。</summary>
    private bool ToggleGroup(PointD point)
    {
        if (!PicksGroup)
        {
            return false;
        }

        var index = _windows.FindIndex(window => window.Contains((int)point.X, (int)point.Y));
        if (index < 0)
        {
            if (_group.Count > 0)
            {
                Beep();
            }

            return _group.Count > 0;
        }

        if (!_group.Remove(index))
        {
            _group.Add(index);
        }

        if (_group.Count > 0)
        {
            var picked = T("已选 {0} 扇窗口", _group.Count);
            Flash(picked + HintDot + T("松开 Ctrl 一起截"), 1500);
            Announce(picked);
        }

        _canvas.Invalidate();
        return true;
    }

    /// <summary>松开 Ctrl：选了几扇就合成一块选区；只选了一扇同平常单击它。</summary>
    private void FinishGroup()
    {
        if (_group.Count == 0)
        {
            return;
        }

        var picked = _group.Order().ToArray();
        _group.Clear();
        if (_session.HasSelection)
        {
            _canvas.Invalidate();
            return; // 别的屏先选好了
        }

        var union = WindowGroup.Union(picked.Select(index => WindowFrame(_windows[index])).ToList());
        // 工具栏晚一点从选区那条边长出来（同单击选中）
        _toolbarYielding = true;
        _session.SetWindowSelection(_screen, union, picked.Length == 1 ? HoverWindow(_windows[picked[0]]) : IntPtr.Zero);
        if (picked.Length > 1)
        {
            _grouped = (union, picked);
            Log.Info($"screenshot.window-group count={picked.Length}");
        }

        AnnounceSelection();
        _canvas.Invalidate();
    }

    private static RectD WindowFrame(PixelBounds window) => new(window.Left, window.Top, window.Width, window.Height);

    /// <summary>选区还是合出来的那一块、没贴译文：里面的窗口；不是时 null。</summary>
    private int[]? ShownGroup => _grouped is { } grouped && _session.HasSelection && _session.SelectionScreen == _screen &&
                                 _session.Selection == grouped.Frame && !_untranslated.HasTranslation
        ? grouped.Windows
        : null;

    /// <summary>不压暗的那几块（点选着的，连同指针下的那扇；合好没动过的那几扇），屏内像素 + 圆角（DIP）；没在用时空的。</summary>
    private List<(RectD Frame, float Radius)> GroupHoles(PixelBounds? hover)
    {
        IEnumerable<int> shown = ShownGroup ?? (_session.HasSelection ? Enumerable.Empty<int>() : _group);
        var holes = shown.Select(index => _windows[index]).ToList();
        if (holes.Count > 0 && !_session.HasSelection && hover is { } under && !holes.Contains(under))
        {
            holes.Add(under);
        }

        return holes.Select(window => (WindowFrame(window), RadiusFor(HoverWindow(window)))).ToList();
    }

    /// <summary>几扇窗口都不压、空隙压着（空隙出图是透明的）；还在点选时描它们合起来的外形。没有变形动画（mac groupHoles）。</summary>
    private void DrawGroupHoles(CanvasDrawingSession ds, List<(RectD Frame, float Radius)> holes, float width, float height)
    {
        CanvasGeometry? union = null;
        foreach (var (frame, radius) in holes)
        {
            var hole = CanvasGeometry.CreateRoundedRectangle(ds, ToRect(Aligned(frame)), radius, radius);
            if (union is not { } before)
            {
                union = hole;
                continue;
            }

            union = before.CombineWith(hole, System.Numerics.Matrix3x2.Identity, CanvasGeometryCombine.Union);
            before.Dispose();
            hole.Dispose();
        }

        using var window = union;
        if (window is null)
        {
            return;
        }

        using (var screen = CanvasGeometry.CreateRectangle(ds, 0, 0, width, height))
        using (var shade = screen.CombineWith(window, System.Numerics.Matrix3x2.Identity, CanvasGeometryCombine.Exclude))
        {
            // 「框选时保持原色」也压：不压就看不出选了哪几扇（mac 同）
            ds.FillGeometry(shade, Theme.Argb((byte)Math.Round(255 * SelectionChrome.ShadeAlpha(hasHole: true, keepsColors: false)), 0, 0, 0));
        }

        if (_session.HasSelection)
        {
            return;
        }

        if (!_keepsColors)
        {
            ds.FillGeometry(window, Faded(Accent, 0.12));
        }

        ds.DrawGeometry(window, Accent, 2);
    }

    // ---- 按窗口的形状出图

    /// <summary>上一次出的图是按窗口的形状出的：四周留了多少像素的阴影边，画了标注的另有没画标注的那张（进历史）。不是的话 null。</summary>
    internal (int Margin, byte[]? Original)? Dressed { get; private set; }

    /// <summary>这一次出图按哪几扇窗口的形状：一起截的几扇，或单击的那一扇（开着「窗口截图带阴影」）；都不是 null。</summary>
    private int[]? DressedWindows()
    {
        if (ShownGroup is { } group)
        {
            return group;
        }

        return SettingsService.Current.ScreenshotWindowShadow && ShotWindow != IntPtr.Zero &&
               _windowHandles.IndexOf(ShotWindow) is var index and >= 0
            ? new[] { index }
            : null;
    }

    /// <summary>
    /// 按窗口的形状出图（mac WindowShot.dress / compose）。标注：单扇的跟着窗口的形状裁；几扇的画在拼好的图上不裁——箭头常常从一扇指到
    /// 另一扇，要跨过空隙。单扇被挡着又抓不到它自己的画面时 null，调用方照旧按矩形裁。
    /// ponytail: 伸出屏幕的窗口和单独抓的大小对不上，一起截时那扇用冻结帧里看得见的一块、挡住的地方不换（mac 同）。
    /// </summary>
    private async Task<byte[]?> ExportWindowsAsync(int[] windows)
    {
        var selection = _session.Selection;
        var origin = new PixelBounds(
            (int)Math.Round(selection.X), (int)Math.Round(selection.Y), (int)Math.Round(selection.Right), (int)Math.Round(selection.Bottom));
        var shadowed = SettingsService.Current.ScreenshotWindowShadow;
        var frames = _windows.Select(WindowFrame).ToList();
        // 从后到前
        var parts = windows.OrderDescending().Select(index => (
            Window: _windowHandles[index],
            Frame: frames[index],
            Covered: HasMosaics ? new List<RectD>() : WindowGroup.Covered(index, frames, _windowOwners, _scale))).ToList();
        var shots = await Task.WhenAll(parts.Select(part =>
            part.Covered.Count == 0 ? Task.FromResult<SoftwareBitmap?>(null) : WindowShadowShot.GrabAsync(part.Window)));
        try
        {
            if (_bitmap is null || (parts.Count == 1 && parts[0].Covered.Count > 0 && shots[0] is null))
            {
                return null;
            }

            // 冻结帧那一块，打码先打进去：窗口之间的空隙里不留码的底色
            using var frozen = CanvasBitmap.CreateFromBytes(
                _canvas, OriginalForHistory(origin), origin.Width, origin.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
            using var sheet = new CanvasRenderTarget(_canvas, origin.Width, origin.Height, 96);
            using (var ds = sheet.CreateDrawingSession())
            {
                ds.Clear(Colors.Transparent);
                for (var at = 0; at < parts.Count; at++)
                {
                    var (window, frame, covered) = parts[at];
                    var place = new Windows.Foundation.Rect(frame.X - origin.Left, frame.Y - origin.Top, frame.Width, frame.Height);
                    using var shape = WindowShape(ds, window, place);
                    using (ds.CreateLayer(1, shape))
                    {
                        ds.DrawImage(frozen, place, place);
                        if (shots[at] is not { } shot || !Matches(shot, frame))
                        {
                            continue;
                        }

                        using var live = CanvasBitmap.CreateFromSoftwareBitmap(_canvas, shot);
                        foreach (var hole in covered)
                        {
                            ds.DrawImage(
                                live, new Windows.Foundation.Rect(place.X + hole.X, place.Y + hole.Y, hole.Width, hole.Height), ToRect(hole));
                        }
                    }
                }
            }

            var marks = _document.Items.Where(annotation => annotation.Kind != AnnotationKind.Mosaic).ToList();
            using var annotated = marks.Count == 0 ? null : new CanvasRenderTarget(_canvas, origin.Width, origin.Height, 96);
            if (annotated is not null)
            {
                using var ds = annotated.CreateDrawingSession();
                ds.Clear(Colors.Transparent);
                ds.DrawImage(sheet);
                var corner = new PointD(origin.Left, origin.Top);
                using var shape = parts.Count == 1 ? WindowShape(ds, parts[0].Window, new Windows.Foundation.Rect(0, 0, origin.Width, origin.Height)) : null;
                using (shape is null ? null : ds.CreateLayer(1, shape))
                {
                    AnnotationRenderer.Draw(ds, marks, _screen, sheet, corner, 1, _scale, selection, corner);
                }
            }

            async Task<byte[]> Finished(CanvasRenderTarget image)
            {
                if (!shadowed)
                {
                    return await WindowShadowShot.PngAsync(image);
                }

                using var padded = WindowShadowShot.Shadowed(_canvas, image, sheet, _scale);
                return await WindowShadowShot.PngAsync(padded);
            }

            var original = await Finished(sheet);
            var png = annotated is null ? original : await Finished(annotated);
            Dressed = (shadowed ? WindowShadowShot.MarginPixels(_scale) : 0, annotated is null ? null : original);
            Log.Info($"screenshot.window-shape windows={parts.Count} patched={shots.Count(shot => shot is not null)} shadow={shadowed} marks={marks.Count}");
            return png;
        }
        catch (Exception ex)
        {
            Log.Error("screenshot.window-shape-failed", ex);
            return null;
        }
        finally
        {
            foreach (var shot in shots)
            {
                shot?.Dispose();
            }
        }
    }

    private CanvasGeometry WindowShape(ICanvasResourceCreator creator, IntPtr window, Windows.Foundation.Rect place)
    {
        var corner = WindowShadowShot.CornerRadius(window) * (float)_scale;
        return corner > 0
            ? CanvasGeometry.CreateRoundedRectangle(creator, place, corner, corner)
            : CanvasGeometry.CreateRectangle(creator, place);
    }

    /// <summary>单独抓的和冻结帧里那一块差两个像素以内、像一扇窗口（WindowGroup.Fits）才拿来换。</summary>
    private static bool Matches(SoftwareBitmap shot, RectD frame)
    {
        if (Math.Abs(shot.PixelWidth - frame.Width) > 2 || Math.Abs(shot.PixelHeight - frame.Height) > 2)
        {
            Log.Info($"screenshot.window-shape size-mismatch live={shot.PixelWidth}x{shot.PixelHeight} frame={frame.Width:F0}x{frame.Height:F0}");
            return false;
        }

        return WindowGroup.Fits(WindowGroup.AlphaGrid(WindowShadowShot.Pixels(shot), shot.PixelWidth, shot.PixelHeight));
    }
}
