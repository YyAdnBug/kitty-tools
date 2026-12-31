// 往要编码的那一帧上补画（PLAN-v6 第 1 批，PLAN-v52）：Win2D 的 CanvasRenderTarget 包住 SinkWriter 要编码的那张 D3D11 纹理，直接在上面画。
// 只有抓到的画面里没有它们时才用：录单个窗口（抓到的只有那扇窗口）、录屏幕时截图让开的那几帧。摄像头小窗（DrawCamera）、
// 点按圈和按键胶囊（DrawInput，画法同屏上那一份 InputMarks）、在画面上画的线（DrawPen，画法在 RecordPen）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Windows.Graphics.DirectX;
using Windows.Win32.Graphics.Direct3D11;

namespace KittyTools;

internal sealed class WgcEffects : IDisposable
{
    private readonly CanvasDevice _device;
    private readonly Dictionary<IntPtr, CanvasRenderTarget> _targets = new();
    private CanvasBitmap? _camera;
    private long _cameraVersion;

    private WgcEffects(CanvasDevice device)
    {
        _device = device;
    }

    public static WgcEffects? TryCreate(D3DContext context)
    {
        try
        {
            var device = CanvasDevice.CreateFromDirect3D11Device(context.WinRt);
            return new WgcEffects(device);
        }
        catch (Exception ex)
        {
            Log.Warn($"wgc.effects-device 0x{ex.HResult:X8}");
            return null;
        }
    }

    /// <summary>
    /// 点按圈和按键胶囊画上去：region 是被录的那一块此刻在屏幕上的框，toVideo 把屏幕坐标换成这一帧里的。
    /// </summary>
    public unsafe void DrawInput(ID3D11Texture2D* texture, InputState state, PixelRect region, Matrix3x2 toVideo)
    {
        try
        {
            using var session = TargetOf(texture).CreateDrawingSession();
            session.Transform = toVideo;
            InputMarks.Draw(session, state, region);
        }
        catch (Exception ex)
        {
            Log.Warn($"wgc.effects-draw 0x{ex.HResult:X8}");
        }
    }

    /// <summary>在画面上画的线画上去（PLAN-v66）：region、toVideo 同 DrawInput。</summary>
    public unsafe void DrawPen(
        ID3D11Texture2D* texture, IReadOnlyList<(PenMark Mark, double Alpha)> marks, PixelRect region, Matrix3x2 toVideo)
    {
        try
        {
            using var session = TargetOf(texture).CreateDrawingSession();
            session.Transform = toVideo;
            RecordPen.DrawAll(session, marks, region);
        }
        catch (Exception ex)
        {
            Log.Warn($"wgc.pen-draw 0x{ex.HResult:X8}");
        }
    }

    /// <summary>
    /// 摄像头小窗画上去（PLAN-v52，录单个窗口时它不在抓到的画面里）：pixels 是连投影那一圈的 side × side、预乘 BGRA（CameraBubble.Copy），
    /// version 没变就不重新传；place 是落在这一帧的哪（RecordCameraRules.InVideo），伸出画面的自己裁掉。
    /// </summary>
    public unsafe bool DrawCamera(ID3D11Texture2D* texture, byte[] pixels, int side, long version, RectD place)
    {
        try
        {
            if (_camera is null || _camera.SizeInPixels.Width != (uint)side)
            {
                _camera?.Dispose();
                _camera = CanvasBitmap.CreateFromBytes(
                    _device, pixels, side, side, DirectXPixelFormat.B8G8R8A8UIntNormalized, 96, CanvasAlphaMode.Premultiplied);
            }
            else if (_cameraVersion != version)
            {
                _camera.SetPixelBytes(pixels);
            }

            _cameraVersion = version;
            using var session = TargetOf(texture).CreateDrawingSession();
            session.DrawImage(
                _camera, new Windows.Foundation.Rect(place.X, place.Y, place.Width, place.Height), _camera.Bounds, 1,
                CanvasImageInterpolation.HighQualityCubic);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"wgc.camera-draw 0x{ex.HResult:X8}");
            return false;
        }
    }

    private unsafe CanvasRenderTarget TargetOf(ID3D11Texture2D* texture)
    {
        var key = (IntPtr)texture;
        if (!_targets.TryGetValue(key, out var target))
        {
            // 包装用完就关（REVIEW R27）：CanvasRenderTarget 自己拿着这张纹理，包装不关要等 GC 才放设备。
            using var surface = WgcInterop.SurfaceOf(texture);
            target = CanvasRenderTarget.CreateFromDirect3D11Surface(_device, surface);
            _targets[key] = target;
        }

        return target;
    }

    public void Dispose()
    {
        _camera?.Dispose();
        _camera = null;
        foreach (var target in _targets.Values)
        {
            target.Dispose();
        }

        _targets.Clear();
        _device.Dispose();
    }
}
