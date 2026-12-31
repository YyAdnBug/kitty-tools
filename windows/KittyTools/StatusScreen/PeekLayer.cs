// 透出样式的那双眼睛（PLAN-v72，mac eyes(in:)）：透出后面是别人的窗口，眼睛的图四周是透明的，放进不透明的 WinUI 小窗里会带一块底——
// 所以画在一扇点穿的分层小窗里（Recording/LayeredLayer：Win2D 画、逐像素透明地交给系统），垫在压暗层上面、退出提示下面。告示样式的眼睛照旧
// 在整屏黑窗里（StatusScreenPanel.SetPeek）。
// 每次探头一个（缩回去走完自己关）：缩到一半又被碰时，旧的那双接着缩、新的另从一边探。
// 探出来 island、缩回去 retract，沿那条边的法线挪一个身位（FrameSpring，半路缩回去带着速度）；超出这块屏的裁掉，多屏时不会露到隔壁屏上。
// 图是眼睛那张帧图集，按每帧的时长换格子；只在露着的那几秒有计时器，缩回去就停。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.Graphics.Canvas;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal sealed class PeekLayer
{
    private readonly PixelRect _screen;
    private readonly double _scale;
    private readonly double _side;
    private readonly Action _raised;
    private readonly FrameSpring _slide;
    private LayeredLayer? _layer;
    private CanvasBitmap? _sheet;
    private EmojiSheet? _frames;
    private DispatcherQueueTimer? _ticks;
    private Peek _at;
    private long _began;
    private double _outside = 1;
    private bool _shown;
    private bool _closed;

    /// <param name="side">眼睛的边长（DIP，= 标题字号）。</param>
    /// <param name="raised">刚露出来（它到了最前面）：调用方把退出提示再提到它上面。</param>
    public PeekLayer(PixelRect screen, double scale, double side, Action raised)
    {
        (_screen, _scale, _side, _raised) = (screen, scale, side, raised);
        _slide = new FrameSpring(value =>
        {
            _outside = value;
            Paint();
            if (!_shown && !_slide!.IsRunning)
            {
                Close();
            }
        });
    }

    /// <summary>从 at 探出来（只调一次）。图集先从磁盘读一遍（约 0.1 MB 的 PNG）。</summary>
    public async void Show(Peek at)
    {
        (_at, _shown) = (at, true);
        try
        {
            if (_sheet is null)
            {
                if (StatusEmoji.SheetFile(StatusEmojiCatalog.Eyes) is not { } file)
                {
                    return;
                }

                var sheet = await CanvasBitmap.LoadAsync(CanvasDevice.GetSharedDevice(), file.Path);
                if (_closed)
                {
                    sheet.Dispose();
                    return;
                }

                (_sheet, _frames) = (sheet, file.Sheet);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"status.peek-load-failed {ex.GetType().Name}");
            return;
        }

        // 读的这一会儿又收回去了
        if (!_shown || _closed)
        {
            return;
        }

        _began = Environment.TickCount64;
        _ticks ??= CreateTicks();
        _ticks.Start();
        _slide.Start(1, 0, MotionCurves.Of(MotionCurve.Island)!.Value);
    }

    /// <summary>缩回去；走完自己关掉（还没探出来的当场关）。</summary>
    public void Leave()
    {
        _shown = false;
        if (_ticks?.IsRunning == true)
        {
            _slide.Start(_outside, 1, MotionCurves.Of(MotionCurve.Retract)!.Value);
        }
        else
        {
            Close();
        }
    }

    /// <summary>画眼睛的那扇小窗（还没建是 0）：和底板、压暗层一起排先后（StatusScreenPanel.RaiseAll）。</summary>
    public IntPtr Handle => _layer?.Handle ?? IntPtr.Zero;

    /// <summary>整层多不透明（状态屏收掉时跟着别的窗口一起淡）。</summary>
    public void SetOpacity(double opacity)
    {
        if (!_closed)
        {
            (_layer ??= new LayeredLayer()).SetOpacity(opacity);
        }
    }

    public void Close()
    {
        _closed = true;
        _shown = false;
        _slide.Stop();
        _ticks?.Stop();
        _layer?.Close();
        _layer = null;
        _sheet?.Dispose();
        _sheet = null;
    }

    private DispatcherQueueTimer CreateTicks()
    {
        var timer = DispatcherQueue.GetForCurrentThread()!.CreateTimer();
        // 一帧 84 ms：按一半的间隔看，换了格子才重画（LayeredLayer 的 stamp）
        timer.Interval = TimeSpan.FromMilliseconds(42);
        timer.IsRepeating = true;
        timer.Tick += (_, _) => Paint();
        return timer;
    }

    private void Paint()
    {
        if (_closed || _sheet is not { } sheet || _frames is not { } frames)
        {
            return;
        }

        var (x, y) = StatusScreenRules.EyesOrigin(_screen.Width / _scale, _screen.Height / _scale, _side, _at);
        var (dx, dy) = StatusScreenRules.Outward(_at.Edge, _side * _outside);
        var side = MonitorLayout.Pixels(_side, _scale);
        var window = new PixelRect(
            _screen.X + (int)Math.Round((x + dx) * _scale), _screen.Y + (int)Math.Round((y + dy) * _scale), side, side);
        var index = frames.IndexAt(Environment.TickCount64 - _began);
        _layer ??= new LayeredLayer();
        var turn = (float)(StatusScreenRules.EyesDegrees(_at.Edge) * Math.PI / 180);
        var shown = _layer.Paint(window, _screen, index, session =>
        {
            var target = new Windows.Foundation.Rect(window.X, window.Y, window.Width, window.Height);
            var source = new Windows.Foundation.Rect(
                index % frames.Columns * frames.Cell, index / frames.Columns * frames.Cell, frames.Cell, frames.Cell);
            session.Transform = Matrix3x2.CreateRotation(turn, new Vector2(window.X + side / 2f, window.Y + side / 2f)) * session.Transform;
            session.DrawImage(sheet, target, source, 1f, CanvasImageInterpolation.HighQualityCubic);
        });
        if (shown)
        {
            _raised();
        }
    }
}
