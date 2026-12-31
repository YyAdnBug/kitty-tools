// 摄像头小窗悬停时下面那条（PLAN-v52，照 mac RecordCamera.swift 的 CameraControls）：[小][中][大] ｜ [✕]，HUD 皮肤（同录制控制条：高 40、按钮 32）。
// 三档是三颗大小不同的实心圆点（直径 6 / 9 / 12，在 16 × 16 里居中），当前那档染强调色；提示「小号」「中号（现在）」，✕ 是「关掉摄像头」。
// 单独一扇不激活的小浮条（HudFrame），设了「不进截图录屏」：不录进画面。指针进出它也告诉 RecordCamera（离开小窗挪到它上面不能收）。
// 摆在小窗正下方居中、隔 8，下面放不下放上面（RecordCameraRules.ControlsOrigin）。第一次悬停才建，跟着小窗一起收掉。
// 指针离开后收起：里面的东西 0.12 秒淡掉、窗口再没（mac 整条淡出；不透明的 DWM 窗口整窗淡不了，底留到最后，MAC-DIFF）；淡到一半又悬停回来接着淡回去。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Graphics;

namespace KittyTools;

internal sealed partial class CameraControls
{
    private readonly Window _window;
    private readonly Border _root;
    private readonly StackPanel _content;
    private readonly List<(CameraSize Size, Button Button, Ellipse Dot)> _sizes = new();
    private RectInt32 _client;

    /// <summary>正在淡出：走完了才藏窗口。</summary>
    private DispatcherQueueTimer? _leaving;

    public CameraControls(Action<CameraSize> resize, Action close, Action<bool> hover)
    {
        MemoryProbe.Watch(this);
        _window = new Window { Title = T("摄像头小窗") };
        HudFrame.Apply(_window);
        _content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        foreach (var size in Enum.GetValues<CameraSize>())
        {
            var diameter = size switch { CameraSize.Small => 6, CameraSize.Large => 12, _ => 9 };
            var dot = new Ellipse
            {
                Width = diameter,
                Height = diameter,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var button = HudParts.Icon(string.Empty, RecordCameraRules.Title(size), RecordCameraRules.Title(size));
            button.Content = dot;
            button.Click += (_, _) => resize(size);
            _sizes.Add((size, button, dot));
            _content.Children.Add(button);
        }

        _content.Children.Add(HudParts.Separator());
        var off = HudParts.Icon(Glyphs.Close, T("关掉摄像头"), T("关掉摄像头"));
        off.Click += (_, _) => close();
        _content.Children.Add(off);

        // 铺满整扇窗口：圆角、阴影、发丝线由 DWM 画（同录制控制条）
        _root = new Border
        {
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            Padding = new Thickness(4),
            Child = _content,
        };
        AutomationProperties.SetName(_root, T("摄像头小窗"));
        _root.PointerEntered += (_, _) => hover(true);
        _root.PointerExited += (_, _) => hover(false);
        _window.Content = _root;
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") != "1")
        {
            SetWindowDisplayAffinity(Handle, 0x11 /* WDA_EXCLUDEFROMCAPTURE */);
        }
    }

    public bool IsShown { get; private set; }

    /// <summary>截图自检用。</summary>
    internal IntPtr Handle => WinRT.Interop.WindowNative.GetWindowHandle(_window);

    /// <summary>当前那档染强调色、提示带「（现在）」。</summary>
    public void Select(CameraSize current)
    {
        foreach (var (size, button, dot) in _sizes)
        {
            var title = RecordCameraRules.Title(size);
            var on = size == current;
            dot.Fill = new SolidColorBrush(on ? Theme.Shot.Accent : HudParts.Text);
            var described = on ? T("{0}（现在）", title) : title;
            HudParts.Describe(button, described, described);
        }
    }

    /// <summary>摆到小窗下面（或上面）；露着时跟着挪。</summary>
    public void Place(PixelRect bubble)
    {
        var (x, y) = (bubble.X + bubble.Width / 2, bubble.Y + bubble.Height / 2);
        var scale = Displays.AtPoint(x, y).Scale;
        var width = (int)Math.Ceiling(HudFrame.ContentWidth(_root) * scale);
        var height = (int)Math.Round(40 * scale);
        var gap = (int)Math.Round(RecordCameraRules.ControlsGapDip * scale);
        var (left, top) = RecordCameraRules.ControlsOrigin(width, height, bubble, Displays.MonitorBoundsAt(x, y), gap);
        var client = new RectInt32(left, top, width, height);
        if (!client.Equals(_client))
        {
            _client = client;
            _window.AppWindow.MoveAndResize(HudFrame.WithFrame(_window, client));
        }
    }

    /// <summary>
    /// 露出来：淡入 0.12 秒（mac fadeIn）；已经露着什么都不做。没在录时连底板一起淡（PanelStandIn），录着时只淡里面的——盖上去的那张照片
    /// 不在「不录进去」里，会录进视频。
    /// </summary>
    public void Show()
    {
        if (IsShown)
        {
            return;
        }

        IsShown = true;
        if (_leaving is { IsRunning: true } leaving)
        {
            // 淡到一半又悬停回来：窗口还在，从眼下淡回去
            leaving.Stop();
            Motion.Fade(_content, 1, MotionCurves.FadeInSeconds);
            return;
        }

        if (RecordingHost.IsRecording)
        {
            HudParts.Hide(_content);
            WindowReveal.WhenDrawn(_window, () => _window.AppWindow.Show(false), () => Motion.FadeIn(_content, MotionCurves.FadeInSeconds));
            return;
        }

        // 上次收起时里面的是淡掉的
        Motion.Unfade(_content);
        WindowReveal.WhenDrawn(_window, () => _window.AppWindow.Show(false), fades: true);
    }

    /// <summary>
    /// 收起：指针离开的淡出（animated），停录、截图、藏小窗时当场没。只淡里面的、底板最后一下才没：这扇窗设了「不录进去」，
    /// PanelStandIn.Cover 从屏幕上照不到它。
    /// </summary>
    public void Hide(bool animated = false)
    {
        if (animated && IsShown)
        {
            IsShown = false;
            Motion.Fade(_content, 0, MotionCurves.FadeInSeconds);
            if (_leaving is null)
            {
                _leaving = _window.DispatcherQueue.CreateTimer();
                _leaving.Interval = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds);
                _leaving.IsRepeating = false;
                _leaving.Tick += (_, _) => WindowReveal.HideNow(_window);
            }

            _leaving.Start();
            return;
        }

        if (!animated && (IsShown || _leaving is { IsRunning: true }))
        {
            IsShown = false;
            _leaving?.Stop();
            WindowReveal.HideNow(_window);
        }
    }

    /// <summary>(x, y) 落在露着的这条上（屏幕物理像素）。</summary>
    public bool Contains(int x, int y)
        => IsShown && x >= _client.X && x < _client.X + _client.Width && y >= _client.Y && y < _client.Y + _client.Height;

    /// <summary>读屏念一句（换大小）。</summary>
    public void Announce(string text) => HudParts.Announce(_root, text);

    public void Close()
    {
        IsShown = false;
        _leaving?.Stop();
        try
        {
            HudFrame.Close(_window);
        }
        catch (Exception ex)
        {
            Log.Warn($"record.camera-controls-close {ex.GetType().Name}");
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
}
