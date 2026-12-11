// 晾衣绳上挂着的一张（PLAN-v35 D4，照 mac Screenshot/ClotheslineView.swift 的 ClotheslineCard / CardMouse）：一扇不透明的小窗，
// 系统画的 DWM 圆角和阴影（同角落缩略图 ScreenshotCard；透明的大窗在用户的机器上是白的，MAC-DIFF）。
// 图是截图历史里那条的缩略图（<id>-t.png，和历史窗口同一份）；不是截图的左下角一枚小角标（长截图 / 录屏 / 录音 / GIF），
// 顶上正中一枚品牌粉的夹子（两片竖条，画在卡片里——卡片外面是别的程序，画不出去）。
// 悬停压一层蒙层、右上角出 ✕（点它取下）；单击拷贝、双击改标注（录制的是打开）、拖出去是一个文件（拖出去的那一份，同截图历史）、
// 右键是一整套菜单（ClotheslineLayout.Menu）。键盘（Ctrl+C / Ctrl+S / Esc）由 Clothesline 在指针停够时临时挂上。
// mac 的「拖到废纸篓 = 取下」不做：拖出去的有时是用户存的那个文件，拖进回收站就真扔了（mac 第三轮体检 R3 同样只许拖临时那份），点 ✕ 取下。
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;

namespace KittyTools;

internal sealed partial class ClotheslineCard : Window
{
    private const double RoundButtonDip = 22;

    private readonly Grid _root;
    private readonly Grid _hoverLayer;
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly Border? _badge;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _click;
    private readonly double _widthDip;

    public ClotheslineCard(ShotItem item)
    {
        Item = item;
        _widthDip = ClotheslineLayout.CardWidth(item.PixelWidth, item.PixelHeight);
        _root = new Grid
        {
            // HUD 一律深色（同角落缩略图）
            RequestedTheme = ElementTheme.Dark,
            Background = new SolidColorBrush(Theme.Shot.HudBackground),
            CanDrag = true,
        };
        _root.Children.Add(new FontIcon
        {
            Glyph = item.Kind == ShotKind.Audio ? Glyphs.Microphone : item.Kind == ShotKind.Video ? Glyphs.Play : Glyphs.Image,
            FontSize = 24,
            Foreground = new SolidColorBrush(Theme.Shot.HudTextMuted),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        });
        _root.Children.Add(_image);
        LoadThumbnail();

        if (item.Kind != ShotKind.Shot)
        {
            _badge = new Border
            {
                Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 1, 6, 2),
                Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = ShotHistoryRules.Title(item.Kind),
                    FontSize = 10,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Theme.Shot.HudText),
                },
            };
            _root.Children.Add(_badge);
        }

        _hoverLayer = BuildHoverLayer();
        _root.Children.Add(_hoverLayer);
        _root.Children.Add(Clip());

        // 单击先等一个双击间隔：第二下来了就作废（mac CardMouse 同样）
        _click = DispatcherQueue.CreateTimer();
        _click.Interval = TimeSpan.FromMilliseconds(Math.Clamp(GetDoubleClickTime(), 200, 900));
        _click.IsRepeating = false;
        _click.Tick += (_, _) => Clothesline.Perform(ShelfCommand.Copy, Item, this);

        _root.PointerEntered += (_, _) =>
        {
            SetHover(true);
            Clothesline.Hovered(this, true);
        };
        _root.PointerExited += (_, _) =>
        {
            SetHover(false);
            Clothesline.Hovered(this, false);
        };
        _root.Tapped += (_, _) => _click.Start();
        _root.DoubleTapped += (_, _) =>
        {
            _click.Stop();
            Clothesline.Perform(ShotHistoryRules.IsRecording(Item.Kind) ? ShelfCommand.Open : ShelfCommand.Edit, Item, this);
        };
        _root.RightTapped += OnRightTapped;
        _root.DragStarting += OnDragStarting;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            _root, ShotHistoryRules.IsRecording(item.Kind)
                ? T("{0}，在晾衣绳上；单击拷贝，双击打开", ShotHistoryRules.Title(item.Kind))
                : T("{0}，在晾衣绳上；单击拷贝，双击改标注", ShotHistoryRules.Title(item.Kind)));
        Content = _root;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Title = T("{0} 晾衣绳", Paths.ProductName);

        // 窗口留着系统的细边框（圆角和阴影靠它），客户区比窗口小一圈：摆的时候把边框加回去（同 ScreenshotCard）
        FrameX = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
        FrameY = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
        ExcludeFromCapture();
    }

    /// <summary>挂的是历史里的哪一条（改了标注、存过之后 Clothesline 换成历史里最新的那份）。</summary>
    public ShotItem Item { get; set; }

    public int FrameX { get; }

    public int FrameY { get; }

    public IntPtr Hwnd => WinRT.Interop.WindowNative.GetWindowHandle(this);

    /// <summary>右键菜单开着（Clothesline 这时不收起：菜单会伸到卡片外面）。</summary>
    public bool MenuOpen { get; private set; }

    /// <summary>摆到这块屏的这个位置（物理像素，客户区）；露出来但不抢前台。</summary>
    public void Place(int x, int y, int width, int height)
    {
        AppWindow.MoveAndResize(new RectInt32(x, y, width + FrameX, height + FrameY));
        if (!AppWindow.IsVisible)
        {
            AppWindow.Show(activateWindow: false);
        }
    }

    /// <summary>刚挂上来的那一张：淡入 + 一点点放大（Motion.Appear，系统关了动画时只淡入）。</summary>
    public void Arrive() => Motion.Appear(_root);

    /// <summary>改完标注、缩略图重做好了：重读（BitmapImage 按地址缓存，换一个实例、不用缓存）。</summary>
    public void LoadThumbnail()
    {
        var path = ShotHistory.ThumbnailPath(Item.Id);
        _image.Source = File.Exists(path)
            ? new BitmapImage
            {
                DecodePixelType = DecodePixelType.Logical,
                DecodePixelWidth = (int)Math.Ceiling(_widthDip),
                CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                UriSource = new Uri(path),
            }
            : null;
    }

    public void SetHover(bool on)
    {
        _hoverLayer.IsHitTestVisible = on;
        _hoverLayer.Opacity = on ? 1 : 0;
        if (_badge is not null)
        {
            _badge.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public void CloseCard()
    {
        _click.Stop();
        try
        {
            AppWindow.Hide();
            Close();
        }
        catch
        {
            // 已经关掉的跳过。
        }
    }

    /// <summary>悬停层：蒙层 + 右上角的 ✕（同 mac：只有一个圆钮，别的在右键菜单和单击 / 双击上）。平时透明、不接点击。</summary>
    private Grid BuildHoverLayer()
    {
        var layer = new Grid
        {
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        layer.Children.Add(new Border { Background = new SolidColorBrush(Theme.Shot.CardScrim), IsHitTestVisible = false });
        var close = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Width = RoundButtonDip,
            Height = RoundButtonDip,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(RoundButtonDip / 2),
            BorderThickness = new Thickness(0.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Theme.Shot.HudBackgroundStrong),
            Foreground = new SolidColorBrush(Theme.Shot.HudText),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudStroke),
        };
        close.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudHover);
        close.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Theme.Shot.HudPressed);
        close.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudText);
        close.Resources["ButtonForegroundPressed"] = new SolidColorBrush(Theme.Shot.HudText);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(close, T("取下"));
        ToolTipService.SetToolTip(close, T("取下（还在截图历史里）"));
        close.Click += (_, _) => Clothesline.Perform(ShelfCommand.Unpeg, Item, this);
        layer.Children.Add(close);
        return layer;
    }

    /// <summary>
    /// 夹子（mac Clip：品牌粉的两片圆角竖条，各 4.5 × 20、圆角 2、0.9 透明度，中间留 1.5 的缝）：mac 的一半露在卡片上面，
    /// 这里只画得了卡片里面那一截（12 高），弹簧那道弧省了。
    /// </summary>
    private static StackPanel Clip()
    {
        var clip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
        };
        var pink = Windows.UI.Color.FromArgb(230, Theme.BrandPink.R, Theme.BrandPink.G, Theme.BrandPink.B);
        for (var index = 0; index < 2; index++)
        {
            clip.Children.Add(new Border
            {
                Width = 4.5,
                Height = 12,
                CornerRadius = new CornerRadius(0, 0, 2, 2),
                Background = new SolidColorBrush(pink),
            });
        }

        return clip;
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        _click.Stop();
        var shots = Clothesline.PeggedShots().Count;
        var menu = new MenuFlyout();
        var groups = ClotheslineLayout.Menu(Item.Kind, Item.SavedPath is { Length: > 0 }, Features.IsOn(Feature.Screenshot), shots);
        foreach (var group in groups)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            foreach (var command in group)
            {
                var entry = new MenuFlyoutItem
                {
                    Text = ClotheslineLayout.Title(command, shots),
                    IsEnabled = command switch
                    {
                        ShelfCommand.Gif => !GifService.IsRunning,
                        ShelfCommand.Compress => !CompressionService.IsRunning,
                        ShelfCommand.Trim => !TrimService.IsRunning,
                        _ => true,
                    },
                };
                // 危险项（从历史里删掉）用危险色，同截图历史的右键菜单
                if (command == ShelfCommand.Forget)
                {
                    entry.Foreground = Theme.Brush("Kitty.Danger", Windows.UI.Color.FromArgb(255, 196, 43, 28));
                }

                entry.Click += (_, _) => Clothesline.Perform(command, Item, this);
                menu.Items.Add(entry);
            }
        }

        menu.Opened += (_, _) => MenuOpen = true;
        menu.Closed += (_, _) => MenuOpen = false;
        menu.ShowAt(_root, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Position = e.GetPosition(_root) });
        e.Handled = true;
    }

    /// <summary>拖出去：拖出去的那一份（截图按设置的格式现做、存过的给存的那个；录制的就是那个文件），同截图历史（REVIEW R11：deferral + await）。</summary>
    private async void OnDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        _click.Stop();
        var deferral = args.GetDeferral();
        try
        {
            if (await ShotHistoryWindow.DragFileAsync(Item) is not { } path)
            {
                args.Cancel = true;
                return;
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new[] { file });
            args.Data.RequestedOperation = DataPackageOperation.Copy;
            args.Data.Properties.Title = Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"clothesline.drag-failed {ex.GetType().Name}");
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>录屏时不把它录进去（同角落缩略图 R12；截图自检用 KITTY_HUD_CAPTURE=1 放开）。</summary>
    private void ExcludeFromCapture()
    {
        if (Environment.GetEnvironmentVariable("KITTY_HUD_CAPTURE") == "1")
        {
            return;
        }

        if (!SetWindowDisplayAffinity(Hwnd, 0x11))
        {
            Log.Warn($"clothesline.affinity-failed {Marshal.GetLastWin32Error()}");
        }
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    [LibraryImport("user32.dll")]
    private static partial uint GetDoubleClickTime();
}
