// 截图、长截图拍屏的那一下，录屏时盖在屏上的几样（摄像头小窗、点按圈、按键胶囊、选区边框，PLAN-v52）一起让开：整扇变全透明、等 DWM 合成完这一帧，
// 拍完放回来（mac 的截图按窗口层级自动不收它们；这里的分层窗口设不了「不进截图」）。只换透明度，不藏窗口：悬停、拖着的状态不丢。
// 拍的那一块里没有它们就不让（副屏上截图、长截图别处时，录着的画面不闪）。
// 录屏幕的话这一小会儿抓到的画面里没有它们：录制线程看 IsCovered，自己补画（WgcRecorder）。
// 在 UI 线程上让开、露回来（拍屏都在 UI 线程上）；Covered / IsCovered 哪条线程都能问。
using System.Runtime.InteropServices;
using KittyTools.Core;
using Microsoft.UI.Dispatching;

namespace KittyTools;

internal static partial class CaptureCover
{
    /// <summary>最多这么久自己露回来（毫秒）：长截图静止时 200 ms 拍一次，中间不能露。</summary>
    private const int CoverMs = 600;

    /// <summary>露回来之后这一小会儿仍算「让开着」：录屏抓到的画面比屏幕慢一两帧，这几帧里还没有它们。</summary>
    private const int UncoverLagMs = 100;

    private static volatile bool _covered;
    private static long _uncoveredAt;
    private static DispatcherQueueTimer? _uncover;

    public static bool Covered => _covered;

    public static bool IsCovered => _covered || Environment.TickCount64 - Interlocked.Read(ref _uncoveredAt) < UncoverLagMs;

    /// <summary>拍 bounds（屏幕物理像素）之前。拍完调 <see cref="Show"/>；一直在拍的（长截图）不用调，停拍 0.6 秒后自己露回来。</summary>
    public static void Hide(PixelBounds bounds)
    {
        if (!_covered)
        {
            var area = new PixelRect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            if (!CameraBubble.Meets(area) && !LayeredLayer.Meets(area))
            {
                return;
            }

            _covered = true;
            Refresh();
            DwmFlush();
        }

        if (_uncover is null)
        {
            _uncover = DispatcherQueue.GetForCurrentThread().CreateTimer();
            _uncover.Interval = TimeSpan.FromMilliseconds(CoverMs);
            _uncover.IsRepeating = false;
            _uncover.Tick += (_, _) => Show();
        }

        _uncover.Stop();
        _uncover.Start();
    }

    /// <summary>这一张拍完了：马上露回来。</summary>
    public static void Show()
    {
        if (!_covered)
        {
            return;
        }

        _uncover?.Stop();
        _covered = false;
        Interlocked.Exchange(ref _uncoveredAt, Environment.TickCount64);
        Refresh();
    }

    private static void Refresh()
    {
        CameraBubble.RefreshCover();
        LayeredLayer.RefreshCover();
        // 边框的四条不用自己量碰没碰到：外面那圈发光（LayeredLayer）包着它们
        RecordingFrame.RefreshCover();
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();
}
