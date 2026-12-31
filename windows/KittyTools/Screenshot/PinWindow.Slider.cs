// 钉图圆钮点开的那一行滑块（PLAN-v65，照 mac PinPanel 的 PinSlider，09fd4633）：缩放「− ━●━ + 100%」、透明度「━●━ 73%」，
// 右键「透明度 ▸」里也是同一行。缩放的刻度按倍数排（每倍一样长），两头 − / + 各变一档，点百分比回原始大小；以钉图右上角为准，
// 圆钮和这一行在屏幕上都不动，钉图往左下变。
// 装这一行的是自己的一扇小窗口（PinSliderWindow）：钉图窗口跟着滑块一路改大小，挂在它里面的浮层会跟着挪、可能当场收掉。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;
using Windows.Win32.Foundation;

namespace KittyTools;

internal sealed partial class PinWindow
{
    /// <summary>开着的那一行；点开它的圆钮（菜单里来的没有）和圆钮换样子的那个函数。</summary>
    private PinSliderWindow? _slider;
    private Button? _sliderButton;
    private Action? _sliderLook;
    private long _sliderClosedAt;

    private void ShowZoomSlider(Button button, Action look)
    {
        // 回弹没走完时量到的不是 100%
        FinishPopIn();
        var dip = DisplayScale;
        Resync(dip <= 0 ? 1 : dip);
        var range = PinFrame.ZoomRange(_baseDip.Width, _baseDip.Height);
        ShowSlider(SliderRow(T("缩放"), 286, 30, 14, range, zooms: true, () => _scale, ZoomTo), T("缩放"), button, look, null);
    }

    private void ShowOpacitySlider(Button? button, Action? look, Windows.Foundation.Point? at = null)
        => ShowSlider(OpacityRow(224, 30, 14), T("透明度"), button, look, at);

    /// <summary>透明度那一行。最低 10%：到 0 钉图就看不见了，却还挡着下面的鼠标。</summary>
    private Grid OpacityRow(double width, double height, double inset)
        => SliderRow(T("透明度"), width, height, inset, (0.1, 1), zooms: false, () => _opacity, SetOpacity);

    /// <summary>滑块上的缩放：以钉图右上角为准、一下子到（mac zoomAroundCorner）；百分比就在滑块右边，正中不再出一块。</summary>
    private void ZoomTo(double scale)
    {
        var frame = ExactFrame();
        Zoom(scale / _scale, (frame.Right, frame.Y), badge: false);
    }

    /// <summary>从圆钮左下角往下 4 弹出（mac popUp）；at 是右键菜单里来的，挂在点右键的地方。</summary>
    private void ShowSlider(Grid row, string name, Button? button, Action? look, Windows.Foundation.Point? at)
    {
        // 开着时再点圆钮：按下那一刻它已经因为丢了前台收掉了，这一下只当是收起（mac 点菜单外面同）。
        // ponytail: 按时间认，按住超过 0.3 秒再松手会又开一次
        if (_closed || _fading || (button is not null && Environment.TickCount64 - _sliderClosedAt < 300))
        {
            return;
        }

        _slider?.Dismiss();
        var dip = DisplayScale;
        dip = dip <= 0 ? 1 : dip;
        var corner = button is not null
            ? button.TransformToVisual(_root).TransformPoint(new Windows.Foundation.Point(0, button.ActualHeight + 4))
            : at ?? new Windows.Foundation.Point(0, _root.ActualHeight);
        var frame = ExactFrame();
        _sliderButton = button;
        _sliderLook = look;
        _slider = new PinSliderWindow(row, name, _hwnd, frame.X + corner.X * dip, frame.Y + corner.Y * dip, SliderClosed);
        look?.Invoke();
        Log.Info("pin.slider");
        _slider.Open();
    }

    /// <summary>那一行收了。鼠标已经不在钉图上就收起圆钮（开着时不报离开）。</summary>
    private void SliderClosed()
    {
        var look = _sliderLook;
        _slider = null;
        _sliderClosedAt = Environment.TickCount64;
        _sliderButton = null;
        _sliderLook = null;
        if (_closed)
        {
            return;
        }

        look?.Invoke();
        if (_hovering && !KeyActivity.IsUnderPointer(_hwnd))
        {
            Left();
        }
    }

    /// <summary>
    /// 一行滑块（mac PinSlider）：滑块 + 右边的百分比，拖着时钉图跟着变，按整数百分比设。zooms（缩放）：刻度按倍数排，两头多 − / +
    /// 各变一档，百分比能点、回到 100%。左右各空 inset。
    /// </summary>
    private static Grid SliderRow(
        string name, double width, double height, double inset, (double Low, double High) range, bool zooms, Func<double> value, Action<double> set)
    {
        double Position(double at) => zooms ? Math.Log(at) : at * 100;
        var slider = new Slider
        {
            Minimum = Position(range.Low),
            Maximum = Position(range.High),
            StepFrequency = zooms ? 0.001 : 1,
            // 方向键一下一档
            SmallChange = zooms ? Math.Log(ZoomStep) : 1,
            LargeChange = zooms ? 2 * Math.Log(ZoomStep) : 10,
            // 拖着时头上不冒数字（对数看不懂，百分比就在右边；mac 没有）
            IsThumbToolTipEnabled = false,
            VerticalAlignment = VerticalAlignment.Center,
            // 滑块自己要 32 高，行矮一点时上下伸出去、不被裁
            Margin = new Thickness(0, Math.Min(0, (height - 32) / 2), 0, Math.Min(0, (height - 32) / 2)),
        };
        AutomationProperties.SetName(slider, name);
        var percent = new TextBlock
        {
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Microsoft.UI.Xaml.Documents.Typography.SetNumeralAlignment(percent, FontNumeralAlignment.Tabular);
        var refreshing = false;

        void ShowPercent()
        {
            percent.Text = $"{Math.Round(value() * 100)}%";
            AutomationProperties.SetItemStatus(slider, percent.Text);
        }

        void Refresh()
        {
            refreshing = true;
            slider.Value = Position(value());
            refreshing = false;
            ShowPercent();
        }

        void MoveTo(double to)
        {
            set(Math.Clamp(to, range.Low, range.High));
            Refresh();
            ScreenReader.AnnounceSettled(slider, () => percent.Text);
        }

        var row = new Grid { Width = width, Height = height, ColumnSpacing = 8, Padding = new Thickness(inset, 0, inset, 0) };
        void Put(FrameworkElement part)
        {
            Grid.SetColumn(part, row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = part is Slider ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            row.Children.Add(part);
        }

        FontIcon Symbol(string glyph) => new() { Glyph = glyph, FontSize = 12, Foreground = Theme.SecondaryText() };
        if (zooms)
        {
            Put(Bare(Symbol(Glyphs.Remove), T("缩小"), 18, () => MoveTo(value() / ZoomStep)));
            Put(slider);
            Put(Bare(Symbol(Glyphs.Add), T("放大"), 18, () => MoveTo(value() * ZoomStep)));
            Put(Bare(percent, T("原始大小"), 42, () => MoveTo(1)));
        }
        else
        {
            percent.Width = 36;
            Put(slider);
            Put(percent);
        }

        Refresh();
        slider.ValueChanged += (_, args) =>
        {
            if (refreshing)
            {
                return;
            }

            // 拖着时只改百分比，不把滑块挪到整数百分比上（小倍数那头差一点就看得出跳）
            set(zooms ? PinFrame.ZoomAt(args.NewValue, range) : args.NewValue / 100);
            ShowPercent();
        };
        return row;
    }

    /// <summary>那一行里的钮：没有底和边（mac isBordered = false），22 高。</summary>
    private static Button Bare(FrameworkElement content, string name, double width, Action run)
    {
        var clear = new SolidColorBrush(Colors.Transparent);
        var button = new Button
        {
            Content = content,
            Width = width,
            Height = 22,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Background = clear,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = content is TextBlock ? HorizontalAlignment.Right : HorizontalAlignment.Center,
        };
        foreach (var state in new[] { string.Empty, "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = clear;
            button.Resources["ButtonBorderBrush" + state] = clear;
        }

        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => run();
        return button;
    }
}

/// <summary>
/// 装着一行滑块的小窗口：亚克力、系统圆角阴影，上下各空 5（同菜单）。点别处、Esc 收起（Esc 把键盘还给钉图）；位置定了就不动。
/// </summary>
internal sealed partial class PinSliderWindow : Window
{
    private readonly Grid _row;
    private readonly double _left;
    private readonly double _top;
    private readonly HWND _hwnd;
    private readonly Action _dismissed;
    private bool _active;
    private bool _done;

    /// <summary>left、top：左上角（物理像素）；dismissed：收起那一刻调一次。</summary>
    public PinSliderWindow(Grid row, string name, HWND pin, double left, double top, Action dismissed)
    {
        MemoryProbe.Watch(this);
        (_row, _left, _top, _dismissed) = (row, left, top, dismissed);
        Title = name;
        row.VerticalAlignment = VerticalAlignment.Center;
        var root = new Grid { RequestedTheme = Theme.ElementTheme };
        root.Children.Add(row);
        root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Foreground.Restore(pin);
                Dismiss();
            }
        }), true);
        Content = root;
        SystemBackdrop = new AcrylicBackdrop();
        HudFrame.Apply(this);
        HudFrame.AllowActivate(this);
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        WindowRelease.OnActivated(this, state =>
        {
            if (state != WindowActivationState.Deactivated)
            {
                _active = true;
            }
            else if (_active)
            {
                Dismiss();
            }
        });
        // Alt+F4 这类系统入口关的：也得告诉钉图
        WindowRelease.OnClosed(this, () =>
        {
            if (!_done)
            {
                _done = true;
                _dismissed();
            }
        });
    }

    public void Open()
    {
        var display = Displays.AtPoint((int)_left, (int)_top);
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var width = MonitorLayout.Pixels(_row.Width, scale);
        var height = MonitorLayout.Pixels(_row.Height + 10, scale);
        // 放不下就往回挪，整行都看得见（系统菜单同）
        var left = Math.Max(display.Work.Left, Math.Min((int)Math.Round(_left), display.Work.Right - width));
        var top = Math.Max(display.Work.Top, Math.Min((int)Math.Round(_top), display.Work.Bottom - height));
        // 先挪到那块屏上（缩放跟过去），再按那时的边框定大小
        AppWindow.Move(new PointInt32(left, top));
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, new RectInt32(left, top, width, height)));
        WindowReveal.WhenDrawn(this, () =>
        {
            Activate();
            Foreground.Restore(_hwnd);
        }, () => _row.Children.OfType<Slider>().FirstOrDefault()?.Focus(FocusState.Programmatic)); // 方向键能直接调
    }

    /// <summary>收起：当场藏掉（菜单收起不等），下一拍再真的关——可能正在这扇窗口自己的事件里。</summary>
    public void Dismiss()
    {
        if (_done)
        {
            return;
        }

        _done = true;
        WindowReveal.HideNow(this);
        DispatcherQueue.TryEnqueue(Close);
        _dismissed();
    }
}
