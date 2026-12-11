// 晾衣绳上挂着的一张（PLAN-v35 D4，照 mac Screenshot/ClotheslineView.swift 的 ClotheslineCard / CardMouse；PLAN-v42 R217 照 mac 重做第 2、3 批）：
// 一扇不透明的小窗，系统画的 DWM 圆角和阴影（同角落缩略图 ScreenshotCard；透明的大窗在用户的机器上是白的，MAC-DIFF）。
// 图是截图历史里那条的缩略图（<id>-t.png，和历史窗口同一份）；不是截图的左下角一枚 HUD 胶囊角标（长截图 / 录屏 / 录音 / GIF），
// 上沿一只弹簧夹（mac 的弹簧夹露在卡片上面、绳子从后面穿过，这里只画得了咬进卡片的那一截夹腿：强调色左亮右暗、一道竖高光，
// 固定着的是深灰），夹在离正中 ±22% 宽的地方（按编号散开，ClotheslineLayout.Clip）。
// 悬停：右上角的 ✕ 从 0.6 弹到 1（系统关了动画效果时只出现），图不压暗（mac 第 2 批）；mac 的「放大 3%、阴影变深」做不到（窗口不能逐帧改大小）。
// 单击当场拷贝（不等双击间隔，mac 4e49d698；双击的第一下也拷了）、双击改标注（录制的是打开）、拖出去是一个文件、右键一整套菜单（ClotheslineLayout.Menu）。
// 拖进文件夹就取下（mac 第 3 批）：截图拖的是每次自己的一份拷贝（拖出目录里的），许移动——资源管理器在同一块盘上放下来是移动，卡片跟着取下；
// 拖到回收站也是移动、同样取下（扔掉的只是那份拷贝）。录制、存过的拖的是用户自己的文件，只许拷贝，卡片留着。
// 键盘（Ctrl+C / Ctrl+S / Esc / 空格 / Backspace / Ctrl+Z）由 Clothesline 在指针停够时临时挂上。
using System.Numerics;
using System.Runtime.InteropServices;
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;

namespace KittyTools;

internal sealed partial class ClotheslineCard : Window
{
    /// <summary>
    /// 夹腿咬进卡片多深、多宽（mac PegArt 的夹腿 7.2 宽、下头圆，咬进卡片约 6 点；Windows 夹子只画得了卡片里面这一截，画长一点看得出是夹子）。
    /// </summary>
    private const double PegHeight = 12;

    private const double PegWidth = 7.2;

    private readonly Grid _root;
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly Border? _badge;
    private readonly Button _close;
    private readonly Border _peg;
    private readonly double _widthDip;
    private bool _kept;
    private Border? _result;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _resultTimer;

    public ClotheslineCard(ShotItem item, bool kept)
    {
        Item = item;
        _kept = kept;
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
            Foreground = new SolidColorBrush(Theme.Shot.HudSecondaryLabel),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        });
        _root.Children.Add(_image);
        LoadThumbnail();

        if (item.Kind != ShotKind.Shot)
        {
            // 种类角标：HUD 胶囊（mac KindBadge：HUD 底、10 号半粗白字、左右 6 上下 2、没有外圈描边）
            _badge = new Border
            {
                Background = new SolidColorBrush(Theme.Shot.HudFill),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(6),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = ShotHistoryRules.Title(item.Kind),
                    FontSize = 10,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
                },
            };
            _root.Children.Add(_badge);
        }

        _close = BuildClose();
        _root.Children.Add(_close);
        _peg = BuildPeg();
        _root.Children.Add(_peg);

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
        // 单击当场拷贝（mac 4e49d698：等双击间隔的话提示晚半秒）；双击的第一下也拷了，剪贴板里多这张图不碍事
        _root.Tapped += (_, e) =>
        {
            // 点了卡片：开着的大图先收（mac 点外面就收）
            ClotheslinePreview.Close();
            if (e.OriginalSource is DependencyObject source && IsInside(source, _close))
            {
                return;
            }

            Clothesline.Perform(ShelfCommand.Copy, Item, this);
        };
        _root.DoubleTapped += (_, _) =>
            Clothesline.Perform(ShotHistoryRules.IsRecording(Item.Kind) ? ShelfCommand.Open : ShelfCommand.Edit, Item, this);
        _root.RightTapped += OnRightTapped;
        _root.DragStarting += OnDragStarting;
        _root.DropCompleted += OnDropCompleted;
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

    /// <summary>客户区多大（物理像素）。</summary>
    public void Resize(int width, int height)
    {
        var size = new SizeInt32(width + FrameX, height + FrameY);
        if (AppWindow.Size.Width != size.Width || AppWindow.Size.Height != size.Height)
        {
            AppWindow.Resize(size);
        }
    }

    /// <summary>挪到这个位置（物理像素，客户区左上）：逐帧调，位置没变不动。</summary>
    public void MoveTo(int x, int y)
    {
        var position = new PointInt32(x, y);
        if (AppWindow.Position.X != position.X || AppWindow.Position.Y != position.Y)
        {
            AppWindow.Move(position);
        }
    }

    /// <summary>露出来但不抢前台。</summary>
    public void Show() => AppWindow.Show(activateWindow: false);

    /// <summary>屏幕上这一点（物理像素）在不在这张卡上。</summary>
    public bool Contains(int x, int y)
        => x >= AppWindow.Position.X && x < AppWindow.Position.X + AppWindow.Size.Width &&
           y >= AppWindow.Position.Y && y < AppWindow.Position.Y + AppWindow.Size.Height;

    /// <summary>刚挂上来的那一张：淡入（Motion.Appear；那儿往下砸的那一下是 Clothesline 的弹簧）。系统关了动画效果时直接出现（mac 同）。</summary>
    public void Arrive()
    {
        if (!Motion.Reduced)
        {
            Motion.Appear(_root);
        }
    }

    /// <summary>
    /// 挂上去那一下右上角弹出的结果角标（mac ClotheslineView 的 badge，b489ebd7）：拷贝的是 22 的强调色圆 + ✓，存过的是高 22 的胶囊
    /// 文件夹 + 文件夹名（同角落缩略图）；从 0.4 弹到 1（pop）、淡入，停 1.3 s 淡掉。离右上各 6（mac 伸出卡片，不透明窗口画不出去）。
    /// 悬停出 ✕ 时先藏起来（两个都在右上）。系统关了动画效果时只淡入淡出。
    /// </summary>
    public void ShowResult(string? savedPath)
    {
        if (_result is not null)
        {
            _root.Children.Remove(_result);
        }

        var accent = Theme.Shot.Accent;
        var rgb = ((uint)accent.R << 16) | ((uint)accent.G << 8) | accent.B;
        var on = new SolidColorBrush(Theme.ToColor(AccentPalette.OnAccent(rgb)));
        UIElement content = new FontIcon
        {
            Glyph = Glyphs.Check, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = on,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        if (savedPath is { Length: > 0 })
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(new FontIcon { Glyph = Glyphs.Folder, FontSize = 11, Foreground = on });
            var folder = Path.GetFileName(Path.GetDirectoryName(savedPath) ?? string.Empty);
            if (folder.Length > 0)
            {
                row.Children.Add(new TextBlock
                {
                    Text = folder, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = on,
                    MaxWidth = Math.Max(40, _widthDip - 40), TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }

            content = row;
        }

        _result = new Border
        {
            Height = 22,
            MinWidth = 22,
            Padding = savedPath is { Length: > 0 } ? new Thickness(8, 0, 8, 0) : new Thickness(0),
            Margin = new Thickness(6),
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(accent),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(0.12) },
            Child = content,
        };
        _root.Children.Add(_result);
        if (!Motion.Reduced)
        {
            var badge = _result;
            badge.Loaded += (_, _) =>
            {
                var visual = ElementCompositionPreview.GetElementVisual(badge);
                visual.CenterPoint = new Vector3((float)(badge.ActualWidth / 2), (float)(badge.ActualHeight / 2), 0);
                visual.Scale = new Vector3(0.4f, 0.4f, 1);
                Motion.Zoom(badge, 1f, MotionCurve.Pop);
            };
        }

        Motion.Appear(_result);
        _resultTimer ??= CreateResultTimer();
        _resultTimer.Stop();
        _resultTimer.Start();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateResultTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(1300);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            if (_result is not null)
            {
                _result.Opacity = 0;
            }
        };
        return timer;
    }

    /// <summary>夹子按现在的强调色重画（换了强调色，Clothesline 每次出来对一遍）。</summary>
    public void RefreshPeg() => _peg.Background = PegBrush(_kept);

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

    /// <summary>固定 / 取消固定：夹子换色（固定的深灰）。</summary>
    public void SetKept(bool kept)
    {
        _kept = kept;
        _peg.Background = PegBrush(kept);
    }

    /// <summary>
    /// 悬停：✕ 从 0.6 弹到 1、淡入，移开缩回 0.6、淡出（glide，mac 第 2 批）；种类角标、结果角标让出来；图不压暗。
    /// 系统关了动画效果时 ✕ 只淡入淡出。
    /// </summary>
    public void SetHover(bool on)
    {
        _close.IsHitTestVisible = on;
        _close.Opacity = on ? 1 : 0;
        if (_badge is not null)
        {
            _badge.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        }

        if (on && _result is not null)
        {
            _result.Opacity = 0;
        }

        if (!Motion.Reduced && _close.ActualWidth > 0)
        {
            var visual = ElementCompositionPreview.GetElementVisual(_close);
            visual.CenterPoint = new Vector3((float)(_close.ActualWidth / 2), (float)(_close.ActualHeight / 2), 0);
            if (on)
            {
                visual.Scale = new Vector3(0.6f, 0.6f, 1);
            }

            Motion.Zoom(_close, on ? 1f : 0.6f, MotionCurve.Glide);
        }
    }

    public void CloseCard()
    {
        _resultTimer?.Stop();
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

    private static bool IsInside(DependencyObject source, DependencyObject container)
    {
        for (var node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, container))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>右上角的 ✕（同角落缩略图的 22 圆钮，离边 6；HUD 底、外圈描边）：平时透明、不接点击。</summary>
    private Button BuildClose()
    {
        var close = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.Close, FontSize = 10 },
            Width = ClotheslineLayout.CloseSide,
            Height = ClotheslineLayout.CloseSide,
            MinWidth = 0,
            MinHeight = 0,
            Padding = new Thickness(0),
            Margin = new Thickness(ClotheslineLayout.CloseInset),
            CornerRadius = new CornerRadius(ClotheslineLayout.CloseSide / 2),
            BorderThickness = new Thickness(0.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Theme.Shot.HudFill),
            Foreground = new SolidColorBrush(Theme.Shot.HudLabel),
            BorderBrush = new SolidColorBrush(Theme.Shot.HudOutline),
            Opacity = 0,
            IsHitTestVisible = false,
            OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromSeconds(MotionCurves.FadeInSeconds) },
        };
        // mac 的圆钮悬停不变色、按下缩一点：悬停、按下的底照旧是 HUD 底
        close.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudFill);
        close.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Theme.Shot.HudFill);
        close.Resources["ButtonForegroundPointerOver"] = new SolidColorBrush(Theme.Shot.HudLabel);
        close.Resources["ButtonForegroundPressed"] = new SolidColorBrush(Theme.Shot.HudSecondaryLabel);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(close, T("取下"));
        ToolTipService.SetToolTip(close, T("取下（还在截图历史里）"));
        close.Click += (_, _) => Clothesline.Perform(ShelfCommand.Unpeg, Item, this);
        return close;
    }

    /// <summary>
    /// 夹腿（mac PegArt 里咬进卡片的那一截）：强调色从左到右由亮到暗、中间一道竖的高光、下端圆角 2；夹在离正中 Clip(id) 宽的地方。
    /// 固定着的是深灰（mac keptPeg）。
    /// </summary>
    private Border BuildPeg()
    {
        var offset = ClotheslineLayout.Clip(Item.Id) * _widthDip;
        // mac PegArt 的夹腿：7.2 宽、下头圆（半径 3.6）、0.18 黑细边、离左 1.1 一道 white 0.55 的竖高光
        var peg = new Border
        {
            Width = PegWidth,
            Height = PegHeight,
            CornerRadius = new CornerRadius(0, 0, PegWidth / 2, PegWidth / 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(2 * offset, 0, 0, 0),
            Background = PegBrush(_kept),
            BorderBrush = new SolidColorBrush(Theme.Argb(46, 0, 0, 0)),
            BorderThickness = new Thickness(0.5, 0, 0.5, 0.5),
            IsHitTestVisible = false,
            Child = new Border
            {
                Width = 1,
                Margin = new Thickness(0, 1, 0, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Theme.Argb(140, 255, 255, 255)),
                RenderTransform = new TranslateTransform { X = 1.1 },
            },
        };
        return peg;
    }

    /// <summary>
    /// 夹腿的渐变（mac PegArt：左亮右暗四段——0 混 45% 白、0.35 强调色本身、0.75 混 15% 黑、1 混 40% 黑）；颜色是截图强调色
    /// （深色那一档，mac Shot.accent），固定着的深灰。
    /// </summary>
    private static Brush PegBrush(bool kept)
    {
        var color = kept ? Theme.Shot.KeptPeg : Theme.Shot.Accent;
        static Windows.UI.Color Mix(Windows.UI.Color color, byte with, double share) => Theme.Argb(
            255,
            (byte)Math.Round(color.R + (with - color.R) * share),
            (byte)Math.Round(color.G + (with - color.G) * share),
            (byte)Math.Round(color.B + (with - color.B) * share));
        var brush = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0.5), EndPoint = new Windows.Foundation.Point(1, 0.5) };
        brush.GradientStops.Add(new GradientStop { Offset = 0, Color = Mix(color, 255, 0.45) });
        brush.GradientStops.Add(new GradientStop { Offset = 0.35, Color = color });
        brush.GradientStops.Add(new GradientStop { Offset = 0.75, Color = Mix(color, 0, 0.15) });
        brush.GradientStops.Add(new GradientStop { Offset = 1, Color = Mix(color, 0, 0.40) });
        return brush;
    }

    private void OnRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        ClotheslinePreview.Close();
        var shots = Clothesline.PeggedShots().Count;
        var menu = new MenuFlyout();
        var groups = ClotheslineLayout.Menu(
            Item.Kind, Item.SavedPath is { Length: > 0 }, Features.IsOn(Feature.Screenshot), shots, Clothesline.IsKept(Item.Id),
            CompressionRules.IsCompressed(Item.FilePath));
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

    /// <summary>
    /// 拖出去：拖出去的那一份（截图按设置的格式现做、存过的给存的那个；录制的就是那个文件），同截图历史（REVIEW R11：deferral + await）。
    /// 现做的那份每次另拷一份（拖出目录里），许移动：拖进文件夹 / 回收站时挪走的只是这一次的，卡片跟着取下（OnDropCompleted）。
    /// </summary>
    private async void OnDragStarting(UIElement sender, DragStartingEventArgs args)
    {
        ClotheslinePreview.Close();
        var deferral = args.GetDeferral();
        try
        {
            if (await ShotHistoryWindow.DragFileAsync(Item) is not { } path)
            {
                args.Cancel = true;
                return;
            }

            // 截图（存没存过都一样，mac 拖的是拖出目录里现合成的那份）另拷一份、许移动；录制拖的是那个文件本身，只许拷贝
            // （mac 克隆一份，NTFS 没有克隆、几百 MB 的录像拷一份不划算，MAC-DIFF）
            var movable = !ShotHistoryRules.IsRecording(Item.Kind);
            if (movable)
            {
                var folder = Path.Combine(ScreenshotOutput.TempFolder, "clothesline", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                var copy = Path.Combine(folder, Path.GetFileName(path));
                File.Copy(path, copy);
                path = copy;
            }

            var file = await StorageFile.GetFileFromPathAsync(path);
            args.Data.SetStorageItems(new[] { file });
            args.AllowedOperations = movable ? DataPackageOperation.Copy | DataPackageOperation.Move : DataPackageOperation.Copy;
            // 不指定想要哪种：资源管理器在同一块盘上默认移动；聊天程序照它自己的（指定 Move 的话有的会照着报移动，卡片被误取下）
            args.Data.RequestedOperation = movable ? DataPackageOperation.None : DataPackageOperation.Copy;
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

    /// <summary>放下了：被挪走了（拖进同一块盘上的文件夹、回收站）就取下（还在历史里，能 Ctrl+Z 挂回，mac 第 3 批）。</summary>
    private void OnDropCompleted(UIElement sender, DropCompletedEventArgs args)
    {
        if (args.DropResult == DataPackageOperation.Move)
        {
            Log.Info("clothesline.dragged-away");
            Clothesline.Unpeg(Item.Id, undoable: true);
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
}
